# Builds a clean release zip of the mod: dist\BorrowedTime-<version>.zip
# The zip holds one top-level BorrowedTime folder, ready to drop into a Mods folder.
#
# Usage (from this folder):   .\package.ps1
#                             .\package.ps1 -IncludePdb      (keep .pdb files for exact line numbers in error logs)
#
# It builds into dist\ rather than your game's Mods folder, so the zip always gets the default
# settings.xml from Mod\, never the one you've been editing while testing.
param([switch]$IncludePdb)

$ErrorActionPreference = 'Stop'
$root    = $PSScriptRoot
$staging = Join-Path $root 'dist\BorrowedTime'

[xml]$info = Get-Content (Join-Path $root 'Mod\ModInfo.xml')
$version = $info.xml.Version.value
$zip     = Join-Path $root "dist\BorrowedTime-$version.zip"

if (Test-Path $staging) { Remove-Item $staging -Recurse -Force }
if (Test-Path $zip)     { Remove-Item $zip -Force }

dotnet build (Join-Path $root 'BorrowedTime.sln') -c Release "-p:ModOutDir=$staging"
if ($LASTEXITCODE -ne 0) { throw "Build failed." }

if (-not $IncludePdb) { Get-ChildItem $staging -Recurse -Filter *.pdb | Remove-Item -Force }

Compress-Archive -Path $staging -DestinationPath $zip
Write-Host ""
Write-Host "Packaged $zip"
Get-ChildItem $staging -Recurse -File | ForEach-Object { "  " + $_.FullName.Substring($staging.Length - 'BorrowedTime'.Length) }
