# Сборка SaveGuard в один self-contained exe (win-x64).
# Результат: src/SaveGuard.App/bin/Release/net8.0-windows/win-x64/publish/SaveGuard.App.exe
#
# Запуск: powershell -ExecutionPolicy Bypass -File tools/publish.ps1

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot

Write-Host "Публикация SaveGuard (Release, win-x64, single-file)..." -ForegroundColor Cyan

dotnet publish "$root/src/SaveGuard.App/SaveGuard.App.csproj" `
    -c Release `
    -r win-x64 `
    --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true `
    -p:DebugType=none

if ($LASTEXITCODE -ne 0) {
    Write-Host "Публикация не удалась." -ForegroundColor Red
    exit $LASTEXITCODE
}

$publishDir = Join-Path $root "src/SaveGuard.App/bin/Release/net8.0-windows10.0.17763.0/win-x64/publish"
$exe = Join-Path $publishDir "SaveGuard.App.exe"

Write-Host ""
Write-Host "Готово:" -ForegroundColor Green
Get-ChildItem $publishDir | Select-Object Name, @{Name='МБ';Expression={[math]::Round($_.Length / 1MB, 2)}}
Write-Host ""
Write-Host "Запуск: $exe" -ForegroundColor Cyan
