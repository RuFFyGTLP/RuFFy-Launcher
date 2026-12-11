[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$root = Join-Path ([IO.Path]::GetTempPath()) ('RuFFy-Ventanas-' + [Guid]::NewGuid().ToString('N'))
$null = New-Item -ItemType Directory -Path $root
Get-ChildItem -LiteralPath $PSScriptRoot -File | Where-Object Extension -in '.cs','.csproj','.ico','.manifest','.resx' |
    ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination $root }

@'
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal static class WindowFixture
{
    [STAThread]
    public static int Main(string[] args)
    {
        try
        {
            if (args.Length == 2 && args[0] == "--juego-cloaked")
            {
                Program.RunCloakedGame(args[1]);
                return 0;
            }

            Program.VerifyRealSessionWindows();
            Program.VerifyObservedSession(Path.GetDirectoryName(args[0]));
            File.WriteAllText(args[0], "Verificados dos HWND superiores, identidad de sesión, minimización y cierre con ventanas ocultas por DWM y sin activarlas. Una sesión observada pasó de activa a cerrada, con la misma edición y duración persistida.");
            return 0;
        }
        catch (Exception error)
        {
            File.WriteAllText(args[0], error.ToString());
            return 1;
        }
    }
}

internal partial class Program
{
    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out int value, int size);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr window, int command);

    private sealed class FixtureWindow : NativeWindow, IDisposable
    {
        internal FixtureWindow(string caption, IntPtr owner)
        {
            const int overlappedWindow = 0x00CF0000;
            const int toolWindow = 0x00000080;
            const int noActivate = 0x08000000;
            CreateHandle(new CreateParams
            {
                Caption = caption, Parent = owner, Style = overlappedWindow, ExStyle = toolWindow | noActivate,
                Width = 100, Height = 100
            });
        }

        internal void ShowCloaked()
        {
            const int cloak = 13;
            const int cloaked = 14;
            const int cloakedByApp = 1;
            const int showNoActivate = 4;
            int enabled = 1;
            Marshal.ThrowExceptionForHR(DwmSetWindowAttribute(Handle, cloak, ref enabled, sizeof(int)));
            Marshal.ThrowExceptionForHR(DwmGetWindowAttribute(Handle, cloaked, out int state, sizeof(int)));
            if ((state & cloakedByApp) == 0)
                throw new InvalidOperationException("DWM no oculta la ventana de prueba.");
            ShowWindow(Handle, showNoActivate);
        }

        public void Dispose() => DestroyHandle();
    }

    internal static void RunCloakedGame(string folder)
    {
        using var game = new FixtureWindow("Juego observado", IntPtr.Zero);
        game.ShowCloaked();
        File.WriteAllText(Path.Combine(folder, "ventana-lista.txt"), game.Handle.ToInt64().ToString());
        string exitSignal = Path.Combine(folder, "cerrar-juego.txt");
        var timeout = Stopwatch.StartNew();
        while (!File.Exists(exitSignal) && timeout.Elapsed < TimeSpan.FromSeconds(15))
        {
            Application.DoEvents();
            Thread.Sleep(20);
        }
        if (!File.Exists(exitSignal))
            throw new InvalidOperationException("No llegó la señal de cierre del juego de prueba.");
    }

    internal static void VerifyObservedSession(string folder)
    {
        string history = Path.Combine(folder, "Historial-arranques.tsv");
        string windowReady = Path.Combine(folder, "ventana-lista.txt");
        string exitSignal = Path.Combine(folder, "cerrar-juego.txt");
        var launch = new LaunchMonitor(history);
        var plan = new ProcessStartInfo(Assembly.GetExecutingAssembly().Location, "--juego-cloaked \"" + folder + "\"")
        {
            UseShellExecute = false, CreateNoWindow = true
        };
        LaunchResult request = launch.Start("edicion-aislada", "Juego observado", plan, false, source: "Local y ports");
        SessionHistoryRow Current() => SessionHistoryReader.Read(history, null).SingleOrDefault(row => row.Id == request.SessionId);

        try
        {
            if (request.Outcome != LaunchOutcome.Requested ||
                !SpinWait.SpinUntil(() => File.Exists(windowReady) && Current()?.Outcome == LaunchOutcome.Confirmed, 8000))
                throw new InvalidOperationException("No se observó la sesión activa en el historial.");

            SessionHistoryRow active = Current();
            using (Process running = active.TryGetRunningProcess())
            {
                IntPtr window = GetSessionWindow(running);
                if (active.Title != "Juego observado" || active.EditionId != "edicion-aislada" ||
                    !active.ProcessStarted.HasValue || window == IntPtr.Zero ||
                    window.ToInt64() != long.Parse(File.ReadAllText(windowReady)) || GetForegroundWindow() == window)
                    throw new InvalidOperationException("La sesión activa no ofrece la ventana del juego y la identidad esperadas.");
            }
        }
        finally
        {
            File.WriteAllText(exitSignal, "");
        }

        if (!SpinWait.SpinUntil(() =>
        {
            SessionHistoryRow row = Current();
            return row?.Outcome == LaunchOutcome.Closed && row.DurationMilliseconds > 0;
        }, 8000))
            throw new InvalidOperationException("No se observó el cierre con duración guardada.");
        SessionHistoryRow closed = Current();
        using Process finished = closed.TryGetRunningProcess();
        if (closed.EditionId != "edicion-aislada" || !closed.Observed || closed.ExitCode != 0 || finished != null)
            throw new InvalidOperationException("El cierre no conservó la identidad de la sesión.");
    }

    internal static void VerifyRealSessionWindows()
    {
        using Process process = Process.GetCurrentProcess();
        using (var game = new FixtureWindow("Juego de prueba", IntPtr.Zero))
        using (var related = new FixtureWindow("Ventana secundaria de prueba", game.Handle))
        {
            game.ShowCloaked();
            related.ShowCloaked();
            var row = new SessionHistoryRow
            {
                Outcome = LaunchOutcome.Confirmed, ProcessId = process.Id,
                ProcessStarted = process.StartTime.ToUniversalTime()
            };
            using Process running = row.TryGetRunningProcess();
            if (GetSessionWindow(running) != game.Handle || game.Handle == related.Handle ||
                !WindowBelongsToProcess(related.Handle, process.Id))
                throw new InvalidOperationException("La sesión no resolvió la ventana principal del proceso.");

            const int minimizeNoActivate = 7;
            ShowWindow(game.Handle, minimizeNoActivate);
            if (!IsIconic(game.Handle) || GetSessionWindow(running) != game.Handle)
                throw new InvalidOperationException("La sesión no resolvió la ventana principal minimizada.");
            IntPtr foreground = GetForegroundWindow();
            if (foreground == game.Handle || foreground == related.Handle)
                throw new InvalidOperationException("Una ventana de prueba tomó el foco.");
        }
        if (GetSessionWindow(process) != IntPtr.Zero)
            throw new InvalidOperationException("La sesión devolvió una ventana principal tras cerrar ambos HWND.");
    }
}
'@ | Set-Content -LiteralPath (Join-Path $root 'WindowFixture.cs') -Encoding UTF8

dotnet build (Join-Path $root 'RuFFy Arcade.csproj') -c Release -v:q -p:StartupObject=WindowFixture
if ($LASTEXITCODE) { exit $LASTEXITCODE }
$report = Join-Path $root 'resultado.txt'
$process = Start-Process -FilePath (Join-Path $root 'bin\Release\net481\RuFFy Arcade.exe') -ArgumentList ('"' + $report + '"') -WindowStyle Hidden -PassThru
if (!$process.WaitForExit(30000)) {
    Stop-Process -Id $process.Id
    throw "La prueba de ventanas superó el tiempo máximo en $root."
}
if (Test-Path -LiteralPath $report) { Get-Content -LiteralPath $report -Encoding UTF8 }
if ($process.ExitCode) { throw "La prueba de ventanas falló en $root." }
"Prueba aislada en $root"
