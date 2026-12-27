using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;

internal partial class Program
{
    private const long ErrorLogLimit = 256 * 1024;
    private static Mutex instanceMutex;

    [DllImport("user32.dll")]
    private static extern IntPtr GetLastActivePopup(IntPtr window);

    private static string ErrorLogPath => Path.Combine(Home, "Errores-arcade.log");

    // Records the failure without paths, accounts or credentials. Logging never replaces the original error.
    private static void LogArcadeError(Exception error, string path = null)
    {
        if (error == null) return;
        path ??= ErrorLogPath;
        try
        {
            if (File.Exists(path) && new FileInfo(path).Length > ErrorLogLimit)
            {
                string previous = path + ".anterior";
                if (File.Exists(previous)) File.Delete(previous);
                File.Move(path, previous);
            }
            string detail = ArcadePrivateText.Clean(error.ToString());
            File.AppendAllText(path, DateTimeOffset.UtcNow.ToString("o") + " · v" +
                typeof(Program).Assembly.GetName().Version.ToString(3) + Environment.NewLine +
                detail + Environment.NewLine + Environment.NewLine, new UTF8Encoding(false));
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private static void CaptureUnhandledErrors()
    {
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, args) =>
        {
            LogArcadeError(args.Exception);
            MessageBox.Show(args.Exception.Message + Environment.NewLine + Environment.NewLine +
                "El detalle queda en Errores-arcade.log, en la carpeta de Arcade.",
                "RuFFy Arcade", MessageBoxButtons.OK, MessageBoxIcon.Hand);
        };
        AppDomain.CurrentDomain.UnhandledException += (_, args) => LogArcadeError(args.ExceptionObject as Exception);
    }

    private static string InstanceName(string home)
    {
        using (SHA256 hash = SHA256.Create())
            return @"Local\RuFFy.Arcade.Window." + BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(
                Path.GetFullPath(home).TrimEnd('\\').ToUpperInvariant()))).Replace("-", "");
    }

    // Returns true only when the library that is already open could be shown.
    private static bool ShowRunningArcade()
    {
        var mutex = new Mutex(false, InstanceName(Home));
        bool acquired;
        try { acquired = mutex.WaitOne(0); }
        catch (AbandonedMutexException) { acquired = true; }
        if (acquired)
        {
            instanceMutex = mutex;
            return false;
        }
        mutex.Dispose();
        using Process current = Process.GetCurrentProcess();
        for (int attempt = 0; attempt < 20; attempt++)
        {
            foreach (Process other in Process.GetProcessesByName(current.ProcessName))
                using (other)
                {
                    try
                    {
                        if (other.Id == current.Id || other.SessionId != current.SessionId ||
                            !String.Equals(other.MainModule.FileName, Application.ExecutablePath, StringComparison.OrdinalIgnoreCase))
                            continue;
                        IntPtr window = other.MainWindowHandle;
                        if (window == IntPtr.Zero) continue;
                        if (IsIconic(window)) ShowWindowAsync(window, 9);
                        SetForegroundWindow(GetLastActivePopup(window));
                        return true;
                    }
                    catch (InvalidOperationException) { }
                    catch (System.ComponentModel.Win32Exception) { }
                }
            Thread.Sleep(100);
        }
        return false;
    }

    private static void ReleaseArcadeInstance()
    {
        if (instanceMutex == null) return;
        try { instanceMutex.ReleaseMutex(); }
        catch (ApplicationException) { }
        instanceMutex.Dispose();
        instanceMutex = null;
    }

    private static void VerifyResilience()
    {
        string log = Path.Combine(Path.GetTempPath(), "RuFFyArcade-Errores-" + Guid.NewGuid().ToString("N") + ".log");
        try
        {
            LogArcadeError(new IOException("Fallo en C:\\Users\\Nombre\\ficha con prueba@example.test"), log);
            string text = File.ReadAllText(log);
            if (!text.Contains("IOException") || text.Contains("Nombre") || text.Contains("example.test"))
                throw new InvalidOperationException("El registro de errores perdió el fallo o conserva datos privados.");
            File.WriteAllText(log, new string('x', (int)ErrorLogLimit + 1));
            LogArcadeError(new IOException("Nuevo"), log);
            if (new FileInfo(log).Length > 4096 || !File.Exists(log + ".anterior"))
                throw new InvalidOperationException("El registro de errores no limita su tamaño.");
        }
        finally
        {
            File.Delete(log);
            File.Delete(log + ".anterior");
        }
        if (InstanceName(@"C:\Arcade\") != InstanceName(@"c:\arcade") || InstanceName(@"C:\Arcade") == InstanceName(@"C:\Otra"))
            throw new InvalidOperationException("La identidad de la ventana no distingue la carpeta de Arcade.");
    }
}
