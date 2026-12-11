[CmdletBinding()]
param([string]$Executable = (Join-Path $PSScriptRoot 'RuFFy Arcade.exe'))
$ErrorActionPreference = 'Stop'
if ($PSVersionTable.PSEdition -eq 'Core') {
 $desktopPowerShell = Join-Path ([Environment]::SystemDirectory) 'WindowsPowerShell\v1.0\powershell.exe'
 $absoluteExecutable = (Resolve-Path -LiteralPath $Executable).ProviderPath
 & $desktopPowerShell -NoLogo -NoProfile -File $PSCommandPath -Executable $absoluteExecutable
 if ($LASTEXITCODE) { exit $LASTEXITCODE }
 return
}
$demo = & (Join-Path $PSScriptRoot 'Crear-Demo-Arcade.ps1') -Executable $Executable
$root = $demo.Destination
$fixtureClock = [Diagnostics.Stopwatch]::StartNew()
$flags = [Reflection.BindingFlags]'Static,NonPublic'
$assembly = [Reflection.Assembly]::LoadFile($demo.Executable)
$program = $assembly.GetType('Program',$true)
$program.GetField('Home',$flags).SetValue($null,$root)
$reader = $program.GetMethod('ReadLibrary',$flags)
$reason = $program.GetMethod('Reason',$flags)
$initial = $reader.Invoke($null,@())
if ($initial.Count -ne 3) { throw 'La demo incorporó datos ajenos o perdió fichas.' }
$pending = $initial | Where-Object id -eq 'demo-estacion'
if ([string]::IsNullOrEmpty($reason.Invoke($null,@($pending.PSObject.BaseObject)))) { throw 'La ruta por reparar debe estar pendiente.' }

$repair = [Diagnostics.Stopwatch]::StartNew()
$override = @{ 'demo-estacion' = @{Executable=$demo.SyntheticGame;Arguments=@('--quiet');Required=@()} }
$override | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $root 'Rutas-manuales.json') -Encoding UTF8
$after = $reader.Invoke($null,@())
$entry = $after | Where-Object id -eq 'demo-estacion'
if ($entry.id -ne $pending.id -or $reason.Invoke($null,@($entry.PSObject.BaseObject)) -ne '') { throw 'La ficha reparada no quedó lista.' }
$repair.Stop()

$history = Join-Path $root 'Historial-arranques.tsv'
$monitor = $assembly.GetType('LaunchMonitor',$true).GetConstructor([type[]]@([string])).Invoke([object[]]@([string]$history))
$plan = $program.GetMethod('Plan',$flags).Invoke($null,@($entry.PSObject.BaseObject))
$plan.CreateNoWindow = $true
$sessionClock = [Diagnostics.Stopwatch]::StartNew()
$request = $monitor.GetType().GetMethod('Start').Invoke($monitor,
 [object[]]@([string]$entry.id,[string]$entry.title,$plan.PSObject.BaseObject,$false,$null,$null,'Local y ports'))
if ($request.Outcome.ToString() -ne 'Requested') { throw 'El arranque sintético no se solicitó.' }
$events = @()
while ($sessionClock.Elapsed.TotalSeconds -lt 12) {
 if (Test-Path -LiteralPath $history) {
  $events = @(Get-Content -LiteralPath $history | ForEach-Object { ($_ -split "`t")[2] })
  if ($events -contains 'Duration') { break }
 }
 Start-Sleep -Milliseconds 100
}
if (($events -join ',') -ne 'Requested,Confirmed,Closed,Duration') { throw "Ciclo inesperado: $($events -join ',')" }
$sessionClock.Stop()
$resume = [Diagnostics.Stopwatch]::StartNew()
$recent = $program.GetMethod('RecentSessionEditions',$flags).Invoke($null,[object[]]@($after.PSObject.BaseObject,5))
$edition = $recent[0].GetType().GetProperty('Edition',[Reflection.BindingFlags]'Instance,NonPublic').GetValue($recent[0])
if ($edition.id -ne $entry.id) { throw 'Recientes no conservó la edición de la sesión.' }
$resume.Stop()

$measure = Join-Path $root 'Medicion-detalle.json'
$cache = Join-Path $root 'Miniaturas-prueba'
$args = '--medir-rendimiento "'+$measure+'" --estado-cache frio --ruta-cache-miniaturas "'+$cache+'"'
$check = Start-Process -FilePath $demo.Executable -ArgumentList $args -WorkingDirectory $root -WindowStyle Hidden -Wait -PassThru
if ($check.ExitCode -ne 0) { throw 'No pudo medirse el primer filtro de la demo.' }
$performance = Get-Content -LiteralPath $measure -Raw | ConvertFrom-Json
[pscustomobject]@{
 Scope='Prueba automatizada sobre demo sintética. Tiempo de servicio, no de usuario.'
 Demo=$root
 FirstFilterMs=$performance.firstFilterMs
 RepairAndReloadMs=[math]::Round($repair.Elapsed.TotalMilliseconds,2)
 ObservedSessionMs=[math]::Round($sessionClock.Elapsed.TotalMilliseconds,2)
 ResolveRecentEditionMs=[math]::Round($resume.Elapsed.TotalMilliseconds,2)
 TotalMs=[math]::Round($fixtureClock.Elapsed.TotalMilliseconds,2)
} | ConvertTo-Json -Compress
