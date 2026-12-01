# ============================================================================
# A Project by Studio DLLusion (https://www.dllusion.com)
# Required Notice: Copyright (c) 2026 DLLusion (https://www.dllusion.com) / .keng (https://www.youtube.com/channel/UC4IqXVd9iyJKWGw0u-aQWBg)
#
# Created for the free community, against corporate exploitation.
# Studio name "DLLusion", website "www.dllusion.com", author name ".keng"
# and the official YouTube channel link must remain intact and unaltered
# in all copies and derivative works.
# ============================================================================

$ErrorActionPreference = "Stop"
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$appVersion = "1.0.0"

# 1. Clean old build outputs so every release is built from scratch
Write-Host "[build:installer] Cleaning old bin/, obj/, artifacts/, and previous EXEs..."
foreach ($dir in @(
    (Join-Path $repoRoot "artifacts"),
    (Join-Path $repoRoot "src\Pwm.Core\bin"),
    (Join-Path $repoRoot "src\Pwm.Core\obj"),
    (Join-Path $repoRoot "src\Pwm.App\bin"),
    (Join-Path $repoRoot "src\Pwm.App\obj"),
    (Join-Path $repoRoot "tests\Pwm.Core.Tests\bin"),
    (Join-Path $repoRoot "tests\Pwm.Core.Tests\obj")
)) {
    if (Test-Path $dir) { Remove-Item $dir -Recurse -Force }
}
foreach ($oldExe in @(
    (Join-Path $repoRoot "PWM.exe"),
    (Join-Path $repoRoot "PWM-Setup.exe")
)) {
    if (Test-Path $oldExe) { Remove-Item $oldExe -Force }
}

# 2. Run unit tests + build clean self-contained PWM.exe
& (Join-Path $PSScriptRoot "build-exe.ps1")
if ($LASTEXITCODE -ne 0) { throw "build-exe.ps1 failed." }

# 3. Locate makensis.exe (PATH, Program Files, or local Tauri NSIS cache)
$makensis = $null
$cmd = Get-Command makensis -ErrorAction SilentlyContinue
if ($cmd) { $makensis = $cmd.Source }
if (-not $makensis) {
    foreach ($candidate in @(
        (Join-Path $env:LOCALAPPDATA "tauri\NSIS\makensis.exe"),
        "C:\Program Files (x86)\NSIS\makensis.exe",
        "C:\Program Files\NSIS\makensis.exe"
    )) {
        if (Test-Path $candidate) { $makensis = $candidate; break }
    }
}
if (-not $makensis) { throw "NSIS (makensis.exe) was not found." }

# 4. Build PWM-Setup.exe with solid LZMA compression
$nsiPath = Join-Path $PSScriptRoot "installer.nsi"
$exePath = Join-Path $repoRoot "PWM.exe"
$iconPath = Join-Path $repoRoot "src\Pwm.App\Assets\pwm.ico"
$licensePath = Join-Path $repoRoot "LICENSE"
$noticePath = Join-Path $repoRoot "NOTICE"
$outFile = Join-Path $repoRoot "PWM-Setup.exe"

Write-Host "[build:installer] Compiling PWM-Setup.exe using $makensis..."
& $makensis `
    "/DAPP_VERSION=$appVersion" `
    "/DEXE_PATH=$exePath" `
    "/DICON_PATH=$iconPath" `
    "/DLICENSE_PATH=$licensePath" `
    "/DNOTICE_PATH=$noticePath" `
    "/DOUT_FILE=$outFile" `
    $nsiPath

if ($LASTEXITCODE -ne 0) { throw "makensis failed with exit code $LASTEXITCODE" }

$setupSize = [Math]::Round(((Get-Item $outFile).Length / 1MB), 2)
$setupSha = (Get-FileHash $outFile -Algorithm SHA256).Hash
$exeSize = [Math]::Round(((Get-Item $exePath).Length / 1MB), 2)
$exeSha = (Get-FileHash $exePath -Algorithm SHA256).Hash

Write-Host "[build:installer] PWM.exe       : $exeSize MB | SHA-256: $exeSha"
Write-Host "[build:installer] PWM-Setup.exe : $setupSize MB | SHA-256: $setupSha"
