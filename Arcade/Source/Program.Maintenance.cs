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

    private sealed class ScanProgress
    {
        public string phase { get; set; }
        public int completed { get; set; }
        public int total { get; set; }
        public int proposals { get; set; }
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
        public int? changes { get; set; }
        public bool reused { get; set; }
        public Dictionary<string, SyncSource> sources { get; set; }
    }

    private sealed class SyncSource
    {
        public string status { get; set; }
        public int count { get; set; }
        public string lastSuccessUtc { get; set; }
        public string message { get; set; }
        public int? changes { get; set; }
    }

    private sealed class SyncProgress
    {
        public string phase { get; set; }
        public string source { get; set; }
        public string[] completed { get; set; }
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
        CancellationToken cancellation = default, string progress = null)
    {
        string prefix = Path.Combine(Path.GetTempPath(), "RuffyArcade-" + Guid.NewGuid().ToString("N"));
        string resultPath = prefix + "-result.json";
        string selectionPath = prefix + "-selection.json";
        string scanner = Path.Combine(Home, "Detectar-Juegos.ps1");
        string arguments = "-NoLogo -NoProfile -NonInteractive -File " + Quote(scanner) +
            " " + action + " -ResultFile " + Quote(resultPath);
        if (File.Exists(SteamFoldersPath))
            arguments += " -SteamLibraryFile " + Quote(SteamFoldersPath);
        if (progress != null)
            arguments += " -ProgressFile " + Quote(progress);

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
        if (report.changes.HasValue)
            yield return report.reused ? "Se reutilizó el catálogo local. Cambios: " + report.changes :
                "Cambios en la biblioteca: " + report.changes;
        foreach (var source in report.sources.OrderBy(pair => pair.Key))
        {
            if (!GalaxyNames.TryGetValue(source.Key, out string name))
                name = source.Key;
            SyncSource value = source.Value;
            string detail = value.status == "current" ? "actualizado" : value.status == "stale" ? "copia anterior" :
                value.status == "empty" ? "sin fichas" : "error";
            if (value.changes.HasValue) detail += " · " + value.changes + " cambios";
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

    private enum ArcadeSettingsPage { Detection, Libraries, Catalog, System, Controls }

    private static void ShowLibraryMaintenance(Form parent, IEnumerable<Entry> games, Action<Entry> openGame = null,
        ArcadeSettingsPage initialPage = ArcadeSettingsPage.Detection, Action<Form> configureGamepad = null,
        Action<Form> configureAccessibility = null)
    {
        using Form dialog = CreateLibraryMaintenance(parent, games, openGame, initialPage, configureGamepad, configureAccessibility);
        try { dialog.ShowDialog(parent); }
        finally { groupAliases = null; }
    }

    private static Form CreateLibraryMaintenance(Form parent, IEnumerable<Entry> games, Action<Entry> openGame,
        ArcadeSettingsPage initialPage = ArcadeSettingsPage.Detection, Action<Form> configureGamepad = null,
        Action<Form> configureAccessibility = null)
    {
        var dialog = new Form
        {
            Text = "Configuración avanzada",
            StartPosition = FormStartPosition.Manual,
            ClientSize = new Size(700, 500),
            AutoScaleDimensions = new SizeF(96, 96),
            AutoScaleMode = AutoScaleMode.Dpi,
            ShowInTaskbar = false,
            BackColor = GSide,
            ForeColor = GInk,
            Font = Typeface(10f, FontStyle.Regular)
        };
        Icon icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        dialog.Icon = icon;
        dialog.HandleCreated += (_, _) => StyleArcadeWindow(dialog);
        dialog.Disposed += (_, _) => icon?.Dispose();
        dialog.Load += (_, _) =>
        {
            Rectangle work = Screen.FromControl(parent).WorkingArea;
            dialog.MinimumSize = new Size(Math.Min(Px(440, Dpi(dialog)), work.Width), Math.Min(Px(320, Dpi(dialog)), work.Height));
            dialog.Size = new Size(Math.Min(dialog.Width, work.Width), Math.Min(dialog.Height, work.Height));
            dialog.Location = new Point(
                Math.Max(work.Left, Math.Min(work.Right - dialog.Width, parent.Left + (parent.Width - dialog.Width) / 2)),
                Math.Max(work.Top, Math.Min(work.Bottom - dialog.Height, parent.Top + (parent.Height - dialog.Height) / 2)));
        };
        try
        {
            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(14)
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 43));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 51));
            var title = GLabel("Configuración avanzada", 19f, GInk, bold: true);
            title.AutoSize = true;
            title.Margin = new Padding(2, 0, 0, 10);
            layout.Controls.Add(title, 0, 0);

            var navigation = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 5, RowCount = 1, Margin = Padding.Empty };
            var content = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 8, 0, 8) };
            layout.Controls.Add(navigation, 0, 1);
            layout.Controls.Add(content, 0, 2);
            var sections = new List<(InterfaceButton Button, Control Page)>();
            void SelectSection(int selected)
            {
                for (int i = 0; i < sections.Count; i++)
                {
                    var (button, page) = sections[i];
                    bool current = i == selected;
                    page.Visible = current;
                    button.BackColor = current ? GAccent : GPanel;
                    button.ForeColor = current ? (ArcadeHighContrast && SystemInformation.HighContrast ? SystemColors.HighlightText : GBack) : GInk;
                    button.FlatAppearance.BorderColor = current ? GAccent : GEdge;
                    button.AccessibleDescription = current ? "Sección actual" : "";
                }
            }

            void AddSection(string label, Control page)
            {
                int index = sections.Count;
                var button = GButton(label);
                button.Dock = DockStyle.Fill;
                button.Margin = new Padding(2);
                button.Click += (_, _) => SelectSection(index);
                navigation.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20));
                navigation.Controls.Add(button, index, 0);
                page.Dock = DockStyle.Fill;
                page.Visible = false;
                content.Controls.Add(page);
                sections.Add((button, page));
            }

            var detection = new TableLayoutPanel { ColumnCount = 1, RowCount = 3, Margin = Padding.Empty };
            detection.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            detection.RowStyles.Add(new RowStyle(SizeType.Absolute, 86));
            detection.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
            detection.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
            var commands = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2, Margin = Padding.Empty };
            commands.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            commands.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            commands.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
            commands.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
            detection.Controls.Add(commands, 0, 0);
            var changes = new CheckedListBox
            {
                Dock = DockStyle.Fill, CheckOnClick = true, IntegralHeight = false, Margin = Padding.Empty,
                AccessibleName = "Cambios detectados", BackColor = GPanel, ForeColor = GInk, BorderStyle = BorderStyle.FixedSingle
            };
            var details = new TextBox
            {
                Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical,
                WordWrap = true, AccessibleName = "Informe de plataformas", BackColor = GPanel, ForeColor = GInk,
                BorderStyle = BorderStyle.FixedSingle, Margin = Padding.Empty
            };
            void AddReport(string label, Control control, int row)
            {
                var panel = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1, Margin = new Padding(2, 6, 2, 0) };
                panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
                var heading = GLabel(label, 9.5f, GInk, bold: true);
                heading.AutoSize = true;
                heading.Margin = new Padding(0, 0, 0, 4);
                panel.Controls.Add(heading, 0, 0);
                panel.Controls.Add(control, 0, 1);
                detection.Controls.Add(panel, 0, row);
            }
            AddReport("Cambios detectados", changes, 1);
            AddReport("Informe de plataformas", details, 2);
            AddSection("Detección", detection);

            TableLayoutPanel ActionPage(string label)
            {
                var viewport = new Panel { AutoScroll = true, Padding = new Padding(2) };
                var rows = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1 };
                rows.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                viewport.Controls.Add(rows);
                AddSection(label, viewport);
                return rows;
            }
            var libraries = ActionPage("Bibliotecas");
            var catalog = ActionPage("Catálogo");
            var arcade = ActionPage("Arcade");
            var controlsPage = ActionPage("Controles");

            InterfaceButton ActionButton(string label, string glyph, bool primary = false)
            {
                var button = GButton(label, primary, glyph);
                button.AlignIconLeft = true;
                button.Dock = DockStyle.Fill;
                button.Margin = new Padding(2, 2, 2, 4);
                return button;
            }
            Button AddAction(TableLayoutPanel page, string label, string glyph)
            {
                int row = page.RowStyles.Count;
                page.RowCount = row + 1;
                page.RowStyles.Add(new RowStyle(SizeType.Absolute, 43));
                var button = ActionButton(label, glyph);
                page.Controls.Add(button, 0, row);
                return button;
            }
            var scan = ActionButton("Buscar instalaciones", "filter", primary: true);
            var apply = ActionButton("Aplicar selección", "installed");
            var restore = ActionButton("Deshacer cambio", "back");
            commands.Controls.Add(scan, 0, 0);
            commands.Controls.Add(apply, 1, 0);
            commands.Controls.Add(restore, 0, 1);

            var portable = AddAction(libraries, "Bibliotecas locales", "library");
            var folder = AddAction(libraries, "Añadir biblioteca Steam", "collections");
            var steam = AddAction(libraries, "Cuenta Steam", "owned");
            var galaxy = AddAction(libraries, "Actualizar Galaxy", "recent");

            var manual = AddAction(catalog, "Añadir o editar juego", "pc");
            var metadata = AddAction(catalog, "Editar metadatos", "list");
            var batch = AddAction(catalog, "Editar por lotes", "grid");
            var quality = AddAction(catalog, "Campos pendientes", "review");
            var editions = AddAction(catalog, "Vincular ediciones", "group");
            var relationships = AddAction(catalog, "Relaciones y duplicados", "collections");
            var thumbnails = AddAction(catalog, "Miniaturas", "grid");

            var inputSettings = AddAction(controlsPage, "Configurar mando", "sofa");
            var accessibility = AddAction(controlsPage, "Accesibilidad y atajos", "settings");
            inputSettings.Click += (_, _) =>
            {
                if (configureGamepad != null) configureGamepad(dialog);
                else ShowGamepadSettings(dialog, null);
            };
            accessibility.Enabled = configureAccessibility != null;
            accessibility.Click += (_, _) => configureAccessibility?.Invoke(dialog);

            var history = AddAction(arcade, "Historial de arranques", "recent");
            var transfer = AddAction(arcade, "Transferir configuración", "settings");
            var auxiliary = AddAction(arcade, "Complementos y herramientas", "platforms");
            var update = AddAction(arcade, "Instalar actualización", "installed");
            var about = AddAction(arcade, "Estado y ayuda", "diagnostic");

            var status = GLabel(catalogRecoveryMessage ?? "Busca instalaciones para revisar los cambios antes de aplicarlos.", 9f, GFog);
            status.Dock = DockStyle.Fill;
            status.AutoSize = false;
            status.TextAlign = ContentAlignment.MiddleLeft;
            status.Margin = new Padding(2, 0, 6, 0);
            var statusHint = new ToolTip();
            statusHint.SetToolTip(status, status.Text);
            status.TextChanged += (_, _) => statusHint.SetToolTip(status, status.Text);
            dialog.Disposed += (_, _) => statusHint.Dispose();
            var footer = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
            footer.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 114));
            var cancel = GButton("Cerrar");
            cancel.Dock = DockStyle.Fill;
            cancel.MinimumSize = new Size(0, 35);
            footer.Controls.Add(status, 0, 0);
            footer.Controls.Add(cancel, 1, 0);
            layout.Controls.Add(footer, 0, 3);
            dialog.Controls.Add(layout);
            dialog.CancelButton = cancel;
            cancel.DialogResult = DialogResult.None;

            void SizeSections(int dpi)
            {
                int px(int value) => Px(value, dpi);
                layout.SuspendLayout();
                layout.Padding = new Padding(px(14));
                title.Margin = new Padding(px(2), 0, 0, px(10));
                bool wrapSections = dialog.ClientSize.Width < px(535);
                int columns = wrapSections ? 3 : 5;
                int rows = wrapSections ? 2 : 1;
                navigation.SuspendLayout();
                navigation.ColumnCount = 5;
                navigation.RowCount = 2;
                for (int i = 0; i < sections.Count; i++)
                    navigation.SetCellPosition(sections[i].Button, new TableLayoutPanelCellPosition(i % columns, i / columns));
                navigation.RowCount = rows;
                navigation.ColumnCount = columns;
                navigation.RowStyles.Clear();
                for (int row = 0; row < rows; row++)
                    navigation.RowStyles.Add(new RowStyle(SizeType.Percent, 1));
                navigation.ResumeLayout(false);
                layout.RowStyles[1].Height = px(43 * rows);
                
                layout.RowStyles[3].Height = px(51);
                content.Margin = new Padding(0, px(8), 0, px(8));
                detection.RowStyles[0].Height = px(86);
                footer.ColumnStyles[1].Width = px(114);
                cancel.MinimumSize = new Size(0, px(35));
                status.Margin = new Padding(px(2), 0, px(6), 0);
                cancel.Margin = new Padding(px(2), px(7), px(2), px(7));
                foreach (var (button, _) in sections)
                    button.Margin = new Padding(px(2));
                foreach (var page in new[] { libraries, catalog, arcade, controlsPage })
                {
                    page.Parent.Padding = new Padding(px(2));
                    foreach (RowStyle row in page.RowStyles) row.Height = px(43);
                }
                foreach (var page in new[] { commands, libraries, catalog, arcade, controlsPage })
                    foreach (Control button in page.Controls)
                        button.Margin = new Padding(px(2), px(2), px(2), px(4));
                layout.ResumeLayout(true);
            }
            dialog.Load += (_, _) => SizeSections(Dpi(dialog));
            dialog.DpiChanged += (_, e) => SizeSections(e.DeviceDpiNew);
            dialog.ClientSizeChanged += (_, _) => { if (dialog.IsHandleCreated) SizeSections(Dpi(dialog)); };
            SelectSection((int)initialPage);
            ScanReport preview = null;
            bool busy = false;
            Action requestCancel = null;
            cancel.Click += (_, _) =>
            {
                if (!busy)
                {
                    dialog.Close();
                    return;
                }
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
                navigation.Enabled = content.Enabled = !busy;
                changes.Enabled = !busy;
                bool canChangeSources = !IsArcadeDemo && !busy;
                scan.Enabled = restore.Enabled = folder.Enabled = galaxy.Enabled = steam.Enabled = canChangeSources;
                scan.BackColor = canChangeSources ? GAccent : GPanel;
                scan.FlatAppearance.BorderColor = canChangeSources ? GAccent : GEdge;
                apply.Enabled = !IsArcadeDemo && !busy && preview?.changes?.Count > 0;
                cancel.Text = busy ? "Cancelar" : "Cerrar";
                cancel.Enabled = !busy || requestCancel != null;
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
                string progress = Path.Combine(Path.GetTempPath(), "RuffyArcade-scan-" + Guid.NewGuid().ToString("N") + ".json");
                using (var cancellation = new CancellationTokenSource())
                using (var observe = new System.Windows.Forms.Timer { Interval = 120 })
                {
                    requestCancel = cancellation.Cancel;
                    UpdateControls();
                    observe.Tick += (_, _) =>
                    {
                        if (cancellation.IsCancellationRequested) return;
                        string json = TryReadSmallFile(progress);
                        if (String.IsNullOrEmpty(json)) return;
                        try
                        {
                            ScanProgress current = SteamJson().Deserialize<ScanProgress>(json);
                            string phase = current?.phase switch
                            {
                                "steam" => "Revisando Steam",
                                "xbox" => "Revisando Xbox y Microsoft Store",
                                "epic" => "Revisando Epic Games",
                                "finished" => "Preparando la previsualización",
                                _ => null
                            };
                            if (phase != null)
                                status.Text = phase + " · " + current.completed + " de " + current.total +
                                    " fuentes revisadas · " + current.proposals + " propuestas";
                        }
                        catch (Exception error) when (error is InvalidOperationException || error is ArgumentException) { }
                    };
                    observe.Start();
                    try { preview = await ScanLibraryAsync("-ScanOnly", cancellation: cancellation.Token, progress: progress); }
                    finally
                    {
                        observe.Stop();
                        if (File.Exists(progress)) File.Delete(progress);
                    }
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
                string session = Path.Combine(Path.GetTempPath(), "RuffyArcade-galaxy-" + Guid.NewGuid().ToString("N"));
                string signal = session + ".cancel";
                string progress = session + ".json";
                using var observe = new System.Windows.Forms.Timer { Interval = 120 };
                observe.Tick += (_, _) =>
                {
                    if (File.Exists(signal)) return;
                    string json = TryReadSmallFile(progress);
                    if (json == null) return;
                    try
                    {
                        SyncProgress current = SteamJson().Deserialize<SyncProgress>(json);
                        if (current?.phase == "comparing" && current.source != null &&
                            GalaxyNames.TryGetValue(current.source, out string platform))
                            status.Text = "Comprobando " + platform + " · " + (current.completed?.Length ?? 0) +
                                " de " + GalaxyNames.Count + " fuentes revisadas.";
                        else if (current?.phase == "saving" || current?.phase == "finished")
                        {
                            requestCancel = null;
                            status.Text = "Guardando el resultado de Galaxy…";
                            UpdateControls();
                        }
                    }
                    catch (Exception error) when (error is InvalidOperationException || error is ArgumentException) { }
                };
                requestCancel = () => File.WriteAllText(signal, "");
                UpdateControls();
                observe.Start();
                try
                {
                    code = await RunLibraryToolAsync("python.exe", "-I " + Quote(Path.Combine(Home, "Importar-Bibliotecas-Galaxy.py")) +
                        " --cancel-file " + Quote(signal) + " --progress-file " + Quote(progress));
                }
                finally
                {
                    observe.Stop();
                    if (File.Exists(signal)) File.Delete(signal);
                    if (File.Exists(progress)) File.Delete(progress);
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
            about.Click += (_, _) => ShowArcadeStatus(dialog, games.ToArray(), new[]
            {
                new KeyValuePair<string, Action>("Versión e integridad", () => ShowArcadeAbout(dialog)),
                new KeyValuePair<string, Action>("Fuentes y sincronización", () => { ShowSync(); SelectSection(0); }),
                new KeyValuePair<string, Action>("Historial de arranques", () => ShowSessionHistory(dialog, games)),
                new KeyValuePair<string, Action>("Campos pendientes", () => openFromPanel(ShowCatalogQuality(dialog, games))),
                new KeyValuePair<string, Action>("Conservar o restaurar catálogo", () => { SelectSection(0); restore.PerformClick(); })
            });
            auxiliary.Click += (_, _) => ShowAuxiliaryContent(dialog, games, entry => ShowLaunchDiagnosis(dialog, entry));
            thumbnails.Click += (_, _) => ShowThumbnailOptions(dialog);
            update.Click += (_, _) => ShowArcadeUpdate(dialog);
            history.Click += (_, _) => ShowSessionHistory(dialog, games);

            try { ShowSync(); }
            catch (Exception error) { status.Text = error.Message; }
            UpdateControls();
            return dialog;
        }
        catch
        {
            dialog.Dispose();
            throw;
        }
    }
}
