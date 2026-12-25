<#
.SYNOPSIS
  Runs TomatoTower.exe in a windowless mode (--check by default), waits for it with a timeout,
  and throws unless it exits with 0 and prints an "OK:" line.
.DESCRIPTION
  TomatoTower.exe is a GUI (WinExe) program, so PowerShell would not wait for it or capture its
  output if it were simply called. This starts it with redirected output instead, which is
  what CI and the package test need. No window is shown: --check and --frames never create one.
.EXAMPLE
  ./tools/run_check.ps1 -Exe src/TomatoTower.App/bin/Release/net8.0-windows/TomatoTower.exe
#>
param(
    [Parameter(Mandatory)] [string] $Exe,
    [string[]] $Arguments = @('--check'),
    [int] $TimeoutSeconds = 180
)
$ErrorActionPreference = 'Stop'

$Exe = (Resolve-Path $Exe).Path
$stdout = New-TemporaryFile
$stderr = New-TemporaryFile
try {
    $quoted = $Arguments | ForEach-Object { if ($_ -match '\s') { '"' + $_ + '"' } else { $_ } }
    $p = Start-Process -FilePath $Exe -ArgumentList $quoted -PassThru -NoNewWindow `
                       -RedirectStandardOutput $stdout -RedirectStandardError $stderr
    $null = $p.Handle   # keep a handle so ExitCode is available after the process ends
    if (-not $p.WaitForExit($TimeoutSeconds * 1000)) {
        $p.Kill()
        throw "TomatoTower.exe $($Arguments -join ' ') did not finish within $TimeoutSeconds s"
    }
    $p.WaitForExit()

    $out = (Get-Content $stdout -Raw) ?? ''
    $err = (Get-Content $stderr -Raw) ?? ''
    if ($out) { Write-Host $out.TrimEnd() }
    if ($err) { Write-Host $err.TrimEnd() }

    if ($p.ExitCode -ne 0) { throw "TomatoTower.exe $($Arguments -join ' ') exited with code $($p.ExitCode)" }
    if ($out -notmatch '(?m)^OK:') { throw "TomatoTower.exe $($Arguments -join ' ') did not report OK" }
}
finally {
    Remove-Item $stdout, $stderr -Force -ErrorAction SilentlyContinue
}
