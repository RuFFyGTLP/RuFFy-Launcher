using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

internal partial class Program
{
    private static string UpdateScriptPath => Path.Combine(Home, "Compilar-Arcade.ps1");
    private static string UpdateResultPath => Path.Combine(Home, "Actualizacion-resultado.json");

    private static ProcessStartInfo DeploymentInvocation(string options, bool capture)
    {
        if (!File.Exists(UpdateScriptPath))
            throw new FileNotFoundException("No se encuentra la herramienta de actualización local.");
        var start = new ProcessStartInfo
        {
            FileName = PowerShellPath,
            Arguments = "-NoLogo -NoProfile -NonInteractive -File " + Quote(UpdateScriptPath) + " " + options,
            WorkingDirectory = Home,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardError = capture,
            RedirectStandardOutput = capture
        };
        if (capture) start.StandardOutputEncoding = Encoding.UTF8;
        return start;
    }

    private static async Task<string> RunDeploymentToolAsync(string args)
    {
        using (Process child = Process.Start(DeploymentInvocation(args, true)))
        {
            if (child == null) throw new IOException("Windows no pudo ejecutar la herramienta de Arcade.");
            Task<string> output = child.StandardOutput.ReadToEndAsync();
            Task<string> error = child.StandardError.ReadToEndAsync();
            if (!await Task.Run(() => child.WaitForExit(30000)).ConfigureAwait(false))
            {
                if (!child.HasExited) child.Kill();
                throw new TimeoutException("La herramienta agotó el tiempo disponible.");
            }
            string text = (await output.ConfigureAwait(false)).Trim();
            string failure = (await error.ConfigureAwait(false)).Trim();
            if (child.ExitCode != 0)
                throw new IOException(failure.Length == 0 ? "La herramienta no pudo verificar la operación." : failure);
            return text;
        }
    }

    private static void RecoverArcadeMigration()
    {
        string journal = Path.Combine(Home, "Migraciones-configuracion", "Pendiente.json");
        if (File.Exists(journal))
            RunDeploymentToolAsync("-RecoverMigration").GetAwaiter().GetResult();
    }

    private static void ShowArcadeUpdate(Form parent)
    {
        using (var dialog = new Form
        {
            Text = "Actualizar desde paquete local", StartPosition = FormStartPosition.CenterParent,
            ClientSize = new Size(730, 480), MinimumSize = new Size(570, 360),
            AutoScaleDimensions = new SizeF(96, 96), AutoScaleMode = AutoScaleMode.Dpi,
            ShowInTaskbar = false,
            BackColor = GSide, ForeColor = GInk, Font = Typeface(10f, FontStyle.Regular)
        })
        {
            dialog.HandleCreated += (_, _) => StyleArcadeWindow(dialog);
            dialog.Load += (_, _) =>
            {
                Rectangle work = Screen.FromControl(parent).WorkingArea;
                dialog.MinimumSize = new Size(Math.Min(dialog.MinimumSize.Width, work.Width),
                    Math.Min(dialog.MinimumSize.Height, work.Height));
                dialog.Size = new Size(Math.Min(dialog.Width, work.Width), Math.Min(dialog.Height, work.Height));
                dialog.Location = new Point(
                    Math.Max(work.Left, Math.Min(work.Right - dialog.Width, parent.Left + (parent.Width - dialog.Width) / 2)),
                    Math.Max(work.Top, Math.Min(work.Bottom - dialog.Height, parent.Top + (parent.Height - dialog.Height) / 2)));
            };
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 6, Padding = new Padding(12) };
            for (int i = 0; i < 4; i++) layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            dialog.Controls.Add(layout);
            var pickPackage = GButton("Elegir carpeta del paquete");
            var package = new TextBox { ReadOnly = true, Dock = DockStyle.Fill, AccessibleName = "Carpeta del paquete" };
            var pickTrustFile = GButton("Elegir lista de certificados");
            var trustFile = new TextBox { ReadOnly = true, Dock = DockStyle.Fill, AccessibleName = "Lista de confianza" };
            var hash = new TextBox { Dock = DockStyle.Fill, MaxLength = 64, AccessibleName = "SHA-256 obtenido por separado" };
            var inspect = GButton("Verificar y revisar");
            var install = GButton("Aplicar y reiniciar Arcade", true);
            foreach (Button button in new[] { pickPackage, pickTrustFile, inspect, install })
            {
                button.AutoSize = true;
                button.MinimumSize = new Size(150, 34);
            }

            TableLayoutPanel Field(Button button, TextBox input)
            {
                var row = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2 };
                row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                row.Controls.Add(button, 0, 0);
                input.Anchor = AnchorStyles.Left | AnchorStyles.Right;
                row.Controls.Add(input, 1, 0);
                return row;
            }

            var hashLabel = GLabel("O pega el SHA-256 del ejecutable obtenido por un canal independiente.", 9f, GInk);
            hashLabel.AutoSize = true;
            layout.Controls.Add(Field(pickPackage, package), 0, 0);
            layout.Controls.Add(Field(pickTrustFile, trustFile), 0, 1);
            layout.Controls.Add(hashLabel, 0, 2);
            layout.Controls.Add(hash, 0, 3);
            var preview = new TextBox
            {
                Dock = DockStyle.Fill, ReadOnly = true, Multiline = true, ScrollBars = ScrollBars.Both, WordWrap = false,
                AccessibleName = "Versión, verificación y cambios previstos", Text = PreviousUpdateReport()
            };
            layout.Controls.Add(preview, 0, 4);
            var actions = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill };
            actions.Controls.AddRange(new Control[] { inspect, install });
            layout.Controls.Add(actions, 0, 5);

            bool busy = false;
            string reviewedArgs = null;
            void UpdateButtons()
            {
                pickPackage.Enabled = pickTrustFile.Enabled = hash.Enabled = !busy;
                inspect.Enabled = !busy && package.Text.Length > 0 &&
                    (trustFile.Text.Length > 0 || Regex.IsMatch(hash.Text, @"\A[0-9A-Fa-f]{64}\z"));
                install.Enabled = !busy && reviewedArgs != null;
            }
            void InvalidateReview(object sender, EventArgs e)
            {
                reviewedArgs = null;
                UpdateButtons();
            }

            dialog.FormClosing += (_, e) => { if (busy) e.Cancel = true; };
            package.TextChanged += InvalidateReview;
            trustFile.TextChanged += InvalidateReview;
            hash.TextChanged += InvalidateReview;
            pickPackage.Click += (_, _) =>
            {
                using (var picker = new FolderBrowserDialog
                {
                    Description = "Elige la carpeta que contiene Release.json y RuFFy Arcade.exe.",
                    ShowNewFolderButton = false
                })
                    if (picker.ShowDialog(dialog) == DialogResult.OK)
                    {
                        package.Text = picker.SelectedPath;
                        preview.Text = "Proporciona una huella externa o una lista de confianza para verificar el paquete.";
                    }
            };
            pickTrustFile.Click += (_, _) =>
            {
                using (var picker = new OpenFileDialog
                {
                    Filter = "Lista de huellas (*.txt)|*.txt", CheckFileExists = true, Multiselect = false
                })
                    if (picker.ShowDialog(dialog) == DialogResult.OK) trustFile.Text = picker.FileName;
            };
            inspect.Click += async (_, _) =>
            {
                reviewedArgs = null;
                busy = true;
                UpdateButtons();
                string args = "-PackagePath " + Quote(package.Text);
                if (trustFile.Text.Length > 0) args += " -TrustFile " + Quote(trustFile.Text);
                if (Regex.IsMatch(hash.Text, @"\A[0-9A-Fa-f]{64}\z")) args += " -ExpectedSha256 " + hash.Text;
                preview.Text = "Verificando el paquete y leyendo cambios de configuración…";
                try
                {
                    string json = await RunDeploymentToolAsync("-Inspect -Json " + args);
                    UpdateInspection result = SteamJson().Deserialize<UpdateInspection>(json);
                    if (String.IsNullOrWhiteSpace(result?.Version) || new[] { result.Sha256, result.ReceiptSha256, result.MigrationPlan }
                        .Any(value => !Regex.IsMatch(value ?? "", @"\A[0-9A-Fa-f]{64}\z")))
                        throw new InvalidDataException("La herramienta devolvió una inspección incompleta.");
                    var lines = new List<string>
                    {
                        "Versión disponible " + result.Version,
                        "Verificación " + result.Proof,
                        "SHA-256 " + result.Sha256,
                        "Esquema de configuración " + result.SchemaFrom + " → " + result.SchemaTo,
                        ""
                    };
                    if (result.Changes?.Length > 0) lines.AddRange(result.Changes);
                    else lines.Add("El paquete no requiere cambios de esquema.");
                    if (!String.IsNullOrWhiteSpace(result.Notes))
                    {
                        lines.Add("");
                        lines.Add("Notas declaradas en el recibo");
                        lines.Add(result.Notes);
                    }
                    lines.Add("");
                    lines.Add("El binario anterior se conserva para poder volver a él.");
                    preview.Lines = lines.ToArray();
                    // Pin the inspected executable for the final command even when a certificate was used.
                    reviewedArgs = args + (Regex.IsMatch(hash.Text, @"\A[0-9A-Fa-f]{64}\z") ? "" :
                        " -ExpectedSha256 " + result.Sha256) + " -ExpectedReceiptSha256 " + result.ReceiptSha256 +
                        " -ExpectedMigrationPlan " + result.MigrationPlan;
                }
                catch (Exception error) { preview.Text = error.Message; }
                finally
                {
                    busy = false;
                    UpdateButtons();
                }
            };
            install.Click += (_, _) =>
            {
                if (reviewedArgs == null || MessageBox.Show(dialog,
                    "Arcade se cerrar\u00e1, aplicar\u00e1 el paquete verificado y volver\u00e1 a abrirse. No se reiniciar\u00e1 Windows ni se cerrar\u00e1n juegos.",
                    "Actualizar Arcade", MessageBoxButtons.OKCancel, MessageBoxIcon.Question,
                    MessageBoxDefaultButton.Button2) != DialogResult.OK)
                    return;
                try
                {
                    string pid;
                    using (Process current = Process.GetCurrentProcess()) pid = current.Id.ToString(CultureInfo.InvariantCulture);
                    using (Process worker = Process.Start(DeploymentInvocation("-Install -WriteUpdateResult -RestartArcade -WaitForProcessId " +
                        pid + " " + reviewedArgs, false)))
                        if (worker == null) throw new IOException("No se pudo programar la actualización.");
                    dialog.DialogResult = DialogResult.OK;
                    dialog.Close();
                }
                catch (Exception error) { preview.Text = error.Message; }
            };

            UpdateButtons();
            if (dialog.ShowDialog(parent) == DialogResult.OK)
                Application.Exit();
        }
    }

    private static string PreviousUpdateReport()
    {
        try
        {
            if (File.Exists(UpdateResultPath))
            {
                UpdateStatus result = SteamJson().Deserialize<UpdateStatus>(File.ReadAllText(UpdateResultPath));
                if (!String.IsNullOrEmpty(result?.message))
                {
                    string state = result.restart == "failed" ? "aplicada, reapertura fallida" :
                        result.success ? "correcta" : "pendiente de revisión";
                    return "Última actualización · " + state + Environment.NewLine + result.message;
                }
            }
        }
        catch (Exception error) when (error is IOException || error is ArgumentException || error is InvalidOperationException) { }
        return "Selecciona un paquete local para comprobarlo e inspeccionarlo.";
    }

    private sealed class UpdateInspection
    {
        public string Version { get; set; }
        public string Sha256 { get; set; }
        public string ReceiptSha256 { get; set; }
        public string Proof { get; set; }
        public int SchemaFrom { get; set; }
        public int SchemaTo { get; set; }
        public string[] Changes { get; set; }
        public string MigrationPlan { get; set; }
        public string Notes { get; set; }
    }

    private sealed class UpdateStatus
    {
        public bool success { get; set; }
        public string restart { get; set; }
        public string message { get; set; }
    }
}
