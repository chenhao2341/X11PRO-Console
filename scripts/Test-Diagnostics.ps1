param(
    [string]$AppDir
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if (!$AppDir) { $AppDir = Join-Path $root 'dist\app' }
$appPath = (Resolve-Path -LiteralPath $AppDir).ProviderPath
$testDir = Join-Path $root ('dist\diagnostics-check-' + [guid]::NewGuid().ToString('N'))
[void][IO.Directory]::CreateDirectory($testDir)
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$executable = Join-Path $testDir 'DiagnosticsChecks.exe'
$sources = @(Get-ChildItem -LiteralPath (Join-Path $root 'src'), (Join-Path $root 'src-ui') -Filter '*.cs' -File |
    Sort-Object FullName | ForEach-Object FullName)
$sources += Join-Path $root 'tests\DiagnosticsChecks.cs'
$sources += Join-Path $root 'tests\MacroLibraryChecks.cs'
$sources += Join-Path $root 'tests\LifecycleHistoryChecks.cs'
$references = @(
    '/r:System.Windows.Forms.dll', '/r:System.Drawing.dll', '/r:System.Xml.dll',
    '/r:System.Core.dll', '/r:System.Net.Http.dll', '/r:System.Web.Extensions.dll',
    "/r:$appPath\Microsoft.Web.WebView2.Core.dll", "/r:$appPath\Microsoft.Web.WebView2.WinForms.dll"
)
$references += & (Join-Path $PSScriptRoot 'Get-WindowsRuntimeReferences.ps1')
& $compiler /nologo /target:exe /platform:x64 /main:X11App.DiagnosticsChecks "/out:$executable" $references $sources
if ($LASTEXITCODE -ne 0) { throw 'Diagnostics checks compilation failed.' }
& $executable $testDir
exit $LASTEXITCODE
