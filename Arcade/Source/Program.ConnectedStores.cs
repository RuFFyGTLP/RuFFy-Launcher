using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using Microsoft.Win32;

internal partial class Program
{
    private enum ConnectedStore
    {
        None,
        Ea,
        Ubisoft
    }

    private sealed class ConnectedClient
    {
        public string Executable;
        public string Handler;
        public string Diagnostic;
    }

    private const string EaRegistry = @"SOFTWARE\Electronic Arts\EA Desktop";
    private const string UbisoftRegistry = @"SOFTWARE\Ubisoft\Launcher";
    private static readonly RegistryView[] StoreClientViews = { RegistryView.Registry64, RegistryView.Registry32 };

    private static ConnectedStore ConnectedStoreFor(Entry entry)
    {
        if (entry?.id == null)
            return ConnectedStore.None;
        if (entry.id.StartsWith("galaxy-origin_", StringComparison.OrdinalIgnoreCase))
            return ConnectedStore.Ea;
        if (entry.id.StartsWith("galaxy-uplay_", StringComparison.OrdinalIgnoreCase))
            return ConnectedStore.Ubisoft;
        return ConnectedStore.None;
    }

    private static string ConnectedStoreName(ConnectedStore store)
    {
        return store == ConnectedStore.Ea ? "EA app" : "Ubisoft Connect";
    }

    private static string ConnectedStoreGameId(Entry entry, ConnectedStore store)
    {
        return entry.id.Substring((store == ConnectedStore.Ea ? "galaxy-origin_" : "galaxy-uplay_").Length);
    }

    private static string ConnectedRegistryValue(RegistryView view, string path, string value)
    {
        try
        {
            using RegistryKey machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view);
            using RegistryKey record = machine.OpenSubKey(path);
            return record?.GetValue(value) as string;
        }
        catch (Exception error) when (IsStoreReadError(error)) { return null; }
    }

    private static string ValidateConnectedClientPath(string path, string file)
    {
        string normalized = StorePath(path);
        if (!String.Equals(Path.GetFileName(normalized), file, StringComparison.OrdinalIgnoreCase) || !File.Exists(normalized))
            return null;

        try
        {
            return (File.GetAttributes(normalized) & FileAttributes.ReparsePoint) == 0 ? normalized : null;
        }
        catch (Exception error) when (IsStoreReadError(error)) { return null; }
    }

    private static ConnectedClient ReadConnectedClient(ConnectedStore store, Func<RegistryView, string, string, string> registry)
    {
        string name = ConnectedStoreName(store);
        bool ea = store == ConnectedStore.Ea;
        string[] sources = StoreClientViews.Select(view => ea
            ? registry(view, EaRegistry, "DesktopAppPath") : registry(view, UbisoftRegistry, "InstallDir"))
            .Where(value => !String.IsNullOrWhiteSpace(value)).ToArray();
        if (sources.Length == 0)
            return new ConnectedClient { Diagnostic = name + " no figura como instalado. Instala el cliente o repáralo desde Windows." };

        string[] clients = sources.Select(source => ea
            ? ValidateConnectedClientPath(source, "EADesktop.exe")
            : StorePath(source) is string root
                ? ValidateConnectedClientPath(Path.Combine(root, "UbisoftConnect.exe"), "UbisoftConnect.exe") : null)
            .Where(path => path != null).ToArray();
        if (clients.Length == 0)
            return new ConnectedClient { Diagnostic = "El registro de " + name +
                " existe, pero falta un ejecutable del cliente verificable. Repara su instalación." };

        if (!ea)
            return new ConnectedClient { Executable = clients[0], Handler = clients[0] };

        string[] handlers = StoreClientViews.Select(view =>
            ValidateConnectedClientPath(registry(view, EaRegistry, "LauncherAppPath"), "EALauncher.exe"))
            .Where(path => path != null).ToArray();
        foreach (string executable in clients)
        {
            string handler = handlers.FirstOrDefault(path => String.Equals(Path.GetDirectoryName(executable),
                Path.GetDirectoryName(path), StringComparison.OrdinalIgnoreCase));
            if (handler != null)
                return new ConnectedClient { Executable = executable, Handler = handler };
        }
        return new ConnectedClient { Executable = clients[0] };
    }

    private static bool TryValidateConnectedShortcut(string raw, ConnectedStore store, string gameId, out string protocol)
    {
        protocol = null;
        if (String.IsNullOrWhiteSpace(raw) || raw.IndexOfAny(new[] { '"', '\r', '\n', '\0' }) >= 0 ||
            !IsStoreIdentifier(gameId?.Replace(':', '_')) ||
            !Uri.TryCreate(raw, UriKind.Absolute, out Uri uri) || uri.AbsoluteUri.Length > 512 ||
            uri.UserInfo.Length != 0 || !uri.IsDefaultPort || uri.Fragment.Length != 0)
            return false;

        if (store == ConnectedStore.Ubisoft)
        {
            if (!UInt32.TryParse(gameId, NumberStyles.None, CultureInfo.InvariantCulture, out uint id) ||
                id == 0 || !String.Equals(uri.Scheme, "uplay", StringComparison.OrdinalIgnoreCase) ||
                !String.Equals(uri.Host, "launch", StringComparison.OrdinalIgnoreCase) || uri.Query.Length != 0)
                return false;
            string expected = "/" + id.ToString(CultureInfo.InvariantCulture);
            if (uri.AbsolutePath != expected && uri.AbsolutePath != expected + "/0")
                return false;
        }
        else if (store == ConnectedStore.Ea)
        {
            if ((!String.Equals(uri.Scheme, "origin2", StringComparison.OrdinalIgnoreCase) &&
                 !String.Equals(uri.Scheme, "origin", StringComparison.OrdinalIgnoreCase)) ||
                !String.Equals(uri.Host, "game", StringComparison.OrdinalIgnoreCase) ||
                !String.Equals(uri.AbsolutePath.TrimEnd('/'), "/launch", StringComparison.OrdinalIgnoreCase))
                return false;
            const string offerField = "?offerIds=";
            if (!uri.Query.StartsWith(offerField, StringComparison.OrdinalIgnoreCase) ||
                !String.Equals(Uri.UnescapeDataString(uri.Query.Substring(offerField.Length)), gameId, StringComparison.OrdinalIgnoreCase))
                return false;
        }
        else
            return false;

        protocol = uri.Scheme;
        return true;
    }

    private static string ReadConnectedShortcut(string path, ConnectedStore store, string gameId, out string protocol)
    {
        protocol = null;
        try
        {
            if (!File.Exists(path) || new FileInfo(path).Length > 16 * 1024 ||
                (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                return null;
            bool shortcut = false;
            foreach (string line in File.ReadLines(path).Select(line => line.Trim()))
            {
                if (line.StartsWith("[", StringComparison.Ordinal))
                    shortcut = String.Equals(line, "[InternetShortcut]", StringComparison.OrdinalIgnoreCase);
                else if (shortcut && line.StartsWith("URL=", StringComparison.OrdinalIgnoreCase))
                {
                    string value = line.Substring(4).Trim();
                    return TryValidateConnectedShortcut(value, store, gameId, out protocol) ? value : null;
                }
            }
        }
        catch (Exception error) when (IsStoreReadError(error) || error is UriFormatException) { }
        return null;
    }

    private static bool ConnectedProtocolMatches(string command, string handler)
    {
        if (String.IsNullOrWhiteSpace(command) || String.IsNullOrWhiteSpace(handler))
            return false;

        // Some EA installations register an unquoted absolute target. Compare the exact
        // known executable before parsing the remaining arguments; do not infer a target.
        string normalized = command.Trim();
        if (normalized.StartsWith(handler + " ", StringComparison.OrdinalIgnoreCase))
            normalized = "\"" + handler + "\"" + normalized.Substring(handler.Length);
        string[] fields = StoreCommandArguments(normalized);
        return fields != null && fields.Length == 2 && fields[1] == "%1" &&
            String.Equals(StorePath(fields[0]), handler, StringComparison.OrdinalIgnoreCase);
    }

    private static bool ConnectedProtocolMatches(string protocol, ConnectedClient client)
    {
        try
        {
            using RegistryKey scheme = Registry.ClassesRoot.OpenSubKey(protocol);
            using RegistryKey open = scheme?.OpenSubKey(@"shell\open\command");
            return scheme?.GetValue("URL Protocol") != null &&
                ConnectedProtocolMatches(open?.GetValue(null) as string, client.Handler);
        }
        catch (Exception error) when (IsStoreReadError(error)) { return false; }
    }

    private static string ConnectedInstallationFolder(ConnectedStore store, string gameId)
    {
        if (store == ConnectedStore.Ubisoft &&
            UInt32.TryParse(gameId, NumberStyles.None, CultureInfo.InvariantCulture, out uint product) && product != 0)
        {
            string key = UbisoftRegistry + @"\Installs\" + product.ToString(CultureInfo.InvariantCulture);
            return StoreClientViews.Select(view => StorePath(ConnectedRegistryValue(view, key, "InstallDir")))
                .FirstOrDefault(Directory.Exists);
        }

        if (store != ConnectedStore.Ea)
            return null;

        // A display-name registry key is insufficient. Only use an EA installation
        // when the registration itself records the same offer/product identifier.
        foreach (RegistryView view in StoreClientViews)
        {
            try
            {
                using RegistryKey machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view);
                using RegistryKey games = machine.OpenSubKey(@"SOFTWARE\EA Games");
                if (games == null)
                    continue;
                foreach (string name in games.GetSubKeyNames().Take(250))
                {
                    using RegistryKey game = games.OpenSubKey(name);
                    if (game == null || !new[] { game.GetValue("OfferId") as string, game.GetValue("ProductID") as string }
                        .Any(id => String.Equals(id, gameId, StringComparison.OrdinalIgnoreCase)))
                        continue;
                    string candidate = StorePath(game.GetValue("Install Dir") as string ??
                        game.GetValue("InstallDir") as string ?? game.GetValue("InstallPath") as string);
                    if (Directory.Exists(candidate))
                        return candidate;
                }
            }
            catch (Exception error) when (IsStoreReadError(error)) { }
        }
        return null;
    }

    private static string ConnectedGameShortcut(ConnectedStore store, string id, ConnectedClient client,
        IEnumerable<string> shortcuts, Func<string, ConnectedClient, bool> protocolMatches)
    {
        if (client.Handler == null)
            return null;

        foreach (string path in shortcuts)
        {
            string uri = ReadConnectedShortcut(path, store, id, out string protocol);
            if (uri != null && protocolMatches(protocol, client))
                return uri;
        }
        return null;
    }

    private static string ThirdPartyStoreActionLabel(Entry entry)
    {
        ConnectedStore store = ConnectedStoreFor(entry);
        return store == ConnectedStore.None ? null : "Abrir en " + ConnectedStoreName(store);
    }

    private static string ThirdPartyStoreDiagnostic(Entry entry)
    {
        ConnectedStore store = ConnectedStoreFor(entry);
        if (store == ConnectedStore.None)
            return null;

        ConnectedClient client = ReadConnectedClient(store, ConnectedRegistryValue);
        return client.Diagnostic ?? "Puedes abrir " + ConnectedStoreName(store) +
            " desde la ficha. Para iniciar el juego directamente se necesita un acceso local con el mismo identificador.";
    }

    private static bool TryThirdPartyStoreAction(Entry entry, out ProcessStartInfo plan, out string message,
        out string observedFolder)
    {
        plan = null;
        message = null;
        observedFolder = null;
        ConnectedStore store = ConnectedStoreFor(entry);
        if (store == ConnectedStore.None)
            return false;

        ConnectedClient client = ReadConnectedClient(store, ConnectedRegistryValue);
        plan = BuildConnectedStoreAction(entry, store, client, EpicShortcuts(), ConnectedProtocolMatches,
            ConnectedInstallationFolder, out message, out observedFolder);
        return true;
    }

    private static ProcessStartInfo BuildConnectedStoreAction(Entry entry, ConnectedStore store, ConnectedClient client,
        IEnumerable<string> shortcuts, Func<string, ConnectedClient, bool> protocolMatches,
        Func<ConnectedStore, string, string> installationFolder, out string message, out string observedFolder)
    {
        observedFolder = null;
        if (client.Executable == null)
        {
            message = client.Diagnostic;
            return null;
        }

        string id = ConnectedStoreGameId(entry, store);
        string auxiliaryIssue = AuxiliaryLaunchIssue(entry);
        string shortcut = auxiliaryIssue == null ? ConnectedGameShortcut(store, id, client, shortcuts, protocolMatches) : null;
        if (shortcut != null)
        {
            observedFolder = installationFolder(store, id);
            message = "Acceso de juego verificado en " + ConnectedStoreName(store) + ".";
            return new ProcessStartInfo(client.Handler, Quote(shortcut))
            {
                WorkingDirectory = Path.GetDirectoryName(client.Handler), UseShellExecute = false
            };
        }

        message = "Cliente de " + ConnectedStoreName(store) + " localizado. " +
            (auxiliaryIssue ?? "Elige el juego dentro del cliente: no se encontró un acceso local con su identidad.");
        return new ProcessStartInfo(client.Executable)
        {
            WorkingDirectory = Path.GetDirectoryName(client.Executable), UseShellExecute = false
        };
    }
}
