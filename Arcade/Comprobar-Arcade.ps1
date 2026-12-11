[CmdletBinding()]
param(
 [string]$Executable = (Join-Path $PSScriptRoot 'RuFFy Arcade.exe')
)
$ErrorActionPreference = 'Stop'
$binary = (Resolve-Path -LiteralPath $Executable).ProviderPath
$fixture = Join-Path ([IO.Path]::GetTempPath()) ('RuFFyArcade-Test-' + [Guid]::NewGuid().ToString('N'))
$null = New-Item -ItemType Directory -Path $fixture
$testBinary = Join-Path $fixture 'RuFFy Arcade.exe'
Copy-Item -LiteralPath $binary -Destination $testBinary
foreach ($name in 'Catalogo.json','Steam-biblioteca-local.json','Galaxy-bibliotecas-locales.json','Portadas','Portadas-Verticales') {
 $source = Join-Path $PSScriptRoot $name
 if (Test-Path -LiteralPath $source) {
  Copy-Item -LiteralPath $source -Destination $fixture -Recurse
 }
}
$process = Start-Process -FilePath $testBinary -ArgumentList '--check' -WorkingDirectory $fixture -WindowStyle Hidden -Wait -PassThru
if ($process.ExitCode -ne 0) {
 $failure = Join-Path $fixture 'COMPROBACION-ERROR.txt'
 $detail = if (Test-Path -LiteralPath $failure) { Get-Content -LiteralPath $failure -Raw } else { 'Sin informe del ejecutable.' }
 throw "Prueba fallida ($($process.ExitCode)). $detail Evidencia: $fixture"
}
foreach ($name in 'COMPROBACION.txt','COMPROBACION-INTERFAZ.txt') {
 $report = Join-Path $fixture $name
 if (!(Test-Path -LiteralPath $report -PathType Leaf)) { throw "Falta el informe $report" }
 Get-Content -LiteralPath $report
}
"Evidencia: $fixture"
