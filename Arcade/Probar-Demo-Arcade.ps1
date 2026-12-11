[CmdletBinding()]
param(
 [string]$Executable,
 [string]$DemoPath,
 [string]$Informe
)
$ErrorActionPreference = 'Stop'
if (!$DemoPath -and !$Executable) {
 if (Test-Path -LiteralPath (Join-Path $PSScriptRoot 'Demo-Arcade.json') -PathType Leaf) { $DemoPath = $PSScriptRoot }
 else { $Executable = Join-Path $PSScriptRoot 'RuFFy Arcade.exe' }
}
if ($PSVersionTable.PSEdition -eq 'Core') {
 $desktopPowerShell = Join-Path ([Environment]::SystemDirectory) 'WindowsPowerShell\v1.0\powershell.exe'
 $options = if ($DemoPath) { @('-DemoPath', (Resolve-Path -LiteralPath $DemoPath).ProviderPath) }
  else { @('-Executable', (Resolve-Path -LiteralPath $Executable).ProviderPath) }
 if ($Informe) { $options += @('-Informe', $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Informe)) }
 & $desktopPowerShell -NoLogo -NoProfile -File $PSCommandPath @options
 if ($LASTEXITCODE) { exit $LASTEXITCODE }
 return
}
$demo = if (!$DemoPath) {
 & (Join-Path $PSScriptRoot 'Crear-Demo-Arcade.ps1') -Executable $Executable
} else {
 $origin = (Resolve-Path -LiteralPath $DemoPath).ProviderPath
 $marker = Get-Content -LiteralPath (Join-Path $origin 'Demo-Arcade.json') -Raw | ConvertFrom-Json
 if ($marker.Version -ne 1 -or $marker.LauncherSha256 -notmatch '^[A-Fa-f0-9]{64}$' -or
     $marker.ScenarioSha256 -notmatch '^[A-Fa-f0-9]{64}$') {
  throw 'La carpeta necesita un marcador generado por la versión actual de la demostración.'
 }
 $fixture = Join-Path ([IO.Path]::GetTempPath()) ('RuFFyArcade-OtroPC-' + [Guid]::NewGuid().ToString('N'))
 $gamesDirectory = Join-Path $fixture 'Games'
 $images = Join-Path $fixture 'Portadas-Verticales'
 $null = New-Item -ItemType Directory -Path $fixture,$gamesDirectory,$images
 foreach ($name in 'RuFFy Arcade.exe','Catalogo.json','Catalogo-base.json','Demo-Arcade.json','Arcade-portatil.json','Colecciones.json','Games\Escenario.exe') {
  [IO.File]::Copy((Join-Path $origin $name),(Join-Path $fixture $name))
 }
 foreach ($id in 'demo-orbita','demo-estacion','demo-archivo') {
  [IO.File]::Copy((Join-Path $origin "Portadas-Verticales\$id.jpg"),(Join-Path $images "$id.jpg"))
 }
 $launcher = Join-Path $fixture 'RuFFy Arcade.exe'
 $scenario = Join-Path $gamesDirectory 'Escenario.exe'
 if ((Get-FileHash -LiteralPath $launcher).Hash -ne $marker.LauncherSha256 -or
     (Get-FileHash -LiteralPath $scenario).Hash -ne $marker.ScenarioSha256) {
  throw 'Uno de los ejecutables de la demostración no coincide con su huella.'
 }
 [pscustomobject]@{Destination=$fixture;Executable=$launcher;SyntheticGame=$scenario;Games=3}
}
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
$result = [pscustomobject]@{
 Scope='Prueba automatizada sobre demo sintética. Tiempo de servicio, no de usuario.'
 Demo=$root
 FirstFilterMs=$performance.firstFilterMs
 RepairAndReloadMs=[math]::Round($repair.Elapsed.TotalMilliseconds,2)
 ObservedSessionMs=[math]::Round($sessionClock.Elapsed.TotalMilliseconds,2)
 ResolveRecentEditionMs=[math]::Round($resume.Elapsed.TotalMilliseconds,2)
 TotalMs=[math]::Round($fixtureClock.Elapsed.TotalMilliseconds,2)
}
if ($Informe) {
 $output = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Informe)
 $summary = [ordered]@{
  Schema=1
  ArcadeVersion=$assembly.GetName().Version.ToString()
  WindowsBuild=[Environment]::OSVersion.Version.Build
  VerifiedUtc=[DateTimeOffset]::UtcNow.ToString('o')
  CatalogEntries=3
  SessionEvents=$events
  FirstFilterMs=$result.FirstFilterMs
  RepairAndReloadMs=$result.RepairAndReloadMs
  ResolveRecentEditionMs=$result.ResolveRecentEditionMs
 }
 $stream = [IO.File]::Open($output,[IO.FileMode]::CreateNew,[IO.FileAccess]::Write,[IO.FileShare]::Read)
 try {
  $bytes = [Text.Encoding]::UTF8.GetBytes((ConvertTo-Json -InputObject $summary -Depth 4))
  $stream.Write($bytes,0,$bytes.Length)
 } finally { $stream.Dispose() }
}
$result | ConvertTo-Json -Compress
