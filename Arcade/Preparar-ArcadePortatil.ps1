[CmdletBinding()]
param(
 [Parameter(Mandatory)][string]$Destination,
 [string]$Source=$PSScriptRoot,
 [switch]$IncludeAccountCache,
 [switch]$IncludeBundledGames
)

$ErrorActionPreference='Stop'
$sourcePath=(Resolve-Path -LiteralPath $Source).ProviderPath.TrimEnd('\')
$targetPath=$ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Destination).TrimEnd('\')
$parent=[IO.Path]::GetDirectoryName($targetPath)
if(!$parent -or !(Test-Path -LiteralPath $parent -PathType Container)){
 throw 'La carpeta superior del destino debe existir.'
}
if(Test-Path -LiteralPath $targetPath){throw 'Elige una carpeta nueva para la copia portátil.'}
if($targetPath.StartsWith($sourcePath+'\',[StringComparison]::OrdinalIgnoreCase)){
 throw 'Elige un destino fuera de esta instalación de Arcade.'
}

function Assert-PlainPath([string]$Path) {
 for($current=$Path;$current;$current=[IO.Path]::GetDirectoryName($current)){
  if([IO.File]::GetAttributes($current) -band [IO.FileAttributes]::ReparsePoint){
   throw "Existe un enlace o punto de reanálisis: $current"
  }
 }
}

function Copy-PlainTree([string]$From,[string]$To) {
 Assert-PlainPath $From
 [void][IO.Directory]::CreateDirectory($To)
 foreach($entry in (Get-ChildItem -LiteralPath $From -Force)){
  if($entry.Attributes -band [IO.FileAttributes]::ReparsePoint){
   throw "El paquete no puede incluir el enlace $($entry.FullName)."
  }
  $target=Join-Path $To $entry.Name
  if($entry.PSIsContainer){Copy-PlainTree $entry.FullName $target}
  else{[IO.File]::Copy($entry.FullName,$target)}
 }
}

Assert-PlainPath $sourcePath
Assert-PlainPath $parent
$binaryName='RuFFy Arcade.exe'
$binary=Join-Path $sourcePath $binaryName
foreach($file in $binaryName,'Catalogo.json'){
 $path=Join-Path $sourcePath $file
 if(!(Test-Path -LiteralPath $path -PathType Leaf)){throw "No se encuentra $file en el origen."}
 Assert-PlainPath $path
}
if([Reflection.AssemblyName]::GetAssemblyName($binary).Name -ne 'RuFFy Arcade'){
 throw 'El ejecutable que se intenta copiar no es una versión compatible de RuFFy Arcade.'
}
$markerFile='Arcade-portatil.json'
$oldMarker=Join-Path $sourcePath $markerFile
$origin=$sourcePath
$priorRoots=@()
if(Test-Path -LiteralPath $oldMarker -PathType Leaf){
 Assert-PlainPath $oldMarker
 $existing=ConvertFrom-Json -InputObject ([IO.File]::ReadAllText($oldMarker))
 if($existing.Version -ne 1 -or $existing.PreviousRoot -notmatch '^[A-Za-z]:[\\/]'){
  throw 'El marcador portátil de origen no es válido.'
 }
 $origin=[IO.Path]::GetFullPath($existing.PreviousRoot)
 $priorRoots=@($existing.PreviousRoots | Where-Object {$_})
 if($priorRoots | Where-Object {$_ -notmatch '^[A-Za-z]:[\\/]'}){
  throw 'El historial de ubicaciones portátiles contiene una ruta no válida.'
 }
}

$stage=Join-Path $parent ('.ruFFy-portatil-'+[guid]::NewGuid().ToString('N'))
[void][IO.Directory]::CreateDirectory($stage)
try{
 $files=@($binaryName,'Catalogo.json','Catalogo-base.json','Detectar-Juegos.ps1','Importar-Bibliotecas-Galaxy.py',
  'Compilar-Arcade.ps1','Preparar-ArcadePortatil.ps1','Instalar-ArcadeLocal.ps1',
  'Juegos-manuales.json','Metadatos-manuales.json','Metadatos-externos-locales.json','Ediciones-equivalentes.json','Favoritos.txt',
  'Colecciones.json','Preferencias.txt','Ediciones.json','Rutas-manuales.json',
  'Relaciones-juegos.json','Progreso-juegos.json','Cola-proximos.json','Vistas-colecciones.json',
  'Mandos.json','Ventana.json','Miniaturas-limite.json','Accesibilidad.json','Sugerencias-excluidas.json',
  'Bibliotecas-locales.json','Bibliotecas-Steam.json')
 if($IncludeAccountCache){$files+=@('Steam-biblioteca-local.json','Galaxy-bibliotecas-locales.json','Galaxy-sincronizacion.json')}
 foreach($file in $files){
  $path=Join-Path $sourcePath $file
  if(Test-Path -LiteralPath $path -PathType Leaf){
   Assert-PlainPath $path
   [IO.File]::Copy($path,(Join-Path $stage $file))
  }
 }
 $folders=@('Portadas','Portadas-Verticales','Portadas-Manuales')
 if($IncludeBundledGames){$folders+='Games'}
 foreach($folder in $folders){
  $path=Join-Path $sourcePath $folder
  if(Test-Path -LiteralPath $path -PathType Container){
   Copy-PlainTree $path (Join-Path $stage $folder)
  }
 }
 $hash=(Get-FileHash -LiteralPath (Join-Path $stage $binaryName) -Algorithm SHA256).Hash
 if($hash -ne (Get-FileHash -LiteralPath $binary -Algorithm SHA256).Hash){
  throw 'El ejecutable cambió durante la copia. Repite la operación.'
 }
 $receiptFile='Version-instalada.json'
 $receipt=Join-Path $sourcePath $receiptFile
 if(Test-Path -LiteralPath $receipt -PathType Leaf){
  try{
   Assert-PlainPath $receipt
   $stored=ConvertFrom-Json -InputObject ([IO.File]::ReadAllText($receipt))
   if($stored.schema -eq 1 -and $stored.file -eq $binaryName -and $stored.sha256 -eq $hash){
    [IO.File]::Copy($receipt,(Join-Path $stage $receiptFile))
   }
  }catch{Write-Warning 'La copia portátil no pudo adjuntar un recibo de compilación válido.'}
 }
 $marker=[ordered]@{Version=1;PreviousRoot=$origin;PreviousRoots=@(
   (@($sourcePath)+$priorRoots) | Where-Object {$_ -ne $origin} | Select-Object -Unique)}
 [IO.File]::WriteAllText((Join-Path $stage $markerFile),(ConvertTo-Json -InputObject $marker -Compress),[Text.UTF8Encoding]::new($false))
 [IO.Directory]::Move($stage,$targetPath)
 [pscustomobject]@{Path=$targetPath;Executable=(Join-Path $targetPath $binaryName);Sha256=$hash;AccountCache=[bool]$IncludeAccountCache;BundledGames=[bool]$IncludeBundledGames}
}catch{
 throw "No se publicó la copia portátil. Archivos preparados en $stage. $($_.Exception.Message)"
}
