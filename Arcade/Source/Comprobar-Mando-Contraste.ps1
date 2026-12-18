[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$root = Join-Path ([IO.Path]::GetTempPath()) ('RuFFy-Mando-Contraste-' + [Guid]::NewGuid().ToString('N'))
$source = Join-Path $root 'Source'
$fixture = Join-Path $root 'Biblioteca'
$null = New-Item -ItemType Directory -Path $source,$fixture
Get-ChildItem -LiteralPath $PSScriptRoot -File | Where-Object Extension -in '.cs','.csproj','.ico','.manifest','.resx' |
    ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination $source }

@"
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

internal static class GamepadContrastFixture
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateDesktop(string name, IntPtr device, IntPtr mode, uint flags, uint access, IntPtr security);
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetThreadDesktop(IntPtr desktop);
    [DllImport("user32.dll")]
    private static extern bool CloseDesktop(IntPtr desktop);

    internal static void RunOnHiddenDesktop(Action run)
    {
        const uint desktopAccess = 0x000F01FF; // DESKTOP_ALL_ACCESS
        IntPtr desktop = CreateDesktop("RuFFy-Mando-" + Guid.NewGuid().ToString("N"), IntPtr.Zero,
            IntPtr.Zero, 0, desktopAccess, IntPtr.Zero);
        if (desktop == IntPtr.Zero)
            throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        try
        {
            Exception failure = null;
            var isolatedUi = new Thread(() =>
            {
                try
                {
                    if (!SetThreadDesktop(desktop))
                        throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
                    run();
                }
                catch (Exception error) { failure = error; }
            });
            isolatedUi.SetApartmentState(ApartmentState.STA);
            isolatedUi.Start();
            isolatedUi.Join();
            if (failure != null) throw new InvalidOperationException("Prueba en escritorio aislado.", failure);
        }
        finally { CloseDesktop(desktop); }
    }

    [STAThread]
    public static int Main(string[] args)
    {
        try
        {
            if (args.Length == 1)
                Program.VerifyGamepadContrastFlow(args[0]);
            else
                Program.VerifyPersistedGamepadSettings(args[0], args[1]);
            return 0;
        }
        catch (Exception error)
        {
            File.WriteAllText(Path.Combine(args[0], "Error-mando-contraste.txt"), error.ToString());
            return 1;
        }
    }
}

internal partial class Program
{
    internal static void VerifyPersistedGamepadSettings(string fixture, string step)
    {
        Home = fixture;
        switch (step)
        {
            case "guardar":
                SaveGamepadSettings(new GamepadSettings
                {
                    PreferredDevice = "xinput:1",
                    Play = GamepadButton.B,
                    Favorite = GamepadButton.Y,
                    Previous = GamepadButton.LT,
                    Next = GamepadButton.RT
                });
                break;
            case "leer":
                var saved = ReadGamepadSettings();
                if (saved.PreferredDevice != "xinput:1" || saved.Play != GamepadButton.B ||
                    saved.Favorite != GamepadButton.Y || saved.Previous != GamepadButton.LT || saved.Next != GamepadButton.RT)
                    throw new InvalidOperationException("Las asignaciones cambiaron al reiniciar Arcade.");
                SaveGamepadSettings(new GamepadSettings());
                break;
            case "restaurado":
                var defaults = ReadGamepadSettings();
                if (defaults.PreferredDevice != null || defaults.Play != GamepadButton.A ||
                    defaults.Favorite != GamepadButton.X || defaults.Previous != GamepadButton.LB ||
                    defaults.Next != GamepadButton.RB)
                    throw new InvalidOperationException("La restauración no persistió al reiniciar Arcade.");
                break;
            default:
                throw new ArgumentException("Fase de la prueba de persistencia desconocida.", nameof(step));
        }
    }

    internal static void VerifyGamepadContrastFlow(string fixture)
    {
        Home = fixture;
        File.WriteAllText(Path.Combine(Home, "Demo-Arcade.json"), "{}");
        Application.EnableVisualStyles();
        var rows = new List<string>();
        void Require(bool expected, string caseName)
        {
            if (!expected) throw new InvalidOperationException(caseName);
            rows.Add(caseName);
        }

        GamepadSample X(ushort buttons = 0, byte trigger = 0, short x = 0) =>
            GamepadMapper.XInput(0, buttons, trigger, 0, x, 0);
        GamepadSample WindowsPad(uint buttons = 0, uint pov = 65535) =>
            GamepadMapper.WinMm(1, buttons, pov, 500, 500, 0, 1000, 0, 1000, "Prueba sintética");
        var router = new GamepadInputRouter(new GamepadSettings
        {
            PreferredDevice = "xinput:0", Play = GamepadButton.B, Favorite = GamepadButton.LT
        });
        router.Accept(new[] { X(), WindowsPad() }, 0);
        var play = router.Accept(new[] { X(0x2000), WindowsPad(1) }, 100);
        Require(play.commands == GamepadCommand.Play && play.pressed == GamepadButton.B &&
            router.DialogBackButton == GamepadButton.Back,
            "B reasignado confirma y el botón Atrás queda disponible para cancelar.");
        Require(router.Accept(new[] { X(0x2000), WindowsPad(1) }, 110).commands == GamepadCommand.None,
            "Mantener el botón no repite el arranque.");
        router.Accept(new[] { X(), WindowsPad() }, 120);
        Require(router.Accept(new[] { X(trigger: 160), WindowsPad() }, 130).commands == GamepadCommand.Favorite,
            "Un gatillo reasignado activa el favorito.");
        var movedImmediately = router.Accept(new[] { X(x: 20000), WindowsPad() }, 140);
        var movedTooSoon = router.Accept(new[] { X(x: 20000), WindowsPad() }, 200);
        var movedAfterDelay = router.Accept(new[] { X(x: 20000), WindowsPad() }, 480);
        Require(movedImmediately.move == GamepadDirection.Right && movedTooSoon.move == GamepadDirection.None &&
            movedAfterDelay.move == GamepadDirection.Right, "La dirección tiene repetición controlada.");
        Require(router.Accept(new[] { WindowsPad(2, 9000) }, 500).commands == GamepadCommand.None &&
            router.Active.Id == "winmm:1", "El cambio de XInput a WinMM no hereda un botón mantenido.");
        router.Accept(new[] { WindowsPad() }, 530);
        var recovered = router.Accept(new[] { WindowsPad(2, 18000) }, 560);
        Require(recovered.commands == GamepadCommand.Play && recovered.move == GamepadDirection.Down,
            "El mando alternativo se activa desde posición neutra y reconoce su cruceta.");
        Require(router.Accept(new[] { X(0x2000), WindowsPad() }, 600).commands == GamepadCommand.None &&
            router.Active.Id == "xinput:0", "La reconexión del mando preferido también exige neutralidad.");

        using (var window = new Form())
        {
            int moves = 0;
            int confirmations = 0;
            using var navigation = new GamepadNavigation(window, (_, __) => moves++, () => confirmations++,
                () => { }, () => { }, () => { }, new GamepadSettings { PreferredDevice = "xinput:0" });
            navigation.Route(window, false, new[] { X(), WindowsPad() }, 0);
            navigation.Route(window, false, new[] { X(0x1002), WindowsPad(1, 18000) }, 100);
            navigation.Route(window, false, new[] { WindowsPad(1, 18000) }, 200);
            navigation.Route(window, false, new[] { WindowsPad(1) }, 300);
            navigation.Route(window, false, new[] { WindowsPad(pov: 18000) }, 500);
            Require(navigation.ActiveDevice.Id == "winmm:1" && moves == 1 && confirmations == 1,
                "Al desaparecer el mando preferido, el alternativo queda activo sin repetir pulsaciones parciales ni movimientos.");
            navigation.Route(window, false, new[] { WindowsPad() }, 600);
            navigation.Route(window, false, new[] { WindowsPad(1, 18000) }, 700);
            navigation.Route(window, false, new[] { WindowsPad(1, 18000) }, 765);
            Require(moves == 2 && confirmations == 2,
                "El alternativo mueve y confirma una sola vez tras soltar todos sus controles.");
        }

        using (var window = new Form())
        {
            int confirmations = 0;
            int favorites = 0;
            int sections = 0;
            using var navigation = new GamepadNavigation(window, (_, __) => { }, () => confirmations++,
                () => favorites++, () => sections++, () => sections++);
            navigation.Route(window, false, new[] { X(), WindowsPad() }, 0);
            navigation.Route(window, false, new[] { X(0x5300), WindowsPad(1) }, 100);
            navigation.Route(window, false, new[] { X(0x5300), WindowsPad(1) }, 165);
            Require(confirmations == 1 && favorites == 0 && sections == 0,
                "Confirmar descarta las demás acciones de la misma muestra al volver del selector.");
            navigation.Route(window, false, new[] { X(), WindowsPad() }, 230);
            navigation.Route(window, false, new[] { X(0x4000), WindowsPad() }, 295);
            Require(favorites == 1, "Un favorito posterior a la confirmación sigue disponible.");
        }

        using (var dialog = new Form())
        {
            var editions = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
            var enabled = new CheckBox();
            editions.Items.AddRange(new[] { "Edición A", "Edición B" });
            editions.SelectedIndex = 0;
            dialog.Controls.Add(editions);
            dialog.Controls.Add(enabled);
            dialog.ActiveControl = editions;
            GamepadDialogNavigation.Apply(dialog, GamepadDirection.Down, false, false);
            dialog.ActiveControl = enabled;
            GamepadDialogNavigation.Apply(dialog, GamepadDirection.None, true, false);
            Require(editions.SelectedIndex == 1 && enabled.Checked && !dialog.Visible,
                "La navegación modal selecciona otra edición y confirma una casilla sin escritorio visible.");
        }

        Entry first = new Entry { id = "prueba-zeta", title = "Órbita Zeta", system = "PC", series = "Órbita", engine = "", exe = "" };
        Entry second = new Entry { id = "prueba-alfa", title = "Órbita Alfa", system = "PC", series = "Órbita", engine = "", exe = "" };
        GamepadContrastFixture.RunOnHiddenDesktop(() =>
        {
            using var owner = new Form();
            int selected = 0;
            int mainConfirmations = 0;
            using var navigation = new GamepadNavigation(owner, (_, __) => { }, () => mainConfirmations++,
                () => { }, () => { }, () => { });
            navigation.Route(owner, false, new[] { X() }, 0);
            navigation.Route(owner, false, new[] { X(0x1000) }, 100);
            DialogResult Choose(bool cancel)
            {
                using Form dialog = BuildGamepadEditionPicker(new[] { first, second }, selected, index => selected = index);
                dialog.Shown += (_, __) =>
                {
                    try
                    {
                        if (!GamepadDialogNavigation.IsOwnedModal(dialog, owner))
                            throw new InvalidOperationException("Arcade no reconoce el selector como diálogo modal propio.");
                        navigation.Route(dialog, true, new[] { X(0x1000) }, 150);
                        navigation.Route(dialog, true, new[] { X() }, 215);
                        navigation.Route(dialog, true, new[] { X(cancel ? (ushort)1 : (ushort)2) }, 280);
                        navigation.Route(dialog, true, new[] { X() }, 345);
                        if (!cancel)
                        {
                            navigation.Route(dialog, true, new[] { X(8) }, 410);
                            navigation.Route(dialog, true, new[] { X() }, 475);
                        }
                        navigation.Route(dialog, true, new[] { X(cancel ? (ushort)0x2000 : (ushort)0x1000) }, 540);
                        if (dialog.DialogResult == DialogResult.None)
                            throw new InvalidOperationException("Confirmar o cancelar con el mando no cerró el selector.");
                    }
                    catch (Exception error)
                    {
                        dialog.DialogResult = DialogResult.Abort;
                        File.WriteAllText(Path.Combine(fixture, "Error-selector-mando.txt"), error.ToString());
                    }
                };
                return dialog.ShowDialog(owner);
            }
            Require(Choose(false) == DialogResult.OK && selected == 1 && mainConfirmations == 1,
                "Una pulsación nueva selecciona y confirma otra edición en el selector real, sin reutilizar la pulsación que lo abrió.");
            navigation.Route(owner, false, new[] { X(0x1000) }, 600);
            Require(mainConfirmations == 1 && Choose(true) == DialogResult.Cancel && selected == 1,
                "Volver al juego con Confirmar mantenido no ejecuta la ficha y Atrás conserva la edición seleccionada.");
        });
        GamepadContrastFixture.RunOnHiddenDesktop(() =>
        {
            using var owner = new Form();
            using var navigation = new GamepadNavigation(owner, (_, __) => { }, () => { },
                () => { }, () => { }, () => { });
            GamepadSettings saved = null;
            var devices = new[] { X(), WindowsPad() };
            using Form settings = BuildGamepadSettings(navigation, new GamepadSettings(),
                value => saved = value, () => devices);
            Exception failure = null;
            settings.Shown += (_, __) =>
            {
                try
                {
                    Require(GamepadDialogNavigation.IsOwnedModal(settings, owner),
                        "Arcade reconoce los ajustes reales como diálogo propio.");
                    int now = 0;
                    void Pulse(ushort button)
                    {
                        navigation.Route(settings, true, devices, now += 80);
                        navigation.Route(settings, true, new[] { X(button), WindowsPad() }, now += 80);
                    }

                    Pulse(2);
                    Pulse(2);
                    for (int step = 0; step < 7; step++) Pulse(8);
                    Pulse(0x1000);
                    if (settings.DialogResult != DialogResult.OK)
                        throw new InvalidOperationException("La cruceta y Confirmar no alcanzaron Guardar en los ajustes.");
                }
                catch (Exception error)
                {
                    failure = error;
                    settings.DialogResult = DialogResult.Abort;
                }
            };
            DialogResult result = settings.ShowDialog(owner);
            if (failure != null) throw failure;
            Require(result == DialogResult.OK && saved?.PreferredDevice == "winmm:1",
                "La cruceta cambia el mando preferido en el diálogo real y Confirmar guarda la elección.");
        });

        GamepadContrastFixture.RunOnHiddenDesktop(() =>
        {
            using var owner = new Form();
            using var navigation = new GamepadNavigation(owner, (_, __) => { }, () => { },
                () => { }, () => { }, () => { });
            using var timer = new System.Windows.Forms.Timer { Interval = 30 };
            Exception failure = null;
            bool cancelled = false;
            timer.Tick += (_, __) =>
            {
                Form history = Application.OpenForms.OfType<Form>().SingleOrDefault(form => form.Modal);
                if (history == null) return;
                timer.Stop();
                try
                {
                    Require(GamepadDialogNavigation.IsOwnedModal(history, owner),
                        "Arcade reconoce el historial real como diálogo propio.");
                    DateTimePicker from = history.Controls.OfType<FlowLayoutPanel>().SelectMany(panel => panel.Controls.OfType<DateTimePicker>())
                        .Single(picker => picker.AccessibleName == "Fecha inicial");
                    Require(from.Focus() && !from.Checked, "El filtro de fecha inicial recibe el foco y comienza desactivado.");
                    DateTime initial = from.Value;
                    int now = 0;
                    void Pulse(ushort button)
                    {
                        navigation.Route(history, true, new[] { X() }, now += 80);
                        navigation.Route(history, true, new[] { X(button) }, now += 80);
                    }

                    Pulse(0x1000);
                    Pulse(2);
                    Require(from.Checked && from.Value.Date == initial.Date.AddDays(1),
                        "Confirmar activa la fecha y la cruceta avanza un día en el historial real.");
                    Pulse(1);
                    Pulse(0x1000);
                    Require(!from.Checked && from.Value.Date == initial.Date,
                        "La cruceta retrocede un día y Confirmar desactiva el filtro.");
                    Pulse(0x2000);
                    cancelled = history.DialogResult != DialogResult.None;
                    if (!cancelled) history.Close();
                }
                catch (Exception error)
                {
                    failure = error;
                    history.Close();
                }
            };
            timer.Start();
            ShowSessionHistory(owner, new[] { first, second });
            if (failure != null) throw failure;
            Require(cancelled, "Atrás cierra el historial desde el filtro de fecha.");
        });

        GamepadContrastFixture.RunOnHiddenDesktop(() =>
        {
            using var shell = Galaxy(new List<Entry> { first, second });
            _ = shell.Handle;
            shell.ClientSize = new Size(Px(750, Dpi(shell)), Px(540, Dpi(shell)));
            shell.Show();
            IEnumerable<Control> Descendants(Control host)
            {
                foreach (Control child in host.Controls)
                {
                    yield return child;
                    foreach (var item in Descendants(child)) yield return item;
                }
            }
            Button Find(string name) => Descendants(shell).OfType<Button>().Single(x => x.Name == name);
            void Click(Button b) => typeof(Button).GetMethod("OnClick",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .Invoke(b, new object[] { EventArgs.Empty });
            var settings = Descendants(shell).OfType<Button>().Single(x => x.AccessibleName == "Configuraci\u00f3n");
            var toolbarMenu = Descendants(shell).OfType<Button>().Single(x => x.AccessibleName == "Herramientas").ContextMenuStrip;
            toolbarMenu.Show(shell, new Point(20, 20));
            Require(toolbarMenu.Visible && toolbarMenu.Items.Count == 5 && !toolbarMenu.ShowImageMargin &&
                (SystemInformation.HighContrast || (toolbarMenu.Renderer is ArcadeMenuRenderer && toolbarMenu.BackColor == GPanel)),
                "Herramientas abre cinco opciones con la paleta de Arcade o el alto contraste nativo.");
            toolbarMenu.Items[0].Select();
            using (var picture = RenderHiddenControl(toolbarMenu))
            {
                if (!SystemInformation.HighContrast)
                    Require(picture.GetPixel(picture.Width - 7, picture.Height - 7).GetBrightness() < 0.45f,
                        "La captura del desplegable no vuelve al fondo blanco del sistema.");
                picture.Save(Path.Combine(fixture, "Menu-herramientas.png"));
            }
            toolbarMenu.Close();
            var query = Descendants(shell).OfType<TextBox>().Single(x => x.AccessibleName == "Buscar juego");
            query.Text = "niebla";
            Click(settings);
            shell.PerformLayout();
            var page = Descendants(shell).OfType<Panel>().Single(x => x.Name == "ArcadeSettingsWorkspace");
            var content = Descendants(page).OfType<Panel>().Single(x => x.Name == "ArcadeSettingsContent");
            var cards = content.Controls.OfType<Panel>().ToArray();
            using (var picture = RenderHiddenControl(page)) picture.Save(Path.Combine(fixture, "Configuracion-integrada.png"));
            Require(cards.Length == 3 && !Find("SaveArcadeSettings").Enabled &&
                cards.All(card => card.Controls.Cast<Control>().All(x => card.ClientRectangle.Contains(x.Bounds))),
                "Configuraci\u00f3n integrada con tres tarjetas completas y sin cambios pendientes. DPI=" + Dpi(shell) + ".");
            var aspect = Descendants(page).OfType<ComboBox>().Single(x => x.AccessibleName == "Aspecto de la biblioteca");
            aspect.SelectedIndex = 1 - aspect.SelectedIndex;
            Require(Find("SaveArcadeSettings").Enabled, "Cambiar la vista solicita guardar sin escribir autom\u00e1ticamente.");
            Click(Find("SwitchSettingsLevel"));
            page = Descendants(shell).OfType<Panel>().Single(x => x.Name == "ArcadeSettingsWorkspace");
            content = Descendants(page).OfType<Panel>().Single(x => x.Name == "ArcadeSettingsContent");
            using (var picture = RenderHiddenControl(page)) picture.Save(Path.Combine(fixture, "Configuracion-avanzada-integrada.png"));
            Require(content.Controls.OfType<Panel>().Count() == 5,
                "Los ajustes avanzados muestran las cinco familias dentro de Arcade.");
            Click(Find("BackToLibrary"));
            Require(!Descendants(shell).Any(x => x.Name == "ArcadeSettingsWorkspace") && query.Text == "niebla",
                "Volver recupera la biblioteca y conserva su b\u00fasqueda.");
            Click(settings);
            Require(!Find("SaveArcadeSettings").Enabled, "Volver a abrir no arrastra el cambio sin guardar.");
        });
        GamepadContrastFixture.RunOnHiddenDesktop(() =>
        {
            using var owner = new Form();
            using var navigation = new GamepadNavigation(owner, (_, __) => { }, () => { },
                () => { }, () => { }, () => { });
            using Form management = CreateLibraryMaintenance(owner, new[] { first, second }, null);
            IEnumerable<Control> ControlsInside(Control parent)
            {
                foreach (Control child in parent.Controls)
                {
                    yield return child;
                    foreach (Control descendant in ControlsInside(child)) yield return descendant;
                }
            }

            Exception failure = null;
            management.Shown += (_, __) =>
            {
                try
                {
                    int dpi = Dpi(management);
                    management.ClientSize = new Size(Px(440, dpi), Px(365, dpi));
                    management.PerformLayout();
                    var buttons = ControlsInside(management).OfType<InterfaceButton>().ToArray();
                    InterfaceButton Button(string label) => buttons.Single(button => button.Text == label);
                    void CheckPage(string section, string action, string image)
                    {
                        Button(section).PerformClick();
                        var visible = buttons.Where(button => button.Visible).ToArray();
                        Rectangle client = management.RectangleToScreen(management.ClientRectangle);
                        Require(visible.All(button =>
                        {
                            Rectangle area = button.RectangleToScreen(button.ClientRectangle);
                            return area.Left >= client.Left && area.Right <= client.Right;
                        }), "Los controles de " + section + " permanecen dentro del ancho de la ventana.");
                        Require(Button(action).Visible && Button(section).AccessibleDescription == "Sección actual",
                            "La sección " + section + " muestra sus acciones en una ventana estrecha.");
                        Require(visible.All(button =>
                            TextRenderer.MeasureText(button.Text, button.Font).Width + Px(button.IconKey == null ? 22 : 46, dpi) <= button.Width),
                            "Los rótulos de " + section + " caben completos en sus botones. DPI=" + dpi + ". " + String.Join(", ", visible.Select(b => b.Text + "=" + b.Width + "/" + TextRenderer.MeasureText(b.Text, b.Font).Width)));
                        if (image != null)
                        {
                            Size narrow = management.ClientSize;
                            management.ClientSize = new Size(Px(535, dpi), Px(465, dpi));
                            Button(section).Focus();
                            using var screenshot = RenderHiddenControl(management.Controls[0]);
                            screenshot.Save(Path.Combine(fixture, image));
                            management.ClientSize = narrow;
                        }
                    }
                    CheckPage("Detección", "Buscar instalaciones", "Gestion-deteccion.png");
                    CheckPage("Bibliotecas", "Bibliotecas locales", null);
                    CheckPage("Catálogo", "Relaciones y duplicados", "Gestion-catalogo.png");
                    CheckPage("Arcade", "Instalar actualización", null);
                    CheckPage("Controles", "Configurar mando", null);
                    Require(GamepadDialogNavigation.IsOwnedModal(management, owner) &&
                        Button("Detección").Focus(), "Gestión es un diálogo propio y su primera sección recibe el foco.");
                    int now = 0;
                    void Pulse(ushort button)
                    {
                        navigation.Route(management, true, new[] { X() }, now += 80);
                        navigation.Route(management, true, new[] { X(button) }, now += 80);
                    }
                    Pulse(8);
                    Pulse(8);
                    Require(Button("Catálogo").Focused, "Dos pulsaciones hacia la derecha enfocan Catálogo.");
                    Pulse(0x1000);
                    Require(Button("Añadir o editar juego").Visible && !Button("Instalar actualización").Visible,
                        "Confirmar abre la sección Catálogo con el mando simulado.");
                    Pulse(0x2000);
                    if (management.DialogResult == DialogResult.None && management.Visible)
                        throw new InvalidOperationException("Atrás no cerró Gestión.");

                }
                catch (Exception error)
                {
                    failure = error;
                    management.Close();
                }
            };
            management.ShowDialog(owner);
            if (failure != null) throw failure;
        });

        using (var grouped = new GroupedLibraryView())
        {
            _ = grouped.Handle;
            grouped.ShowGroups(new[] { first, second }, game => game.series, null);
            int launches = 0;
            grouped.ActivateSelection += () => launches++;
            grouped.MoveSelection(0, 1);
            Require(!grouped.HasSelectedGame && grouped.SelectedNode.Tag is Entry[],
                "La cruceta enfoca primero el encabezado del grupo visible.");
            grouped.ActivateGamepadSelection();
            Require(grouped.SelectedNode.Tag == first && launches == 0,
                "Confirmar el encabezado abre el grupo en vez de iniciar una ficha anterior.");
            grouped.MoveSelection(0, 1);
            grouped.ActivateGamepadSelection();
            Require(grouped.SelectedNode.Tag == second && launches == 1,
                "La cruceta selecciona y confirma la ficha del grupo visible.");
            grouped.MoveSelection(-1, 0);
            grouped.MoveSelection(-1, 0);
            Require(!grouped.HasSelectedGame && !grouped.SelectedNode.IsExpanded, "La cruceta vuelve al encabezado y pliega el grupo.");
        }

        Color regularBackground = GBack;
        File.WriteAllText(ArcadeAccessibilityPath, SteamJson().Serialize(new ArcadeAccessibilityPreferences
        {
            ForceHighContrast = true, ReduceMotion = true
        }));
        ApplyArcadeAccessibilityPreferences();
        using (var selected = new RailItem("Instalados", "↓", -1, GAccent))
        using (var unselected = new RailItem("Favoritos", "☆", -1, GAccent))
        using (var mainAction = GButton("Jugar", primary: true))
        {
            Require(ArcadeHighContrast && ReduceArcadeMotion && selected.BackColor == unselected.BackColor,
                "El alto contraste y el movimiento reducido están activos en la configuración de prueba.");
            selected.Chosen = true;
            Require((selected.AccessibilityObject.State & AccessibleStates.Selected) != 0 &&
                (unselected.AccessibilityObject.State & AccessibleStates.Selected) == 0,
                "La sección seleccionada se distingue con el mismo color de fondo.");
            if (!SystemInformation.HighContrast)
                Require(Contrast(mainAction.ForeColor, mainAction.BackColor) >= 4.5,
                    "La acción principal supera 4,5:1 en el contraste forzado por Arcade.");
        }
        using (var card = new Poster(new Entry { id = "prueba", title = "Juego de prueba", system = "PC" }))
        {
            card.Visible = false;
            _ = card.Handle;
            int dpiPoster = Dpi(card);
            card.Size = new Size(Px(150, dpiPoster), Px(220, dpiPoster));
            card.Bind(card.Game, "Instalado", false);
            using var emptyCover = RenderHiddenControl(card);
            Require(emptyCover.GetPixel(Px(75, dpiPoster), Px(15, dpiPoster)).ToArgb() == GPanel.ToArgb(),
                "La portada ausente usa el fondo uniforme de alto contraste al renderizar.");
            card.Art = new Bitmap(1, 1);
            ((Bitmap)card.Art).SetPixel(0, 0, Color.Magenta);
            card.Game.system = "";
            using var plainCover = RenderHiddenControl(card);
            card.Game.system = "Switch: adaptación";
            using var platformCover = RenderHiddenControl(card);
            card.SetPresentation(false, true);
            using var favoriteCover = RenderHiddenControl(card);
            int artworkBottom = card.Height - Px(3, dpiPoster) - Px(Poster.ArtworkFooterHeight, dpiPoster);
            int artworkChanges = 0;
            int platformPixels = 0;
            int favoritePixels = 0;
            for (int y = 0; y < card.Height; y++)
                for (int x = 0; x < card.Width; x++)
                {
                    bool platformChanged = platformCover.GetPixel(x, y).ToArgb() != plainCover.GetPixel(x, y).ToArgb();
                    bool favoriteChanged = favoriteCover.GetPixel(x, y).ToArgb() != platformCover.GetPixel(x, y).ToArgb();
                    if (y < artworkBottom && (platformChanged || favoriteChanged)) artworkChanges++;
                    if (y >= artworkBottom && platformChanged) platformPixels++;
                    if (y >= artworkBottom && x >= card.Width - Px(29, dpiPoster) && favoriteChanged) favoritePixels++;
                }
            Require(artworkChanges == 0 && platformPixels > 20 && favoritePixels > 20,
                "La plataforma y el favorito aparecen en el pie sin modificar los píxeles de la portada.");
            card.Bind(card.Game, "Instalado", true);
            card.Height = Px(51, dpiPoster);
            using var unselectedCard = RenderHiddenControl(card);
            card.SetPresentation(true, false);
            using var selectedCard = RenderHiddenControl(card);
            int changedPixels = 0;
            for (int y = Px(26, dpiPoster); y < Px(43, dpiPoster); y++)
                for (int x = Px(12, dpiPoster); x < card.Width - Px(12, dpiPoster); x++)
                    if (Math.Abs(unselectedCard.GetPixel(x, y).GetBrightness() -
                        selectedCard.GetPixel(x, y).GetBrightness()) > 0.1)
                        changedPixels++;
            Require(changedPixels > 20, "El texto de estado de la ficha seleccionada cambia en escala de grises.");
        }

        using (var card = new FocusRenderPoster(new Entry { id = "prueba-foco", title = "Juego de prueba", system = "PC" }))
        {
            card.Visible = false;
            _ = card.Handle;
            int dpiCard = Dpi(card);
            card.Size = new Size(Px(150, dpiCard), Px(220, dpiCard));
            card.Bind(card.Game, "Instalado", false);
            card.SetPresentation(true, false);
            card.Art = new Bitmap(card.Width, card.Height);
            using (Graphics art = Graphics.FromImage(card.Art)) art.Clear(GInk);
            using var withoutFocus = RenderHiddenControl(card);
            card.RenderFocused = true;
            using var withFocus = RenderHiddenControl(card);
            int focusEdge = 0;
            int highContrastBacking = 0;
            for (int x = Px(16, dpiCard); x < card.Width - Px(16, dpiCard); x++)
            {
                for (int y = Px(3, dpiCard); y <= Px(7, dpiCard); y++)
                {
                    Color before = withoutFocus.GetPixel(x, y);
                    Color after = withFocus.GetPixel(x, y);
                    if (Math.Abs(before.GetBrightness() - after.GetBrightness()) > 0.1) focusEdge++;
                    if (before.ToArgb() == GInk.ToArgb() && after.ToArgb() == GBack.ToArgb()) highContrastBacking++;
                }
            }
            Require(focusEdge > card.Width / 4 && highContrastBacking > card.Width,
                "El foco se distingue en gris y conserva un fondo opaco sobre portada del color del texto. " + focusEdge + "/" + highContrastBacking);
        }

        Require(RailFocusVisible(), "La sección seleccionada tiene una marca de foco interior en alto contraste.");

        const int dpi = 288;
        var viewport = new Size(1920, 1080);
        bool narrow = viewport.Width < Px(760, dpi);
        using (var exit = GButton("↩"))
        {
            ConfigureNarrowSofaExit(exit, narrow, true, dpi);
            Require(narrow && exit.Visible && exit.Right <= Px(47, dpi) && exit.Bottom <= viewport.Height,
                "La salida del modo sofá cabe en el menú estrecho de una superficie de 1920 × 1080 al 300 %.");
            ConfigureNarrowSofaExit(exit, narrow, false, dpi);
            Require(!exit.Visible, "Volver al modo normal retira la salida adicional del menú estrecho.");
        }
        File.WriteAllText(ArcadeAccessibilityPath, "{}");
        ApplyArcadeAccessibilityPreferences();
        if (!SystemInformation.HighContrast)
            Require(!ArcadeHighContrast && GBack == regularBackground, "Volver al tema normal restaura la paleta en la misma instancia.");
        Require(RailFocusVisible(), "La sección seleccionada tiene una marca de foco interior con la paleta normal.");
        rows.Add("Dispositivos detectados por sondeo real, sin uso interactivo: XInput=" +
            new XInputGamepads().Read().Count + ", WinMM=" + new WinMmGamepads().Read().Count + ".");
        File.WriteAllLines(Path.Combine(Home, "Mando-y-contraste.txt"), rows);
    }

    private static bool RailFocusVisible()
    {
        using var rail = new FocusRenderRail { Visible = false, Chosen = true };
        _ = rail.Handle;
        int dpi = Dpi(rail);
        rail.Size = new Size(Px(185, dpi), Px(36, dpi));
        using var before = RenderHiddenControl(rail);
        rail.RenderFocused = true;
        using var after = RenderHiddenControl(rail);
        int changes = 0;
        for (int x = Px(28, dpi); x < rail.Width - Px(10, dpi); x++)
            for (int y = Px(3, dpi); y <= Px(7, dpi); y++)
                if (Math.Abs(before.GetPixel(x, y).GetBrightness() - after.GetPixel(x, y).GetBrightness()) > 0.1)
                    changes++;
        return changes > rail.Width / 4;
    }

    private sealed class FocusRenderRail : RailItem
    {
        internal FocusRenderRail() : base("Instalados", "↓", -1, GAccent) { }
        internal bool RenderFocused { get; set; }
        public override bool Focused => RenderFocused;
    }

    private sealed class FocusRenderPoster : Poster
    {
        internal FocusRenderPoster(Entry entry) : base(entry) { }
        internal bool RenderFocused { get; set; }
        public override bool Focused => RenderFocused;
    }

    private static Bitmap RenderHiddenControl(Control control)
    {
        var bitmap = new Bitmap(control.Width, control.Height);
        control.DrawToBitmap(bitmap, new Rectangle(Point.Empty, control.Size));
        return bitmap;
    }

    private static double Contrast(Color a, Color b)
    {
        static double Channel(byte value)
        {
            double channel = value / 255d;
            return channel <= 0.04045 ? channel / 12.92 : Math.Pow((channel + 0.055) / 1.055, 2.4);
        }
        static double Luminance(Color color) => 0.2126 * Channel(color.R) + 0.7152 * Channel(color.G) + 0.0722 * Channel(color.B);
        double first = Luminance(a);
        double second = Luminance(b);
        return (Math.Max(first, second) + 0.05) / (Math.Min(first, second) + 0.05);
    }
}
"@ | Set-Content -LiteralPath (Join-Path $source 'GamepadContrastFixture.cs') -Encoding UTF8

$project = Join-Path $source 'RuFFy Arcade.csproj'
dotnet build $project -c Release -v:q -p:StartupObject=GamepadContrastFixture
if ($LASTEXITCODE) { exit $LASTEXITCODE }
$executable = Join-Path $source 'bin\Release\net481\RuFFy Arcade.exe'
$p = Start-Process -FilePath $executable -ArgumentList ('"' + $fixture + '"') -WorkingDirectory $fixture -WindowStyle Hidden -Wait -PassThru
if ($p.ExitCode) {
    Get-Content -LiteralPath (Join-Path $fixture 'Error-mando-contraste.txt') -Encoding UTF8
    exit $p.ExitCode
}
Get-Content -LiteralPath (Join-Path $fixture 'Mando-y-contraste.txt') -Encoding UTF8
foreach ($step in 'guardar','leer','restaurado') {
    $p = Start-Process -FilePath $executable -ArgumentList ('"' + $fixture + '" ' + $step) -WorkingDirectory $fixture -WindowStyle Hidden -Wait -PassThru
    if ($p.ExitCode) {
        Get-Content -LiteralPath (Join-Path $fixture 'Error-mando-contraste.txt') -Encoding UTF8
        exit $p.ExitCode
    }
}
'Asignaciones y restauración verificadas en tres procesos independientes.'
"Prueba aislada: $root"
