# Which windows a RoRoRo process has open, and how to get it back to its main window alone.
#
# One copy, dot-sourced by scripts/smoke-release.ps1 and scripts/capture-ui.ps1. Everything here
# was measured on the shipped 1.44.0.0 build before it was trusted
# (docs/cart-runs/2026-12-11-release-smoke-gate/known-answers.md):
#   - UI Automation drives straight through a modal. A walk that never looks at what is open can
#     report fourteen surfaces while a dialog sat on top the whole time.
#   - An owned WPF dialog sits under its owner in the UIA tree, not at the root, so a root-only
#     listing misses it.
#   - A WPF Popup (class 'Popup') reads as a Window too. The first-run language notice is one. It is
#     a toast that closes by itself, not a dialog.
#   - A modal disables every other window on its thread, and a close sent to a disabled window is
#     ignored. So the unwind closes the one window Windows reports as enabled, one per round.
#
# Dot-source at script scope, then call Initialize-UiaWindows once before the first census.

function Initialize-UiaWindows {
    Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
    if (-not ('RoRoRoSmoke.Win' -as [type])) {
        Add-Type -Namespace RoRoRoSmoke -Name Win -MemberDefinition '[DllImport("user32.dll")] public static extern bool IsWindowEnabled(IntPtr h);'
    }
}

function Get-AppWindowCensus {
    # Every Window element of the process at ANY depth. -IncludePopups lists toasts too; the
    # default leaves them out so "the main window stands alone" means no dialog is open.
    param([int]$ProcessId, [switch]$IncludePopups)
    $AE = [System.Windows.Automation.AutomationElement]
    $byPid = New-Object System.Windows.Automation.PropertyCondition($AE::ProcessIdProperty, $ProcessId)
    $isWindow = New-Object System.Windows.Automation.PropertyCondition($AE::ControlTypeProperty, [System.Windows.Automation.ControlType]::Window)
    $seen = @{}
    $out = New-Object System.Collections.Generic.List[object]
    foreach ($top in @($AE::RootElement.FindAll([System.Windows.Automation.TreeScope]::Children, $byPid))) {
        foreach ($w in @($top.FindAll([System.Windows.Automation.TreeScope]::Subtree, $isWindow))) {
            try {
                $hwnd = $w.Current.NativeWindowHandle
                if ($hwnd -eq 0 -or $seen.ContainsKey($hwnd)) { continue }
                $seen[$hwnd] = 1
                $class = [string]$w.Current.ClassName
                if ($class -eq 'Popup' -and -not $IncludePopups) { continue }
                $out.Add([pscustomobject]@{
                        Class = $class
                        Aid = [string]$w.Current.AutomationId; Name = [string]$w.Current.Name; Hwnd = $hwnd
                        Enabled = [RoRoRoSmoke.Win]::IsWindowEnabled([IntPtr]$hwnd); Element = $w })
            }
            catch { }   # a window that closed between the find and the read
        }
    }
    return $out.ToArray()
}

function Format-Census {
    param($Census)
    $names = @(@($Census) | ForEach-Object { if ($_.Aid) { $_.Aid } else { "'$($_.Name)'" } })
    if ($names.Count -eq 0) { return 'no windows' }
    return ($names -join ', ')
}

function Close-ExtraWindows {
    # Returns the app to its main window: each round closes the one enabled window that is not
    # the main window, through its own close. Returns what it closed, in order.
    param([int]$ProcessId)
    $closed = New-Object System.Collections.Generic.List[string]
    for ($round = 0; $round -lt 12; $round++) {
        $others = @(@(Get-AppWindowCensus -ProcessId $ProcessId) | Where-Object { $_.Aid -ne 'MainWindow' })
        if ($others.Count -eq 0) { break }
        $top = @($others | Where-Object { $_.Enabled })
        if ($top.Count -eq 0) { break }
        try {
            $top[0].Element.GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern).Close()
            $closed.Add($(if ($top[0].Aid) { $top[0].Aid } else { "'$($top[0].Name)'" }))
        }
        catch { break }
        Start-Sleep -Milliseconds 1000
    }
    return $closed.ToArray()
}

function Test-MainWindowAlone {
    param([int]$ProcessId)
    $c = @(Get-AppWindowCensus -ProcessId $ProcessId)
    return ($c.Count -eq 1 -and $c[0].Aid -eq 'MainWindow')
}

function Get-LeftoverWindows {
    # After a surface's own close steps: what is still open besides the main window. A close is not
    # instant, so it waits a moment first; whatever stayed is then unwound so the next surface
    # starts clean. Returns the names of what was left (empty when nothing was).
    param([int]$ProcessId, [int]$WaitMs = 2500)
    $sw = [Diagnostics.Stopwatch]::StartNew()
    while ($sw.ElapsedMilliseconds -lt $WaitMs) {
        if (Test-MainWindowAlone -ProcessId $ProcessId) { return @() }
        Start-Sleep -Milliseconds 250
    }
    $census = @(Get-AppWindowCensus -ProcessId $ProcessId)
    $others = @($census | Where-Object { $_.Aid -ne 'MainWindow' })
    if ($others.Count -eq 0) { return @('nothing, and the main window is gone') }
    $names = @($others | ForEach-Object { if ($_.Aid) { $_.Aid } else { "'$($_.Name)'" } })
    [void](Close-ExtraWindows -ProcessId $ProcessId)
    return $names
}

function Get-RouteProfileSkip {
    # Why a route is not walked on this profile, or '' when it is. A route says what it needs with
    # "needs": "accounts"; a profile is 'empty' (a first run) or 'accounts'. Pure.
    param($Surface, [string]$RunProfile)
    $needs = if ($Surface.PSObject.Properties.Name -contains 'needs') { [string]$Surface.needs } else { '' }
    if (-not $needs) { return '' }
    if ($needs -ne 'accounts') { return "needs '$needs', which this harness does not know how to give it" }
    if ($RunProfile -eq 'empty') { return 'needs saved accounts, and this profile has none' }
    return ''
}
