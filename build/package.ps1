<#
.SYNOPSIS
  Builds the portable release zip: self-contained win-x64 publish + pinned engines + licences.

.DESCRIPTION
  Steps:
    1. build/fetch-deps.ps1 (engines and fonts, every file hash-checked against deps.lock.json)
    2. dotnet test (Release)
    3. dotnet publish -c Release -r win-x64 --self-contained (WPF does not support trimming); the service into the same folder
    4. engines/ is verified again against deps.lock.json inside the publish folder
    5. portable.flag, LICENSE, THIRD_PARTY_NOTICES.md, SHA256SUMS.txt (every file in the package)
    6. artifacts/release/Ferrydpi-<version>-win-x64-portable.zip and its .sha256
    7. artifacts/release/Ferrydpi-<version>-win-x64-setup.exe (Inno Setup 6) and its .sha256

.PARAMETER AllowMissingEngines
  Development only: package without engines (the app then shows the "engine files missing" error).
  The zip name gets a "-noengines" suffix so it can never be mistaken for a release.

.PARAMETER ReadyToRun
  Precompile with ReadyToRun. Off by default: measured on v0.1.0 the window appeared in ~0.8 s
  either way, while the zip grew from 69 MB to 78 MB (see docs/DECISIONS.md).
#>
[CmdletBinding()]
param(
    [switch]$AllowMissingEngines,
    [switch]$ReadyToRun,
    [switch]$SkipTests,
    [switch]$SkipInstaller
)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$root = Split-Path -Parent $PSScriptRoot
$version = ([xml](Get-Content (Join-Path $root 'Directory.Build.props') -Raw)).Project.PropertyGroup.Version | Select-Object -First 1
if (-not $version) { throw 'Version not found in Directory.Build.props' }

Write-Host "Ferrydpi $version"

# 1. Pinned dependencies.
if ($AllowMissingEngines) { & (Join-Path $PSScriptRoot 'fetch-deps.ps1') -SkipEngines }
else { & (Join-Path $PSScriptRoot 'fetch-deps.ps1') }

# 2. Tests.
if (-not $SkipTests) {
    dotnet test (Join-Path $root 'Ferrydpi.sln') -c Release -nologo
    if ($LASTEXITCODE -ne 0) { throw 'Tests failed' }
}

# 3. Publish.
$release = Join-Path $root 'artifacts/release'
$name = "Ferrydpi-$version-win-x64-portable" + ($(if ($AllowMissingEngines) { '-noengines' } else { '' }))
$stage = Join-Path $release $name
# A tester may have run Ferrydpi from the previous stage folder: keep its settings and logs (never packaged).
$keptData = $null
if (Test-Path (Join-Path $stage 'data')) {
    $keptData = Join-Path $release ("data-kept-" + [guid]::NewGuid().ToString("N")) # same volume: Move-Item cannot move folders across drives
    Move-Item -LiteralPath (Join-Path $stage 'data') -Destination $keptData
    Write-Host "Kept the tester's data folder at $keptData (put back after packaging)"
}
if (Test-Path $stage) { Remove-Item -Recurse -Force $stage }
New-Item -ItemType Directory -Force -Path $stage | Out-Null

$r2r = if ($ReadyToRun) { 'true' } else { 'false' }
dotnet publish (Join-Path $root 'src/Ferrydpi.App/Ferrydpi.App.csproj') -c Release -r win-x64 --self-contained true `
    -p:PublishTrimmed=false -p:PublishReadyToRun=$r2r -p:DebugType=none -p:GenerateDocumentationFile=false -o $stage -nologo
if ($LASTEXITCODE -ne 0) { throw 'Publish failed' }
# The optional Windows service lives next to Ferrydpi.exe (same runtime, same engines folder).
dotnet publish (Join-Path $root 'src/Ferrydpi.Service/Ferrydpi.Service.csproj') -c Release -r win-x64 --self-contained true `
    -p:PublishTrimmed=false -p:PublishReadyToRun=$r2r -p:DebugType=none -p:GenerateDocumentationFile=false -o $stage -nologo
if ($LASTEXITCODE -ne 0) { throw 'Service publish failed' }
# Portable updates are applied by the updater shipped with the NEW version (runs from its staging folder).
dotnet publish (Join-Path $root 'src/Ferrydpi.Updater/Ferrydpi.Updater.csproj') -c Release -r win-x64 --self-contained true `
    -p:PublishTrimmed=false -p:PublishReadyToRun=$r2r -p:DebugType=none -p:GenerateDocumentationFile=false -o $stage -nologo
if ($LASTEXITCODE -ne 0) { throw 'Updater publish failed' }

# 4. Engines must match the lock file byte for byte.
$lock = Get-Content (Join-Path $root 'deps.lock.json') -Raw | ConvertFrom-Json
foreach ($engine in $lock.engines) {
    foreach ($file in $engine.files) {
        $path = Join-Path $stage ('engines/' + $file.to)
        if (-not (Test-Path -LiteralPath $path)) {
            if ($AllowMissingEngines) { Write-Warning "Missing engine file (allowed): $($file.to)"; continue }
            throw "Missing engine file: $($file.to)"
        }
        $hash = (Get-FileHash -Algorithm SHA256 -LiteralPath $path).Hash.ToLowerInvariant()
        if ($hash -ne $file.sha256) { throw "Hash mismatch in package: $($file.to)" }
    }
}

# 5. Portable marker and checksums of everything inside the package.
Set-Content -LiteralPath (Join-Path $stage 'portable.flag') -Value 'Ferrydpi keeps settings and logs in the "data" folder next to Ferrydpi.exe.' -Encoding utf8
$sums = Get-ChildItem -LiteralPath $stage -Recurse -File |
    Where-Object { $_.Name -ne 'SHA256SUMS.txt' } |
    Sort-Object FullName |
    ForEach-Object {
        $relative = $_.FullName.Substring($stage.Length + 1).Replace('\', '/')
        '{0}  {1}' -f (Get-FileHash -Algorithm SHA256 -LiteralPath $_.FullName).Hash.ToLowerInvariant(), $relative
    }
[IO.File]::WriteAllLines((Join-Path $stage 'SHA256SUMS.txt'), [string[]]$sums)

# 6. Zip (a top-level folder keeps the user's Downloads tidy) and its checksum.
$zip = Join-Path $release "$name.zip"
if (Test-Path $zip) { Remove-Item -Force $zip }
Compress-Archive -Path $stage -DestinationPath $zip -CompressionLevel Optimal
$zipHash = (Get-FileHash -Algorithm SHA256 -LiteralPath $zip).Hash.ToLowerInvariant()
Set-Content -LiteralPath "$zip.sha256" -Value "$zipHash  $name.zip" -Encoding ascii -NoNewline
if ($keptData) { Move-Item -LiteralPath $keptData -Destination (Join-Path $stage 'data') }

$sizeMb = [math]::Round((Get-Item $zip).Length / 1MB, 1)
Write-Host "Package: $zip ($sizeMb MB)"
Write-Host "SHA256:  $zipHash"

# 7. Installer (Inno Setup 6). Built from the same folder; portable.flag and the checksum list are excluded.
if (-not $SkipInstaller) {
    $iscc = @(
        (Get-Command iscc.exe -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Source),
        "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
        "$env:ProgramFiles\Inno Setup 6\ISCC.exe",
        "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
    ) | Where-Object { $_ -and (Test-Path -LiteralPath $_) } | Select-Object -First 1
    if (-not $iscc) { throw 'Inno Setup 6 (ISCC.exe) not found; install it or pass -SkipInstaller' }
    $suffix = $(if ($AllowMissingEngines) { '-noengines' } else { '' })
    & $iscc /Q "/DAppVersion=$version" "/DSourceDir=$stage" (Join-Path $root 'installer/Ferrydpi.iss')
    if ($LASTEXITCODE -ne 0) { throw 'Installer build failed' }
    $setup = Join-Path $release "Ferrydpi-$version-win-x64-setup.exe"
    if ($suffix) {
        $renamed = Join-Path $release "Ferrydpi-$version-win-x64-setup$suffix.exe"
        Move-Item -Force $setup $renamed
        $setup = $renamed
    }
    $setupHash = (Get-FileHash -Algorithm SHA256 -LiteralPath $setup).Hash.ToLowerInvariant()
    Set-Content -LiteralPath "$setup.sha256" -Value "$setupHash  $(Split-Path -Leaf $setup)" -Encoding ascii -NoNewline
    Write-Host "Installer: $setup ($([math]::Round((Get-Item $setup).Length / 1MB, 1)) MB)"
}

# 8. One checksum list for the release page (zip + installer).
$assets = Get-ChildItem -LiteralPath $release -File | Where-Object { $_.Name -like "Ferrydpi-$version-*" -and $_.Extension -in '.zip', '.exe' }
$lines = $assets | ForEach-Object { "$((Get-FileHash -Algorithm SHA256 -LiteralPath $_.FullName).Hash.ToLowerInvariant())  $($_.Name)" }
[IO.File]::WriteAllLines((Join-Path $release 'SHA256SUMS.txt'), [string[]]$lines)
