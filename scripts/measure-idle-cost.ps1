# measure-idle-cost.ps1 -Phase <name> -Out <json> : read what the ONE running RoRoRo costs for a while.
# Starts nothing, stops nothing, touches no window. Also counts Roblox clients and their CPU.
param(
    [Parameter(Mandatory)][string]$Phase,
    [Parameter(Mandatory)][string]$Out,
    [int]$Seconds = 300,
    [int]$StepSeconds = 30
)
$ErrorActionPreference = 'Stop'
$app = @(Get-Process ROROROblox.App -ErrorAction SilentlyContinue)
if ($app.Count -ne 1) { Write-Output "REFUSED: $($app.Count) RoRoRo processes"; exit 2 }
$p = $app[0]

function Read-Clients {
    $c = @(Get-Process RobloxPlayerBeta -ErrorAction SilentlyContinue)
    $cpu = 0.0
    foreach ($x in $c) { try { $cpu += $x.TotalProcessorTime.TotalMilliseconds } catch { } }
    return [pscustomobject]@{
        Count    = $c.Count
        Windowed = @($c | Where-Object { $_.MainWindowHandle -ne [IntPtr]::Zero }).Count
        CpuMs    = [math]::Round($cpu)
    }
}
function Read-Cost {
    $p.Refresh()
    $cl = Read-Clients
    return [pscustomobject]@{
        At = (Get-Date).ToString('HH:mm:ss'); CpuMs = [math]::Round($p.TotalProcessorTime.TotalMilliseconds)
        Threads = $p.Threads.Count; Handles = $p.HandleCount
        WsMb = [math]::Round($p.WorkingSet64 / 1MB); PrivMb = [math]::Round($p.PrivateMemorySize64 / 1MB)
        Clients = $cl.Count; Windowed = $cl.Windowed; ClientCpuMs = $cl.CpuMs
    }
}

$rows = New-Object System.Collections.Generic.List[object]
$rows.Add((Read-Cost))
$sw = [Diagnostics.Stopwatch]::StartNew()
while ($sw.Elapsed.TotalSeconds -lt $Seconds) {
    Start-Sleep -Seconds $StepSeconds
    if ($p.HasExited) { break }
    $rows.Add((Read-Cost))
}
$first = $rows[0]; $last = $rows[$rows.Count - 1]; $secs = $sw.Elapsed.TotalSeconds
$cpu = $last.CpuMs - $first.CpuMs
[ordered]@{
    Phase = $Phase; Pid = $p.Id; Path = $p.Path; Title = $p.MainWindowTitle; Minimised = ($p.MainWindowHandle -eq [IntPtr]::Zero)
    Seconds = [math]::Round($secs); CpuMs = $cpu
    CpuMsPerMin = [math]::Round($cpu / ($secs / 60)); PercentOfCore = [math]::Round(100 * $cpu / ($secs * 1000), 2)
    Threads = "$($first.Threads) -> $($last.Threads)"; Handles = "$($first.Handles) -> $($last.Handles)"
    WsMb = "$($first.WsMb) -> $($last.WsMb)"; PrivMb = "$($first.PrivMb) -> $($last.PrivMb)"
    Clients = "$($first.Clients) -> $($last.Clients)"; Windowed = "$($first.Windowed) -> $($last.Windowed)"
    ClientCpuMs = $last.ClientCpuMs - $first.ClientCpuMs
    Steps = @($rows | ForEach-Object { $_.CpuMs })
    RoRoRoExited = $p.HasExited
} | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $Out -Encoding utf8
Write-Output "wrote $Out"
