<#
.SYNOPSIS
  Tests the download the way a user gets it: unzips TomatoTower-windows.zip into a new, empty
  folder and checks that
    - the zip holds exactly TomatoTower.exe and README.txt (no loose DLLs to lose);
    - the exe carries the .NET runtime and WPF inside it (a self-contained bundle includes
      System.Private.CoreLib.dll and PresentationFramework.dll; a build that needs .NET installed
      does not);
    - the exe passes --check from that folder, with DOTNET_ROOT pointed at an empty folder;
    - the exe can render a frame (--frames), as the video tools need.
  Throws on the first failure. The temporary folder is deleted afterwards.
.EXAMPLE
  ./tools/verify_package.ps1 -Zip dist/TomatoTower-windows.zip
#>
param([Parameter(Mandatory)] [string] $Zip)
$ErrorActionPreference = 'Stop'

$Zip = (Resolve-Path $Zip).Path
$dir = Join-Path ([IO.Path]::GetTempPath()) ('TomatoTower-pkgtest-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $dir | Out-Null
$savedRoot = $env:DOTNET_ROOT
try {
    Write-Host "Unzipping into empty folder $dir"
    Expand-Archive -Path $Zip -DestinationPath $dir

    $files = @(Get-ChildItem $dir -Recurse -File | ForEach-Object { $_.FullName.Substring($dir.Length + 1) } | Sort-Object)
    if (($files -join ',') -ne 'README.txt,TomatoTower.exe') {
        throw "zip should hold only README.txt and TomatoTower.exe, but holds: $($files -join ', ')"
    }

    $exe = Join-Path $dir 'TomatoTower.exe'
    $sizeMb = (Get-Item $exe).Length / 1MB
    if ($sizeMb -lt 40) { throw ("TomatoTower.exe is only {0:0.0} MB: the .NET runtime is not bundled" -f $sizeMb) }

    $bytes = [IO.File]::ReadAllBytes($exe)
    $text = [Text.Encoding]::Latin1.GetString($bytes)
    foreach ($name in 'System.Private.CoreLib.dll', 'PresentationFramework.dll') {
        if (-not $text.Contains($name)) { throw "TomatoTower.exe does not bundle $name, so it would need .NET installed" }
    }
    Write-Host ("Self-contained single file: {0:0.0} MB, runtime and WPF bundled" -f $sizeMb)

    # Point the .NET host at an empty folder; a self-contained exe never looks there.
    $env:DOTNET_ROOT = Join-Path $dir 'no-dotnet-here'
    & (Join-Path $PSScriptRoot 'run_check.ps1') -Exe $exe

    $frames = Join-Path $dir 'frames'
    & (Join-Path $PSScriptRoot 'run_check.ps1') -Exe $exe -Arguments @('--frames', $frames, '--seconds', '0.1', '--size', '640x360')
    if (-not (Test-Path (Join-Path $frames 'frame_00001.png'))) { throw 'the packed exe did not write a frame' }

    Write-Host 'Package OK'
}
finally {
    $env:DOTNET_ROOT = $savedRoot
    Remove-Item $dir -Recurse -Force -ErrorAction SilentlyContinue
}
