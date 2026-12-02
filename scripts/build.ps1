param(
    [ValidateSet("Debug", "Release")]
    [string]$Configuration = "Release",
    [string]$GameDir = "K:\SteamLibrary\steamapps\common\Cities Skylines II"
)

$ErrorActionPreference = "Stop"
$repoRoot = Split-Path -Parent $PSScriptRoot
$csproj = Join-Path $repoRoot "LightHeavyIndustry.csproj"

$localDotnet = Join-Path $env:LOCALAPPDATA "Microsoft\dotnet\dotnet.exe"
$dotnet = if (Test-Path $localDotnet) { $localDotnet } else { "dotnet" }

Write-Host "Using dotnet: $dotnet"
& $dotnet build $csproj -c $Configuration /p:GameDir="$GameDir"

$outDir = Join-Path $repoRoot "bin\$Configuration\net48"
$dllPath = Join-Path $outDir "LightHeavyIndustry.dll"
$uiDir = Join-Path $outDir "UI"

if (!(Test-Path $dllPath)) {
    throw "Build succeeded but DLL not found at $dllPath"
}

$svgCount = if (Test-Path $uiDir) { (Get-ChildItem $uiDir -Filter "*.svg").Count } else { 0 }
if ($svgCount -lt 3) {
    throw "Expected 3 SVG icons in $uiDir, found $svgCount"
}

Write-Host "Build verified: $dllPath ($svgCount UI SVG files)"
