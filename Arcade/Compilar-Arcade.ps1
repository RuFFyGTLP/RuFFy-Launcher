[CmdletBinding(DefaultParameterSetName='Build')]
param(
 [Parameter(ParameterSetName='Build')][string]$StageRoot=(Join-Path ([IO.Path]::GetTempPath()) 'RuFFyArcade-Releases'),
 [Parameter(ParameterSetName='Build')][string]$ReleaseNotesFile,
 [Parameter(Mandatory,ParameterSetName='Install')][switch]$Install,
 [Parameter(Mandatory,ParameterSetName='Inspect')][switch]$Inspect,
 [Parameter(Mandatory,ParameterSetName='Install')]
 [Parameter(Mandatory,ParameterSetName='Inspect')][string]$PackagePath,
 [Parameter(ParameterSetName='Install')]
 [Parameter(ParameterSetName='Inspect')][ValidatePattern('^[0-9A-Fa-f]{64}$')][string]$ExpectedSha256,
 [Parameter(ParameterSetName='Install')]
 [Parameter(ParameterSetName='Inspect')][ValidatePattern('^[0-9A-Fa-f]{64}$')][string]$ExpectedReceiptSha256,
 [Parameter(ParameterSetName='Install')][ValidatePattern('^[0-9A-Fa-f]{64}$')][string]$ExpectedMigrationPlan,
 [Parameter(ParameterSetName='Install')]
 [Parameter(ParameterSetName='Inspect')][string]$TrustFile,
 [Parameter(ParameterSetName='Inspect')][switch]$Json,
 [Parameter(ParameterSetName='Install')][int]$WaitForProcessId,
 [Parameter(ParameterSetName='Install')][switch]$WriteUpdateResult,
 [Parameter(ParameterSetName='Install')][switch]$RestartArcade,
 [Parameter(Mandatory,ParameterSetName='Restore')][switch]$RestoreLast,
 [Parameter(Mandatory,ParameterSetName='Recover')][switch]$RecoverMigration
)

$ErrorActionPreference='Stop'
$fileName='RuFFy Arcade.exe'
$assemblyName='RuFFy Arcade'
$target=Join-Path $PSScriptRoot $fileName
$sdkVersion='10.0.301'
$utf8=[Text.UTF8Encoding]::new($false)
$configurationSchema=2

function Get-Sha256([string]$path){
 $algorithm=[Security.Cryptography.SHA256]::Create()
 try{
  $stream=[IO.File]::OpenRead($path)
  try{[BitConverter]::ToString($algorithm.ComputeHash($stream)).Replace('-','')}
  finally{$stream.Dispose()}
 }finally{$algorithm.Dispose()}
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
 $notes=if($ReleaseNotesFile){
  $notesPath=(Resolve-Path -LiteralPath $ReleaseNotesFile).ProviderPath
  if((Get-Item -LiteralPath $notesPath).Length -gt 16384){throw 'Las notas del paquete superan 16 KiB.'}
  [IO.File]::ReadAllText($notesPath)
 }else{$null}
 $receipt=[ordered]@{
  schema=1
  file=$fileName
  identity=$identity
  builtUtc=[DateTimeOffset]::UtcNow.ToString('o',[Globalization.CultureInfo]::InvariantCulture)
  configurationSchema=$configurationSchema
  notes=$notes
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
   Get-ChildItem -LiteralPath $PSScriptRoot -File -Filter 'RuFFy Arcade.backup-*.exe' |
    Sort-Object Name -Descending |
    Select-Object -Skip 5 |
    ForEach-Object { Remove-Item -LiteralPath $_.FullName -Force -ErrorAction SilentlyContinue }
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
  Write-DurableBytes $temporary ($utf8.GetBytes((ConvertTo-Json -InputObject $receipt -Depth 6)))
  if([IO.File]::Exists($path)){[IO.File]::Replace($temporary,$path,[NullString]::Value)}
  else{[IO.File]::Move($temporary,$path)}
 }finally{
  if([IO.File]::Exists($temporary)){[IO.File]::Delete($temporary)}
 }
}

function Write-DurableBytes([string]$path,[byte[]]$data){
 $handle=[IO.File]::Open($path,[IO.FileMode]::CreateNew,[IO.FileAccess]::Write,[IO.FileShare]::None)
 try{$handle.Write($data,0,$data.Length);$handle.Flush($true)}finally{$handle.Dispose()}
}

function Get-BytesHash([byte[]]$data){
 $algorithm=[Security.Cryptography.SHA256]::Create()
 try{[BitConverter]::ToString($algorithm.ComputeHash($data)).Replace('-','')}
 finally{$algorithm.Dispose()}
}

function Assert-MigrationFile([string]$path){
 if([IO.File]::Exists($path) -and ((Get-Item -LiteralPath $path).Attributes -band [IO.FileAttributes]::ReparsePoint)){
  throw "La migración encontró un archivo enlazado: $path"
 }
 if([IO.Directory]::Exists($path)){throw "Se esperaba un archivo de configuración: $path"}
}

$migrationStore=Join-Path $PSScriptRoot 'Migraciones-configuracion'
$journal=Join-Path $migrationStore 'Pendiente.json'
$schemaFile='Esquema-configuracion.json'
$migrationFiles=@('Preferencias.txt','Favoritos.txt',$schemaFile)

function Get-MigrationPlan([int]$requested){
 $schemaPath=Join-Path $PSScriptRoot $schemaFile
 Assert-MigrationFile $schemaPath
 $current=0
 if([IO.File]::Exists($schemaPath)){
  $stored=ConvertFrom-Json -InputObject ([IO.File]::ReadAllText($schemaPath))
  if(!$stored -or $stored.schema -notin 1,2){throw 'El esquema de la configuración instalada no se reconoce.'}
  $current=[int]$stored.schema
 }
 if($requested -le $current){
  return [pscustomobject]@{From=$current;To=$current;Files=@();Changes=@()}
 }
 $pending=[Collections.Generic.List[object]]::new()
 $descriptions=[Collections.Generic.List[string]]::new()
 if($current -lt 1 -and $requested -ge 1){
  $name='Preferencias.txt'
  $path=Join-Path $PSScriptRoot $name
  Assert-MigrationFile $path
  if([IO.File]::Exists($path)){
   $previous=[IO.File]::ReadAllText($path)
   $value=$previous.Trim().ToLowerInvariant()
   if($value -in 'todos','instalados'){
    $pending.Add([pscustomobject]@{Name=$name;Before=(Get-Sha256 $path);Data=$utf8.GetBytes("inicio=$value"+[Environment]::NewLine)})
    $descriptions.Add('Adapta la vista de inicio antigua a una preferencia con clave.')
   }
  }
 }
 if($current -lt 2 -and $requested -ge 2){
  $name='Favoritos.txt'
  $path=Join-Path $PSScriptRoot $name
  Assert-MigrationFile $path
  if([IO.File]::Exists($path)){
   $seen=[Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
   $values=@([IO.File]::ReadAllLines($path) | ForEach-Object {$_.Trim()} | Where-Object {$_ -and $seen.Add($_)})
   $text=if($values.Count){[String]::Join([Environment]::NewLine,$values)+[Environment]::NewLine}else{''}
   $desired=$utf8.GetBytes($text)
   $hash=Get-Sha256 $path
   if((Get-BytesHash $desired) -ne $hash){
    $pending.Add([pscustomobject]@{Name=$name;Before=$hash;Data=$desired})
    $descriptions.Add('Conserva todos los identificadores de favoritos y elimina líneas vacías o repetidas.')
   }
  }
 }
 $schemaBefore=if([IO.File]::Exists($schemaPath)){Get-Sha256 $schemaPath}else{$null}
 $schemaBytes=$utf8.GetBytes((ConvertTo-Json -InputObject @{schema=$requested} -Compress))
 $pending.Add([pscustomobject]@{Name=$schemaFile;Before=$schemaBefore;Data=$schemaBytes})
 $descriptions.Add("Registra el esquema local $requested.")
 [pscustomobject]@{From=$current;To=$requested;Files=@($pending.ToArray());Changes=@($descriptions.ToArray())}
}

function Get-ExistingHash([string]$path){
 Assert-MigrationFile $path
 if([IO.File]::Exists($path)){return Get-Sha256 $path}
 $null
}

function Get-MigrationPlanHash($plan){
 $files=foreach($file in $plan.Files){
  [ordered]@{Name=$file.Name;Before=$file.Before;After=(Get-BytesHash ([byte[]]$file.Data))}
 }
 $text=ConvertTo-Json -InputObject ([ordered]@{From=$plan.From;To=$plan.To;Files=@($files)}) -Depth 4 -Compress
 Get-BytesHash ($utf8.GetBytes($text))
}

function Start-ConfigurationMigration($plan,[string]$newBinaryHash){
 if(!$plan.Files.Count){return $false}
 [void][IO.Directory]::CreateDirectory($migrationStore)
 if((Get-Item -LiteralPath $migrationStore).Attributes -band [IO.FileAttributes]::ReparsePoint){
  throw 'La carpeta de migraciones es un enlace.'
 }
 $id=[guid]::NewGuid().ToString('N')
 $workspace=Join-Path $migrationStore $id
 [void][IO.Directory]::CreateDirectory($workspace)
 $records=foreach($file in $plan.Files){
  $path=Join-Path $PSScriptRoot $file.Name
  $actual=Get-ExistingHash $path
  if($actual -ne $file.Before){throw 'La configuración cambió desde la inspección de la migración.'}
  if($actual){
   $backup=Join-Path $workspace ($file.Name+'.anterior')
   Write-DurableBytes $backup ([IO.File]::ReadAllBytes($path))
   if((Get-Sha256 $backup) -ne $actual){throw 'No coincide la copia anterior de la migración.'}
  }
  Write-DurableBytes (Join-Path $workspace ($file.Name+'.nuevo')) ([byte[]]$file.Data)
  [ordered]@{Name=$file.Name;Before=$actual;After=(Get-BytesHash ([byte[]]$file.Data))}
 }
 $previousBinaryHash=Get-ExistingHash $target
 $state=[ordered]@{Version=1;Id=$id;BeforeBinary=$previousBinaryHash;AfterBinary=$newBinaryHash;Files=@($records)}
 Write-ReleaseReceipt $journal $state
 foreach($record in $records){
  $path=Join-Path $PSScriptRoot $record.Name
  $staged=Join-Path $workspace ($record.Name+'.nuevo')
  if((Get-ExistingHash $path) -ne $record.Before){throw 'La configuración cambió antes de aplicar la migración.'}
  if($record.Before){[IO.File]::Replace($staged,$path,[NullString]::Value)}
  else{[IO.File]::Move($staged,$path)}
  if((Get-ExistingHash $path) -ne $record.After){throw 'La migración no pudo verificar uno de sus archivos.'}
 }
 $true
}

function Reset-ConfigurationMigration {
 if(![IO.File]::Exists($journal)){return}
 if((Get-Item -LiteralPath $migrationStore).Attributes -band [IO.FileAttributes]::ReparsePoint){
  throw 'La carpeta de recuperación es un enlace.'
 }
 Assert-MigrationFile $journal
 $state=ConvertFrom-Json -InputObject ([IO.File]::ReadAllText($journal))
 if(!$state -or $state.Version -ne 1 -or $state.Id -notmatch '^[a-f0-9]{32}$' -or
    $state.AfterBinary -notmatch '^[0-9A-Fa-f]{64}$' -or
    ($state.BeforeBinary -and $state.BeforeBinary -notmatch '^[0-9A-Fa-f]{64}$')){
  throw 'El registro de recuperación de la migración es inválido.'
 }
 $workspace=Join-Path $migrationStore $state.Id
 if((Get-Item -LiteralPath $workspace).Attributes -band [IO.FileAttributes]::ReparsePoint){
  throw 'La copia de recuperación es un enlace.'
 }
 $binaryHash=Get-ExistingHash $target
 # If both hashes are equal, follow the explicit commit marker rather than infer a binary change.
 $commitFile=Join-Path $workspace 'Confirmada'
 $committed=if($state.BeforeBinary -eq $state.AfterBinary){[IO.File]::Exists($commitFile)}
  else{$binaryHash -eq $state.AfterBinary}
 if(!$committed -and $binaryHash -ne $state.BeforeBinary){
  throw 'El ejecutable cambió durante una migración. Se conservaron los datos y el registro para su revisión.'
 }
 $seen=[Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
 if(!$state.Files){throw 'El registro de migración carece de archivos.'}
 foreach($item in $state.Files){
  if($item.Name -cnotin $migrationFiles -or !$seen.Add($item.Name) -or $item.After -notmatch '^[0-9A-Fa-f]{64}$' -or
     ($item.Before -and $item.Before -notmatch '^[0-9A-Fa-f]{64}$')){throw 'El registro contiene archivos de migración inválidos.'}
  $path=Join-Path $PSScriptRoot $item.Name
  $actual=Get-ExistingHash $path
  if($committed -and $actual -ne $item.After){throw "La configuración cambió durante una migración confirmada: $($item.Name)."}
  if(!$committed -and $actual -ne $item.Before -and $actual -ne $item.After){
   throw "No se sobrescribió un archivo modificado desde la migración: $($item.Name)."
  }
  if(!$committed -and $actual -ne $item.Before -and $item.Before){
   $backup=Join-Path $workspace ($item.Name+'.anterior')
   if((Get-ExistingHash $backup) -ne $item.Before){throw 'El respaldo de una configuración no supera la verificación.'}
  }
 }
 if(!$committed){
  foreach($item in $state.Files){
   $path=Join-Path $PSScriptRoot $item.Name
   if((Get-ExistingHash $path) -eq $item.Before){continue}
   if(!$item.Before){[IO.File]::Delete($path);continue}
   $rollback=Join-Path $workspace ($item.Name+'.reversion-'+[guid]::NewGuid().ToString('N'))
   Write-DurableBytes $rollback ([IO.File]::ReadAllBytes((Join-Path $workspace ($item.Name+'.anterior'))))
   if([IO.File]::Exists($path)){[IO.File]::Replace($rollback,$path,[NullString]::Value)}
   else{[IO.File]::Move($rollback,$path)}
   if((Get-ExistingHash $path) -ne $item.Before){throw 'La reversión no pudo verificar la configuración anterior.'}
  }
 }
 [IO.File]::Delete($journal)
}

function Read-Package {
 $directory=(Resolve-Path -LiteralPath $PackagePath).ProviderPath
 $receiptPath=Join-Path $directory 'Release.json'
 $receiptBytes=[IO.File]::ReadAllBytes($receiptPath)
 $receiptHash=Get-BytesHash $receiptBytes
 if($ExpectedReceiptSha256 -and $receiptHash -ne $ExpectedReceiptSha256){
  throw 'El recibo cambió desde la inspección del paquete.'
 }
 $receipt=ConvertFrom-Json -InputObject ($utf8.GetString($receiptBytes).TrimStart([char]0xFEFF))
 if($receipt.schema -ne 1 -or $receipt.file -ne $fileName -or $receipt.sha256 -notmatch '^[0-9A-Fa-f]{64}$'){
  throw 'El recibo del paquete no es válido.'
 }
 if($ExpectedSha256 -and $receipt.sha256 -ne $ExpectedSha256){
  throw 'El recibo no coincide con la huella solicitada.'
 }
 $schema=if($null -eq $receipt.configurationSchema){0}else{[int]$receipt.configurationSchema}
 if($receipt.notes -and ($receipt.notes -isnot [string] -or $receipt.notes.Length -gt 16384)){
  throw 'Las notas del paquete no son válidas.'
 }
 if($schema -lt 0 -or $schema -gt $configurationSchema){
  throw "Esta herramienta no conoce el esquema de configuración $schema."
 }
 $proof=if($ExpectedSha256){'Huella externa del ejecutable'}else{'Paquete local con recibo sin firma verificada'}
 if($TrustFile){
  $resolvedTrust=(Resolve-Path -LiteralPath $TrustFile).ProviderPath
  $pins=@([IO.File]::ReadAllLines($resolvedTrust) | ForEach-Object {$_.Trim()} |
   Where-Object {$_ -and !$_.StartsWith('#')})
  if(!$pins -or ($pins | Where-Object {$_ -notmatch '^[0-9A-Fa-f]{64}$'})){
   throw 'La lista de confianza necesita una huella SHA-256 de certificado por línea.'
  }
  $signature=Join-Path $directory 'Release.json.p7s'
  if(![IO.File]::Exists($signature)){throw 'La lista de confianza requiere una firma separada Release.json.p7s.'}
  Add-Type -AssemblyName System.Security
  $content=[Security.Cryptography.Pkcs.ContentInfo]::new($receiptBytes)
  $signed=[Security.Cryptography.Pkcs.SignedCms]::new($content,$true)
  try{
   $signed.Decode([IO.File]::ReadAllBytes($signature))
   $signed.CheckSignature($true)
  }catch{throw 'La firma CMS del recibo no es válida.'}
  if($signed.SignerInfos.Count -ne 1){throw 'Se esperaba un solo firmante en el recibo.'}
  $certificate=$signed.SignerInfos[0].Certificate
  if($null -eq $certificate){throw 'La firma no contiene el certificado del firmante.'}
  $algorithm=[Security.Cryptography.SHA256]::Create()
  try{$pin=[BitConverter]::ToString($algorithm.ComputeHash($certificate.RawData)).Replace('-','')}
  finally{$algorithm.Dispose()}
  if($pin -notin $pins){throw 'El certificado firmante no figura en la lista de confianza.'}
  $now=[DateTime]::UtcNow
  if($now -lt $certificate.NotBefore.ToUniversalTime() -or $now -gt $certificate.NotAfter.ToUniversalTime()){
   throw 'El certificado firmante está fuera de su período de validez.'
  }
  $proof="Firma CMS validada sin conexión · certificado $pin"
 }
 $candidate=Join-Path $directory $fileName
 if((Get-Sha256 $candidate) -ne $receipt.sha256){throw 'El ejecutable no coincide con el SHA-256 del recibo.'}
 $identity=Get-Identity $candidate
 if($identity.assembly -ne $assemblyName -or $receipt.identity.assembly -ne $assemblyName -or
    $identity.assemblyVersion -eq '0.0.0.0' -or
    $receipt.identity.assemblyVersion -ne $identity.assemblyVersion -or
    $receipt.identity.fileVersion -ne $identity.fileVersion -or
    $receipt.identity.productVersion -ne $identity.productVersion){
  throw 'La identidad o versión del paquete no coincide con el ejecutable.'
 }
 [pscustomobject]@{Directory=$directory;Binary=$candidate;Receipt=$receipt;ReceiptSha256=$receiptHash;ConfigurationSchema=$schema;Proof=$proof}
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
if($Inspect){
 $package=Read-Package
 if([IO.File]::Exists($journal)){throw 'Hay una migración pendiente. Recupera la configuración antes de actualizar.'}
 $preview=Get-MigrationPlan $package.ConfigurationSchema
 $inspection=[pscustomobject]@{
  Version=$package.Receipt.identity.productVersion
  Sha256=$package.Receipt.sha256
  ReceiptSha256=$package.ReceiptSha256
  Proof=$package.Proof
  SchemaFrom=$preview.From
  SchemaTo=$preview.To
  Changes=@($preview.Changes)
  MigrationPlan=(Get-MigrationPlanHash $preview)
  Notes=$package.Receipt.notes
 }
 if($Json){[Console]::OutputEncoding=$utf8;ConvertTo-Json -InputObject $inspection -Depth 5 -Compress}
 else{$inspection}
 return
}
$updateResult=Join-Path $PSScriptRoot 'Actualizacion-resultado.json'
$sha=[Security.Cryptography.SHA256]::Create()
try{
 $lockId=[BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes([IO.Path]::GetFullPath($target).ToUpperInvariant()))).Replace('-','')
}finally{$sha.Dispose()}
$mutex=[Threading.Mutex]::new($false,"Local\RuFFy.Arcade.Release.$lockId")
$locked=$false
try{
 if($RestartArcade -and (!$WaitForProcessId -or !$ExpectedSha256 -or !$ExpectedReceiptSha256 -or !$ExpectedMigrationPlan -or !$WriteUpdateResult)){
  throw 'El reinicio requiere un paquete revisado y el proceso de Arcade que solicita salir.'
 }
 if($WaitForProcessId){
  if((!$ExpectedSha256 -and !$TrustFile) -or !$ExpectedReceiptSha256 -or !$ExpectedMigrationPlan){
   throw 'La actualización asistida requiere verificar el origen y aprobar la previsualización.'
  }
  $running=Get-Process -Id $WaitForProcessId -ErrorAction SilentlyContinue
  if($running){
   try{
    if($running.Path -and [IO.Path]::GetFullPath($running.Path) -ine [IO.Path]::GetFullPath($target)){
     throw 'La espera asistida no corresponde al ejecutable instalado.'
    }
    if(!$running.WaitForExit(90000)){throw 'Arcade sigue abierto. La actualización no se aplicó.'}
   }finally{$running.Dispose()}
  }
 }
 try{$locked=$mutex.WaitOne([TimeSpan]::FromSeconds(15))}
 catch [Threading.AbandonedMutexException]{$locked=$true}
 if(!$locked){throw 'Ya hay un cambio de versión en curso.'}
 Reset-ConfigurationMigration
 if($RecoverMigration){[pscustomobject]@{Mode='recovery';Pending=$false};return}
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
 $package=Read-Package
 Assert-FreeTarget
 try{
  $plan=Get-MigrationPlan $package.ConfigurationSchema
  if($ExpectedMigrationPlan -and (Get-MigrationPlanHash $plan) -ne $ExpectedMigrationPlan){
   throw 'La configuración cambió desde la previsualización. Inspecciona el paquete de nuevo.'
  }
  $migrating=Start-ConfigurationMigration $plan $package.Receipt.sha256
  $result=Set-ActiveBinary $package.Binary $package.Receipt.sha256
  if($migrating){
   $state=ConvertFrom-Json -InputObject ([IO.File]::ReadAllText($journal))
   if($state.BeforeBinary -eq $state.AfterBinary){
    $workspace=Join-Path $migrationStore $state.Id
    Write-DurableBytes (Join-Path $workspace 'Confirmada') ([byte[]]@())
   }
   Reset-ConfigurationMigration
  }
 }catch{
  $failure=$_
  try{Reset-ConfigurationMigration}
  catch{throw "La actualización se interrumpió. Revisa la migración en $migrationStore. $($_.Exception.Message) · $($failure.Exception.Message)"}
  throw $failure
 }
 Set-InstalledRelease $result.Sha256 $package.Receipt
 if($RestartArcade -and (Get-Sha256 $target) -ne $ExpectedSha256){
  throw 'El ejecutable activo no coincide con el verificado. Arcade no se reiniciara.'
 }
 if($WriteUpdateResult){Write-ReleaseReceipt $updateResult @{success=$true;message='Actualización aplicada.';version=$result.Version}}
 $result
}catch{
 if($WriteUpdateResult){
  try{Write-ReleaseReceipt $updateResult @{success=$false;message=$_.Exception.Message}}
  catch{Write-Warning 'No se pudo guardar el resultado de la actualización asistida.'}
 }
 throw
}finally{
 if($locked){$mutex.ReleaseMutex()}
 $mutex.Dispose()
}

if($RestartArcade){
 try{
  $installedIdentity=Get-Identity $target
  $installedHash=Get-Sha256 $target
  $verifiedIdentity=$package.Receipt.identity
  if($installedHash -ne $ExpectedSha256 -or $installedIdentity.assembly -cne $verifiedIdentity.assembly -or
     $installedIdentity.assemblyVersion -cne $verifiedIdentity.assemblyVersion -or
     $installedIdentity.fileVersion -cne $verifiedIdentity.fileVersion -or
     $installedIdentity.productVersion -cne $verifiedIdentity.productVersion){
   throw 'La version o la huella instalada no coinciden con el paquete aprobado; no se abre Arcade.'
  }
  $installedReceiptPath=Join-Path $PSScriptRoot 'Version-instalada.json'
  if(![IO.File]::Exists($installedReceiptPath)){throw 'Falta el recibo de la version comprobada; no se abre Arcade.'}
  $installedReceipt=ConvertFrom-Json -InputObject ([IO.File]::ReadAllText($installedReceiptPath))
  if($installedReceipt.sha256 -ne $ExpectedSha256 -or $installedReceipt.identity.productVersion -cne $installedIdentity.productVersion){
   throw 'El recibo instalado no corresponde a la version comprobada; no se abre Arcade.'
  }
  $next=Start-Process -FilePath $target -WorkingDirectory $PSScriptRoot -WindowStyle Normal -PassThru
  try{
   Write-ReleaseReceipt $updateResult @{
    success=$true;message='Actualizacion aplicada y Arcade vuelto a abrir.';version=$result.Version;restart='started'
   }
  }finally{if($next){$next.Dispose()}}
 }catch{
  try{Write-ReleaseReceipt $updateResult @{
   success=$true;message=('Actualizacion aplicada, pero Windows no reabrio Arcade. '+$_.Exception.Message);version=$result.Version;restart='failed'
  }}catch{Write-Warning 'No se pudo guardar el resultado del reinicio.'}
  throw
 }
}