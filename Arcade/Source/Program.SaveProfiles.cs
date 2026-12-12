using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

internal partial class Program
{
    private static string SaveProfilesRoot => ArcadeSaveDataRoot();

    private static string GameSavePreference(Entry game)
    {
        if (String.IsNullOrEmpty(game.id))
            throw new InvalidOperationException("La ficha necesita un identificador de juego.");
        return Path.Combine(SaveProfilesRoot, "Motor-" + Convert.ToBase64String(Encoding.UTF8.GetBytes(game.id)).TrimEnd('=').Replace('/', '_').Replace('+', '-') + ".preferencia");
    }

    private static SaveProfileStore GameSaveStore(Entry game) =>
        GameSaveStore(game, File.Exists(GameSavePreference(game)));

    private static SaveProfileStore GameSaveStore(Entry game, bool separate) =>
        new SaveProfileStore(SaveProfilesRoot, isRunning: null, slot: separate ? game.id : null, identity: game.saveProfileIdentity);

    private static void RequireStoppedForProfileChange(Entry game)
    {
        if (LaunchMonitor.IsExecutableRunning(game.exe) ||
            (game.saveProfileIdentity != null && LaunchMonitor.IsExecutableRunning(game.saveProfileIdentity)))
            throw new InvalidOperationException("Cierra el motor antes de cambiar de perfil.");
    }

    private static void SetGameSaveProfile(Entry game, bool separate, string folder = null)
    {
        RequireStoppedForProfileChange(game);
        string preference = GameSavePreference(game);
        if (!separate)
        {
            File.Delete(preference);
            return;
        }

        SaveProfileStore store = GameSaveStore(game, true);
        if (folder == null) store.RequireLaunchFolder(game.exe);
        else store.SetFolder(game.exe, folder);
        using (File.Open(preference, FileMode.OpenOrCreate, FileAccess.Write, FileShare.None)) { }
    }

    private static bool TryHoldSaveProfile(Entry game, out IDisposable lease)
    {
        return GameSaveStore(game).TryHold(game.exe, out lease);
    }

    private const string CemuProfileArgument = "-mlc";

    private static string ProfileArgument(Entry game)
    {
        string name = Path.GetFileName(game?.exe);
        if (String.Equals(name, "Dolphin.exe", StringComparison.OrdinalIgnoreCase)) return "--user";
        // The legacy parser uses -mlc. Cemu 2.0 and later also accept this spelling.
        if (String.Equals(name, "Cemu.exe", StringComparison.OrdinalIgnoreCase)) return CemuProfileArgument;
        return null;
    }

    private static bool SupportsProfileAtLaunch(Entry game) => ProfileArgument(game) != null;

    private static void ApplySaveProfileLaunch(Entry game, System.Diagnostics.ProcessStartInfo plan)
    {
        string option = ProfileArgument(game);
        if (option == null || !File.Exists(GameSavePreference(game)))
            return;
        string[] arguments = game.args ?? Array.Empty<string>();
        bool dolphin = option == "--user";
        bool profileAlreadySet = dolphin
            ? arguments.Any(argument =>
                Regex.IsMatch(argument, @"\A(?:--u(?:s(?:e(?:r)?)?)?(?:=|\z)|-[bdlc]*u)", RegexOptions.CultureInvariant))
            : arguments.Any(argument => new[] { "-m", CemuProfileArgument, "--mlc" }.Any(alias =>
                argument.Equals(alias, StringComparison.OrdinalIgnoreCase) || argument.StartsWith(alias + "=", StringComparison.OrdinalIgnoreCase)));
        if (profileAlreadySet)
            throw new InvalidOperationException("Este acceso ya indica un perfil del motor. Revisa los argumentos antes de elegir otro.");

        string folder = GameSaveStore(game).RequireLaunchFolder(game.exe);
        string profile = option + " " + Quote(folder);
        // Dolphin's option parser treats everything after "--" as a positional argument.
        if (dolphin)
            plan.Arguments = String.IsNullOrEmpty(plan.Arguments) ? profile : profile + " " + plan.Arguments;
        else
            plan.Arguments += " " + profile;
    }

    private static void ShowSaveProfiles(Form parent, Entry game)
    {
        using (var dialog = new Form
        {
            Text = "Partidas · " + game.title,
            StartPosition = FormStartPosition.CenterParent,
            ClientSize = new Size(800, 430),
            MinimumSize = new Size(440, 350),
            AutoScaleMode = AutoScaleMode.Dpi
        })
        using (var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 1, RowCount = 6
        })
        {
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var hint = new Label
            {
                AutoSize = true, Dock = DockStyle.Fill, Padding = new Padding(0, 0, 0, 8),
                Text = "Elige la carpeta de guardado que usa el motor. El perfil compartido y el perfil individual mantienen carpetas y copias separadas."
            };
            SaveProfileStore store = GameSaveStore(game);
            var separate = new CheckBox { AutoSize = true, Text = ProfileArgument(game) == CemuProfileArgument
                    ? "Usar una carpeta mlc01 propia al iniciar Cemu"
                    : ProfileArgument(game) != null ? "Usar un directorio de usuario propio al iniciar Dolphin"
                    : "Gestionar copias en un perfil propio para este juego",
                Checked = File.Exists(GameSavePreference(game)) };
            var folder = new TextBox { Dock = DockStyle.Top, ReadOnly = true, AccessibleName = "Carpeta activa de guardado" };
            var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
            var choose = new Button { AutoSize = true, Text = "Elegir carpeta…" };
            var backup = new Button { AutoSize = true, Text = "Crear copia verificada" };
            var restore = new Button { AutoSize = true, Text = "Restaurar selección…" };
            var compare = new Button { AutoSize = true, Text = "Comparar…" };
            var catalog = new Button { AutoSize = true, Text = "Motores…" };
            var retention = new Button { AutoSize = true, Text = "Conservación…" };
            var export = new Button { AutoSize = true, Text = "Exportar…" };
            var import = new Button { AutoSize = true, Text = "Importar…" };
            var compatibility = new Button { AutoSize = true, Text = "Compatibilidad…" };
            var activity = new Button { AutoSize = true, Text = "Última partida y copia" };
            actions.Controls.AddRange(new Control[] { choose, backup, compare, restore, retention, catalog, export, import, compatibility, activity });
            var copies = new ListBox { Dock = DockStyle.Fill, AccessibleName = "Copias verificables" };
            var feedback = new Label
            {
                AutoSize = true, Dock = DockStyle.Fill, Padding = new Padding(0, 6, 0, 0),
                Text = "Selecciona la carpeta de guardado para empezar."
            };
            layout.Controls.Add(hint, 0, 0);
            layout.Controls.Add(folder, 0, 1);
            layout.Controls.Add(actions, 0, 2);
            layout.Controls.Add(separate, 0, 3);
            layout.Controls.Add(copies, 0, 4);
            layout.Controls.Add(feedback, 0, 5);
            dialog.Controls.Add(layout);

            bool busy = false;
            Action updateActions = () =>
            {
                choose.Enabled = !busy;
                separate.Enabled = !busy;
                retention.Enabled = !busy && copies.Items.Count > 0;
                compare.Enabled = !busy && folder.Text.Length > 0 && copies.SelectedItem != null;
                export.Enabled = !busy && copies.SelectedItem != null;
                import.Enabled = compatibility.Enabled = !busy;
                activity.Enabled = !busy;
                catalog.Enabled = !busy;
                backup.Enabled = !busy && folder.Text.Length > 0;
                restore.Enabled = !busy && folder.Text.Length > 0 && copies.SelectedItem != null;
            };
            Action reload = () =>
            {
                folder.Text = store.GetFolder(game.exe) ?? "";
                copies.Items.Clear();
                copies.Items.AddRange(store.ListBackups(game.exe).ToArray());
                if (copies.Items.Count > 0)
                    copies.SelectedIndex = 0;
                updateActions();
            };
            Func<Func<string>, Task> run = async action =>
            {
                busy = true;
                updateActions();
                feedback.Text = "Verificando archivos…";
                try
                {
                    feedback.Text = await Task.Run(action);
                    reload();
                }
                catch (Exception error)
                {
                    feedback.Text = error.Message;
                }
                finally
                {
                    busy = false;
                    updateActions();
                }
            };

            string PickSaveFolder(bool individual, string current)
            {
                using var picker = new FolderBrowserDialog
                {
                    Description = individual && ProfileArgument(game) == CemuProfileArgument
                        ? "Selecciona el directorio mlc01 de Cemu. Contiene los datos de la consola y las partidas."
                        : individual && ProfileArgument(game) == "--user"
                        ? "Selecciona el directorio de usuario de Dolphin, que contiene las subcarpetas de guardado y configuración."
                        : "Selecciona la carpeta que contiene las partidas de este perfil.",
                    SelectedPath = current ?? GameSaveStore(game, individual).SuggestFolder(game.exe, individual) ?? "",
                    ShowNewFolderButton = individual
                };
                return picker.ShowDialog(dialog) == DialogResult.OK ? picker.SelectedPath : null;
            }

            bool updatingProfileCheck = false;
            separate.CheckedChanged += (_, _) =>
            {
                if (updatingProfileCheck) return;
                try
                {
                    RequireStoppedForProfileChange(game);
                    string selected = null;
                    if (separate.Checked)
                    {
                        string previous = GameSaveStore(game, true).GetFolder(game.exe);
                        if (!Directory.Exists(previous))
                        {
                            selected = PickSaveFolder(true, null);
                            if (selected == null) return;
                        }
                    }
                    SetGameSaveProfile(game, separate.Checked, selected);
                    store = GameSaveStore(game);
                    reload();
                    feedback.Text = "Perfil activo actualizado.";
                }
                catch (Exception error)
                {
                    feedback.Text = error.Message;
                }
                finally
                {
                    updatingProfileCheck = true;
                    separate.Checked = File.Exists(GameSavePreference(game));
                    updatingProfileCheck = false;
                }
            };
            compare.Click += async (_, _) =>
            {
                string snapshot = copies.SelectedItem as string;
                if (snapshot == null) return;
                await run(asyncComparison);
                string asyncComparison()
                {
                    SaveComparison comparison = store.Compare(game.exe, snapshot);
                    dialog.Invoke(new Action(() => ShowSaveComparison(dialog, comparison)));
                    return "Comparación de la copia completada.";
                }
            };
            retention.Click += (_, _) =>
            {
                try { ShowSaveRetention(dialog, store, game.exe, reload); }
                catch (Exception error) { feedback.Text = error.Message; }
            };
            catalog.Click += (_, _) =>
            {
                try
                {
                    ShowSaveMotorCatalog(dialog, game);
                    store = GameSaveStore(game);
                    reload();
                }
                catch (Exception error) { feedback.Text = error.Message; }
            };
            export.Click += async (_, _) =>
            {
                string snapshot = copies.SelectedItem as string;
                if (snapshot == null) return;
                using (var picker = new SaveFileDialog { Filter = "Copia de partidas (*.ruffysave)|*.ruffysave",
                    AddExtension = true, DefaultExt = "ruffysave", OverwritePrompt = true, FileName = snapshot })
                {
                    if (picker.ShowDialog(dialog) != DialogResult.OK) return;
                    string destination = picker.FileName;
                    await run(() =>
                    {
                        store.ExportSnapshot(game.exe, snapshot, destination);
                        return "Copia portátil exportada y verificada. " + destination;
                    });
                }
            };
            import.Click += async (_, _) =>
            {
                using (var picker = new OpenFileDialog { Filter = "Copia de partidas (*.ruffysave)|*.ruffysave",
                    CheckFileExists = true, Multiselect = false })
                {
                    if (picker.ShowDialog(dialog) != DialogResult.OK) return;
                    string source = picker.FileName;
                    await run(() => "Nueva copia portátil verificada. " + store.ImportSnapshot(game.exe, source));
                }
            };
            compatibility.Click += (_, _) => ShowCompatibility(dialog, game, store);
            activity.Click += async (_, _) => await run(() => store.InspectActivity(game.exe).Describe());

            copies.SelectedIndexChanged += (_, _) => updateActions();
            dialog.FormClosing += (_, e) => { e.Cancel = busy; };
            choose.Click += async (_, _) =>
            {
                string selected = PickSaveFolder(separate.Checked, folder.Text.Length > 0 ? folder.Text : null);
                if (selected == null) return;
                await run(() =>
                {
                    store.SetFolder(game.exe, selected);
                    return "Carpeta activa registrada para este perfil.";
                });
            };
            backup.Click += async (_, _) => await run(() =>
            {
                string snapshot = store.Backup(game.exe);
                return "Copia verificada. " + snapshot;
            });
            restore.Click += async (_, _) =>
            {
                string snapshot = copies.SelectedItem as string;
                if (snapshot == null || MessageBox.Show(dialog,
                    "La copia seleccionada sustituirá la carpeta activa. La carpeta anterior se conservará al lado para recuperarla.\n\n" + folder.Text,
                    "Restaurar partidas", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning,
                    MessageBoxDefaultButton.Button2) != DialogResult.OK)
                    return;
                await run(() => "Restauración verificada. Carpeta anterior: " + store.Restore(game.exe, snapshot));
            };

            try
            {
                reload();
                if (folder.Text.Length > 0)
                    feedback.Text = "Cierra el juego antes de copiar o restaurar.";
            }
            catch (Exception error)
            {
                feedback.Text = error.Message;
                updateActions();
            }
            dialog.ShowDialog(parent);
        }
    }
    private static void ShowSaveComparison(Form parent, SaveComparison comparison)
    {
        using (var dialog = new Form { Text = "Cambios que aplicaría la restauración", ClientSize = new Size(620, 420),
            StartPosition = FormStartPosition.CenterParent })
        {
            dialog.Controls.Add(new TextBox
            {
                Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false,
                Lines = comparison.Added.Select(name => "+ Añadir " + name)
                    .Concat(comparison.Changed.Select(name => "~ Modificar " + name))
                    .Concat(comparison.Removed.Select(name => "− Retirar " + name))
                    .DefaultIfEmpty("Los archivos son idénticos.").ToArray()
            });
            dialog.ShowDialog(parent);
        }
    }

    private static void ShowSaveRetention(Form parent, SaveProfileStore store, string executable, Action reload)
    {
        using (var dialog = new Form { Text = "Conservación de copias", ClientSize = new Size(700, 450),
            StartPosition = FormStartPosition.CenterParent })
        {
            var list = new CheckedListBox { Dock = DockStyle.Fill, CheckOnClick = true };
            var count = new NumericUpDown { Minimum = 1, Maximum = 500, Value = store.RetentionCount(executable) };
            var save = new Button { AutoSize = true, Text = "Guardar y calcular" };
            var clean = new Button { AutoSize = true, Text = "Liberar espacio…", Enabled = false };
            var hint = new Label { Dock = DockStyle.Bottom, AutoSize = true, Text = "Marca las copias que quieres conservar." };
            var actions = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true };
            actions.Controls.AddRange(new Control[] { new Label { Text = "Copias recientes", AutoSize = true }, count, save, clean });
            dialog.Controls.Add(list);
            dialog.Controls.Add(hint);
            dialog.Controls.Add(actions);
            string[] pinned = store.PinnedBackups(executable);
            foreach (string snapshot in store.ListBackups(executable))
                list.Items.Add(snapshot, pinned.Contains(snapshot));
            list.ItemCheck += (_, _) => clean.Enabled = false;
            count.ValueChanged += (_, _) => clean.Enabled = false;
            SaveCleanup pending = null;
            bool busy = false;
            async Task<bool> Run(Func<string> action)
            {
                busy = true;
                actions.Enabled = list.Enabled = false;
                try { hint.Text = await Task.Run(action); return true; }
                catch (Exception error) { hint.Text = error.Message; return false; }
                finally { busy = false; actions.Enabled = list.Enabled = true; }
            }
            dialog.FormClosing += (_, e) => e.Cancel = busy;
            save.Click += async (_, _) =>
            {
                string[] wanted = list.CheckedItems.Cast<string>().ToArray();
                int keep = (int)count.Value;
                clean.Enabled = await Run(() =>
                {
                    store.SaveRetention(executable, keep, wanted);
                    pending = store.PreviewCleanup(executable);
                    return "Ocupados " + pending.TotalBytes.ToString("N0", CultureInfo.CurrentCulture) +
                        " bytes · Recuperables " + pending.Bytes.ToString("N0", CultureInfo.CurrentCulture) +
                        " bytes en " + pending.Snapshots.Length + " copias.";
                }) && pending.Snapshots.Length > 0;
            };
            clean.Click += async (_, _) =>
            {
                SaveCleanup preview = pending;
                if (preview == null || MessageBox.Show(dialog,
                    "¿Eliminar estas copias y su contenido sin referencias?\n\n" + String.Join("\n", preview.Snapshots),
                    "Liberar espacio", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.OK)
                    return;
                if (await Run(() =>
                {
                    store.ApplyCleanup(executable, preview);
                    return "Se aplicó la limpieza seleccionada.";
                }))
                {
                    reload();
                    dialog.Close();
                }
            };
            dialog.ShowDialog(parent);
        }
    }

    private static void ShowSaveMotorCatalog(Form parent, Entry selected)
    {
        string expected = LibraryUserState.Read(RoutesPath);
        var motors = ReadCatalog().Where(entry => Emulator(entry) && !String.IsNullOrWhiteSpace(entry.exe))
            .GroupBy(entry => entry.exe, StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(group => String.Equals(group.Key, selected.exe, StringComparison.OrdinalIgnoreCase))
            .ToArray();
        using (var dialog = new Form
        {
            Text = "Motores y perfiles configurados", ClientSize = new Size(850, 470),
            MinimumSize = new Size(520, 350), StartPosition = FormStartPosition.CenterParent
        })
        {
            var motor = new ComboBox
            {
                Dock = DockStyle.Top, DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Motor configurado"
            };
            var details = new TextBox
            {
                Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both,
                WordWrap = false, AccessibleName = "Juegos, perfiles y versión"
            };
            var change = new Button { Dock = DockStyle.Bottom, Height = 38, Text = "Previsualizar cambio de ejecutable…" };
            dialog.Controls.Add(details);
            dialog.Controls.Add(motor);
            dialog.Controls.Add(change);
            motor.Items.AddRange(motors.Select(group => group.Key).ToArray());
            void Display()
            {
                if (motor.SelectedIndex < 0) return;
                var group = motors[motor.SelectedIndex];
                details.Lines = new[] { MotorVersion(group.Key), "" }.Concat(group.Select(entry =>
                    entry.title + " · " + (GameSaveStore(entry).GetFolder(entry.exe) ?? "sin carpeta vinculada"))).ToArray();
            }
            motor.SelectedIndexChanged += (_, _) => Display();
            change.Enabled = motors.Length != 0;
            if (motors.Length > 0) motor.SelectedIndex = 0;
            change.Click += (_, _) =>
            {
                if (motor.SelectedIndex < 0) return;
                var group = motors[motor.SelectedIndex];
                if (!SelectFile(dialog, "Seleccionar el nuevo ejecutable del mismo motor",
                    "Aplicaciones (*.exe)|*.exe", out string target)) return;
                try
                {
                    Dictionary<Entry, RouteOverride> edits = MotorReplacement(group, target);
                    var lines = new List<string>
                    {
                        "Ejecutable anterior: " + group.Key, "Versión anterior: " + MotorVersion(group.Key),
                        "Ejecutable nuevo: " + target, "Versión nueva: " + MotorVersion(target), "",
                        "Fichas afectadas:"
                    };
                    lines.AddRange(group.Select(entry => entry.title + " · perfil: " +
                        (GameSaveStore(entry).GetFolder(entry.exe) ?? "sin carpeta vinculada")));
                    lines.Add("");
                    lines.Add("Las ubicaciones de guardado y las copias registradas se conservan. Se reemplaza la ruta para iniciar estos juegos.");
                    if (!ConfirmMotorReplacement(dialog, lines)) return;
                    if (LaunchMonitor.IsExecutableRunning(group.Key) || LaunchMonitor.IsExecutableRunning(target))
                        throw new InvalidOperationException("Cierra el motor antes de aplicar el cambio.");
                    WriteRouteOverrides(edits, expected);
                    RouteOverride route = edits.Where(pair => pair.Key.id == selected.id).Select(pair => pair.Value).FirstOrDefault();
                    if (route != null) ApplyRoute(selected, route);
                    dialog.Close();
                }
                catch (Exception error) { MessageBox.Show(dialog, error.Message, "Cambio de motor"); }
            };
            dialog.ShowDialog(parent);
        }
    }

    private static string MotorVersion(string executable)
    {
        string version = File.Exists(executable) ? System.Diagnostics.FileVersionInfo.GetVersionInfo(executable).FileVersion : null;
        return String.IsNullOrWhiteSpace(version) ? "Versión sin detectar" : version;
    }

    private static Dictionary<Entry, RouteOverride> MotorReplacement(IGrouping<string, Entry> group, string target)
    {
        target = Path.GetFullPath(target);
        if (!File.Exists(target) || (File.GetAttributes(target) & FileAttributes.ReparsePoint) != 0 ||
            !String.Equals(Path.GetFileName(target), Path.GetFileName(group.Key), StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Elige otro ejecutable existente con el mismo nombre de motor.");
        if (String.Equals(group.Key, target, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("El ejecutable ya es el actual.");

        return group.ToDictionary(entry => entry, entry => new RouteOverride
        {
            Executable = target, Arguments = entry.args, Required = entry.required,
            SaveProfileIdentity = entry.saveProfileIdentity ?? entry.exe,
            WorkingDirectory = String.Equals(entry.workingDirectory, Path.GetDirectoryName(entry.exe), StringComparison.OrdinalIgnoreCase)
                ? Path.GetDirectoryName(target) : entry.workingDirectory
        });
    }

    private static bool ConfirmMotorReplacement(Form parent, IEnumerable<string> lines)
    {
        using (var preview = new Form
        {
            Text = "Revisar el cambio de motor", ClientSize = new Size(760, 430),
            StartPosition = FormStartPosition.CenterParent
        })
        {
            var apply = new Button { Text = "Aplicar cambio", DialogResult = DialogResult.OK, Dock = DockStyle.Bottom, Height = 38 };
            var cancel = new Button { Text = "Cancelar", DialogResult = DialogResult.Cancel, Dock = DockStyle.Bottom, Height = 38 };
            preview.Controls.Add(new TextBox
            {
                Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both,
                WordWrap = false, Lines = lines.ToArray(), AccessibleName = "Vista previa del cambio de motor"
            });
            preview.Controls.Add(apply);
            preview.Controls.Add(cancel);
            preview.CancelButton = cancel;
            return preview.ShowDialog(parent) == DialogResult.OK;
        }
    }

    private static void VerifyMotorReplacement(string root)
    {
        string originalHome = Home;
        var originalRoutes = routeOverrides;
        string sandbox = Path.Combine(root, "Arcade-Motores-" + Guid.NewGuid().ToString("N"));
        try
        {
            Home = sandbox;
            WriteAtomicAfterDirectory(Path.Combine(sandbox, "Arcade-portatil.json"),
                SteamJson().Serialize(new { Version = 1, PreviousRoot = sandbox }));
            string oldMotor = Path.Combine(sandbox, "Anterior", "Cemu.exe");
            string newMotor = Path.Combine(sandbox, "Actual", "Cemu.exe");
            WriteAtomicAfterDirectory(oldMotor, "Motor sintético anterior.");
            WriteAtomicAfterDirectory(newMotor, "Motor sintético nuevo.");
            string saves = Path.Combine(sandbox, "mlc-prueba");
            WriteAtomicAfterDirectory(Path.Combine(saves, "partida.dat"), "partida");

            var first = new Entry { id = "botw", title = "Primera", exe = oldMotor };
            var second = new Entry { id = "oot", title = "Segunda", exe = oldMotor };
            WriteAtomicAfterDirectory(GameSavePreference(first), "");
            var firstStore = GameSaveStore(first);
            firstStore.SetFolder(oldMotor, saves);
            string backup = firstStore.Backup(oldMotor);
            var group = new[] { first, second }.GroupBy(entry => entry.exe).Single();
            var plan = MotorReplacement(group, newMotor);
            if (plan.Count != 2 || first.exe != oldMotor || File.Exists(RoutesPath))
                throw new InvalidOperationException("La vista previa cambió una ruta antes de confirmarse.");
            WriteRouteOverrides(plan, "");
            if (first.exe != newMotor || second.exe != newMotor || first.saveProfileIdentity != oldMotor ||
                GameSaveStore(first).GetFolder(newMotor) != saves || !GameSaveStore(first).ListBackups(newMotor).Contains(backup))
                throw new InvalidOperationException("Cambiar el ejecutable desvinculó el perfil o sus copias.");
            var launch = new System.Diagnostics.ProcessStartInfo(newMotor);
            ApplySaveProfileLaunch(first, launch);
            if (!launch.Arguments.Contains(CemuProfileArgument + " " + Quote(saves)))
                throw new InvalidOperationException("La instrucción de Cemu no selecciona la carpeta mlc01.");

            first.args = new[] { "-mlc", saves };
            bool conflict = false;
            try { ApplySaveProfileLaunch(first, new System.Diagnostics.ProcessStartInfo(newMotor)); }
            catch (InvalidOperationException) { conflict = true; }
            if (!conflict) throw new InvalidOperationException("Se aceptaron dos carpetas mlc01 simultáneas.");
        }
        finally { Home = originalHome; routeOverrides = originalRoutes; }
    }

    private static void WriteAtomicAfterDirectory(string path, string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        WriteAtomic(path, content);
    }
}

internal sealed partial class SaveProfileStore
{
    private const StringComparison PathComparison = StringComparison.OrdinalIgnoreCase;
    private readonly string root;
    private readonly Func<string, bool> isRunning;
    private readonly string profiles;
    private readonly string slot;
    private readonly string identity;
    private readonly string backups;
    private const int SnapshotVersion = 2;

    public SaveProfileStore(string root, Func<string, bool> isRunning = null, string slot = null)
        : this(root, isRunning, slot, null) { }

    public SaveProfileStore(string root, Func<string, bool> isRunning, string slot, string identity)
    {
        this.root = FullPath(root);
        this.slot = slot;
        this.identity = identity;
        profiles = Path.Combine(this.root, "Perfiles");
        backups = Path.Combine(this.root, "Copias");
        this.isRunning = isRunning ?? LaunchMonitor.IsExecutableRunning;
    }

    public bool TryHold(string executable, out IDisposable lease)
    {
        lease = null;
        try
        {
            lease = HoldProfile(executable, ProfileKey(executable));
            return true;
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
        catch (ArgumentException) { return false; }
        catch (InvalidOperationException) { return false; }
    }

    public string GetFolder(string executable)
    {
        return ReadFolder(ProfileKey(executable));
    }

    public string RequireLaunchFolder(string executable) => ActiveFolder(executable, ProfileKey(executable));

    public void SetFolder(string executable, string directory)
    {
        string key = ProfileKey(executable);
        using (HoldProfile(executable, key))
        using (Hold("perfiles"))
        {
            RequireStopped(executable);
            string value = ValidateFolder(executable, directory);
            CreateOrdinaryDirectory(profiles);
            foreach (string profile in Directory.GetFiles(profiles, "*.txt"))
            {
                if (String.Equals(Path.GetFileNameWithoutExtension(profile), key, PathComparison))
                    continue;
                CheckOrdinaryPath(profile);
                string other = FullPath(File.ReadAllText(profile));
                if (ContainsPath(other, value) || ContainsPath(value, other))
                    throw new InvalidOperationException("La carpeta se solapa con otro perfil de partidas.");
            }
            WriteProfile(Path.Combine(profiles, key + ".txt"), value);
        }
    }

    public IEnumerable<string> ListBackups(string executable)
    {
        string directory = Path.Combine(backups, ProfileKey(executable));
        if (!Directory.Exists(directory))
            return Array.Empty<string>();
        CheckOrdinaryPath(directory);
        return Directory.GetDirectories(directory, "Copia-*")
            .Where(item => !IsReparsePoint(item))
            .Select(Path.GetFileName)
            .Where(name => name.Length > 6 && !name.EndsWith(".pendiente", StringComparison.Ordinal))
            .OrderByDescending(name => name, StringComparer.Ordinal)
            .ToArray();
    }

    public string Backup(string executable)
    {
        string key = ProfileKey(executable);
        using (HoldProfile(executable, key))
        {
            RequireStopped(executable);
            string source = ActiveFolder(executable, key);
            string destination = Path.Combine(backups, key, "Copia-" + UniqueSuffix());
            string staged = destination + ".pendiente";
            CreateOrdinaryDirectory(Path.GetDirectoryName(destination));
            Directory.CreateDirectory(staged);
            try
            {
                SaveManifest manifest = ReadTree(source);
                if (manifest.Files.Count == 0)
                    throw new InvalidOperationException("La carpeta no contiene archivos de partida para copiar.");
                manifest.Profile = key;
                manifest.Version = SnapshotVersion;
                manifest.SourceDirectory = source;
                SaveObjects(source, key, manifest);
                VerifyTree(source, manifest);
                RequireStopped(executable);
                File.WriteAllText(Path.Combine(staged, "Manifiesto.json"),
                    SaveJson().Serialize(manifest), new UTF8Encoding(false));
                Directory.Move(staged, destination);
                return Path.GetFileName(destination);
            }
            finally
            {
                RemoveStage(staged);
            }
        }
    }

    public string Restore(string executable, string snapshot)
    {
        string key = ProfileKey(executable);
        using (HoldProfile(executable, key))
        {
            RequireStopped(executable);
            string current = ActiveFolder(executable, key);
            SaveManifest manifest = ReadSnapshot(key, snapshot);

            string suffix = UniqueSuffix();
            string staged = current + ".RuFFy-preparado-" + suffix;
            string previous = current + ".RuFFy-anterior-" + suffix;
            string journal = JournalPath(key);
            try
            {
                MaterializeSnapshot(key, snapshot, staged, manifest);
                VerifyTree(staged, manifest);
                ReadTree(current, hashFiles: false);
                RequireStopped(executable);
                WriteProfile(journal, suffix);
                Directory.Move(current, previous);
                try
                {
                    Directory.Move(staged, current);
                }
                catch (Exception promotionError)
                {
                    try
                    {
                        Directory.Move(previous, current);
                    }
                    catch (Exception rollbackError)
                    {
                        throw new IOException("La carpeta anterior se conserva en " + previous +
                            ". Windows no pudo devolverla a su ruta: " + rollbackError.Message, promotionError);
                    }
                    throw;
                }
                return previous;
            }
            finally
            {
                RemoveStage(staged);
                if (Directory.Exists(current))
                    DeleteJournal(journal);
            }
        }
    }

    public SaveComparison Compare(string executable, string snapshot)
    {
        string key = ProfileKey(executable);
        using (HoldProfile(executable, key))
        {
            RequireStopped(executable);
            SaveManifest snapshotManifest = ReadSnapshot(key, snapshot);
            SaveManifest present = ReadTree(ActiveFolder(executable, key));
            return new SaveComparison
            {
                Added = snapshotManifest.Files.Keys.Except(present.Files.Keys, StringComparer.Ordinal).OrderBy(name => name).ToArray(),
                Changed = snapshotManifest.Files
                    .Where(file => present.Files.TryGetValue(file.Key, out string hash) && hash != file.Value)
                    .Select(file => file.Key).OrderBy(name => name).ToArray(),
                Removed = present.Files.Keys.Except(snapshotManifest.Files.Keys, StringComparer.Ordinal).OrderBy(name => name).ToArray()
            };
        }
    }

    private SaveManifest ReadSnapshot(string key, string snapshot)
    {
        if (String.IsNullOrEmpty(snapshot) || !snapshot.StartsWith("Copia-", StringComparison.Ordinal) ||
            snapshot != Path.GetFileName(snapshot) || snapshot.EndsWith(".pendiente", StringComparison.Ordinal))
            throw new ArgumentException("La copia seleccionada no es válida.");
        string selected = Path.Combine(backups, key, snapshot);
        string manifestPath = Path.Combine(selected, "Manifiesto.json");
        CheckOrdinaryPath(manifestPath);
        var manifest = SaveJson().Deserialize<SaveManifest>(File.ReadAllText(manifestPath));
        if (manifest == null || (manifest.Version != 1 && manifest.Version != SnapshotVersion) ||
            manifest.Profile != key || manifest.Files == null || manifest.Files.Count == 0 || manifest.Directories == null ||
            manifest.Files.Keys.Concat(manifest.Directories).Any(path => !ValidRelative(path)) ||
            manifest.Files.Values.Any(hash => hash == null || !Regex.IsMatch(hash, @"\A[0-9A-F]{64}\z")))
            throw new InvalidOperationException("El manifiesto no corresponde a una copia válida de este perfil.");

        if (manifest.Version == 1)
            VerifyTree(Path.Combine(selected, "Archivos"), manifest);
        else
            foreach (string hash in manifest.Files.Values.Distinct())
                VerifyObject(ObjectPath(key, hash), hash);
        return manifest;
    }

    private static bool ValidRelative(string name)
    {
        return !String.IsNullOrWhiteSpace(name) && !Path.IsPathRooted(name) &&
            name.IndexOf('/') < 0 && name.Split('\\').All(part =>
                part.Length != 0 && part != "." && part != ".." &&
                part.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 && !part.EndsWith(".") && !part.EndsWith(" "));
    }

    private string ObjectPath(string key, string hash)
    {
        return Path.Combine(backups, key, "Contenido", hash);
    }

    private void SaveObjects(string source, string key, SaveManifest manifest)
    {
        CreateOrdinaryDirectory(Path.Combine(backups, key, "Contenido"));
        foreach (var file in manifest.Files.GroupBy(pair => pair.Value).Select(group => group.First()))
        {
            string target = ObjectPath(key, file.Value);
            if (File.Exists(target))
            {
                VerifyObject(target, file.Value);
                continue;
            }

            string staged = Path.Combine(Path.GetDirectoryName(target), "Pendiente");
            string from = Path.Combine(source, file.Key);
            CheckOrdinaryPath(from);
            try
            {
                if (File.Exists(staged))
                {
                    CheckOrdinaryPath(staged);
                    File.SetAttributes(staged, FileAttributes.Normal);
                    File.Delete(staged);
                }
                File.Copy(from, staged, overwrite: false);
                VerifyObject(staged, file.Value);
                File.Move(staged, target);
            }
            finally
            {
                if (File.Exists(staged))
                {
                    File.SetAttributes(staged, FileAttributes.Normal);
                    File.Delete(staged);
                }
            }
        }
    }

    private static void VerifyObject(string path, string expected)
    {
        CheckOrdinaryPath(path);
        using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
        using (var hash = SHA256.Create())
        {
            if (BitConverter.ToString(hash.ComputeHash(stream)).Replace("-", "") != expected)
                throw new IOException("La copia contiene un archivo dañado. Se conserva la carpeta activa.");
        }
    }

    private void MaterializeSnapshot(string key, string snapshot, string staged, SaveManifest manifest)
    {
        if (manifest.Version == 1)
        {
            CopyTree(Path.Combine(backups, key, snapshot, "Archivos"), staged, manifest);
            return;
        }

        CheckOrdinaryPath(Path.GetDirectoryName(staged));
        Directory.CreateDirectory(staged);
        foreach (string directory in manifest.Directories)
            Directory.CreateDirectory(Path.Combine(staged, directory));
        foreach (var file in manifest.Files)
        {
            string source = ObjectPath(key, file.Value);
            CheckOrdinaryPath(source);
            File.Copy(source, Path.Combine(staged, file.Key), overwrite: false);
        }
    }
    public string SuggestFolder(string executable, bool wholeProfile = false)
    {
        string basePath = Path.GetDirectoryName(FullPath(executable));
        string executableName = Path.GetFileName(executable).ToLowerInvariant();
        string[] candidates = executableName.Contains("dolphin")
            ? new[] { Path.Combine(basePath, "User"), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Dolphin Emulator") }
                .Select(path => wholeProfile ? path : Path.Combine(path, "GC")).ToArray()
            : executableName == "cemu.exe"
                ? new[] { wholeProfile ? Path.Combine(basePath, "mlc01") : Path.Combine(basePath, "mlc01", "usr", "save") }
            : executableName.Contains("yuzu") || executableName.Contains("lichii") || executableName.Contains("fritchii")
                ? new[] { Path.Combine(basePath, "user", "nand", "user", "save") } : Array.Empty<string>();
        string[] existing = candidates.Where(path => Directory.Exists(path)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        return existing.Length == 1 ? existing[0] : null;
    }

    public int RetentionCount(string executable) => ReadRetention(ProfileKey(executable)).Keep;
    public string[] PinnedBackups(string executable) => ReadRetention(ProfileKey(executable)).Pinned;

    private sealed class Retention
    {
        public int Keep { get; set; } = 5;
        public string[] Pinned { get; set; } = Array.Empty<string>();
    }

    private string RetentionPath(string key) => Path.Combine(profiles, key + ".retencion.json");

    private Retention ReadRetention(string key)
    {
        string path = RetentionPath(key);
        if (!File.Exists(path)) return new Retention();
        CheckOrdinaryPath(path);
        Retention value = SaveJson().Deserialize<Retention>(File.ReadAllText(path));
        if (value == null || value.Keep < 1 || value.Keep > 500 || value.Pinned == null)
            throw new IOException("La política de conservación no es válida.");
        return value;
    }

    public void SaveRetention(string executable, int count, string[] pinned)
    {
        if (count < 1 || count > 500) throw new ArgumentOutOfRangeException(nameof(count));
        string key = ProfileKey(executable);
        using (HoldProfile(executable, key))
        {
            if (pinned.Except(ListBackups(executable), StringComparer.Ordinal).Any())
                throw new IOException("La lista de copias ha cambiado. Vuelve a abrir la conservación.");
            CreateOrdinaryDirectory(profiles);
            WriteProfile(RetentionPath(key), SaveJson().Serialize(new Retention { Keep = count, Pinned = pinned }));
        }
    }

    public SaveCleanup PreviewCleanup(string executable)
    {
        string key = ProfileKey(executable);
        using (HoldProfile(executable, key))
            return InspectCleanup(executable, key);
    }

    private SaveCleanup InspectCleanup(string executable, string key)
    {
        var policy = ReadRetention(key);
        string directory = Path.Combine(backups, key);
        string[] names = ListBackups(executable).ToArray();
        var remove = new HashSet<string>(names.Skip(policy.Keep).Except(policy.Pinned, StringComparer.Ordinal), StringComparer.Ordinal);
        var retained = new HashSet<string>(StringComparer.Ordinal);
        var selectedObjects = new HashSet<string>(StringComparer.Ordinal);
        long bytes = 0;
        long total = 0;
        foreach (string name in names)
        {
            var manifest = ReadSnapshot(key, name);
            long snapshotBytes = new FileInfo(Path.Combine(directory, name, "Manifiesto.json")).Length;
            if (manifest.Version == 1)
                snapshotBytes += manifest.Files.Keys.Sum(file => new FileInfo(Path.Combine(directory, name, "Archivos", file)).Length);
            total += snapshotBytes;
            if (remove.Contains(name))
            {
                bytes += snapshotBytes;
                if (manifest.Version == SnapshotVersion)
                    selectedObjects.UnionWith(manifest.Files.Values);
            }
            else if (manifest.Version == SnapshotVersion)
                retained.UnionWith(manifest.Files.Values);
        }
        total += selectedObjects.Union(retained).Sum(hash => new FileInfo(ObjectPath(key, hash)).Length);
        selectedObjects.ExceptWith(retained);
        bytes += selectedObjects.Sum(hash => new FileInfo(ObjectPath(key, hash)).Length);
        return new SaveCleanup
        {
            Snapshots = names.Where(remove.Contains).ToArray(), Objects = selectedObjects.OrderBy(x => x).ToArray(),
            Bytes = bytes, TotalBytes = total
        };
    }

    public void ApplyCleanup(string executable, SaveCleanup expected)
    {
        string key = ProfileKey(executable);
        using (HoldProfile(executable, key))
        {
            RequireStopped(executable);
            var current = InspectCleanup(executable, key);
            if (!current.Snapshots.SequenceEqual(expected.Snapshots) ||
                !current.Objects.SequenceEqual(expected.Objects) || current.Bytes != expected.Bytes)
                throw new IOException("Las copias han cambiado desde la previsualización.");
            foreach (string name in current.Snapshots)
            {
                string path = Path.Combine(backups, key, name);
                string removal = path + ".limpieza.pendiente";
                Directory.Move(path, removal);
                RemoveStage(removal);
            }
            foreach (string hash in current.Objects)
            {
                string path = ObjectPath(key, hash);
                CheckOrdinaryPath(path);
                File.SetAttributes(path, FileAttributes.Normal);
                File.Delete(path);
            }
        }
    }

    private string ActiveFolder(string executable, string key)
    {
        string directory = ReadFolder(key);
        if (directory == null)
            throw new InvalidOperationException("Elige la carpeta activa de guardado.");
        return ValidateFolder(executable, directory);
    }

    private string ValidateFolder(string executable, string directory, bool allowMissing = false)
    {
        string path = FullPath(directory);
        if (String.Equals(path, FullPath(Path.GetPathRoot(path)), PathComparison) ||
            ContainsPath(path, FullPath(executable)) || ContainsPath(path, root) || ContainsPath(root, path))
            throw new InvalidOperationException("Selecciona una carpeta dedicada a partidas, separada del programa y de sus copias.");
        if (Directory.Exists(path))
            CheckOrdinaryPath(path);
        else if (allowMissing)
            CheckOrdinaryPath(Path.GetDirectoryName(path));
        else
            throw new DirectoryNotFoundException("La carpeta activa de guardado no existe: " + path);
        return path;
    }

    private void RequireStopped(string executable)
    {
        if (isRunning(executable) || (identity != null &&
            !String.Equals(identity, executable, PathComparison) && isRunning(identity)))
            throw new InvalidOperationException("Cierra el juego o emulador de este perfil antes de continuar.");
    }

    private string ReadFolder(string key)
    {
        string path = Path.Combine(profiles, key + ".txt");
        if (!File.Exists(path))
            return null;
        CheckOrdinaryPath(path);
        return FullPath(File.ReadAllText(path));
    }

    private static void WriteProfile(string path, string value)
    {
        string staged = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(staged, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                byte[] contents = Encoding.UTF8.GetBytes(value);
                stream.Write(contents, 0, contents.Length);
                stream.Flush(flushToDisk: true);
            }
            if (File.Exists(path))
            {
                CheckOrdinaryPath(path);
                File.Replace(staged, path, null);
            }
            else
                File.Move(staged, path);
        }
        finally
        {
            File.Delete(staged);
        }
    }

    private IDisposable Hold(string key)
    {
        string directory = Path.Combine(root, "Bloqueos");
        CreateOrdinaryDirectory(directory);
        string path = Path.Combine(directory, key + ".lock");
        if (File.Exists(path))
            CheckOrdinaryPath(path);
        return new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
    }

    private IDisposable HoldProfile(string executable, string key)
    {
        IDisposable lease = Hold(key);
        try
        {
            RecoverInterruptedRestore(executable, key);
            return lease;
        }
        catch
        {
            lease.Dispose();
            throw;
        }
    }

    private string JournalPath(string key)
    {
        return Path.Combine(profiles, key + ".restore");
    }

    private void RecoverInterruptedRestore(string executable, string key)
    {
        string journal = JournalPath(key);
        if (!File.Exists(journal))
            return;
        CheckOrdinaryPath(journal);
        string suffix = File.ReadAllText(journal);
        if (!Regex.IsMatch(suffix, @"\A[0-9]{8}-[0-9]{6}-[a-f0-9]{8}\z"))
            throw new IOException("El registro de restauración del perfil es inválido.");
        string path = ReadFolder(key);
        if (path == null)
            throw new IOException("No se encuentra la carpeta del perfil con una restauración pendiente.");
        string current = ValidateFolder(executable, path, allowMissing: true);
        string previous = current + ".RuFFy-anterior-" + suffix;
        if (!Directory.Exists(current))
        {
            RequireStopped(executable);
            CheckOrdinaryPath(previous);
            Directory.Move(previous, current);
        }
        RemoveStage(current + ".RuFFy-preparado-" + suffix);
        DeleteJournal(journal);
    }

    private static void DeleteJournal(string journal)
    {
        try { File.Delete(journal); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private static SaveManifest ReadTree(string directory, bool hashFiles = true)
    {
        CheckOrdinaryPath(directory);
        var result = new SaveManifest();
        var pending = new Stack<string>();
        pending.Push(directory);
        while (pending.Count > 0)
        {
            string current = pending.Pop();
            RejectReparsePoint(current);
            foreach (string child in Directory.EnumerateFileSystemEntries(current))
            {
                FileAttributes attributes = File.GetAttributes(child);
                if ((attributes & FileAttributes.ReparsePoint) != 0)
                    RejectReparsePoint(child);
                string relative = child.Substring(directory.Length + 1);
                if ((attributes & FileAttributes.Directory) != 0)
                {
                    result.Directories.Add(relative);
                    pending.Push(child);
                }
                else if (hashFiles)
                {
                    RejectReparsePoint(child);
                    using (var stream = new FileStream(child, FileMode.Open, FileAccess.Read, FileShare.Read))
                    using (var sha = SHA256.Create())
                    {
                        result.Files.Add(relative, BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", ""));
                    }
                }
            }
        }
        return result;
    }

    private static void CopyTree(string source, string destination, SaveManifest manifest)
    {
        CheckOrdinaryPath(source);
        CheckOrdinaryPath(Path.GetDirectoryName(destination));
        Directory.CreateDirectory(destination);
        foreach (string directory in manifest.Directories)
            Directory.CreateDirectory(Path.Combine(destination, directory));
        foreach (string name in manifest.Files.Keys)
        {
            string from = Path.Combine(source, name);
            CheckOrdinaryPath(from);
            File.Copy(from, Path.Combine(destination, name), overwrite: false);
        }
    }

    private static void VerifyTree(string source, SaveManifest expected)
    {
        SaveManifest actual = ReadTree(source);
        if (!new HashSet<string>(actual.Directories, StringComparer.Ordinal).SetEquals(expected.Directories) ||
            actual.Files.Count != expected.Files.Count ||
            expected.Files.Any(pair => !actual.Files.TryGetValue(pair.Key, out string hash) ||
                                       !String.Equals(hash, pair.Value, StringComparison.Ordinal)))
            throw new IOException("La verificación de archivos falló. Se conserva la carpeta activa.");
    }

    private static JavaScriptSerializer SaveJson()
    {
        return new JavaScriptSerializer { MaxJsonLength = Int32.MaxValue };
    }

    private static string UniqueSuffix()
    {
        return DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + "-" +
            Guid.NewGuid().ToString("N").Substring(0, 8);
    }

    private string ProfileKey(string executable)
    {
        if (String.IsNullOrWhiteSpace(executable) || !Path.IsPathRooted(executable))
            throw new ArgumentException("Este perfil necesita una ruta de ejecutable.");
        using (var sha = SHA256.Create())
        {
            string identity = FullPath(this.identity ?? executable).ToUpperInvariant();
            if (slot != null)
                identity += "\0" + slot.ToUpperInvariant();
            byte[] digest = sha.ComputeHash(Encoding.UTF8.GetBytes(identity));
            return BitConverter.ToString(digest).Replace("-", "");
        }
    }

    private static string FullPath(string path)
    {
        return Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
    }

    private static bool ContainsPath(string directory, string child)
    {
        return String.Equals(directory, child, PathComparison) ||
            child.StartsWith(directory + Path.DirectorySeparatorChar, PathComparison);
    }

    private static void CheckOrdinaryPath(string path)
    {
        for (string next = path; !String.IsNullOrEmpty(next); next = Path.GetDirectoryName(next))
            RejectReparsePoint(next);
    }

    private static void CreateOrdinaryDirectory(string path)
    {
        string parent = Path.GetDirectoryName(path);
        if (parent != null)
            CreateOrdinaryDirectory(parent);
        if (!Directory.Exists(path))
            Directory.CreateDirectory(path);
        RejectReparsePoint(path);
    }

    private static bool IsReparsePoint(string path)
    {
        return (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;
    }

    private static void RejectReparsePoint(string path)
    {
        if (IsReparsePoint(path))
            throw new IOException("No se permiten enlaces ni puntos de reanálisis en una carpeta de partidas: " + path);
    }

    private static void RemoveStage(string directory)
    {
        try
        {
            if (!Directory.Exists(directory))
                return;
            RejectReparsePoint(directory);
            foreach (string file in Directory.EnumerateFiles(directory))
            {
                RejectReparsePoint(file);
                File.SetAttributes(file, FileAttributes.Normal);
                File.Delete(file);
            }
            foreach (string child in Directory.EnumerateDirectories(directory))
                RemoveStage(child);
            Directory.Delete(directory);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}

internal sealed class SaveManifest
{
    public int Version { get; set; } = 1;
    public string Profile { get; set; }
    public string SourceDirectory { get; set; }
    public List<string> Directories { get; set; } = new List<string>();
    public Dictionary<string, string> Files { get; set; } = new Dictionary<string, string>(StringComparer.Ordinal);
}

internal sealed class SaveComparison
{
    public string[] Added { get; set; }
    public string[] Changed { get; set; }
    public string[] Removed { get; set; }
}

internal sealed class SaveCleanup
{
    public string[] Snapshots { get; set; }
    public string[] Objects { get; set; }
    public long Bytes { get; set; }
    public long TotalBytes { get; set; }
}
