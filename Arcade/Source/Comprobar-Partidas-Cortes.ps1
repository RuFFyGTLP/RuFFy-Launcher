[CmdletBinding()]
param(
 [string]$Executable=(Join-Path $PSScriptRoot '..\RuFFy Arcade.exe'),
 [string]$Fixture,
 [ValidateSet('antes','despues','bloqueo')][string]$Worker
)
$ErrorActionPreference='Stop'
$executablePath=(Resolve-Path -LiteralPath $Executable).ProviderPath
$assembly=[Reflection.Assembly]::LoadFile($executablePath)
$storeType=$assembly.GetType('SaveProfileStore',$true)
$constructor=$storeType.GetConstructor([type[]]@([string],[Func[string,bool]],[string]))
function Assert($condition,[string]$message){
 if(!$condition){throw $message}
}
function Get-FixturePaths([string]$Root) {
 @{
  root=(Join-Path $Root 'almacen')
  exe=(Join-Path $Root 'emulador.exe')
  active=(Join-Path $Root 'partidas')
  entered=(Join-Path $Root 'bloqueo-listo')
  release=(Join-Path $Root 'bloqueo-liberar')
 }
}
function New-FixtureStore($paths){
 $constructor.Invoke(@([string]$paths.root,[Func[string,bool]]{param($unused) $false},$null))
}
function Hold-Fixture($store,$paths){
 $argsForHold=[object[]]@([string]$paths.exe,$null)
 $ok=$storeType.GetMethod('TryHold').Invoke($store,$argsForHold)
 @{ok=$ok;lease=$argsForHold[1]}
}
function Get-ProfileFile($paths){
 Get-ChildItem -LiteralPath (Join-Path $paths.root 'Perfiles') -File -Filter '*.txt' | Select-Object -First 1
}
function Write-FixtureFile([string]$path,[string]$value){
 [IO.File]::WriteAllText($path,$value,[Text.UTF8Encoding]::new($false))
}
function Read-FixtureFile([string]$path){[IO.File]::ReadAllText($path)}
function Move-Cut($paths,[string]$mode){
 $suffix=if($mode -eq 'antes'){'20261211-200001-aaaa1111'}else{'20261211-200002-bbbb2222'}
 $staged=$paths.active + '.RuFFy-preparado-' + $suffix
 [void][IO.Directory]::CreateDirectory($staged)
 Write-FixtureFile (Join-Path $staged 'slot.sav') 'versión posterior'
 $journal=[IO.Path]::ChangeExtension((Get-ProfileFile $paths).FullName,'restore')
 Write-FixtureFile $journal $suffix
 [IO.Directory]::Move($paths.active,$paths.active + '.RuFFy-anterior-' + $suffix)
 if($mode -eq 'despues'){
  [IO.Directory]::Move($staged,$paths.active)
 }
 [Environment]::Exit(79)
}
if($Worker){
 $paths=Get-FixturePaths $Fixture
 if($Worker -ne 'bloqueo'){Move-Cut $paths $Worker}
 $workerStore=New-FixtureStore $paths
 $held=Hold-Fixture $workerStore $paths
 Assert $held.ok 'El proceso de prueba no pudo obtener el bloqueo.'
 try {
  Write-FixtureFile $paths.entered 'abierto'
  $clock=[Diagnostics.Stopwatch]::StartNew()
  while(![IO.File]::Exists($paths.release) -and $clock.Elapsed.TotalSeconds -lt 12){
   [Threading.Thread]::Sleep(25)
  }
  Assert ([IO.File]::Exists($paths.release)) 'No llegó la señal de liberación.'
 }
 finally {$held.lease.Dispose()}
 exit 0
}

$fixturePath=Join-Path ([IO.Path]::GetTempPath()) ('RuFFy-Partidas-Cortes-'+[Guid]::NewGuid().ToString('N'))
$paths=Get-FixturePaths $fixturePath
[void][IO.Directory]::CreateDirectory($paths.active)
Write-FixtureFile (Join-Path $paths.active 'slot.sav') 'versión anterior'
$store=New-FixtureStore $paths
$storeType.GetMethod('SetFolder').Invoke($store,@([string]$paths.exe,[string]$paths.active)) | Out-Null
$snapshot=$storeType.GetMethod('Backup').Invoke($store,@([string]$paths.exe))
$parentShell=(Join-Path ([Environment]::SystemDirectory) 'WindowsPowerShell\v1.0\powershell.exe')
function Start-Worker([string]$mode){
 $argsLine='-NoLogo -NoProfile -NonInteractive -File "{0}" -Executable "{1}" -Fixture "{2}" -Worker {3}' -f
  $PSCommandPath,$executablePath,$fixturePath,$mode
 Start-Process -FilePath $parentShell -ArgumentList $argsLine -WindowStyle Hidden -PassThru
}
foreach($mode in 'antes','despues'){
 $process=Start-Worker $mode
 try {
  Assert ($process.WaitForExit(15000) -and $process.ExitCode -eq 79) "El proceso no se interrumpió en el punto $mode."
 }
 finally {$process.Dispose()}
 $journal=[IO.Path]::ChangeExtension((Get-ProfileFile $paths).FullName,'restore')
 Assert ([IO.File]::Exists($journal)) 'No se encontró el diario de la restauración interrumpida.'
 $held=Hold-Fixture $store $paths
 Assert $held.ok 'No se pudo recuperar el perfil tras el corte.'
 $held.lease.Dispose()
 $expected=if($mode -eq 'antes'){'versión anterior'}else{'versión posterior'}
 Assert ((Read-FixtureFile (Join-Path $paths.active 'slot.sav')) -ceq $expected) "Estado incompleto en el corte $mode."
 Assert (![IO.File]::Exists($journal)) 'El diario no se canceló tras recuperar el perfil.'
}
$holder=Start-Worker 'bloqueo'
try {
 $clock=[Diagnostics.Stopwatch]::StartNew()
 while(![IO.File]::Exists($paths.entered) -and !$holder.HasExited -and $clock.Elapsed.TotalSeconds -lt 10){
  [Threading.Thread]::Sleep(25)
 }
 Assert ([IO.File]::Exists($paths.entered)) 'El proceso concurrente no tomó el bloqueo.'
 $collision=Hold-Fixture $store $paths
 Assert (!$collision.ok) 'Dos procesos obtuvieron el mismo perfil al mismo tiempo.'
}
finally {
 Write-FixtureFile $paths.release 'cerrar'
 $holderDone=$holder.WaitForExit(15000)
 $holderExit=if($holderDone){$holder.ExitCode}else{-1}
 $holder.Dispose()
}
Assert ($holderDone -and $holderExit -eq 0) 'El proceso concurrente no salió limpiamente.'
$last=$storeType.GetMethod('Backup').Invoke($store,@([string]$paths.exe))
Assert ($last -and $last -ne $snapshot) 'El perfil no permitió guardar una copia al liberar el bloqueo.'
"Partidas verificadas: cortes antes y después de promover la carpeta, bloqueo entre dos procesos y nueva copia después de liberar."
"Evidencia aislada en $fixturePath"
