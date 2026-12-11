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
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal static class WindowFixture
{
    [STAThread]
    public static int Main(string[] args)
    {
        try
        {
            Program.VerifyRealSessionWindows();
            File.WriteAllText(args[0], "Verificados dos HWND superiores, identidad de sesión, minimización y cierre con ventanas ocultas por DWM y sin activarlas.");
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
