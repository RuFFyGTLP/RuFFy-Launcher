
[CmdletBinding(DefaultParameterSetName='Preview')]
param(
 [Parameter(ParameterSetName='Preview')][switch]$ScanOnly,
 [Parameter(Mandatory,ParameterSetName='Apply')][switch]$Apply,
 [Parameter(ParameterSetName='Apply')][string[]]$IncludeId,
 [Parameter(ParameterSetName='Apply')][string]$SelectionJson,
 [Parameter(ParameterSetName='Apply')][string]$SelectionFile,
 [Parameter(ParameterSetName='Apply')][string]$ExpectedPlan,
 [Parameter(Mandatory,ParameterSetName='Restore')][switch]$RestoreLast,
 [string]$SteamRoot,
 [string[]]$SteamLibrary,
 [string]$SteamLibraryFile,
 [string]$ResultFile,
 [Parameter(ParameterSetName='Preview')][string]$ProgressFile,
 [switch]$Json
)
$ErrorActionPreference='Stop'
$homePath=$PSScriptRoot
$base=Join-Path $homePath 'Catalogo-base.json'
$out=Join-Path $homePath 'Catalogo.json'
$utf8=[Text.UTF8Encoding]::new($true)
$changes=[Collections.Generic.List[object]]::new()
$list= [Collections.Generic.List[object]]::new()
$observations=[Collections.Generic.List[string]]::new()
$ids=[Collections.Generic.Dictionary[string,int]]::new([StringComparer]::OrdinalIgnoreCase)

function Get-Hash([string]$value){
 $sha=[Security.Cryptography.SHA256]::Create()
 try{[Convert]::ToBase64String($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($value)))}
 finally{$sha.Dispose()}
}
function Read-StringArray([string]$text,[string]$argument){
 if(!$text.TrimStart().StartsWith('[')){throw "$argument debe contener una lista JSON."}
 foreach($value in (ConvertFrom-Json -InputObject $text)){
  if($value -isnot [string] -or !$value.Trim()){throw "$argument contiene un valor no válido."}
  $value
 }
}
function Read-Catalog([string]$text){
 if(!$text.TrimStart().StartsWith('[')){throw 'El catálogo debe ser una lista JSON.'}
 $seen=[Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
 foreach($entry in (ConvertFrom-Json -InputObject $text)){
  if($entry.id -isnot [string] -or !$entry.id.Trim() -or !$seen.Add($entry.id) -or
     $entry.title -isnot [string] -or !$entry.title.Trim()){
   throw 'El catálogo contiene una ficha sin identificador válido o con un identificador repetido.'
  }
  $entry
 }
}
function Save-Catalog([byte[]]$content,[string]$expectedSource){
 $temp=Join-Path $homePath ('Catalogo.'+[guid]::NewGuid().ToString('N')+'.tmp')
 try{
  [IO.File]::WriteAllBytes($temp,$content)
  $exists=[IO.File]::Exists($out)
  $actualSource=if($exists){'catalog:'+ (Get-Hash ([IO.File]::ReadAllText($out)))}else{'missing'}
  if($actualSource -cne $expectedSource){throw 'El catálogo cambió durante el escaneo. Vuelve a revisar la previsualización.'}
  if($exists){
   $name='Catalogo.backup-{0}-{1}.json' -f [DateTime]::UtcNow.ToString('yyyyMMddTHHmmssfffffffZ'),[guid]::NewGuid().ToString('N')
   $backup=Join-Path $homePath $name
   [IO.File]::Replace($temp,$out,$backup)
   return $name
  }
  [IO.File]::Move($temp,$out)
  return $null
 }finally{
  if([IO.File]::Exists($temp)){[IO.File]::Delete($temp)}
 }
}
function Write-Result($report){
 if($resultStream){
  $bytes=[Text.Encoding]::UTF8.GetBytes((ConvertTo-Json -InputObject $report -Depth 20 -Compress))
  $resultStream.Write($bytes,0,$bytes.Length)
  return
 }
 if($Json){ConvertTo-Json -InputObject $report -Depth 20 -Compress;return}
 foreach($change in $report.changes){
  "{0}: {1} ({2})" -f $change.type,$change.title,$change.id
  if($change.type -eq 'repair'){"  $($change.before.required -join ', ') -> $($change.after.required -join ', ')"}
 }
 $report.observations
 $report.message
 if($report.backup){"Copia anterior: $($report.backup)"}
}
function Write-ScanProgress([string]$phase,[int]$completed) {
 if(!$ProgressFile){return}
 $temp=$ProgressFile+'.'+[guid]::NewGuid().ToString('N')+'.tmp'
 try {
  $progress=ConvertTo-Json -InputObject ([ordered]@{
    phase=$phase;completed=$completed;total=3;proposals=$changes.Count
  }) -Compress
  [IO.File]::WriteAllText($temp,$progress,[Text.UTF8Encoding]::new($false))
  [IO.File]::Replace($temp,$ProgressFile,[NullString]::Value)
 } catch [IO.IOException] {
 } finally {if([IO.File]::Exists($temp)){[IO.File]::Delete($temp)}}
}

# Tanto el escaneo como la restauración leen un único catálogo bajo el mismo bloqueo.
$lockKey=(Get-Hash ([IO.Path]::GetFullPath($out).ToUpperInvariant())).Replace('/','_').Replace('+','-')
$mutex=[Threading.Mutex]::new($false,"Local\RuFFy.Arcade.Catalog.$lockKey")
$locked=$false
$resultStream=$null
try {
 if($ResultFile){$resultStream=[IO.File]::Open($ResultFile,[IO.FileMode]::CreateNew,[IO.FileAccess]::Write,[IO.FileShare]::Read)}
 if($ProgressFile){
  $ProgressFile=[IO.Path]::GetFullPath($ProgressFile)
  $marker=[IO.File]::Open($ProgressFile,[IO.FileMode]::CreateNew,[IO.FileAccess]::Write,[IO.FileShare]::Read)
  $marker.Dispose()
  Write-ScanProgress 'preparing' 0
 }
 try{$locked=$mutex.WaitOne([TimeSpan]::FromSeconds(15))}
 catch [Threading.AbandonedMutexException]{$locked=$true}
 if(!$locked){throw 'Hay otro escaneo o restauración en curso.'}
 $exists=[IO.File]::Exists($out)
 $source=if($exists){[IO.File]::ReadAllText($out)}elseif(!$RestoreLast){[IO.File]::ReadAllText($base)}
 $sourceStamp=if($exists){'catalog:'+ (Get-Hash $source)}else{'missing'}
 if($RestoreLast){
  $previous=$null
  $skipped=[Collections.Generic.List[string]]::new()
  foreach($candidate in (Get-ChildItem -LiteralPath $homePath -File -Filter 'Catalogo.backup-*.json' | Sort-Object Name -Descending)){
   try {
    $bytes=[IO.File]::ReadAllBytes($candidate.FullName)
    $reader=[IO.StreamReader]::new([IO.MemoryStream]::new($bytes),[Text.Encoding]::UTF8,$true)
    try { $restored=@(Read-Catalog ($reader.ReadToEnd())) } finally { $reader.Dispose() }
    if(!$restored.Count){throw 'Catálogo vacío.'}
    $previous=$candidate
    break
   } catch { $skipped.Add("Copia ilegible: $($candidate.Name)") }
  }
  if(!$previous){throw 'No existe una copia anterior legible del catálogo.'}
  $backup=Save-Catalog $bytes $sourceStamp
  Write-Result ([ordered]@{mode='restore';catalogCount=$restored.Count;changes=@();observations=$skipped.ToArray();backup=$backup;restoredFrom=$previous.Name;message="Catálogo restaurado desde $($previous.Name)."})
  return
 }
 foreach($entry in (Read-Catalog $source)){$ids.Add($entry.id,$list.Count);$list.Add($entry)}
 $originalCount=$list.Count

function Note($line){$observations.Add($line)}
function AddEntry($id,$title,$engine,$exe,$arguments,$requirements,$shared,$note){
 if($ids.ContainsKey($id)){Note "Se conserva la ficha existente: $id";return}
 $entry=[ordered]@{id=$id;title=$title;system='PC';engine=$engine;exe=$exe;args=@($arguments);required=@($requirements);shared=$shared;note=$note}
 $ids.Add($id,$list.Count)
 $list.Add($entry)
 $changes.Add([ordered]@{id=$id;title=$title;type='add';before=$null;after=$entry})
}
function Get-AcfValue($text,$key){
 $m=[Regex]::Match($text,'(?m)^\s*"'+[Regex]::Escape($key)+'"\s+"((?:\\.|[^"\\])*)"\s*$')
 if($m.Success){ return $m.Groups[1].Value.Replace('\\','\').Replace('\"','"') }; return ''
}
function Get-ExistingAbsolutePath([string]$path,[string]$type){
 if($path -notmatch '^(?:[A-Za-z]:[\\/]|\\\\[^\\]+\\[^\\]+)'){return}
 try{
  $fullPath=[IO.Path]::GetFullPath($path)
  if(Test-Path -LiteralPath $fullPath -PathType $type){$fullPath}
 }catch{Note "Ruta inaccesible: $path"}
}
Write-ScanProgress 'steam' 0
$steamCandidates=if($SteamRoot){@($SteamRoot)}else{
 foreach($registry in @('HKCU:\Software\Valve\Steam','HKLM:\SOFTWARE\WOW6432Node\Valve\Steam','HKLM:\SOFTWARE\Valve\Steam')){
  $properties=Get-ItemProperty -LiteralPath $registry -ErrorAction SilentlyContinue
  $properties.SteamPath
  $properties.InstallPath
 }
 $programFiles=[Environment]::GetFolderPath('ProgramFilesX86')
 if($programFiles){Join-Path $programFiles 'Steam'}
}
$steam=$steamCandidates | ForEach-Object {
 $dir=Get-ExistingAbsolutePath $_ 'Container'
 if($dir -and (Test-Path -LiteralPath (Join-Path $dir 'steam.exe') -PathType Leaf)){$dir}
} | Select-Object -First 1
if($SteamRoot -and !$steam){throw "No se encontró steam.exe en la carpeta indicada: $SteamRoot"}
$steamLibraries=[Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
if($SteamLibraryFile){$SteamLibrary+=@(Read-StringArray ([IO.File]::ReadAllText($SteamLibraryFile)) 'SteamLibraryFile')}
foreach($provided in $SteamLibrary){
 $libraryPath=Get-ExistingAbsolutePath $provided 'Container'
 if(!$libraryPath){Note "Biblioteca Steam no disponible: $provided";continue}
 $null=$steamLibraries.Add($libraryPath)
}
if($steam){
 $steamClient=Join-Path $steam 'steam.exe'
 $null=$steamLibraries.Add($steam)
 $vdf=Join-Path $steam 'steamapps\libraryfolders.vdf'
}else{Note 'Cliente Steam no localizado. Se conservan las rutas existentes.'}
if($steam -and (Test-Path -LiteralPath $vdf -PathType Leaf)){
 $raw=Get-Content -LiteralPath $vdf -Raw -Encoding UTF8
 foreach($m in [Regex]::Matches($raw,'(?im)^\s*"path"\s+"((?:\\.|[^"\\])*)"\s*$')){
  $path=$m.Groups[1].Value.Replace('\\','\')
  $libraryPath=Get-ExistingAbsolutePath $path 'Container'
  if($libraryPath){$null=$steamLibraries.Add($libraryPath)}else{Note "Biblioteca Steam no disponible: $path"}
 }
}
foreach($lib in ($steamLibraries|Sort-Object)){
 $apps=Join-Path $lib 'steamapps'
 foreach($file in @(Get-ChildItem -LiteralPath $apps -File -Filter 'appmanifest_*.acf' -ErrorAction SilentlyContinue)){
  if($file.Name -notmatch '^appmanifest_(\d+)\.acf$'){continue}
  $id=$Matches[1]
  try{$raw=Get-Content -LiteralPath $file.FullName -Raw -Encoding UTF8}
  catch{Note "No se pudo leer el manifiesto Steam: $($file.FullName)";continue}
  if((Get-AcfValue $raw 'appid') -ne $id){Note "Manifest Steam incoherente: $id";continue}
  $title=Get-AcfValue $raw 'name';$dir=Get-AcfValue $raw 'installdir'
  if(!$title -or !$dir -or $dir -match '[\\/:*?"<>|]' -or $dir -in @('.','..')){Note "Datos Steam inválidos: $id";continue}
  $installed=Join-Path (Join-Path $apps 'common') $dir
  if(!(Test-Path -LiteralPath $installed -PathType Container)){Note "Steam sin carpeta de instalación: $title ($id)";continue}
  if(!(Get-ChildItem -LiteralPath $installed -Force -ErrorAction SilentlyContinue|Select-Object -First 1)){Note "Carpeta sin contenido verificable: $title ($id)";continue}
  $flags=0
  if(![int]::TryParse((Get-AcfValue $raw 'StateFlags'),[ref]$flags)){Note "Estado Steam ilegible: $title ($id)";continue}
  $engine='Steam';$msg='Instalación local confirmada por Steam. El cliente gestiona el arranque.'
  if(($flags -band 4) -eq 0 -or ($flags -band 2) -ne 0){
   $engine='Steam (requiere actualización)';$msg='Hay archivos instalados. Steam marca que el juego requiere actualización o validación; no se ha iniciado.'
  }
  Note "Candidato Steam: $title ($id), StateFlags=$flags"
  if(!$steam){continue}
  $existing=@($list|Where-Object {
   $_.exe -and [IO.Path]::GetFileName($_.exe) -ieq 'steam.exe' -and
   $_.args.Count -eq 2 -and $_.args[0] -eq '-applaunch' -and $_.args[1] -eq $id
  })
  if(!$existing.Count){
   AddEntry "steam-$id" $title $engine $steamClient @('-applaunch',$id) @($file.FullName) $true $msg
   continue
  }
  foreach($entry in $existing){
   $clientMissing=!(Test-Path -LiteralPath $entry.exe -PathType Leaf)
   $manifestMissing=$entry.required.Count -eq 1 -and
    [IO.Path]::GetFileName($entry.required[0]) -ieq $file.Name -and
    !(Test-Path -LiteralPath $entry.required[0] -PathType Leaf)
   if(!$clientMissing -and !$manifestMissing){continue}
   $updated=[ordered]@{}
   foreach($property in $entry.PSObject.Properties){$updated[$property.Name]=$property.Value}
   if($clientMissing){$updated['exe']=$steamClient}
   if($manifestMissing){$updated['required']=@($file.FullName)}
   $list[$ids[$entry.id]]=[pscustomobject]$updated
   $changes.Add([ordered]@{id=$entry.id;title=$entry.title;type='repair';before=$entry;after=$updated})
  }
 }
}
Write-ScanProgress 'xbox' 1
try {
 $startApps=@(Get-StartApps -ErrorAction Stop)
 $explorer=Join-Path $env:windir 'explorer.exe'
 $allow=@{'Microsoft.OriandtheBlindForestDefinitiveEdition_8wekyb3d8bbwe!App'='Ori and the Blind Forest: Definitive Edition'}
 foreach($app in $startApps){
  if(!$allow.ContainsKey($app.AppID)){continue}
  AddEntry 'ms-ori-definitive' $allow[$app.AppID] 'Microsoft Store' $explorer @("shell:AppsFolder\$($app.AppID)") @() $true 'Acceso de juego registrado en Inicio. No se ha arrancado.'
  Note "Registro Microsoft Store: $($app.AppID)"
 }
 $gta=@($startApps |Where-Object {$_.AppID -ieq 'C:\XboxGames\Grand Theft Auto VI\AmericasLauncher.exe' -and $_.Name -eq 'Grand Theft Auto VI'})
 if($gta.Count -gt 0 -and (Test-Path -LiteralPath $gta[0].AppID -PathType Leaf)){
  AddEntry 'gta-vi-local' 'Grand Theft Auto VI' 'Ejecutable local (Inicio)' $gta[0].AppID @() @() $false 'Entrada registrada en Inicio y ejecutable local. La carpeta se llama XboxGames, pero no se clasifica como Store.'
  Note 'GTA VI: acceso local de Inicio verificado; no se supone inscripción en Xbox.'
 }
 foreach($entry in $list){
  if($entry.id -in 'ori','mini'){
   $appId=$entry.args[0].Substring('shell:AppsFolder\'.Length)
   if(!(@($startApps|Where-Object AppID -EQ $appId).Count)){Note "Registro no visible para ruta existente: $($entry.id)"}
  }
 }
} catch {Note "No se pudo consultar Inicio: $($_.Exception.Message)"}
Write-ScanProgress 'epic' 2
$epManifest=Join-Path $env:ProgramData 'Epic\EpicGamesLauncher\Data\Manifests'
foreach($file in @(Get-ChildItem -LiteralPath $epManifest -File -Filter '*.item' -ErrorAction SilentlyContinue)){
 try {
  $m=Get-Content -LiteralPath $file.FullName -Raw -Encoding UTF8|ConvertFrom-Json
  if(!$m.bIsApplication -or !$m.bIsExecutable -or $m.bIsIncompleteInstall){continue}
  $location=Get-ExistingAbsolutePath $m.InstallLocation 'Container'
  if(!$location -or !$m.LaunchExecutable -or $m.LaunchExecutable -match '[:*?<>|]' -or [IO.Path]::IsPathRooted($m.LaunchExecutable) -or $m.LaunchExecutable -match '(^|[\\/])\.\.([\\/]|$)'){continue}
  $f=Join-Path $location $m.LaunchExecutable
  if(Test-Path -LiteralPath $f -PathType Leaf){Note "Instalación Epic: $($m.DisplayName). No se activa una ruta Epic hasta verificar el protocolo de arranque."}
 }catch{Note "No se pudo validar un manifiesto de Epic: $($file.Name)"}
}
$plan=Get-Hash ($sourceStamp+(ConvertTo-Json -InputObject $changes.ToArray() -Depth 20 -Compress))
if(!$Apply){
 Write-ScanProgress 'finished' 3
 Write-Result ([ordered]@{
  mode='preview';plan=$plan;catalogCount=$originalCount;changes=$changes.ToArray();observations=$observations.ToArray()
  backup=$null;message="Previsualización: $($changes.Count) cambios propuestos. Catálogo sin modificar."
 })
 return
}
if($ExpectedPlan -and $ExpectedPlan -cne $plan){throw 'La previsualización ya no coincide con el escaneo actual. Vuelve a revisar los cambios.'}
$selectionArguments=@('IncludeId','SelectionJson','SelectionFile' | Where-Object {$PSBoundParameters.ContainsKey($_)})
if($selectionArguments.Count -gt 1){throw 'Usa únicamente IncludeId, SelectionJson o SelectionFile.'}
if($PSBoundParameters.ContainsKey('SelectionFile')){$SelectionJson=[IO.File]::ReadAllText($SelectionFile)}
if($selectionArguments -contains 'SelectionJson' -or $selectionArguments -contains 'SelectionFile'){
 $IncludeId=@(Read-StringArray $SelectionJson $selectionArguments[0])
}
$selectIds=$selectionArguments.Count -gt 0
$selected=if($selectIds){
 foreach($id in $IncludeId){
  if($id -notin $changes.id){throw "El cambio seleccionado ya no existe: $id"}
 }
 $changes | Where-Object {$_.id -in $IncludeId}
}else{$changes}
$selected=@($selected | Where-Object {$_})
$backup=$null
if($selected.Count -or (!$exists -and !$selectIds)){
 $catalog=[Collections.Generic.List[object]]::new()
 foreach($original in (Read-Catalog $source)){
  $repair=$selected | Where-Object {$_.type -eq 'repair' -and $_.id -eq $original.id}
  if($repair){$catalog.Add($repair.after)}else{$catalog.Add($original)}
 }
 foreach($addition in $selected | Where-Object {$_.type -eq 'add'}){$catalog.Add($addition.after)}
 $content=ConvertTo-Json -InputObject $catalog.ToArray() -Depth 20
 $backup=Save-Catalog ($utf8.GetPreamble() + $utf8.GetBytes($content)) $sourceStamp
 $count=$catalog.Count
}else{$count=@(Read-Catalog $source).Count}
Write-Result ([ordered]@{
 mode='apply';plan=$plan;catalogCount=$count;changes=$selected;observations=$observations.ToArray()
 backup=$backup;message="Cambios aplicados: $($selected.Count). Entradas: $count."
})
} finally {
 if($locked){$mutex.ReleaseMutex()}
 $mutex.Dispose()
 if($resultStream){$resultStream.Dispose()}
}
