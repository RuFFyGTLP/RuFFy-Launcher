using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using Microsoft.Win32;

internal sealed class LocalStoreInstallation
{
    public string Source;
    public string Identity;
    public string AccountId;
    public string Title;
    public string Executable;
    public string Folder;
    public string WorkingFolder;
    public string[] Arguments = Array.Empty<string>();
    public string Manifest;
    public string EpicNamespace;
    public string EpicItem;
    public string EpicApp;
    public string Shortcut;
    public string GogId;
    public string XboxAppId;
}

internal partial class Program
{
    private sealed class LocalStoreAttachment
    {
        public LocalStoreInstallation Installation;
        public bool UsesVerifiedRoute;
        public string GroupIdentity;
    }

    private sealed class EpicInstallationManifest
    {
        public string AppName { get; set; }
        public string CatalogItemId { get; set; }
        public string CatalogNamespace { get; set; }
        public string DisplayName { get; set; }
        public string InstallLocation { get; set; }
        public string LaunchExecutable { get; set; }
        public string MainGameAppName { get; set; }
        public bool bIsApplication { get; set; }
        public bool bIsExecutable { get; set; }
        public bool bIsIncompleteInstall { get; set; }
    }

    private const string EpicSource = "Epic Games";
    private const string GogSource = "GOG";
    private const string XboxSource = "Xbox / Microsoft";
    private const string EpicProtocol = "com.epicgames.launcher";
    private const string GogRegistry = @"SOFTWARE\GOG.com\Games";
    private static readonly ConditionalWeakTable<Entry, LocalStoreAttachment> storeAttachments =
        new ConditionalWeakTable<Entry, LocalStoreAttachment>();
    private static readonly RegistryHive[] GogHives = { RegistryHive.LocalMachine, RegistryHive.CurrentUser };
    private static readonly RegistryView[] GogViews = { RegistryView.Registry32, RegistryView.Registry64 };

    [DllImport("shell32.dll")]
    private static extern int SHGetKnownFolderPath(ref Guid folderId, uint flags, IntPtr token, out IntPtr path);

    private static void MergeVerifiedStoreInstalls(List<Entry> games)
    {
        MergeVerifiedStoreInstalls(games, ReadEpicInstallations().Concat(ReadGogInstallations()).Concat(ReadXboxInstallations()));
    }

    private static void MergeVerifiedStoreInstalls(List<Entry> games, IEnumerable<LocalStoreInstallation> installations)
    {
        LocalStoreInstallation[] discovered = installations
            .GroupBy(install => install.Identity, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.First())
            .ToArray();

        var ambiguousAccounts = new HashSet<string>(discovered.Where(install => install.AccountId != null)
            .GroupBy(install => install.AccountId, StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() > 1).Select(group => group.Key), StringComparer.OrdinalIgnoreCase);

        foreach (LocalStoreInstallation install in discovered)
        {
            Entry gogClient = install.Source == GogSource ? games.FirstOrDefault(game => !game.ownedOnly &&
                IsGogClientEntry(game) && (game.args ?? Array.Empty<string>()).Contains(
                    "/gameId=" + install.GogId, StringComparer.OrdinalIgnoreCase)) : null;
            if (gogClient != null)
                AttachStore(gogClient, install, false);
            Entry existing = games.FirstOrDefault(game => game != gogClient &&
                ExistingStoreIdentity(game, install));
            Entry account = install.Source == XboxSource || install.AccountId == null || ambiguousAccounts.Contains(install.AccountId) ? null :
                games.FirstOrDefault(game => game.ownedOnly &&
                    String.Equals(game.id, install.AccountId, StringComparison.OrdinalIgnoreCase));
            if (existing != null)
            {
                AttachStore(existing, install, UsesVerifiedRoute(existing) ||
                    (install.Source == EpicSource && String.IsNullOrWhiteSpace(existing.exe)), gogClient?.id);
                if (account != null)
                    AttachStore(account, install, false, existing.id);
                continue;
            }

            Entry entry = account ?? new Entry
            {
                id = "local-" + install.Identity.Replace(':', '~'),
                title = install.Title,
                system = "PC"
            };
            entry.ownedOnly = false;
            entry.engine = install.Source;
            entry.system = "PC";
            entry.exe = install.Source == EpicSource ? "" : install.Executable;
            entry.args = install.Arguments;
            entry.workingDirectory = install.WorkingFolder;
            entry.required = Array.Empty<string>();
            entry.shared = install.Source != GogSource;
            entry.note = install.Source == EpicSource
                ? "Instalación local confirmada por un manifiesto de Epic."
                : install.Source == GogSource ? "Instalación directa vinculada mediante su ID de producto de GOG."
                : "Juego de PC registrado con un AppID exacto de Windows.";
            if (account != null)
                entry.note += " También figura en la biblioteca de la cuenta.";
            else
                games.Add(entry);

            AttachStore(entry, install, true, gogClient?.id);
        }
    }

    private static bool ExistingStoreIdentity(Entry entry, LocalStoreInstallation install)
    {
        if (StoreAttachment(entry)?.Installation.Identity.Equals(install.Identity, StringComparison.OrdinalIgnoreCase) == true)
            return true;
        if (entry.ownedOnly)
            return false;
        if (install.Source == XboxSource)
            return IsAppsFolderEntry(entry) && String.Equals(entry.args[0],
                AppsFolderPrefix + install.XboxAppId, StringComparison.OrdinalIgnoreCase);
        if (install.Source == GogSource)
            return false;
        return (entry.id == "fortnite" && String.Equals(install.EpicApp, "Fortnite", StringComparison.OrdinalIgnoreCase) &&
            String.Equals(install.EpicNamespace, "fn", StringComparison.OrdinalIgnoreCase));
    }

    private static LocalStoreAttachment StoreAttachment(Entry entry)
    {
        return entry != null && storeAttachments.TryGetValue(OriginalPortableRoute(entry), out LocalStoreAttachment attachment)
            ? attachment : null;
    }

    private static bool UsesVerifiedRoute(Entry entry) => StoreAttachment(entry)?.UsesVerifiedRoute == true;

    private static void AttachStore(Entry entry, LocalStoreInstallation install, bool usesRoute, string group = null)
    {
        storeAttachments.Remove(entry);
        storeAttachments.Add(entry, new LocalStoreAttachment
        {
            Installation = install, UsesVerifiedRoute = usesRoute, GroupIdentity = group
        });
    }

    private static string VerifiedStoreSource(Entry entry) => StoreAttachment(entry)?.Installation.Source;
    private static string VerifiedStoreGroupIdentity(Entry entry) => StoreAttachment(entry)?.GroupIdentity;
    private static bool IsVerifiedEpicInstallation(Entry entry) => !entry.ownedOnly && VerifiedStoreSource(entry) == EpicSource;
    private static bool UsesEpicShortcut(Entry entry) =>
        UsesVerifiedRoute(entry) && IsVerifiedEpicInstallation(entry) && String.IsNullOrWhiteSpace(entry.exe);
    private static bool IsGogClientEntry(Entry entry) =>
        String.Equals(Path.GetFileName(entry.exe), "GalaxyClient.exe", StringComparison.OrdinalIgnoreCase);

    private static bool IsVerifiedStoreDelegated(Entry entry) =>
        UsesEpicShortcut(entry) || (VerifiedStoreSource(entry) == GogSource && IsGogClientEntry(entry));

    private static string VerifiedStoreObservationFolder(Entry entry)
    {
        LocalStoreInstallation install = StoreAttachment(entry)?.Installation;
        return install?.Source == EpicSource || install?.Source == GogSource ? install.Folder : null;
    }

    private static string VerifiedStoreIssue(Entry entry)
    {
        if (UsesVerifiedRoute(entry) && VerifiedStoreSource(entry) == GogSource &&
            !IsVerifiedStoreExecutable(entry, entry.exe))
            return "El registro de GOG ya no confirma la ruta directa. Revisa la instalación y vuelve a detectar.";
        if (!UsesEpicShortcut(entry))
            return null;

        LocalStoreInstallation install = StoreAttachment(entry).Installation;
        LocalStoreInstallation current = ReadEpicManifest(install.Manifest);
        if (current == null || !String.Equals(current.Identity, install.Identity, StringComparison.OrdinalIgnoreCase))
            return "Epic ya no ofrece un manifiesto local válido para este juego. Revisa su instalación desde el cliente.";
        if (!TryReadCurrentEpicShortcut(install.Shortcut, current, out _) || !IsEpicProtocolRegistered())
            return "Instalación de Epic detectada. Abre el cliente para jugar o crea un acceso de escritorio desde Epic y vuelve a comprobar.";
        return "";
    }

    private static bool TryVerifiedStorePlan(Entry entry, out ProcessStartInfo plan)
    {
        plan = null;
        if (!UsesEpicShortcut(entry))
            return false;

        LocalStoreInstallation install = StoreAttachment(entry).Installation;
        LocalStoreInstallation current = ReadEpicManifest(install.Manifest);
        if (current == null || !String.Equals(current.Identity, install.Identity, StringComparison.OrdinalIgnoreCase) ||
            !TryReadCurrentEpicShortcut(install.Shortcut, current, out string uri) || !IsEpicProtocolRegistered())
            throw new InvalidOperationException("El acceso de juego de Epic dejó de ser verificable. Abre el cliente.");

        plan = new ProcessStartInfo(uri)
        {
            UseShellExecute = true,
            WorkingDirectory = current.Folder
        };
        return true;
    }

    private static bool IsVerifiedStoreExecutable(Entry entry, string executable)
    {
        LocalStoreAttachment attachment = StoreAttachment(entry);
        if (attachment?.UsesVerifiedRoute != true || attachment.Installation.Source != GogSource)
            return false;

        LocalStoreInstallation evidence = attachment.Installation;
        if (!String.Equals(evidence.Executable, executable, StringComparison.OrdinalIgnoreCase))
            return false;
        LocalStoreInstallation current = ReadGogInstallations(evidence.GogId).FirstOrDefault(candidate =>
            String.Equals(candidate.Executable, executable, StringComparison.OrdinalIgnoreCase) &&
            String.Equals(candidate.Folder, evidence.Folder, StringComparison.OrdinalIgnoreCase));
        return current != null &&
            String.Equals(current.WorkingFolder, entry.workingDirectory, StringComparison.OrdinalIgnoreCase) &&
            current.Arguments.SequenceEqual(entry.args ?? Array.Empty<string>());
    }

    private static bool IsStoreIdentifier(string text)
    {
        return !String.IsNullOrWhiteSpace(text) &&
            Regex.IsMatch(text, @"\A[A-Za-z0-9._-]{1,120}\z", RegexOptions.CultureInvariant);
    }

    private static string StorePath(string path)
    {
        if (String.IsNullOrWhiteSpace(path) || path.Length < 3 || !Char.IsLetter(path[0]) ||
            path[1] != ':' || (path[2] != '\\' && path[2] != '/'))
            return null;
        try { return Path.GetFullPath(path).TrimEnd('\\', '/'); }
        catch (Exception error) when (error is ArgumentException || error is NotSupportedException || error is PathTooLongException)
        {
            return null;
        }
    }

    private static bool InsideStoreFolder(string file, string folder)
    {
        return file != null && folder != null && (String.Equals(file, folder, StringComparison.OrdinalIgnoreCase) ||
            file.StartsWith(folder + "\\", StringComparison.OrdinalIgnoreCase));
    }

    private static string ValidGameExecutable(string file, string folder)
    {
        string full = StorePath(file);
        if (!InsideStoreFolder(full, folder) || !String.Equals(Path.GetExtension(full), ".exe", StringComparison.OrdinalIgnoreCase)
            || !File.Exists(full))
            return null;
        for (string part = full; part != null && InsideStoreFolder(part, folder); part = Path.GetDirectoryName(part))
        {
            if ((File.GetAttributes(part) & FileAttributes.ReparsePoint) != 0)
                return null;
        }
        return full;
    }

    private static bool IsStoreReadError(Exception error)
    {
        return error is IOException || error is UnauthorizedAccessException || error is ArgumentException ||
            error is InvalidOperationException || error is System.Security.SecurityException ||
            error is COMException || error is XmlException ||
            error is Microsoft.CSharp.RuntimeBinder.RuntimeBinderException;
    }

    private static IEnumerable<string> StoreFiles(string folder, string pattern)
    {
        try { return Directory.Exists(folder) ? Directory.GetFiles(folder, pattern) : Array.Empty<string>(); }
        catch (Exception error) when (IsStoreReadError(error)) { return Array.Empty<string>(); }
    }

    private static IEnumerable<string> StoreSubfolders(string folder)
    {
        try
        {
            return Directory.GetDirectories(folder)
                .Where(path => (File.GetAttributes(path) & FileAttributes.ReparsePoint) == 0).ToArray();
        }
        catch (Exception error) when (IsStoreReadError(error)) { return Array.Empty<string>(); }
    }

    private static LocalStoreInstallation ReadEpicManifest(string path)
    {
        if (String.IsNullOrWhiteSpace(path))
            return null;
        try
        {
            if (!File.Exists(path) || new FileInfo(path).Length > 1024 * 1024)
                return null;
            EpicInstallationManifest manifest = SteamJson().Deserialize<EpicInstallationManifest>(File.ReadAllText(path));
            if (manifest == null || manifest.bIsIncompleteInstall || !manifest.bIsExecutable || !manifest.bIsApplication ||
                !IsStoreIdentifier(manifest.AppName) || !IsStoreIdentifier(manifest.CatalogItemId) ||
                !IsStoreIdentifier(manifest.CatalogNamespace) || String.IsNullOrWhiteSpace(manifest.DisplayName) ||
                (!String.IsNullOrEmpty(manifest.MainGameAppName) && !String.Equals(manifest.AppName,
                    manifest.MainGameAppName, StringComparison.OrdinalIgnoreCase)))
                return null;
            string folder = StorePath(manifest.InstallLocation);
            if (folder == null || String.IsNullOrWhiteSpace(manifest.LaunchExecutable) ||
                Path.IsPathRooted(manifest.LaunchExecutable))
                return null;
            string launch = ValidGameExecutable(Path.Combine(folder, manifest.LaunchExecutable), folder);
            if (launch == null)
                return null;

            return new LocalStoreInstallation
            {
                Source = EpicSource, Identity = "epic-" + manifest.CatalogNamespace + ":" +
                    manifest.CatalogItemId + ":" + manifest.AppName,
                AccountId = "galaxy-epic_" + manifest.AppName, Title = manifest.DisplayName.Trim(),
                Executable = launch, Folder = folder, Manifest = path, EpicNamespace = manifest.CatalogNamespace,
                EpicItem = manifest.CatalogItemId, EpicApp = manifest.AppName
            };
        }
        catch (Exception error) when (IsStoreReadError(error)) { return null; }
    }

    private static IEnumerable<string> EpicShortcuts()
    {
        var roots = new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory),
            Environment.GetFolderPath(Environment.SpecialFolder.StartMenu),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu)
        };
        var pending = new Queue<(string Path, int Depth)>(roots.Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(root => (root, 0)));
        for (int visited = 0; pending.Count > 0 && visited < 300; visited++)
        {
            (string path, int depth) = pending.Dequeue();
            foreach (string file in StoreFiles(path, "*.url"))
                yield return file;
            if (depth < 4)
                foreach (string child in StoreSubfolders(path))
                    pending.Enqueue((child, depth + 1));
        }
    }

    private static bool TryReadCurrentEpicShortcut(string path, LocalStoreInstallation install, out string uri) =>
        TryReadEpicShortcut(path, install, () => IsCurrentEpicAppUnique(install), out uri);

    private static bool TryReadEpicShortcut(string path, LocalStoreInstallation install, Func<bool> allowAppName, out string uri)
    {
        uri = null;
        try
        {
            if (String.IsNullOrWhiteSpace(path) || !File.Exists(path) || new FileInfo(path).Length > 16 * 1024 ||
                (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                return false;

            bool active = false;
            foreach (string line in File.ReadLines(path).Select(line => line.Trim()))
            {
                if (line.StartsWith("[", StringComparison.Ordinal))
                {
                    active = String.Equals(line, "[InternetShortcut]", StringComparison.OrdinalIgnoreCase);
                    continue;
                }
                if (!active || !line.StartsWith("URL=", StringComparison.OrdinalIgnoreCase))
                    continue;

                string raw = line.Substring(4).Trim();
                const string prefix = EpicProtocol + "://apps/";
                if (!raw.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    return false;
                string[] parts = raw.Substring(prefix.Length).Split('?');
                if (parts.Length != 2 || !Regex.IsMatch(parts[1],
                    @"\Aaction=launch(?:&silent=(?:true|false))?\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
                    return false;
                string identity = Uri.UnescapeDataString(parts[0]);
                string complete = install.EpicNamespace + ":" + install.EpicItem + ":" + install.EpicApp;
                if (!String.Equals(identity, complete, StringComparison.OrdinalIgnoreCase) &&
                    (!String.Equals(identity, install.EpicApp, StringComparison.OrdinalIgnoreCase) || !allowAppName()))
                    return false;
                uri = raw;
                return true;
            }
        }
        catch (Exception error) when (IsStoreReadError(error)) { }
        return false;
    }

    private static bool IsCurrentEpicAppUnique(LocalStoreInstallation install)
    {
        string[] identities = StoreFiles(Path.GetDirectoryName(install.Manifest), "*.item")
            .Select(ReadEpicManifest).Where(other => other != null &&
                String.Equals(other.EpicApp, install.EpicApp, StringComparison.OrdinalIgnoreCase))
            .Select(other => other.Identity).Distinct(StringComparer.OrdinalIgnoreCase).Take(2).ToArray();
        return identities.Length == 1 && String.Equals(identities[0], install.Identity, StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsEpicProtocolRegistered()
    {
        try
        {
            using RegistryKey protocol = Registry.ClassesRoot.OpenSubKey(EpicProtocol);
            using RegistryKey open = protocol?.OpenSubKey(@"shell\open\command");
            string command = open?.GetValue(null) as string;
            if (protocol?.GetValue("URL Protocol") == null || String.IsNullOrWhiteSpace(command))
                return false;
            string[] arguments = StoreCommandArguments(command);
            if (arguments == null || arguments.Length != 2 || arguments[1] != "%1")
                return false;
            string path = StorePath(arguments[0]);
            const string launcherSuffix = @"\Epic Games\Launcher\Portal\Binaries\Win64\EpicGamesLauncher.exe";
            return path != null && File.Exists(path) && path.EndsWith(launcherSuffix, StringComparison.OrdinalIgnoreCase) &&
                RegisteredApps().Any(appId => appId.EndsWith(launcherSuffix, StringComparison.OrdinalIgnoreCase) &&
                    String.Equals(path, RegisteredDesktopPath(appId), StringComparison.OrdinalIgnoreCase));
        }
        catch (Exception error) when (IsStoreReadError(error)) { return false; }
    }

    private static string RegisteredDesktopPath(string appId)
    {
        int separator = appId.IndexOf('\\');
        if (separator <= 0 || !Guid.TryParse(appId.Substring(0, separator), out Guid folder))
            return StorePath(appId);

        IntPtr directory = IntPtr.Zero;
        try
        {
            if (SHGetKnownFolderPath(ref folder, 0, IntPtr.Zero, out directory) != 0)
                return null;
            string root = Marshal.PtrToStringUni(directory);
            string relative = appId.Substring(separator + 1);
            return String.IsNullOrEmpty(root) || Path.IsPathRooted(relative)
                ? null : StorePath(Path.Combine(root, relative));
        }
        finally { if (directory != IntPtr.Zero) Marshal.FreeCoTaskMem(directory); }
    }

    private static IEnumerable<LocalStoreInstallation> ReadEpicInstallations()
    {
        string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            "Epic", "EpicGamesLauncher", "Data", "Manifests");
        return ReadEpicInstallations(StoreFiles(folder, "*.item"), EpicShortcuts);
    }

    private static IEnumerable<LocalStoreInstallation> ReadEpicInstallations(IEnumerable<string> manifests,
        Func<IEnumerable<string>> findShortcuts)
    {
        LocalStoreInstallation[] installs = manifests.Select(ReadEpicManifest).Where(install => install != null).ToArray();
        if (installs.Length == 0)
            yield break;

        var ambiguousApps = new HashSet<string>(installs.GroupBy(install => install.EpicApp, StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Select(install => install.Identity).Distinct(StringComparer.OrdinalIgnoreCase).Skip(1).Any())
            .Select(group => group.Key), StringComparer.OrdinalIgnoreCase);
        string[] shortcuts = findShortcuts().OrderBy(path => path, StringComparer.OrdinalIgnoreCase).ToArray();
        foreach (LocalStoreInstallation install in installs)
        {
            bool unique = !ambiguousApps.Contains(install.EpicApp);
            install.Shortcut = shortcuts.FirstOrDefault(path => TryReadEpicShortcut(path, install, () => unique, out _));
            yield return install;
        }
    }

    private static string[] StoreCommandArguments(string command)
    {
        if (String.IsNullOrEmpty(command) || command.IndexOfAny(new[] { '\r', '\n', '\0' }) >= 0)
            return null;
        IntPtr arguments = CommandLineToArgvW(command, out int count);
        if (arguments == IntPtr.Zero)
            return null;
        try
        {
            var result = new string[count];
            for (int i = 0; i < count; i++)
                result[i] = Marshal.PtrToStringUni(Marshal.ReadIntPtr(arguments, i * IntPtr.Size));
            return result;
        }
        finally { LocalFree(arguments); }
    }

    private static LocalStoreInstallation ReadGogRegistration(string id, Func<string, string> field)
    {
        try
        {
            if (!UInt32.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out _))
                return null;
            string game = field("gameID");
            string product = field("productID");
            if ((game != id && product != id) || (!String.IsNullOrEmpty(game) && game != id) ||
                (!String.IsNullOrEmpty(product) && product != id))
                return null;
            string title = field("gameName");
            string folder = StorePath(field("path"));
            string executable = ValidGameExecutable(field("exe"), folder);
            string workingFolder = StorePath(field("workingDir")) ?? folder;
            if (String.IsNullOrWhiteSpace(title) || executable == null || !InsideStoreFolder(workingFolder, folder) ||
                !Directory.Exists(workingFolder))
                return null;

            string parameters = field("launchParam");
            string[] arguments = String.IsNullOrWhiteSpace(parameters) ? Array.Empty<string>() :
                StoreCommandArguments("arcade-placeholder.exe " + parameters)?.Skip(1).ToArray();
            if (arguments == null || arguments.Any(arg => arg == null || arg.IndexOfAny(new[] { '"', '\r', '\n', '\0' }) >= 0))
                return null;

            return new LocalStoreInstallation
            {
                Source = GogSource, Identity = "gog-" + id, AccountId = "galaxy-gog_" + id,
                Title = title.Trim(), GogId = id, Executable = executable, Folder = folder, WorkingFolder = workingFolder,
                Arguments = arguments
            };
        }
        catch (Exception error) when (IsStoreReadError(error)) { return null; }
    }

    private static IEnumerable<LocalStoreInstallation> ReadGogInstallations(string onlyId = null)
    {
        foreach (RegistryHive hive in GogHives)
        {
            foreach (RegistryView view in GogViews)
            {
                foreach (LocalStoreInstallation installation in ReadGogRegistryView(hive, view, onlyId))
                    yield return installation;
            }
        }
    }

    private static List<LocalStoreInstallation> ReadGogRegistryView(RegistryHive hive, RegistryView view, string onlyId)
    {
        var installations = new List<LocalStoreInstallation>();
        try
        {
            using RegistryKey registry = RegistryKey.OpenBaseKey(hive, view);
            using RegistryKey registrations = registry.OpenSubKey(GogRegistry);
            if (registrations == null)
                return installations;
            string[] ids = onlyId == null ? registrations.GetSubKeyNames() : new[] { onlyId };
            foreach (string id in ids)
            {
                try
                {
                    using RegistryKey record = registrations.OpenSubKey(id);
                    if (record == null)
                        continue;
                    LocalStoreInstallation installation = ReadGogRegistration(id, name =>
                        Convert.ToString(record.GetValue(name), CultureInfo.InvariantCulture));
                    if (installation != null)
                        installations.Add(installation);
                }
                catch (Exception error) when (IsStoreReadError(error)) { }
            }
        }
        catch (Exception error) when (IsStoreReadError(error)) { }
        return installations;
    }

    private static IEnumerable<LocalStoreInstallation> ReadXboxConfig(string path, string family, string name,
        HashSet<string> registered)
    {
        var results = new List<LocalStoreInstallation>();
        try
        {
            if (!IsStoreIdentifier(family) || !File.Exists(path) || new FileInfo(path).Length > 1024 * 1024)
                return results;
            using var reader = XmlReader.Create(path, new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null,
                MaxCharactersInDocument = 1024 * 1024
            });
            XElement config = XDocument.Load(reader).Root;
            if (config?.Name.LocalName != "Game")
                return results;
            string product = config.Elements().FirstOrDefault(node => node.Name.LocalName == "StoreId")?.Value.Trim();
            string titleId = config.Elements().FirstOrDefault(node => node.Name.LocalName == "TitleId")?.Value.Trim();
            if (!Regex.IsMatch(product ?? "", @"\A[A-Z0-9]{12}\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant) ||
                !Regex.IsMatch(titleId ?? "", @"\A[0-9a-f]{8}\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant) ||
                !UInt32.TryParse(titleId, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint rawTitleId) || rawTitleId == 0)
                return results;

            XElement list = config.Elements().FirstOrDefault(node => node.Name.LocalName == "ExecutableList");
            if (list == null)
                return results;
            string explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
            foreach (XElement item in list.Elements().Where(node => node.Name.LocalName == "Executable"))
            {
                string appName = (string)item.Attribute("Id");
                if (!IsStoreIdentifier(appName))
                    continue;
                string appId = family + "!" + appName;
                if (!registered.Contains(appId))
                    continue;

                results.Add(new LocalStoreInstallation
                {
                    Source = XboxSource, Identity = "xbox-" + family + ":" + appName,
                    AccountId = "galaxy-xboxone_" + rawTitleId.ToString(CultureInfo.InvariantCulture),
                    Title = name, Executable = explorer, Arguments = new[] { AppsFolderPrefix + appId }, XboxAppId = appId
                });
            }
        }
        catch (Exception error) when (IsStoreReadError(error)) { }
        return results;
    }

    private static void VerifyEpicShortcutChanges(string fixture)
    {
        string gamePath = Path.Combine(fixture, "EpicPrueba.exe");
        string first = Path.Combine(fixture, "primero.item");
        string second = Path.Combine(fixture, "segundo.item");
        string shortcut = Path.Combine(fixture, "Epic Prueba.url");
        File.WriteAllText(gamePath, "Fixture de detección. No se ejecuta.");

        void Manifest(string path, string catalog) => File.WriteAllText(path, SteamJson().Serialize(new
        {
            AppName = "ArcadePrueba", CatalogItemId = catalog, CatalogNamespace = "arcade",
            DisplayName = "Epic Prueba", InstallLocation = fixture, LaunchExecutable = Path.GetFileName(gamePath),
            bIsExecutable = true, bIsApplication = true
        }));

        void Shortcut(string id) => File.WriteAllText(shortcut, "[InternetShortcut]\r\nURL=" +
            EpicProtocol + "://apps/" + id + "?action=launch&silent=true\r\n");
        LocalStoreInstallation[] Detect() => ReadEpicInstallations(Directory.GetFiles(fixture, "*.item"),
            () => Directory.GetFiles(fixture, "*.url")).ToArray();
        string Snapshot() => LibraryFingerprint(fixture, Array.Empty<Entry>(), Detect());

        Manifest(first, "producto-1");
        string missing = Snapshot();
        Shortcut("ArcadePrueba");
        string appeared = Snapshot();
        if (appeared == missing || Detect().Single().Shortcut != shortcut)
            throw new InvalidOperationException("Crear el acceso de Epic no cambió la biblioteca.");

        LocalStoreInstallation previous = Detect().Single();
        bool AcceptsCurrentShortcut() => TryReadCurrentEpicShortcut(previous.Shortcut, ReadEpicManifest(first), out _);
        if (!AcceptsCurrentShortcut())
            throw new InvalidOperationException("No se validó el acceso corto antes de cambiar los manifiestos.");

        Manifest(second, "producto-2");
        if (AcceptsCurrentShortcut() || Detect().Any(install => install.Shortcut != null))
            throw new InvalidOperationException("Un acceso corto de Epic identificó dos productos distintos.");
        Shortcut("arcade%3Aproducto-1%3AArcadePrueba");
        if (!AcceptsCurrentShortcut())
            throw new InvalidOperationException("El acceso completo perdió validez al aparecer un nombre corto duplicado.");
        Shortcut("arcade%3Aproducto-2%3AArcadePrueba");
        LocalStoreInstallation verified = Detect().Single(install => install.Shortcut != null);
        string exact = Snapshot();
        if (verified.EpicItem != "producto-2" || exact == missing)
            throw new InvalidOperationException("El acceso completo de Epic no identificó su producto exacto.");

        Shortcut("arcade%3Aproducto-3%3AArcadePrueba");
        if (Detect().Any(install => install.Shortcut != null) || Snapshot() == exact)
            throw new InvalidOperationException("Un cambio de acceso Epic conservó una asociación inválida.");
        File.Delete(second);
        Shortcut("ArcadePrueba");
        if (Detect().Single().Shortcut != shortcut || !AcceptsCurrentShortcut())
            throw new InvalidOperationException("No se recuperó el acceso corto único al retirar el segundo manifiesto.");
        File.Delete(shortcut);
        if (Snapshot() != missing)
            throw new InvalidOperationException("La retirada del acceso de Epic no recuperó el diagnóstico inicial.");
    }

    private static void VerifyGogLaunchEditions(string fixture)
    {
        const string product = "1234567890";
        string gamePath = Path.Combine(fixture, "GogPrueba.exe");
        File.WriteAllText(gamePath, "Fixture de detección. No se ejecuta.");
        var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["gameID"] = product, ["gameName"] = "Prueba de GOG", ["path"] = fixture, ["exe"] = gamePath
        };
        LocalStoreInstallation installation = ReadGogRegistration(product,
            field => fields.TryGetValue(field, out string value) ? value : null);
        if (installation == null)
            throw new InvalidOperationException("No se detectó la instalación directa del registro de GOG.");
        var account = new Entry { id = "galaxy-gog_" + product, title = "Prueba de GOG", ownedOnly = true };
        var client = new Entry
        {
            id = "gog-con-cliente", title = account.title, exe = Path.Combine(fixture, "GalaxyClient.exe"),
            args = new[] { "/gameId=" + product }
        };
        var other = new Entry
        {
            id = "gog-otro", title = account.title, exe = client.exe, args = new[] { "/gameId=1234567891" }
        };

        var games = new List<Entry> { account, client, other };
        MergeVerifiedStoreInstalls(games, new[] { installation });
        MergeVerifiedStoreInstalls(games, new[] { installation });
        if (games.Count != 3 || account.ownedOnly || account.exe != gamePath || !UsesVerifiedRoute(account) ||
            IsVerifiedStoreDelegated(account) || !IsVerifiedStoreDelegated(client) ||
            VerifiedStoreObservationFolder(client) != fixture || VerifiedStoreGroupIdentity(account) != client.id ||
            VerifiedStoreSource(other) != null)
            throw new InvalidOperationException("Se perdió una ruta de GOG, su ficha de cuenta o el ID exacto de la variante.");

        const string offlineProduct = "1234567892";
        fields["gameID"] = offlineProduct;
        fields["gameName"] = "Prueba de GOG sin cliente";
        LocalStoreInstallation offline = ReadGogRegistration(offlineProduct,
            field => fields.TryGetValue(field, out string value) ? value : null);
        if (offline == null)
            throw new InvalidOperationException("No se detectó la segunda instalación directa de GOG.");
        MergeVerifiedStoreInstalls(games, new[] { offline });
        Entry offlineGame = games.Single(entry => entry.id == "local-gog-" + offlineProduct);
        if (offlineGame.exe != gamePath || offlineGame.ownedOnly || IsVerifiedStoreDelegated(offlineGame) ||
            VerifiedStoreGroupIdentity(offlineGame) != null)
            throw new InvalidOperationException("La instalación sin cliente heredó una ruta o relación ajena.");
    }

    private static void VerifyXboxInstallationSeparation(string fixture)
    {
        string family = "ArcadePrueba.Pc_fixture";
        string appId = family + "!Game";
        string path = Path.Combine(fixture, "MicrosoftGame.config");
        var registered = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { appId, "ArcadePrueba.Otro_fixture!Launcher" };
        const string title = "Juego de prueba";
        File.WriteAllText(path, "<Game><StoreId>TESTSTORE123</StoreId><TitleId>00000042</TitleId>" +
            "<ExecutableList><Executable Id='Game'/><Executable Id='Launcher'/></ExecutableList></Game>");
        LocalStoreInstallation match = ReadXboxConfig(path, family, title, registered).Single();
        var console = new Entry { id = "galaxy-xboxone_66", title = title, system = "Xbox One", ownedOnly = true };
        var similar = new Entry { id = "galaxy-xboxone_67", title = title + " II", system = "Xbox One", ownedOnly = true };
        var games = new List<Entry> { console, similar };
        MergeVerifiedStoreInstalls(games, new[] { match });
        MergeVerifiedStoreInstalls(games, new[] { match });
        Entry pc = games.Single(entry => !entry.ownedOnly);
        if (games.Count != 3 || !console.ownedOnly || !similar.ownedOnly || console.exe != null || similar.exe != null ||
            pc.system != "PC" || pc.id == console.id || pc.args.Single() != AppsFolderPrefix + appId ||
            VerifiedStoreSource(pc) != XboxSource || VerifiedStoreGroupIdentity(console) != null ||
            VerifiedStoreGroupIdentity(similar) != null || match.AccountId != console.id)
            throw new InvalidOperationException("La ficha Xbox de consola se confundió con la instalación de PC o con un título similar.");

        var explicitPc = new Entry { id = "pc-xbox-manual", title = title, exe = match.Executable, args = match.Arguments, system = "PC" };
        var existing = new List<Entry> { console, similar, explicitPc };
        MergeVerifiedStoreInstalls(existing, new[] { match });
        if (existing.Count != 3 || VerifiedStoreSource(explicitPc) != XboxSource || !console.ownedOnly)
            throw new InvalidOperationException("El AppID registrado duplicó una edición de PC existente.");
    }

    private static List<LocalStoreInstallation> ReadXboxInstallations()
    {
        var results = new List<LocalStoreInstallation>();
        try
        {
            Type managerType = Type.GetType(
                "Windows.Management.Deployment.PackageManager, Windows.Management.Deployment, ContentType=WindowsRuntime",
                false);
            if (managerType == null)
                return results;
            dynamic manager = Activator.CreateInstance(managerType);
            HashSet<string> registered = RegisteredApps();
            foreach (dynamic package in manager.FindPackagesForUser(""))
            {
                try
                {
                    string family = package.Id.FamilyName;
                    if (!registered.Any(appId => appId.StartsWith(family + "!", StringComparison.OrdinalIgnoreCase)))
                        continue;
                    string path = package.InstalledLocation.Path;
                    string config = Path.Combine(path, "MicrosoftGame.config");
                    if (!File.Exists(config))
                        continue;
                    string name = package.DisplayName;
                    if (String.IsNullOrWhiteSpace(name))
                        name = package.Id.Name;
                    results.AddRange(ReadXboxConfig(config, family, name, registered));
                }
                catch (Exception error) when (IsStoreReadError(error)) { }
            }
        }
        catch (Exception error) when (IsStoreReadError(error) || error is TypeLoadException) { }
        return results;
    }
}
