using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

internal sealed class PortableLibraryRoot
{
    public string Id { get; set; }
    public string Location { get; set; }
    public string Volume { get; set; }
    public string RelativeFolder { get; set; }
    public string[] PreviousLocations { get; set; }
    public bool Enabled { get; set; }
}

internal sealed class PortableLibraryMap
{
    private readonly PortableLibraryRoot[] roots;
    private readonly Dictionary<string, string> mountedVolumes;
    private readonly Func<string, bool> directoryExists;

    public PortableLibraryMap(IEnumerable<PortableLibraryRoot> roots,
        Dictionary<string, string> mountedVolumes, Func<string, bool> directoryExists)
    {
        this.roots = roots.ToArray();
        this.mountedVolumes = mountedVolumes;
        this.directoryExists = directoryExists;
    }

    public static string LocalFolder(string path)
    {
        if (String.IsNullOrWhiteSpace(path) || path.Length < 3 || !Char.IsLetter(path[0]) ||
            path[1] != ':' || path[2] != '\\')
            throw new ArgumentException("Selecciona una carpeta de una unidad local con letra.");

        string full = Path.GetFullPath(path);
        string drive = Path.GetPathRoot(full);
        return full.Length == drive.Length ? drive : full.TrimEnd('\\', '/');
    }

    public static PortableLibraryRoot Anchor(string folder, string id, IEnumerable<string> prior,
        Func<string, string> volumeForDrive)
    {
        string location = LocalFolder(folder);
        string drive = Path.GetPathRoot(location);
        string volume = volumeForDrive(drive);
        if (String.IsNullOrEmpty(volume))
            throw new InvalidOperationException("Windows no identificÃƒÂ³ el volumen de esa carpeta.");

        return new PortableLibraryRoot
        {
            Id = id,
            Location = location,
            Volume = volume,
            RelativeFolder = location.Substring(drive.Length),
            PreviousLocations = prior.Distinct(StringComparer.OrdinalIgnoreCase).ToArray(),
            Enabled = true
        };
    }

    public string MountedFolder(PortableLibraryRoot root)
    {
        if (!mountedVolumes.TryGetValue(root.Volume, out string drive))
            return null;

        string folder = LocalFolder(Path.Combine(drive, root.RelativeFolder));
        return directoryExists(folder) ? folder : null;
    }

    public string AnchorFolder(PortableLibraryRoot root)
    {
        return mountedVolumes.TryGetValue(root.Volume, out string drive)
            ? LocalFolder(Path.Combine(drive, root.RelativeFolder))
            : null;
    }

    public string AvailabilityFingerprint()
    {
        return String.Join("|", roots.Select(root =>
        {
            string anchor = AnchorFolder(root);
            return root.Id + ":" + root.Enabled + ":" + anchor + ":" +
                (anchor != null && directoryExists(anchor));
        }));
    }

    public static bool Contains(string root, string path)
    {
        if (String.IsNullOrWhiteSpace(root) || String.IsNullOrWhiteSpace(path))
            return false;

        return String.Equals(path, root, StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith(root.EndsWith("\\", StringComparison.Ordinal) ? root : root + "\\",
                StringComparison.OrdinalIgnoreCase);
    }

    public static IEnumerable<string> KnownLocations(PortableLibraryRoot root)
    {
        yield return root.Location;
        foreach (string previous in root.PreviousLocations ?? Array.Empty<string>())
            yield return previous;
    }

    private (PortableLibraryRoot Root, string Source, bool Ambiguous) Match(string path)
    {
        if (String.IsNullOrWhiteSpace(path) || path.Length < 3 || path[1] != ':' || path[2] != '\\')
            return default;

        try { path = LocalFolder(path); }
        catch (Exception error) when (error is ArgumentException || error is NotSupportedException || error is PathTooLongException)
        {
            return default;
        }

        (PortableLibraryRoot Root, string Source, bool Ambiguous) best = default;
        void Consider(PortableLibraryRoot root, string candidate)
        {
            if (!Contains(candidate, path)) return;
            if (best.Source == null || candidate.Length > best.Source.Length)
                best = (root, candidate, false);
            else if (candidate.Length == best.Source.Length && best.Root != root)
                best.Ambiguous = true;
        }

        foreach (PortableLibraryRoot root in roots)
        {
            foreach (string candidate in KnownLocations(root))
                Consider(root, candidate);
            Consider(root, AnchorFolder(root));
        }
        return best;
    }

    public bool AppliesTo(PortableLibraryRoot root, Entry game)
    {
        return GamePaths(game).Any(path =>
        {
            var match = Match(path);
            return !match.Ambiguous && match.Root?.Id == root.Id;
        });
    }

    public string Issue(Entry game)
    {
        foreach (string path in GamePaths(game))
        {
            var (root, _, ambiguous) = Match(path);
            if (ambiguous)
                return "La ruta coincide con dos bibliotecas locales. Revisa sus ubicaciones en Gestionar plataformas.";
            if (root == null)
                continue;
            if (!root.Enabled)
                return "Biblioteca local retirada. Vuelve a activarla o reubÃƒÂ­cala en Gestionar plataformas.";
            if (AnchorFolder(root) == null)
                return "Unidad de la biblioteca desconectada. Conecta el volumen original o reubica la biblioteca.";
            if (MountedFolder(root) == null)
                return "Falta la carpeta de la biblioteca. ReubÃƒÂ­cala desde Gestionar plataformas.";
        }
        return "";
    }

    public bool IsTrusted(string executable)
    {
        if (String.IsNullOrWhiteSpace(executable))
            return false;
        string normalized = LocalFolder(executable);
        return !Match(normalized).Ambiguous &&
            roots.Any(root => root.Enabled && Contains(MountedFolder(root), normalized));
    }

    public Entry Resolve(Entry game)
    {
        string executable = ResolvePath(game.exe);
        string workingDirectory = ResolvePath(game.workingDirectory);
        string[] required = game.required?.Select(ResolvePath).ToArray();
        string[] arguments = game.args?.Select(ResolvePath).ToArray();
        if (executable == game.exe && workingDirectory == game.workingDirectory &&
            (required == null || required.SequenceEqual(game.required)) &&
            (arguments == null || arguments.SequenceEqual(game.args)))
            return game;

        return new Entry
        {
            id = game.id, title = game.title, originalTitle = game.originalTitle, aliases = game.aliases,
            genre = game.genre, series = game.series, seriesOrder = game.seriesOrder, releaseYear = game.releaseYear,
            tags = game.tags, hidden = game.hidden, contentKind = game.contentKind,
            system = game.system, engine = game.engine,
            ownedOnly = game.ownedOnly, exe = executable, saveProfileIdentity = game.saveProfileIdentity, workingDirectory = workingDirectory,
            args = arguments, required = required,
            shared = game.shared, process = game.process, note = game.note
        };
    }

    private string ResolvePath(string path)
    {
        var (root, source, ambiguous) = Match(path);
        if (ambiguous || root?.Enabled != true)
            return path;

        string target = MountedFolder(root);
        if (target == null)
            return path;

        string suffix = LocalFolder(path).Substring(source.Length).TrimStart('\\');
        return suffix.Length == 0 ? target : Path.Combine(target, suffix);
    }

    private static IEnumerable<string> GamePaths(Entry game)
    {
        yield return game.exe;
        yield return game.workingDirectory;
        foreach (string item in game.required ?? Array.Empty<string>())
            yield return item;
        foreach (string item in game.args ?? Array.Empty<string>())
            yield return item;
    }
}

internal partial class Program
{
    private static string PortableLibrariesPath => Path.Combine(Home, "Bibliotecas-locales.json");
    private static DateTime nextPortableProbe;
    private static Dictionary<string, string> knownVolumes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    private static PortableLibraryRoot[] portableRoots;
    private static PortableLibraryMap portableMap;
    private static string portableConfigWarning;
    private static readonly ConditionalWeakTable<Entry, Entry> portableOriginals = new ConditionalWeakTable<Entry, Entry>();

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool GetVolumeNameForVolumeMountPoint(string mount, StringBuilder volume, uint capacity);

    private static string VolumeAt(string drive)
    {
        var name = new StringBuilder(128);
        return GetVolumeNameForVolumeMountPoint(drive, name, (uint)name.Capacity) ? name.ToString() : null;
    }

    private static PortableLibraryRoot[] ParsePortableLibraries(string json)
    {
        if (String.IsNullOrWhiteSpace(json))
            return Array.Empty<PortableLibraryRoot>();
        PortableLibraryRoot[] roots = SteamJson().Deserialize<PortableLibraryRoot[]>(json) ??
            Array.Empty<PortableLibraryRoot>();
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (PortableLibraryRoot root in roots)
        {
            if (root == null || !Guid.TryParseExact(root.Id, "N", out _) || !ids.Add(root.Id) ||
                String.IsNullOrEmpty(root.Volume) || root.RelativeFolder == null)
                throw new InvalidDataException("La configuraciÃƒÂ³n de bibliotecas contiene una identificaciÃƒÂ³n invÃƒÂ¡lida.");
            string location = PortableLibraryMap.LocalFolder(root.Location);
            if (!String.Equals(location.Substring(Path.GetPathRoot(location).Length), root.RelativeFolder,
                StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("La configuraciÃƒÂ³n de una biblioteca no coincide con su carpeta de origen.");
            root.Location = location;
            root.PreviousLocations = (root.PreviousLocations ?? Array.Empty<string>())
                .Select(PortableLibraryMap.LocalFolder).ToArray();
        }
        return roots;
    }

    private static PortableLibraryRoot[] ReadPortableLibraries()
    {
        portableConfigWarning = null;
        try { return ParsePortableLibraries(LibraryUserState.Read(PortableLibrariesPath)); }
        catch (Exception error) when (error is InvalidDataException || error is ArgumentException ||
            error is InvalidOperationException || error is UnauthorizedAccessException || error is IOException)
        {
            portableConfigWarning = "Revisa la configuraciÃƒÂ³n de bibliotecas locales. " + error.Message;
            string backup = PortableLibrariesPath + ".bak";
            if (File.Exists(backup))
            {
                try { return ParsePortableLibraries(File.ReadAllText(backup)); }
                catch (Exception fallback) when (fallback is InvalidDataException || fallback is ArgumentException ||
                    fallback is InvalidOperationException || fallback is UnauthorizedAccessException || fallback is IOException) { }
            }
            return portableRoots ?? Array.Empty<PortableLibraryRoot>();
        }
    }

    private static PortableLibraryMap PortableLibraries(bool force = false)
    {
        if (portableMap == null || force || DateTime.UtcNow >= nextPortableProbe)
        {
            portableRoots = ReadPortableLibraries();
            if (portableRoots.Length > 0)
            {
                var volumes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (string drive in Directory.GetLogicalDrives())
                {
                    string volume = VolumeAt(drive);
                    if (volume != null && !volumes.ContainsKey(volume))
                        volumes.Add(volume, drive);
                }
                knownVolumes = volumes;
            }
            portableMap = new PortableLibraryMap(portableRoots, knownVolumes, Directory.Exists);
            nextPortableProbe = DateTime.UtcNow.AddSeconds(1);
        }
        return portableMap;
    }

    private static Entry OriginalPortableRoute(Entry game)
    {
        return portableOriginals.TryGetValue(game, out Entry original) ? original : game;
    }

    private static Entry ResolvePortableRoute(Entry game) => ResolvePortableRoute(game, PortableLibraries());

    private static Entry ResolvePortableRoute(Entry game, PortableLibraryMap map)
    {
        Entry original = OriginalPortableRoute(game);
        Entry result = map.Resolve(original);
        if (result != original)
            portableOriginals.Add(result, original);
        return result;
    }

    private static PortableLibraryMap PortableLibrariesForLaunch()
    {
        PortableLibraryMap current = PortableLibraries();
        return portableRoots.Length == 0 ? current : PortableLibraries(force: true);
    }

    private static void RefreshPortableVolumes() => PortableLibraries(true);

    private static System.Windows.Forms.Timer PortableLibraryMonitor(Action onChanged, ArcadeShellForm owner = null)
    {
        string previous = PortableLibraries().AvailabilityFingerprint();
        bool volumeChanged = false;
        void QueueVolumeRefresh()
        {
            if (portableRoots.Length > 0) volumeChanged = true;
        }

        var timer = new System.Windows.Forms.Timer { Interval = 2000 };
        if (owner != null)
        {
            owner.VolumeTopologyChanged += QueueVolumeRefresh;
            timer.Disposed += (_, _) => owner.VolumeTopologyChanged -= QueueVolumeRefresh;
        }
        timer.Tick += (_, _) =>
        {
            bool reconnect = volumeChanged;
            volumeChanged = false;
            string next = PortableLibraries(force: reconnect).AvailabilityFingerprint();
            if (reconnect || next != previous)
            {
                previous = next;
                onChanged();
            }
        };
        timer.Start();
        return timer;
    }

    private static void UpdatePortableLibraries(Func<PortableLibraryRoot[], PortableLibraryRoot[]> edit)
    {
        LibraryUserState.Update(PortableLibrariesPath, json => SteamJson().Serialize(edit(ParsePortableLibraries(json))));
        RefreshPortableVolumes();
    }

    private static void RestorePortableLibraries()
    {
        string backup = PortableLibrariesPath + ".bak";
        LibraryUserState.Update(PortableLibrariesPath, current =>
        {
            if (File.Exists(backup))
            {
                string previous = File.ReadAllText(backup);
                ParsePortableLibraries(previous);
                return previous;
            }
            if (ParsePortableLibraries(current).Length != 1)
                throw new InvalidOperationException("No hay una configuraciÃƒÂ³n anterior.");
            return "[]";
        });
        RefreshPortableVolumes();
    }

    private static bool PickPortableFolder(IWin32Window owner, out string path)
    {
        using (var dialog = new FolderBrowserDialog
        {
            Description = "Selecciona la carpeta de la biblioteca local.",
            ShowNewFolderButton = false
        })
        {
            bool accepted = dialog.ShowDialog(owner) == DialogResult.OK;
            path = accepted ? dialog.SelectedPath : null;
            if (accepted)
            {
                path = PortableLibraryMap.LocalFolder(path);
                string drive = Path.GetPathRoot(path);
                if (String.Equals(path, drive, StringComparison.OrdinalIgnoreCase))
                    throw new ArgumentException("Selecciona una carpeta dedicada para juegos dentro de esa unidad.");
                string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
                if (PortableLibraryMap.Contains(windows, path))
                    throw new ArgumentException("Selecciona una carpeta de juegos fuera del directorio de Windows.");
                for (string current = path; !String.Equals(current, drive, StringComparison.OrdinalIgnoreCase);
                    current = Path.GetDirectoryName(current))
                {
                    if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                        throw new IOException("Selecciona la carpeta fÃƒÂ­sica de la biblioteca.");
                }
            }
            return accepted;
        }
    }

    private static void ShowPortableLibraries(Form parent, IEnumerable<Entry> games)
    {
        Entry[] entries = games.Where(game => !game.ownedOnly).ToArray();
        using (var dialog = new Form
        {
            Text = "Bibliotecas locales",
            StartPosition = FormStartPosition.CenterParent,
            ClientSize = new Size(770, 425),
            MinimumSize = new Size(575, 375),
            BackColor = GSide,
            ForeColor = GInk,
            Font = Typeface(10f, FontStyle.Regular)
        })
        {
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(12) };
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var buttons = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = true };
            var list = new ListBox { Dock = DockStyle.Fill, HorizontalScrollbar = true, FormattingEnabled = true, AccessibleName = "Bibliotecas configuradas" };
            var status = GLabel("", 9f, GFog);
            status.Dock = DockStyle.Fill;
            status.AutoSize = true;
            layout.Controls.Add(buttons, 0, 0);
            layout.Controls.Add(list, 0, 1);
            layout.Controls.Add(status, 0, 2);
            dialog.Controls.Add(layout);

            list.Format += (_, e) =>
            {
                if (!(e.ListItem is PortableLibraryRoot root))
                    return;

                PortableLibraryMap map = PortableLibraries();
                string path = map.MountedFolder(root);
                string state = !root.Enabled ? "Retirada" : path != null ? "Disponible" :
                    map.AnchorFolder(root) == null ? "Unidad desconectada" : "Carpeta no encontrada";
                e.Value = root.Location + "  Ã‚Â·  " + state +
                    (path != null && !String.Equals(path, root.Location, StringComparison.OrdinalIgnoreCase) ? "  Ã‚Â·  " + path : "");
            };

            void RefreshList()
            {
                string selected = (list.SelectedItem as PortableLibraryRoot)?.Id;
                RefreshPortableVolumes();
                list.BeginUpdate();
                list.Items.Clear();
                list.Items.AddRange(portableRoots);
                int index = Array.FindIndex(portableRoots, root => root.Id == selected);
                if (list.Items.Count != 0)
                    list.SelectedIndex = Math.Max(0, index);
                list.EndUpdate();
                if (portableConfigWarning != null)
                    status.Text = portableConfigWarning;
            }

            void AddButton(string label, Action operation)
            {
                Button button = GButton(label);
                button.AutoSize = true;
                button.MinimumSize = new Size(110, 34);
                button.Click += (_, _) =>
                {
                    try { operation(); }
                    catch (Exception error) when (error is IOException || error is ArgumentException ||
                        error is InvalidOperationException || error is UnauthorizedAccessException)
                    {
                        status.Text = error.Message;
                    }
                };
                buttons.Controls.Add(button);
            }

            PortableLibraryRoot Selection()
            {
                return list.SelectedItem as PortableLibraryRoot ??
                    throw new InvalidOperationException("Selecciona una biblioteca.");
            }

            AddButton("AÃƒÂ±adir carpeta", () =>
            {
                if (!PickPortableFolder(dialog, out string folder))
                    return;
                PortableLibraryRoot root = PortableLibraryMap.Anchor(folder, Guid.NewGuid().ToString("N"),
                    Array.Empty<string>(), VolumeAt);
                UpdatePortableLibraries(current =>
                {
                    CheckPortableConflict(current, root);
                    return current.Concat(new[] { root }).ToArray();
                });
                status.Text = "Biblioteca registrada.";
                RefreshList();
            });
            AddButton("Reubicar", () =>
            {
                PortableLibraryRoot root = Selection();
                if (!PickPortableFolder(dialog, out string target))
                    return;
                PortableLibraryMap before = PortableLibraries(true);
                PortableLibraryRoot moved = PortableLibraryMap.Anchor(target, root.Id,
                    PortableLibraryMap.KnownLocations(root).Concat(new[] { before.AnchorFolder(root) })
                        .Where(x => x != null && !String.Equals(x, target, StringComparison.OrdinalIgnoreCase)), VolumeAt);
                CheckPortableConflict(portableRoots, moved);
                PortableLibraryMap after = new PortableLibraryMap(ReplacePortableRoot(portableRoots, root, moved),
                    knownVolumes, Directory.Exists);
                string[] changes = entries.Where(game => before.AppliesTo(root, game))
                    .Select(game => DescribePortableChange(game, before.Resolve(game), after.Resolve(game))).ToArray();
                if (!ConfirmPortableMove(dialog, root.Location, moved.Location, changes))
                    return;
                if (!Directory.Exists(moved.Location) || !String.Equals(moved.Volume,
                    VolumeAt(Path.GetPathRoot(moved.Location)), StringComparison.OrdinalIgnoreCase))
                    throw new IOException("La unidad de destino cambiÃƒÂ³. Vuelve a revisar la reubicaciÃƒÂ³n.");

                UpdatePortableLibraries(current =>
                {
                    CheckPortableConflict(current, moved);
                    return ReplacePortableRoot(current, root, moved);
                });
                status.Text = "Biblioteca reubicada. Fichas revisadas: " + changes.Length + ".";
                RefreshList();
            });
            AddButton("Retirar / reactivar", () =>
            {
                PortableLibraryRoot root = Selection();
                UpdatePortableLibraries(current => ReplacePortableRoot(current, root, new PortableLibraryRoot
                {
                    Id = root.Id, Location = root.Location, Volume = root.Volume, RelativeFolder = root.RelativeFolder,
                    PreviousLocations = root.PreviousLocations, Enabled = !root.Enabled
                }));
                status.Text = root.Enabled ? "Biblioteca retirada. Se conservan las fichas para revisiÃƒÂ³n." : "Biblioteca reactivada.";
                RefreshList();
            });
            AddButton("Deshacer ÃƒÂºltimo cambio", () =>
            {
                RestorePortableLibraries();
                status.Text = "ConfiguraciÃƒÂ³n anterior recuperada.";
                RefreshList();
            });
            AddButton("Actualizar estado", RefreshList);
            RefreshList();
            using (PortableLibraryMonitor(RefreshList))
                dialog.ShowDialog(parent);
        }
    }

    private static void CheckPortableConflict(IEnumerable<PortableLibraryRoot> roots, PortableLibraryRoot target)
    {
        foreach (PortableLibraryRoot root in roots.Where(root => root.Id != target.Id))
        {
            if (PortableLibraryMap.KnownLocations(root).Any(path =>
                PortableLibraryMap.Contains(path, target.Location) || PortableLibraryMap.Contains(target.Location, path)) ||
                (String.Equals(root.Volume, target.Volume, StringComparison.OrdinalIgnoreCase) &&
                 (PortableLibraryMap.Contains(@"X:\" + root.RelativeFolder, @"X:\" + target.RelativeFolder) ||
                  PortableLibraryMap.Contains(@"X:\" + target.RelativeFolder, @"X:\" + root.RelativeFolder))))
                throw new InvalidOperationException("La carpeta se solapa con una biblioteca o una ruta anterior ya registrada.");
        }
    }

    private static PortableLibraryRoot[] ReplacePortableRoot(PortableLibraryRoot[] roots,
        PortableLibraryRoot previous, PortableLibraryRoot replacement)
    {
        PortableLibraryRoot current = roots.SingleOrDefault(root => root.Id == previous.Id);
        if (current == null || SteamJson().Serialize(current) != SteamJson().Serialize(previous))
            throw new InvalidOperationException("La biblioteca cambiÃƒÂ³ en otra ventana. Actualiza el estado y vuelve a intentarlo.");

        return roots.Select(root => root.Id == previous.Id ? replacement : root).ToArray();
    }

    private static string DescribePortableChange(Entry game, Entry before, Entry after)
    {
        var text = new List<string> { game.title };
        void Add(string previous, string current)
        {
            if (!String.Equals(previous, current, StringComparison.OrdinalIgnoreCase))
                text.Add("  " + previous + "  Ã¢â€ â€™  " + current +
                    (!String.IsNullOrWhiteSpace(current) && !File.Exists(current) ? "  (falta en destino)" : ""));
        }
        Add(before.exe, after.exe);
        Add(before.workingDirectory, after.workingDirectory);
        for (int i = 0; i < (before.required?.Length ?? 0); i++)
            Add(before.required[i], after.required[i]);
        for (int i = 0; i < (before.args?.Length ?? 0); i++)
            Add(before.args[i], after.args[i]);
        return String.Join(Environment.NewLine, text);
    }

    private static bool ConfirmPortableMove(Form parent, string source, string destination, string[] changes)
    {
        using (var preview = new Form
        {
            Text = "Previsualizar reubicaciÃƒÂ³n",
            StartPosition = FormStartPosition.CenterParent,
            ClientSize = new Size(820, 480),
            BackColor = GSide
        })
        {
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(10) };
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var summary = GLabel(source + "  Ã¢â€ â€™  " + destination + "  Ã‚Â·  " + changes.Length + " fichas", 10f, GInk);
            summary.AutoSize = true;
            var details = new TextBox
            {
                Dock = DockStyle.Fill, ReadOnly = true, Multiline = true, WordWrap = false, ScrollBars = ScrollBars.Both,
                Text = String.Join(Environment.NewLine + Environment.NewLine, changes),
                AccessibleName = "Cambios en rutas de juegos"
            };
            var buttons = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill };
            Button apply = GButton("Aplicar reubicaciÃƒÂ³n", true);
            apply.AutoSize = true;
            apply.DialogResult = DialogResult.OK;
            Button cancel = GButton("Cancelar");
            cancel.AutoSize = true;
            cancel.DialogResult = DialogResult.Cancel;
            buttons.Controls.Add(apply);
            buttons.Controls.Add(cancel);
            layout.Controls.Add(summary, 0, 0);
            layout.Controls.Add(details, 0, 1);
            layout.Controls.Add(buttons, 0, 2);
            preview.Controls.Add(layout);
            preview.CancelButton = cancel;
            return preview.ShowDialog(parent) == DialogResult.OK;
        }
    }
}
