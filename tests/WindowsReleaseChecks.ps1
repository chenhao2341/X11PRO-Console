param([Parameter(Mandatory)][string]$AppDir)

$ErrorActionPreference = 'Stop'
$scripts = Join-Path (Split-Path -Parent $PSScriptRoot) 'scripts'
$app = Join-Path (Resolve-Path -LiteralPath $AppDir).ProviderPath 'X11PRO.exe'
$webView = Join-Path (Split-Path -Parent $app) 'WebView2Loader.dll'
$verify = Join-Path $scripts 'Test-Authenticode.ps1'
$checksums = Join-Path $scripts 'Write-PackageChecksums.ps1'

function Assert-Throws([scriptblock]$Operation, [string]$Message) {
    try {
        & $Operation
    } catch {
        if ($_.Exception.Message -notmatch $Message) { throw }
        return
    }
    throw "Expected failure matching $Message"
}

$audit = @(& $verify -Path $app,$webView)
if ($audit.Count -ne 2 -or $audit[0].Status -ne 'NotSigned' -or
    $audit[1].Status -ne 'Valid' -or !$audit[1].TimestampSubject -or
    $audit[1].Publisher -ne 'Microsoft Corporation') {
    throw 'Audit did not distinguish the unsigned application and the signed upstream DLL.'
}
Assert-Throws {
    & $verify -Path $app -ExpectedPublisher 'SignPath Foundation' -ExpectedVersion '1.4.1' -SignTool 'signtool.exe'
} 'requires a valid embedded Authenticode signature'
Write-Output 'PASS Authenticode audit and unsigned-file rejection'

$temp = Join-Path ([IO.Path]::GetTempPath()) ('x11pro-checksums-' + [guid]::NewGuid().ToString('N'))
[void][IO.Directory]::CreateDirectory($temp)
try {
    $file = Join-Path $temp 'package.zip'
    [IO.File]::WriteAllText($file, 'verification fixture')
    $hash = (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash.ToLowerInvariant()
    Assert-Throws {
        & $checksums -OutputDir $temp -Names '..\package.zip'
    } 'plain file name'
    Assert-Throws {
        & $checksums -OutputDir $temp -Names 'missing.zip'
    } 'Missing release file'
    & $checksums -OutputDir $temp -Names 'package.zip'
    if ((Get-Content -LiteralPath (Join-Path $temp 'SHA256SUMS.txt') -Raw).Trim() -cne "$hash  package.zip") {
        throw 'Checksum line differs from the downloaded file hash.'
    }
    Assert-Throws {
        & $checksums -OutputDir $temp -Names 'package.zip'
    } 'already exists'
} finally {
    foreach ($name in @('package.zip', 'SHA256SUMS.txt')) {
        $generated = Join-Path $temp $name
        if (Test-Path -LiteralPath $generated) { Remove-Item -LiteralPath $generated }
    }
    Remove-Item -LiteralPath $temp
}
Write-Output 'PASS final checksum generation and overwrite protection'
