[CmdletBinding(DefaultParameterSetName = 'Audit')]
param(
    [Parameter(Mandatory)][string]$Setup,
    [string]$PortableZip,
    [Parameter(Mandatory)][string]$WorkDir,
    [Parameter(Mandatory, ParameterSetName = 'Release')][string]$ExpectedPublisher,
    [Parameter(Mandatory, ParameterSetName = 'Release')][string]$ExpectedVersion,
    [Parameter(Mandatory, ParameterSetName = 'Release')][string]$SignTool
)

$ErrorActionPreference = 'Stop'
$verifyRelease = $PSCmdlet.ParameterSetName -eq 'Release'
$installer = (Resolve-Path -LiteralPath $Setup).ProviderPath
$work = [IO.Path]::GetFullPath($WorkDir)
$uninstallKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\{6DF17A18-C82B-4EB0-86D3-52CA35ED93D8}_is1'
$startupKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
if ((Test-Path -LiteralPath $uninstallKey) -or (Get-Process -Name X11PRO -ErrorAction SilentlyContinue) -or
    (Get-ItemProperty -LiteralPath $startupKey -Name 'X11PRO Console' -ErrorAction SilentlyContinue)) {
    throw 'Use a clean test machine with no running or registered X11PRO installation.'
}
if (Test-Path -LiteralPath $work) { throw 'Use a fresh test directory.' }
if ($verifyRelease -and !$PortableZip) { throw 'The signed portable ZIP is required for release verification.' }

$verify = Join-Path $PSScriptRoot 'Test-Authenticode.ps1'
$policy = @{}
if ($verifyRelease) {
    $policy = @{ ExpectedPublisher = $ExpectedPublisher; ExpectedVersion = $ExpectedVersion; SignTool = $SignTool }
}
$setupSignature = & $verify -Path $installer @policy

[void][IO.Directory]::CreateDirectory($work)
$installDir = Join-Path $work 'installed'
$portableDir = Join-Path $work 'portable'
$log = Join-Path $work 'setup.log'
if ($PortableZip) { Expand-Archive -LiteralPath $PortableZip -DestinationPath $portableDir }

$arguments = @('/SP-', '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', '/NOICONS', '/TASKS=""',
    ('/DIR="' + $installDir + '"'), ('/LOG="' + $log + '"'))
$uninstaller = $null
try {
    $process = Start-Process -FilePath $installer -ArgumentList $arguments -PassThru -WindowStyle Hidden
    if (!$process.WaitForExit(120000) -or $process.ExitCode -ne 0) { throw "Test installation failed. See $log" }
    $app = Join-Path $installDir 'X11PRO.exe'
    $uninstallers = @(Get-ChildItem -LiteralPath $installDir -Filter 'unins*.exe' -File)
    if ($uninstallers.Count -ne 1) { throw 'The installer did not create exactly one uninstaller.' }
    $uninstaller = $uninstallers[0]
    $installedSignatures = @(& $verify -Path $app,$uninstaller.FullName @policy)

    $installedLibraries = @(Get-ChildItem -LiteralPath $installDir -Filter '*.dll' -File)
    if ($installedLibraries.Count -ne 3) { throw 'Expected the three WebView2 SDK libraries.' }
    $thirdParty = @(& $verify -Path $installedLibraries.FullName)
    if (@($thirdParty | Where-Object {
        $_.Status -ne 'Valid' -or $_.Publisher -ne 'Microsoft Corporation' -or !$_.TimestampSubject
    }).Count) {
        throw 'A WebView2 dependency did not retain its Microsoft signature and timestamp.'
    }

    $compared = 0
    $portableSignature = $null
    if ($PortableZip) {
        $portableFiles = @(Get-ChildItem -LiteralPath $portableDir -Recurse -File)
        $installedFiles = @(Get-ChildItem -LiteralPath $installDir -Recurse -File | Where-Object {
            $_.DirectoryName -ne $installDir -or $_.BaseName -ne $uninstaller.BaseName
        })
        if ($portableFiles.Count -ne $installedFiles.Count) { throw 'Installed and portable payload counts differ.' }
        foreach ($file in $portableFiles) {
            $relative = [IO.Path]::GetRelativePath($portableDir, $file.FullName)
            $installed = Join-Path $installDir $relative
            if (!(Test-Path -LiteralPath $installed -PathType Leaf) -or
                (Get-FileHash -LiteralPath $installed).Hash -ne (Get-FileHash -LiteralPath $file.FullName).Hash) {
                throw "Installed and portable payloads differ for $relative"
            }
            $compared++
        }
        $portableSignature = & $verify -Path (Join-Path $portableDir 'X11PRO.exe') @policy
    }

    [pscustomobject]@{
        Setup = $setupSignature
        InstalledApplication = $installedSignatures[0]
        Uninstaller = $installedSignatures[1]
        ThirdParty = $thirdParty
        PortableApplication = $portableSignature
        MatchingPayloadFiles = $compared
    }
} finally {
    if ($uninstaller -and (Test-Path -LiteralPath $uninstaller.FullName)) {
        $uninstall = Start-Process -FilePath $uninstaller.FullName -ArgumentList '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART' -PassThru -WindowStyle Hidden
        if (!$uninstall.WaitForExit(120000) -or $uninstall.ExitCode -ne 0) {
            throw 'The test uninstaller did not exit successfully.'
        }
    }
}
