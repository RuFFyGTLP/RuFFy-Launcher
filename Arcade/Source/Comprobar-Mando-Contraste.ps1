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
using System.Windows.Forms;

internal static class GamepadContrastFixture
{
    [STAThread]
    public static int Main(string[] args)
    {
        try
        {
            Program.VerifyGamepadContrastFlow(args[0]);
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
        rows.Add("Dispositivos detectados por sondeo real, sin uso interactivo: XInput=" +
            new XInputGamepads().Read().Count + ", WinMM=" + new WinMmGamepads().Read().Count + ".");
        File.WriteAllLines(Path.Combine(Home, "Mando-y-contraste.txt"), rows);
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
"Prueba aislada: $root"
