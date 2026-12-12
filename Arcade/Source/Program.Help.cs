using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows.Forms;

internal static class ArcadePrivateText
{
    private static readonly Regex Credentials = new Regex(
        @"(?i)\b(?:api[ _-]?key|x-webapi-key|token|password|contrase(?:ñ|n)a|secret|authorization)\b\s*[:=]\s*(?:bearer\s+)?(?:""[^""]*""|[^\s,;]+)|\b(?:bearer\s+[A-Za-z0-9._~+/-]+=*|[A-Fa-f0-9]{32})\b");
    private static readonly Regex WindowsPath = new Regex(@"(?i)(?:[A-Z]:[\\/]|\\\\)[^\r\n""]+");
    private static readonly Regex Email = new Regex(@"\b[A-Z0-9._%+\-]+@[A-Z0-9.\-]+\.[A-Z]{2,}\b", RegexOptions.IgnoreCase);

    internal static string Clean(string value) =>
        Email.Replace(WindowsPath.Replace(Credentials.Replace(DiagnosticCredentialText.Redact(value ?? ""), "[dato omitido]"),
            "[ruta omitida]"), "[correo omitido]");

    internal static void Verify()
    {
        const string secret = "deadbeefdeadbeefdeadbeefdeadbeef";
        string text = Clean("token=" + secret + "\r\nC:\\Users\\Nombre\\ficha\r\nprueba@example.test");
        if (text.Contains(secret) || text.Contains("Nombre") || text.Contains("example.test"))
            throw new InvalidOperationException("El diagnóstico conserva información privada.");
    }
}

internal partial class Program
{
    private sealed class ArcadeShellForm : Form
    {
        private readonly bool capture;
        public ArcadeShellForm(bool capture) { this.capture = capture; }
        protected override bool ShowWithoutActivation => capture || base.ShowWithoutActivation;

        internal event Action VolumeTopologyChanged;

        protected override void WndProc(ref Message message)
        {
            const int deviceChange = 0x0219;
            const int arrival = 0x8000;
            const int removal = 0x8004;
            const int volume = 2;
            const int volumeMessageSize = 20;
            if (message.Msg == deviceChange && VolumeTopologyChanged != null && message.LParam != IntPtr.Zero &&
                (message.WParam == new IntPtr(arrival) || message.WParam == new IntPtr(removal)) &&
                Marshal.ReadInt32(message.LParam) >= volumeMessageSize && Marshal.ReadInt32(message.LParam, sizeof(int)) == volume)
                VolumeTopologyChanged();

            base.WndProc(ref message);
        }
    }

    private static bool IsArcadeDemo => File.Exists(Path.Combine(Home, "Demo-Arcade.json"));
    private static string WelcomePath => Path.Combine(Home, "Primer-inicio.json");

    private static void ShowArcadeWelcome(Form parent, IEnumerable<Entry> games, Action openLibraries, Action<Entry> select)
    {
        Action next = null;
        using (Form dialog = BuildArcadeWelcome(games, openLibraries, select, action => next = action))
        {
            dialog.ShowDialog(parent);
            WriteAtomic(WelcomePath, "{\"version\":1}");
        }
        next?.Invoke();
    }

    private static Form BuildArcadeWelcome(IEnumerable<Entry> games, Action openLibraries,
        Action<Entry> select, Action<Action> choose)
    {
        Entry[] entries = games.ToArray();
        var dialog = new Form
        {
            Text = "Primer inicio de RuFFy Arcade", StartPosition = FormStartPosition.CenterParent,
            ClientSize = new Size(620, 280), MinimumSize = new Size(510, 250),
            BackColor = GSide, ForeColor = GInk, Font = Typeface(10f, FontStyle.Regular)
        };
        var body = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, Padding = new Padding(18), WrapContents = false };
        dialog.Controls.Add(body);
        var heading = GLabel("Empieza con tu biblioteca", 16f, GInk, true);
        heading.AutoSize = true;
        body.Controls.Add(heading);
        var details = GLabel(entries.Length == 0
            ? "Puedes empezar con una biblioteca vacía. Añade una carpeta local o importa una plataforma cuando quieras."
            : entries.Length + " fichas disponibles. Desde Gestionar plataformas puedes revisar las rutas y añadir bibliotecas.", 10f, GFog);
        details.MaximumSize = new Size(530, 0);
        details.AutoSize = true;
        body.Controls.Add(details);
        void Add(string title, Action run, bool enabled = true)
        {
            Button button = GButton(title);
            button.AutoSize = true;
            button.MinimumSize = new Size(245, 35);
            button.Enabled = enabled;
            button.Click += (_, _) => { choose(run); dialog.Close(); };
            body.Controls.Add(button);
        }
        Add("Elegir bibliotecas y comprobar rutas", openLibraries);
        Entry first = entries.FirstOrDefault(e => !IsAuxiliaryContent(e) && !e.hidden);
        Add("Abrir la primera ficha", () => select(first), first != null);
        Add("Terminar ahora", null);
        return dialog;
    }

    private static void ShowArcadeStatus(Form parent, IReadOnlyList<Entry> entries, IEnumerable<KeyValuePair<string, Action>> links)
    {
        using (var dialog = new Form
        {
            Text = "Estado y ayuda de Arcade", StartPosition = FormStartPosition.CenterParent,
            ClientSize = new Size(780, 510), MinimumSize = new Size(550, 385),
            BackColor = GSide, ForeColor = GInk, Font = Typeface(10f, FontStyle.Regular)
        })
        {
            Entry[] local = entries.Where(entry => !entry.ownedOnly && !IsAuxiliaryContent(entry)).ToArray();
            string[] status = local.Select(Reason).ToArray();
            string copies = Path.Combine(Home, "Catalogo.json");
            var lines = new List<string>(ArcadeDeployment.Describe(Home, Application.ExecutablePath))
            {
                "",
                "Biblioteca · " + entries.Count + " fichas",
                "Rutas comprobadas · " + status.Count(x => x.Length == 0),
                "Rutas por revisar · " + status.Count(x => x.Length != 0),
                "Respaldo de catálogo · " + Directory.EnumerateFiles(Path.GetDirectoryName(copies), "Catalogo.backup-*.json").Count()
            };
            if (catalogRecoveryMessage != null) lines.Add(catalogRecoveryMessage);
            foreach (string file in LibraryUserState.RecoveredFiles())
                lines.Add("Recuperación de ajustes · " + file);
            try { lines.AddRange(SyncLines()); }
            catch (Exception error) { lines.Add("Sincronización · " + ArcadePrivateText.Clean(error.Message)); }
            var detail = new TextBox
            {
                Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both,
                WordWrap = false, Lines = lines.ToArray(), AccessibleName = "Informe del estado local"
            };
            var actions = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(8) };
            Action followup = null;
            foreach (var link in links.Concat(new[] { new KeyValuePair<string, Action>("Preparar incidencia", () => ShowArcadeIncident(parent)) }))
            {
                var button = GButton(link.Key);
                button.AutoSize = true;
                button.MinimumSize = new Size(140, 34);
                button.Click += (_, _) => { followup = link.Value; dialog.Close(); };
                actions.Controls.Add(button);
            }
            dialog.Controls.Add(detail);
            dialog.Controls.Add(actions);
            dialog.ShowDialog(parent);
            followup?.Invoke();
        }
    }

    private static void ShowArcadeIncident(Form parent)
    {
        using (var dialog = new Form
        {
            Text = "Preparar incidencia local", StartPosition = FormStartPosition.CenterParent,
            ClientSize = new Size(660, 435), MinimumSize = new Size(520, 360),
            BackColor = GSide, ForeColor = GInk, Font = Typeface(10f, FontStyle.Regular)
        })
        {
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 6, Padding = new Padding(12) };
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 25));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 25));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var steps = new TextBox { Dock = DockStyle.Fill, Multiline = true, AccessibleName = "Pasos para reproducir" };
            var result = new TextBox { Dock = DockStyle.Fill, Multiline = true, AccessibleName = "Resultado y resultado esperado" };
            var preview = new TextBox
            {
                Dock = DockStyle.Fill, ReadOnly = true, Multiline = true, ScrollBars = ScrollBars.Vertical,
                AccessibleName = "Vista previa de la incidencia"
            };
            layout.Controls.Add(GLabel("Pasos para reproducir", 9f, GInk), 0, 0);
            layout.Controls.Add(steps, 0, 1);
            layout.Controls.Add(GLabel("Qué ocurrió y qué esperabas", 9f, GInk), 0, 2);
            layout.Controls.Add(result, 0, 3);
            layout.Controls.Add(preview, 0, 4);
            var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
            layout.Controls.Add(actions, 0, 5);
            var review = GButton("Previsualizar");
            var copy = GButton("Copiar resumen");
            copy.Enabled = false;
            steps.TextChanged += (_, _) => copy.Enabled = false;
            result.TextChanged += (_, _) => copy.Enabled = false;
            review.Click += (_, _) =>
            {
                preview.Text = "RuFFy Arcade " + typeof(Program).Assembly.GetName().Version + Environment.NewLine +
                    "Pasos" + Environment.NewLine + ArcadePrivateText.Clean(steps.Text) + Environment.NewLine +
                    "Resultado" + Environment.NewLine + ArcadePrivateText.Clean(result.Text);
                copy.Enabled = true;
            };
            copy.Click += (_, _) =>
            {
                try { Clipboard.SetText(preview.Text); }
                catch (Exception error) { MessageBox.Show(dialog, ArcadePrivateText.Clean(error.Message)); }
            };
            foreach (Button button in new[] { review, copy })
            {
                button.AutoSize = true;
                button.MinimumSize = new Size(130, 32);
                actions.Controls.Add(button);
            }
            dialog.Controls.Add(layout);
            dialog.ShowDialog(parent);
        }
    }
}
