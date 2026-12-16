# Build SaveGuard release: installer (Setup.exe) + portable zip + update package.
#
# Output: artifacts/releases/
#   - SaveGuard-win-Setup.exe    (installer)
#   - SaveGuard-win-Portable.zip (portable)
#   - *.nupkg, RELEASES, *.json  (files used for auto-update)
#
# Usage: powershell -ExecutionPolicy Bypass -File tools/pack-release.ps1 -Version 2.1.0

param(
    [Parameter(Mandatory = $true)]
    [string]$Version,
    [string]$Channel = "win"
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$releasesDir = Join-Path $root "artifacts/releases"

Write-Host "Building SaveGuard $Version (win-x64)..." -ForegroundColor Cyan

# 1. Publish. For correct delta updates Velopack publishes a normal folder
#    (not single-file).
$projectVersion = ([xml](Get-Content -Raw (Join-Path $root "Directory.Build.props"))).SelectSingleNode('/Project/PropertyGroup/Version').InnerText
if ($Version -ne $projectVersion) { throw "Version $Version does not match Directory.Build.props" }
$publishDir = Join-Path $root ("obj/pack-" + [guid]::NewGuid().ToString("N"))
dotnet publish "$root/src/SaveGuard.Avalonia/SaveGuard.Avalonia.csproj" `
    -c Release `
    -r win-x64 `
    --self-contained true `
    -p:StableWindowsRelease=true `
    -p:PublishSingleFile=false `
    -p:DebugType=none `
    -o $publishDir

if ($LASTEXITCODE -ne 0) { throw "Publish failed." }
if (!(Test-Path "$publishDir/SaveGuard.App.exe") -or !(Test-Path "$publishDir/SaveGuard.Avalonia.dll")) {
    throw "Windows entry point missing."
}

# 2. Pack with Velopack CLI (vpk).
$vpk = Join-Path $env:USERPROFILE ".dotnet/tools/vpk.exe"
if (!(Test-Path $vpk)) {
    Write-Host "Installing Velopack CLI..." -ForegroundColor Yellow
    dotnet tool install -g vpk --version 1.2.161 | Out-Null
}

& $vpk pack `
    --packId SaveGuard `
    --packVersion $Version `
    --packDir $publishDir `
    --mainExe SaveGuard.App.exe `
    --outputDir $releasesDir `
    --channel $Channel `
    --runtime win-x64 `
    --packTitle "SaveGuard" `
    --packAuthors "Kotbuz" `
    --icon "$root/src/SaveGuard.Avalonia/Resources/saveguard.ico"

if ($LASTEXITCODE -ne 0) { throw "Pack failed." }

Write-Host ""
Write-Host "Done. Release files:" -ForegroundColor Green
Get-ChildItem $releasesDir | Select-Object Name, @{Name='SizeMB';Expression={[math]::Round($_.Length / 1MB, 2)}}
