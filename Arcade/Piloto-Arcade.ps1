[CmdletBinding(SupportsShouldProcess=$false)]
param(
 [string]$DemoPath,
 [string]$Informe,
 [switch]$Preparar,
 [switch]$Entrevista
)
$ErrorActionPreference = 'Stop'
if (!$DemoPath) { $DemoPath = $PSScriptRoot }
$origin=(Resolve-Path -LiteralPath $DemoPath).ProviderPath
$marker=Get-Content -LiteralPath (Join-Path $origin 'Demo-Arcade.json') -Raw | ConvertFrom-Json
$launcher=Join-Path $origin 'RuFFy Arcade.exe'
$child=Join-Path $origin 'Games\Escenario.exe'
if ($marker.Version -ne 1 -or (Get-FileHash -LiteralPath $launcher).Hash -ne $marker.LauncherSha256 -or
 (Get-FileHash -LiteralPath $child).Hash -ne $marker.ScenarioSha256) {
 throw 'Prepara el piloto desde una demo con ejecutables verificados.'
}
$id=[Guid]::NewGuid().ToString('N')
$root=Join-Path ([IO.Path]::GetTempPath()) ('RuFFy-Piloto-'+$id)
$base=Join-Path $root 'A-Windows'
$arcade=Join-Path $root 'B-Arcade'
$null=New-Item -ItemType Directory -Path $base,$arcade,(Join-Path $arcade 'Games'),(Join-Path $arcade 'Portadas-Verticales') -Force
$utf8=[Text.UTF8Encoding]::new($false)
foreach($file in 'RuFFy Arcade.exe','Catalogo.json','Catalogo-base.json','Demo-Arcade.json','Arcade-portatil.json','Colecciones.json','Games\Escenario.exe'){
 [IO.File]::Copy((Join-Path $origin $file),(Join-Path $arcade $file))
}
foreach($cover in 'demo-orbita','demo-estacion','demo-archivo'){
 $name="Portadas-Verticales\$cover.jpg"
 [IO.File]::Copy((Join-Path $origin $name),(Join-Path $arcade $name))
}
[IO.File]::Copy($child,(Join-Path $base 'Escenario.exe'))
$shell=New-Object -ComObject WScript.Shell
function Shortcut($Folder,$Name,$Target,$Arguments='') {
 $link=$shell.CreateShortcut((Join-Path $Folder ($Name+'.lnk')))
 $link.TargetPath=$Target
 $link.Arguments=$Arguments
 $link.WorkingDirectory=$Folder
 $link.Save()
}
Shortcut $base 'Órbita Violeta' (Join-Path $base 'Escenario.exe')
Shortcut $base 'Estación de Niebla' (Join-Path $base 'Escenario-movido.exe')
Shortcut $base 'Archivo de las Nubes' (Join-Path $base 'Escenario.exe')
[IO.File]::WriteAllLines((Join-Path $base 'Sesiones.txt'),[string[]]@(
 'Sesiones sintéticas','18:10 · Órbita Violeta · cierre normal','18:20 · Archivo de las Nubes · cierre normal',
 '18:30 · Estación de Niebla · cierre normal'),$utf8)
$session=[guid]::NewGuid().ToString('N')
$when=[DateTimeOffset]::UtcNow.AddMinutes(-2).ToString('o')
$duration=@($when,'Estación de Niebla','Duration','Duración publicada por la demo.',$session,'demo-estacion','4500','12345','0','Local y ports','') -join "`t"
$confirmed=@($when,'Estación de Niebla','Confirmed','Proceso sintético observado.',$session,'demo-estacion','','','','Local y ports','') -join "`t"
$closed=@($when,'Estación de Niebla','Closed','Cierre normal.',$session,'demo-estacion','','12345','0','Local y ports','') -join "`t"
[IO.File]::WriteAllLines((Join-Path $arcade 'Historial-arranques.tsv'),[string[]]@($confirmed,$closed,$duration),$utf8)
$first=if([Convert]::ToInt32($id.Substring(0,1),16) % 2 -eq 0){'A'}else{'B'}
if($Preparar){ [pscustomobject]@{A=$base;B=$arcade;Primero=$first}; return }
if (!$Informe) { $Informe=Join-Path $root 'Informe-piloto.json' }
$output=$ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Informe)
$stream=[IO.File]::Open($output,[IO.FileMode]::CreateNew,[IO.FileAccess]::Write,[IO.FileShare]::Read)
$stream.Dispose()
$tasks=@(
 [ordered]@{Id='buscar';Descripcion='Encuentra y selecciona Archivo de las Nubes.'},
 [ordered]@{Id='reparar';Descripcion='Repara Estación de Niebla usando Escenario.exe de la misma copia. Verifica el destino, sin iniciar el juego.'},
 [ordered]@{Id='retomar';Descripcion='Encuentra la entrada más reciente que terminó y deja seleccionada esa edición.'}
)
$modes=if($first -eq 'A'){@('A','B')}else{@('B','A')}
$results=[Collections.Generic.List[object]]::new()
$context=$null
function ReadOptionalAnswer($question) {
 do {
  $answer=([string](Read-Host ($question+' [sí/no/Entrar para omitir]'))).Trim()
  if (!$answer) { return $null }
  if ($answer -match '^(sí|si)$') { return $true }
  if ($answer -eq 'no') { return $false }
  Write-Host 'Escribe sí, no, o pulsa Entrar.'
 } while ($true)
}
function SaveReport {
 $report=[ordered]@{Schema=2;Contexto=$context;Prueba=$id;Primero=$first;Utc=[DateTimeOffset]::UtcNow.ToString('o');Tareas=$results.ToArray()}
 $temp=$output+'.'+[guid]::NewGuid().ToString('N')+'.tmp'
 try{
  [IO.File]::WriteAllText($temp,(ConvertTo-Json -InputObject $report -Depth 7),$utf8)
  [IO.File]::Replace($temp,$output,([NullString]::Value))
 }finally{if([IO.File]::Exists($temp)){[IO.File]::Delete($temp)}}
}
SaveReport
if ($Entrevista) {
 Write-Host 'Respuestas opcionales. Se guardarán solo opciones cerradas en el informe local.'
 $context=[ordered]@{
  VariasTiendas=(ReadOptionalAnswer '¿Usas más de una tienda o cliente para jugar?')
  Emulacion=(ReadOptionalAnswer '¿Usas emuladores en este PC?')
  Salon=(ReadOptionalAnswer '¿Usas un PC para jugar desde el sofá?')
  ProblemaReciente=(ReadOptionalAnswer '¿En los últimos 30 días te costó encontrar un juego, reparar una ruta o retomar una partida?')
 }
 SaveReport
}
Write-Host "A usa Windows. Abre $base"
Write-Host "B usa Arcade. Abre $(Join-Path $arcade 'RuFFy Arcade.exe')"
foreach($mode in $modes){
 foreach($task in $tasks){
  Write-Host "`nRecorrido $mode. $($task.Descripcion)"
  $continue=Read-Host 'Pulsa Entrar para iniciar, o escribe salir'
  if($continue -eq 'salir'){ Write-Host "Informe parcial guardado en $output"; return }
  $watch=[Diagnostics.Stopwatch]::StartNew()
  $chosen=Read-Host 'Cuando termines vuelve aquí y pulsa Entrar. Escribe abandonar si no se pudo completar'
  $watch.Stop()
  $result=if($chosen -eq 'abandonar'){'abandonada'}else{'completada'}
  $help=Read-Host '¿Necesitaste ayuda? Escribe sí o no'
  $errors=Read-Host '¿Cuántos errores observaste? Escribe un número, o deja vacío'
  $count=0
  $value=if([int]::TryParse($errors,[ref]$count) -and $count -ge 0 -and $count -le 100){$count}else{$null}
  $assisted = switch -Regex ($help.Trim()) {'^(sí|si)$' {$true} '^no$' {$false} default {$null}}
  $results.Add([ordered]@{Recorrido=$mode;Tarea=$task.Id;Resultado=$result;Milisegundos=[long]$watch.ElapsedMilliseconds;Ayuda=$assisted;Errores=$value})
  SaveReport
 }
}
if ($Entrevista) {
 $context['UsoPropio']=ReadOptionalAnswer 'Después de probarlo, ¿te interesa volver a usar Arcade por tu cuenta?'
 $context['SoporteInstalacion']=ReadOptionalAnswer '¿Solicitarías una sesión de ayuda para instalar o configurar Arcade?'
 $context['PilotoEquipo']=ReadOptionalAnswer '¿Propondrías probar Arcade con un equipo pequeño?'
 $seconds=([string](Read-Host 'Acompañante, segundos de intervención que cronometraste usando Arcade. Deja vacío si no mediste')).Trim()
 $elapsedHelp=0
 if ([int]::TryParse($seconds,[ref]$elapsedHelp) -and $elapsedHelp -ge 0 -and $elapsedHelp -le 14400) {
  $context['SegundosAyudaArcade']=$elapsedHelp
 }
 SaveReport
}
Write-Host "Informe guardado en $output"
