[CmdletBinding()]
param([string]$Package)
$ErrorActionPreference = 'Stop'
$builder = Join-Path (Split-Path -Parent $PSScriptRoot) 'Compilar-Arcade.ps1'
if (!$Package) { $Package = (& $builder).PackagePath }
$original = (Resolve-Path -LiteralPath $Package).ProviderPath
$fixture = Join-Path ([IO.Path]::GetTempPath()) ('RuFFy-Firma-' + [Guid]::NewGuid().ToString('N'))
$null = New-Item -ItemType Directory -Path $fixture
Copy-Item -LiteralPath (Join-Path $original 'Release.json'),(Join-Path $original 'RuFFy Arcade.exe') -Destination $fixture
$receipt = Join-Path $fixture 'Release.json'
$exe = Join-Path $fixture 'RuFFy Arcade.exe'
$trust = Join-Path $fixture 'Confianza-prueba.txt'
$signature = Join-Path $fixture 'Release.json.p7s'
$raw = [IO.File]::ReadAllBytes($receipt)
$rsa = [Security.Cryptography.RSA]::Create()
$certificate = $null
Add-Type -AssemblyName System.Security
if ($PSVersionTable.PSEdition -eq 'Core') { Add-Type -AssemblyName System.Security.Cryptography.Pkcs }
function Assert-Rejected([scriptblock]$Test, [string]$Reason) {
 try { & $Test | Out-Null }
 catch { if ($_.Exception.Message -like "*$Reason*") { return }; throw }
 throw "La inspección aceptó un paquete que debía rechazar: $Reason"
}
try {
 $request = [Security.Cryptography.X509Certificates.CertificateRequest]::new(
  'CN=RuFFy Arcade prueba efimera', $rsa, [Security.Cryptography.HashAlgorithmName]::SHA256,
  [Security.Cryptography.RSASignaturePadding]::Pkcs1)
 $now = [DateTimeOffset]::UtcNow
 $certificate = $request.CreateSelfSigned($now.AddMinutes(-5),$now.AddMinutes(15))
 $cms = [Security.Cryptography.Pkcs.SignedCms]::new([Security.Cryptography.Pkcs.ContentInfo]::new($raw),$true)
 $signer = [Security.Cryptography.Pkcs.CmsSigner]::new($certificate)
 $signer.IncludeOption = [Security.Cryptography.X509Certificates.X509IncludeOption]::EndCertOnly
 $cms.ComputeSignature($signer,$true)
 [IO.File]::WriteAllBytes($signature,$cms.Encode())
 $hash = [Security.Cryptography.SHA256]::Create()
 try { $pin = [BitConverter]::ToString($hash.ComputeHash($certificate.RawData)).Replace('-','') }
 finally { $hash.Dispose() }
 [IO.File]::WriteAllText($trust,$pin)
 $verified = & $builder -Inspect -PackagePath $fixture -TrustFile $trust
 if ($verified.Proof -notlike "Firma CMS validada*$pin") { throw 'El paquete firmado no pasó la verificación.' }
 [IO.File]::WriteAllText($trust,('0' * 64))
 Assert-Rejected { & $builder -Inspect -PackagePath $fixture -TrustFile $trust } 'no figura en la lista de confianza'
 [IO.File]::WriteAllText($trust,$pin)
 [IO.File]::WriteAllBytes($receipt,[byte[]]($raw + 10))
 Assert-Rejected { & $builder -Inspect -PackagePath $fixture -TrustFile $trust } 'firma CMS'
 [IO.File]::WriteAllBytes($receipt,$raw)
 $bytes=[IO.File]::ReadAllBytes($exe)
 $bytes[$bytes.Length-1] = [byte]($bytes[$bytes.Length-1] -bxor 1)
 [IO.File]::WriteAllBytes($exe,$bytes)
 Assert-Rejected { & $builder -Inspect -PackagePath $fixture -TrustFile $trust } 'SHA-256 del recibo'
 [pscustomobject]@{Version=$verified.Version;Accepted=1;Rejected=3;Proof='CMS con certificado efímero, sin instalar confianza';Fixture=$fixture}
} finally {
 if ($certificate) { $certificate.Dispose() }
 $rsa.Dispose()
}
