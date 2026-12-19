# Packs and publishes a GitHub Release: pwsh build/release.ps1 1.0.0 [-SkipBuild] [-Draft]
# Runs locally, not in CI: the plugins build against the installed game's DLLs.
param([Parameter(Mandatory)][string]$Version, [switch]$SkipBuild, [switch]$Draft)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
Set-Location $root

if (git status --porcelain) { throw 'Working tree is not clean; commit first.' }
if ((git branch --show-current) -ne 'main') { throw 'Release from main.' }
$tag = "v$Version"
$zip = & "$PSScriptRoot/pack.ps1" -Label $tag -SkipBuild:$SkipBuild

$ghArgs = @('release', 'create', $tag, $zip, '--target', 'main', '--title', $tag, '--notes-file', "$PSScriptRoot/RELEASE_NOTES.md")
if ($Draft) { $ghArgs += '--draft' }
gh @ghArgs
if ($LASTEXITCODE -ne 0) { throw 'gh release create failed' }
