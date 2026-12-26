# Télécharge FFmpeg (variante win64-lgpl, BtbN FFmpeg-Builds), vérifie son
# empreinte SHA-256, et place ffmpeg.exe / ffprobe.exe dans vendor\ffmpeg.
#
# Jamais la variante gpl ni nonfree : elles contiendraient libx264/libx265,
# incompatibles avec la licence LGPL de ce projet (voir CLAUDE.md).
#
# L'empreinte ci-dessous a été vérifiée à la main sur la page de version de
# BtbN FFmpeg-Builds le 27 décembre 2026. Si le fichier venait à disparaître
# du site (ça arrive, les anciennes versions ne sont pas gardées), il faudra
# noter une nouvelle version et une nouvelle empreinte ici.

$ErrorActionPreference = "Stop"

$Version = "n9.1"
$Url = "https://github.com/FFmpeg-Builds/FFmpeg-Builds/releases/download/latest/ffmpeg-$Version-latest-win64-lgpl-9.1.zip"
$ExpectedSha256 = "07b49236d3823934603db0e3eb04b0b02467daad0b1894b3e1d9e689844bea95"

$RepoRoot = Split-Path -Parent $PSScriptRoot
$VendorDir = Join-Path $RepoRoot "vendor\ffmpeg"
$DownloadsDir = Join-Path $RepoRoot "build\downloads"
$ZipPath = Join-Path $DownloadsDir "ffmpeg-$Version-win64-lgpl.zip"

New-Item -ItemType Directory -Force -Path $DownloadsDir | Out-Null
New-Item -ItemType Directory -Force -Path $VendorDir | Out-Null

if ((Test-Path "$VendorDir\ffmpeg.exe") -and (Test-Path "$VendorDir\ffprobe.exe")) {
    Write-Host "FFmpeg est déjà présent dans $VendorDir, rien à faire."
    exit 0
}

Write-Host "Téléchargement de FFmpeg $Version (win64-lgpl) depuis BtbN FFmpeg-Builds..."
Invoke-WebRequest -Uri $Url -OutFile $ZipPath

Write-Host "Vérification de l'empreinte SHA-256..."
$ActualSha256 = (Get-FileHash -Path $ZipPath -Algorithm SHA256).Hash.ToLower()
if ($ActualSha256 -ne $ExpectedSha256) {
    Write-Error "Empreinte invalide pour $ZipPath. Attendue : $ExpectedSha256, obtenue : $ActualSha256. Ce n'est pas le fichier vérifié pour ce projet : arrêt."
    exit 1
}
Write-Host "Empreinte vérifiée : $ActualSha256"

$ExtractDir = Join-Path $DownloadsDir "extracted"
if (Test-Path $ExtractDir) {
    Remove-Item -Recurse -Force $ExtractDir
}
Expand-Archive -Path $ZipPath -DestinationPath $ExtractDir

$ExtractedRoot = Get-ChildItem -Path $ExtractDir -Directory | Select-Object -First 1
if ($null -eq $ExtractedRoot) {
    Write-Error "Dossier attendu introuvable après extraction de $ZipPath."
    exit 1
}
$BinDir = Join-Path $ExtractedRoot.FullName "bin"

if (-not (Test-Path "$BinDir\ffmpeg.exe") -or -not (Test-Path "$BinDir\ffprobe.exe")) {
    Write-Error "ffmpeg.exe ou ffprobe.exe introuvable dans l'archive extraite ($BinDir)."
    exit 1
}

Copy-Item "$BinDir\ffmpeg.exe" -Destination $VendorDir -Force
Copy-Item "$BinDir\ffprobe.exe" -Destination $VendorDir -Force

Write-Host "FFmpeg $Version installé dans $VendorDir"
& "$VendorDir\ffmpeg.exe" -version | Select-String -Pattern "^ffmpeg version"

if (& "$VendorDir\ffmpeg.exe" -version | Select-String -Pattern "--enable-gpl|--enable-nonfree") {
    Write-Error "Ce FFmpeg a été compilé avec une option GPL ou non libre : interdit par le cahier des charges."
    exit 1
}
