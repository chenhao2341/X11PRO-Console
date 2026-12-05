param(
    [Parameter(Mandatory)][string]$AppDir,
    [Parameter(Mandatory)][string]$Iscc,
    [string]$OutputDir,
    [switch]$SkipMacroPack,
    [string]$SignedUninstallerDir,
    [switch]$DeferChecksums
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$app = (Resolve-Path -LiteralPath $AppDir).ProviderPath
$isccExe = (Resolve-Path -LiteralPath $Iscc).ProviderPath
if (!$OutputDir) { $OutputDir = Join-Path $root 'dist\downloads' }
$out = [IO.Path]::GetFullPath($OutputDir)

$program = Join-Path $app 'X11PRO.exe'
$version = [Diagnostics.FileVersionInfo]::GetVersionInfo($program).ProductVersion
if ($version -notmatch '^\d+\.\d+\.\d+$') { throw "Unexpected application version: $version" }

$payload = @(
    'X11PRO.exe', 'Microsoft.Web.WebView2.Core.dll', 'Microsoft.Web.WebView2.WinForms.dll',
    'WebView2Loader.dll', 'ui-dist', 'LICENSE', 'licenses', 'THIRD-PARTY-NOTICES.md',
    'START-HERE.txt', 'BUILD-INFO.txt'
)
$paths = $payload | ForEach-Object { Join-Path $app $_ }
foreach ($path in $paths) {
    if (!(Test-Path -LiteralPath $path)) { throw "Missing package payload: $path" }
}

$prefix = "X11PRO-Console-v$version"
$names = @("$prefix-Setup-x64.exe", "$prefix-Portable-x64.zip")
$macroRoot = Join-Path $root 'macros'
$hasMacros = !$SkipMacroPack -and (Test-Path -LiteralPath (Join-Path $macroRoot 'dat')) -and
    (Test-Path -LiteralPath (Join-Path $macroRoot 'x11pro'))
if ($hasMacros) { $names += 'X11PRO-Macro-Pack-v1.0.zip' }

[void][IO.Directory]::CreateDirectory($out)
foreach ($name in $names + 'SHA256SUMS.txt') {
    if (Test-Path -LiteralPath (Join-Path $out $name)) { throw "File already exists: $name" }
}

$installer = Join-Path $root 'installer\X11PRO-Console.iss'
$compilerArgs = @("/DAppSource=$app", "/DReleaseOutput=$out", "/DProductVersion=$version")
if ($SignedUninstallerDir) {
    $cache = (Resolve-Path -LiteralPath $SignedUninstallerDir).ProviderPath
    $compilerArgs += "/DSignedUninstallerCache=$cache"
}
& $isccExe @compilerArgs $installer
if ($LASTEXITCODE -ne 0) { throw 'Installer build failed.' }
Compress-Archive -LiteralPath $paths -DestinationPath (Join-Path $out $names[1]) -CompressionLevel Optimal
if ($hasMacros) {
    Compress-Archive -LiteralPath $macroRoot -DestinationPath (Join-Path $out $names[2]) -CompressionLevel Optimal
}
if (!$DeferChecksums) {
    & (Join-Path $PSScriptRoot 'Write-PackageChecksums.ps1') -OutputDir $out -Names $names
}
Get-ChildItem -LiteralPath $out -File | Select-Object Name, Length
