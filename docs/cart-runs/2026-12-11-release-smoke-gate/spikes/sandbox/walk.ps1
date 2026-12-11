#Requires -Version 7.0
# Run-list item 9 spike, inside Windows Sandbox, under the kit's own PowerShell 7. Closes the
# first-run Welcome the way the smoke does (by its own close), then runs the capture harness's
# walk against the installed app.
$ErrorActionPreference = 'Stop'
. C:\kit\repo\scripts\smoke\uia-windows.ps1
Initialize-UiaWindows

$proc = Get-Process ROROROblox.App | Where-Object { $_.MainWindowHandle -ne 0 } | Select-Object -First 1
if (-not $proc) { 'no RoRoRo window to walk'; exit 2 }
"pwsh $($PSVersionTable.PSVersion); process $($proc.Id)"
"windows before: $(Format-Census (Get-AppWindowCensus -ProcessId $proc.Id))"
$closed = Close-ExtraWindows -ProcessId $proc.Id
"closed by their own close: $(@($closed) -join ', ')"
"windows after: $(Format-Census (Get-AppWindowCensus -ProcessId $proc.Id)); main window alone: $(Test-MainWindowAlone -ProcessId $proc.Id)"

& C:\kit\pwsh\pwsh.exe -NoProfile -ExecutionPolicy Bypass -File C:\kit\repo\scripts\capture-ui.ps1 -Verify -RunProfile empty
$code = $LASTEXITCODE
"capture-ui -Verify exit $code"
exit $code
