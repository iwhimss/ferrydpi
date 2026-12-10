<#
.SYNOPSIS
  Downloads pinned third-party engines and fonts listed in deps.lock.json and verifies every file's SHA256.

.DESCRIPTION
  Output:
    artifacts/engines/<engine>/...   (copied next to Ferrydpi.exe as engines/ at build time)
    artifacts/fonts/*.ttf            (embedded into the WPF app at build time)
  Idempotent: files already present with the right hash are not downloaded again.
  Any hash mismatch fails the script. Nothing here is committed to the repository.

.PARAMETER SkipEngines
  Fetch fonts only. Use on a development machine where antivirus blocks the engine archive.

.PARAMETER Only
  Fetch only these engine ids (for example -Only byedpi). Default: all engines in the lock file.
#>
[CmdletBinding()]
param(
    [switch]$SkipEngines,
    [string[]]$Only
)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$root = Split-Path -Parent $PSScriptRoot
$lock = Get-Content (Join-Path $root 'deps.lock.json') -Raw | ConvertFrom-Json
$artifacts = Join-Path $root 'artifacts'
$download = Join-Path $artifacts 'download'
New-Item -ItemType Directory -Force -Path $download | Out-Null

function Get-Sha256([string]$Path) {
    (Get-FileHash -Algorithm SHA256 -LiteralPath $Path).Hash.ToLowerInvariant()
}

function Test-Pinned([string]$Path, [string]$Expected) {
    (Test-Path -LiteralPath $Path) -and ((Get-Sha256 $Path) -eq $Expected.ToLowerInvariant())
}

function Invoke-Download([string]$Url, [string]$Target) {
    try {
        Invoke-WebRequest -Uri $Url -OutFile $Target -UseBasicParsing
    }
    catch {
        throw "Download failed: $Url`n$($_.Exception.Message)`nIf this network blocks GitHub, try again on another connection."
    }
}

# Fonts
$fontDir = Join-Path $artifacts 'fonts'
New-Item -ItemType Directory -Force -Path $fontDir | Out-Null
foreach ($font in $lock.fonts) {
    $target = Join-Path $fontDir $font.to
    if (Test-Pinned $target $font.sha256) { continue }
    Invoke-Download $font.url $target
    if (-not (Test-Pinned $target $font.sha256)) {
        Remove-Item -LiteralPath $target -Force
        throw "Hash mismatch for font $($font.to). The pinned file changed upstream; refusing to use it."
    }
    Write-Host "font  ok  $($font.to)"
}

if ($SkipEngines) {
    Write-Warning 'Engines skipped (-SkipEngines). The app builds, but cannot start an engine.'
    return
}

Add-Type -AssemblyName System.IO.Compression.FileSystem
foreach ($engine in $lock.engines) {
    if ($Only -and ($Only -notcontains $engine.id)) { continue }
    $engineDir = Join-Path $artifacts 'engines'
    $missing = $engine.files | Where-Object { -not (Test-Pinned (Join-Path $engineDir $_.to) $_.sha256) }
    if (-not $missing) {
        Write-Host "engine ok  $($engine.id) $($engine.version) (cached)"
        continue
    }

    $archive = Join-Path $download ([IO.Path]::GetFileName($engine.archive.url))
    Invoke-Download $engine.archive.url $archive
    if ($engine.archive.sha256 -and -not (Test-Pinned $archive $engine.archive.sha256)) {
        throw "Hash mismatch for the $($engine.id) archive. Refusing to extract it."
    }

    try {
        $zip = [IO.Compression.ZipFile]::OpenRead($archive)
    }
    catch {
        throw "Cannot read $archive. If antivirus quarantined it, see docs/SSS.md (WinDivert false positives). Ferrydpi never changes antivirus settings.`n$($_.Exception.Message)"
    }

    try {
        foreach ($file in $engine.files) {
            $entry = $zip.GetEntry($file.from)
            if ($null -eq $entry) { throw "$($file.from) not found in $($engine.id) archive." }
            $target = Join-Path $engineDir $file.to
            New-Item -ItemType Directory -Force -Path (Split-Path -Parent $target) | Out-Null
            [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $target, $true)
            if (-not (Test-Pinned $target $file.sha256)) {
                Remove-Item -LiteralPath $target -Force
                throw "Hash mismatch for $($file.to); refusing to use it."
            }
            Write-Host "engine ok  $($file.to)"
        }
    }
    finally {
        $zip.Dispose()
    }
}
