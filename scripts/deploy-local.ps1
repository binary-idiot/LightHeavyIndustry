param(
    [ValidateSet("Debug", "Release")]
    [string]$Configuration = "Release",
    [string]$ModsRoot = (Join-Path $env:USERPROFILE "AppData\LocalLow\Colossal Order\Cities Skylines II\Mods")
)

$ErrorActionPreference = "Stop"
$repoRoot = Split-Path -Parent $PSScriptRoot
$outDir = Join-Path $repoRoot "bin\$Configuration\net48"
$dllPath = Join-Path $outDir "LightHeavyIndustry.dll"
$uiSource = Join-Path $outDir "UI"

if (!(Test-Path $dllPath)) {
    throw "Build output not found at $dllPath. Run scripts\build.ps1 first."
}

$deployDir = Join-Path $ModsRoot "LightHeavyIndustry"
$deployUiDir = Join-Path $deployDir "UI"

New-Item -ItemType Directory -Path $deployUiDir -Force | Out-Null
Copy-Item -Path $dllPath -Destination (Join-Path $deployDir "LightHeavyIndustry.dll") -Force

$pdbPath = Join-Path $outDir "LightHeavyIndustry.pdb"
if (Test-Path $pdbPath) {
    Copy-Item -Path $pdbPath -Destination (Join-Path $deployDir "LightHeavyIndustry.pdb") -Force
}

if (Test-Path $uiSource) {
    Copy-Item -Path (Join-Path $uiSource "*") -Destination $deployUiDir -Recurse -Force
}

Write-Host "Deployed LightHeavyIndustry to: $deployDir"
Get-ChildItem -Path $deployDir -Recurse -File | Select-Object FullName, Length | Format-Table -AutoSize
