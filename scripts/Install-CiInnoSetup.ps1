param([Parameter(Mandatory)][string]$WorkDir)

$ErrorActionPreference = 'Stop'
$work = [IO.Path]::GetFullPath($WorkDir)
if (Test-Path -LiteralPath $work) { throw 'Choose a fresh compiler tools directory.' }
[void][IO.Directory]::CreateDirectory($work)

$installer = Join-Path $work 'innosetup-7.1.1-x64.exe'
$uri = 'https://github.com/jrsoftware/issrc/releases/download/is-7_1_1/innosetup-7.1.1-x64.exe'
Invoke-WebRequest -Uri $uri -OutFile $installer -TimeoutSec 120
$hash = (Get-FileHash -LiteralPath $installer -Algorithm SHA256).Hash
$signature = Get-AuthenticodeSignature -LiteralPath $installer
if ($hash -ne '8A5A6711C3766A6E5FB74F280BA0E3551E719CE94538D901FDBD1F8F9920B3F0' -or
    $signature.Status -ne 'Valid' -or
    $signature.SignerCertificate.GetNameInfo([Security.Cryptography.X509Certificates.X509NameType]::SimpleName, $false) -ne 'Pyrsys B.V.') {
    throw 'The pinned Inno Setup installer did not pass its hash and publisher checks.'
}

$dest = Join-Path $work 'InnoSetup'
$arguments = @('/SP-', '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', '/PORTABLE=1', ('/DIR="' + $dest + '"'))
$process = Start-Process -FilePath $installer -ArgumentList $arguments -PassThru -WindowStyle Hidden
if (!$process.WaitForExit(120000) -or $process.ExitCode -ne 0) { throw 'Inno Setup tools could not be provisioned.' }
$iscc = Join-Path $dest 'ISCC.exe'
if ((Get-FileHash -LiteralPath $iscc -Algorithm SHA256).Hash -ne 'E0F9F1DC32032650C6629F6DEE41EB6D20BA140E4E3C07C25D8A24F9BA781644') {
    throw 'The installed Inno Setup compiler differs from the pinned tool.'
}
$iscc
