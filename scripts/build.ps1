# Fabrique l'installateur complet en une seule commande (voir docs\CAHIER_DES_CHARGES.md,
# section « Fabriquer l'installateur ») :
#   1. Télécharge et vérifie FFmpeg.
#   2. Lance les tests.
#   3. Publie le logiciel (.NET et FFmpeg inclus, pour win-x64).
#   4. Fabrique l'installateur avec Inno Setup.
#
# Exige Inno Setup 7 installé (ISCC.exe dans le PATH, ou dans son dossier
# habituel sous Program Files).

$ErrorActionPreference = "Stop"
$RepoRoot = Split-Path -Parent $PSScriptRoot
Set-Location $RepoRoot

Write-Host "=== 1/4 : FFmpeg ===" -ForegroundColor Cyan
& "$RepoRoot\scripts\get-ffmpeg.ps1"
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "=== 2/4 : Tests ===" -ForegroundColor Cyan
dotnet test "$RepoRoot\tests\FauconConvert.Core.Tests\FauconConvert.Core.Tests.csproj" --configuration Release
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "=== 3/4 : Publication (win-x64, .NET inclus) ===" -ForegroundColor Cyan
dotnet publish "$RepoRoot\src\FauconConvert.App\FauconConvert.App.csproj" `
    --configuration Release `
    --runtime win-x64 `
    --self-contained true `
    -p:PublishSingleFile=false `
    --output "$RepoRoot\publish\FauconConvert"
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "=== 4/4 : Installateur (Inno Setup) ===" -ForegroundColor Cyan
$Iscc = Get-Command "ISCC.exe" -ErrorAction SilentlyContinue
if ($null -eq $Iscc) {
    $CandidatePaths = @(
        "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
        "$env:ProgramFiles\Inno Setup 6\ISCC.exe"
    )
    $Found = $CandidatePaths | Where-Object { Test-Path $_ } | Select-Object -First 1
    if ($null -eq $Found) {
        Write-Error "ISCC.exe introuvable. Installez Inno Setup 7 (https://jrsoftware.org/isdl.php) ou ajoutez-le au PATH."
        exit 1
    }
    $IsccPath = $Found
} else {
    $IsccPath = $Iscc.Source
}

& $IsccPath "$RepoRoot\installer\FauconConvert.iss"
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "Terminé : voir build\installer\FauconConvert-Setup-*.exe" -ForegroundColor Green
