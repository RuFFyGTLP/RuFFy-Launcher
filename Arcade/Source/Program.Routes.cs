using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;

internal partial class Program
{
    private sealed class RouteOverride
    {
        public string Executable { get; set; }
        public string[] Arguments { get; set; }
        public string[] Required { get; set; }
        public string SaveProfileIdentity { get; set; }
        public string WorkingDirectory { get; set; }
    }

    private static string RoutesPath => Path.Combine(Home, "Rutas-manuales.json");
    private static Dictionary<string, RouteOverride> routeOverrides;

    private static Dictionary<string, RouteOverride> RouteOverrides()
    {
        if (routeOverrides != null)
            return routeOverrides;

        routeOverrides = File.Exists(RoutesPath)
            ? SteamJson().Deserialize<Dictionary<string, RouteOverride>>(LibraryUserState.Read(RoutesPath))
            : null;
        return routeOverrides ??= new Dictionary<string, RouteOverride>(StringComparer.OrdinalIgnoreCase);
    }

    private static void ApplyManualRoutes(IEnumerable<Entry> entries)
    {
        foreach (Entry entry in entries)
        {
            if (RouteOverrides().TryGetValue(entry.id, out RouteOverride route))
                ApplyRoute(entry, route);
        }
    }

    private static void ApplyRoute(Entry entry, RouteOverride route)
    {
        entry.exe = route.Executable;
        entry.args = route.Arguments;
        entry.required = route.Required;
        if (route.SaveProfileIdentity != null) entry.saveProfileIdentity = route.SaveProfileIdentity;
        if (route.WorkingDirectory != null) entry.workingDirectory = route.WorkingDirectory;
    }

    private static bool IsExplicitRoute(Entry entry, string executable)
    {
        return entry.id != null && RouteOverrides().TryGetValue(entry.id, out RouteOverride route) &&
            String.Equals(executable, route.Executable, StringComparison.OrdinalIgnoreCase);
    }

    private static bool SelectFile(IWin32Window owner, string title, string filter, out string filename)
    {
        using (var dialog = new OpenFileDialog
        {
            Title = title,
            Filter = filter,
            CheckFileExists = true,
            Multiselect = false,
            RestoreDirectory = true,
            DereferenceLinks = false
        })
        {
            bool accepted = dialog.ShowDialog(owner) == DialogResult.OK;
            filename = accepted ? dialog.FileName : null;
            return accepted;
        }
    }

    private delegate bool RepairFilePicker(IWin32Window owner, string title, string filter, out string filename);

    private static bool ShowRouteRepair(IWin32Window owner, Entry entry, RepairFilePicker picker = null)
    {
        // A registered Windows application is resolved by its AppID, not by an arbitrary executable.
        if (IsAppsFolderEntry(entry))
        {
            MessageBox.Show(owner, "Para restaurar este acceso, instala o repara la aplicación desde Microsoft Store o Xbox.",
                entry.title, MessageBoxButtons.OK, MessageBoxIcon.Information);
            return false;
        }

        picker ??= SelectFile;
        if (!picker(owner, "Seleccionar el ejecutable de " + entry.title, "Aplicaciones (*.exe)|*.exe", out string target))
            return false;

        string[] required = (entry.required ?? Array.Empty<string>()).ToArray();
        string[] arguments = (entry.args ?? Array.Empty<string>()).ToArray();

        for (int i = 0; i < required.Length; i++)
        {
            if (File.Exists(required[i]))
                continue;

            string current = required[i];
            if (!picker(owner, "Localizar " + Path.GetFileName(current), "Todos los archivos (*.*)|*.*", out string replacement))
                return false;

            required[i] = replacement;
            arguments = arguments.Select(arg => String.Equals(arg, current, StringComparison.OrdinalIgnoreCase) ? replacement : arg).ToArray();
        }

        var route = new RouteOverride
        {
            Executable = target, Arguments = arguments, Required = required,
            SaveProfileIdentity = Emulator(entry) ? entry.saveProfileIdentity ?? entry.exe : null,
            WorkingDirectory = !String.IsNullOrEmpty(entry.exe) &&
                String.Equals(entry.workingDirectory, Path.GetDirectoryName(entry.exe), StringComparison.OrdinalIgnoreCase)
                    ? Path.GetDirectoryName(target) : entry.workingDirectory
        };
        WriteRouteOverrides(new Dictionary<Entry, RouteOverride> { [entry] = route });
        return true;
    }

    private static void WriteRouteOverrides(Dictionary<Entry, RouteOverride> edits, string expected = null)
    {
        Dictionary<string, RouteOverride> updated = null;
        LibraryUserState.Update(RoutesPath, current =>
        {
            if (expected != null && !String.Equals(expected, current, StringComparison.Ordinal))
                throw new InvalidOperationException("Las rutas cambiaron durante la previsualización. Abre otra vez el inventario.");
            updated = String.IsNullOrWhiteSpace(current)
                ? new Dictionary<string, RouteOverride>()
                : SteamJson().Deserialize<Dictionary<string, RouteOverride>>(current) ?? new Dictionary<string, RouteOverride>();
            foreach (var edit in edits) updated[edit.Key.id] = edit.Value;
            return SteamJson().Serialize(updated);
        });
        routeOverrides = updated;
        foreach (var edit in edits) ApplyRoute(edit.Key, edit.Value);
    }
}
