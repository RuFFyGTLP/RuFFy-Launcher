[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$root = Join-Path ([IO.Path]::GetTempPath()) ('RuFFy-Bibliotecas-' + [Guid]::NewGuid().ToString('N'))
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
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

internal static class PortableFixture
{
    [STAThread]
    public static int Main(string[] args)
    {
        string report = Path.Combine(args[0], "Bibliotecas-aisladas.txt");
        try
        {
            Program.VerifyWindowsPortableLibrary(args[0]);
            File.WriteAllText(report, "Windows resolvió el GUID del volumen real. Se distinguieron juego ausente, " +
                "carpeta ausente y volumen desconocido. El sondeo activo detectó la retirada y la recuperación de la carpeta. " +
                "El plan refrescó el mapa de volúmenes frente a una caché anterior. Dos mensajes nativos inyectados verificaron la reconexión entre sondeos.");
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
    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern IntPtr SendFixtureDeviceMessage(IntPtr window, int message, IntPtr kind, IntPtr data);

    internal static void VerifyWindowsPortableLibrary(string fixture)
    {
        Home = fixture;
        string library = Path.Combine(Home, "Biblioteca");
        string parked = library + " retirada";
        string executable = Path.Combine(library, "Prueba.exe");
        Directory.CreateDirectory(library);
        File.WriteAllText(executable, "Ruta de prueba. Este archivo nunca se ejecuta.");
        string previous = Path.Combine(@"Q:\", "RuFFy-ubicacion-anterior-" + Guid.NewGuid().ToString("N"));
        var game = new Entry { id = "prueba-volumen", title = "Prueba de volumen", exe = Path.Combine(previous, "Prueba.exe") };
        PortableLibraryRoot anchor = PortableLibraryMap.Anchor(library, Guid.NewGuid().ToString("N"),
            new[] { previous }, VolumeAt);
        UpdatePortableLibraries(_ => new[] { anchor });
        if (PortableLibraries().MountedFolder(anchor) != library || Reason(game) != "" ||
            Plan(game).FileName != executable)
            throw new InvalidOperationException("No se resolvió la biblioteca anclada al GUID del volumen real.");

        var other = PortableLibraryMap.Anchor(previous, Guid.NewGuid().ToString("N"),
            Array.Empty<string>(), _ => "segundo-volumen");
        var volumes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [anchor.Volume] = Path.GetPathRoot(library), [other.Volume] = Path.GetPathRoot(previous)
        };
        var reassigned = new PortableLibraryMap(new[] { anchor, other }, volumes, _ => true);
        if (!reassigned.Issue(game).StartsWith("La ruta coincide con dos bibliotecas", StringComparison.Ordinal) ||
            reassigned.Resolve(game).exe != game.exe || reassigned.IsTrusted(game.exe) ||
            reassigned.AppliesTo(anchor, game) || reassigned.AppliesTo(other, game))
            throw new InvalidOperationException("La letra reasignada permitió resolver una ruta ambigua.");
        var recovered = new PortableLibraryMap(new[] { anchor }, volumes, Directory.Exists);
        if (recovered.Issue(game) != "" || recovered.Resolve(game).exe != executable)
            throw new InvalidOperationException("Al retirar la coincidencia, no se recuperó el volumen original.");

        File.Move(executable, executable + ".retirado");
        if (PortableLibraries().Issue(game) != "" || Reason(game) != "No se encuentra el ejecutable")
            throw new InvalidOperationException("La falta del juego se confundió con la desconexión de la biblioteca.");
        File.Move(executable + ".retirado", executable);

        int changes = 0;
        using var owner = new ArcadeShellForm(capture: true);
        _ = owner.Handle;
        using System.Windows.Forms.Timer monitor = PortableLibraryMonitor(() => changes++, owner);
        void WaitForChange(int expected)
        {
            var timeout = Stopwatch.StartNew();
            while (changes < expected && timeout.Elapsed.TotalSeconds < 7)
            {
                Application.DoEvents();
                Thread.Sleep(20);
            }
            if (changes != expected)
                throw new InvalidOperationException("El temporizador no detectó el cambio esperado de disponibilidad.");
        }

        Directory.Move(library, parked);
        WaitForChange(1);
        if (!Reason(game).StartsWith("Falta la carpeta", StringComparison.Ordinal))
            throw new InvalidOperationException("La carpeta retirada se confundió con un volumen desconectado.");

        Directory.Move(parked, library);
        WaitForChange(2);
        if (Reason(game) != "" || Plan(game).FileName != executable)
            throw new InvalidOperationException("El juego no volvió a estar disponible al recuperar la carpeta.");

        var unavailable = new PortableLibraryRoot
        {
            Id = anchor.Id, Location = anchor.Location, RelativeFolder = anchor.RelativeFolder,
            PreviousLocations = anchor.PreviousLocations, Enabled = true,
            Volume = @"\\?\Volume{" + Guid.NewGuid().ToString("D") + @"}\"
        };
        LibraryUserState.Update(PortableLibrariesPath, _ => SteamJson().Serialize(new[] { unavailable }));
        nextPortableProbe = DateTime.UtcNow.AddMinutes(1);
        bool blockedStalePlan = false;
        if (Reason(game) != "")
            throw new InvalidOperationException("La prueba no conservó la instantánea anterior para la interfaz.");
        try { Plan(game); }
        catch (InvalidOperationException error) when (error.Message.StartsWith("Unidad de la biblioteca desconectada", StringComparison.Ordinal))
        {
            blockedStalePlan = true;
        }
        if (!blockedStalePlan)
            throw new InvalidOperationException("El plan utilizó una referencia al volumen que solo estaba en la caché.");
        WaitForChange(3);
        if (!File.Exists(executable) || !Reason(game).StartsWith("Unidad de la biblioteca desconectada", StringComparison.Ordinal))
            throw new InvalidOperationException("La ruta se aceptó aunque su GUID de volumen no estaba en Windows.");
        UpdatePortableLibraries(_ => new[] { anchor });
        WaitForChange(4);
        if (Reason(game) != "" || Plan(game).FileName != executable)
            throw new InvalidOperationException("La ruta no se revalidó al restaurar la referencia al volumen real.");

        int notifications = 0;
        owner.VolumeTopologyChanged += () => notifications++;
        IntPtr notification = Marshal.AllocHGlobal(20);
        try
        {
            Marshal.WriteInt32(notification, 0, 20);
            Marshal.WriteInt32(notification, 4, 5); // Device interface, not a volume.
            SendFixtureDeviceMessage(owner.Handle, 0x0219, new IntPtr(0x8000), notification);
            if (notifications != 0)
                throw new InvalidOperationException("Un dispositivo ajeno provocó una actualización de volúmenes.");

            Marshal.WriteInt32(notification, 4, 2);
            Marshal.WriteInt32(notification, 8, 0);
            Marshal.WriteInt32(notification, 12, 1 << (Char.ToUpperInvariant(library[0]) - 'A'));
            Marshal.WriteInt32(notification, 16, 0);
            SendFixtureDeviceMessage(owner.Handle, 0x0219, new IntPtr(0x8004), notification);
            SendFixtureDeviceMessage(owner.Handle, 0x0219, new IntPtr(0x8000), notification);
            if (notifications != 2 || changes != 4 || owner.Visible)
                throw new InvalidOperationException("El manejador no encoló la retirada y llegada de un volumen.");

            WaitForChange(5);
            if (Reason(game) != "" || Plan(game).FileName != executable)
                throw new InvalidOperationException("La reconexión entre sondeos no revalidó el mismo volumen.");
        }
        finally { Marshal.FreeHGlobal(notification); }
    }
}
'@ | Set-Content -LiteralPath (Join-Path $source 'PortableFixture.cs') -Encoding UTF8

dotnet build (Join-Path $source 'RuFFy Arcade.csproj') -c Release -v:q -p:StartupObject=PortableFixture
if ($LASTEXITCODE) { exit $LASTEXITCODE }
$exe = Join-Path $source 'bin\Release\net481\RuFFy Arcade.exe'
$process = Start-Process -FilePath $exe -ArgumentList ('"' + $fixture + '"') -WindowStyle Hidden -PassThru
if (!$process.WaitForExit(35000)) {
    Stop-Process -Id $process.Id
    throw "La prueba de bibliotecas superó el tiempo máximo en $root."
}
$report = Join-Path $fixture 'Bibliotecas-aisladas.txt'
if (Test-Path -LiteralPath $report) { Get-Content -LiteralPath $report -Encoding UTF8 }
if ($process.ExitCode) { throw "La prueba de bibliotecas falló en $root." }
"Prueba aislada en $root"
