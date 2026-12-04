<#
.SYNOPSIS
  Starts the published agent, waits, and reports its memory and CPU use.
  The budget applies to the private working set: the "Memory" column of Task Manager.
  (The total working set also counts shared system DLL pages.) Exits with 1 over budget.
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
$wsPrivate = [math]::Round((Get-CimInstance Win32_PerfFormattedData_PerfProc_Process -Filter "IDProcess=$($proc.Id)").WorkingSetPrivate / 1MB, 1)
$priv = [math]::Round($proc.PrivateMemorySize64 / 1MB, 1)
$cpu = [math]::Round($proc.TotalProcessorTime.TotalSeconds, 2)
Write-Host ("{0}: private working set {1} MB (budget {2} MB) | total working set {3} MB | private bytes {4} MB | CPU {5} s after {6} s" -f $name, $wsPrivate, $LimitMB, $ws, $priv, $cpu, $Seconds)

if (-not $KeepRunning -and -not $existing) { Stop-Process -Id $proc.Id -Force }
if ($wsPrivate -gt $LimitMB) { exit 1 }
exit 0
