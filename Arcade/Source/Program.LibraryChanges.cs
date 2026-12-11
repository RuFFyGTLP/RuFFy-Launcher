using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

internal sealed class LibraryChangeBatch
{
    private string committed;
    private string pending;

    internal LibraryChangeBatch(string initial) { committed = initial; }

    internal bool Sample(string fingerprint)
    {
        if (String.Equals(fingerprint, committed, StringComparison.Ordinal))
        {
            pending = null;
            return false;
        }
        if (!String.Equals(fingerprint, pending, StringComparison.Ordinal))
        {
            pending = fingerprint;
            return false;
        }
        committed = fingerprint;
        pending = null;
        return true;
    }
}

internal partial class Program
{
    private static readonly Regex LiveSteamLibraryPath = new Regex(
        "(?im)^\\s*\"path\"\\s+\"((?:\\\\.|[^\"\\\\])*)\"\\s*$", RegexOptions.Compiled);
    private static readonly Regex LiveManifestName = new Regex(
        @"^appmanifest_(\d+)\.acf$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private const string SteamRegistryPath = @"Software\Valve\Steam";

    private sealed class LiveSteamGame
    {
        internal string Id;
        internal string Title;
        internal string Manifest;
        internal string Folder;
        internal int Flags;
    }

    private static string SteamDirectory()
    {
        var roots = new List<string>();
        foreach (RegistryKey hive in new[] { Registry.CurrentUser, Registry.LocalMachine })
        {
            foreach (string path in new[] { SteamRegistryPath, @"Software\WOW6432Node\Valve\Steam" })
            {
                try
                {
                    using RegistryKey key = hive.OpenSubKey(path, false);
                    if (key != null)
                    {
                        roots.Add(key.GetValue("SteamPath") as string);
                        roots.Add(key.GetValue("InstallPath") as string);
                    }
                }
                catch (Exception error) when (error is IOException || error is UnauthorizedAccessException ||
                    error is System.Security.SecurityException) { }
            }
        }
        string fallback = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        if (!String.IsNullOrEmpty(fallback)) roots.Add(Path.Combine(fallback, "Steam"));
        return roots.Select(ExistingLocalPath).Where(x => x != null)
            .FirstOrDefault(path => File.Exists(Path.Combine(path, "steam.exe")));
    }

    private static bool IsDetectedSteamClient(string executable)
    {
        string root = SteamDirectory();
        return root != null && String.Equals(executable, Path.Combine(root, "steam.exe"), StringComparison.OrdinalIgnoreCase);
    }

    private static string ExistingLocalPath(string path)
    {
        if (String.IsNullOrWhiteSpace(path) || !Regex.IsMatch(path, @"^(?:[A-Za-z]:[\\/]|\\\\[^\\]+\\[^\\]+)"))
            return null;
        try { return Path.GetFullPath(path); }
        catch (Exception error) when (error is ArgumentException || error is NotSupportedException || error is IOException)
        {
            return null;
        }
    }

    private static IEnumerable<string> SteamManifestRoots(string steam, string overrideFile)
    {
        var roots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (steam != null)
        {
            roots.Add(steam);
            string manifest = TryReadSmallFile(Path.Combine(steam, @"steamapps\libraryfolders.vdf"));
            if (manifest != null)
            {
                foreach (Match match in LiveSteamLibraryPath.Matches(manifest))
                {
                    string path = ExistingLocalPath(match.Groups[1].Value.Replace(@"\\", @"\"));
                    if (path != null) roots.Add(path);
                }
            }
        }
        try
        {
            string json = TryReadSmallFile(overrideFile);
            if (json != null)
            {
                foreach (string folder in SteamJson().Deserialize<string[]>(json) ?? Array.Empty<string>())
                {
                    string path = ExistingLocalPath(folder);
                    if (path != null) roots.Add(path);
                }
            }
        }
        catch (Exception error) when (error is ArgumentException || error is InvalidOperationException) { }
        return roots.Select(root => Path.Combine(root, "steamapps"));
    }

    private static string TryReadSmallFile(string path)
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            if (stream.Length > 4 * 1024 * 1024) return null;
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd();
        }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException) { return null; }
    }

    private static LiveSteamGame ReadLiveSteamGame(string path)
    {
        Match name = LiveManifestName.Match(Path.GetFileName(path));
        if (!name.Success || !UInt32.TryParse(name.Groups[1].Value, out uint id) || id == 0) return null;
        string manifest = TryReadSmallFile(path);
        if (manifest == null || SteamField(manifest, "appid") != name.Groups[1].Value) return null;
        string directory = SteamField(manifest, "installdir");
        string title = SteamField(manifest, "name");
        if (String.IsNullOrWhiteSpace(directory) || directory.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
            directory == "." || directory == ".." || String.IsNullOrWhiteSpace(title) ||
            !Int32.TryParse(SteamField(manifest, "StateFlags"), NumberStyles.None, CultureInfo.InvariantCulture, out int flags))
            return null;
        return new LiveSteamGame
        {
            Id = name.Groups[1].Value, Title = title, Manifest = path, Flags = flags,
            Folder = Path.Combine(Path.GetDirectoryName(path), "common", directory)
        };
    }

    private static void MergeLiveSteamInstalls(List<Entry> games)
    {
        string steam = SteamDirectory();
        if (steam == null) return;
        MergeLiveSteamInstalls(games, steam, SteamManifestRoots(steam, SteamFoldersPath));
    }

    private static void MergeLiveSteamInstalls(List<Entry> games, string steam, IEnumerable<string> roots)
    {
        var installed = roots.SelectMany(root => StoreFiles(root, "appmanifest_*.acf"))
            .Select(ReadLiveSteamGame).Where(item => item != null && HasSteamGameFiles(item.Folder))
            .GroupBy(item => item.Id).Where(group => group.Count() == 1)
            .ToDictionary(group => group.Key, group => group.Single(), StringComparer.OrdinalIgnoreCase);
        var known = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var ids = new HashSet<string>(games.Select(game => game.id), StringComparer.OrdinalIgnoreCase);
        string client = Path.Combine(steam, "steam.exe");
        foreach (Entry entry in games)
        {
            bool local = IsSteamEntry(entry);
            if (!local && (!entry.ownedOnly || !entry.id.StartsWith("owned-steam-", StringComparison.Ordinal))) continue;
            string id = local ? entry.args[1] : entry.id.Substring("owned-steam-".Length);
            known.Add(id);
            if (!installed.TryGetValue(id, out LiveSteamGame install)) continue;
            if (local)
            {
                string manifest = SteamManifest(entry);
                if (manifest == null || File.Exists(manifest) || entry.required?.Length != 1) continue;
                entry.required = new[] { install.Manifest };
                if (!File.Exists(entry.exe)) entry.exe = client;
                continue;
            }
            ApplyLiveSteamGame(entry, install, client);
        }

        foreach (LiveSteamGame install in installed.Values.Where(item => !known.Contains(item.Id)))
        {
            string id = "steam-" + install.Id;
            if (!ids.Add(id)) continue;
            var entry = new Entry { id = id, title = install.Title, system = "PC" };
            ApplyLiveSteamGame(entry, install, client);
            games.Add(entry);
        }
    }

    private static bool HasSteamGameFiles(string folder)
    {
        try { return Directory.Exists(folder) && Directory.EnumerateFileSystemEntries(folder).Any(); }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException) { return false; }
    }

    private static void ApplyLiveSteamGame(Entry entry, LiveSteamGame game, string client)
    {
        entry.exe = client;
        entry.args = new[] { "-applaunch", game.Id };
        entry.required = new[] { game.Manifest };
        entry.shared = true;
        entry.ownedOnly = false;
        entry.engine = (game.Flags & 4) == 0 || (game.Flags & 2) != 0 ? "Steam (requiere actualización)" : "Steam";
        entry.note = "Instalación detectada por su AppID de Steam.";
    }

    private static readonly string[] WatchedLibraryFiles =
    {
        "Catalogo.json", "Juegos-manuales.json", "Metadatos-manuales.json", "Rutas-manuales.json",
        "Bibliotecas-locales.json", "Bibliotecas-Steam.json", "Steam-biblioteca-local.json", "Galaxy-bibliotecas-locales.json"
    };

    private static string LibraryFingerprint(string home, IReadOnlyList<Entry> games,
        IEnumerable<LocalStoreInstallation> epicInstallations = null)
    {
        var stamps = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        void Stamp(string path)
        {
            if (String.IsNullOrWhiteSpace(path)) return;
            try
            {
                var info = new FileInfo(path);
                if (info.Exists)
                    stamps.Add(path + "|" + info.LastWriteTimeUtc.Ticks.ToString(CultureInfo.InvariantCulture) + "|" + info.Length.ToString(CultureInfo.InvariantCulture));
                else
                    stamps.Add(path + (Directory.Exists(path) ? "|directorio" : "|ausente"));
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is ArgumentException) { }
        }

        foreach (string name in WatchedLibraryFiles) Stamp(Path.Combine(home, name));
        foreach (Entry entry in games)
        {
            Stamp(entry.exe);
            Stamp(entry.workingDirectory);
            foreach (string file in entry.required ?? Array.Empty<string>()) Stamp(file);
        }
        string steam = SteamDirectory();
        if (steam != null)
        {
            Stamp(Path.Combine(steam, "steam.exe"));
            Stamp(Path.Combine(steam, @"steamapps\libraryfolders.vdf"));
        }
        foreach (string root in SteamManifestRoots(steam, Path.Combine(home, "Bibliotecas-Steam.json")))
        {
            foreach (string manifest in StoreFiles(root, "appmanifest_*.acf"))
            {
                Stamp(manifest);
                LiveSteamGame game = ReadLiveSteamGame(manifest);
                if (game != null)
                    stamps.Add(game.Folder + (HasSteamGameFiles(game.Folder) ? "|instalación" : "|sin archivos"));
            }
        }
        string epic = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            @"Epic\EpicGamesLauncher\Data\Manifests");
        foreach (string file in StoreFiles(epic, "*.item")) Stamp(file);
        foreach (LocalStoreInstallation install in epicInstallations ?? ReadEpicInstallations())
        {
            Stamp(install.Executable);
            stamps.Add("epic|" + install.Identity + "|" + install.Shortcut);
            if (install.Shortcut != null)
                Stamp(install.Shortcut);
        }
        foreach (var install in ReadGogInstallations()) Stamp(install.Executable);
        try
        {
            using RegistryKey packages = Registry.CurrentUser.OpenSubKey(
                @"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages");
            if (packages != null)
                foreach (string package in packages.GetSubKeyNames()) stamps.Add("appx|" + package);
        }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException ||
            error is System.Security.SecurityException) { }
        using var sha = SHA256.Create();
        return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(String.Join("\n", stamps))));
    }

    private static Timer LibraryChangeMonitor(Func<IEnumerable<Entry>> games, Action onChanged)
    {
        var timer = new Timer { Interval = 2000 };
        LibraryChangeBatch batch = null;
        bool running = false;
        bool disposed = false;
        timer.Disposed += (_, _) => disposed = true;
        Entry[] WatchedEntries()
        {
            return games().Where(entry => !String.IsNullOrEmpty(entry.exe) ||
                !String.IsNullOrEmpty(entry.workingDirectory) || entry.required?.Length > 0)
                .Select(ResolvePortableRoute).ToArray();
        }
        async Task Probe()
        {
            if (running) return;
            running = true;
            try
            {
                Entry[] entries = WatchedEntries();
                string home = Home;
                string snapshot = await Task.Run(() => LibraryFingerprint(home, entries));
                if (disposed) return;
                if (batch == null) batch = new LibraryChangeBatch(snapshot);
                else if (batch.Sample(snapshot))
                {
                    onChanged();
                    // A loaded game may add executable paths to the monitored set.
                    // Keep the accepted fingerprint if another external write arrived during the reload.
                    string samePaths = await Task.Run(() => LibraryFingerprint(home, entries));
                    if (!disposed && samePaths == snapshot)
                    {
                        Entry[] refreshed = WatchedEntries();
                        string updated = await Task.Run(() => LibraryFingerprint(home, refreshed));
                        if (!disposed) batch = new LibraryChangeBatch(updated);
                    }
                }
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException ||
                error is InvalidOperationException || error is System.Security.SecurityException) { }
            finally { running = false; }
        }
        timer.Tick += async (_, _) => await Probe();
        timer.Start();
        _ = Probe();
        return timer;
    }

    private static void VerifyLibraryChanges()
    {
        var changes = new LibraryChangeBatch("inicial");
        if (changes.Sample("instalación parcial") || changes.Sample("instalación completa") ||
            !changes.Sample("instalación completa") || changes.Sample("instalación completa") ||
            changes.Sample("archivo temporal") || changes.Sample("instalación completa"))
            throw new InvalidOperationException("La observación no agrupó la ráfaga de escrituras.");

        string fixture = Path.Combine(Path.GetTempPath(), "Ruffy-SteamWatch-" + Guid.NewGuid().ToString("N"));
        try
        {
            string apps = Path.Combine(fixture, "steamapps");
            string gameFolder = Path.Combine(apps, "common", "Fixture");
            Directory.CreateDirectory(gameFolder);
            string manifest = Path.Combine(apps, "appmanifest_4589.acf");
            File.WriteAllText(manifest, "\"appid\" \"4589\"\r\n\"name\" \"Juego de prueba\"\r\n" +
                "\"installdir\" \"Fixture\"\r\n\"StateFlags\" \"4\"\r\n");
            var entry = new Entry { id = "owned-steam-4589", title = "Mi nombre", ownedOnly = true };
            var games = new List<Entry> { entry };
            MergeLiveSteamInstalls(games, fixture, new[] { apps });
            if (!entry.ownedOnly)
                throw new InvalidOperationException("Se dio por instalada una carpeta de Steam vacía.");
            File.WriteAllText(Path.Combine(gameFolder, "datos.fixture"), "Datos sintéticos");
            MergeLiveSteamInstalls(games, fixture, new[] { apps });
            if (games.Count != 1 || entry.ownedOnly || entry.id != "owned-steam-4589" ||
                entry.title != "Mi nombre" || SteamRequirement(entry) != "")
                throw new InvalidOperationException("La instalación Steam detectada no se vinculó a su ficha.");
            File.Move(manifest, manifest + ".retirado");
            if (SteamRequirement(entry) == "")
                throw new InvalidOperationException("Se mantuvo disponible una instalación de Steam retirada.");
        }
        finally
        {
            string apps = Path.Combine(fixture, "steamapps");
            string manifest = Path.Combine(apps, "appmanifest_4589.acf");
            foreach (string file in new[] { manifest, manifest + ".retirado", Path.Combine(apps, "common", "Fixture", "datos.fixture") })
                if (File.Exists(file)) File.Delete(file);
            foreach (string directory in new[] { Path.Combine(apps, "common", "Fixture"),
                Path.Combine(apps, "common"), apps, fixture })
                if (Directory.Exists(directory)) Directory.Delete(directory);
        }
    }
}
