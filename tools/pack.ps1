<#
.SYNOPSIS
  Builds the download: a self-contained, single-file TomatoTower.exe for Windows x64 (runs
  without .NET installed) plus a short README.txt, zipped as dist/TomatoTower-windows.zip.
.EXAMPLE
  ./tools/pack.ps1 -Version 1.0.42
#>
param(
    [string] $Version = '1.0.0',
    [string] $OutDir = 'dist'
)
$ErrorActionPreference = 'Stop'

$root = Split-Path $PSScriptRoot -Parent
$out = Join-Path $root $OutDir
$publish = Join-Path $out 'publish'
$zip = Join-Path $out 'TomatoTower-windows.zip'
Remove-Item $publish, $zip -Recurse -Force -ErrorAction SilentlyContinue

dotnet publish (Join-Path $root 'src/TomatoTower.App/TomatoTower.App.csproj') `
    -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true `
    -p:DebugType=none `
    -p:Version=$Version `
    -o $publish
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed with exit code $LASTEXITCODE" }

$readme = @"
Tomato Tower $Version
A Pomodoro timer that stacks a block on today's tower for every work session you finish.

To start: double-click TomatoTower.exe. Nothing to install, and .NET is not needed.
Windows may say it protected your PC (the app isn't code-signed): click "More info", then "Run anyway".

Needs Windows 10 or 11, 64-bit (x64).
Your tasks and sessions are saved in %APPDATA%\TomatoTower\data.json.

Latest version: https://github.com/glenwrhodes/TomatoTower/releases/latest

$([char]0xA9) 2026 Tiny Moosh Games Inc.
"@
Set-Content -Path (Join-Path $publish 'README.txt') -Value $readme -Encoding utf8

Compress-Archive -Path (Join-Path $publish '*') -DestinationPath $zip -CompressionLevel Optimal
Write-Host "Packed $zip ($([math]::Round((Get-Item $zip).Length / 1MB, 1)) MB)"
