using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

internal sealed class DetectedSoftware
{
    public string Name { get; set; }
    public string Category { get; set; }
    public string Detail { get; set; }
    public string Version { get; set; }
    public string Path { get; set; }
    public bool Console { get; set; }
}

internal partial class Program
{
    private const string EmulatorCategory = "Emuladores";
    private const string PortCategory = "Herramientas para portar a PC";
    private const string CreationCategory = "Creación y desarrollo";
    private const string OtherSoftwareCategory = "Otras utilidades";
    private static readonly string[] SoftwareCategories = { EmulatorCategory, PortCategory, CreationCategory, OtherSoftwareCategory };

    private sealed class SoftwareRule
    {
        internal Regex File;
        internal string Name, Category, Detail;
        internal bool Console;
    }

    private static readonly SoftwareRule[] SoftwareRules = BuildSoftwareRules();
    private static readonly HashSet<string> trustedSoftware = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    private static event Action SoftwareListChanged;

    private static string SoftwareListPath => Path.Combine(Home, "Software-detectado.json");
    private static bool IsSoftware(Entry entry)
    {
        LibraryContentKind kind = ContentKind(entry);
        return kind == LibraryContentKind.Software || kind == LibraryContentKind.Tool;
    }
    private static bool IsDetectedSoftware(Entry entry) => entry.id?.StartsWith("software-", StringComparison.Ordinal) == true;
    private static bool IsConsoleTool(Entry entry) => IsDetectedSoftware(entry) && entry.tags?.Contains("consola") == true;
    private static bool IsTrustedSoftwarePath(Entry entry, string file) => IsDetectedSoftware(entry) && trustedSoftware.Contains(file);

    private static string SoftwareCategory(Entry entry) =>
        IsDetectedSoftware(entry) && SoftwareCategories.Contains(entry.genre) ? entry.genre :
        PlainTitle(entry.title).StartsWith("rpg ", StringComparison.Ordinal) || PlainTitle(entry.title).StartsWith("appgamekit", StringComparison.Ordinal)
            ? CreationCategory : OtherSoftwareCategory;

    private static SoftwareRule[] BuildSoftwareRules()
    {
        var rules = new List<SoftwareRule>();
        void Add(string files, string name, string category, string detail, bool console = false) => rules.Add(new SoftwareRule
        {
            File = new Regex(@"\A(?:" + files + @")\.exe\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant),
            Name = name, Category = category, Detail = detail, Console = console
        });
        void Emulator(string files, string name, string system) => Add(files, name, EmulatorCategory, system);
        void Port(string files, string name, string detail, bool console = false) => Add(files, name, PortCategory, detail, console);

        Emulator("dolphin(?:qt2|emu)?", "Dolphin", "GameCube y Wii");
        Emulator("cemu", "Cemu", "Wii U");
        Emulator("fritchii|lichii", "Fritchii", "Switch y Switch 2");
        Emulator("yuzu", "yuzu", "Switch");
        Emulator("suyu", "suyu", "Switch");
        Emulator("sudachi", "Sudachi", "Switch");
        Emulator("torzu", "Torzu", "Switch");
        Emulator("citron", "Citron", "Switch");
        Emulator("ryujinx(?:\\.ava)?", "Ryujinx", "Switch");
        Emulator("citra(?:-qt)?", "Citra", "Nintendo 3DS");
        Emulator("azahar(?:-qt)?", "Azahar", "Nintendo 3DS");
        Emulator("lime3ds(?:-gui)?", "Lime3DS", "Nintendo 3DS");
        Emulator("melonds", "melonDS", "Nintendo DS");
        Emulator("desmume.*", "DeSmuME", "Nintendo DS");
        Emulator("mgba", "mGBA", "Game Boy Advance");
        Emulator("visualboyadvance.*", "VisualBoyAdvance", "Game Boy Advance");
        Emulator("snes9x.*", "Snes9x", "Super Nintendo");
        Emulator("bsnes", "bsnes", "Super Nintendo");
        Emulator("mesen", "Mesen", "NES y Super Nintendo");
        Emulator("fceux(?:64)?", "FCEUX", "NES");
        Emulator("project64", "Project64", "Nintendo 64");
        Emulator("simple64(?:-gui)?", "simple64", "Nintendo 64");
        Emulator("rosalies? mupen gui|rmg", "Rosalie's Mupen GUI", "Nintendo 64");
        Emulator("rpcs3", "RPCS3", "PlayStation 3");
        Emulator("pcsx2(?:-qt)?.*", "PCSX2", "PlayStation 2");
        Emulator("duckstation.*", "DuckStation", "PlayStation");
        Emulator("epsxe", "ePSXe", "PlayStation");
        Emulator("ppssppwindows(?:64)?", "PPSSPP", "PSP");
        Emulator("vita3k", "Vita3K", "PlayStation Vita");
        Emulator("shadps4.*", "shadPS4", "PlayStation 4");
        Emulator("xemu", "xemu", "Xbox");
        Emulator("xenia(?:[_-]canary)?", "Xenia", "Xbox 360");
        Emulator("flycast", "Flycast", "Dreamcast");
        Emulator("redream", "redream", "Dreamcast");
        Emulator("mednafen", "Mednafen", "Varios sistemas");
        Emulator("retroarch", "RetroArch", "Varios sistemas");
        Emulator("emuhawk", "BizHawk", "Varios sistemas");
        Emulator("mame(?:64)?", "MAME", "Recreativas");
        Emulator("dosbox(?:-x|-staging)?", "DOSBox", "MS-DOS");
        Emulator("scummvm", "ScummVM", "Aventuras clásicas");
        Emulator("hd-player", "BlueStacks", "Android");
        Emulator("dnplayer", "LDPlayer", "Android");

        Port("dolphintool", "DolphinTool", "Convierte discos de GameCube y Wii", true);
        Port("n64recomp", "N64Recomp", "Recompila juegos de Nintendo 64", true);
        Port("xenonrecomp", "XenonRecomp", "Recompila juegos de Xbox 360", true);
        Port("xenosrecomp", "XenosRecomp", "Convierte gráficos de Xbox 360", true);
        Port("hactool(?:net)?|nstool", "hactool", "Extrae contenido de Switch", true);
        Port("nsz", "NSZ", "Comprime contenido de Switch", true);
        Port("chdman", "chdman", "Convierte imágenes de disco", true);
        Port("extract-xiso", "extract-xiso", "Extrae discos de Xbox", true);
        Port("wit", "Wiimms ISO Tools", "Gestiona discos de Wii", true);
        Port("unrealpak", "UnrealPak", "Empaqueta contenido de Unreal", true);
        Port("umodel(?:_64)?", "UE Viewer", "Explora contenido de Unreal", true);
        Port("fmodel", "FModel", "Explora contenido de Unreal");
        Port("assetripper(?:\\.gui.*)?", "AssetRipper", "Extrae proyectos de Unity");
        Port("assetstudio(?:gui|modgui)?", "AssetStudio", "Explora contenido de Unity");
        Port("uabea(?:valonia)?", "UABEA", "Edita contenido de Unity");
        Port("ida(?:64|q|q64)?", "IDA", "Analiza ejecutables");
        Port("dnspy", "dnSpy", "Analiza programas .NET");
        Port("ilspy", "ILSpy", "Analiza programas .NET");
        Port("x(?:32|64)dbg", "x64dbg", "Depura ejecutables");

        Add("blender", "Blender", CreationCategory, "Modelado y animación 3D");
        Add("godot(?:_v[\\d.]+-\\w+_win(?:32|64|dows_arm64))?", "Godot", CreationCategory, "Motor de videojuegos");
        Add("unity hub", "Unity Hub", CreationCategory, "Motor de videojuegos");
        Add("rpgmaker(?:mv|mz)?|rpgmz|rpgmv", "RPG Maker", CreationCategory, "Creación de juegos de rol");
        Add("gamemaker(?:studio)?", "GameMaker", CreationCategory, "Motor de videojuegos");
        return rules.ToArray();
    }

    // Backups and leftovers of an update are not programs the user would open.
    private static readonly Regex IgnoredSoftwareFolder = new Regex(
        @"\A(?:\$.*|.*backups?|.*respaldos?.*|.*-antes-.*|update-old|old|prueba-.*|temp|tmp|cache|node_modules|licenses|\.git|windowsapps|webcache|shadercache)\z",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static IEnumerable<(string Folder, int Depth)> SoftwareRoots()
    {
        foreach (DriveInfo drive in DriveInfo.GetDrives())
        {
            bool ready;
            try { ready = drive.DriveType == DriveType.Fixed && drive.IsReady; }
            catch (IOException) { continue; }
            if (!ready) continue;
            foreach (string name in new[] { "Games", "ISO Games", "Juegos", "Emuladores", "Emulators", "Emulation", "Emulación", "ROMs", "RetroArch", "RetroArch-Win64" })
                yield return (Path.Combine(drive.Name, name), 5);
        }
        string Special(Environment.SpecialFolder folder) => Environment.GetFolderPath(folder);
        yield return (Special(Environment.SpecialFolder.ProgramFiles), 3);
        yield return (Special(Environment.SpecialFolder.ProgramFilesX86), 2);
        string local = Special(Environment.SpecialFolder.LocalApplicationData);
        yield return (Path.Combine(local, "Programs"), 3);
        yield return (Path.Combine(local, "Microsoft", "WinGet", "Packages"), 3);
        foreach (string name in new[] { "yuzu", "suyu", "citra", "Ryujinx" }) yield return (Path.Combine(local, name), 2);
    }

    private static List<DetectedSoftware> ScanSoftware(IEnumerable<(string Folder, int Depth)> roots, CancellationToken token)
    {
        var found = new Dictionary<string, DetectedSoftware>(StringComparer.OrdinalIgnoreCase);
        var pending = new Stack<(string Folder, int Depth)>(roots.Where(root => !String.IsNullOrEmpty(root.Folder)));
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        while (pending.Count > 0 && visited.Count < 40000)
        {
            token.ThrowIfCancellationRequested();
            var (folder, depth) = pending.Pop();
            if (!visited.Add(folder)) continue;
            string[] files, children;
            try
            {
                if (!Directory.Exists(folder)) continue;
                files = Directory.GetFiles(folder, "*.exe");
                children = Directory.GetDirectories(folder);
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException) { continue; }

            // A port kit keeps its installer next to the recompiler and the compiler it uses.
            var names = new HashSet<string>(children.Select(Path.GetFileName), StringComparer.OrdinalIgnoreCase);
            string kit = names.Contains("recomp") && (names.Contains("llvm") || names.Contains("tools"))
                ? files.FirstOrDefault(file => Path.GetFileNameWithoutExtension(file).EndsWith("Setup", StringComparison.OrdinalIgnoreCase)) : null;
            if (kit != null)
            {
                found[kit] = new DetectedSoftware
                {
                    Name = "Kit de port " + Regex.Replace(Path.GetFileNameWithoutExtension(kit), "[-_ ]?Setup$", "", RegexOptions.IgnoreCase),
                    Category = PortCategory, Detail = "Genera la versión para PC", Version = SoftwareVersion(kit), Path = kit
                };
                continue;
            }
            foreach (string file in files)
            {
                SoftwareRule rule = SoftwareRules.FirstOrDefault(candidate => candidate.File.IsMatch(Path.GetFileName(file)));
                if (rule == null) continue;
                // Several launchers of one program in the same folder are one installation.
                if (found.Values.Any(other => other.Name == rule.Name && String.Equals(Path.GetDirectoryName(other.Path), folder, StringComparison.OrdinalIgnoreCase))) continue;
                found[file] = new DetectedSoftware
                {
                    Name = rule.Name, Category = rule.Category, Detail = rule.Detail, Console = rule.Console,
                    Version = SoftwareVersion(file), Path = file
                };
            }
            if (depth == 0) continue;
            foreach (string child in children)
            {
                if (IgnoredSoftwareFolder.IsMatch(Path.GetFileName(child))) continue;
                try { if ((File.GetAttributes(child) & FileAttributes.ReparsePoint) != 0) continue; }
                catch (Exception error) when (error is IOException || error is UnauthorizedAccessException) { continue; }
                pending.Push((child, depth - 1));
            }
        }
        return found.Values.OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(item => item.Path, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static string SoftwareVersion(string file)
    {
        try
        {
            string version = FileVersionInfo.GetVersionInfo(file).ProductVersion?.Trim();
            if (!String.IsNullOrEmpty(version) && version.Length <= 24 && version.Any(Char.IsDigit) && version.Any(ch => ch >= '1' && ch <= '9')) return version;
        }
        catch (IOException) { }
        // Without a version, the nearest folder that carries a number tells the copies apart.
        string folder = Path.GetDirectoryName(file);
        for (int level = 0; level < 3 && !String.IsNullOrEmpty(folder); level++, folder = Path.GetDirectoryName(folder))
            if (Regex.IsMatch(Regex.Replace(Path.GetFileName(folder), @"(?:x|win|amd)(?:32|64|86)", "", RegexOptions.IgnoreCase), @"\d"))
                return Path.GetFileName(folder);
        folder = Path.GetDirectoryName(file);
        bool named = Path.GetFileName(folder).Trim('_').Equals(Path.GetFileNameWithoutExtension(file), StringComparison.OrdinalIgnoreCase);
        string parent = named ? Path.GetFileName(Path.GetDirectoryName(folder)) : null;
        return String.IsNullOrEmpty(parent) ? Path.GetFileName(folder) : parent;
    }

    private static List<DetectedSoftware> ReadSoftwareList()
    {
        try
        {
            string json = LibraryUserState.Read(SoftwareListPath);
            if (!String.IsNullOrWhiteSpace(json))
                return (SteamJson().Deserialize<List<DetectedSoftware>>(json) ?? new List<DetectedSoftware>())
                    .Where(item => item != null && !String.IsNullOrWhiteSpace(item.Name) && !String.IsNullOrWhiteSpace(item.Path)).ToList();
        }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException ||
            error is ArgumentException || error is InvalidOperationException) { }
        return new List<DetectedSoftware>();
    }

    // Returns true when the list on disk changed.
    private static bool RefreshSoftwareList(CancellationToken token)
    {
        string json = SteamJson().Serialize(ScanSoftware(SoftwareRoots(), token));
        if (File.Exists(SoftwareListPath) && LibraryUserState.Read(SoftwareListPath) == json) return false;
        WriteAtomic(SoftwareListPath, json);
        return true;
    }

    private static void MergeDetectedSoftware(List<Entry> entries)
    {
        trustedSoftware.Clear();
        foreach (DetectedSoftware item in ReadSoftwareList())
        {
            string file;
            try { file = Path.GetFullPath(item.Path); }
            catch (Exception error) when (error is ArgumentException || error is NotSupportedException || error is PathTooLongException) { continue; }
            bool kit = item.Name.StartsWith("Kit de port ", StringComparison.Ordinal);
            if (!kit && !SoftwareRules.Any(rule => rule.File.IsMatch(Path.GetFileName(file)))) continue;
            if (!File.Exists(file)) continue;
            trustedSoftware.Add(file);
            string hash;
            using (SHA256 sha = SHA256.Create())
                hash = BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(file.ToUpperInvariant())), 0, 6).Replace("-", "").ToLowerInvariant();
            var entry = new Entry
            {
                id = "software-" + hash, title = item.Name, contentKind = "software", genre = item.Category,
                system = item.Detail, engine = item.Version ?? "", exe = file, args = Array.Empty<string>(),
                required = Array.Empty<string>(), workingDirectory = Path.GetDirectoryName(file), shared = true,
                tags = item.Console ? new[] { "consola" } : Array.Empty<string>(),
                note = item.Category + " · " + file
            };
            entries.Add(entry);
            CaptureMetadataValues(entry, "Detección de software");
        }
    }

    private static void StartSoftwareScan()
    {
        if (IsArcadeDemo) return;
        Task.Run(() =>
        {
            Thread.CurrentThread.Priority = ThreadPriority.BelowNormal;
            try
            {
                if (RefreshSoftwareList(CancellationToken.None)) SoftwareListChanged?.Invoke();
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException) { LogArcadeError(error); }
            finally { Thread.CurrentThread.Priority = ThreadPriority.Normal; }
        });
    }

    private static void VerifySoftwareDetection()
    {
        string root = Path.Combine(Path.GetTempPath(), "RuFFyArcade-Software-" + Guid.NewGuid().ToString("N"));
        try
        {
            void Touch(params string[] parts)
            {
                string file = Path.Combine(new[] { root }.Concat(parts).ToArray());
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                File.WriteAllBytes(file, new byte[] { 1 });
            }
            Touch("Motor 2609", "Dolphin.exe");
            Touch("Motor 2609", "DolphinTool.exe");
            Touch("Motor 2609", "Juego.exe");
            Touch("backups", "Cemu.exe");
            Touch("Kit", "Ensayo-Setup.exe");
            Touch("Kit", "recomp", "a.exe");
            Touch("Kit", "llvm", "hactool.exe");
            string[] found = ScanSoftware(new[] { (root, 4) }, CancellationToken.None).Select(item => item.Category + "/" + item.Name).ToArray();
            if (!found.SequenceEqual(new[] { EmulatorCategory + "/Dolphin", PortCategory + "/DolphinTool", PortCategory + "/Kit de port Ensayo" }))
                throw new InvalidOperationException("La detección de software no distingue emuladores, herramientas y copias antiguas.");
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }
}
