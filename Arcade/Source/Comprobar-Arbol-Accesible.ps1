[CmdletBinding()]
param([string]$Executable = (Join-Path $PSScriptRoot '..\RuFFy Arcade.exe'))

$ErrorActionPreference = 'Stop'
if ($PSVersionTable.PSEdition -eq 'Core') {
    $frameworkShell = Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe'
    & $frameworkShell -NoProfile -STA -ExecutionPolicy Bypass -File $PSCommandPath -Executable $Executable
    if ($LASTEXITCODE) { throw 'La prueba de accesibilidad en Windows PowerShell falló.' }
    return
}
[Console]::OutputEncoding = [System.Text.UTF8Encoding]::new($false)
$binary = (Resolve-Path -LiteralPath $Executable).ProviderPath
$fixture = Join-Path ([IO.Path]::GetTempPath()) ('RuFFy-Arbol-Accesible-' + [Guid]::NewGuid().ToString('N'))
$null = New-Item -ItemType Directory -Path $fixture

Add-Type -OutputType WindowsApplication -OutputAssembly (Join-Path $fixture 'EscenarioTeclado.exe') -TypeDefinition @'
using System.IO;
public static class KeyboardScenario
{
    public static void Main(string[] args)
    {
        if (args.Length == 1) File.WriteAllText(args[0], "ok");
    }
}
'@

$routes = @{'aislada-80' = @{Executable = (Join-Path $fixture 'EscenarioTeclado.exe')}}
$routes | ConvertTo-Json -Depth 3 | Set-Content -LiteralPath (Join-Path $fixture 'Rutas-manuales.json') -Encoding UTF8

Add-Type -AssemblyName System.Windows.Forms,Accessibility,UIAutomationClient,UIAutomationTypes,WindowsBase
Add-Type -ReferencedAssemblies System,System.Core,System.Windows.Forms,System.Drawing,Accessibility,UIAutomationClient,UIAutomationTypes,WindowsBase -TypeDefinition @"
using Accessibility;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Automation;
using System.Windows.Forms;

public static class ArcadeAccessibleTreeProbe
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateDesktop(string name, IntPtr device, IntPtr mode, uint flags, uint access, IntPtr security);
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetThreadDesktop(IntPtr desktop);
    [DllImport("user32.dll")]
    private static extern bool CloseDesktop(IntPtr desktop);
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool PostMessage(IntPtr window, uint message, IntPtr key, IntPtr flags);

    [DllImport("oleacc.dll")]
    private static extern int AccessibleObjectFromWindow(IntPtr window, uint id, ref Guid iid,
        [MarshalAs(UnmanagedType.Interface)] out IAccessible accessible);

    public static void Run(string path, string folder)
    {
        const uint desktopAccess = 0x000F01FF; // DESKTOP_ALL_ACCESS
        var desktop = CreateDesktop("RuFFy-Arbol-" + Guid.NewGuid().ToString("N"), IntPtr.Zero,
            IntPtr.Zero, 0, desktopAccess, IntPtr.Zero);
        if (desktop == IntPtr.Zero) throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        try
        {
            Exception failure = null;
            var probe = new Thread(() =>
            {
                try
                {
                    AttachDesktop(desktop);
                    VerifyOnDesktop(desktop, path, folder);
                }
                catch (Exception error) { failure = error; }
            }) { IsBackground = true };
            probe.SetApartmentState(ApartmentState.STA);
            probe.Start();
            if (!probe.Join(30000)) throw new TimeoutException("La sonda de accesibilidad no terminó.");
            if (failure != null) throw new InvalidOperationException("Sonda en escritorio aislado.", failure);
        }
        finally { CloseDesktop(desktop); }
    }

    private static void VerifyOnDesktop(IntPtr desktop, string path, string folder)
    {
        File.WriteAllText(Path.Combine(folder, "Demo-Arcade.json"), "{}");
        var ready = new ManualResetEvent(false);
        Exception error = null;
        Form window = null;
        IList library = null;
        Control shelf = null;
        var uiThread = new Thread(() =>
        {
            try
            {
                AttachDesktop(desktop);
                Application.EnableVisualStyles();
                var asm = Assembly.LoadFrom(path);
                const BindingFlags staticPrivate = BindingFlags.Static | BindingFlags.NonPublic;
                var program = asm.GetType("Program", true);
                program.GetField("Home", staticPrivate).SetValue(null, folder);
                var entry = asm.GetType("Entry", true);
                library = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(entry));
                for (int i = 1; i <= 80; i++)
                {
                    var game = Activator.CreateInstance(entry, true);
                    entry.GetProperty("id").SetValue(game, "aislada-" + i, null);
                    entry.GetProperty("title").SetValue(game, "Ficha aislada " + i.ToString("00"), null);
                    entry.GetProperty("system").SetValue(game, "PC", null);
                    entry.GetProperty("engine").SetValue(game, "", null);
                    entry.GetProperty("exe").SetValue(game, "", null);
                    if (i == 80)
                    {
                        entry.GetProperty("exe").SetValue(game, Path.Combine(folder, "EscenarioTeclado.exe"), null);
                        entry.GetProperty("args").SetValue(game, new[] { Path.Combine(folder, "Lanzado-con-teclado.txt") }, null);
                    }
                    library.Add(game);
                }
                var galaxy = program.GetMethod("Galaxy", staticPrivate);
                var args = new object[galaxy.GetParameters().Length];
                args[0] = library;
                args[1] = "aislada-1";
                using (window = (Form)galaxy.Invoke(null, args))
                {
                    shelf = Descendants(window).Single(c => c.AccessibleName == "Biblioteca de juegos");
                    window.Shown += (_, __) => ready.Set();
                    Application.Run(window);
                }
            }
            catch (Exception failure) { error = failure; ready.Set(); }
        }) { IsBackground = true };
        uiThread.SetApartmentState(ApartmentState.STA);
        uiThread.Start();
        var results = new List<string>();
        try
        {
            if (!ready.WaitOne(TimeSpan.FromSeconds(15))) throw new TimeoutException("La biblioteca aislada no se abrió.");
            if (error != null) throw new InvalidOperationException("No se pudo crear Galaxy.", error);
            Sample(window, shelf, "Ficha aislada 01", results);
            IntPtr rootHandle = (IntPtr)window.Invoke((Func<IntPtr>)(() => window.Handle));
            var root = AutomationElement.FromHandle(rootHandle);
            var alternate = FindNamed(root, ControlType.Button, "Ficha aislada 02. PC. Arranque pendiente");
            if (alternate == null) throw new InvalidOperationException("El árbol UIA no contiene la segunda ficha visible.");
            Client(new IntPtr(alternate.Current.NativeWindowHandle)).accDoDefaultAction(0);
            if (!SpinWait.SpinUntil(() => alternate.Current.Name.EndsWith(". Seleccionado", StringComparison.Ordinal), 3000))
                throw new InvalidOperationException("La acción MSAA no seleccionó la segunda ficha de la biblioteca.");
            Sample(window, shelf, "Ficha aislada 02", results);
            results.Add("La acción MSAA seleccionó la segunda ficha y el árbol UIA reflejó los cambios en sus detalles.");
            window.Invoke((Action)(() => shelf.GetType().GetMethod("Reveal").Invoke(shelf, new[] { library[library.Count - 1] })));
            Sample(window, shelf, "Ficha aislada 80", results);
            if (FindNamed(root, ControlType.Button, "Ficha aislada 02. PC. Arranque pendiente. Seleccionado") != null)
                throw new InvalidOperationException("El árbol UIA conserva el nombre anterior tras reciclar fichas.");
            results.Add("El árbol UIA refleja la ficha al final de la biblioteca virtualizada.");
            IntPtr searchHandle = (IntPtr)window.Invoke((Func<IntPtr>)(() =>
            {
                shelf.GetType().GetMethod("Reveal").Invoke(shelf, new[] { library[0] });
                var search = Descendants(window).OfType<TextBox>().Single(control => control.AccessibleName == "Buscar juego");
                if (!search.Focus()) throw new InvalidOperationException("No se pudo enfocar el buscador.");
                return search.Handle;
            }));
            foreach (char character in "Ficha aislada 80") SendKey(searchHandle, 0x0102, character);
            SendKey(searchHandle, 0x0100, (int)Keys.Down);
            if (!SpinWait.SpinUntil(() => (bool)window.Invoke((Func<bool>)(() =>
                Descendants(shelf).Any(control => control.Focused && control.AccessibleName != null &&
                    control.AccessibleName.StartsWith("Ficha aislada 80.", StringComparison.Ordinal)))), 3000))
                throw new InvalidOperationException("Flecha abajo no aplicó la búsqueda ni trasladó el foco a la ficha.");
            IntPtr resultHandle = (IntPtr)window.Invoke((Func<IntPtr>)(() =>
                Descendants(shelf).Single(control => control.Focused).Handle));
            Sample(window, shelf, "Ficha aislada 80", results);
            if (FindNamed(root, ControlType.Text, "1 juego") == null ||
                FindNamed(root, ControlType.Button, "Jugar") == null)
                throw new InvalidOperationException("UIA no contiene el recuento filtrado ni la acción de la ficha lista.");
            SendKey(resultHandle, 0x0100, (int)Keys.Enter);
            if (!SpinWait.SpinUntil(() => File.Exists(Path.Combine(folder, "Lanzado-con-teclado.txt")), 5000))
                throw new InvalidOperationException("Intro no ejecutó el escenario de la ficha enfocada.");
            results.Add("Se escribió la consulta, se enfocó el resultado con Flecha abajo y se ejecutó la ficha con Intro.");

        }
        finally
        {
            File.WriteAllLines(Path.Combine(folder, "Arbol-accesible.txt"), results);
            if (window != null && window.IsHandleCreated) window.BeginInvoke((Action)window.Close);
            uiThread.Join(5000);
            ready.Dispose();
        }
    }

    private static void SendKey(IntPtr handle, uint message, int key)
    {
        if (!PostMessage(handle, message, new IntPtr(key), new IntPtr(1)))
            throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
    }

    private static void AttachDesktop(IntPtr desktop)
    {
        if (!SetThreadDesktop(desktop)) throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
    }

    private static IEnumerable<Control> Descendants(Control root)
    {
        yield return root;
        foreach (Control child in root.Controls)
            foreach (Control node in Descendants(child))
                yield return node;
    }

    private static IAccessible Client(IntPtr handle)
    {
        Guid iid = typeof(IAccessible).GUID;
        IAccessible accessible;
        Marshal.ThrowExceptionForHR(AccessibleObjectFromWindow(handle, 0xFFFFFFFCu, ref iid, out accessible));
        return accessible;
    }

    private static void Sample(Form window, Control shelf, string expected, List<string> results)
    {
        var handles = (IntPtr[])window.Invoke((Func<IntPtr[]>)(() => new[]
        {
            window.Handle,
            Descendants(shelf).Single(c => c.Visible && c.AccessibleName != null &&
                c.AccessibleName.StartsWith(expected + ".", StringComparison.Ordinal)).Handle
        }));
        results.Add("Selección: " + expected);
        var card = Client(handles[1]);
        int state = Convert.ToInt32(card.get_accState(0));
        results.Add("MSAA HWND de ficha: " + card.get_accName(0) + ", acción=" + card.get_accDefaultAction(0) + ", estado=" + state);
        if (Convert.ToInt32(card.get_accRole(0)) != 43 || (state & 2) == 0 || !card.get_accName(0).StartsWith(expected + ".") ||
            card.get_accDefaultAction(0) != "Seleccionar ficha")
            throw new InvalidOperationException("La ficha seleccionada no se expone correctamente mediante MSAA.");
        var root = AutomationElement.FromHandle(handles[0]);
        var items = new List<string>();
        ReadUia(root, 0, items);
        results.AddRange(items);
        var library = FindNamed(root, ControlType.List, "Biblioteca de juegos");
        var exposedCard = library == null ? null : FindNamed(library, ControlType.Button, card.get_accName(0));
        object invoke;
        if (exposedCard == null || !exposedCard.TryGetCurrentPattern(InvokePattern.Pattern, out invoke) ||
            FindNamed(root, ControlType.Edit, "Buscar juego") == null ||
            FindNamed(root, ControlType.Text, expected) == null)
            throw new InvalidOperationException("Falta en el árbol UIA la ficha invocable, el buscador o su panel de detalles.");
        results.Add("UIA HWND: " + DescribeUia(AutomationElement.FromHandle(handles[1])));
    }

    private static AutomationElement FindNamed(AutomationElement parent, ControlType type, string name)
    {
        return parent.FindFirst(TreeScope.Descendants, new AndCondition(
            new PropertyCondition(AutomationElement.ControlTypeProperty, type),
            new PropertyCondition(AutomationElement.NameProperty, name)));
    }

    private static string DescribeUia(AutomationElement element)
    {
        return element.Current.ControlType.ProgrammaticName + " " + element.Current.Name +
            " (" + String.Join(", ", element.GetSupportedPatterns().Select(p => p.ProgrammaticName)) + ")";
    }

    private static void ReadUia(AutomationElement node, int depth, List<string> rows)
    {
        if (node == null || depth > 13 || rows.Count >= 320) return;
        rows.Add("UIA " + new string(' ', depth) + DescribeUia(node));
        var walker = TreeWalker.RawViewWalker;
        for (var child = walker.GetFirstChild(node); child != null && rows.Count < 320; child = walker.GetNextSibling(child))
            ReadUia(child, depth + 1, rows);
    }
}
"@
try {
    [ArcadeAccessibleTreeProbe]::Run($binary, $fixture)
} catch {
    throw "$($_.Exception.ToString()) Evidencia: $fixture"
}
Get-Content -LiteralPath (Join-Path $fixture 'Arbol-accesible.txt') -Encoding UTF8 |
    Where-Object { $_ -match '^Selecci|^MSAA HWND|^UIA HWND|^La acción MSAA|^El árbol UIA|^Se escribi' }
"Evidencia: $fixture"
