[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$root = Join-Path ([IO.Path]::GetTempPath()) ('RuFFy-Clientes-' + [Guid]::NewGuid().ToString('N'))
$source = Join-Path $root 'Source'
$fixture = Join-Path $root 'Datos'
$null = New-Item -ItemType Directory -Path $source,$fixture
Get-ChildItem -LiteralPath $PSScriptRoot -File | Where-Object Extension -in '.cs','.csproj','.ico','.manifest','.resx' |
    ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination $source }

@'
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Microsoft.Win32;

internal static class ConnectedFixture
{
    public static int Main(string[] args)
    {
        string report = Path.Combine(args[0], "Clientes-aislados.txt");
        try
        {
            Program.VerifyConnectedActions(args[0]);
            File.WriteAllText(report, "EA y Ubisoft: selección de vista válida, protocolo e ID, carpeta de observación y diagnóstico del mismo plan que se usa al abrir. " +
                "Se usaron registros y clientes sintéticos sin iniciar procesos.");
            return 0;
        }
        catch (Exception error)
        {
            File.WriteAllText(report, error.ToString());
            return 1;
        }
    }
}

internal partial class Program
{
    internal static void VerifyConnectedActions(string root)
    {
        string FileIn(string folder, string name, string content = "")
        {
            string directory = Path.Combine(root, folder);
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, name);
            File.WriteAllText(path, content);
            return path;
        }

        string ea = FileIn("Instalación EA", "EADesktop.exe");
        string eaHandler = FileIn("Instalación EA", "EALauncher.exe");
        string staleHandler = FileIn("Instalación anterior", "EALauncher.exe");
        string ubisoft = FileIn("Instalación Ubisoft", "UbisoftConnect.exe");
        var records = new Dictionary<(RegistryView View, string Key, string Name), string>
        {
            [(RegistryView.Registry64, EaRegistry, "DesktopAppPath")] = Path.Combine(root, "Ausente", "EADesktop.exe"),
            [(RegistryView.Registry64, EaRegistry, "LauncherAppPath")] = staleHandler,
            [(RegistryView.Registry32, EaRegistry, "DesktopAppPath")] = ea,
            [(RegistryView.Registry32, EaRegistry, "LauncherAppPath")] = eaHandler,
            [(RegistryView.Registry64, UbisoftRegistry, "InstallDir")] = Path.Combine(root, "Ausente"),
            [(RegistryView.Registry32, UbisoftRegistry, "InstallDir")] = Path.GetDirectoryName(ubisoft)
        };
        string Read(RegistryView view, string path, string field) =>
            records.TryGetValue((view, path, field), out string result) ? result : null;

        foreach (ConnectedStore store in new[] { ConnectedStore.Ea, ConnectedStore.Ubisoft })
        {
            bool isEa = store == ConnectedStore.Ea;
            string executable = isEa ? ea : ubisoft;
            string handler = isEa ? eaHandler : ubisoft;
            string id = isEa ? "DR:101" : "101";
            string scheme = isEa ? "origin2" : "uplay";
            string uri = isEa ? "origin2://game/launch?offerIds=DR%3A101" : "uplay://launch/101/0";
            var entry = new Entry { id = "galaxy-" + (isEa ? "origin_" : "uplay_") + id, title = "Juego de prueba" };
            string shortcut = FileIn("Accesos", scheme + ".url", "[InternetShortcut]\nURL=" + uri);
            string mismatched = FileIn("Accesos", scheme + "-otra-id.url", "[InternetShortcut]\nURL=" + uri.Replace("101", "102"));
            string gameFolder = Path.GetDirectoryName(FileIn("Juego " + scheme, "datos.txt"));
            ConnectedClient client = ReadConnectedClient(ConnectedStoreFor(entry), Read);
            if (client.Executable != executable || client.Handler != handler)
                throw new InvalidOperationException("Un registro de 64 bits inválido ocultó un cliente válido.");

            bool Matches(string actualScheme, ConnectedClient selected) =>
                actualScheme == scheme && ConnectedProtocolMatches(handler + " \"%1\"", selected.Handler);
            string Installed(ConnectedStore actualStore, string actualId) =>
                actualStore == store && id == actualId ? gameFolder : null;
            ProcessStartInfo plan = BuildConnectedStoreAction(entry, store, client, new[] { mismatched, shortcut },
                Matches, Installed, out string verifiedDiagnostic, out string observed);
            if (plan.FileName != handler || plan.WorkingDirectory != Path.GetDirectoryName(handler) ||
                plan.Arguments != Quote(uri) || plan.UseShellExecute || observed != gameFolder ||
                !verifiedDiagnostic.Contains("Acceso de juego verificado en " + ConnectedStoreName(store)))
                throw new InvalidOperationException("El plan del acceso exacto no usa el cliente o la carpeta esperados.");

            ProcessStartInfo wrongId = BuildConnectedStoreAction(entry, store, client, new[] { mismatched },
                Matches, Installed, out string fallbackDiagnostic, out string wrongIdFolder);
            ProcessStartInfo wrongProtocol = BuildConnectedStoreAction(entry, store, client, new[] { shortcut },
                (_, selected) => ConnectedProtocolMatches(staleHandler + " \"%1\"", selected.Handler),
                Installed, out _, out string wrongProtocolFolder);
            if (wrongId.FileName != executable || wrongProtocol.FileName != executable || wrongId.Arguments.Length != 0 ||
                wrongProtocol.Arguments.Length != 0 || wrongIdFolder != null || wrongProtocolFolder != null ||
                !fallbackDiagnostic.Contains("Elige el juego dentro del cliente"))
                throw new InvalidOperationException("Un ID distinto o un handler ajeno evitó la apertura segura del cliente.");

            ConnectedClient missing = ReadConnectedClient(store, (_, __, ___) => null);
            ProcessStartInfo missingPlan = BuildConnectedStoreAction(entry, store, missing, new[] { shortcut },
                Matches, Installed, out string diagnostic, out _);
            if (missingPlan != null || !diagnostic.Contains("Instala el cliente"))
                throw new InvalidOperationException("El cliente ausente no produjo un diagnóstico específico.");
        }
    }
}
'@ | Set-Content -LiteralPath (Join-Path $source 'ConnectedFixture.cs') -Encoding UTF8

dotnet build (Join-Path $source 'RuFFy Arcade.csproj') -c Release -v:q -p:StartupObject=ConnectedFixture
if ($LASTEXITCODE) { exit $LASTEXITCODE }
$exe = Join-Path $source 'bin\Release\net481\RuFFy Arcade.exe'
$process = Start-Process -FilePath $exe -ArgumentList ('"' + $fixture + '"') -WindowStyle Hidden -Wait -PassThru
Get-Content -LiteralPath (Join-Path $fixture 'Clientes-aislados.txt') -Encoding UTF8
if ($process.ExitCode) { throw "La prueba de clientes falló en $root." }
"Prueba aislada en $root"
