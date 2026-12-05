param(
    [Parameter(Mandatory)][string]$OutputDir,
    [Parameter(Mandatory)][string[]]$Names
)

$ErrorActionPreference = 'Stop'
$out = (Resolve-Path -LiteralPath $OutputDir).ProviderPath
$manifest = Join-Path $out 'SHA256SUMS.txt'
if (Test-Path -LiteralPath $manifest) { throw 'SHA256SUMS.txt already exists.' }

$seen = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
$lines = foreach ($name in $Names) {
    if (!$name -or $name -match '[\\/:\r\n]' -or $name -in '.', '..', 'SHA256SUMS.txt') {
        throw 'Each release attachment must have a plain file name.'
    }
    if (!$seen.Add($name)) { throw "Repeated release file $name" }
    $file = Join-Path $out $name
    if (!(Test-Path -LiteralPath $file -PathType Leaf)) { throw "Missing release file $name" }
    $hash = (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash.ToLowerInvariant()
    "$hash  $name"
}

$stream = [IO.File]::Open($manifest, [IO.FileMode]::CreateNew, [IO.FileAccess]::Write, [IO.FileShare]::None)
try {
    $writer = [IO.StreamWriter]::new($stream, [Text.Encoding]::ASCII)
    try { $lines | ForEach-Object { $writer.WriteLine($_) } } finally { $writer.Dispose() }
} finally {
    $stream.Dispose()
}
