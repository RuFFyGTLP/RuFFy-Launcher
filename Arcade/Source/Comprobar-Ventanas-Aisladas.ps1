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
using System.Drawing;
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
            Program.VerifyLiveDisplayChange();
            File.WriteAllText(args[0], "Verificados dos HWND superiores, identidad de sesión, minimización y cierre con ventanas ocultas por DWM y sin activarlas. " +
                "Una sesión observada pasó de activa a cerrada, con la misma edición y duración persistida. Un formulario oculto se recolocó tras retirar un monitor simulado.");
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

    internal static void VerifyLiveDisplayChange()
    {
        var primary = (Bounds: new Rectangle(0, 0, 1280, 760), Work: new Rectangle(0, 0, 1280, 720), Primary: true);
        var secondary = (Bounds: new Rectangle(-1920, 0, 1920, 1080), Work: new Rectangle(-1920, 0, 1920, 1040), Primary: false);
        var source = new Rectangle(-1800, 150, 1000, 800);
        var expected = new Rectangle(140, 0, 1000, 720);
        using var form = new Form { StartPosition = FormStartPosition.Manual, Bounds = source };
        var topology = new[] { primary, secondary };
        int changes = 0;
        using var monitor = WatchWindowDisplays(form, displays =>
        {
            form.Bounds = BoundsAfterDisplayChange(form.Bounds, displays, form.MinimumSize);
            changes++;
        }, () => topology);
        int ticks = 0;
        monitor.Tick += (_, _) => ticks++;

        void WaitUntil(Func<bool> done)
        {
            var elapsed = Stopwatch.StartNew();
            while (!done() && elapsed.Elapsed.TotalSeconds < 5)
            {
                Application.DoEvents();
                Thread.Sleep(20);
            }
            if (!done()) throw new InvalidOperationException("No se observó el cambio esperado de topología.");
        }

        topology = new[] { primary };
        WaitUntil(() => changes == 1);
        if (form.Bounds != expected || form.Visible)
            throw new InvalidOperationException("La ventana no volvió al área de trabajo del monitor restante.");

        topology = new[] { primary, secondary };
        WaitUntil(() => changes == 2);
        form.Bounds = source;
        form.WindowState = FormWindowState.Minimized;
        int previous = ticks;
        topology = new[] { primary };
        WaitUntil(() => ticks > previous);
        if (form.WindowState != FormWindowState.Minimized || changes != 2)
            throw new InvalidOperationException("El cambio de topología restauró antes de tiempo una ventana minimizada.");
        form.WindowState = FormWindowState.Normal;
        WaitUntil(() => changes == 3);
        if (form.Bounds != expected || form.Visible)
            throw new InvalidOperationException("La ventana restaurada no volvió al área de trabajo del monitor restante.");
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
