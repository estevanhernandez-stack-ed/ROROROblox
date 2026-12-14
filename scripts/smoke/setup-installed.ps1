<#
.SYNOPSIS
    Runs the Velopack Setup.exe on a machine that has never had RoRoRo, starts what it
    installed, and removes it. Runs INSIDE Windows Sandbox; scripts/smoke/setup-lane.ps1 is
    the only thing that starts it.

.DESCRIPTION
    The direct-download channel ships RORORO-win-Setup.exe, which release.yml builds at tag
    time. Nothing started it before 2026-12-11. This script does what a person who downloads
    it does, and reads back what the machine holds afterwards:

        Setup --silent  ->  the install folder, the version, the uninstall entry, the shortcuts
        the Start-menu shortcut  ->  a main window, the logged version, the link scheme
        an outside close  ->  exit code 0, the log's exit line, last-exit.json
        a second start and close
        the log  ->  no error, no warning the allow-list does not name
        the quiet uninstall  ->  what is gone, and what is left

    It is written for the Windows PowerShell a sandbox comes with (5.1), and runs under
    PowerShell 7 as well. ASCII only.

    Exit 0  every check passed.
    Exit 1  a check failed. The report names it.
    Exit 2  could not run, and nothing was changed: no Setup file, or this machine has a
            Roblox folder, a RoRoRo of any kind, or a way out to a network. Never a pass.

    It installs and removes a program and starts RoRoRo on the real data folder of the user
    it runs as. That is why it refuses anywhere but an empty machine with no network: on the
    owner's PC it would start a second RoRoRo on his accounts.

    Measured 2026-12-11 on the shipped 1.44.0.0 Setup:
    docs/cart-runs/2026-12-11-release-smoke-gate/known-answers.md, "The Setup file".
#>
[CmdletBinding()]
param(
    [string]$Setup,
    [string]$Version,
    # The commit the binary should be stamped with, read on the host (the sandbox has no clone).
    [string]$ExpectedCommit,
    [string]$ExpectedCommitName = 'the tag',
    [switch]$RequireTagCommit,
    [string]$OutDir,
    # scripts/smoke/log-allowlist.json, as the kit carries it.
    [string]$AllowList,
    [switch]$SelfTest
)

Set-StrictMode -Version 2.0
$ErrorActionPreference = 'Stop'

$script:ProcessName = 'ROROROblox.App'
$script:ClientProcessName = 'RobloxPlayerBeta'
$script:PackId = 'RORORO'
$script:AppExeName = 'ROROROblox.App.exe'
$script:SchemeName = 'roblox-rororo'
# What an uninstall is known to leave in HKCU\Software\Classes. The app registers its link
# scheme at startup and Velopack's uninstall knows nothing about it; no uninstall hook clears
# it (found 2026-12-11). While a name is here its being left is a note. Anything else left is
# a failure. When the product clears the scheme, take the name out and the note becomes a rule.
$script:KnownLeftSchemes = @('roblox-rororo')

#region Pure parts (covered by -SelfTest)

function ConvertTo-ThreePart {
    # Velopack and the log carry three parts; the fourth is always 0.
    param([string]$Version)
    if ($Version -match '^(\d+\.\d+\.\d+)\.0$') { return $Matches[1] }
    return ''
}

function ConvertFrom-LogLine {
    # The same line shape scripts/smoke-release.ps1 reads; setup-lane.ps1 -SelfTest fails if
    # the two patterns ever differ.
    # "2026-12-11 09:45:21.924 -06:00 [INF] v1.44.0 ROROROblox.App.App ROROROblox starting (...)"
    param([string]$Line)
    if ($Line -match '^\d{4}-\d\d-\d\d \d\d:\d\d:\d\d\.\d{3} [+-]\d\d:\d\d \[([A-Z]{3})\] v(\S+) (\S+) (.*)$') {
        return [pscustomobject]@{ Level = $Matches[1]; Version = $Matches[2]; Category = $Matches[3]; Message = $Matches[4] }
    }
    return $null
}

function Get-LogMessages {
    param([string[]]$Lines)
    return @(@($Lines) | Where-Object { $_ } | ForEach-Object { ConvertFrom-LogLine $_ } | Where-Object { $null -ne $_ })
}

function Get-LogFindings {
    # Errors and criticals always count. A warning counts unless an allow-list pattern matches
    # it. Lines that parse as nothing are a finding: the format moved and the scan is blind.
    param([string[]]$Lines, [string[]]$AllowPatterns)
    $findings = New-Object System.Collections.Generic.List[string]
    $parsed = 0
    $Lines = @(@($Lines) | Where-Object { $_ })
    foreach ($line in $Lines) {
        $e = ConvertFrom-LogLine $line
        if ($null -eq $e) { continue }
        $parsed++
        if ($e.Level -eq 'ERR' -or $e.Level -eq 'FTL') { $findings.Add("[$($e.Level)] $($e.Category) $($e.Message)"); continue }
        if ($e.Level -eq 'WRN') {
            $allowed = $false
            foreach ($p in @($AllowPatterns)) { if ($p -and $e.Message -match $p) { $allowed = $true; break } }
            if (-not $allowed) { $findings.Add("[WRN] $($e.Category) $($e.Message)") }
        }
    }
    if ($Lines.Count -eq 0) { $findings.Add('the log is empty or missing; the scan read nothing') }
    elseif ($parsed -eq 0) { $findings.Add('no line of the log matched the expected format; the scan read nothing') }
    return $findings.ToArray()
}

function Get-SetupRefusal {
    # Why this machine may not run the Setup lane, or $null when it may. Pure.
    param([bool]$RobloxFolder, [bool]$DataFolder, [bool]$InstallFolder, [string[]]$UninstallEntries, [string[]]$Running, [string[]]$Packages, [string[]]$Gateways)
    if ($RobloxFolder) { return 'this machine has a Roblox folder. The lane runs on a machine with no Roblox.' }
    if ($DataFolder) { return 'this machine has a RoRoRo data folder. The installed app would start on it.' }
    if ($InstallFolder) { return 'this machine already has a Setup-installed RoRoRo. The lane would write over it and then remove it.' }
    if (@($UninstallEntries | Where-Object { $_ }).Count -gt 0) { return "a RoRoRo is listed as installed ($(@($UninstallEntries) -join ', '))." }
    if (@($Packages | Where-Object { $_ }).Count -gt 0) { return "a RoRoRo package is installed ($(@($Packages) -join ', '))." }
    if (@($Running | Where-Object { $_ }).Count -gt 0) { return "a Roblox client or a RoRoRo is running ($(@($Running) -join ', '))." }
    if (@($Gateways | Where-Object { $_ }).Count -gt 0) { return "this machine has a way out to a network (gateway $(@($Gateways) -join ', ')). With one, the installed app could fetch and stage an update, and the lane would be reading another build." }
    return $null
}

function Get-SetupInstallProblems {
    # What Setup --silent must leave: it exits 0, and the install folder holds the app under
    # current\, the updater, and this version's full package.
    param([bool]$Exited, $ExitCode, [bool]$HasApp, [bool]$HasUpdater, [string[]]$PackageNames, [string]$ThreePart)
    $problems = New-Object System.Collections.Generic.List[string]
    if (-not $Exited) { $problems.Add('Setup did not exit'); return $problems.ToArray() }
    if ($ExitCode -ne 0) { $problems.Add("Setup exited $ExitCode") }
    if (-not $HasApp) { $problems.Add("no current\$script:AppExeName in the install folder") }
    if (-not $HasUpdater) { $problems.Add('no Update.exe in the install folder') }
    $want = "$script:PackId-$ThreePart-full.nupkg"
    if (@($PackageNames | Where-Object { $_ -eq $want }).Count -eq 0) { $problems.Add("packages\ does not hold $want (it holds: $(@($PackageNames) -join ', '))") }
    return $problems.ToArray()
}

function Get-SetupVersionProblems {
    param([string]$FileVersion, [string]$Version)
    if (-not $FileVersion) { return @('the installed exe has no file version') }
    if ($FileVersion -ne $Version) { return @("the installed exe is $FileVersion, not $Version") }
    return @()
}

function Get-StampedCommit {
    # "1.44.0.0+c2b32e8f..." -> "c2b32e8f..."; anything else -> ''.
    param([string]$ProductVersion)
    if ($ProductVersion -match '\+([0-9a-fA-F]{7,40})$') { return $Matches[1].ToLowerInvariant() }
    return ''
}

function Get-SetupStampVerdict {
    # The same rule as the smoke's stamp row: without -Require anything short of a match is a
    # note; with it anything short of a match fails, a commit that was never handed over included.
    param([string]$ProductVersion, [string]$ExpectedCommit, [string]$ExpectedName, [bool]$Require)
    $soft = 'note'; if ($Require) { $soft = 'fail' }
    $stamped = Get-StampedCommit $ProductVersion
    $short = { param([string]$c) if ($c.Length -gt 8) { $c.Substring(0, 8) } else { $c } }
    if (-not $stamped) { return [pscustomobject]@{ Status = $soft; Detail = "the product version '$ProductVersion' carries no commit" } }
    if (-not $ExpectedCommit) { return [pscustomobject]@{ Status = $soft; Detail = "binary is stamped $(& $short $stamped); no commit was handed over, so it was not compared" } }
    $want = $ExpectedCommit.ToLowerInvariant()
    $n = [Math]::Min($stamped.Length, $want.Length)
    if ($n -ge 7 -and $stamped.Substring(0, $n) -eq $want.Substring(0, $n)) { return [pscustomobject]@{ Status = 'pass'; Detail = "$(& $short $stamped) is $ExpectedName" } }
    return [pscustomobject]@{ Status = $soft; Detail = "binary is stamped $(& $short $stamped) but $ExpectedName is $(& $short $want): the Setup was built from another commit" }
}

function Get-SetupRegistrationProblems {
    # What Add or remove programs and the Start menu must hold. Entries: {KeyName, Hive,
    # DisplayName, DisplayVersion, UninstallString, QuietUninstallString}.
    param($Entries, [string]$ThreePart, [string]$InstallRoot, [string[]]$StartMenuShortcuts)
    $problems = New-Object System.Collections.Generic.List[string]
    $Entries = @(@($Entries) | Where-Object { $_ })
    if ($Entries.Count -eq 0) { $problems.Add('no uninstall entry: Add or remove programs would not list it') }
    elseif ($Entries.Count -gt 1) { $problems.Add("$($Entries.Count) uninstall entries: $(@($Entries | ForEach-Object { $_.KeyName }) -join ', ')") }
    else {
        $e = $Entries[0]
        if ($e.Hive -ne 'HKCU') { $problems.Add("the uninstall entry is under $($e.Hive), not the user's own hive") }
        if ($e.KeyName -ne $script:PackId) { $problems.Add("the uninstall entry is named '$($e.KeyName)', not $script:PackId") }
        if ($e.DisplayName -ne 'RoRoRo') { $problems.Add("the uninstall entry shows as '$($e.DisplayName)', not RoRoRo") }
        if ($e.DisplayVersion -ne $ThreePart) { $problems.Add("the uninstall entry says version '$($e.DisplayVersion)', not $ThreePart") }
        $updater = (Join-Path $InstallRoot 'Update.exe')
        foreach ($name in 'UninstallString', 'QuietUninstallString') {
            $value = [string]$e.$name
            if (-not $value) { $problems.Add("the uninstall entry has no $name") }
            elseif ($value.IndexOf($updater, [StringComparison]::OrdinalIgnoreCase) -lt 0 -or $value -notmatch '--uninstall') { $problems.Add("${name} does not run this install's Update.exe --uninstall: $value") }
        }
    }
    if (@($StartMenuShortcuts | Where-Object { $_ }).Count -eq 0) { $problems.Add('no RoRoRo shortcut in the Start menu') }
    return $problems.ToArray()
}

function Get-SetupStartProblems {
    # Window: {Title, Path} of the main window found, or $null.
    param($Window, [string]$InstallRoot, [string[]]$RunningAfterSetup, [string]$StartedBy)
    $problems = New-Object System.Collections.Generic.List[string]
    if (@($RunningAfterSetup | Where-Object { $_ }).Count -gt 0) { $problems.Add("a silent Setup left the app running ($(@($RunningAfterSetup) -join ', ')); it was measured not to") }
    if ($StartedBy -ne 'shortcut') { $problems.Add("it was not started by the Start-menu shortcut ($StartedBy)") }
    if (-not $Window) { $problems.Add('no main window came up'); return $problems.ToArray() }
    if ($Window.Title -ne 'RoRoRo') { $problems.Add("the window is titled '$($Window.Title)', not RoRoRo") }
    $current = (Join-Path $InstallRoot 'current') + '\'
    if (-not ([string]$Window.Path).StartsWith($current, [StringComparison]::OrdinalIgnoreCase)) { $problems.Add("the window belongs to $($Window.Path), not the installed copy under $current") }
    return $problems.ToArray()
}

function Get-SetupLoggedVersionProblems {
    # Messages: parsed log entries. Every start writes one starting line, and each names this version.
    param($Messages, [string]$ThreePart, [int]$Starts)
    $problems = New-Object System.Collections.Generic.List[string]
    $starting = @(@($Messages) | Where-Object { $_.Message -like 'ROROROblox starting (v*' })
    if ($starting.Count -ne $Starts) { $problems.Add("$($starting.Count) starting line(s) in the log for $Starts start(s)") }
    foreach ($s in $starting) { if (-not $s.Message.StartsWith("ROROROblox starting (v$ThreePart,")) { $problems.Add("a start logged another version: $($s.Message)") } }
    $mutex = @(@($Messages) | Where-Object { $_.Message -like 'Startup mutex: *' })
    if ($mutex.Count -ne $Starts) { $problems.Add("$($mutex.Count) 'Startup mutex:' line(s) for $Starts start(s): a startup did not finish") }
    foreach ($m in $mutex) { if ($m.Message -notmatch 'acquired=true') { $problems.Add("a start did not take the singleton name: $($m.Message)") } }
    return $problems.ToArray()
}

function Get-SetupSchemeProblems {
    # Registrations: {Scheme, Command} under HKCU\Software\Classes that name RoRoRo.
    param($Registrations, [string]$InstallRoot)
    $mine = @(@($Registrations) | Where-Object { $_ -and $_.Scheme -eq $script:SchemeName })
    if ($mine.Count -eq 0) { return @("$script:SchemeName is not registered: a join link would not reach the app") }
    $want = '"' + (Join-Path $InstallRoot "current\$script:AppExeName") + '" "%1"'
    if ([string]$mine[0].Command -ne $want) { return @("$script:SchemeName runs $($mine[0].Command), not $want") }
    return @()
}

function Get-SetupExitProblems {
    param([bool]$Closed, $ExitCode, [int]$ExitLines, [int]$ExpectedExitLines, [string]$LastExit)
    $problems = New-Object System.Collections.Generic.List[string]
    if (-not $Closed) { $problems.Add('the app did not exit within 30 s of an outside close'); return $problems.ToArray() }
    if ($ExitCode -ne 0) { $problems.Add("exit code $ExitCode") }
    if ($ExitLines -ne $ExpectedExitLines) { $problems.Add("$ExitLines 'exiting (code 0)' line(s) in the log, expected $ExpectedExitLines") }
    if ($LastExit -ne 'clean') { $problems.Add("last-exit.json says '$LastExit', not clean") }
    return $problems.ToArray()
}

function Get-SetupRemovalVerdict {
    # What the quiet uninstall must take away, and what it is known to leave. Returns
    # {Problems[], Left[]}: Left is said, not failed.
    param([bool]$Ran, [bool]$Exited, $ExitCode, [bool]$InstallRootLeft, [string[]]$EntriesLeft, [string[]]$ShortcutsLeft, [string[]]$RunningLeft,
        [string[]]$SchemesLeft, [string[]]$RunValuesLeft, [bool]$DataLeft, [string[]]$KnownLeftSchemes)
    $problems = New-Object System.Collections.Generic.List[string]
    $left = New-Object System.Collections.Generic.List[string]
    if (-not $Ran) { $problems.Add('there was no uninstall command to run'); return [pscustomobject]@{ Problems = $problems.ToArray(); Left = $left.ToArray() } }
    if (-not $Exited) { $problems.Add('the uninstall did not exit') }
    elseif ($ExitCode -ne 0) { $problems.Add("the uninstall exited $ExitCode") }
    if ($InstallRootLeft) { $problems.Add('the install folder is still there') }
    if (@($EntriesLeft | Where-Object { $_ }).Count -gt 0) { $problems.Add("still listed as installed: $(@($EntriesLeft) -join ', ')") }
    if (@($ShortcutsLeft | Where-Object { $_ }).Count -gt 0) { $problems.Add("shortcuts left: $(@($ShortcutsLeft) -join ', ')") }
    if (@($RunningLeft | Where-Object { $_ }).Count -gt 0) { $problems.Add("still running: $(@($RunningLeft) -join ', ')") }
    if (@($RunValuesLeft | Where-Object { $_ }).Count -gt 0) { $problems.Add("a run-at-login value is left pointing at the removed app: $(@($RunValuesLeft) -join ', ')") }
    foreach ($s in @($SchemesLeft | Where-Object { $_ })) {
        if (@($KnownLeftSchemes) -contains $s) { $left.Add("the $s link registration, pointing at the removed exe (known since 2026-12-11; no uninstall hook clears it)") }
        else { $problems.Add("a link registration is left that is not on the known list: $s") }
    }
    if ($DataLeft) { $left.Add('the data folder %LOCALAPPDATA%\ROROROblox (docs/PRIVACY.md says an uninstall leaves it)') }
    return [pscustomobject]@{ Problems = $problems.ToArray(); Left = $left.ToArray() }
}

function Get-SetupVerdict {
    # Checks: {Name, Status}. A pass needs every row that ran to have passed, and at least the
    # rows a whole run writes: a report with three rows is a run that stopped early.
    # Windows PowerShell 5.1 throws "Argument types do not match" on @() around a generic list
    # (it did, on the lane's first run in a sandbox), so the rows come through the pipeline.
    param($Checks, [string[]]$Required)
    $Checks = @($Checks | Where-Object { $_ })
    $failed = @($Checks | Where-Object { $_.Status -eq 'fail' } | ForEach-Object { $_.Name })
    if ($failed.Count -gt 0) { return [pscustomobject]@{ Verdict = 'fail'; Exit = 1; Reason = "$($failed.Count) check(s) failed: $($failed -join ', ')." } }
    $missing = @(@($Required) | Where-Object { $name = $_; @($Checks | Where-Object { $_.Name -eq $name -and $_.Status -eq 'pass' }).Count -eq 0 })
    if ($missing.Count -gt 0) { return [pscustomobject]@{ Verdict = 'fail'; Exit = 1; Reason = "the run did not reach or did not pass: $($missing -join ', ')." } }
    $passed = @($Checks | Where-Object { $_.Status -eq 'pass' }).Count
    $notRun = @($Checks | Where-Object { $_.Status -eq 'not-run' }).Count
    return [pscustomobject]@{ Verdict = 'pass'; Exit = 0; Reason = "$passed checks passed, $notRun not run." }
}

# The rows a whole run passes. Get-SetupVerdict asks for each by name.
$script:RequiredRows = @('Setup install', 'Setup version', 'Setup registration', 'Setup start', 'Setup logged version', 'Setup link scheme',
    'Setup exit', 'Setup second start', 'Setup log', 'Setup removal')

#endregion

#region SelfTest

function Invoke-SelfTest {
    $failures = New-Object System.Collections.Generic.List[string]
    function Assert-That { param([bool]$Condition, [string]$Message) if (-not $Condition) { $failures.Add($Message) } }
    function Test-Any { param($Items, [string]$Like) return (@(@($Items) | Where-Object { $_ -like $Like }).Count -gt 0) }

    Assert-That ((ConvertTo-ThreePart '2.5.0.0') -ceq '2.5.0') 'a four-part version gives its three parts'
    Assert-That ((ConvertTo-ThreePart '2.5.0') -eq '' -and (ConvertTo-ThreePart '2.5.0.1') -eq '') 'anything but x.y.z.0 gives nothing'

    $inf = '2026-01-02 03:04:05.678 -06:00 [INF] v2.5.0 Example.App ROROROblox starting (v2.5.0, OS X)'
    $wrn = '2026-01-02 03:04:05.678 -06:00 [WRN] v2.5.0 Example.App something odd'
    $err = '2026-01-02 03:04:05.678 -06:00 [ERR] v2.5.0 Example.App it broke'
    $e = ConvertFrom-LogLine $inf
    Assert-That ($null -ne $e -and $e.Level -ceq 'INF' -and $e.Version -ceq '2.5.0' -and $e.Category -ceq 'Example.App' -and $e.Message -ceq 'ROROROblox starting (v2.5.0, OS X)') 'a log line is read into its parts'
    Assert-That ($null -eq (ConvertFrom-LogLine '   at System.Net.Http.HttpClient.Send()')) 'a stack line is not an entry'
    Assert-That (@(Get-LogFindings -Lines @($inf) -AllowPatterns @()).Count -eq 0) 'a clean log has no findings'
    Assert-That (Test-Any (Get-LogFindings -Lines @($inf, $err) -AllowPatterns @('.*')) '`[ERR`]*it broke') 'an error is a finding whatever the allow-list says'
    Assert-That (Test-Any (Get-LogFindings -Lines @($inf, $wrn) -AllowPatterns @('^another thing')) '`[WRN`]*something odd') 'a warning the allow-list does not name is a finding'
    Assert-That (@(Get-LogFindings -Lines @($inf, $wrn) -AllowPatterns @('^something odd$')).Count -eq 0) 'a warning the allow-list names is not'
    Assert-That (Test-Any (Get-LogFindings -Lines @('not a log line', 'nor this') -AllowPatterns @()) '*matched the expected format*') 'a log that parses as nothing is a finding'
    Assert-That (Test-Any (Get-LogFindings -Lines @() -AllowPatterns @()) '*empty or missing*') 'no log at all is a finding'

    Assert-That ($null -eq (Get-SetupRefusal -RobloxFolder $false -DataFolder $false -InstallFolder $false -UninstallEntries @() -Running @() -Packages @() -Gateways @())) 'an empty machine with no network may run'
    Assert-That ((Get-SetupRefusal -RobloxFolder $true -DataFolder $false -InstallFolder $false -UninstallEntries @() -Running @() -Packages @() -Gateways @()) -like '*Roblox folder*') 'a Roblox folder refuses'
    Assert-That ((Get-SetupRefusal -RobloxFolder $false -DataFolder $true -InstallFolder $false -UninstallEntries @() -Running @() -Packages @() -Gateways @()) -like '*data folder*') 'a RoRoRo data folder refuses'
    Assert-That ((Get-SetupRefusal -RobloxFolder $false -DataFolder $false -InstallFolder $true -UninstallEntries @() -Running @() -Packages @() -Gateways @()) -like '*already has a Setup-installed*') 'an install folder refuses'
    Assert-That ((Get-SetupRefusal -RobloxFolder $false -DataFolder $false -InstallFolder $false -UninstallEntries @('RORORO') -Running @() -Packages @() -Gateways @()) -like '*listed as installed*') 'an uninstall entry refuses'
    Assert-That ((Get-SetupRefusal -RobloxFolder $false -DataFolder $false -InstallFolder $false -UninstallEntries @() -Running @() -Packages @('626LabsLLC.RoRoRoBlox_2.4.0.0_x64__x') -Gateways @()) -like '*package is installed*') 'a Store or sideload package refuses'
    Assert-That ((Get-SetupRefusal -RobloxFolder $false -DataFolder $false -InstallFolder $false -UninstallEntries @() -Running @('ROROROblox.App 41') -Packages @() -Gateways @()) -like '*is running*') 'a running RoRoRo refuses'
    Assert-That ((Get-SetupRefusal -RobloxFolder $false -DataFolder $false -InstallFolder $false -UninstallEntries @() -Running @() -Packages @() -Gateways @('10.0.0.1')) -like '*way out to a network*') 'a machine with a gateway refuses'

    Assert-That (@(Get-SetupInstallProblems -Exited $true -ExitCode 0 -HasApp $true -HasUpdater $true -PackageNames @('RORORO-2.5.0-full.nupkg') -ThreePart '2.5.0').Count -eq 0) 'a whole install has no problems'
    Assert-That (Test-Any (Get-SetupInstallProblems -Exited $false -ExitCode $null -HasApp $true -HasUpdater $true -PackageNames @('RORORO-2.5.0-full.nupkg') -ThreePart '2.5.0') '*did not exit*') 'a Setup that never exits fails'
    Assert-That (Test-Any (Get-SetupInstallProblems -Exited $true -ExitCode 3 -HasApp $true -HasUpdater $true -PackageNames @('RORORO-2.5.0-full.nupkg') -ThreePart '2.5.0') '*exited 3*') 'a Setup that exits non-zero fails'
    Assert-That (Test-Any (Get-SetupInstallProblems -Exited $true -ExitCode 0 -HasApp $false -HasUpdater $true -PackageNames @('RORORO-2.5.0-full.nupkg') -ThreePart '2.5.0') '*no current\ROROROblox.App.exe*') 'an install with no app fails'
    Assert-That (Test-Any (Get-SetupInstallProblems -Exited $true -ExitCode 0 -HasApp $true -HasUpdater $false -PackageNames @('RORORO-2.5.0-full.nupkg') -ThreePart '2.5.0') '*no Update.exe*') 'an install with no updater fails: it could never update or uninstall'
    Assert-That (Test-Any (Get-SetupInstallProblems -Exited $true -ExitCode 0 -HasApp $true -HasUpdater $true -PackageNames @('RORORO-2.4.0-full.nupkg') -ThreePart '2.5.0') '*does not hold RORORO-2.5.0-full.nupkg*') 'another version''s package is not this one''s'

    Assert-That (@(Get-SetupVersionProblems -FileVersion '2.5.0.0' -Version '2.5.0.0').Count -eq 0) 'the right file version passes'
    Assert-That (Test-Any (Get-SetupVersionProblems -FileVersion '2.4.0.0' -Version '2.5.0.0') '*is 2.4.0.0, not 2.5.0.0*') 'another file version fails'
    Assert-That (Test-Any (Get-SetupVersionProblems -FileVersion '' -Version '2.5.0.0') '*no file version*') 'no file version fails'

    $full = 'abcdef1234567890abcdef1234567890abcdef12'
    Assert-That ((Get-StampedCommit "2.5.0.0+$full") -ceq $full -and (Get-StampedCommit '2.5.0.0') -eq '') 'the commit is read out of the product version'
    Assert-That ((Get-SetupStampVerdict -ProductVersion "2.5.0.0+$full" -ExpectedCommit $full -ExpectedName 'v2.5.0.0' -Require $true).Status -ceq 'pass') 'a stamp that is the handed-over commit passes'
    Assert-That ((Get-SetupStampVerdict -ProductVersion "2.5.0.0+$full" -ExpectedCommit $full.Substring(0, 10).ToUpperInvariant() -ExpectedName 'v2.5.0.0' -Require $true).Status -ceq 'pass') 'a short or upper-case commit still matches'
    Assert-That ((Get-SetupStampVerdict -ProductVersion "2.5.0.0+$full" -ExpectedCommit ('1' * 40) -ExpectedName 'v2.5.0.0' -Require $true).Status -ceq 'fail') 'another commit fails when required'
    Assert-That ((Get-SetupStampVerdict -ProductVersion "2.5.0.0+$full" -ExpectedCommit ('1' * 40) -ExpectedName 'v2.5.0.0' -Require $false).Status -ceq 'note') 'and is a note when not'
    Assert-That ((Get-SetupStampVerdict -ProductVersion "2.5.0.0+$full" -ExpectedCommit '' -ExpectedName 'v2.5.0.0' -Require $true).Status -ceq 'fail') 'a required commit that was never handed over has not been met'
    Assert-That ((Get-SetupStampVerdict -ProductVersion '2.5.0.0' -ExpectedCommit $full -ExpectedName 'v2.5.0.0' -Require $true).Status -ceq 'fail') 'a binary with no stamp fails when one is required'

    $root = 'C:\Example\AppData\Local\RORORO'
    $entry = [pscustomobject]@{ KeyName = 'RORORO'; Hive = 'HKCU'; DisplayName = 'RoRoRo'; DisplayVersion = '2.5.0'
        UninstallString = "`"$root\Update.exe`" --uninstall"; QuietUninstallString = "`"$root\Update.exe`" --uninstall --silent" }
    $clone = { param([hashtable]$Change) $o = $entry.PSObject.Copy(); foreach ($k in $Change.Keys) { $o.$k = $Change[$k] }; return $o }
    $menu = @('C:\Example\AppData\Roaming\Microsoft\Windows\Start Menu\Programs\RoRoRo.lnk')
    Assert-That (@(Get-SetupRegistrationProblems -Entries @($entry) -ThreePart '2.5.0' -InstallRoot $root -StartMenuShortcuts $menu).Count -eq 0) 'a whole registration has no problems'
    Assert-That (Test-Any (Get-SetupRegistrationProblems -Entries @() -ThreePart '2.5.0' -InstallRoot $root -StartMenuShortcuts $menu) '*no uninstall entry*') 'no uninstall entry fails'
    Assert-That (Test-Any (Get-SetupRegistrationProblems -Entries @($entry, $entry) -ThreePart '2.5.0' -InstallRoot $root -StartMenuShortcuts $menu) '2 uninstall entries*') 'two uninstall entries fail'
    Assert-That (Test-Any (Get-SetupRegistrationProblems -Entries @(& $clone @{ DisplayVersion = '2.4.0' }) -ThreePart '2.5.0' -InstallRoot $root -StartMenuShortcuts $menu) "*says version '2.4.0'*") 'another listed version fails'
    Assert-That (Test-Any (Get-SetupRegistrationProblems -Entries @(& $clone @{ Hive = 'HKLM' }) -ThreePart '2.5.0' -InstallRoot $root -StartMenuShortcuts $menu) '*under HKLM*') 'a machine-wide entry fails: Setup installs for one user'
    Assert-That (Test-Any (Get-SetupRegistrationProblems -Entries @(& $clone @{ QuietUninstallString = '"C:\Elsewhere\Update.exe" --uninstall --silent' }) -ThreePart '2.5.0' -InstallRoot $root -StartMenuShortcuts $menu) '*QuietUninstallString does not run*') 'an uninstall command for another folder fails'
    Assert-That (Test-Any (Get-SetupRegistrationProblems -Entries @(& $clone @{ UninstallString = '' }) -ThreePart '2.5.0' -InstallRoot $root -StartMenuShortcuts $menu) '*has no UninstallString*') 'no uninstall command fails'
    Assert-That (Test-Any (Get-SetupRegistrationProblems -Entries @($entry) -ThreePart '2.5.0' -InstallRoot $root -StartMenuShortcuts @()) '*no RoRoRo shortcut in the Start menu*') 'no Start-menu shortcut fails'

    $window = [pscustomobject]@{ Title = 'RoRoRo'; Path = "$root\current\ROROROblox.App.exe" }
    Assert-That (@(Get-SetupStartProblems -Window $window -InstallRoot $root -RunningAfterSetup @() -StartedBy 'shortcut').Count -eq 0) 'a window from the installed copy, started by the shortcut, passes'
    Assert-That (Test-Any (Get-SetupStartProblems -Window $null -InstallRoot $root -RunningAfterSetup @() -StartedBy 'shortcut') '*no main window*') 'no window fails'
    Assert-That (Test-Any (Get-SetupStartProblems -Window ([pscustomobject]@{ Title = 'RoRoRo [test data]'; Path = $window.Path }) -InstallRoot $root -RunningAfterSetup @() -StartedBy 'shortcut') '*titled*') 'a test-data title fails: an installed copy runs on the real folder'
    Assert-That (Test-Any (Get-SetupStartProblems -Window ([pscustomobject]@{ Title = 'RoRoRo'; Path = 'C:\Elsewhere\ROROROblox.App.exe' }) -InstallRoot $root -RunningAfterSetup @() -StartedBy 'shortcut') '*not the installed copy*') 'a window from another copy fails'
    Assert-That (Test-Any (Get-SetupStartProblems -Window $window -InstallRoot $root -RunningAfterSetup @('pid 4') -StartedBy 'shortcut') '*left the app running*') 'a silent Setup that starts the app is a change, and fails'
    Assert-That (Test-Any (Get-SetupStartProblems -Window $window -InstallRoot $root -RunningAfterSetup @() -StartedBy 'path') '*not started by the Start-menu shortcut*') 'a start by path is not what a person does'

    $msgs = { param([string[]]$Messages) return @($Messages | ForEach-Object { [pscustomobject]@{ Level = 'INF'; Message = $_ } }) }
    $start = 'ROROROblox starting (v2.5.0, OS X)'; $mutex = 'Startup mutex: name=Example, source="Default", acquired=true.'
    Assert-That (@(Get-SetupLoggedVersionProblems -Messages (& $msgs @($start, $mutex, $start, $mutex)) -ThreePart '2.5.0' -Starts 2).Count -eq 0) 'two starts, two starting lines, two finished startups'
    Assert-That (Test-Any (Get-SetupLoggedVersionProblems -Messages (& $msgs @($start, $mutex)) -ThreePart '2.5.0' -Starts 2) '1 starting line(s)*for 2 start(s)*') 'a start that logged nothing fails'
    Assert-That (Test-Any (Get-SetupLoggedVersionProblems -Messages (& $msgs @('ROROROblox starting (v2.4.0, OS X)', $mutex)) -ThreePart '2.5.0' -Starts 1) '*another version*') 'a start that logs another version fails'
    Assert-That (Test-Any (Get-SetupLoggedVersionProblems -Messages (& $msgs @('ROROROblox starting (v2.5.01, OS X)', $mutex)) -ThreePart '2.5.0' -Starts 1) '*another version*') 'a version that only begins the same is another version'
    Assert-That (Test-Any (Get-SetupLoggedVersionProblems -Messages (& $msgs @($start)) -ThreePart '2.5.0' -Starts 1) '*startup did not finish*') 'a start with no mutex line did not finish'
    Assert-That (Test-Any (Get-SetupLoggedVersionProblems -Messages (& $msgs @($start, 'Startup mutex: name=Example, source="Default", acquired=false.')) -ThreePart '2.5.0' -Starts 1) '*did not take the singleton name*') 'a start that lost the name fails on an empty machine'

    $reg = [pscustomobject]@{ Scheme = 'roblox-rororo'; Command = "`"$root\current\ROROROblox.App.exe`" `"%1`"" }
    Assert-That (@(Get-SetupSchemeProblems -Registrations @($reg) -InstallRoot $root).Count -eq 0) 'the link scheme, pointing at the installed exe, passes'
    Assert-That (Test-Any (Get-SetupSchemeProblems -Registrations @() -InstallRoot $root) '*is not registered*') 'no link scheme fails'
    Assert-That (Test-Any (Get-SetupSchemeProblems -Registrations @([pscustomobject]@{ Scheme = 'roblox-rororo'; Command = '"C:\Elsewhere\ROROROblox.App.exe" "%1"' }) -InstallRoot $root) '*runs*') 'a link scheme pointing elsewhere fails'
    Assert-That (Test-Any (Get-SetupSchemeProblems -Registrations @([pscustomobject]@{ Scheme = 'roblox-rororo'; Command = "`"$root\current\ROROROblox.App.exe`"" }) -InstallRoot $root) '*runs*') 'a link scheme that drops the link fails'

    Assert-That (@(Get-SetupExitProblems -Closed $true -ExitCode 0 -ExitLines 1 -ExpectedExitLines 1 -LastExit 'clean').Count -eq 0) 'a clean exit passes'
    Assert-That (Test-Any (Get-SetupExitProblems -Closed $false -ExitCode $null -ExitLines 0 -ExpectedExitLines 1 -LastExit '') '*did not exit*') 'an app that ignores the close fails'
    Assert-That (Test-Any (Get-SetupExitProblems -Closed $true -ExitCode 1 -ExitLines 1 -ExpectedExitLines 1 -LastExit 'clean') '*exit code 1*') 'a non-zero exit fails'
    Assert-That (Test-Any (Get-SetupExitProblems -Closed $true -ExitCode 0 -ExitLines 0 -ExpectedExitLines 1 -LastExit 'clean') "0 'exiting (code 0)' line(s)*") 'an exit the log does not record fails'
    Assert-That (Test-Any (Get-SetupExitProblems -Closed $true -ExitCode 0 -ExitLines 1 -ExpectedExitLines 1 -LastExit 'running') "*says 'running'*") 'a last-exit record that is not clean fails'

    $gone = @{ Ran = $true; Exited = $true; ExitCode = 0; InstallRootLeft = $false; EntriesLeft = @(); ShortcutsLeft = @(); RunningLeft = @(); SchemesLeft = @(); RunValuesLeft = @(); DataLeft = $false; KnownLeftSchemes = @('roblox-rororo') }
    $with = { param([hashtable]$Change) $h = @{}; foreach ($k in $gone.Keys) { $h[$k] = $gone[$k] }; foreach ($k in $Change.Keys) { $h[$k] = $Change[$k] }; return (Get-SetupRemovalVerdict @h) }
    $r = & $with @{}
    Assert-That (@($r.Problems).Count -eq 0 -and @($r.Left).Count -eq 0) 'an uninstall that takes everything has no problems and leaves nothing'
    $r = & $with @{ SchemesLeft = @('roblox-rororo'); DataLeft = $true }
    Assert-That (@($r.Problems).Count -eq 0 -and @($r.Left).Count -eq 2 -and (Test-Any $r.Left '*roblox-rororo link registration*') -and (Test-Any $r.Left '*data folder*')) 'the known leftovers are said, not failed'
    $r = & $with @{ SchemesLeft = @('roblox-rororo', 'rororo-discord') }
    Assert-That (Test-Any $r.Problems '*not on the known list: rororo-discord*') 'a leftover registration nobody has written down fails'
    $r = & $with @{ SchemesLeft = @('roblox-rororo'); KnownLeftSchemes = @() }
    Assert-That (Test-Any $r.Problems '*not on the known list: roblox-rororo*') 'and once the known list is empty, the scheme being left fails'
    Assert-That (Test-Any (& $with @{ InstallRootLeft = $true }).Problems '*install folder is still there*') 'an install folder left behind fails'
    Assert-That (Test-Any (& $with @{ EntriesLeft = @('RORORO') }).Problems '*still listed as installed*') 'an uninstall entry left behind fails'
    Assert-That (Test-Any (& $with @{ ShortcutsLeft = @('x.lnk') }).Problems '*shortcuts left*') 'a shortcut left behind fails'
    Assert-That (Test-Any (& $with @{ RunValuesLeft = @('RoRoRo') }).Problems '*run-at-login value*') 'a run-at-login value left behind fails'
    Assert-That (Test-Any (& $with @{ RunningLeft = @('pid 9') }).Problems '*still running*') 'an app still running after the uninstall fails'
    Assert-That (Test-Any (& $with @{ ExitCode = 5 }).Problems '*uninstall exited 5*') 'a failed uninstall fails'
    Assert-That (Test-Any (& $with @{ Ran = $false }).Problems '*no uninstall command*') 'no uninstall command to run fails'

    $rows = { param([string[]]$Fail = @(), [string[]]$Drop = @()) return @($script:RequiredRows | Where-Object { $Drop -notcontains $_ } | ForEach-Object { $status = 'pass'; if ($Fail -contains $_) { $status = 'fail' }; [pscustomobject]@{ Name = $_; Status = $status } }) }
    $v = Get-SetupVerdict -Checks (@(& $rows) + [pscustomobject]@{ Name = 'Setup walk'; Status = 'not-run' } + [pscustomobject]@{ Name = 'Setup leaves behind'; Status = 'note' }) -Required $script:RequiredRows
    Assert-That ($v.Exit -eq 0 -and $v.Verdict -ceq 'pass' -and $v.Reason -ceq '10 checks passed, 1 not run.') 'every required row passed is a pass, and the reason counts what was not run'
    $v = Get-SetupVerdict -Checks (& $rows -Fail @('Setup exit')) -Required $script:RequiredRows
    Assert-That ($v.Exit -eq 1 -and $v.Reason -like '*failed: Setup exit*') 'one failed row is a failure, by name'
    $v = Get-SetupVerdict -Checks (& $rows -Drop @('Setup removal', 'Setup log')) -Required $script:RequiredRows
    Assert-That ($v.Exit -eq 1 -and $v.Reason -like '*did not reach or did not pass: Setup log, Setup removal*') 'a run that stopped before its last rows is not a pass'
    $v = Get-SetupVerdict -Checks @() -Required $script:RequiredRows
    Assert-That ($v.Exit -eq 1) 'no rows at all is not a pass'
    $list = New-Object System.Collections.Generic.List[object]
    foreach ($row in @(& $rows)) { $list.Add($row) }
    $v = $null
    try { $v = Get-SetupVerdict -Checks $list -Required $script:RequiredRows } catch { }
    Assert-That ($null -ne $v -and $v.Exit -eq 0) 'the rows are read from a generic list as the run hands them over, under Windows PowerShell too'

    if ($failures.Count -gt 0) {
        $failures | ForEach-Object { Write-Host "  FAIL $_" -ForegroundColor Red }
        Write-Host "$($failures.Count) self-test assertion(s) failed." -ForegroundColor Red
        exit 1
    }
    Write-Host "Self-test passed (PowerShell $($PSVersionTable.PSVersion))." -ForegroundColor Green
    exit 0
}

if ($SelfTest) { Invoke-SelfTest }

#endregion

#region Machine reads

function Get-RoRoRo { return @(Get-Process -Name $script:ProcessName -ErrorAction SilentlyContinue) }

function Get-Gateways {
    # Every gateway of an interface that is up. None: nothing leaves this machine.
    $out = New-Object System.Collections.Generic.List[string]
    foreach ($nic in [System.Net.NetworkInformation.NetworkInterface]::GetAllNetworkInterfaces()) {
        if ($nic.OperationalStatus -ne 'Up' -or $nic.NetworkInterfaceType -eq 'Loopback') { continue }
        foreach ($g in $nic.GetIPProperties().GatewayAddresses) { if ($g.Address -and ('0.0.0.0', '::') -notcontains "$($g.Address)") { $out.Add("$($g.Address)") } }
    }
    return $out.ToArray()
}

function Get-UninstallEntries {
    $found = New-Object System.Collections.Generic.List[object]
    foreach ($hive in 'HKCU', 'HKLM') {
        foreach ($k in @(Get-ChildItem "${hive}:\Software\Microsoft\Windows\CurrentVersion\Uninstall" -ErrorAction SilentlyContinue)) {
            $v = Get-ItemProperty $k.PSPath -ErrorAction SilentlyContinue
            $get = { param([string]$n) if ($v -and $v.PSObject.Properties[$n]) { [string]$v.$n } else { '' } }
            if ("$(& $get 'DisplayName') $($k.PSChildName)" -match 'RoRoRo') {
                $found.Add([pscustomobject]@{ KeyName = $k.PSChildName; Hive = $hive; DisplayName = (& $get 'DisplayName'); DisplayVersion = (& $get 'DisplayVersion'); Publisher = (& $get 'Publisher')
                        UninstallString = (& $get 'UninstallString'); QuietUninstallString = (& $get 'QuietUninstallString') })
            }
        }
    }
    return $found.ToArray()
}

function Get-Shortcuts {
    $places = @((Join-Path $env:APPDATA 'Microsoft\Windows\Start Menu\Programs'), (Join-Path $env:USERPROFILE 'Desktop'), (Join-Path $env:PUBLIC 'Desktop'))
    $found = New-Object System.Collections.Generic.List[string]
    foreach ($place in $places) { foreach ($f in @(Get-ChildItem $place -Recurse -Filter *.lnk -ErrorAction SilentlyContinue)) { if ($f.Name -match 'RoRoRo') { $found.Add($f.FullName) } } }
    return $found.ToArray()
}

function Get-ClassRegistrations {
    $found = New-Object System.Collections.Generic.List[object]
    foreach ($k in @(Get-ChildItem 'HKCU:\Software\Classes' -ErrorAction SilentlyContinue)) {
        $cmdKey = Join-Path $k.PSPath 'shell\open\command'
        if (-not (Test-Path -LiteralPath $cmdKey)) { continue }
        $cmd = [string](Get-Item -LiteralPath $cmdKey).GetValue('')
        if ($cmd -match 'RORORO') { $found.Add([pscustomobject]@{ Scheme = $k.PSChildName; Command = $cmd }) }
    }
    return $found.ToArray()
}

function Get-RunValues {
    $key = Get-Item 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -ErrorAction SilentlyContinue
    if (-not $key) { return @() }
    return @($key.GetValueNames() | Where-Object { [string]$key.GetValue($_) -match 'RORORO' })
}

function Read-SharedText {
    # The app holds its log open for writing.
    param([string]$Path)
    $fs = [IO.File]::Open($Path, [IO.FileMode]::Open, [IO.FileAccess]::Read, [IO.FileShare]::ReadWrite)
    try { $sr = New-Object IO.StreamReader($fs); try { return $sr.ReadToEnd() } finally { $sr.Dispose() } } finally { $fs.Dispose() }
}

function Get-LogLines {
    param([string]$DataDir)
    $dir = Join-Path $DataDir 'logs'
    if (-not (Test-Path -LiteralPath $dir)) { return @() }
    $all = New-Object System.Collections.Generic.List[string]
    foreach ($f in @(Get-ChildItem -LiteralPath $dir -Filter '*.log' | Sort-Object Name)) {
        foreach ($line in ((Read-SharedText $f.FullName) -split "`r?`n")) { if ($line.Length -gt 0) { $all.Add($line) } }
    }
    return $all.ToArray()
}

function Wait-Until {
    param([scriptblock]$Condition, [int]$TimeoutSeconds)
    $sw = [Diagnostics.Stopwatch]::StartNew()
    while ($sw.Elapsed.TotalSeconds -lt $TimeoutSeconds) {
        if (& $Condition) { return $true }
        Start-Sleep -Milliseconds 400
    }
    return [bool](& $Condition)
}

function Wait-MainWindow {
    # A main window with its title set. A handle shows up a moment before the title does (the
    # lane read '' once, 2026-12-11), so a window with no title yet is waited on; one that
    # never gets a title is returned as it is, and the start row says so.
    param([int]$TimeoutSeconds)
    $sw = [Diagnostics.Stopwatch]::StartNew()
    $seen = $null
    while ($sw.Elapsed.TotalSeconds -lt $TimeoutSeconds) {
        foreach ($p in Get-RoRoRo) {
            $p.Refresh()
            if ($p.MainWindowHandle -eq [IntPtr]::Zero) { continue }
            $found = [pscustomobject]@{ ProcessId = $p.Id; Title = [string]$p.MainWindowTitle; Path = $p.Path; Seconds = [math]::Round($sw.Elapsed.TotalSeconds, 1) }
            if ($found.Title) { return $found }
            if (-not $seen) { $seen = $found }
            if ($sw.Elapsed.TotalSeconds - $seen.Seconds -gt 20) { return $found }
        }
        Start-Sleep -Milliseconds 300
    }
    return $seen
}

function Close-FromOutside {
    # taskkill without /F posts a close to one window: what a person's X does, and what the
    # app answers by quitting. Only ever called with the process this script started.
    param([int]$ProcessId, [int]$TimeoutSeconds)
    $p = Get-Process -Id $ProcessId -ErrorAction SilentlyContinue
    if (-not $p) { return [pscustomobject]@{ Closed = $false; ExitCode = $null; Seconds = 0 } }
    $null = $p.Handle
    $sw = [Diagnostics.Stopwatch]::StartNew()
    $null = & taskkill /PID $ProcessId 2>&1
    $exited = $p.WaitForExit($TimeoutSeconds * 1000)
    $code = $null
    if ($exited) { try { $code = $p.ExitCode } catch { } }
    return [pscustomobject]@{ Closed = $exited; ExitCode = $code; Seconds = [math]::Round($sw.Elapsed.TotalSeconds, 1) }
}

#endregion

#region The run

$script:Checks = New-Object System.Collections.Generic.List[object]
function Add-Check {
    param([string]$Name, [ValidateSet('pass', 'fail', 'note', 'not-run')][string]$Status, [string]$Detail)
    $script:Checks.Add([pscustomobject]@{ Name = $Name; Status = $Status; Detail = $Detail })
    $colour = switch ($Status) { 'pass' { 'Green' } 'fail' { 'Red' } 'note' { 'Yellow' } default { 'DarkGray' } }
    Write-Host ("  {0,-7} {1}: {2}" -f $Status.ToUpperInvariant(), $Name, $Detail) -ForegroundColor $colour
}
function Add-Row {
    # A row from a list of problems: none is a pass with the evidence, any is a failure naming them.
    param([string]$Name, [string[]]$Problems, [string]$Evidence)
    $Problems = @($Problems | Where-Object { $_ })
    if ($Problems.Count -eq 0) { Add-Check $Name 'pass' $Evidence } else { Add-Check $Name 'fail' ($Problems -join '; ') }
}

function Write-Report {
    param([string]$Verdict, [string]$Reason, $Facts)
    New-Item -ItemType Directory -Path $OutDir -Force | Out-Null
    $stem = [IO.Path]::GetFileNameWithoutExtension($Setup)
    $report = [ordered]@{ verdict = $Verdict; reason = $Reason; at = (Get-Date).ToString('o'); lane = 'setup'; version = $Version }
    foreach ($k in $Facts.Keys) { $report[$k] = $Facts[$k] }
    $report.checks = @($script:Checks | ForEach-Object { [ordered]@{ name = $_.Name; status = $_.Status; detail = $_.Detail } })
    $utf8 = New-Object Text.UTF8Encoding $false
    [IO.File]::WriteAllText((Join-Path $OutDir "$stem.setup.json"), ($report | ConvertTo-Json -Depth 6), $utf8)
    $md = New-Object System.Collections.Generic.List[string]
    $md.Add("# Setup lane report: $stem"); $md.Add('')
    $md.Add("**Verdict: $Verdict.** $Reason"); $md.Add('')
    foreach ($k in $Facts.Keys) { $md.Add("- ${k}: $($Facts[$k])") }
    $md.Add(''); $md.Add('| Status | Check | Evidence |'); $md.Add('|---|---|---|')
    foreach ($c in $script:Checks) { $md.Add("| $($c.Status) | $($c.Name) | $($c.Detail -replace '\|', '/') |") }
    [IO.File]::WriteAllText((Join-Path $OutDir "$stem.setup.md"), (($md -join "`n") + "`n"), $utf8)
    Write-Host "report: $(Join-Path $OutDir "$stem.setup.json")"
}

if (-not $Setup -or -not $Version -or -not $OutDir) { throw 'give -Setup, -Version and -OutDir (or -SelfTest).' }
$threePart = ConvertTo-ThreePart $Version
if (-not $threePart) { throw "'$Version' is not a four-part version ending in .0" }

$installRoot = Join-Path $env:LOCALAPPDATA $script:PackId
$dataRoot = Join-Path $env:LOCALAPPDATA 'ROROROblox'
$appExe = Join-Path $installRoot "current\$script:AppExeName"
$facts = [ordered]@{ setupFile = (Split-Path $Setup -Leaf) }
Write-Host "Setup lane: $Setup"

# ---- Where it may run. Read-only; a refusal changes nothing.
$cannot = $null
if (-not (Test-Path -LiteralPath $Setup)) { $cannot = "Setup file not found: $Setup" }
if (-not $cannot) {
    $packages = @()
    try { $packages = @(Get-AppxPackage -Name '626LabsLLC.RoRoRoBlox' -ErrorAction Stop | ForEach-Object { [string]$_.PackageFullName }) } catch { $cannot = "the installed packages could not be read: $($_.Exception.Message)" }
}
if (-not $cannot) {
    $cannot = Get-SetupRefusal -RobloxFolder (Test-Path -LiteralPath (Join-Path $env:LOCALAPPDATA 'Roblox')) -DataFolder (Test-Path -LiteralPath $dataRoot) -InstallFolder (Test-Path -LiteralPath $installRoot) `
        -UninstallEntries @(Get-UninstallEntries | ForEach-Object { "$($_.Hive) $($_.KeyName)" }) `
        -Running @(Get-Process -Name $script:ClientProcessName, $script:ProcessName -ErrorAction SilentlyContinue | ForEach-Object { "$($_.ProcessName) $($_.Id)" }) `
        -Packages $packages -Gateways @(Get-Gateways)
}
if ($cannot) {
    Add-Check 'Where it runs' 'fail' $cannot
    Write-Report 'could-not-run' $cannot $facts
    Write-Host "COULD NOT RUN: $cannot" -ForegroundColor Yellow
    exit 2
}
Add-Check 'Where it runs' 'pass' ("no Roblox, no RoRoRo of any kind, no way out to a network; {0}, user {1}, PowerShell {2}" -f [Environment]::OSVersion.VersionString, $env:USERNAME, $PSVersionTable.PSVersion)

$allow = @()
if ($AllowList -and (Test-Path -LiteralPath $AllowList)) { $allow = @((Get-Content -LiteralPath $AllowList -Raw | ConvertFrom-Json).warnings | ForEach-Object { [string]$_.pattern }) }

try {
    # ---- The file.
    $item = Get-Item -LiteralPath $Setup
    $facts.setupSha256 = (Get-FileHash -LiteralPath $Setup -Algorithm SHA256).Hash.ToLowerInvariant()
    $facts.setupBytes = $item.Length
    $signature = [string](Get-AuthenticodeSignature -LiteralPath $Setup).Status
    Add-Check 'Setup file' 'note' ("{0:n0} bytes, sha256 {1}; file version {2}; signature: {3} (a file that is not signed draws the SmartScreen prompt on a download)" -f $item.Length, $facts.setupSha256, $item.VersionInfo.FileVersion, $signature)

    # ---- The install, silent.
    $sw = [Diagnostics.Stopwatch]::StartNew()
    $p = Start-Process -FilePath $Setup -ArgumentList '--silent' -PassThru
    $exited = $p.WaitForExit(240000)
    $setupSeconds = [math]::Round($sw.Elapsed.TotalSeconds, 1)
    $setupExit = $null
    if ($exited) { $setupExit = $p.ExitCode } else { try { $p.Kill() } catch { } }
    [void](Wait-Until { Test-Path -LiteralPath $appExe } 15)
    Start-Sleep -Seconds 3
    $packageNames = @(Get-ChildItem -LiteralPath (Join-Path $installRoot 'packages') -Filter '*.nupkg' -ErrorAction SilentlyContinue | ForEach-Object { $_.Name })
    $fileCount = @(Get-ChildItem -LiteralPath (Join-Path $installRoot 'current') -Recurse -File -Force -ErrorAction SilentlyContinue).Count
    Add-Row 'Setup install' (Get-SetupInstallProblems -Exited $exited -ExitCode $setupExit -HasApp (Test-Path -LiteralPath $appExe) -HasUpdater (Test-Path -LiteralPath (Join-Path $installRoot 'Update.exe')) -PackageNames $packageNames -ThreePart $threePart) `
        ("Setup --silent exited 0 in $setupSeconds s; $installRoot holds current\ ($fileCount files), Update.exe and packages\$($packageNames -join ', ')")
    if (-not (Test-Path -LiteralPath $appExe)) { throw 'stop' }

    $vi = (Get-Item -LiteralPath $appExe).VersionInfo
    $facts.productVersion = [string]$vi.ProductVersion
    Add-Row 'Setup version' (Get-SetupVersionProblems -FileVersion ([string]$vi.FileVersion) -Version $Version) "the installed exe is file version $($vi.FileVersion)"
    $stamp = Get-SetupStampVerdict -ProductVersion ([string]$vi.ProductVersion) -ExpectedCommit $ExpectedCommit -ExpectedName $ExpectedCommitName -Require ([bool]$RequireTagCommit)
    Add-Check 'Setup stamped commit' $stamp.Status $stamp.Detail

    $entries = @(Get-UninstallEntries)
    $shortcuts = @(Get-Shortcuts)
    $menu = @($shortcuts | Where-Object { $_ -like '*\Start Menu\*' })
    $publisher = ''; if ($entries.Count -gt 0) { $publisher = $entries[0].Publisher }
    Add-Row 'Setup registration' (Get-SetupRegistrationProblems -Entries $entries -ThreePart $threePart -InstallRoot $installRoot -StartMenuShortcuts $menu) `
        ("one entry for this user: RoRoRo $threePart, publisher '$publisher', uninstall through this install's Update.exe; shortcuts: $(@($shortcuts | ForEach-Object { Split-Path (Split-Path $_ -Parent) -Leaf }) -join ', ')")

    # ---- First start, the way a person starts it.
    $runningAfterSetup = @(Get-RoRoRo | ForEach-Object { "pid $($_.Id)" })
    $startedBy = 'nothing'
    if ($runningAfterSetup.Count -gt 0) { $startedBy = 'Setup' }
    elseif ($menu.Count -gt 0) { Start-Process -FilePath $menu[0] | Out-Null; $startedBy = 'shortcut' }
    else { Start-Process -FilePath $appExe | Out-Null; $startedBy = 'path' }
    $window = Wait-MainWindow 90
    $windowSeconds = 0; if ($window) { $windowSeconds = $window.Seconds }
    Add-Row 'Setup start' (Get-SetupStartProblems -Window $window -InstallRoot $installRoot -RunningAfterSetup $runningAfterSetup -StartedBy $startedBy) `
        "nothing was running after the silent Setup; the Start-menu shortcut brought up 'RoRoRo' from current\ in $windowSeconds s"
    if (-not $window) { throw 'stop' }
    [void](Wait-Until { @(Get-LogMessages (Get-LogLines $dataRoot) | Where-Object { $_.Message -like 'Startup mutex: *' }).Count -ge 1 } 40)
    [void](Wait-Until { @(Get-ClassRegistrations | Where-Object { $_.Scheme -eq $script:SchemeName }).Count -ge 1 } 15)
    Start-Sleep -Seconds 5

    Add-Row 'Setup link scheme' (Get-SetupSchemeProblems -Registrations @(Get-ClassRegistrations) -InstallRoot $installRoot) "$script:SchemeName runs the installed exe with the link"

    # ---- An outside close.
    $close = Close-FromOutside -ProcessId $window.ProcessId -TimeoutSeconds 30
    Start-Sleep -Seconds 2
    $exitLines = @(Get-LogMessages (Get-LogLines $dataRoot) | Where-Object { $_.Message -eq 'ROROROblox exiting (code 0).' }).Count
    $lastExit = ''
    try { $lastExit = [string]((Get-Content -LiteralPath (Join-Path $dataRoot 'last-exit.json') -Raw | ConvertFrom-Json).state) } catch { }
    Add-Row 'Setup exit' (Get-SetupExitProblems -Closed $close.Closed -ExitCode $close.ExitCode -ExitLines $exitLines -ExpectedExitLines 1 -LastExit $lastExit) `
        "exit code 0 in $($close.Seconds) s after an outside close; the log says exiting (code 0); last-exit.json says clean"
    if (-not $close.Closed) { throw 'stop' }

    # ---- A second start: the first one's files are there now.
    $how = 'path'
    if ($menu.Count -gt 0) { Start-Process -FilePath $menu[0] | Out-Null; $how = 'shortcut' } else { Start-Process -FilePath $appExe | Out-Null }
    $window2 = Wait-MainWindow 90
    $second = New-Object System.Collections.Generic.List[string]
    foreach ($problem in @(Get-SetupStartProblems -Window $window2 -InstallRoot $installRoot -RunningAfterSetup @() -StartedBy $how)) { $second.Add($problem) }
    $close2 = $null
    if ($window2) {
        [void](Wait-Until { @(Get-LogMessages (Get-LogLines $dataRoot) | Where-Object { $_.Message -like 'Startup mutex: *' }).Count -ge 2 } 40)
        Start-Sleep -Seconds 5
        $close2 = Close-FromOutside -ProcessId $window2.ProcessId -TimeoutSeconds 30
        Start-Sleep -Seconds 2
        $exitLines = @(Get-LogMessages (Get-LogLines $dataRoot) | Where-Object { $_.Message -eq 'ROROROblox exiting (code 0).' }).Count
        $lastExit = ''
        try { $lastExit = [string]((Get-Content -LiteralPath (Join-Path $dataRoot 'last-exit.json') -Raw | ConvertFrom-Json).state) } catch { }
        foreach ($problem in @(Get-SetupExitProblems -Closed $close2.Closed -ExitCode $close2.ExitCode -ExitLines $exitLines -ExpectedExitLines 2 -LastExit $lastExit)) { $second.Add($problem) }
    }
    $w2 = 0; $c2 = 0; if ($window2) { $w2 = $window2.Seconds }; if ($close2) { $c2 = $close2.Seconds }
    Add-Row 'Setup second start' $second.ToArray() "the shortcut brought the window up again in $w2 s; an outside close ended it with exit code 0 in $c2 s"

    # ---- The log of both starts.
    $lines = @(Get-LogLines $dataRoot)
    $messages = @(Get-LogMessages $lines)
    Add-Row 'Setup logged version' (Get-SetupLoggedVersionProblems -Messages $messages -ThreePart $threePart -Starts 2) "both starts logged 'ROROROblox starting (v$threePart' and took the singleton name"
    Add-Row 'Setup log' (Get-LogFindings -Lines $lines -AllowPatterns $allow) "$($messages.Count) entries over two starts: no error, no warning the allow-list does not name"
    $logOut = Join-Path $OutDir 'setup-logs'
    New-Item -ItemType Directory -Path $logOut -Force | Out-Null
    Copy-Item -Path (Join-Path $dataRoot 'logs\*') -Destination $logOut -Force -ErrorAction SilentlyContinue

    # ---- The uninstall, the way Add or remove programs runs it, quietly.
    $entry = @(Get-UninstallEntries) | Select-Object -First 1
    $ran = $false; $uExited = $false; $uCode = $null; $uSeconds = 0
    if ($entry -and ($entry.QuietUninstallString -or $entry.UninstallString)) {
        $cmd = $entry.QuietUninstallString
        if (-not $cmd) { $cmd = "$($entry.UninstallString) --silent" }
        $ran = $true
        $sw = [Diagnostics.Stopwatch]::StartNew()
        $u = Start-Process -FilePath $env:ComSpec -ArgumentList "/s /c `"$cmd`"" -PassThru -WindowStyle Hidden
        $uExited = $u.WaitForExit(120000)
        if ($uExited) { $uCode = $u.ExitCode } else { try { $u.Kill() } catch { } }
        $uSeconds = [math]::Round($sw.Elapsed.TotalSeconds, 1)
        [void](Wait-Until { -not (Test-Path -LiteralPath $installRoot) } 30)
        Start-Sleep -Seconds 3
    }
    $removal = Get-SetupRemovalVerdict -Ran $ran -Exited $uExited -ExitCode $uCode -InstallRootLeft (Test-Path -LiteralPath $installRoot) `
        -EntriesLeft @(Get-UninstallEntries | ForEach-Object { "$($_.Hive) $($_.KeyName)" }) -ShortcutsLeft @(Get-Shortcuts) -RunningLeft @(Get-RoRoRo | ForEach-Object { "pid $($_.Id)" }) `
        -SchemesLeft @(Get-ClassRegistrations | ForEach-Object { $_.Scheme }) -RunValuesLeft @(Get-RunValues) -DataLeft (Test-Path -LiteralPath $dataRoot) -KnownLeftSchemes $script:KnownLeftSchemes
    Add-Row 'Setup removal' $removal.Problems "the quiet uninstall exited 0 in $uSeconds s; the install folder, the uninstall entry and the shortcuts are gone, and nothing is running"
    if (@($removal.Left).Count -gt 0) { Add-Check 'Setup leaves behind' 'note' (@($removal.Left) -join '; ') }
    else { Add-Check 'Setup leaves behind' 'note' 'nothing: no data folder, no link registration' }
}
catch {
    if ($_.Exception.Message -ne 'stop') { Add-Check 'Setup lane' 'fail' "the lane stopped: $($_.Exception.Message) (line $($_.InvocationInfo.ScriptLineNumber))" }
}

# ---- What this lane does not do. Said every time.
Add-Check 'Setup update' 'not-run' 'an older Setup-installed version finding, staging and applying this one was not run: the sandbox has no network, and nothing here serves a release feed'
Add-Check 'Setup walk' 'not-run' 'the walk of the windows and pages was not run on the Setup-installed copy; the unpacked and installed package passes walk the same binaries'
Add-Check 'Setup languages' 'not-run' 'the nine languages were not started on the Setup-installed copy'
Add-Check 'Setup network' 'not-run' 'the app''s own network reads (compat, known issues, update check) had nowhere to go; each is logged below warning level when it fails'
Add-Check 'Setup prompt' 'not-run' 'the interactive Setup (its window, the SmartScreen prompt on a downloaded file) was not run; this is the silent install'

$verdict = Get-SetupVerdict -Checks $script:Checks.ToArray() -Required $script:RequiredRows
Write-Report $verdict.Verdict $verdict.Reason $facts
$word = 'FAIL'; $colour = 'Red'
if ($verdict.Exit -eq 0) { $word = 'PASS'; $colour = 'Green' }
Write-Host "${word}: $($verdict.Reason)" -ForegroundColor $colour
exit $verdict.Exit

#endregion
