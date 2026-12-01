# ============================================================================
# A Project by Studio DLLusion (https://www.dllusion.com)
# Required Notice: Copyright (c) 2026 DLLusion (https://www.dllusion.com) / .keng (https://www.youtube.com/channel/UC4IqXVd9iyJKWGw0u-aQWBg)
#
# Created for the free community, against corporate exploitation.
# Studio name "DLLusion", website "www.dllusion.com", author name ".keng"
# and the official YouTube channel link must remain intact and unaltered
# in all copies and derivative works.
# ============================================================================

param(
    [switch]$FrameworkDependent
)

$ErrorActionPreference = "Stop"
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$publishDir = Join-Path $repoRoot "artifacts\publish"

Write-Host "[build:exe] Running full Release unit test suite..."
dotnet test (Join-Path $repoRoot "tests\Pwm.Core.Tests\Pwm.Core.Tests.csproj") -c Release --nologo
if ($LASTEXITCODE -ne 0) { throw "Unit tests failed." }

if (Test-Path $publishDir) { Remove-Item $publishDir -Recurse -Force }

$sc = if ($FrameworkDependent) { "false" } else { "true" }
Write-Host "[build:exe] Publishing standalone Windows x64 single-file executable (SelfContained=$sc)..."

$publishArgs = @(
    "publish",
    (Join-Path $repoRoot "src\Pwm.App\Pwm.App.csproj"),
    "-c", "Release",
    "-r", "win-x64",
    "--self-contained", $sc,
    "-p:PublishSingleFile=true",
    "-p:DebugType=none",
    "-p:DebugSymbols=false",
    "-p:PathMap=$repoRoot=/pwm",
    "-o", $publishDir
)
if (-not $FrameworkDependent) {
    $publishArgs += "-p:IncludeNativeLibrariesForSelfExtract=true"
    $publishArgs += "-p:EnableCompressionInSingleFile=true"
}

& dotnet @publishArgs
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed." }

$builtExe = Join-Path $publishDir "PWM.exe"
$targetExe = Join-Path $repoRoot "PWM.exe"
Copy-Item $builtExe $targetExe -Force

$sizeMb = [Math]::Round(((Get-Item $targetExe).Length / 1MB), 2)
$sha256 = (Get-FileHash $targetExe -Algorithm SHA256).Hash
Write-Host "[build:exe] Output: $targetExe ($sizeMb MB)"
Write-Host "[build:exe] SHA-256: $sha256"
