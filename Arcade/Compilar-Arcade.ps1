[CmdletBinding(DefaultParameterSetName='Build')]
param(
 [Parameter(ParameterSetName='Build')][string]$StageRoot=(Join-Path ([IO.Path]::GetTempPath()) 'RuFFyArcade-Releases'),
 [Parameter(Mandatory,ParameterSetName='Install')][switch]$Install,
 [Parameter(Mandatory,ParameterSetName='Install')][string]$PackagePath,
 [Parameter(ParameterSetName='Install')][ValidatePattern('^[0-9A-Fa-f]{64}$')][string]$ExpectedSha256,
 [Parameter(Mandatory,ParameterSetName='Restore')][switch]$RestoreLast
)

$ErrorActionPreference='Stop'
$fileName='RuFFy Arcade.exe'
$assemblyName='RuFFy Arcade'
$target=Join-Path $PSScriptRoot $fileName
$sdkVersion='10.0.301'
$utf8=[Text.UTF8Encoding]::new($false)

function Get-Sha256([string]$path){
 (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash
}

function Get-Identity([string]$path){
 $assembly=[Reflection.AssemblyName]::GetAssemblyName($path)
 $version=[Diagnostics.FileVersionInfo]::GetVersionInfo($path)
 [ordered]@{
  assembly=$assembly.Name
  assemblyVersion=$assembly.Version.ToString()
  fileVersion=$version.FileVersion
  productVersion=$version.ProductVersion
 }
}

function Build-Package {
 $dotnet=(Get-Command dotnet.exe -CommandType Application).Source
 $source=Join-Path $PSScriptRoot 'Source'
 $projectName='RuFFy Arcade.csproj'
 $projectFile=Join-Path $source $projectName
 [xml]$project=[IO.File]::ReadAllText($projectFile)
 $version=[string]$project.Project.PropertyGroup.Version
 $framework=[string]$project.Project.PropertyGroup.TargetFramework
 if($version -notmatch '^\d+\.\d+\.\d+$' -or $framework -ne 'net481'){
  throw 'El proyecto debe declarar una versión numérica y el destino net481.'
 }
 $stamp=[DateTime]::UtcNow.ToString('yyyyMMddTHHmmssfffffffZ')
 $workspace=Join-Path ([IO.Path]::GetFullPath($StageRoot)) ('arcade-{0}-{1}' -f $stamp,[guid]::NewGuid().ToString('N'))
 $snapshot=Join-Path $workspace 'Source'
 $package=Join-Path $workspace 'Paquete'
 $build=Join-Path $workspace 'Binarios'
 $null=[IO.Directory]::CreateDirectory($snapshot)
 $null=[IO.Directory]::CreateDirectory($package)
 $sourceFiles=@(Get-ChildItem -LiteralPath $source -File | Where-Object {
  $_.Extension -in '.cs','.csproj','.manifest','.resx','.ico'
 } | Sort-Object Name)
 $sources=foreach($item in $sourceFiles){
  if($item.Attributes -band [IO.FileAttributes]::ReparsePoint){throw "Archivo fuente enlazado: $($item.Name)"}
  $copy=Join-Path $snapshot $item.Name
  [IO.File]::Copy($item.FullName,$copy)
  [ordered]@{file=$item.Name;sha256=(Get-Sha256 $copy)}
 }
 $globalConfig=Join-Path $workspace 'global.json'
 [IO.File]::WriteAllText($globalConfig,('{"sdk":{"version":"'+$sdkVersion+'","rollForward":"disable"}}'),$utf8)
 $nugetConfig=Join-Path $workspace 'NuGet.Config'
 [IO.File]::WriteAllText($nugetConfig,'<configuration><packageSources><clear /></packageSources></configuration>',$utf8)
 Push-Location $snapshot
 try{
  $actualSdk=(& $dotnet --version)
  if($LASTEXITCODE -ne 0 -or $actualSdk -ne $sdkVersion){
   throw "Hace falta el SDK de .NET $sdkVersion. Compilación preparada en $workspace."
  }
  $properties=@(
   '-p:AutomaticallyUseReferenceAssemblyPackages=false'
   '-p:Deterministic=true'
   '-p:ContinuousIntegrationBuild=true'
   '-p:DebugType=none'
   ('-p:PathMap={0}=/_/Source' -f $snapshot)
   ('-p:RestoreConfigFile={0}' -f $nugetConfig)
  )
  & $dotnet build $projectName -c Release -o $build @properties --nologo | Out-Host
  if($LASTEXITCODE -ne 0){throw "La compilación falló. Fuentes preparadas en $workspace."}
 }finally{Pop-Location}

 $built=Join-Path $build $fileName
 $identity=Get-Identity $built
 if($identity.assembly -ne $assemblyName -or $identity.assemblyVersion -ne "$version.0" -or $identity.fileVersion -ne "$version.0"){
  throw 'La versión del ejecutable no corresponde a la declarada en el proyecto.'
 }
 foreach($extra in (Get-ChildItem -LiteralPath $build -File | Where-Object Name -ne $fileName)){
  if($extra.Name -ne "$fileName.config"){throw "La versión requiere un archivo adicional: $($extra.Name)"}
  [xml]$config=[IO.File]::ReadAllText($extra.FullName)
  $startup=$config.SelectSingleNode('/configuration/startup/supportedRuntime')
  if(!$startup -or $startup.version -ne 'v4.0' -or $startup.sku -ne '.NETFramework,Version=v4.8.1' -or
     $config.SelectNodes('//*').Count -ne 3 -or $config.SelectNodes('//@*').Count -ne 2){
   throw 'La configuración generada contiene ajustes de ejecución adicionales.'
  }
 }
 $packagedBinary=Join-Path $package $fileName
 [IO.File]::Copy($built,$packagedBinary)
 $receipt=[ordered]@{
  schema=1
  file=$fileName
  identity=$identity
  builtUtc=[DateTimeOffset]::UtcNow.ToString('o',[Globalization.CultureInfo]::InvariantCulture)
  sha256=(Get-Sha256 $packagedBinary)
  sdk=$sdkVersion
  targetFramework=$framework
  sources=@($sources)
 }
 [IO.File]::WriteAllText((Join-Path $package 'Release.json'),(ConvertTo-Json -InputObject $receipt -Depth 6),$utf8)
 [pscustomobject]@{PackagePath=$package;Version=$version;Sha256=$receipt.sha256}
}

function Assert-FreeTarget {
 if([IO.File]::Exists($target)){
  $item=Get-Item -LiteralPath $target
  if($item.Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'El ejecutable activo es un enlace. Usa su ubicación real.'}
  $current=Get-Identity $target
  if($current.assembly -notin $assemblyName,'RuFFy Arcade Plataformas'){
   throw 'El archivo activo no pertenece a RuFFy Arcade.'
  }
 }
 foreach($process in (Get-Process -Name ([IO.Path]::GetFileNameWithoutExtension($target)) -ErrorAction SilentlyContinue)){
  try{
   $image=$process.Path
   if($process.HasExited){continue}
   if(!$image -or [IO.Path]::GetFullPath($image) -ieq [IO.Path]::GetFullPath($target)){
    throw "Cierra RuFFy Arcade antes de cambiar el ejecutable. PID $($process.Id)."
   }
  }finally{$process.Dispose()}
 }
}

function Set-ActiveBinary([string]$sourceBinary,[string]$expectedHash){
 Assert-FreeTarget
 $token=[guid]::NewGuid().ToString('N')
 $temporary=Join-Path $PSScriptRoot ("RuFFy Arcade.$token.tmp")
 $backup=$null
 try {
  [IO.File]::Copy($sourceBinary,$temporary)
  if((Get-Sha256 $temporary) -ne $expectedHash){throw 'La huella del archivo preparado no coincide.'}
  if([IO.File]::Exists($target)){
   $previousHash=Get-Sha256 $target
   if($previousHash -eq $expectedHash){
    return [pscustomobject]@{ActivePath=$target;Version=(Get-Identity $target).assemblyVersion;Sha256=$expectedHash;PreviousBinary=$null;Changed=$false}
   }
   $stamp=[DateTime]::UtcNow.ToString('yyyyMMddTHHmmssfffffffZ')
   $backup=Join-Path $PSScriptRoot ("RuFFy Arcade.backup-$stamp-$token-$previousHash.exe")
   Assert-FreeTarget
   # Windows deniega el acceso de escritura si la imagen está cargada, también desde otro enlace.
   # Mantener el handle abierto impide que la imagen se cargue entre la comprobación y el reemplazo.
   try{
    $guard=[IO.File]::Open($target,[IO.FileMode]::Open,[IO.FileAccess]::Write,([IO.FileShare]::Read -bor [IO.FileShare]::Delete))
   }catch [IO.IOException]{
    throw "Windows mantiene ocupado el ejecutable. Cierra la instancia en uso y repite la operación. $($_.Exception.Message)"
   }
   try{[IO.File]::Replace($temporary,$target,$backup)}
   finally{$guard.Dispose()}
   if((Get-Sha256 $backup) -ne $previousHash){throw "La copia anterior no coincide con el ejecutable observado: $backup"}
  }else{
   Assert-FreeTarget
   [IO.File]::Move($temporary,$target)
  }
  if((Get-Sha256 $target) -ne $expectedHash){throw 'La huella del ejecutable activo no coincide con la versión elegida.'}
  [pscustomobject]@{ActivePath=$target;Version=(Get-Identity $target).assemblyVersion;Sha256=$expectedHash;PreviousBinary=$backup;Changed=$true}
 }finally{
  if([IO.File]::Exists($temporary)){[IO.File]::Delete($temporary)}
 }
}

function Write-ReleaseReceipt([string]$path,$receipt){
 $temporary=Join-Path ([IO.Path]::GetDirectoryName($path)) ('.recibo-'+[guid]::NewGuid().ToString('N'))
 try{
  [IO.File]::WriteAllText($temporary,(ConvertTo-Json -InputObject $receipt -Depth 6),$utf8)
  if([IO.File]::Exists($path)){[IO.File]::Replace($temporary,$path,[NullString]::Value)}
  else{[IO.File]::Move($temporary,$path)}
 }finally{
  if([IO.File]::Exists($temporary)){[IO.File]::Delete($temporary)}
 }
}

function Set-InstalledRelease([string]$installedHash,$receipt){
 try{
  $history=Join-Path $PSScriptRoot 'Recibos-version'
  $historical=Join-Path $history ($installedHash.ToUpperInvariant()+'.json')
  if($null -eq $receipt -and [IO.File]::Exists($historical)){
   $receipt=ConvertFrom-Json -InputObject ([IO.File]::ReadAllText($historical))
  }
  if($null -ne $receipt -and $receipt.sha256 -eq $installedHash){
   [void][IO.Directory]::CreateDirectory($history)
   Write-ReleaseReceipt $historical $receipt
   Write-ReleaseReceipt (Join-Path $PSScriptRoot 'Version-instalada.json') $receipt
  }
 }catch{
  Write-Warning "El ejecutable está activo, pero no se pudo actualizar su recibo de compilación. $($_.Exception.Message)"
 }
}

if($PSCmdlet.ParameterSetName -eq 'Build'){
 Build-Package
 return
}
$sha=[Security.Cryptography.SHA256]::Create()
try{
 $lockId=[BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes([IO.Path]::GetFullPath($target).ToUpperInvariant()))).Replace('-','')
}finally{$sha.Dispose()}
$mutex=[Threading.Mutex]::new($false,"Local\RuFFy.Arcade.Release.$lockId")
$locked=$false
try{
 try{$locked=$mutex.WaitOne([TimeSpan]::FromSeconds(15))}
 catch [Threading.AbandonedMutexException]{$locked=$true}
 if(!$locked){throw 'Ya hay un cambio de versión en curso.'}
 if($RestoreLast){
  $previous=Get-ChildItem -LiteralPath $PSScriptRoot -File -Filter 'RuFFy Arcade.backup-*.exe' | Sort-Object Name -Descending | Select-Object -First 1
  if(!$previous){throw 'No existe una copia anterior del ejecutable.'}
  if($previous.BaseName -notmatch '-([0-9A-Fa-f]{64})$'){throw 'La copia anterior carece de huella verificable.'}
  $previousHash=$Matches[1]
  $identity=Get-Identity $previous.FullName
  if($identity.assembly -notin $assemblyName,'RuFFy Arcade Plataformas'){throw 'La copia anterior no pertenece a RuFFy Arcade.'}
  $result=Set-ActiveBinary $previous.FullName $previousHash
  Set-InstalledRelease $result.Sha256 $null
  $result
  return
 }
 $packageDirectory=(Resolve-Path -LiteralPath $PackagePath).ProviderPath
 $receipt=ConvertFrom-Json -InputObject ([IO.File]::ReadAllText((Join-Path $packageDirectory 'Release.json')))
 if($receipt.schema -ne 1 -or $receipt.file -ne $fileName -or $receipt.sha256 -notmatch '^[0-9A-Fa-f]{64}$'){
  throw 'El recibo del paquete no es válido.'
 }
 if($ExpectedSha256 -and $receipt.sha256 -ne $ExpectedSha256){throw 'El recibo no coincide con la huella solicitada.'}
 $candidate=Join-Path $packageDirectory $fileName
 $identity=Get-Identity $candidate
 if($identity.assembly -ne $assemblyName -or $receipt.identity.assembly -ne $assemblyName -or $identity.assemblyVersion -eq '0.0.0.0' -or
    $receipt.identity.assemblyVersion -ne $identity.assemblyVersion -or
    $receipt.identity.fileVersion -ne $identity.fileVersion -or
    $receipt.identity.productVersion -ne $identity.productVersion){
  throw 'La identidad o versión del paquete no coincide con el ejecutable.'
 }
 $result=Set-ActiveBinary $candidate $receipt.sha256
 Set-InstalledRelease $result.Sha256 $receipt
 $result
}finally{
 if($locked){$mutex.ReleaseMutex()}
 $mutex.Dispose()
}
