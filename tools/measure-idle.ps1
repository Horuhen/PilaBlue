<#
.SYNOPSIS
  Starts the published agent, waits, and reports its memory and CPU use.
  Exits with code 1 when the working set exceeds the budget.
.EXAMPLE
  ./tools/measure-idle.ps1 -ExePath artifacts/agent-x64/PilaBlue.Agent.exe
#>
param(
    [Parameter(Mandatory)] [string] $ExePath,
    [int] $Seconds = 60,
    [int] $LimitMB = 25,
    [switch] $KeepRunning
)

$ErrorActionPreference = 'Stop'
$exe = Resolve-Path $ExePath
$name = [IO.Path]::GetFileNameWithoutExtension($exe)

$existing = Get-Process -Name $name -ErrorAction SilentlyContinue
if ($existing) {
    Write-Host "Using the already running $name (pid $($existing[0].Id))."
    $proc = $existing[0]
} else {
    $proc = Start-Process -FilePath $exe -PassThru
}

Start-Sleep -Seconds $Seconds
$proc.Refresh()
if ($proc.HasExited) { Write-Error "$name exited with code $($proc.ExitCode)"; exit 1 }

$ws = [math]::Round($proc.WorkingSet64 / 1MB, 1)
$priv = [math]::Round($proc.PrivateMemorySize64 / 1MB, 1)
$cpu = [math]::Round($proc.TotalProcessorTime.TotalSeconds, 2)
Write-Host ("{0}: working set {1} MB, private {2} MB, CPU {3} s after {4} s (budget {5} MB)" -f $name, $ws, $priv, $cpu, $Seconds, $LimitMB)

if (-not $KeepRunning -and -not $existing) { Stop-Process -Id $proc.Id -Force }
if ($ws -gt $LimitMB) { exit 1 }
exit 0
