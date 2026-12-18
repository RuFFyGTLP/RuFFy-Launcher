using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;

internal partial class Program
{
    private static bool Sha256Pin(string value) =>
        Regex.IsMatch(value ?? "", @"\A[0-9A-Fa-f]{64}\z");

    private static bool IsStartupUpgrade(string candidate, Version running) =>
        Version.TryParse(candidate, out Version parsed) && parsed.Revision == -1 && parsed.Build >= 0
        && parsed > new Version(running.Major, running.Minor, Math.Max(0, running.Build));

    private sealed class QueuedStartupRelease
    {
        public string Folder { get; set; }
        public string Version { get; set; }
        public string Sha256 { get; set; }
        public string ReceiptSha256 { get; set; }
        public string MigrationPlan { get; set; }
    }

    private static bool IsRegularStartupPath(string path)
    {
        try { return (File.GetAttributes(path) & FileAttributes.ReparsePoint) == 0; }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }

    private static string ReviewedStartupArguments(QueuedStartupRelease release, Version running)
    {
        if (release == null || !Regex.IsMatch(release.Folder ?? "", @"\A[0-9a-f]{32}\z")
            || !Sha256Pin(release.Sha256) || !Sha256Pin(release.ReceiptSha256) || !Sha256Pin(release.MigrationPlan)
            || !IsStartupUpgrade(release.Version, running))
            return null;

        string pendingRoot = Path.Combine(Home, "Actualizaciones-locales");
        string folder = Path.Combine(pendingRoot, release.Folder);
        if (!IsRegularStartupPath(pendingRoot) || !IsRegularStartupPath(folder)
            || !IsRegularStartupPath(Path.Combine(folder, "Release.json"))
            || !IsRegularStartupPath(Path.Combine(folder, "RuFFy Arcade.exe")))
            return null;

        return "-PackagePath " + Quote(folder) + " -ExpectedSha256 " + release.Sha256
            + " -ExpectedReceiptSha256 " + release.ReceiptSha256;
    }

    private static bool TryApplyQueuedStartupUpdate()
    {
        if (IsArcadeDemo) return false;
        string pointer = Path.Combine(Home, "Actualizacion-pendiente.json");
        if (!File.Exists(pointer) || !IsRegularStartupPath(pointer)) return false;
        try
        {
            var info = new FileInfo(pointer);
            if (info.Length > 4096) return false;
            var release = SteamJson().Deserialize<QueuedStartupRelease>(File.ReadAllText(pointer));
            string verifiedArgs = ReviewedStartupArguments(release, typeof(Program).Assembly.GetName().Version);
            if (verifiedArgs == null) return false;

            string inspected = RunDeploymentToolAsync("-Inspect -Json " + verifiedArgs).GetAwaiter().GetResult();
            var preview = SteamJson().Deserialize<UpdateInspection>(inspected);
            if (preview == null || preview.Version != release.Version ||
                !String.Equals(preview.Sha256, release.Sha256, StringComparison.OrdinalIgnoreCase) ||
                !String.Equals(preview.ReceiptSha256, release.ReceiptSha256, StringComparison.OrdinalIgnoreCase) ||
                !String.Equals(preview.MigrationPlan, release.MigrationPlan, StringComparison.OrdinalIgnoreCase))
                return false;

            string claimed = Path.Combine(Home, "Actualizacion-intentada-" + release.Folder + ".json");
            File.Move(pointer, claimed);
            try
            {
                WriteAtomic(UpdateResultPath, SteamJson().Serialize(new UpdateStatus
                {
                    success = false,
                    message = "Se preparó la actualización a " + release.Version +
                        ". Todavía no hay confirmación de instalación ni de reapertura."
                }));
                string pid;
                using (Process current = Process.GetCurrentProcess()) pid = current.Id.ToString(CultureInfo.InvariantCulture);
                using (Process worker = Process.Start(DeploymentInvocation("-Install -WriteUpdateResult -RestartArcade -WaitForProcessId " +
                    pid + " " + verifiedArgs + " -ExpectedMigrationPlan " + release.MigrationPlan, false)))
                    if (worker == null) throw new IOException("Windows no pudo programar la actualizaci\u00f3n.");
                return true;
            }
            catch
            {
                if (!File.Exists(pointer)) File.Move(claimed, pointer);
                throw;
            }
        }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException ||
            error is InvalidOperationException || error is ArgumentException || error is TimeoutException ||
            error is System.ComponentModel.Win32Exception)
        {
            // A broken or inaccessible pending package must not prevent the regular startup.
            return false;
        }
    }

    private static void VerifyStartupVersionRule()
    {
        var running = new Version(1, 7, 3, 0);
        if (!IsStartupUpgrade("1.7.4", running) || !IsStartupUpgrade("2.0.0", running) ||
            IsStartupUpgrade("1.7.3", running) || IsStartupUpgrade("1.6.1", running) ||
            IsStartupUpgrade("1.7.4.0", running) || IsStartupUpgrade("otra", running) ||
            ReviewedStartupArguments(new QueuedStartupRelease { Folder = "..", Version = "2.0.0" }, running) != null)
            throw new InvalidOperationException("La actualizaci\u00f3n autom\u00e1tica acept\u00f3 un dato fuera de criterio.");
    }
}