param(
    [string]$LocalLow = (Join-Path $env:USERPROFILE "AppData\LocalLow\Colossal Order\Cities Skylines II")
)

$ErrorActionPreference = "Stop"
$logsDir = Join-Path $LocalLow "Logs"

Write-Host "=== LightHeavyIndustry Log Diagnostics ==="
$modLog = Get-ChildItem -Path $logsDir -Filter "*LightHeavyIndustry*" -ErrorAction SilentlyContinue | Sort-Object LastWriteTime -Descending | Select-Object -First 1
if ($modLog) {
    Write-Host "--- $($modLog.Name) ---"
    Get-Content $modLog.FullName
} else {
    Write-Host "WARNING: No LightHeavyIndustry log file found in $logsDir"
}

foreach ($logName in @("Modding.log", "UI.log")) {
    $path = Join-Path $logsDir $logName
    if (Test-Path $path) {
        $hits = Select-String -Path $path -Pattern "LightHeavyIndustry|Exception|Error" -CaseSensitive:$false
        Write-Host "--- $logName (matches: $($hits.Count)) ---"
        $hits | Select-Object -First 20 | ForEach-Object { $_.Line }
    }
}

$playerLog = Join-Path $LocalLow "Player.log"
if (Test-Path $playerLog) {
    $hits = Select-String -Path $playerLog -Pattern "LightHeavyIndustry|MissingMethodException|TypeLoadException|MissingFieldException"
    Write-Host "--- Player.log (matches: $($hits.Count)) ---"
    $hits | Select-Object -First 20 | ForEach-Object { $_.Line }
}
