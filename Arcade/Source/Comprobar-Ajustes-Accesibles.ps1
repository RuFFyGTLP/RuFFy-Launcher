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
        VerifyLibraryFocus(folder, rows);
        File.WriteAllLines(Path.Combine(folder, "Ajustes-accesibles.txt"), rows);
    }

    private static void VerifyLibraryFocus(string folder, List<string> rows)
    {
        var first = new Entry { id = "prueba-zeta", title = "Órbita Zeta", system = "PC", series = "Órbita", engine = "", exe = "" };
        var second = new Entry { id = "prueba-alfa", title = "Órbita Alfa", system = "PC", series = "Órbita", engine = "", exe = "" };
        File.WriteAllText(Path.Combine(folder, "Demo-Arcade.json"), "{}");
        using Form library = Galaxy(new List<Entry> { first, second }, openingEntry: first.id);
        Exception failure = null;
        library.Shown += (_, _) =>
        {
            try
            {
                var controls = Walk(library).ToArray();
                var search = controls.OfType<TextBox>().Single(x => x.AccessibleName == "Buscar juego");
                var rail = controls.OfType<RailItem>().Single(x => x.Chosen);
                var shelf = controls.OfType<LibraryShelf>().Single();
                var density = controls.OfType<Button>().Single(x => x.AccessibleName == "Cambiar entre vista de lista y portadas");
                Require(ArcadeHighContrast && ReduceArcadeMotion, "Galaxy aplica alto contraste y movimiento reducido en la biblioteca de prueba.");
                VerifyFocus(rail, search, "Menú lateral");
                if (shelf.Compact) density.PerformClick();
                Poster card = shelf.Cards.Single(x => x.Game == first);
                foreach (Color art in new[] { Color.White, Color.Black })
                {
                    card.ReleaseArtwork();
                    var image = new Bitmap(72, 108);
                    using (var graphics = Graphics.FromImage(image)) graphics.Clear(art);
                    card.Art = image;
                    VerifyFocus(card, search, art == Color.White ? "Portada clara" : "Portada oscura");
                }
                density.PerformClick();
                Require(shelf.Compact, "El control de densidad abre la lista real.");
                card = shelf.Cards.Single(x => x.Game == first);
                VerifyFocus(card, search, "Lista");
                search.Focus();
                using (Bitmap chosen = Capture(card))
                {
                    shelf.Reveal(second);
                    Require(card.Game == first && !card.Chosen && (card.AccessibilityObject.State & AccessibleStates.Selected) == 0,
                        "Seleccionar otra ficha retira de la anterior el estado accesible.");
                    using var unchosen = Capture(card);
                    Require(Difference(chosen, unchosen, card.ClientRectangle) > 32,
                        "La lista distingue la selección sin foco ni color.");
                }

                var grouping = controls.OfType<Button>().Single(x => x.Text == "Filtros").ContextMenuStrip;
                grouping.Items.Cast<ToolStripItem>().Single(x => x.Text == "Agrupar por saga").PerformClick();
                var tree = controls.OfType<GroupedLibraryView>().Single();
                tree.FocusGame(first);
                Require(tree.Visible && tree.Focused && tree.SelectedNode?.Tag == first,
                    "La biblioteca agrupada lleva el foco real a la ficha seleccionada.");
                TreeNode node = tree.SelectedNode;
                Rectangle row = new Rectangle(node.Bounds.Left, node.Bounds.Top,
                    Math.Max(1, tree.ClientSize.Width - node.Bounds.Left), node.Bounds.Height);
                using var focusedTree = Capture(tree);
                Require(search.Focus() && !tree.Focused && tree.SelectedNode == node,
                    "La biblioteca agrupada conserva la selección al trasladar el foco.");
                using var unfocusedTree = Capture(tree);
                Require(Difference(focusedTree, unfocusedTree, row) > 32, "El foco de la vista agrupada se distingue en grises.");
                int markerWidth = Math.Max(2, row.Height / 12);
                var stripe = Rectangle.Intersect(row, new Rectangle(row.Left + markerWidth, row.Top,
                    markerWidth, row.Height));
                tree.FocusGame(second);
                search.Focus();
                using var unselectedTree = Capture(tree);
                focusedTree.Save(Path.Combine(folder, "Grupo-foco.png"));
                unfocusedTree.Save(Path.Combine(folder, "Grupo-seleccionado.png"));
                unselectedTree.Save(Path.Combine(folder, "Grupo-sin-seleccion.png"));
                if (!SystemInformation.HighContrast)
                {
                    int rowBackground = tree.BackColor.ToArgb();
                    int surfaceX = row.Right - 24;
                    int surfaceY = row.Top + row.Height / 2;
                    Require(unfocusedTree.GetPixel(surfaceX, surfaceY).ToArgb() == rowBackground &&
                        unselectedTree.GetPixel(surfaceX, surfaceY).ToArgb() == rowBackground,
                        "La vista agrupada conserva el fondo de alto contraste con y sin selección.");
                    Require(Difference(unfocusedTree, unselectedTree, stripe) > 4,
                        "La vista agrupada conserva un indicador de selección sin foco ni color.");
                }
            }
            catch (Exception error) { failure = error; }
            finally { library.Close(); }
        };
        Application.Run(library);
        if (failure != null) throw new InvalidOperationException("Al recorrer la biblioteca en el escritorio aislado.", failure);

        void Require(bool expected, string message)
        {
            if (!expected) throw new InvalidOperationException(message);
            rows.Add(message);
        }

        void VerifyFocus(Button button, Control neutral, string name)
        {
            Require(neutral.Focus() && !button.Focused && (button.AccessibilityObject.State & AccessibleStates.Selected) != 0,
                name + " mantiene la selección sin foco.");
            using Bitmap resting = Capture(button);
            Require(button.Focus() && button.Focused && (button.AccessibilityObject.State & AccessibleStates.Selected) != 0,
                name + " conserva la selección con foco real.");
            using Bitmap focused = Capture(button);
            Rectangle interior = Rectangle.Inflate(button.ClientRectangle, -Px(3, Dpi(button)), -Px(3, Dpi(button)));
            Require(Difference(resting, focused, interior) > 32,
                name + " muestra una marca interior de foco distinguible en escala de grises.");
        }
    }

    private static IEnumerable<Control> Walk(Control root)
    {
        yield return root;
        foreach (Control child in root.Controls)
            foreach (Control node in Walk(child))
                yield return node;
    }

    private static Bitmap Capture(Control control)
    {
        var image = new Bitmap(control.ClientSize.Width, control.ClientSize.Height);
        control.DrawToBitmap(image, control.ClientRectangle);
        return image;
    }

    private static int Difference(Bitmap first, Bitmap second, Rectangle region)
    {
        region.Intersect(new Rectangle(Point.Empty, first.Size));
        int changed = 0;
        int Gray(Color color) => (2126 * color.R + 7152 * color.G + 722 * color.B) / 10000;
        for (int y = region.Top; y < region.Bottom; y++)
            for (int x = region.Left; x < region.Right; x++)
                if (Math.Abs(Gray(first.GetPixel(x, y)) - Gray(second.GetPixel(x, y))) >= 40)
                    changed++;
        return changed;
    }
}
"@ | Set-Content -LiteralPath (Join-Path $source 'AccessibleSettingsFixture.cs') -Encoding UTF8

$project = Join-Path $source 'RuFFy Arcade.csproj'
dotnet build $project -c Release -v:q -p:StartupObject=AccessibleSettingsFixture
if ($LASTEXITCODE) { exit $LASTEXITCODE }
$executable = Join-Path $source 'bin\Release\net481\RuFFy Arcade.exe'
$child = Start-Process -FilePath $executable -ArgumentList ('"' + $fixture + '"') -WorkingDirectory $fixture -Wait -PassThru # La ventana vive en un escritorio aislado; Hidden impediria comprobar el foco.
if ($child.ExitCode) {
    Get-Content -LiteralPath (Join-Path $fixture 'Error-ajustes.txt') -Encoding UTF8
    throw "La prueba de ajustes accesibles falló en $root."
}
Get-Content -LiteralPath (Join-Path $fixture 'Ajustes-accesibles.txt') -Encoding UTF8
"Evidencia: $root"
