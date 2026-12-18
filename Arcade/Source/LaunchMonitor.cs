using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

internal enum LaunchOutcome
{
    Requested,
    Confirmed,
    Closed,
    Duration,
    AwaitingProcess,
    Unobserved,
    EarlyExit,
    Failed,
    AlreadyActive
}

internal sealed class LaunchResult
{
    public readonly LaunchOutcome Outcome;
    public readonly string Message;
    public readonly Guid SessionId;
    public readonly int? WindowsError;

    public LaunchResult(LaunchOutcome outcome, string message, Guid sessionId, int? windowsError = null)
    {
        Outcome = outcome;
        Message = message;
        SessionId = sessionId;
        WindowsError = windowsError;
    }
}

internal sealed class LaunchMonitor
{
    private static readonly TimeSpan InitialWait = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan MaximumWait = TimeSpan.FromSeconds(45);
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(500);
    private readonly string historyPath;
    private readonly string locksDirectory;
    private readonly string historyLockName;

    public LaunchMonitor(string historyPath)
    {
        this.historyPath = Path.GetFullPath(historyPath);
        locksDirectory = Path.Combine(Path.GetDirectoryName(this.historyPath), "Sesiones");
        historyLockName = @"Local\RuFFy.Arcade.Sessions." + Hash(this.historyPath.ToUpperInvariant());
    }

    /// <summary>
    /// Submits a launch and returns immediately. The application receives later lifecycle events
    /// via its progress reporter. Existing processes are only observed and never stopped here.
    /// </summary>
    public LaunchResult Start(string editionId, string title, ProcessStartInfo plan, bool delegated,
        IProgress<LaunchResult> progress = null, string observedDirectory = null, string source = null)
    {
        Guid sessionId = Guid.NewGuid();
        FileStream editionLease;
        try
        {
            Directory.CreateDirectory(locksDirectory);
            editionLease = new FileStream(Path.Combine(locksDirectory, Hash(editionId.ToUpperInvariant()) + ".lock"),
                FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        }
        catch (IOException error) when ((error.HResult & 0xFFFF) == 32 || (error.HResult & 0xFFFF) == 33)
        {
            return new LaunchResult(LaunchOutcome.AlreadyActive,
                "Esta edición ya tiene una sesión activa o un arranque en espera.", Guid.Empty);
        }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
        {
            return Record(sessionId, editionId, title, source, LaunchOutcome.Failed, "No se pudo reservar la sesión.");
        }

        HashSet<(int id, long started)> existing;
        try
        {
            existing = observedDirectory == null ? null : SnapshotDirectory(observedDirectory);
        }
        catch (Exception error) when (error is IOException || error is ArgumentException || error is InvalidOperationException)
        {
            editionLease.Dispose();
            return Record(sessionId, editionId, title, source, LaunchOutcome.Failed, "No se pudo comprobar la carpeta instalada.");
        }

        var requested = Record(sessionId, editionId, title, source, LaunchOutcome.Requested, "Solicitud de arranque registrada.");
        Stopwatch elapsed = Stopwatch.StartNew();
        Process process;
        try
        {
            process = Process.Start(plan);
        }
        catch (Exception error) when (error is System.ComponentModel.Win32Exception ||
            error is InvalidOperationException || error is ArgumentException || error is IOException ||
            error is UnauthorizedAccessException)
        {
            editionLease.Dispose();
            int? code = (error as System.ComponentModel.Win32Exception)?.NativeErrorCode;
            return Record(sessionId, editionId, title, source, LaunchOutcome.Failed,
                code switch
                {
                    740 => "Windows requiere permisos de administrador para iniciar este ejecutable (740).",
                    1223 => "Se canceló la solicitud de permisos de Windows.",
                    int value => "El sistema rechazó el arranque. Código de Windows " +
                        value.ToString(CultureInfo.InvariantCulture) + ".",
                    _ => "El sistema rechazó el arranque."
                },
                exitCode: code);
        }

        if (existing == null && (delegated || process == null))
        {
            process?.Dispose();
            _ = ReleaseAfterSubmissionAsync(editionLease);
            return Record(sessionId, editionId, title, source, LaunchOutcome.Unobserved,
                "Solicitud enviada al cliente. Esta fuente no expone un proceso de juego verificable.");
        }

        _ = Task.Run(() => ObserveAsync(sessionId, editionId, title, source, process, editionLease,
            elapsed, progress, observedDirectory, existing));
        return requested;
    }

    private static async Task ReleaseAfterSubmissionAsync(FileStream lease)
    {
        using (lease)
            await Task.Delay(TimeSpan.FromSeconds(2)).ConfigureAwait(false);
    }

    private async Task ObserveAsync(Guid sessionId, string editionId, string title, string source, Process starter,
        FileStream lease, Stopwatch elapsed, IProgress<LaunchResult> progress, string observedDirectory,
        HashSet<(int id, long started)> existing)
    {
        using (lease)
        using (starter)
        {
            void Report(LaunchOutcome outcome, string message, long? duration = null, int? pid = null,
                int? exitCode = null, DateTime? processStarted = null)
            {
                LaunchResult update = Record(sessionId, editionId, title, source, outcome, message, duration,
                    pid, exitCode, processStarted);
                try { progress?.Report(update); }
                catch (InvalidOperationException) { }
            }

            try
            {
                Process observed = starter;
                if (existing != null)
                {
                    bool waitingReported = false;
                    observed = null;
                    while (observed == null && elapsed.Elapsed < MaximumWait)
                    {
                        if (!waitingReported && elapsed.Elapsed >= InitialWait)
                        {
                            waitingReported = true;
                            Report(LaunchOutcome.AwaitingProcess,
                                "El cliente sigue preparando el juego. Arcade continúa observando en segundo plano.");
                        }

                        observed = FindNewProcess(observedDirectory, existing);
                        if (observed == null)
                            await Task.Delay(PollInterval).ConfigureAwait(false);
                    }

                    if (observed == null)
                    {
                        Report(LaunchOutcome.Unobserved,
                            "Arcade todavía no ha identificado el proceso del juego tras 45 segundos.");
                        return;
                    }
                }

                try
                {
                    int pid = observed.Id;
                    DateTime? started = ReadStartTime(observed);
                    long detected = elapsed.ElapsedMilliseconds;
                    Report(LaunchOutcome.Confirmed,
                        (existing == null ? "Proceso del juego detectado. PID " : "Proceso nuevo de la instalación detectado. PID ") +
                        pid.ToString(CultureInfo.InvariantCulture) + ".", pid: pid, processStarted: started);

                    await WaitForExitAsync(observed).ConfigureAwait(false);
                    int exitCode = observed.ExitCode;
                    long milliseconds = Math.Max(0, elapsed.ElapsedMilliseconds - detected);
                    if (started.HasValue)
                        milliseconds = Math.Max(0, (long)(observed.ExitTime.ToUniversalTime() - started.Value).TotalMilliseconds);
                    bool early = exitCode != 0 && milliseconds < 3500;
                    Report(early ? LaunchOutcome.EarlyExit : LaunchOutcome.Closed,
                        (early ? "El proceso se cerró durante el arranque. Código " : "Sesión cerrada. Código ") +
                        exitCode.ToString(CultureInfo.InvariantCulture) + ".", pid: pid, exitCode: exitCode);
                    Report(LaunchOutcome.Duration, "Duración observada de la sesión.", milliseconds, pid);
                }
                finally
                {
                    if (!ReferenceEquals(observed, starter))
                        observed.Dispose();
                }
            }
            catch (Exception error) when (error is InvalidOperationException || error is NotSupportedException ||
                error is System.ComponentModel.Win32Exception || error is IOException || error is UnauthorizedAccessException)
            {
                Report(LaunchOutcome.Unobserved, "La observación del proceso de juego se interrumpió.");
            }
        }
    }

    private static async Task WaitForExitAsync(Process process)
    {
        var exited = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        EventHandler handler = (_, __) => exited.TrySetResult(true);
        process.Exited += handler;
        try
        {
            process.EnableRaisingEvents = true;
            if (process.HasExited)
                exited.TrySetResult(true);
            await exited.Task.ConfigureAwait(false);
        }
        finally
        {
            process.Exited -= handler;
        }
    }

    public static bool IsExecutableRunning(string executable)
    {
        if (String.IsNullOrWhiteSpace(executable))
            return false;

        bool running = false;
        string path = Path.GetFullPath(executable);
        foreach (Process candidate in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(executable)))
        {
            using (candidate)
                running |= String.Equals(path, ProcessPath(candidate), StringComparison.OrdinalIgnoreCase);
        }
        return running;
    }

    private static string DirectoryPrefix(string directory)
    {
        return Path.GetFullPath(directory).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
    }

    private static HashSet<(int id, long started)> SnapshotDirectory(string directory)
    {
        string prefix = DirectoryPrefix(directory);
        var ids = new HashSet<(int id, long started)>();
        foreach (Process process in Process.GetProcesses())
        {
            using (process)
            {
                if (ProcessPath(process)?.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) == true)
                    ids.Add((process.Id, ReadStartTime(process)?.Ticks ?? 0));
            }
        }
        return ids;
    }

    private static Process FindNewProcess(string directory, HashSet<(int id, long started)> existing)
    {
        string prefix = DirectoryPrefix(directory);
        Process found = null;
        foreach (Process process in Process.GetProcesses())
        {
            bool keep = false;
            try
            {
                if (found == null && ProcessPath(process)?.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) == true &&
                    !existing.Contains((process.Id, ReadStartTime(process)?.Ticks ?? 0)) && !process.HasExited)
                {
                    found = process;
                    keep = true;
                }
            }
            catch (System.ComponentModel.Win32Exception) { }
            catch (InvalidOperationException) { }
            finally
            {
                if (!keep)
                    process.Dispose();
            }
        }
        return found;
    }

    private static string ProcessPath(Process process)
    {
        try { return process.MainModule?.FileName; }
        catch (System.ComponentModel.Win32Exception) { return null; }
        catch (InvalidOperationException) { return null; }
        catch (NotSupportedException) { return null; }
    }

    private static DateTime? ReadStartTime(Process process)
    {
        try { return process.StartTime.ToUniversalTime(); }
        catch (System.ComponentModel.Win32Exception) { return null; }
        catch (InvalidOperationException) { return null; }
        catch (NotSupportedException) { return null; }
    }

    private LaunchResult Record(Guid session, string editionId, string title, string source, LaunchOutcome outcome, string message,
        long? duration = null, int? pid = null, int? exitCode = null, DateTime? processStarted = null)
    {
        var result = new LaunchResult(outcome, message, session, outcome == LaunchOutcome.Failed ? exitCode : null);
        string line = String.Join("\t", DateTimeOffset.UtcNow.ToString("o", CultureInfo.InvariantCulture),
            Clean(ArcadePrivateText.Clean(title)), outcome.ToString(), Clean(ArcadePrivateText.Clean(message)), session.ToString("N"),
            Clean(DiagnosticCredentialText.Redact(editionId)),
            duration?.ToString(CultureInfo.InvariantCulture), pid?.ToString(CultureInfo.InvariantCulture),
            exitCode?.ToString(CultureInfo.InvariantCulture), Clean(DiagnosticCredentialText.Redact(source)),
            processStarted?.ToString("o", CultureInfo.InvariantCulture));
        try
        {
            using (var historyLock = new Mutex(false, historyLockName))
            {
                bool acquired = false;
                try
                {
                    try { acquired = historyLock.WaitOne(TimeSpan.FromSeconds(2)); }
                    catch (AbandonedMutexException) { acquired = true; }
                    if (acquired)
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(historyPath));
                        using (FileStream stream = OpenHistoryForAppend())
                        using (var writer = new StreamWriter(stream, new UTF8Encoding(false)))
                            writer.WriteLine(line);
                    }
                }
                finally
                {
                    if (acquired)
                        historyLock.ReleaseMutex();
                }
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return result;
    }

    private FileStream OpenHistoryForAppend()
    {
        for (int attempt = 0; ; attempt++)
        {
            try
            {
                return new FileStream(historyPath, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
            }
            catch (IOException error) when (attempt < 20 &&
                ((error.HResult & 0xFFFF) == 32 || (error.HResult & 0xFFFF) == 33))
            {
                Thread.Sleep(15);
            }
        }
    }

    private static string Hash(string value)
    {
        using (SHA256 hash = SHA256.Create())
            return BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(value))).Replace("-", "");
    }

    private static string Clean(string value)
    {
        return (value ?? "").Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' ');
    }
}
