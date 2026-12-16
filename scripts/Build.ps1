param(
    [string]$OutputDir,
    [string]$WebView2SdkDir,
    [switch]$SkipNpmInstall
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if (!$OutputDir) { $OutputDir = Join-Path $root 'dist\app' }
$target = [IO.Path]::GetFullPath($OutputDir)
if ((Test-Path -LiteralPath $target) -and @(Get-ChildItem -LiteralPath $target -Force).Count -ne 0) {
    throw 'Choose a fresh app output directory.'
}

$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (!(Test-Path -LiteralPath $compiler -PathType Leaf)) {
    throw 'The x64 .NET Framework C# compiler is unavailable. Install .NET Framework 4.8 or later.'
}

$version = '1.0.4370.26'
if (!$WebView2SdkDir) {
    $packages = Join-Path $root 'packages'
    [void][IO.Directory]::CreateDirectory($packages)
    $WebView2SdkDir = Join-Path $packages "Microsoft.Web.WebView2.$version"
    $nupkg = "$WebView2SdkDir.nupkg"
    if (!(Test-Path -LiteralPath $nupkg -PathType Leaf)) {
        $url = "https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/$version/microsoft.web.webview2.$version.nupkg"
        $download = @'
const [url, target] = process.argv.slice(1);
fetch(url, { signal: AbortSignal.timeout(60000) }).then(async (response) => {
    if (!response.ok) throw new Error("NuGet download returned " + response.status);
    require("node:fs").writeFileSync(target, Buffer.from(await response.arrayBuffer()));
}).catch((error) => { console.error(error.message); process.exitCode = 1; });
'@
        & node.exe -e $download $url $nupkg
        if ($LASTEXITCODE -ne 0) { throw 'WebView2 SDK download failed.' }
    }
    $pin = '1C0DACAC84B70109B3FD42F90C53A0BA942ABC3A87590D7A4E0CCD86E4A06CF4'
    if ((Get-FileHash -LiteralPath $nupkg -Algorithm SHA256).Hash -ne $pin) {
        throw 'WebView2 SDK package failed its SHA-256 verification.'
    }
    if (!(Test-Path -LiteralPath $WebView2SdkDir)) {
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        [IO.Compression.ZipFile]::ExtractToDirectory($nupkg, $WebView2SdkDir)
    }
}
$WebView2SdkDir = [IO.Path]::GetFullPath($WebView2SdkDir)
$coreDll = Join-Path $WebView2SdkDir 'lib\net462\Microsoft.Web.WebView2.Core.dll'
$winformsDll = Join-Path $WebView2SdkDir 'lib\net462\Microsoft.Web.WebView2.WinForms.dll'
$loaderDll = Join-Path $WebView2SdkDir 'runtimes\win-x64\native\WebView2Loader.dll'
foreach ($dll in @($coreDll, $winformsDll, $loaderDll)) {
    if (!(Test-Path -LiteralPath $dll -PathType Leaf)) { throw "Missing WebView2 SDK file: $dll" }
}

Push-Location (Join-Path $root 'ui')
try {
    if (!$SkipNpmInstall) {
        & npm.cmd ci --no-audit --no-fund
        if ($LASTEXITCODE -ne 0) { throw 'Installation of locked UI dependencies failed.' }
    }
    & npm.cmd run build
    if ($LASTEXITCODE -ne 0) { throw 'UI build failed.' }
} finally {
    Pop-Location
}

[void][IO.Directory]::CreateDirectory($target)
$program = Join-Path $target 'X11PRO.exe'
$assetDir = Join-Path $root 'assets'
$sourcePaths = @(
    Get-ChildItem -LiteralPath (Join-Path $root 'src'), (Join-Path $root 'src-ui') -Filter '*.cs' -File |
        Sort-Object FullName | ForEach-Object FullName
)
$references = @(
    '/r:System.Windows.Forms.dll', '/r:System.Drawing.dll', '/r:System.Xml.dll',
    '/r:System.Core.dll', '/r:System.Net.Http.dll', '/r:System.Web.Extensions.dll', "/r:$coreDll", "/r:$winformsDll"
)
$references += & (Join-Path $PSScriptRoot 'Get-WindowsRuntimeReferences.ps1')
$iconsAndManifest = @(
    "/win32icon:$assetDir\x11pro.ico",
    "/resource:$assetDir\x11pro.ico,X11App.x11pro.ico",
    "/resource:$assetDir\x11pro-tray.ico,X11App.x11pro-tray.ico",
    "/win32manifest:$assetDir\app.manifest"
)
& $compiler /nologo /optimize+ /platform:x64 /target:winexe /main:X11App.Program "/out:$program" $references $iconsAndManifest $sourcePaths
if ($LASTEXITCODE -ne 0) { throw 'Desktop host build failed.' }

Copy-Item -LiteralPath $coreDll, $winformsDll, $loaderDll -Destination $target
Copy-Item -LiteralPath (Join-Path $root 'ui-dist'), (Join-Path $root 'licenses') -Recurse -Destination $target
Copy-Item -LiteralPath (Join-Path $root 'LICENSE'), (Join-Path $root 'THIRD-PARTY-NOTICES.md') -Destination $target
Copy-Item -LiteralPath (Join-Path $root 'docs\portable-start.txt') -Destination (Join-Path $target 'START-HERE.txt')

$revision = 'source archive or working copy'
if ((Test-Path -LiteralPath (Join-Path $root '.git')) -and (Get-Command git -ErrorAction SilentlyContinue)) {
    $status = & git -C $root status --porcelain
    if ($LASTEXITCODE -ne 0) { throw 'Could not check the Git working copy.' }
    if (!$status) {
        $revision = & git -C $root rev-parse HEAD
        if ($LASTEXITCODE -ne 0) { throw 'Could not identify the source revision.' }
    }
}
$release = [Diagnostics.FileVersionInfo]::GetVersionInfo($program).ProductVersion
@("X11PRO Console $release (Windows x64)", "Source revision: $revision", "WebView2 SDK: $version") |
    Set-Content -LiteralPath (Join-Path $target 'BUILD-INFO.txt') -Encoding UTF8
Write-Output "Built $program"
