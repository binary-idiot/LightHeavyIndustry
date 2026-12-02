param(
    [string]$ModsRoot = (Join-Path $env:USERPROFILE "AppData\LocalLow\Colossal Order\Cities Skylines II\Mods")
)

$ErrorActionPreference = "Stop"
$deployDir = Join-Path $ModsRoot "LightHeavyIndustry"

if (Test-Path $deployDir) {
    Remove-Item -Path $deployDir -Recurse -Force
    Write-Host "Removed local mod deployment: $deployDir"
} else {
    Write-Host "No local mod deployment found at: $deployDir"
}
