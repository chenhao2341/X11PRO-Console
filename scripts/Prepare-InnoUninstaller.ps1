param(
    [Parameter(Mandatory)][string]$AppDir,
    [Parameter(Mandatory)][string]$Iscc,
    [Parameter(Mandatory)][string]$WorkDir
)

$ErrorActionPreference = 'Stop'
$app = (Resolve-Path -LiteralPath $AppDir).ProviderPath
$compiler = (Resolve-Path -LiteralPath $Iscc).ProviderPath
$work = [IO.Path]::GetFullPath($WorkDir)
if (Test-Path -LiteralPath $work) { throw 'Choose a fresh uninstaller preparation directory.' }

$version = (Get-Item -LiteralPath (Join-Path $app 'X11PRO.exe')).VersionInfo.ProductVersion
if ($version -notmatch '^\d+\.\d+\.\d+$') { throw "Unexpected product version $version" }

$cache = Join-Path $work 'cache'
$payload = Join-Path $work 'payload'
$stage = Join-Path $work 'setup'
[void][IO.Directory]::CreateDirectory($cache)
[void][IO.Directory]::CreateDirectory($payload)
$source = Join-Path (Split-Path -Parent $PSScriptRoot) 'installer\X11PRO-Console.iss'

# ISCC emits the unsigned cache file and stops so the publisher can sign it.
$PSNativeCommandUseErrorActionPreference = $false
$compilerOutput = & $compiler "/DAppSource=$app" "/DReleaseOutput=$stage" "/DProductVersion=$version" "/DSignedUninstallerCache=$cache" $source 2>&1
$exitCode = $LASTEXITCODE
$compilerOutput | Set-Content -LiteralPath (Join-Path $work 'ISCC-prepare.log') -Encoding UTF8
$raw = @(Get-ChildItem -LiteralPath $cache -File)
if ($exitCode -ne 2 -or $raw.Count -ne 1 -or $raw[0].Name -notmatch '^uninst-[A-Za-z0-9._-]+\.e32$' -or
    @($compilerOutput -match 'Signed uninstaller mode is enabled').Count -eq 0) {
    throw "Inno Setup did not produce the expected unsigned cache file. See $work\ISCC-prepare.log"
}

$uninstaller = Join-Path $payload 'uninstaller.exe'
Copy-Item -LiteralPath $raw[0].FullName -Destination $uninstaller
$meta = (Get-Item -LiteralPath $uninstaller).VersionInfo
if (([string]$meta.ProductName).TrimEnd() -cne 'X11PRO Console' -or ([string]$meta.ProductVersion).TrimEnd() -cne $version) {
    throw 'Uninstaller product metadata does not match the app.'
}
Copy-Item -LiteralPath (Join-Path $app 'X11PRO.exe') -Destination $payload
[pscustomobject]@{ Version = $version; CacheDir = $cache; CacheName = $raw[0].Name; PayloadDir = $payload }
