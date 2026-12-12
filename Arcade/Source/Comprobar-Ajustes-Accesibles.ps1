[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$root = Join-Path ([IO.Path]::GetTempPath()) ('RuFFy-Ajustes-Accesibles-' + [Guid]::NewGuid().ToString('N'))
$source = Join-Path $root 'Source'
$fixture = Join-Path $root 'Biblioteca'
$null = New-Item -ItemType Directory -Path $source,$fixture
Get-ChildItem -LiteralPath $PSScriptRoot -File | Where-Object Extension -in '.cs','.csproj','.ico','.manifest','.resx' |
    Copy-Item -Destination $source

@"
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

internal static class AccessibleSettingsFixture
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateDesktop(string name, IntPtr device, IntPtr mode, uint flags, uint access, IntPtr security);
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetThreadDesktop(IntPtr desktop);
    [DllImport("user32.dll")]
    private static extern bool CloseDesktop(IntPtr desktop);

    [STAThread]
    public static int Main(string[] args)
    {
        try
        {
            const uint desktopAccess = 0x000F01FF; // DESKTOP_ALL_ACCESS
            IntPtr desktop = CreateDesktop("RuFFy-Ajustes-" + Guid.NewGuid().ToString("N"), IntPtr.Zero,
                IntPtr.Zero, 0, desktopAccess, IntPtr.Zero);
            if (desktop == IntPtr.Zero) throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
            try
            {
                Exception failure = null;
                var testThread = new Thread(() =>
                {
                    try
                    {
                        if (!SetThreadDesktop(desktop))
                            throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
                        Program.VerifyAccessibleSettingsFlow(args[0]);
                    }
                    catch (Exception error) { failure = error; }
                }) { IsBackground = true };
                testThread.SetApartmentState(ApartmentState.STA);
                testThread.Start();
                if (!testThread.Join(15000)) throw new TimeoutException("La prueba de ajustes no terminó.");
                if (failure != null) throw failure;
            }
            finally { CloseDesktop(desktop); }
            return 0;
        }
        catch (Exception error)
        {
            File.WriteAllText(Path.Combine(args[0], "Error-ajustes.txt"), error.ToString());
            return 1;
        }
    }
}

internal partial class Program
{
    internal static void VerifyAccessibleSettingsFlow(string folder)
    {
        Home = folder;
        Application.EnableVisualStyles();
        ApplyArcadeAccessibilityPreferences();
        var rows = new List<string>();
        void Require(bool expected, string message)
        {
            if (!expected) throw new InvalidOperationException(message);
            rows.Add(message);
        }
        IEnumerable<Control> Descendants(Control root)
        {
            yield return root;
            foreach (Control child in root.Controls)
                foreach (Control node in Descendants(child))
                    yield return node;
        }
        const BindingFlags nonPublic = BindingFlags.Instance | BindingFlags.NonPublic;
        void Click(IButtonControl control) =>
            typeof(Button).GetMethod("OnClick", nonPublic).Invoke(control, new object[] { EventArgs.Empty });
        bool Key(ArcadeKeyCapture capture, Keys key) => (bool)typeof(ArcadeKeyCapture)
            .GetMethod("ProcessCmdKey", nonPublic).Invoke(capture, new object[] { new Message(), key });

        var keyboard = new ArcadeKeyboard();
        using (Form dialog = BuildArcadeAccessibilitySettings(keyboard))
        {
            _ = dialog.Handle;
            var fields = Descendants(dialog).OfType<ArcadeKeyCapture>().OrderBy(c => c.TabIndex).ToArray();
            var status = Descendants(dialog).OfType<ArcadeAccessibilityStatus>().Single();
            var search = fields[(int)ArcadeKeyAction.Search];
            var favorite = fields[(int)ArcadeKeyAction.Favorite];
            Require(!dialog.Visible && fields.Select(c => c.TabIndex).SequenceEqual(Enumerable.Range(0, fields.Length)) &&
                ReferenceEquals(dialog.ActiveControl, search), "Los atajos siguen un orden de Tab explícito y Buscar recibe el foco inicial.");
            Require(search.BackColor == GPanel && search.ForeColor == GInk && search.AccessibleDescription.Contains("Ctrl+F") &&
                status.AccessibleRole == AccessibleRole.StatusBar, "Los campos usan la paleta y exponen ayuda de edición y estado accesible.");
            Require(((Button)dialog.AcceptButton).Text == "Guardar" && ((Button)dialog.CancelButton).Text == "Cancelar" &&
                dialog.CancelButton.DialogResult == DialogResult.Cancel && !ReferenceEquals(search.Parent, ((Button)dialog.AcceptButton).Parent),
                "Guardar y Cancelar son acciones nativas en el pie independiente de los campos desplazables.");
            Require(Key(search, Keys.Control | Keys.D) && status.Text.Contains("comparte") &&
                search.AccessibleName.Contains("Conflicto") && favorite.AccessibleName.Contains("Conflicto"),
                "El conflicto se anuncia y vincula a los dos campos antes de guardar.");
            Click(dialog.AcceptButton);
            Require(!File.Exists(ArcadeAccessibilityPath) && keyboard.Describe(ArcadeKeyAction.Search) == "Ctrl+F" &&
                dialog.DialogResult == DialogResult.None, "Un conflicto impide guardar y conserva el perfil activo.");
            Key(search, Keys.Control | Keys.C);
            Require(status.Text.Contains("reservada") && search.Text == "Ctrl+D",
                "La captura explica una combinación reservada y conserva el valor anterior.");
            var restored = Descendants(dialog).OfType<Button>().Single(button => button.Text == "Restaurar atajos");
            Click(restored);
            Require(search.Text == "Ctrl+F" && status.Text.Contains("Pulsa Guardar") && !File.Exists(ArcadeAccessibilityPath),
                "Restaurar prepara los valores y anuncia que falta guardar.");
            Require(Key(search, Keys.Control | Keys.NumPad3) && search.Text == "Ctrl+Num 3",
                "Se puede asignar y leer una tecla del teclado numérico.");
            Require(Key(favorite, Keys.Delete) && favorite.Text == "Sin asignar",
                "Supr desasigna un campo sin introducir conflictos con otros vacíos.");
            Require(Key(fields[(int)ArcadeKeyAction.View], Keys.Delete), "Se permite más de una acción sin atajo.");
            foreach (var toggle in Descendants(dialog).OfType<CheckBox>()) toggle.Checked = true;
            Require(status.Text.Contains("contraste alto") && status.Text.Contains("Movimiento reducido"),
                "El estado distingue qué preferencias serán efectivas tras reabrir.");
            Click(dialog.AcceptButton);
            Require(dialog.DialogResult == DialogResult.OK && File.Exists(ArcadeAccessibilityPath) &&
                keyboard.Describe(ArcadeKeyAction.Search) == "Ctrl+Num 3" && ReadArcadeKeyboard().Describe(ArcadeKeyAction.View) == "Sin asignar",
                "Guardar aplica el teclado activo y vuelve a cargar atajos explícitamente vacíos.");
        }
        string saved = File.ReadAllText(ArcadeAccessibilityPath);
        using (Form changed = BuildArcadeAccessibilitySettings(keyboard))
        {
            var field = Descendants(changed).OfType<ArcadeKeyCapture>().OrderBy(c => c.TabIndex).First();
            Key(field, Keys.Control | Keys.Shift | Keys.K);
            Click(changed.CancelButton);
            Require(changed.DialogResult == DialogResult.Cancel && saved == File.ReadAllText(ArcadeAccessibilityPath) &&
                keyboard.Describe(ArcadeKeyAction.Search) == "Ctrl+Num 3", "Cancelar descarta cambios sin modificar el perfil en disco ni en memoria.");
        }
        int hits = 0;
        var handlers = new Dictionary<ArcadeKeyAction, Action> { [ArcadeKeyAction.Search] = () => hits++, [ArcadeKeyAction.Favorite] = () => hits++ };
        Require(!keyboard.TryDispatch(Keys.None, handlers) &&
            !keyboard.TryDispatch(unchecked((Keys)0x80000000u) | Keys.Control | Keys.NumPad3, handlers) &&
            keyboard.TryDispatch(Keys.Control | Keys.NumPad3, handlers) && hits == 1,
            "El despacho ignora campos vacíos y banderas desconocidas sin ejecutar un atajo distinto.");
        using (var form = new Form())
        {
            keyboard.Bind(form, handlers);
            var prior = new KeyEventArgs(Keys.Control | Keys.NumPad3) { Handled = true };
            typeof(Control).GetMethod("OnKeyDown", nonPublic).Invoke(form, new object[] { prior });
            Require(hits == 1, "Un evento ya consumido no vuelve a disparar el atajo global.");
        }
        using (Form focus = BuildArcadeAccessibilitySettings(keyboard))
        {
            Exception failure = null;
            focus.Shown += (_, _) =>
            {
                try
                {
                    var fields = Descendants(focus).OfType<ArcadeKeyCapture>().OrderBy(c => c.TabIndex).ToArray();
                    var search = fields[(int)ArcadeKeyAction.Search];
                    var favorite = fields[(int)ArcadeKeyAction.Favorite];
                    bool focusMoved = search.Focus() && focus.SelectNextControl(search, true, true, true, true);
                    Require(focusMoved && favorite.Focused && search.SelectionLength == 0 &&
                        favorite.SelectionLength == favorite.TextLength,
                        "El foco recorre los campos reales, muestra el atajo actual y limpia la selección al salir.");
                    Button save = (Button)focus.AcceptButton;
                    Button cancel = (Button)focus.CancelButton;
                    Rectangle saveBounds = focus.RectangleToClient(save.RectangleToScreen(save.ClientRectangle));
                    Rectangle cancelBounds = focus.RectangleToClient(cancel.RectangleToScreen(cancel.ClientRectangle));
                    Require(focus.ClientRectangle.Contains(saveBounds) && focus.ClientRectangle.Contains(cancelBounds)
                        && saveBounds.Width > 0 && cancelBounds.Width > 0,
                        "Guardar y Cancelar quedan dentro de la ventana aislada a " + Dpi(focus) +
                        " DPI. Área " + focus.ClientRectangle + ", Guardar " + saveBounds + ", Cancelar " + cancelBounds + ".");
                    using var bitmap = new Bitmap(focus.ClientSize.Width, focus.ClientSize.Height);
                    focus.DrawToBitmap(bitmap, focus.ClientRectangle);
                    bitmap.Save(Path.Combine(folder, "Ajustes-" + Dpi(focus) + "dpi.png"));
                }
                catch (Exception error) { failure = error; }
                finally { focus.DialogResult = DialogResult.Cancel; }
            };
            focus.ShowDialog();
            if (failure != null) throw failure;
        }
        File.WriteAllLines(Path.Combine(folder, "Ajustes-accesibles.txt"), rows);
    }
}
"@ | Set-Content -LiteralPath (Join-Path $source 'AccessibleSettingsFixture.cs') -Encoding UTF8

$project = Join-Path $source 'RuFFy Arcade.csproj'
dotnet build $project -c Release -v:q -p:StartupObject=AccessibleSettingsFixture
if ($LASTEXITCODE) { exit $LASTEXITCODE }
$executable = Join-Path $source 'bin\Release\net481\RuFFy Arcade.exe'
$child = Start-Process -FilePath $executable -ArgumentList ('"' + $fixture + '"') -WorkingDirectory $fixture -WindowStyle Hidden -Wait -PassThru
if ($child.ExitCode) {
    Get-Content -LiteralPath (Join-Path $fixture 'Error-ajustes.txt') -Encoding UTF8
    throw "La prueba de ajustes accesibles falló en $root."
}
Get-Content -LiteralPath (Join-Path $fixture 'Ajustes-accesibles.txt') -Encoding UTF8
"Evidencia: $root"
