param([string]$AppDir)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if (!$AppDir) { $AppDir = Join-Path $root 'dist\app' }
$appPath = (Resolve-Path -LiteralPath $AppDir).ProviderPath
$testDir = Join-Path $root ('dist\lab-check-' + [guid]::NewGuid().ToString('N'))
[void][IO.Directory]::CreateDirectory($testDir)
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$exe = Join-Path $testDir 'HardwareLabChecks.exe'
$sources = @(Get-ChildItem -LiteralPath (Join-Path $root 'src'), (Join-Path $root 'src-ui') -Filter '*.cs' -File |
    Sort-Object FullName | ForEach-Object FullName)
$sources += Join-Path $root 'tests\HardwareLabChecks.cs'
$references = @('/r:System.Windows.Forms.dll','/r:System.Drawing.dll','/r:System.Xml.dll','/r:System.Core.dll',
    '/r:System.Net.Http.dll','/r:System.Web.Extensions.dll',"/r:$appPath\Microsoft.Web.WebView2.Core.dll","/r:$appPath\Microsoft.Web.WebView2.WinForms.dll")
$references += & (Join-Path $PSScriptRoot 'Get-WindowsRuntimeReferences.ps1')
& $csc /nologo /target:exe /platform:x64 /main:X11App.HardwareLabChecks "/out:$exe" $references $sources
if ($LASTEXITCODE -ne 0) { throw 'Hardware Lab checks compilation failed.' }
& $exe (Join-Path $testDir 'data')
exit $LASTEXITCODE
