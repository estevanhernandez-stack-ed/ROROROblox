# Starts hang-probe-window.ps1, waits until its window has stopped answering, then times the
# two calls RoRoRo's window decorator makes on another process's window:
#   SetWindowTextW(hwnd, title)   and   DwmSetWindowAttribute(hwnd, DWMWA_CAPTION_COLOR, ...)
# For comparison it also times a message that must be answered by the window's own thread.
# Stops only the probe window process it started.
param([string] $OutFile = (Join-Path $PSScriptRoot 'hang-probe-result.json'))
$ErrorActionPreference = 'Stop'

Add-Type @'
using System;
using System.Runtime.InteropServices;
using System.Text;
public static class HangProbe {
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern bool SetWindowTextW(IntPtr hWnd, string lpString);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int GetWindowTextW(IntPtr hWnd, StringBuilder text, int max);
    [DllImport("dwmapi.dll", PreserveSig = true)]
    public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref uint value, int size);
    [DllImport("user32.dll")]
    public static extern bool IsHungAppWindow(IntPtr hWnd);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern IntPtr SendMessageTimeoutW(IntPtr hWnd, uint msg, IntPtr wParam, string lParam, uint flags, uint timeoutMs, out IntPtr result);
    [DllImport("user32.dll", SetLastError = true)]
    public static extern IntPtr SendMessageTimeoutW(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam, uint flags, uint timeoutMs, out IntPtr result);
}
'@

function Read-Title([IntPtr] $h) {
    $sb = New-Object System.Text.StringBuilder 256
    [void][HangProbe]::GetWindowTextW($h, $sb, 256)
    $sb.ToString()
}
function Measure-Ms([scriptblock] $Body) {
    $sw = [System.Diagnostics.Stopwatch]::StartNew()
    $value = & $Body
    $sw.Stop()
    [pscustomobject]@{ ms = [math]::Round($sw.Elapsed.TotalMilliseconds, 2); value = $value }
}

$handleFile = Join-Path ([System.IO.Path]::GetTempPath()) ("hang-probe-{0}.txt" -f [guid]::NewGuid().ToString('N'))
$windowScript = Join-Path $PSScriptRoot 'hang-probe-window.ps1'
$proc = Start-Process -FilePath 'powershell.exe' -PassThru -WindowStyle Hidden -ArgumentList @(
    '-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$windowScript`"", '-HandleFile', "`"$handleFile`"")
try {
    $deadline = (Get-Date).AddSeconds(30)
    while (-not (Test-Path -LiteralPath $handleFile)) {
        if ((Get-Date) -gt $deadline) { throw 'the probe window never reported its handle' }
        Start-Sleep -Milliseconds 200
    }
    Start-Sleep -Milliseconds 300
    $parts = (Get-Content -LiteralPath $handleFile -Raw).Trim() -split ' '
    $hwnd = [IntPtr][long]$parts[0]
    $WM_NULL = 0x0000; $WM_SETTEXT = 0x000C
    $SMTO_ABORTIFHUNG = 0x0002
    $DWMWA_CAPTION_COLOR = 35
    $r = [IntPtr]::Zero

    # ---- while the window still answers
    $answering = [ordered]@{}
    $answering.pingAnswered = (Measure-Ms { [HangProbe]::SendMessageTimeoutW($hwnd, $WM_NULL, [IntPtr]::Zero, [IntPtr]::Zero, 0, 1000, [ref]$r) -ne [IntPtr]::Zero })
    $answering.setTitle = (Measure-Ms { [HangProbe]::SetWindowTextW($hwnd, 'title written while answering') })
    $answering.titleReadBack = Read-Title $hwnd
    $colour = [uint32]0x00FAD417
    $answering.setCaptionColour = (Measure-Ms { [HangProbe]::DwmSetWindowAttribute($hwnd, $DWMWA_CAPTION_COLOR, [ref]$colour, 4) })

    # ---- wait until it has stopped answering (IsHungAppWindow needs about 5 s of silence)
    $deadline = (Get-Date).AddSeconds(25)
    while (-not [HangProbe]::IsHungAppWindow($hwnd)) {
        if ((Get-Date) -gt $deadline) { throw 'the probe window never read as hung' }
        Start-Sleep -Milliseconds 250
    }

    $frozen = [ordered]@{}
    $frozen.isHungAppWindow = [HangProbe]::IsHungAppWindow($hwnd)
    $frozen.pingAnswered = (Measure-Ms { [HangProbe]::SendMessageTimeoutW($hwnd, $WM_NULL, [IntPtr]::Zero, [IntPtr]::Zero, 0, 1000, [ref]$r) -ne [IntPtr]::Zero })
    $writes = @()
    foreach ($i in 1..5) {
        $t = "title written while frozen $i"
        $m = Measure-Ms { [HangProbe]::SetWindowTextW($hwnd, $t) }
        $writes += [pscustomobject]@{ ms = $m.ms; returned = $m.value; readBack = (Read-Title $hwnd) }
    }
    $frozen.setTitle = $writes
    $colour2 = [uint32]0x00892FF2
    $frozen.setCaptionColour = (Measure-Ms { [HangProbe]::DwmSetWindowAttribute($hwnd, $DWMWA_CAPTION_COLOR, [ref]$colour2, 4) })
    # The comparison: the same text sent as a message the window's own thread must answer.
    $frozen.sendSetTextAbortIfHung = (Measure-Ms { [HangProbe]::SendMessageTimeoutW($hwnd, $WM_SETTEXT, [IntPtr]::Zero, 'sent as a message', $SMTO_ABORTIFHUNG, 2000, [ref]$r) -ne [IntPtr]::Zero })
    $frozen.sendSetTextPlainTimeout = (Measure-Ms { [HangProbe]::SendMessageTimeoutW($hwnd, $WM_SETTEXT, [IntPtr]::Zero, 'sent as a message', 0, 2000, [ref]$r) -ne [IntPtr]::Zero })
    $frozen.stillHungAfter = [HangProbe]::IsHungAppWindow($hwnd)

    $result = [ordered]@{
        when = (Get-Date).ToString('s')
        os = [System.Environment]::OSVersion.VersionString
        answering = $answering
        frozen = $frozen
    }
    $json = $result | ConvertTo-Json -Depth 6
    Set-Content -LiteralPath $OutFile -Value $json -Encoding utf8
    $json
}
finally {
    if (-not $proc.HasExited) { Stop-Process -Id $proc.Id -Force }
    Remove-Item -LiteralPath $handleFile -ErrorAction SilentlyContinue
}
