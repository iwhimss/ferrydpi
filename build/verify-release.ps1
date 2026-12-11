<#
.SYNOPSIS
  After publishing: downloads update.json, its signature and every asset from the live release and checks them
  the way the app does (signature with the built-in key, then size and SHA256).
.EXAMPLE
  ./build/verify-release.ps1 -Version 0.4.0
#>
param([Parameter(Mandatory)][string]$Version)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$root = Split-Path -Parent $PSScriptRoot
$dir = Join-Path $root "artifacts/verify/v$Version"
New-Item -ItemType Directory -Force -Path $dir | Out-Null
$base = "https://github.com/iwhimss/ferrydpi/releases/download/v$Version"

Invoke-WebRequest "$base/update.json" -OutFile (Join-Path $dir 'update.json')
Invoke-WebRequest "$base/update.json.sig" -OutFile (Join-Path $dir 'update.json.sig')
dotnet run --project (Join-Path $root 'tools/Ferrydpi.Sign') -- verify (Join-Path $dir 'update.json')
if ($LASTEXITCODE -ne 0) { throw 'update.json signature is NOT valid' }

$manifest = Get-Content (Join-Path $dir 'update.json') -Raw -Encoding UTF8 | ConvertFrom-Json
if ($manifest.version -ne $Version) { throw "Manifest version $($manifest.version) != $Version" }
foreach ($a in $manifest.assets) {
    $file = Join-Path $dir ([uri]::UnescapeDataString(($a.url -split '/')[-1]))
    Invoke-WebRequest $a.url -OutFile $file
    $len = (Get-Item -LiteralPath $file).Length
    $hash = (Get-FileHash -Algorithm SHA256 -LiteralPath $file).Hash.ToLowerInvariant()
    if ($len -ne $a.size) { throw "$($a.kind): size $len != $($a.size)" }
    if ($hash -ne $a.sha256) { throw "$($a.kind): SHA256 mismatch" }
    Write-Host "OK  $($a.kind)  $len bytes  $hash"
}
Write-Host "Release v$Version verified."
