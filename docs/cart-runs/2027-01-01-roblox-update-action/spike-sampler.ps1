# Spike sampler for the Update Roblox runbook (spike-runbook.md).
# Read-only: it lists processes, folders and one registry value. It starts, ends and writes
# nothing outside -OutDir. Stop it with Ctrl+C.
# Works in Windows PowerShell 5.1 and PowerShell 7.
#
# The output holds paths under the user's folder. Keep it on that PC. Never commit it.

param(
    [string]$OutDir = (Join-Path $env:TEMP 'rororo-spike'),
    [int]$IntervalMs = 1000
)

$ErrorActionPreference = 'Continue'
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
$log = Join-Path $OutDir ('sampler-{0}.log' -f (Get-Date -Format 'yyyyMMdd-HHmmss'))
$versions = Join-Path $env:LOCALAPPDATA 'Roblox\Versions'
$handlerKey = 'HKCU:\Software\Classes\roblox-player\shell\open\command'

function Write-Line([string]$text) {
    $line = '{0}  {1}' -f (Get-Date -Format 'HH:mm:ss.fff'), $text
    Add-Content -Path $log -Value $line
    Write-Host $line
}

function Get-Procs {
    $rows = Get-CimInstance Win32_Process -Filter "Name LIKE 'Roblox%'" -ErrorAction SilentlyContinue
    $out = @{}
    foreach ($p in $rows) {
        $out[[string]$p.ProcessId] = '{0} pid={1} parent={2}' -f $p.Name, $p.ProcessId, $p.ParentProcessId
    }
    return $out
}

function Get-Folders {
    $out = @{}
    if (Test-Path $versions) {
        foreach ($d in Get-ChildItem $versions -Directory -ErrorAction SilentlyContinue) {
            $exe = Join-Path $d.FullName 'RobloxPlayerBeta.exe'
            $ver = 'no-player-exe'
            if (Test-Path $exe) { $ver = (Get-Item $exe).VersionInfo.ProductVersion }
            $out[$d.Name] = $ver
        }
    }
    return $out
}

function Get-Handler {
    try { return [string](Get-ItemProperty -Path $handlerKey -ErrorAction Stop).'(default)' }
    catch { return '<none>' }
}

Write-Line "sampler start, out=$log"
$prevProcs = Get-Procs
$prevFolders = Get-Folders
$prevHandler = Get-Handler
foreach ($k in $prevProcs.Keys) { Write-Line ('PROC present  ' + $prevProcs[$k]) }
foreach ($k in $prevFolders.Keys) { Write-Line ('FOLDER present  {0}  {1}' -f $k, $prevFolders[$k]) }
Write-Line ('HANDLER  ' + $prevHandler)

while ($true) {
    Start-Sleep -Milliseconds $IntervalMs
    $procs = Get-Procs
    foreach ($k in $procs.Keys) { if (-not $prevProcs.ContainsKey($k)) { Write-Line ('PROC start  ' + $procs[$k]) } }
    foreach ($k in $prevProcs.Keys) { if (-not $procs.ContainsKey($k)) { Write-Line ('PROC exit  ' + $prevProcs[$k]) } }
    $prevProcs = $procs

    $folders = Get-Folders
    foreach ($k in $folders.Keys) {
        if (-not $prevFolders.ContainsKey($k)) { Write-Line ('FOLDER new  {0}  {1}' -f $k, $folders[$k]) }
        elseif ($prevFolders[$k] -ne $folders[$k]) { Write-Line ('FOLDER changed  {0}  {1} -> {2}' -f $k, $prevFolders[$k], $folders[$k]) }
    }
    foreach ($k in $prevFolders.Keys) { if (-not $folders.ContainsKey($k)) { Write-Line ('FOLDER gone  ' + $k) } }
    $prevFolders = $folders

    $handler = Get-Handler
    if ($handler -ne $prevHandler) { Write-Line ('HANDLER changed  ' + $handler) }
    $prevHandler = $handler
}
