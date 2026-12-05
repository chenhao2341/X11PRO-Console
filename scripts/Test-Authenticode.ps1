[CmdletBinding(DefaultParameterSetName = 'Audit')]
param(
    [Parameter(Mandatory, Position = 0)][string[]]$Path,
    [Parameter(Mandatory, ParameterSetName = 'Release')][string]$ExpectedPublisher,
    [Parameter(Mandatory, ParameterSetName = 'Release')][string]$ExpectedVersion,
    [Parameter(Mandatory, ParameterSetName = 'Release')][string]$SignTool
)

$ErrorActionPreference = 'Stop'
$verifyRelease = $PSCmdlet.ParameterSetName -eq 'Release'

foreach ($item in $Path) {
    $file = Get-Item -LiteralPath $item
    if ($file -isnot [IO.FileInfo]) { throw "Expected a file at $item" }
    $signature = Get-AuthenticodeSignature -LiteralPath $file.FullName
    $certificate = $signature.SignerCertificate
    $publisher = if ($certificate) {
        $certificate.GetNameInfo([Security.Cryptography.X509Certificates.X509NameType]::SimpleName, $false)
    }

    if ($verifyRelease) {
        if ($signature.Status -ne 'Valid' -or $signature.SignatureType -ne 'Authenticode' -or !$certificate) {
            throw "$($file.Name) requires a valid embedded Authenticode signature. Windows reports $($signature.Status)."
        }
        if ($publisher -cne $ExpectedPublisher -or $certificate.Subject -eq $certificate.Issuer) {
            throw "Unexpected code-signing certificate on $($file.Name)."
        }
        if (!$signature.TimeStamperCertificate) { throw "Missing trusted timestamp on $($file.Name)." }
        if (([string]$file.VersionInfo.ProductName).TrimEnd() -cne 'X11PRO Console' -or
            ([string]$file.VersionInfo.ProductVersion).TrimEnd() -cne $ExpectedVersion) {
            throw "Unexpected release product or version in $($file.Name)."
        }

        $signToolPath = (Get-Item -LiteralPath $SignTool).FullName
        $verification = & $signToolPath verify /pa /all /tw /v $file.FullName 2>&1
        if ($LASTEXITCODE -ne 0) {
            throw "SignTool verification failed for $($file.Name): $($verification -join [Environment]::NewLine)"
        }
        $verification | ForEach-Object { Write-Verbose $_ }
    }

    [pscustomobject]@{
        Name = $file.Name
        Path = $file.FullName
        SHA256 = (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
        Status = [string]$signature.Status
        SignatureType = [string]$signature.SignatureType
        Product = $file.VersionInfo.ProductName
        Version = $file.VersionInfo.ProductVersion
        Publisher = $publisher
        Subject = $certificate.Subject
        Issuer = $certificate.Issuer
        Thumbprint = $certificate.Thumbprint
        TimestampSubject = $signature.TimeStamperCertificate.Subject
    }
}
