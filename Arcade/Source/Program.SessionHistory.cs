using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

internal sealed class SessionHistoryRow
{
    internal Guid? Id;
    internal string EditionId;
    internal string Title;
    internal string Source;
    internal DateTimeOffset Started;
    internal DateTimeOffset LastEvent;
    internal LaunchOutcome Outcome;
    internal bool Observed;
    internal long? DurationMilliseconds;
    internal int? ExitCode;
    internal int? ProcessId;
    internal DateTimeOffset? ProcessStarted;

    internal string State
    {
        get
        {
            switch (Outcome)
            {
                case LaunchOutcome.Requested: return "Solicitud registrada";
                case LaunchOutcome.Confirmed: return "Proceso detectado";
                case LaunchOutcome.Closed: return ExitCode == 0 ? "Cierre normal" : "Cierre con código";
                case LaunchOutcome.AwaitingProcess: return "En observación";
                case LaunchOutcome.Unobserved: return "Sin confirmación";
                case LaunchOutcome.EarlyExit: return "Cierre temprano";
                case LaunchOutcome.Failed: return "Fallo de arranque";
                default: return "Estado anterior";
            }
        }
    }

    internal bool Failed => Outcome == LaunchOutcome.Failed || Outcome == LaunchOutcome.EarlyExit;
    internal string Duration => DurationMilliseconds.HasValue
        ? TimeSpan.FromTicks(DurationMilliseconds.Value * TimeSpan.TicksPerMillisecond).ToString("g", CultureInfo.CurrentCulture)
        : "—";

    internal Process TryGetRunningProcess()
    {
        if (Outcome != LaunchOutcome.Confirmed || !ProcessId.HasValue || !ProcessStarted.HasValue)
            return null;

        Process process = null;
        try
        {
            process = Process.GetProcessById(ProcessId.Value);
            if (!process.HasExited && process.StartTime.ToUniversalTime() == ProcessStarted.Value.UtcDateTime)
                return process;
        }
        catch (ArgumentException) { }
        catch (InvalidOperationException) { }
        catch (System.ComponentModel.Win32Exception) { }

        process?.Dispose();
        return null;
    }
}

internal sealed class RecentSessionInfo
{
    internal Entry Edition { get; }
    internal DateTimeOffset StartedUtc { get; }
    internal long? ObservedDurationMilliseconds { get; }

    internal RecentSessionInfo(Entry edition, SessionHistoryRow session)
    {
        Edition = edition;
        StartedUtc = (session.ProcessStarted ?? session.Started).ToUniversalTime();
        ObservedDurationMilliseconds = session.DurationMilliseconds;
    }
}

internal static class SessionHistoryReader
{
    private static readonly HashSet<string> Platforms = new HashSet<string>(StringComparer.Ordinal)
    {
        "Steam", "GOG", "Xbox / Microsoft", "Epic Games", "EA app", "Ubisoft Connect", "PlayStation", "Emuladores", "Local y ports"
    };

    internal static IReadOnlyList<SessionHistoryRow> Read(string path, IReadOnlyDictionary<string, string> legacySources)
    {
        var sessions = new Dictionary<Guid, SessionHistoryRow>();
        var legacy = new List<SessionHistoryRow>();
        try
        {
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    string[] columns = line.Split('\t');
                    if (columns.Length < 4 || !ReadTime(columns[0], out DateTimeOffset time) ||
                        !Enum.TryParse(columns[2], out LaunchOutcome outcome) || !Enum.IsDefined(typeof(LaunchOutcome), outcome))
                        continue;

                    if (columns.Length < 9 || !Guid.TryParseExact(columns[4], "N", out Guid sessionId))
                    {
                        legacy.Add(new SessionHistoryRow
                        {
                            Title = columns[1], Source = "Sin identificar", Started = time, LastEvent = time,
                            Outcome = outcome, Observed = outcome == LaunchOutcome.Confirmed
                        });
                        continue;
                    }

                    if (!sessions.TryGetValue(sessionId, out SessionHistoryRow session))
                    {
                        string source = columns.Length > 9 ? columns[9] : null;
                        if (!Platforms.Contains(source) && legacySources != null)
                            legacySources.TryGetValue(columns[5], out source);

                        session = new SessionHistoryRow
                        {
                            Id = sessionId, EditionId = columns[5], Title = columns[1], Started = time,
                            Source = Platforms.Contains(source) ? source : "Sin identificar"
                        };
                        sessions[sessionId] = session;
                    }
                    session.LastEvent = time;
                    if (outcome == LaunchOutcome.Duration)
                    {
                        if (Int64.TryParse(columns[6], NumberStyles.None, CultureInfo.InvariantCulture, out long elapsed) &&
                            elapsed >= 0 && elapsed <= Int64.MaxValue / TimeSpan.TicksPerMillisecond)
                            session.DurationMilliseconds = elapsed;
                    }
                    else
                    {
                        session.Outcome = outcome;
                        if (outcome == LaunchOutcome.Confirmed)
                        {
                            session.Observed = true;
                            if (Int32.TryParse(columns[7], NumberStyles.None, CultureInfo.InvariantCulture, out int pid) && pid > 0)
                                session.ProcessId = pid;
                            if (columns.Length > 10 && ReadTime(columns[10], out DateTimeOffset processStart))
                                session.ProcessStarted = processStart;
                        }
                        if (Int32.TryParse(columns[8], NumberStyles.Integer, CultureInfo.InvariantCulture, out int code))
                            session.ExitCode = code;
                    }
                }
            }
        }
        catch (FileNotFoundException) { }
        catch (DirectoryNotFoundException) { }

        return sessions.Values.Concat(legacy).OrderByDescending(entry => entry.Started).ToArray();
    }

    internal static IReadOnlyList<RecentSessionInfo> LatestObservedEditions(
        IEnumerable<SessionHistoryRow> sessions, IEnumerable<Entry> games, Func<Entry, string> groupIdentity, int limit)
    {
        var entries = games.ToDictionary(game => game.id, StringComparer.OrdinalIgnoreCase);
        var groups = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var matches = new List<RecentSessionInfo>();
        if (limit <= 0)
            return matches;

        foreach (SessionHistoryRow session in sessions.Where(item => item.Observed && !item.Failed && item.EditionId != null)
            .OrderByDescending(item => item.ProcessStarted ?? item.Started))
        {
            if (entries.TryGetValue(session.EditionId, out Entry edition) && groups.Add(groupIdentity(edition)))
            {
                matches.Add(new RecentSessionInfo(edition, session));
                if (matches.Count == limit)
                    break;
            }
        }
        return matches;
    }

    internal static string Diagnostic(SessionHistoryRow session, Version appVersion, SessionDurationValue duration = null)
    {
        var lines = new List<string>
        {
            "RuFFy Arcade " + appVersion,
            "Sesión: " + (session.Id?.ToString("N") ?? "formato anterior"),
            "Inicio UTC: " + session.Started.ToUniversalTime().ToString("o", CultureInfo.InvariantCulture),
            "Último cambio UTC: " + session.LastEvent.ToUniversalTime().ToString("o", CultureInfo.InvariantCulture),
            "Plataforma: " + (Platforms.Contains(session.Source) ? session.Source : "Sin identificar"),
            "Estado: " + session.Outcome
        };
        if (session.ExitCode.HasValue)
            lines.Add("Código del sistema: " + session.ExitCode.Value.ToString(CultureInfo.InvariantCulture));
        duration ??= SessionDurationStore.Effective(session, null);
        if (duration != null)
        {
            lines.Add("Duración (ms): " + duration.Milliseconds.ToString(CultureInfo.InvariantCulture));
            lines.Add("Origen de la duración: " + duration.Label);
        }
        return String.Join(Environment.NewLine, lines);
    }

    private static bool ReadTime(string text, out DateTimeOffset value) =>
        DateTimeOffset.TryParseExact(text, "o", CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal, out value);
}

internal partial class Program
{
    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr window);

    [DllImport("user32.dll")]
    private static extern bool ShowWindowAsync(IntPtr window, int command);

    [DllImport("user32.dll")]
    private static extern bool IsIconic(IntPtr window);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowFlash
    {
        internal uint Size;
        internal IntPtr Window;
        internal uint Flags;
        internal uint Count;
        internal uint Interval;
    }

    [DllImport("user32.dll")]
    private static extern bool FlashWindowEx(ref WindowFlash window);

    private static bool WindowBelongsToProcess(IntPtr window, int pid) =>
        window != IntPtr.Zero && pid > 0 && GetWindowThreadProcessId(window, out uint owner) != 0 && owner == (uint)pid;

    private static void RequestWindowAttention(IntPtr window)
    {
        var flash = new WindowFlash
        {
            Size = (uint)Marshal.SizeOf<WindowFlash>(), Window = window, Flags = 2, Count = 3
        };
        FlashWindowEx(ref flash);
    }

    [DllImport("user32.dll")]
    private static extern bool IsWindowEnabled(IntPtr window);

    private static bool TryReturnToArcade(Form window, Func<IntPtr> foreground = null,
        Func<IntPtr, bool> activate = null, Action<IntPtr> attention = null)
    {
        if (window.IsDisposed || !window.Visible || !window.IsHandleCreated || window.Modal || !window.Enabled)
            return false;
        IntPtr handle = window.Handle;
        if (!IsWindowEnabled(handle)) return false;

        bool minimized = window.WindowState == FormWindowState.Minimized;
        bool alreadyActive = (foreground ?? GetForegroundWindow)() == handle;
        if (alreadyActive && !minimized) return false;
        if (!alreadyActive && !(activate ?? SetForegroundWindow)(handle))
        {
            (attention ?? RequestWindowAttention)(handle);
            return false;
        }

        if (minimized) window.WindowState = FormWindowState.Normal;
        return true;
    }

    private static IReadOnlyList<RecentSessionInfo> RecentSessionEditions(IEnumerable<Entry> games, int limit = 50)
    {
        var sessions = SessionHistoryReader.Read(Path.Combine(Home, "Historial-arranques.tsv"), null);
        return SessionHistoryReader.LatestObservedEditions(sessions, games, GameGroupId, limit);
    }

    private static void ShowSessionHistory(Form parent, IEnumerable<Entry> games)
    {
        string path = Path.Combine(Home, "Historial-arranques.tsv");
        string durationPath = Path.Combine(Home, "Duraciones-sesiones.json");
        var durationStore = new SessionDurationStore(durationPath);
        var editions = games.GroupBy(game => game.id, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);
        var sources = editions.ToDictionary(pair => pair.Key, pair => Source(pair.Value), StringComparer.OrdinalIgnoreCase);

        using (var dialog = new Form
        {
            Text = "Historial de sesiones",
            ClientSize = new Size(910, 520),
            MinimumSize = new Size(550, 385),
            StartPosition = FormStartPosition.CenterParent,
            Font = Typeface(10f, FontStyle.Regular),
            AutoScaleMode = AutoScaleMode.Dpi,
            BackColor = GSide,
            ForeColor = GInk
        })
        using (var timer = new Timer { Interval = 2000 })
        {
            var filters = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(6) };
            var actions = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(6) };
            var title = new TextBox { Width = 165, AccessibleName = "Buscar por título" };
            var source = new ComboBox { Width = 140, DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Filtrar por plataforma" };
            var outcome = new ComboBox { Width = 149, DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Filtrar por resultado" };
            var from = new DateTimePicker { Width = 121, Format = DateTimePickerFormat.Short, ShowCheckBox = true, Checked = false, AccessibleName = "Fecha inicial" };
            var to = new DateTimePicker { Width = 121, Format = DateTimePickerFormat.Short, ShowCheckBox = true, Checked = false, AccessibleName = "Fecha final" };
            var list = new ListView
            {
                Dock = DockStyle.Fill, View = System.Windows.Forms.View.Details, FullRowSelect = true,
                MultiSelect = false, HideSelection = false, AccessibleName = "Sesiones registradas"
            };
            var status = GLabel("", 9f, GFog);
            status.AutoSize = true;
            foreach (var column in new[] { ("Fecha", 147), ("Juego", 185), ("Plataforma", 128), ("Resultado", 130),
                ("Duración", 100), ("Origen", 150), ("Edición", 160) })
                list.Columns.Add(column.Item1, column.Item2);

            Label FilterLabel(string text)
            {
                Label label = GLabel(text, 9f, GInk);
                label.AutoSize = true;
                label.Margin = new Padding(4, 6, 2, 0);
                return label;
            }
            filters.Controls.AddRange(new Control[]
            {
                FilterLabel("Juego"), title, source, outcome, FilterLabel("Desde"), from, FilterLabel("Hasta"), to
            });
            outcome.Items.AddRange(new object[] { "Todos los resultados", "Sesiones detectadas", "Arranques fallidos", "Sin proceso confirmado", "Solo activas" });
            outcome.SelectedIndex = 0;
            source.Items.Add("Todas las plataformas");
            source.SelectedIndex = 0;

            Button copy = GButton("Copiar diagnóstico");
            Button focus = GButton("Volver al juego");
            Button refresh = GButton("Actualizar");
            Button durationEdit = GButton("Ajustar duración");
            Button durationImport = GButton("Importar tiempos");
            Button durationTemplate = GButton("Plantilla de tiempo");
            foreach (Button button in new[] { copy, focus, refresh, durationEdit, durationImport, durationTemplate })
            {
                button.AutoSize = true;
                button.MinimumSize = new Size(119, 32);
                actions.Controls.Add(button);
            }
            actions.Controls.Add(status);

            dialog.Controls.Add(list);
            dialog.Controls.Add(actions);
            dialog.Controls.Add(filters);
            IReadOnlyList<SessionHistoryRow> rows = Array.Empty<SessionHistoryRow>();
            DateTime observedWrite = DateTime.MinValue;
            long observedSize = -1;
            DateTime durationWrite = DateTime.MinValue;
            long durationSize = -1;
            IReadOnlyDictionary<string, SessionDurationStore.Adjustment> adjustments =
                new Dictionary<string, SessionDurationStore.Adjustment>();
            SessionHistoryRow Selected() => list.SelectedItems.Count == 0 ? null : list.SelectedItems[0].Tag as SessionHistoryRow;
            SessionDurationValue Effective(SessionHistoryRow row) => SessionDurationStore.Effective(row, adjustments);
            HashSet<Guid> LatestIds() => new HashSet<Guid>(SessionHistoryReader.Read(path, sources)
                .Where(row => row.Id.HasValue).Select(row => row.Id.Value));

            void UpdateActions()
            {
                SessionHistoryRow row = Selected();
                copy.Enabled = row != null;
                durationTemplate.Enabled = durationEdit.Enabled = row?.Id.HasValue == true;
                using (Process running = row?.TryGetRunningProcess())
                    focus.Enabled = GetSessionWindow(running) != IntPtr.Zero;
                foreach (ListViewItem item in list.Items)
                {
                    if (!(item.Tag is SessionHistoryRow candidate) || candidate.Outcome != LaunchOutcome.Confirmed ||
                        !candidate.ProcessStarted.HasValue)
                        continue;
                    using (Process running = candidate.TryGetRunningProcess())
                    {
                        item.SubItems[3].Text = running == null ? "Sin cierre registrado" : "Activa";
                        SessionDurationValue duration = Effective(candidate);
                        TimeSpan elapsed = DateTimeOffset.UtcNow - candidate.ProcessStarted.Value;
                        item.SubItems[4].Text = running != null
                            ? (elapsed < TimeSpan.Zero ? TimeSpan.Zero : elapsed).ToString("g", CultureInfo.CurrentCulture)
                            : duration?.Display ?? "—";
                        item.SubItems[5].Text = running == null ? duration?.Label ?? "—" : "En curso";
                    }
                }
            }

            void Render()
            {
                SessionHistoryRow selected = Selected();
                string selectedSource = source.SelectedIndex <= 0 ? null : source.SelectedItem as string;
                string query = title.Text.Trim();
                list.BeginUpdate();
                try
                {
                    list.Items.Clear();
                    foreach (SessionHistoryRow row in rows)
                    {
                        DateTime date = row.Started.LocalDateTime.Date;
                        if (query.Length > 0 && row.Title.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) < 0 ||
                            selectedSource != null && !String.Equals(row.Source, selectedSource, StringComparison.Ordinal) ||
                            from.Checked && date < from.Value.Date || to.Checked && date > to.Value.Date ||
                            outcome.SelectedIndex == 1 && (!row.Observed || row.Failed) ||
                            outcome.SelectedIndex == 2 && !row.Failed ||
                            outcome.SelectedIndex == 3 && (row.Failed || row.Observed))
                            continue;
                        if (outcome.SelectedIndex == 4)
                        {
                            using Process running = row.TryGetRunningProcess();
                            if (running == null) continue;
                        }

                        SessionDurationValue effective = Effective(row);
                        editions.TryGetValue(row.EditionId ?? "", out Entry edition);
                        var item = new ListViewItem(new[] { row.Started.LocalDateTime.ToString("g"), row.Title, row.Source,
                            row.State, effective?.Display ?? "—", effective?.Label ?? "—",
                            DiagnosticCredentialText.Redact(edition?.engine ?? row.EditionId ?? "") })
                        {
                            Tag = row
                        };
                        list.Items.Add(item);
                        if (row.Id.HasValue && row.Id == selected?.Id ||
                            selected != null && !row.Id.HasValue && selected.Started == row.Started && selected.Title == row.Title)
                            item.Selected = true;
                    }
                    status.Text = list.Items.Count + " sesiones o registros";
                }
                finally
                {
                    list.EndUpdate();
                }
                UpdateActions();
            }

            void Load(bool force)
            {
                try
                {
                    var file = new FileInfo(path);
                    long length = file.Exists ? file.Length : 0;
                    DateTime written = file.Exists ? file.LastWriteTimeUtc : DateTime.MinValue;
                    var durationFile = new FileInfo(durationPath);
                    long currentSize = durationFile.Exists ? durationFile.Length : 0;
                    DateTime currentWrite = durationFile.Exists ? durationFile.LastWriteTimeUtc : DateTime.MinValue;
                    if (!force && observedSize == length && observedWrite == written &&
                        durationSize == currentSize && durationWrite == currentWrite)
                    {
                        if (outcome.SelectedIndex == 4) Render();
                        else UpdateActions();
                        return;
                    }

                    rows = SessionHistoryReader.Read(path, sources);
                    try { adjustments = durationStore.Read(); }
                    catch (Exception error) when (error is InvalidOperationException || error is ArgumentException ||
                        error is IOException || error is UnauthorizedAccessException)
                    {
                        adjustments = new Dictionary<string, SessionDurationStore.Adjustment>();
                    }
                    observedSize = length;
                    observedWrite = written;
                    durationSize = currentSize;
                    durationWrite = currentWrite;
                    string previous = source.SelectedItem as string;
                    source.BeginUpdate();
                    source.Items.Clear();
                    source.Items.Add("Todas las plataformas");
                    source.Items.AddRange(rows.Select(row => row.Source).Distinct(StringComparer.Ordinal).OrderBy(value => value).ToArray());
                    source.SelectedIndex = Math.Max(0, previous == null ? 0 : source.Items.IndexOf(previous));
                    source.EndUpdate();
                    Render();
                }
                catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
                {
                    status.Text = "No se pudo leer el historial.";
                }
            }

            title.TextChanged += (_, __) => Render();
            source.SelectedIndexChanged += (_, __) => Render();
            outcome.SelectedIndexChanged += (_, __) => Render();
            from.ValueChanged += (_, __) => Render();
            to.ValueChanged += (_, __) => Render();
            list.SelectedIndexChanged += (_, __) => UpdateActions();
            timer.Tick += (_, __) => Load(false);
            refresh.Click += (_, __) => Load(true);
            copy.Click += (_, __) =>
            {
                var current = Selected();
                if (current == null)
                    return;
                try
                {
                    Clipboard.SetText(SessionHistoryReader.Diagnostic(current, typeof(Program).Assembly.GetName().Version, Effective(current)));
                    status.Text = "Diagnóstico copiado.";
                }
                catch (ExternalException)
                {
                    status.Text = "El portapapeles no está disponible.";
                }
            };
            durationEdit.Click += (_, __) =>
            {
                var row = Selected();
                if (!(row?.Id is Guid id)) return;
                try
                {
                    if (!ShowSessionDurationEdit(dialog, Effective(row), adjustments.TryGetValue(id.ToString("N"),
                        out SessionDurationStore.Adjustment item) && item?.ManualMs != null, out long? duration)) return;
                    durationStore.UpdateManual(id, duration, LatestIds());
                    Load(true);
                    status.Text = duration.HasValue ? "Ajuste guardado." : "Ajuste manual retirado.";
                }
                catch (Exception error) { status.Text = DiagnosticCredentialText.Redact(error.Message); }
            };
            durationImport.Click += (_, __) =>
            {
                using var picker = new OpenFileDialog { Filter = "Tiempos de sesión (*.json)|*.json", CheckFileExists = true };
                if (picker.ShowDialog(dialog) != DialogResult.OK) return;
                try
                {
                    if (new FileInfo(picker.FileName).Length > 4000000)
                        throw new InvalidDataException("El archivo supera el límite de importación.");
                    var imported = SessionDurationStore.ReadImport(File.ReadAllText(picker.FileName), LatestIds());
                    string message = "Se aplicarán tiempos a " + imported.Count + " sesiones. Las duraciones manuales y observadas conservan prioridad.";
                    if (MessageBox.Show(dialog, message, "Confirmar importación", MessageBoxButtons.OKCancel) != DialogResult.OK) return;
                    durationStore.ApplyImport(imported, LatestIds());
                    Load(true);
                    status.Text = imported.Count + " tiempos importados.";
                }
                catch (Exception error) { status.Text = DiagnosticCredentialText.Redact(error.Message); }
            };
            durationTemplate.Click += (_, __) =>
            {
                var row = Selected();
                if (!(row?.Id is Guid id)) return;
                using var picker = new SaveFileDialog { Filter = "Tiempos de sesión (*.json)|*.json", FileName = "Tiempos-Arcade.json", OverwritePrompt = true };
                if (picker.ShowDialog(dialog) != DialogResult.OK) return;
                try
                {
                    WriteAtomic(picker.FileName, SteamJson().Serialize(new SessionDurationStore.Import
                    {
                        Version = 1,
                        Sessions = new[] { new SessionDurationStore.ImportRow
                        {
                            Session = id.ToString("N"),
                            DurationMs = Effective(row)?.Milliseconds ?? 0L
                        } }
                    }));
                    status.Text = "Plantilla guardada. DurationMs se expresa en milisegundos.";
                }
                catch (Exception error) { status.Text = DiagnosticCredentialText.Redact(error.Message); }
            };
            focus.Click += (_, __) =>
            {
                using (Process running = Selected()?.TryGetRunningProcess())
                {
                    IntPtr window = GetSessionWindow(running);
                    if (window == IntPtr.Zero)
                    {
                        status.Text = "El proceso ya no tiene una ventana disponible.";
                        return;
                    }
                    const int restore = 9;
                    if (IsIconic(window))
                        ShowWindowAsync(window, restore);
                    if (GetSessionWindow(running) != window)
                    {
                        status.Text = "La ventana del proceso cambió. Vuelve a seleccionar la sesión.";
                        return;
                    }
                    if (SetForegroundWindow(window))
                        status.Text = "Ventana del juego activada.";
                    else
                    {
                        RequestWindowAttention(window);
                        status.Text = "Selecciona la ventana del juego desde la barra de tareas.";
                    }
                }
            };
            Load(true);
            timer.Start();
            dialog.ShowDialog(parent);
        }
    }

    private static bool ShowSessionDurationEdit(Form parent, SessionDurationValue current, bool hasManual, out long? duration)
    {
        using var dialog = new Form
        {
            Text = "Ajustar duración de la sesión", ClientSize = new Size(420, 160),
            MinimumSize = new Size(395, 180), StartPosition = FormStartPosition.CenterParent,
            AutoScaleMode = AutoScaleMode.Dpi, BackColor = GSide, ForeColor = GInk
        };
        var layout = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(12) };
        var label = GLabel("Duración en minutos · " + (current?.Label ?? "Sin dato anterior"), 10f, GInk);
        label.AutoSize = true;
        var minutes = new NumericUpDown
        {
            DecimalPlaces = 3, Maximum = SessionDurationStore.MaximumMilliseconds / 60000m,
            Value = (current?.Milliseconds ?? 0L) / 60000m, Width = 145, AccessibleName = "Duración de la sesión en minutos"
        };
        var actions = new FlowLayoutPanel { AutoSize = true };
        Button apply = GButton("Guardar ajuste", true);
        Button reset = GButton("Quitar ajuste");
        apply.AutoSize = reset.AutoSize = true;
        apply.MinimumSize = reset.MinimumSize = new Size(135, 32);
        reset.Enabled = hasManual;
        long? result = null;
        apply.Click += (_, _) =>
        {
            result = Decimal.ToInt64(Decimal.Round(minutes.Value * 60000m));
            dialog.DialogResult = DialogResult.OK;
        };
        reset.Click += (_, _) => { dialog.DialogResult = DialogResult.OK; };
        actions.Controls.AddRange(new Control[] { apply, reset });
        layout.Controls.AddRange(new Control[] { label, minutes, actions });
        dialog.Controls.Add(layout);
        dialog.AcceptButton = apply;
        bool confirmed = dialog.ShowDialog(parent) == DialogResult.OK;
        duration = result;
        return confirmed;
    }

    private static IntPtr GetSessionWindow(Process running)
    {
        try
        {
            if (running == null) return IntPtr.Zero;
            running.Refresh();
            if (running.HasExited) return IntPtr.Zero;
            IntPtr window = running.MainWindowHandle;
            return WindowBelongsToProcess(window, running.Id) ? window : IntPtr.Zero;
        }
        catch (InvalidOperationException) { return IntPtr.Zero; }
        catch (System.ComponentModel.Win32Exception) { return IntPtr.Zero; }
    }

    private static void VerifySessionWindowIdentity()
    {
        using var control = new Panel();
        using Process process = Process.GetCurrentProcess();
        if (!WindowBelongsToProcess(control.Handle, process.Id) ||
            WindowBelongsToProcess(control.Handle, -1) || WindowBelongsToProcess(IntPtr.Zero, process.Id))
            throw new InvalidOperationException("La comprobación de propiedad de una ventana no fue correcta.");

        var row = new SessionHistoryRow
        {
            Outcome = LaunchOutcome.Confirmed, ProcessId = process.Id,
            ProcessStarted = process.StartTime.ToUniversalTime()
        };
        using (Process running = row.TryGetRunningProcess())
            if (running?.Id != process.Id)
                throw new InvalidOperationException("La sesión activa no encontró el proceso con la hora de inicio verificada.");
        row.ProcessStarted = row.ProcessStarted.Value.AddSeconds(-1);
        using (Process other = row.TryGetRunningProcess())
            if (other != null)
                throw new InvalidOperationException("La sesión aceptó un PID con una hora de inicio diferente.");
    }
}
