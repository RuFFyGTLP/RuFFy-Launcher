using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;

internal enum LaunchOutcome
{
    Requested,
    Confirmed,
    EarlyExit,
    Failed
}

internal sealed class LaunchResult
{
    public readonly LaunchOutcome Outcome;
    public readonly string Message;

    public LaunchResult(LaunchOutcome outcome, string message)
    {
        Outcome = outcome;
        Message = message;
    }
}

internal sealed class LaunchMonitor
{
    private readonly string historyPath;
    private static readonly object HistoryLock = new object();

    public LaunchMonitor(string historyPath)
    {
        this.historyPath = historyPath;
    }

    public async Task<LaunchResult> StartAsync(
        string title, ProcessStartInfo plan, bool delegated, Action<LaunchResult> progress,
        string observedDirectory = null)
    {
        HashSet<int> existing = observedDirectory == null ? null : ProcessesIn(observedDirectory);
        Process process;
        try
        {
            process = Process.Start(plan);
        }
        catch (Exception error)
        {
            return Record(title, LaunchOutcome.Failed, "No se pudo solicitar el arranque. " + error.Message);
        }

        string requestMessage = "El sistema ha aceptado la solicitud de arranque.";
        var requested = Record(title, LaunchOutcome.Requested, requestMessage);
        using (process)
        {
            if (progress != null)
                progress(requested);

            if (existing != null)
            {
                for (int attempt = 0; attempt < 20; attempt++)
                {
                    await Task.Delay(500);
                    HashSet<int> current = await Task.Run(() => ProcessesIn(observedDirectory));
                    current.ExceptWith(existing);
                    foreach (int id in current)
                    {
                        return Record(title, LaunchOutcome.Confirmed,
                            "Detectado un proceso nuevo en la instalación del juego. PID " +
                            id.ToString(CultureInfo.InvariantCulture) + ".");
                    }
                }

                return Record(title, LaunchOutcome.Requested,
                    "Solicitud enviada al cliente. Arcade aún no ha detectado el proceso del juego.");
            }

            if (delegated || process == null)
                return requested;

            try
            {
                bool exited = await Task.Run(() => process.WaitForExit(3500));
                if (exited)
                {
                    return Record(title, LaunchOutcome.EarlyExit,
                        "El proceso se cerró durante el arranque. Código de salida " +
                        process.ExitCode.ToString(CultureInfo.InvariantCulture) + ".");
                }

                return Record(title, LaunchOutcome.Confirmed,
                    "Proceso de lanzamiento activo. PID " +
                    process.Id.ToString(CultureInfo.InvariantCulture) + ".");
            }
            catch (Exception error)
            {
                return Record(title, LaunchOutcome.Requested,
                    "Solicitud enviada. No se pudo comprobar el proceso. " + error.Message);
            }
        }
    }

    public static bool IsExecutableRunning(string executable)
    {
        if (String.IsNullOrWhiteSpace(executable))
            return false;

        bool running = false;
        var candidates = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(executable));
        foreach (Process candidate in candidates)
        {
            using (candidate)
            {
                if (!running)
                    running = String.Equals(Path.GetFullPath(executable), ProcessPath(candidate), StringComparison.OrdinalIgnoreCase);
            }
        }
        return running;
    }

    private static HashSet<int> ProcessesIn(string directory)
    {
        string prefix = Path.GetFullPath(directory).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var ids = new HashSet<int>();
        foreach (Process process in Process.GetProcesses())
        {
            using (process)
            {
                if (ProcessPath(process)?.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) == true)
                    ids.Add(process.Id);
            }
        }
        return ids;
    }

    private static string ProcessPath(Process process)
    {
        try { return process.MainModule?.FileName; }
        catch (System.ComponentModel.Win32Exception) { return null; }
        catch (InvalidOperationException) { return null; }
        catch (NotSupportedException) { return null; }
    }

    private LaunchResult Record(string title, LaunchOutcome outcome, string message)
    {
        var result = new LaunchResult(outcome, message);
        string line = DateTimeOffset.UtcNow.ToString("o", CultureInfo.InvariantCulture) + "\t" +
            Clean(title) + "\t" + outcome + "\t" + Clean(message) + Environment.NewLine;
        try
        {
            lock (HistoryLock)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(historyPath)));
                File.AppendAllText(historyPath, line);
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return result;
    }

    private static string Clean(string value)
    {
        return (value ?? "").Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' ');
    }
}
