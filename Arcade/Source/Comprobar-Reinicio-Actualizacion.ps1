[CmdletBinding()]
param([string]$StartupExecutable)
$ErrorActionPreference='Stop'
$root=Join-Path ([IO.Path]::GetTempPath()) ('RuFFyReinicioTest-'+[Guid]::NewGuid().ToString('N'))
$app=Join-Path $root 'Instalacion-ficticia'
$package=Join-Path $root 'Paquete-ficticio'
$null=New-Item -ItemType Directory -Path $app,$package
$liveScript=Join-Path (Split-Path -Parent $PSScriptRoot) 'Compilar-Arcade.ps1'
$script=Join-Path $app 'Compilar-Arcade.ps1'
Copy-Item -LiteralPath $liveScript -Destination $script
$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$source=Join-Path $root 'Fixture.cs'
$target=Join-Path $app 'RuFFy Arcade.exe'
$candidate=Join-Path $package 'RuFFy Arcade.exe'
function Build-Fixture($path,$version,$body){
 $code='using System; using System.IO; using System.Reflection; using System.Threading; '+
   '[assembly:AssemblyVersion("'+$version+'.0")] [assembly:AssemblyFileVersion("'+$version+'.0")] '+
   '[assembly:AssemblyInformationalVersion("'+$version+'")] class Fixture { static void Main() { '+$body+' } }'
 [IO.File]::WriteAllText($source,$code,[Text.UTF8Encoding]::new($false))
 & $compiler /nologo /target:winexe "/out:$path" $source
 if($LASTEXITCODE -ne 0){throw 'No se pudo generar el ejecutable ficticio.'}
}
Build-Fixture $target '1.0.0' 'Thread.Sleep(4000);'
Build-Fixture $candidate '2.0.0' 'File.WriteAllText("reiniciado.txt", AppDomain.CurrentDomain.BaseDirectory);'
$expected=(Get-FileHash -LiteralPath $candidate).Hash
$before=(Get-FileHash -LiteralPath $target).Hash
$receipt=@{
 schema=1;file='RuFFy Arcade.exe';identity=@{assembly='RuFFy Arcade';assemblyVersion='2.0.0.0';fileVersion='2.0.0.0';productVersion='2.0.0'}
 builtUtc=[DateTimeOffset]::UtcNow.ToString('o');configurationSchema=2;notes='Prueba aislada del reinicio.';sha256=$expected;sdk='10.0.301';targetFramework='net481'
 sources=@(@{file='Fixture.cs';sha256=(Get-FileHash -LiteralPath $source).Hash})
}
[IO.File]::WriteAllText((Join-Path $package 'Release.json'),(ConvertTo-Json $receipt -Depth 6),[Text.UTF8Encoding]::new($false))
$preview=& $script -Inspect -PackagePath $package -ExpectedSha256 $expected
$marker=Join-Path $app 'reiniciado.txt'
try{
 & $script -Install -PackagePath $package -ExpectedSha256 $expected -RestartArcade | Out-Null
 throw 'Se permitio reiniciar sin revision.'
}catch{
 if($_.Exception.Message -notlike '*paquete revisado*'){throw}
}
if((Get-FileHash -LiteralPath $target).Hash -ne $before -or (Test-Path -LiteralPath $marker)){throw 'La negativa cambio la instalacion ficticia.'}
$old=Start-Process -FilePath $target -WorkingDirectory $app -WindowStyle Hidden -PassThru
try{
 try{
  & $script -Install -PackagePath $package -ExpectedSha256 ('0'*64) -ExpectedReceiptSha256 $preview.ReceiptSha256 -ExpectedMigrationPlan $preview.MigrationPlan -WaitForProcessId $old.Id -WriteUpdateResult -RestartArcade | Out-Null
  throw 'Se acepto una huella falsa.'
 }catch{
  if($_.Exception.Message -notlike '*SHA-256*' -and $_.Exception.Message -notlike '*huella*'){throw}
 }
 if((Get-FileHash -LiteralPath $target).Hash -ne $before -or (Test-Path -LiteralPath $marker)){throw 'La verificacion fallida cambio la instalacion ficticia.'}
}finally{$old.Dispose()}
$old=Start-Process -FilePath $target -WorkingDirectory $app -WindowStyle Hidden -PassThru
try{
 & $script -Install -PackagePath $package -ExpectedSha256 $expected -ExpectedReceiptSha256 $preview.ReceiptSha256 -ExpectedMigrationPlan $preview.MigrationPlan -WaitForProcessId $old.Id -WriteUpdateResult -RestartArcade | Out-Null
 if(!$old.HasExited){throw 'Se instalo antes de salir el proceso anterior.'}
}finally{$old.Dispose()}
$deadline=[DateTime]::UtcNow.AddSeconds(5)
while(!(Test-Path -LiteralPath $marker) -and [DateTime]::UtcNow -lt $deadline){Start-Sleep -Milliseconds 100}
$status=Get-Content -LiteralPath (Join-Path $app 'Actualizacion-resultado.json') -Raw | ConvertFrom-Json
$previous=@(Get-ChildItem -LiteralPath $app -File -Filter ('*'+$before+'.exe'))
if(!(Test-Path -LiteralPath $marker) -or $status.restart -ne 'started' -or
   (Get-FileHash -LiteralPath $target).Hash -ne $expected -or $previous.Count -ne 1){
 throw 'No se verificaron instalacion, copia anterior y reinicio.'
}
'Pasaron tres casos: sin revision y huella incorrecta no cambian nada; un paquete aprobado espera el cierre, conserva la copia y vuelve a abrir la aplicacion ficticia.'
# A successful binary replacement with an unwritable receipt must not launch.
$blocked=Join-Path $root 'Instalacion-sin-recibo'
$null=New-Item -ItemType Directory -Path $blocked
$null=New-Item -ItemType Directory -Path (Join-Path $blocked 'Version-instalada.json')
$blockedScript=Join-Path $blocked 'Compilar-Arcade.ps1'
Copy-Item -LiteralPath $liveScript -Destination $blockedScript
$blockedTarget=Join-Path $blocked 'RuFFy Arcade.exe'
Copy-Item -LiteralPath $previous[0].FullName -Destination $blockedTarget
$blockedPreview=& $blockedScript -Inspect -PackagePath $package -ExpectedSha256 $expected
$old=Start-Process -FilePath $blockedTarget -WorkingDirectory $blocked -WindowStyle Hidden -PassThru
try{
 try{
  & $blockedScript -Install -PackagePath $package -ExpectedSha256 $expected -ExpectedReceiptSha256 $blockedPreview.ReceiptSha256 -ExpectedMigrationPlan $blockedPreview.MigrationPlan -WaitForProcessId $old.Id -WriteUpdateResult -RestartArcade | Out-Null
  throw 'Se permitio reabrir sin recibo.'
 }catch{
  if($_.Exception.Message -notlike '*Falta el recibo*'){throw}
 }
}finally{$old.Dispose()}
if((Get-FileHash -LiteralPath $blockedTarget).Hash -ne $expected -or (Test-Path -LiteralPath (Join-Path $blocked 'reiniciado.txt'))){
 throw 'No se verifico el bloqueo previo a la reapertura.'
}
'Pasada la prueba de recibo ausente: binario instalado, reinicio bloqueado incluso con huella correcta.'
if($StartupExecutable){
 $bootstrap=Join-Path $root 'Arranque-real-con-paquete'
 $null=New-Item -ItemType Directory -Path $bootstrap
 $starter=Join-Path $bootstrap 'RuFFy Arcade.exe'
 Copy-Item -LiteralPath (Resolve-Path -LiteralPath $StartupExecutable).ProviderPath -Destination $starter
 $original=(Get-FileHash -LiteralPath $starter).Hash
 $bootstrapScript=Join-Path $bootstrap 'Compilar-Arcade.ps1'
 Copy-Item -LiteralPath $liveScript -Destination $bootstrapScript
 $queueLive=Join-Path (Split-Path -Parent $PSScriptRoot) 'Preparar-ActualizacionArcade.ps1'
 $queueLocal=Join-Path $bootstrap 'Preparar-ActualizacionArcade.ps1'
 Copy-Item -LiteralPath $queueLive -Destination $queueLocal
 $queue=& $queueLocal -PackagePath $package -ExpectedSha256 $expected
 if(!$queue.Ready -or $queue.Version -ne '2.0.0'){throw 'No se registro la actualizacion de prueba.'}
 $markerStart=Join-Path $bootstrap 'reiniciado.txt'
 $process=Start-Process -FilePath $starter -WorkingDirectory $bootstrap -WindowStyle Hidden -PassThru
 try{
  if(!$process.WaitForExit(20000)){
   if($process.Path -ieq $starter -and !$process.HasExited){[void]$process.CloseMainWindow()}
   throw 'El arranque de prueba no salio para actualizarse.'
  }
  if($process.ExitCode){throw 'El arranque real de prueba fallo.'}
 }finally{$process.Dispose()}
 $deadline=[DateTime]::UtcNow.AddSeconds(12)
 while(!(Test-Path -LiteralPath $markerStart) -and [DateTime]::UtcNow -lt $deadline){Start-Sleep -Milliseconds 100}
 $statusPath=Join-Path $bootstrap 'Actualizacion-resultado.json'
 $previous=@(Get-ChildItem -LiteralPath $bootstrap -File -Filter ('*'+$original+'.exe'))
 if(!(Test-Path -LiteralPath $markerStart) -or !(Test-Path -LiteralPath $statusPath) -or
   (Get-FileHash -LiteralPath $starter).Hash -ne $expected -or $previous.Count -ne 1 -or
   (Test-Path -LiteralPath (Join-Path $bootstrap 'Actualizacion-pendiente.json'))){
   throw ('El arranque no completo la actualizacion aprobada. Evidencia: '+$bootstrap)
 }
 try{
  & $queueLocal -PackagePath $package -ExpectedSha256 $expected | Out-Null
  throw 'Se permitio poner en cola la misma version.'
 }catch{
  if($_.Exception.Message -notlike '*mas nueva*'){throw}
 }
 'Arranque de Arcade comprobado en copia: sin abrir la biblioteca aplica una version aprobada, guarda la anterior, reabre y no vuelve a aceptar esa misma version.'
}