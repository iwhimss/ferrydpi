<#
.SYNOPSIS
  Writes update.json for a release from the files CI built. Sign it afterwards (docs/RELEASING.md).
.EXAMPLE
  ./build/make-update-manifest.ps1 -Version 0.4.0 -AssetsDir artifacts/download/v0.4.0
#>
param(
    [Parameter(Mandatory)][string]$Version,
    [Parameter(Mandatory)][string]$AssetsDir,
    [string]$MinUpgradeFrom,
    [string]$Out
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if (-not $Out) { $Out = Join-Path $AssetsDir 'update.json' }
$tag = "v$Version"
$base = "https://github.com/iwhimss/ferrydpi/releases/download/$tag/"

# Each asset must match the .sha256 that CI wrote next to it.
function Asset([string]$kind, [string]$pattern) {
    $file = Get-ChildItem -LiteralPath $AssetsDir -Filter $pattern | Where-Object { $_.Name -notlike '*noengines*' } | Select-Object -First 1
    if (-not $file) { throw "No $kind asset ($pattern) in $AssetsDir" }
    $hash = (Get-FileHash -Algorithm SHA256 -LiteralPath $file.FullName).Hash.ToLowerInvariant()
    $side = "$($file.FullName).sha256"
    if (Test-Path -LiteralPath $side) {
        $expected = ((Get-Content -LiteralPath $side -Raw).Trim() -split '\s+')[0].ToLowerInvariant()
        if ($expected -ne $hash) { throw "$($file.Name): hash does not match its .sha256" }
    }
    [ordered]@{ kind = $kind; url = $base + [uri]::EscapeDataString($file.Name); size = $file.Length; sha256 = $hash }
}

# Release notes: the version's section of CHANGELOG.md (Turkish); English falls back to a link.
$changelog = Get-Content (Join-Path $root 'CHANGELOG.md') -Raw -Encoding UTF8
$m = [regex]::Match($changelog, "(?ms)^## \[v$([regex]::Escape($Version))\][^\n]*\n(.*?)(?=^## \[|\z)")
$notesTr = if ($m.Success) { $m.Groups[1].Value.Trim() } else { '' }
$notesEn = "See https://github.com/iwhimss/ferrydpi/releases/tag/$tag"

$channel = if ($Version -match '-' -or $Version.StartsWith('0.')) { 'beta' } else { 'stable' }
$manifest = [ordered]@{
    schemaVersion  = 1
    version        = $Version
    channel        = $channel
    publishedAt    = (Get-Date).ToUniversalTime().ToString('yyyy-MM-ddTHH:mm:ssZ')
    minUpgradeFrom = $(if ($MinUpgradeFrom) { $MinUpgradeFrom } else { $null })
    notes          = [ordered]@{ tr = $notesTr; en = $notesEn }
    assets         = @((Asset 'installer' '*-setup.exe'), (Asset 'portable' '*-portable.zip'))
}

# UTF-8 without BOM, LF: the signature covers these exact bytes.
$json = ($manifest | ConvertTo-Json -Depth 5) -replace "`r`n", "`n"
[IO.File]::WriteAllText($Out, $json + "`n", [Text.UTF8Encoding]::new($false))
Write-Host "Wrote $Out ($channel). Next: dotnet run --project tools/Ferrydpi.Sign -- sign `"$Out`""
