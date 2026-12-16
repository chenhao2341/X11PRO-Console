param(
    [switch]$Live,
    [string]$AppPath
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$testDir = Join-Path $root ('dist\update-check-' + [guid]::NewGuid().ToString('N'))
[void][IO.Directory]::CreateDirectory($testDir)
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$executable = Join-Path $testDir 'UpdatesChecks.exe'
$sources = @('src-ui\ReleaseVersionNumber.cs', 'src-ui\ManualUpdateService.cs', 'tests\UpdatesChecks.cs') |
    ForEach-Object { Join-Path $root $_ }
& $compiler /nologo /target:exe /platform:x64 /r:System.Net.Http.dll /r:System.Web.Extensions.dll "/out:$executable" $sources
if ($LASTEXITCODE -ne 0) { throw 'Update checks compilation failed.' }
$testArguments = @()
if ($Live) {
    if (!$AppPath) { $AppPath = Join-Path $root 'dist\app\X11PRO.exe' }
    $version = [Diagnostics.FileVersionInfo]::GetVersionInfo((Resolve-Path -LiteralPath $AppPath).ProviderPath).ProductVersion
    $testArguments = @('--live', $version)
}
& $executable @testArguments
exit $LASTEXITCODE
