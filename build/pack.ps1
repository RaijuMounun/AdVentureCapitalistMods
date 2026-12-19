# Packs the plugin DLLs and INSTALL.txt into dist/AdVentureCapitalistMods-<label>.zip.
# The zip mirrors the game folder: BepInEx/plugins/<Plugin>/*.dll, so players can merge it in.
# Builds in Release first unless -SkipBuild (the build needs the game installed, see build/Game.props).
param([string]$Label = (Get-Date -Format 'yyyy-MM-dd'), [switch]$SkipBuild)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
Set-Location $root

if (-not $SkipBuild) {
    dotnet build AdVentureCapitalistMods.slnx -c Release | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
}

# AC.Logic.dll ships once, with AC.Core; the other plugins reference it with Private=false.
$files = [ordered]@{
    'AC.Core'  = @('src/AC.Core/bin/Release/AC.Core.dll', 'src/AC.Core/bin/Release/AC.Logic.dll')
    'AC.Auto'  = @('src/AC.Auto/bin/Release/AC.Auto.dll')
    'AC.Speed' = @('src/AC.Speed/bin/Release/AC.Speed.dll')
    'AC.QoL'   = @('src/AC.QoL/bin/Release/AC.QoL.dll')
}

$stage = Join-Path $root 'dist/stage'
Remove-Item $stage -Recurse -Force -ErrorAction SilentlyContinue
foreach ($plugin in $files.Keys) {
    $dir = Join-Path $stage "BepInEx/plugins/$plugin"
    New-Item -ItemType Directory -Force $dir | Out-Null
    foreach ($f in $files[$plugin]) {
        if (-not (Test-Path $f)) { throw "Missing $f; build first" }
        Copy-Item $f $dir
    }
}
Copy-Item "$PSScriptRoot/INSTALL.txt" $stage

$zip = Join-Path $root "dist/AdVentureCapitalistMods-$Label.zip"
Remove-Item $zip -ErrorAction SilentlyContinue
Compress-Archive -Path (Join-Path $stage '*') -DestinationPath $zip
Remove-Item $stage -Recurse -Force
Write-Output $zip
