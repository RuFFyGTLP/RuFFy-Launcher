using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

internal partial class Program
{
    private sealed class ScanReport
    {
        public string plan { get; set; }
        public string message { get; set; }
        public string backup { get; set; }
        public List<ScanChange> changes { get; set; }
        public List<string> observations { get; set; }
    }

    private sealed class ScanChange
    {
        public string id { get; set; }
        public string title { get; set; }
        public string type { get; set; }
        public Entry before { get; set; }
        public Entry after { get; set; }
        public override string ToString()
        {
            string target = after?.required?.FirstOrDefault() ?? after?.exe;
            return (type == "repair" ? "Reparar " : "Añadir ") + title + "   " + target;
        }
    }

    private sealed class SyncReport
    {
        public string status { get; set; }
        public string attemptUtc { get; set; }
        public Dictionary<string, SyncSource> sources { get; set; }
    }

    private sealed class SyncSource
    {
        public string status { get; set; }
        public int count { get; set; }
        public string lastSuccessUtc { get; set; }
        public string message { get; set; }
    }

    private static string SteamFoldersPath => Path.Combine(Home, "Bibliotecas-Steam.json");
    private static string PowerShellPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.System), @"WindowsPowerShell\v1.0\powershell.exe");

    private static async Task<int> RunLibraryToolAsync(string executable, string arguments, CancellationToken cancellation = default)
    {
        using (var process = Process.Start(new ProcessStartInfo(executable, arguments)
        {
            WorkingDirectory = Home,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardError = true,
            RedirectStandardOutput = true
        }))
        {
            if (process == null)
                throw new IOException("Windows no pudo ejecutar la herramienta de biblioteca.");
            Task<string> errorTask = process.StandardError.ReadToEndAsync();
            Task<string> outputTask = process.StandardOutput.ReadToEndAsync();
            bool finished = await Task.Run(() =>
            {
                var elapsed = Stopwatch.StartNew();
                while (!process.WaitForExit(150) && elapsed.Elapsed < TimeSpan.FromSeconds(90))
                {
                    if (!cancellation.IsCancellationRequested) continue;
                    try { process.Kill(); } catch (InvalidOperationException) { }
                    process.WaitForExit();
                    cancellation.ThrowIfCancellationRequested();
                }
                return process.HasExited;
            });
            cancellation.ThrowIfCancellationRequested();
            if (!finished)
            {
                try { process.Kill(); } catch (InvalidOperationException) { }
                throw new TimeoutException("La herramienta agotó el tiempo de espera. Vuelve a revisar el estado.");
            }
            string error = (await errorTask).Trim();
            await outputTask;
            if (process.ExitCode != 0 && error.Length != 0)
                throw new IOException(error);
            return process.ExitCode;
        }
    }

    private static async Task<ScanReport> ScanLibraryAsync(string action, string plan = null, string[] ids = null,
        CancellationToken cancellation = default)
    {
        string prefix = Path.Combine(Path.GetTempPath(), "RuffyArcade-" + Guid.NewGuid().ToString("N"));
        string resultPath = prefix + "-result.json";
        string selectionPath = prefix + "-selection.json";
        string scanner = Path.Combine(Home, "Detectar-Juegos.ps1");
        string arguments = "-NoLogo -NoProfile -NonInteractive -File " + Quote(scanner) +
            " " + action + " -ResultFile " + Quote(resultPath);
        if (File.Exists(SteamFoldersPath))
            arguments += " -SteamLibraryFile " + Quote(SteamFoldersPath);

        try
        {
            if (ids != null)
            {
                File.WriteAllText(selectionPath, SteamJson().Serialize(ids), new UTF8Encoding(false));
                arguments += " -SelectionFile " + Quote(selectionPath) + " -ExpectedPlan " + Quote(plan);
            }

            if (await RunLibraryToolAsync(PowerShellPath, arguments, cancellation) != 0 || !File.Exists(resultPath))
                throw new IOException("El detector no devolvió un resultado válido.");
            return SteamJson().Deserialize<ScanReport>(File.ReadAllText(resultPath));
        }
        finally
        {
            if (File.Exists(resultPath)) File.Delete(resultPath);
            if (File.Exists(selectionPath)) File.Delete(selectionPath);
        }
    }

    private static IEnumerable<string> SyncLines()
    {
        string path = Path.Combine(Home, "Galaxy-sincronizacion.json");
        if (!File.Exists(path))
        {
            yield return "Galaxy tiene una copia local del " + (String.IsNullOrEmpty(GalaxyDate) ? "origen aún sin comprobar" : GalaxyDate) + ".";
            yield break;
        }

        SyncReport report = SteamJson().Deserialize<SyncReport>(File.ReadAllText(path));
        if (report?.sources == null)
            yield break;

        yield return "Último intento en Galaxy " + LocalSyncTime(report.attemptUtc);
        foreach (var source in report.sources.OrderBy(pair => pair.Key))
        {
            if (!GalaxyNames.TryGetValue(source.Key, out string name))
                name = source.Key;
            SyncSource value = source.Value;
            string detail = value.status == "current" ? "actualizado" : value.status == "stale" ? "copia anterior" :
                value.status == "empty" ? "sin fichas" : "error";
            yield return name + " · " + detail + " · " + value.count + " fichas · último éxito " +
                LocalSyncTime(value.lastSuccessUtc) + (String.IsNullOrEmpty(value.message) ? "" : " · " + value.message);
        }
    }

    private static string LocalSyncTime(string value)
    {
        return DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var time)
            ? time.LocalDateTime.ToString("g", CultureInfo.CurrentCulture)
            : "sin registrar";
    }

    private static bool AddSteamFolder(IWin32Window owner)
    {
        using (var folder = new FolderBrowserDialog
        {
            Description = "Selecciona la carpeta de la biblioteca de Steam que contiene steamapps.",
            ShowNewFolderButton = false
        })
        {
            if (folder.ShowDialog(owner) != DialogResult.OK)
                return false;
            if (!Directory.Exists(Path.Combine(folder.SelectedPath, "steamapps")))
                throw new DirectoryNotFoundException("La carpeta elegida no contiene steamapps.");

            string[] previous = File.Exists(SteamFoldersPath)
                ? SteamJson().Deserialize<string[]>(File.ReadAllText(SteamFoldersPath))
                : Array.Empty<string>();
            string[] folders = previous.Concat(new[] { folder.SelectedPath })
                .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            WriteAtomic(SteamFoldersPath, SteamJson().Serialize(folders));
            return true;
        }
    }

    private static void ShowLibraryMaintenance(Form parent, IEnumerable<Entry> games, Action<Entry> openGame = null)
    {
        using (var dialog = new Form
        {
            Text = "Plataformas y detección",
            StartPosition = FormStartPosition.CenterParent,
            ClientSize = new Size(780, 560),
            MinimumSize = new Size(560, 460),
            BackColor = GSide,
            ForeColor = GInk,
            Font = Typeface(10f, FontStyle.Regular)
        })
        {
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(12) };
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 54));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 46));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var buttons = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = true };
            var changes = new CheckedListBox { Dock = DockStyle.Fill, CheckOnClick = true, AccessibleName = "Cambios detectados" };
            var details = new TextBox
            {
                Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both,
                WordWrap = false, AccessibleName = "Informe de plataformas"
            };
            var status = GLabel(catalogRecoveryMessage ?? "Selecciona Buscar instalaciones para previsualizar cambios.", 9f, GFog);
            status.Dock = DockStyle.Fill;
            status.AutoSize = true;
            layout.Controls.Add(buttons, 0, 0);
            layout.Controls.Add(changes, 0, 1);
            layout.Controls.Add(details, 0, 2);
            var footer = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, AutoSize = true };
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 115));
            var cancel = GButton("Cancelar");
            cancel.Dock = DockStyle.Fill;
            footer.Controls.Add(status, 0, 0);
            footer.Controls.Add(cancel, 1, 0);
            layout.Controls.Add(footer, 0, 3);
            dialog.Controls.Add(layout);

            Button AddButton(string label)
            {
                Button button = GButton(label);
                button.AutoSize = true;
                button.MinimumSize = new Size(118, 34);
                buttons.Controls.Add(button);
                return button;
            }

            var scan = AddButton("Buscar instalaciones");
            var apply = AddButton("Aplicar selección");
            var restore = AddButton("Deshacer último cambio");
            var folder = AddButton("Añadir biblioteca Steam");
            var galaxy = AddButton("Actualizar Galaxy");
            var steam = AddButton("Cuenta Steam");
            var history = AddButton("Historial de arranques");
            var editions = AddButton("Vincular ediciones");
            var portable = AddButton("Bibliotecas locales");
            var manual = AddButton("Añadir o editar juego");
            var metadata = AddButton("Editar metadatos");
            var transfer = AddButton("Transferir configuración");
            var quality = AddButton("Campos pendientes");
            var relationships = AddButton("Relaciones y duplicados");
            var batch = AddButton("Editar por lotes");
            var about = AddButton("Acerca de Arcade");
            var auxiliary = AddButton("Complementos y herramientas");
            var thumbnails = AddButton("Miniaturas");
            var update = AddButton("Instalar actualización");
            ScanReport preview = null;
            bool busy = false;
            Action requestCancel = null;
            cancel.Click += (_, _) =>
            {
                if (requestCancel == null) return;
                try
                {
                    requestCancel();
                    cancel.Enabled = false;
                    status.Text = "Cancelando…";
                }
                catch (Exception error) { status.Text = error.Message; }
            };

            void UpdateControls()
            {
                buttons.Enabled = !busy;
                changes.Enabled = !busy;
                apply.Enabled = !busy && preview?.changes?.Count > 0;
                cancel.Enabled = busy && requestCancel != null;
            }

            void ShowSync()
            {
                details.Lines = SyncLines().ToArray();
            }

            async Task Run(string message, Func<Task> work)
            {
                if (busy) return;
                busy = true;
                status.Text = message;
                UpdateControls();
                try { await work(); }
                catch (OperationCanceledException) { status.Text = "Operación cancelada. El catálogo no cambió."; }
                catch (Exception error) { status.Text = error.Message; }
                finally
                {
                    busy = false;
                    requestCancel = null;
                    if (!dialog.IsDisposed) UpdateControls();
                }
            }

            dialog.FormClosing += (_, e) => { if (busy) e.Cancel = true; };
            scan.Click += async (_, _) => await Run("Buscando instalaciones…", async () =>
            {
                preview = null;
                changes.Items.Clear();
                using (var cancellation = new CancellationTokenSource())
                {
                    requestCancel = cancellation.Cancel;
                    UpdateControls();
                    preview = await ScanLibraryAsync("-ScanOnly", cancellation: cancellation.Token);
                }
                foreach (ScanChange change in preview.changes ?? new List<ScanChange>())
                    changes.Items.Add(change, true);
                details.Lines = (preview.observations ?? new List<string>()).ToArray();
                status.Text = preview.message;
            });
            apply.Click += async (_, _) =>
            {
                string[] ids = changes.CheckedItems.Cast<ScanChange>().Select(change => change.id).ToArray();
                if (ids.Length == 0) return;
                await Run("Aplicando la selección…", async () =>
                {
                    ScanReport result = await ScanLibraryAsync("-Apply", preview.plan, ids);
                    preview = null;
                    changes.Items.Clear();
                    status.Text = result.message + " Los cambios se cargarán al cerrar este panel.";
                });
            };
            restore.Click += async (_, _) =>
            {
                if (MessageBox.Show(dialog, "¿Restaurar el catálogo anterior? El catálogo actual se conservará en otra copia.",
                    "Restaurar catálogo", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                    return;
                await Run("Restaurando el catálogo…", async () =>
                {
                    ScanReport result = await ScanLibraryAsync("-RestoreLast");
                    preview = null;
                    changes.Items.Clear();
                    status.Text = result.message + " Los cambios se cargarán al cerrar este panel.";
                });
            };
            folder.Click += async (_, _) => await Run("Configurando bibliotecas…", () =>
            {
                if (AddSteamFolder(dialog))
                {
                    preview = null;
                    changes.Items.Clear();
                    status.Text = "Biblioteca añadida. Puedes buscar instalaciones en la nueva ruta.";
                }
                else
                    status.Text = "La selección de carpeta se canceló.";
                return Task.CompletedTask;
            });
            galaxy.Click += async (_, _) => await Run("Leyendo bibliotecas de Galaxy…", async () =>
            {
                int code;
                string signal = Path.Combine(Path.GetTempPath(), "RuffyArcade-cancel-" + Guid.NewGuid().ToString("N"));
                requestCancel = () => File.WriteAllText(signal, "");
                UpdateControls();
                try
                {
                    code = await RunLibraryToolAsync("python.exe", "-I " + Quote(Path.Combine(Home, "Importar-Bibliotecas-Galaxy.py")) +
                        " --cancel-file " + Quote(signal));
                }
                finally
                {
                    if (File.Exists(signal)) File.Delete(signal);
                    ShowSync();
                }
                status.Text = code == 0 ? "Galaxy actualizado. Las fichas se cargarán al cerrar este panel." :
                    code == 2 ? "Sincronización parcial. Consulta el estado de cada plataforma." :
                    code == 3 ? "Actualización cancelada antes de guardar. Se conserva la última copia." :
                    "Galaxy no pudo actualizar las fichas. Se conserva la última copia.";
            });
            steam.Click += (_, _) => SteamDialog(dialog);
            editions.Click += (_, _) => ShowEditionLinks(dialog, games);
            portable.Click += (_, _) => ShowPortableLibraries(dialog, games);
            manual.Click += (_, _) => ShowManualGameEditor(dialog);
            metadata.Click += (_, _) => ShowManualMetadataEditor(dialog, games);
            transfer.Click += (_, _) => ShowSettingsTransfer(dialog);
            Action<Entry> openFromPanel = entry =>
            {
                if (entry == null || openGame == null) return;
                openGame(entry);
                dialog.Close();
            };
            quality.Click += (_, _) => openFromPanel(ShowCatalogQuality(dialog, games));
            relationships.Click += (_, _) => ShowGameRelationships(dialog, games, LegacyGameGroupId);
            batch.Click += (_, _) => ShowMetadataBatch(dialog, games);
            about.Click += (_, _) => ShowArcadeAbout(dialog);
            auxiliary.Click += (_, _) => ShowAuxiliaryContent(dialog, games, entry => ShowLaunchDiagnosis(dialog, entry));
            thumbnails.Click += (_, _) => ShowThumbnailOptions(dialog);
            update.Click += (_, _) => ShowArcadeUpdate(dialog);
            history.Click += (_, _) => ShowSessionHistory(dialog, games);

            try { ShowSync(); }
            catch (Exception error) { status.Text = error.Message; }
            UpdateControls();
            dialog.ShowDialog(parent);
            groupAliases = null;
        }
    }
}
