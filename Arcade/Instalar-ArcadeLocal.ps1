[CmdletBinding(DefaultParameterSetName='Install')]
param(
 [Parameter(Mandatory,ParameterSetName='Install')][switch]$Install,
 [Parameter(Mandatory,ParameterSetName='Update')][switch]$Update,
 [Parameter(Mandatory,ParameterSetName='Uninstall')][switch]$Uninstall,
 [Parameter(Mandatory,ParameterSetName='Restore')][switch]$Restore,
 [Parameter(Mandatory)][string]$Destination,
 [Parameter(ParameterSetName='Install')][string]$Source=$PSScriptRoot,
 [Parameter(ParameterSetName='Install')][string]$ShortcutRoot=[Environment]::GetFolderPath([Environment+SpecialFolder]::Programs),
 [Parameter(Mandatory,ParameterSetName='Update')][string]$PackagePath
)

$ErrorActionPreference='Stop'
$root=$ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Destination).TrimEnd('\')
$binary=Join-Path $root 'RuFFy Arcade.exe'
$marker=Join-Path $root 'Instalacion-local.json'
$utf8=[Text.UTF8Encoding]::new($false)
$algorithm=[Security.Cryptography.SHA256]::Create()
try{$lockId=[BitConverter]::ToString($algorithm.ComputeHash([Text.Encoding]::UTF8.GetBytes([IO.Path]::GetFullPath($binary).ToUpperInvariant()))).Replace('-','')}
finally{$algorithm.Dispose()}
$mutex=[Threading.Mutex]::new($false,"Local\RuFFy.Arcade.Release.$lockId")
$locked=$false

function Assert-PlainPath([string]$path){
 for($item=$path;$item;$item=[IO.Path]::GetDirectoryName($item)){
  if([IO.File]::GetAttributes($item) -band [IO.FileAttributes]::ReparsePoint){
   throw "Existe un enlace o punto de reanálisis: $item"
  }
 }
}

function Set-Marker($state){
 $temporary=Join-Path $root ('.instalacion-'+[guid]::NewGuid().ToString('N'))
 try{
  [IO.File]::WriteAllText($temporary,(ConvertTo-Json -InputObject $state -Compress),$utf8)
  if([IO.File]::Exists($marker)){[IO.File]::Replace($temporary,$marker,[NullString]::Value)}
  else{[IO.File]::Move($temporary,$marker)}
 }finally{
  if([IO.File]::Exists($temporary)){[IO.File]::Delete($temporary)}
 }
}

function Get-Marker{
 if(!(Test-Path -LiteralPath $marker -PathType Leaf)){throw 'La carpeta elegida no pertenece al instalador opcional de Arcade.'}
 Assert-PlainPath $marker
 $state=ConvertFrom-Json -InputObject ([IO.File]::ReadAllText($marker))
 if($state.Version -ne 1 -or $state.Root -ne $root -or !$state.Shortcut -or
    [IO.Path]::GetFileName($state.Shortcut) -ne 'RuFFy Arcade.lnk' -or
    ($state.SuspendedBinary -and $state.SuspendedBinary -notmatch '^RuFFy Arcade\.desinstalado-[a-f0-9]{32}\.exe$')){
  throw 'El marcador de instalación no coincide con esta carpeta.'
 }
 $state
}

function Assert-Shortcut([string]$path){
 if(!(Test-Path -LiteralPath $path)){return}
 Assert-PlainPath $path
 $document=$shell.CreateShortcut($path)
 if(![String]::Equals($document.TargetPath,$binary,[StringComparison]::OrdinalIgnoreCase)){
  throw 'Ya hay un acceso de RuFFy Arcade que apunta a otro destino.'
 }
}

function Set-Shortcut([string]$path){
 Assert-Shortcut $path
 if(Test-Path -LiteralPath $path){return}
 $link=$shell.CreateShortcut($path)
 $link.TargetPath=$binary
 $link.WorkingDirectory=$root
 $link.Description='Abrir RuFFy Arcade'
 $link.IconLocation=$binary+',0'
 $link.Save()
 Assert-Shortcut $path
}

try{
 try{$locked=$mutex.WaitOne([TimeSpan]::FromSeconds(15))}
 catch [Threading.AbandonedMutexException]{$locked=$true}
 if(!$locked){throw 'Ya hay una operación sobre esta instalación.'}
 $shell=New-Object -ComObject WScript.Shell
 if($Install){
  if(Test-Path -LiteralPath $root){
   if(Test-Path -LiteralPath $marker -PathType Leaf){
    $instance=Get-Marker
    throw "Arcade ya está registrado en $root. Usa -Update o -Restore según su estado."
   }
   throw 'Elige una carpeta nueva. El instalador conserva otras instalaciones.'
  }
  $shortcutDirectory=(Resolve-Path -LiteralPath $ShortcutRoot).ProviderPath
  Assert-PlainPath $shortcutDirectory
  $shortcut=Join-Path $shortcutDirectory 'RuFFy Arcade.lnk'
  Assert-Shortcut $shortcut
  $prepare=Join-Path $PSScriptRoot 'Preparar-ArcadePortatil.ps1'
  $copy=& $prepare -Destination $root -Source $Source
  $state=[pscustomobject]@{Version=1;Root=$root;Shortcut=$shortcut;SuspendedBinary=$null;SuspendedHash=$null}
  Set-Marker $state
  Set-Shortcut $shortcut
  [pscustomobject]@{Mode='install';Path=$root;Shortcut=$shortcut;Sha256=$copy.Sha256}
  return
 }

 $state=Get-Marker
 if($Update){
  if($state.SuspendedBinary){throw 'Restaura la instalación antes de actualizarla.'}
  Assert-Shortcut $state.Shortcut
  $updateScript=Join-Path $root 'Compilar-Arcade.ps1'
  Assert-PlainPath $updateScript
  $result=& $updateScript -Install -PackagePath $PackagePath
  Set-Shortcut $state.Shortcut
  [pscustomobject]@{Mode='update';Path=$root;Result=$result}
  return
 }

 if($Uninstall){
  if($state.SuspendedBinary){throw 'Arcade ya está desinstalado y conserva sus datos.'}
  Assert-Shortcut $state.Shortcut
  Assert-PlainPath $binary
  if([Reflection.AssemblyName]::GetAssemblyName($binary).Name -ne 'RuFFy Arcade'){
   throw 'El ejecutable ya no corresponde a RuFFy Arcade.'
  }
  $state.SuspendedBinary='RuFFy Arcade.desinstalado-'+[guid]::NewGuid().ToString('N')+'.exe'
  $state.SuspendedHash=(Get-FileHash -LiteralPath $binary -Algorithm SHA256).Hash
  $holding=Join-Path $root $state.SuspendedBinary
  try{
   $guard=[IO.File]::Open($binary,[IO.FileMode]::Open,[IO.FileAccess]::Write,([IO.FileShare]::Read -bor [IO.FileShare]::Delete))
  }catch [IO.IOException]{throw 'Cierra RuFFy Arcade antes de desinstalar.'}
  try{
   [IO.File]::Move($binary,$holding)
   try{Set-Marker $state}
   catch{[IO.File]::Move($holding,$binary);throw}
  }finally{$guard.Dispose()}
  if(Test-Path -LiteralPath $state.Shortcut){[IO.File]::Delete($state.Shortcut)}
  [pscustomobject]@{Mode='uninstall';Path=$root;DataPreserved=$true;RollbackBinary=$holding}
  return
 }

 if(!$state.SuspendedBinary){throw 'No existe un ejecutable que restaurar.'}
 if(Test-Path -LiteralPath $binary){throw 'No se sobrescribió un ejecutable ya presente.'}
 Assert-Shortcut $state.Shortcut
 $holding=Join-Path $root $state.SuspendedBinary
 Assert-PlainPath $holding
 if((Get-FileHash -LiteralPath $holding -Algorithm SHA256).Hash -ne $state.SuspendedHash){
  throw 'La copia de reversión no conserva su huella.'
 }
 [IO.File]::Move($holding,$binary)
 try{
  $state.SuspendedBinary=$null
  $state.SuspendedHash=$null
  Set-Marker $state
 }catch{
  [IO.File]::Move($binary,$holding)
  throw
 }
 Set-Shortcut $state.Shortcut
 [pscustomobject]@{Mode='restore';Path=$root;DataPreserved=$true;Shortcut=$state.Shortcut}
}finally{
 if($locked){$mutex.ReleaseMutex()}
 $mutex.Dispose()
}
