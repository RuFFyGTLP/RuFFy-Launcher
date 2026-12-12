[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$root = Join-Path ([IO.Path]::GetTempPath()) ('RuFFy-Motores-Planes-' + [Guid]::NewGuid().ToString('N'))
$source = Join-Path $root 'Source'
$fixture = Join-Path $root 'Biblioteca'
$null = New-Item -ItemType Directory -Path $source,$fixture
Get-ChildItem -LiteralPath $PSScriptRoot -File | Where-Object Extension -in '.cs','.csproj','.ico','.manifest','.resx' |
 ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination $source }

@"
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;

internal static class ProfileFixture
{
    [STAThread]
    public static int Main(string[] args)
    {
        if (args.Length != 1)
            return RunSyntheticEngine(args);
        try
        {
            Program.VerifyIsolatedEngineProfiles(args[0]);
            return 0;
        }
        catch (Exception error)
        {
            File.WriteAllText(Path.Combine(args[0], "Error-motores.txt"), error.ToString());
            return 1;
        }
    }

    private static int RunSyntheticEngine(string[] args)
    {
        string engine = Path.GetFileName(Assembly.GetExecutingAssembly().Location);
        bool dolphin = engine == "Dolphin.exe";
        int scenarioIndex = dolphin ? 3 : 0;
        int optionIndex = dolphin ? 0 : 3;
        string option = dolphin ? "--user" : engine == "Cemu.exe" ? "-mlc" : "";
        if (option.Length == 0 || args.Length != (dolphin ? 6 : 5) || args[scenarioIndex] != "--escenario" ||
            (dolphin && args[2] != "--") || args[optionIndex] != option || !Directory.Exists(args[optionIndex + 1]))
            return 4;

        string folder = args[optionIndex + 1];
        string observed = dolphin
            ? File.ReadAllText(Path.Combine(folder, "Config", "GCPadNew.ini")) + "|" +
                File.ReadAllText(Path.Combine(folder, "Config", "GFX.ini"))
            : File.ReadAllText(Path.Combine(folder, "mlc-inicial.txt"));
        File.WriteAllText(Path.Combine(folder, "sesion.txt"), args[scenarioIndex + 1] + "|" + args[scenarioIndex + 2] + "|" + observed);
        return 0;
    }
}

internal partial class Program
{
    internal static void VerifyIsolatedEngineProfiles(string fixture)
    {
        Home = fixture;
        File.WriteAllText(Path.Combine(Home, "Arcade-portatil.json"),
            SteamJson().Serialize(new { Version = 1, PreviousRoot = Home }));
        string games = Path.Combine(Home, "Games");
        Directory.CreateDirectory(games);
        Directory.CreateDirectory(SaveProfilesRoot);
        var verified = new List<string>();
        string gamePath = Path.Combine(games, "Archivo de prueba.iso");
        File.WriteAllText(gamePath, "contenido sintético");
        foreach (string engine in new[] { "Dolphin", "Cemu" })
        {
            string executable = Path.Combine(games, engine + ".exe");
            File.Copy(Assembly.GetExecutingAssembly().Location, executable);
            string lastFolder = null;
            foreach (string slot in new[] { "azul", "verde" })
            {
                string identity = engine + "-" + slot;
                string folder = Path.Combine(Home, "Perfiles de prueba", identity);
                var game = new Entry
                {
                    id = identity, title = identity, exe = executable, system = engine,
                    args = engine == "Dolphin" ? new[] { "--", "--escenario", identity, gamePath } :
                        new[] { "--escenario", identity, gamePath },
                    required = new[] { gamePath }
                };
                if (!Emulator(game) || Emulator(new Entry { id = "prueba-titulo", title = engine }) || Emulator(null))
                    throw new InvalidOperationException("La ficha no debe deducir el motor del título ni necesitar un ID reservado.");
                string sharedArguments = Plan(game).Arguments;
                bool rejectedUnconfigured = false;
                try { SetGameSaveProfile(game, true); }
                catch (InvalidOperationException) { rejectedUnconfigured = true; }
                if (!rejectedUnconfigured || File.Exists(GameSavePreference(game)) || Plan(game).Arguments != sharedArguments)
                    throw new InvalidOperationException("El perfil sin carpeta alteró el arranque compartido.");
                Directory.CreateDirectory(folder);
                string expectedSettings;
                if (engine == "Dolphin")
                {
                    string config = Path.Combine(folder, "Config");
                    Directory.CreateDirectory(config);
                    string controls = "[GCPad1]\nDevice = " + slot;
                    string video = "[Settings]\nInternalResolution = " + (slot == "azul" ? 1 : 2);
                    File.WriteAllText(Path.Combine(config, "GCPadNew.ini"), controls);
                    File.WriteAllText(Path.Combine(config, "GFX.ini"), video);
                    expectedSettings = controls + "|" + video;
                }
                else
                {
                    expectedSettings = "mlc-" + slot;
                    File.WriteAllText(Path.Combine(folder, "mlc-inicial.txt"), expectedSettings);
                }

                if (lastFolder != null)
                {
                    bool rejected = false;
                    try { SetGameSaveProfile(game, true, lastFolder); }
                    catch (InvalidOperationException) { rejected = true; }
                    if (!rejected || File.Exists(GameSavePreference(game)) || Plan(game).Arguments != sharedArguments)
                        throw new InvalidOperationException("Dos perfiles pudieron apuntar a la misma carpeta.");
                }
                SetGameSaveProfile(game, true, folder);
                string individualArguments = Plan(game).Arguments;
                SetGameSaveProfile(game, false);
                if (Plan(game).Arguments != sharedArguments)
                    throw new InvalidOperationException("Desactivar el perfil modificó el plan de arranque compartido.");
                SetGameSaveProfile(game, true);
                if (Plan(game).Arguments != individualArguments)
                    throw new InvalidOperationException("Volver al perfil propio perdió su carpeta anterior.");
                ProcessStartInfo plan = Plan(game);
                plan.CreateNoWindow = true;
                string marker = Path.Combine(folder, "sesion.txt");
                string previousMarker = lastFolder == null ? null : Path.Combine(lastFolder, "sesion.txt");
                string previous = previousMarker == null ? null : File.ReadAllText(previousMarker);
                using (Process child = Process.Start(plan))
                {
                    if (child == null || !child.WaitForExit(10000) || child.ExitCode != 0)
                        throw new InvalidOperationException("Falló el proceso sintético de " + identity);
                }
                if (!File.Exists(marker) ||
                    File.ReadAllText(marker) != identity + "|" + gamePath + "|" + expectedSettings ||
                    (previousMarker != null && File.ReadAllText(previousMarker) != previous))
                    throw new InvalidOperationException("El proceso sintético escribió fuera de su perfil.");
                verified.Add(identity + " · argumentos de Plan y sesión aislada verificados.");
                lastFolder = folder;

                string[] initialArgs = game.args;
                string[] aliases = engine == "Dolphin" ? new[] { "--user", "-u", "--u", "--us", "--use", "--user=" + folder,
                        "-u" + folder, "-bu" + folder } : new[] { "--mlc", "-mlc", "-m" };
                foreach (string alias in aliases)
                {
                    game.args = new[] { alias, folder }.Concat(initialArgs).ToArray();
                    bool conflict = false;
                    try { Plan(game); }
                    catch (InvalidOperationException) { conflict = true; }
                    if (!conflict) throw new InvalidOperationException("Plan aceptó dos parámetros de perfil: " + alias);
                }
            }
        }
        verified.Add("Dolphin sintético leyó controles y vídeo diferentes en los dos perfiles.");
        verified.Add("Cemu sintético separó datos mlc; esta prueba no atribuye controles o vídeo por perfil a Cemu.");
        verified.Add("Se rechazaron carpetas compartidas y parámetros duplicados.");
        verified.Add("Un perfil incompleto deja activo el arranque compartido. Volver al perfil individual recupera su carpeta.");
        verified.Add("Dolphin y Cemu se detectaron por ejecutable, también en fichas con ID libre.");
        File.WriteAllLines(Path.Combine(Home, "Motores-aislados.txt"), verified);
    }
}
"@ | Set-Content -LiteralPath (Join-Path $source 'ProfileFixture.cs') -Encoding UTF8
$path = Join-Path $source 'RuFFy Arcade.csproj'
dotnet build $path -c Release -v:q -p:StartupObject=ProfileFixture
if ($LASTEXITCODE) { exit $LASTEXITCODE }
$executable = Join-Path $source 'bin\Release\net481\RuFFy Arcade.exe'
$process = Start-Process -FilePath $executable -ArgumentList ('"' + $fixture + '"') -WindowStyle Hidden -Wait -PassThru
if ($process.ExitCode) {
 Get-Content -LiteralPath (Join-Path $fixture 'Error-motores.txt') -Encoding UTF8
 throw "Los perfiles aislados fallaron en $root."
}
Get-Content -LiteralPath (Join-Path $fixture 'Motores-aislados.txt') -Encoding UTF8
"Prueba aislada: $root"
