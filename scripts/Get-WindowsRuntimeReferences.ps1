$metadata = Join-Path $env:WINDIR 'System32\WinMetadata'
$runtime = Join-Path $env:WINDIR 'Microsoft.NET\assembly\GAC_MSIL\System.Runtime\v4.0_4.0.0.0__b03f5f7f11d50a3a\System.Runtime.dll'
$references = @(
    $runtime
    (Join-Path $metadata 'Windows.Devices.winmd')
    (Join-Path $metadata 'Windows.Foundation.winmd')
    (Join-Path $metadata 'Windows.Storage.winmd')
)
foreach ($reference in $references) {
    if (!(Test-Path -LiteralPath $reference -PathType Leaf)) { throw "Missing Windows Runtime reference: $reference" }
    "/r:$reference"
}
