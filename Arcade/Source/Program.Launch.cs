using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

internal partial class Program
{
    private const string AppsFolderPrefix = @"shell:AppsFolder\";
    private static HashSet<string> registeredApps;
    private static DateTime registeredAppsUntil;

    private static HashSet<string> RegisteredApps()
    {
        if (registeredApps != null && DateTime.UtcNow < registeredAppsUntil)
            return registeredApps;

        var found = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var shellType = Type.GetTypeFromProgID("Shell.Application", false);
        if (shellType != null)
        {
            dynamic shell = Activator.CreateInstance(shellType);
            dynamic folder = shell.NameSpace("shell:AppsFolder");
            if (folder != null)
            {
                foreach (dynamic item in folder.Items())
                {
                    string appId = item.Path;
                    if (!String.IsNullOrEmpty(appId))
                        found.Add(appId);
                }
            }
        }

        registeredApps = found;
        registeredAppsUntil = DateTime.UtcNow.AddSeconds(35);
        return registeredApps;
    }

    private static bool IsAppsFolderEntry(Entry entry)
    {
        return entry.args != null && entry.args.Length == 1 &&
            entry.args[0] != null && entry.args[0].StartsWith(AppsFolderPrefix, StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsSteamEntry(Entry entry)
    {
        return !String.IsNullOrEmpty(entry.exe) &&
            String.Equals(Path.GetFileName(entry.exe), "steam.exe", StringComparison.OrdinalIgnoreCase) &&
            entry.args?.Length == 2 && entry.args[0] == "-applaunch" &&
            UInt32.TryParse(entry.args[1], out _);
    }

    private static string SteamField(string manifest, string key)
    {
        var match = Regex.Match(manifest, "(?m)^\\s*\"" + Regex.Escape(key) + "\"\\s+\"([^\"\\r\\n]*)\"\\s*$");
        return match.Success ? match.Groups[1].Value : null;
    }

    private static string SteamManifest(Entry entry)
    {
        string filename = "appmanifest_" + entry.args[1] + ".acf";
        return (entry.required ?? Array.Empty<string>()).FirstOrDefault(
            path => String.Equals(Path.GetFileName(path), filename, StringComparison.OrdinalIgnoreCase));
    }

    private static string SteamRequirement(Entry entry, out string installDirectory)
    {
        installDirectory = null;
        string path = SteamManifest(entry);
        if (String.IsNullOrWhiteSpace(path) || !File.Exists(path))
            return "Steam no encuentra el registro de instalación. Vuelve a detectar o revisa el juego en Steam.";
        try
        {
            string manifest = File.ReadAllText(path);
            string directory = SteamField(manifest, "installdir");
            if (SteamField(manifest, "appid") != entry.args[1] ||
                String.IsNullOrWhiteSpace(directory) || directory.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                directory == "." || directory == "..")
                return "El registro de Steam no coincide con esta ficha.";

            string installed = Path.Combine(Path.GetDirectoryName(path), "common", directory);
            if (!Directory.Exists(installed))
                return "Steam conserva el registro, pero falta la carpeta del juego.";

            if (!Int32.TryParse(SteamField(manifest, "StateFlags"), NumberStyles.None,
                CultureInfo.InvariantCulture, out int flags) || (flags & 4) == 0 || (flags & 2) != 0)
                return "Requiere revisión en Steam";

            installDirectory = installed;
        }
        catch (IOException)
        {
            return "No se pudo leer el estado de instalación de Steam.";
        }
        catch (UnauthorizedAccessException)
        {
            return "No se pudo acceder al registro de Steam.";
        }

        return "";
    }

    private static string SteamRequirement(Entry entry) => SteamRequirement(entry, out _);

    private static bool IsApprovedClient(string executable)
    {
        string steamRoot = null;
        try
        {
            steamRoot = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
        }
        catch (Exception error) when (error is System.Security.SecurityException || error is UnauthorizedAccessException) { }

        return !String.IsNullOrWhiteSpace(steamRoot) && String.Equals(executable,
            Path.GetFullPath(Path.Combine(steamRoot, "steam.exe")), StringComparison.OrdinalIgnoreCase);
    }

    private static string LaunchButtonLabel(Entry entry)
    {
        if (entry == null)
            return "Jugar";
        if (IsDetectedSoftware(entry))
            return Reason(entry).Length != 0 ? "Ver diagnóstico" : IsConsoleTool(entry) ? "Abrir carpeta" : "Abrir";
        if (IsAuxiliaryContent(entry) && !IsSoftware(entry))
            return "Ver contenido";
        if (entry.ownedOnly)
            return Source(entry) == "Steam" ? "Ver en Steam" :
                ThirdPartyStoreActionLabel(entry) ?? "Ficha de biblioteca";
        string issue = Reason(entry);
        if (issue.Length == 0)
            return "Jugar";
        return IsSteamEntry(entry) ? "Ver en Steam" : PendingGameActionLabel(entry) ??
            (IsAppsFolderEntry(entry) ? "Ver diagnóstico" : "Configurar ruta");
    }

    private sealed class LaunchUiProgress : IProgress<LaunchResult>
    {
        private readonly Form window;
        private readonly Action<LaunchResult> update;

        internal LaunchUiProgress(Form window, Action<LaunchResult> update)
        {
            this.window = window;
            this.update = update;
        }

        public void Report(LaunchResult value)
        {
            if (window.IsDisposed || !window.IsHandleCreated) return;
            try
            {
                window.BeginInvoke((Action)(() =>
                {
                    if (!window.IsDisposed) update(value);
                }));
            }
            catch (InvalidOperationException) when (window.IsDisposed || !window.IsHandleCreated)
            {
                // A game can finish after the library has closed.
            }
        }
    }

    private static async Task StartFromLibraryAsync(Form window, Entry entry, Action<string> status, Action onSessionClosed = null)
    {
        if (entry == null)
            return;

        try
        {
            string auxiliaryIssue = AuxiliaryLaunchIssue(entry);
            if (auxiliaryIssue != null)
            {
                status(auxiliaryIssue);
                return;
            }
            if (IsAppsFolderEntry(entry))
                registeredAppsUntil = DateTime.MinValue;
            string issue = Reason(entry);
            if (IsConsoleTool(entry) && issue.Length == 0)
            {
                using (Process.Start(new ProcessStartInfo("explorer.exe", "/select," + Quote(entry.exe)) { UseShellExecute = false })) { }
                status(entry.title + " se usa desde la consola. Se ha abierto su carpeta.");
                return;
            }
            if (entry.ownedOnly || issue.Length > 0)
            {
                string appId = IsSteamEntry(entry) ? entry.args[1] :
                    entry.id.StartsWith("owned-steam-", StringComparison.Ordinal) ? entry.id.Substring(12) : "";
                if (Source(entry) == "Steam" && UInt32.TryParse(appId, out uint id))
                {
                    using (Process.Start(new ProcessStartInfo("steam://nav/games/details/" + id)
                    {
                        UseShellExecute = true
                    })) { }
                    status("Ficha enviada a Steam. " + issue);
                }
                else if (TryThirdPartyStoreAction(entry, out ProcessStartInfo clientPlan,
                    out string clientMessage, out string clientFolder))
                {
                    if (clientPlan == null)
                    {
                        status(clientMessage);
                        return;
                    }
                    var clientMonitor = new LaunchMonitor(Path.Combine(Home, "Historial-arranques.tsv"));
                    var clientProgress = new LaunchUiProgress(window, update =>
                    {
                        if (update.Outcome != LaunchOutcome.Requested && update.Outcome != LaunchOutcome.Duration)
                            status(update.Message);
                        if (update.Outcome == LaunchOutcome.Closed) onSessionClosed?.Invoke();
                    });
                    LaunchResult result = await Task.Run(() => clientMonitor.Start(entry.id, entry.title, clientPlan,
                        true, clientProgress, clientFolder, Source(entry)));
                    status(result.Outcome == LaunchOutcome.Requested ? clientMessage : result.Message);
                }
                else if (TryOpenPendingGameClient(entry))
                    status(DirectGameDiagnostic(entry) ?? issue);
                else if (entry.ownedOnly || IsAppsFolderEntry(entry))
                    status(issue);
                else if (ShowRouteRepair(Form.ActiveForm, entry))
                    status("Ruta guardada. " + Reason(entry));
                return;
            }

            ProcessStartInfo plan = Plan(entry);
            entry = ResolvePortableRoute(entry);
            if (Running(entry))
            {
                status("Hay un proceso activo en la ruta de este ejecutable o perfil.");
                return;
            }

            IDisposable lease = null;
            if (Emulator(entry) && !TryHoldSaveProfile(entry, out lease))
            {
                status("Hay una operación de guardado o restauración en curso.");
                return;
            }

            using (lease)
            {
                bool storeDelegated = IsVerifiedStoreDelegated(entry);
                string observedDirectory = storeDelegated ? VerifiedStoreObservationFolder(entry) : null;
                bool steam = IsSteamEntry(entry);
                if (steam && SteamRequirement(entry, out observedDirectory).Length != 0)
                {
                    status("El estado de Steam cambió durante la comprobación. Revisa la ficha y vuelve a intentarlo.");
                    return;
                }
                var monitor = new LaunchMonitor(Path.Combine(Home, "Historial-arranques.tsv"));
                bool observedUpdate = false;
                var progress = new LaunchUiProgress(window, update =>
                {
                    observedUpdate = true;
                    if (update.Outcome != LaunchOutcome.Duration)
                        status(update.Message);
                    if (update.Outcome == LaunchOutcome.Closed)
                        onSessionClosed?.Invoke();
                });
                bool delegated = entry.shared || steam || storeDelegated || IsAppsFolderEntry(entry);
                string source = Source(entry);

                // Observation of a store's existing processes may take time. Direct launches
                // hold a profile lease on this UI thread only until the process is submitted.
                LaunchResult result = observedDirectory != null
                    ? await Task.Run(() => monitor.Start(entry.id, entry.title, plan, delegated, progress, observedDirectory, source))
                    : monitor.Start(entry.id, entry.title, plan, delegated, progress, source: source);
                if (result.WindowsError == 740 &&
                    !string.IsNullOrWhiteSpace(plan.FileName) &&
                    !window.IsDisposed && window.Visible)
                {
                    DialogResult consent = MessageBox.Show(window,
                        "Windows requiere permisos de administrador para abrir este archivo:\n\n" +
                        plan.FileName + "\n\nSu origen oficial no está verificado. " +
                        "¿Quieres que Arcade solicite permiso a Windows?",
                        "Permisos de arranque", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
                    if (consent == DialogResult.Yes)
                    {
                        plan.UseShellExecute = true;
                        plan.Verb = "runas";
                        result = monitor.Start(entry.id, entry.title, plan, delegated, progress, observedDirectory, source);
                    }
                }
                if (!observedUpdate || result.Outcome != LaunchOutcome.Requested)
                    status(result.Message);
            }
        }
        catch (Exception error)
        {
            status("No se pudo abrir. " + error.Message);
        }
    }
}
