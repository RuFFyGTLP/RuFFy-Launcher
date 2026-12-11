[CmdletBinding()]
param(
 [string]$Destination = (Join-Path ([IO.Path]::GetTempPath()) ('RuFFyArcade-Demo-' + [Guid]::NewGuid().ToString('N'))),
 [string]$Executable = (Join-Path $PSScriptRoot 'RuFFy Arcade.exe')
)
$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath($Destination)
if (Test-Path -LiteralPath $root) { throw 'El destino de la demostración debe ser una carpeta nueva.' }
$binary = (Resolve-Path -LiteralPath $Executable).ProviderPath
if ([Reflection.AssemblyName]::GetAssemblyName($binary).Name -ne 'RuFFy Arcade') { throw 'El ejecutable no corresponde a RuFFy Arcade.' }
$games = Join-Path $root 'Games'
$covers = Join-Path $root 'Portadas-Verticales'
$null = New-Item -ItemType Directory -Path $root,$games,$covers -Force
[IO.File]::Copy($binary, (Join-Path $root 'RuFFy Arcade.exe'))
$source = Join-Path $games 'Escenario.cs'
$child = Join-Path $games 'Escenario.exe'
@"
using System;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

internal static class Demo
{
    [STAThread]
    private static void Main(string[] args)
    {
        if (Array.IndexOf(args, "--quiet") >= 0)
        {
            Thread.Sleep(4500);
            return;
        }
        Application.EnableVisualStyles();
        using (var window = new Form { Text = "RuFFy Arcade - escenario de prueba", Width = 480, Height = 220 })
        {
            var label = new Label
            {
                Text = "Proceso sintetico de demostracion. Cierra la ventana para registrar la sesion.",
                Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter
            };
            window.Controls.Add(label);
            Application.Run(window);
        }
    }
}
"@ | Set-Content -LiteralPath $source -Encoding UTF8
$csc = Join-Path ([Environment]::GetFolderPath('Windows')) 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
& $csc /nologo /target:winexe "/out:$child" /reference:System.Windows.Forms.dll /reference:System.Drawing.dll $source
if ($LASTEXITCODE -ne 0) { throw 'No pudo compilarse el proceso sintético.' }
$utf8 = [Text.UTF8Encoding]::new($false)
function Json([string]$Name, $Value) {
 [IO.File]::WriteAllText((Join-Path $root $Name), (ConvertTo-Json -InputObject $Value -Depth 10), $utf8)
}
$entries = @(
 [ordered]@{id='demo-orbita';title='Órbita Violeta';system='PC';engine='Proceso sintético';exe='.\Games\Escenario.exe';args=@();note='Puedes abrir el proceso y cerrarlo para comprobar el historial.'},
 [ordered]@{id='demo-estacion';title='Estación de Niebla';system='PC';engine='Ruta por reparar';exe='';args=@();note='Configura la ficha con Games\Escenario.exe.'},
 [ordered]@{id='demo-archivo';title='Archivo de las Nubes';system='Colección';engine='GOG';exe='';args=@();ownedOnly=$true;note='Ficha sintética de una biblioteca de ejemplo.'}
)
Json 'Catalogo.json' $entries
Json 'Catalogo-base.json' $entries
Json 'Demo-Arcade.json' @{
 Version=1
 LauncherSha256=(Get-FileHash -LiteralPath (Join-Path $root 'RuFFy Arcade.exe')).Hash
 ScenarioSha256=(Get-FileHash -LiteralPath $child).Hash
}
Json 'Arcade-portatil.json' @{Version=1;PreviousRoot='C:\RuFFy-Arcade-Demo';PreviousRoots=@()}
Json 'Colecciones.json' @(@{Id='demo-pruebas';Name='Recorrido de prueba';Smart=$false;Members=@('demo-orbita','demo-estacion')})

Add-Type -AssemblyName System.Drawing
$index = 0
foreach ($entry in $entries) {
 $image = [Drawing.Bitmap]::new(360,540)
 $canvas = [Drawing.Graphics]::FromImage($image)
 $brush = [Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(190, 132 + $index * 15, 245))
 $font = [Drawing.Font]::new('Segoe UI',23,[Drawing.FontStyle]::Bold)
 try {
  $canvas.Clear([Drawing.Color]::FromArgb(28, 22 + $index * 10, 48))
  $canvas.SmoothingMode = [Drawing.Drawing2D.SmoothingMode]::AntiAlias
  $canvas.FillEllipse($brush,55,78 + $index*23,250,250)
  $canvas.FillRectangle([Drawing.Brushes]::MidnightBlue,100 + $index*25,155,190,115)
  $canvas.DrawString($entry.title,$font,[Drawing.Brushes]::White,[Drawing.RectangleF]::new(28,350,312,145))
  $image.Save((Join-Path $covers ($entry.id+'.jpg')),[Drawing.Imaging.ImageFormat]::Jpeg)
 } finally { $font.Dispose();$brush.Dispose();$canvas.Dispose();$image.Dispose() }
 $index++
}
[IO.File]::Copy((Join-Path $PSScriptRoot 'Probar-Demo-Arcade.ps1'), (Join-Path $root 'Probar-Demo-Arcade.ps1'))
[IO.File]::Copy((Join-Path $PSScriptRoot 'Piloto-Arcade.ps1'), (Join-Path $root 'Piloto-Arcade.ps1'))
[IO.File]::Copy((Join-Path $PSScriptRoot 'Resumen-Piloto-Arcade.ps1'), (Join-Path $root 'Resumen-Piloto-Arcade.ps1'))
@'
RuFFy Arcade · Demostración local

Abre RuFFy Arcade.exe para explorar la biblioteca sintética.

Para comprobar importación, búsqueda, reparación y continuidad en otra instalación de Windows, abre PowerShell en esta carpeta y ejecuta:

.\Probar-Demo-Arcade.ps1 -DemoPath . -Informe .\Informe-demo.json

Para el piloto acompañado, ejecuta .\Piloto-Arcade.ps1 -DemoPath .
Añade -Entrevista si la persona acepta responder sobre sus hábitos de juego e interés en Arcade.
Para resumir varios pilotos, pasa sus informes JSON a .\Resumen-Piloto-Arcade.ps1 -Resultados.

La prueba prepara una copia temporal antes de cambiar rutas y arranca solo el ejecutable sintético incluido.
'@ | Set-Content -LiteralPath (Join-Path $root 'LEEME.txt') -Encoding UTF8
[pscustomobject]@{Destination=$root;Executable=(Join-Path $root 'RuFFy Arcade.exe');SyntheticGame=$child;Games=$entries.Count}
