#Requires -Version 7.0
<#
.SYNOPSIS
    Starts the exact bytes of a built RoRoRo package and answers pass, fail, or could not run.

.DESCRIPTION
    The gap this closes: 1.44.0.0 was certified and published on a green unit suite with its built
    binary never started. This script unpacks a .msix, starts the app inside it on a test data
    folder, walks it, closes it from outside, and compares the owner's real folders before and
    after. Design: docs/cart-runs/2026-12-11-release-smoke-gate/design.md. Every anchor below was
    measured on the shipped 1.44.0.0 package first (known-answers.md in the same folder).

    Exit 0  pass: these bytes started, walked and exited cleanly.
    Exit 1  fail: a check found something. The report names it.
    Exit 2  could not run: RoRoRo is already open, or a tool is missing. Never a pass, never a skip.

    What this version runs: pass A, the first run on an empty profile with the network on. Pass B
    (a seeded profile with the network cut, and the nine languages) is not built yet; the report
    says so on every run instead of leaving it out.

    Lines that do not move:
      - It never starts while a RoRoRo is running, and never closes one it did not start.
      - It launches no account and touches no Roblox client. A RoRoRo start does act on Roblox
        processes by itself (it ends a lone windowless tray client); the report records every
        Roblox client before and after, and fails if a windowed one ended, or a windowless one
        ended while a game was open.
      - RORORO_DATA_DIR is set on the child process only.
      - Dialogs are closed through their own close. The one posted close is the outside close
        that ends the run, which is the thing being tested.

.EXAMPLE
    pwsh scripts/smoke-release.ps1 -Package dist/RORORO-Store-x64-1.44.0.0.msix -Version 1.44.0.0
#>
[CmdletBinding()]
param(
    [string]$Package,
    [string]$Version,
    # The tag whose commit the binary should be stamped with. Default: v<Version>.
    [string]$Tag,
    # Fail, instead of noting, when the commit stamped into the binary is not the tag's commit.
    # Off until the playbook builds after the release commit (1.44 was built before it).
    [switch]$RequireTagCommit,
    [string]$OutDir,
    [switch]$KeepWork,
    [switch]$SelfTest
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$script:ExpectedIdentity = '626LabsLLC.RoRoRoBlox'
$script:ExpectedLanguages = @('en-us', 'pt-br', 'fr', 'de', 'ru', 'pl', 'es', 'tr', 'id')
$script:ProcessName = 'ROROROblox.App'
$script:StartTimeoutSeconds = 15      # measured: 2.8 s and 2.4 s
$script:ExitTimeoutSeconds = 10       # measured: 0.5 s, twice
# Routes that need a lived-in profile. On an empty one, Export raises a "Nothing to export"
# message instead of its window. Item 4 of the run list moves this into the route file.
$script:EmptyProfileSkips = @('23')

#region Pure parts (covered by -SelfTest)

function Test-VersionShape { param([string]$Value) return $Value -match '^\d+\.\d+\.\d+\.0$' }

function ConvertTo-ThreePart { param([string]$Version) return (($Version -split '\.')[0..2] -join '.') }

function Read-ManifestFacts {
    param([string]$Xml)
    [xml]$m = $Xml
    $id = $m.Package.Identity
    $caps = @()
    if ($m.Package.PSObject.Properties.Name -contains 'Capabilities' -and $m.Package.Capabilities) {
        $caps = @($m.Package.Capabilities.ChildNodes | Where-Object { $_.NodeType -eq 'Element' } | ForEach-Object { [string]$_.Name })
    }
    $langs = @($m.Package.Resources.Resource | ForEach-Object { ([string]$_.Language).ToLowerInvariant() })
    return [pscustomobject]@{
        Name         = [string]$id.Name
        Version      = [string]$id.Version
        Architecture = [string]$id.ProcessorArchitecture
        Capabilities = $caps
        Languages    = $langs
    }
}

function Get-ManifestProblems {
    param($Facts, [string]$Version)
    $problems = New-Object System.Collections.Generic.List[string]
    if ($Facts.Name -ne $script:ExpectedIdentity) { $problems.Add("identity is '$($Facts.Name)', expected '$script:ExpectedIdentity'") }
    if ($Facts.Version -ne $Version) { $problems.Add("version is '$($Facts.Version)', expected '$Version'") }
    $caps = @($Facts.Capabilities)
    if (-not ($caps.Count -eq 1 -and $caps[0] -eq 'runFullTrust')) { $problems.Add("capabilities are '$($caps -join ', ')', expected runFullTrust alone") }
    $missing = @($script:ExpectedLanguages | Where-Object { @($Facts.Languages) -notcontains $_ })
    $extra = @(@($Facts.Languages) | Where-Object { $script:ExpectedLanguages -notcontains $_ })
    if ($missing.Count -gt 0) { $problems.Add("languages missing: $($missing -join ', ')") }
    if ($extra.Count -gt 0) { $problems.Add("languages not expected: $($extra -join ', ')") }
    return $problems.ToArray()
}

function ConvertFrom-LogLine {
    # "2026-12-11 09:45:21.924 -06:00 [INF] v1.44.0 ROROROblox.App.App ROROROblox starting (...)"
    # A line that does not match is a continuation (an exception's stack) and returns $null.
    param([string]$Line)
    if ($Line -match '^\d{4}-\d\d-\d\d \d\d:\d\d:\d\d\.\d{3} [+-]\d\d:\d\d \[([A-Z]{3})\] v(\S+) (\S+) (.*)$') {
        return [pscustomobject]@{ Level = $Matches[1]; Version = $Matches[2]; Category = $Matches[3]; Message = $Matches[4] }
    }
    return $null
}

function Get-LogFindings {
    # Errors and criticals always count. A warning counts unless an allow-list pattern matches it.
    # A file whose lines parse as nothing is itself a finding: the format moved and the scan is blind.
    param([string[]]$Lines, [string[]]$AllowPatterns)
    $findings = New-Object System.Collections.Generic.List[string]
    $parsed = 0
    $Lines = @(@($Lines) | Where-Object { $_ })
    foreach ($line in $Lines) {
        $e = ConvertFrom-LogLine $line
        if ($null -eq $e) { continue }
        $parsed++
        if ($e.Level -in @('ERR', 'FTL')) { $findings.Add("[$($e.Level)] $($e.Category) $($e.Message)"); continue }
        if ($e.Level -eq 'WRN') {
            $allowed = $false
            foreach ($p in @($AllowPatterns)) { if ($e.Message -match $p) { $allowed = $true; break } }
            if (-not $allowed) { $findings.Add("[WRN] $($e.Category) $($e.Message)") }
        }
    }
    if ($Lines.Count -gt 0 -and $parsed -eq 0) { $findings.Add('no line of the log matched the expected format; the scan read nothing') }
    return $findings.ToArray()
}

function Get-LogMessages {
    param([string[]]$Lines)
    return @(@($Lines) | Where-Object { $_ } | ForEach-Object { ConvertFrom-LogLine $_ } | Where-Object { $null -ne $_ })
}

function Compare-Rows {
    # Rows are objects; KeyProps identify a row, ValueProps are compared. Returns difference lines.
    param($Before, $After, [string[]]$KeyProps, [string[]]$ValueProps)
    $keyOf = { param($r) ($KeyProps | ForEach-Object { [string]$r.$_ }) -join '|' }
    $b = @{}; foreach ($r in @($Before)) { $b[(& $keyOf $r)] = $r }
    $a = @{}; foreach ($r in @($After)) { $a[(& $keyOf $r)] = $r }
    $diffs = New-Object System.Collections.Generic.List[string]
    foreach ($k in $a.Keys) {
        if (-not $b.ContainsKey($k)) { $diffs.Add("added: $k"); continue }
        foreach ($v in $ValueProps) {
            if ([string]$a[$k].$v -ne [string]$b[$k].$v) { $diffs.Add("changed: $k ($v)"); break }
        }
    }
    foreach ($k in $b.Keys) { if (-not $a.ContainsKey($k)) { $diffs.Add("removed: $k") } }
    return @($diffs | Sort-Object)
}

function Get-RobloxClientVerdict {
    # Before and After are lists of {Id, HasWindow}. A RoRoRo start is allowed, by design, to end a
    # windowless client when no game is open (the seamless takeover). Anything else that ended is
    # the run's fault and fails it.
    param($Before, $After)
    $afterIds = @(@($After) | ForEach-Object { $_.Id })
    $ended = @(@($Before) | Where-Object { $afterIds -notcontains $_.Id })
    $gameWasOpen = @(@($Before) | Where-Object { $_.HasWindow }).Count -gt 0
    $failures = New-Object System.Collections.Generic.List[string]
    $notes = New-Object System.Collections.Generic.List[string]
    foreach ($c in $ended) {
        if ($c.HasWindow) { $failures.Add("a windowed Roblox client (pid $($c.Id)) ended during the run") }
        elseif ($gameWasOpen) { $failures.Add("a windowless Roblox client (pid $($c.Id)) ended while a game window was open") }
        else { $notes.Add("a lone windowless Roblox client (pid $($c.Id)) was ended by the start: the app's designed takeover") }
    }
    return [pscustomobject]@{ Failures = $failures.ToArray(); Notes = $notes.ToArray() }
}

function Get-StampedCommit {
    # "1.44.0.0+5a07e6b61d0f85f24a01af51153c8c8734b434c8" -> the hash; no '+' -> ''.
    param([string]$ProductVersion)
    if ($ProductVersion -match '\+([0-9a-f]{7,40})') { return $Matches[1] }
    return ''
}

function Test-CommitMatches {
    param([string]$Stamped, [string]$TagCommit)
    if (-not $Stamped -or -not $TagCommit) { return $false }
    $n = [Math]::Min($Stamped.Length, $TagCommit.Length)
    return $Stamped.Substring(0, $n) -eq $TagCommit.Substring(0, $n)
}

function Get-Verdict {
    # Checks are {Name, Status, Detail}; Status is pass, fail, note or not-run.
    param($Checks)
    if (@(@($Checks) | Where-Object { $_.Status -eq 'fail' }).Count -gt 0) { return 'fail' }
    if (@(@($Checks) | Where-Object { $_.Status -eq 'pass' }).Count -eq 0) { return 'fail' }   # a run that proved nothing is not a pass
    return 'pass'
}

#endregion

#region SelfTest

function Invoke-SelfTest {
    $failures = New-Object System.Collections.Generic.List[string]
    function Assert-That { param([bool]$Condition, [string]$Message) if (-not $Condition) { $failures.Add($Message) } }

    Assert-That (Test-VersionShape '2.5.0.0') 'a four-part version ending in 0 is accepted'
    Assert-That (-not (Test-VersionShape '2.5.0')) 'a three-part version is refused'
    Assert-That ((ConvertTo-ThreePart '2.5.0.0') -eq '2.5.0') 'four parts become three'

    $good = @'
<Package xmlns="http://schemas.microsoft.com/appx/manifest/foundation/windows10" xmlns:rescap="urn:x">
  <Identity Name="626LabsLLC.RoRoRoBlox" Publisher="CN=X" Version="2.5.0.0" ProcessorArchitecture="x64" />
  <Resources><Resource Language="en-us" /><Resource Language="pt-BR" /><Resource Language="fr" /><Resource Language="de" /><Resource Language="ru" /><Resource Language="pl" /><Resource Language="es" /><Resource Language="tr" /><Resource Language="id" /></Resources>
  <Capabilities><!-- a comment is not a capability --><rescap:Capability Name="runFullTrust" /></Capabilities>
</Package>
'@
    $facts = Read-ManifestFacts -Xml $good
    Assert-That ($facts.Name -eq '626LabsLLC.RoRoRoBlox' -and $facts.Version -eq '2.5.0.0' -and $facts.Architecture -eq 'x64') 'identity, version and architecture are read'
    Assert-That ((@($facts.Capabilities) -join ',') -eq 'runFullTrust') "a comment among the capabilities is not counted (got '$(@($facts.Capabilities) -join ',')')"
    Assert-That (@(Get-ManifestProblems -Facts $facts -Version '2.5.0.0').Count -eq 0) 'a matching manifest has no problems'
    Assert-That (@(Get-ManifestProblems -Facts $facts -Version '2.6.0.0').Count -eq 1) 'another version is one problem'

    $extraCap = $good -replace '<rescap:Capability Name="runFullTrust" />', '<rescap:Capability Name="runFullTrust" /><Capability Name="internetClient" />'
    Assert-That (@(Get-ManifestProblems -Facts (Read-ManifestFacts -Xml $extraCap) -Version '2.5.0.0').Count -eq 1) 'a second capability is a problem'
    $noTurkish = $good -replace '<Resource Language="tr" />', ''
    $p = @(Get-ManifestProblems -Facts (Read-ManifestFacts -Xml $noTurkish) -Version '2.5.0.0')
    Assert-That ($p.Count -eq 1 -and $p[0] -match 'missing: tr') 'a missing language is named'
    $otherName = $good -replace '626LabsLLC.RoRoRoBlox', 'Example.Other'
    Assert-That (@(Get-ManifestProblems -Facts (Read-ManifestFacts -Xml $otherName) -Version '2.5.0.0').Count -eq 1) 'another identity is a problem'

    $inf = '2026-01-02 03:04:05.678 -06:00 [INF] v2.5.0 Example.App Example starting (v2.5.0, OS X)'
    $wrnOk = '2026-01-02 03:04:05.700 -06:00 [WRN] v2.5.0 Example.App RORORO_DATA_DIR is in use: this run keeps its data in a folder'
    $wrnNew = '2026-01-02 03:04:06.000 -06:00 [WRN] v2.5.0 Example.Other Something nobody has seen before'
    $err = '2026-01-02 03:04:07.000 -06:00 [ERR] v2.5.0 Example.App Unhandled WPF dispatcher exception.'
    $ftl = '2026-01-02 03:04:08.000 -06:00 [FTL] v2.5.0 Example.App Unhandled AppDomain exception (terminating=True).'
    $stack = '   at Example.Thing.Method() in file.cs:line 12'
    $e = ConvertFrom-LogLine $inf
    Assert-That ($e.Level -eq 'INF' -and $e.Version -eq '2.5.0' -and $e.Category -eq 'Example.App' -and $e.Message -like 'Example starting*') 'a log line is split into its parts'
    Assert-That ($null -eq (ConvertFrom-LogLine $stack)) 'a stack line is a continuation, not an entry'
    $allow = @('^RORORO_DATA_DIR is in use: ')
    Assert-That (@(Get-LogFindings -Lines @($inf, $wrnOk) -AllowPatterns $allow).Count -eq 0) 'an allowed warning is not a finding'
    Assert-That (@(Get-LogFindings -Lines @($inf, $wrnOk, $wrnNew) -AllowPatterns $allow).Count -eq 1) 'an unlisted warning is a finding'
    Assert-That (@(Get-LogFindings -Lines @($inf, $err, $stack) -AllowPatterns $allow).Count -eq 1) 'an error is a finding, and its stack is not a second one'
    Assert-That (@(Get-LogFindings -Lines @($ftl) -AllowPatterns $allow).Count -eq 1) 'a critical is a finding'
    Assert-That (@(Get-LogFindings -Lines @($wrnOk) -AllowPatterns @()).Count -eq 1) 'with an empty allow-list every warning is a finding'
    Assert-That (@(Get-LogFindings -Lines @('garbage', 'more garbage') -AllowPatterns $allow).Count -eq 1) 'a log that parses as nothing is a finding, not a clean scan'
    Assert-That (@(Get-LogFindings -Lines @() -AllowPatterns $allow).Count -eq 0) 'no lines, no findings (the caller checks that a log exists)'

    $before = @([pscustomobject]@{ Path = 'a'; Length = 1; Ticks = 10 }, [pscustomobject]@{ Path = 'b'; Length = 2; Ticks = 20 })
    $same = @([pscustomobject]@{ Path = 'b'; Length = 2; Ticks = 20 }, [pscustomobject]@{ Path = 'a'; Length = 1; Ticks = 10 })
    Assert-That (@(Compare-Rows $before $same @('Path') @('Length', 'Ticks')).Count -eq 0) 'the same rows in another order are no difference'
    $touched = @([pscustomobject]@{ Path = 'a'; Length = 1; Ticks = 11 }, [pscustomobject]@{ Path = 'b'; Length = 2; Ticks = 20 })
    Assert-That (@(Compare-Rows $before $touched @('Path') @('Length', 'Ticks')).Count -eq 1) 'a changed write time is a difference'
    $added = $before + @([pscustomobject]@{ Path = 'c'; Length = 3; Ticks = 30 })
    Assert-That (@(Compare-Rows $before $added @('Path') @('Length', 'Ticks'))[0] -eq 'added: c') 'an added file is named'
    Assert-That (@(Compare-Rows $added $before @('Path') @('Length', 'Ticks'))[0] -eq 'removed: c') 'a removed file is named'
    Assert-That (@(Compare-Rows @() @() @('Path') @('Length')).Count -eq 0) 'two empty sets are no difference'

    $tray = [pscustomobject]@{ Id = 10; HasWindow = $false }
    $game = [pscustomobject]@{ Id = 20; HasWindow = $true }
    $v = Get-RobloxClientVerdict -Before @($tray) -After @()
    Assert-That ($v.Failures.Count -eq 0 -and $v.Notes.Count -eq 1) 'a lone tray client ended by the start is a note'
    $v = Get-RobloxClientVerdict -Before @($tray, $game) -After @($game)
    Assert-That ($v.Failures.Count -eq 1 -and $v.Failures[0] -like 'a windowless Roblox client (pid 10)*') 'a tray client ended while a game was open fails the run'
    $v = Get-RobloxClientVerdict -Before @($game) -After @()
    Assert-That ($v.Failures.Count -eq 1 -and $v.Failures[0] -like 'a windowed Roblox client (pid 20)*') 'a windowed client that ended fails the run, and is named as windowed'
    $v = Get-RobloxClientVerdict -Before @($tray, $game) -After @($tray, $game)
    Assert-That ($v.Failures.Count -eq 0 -and $v.Notes.Count -eq 0) 'clients that survived are neither'
    $v = Get-RobloxClientVerdict -Before @() -After @([pscustomobject]@{ Id = 30; HasWindow = $false })
    Assert-That ($v.Failures.Count -eq 0 -and $v.Notes.Count -eq 0) 'a client that appeared during the run is not the run''s doing'

    Assert-That ((Get-StampedCommit '2.5.0.0+abcdef1234567890abcdef1234567890abcdef12') -eq 'abcdef1234567890abcdef1234567890abcdef12') 'the stamped commit is read'
    Assert-That ((Get-StampedCommit '2.5.0.0') -eq '') 'no stamp reads as empty'
    Assert-That (Test-CommitMatches 'abcdef12' 'abcdef1234567890') 'a short hash matches the long one it starts'
    Assert-That (-not (Test-CommitMatches 'abcdef12' '1234567890abcdef')) 'another commit does not match'
    Assert-That (-not (Test-CommitMatches '' 'abcdef12')) 'an empty stamp matches nothing'

    $pass = [pscustomobject]@{ Name = 'a'; Status = 'pass'; Detail = '' }
    $fail = [pscustomobject]@{ Name = 'b'; Status = 'fail'; Detail = '' }
    $note = [pscustomobject]@{ Name = 'c'; Status = 'note'; Detail = '' }
    $skip = [pscustomobject]@{ Name = 'd'; Status = 'not-run'; Detail = '' }
    Assert-That ((Get-Verdict @($pass, $note, $skip)) -eq 'pass') 'passes with notes and not-run rows are a pass'
    Assert-That ((Get-Verdict @($pass, $fail)) -eq 'fail') 'one failure fails the run'
    Assert-That ((Get-Verdict @($note, $skip)) -eq 'fail') 'a run with no passing check is not a pass'
    Assert-That ((Get-Verdict @()) -eq 'fail') 'a run with no checks is not a pass'

    if ($failures.Count -gt 0) {
        $failures | ForEach-Object { Write-Host "  FAIL $_" -ForegroundColor Red }
        Write-Host "$($failures.Count) self-test assertion(s) failed." -ForegroundColor Red
        exit 1
    }
    Write-Host 'Self-test passed.' -ForegroundColor Green
    exit 0
}

if ($SelfTest) { Invoke-SelfTest }

#endregion

#region Machine reads

function Get-FolderRows {
    param([string]$Path)
    if (-not (Test-Path -LiteralPath $Path)) { return @() }
    return @(Get-ChildItem -LiteralPath $Path -Recurse -File -Force -ErrorAction SilentlyContinue | ForEach-Object {
            [pscustomobject]@{ Path = $_.FullName; Length = $_.Length; Ticks = $_.LastWriteTimeUtc.Ticks } })
}

function Get-RegistryRows {
    # The two things a real RoRoRo writes machine-wide for the user: its link schemes under
    # Software\Classes, and its run-on-login value. Read whole, so a new value shows as added.
    $rows = New-Object System.Collections.Generic.List[object]
    Get-ChildItem 'HKCU:\Software\Classes' -ErrorAction SilentlyContinue | Where-Object { $_.PSChildName -match 'rororo' } | ForEach-Object {
        $paths = @($_.PSPath) + @(Get-ChildItem $_.PSPath -Recurse -ErrorAction SilentlyContinue | ForEach-Object { $_.PSPath })
        foreach ($path in $paths) {
            $k = Get-Item -LiteralPath $path
            foreach ($name in $k.GetValueNames()) { $rows.Add([pscustomobject]@{ Key = $k.Name; Name = $name; Value = [string]$k.GetValue($name) }) }
        }
    }
    $run = Get-Item 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -ErrorAction SilentlyContinue
    if ($run) { foreach ($name in $run.GetValueNames()) { $rows.Add([pscustomobject]@{ Key = $run.Name; Name = $name; Value = [string]$run.GetValue($name) }) } }
    return $rows.ToArray()
}

function Get-RobloxClients {
    return @(Get-Process -Name 'RobloxPlayerBeta' -ErrorAction SilentlyContinue | ForEach-Object {
            [pscustomobject]@{ Id = $_.Id; HasWindow = ($_.MainWindowHandle -ne 0) } })
}

function Read-SharedText {
    # The app holds its log open. A plain read can fail and a directory listing reads it as 0 bytes
    # (measured); a shared handle reads what is there.
    param([string]$Path)
    $fs = [IO.File]::Open($Path, [IO.FileMode]::Open, [IO.FileAccess]::Read, [IO.FileShare]::ReadWrite -bor [IO.FileShare]::Delete)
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

#endregion

#region Windows (UI Automation; no keyboard, no mouse)

function Initialize-Uia {
    Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
    Add-Type -Namespace RoRoRoSmoke -Name Win -MemberDefinition '[DllImport("user32.dll")] public static extern bool IsWindowEnabled(IntPtr h);'
}

function Get-AppWindowCensus {
    # Every Window element of the process at ANY depth. An owned WPF dialog sits under its owner
    # in the UIA tree, not at the root: a root-only listing missed the first-run Welcome (measured).
    # A WPF Popup (class 'Popup') also reads as a Window: the first-run language notice is one, up
    # for 10 to 20 s (measured). It is a toast, not a dialog; -IncludePopups lists it, the default
    # leaves it out so "the main window stands alone" means no dialog is open.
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
    # Returns the app to its main window. A modal disables every other window on the thread and a
    # close sent to a disabled window is ignored (measured), so each round closes the one window
    # Windows reports as enabled, through its own close. Returns what it closed.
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

#endregion

#region The run

$script:Checks = New-Object System.Collections.Generic.List[object]
function Add-Check {
    param([string]$Name, [ValidateSet('pass', 'fail', 'note', 'not-run')][string]$Status, [string]$Detail)
    $script:Checks.Add([pscustomobject]@{ Name = $Name; Status = $Status; Detail = $Detail })
    $colour = switch ($Status) { 'pass' { 'Green' } 'fail' { 'Red' } 'note' { 'Yellow' } default { 'DarkGray' } }
    Write-Host ("  {0,-7} {1}: {2}" -f $Status.ToUpperInvariant(), $Name, $Detail) -ForegroundColor $colour
}

function Write-Report {
    param([string]$Verdict, [string]$Reason, $Facts)
    New-Item -ItemType Directory -Path $OutDir -Force | Out-Null
    $stem = if ($Facts.Contains('packageFile')) { [IO.Path]::GetFileNameWithoutExtension($Facts.packageFile) } else { 'report' }
    $report = [ordered]@{
        verdict = $Verdict; reason = $Reason; at = (Get-Date).ToString('o'); lane = 'local, unpacked package'
        version = $Version
    }
    foreach ($k in $Facts.Keys) { $report[$k] = $Facts[$k] }
    $report.checks = @($script:Checks | ForEach-Object { [ordered]@{ name = $_.Name; status = $_.Status; detail = $_.Detail } })
    $jsonPath = Join-Path $OutDir "$stem.json"
    $report | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $jsonPath -Encoding utf8

    $md = New-Object System.Collections.Generic.List[string]
    $md.Add("# Smoke report: $stem"); $md.Add('')
    $md.Add("**Verdict: $Verdict.** $Reason"); $md.Add('')
    foreach ($k in $Facts.Keys) { $md.Add("- ${k}: $($Facts[$k])") }
    $md.Add(''); $md.Add('| Status | Check | Evidence |'); $md.Add('|---|---|---|')
    foreach ($c in $script:Checks) { $md.Add("| $($c.Status) | $($c.Name) | $($c.Detail -replace '\|', '/') |") }
    Set-Content -LiteralPath (Join-Path $OutDir "$stem.md") -Value $md -Encoding utf8
    Write-Host "report: $jsonPath"
}

function Start-TestInstance {
    param([string]$Exe, [string]$DataDir)
    $psi = New-Object System.Diagnostics.ProcessStartInfo
    $psi.FileName = $Exe
    $psi.WorkingDirectory = Split-Path $Exe -Parent
    $psi.UseShellExecute = $false
    $psi.RedirectStandardOutput = $true      # the app writes host start-up lines to stdout (measured)
    $psi.RedirectStandardError = $true
    $psi.EnvironmentVariables['RORORO_DATA_DIR'] = $DataDir     # on the child only
    $p = [System.Diagnostics.Process]::Start($psi)
    $p.BeginOutputReadLine(); $p.BeginErrorReadLine()
    return $p
}

function Wait-ForMainWindow {
    param($Process, [int]$TimeoutSeconds)
    $sw = [Diagnostics.Stopwatch]::StartNew()
    while ($sw.Elapsed.TotalSeconds -lt $TimeoutSeconds) {
        if ($Process.HasExited) { return -1 }
        if (@(@(Get-AppWindowCensus -ProcessId $Process.Id) | Where-Object { $_.Aid -eq 'MainWindow' }).Count -gt 0) { return $sw.Elapsed.TotalSeconds }
        Start-Sleep -Milliseconds 250
    }
    return -1
}

function Wait-ForLogMessage {
    param([string]$DataDir, [string]$Pattern, [int]$TimeoutSeconds, [int]$SkipEntries = 0)
    $sw = [Diagnostics.Stopwatch]::StartNew()
    while ($sw.Elapsed.TotalSeconds -lt $TimeoutSeconds) {
        $hit = @(Get-LogMessages -Lines @(Get-LogLines -DataDir $DataDir)) | Select-Object -Skip $SkipEntries | Where-Object { $_.Message -match $Pattern } | Select-Object -First 1
        if ($hit) { return $hit }
        Start-Sleep -Milliseconds 400
    }
    return $null
}

function Stop-TestInstance {
    # The outside close: taskkill without /F posts WM_CLOSE, which RoRoRo answers by quitting.
    # Returns seconds to exit, or -1. Only ever called with a process this script started.
    param($Process)
    if ($Process.HasExited) { return 0 }
    $sw = [Diagnostics.Stopwatch]::StartNew()
    & taskkill /PID $Process.Id 2>&1 | Out-Null
    if ($Process.WaitForExit($script:ExitTimeoutSeconds * 1000)) { $Process.WaitForExit(); return $sw.Elapsed.TotalSeconds }
    return -1
}

if (-not $Package -or -not $Version) { throw 'give -Package and -Version (or -SelfTest).' }
if (-not (Test-VersionShape $Version)) { throw "'$Version' is not a four-part version ending in .0" }
$repoRoot = Split-Path $PSScriptRoot -Parent
if (-not $OutDir) { $OutDir = Join-Path $repoRoot "dist\smoke\$Version" }
if (-not $Tag) { $Tag = "v$Version" }
$three = ConvertTo-ThreePart $Version
$facts = [ordered]@{}

Write-Host "Smoke: $Package"

# ---- Preflight. Read-only. Any miss is exit 2: could not run.
$cannot = $null
if (-not (Test-Path -LiteralPath $Package)) { $cannot = "package not found: $Package" }
$makeappx = $null
if (-not $cannot) {
    $kits = Join-Path ${env:ProgramFiles(x86)} 'Windows Kits\10\bin'
    if (Test-Path $kits) {
        $makeappx = Get-ChildItem $kits -Directory | Where-Object { $_.Name -match '^10\.' } | Sort-Object Name -Descending |
            ForEach-Object { Join-Path $_.FullName 'x64\makeappx.exe' } | Where-Object { Test-Path $_ } | Select-Object -First 1
    }
    if (-not $makeappx) { $cannot = 'makeappx.exe not found (Windows SDK)' }
}
$harness = Join-Path $PSScriptRoot 'capture-ui.ps1'
$routesPath = Join-Path $repoRoot 'docs\ui-routes.json'
$allowPath = Join-Path $PSScriptRoot 'smoke\log-allowlist.json'
foreach ($needed in @($harness, $routesPath, $allowPath)) { if (-not $cannot -and -not (Test-Path -LiteralPath $needed)) { $cannot = "missing: $needed" } }
if (-not $cannot) {
    $running = @(Get-Process -Name $script:ProcessName -ErrorAction SilentlyContinue)
    if ($running.Count -gt 0) { $cannot = "RoRoRo is open (pid $(@($running | ForEach-Object { $_.Id }) -join ', ')). Close it and the smoke runs. Nothing was started and nothing was closed." }
}
if ($cannot) {
    Write-Host "COULD NOT RUN: $cannot" -ForegroundColor Yellow
    if (Test-Path -LiteralPath $Package) { $facts.packageFile = Split-Path $Package -Leaf }
    Write-Report -Verdict 'could-not-run' -Reason $cannot -Facts $facts
    exit 2
}

Initialize-Uia
$allowPatterns = @((Get-Content -LiteralPath $allowPath -Raw | ConvertFrom-Json).warnings | ForEach-Object { [string]$_.pattern })
$packageItem = Get-Item -LiteralPath $Package
$facts.packageFile = $packageItem.Name
$facts.packageSha256 = (Get-FileHash -LiteralPath $packageItem.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
$facts.packageBytes = $packageItem.Length

$work = Join-Path ([IO.Path]::GetTempPath()) ("rororo-smoke-" + [Guid]::NewGuid().ToString('N').Substring(0, 12))
$payload = Join-Path $work 'payload'
$dataDir = Join-Path $work 'data-first-run'
New-Item -ItemType Directory -Path $dataDir -Force | Out-Null
$started = New-Object System.Collections.Generic.List[object]

try {
    # ---- The bytes.
    & $makeappx unpack /p $packageItem.FullName /d $payload /o | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "makeappx unpack failed ($LASTEXITCODE)" }
    $exe = Join-Path $payload 'ROROROblox.App.exe'

    # 1. The manifest is the stamp.
    $manifest = Read-ManifestFacts -Xml (Get-Content -LiteralPath (Join-Path $payload 'AppxManifest.xml') -Raw)
    $facts.architecture = $manifest.Architecture
    $problems = @(Get-ManifestProblems -Facts $manifest -Version $Version)
    if ($problems.Count -eq 0) { Add-Check 'Manifest' 'pass' "$($manifest.Name) $($manifest.Version) $($manifest.Architecture), runFullTrust alone, $(@($manifest.Languages).Count) languages" }
    else { Add-Check 'Manifest' 'fail' ($problems -join '; ') }

    if (-not (Test-Path -LiteralPath $exe)) { Add-Check 'Executable' 'fail' 'ROROROblox.App.exe is not in the package'; throw 'stop' }
    $vi = (Get-Item -LiteralPath $exe).VersionInfo
    if ($vi.FileVersion -eq $Version) { Add-Check 'File version' 'pass' $vi.FileVersion } else { Add-Check 'File version' 'fail' "exe says '$($vi.FileVersion)', expected '$Version'" }

    # The commit stamped into the binary against the tag's commit.
    $stamped = Get-StampedCommit ([string]$vi.ProductVersion)
    $tagCommit = ''
    try { $tagCommit = [string](& git -C $repoRoot rev-parse --verify --quiet "$Tag^{commit}" 2>$null) } catch { }
    if (-not $stamped) { Add-Check 'Stamped commit' 'note' "the product version '$($vi.ProductVersion)' carries no commit" }
    elseif (-not $tagCommit) { Add-Check 'Stamped commit' 'note' "binary is stamped $($stamped.Substring(0, 8)); tag $Tag is not in this clone, so it was not compared" }
    elseif (Test-CommitMatches $stamped $tagCommit) { Add-Check 'Stamped commit' 'pass' "$($stamped.Substring(0, 8)) is $Tag" }
    else {
        $status = if ($RequireTagCommit) { 'fail' } else { 'note' }
        Add-Check 'Stamped commit' $status "binary is stamped $($stamped.Substring(0, 8)) but $Tag is $($tagCommit.Substring(0, 8)): the package was built from another commit, or from a tree committed afterwards"
    }

    # ---- The real state, before.
    $realData = Join-Path $env:LOCALAPPDATA 'ROROROblox'
    $robloxLocal = Join-Path $env:LOCALAPPDATA 'Roblox\LocalStorage'
    $beforeData = @(Get-FolderRows $realData)
    $beforeReg = @(Get-RegistryRows)
    $beforeLocal = @(Get-FolderRows $robloxLocal)
    $beforeClients = @(Get-RobloxClients)
    $facts.robloxClientsBefore = "$(@($beforeClients).Count) ($(@(@($beforeClients) | Where-Object { $_.HasWindow }).Count) with a window)"

    # ---- First start: an empty profile, the network on.
    $p1 = Start-TestInstance -Exe $exe -DataDir $dataDir
    $started.Add($p1)
    $secs = Wait-ForMainWindow -Process $p1 -TimeoutSeconds $script:StartTimeoutSeconds
    if ($secs -lt 0) {
        $why = if ($p1.HasExited) { "the process exited with code $($p1.ExitCode)" } else { "no main window in $script:StartTimeoutSeconds s" }
        Add-Check 'It started' 'fail' $why
        throw 'stop'
    }
    Add-Check 'It started' 'pass' ("main window in {0:n1} s" -f $secs)

    # 3. Test-data mode, proved before anything else is touched.
    $p1.Refresh()
    $main = @(@(Get-AppWindowCensus -ProcessId $p1.Id) | Where-Object { $_.Aid -eq 'MainWindow' })[0]
    $dataWarning = Wait-ForLogMessage -DataDir $dataDir -Pattern '^RORORO_DATA_DIR is in use: ' -TimeoutSeconds 10
    if ($main.Name -like '*`[test data`]*' -and $dataWarning -and $dataWarning.Message.Contains($dataDir)) {
        Add-Check 'Test-data mode' 'pass' "title '$($main.Name)'; the log names the test folder"
    }
    else {
        Add-Check 'Test-data mode' 'fail' "title '$($main.Name)'; warning naming the test folder: $([bool]$dataWarning). Stopping before any walk: this run may be on real data."
        throw 'stop'
    }

    # 4. The version the binary believes. The log carries three parts (measured).
    $starting = Wait-ForLogMessage -DataDir $dataDir -Pattern '^ROROROblox starting \(v' -TimeoutSeconds 10
    if ($starting -and $starting.Message -match '^ROROROblox starting \(v([0-9.]+),') {
        if ($Matches[1] -eq $three) { Add-Check 'Logged version' 'pass' "v$($Matches[1])" } else { Add-Check 'Logged version' 'fail' "the log says v$($Matches[1]), expected v$three" }
    }
    else { Add-Check 'Logged version' 'fail' 'no "ROROROblox starting (v…" line in the log' }

    # The signed compat feed, read with the key this binary shipped with.
    $mutex = Wait-ForLogMessage -DataDir $dataDir -Pattern '^Startup mutex: ' -TimeoutSeconds 25
    if (-not $mutex) { Add-Check 'Signed compat feed' 'fail' 'no "Startup mutex:" line within 25 s: startup did not finish' }
    elseif ($mutex.Message -match 'source="RemoteConfig"') { Add-Check 'Signed compat feed' 'pass' $mutex.Message }
    else { Add-Check 'Signed compat feed' 'fail' "$($mutex.Message) (expected source RemoteConfig; if the network was down, run again)" }

    # First run shows the Welcome, as a modal under the main window. Give it a moment to appear.
    $sawWelcome = $false
    for ($i = 0; $i -lt 20 -and -not $sawWelcome; $i++) {
        $sawWelcome = @(@(Get-AppWindowCensus -ProcessId $p1.Id) | Where-Object { $_.Aid -eq 'WelcomeWindow' }).Count -gt 0
        if (-not $sawWelcome) { Start-Sleep -Milliseconds 500 }
    }
    $censusText = Format-Census @(Get-AppWindowCensus -ProcessId $p1.Id)
    $closedFirst = @(Close-ExtraWindows -ProcessId $p1.Id)
    if ($sawWelcome -and (Test-MainWindowAlone -ProcessId $p1.Id) -and ($closedFirst -join ',') -eq 'WelcomeWindow') {
        Add-Check 'First-run Welcome' 'pass' "up on a clean profile ($censusText) and closed by its own close"
    }
    else { Add-Check 'First-run Welcome' 'fail' "saw Welcome: $sawWelcome; windows: $censusText; closed: $($closedFirst -join ', ')" }

    # 6. The walk. UI Automation drives straight through a modal (measured), so a surface only
    # counts when the main window stood alone before the walk and stands alone after it.
    if (Test-MainWindowAlone -ProcessId $p1.Id) {
        $routes = Get-Content -LiteralPath $routesPath -Raw | ConvertFrom-Json
        $routes.surfaces = @($routes.surfaces | Where-Object { $script:EmptyProfileSkips -notcontains [string]$_.id })
        $routable = @($routes.surfaces | Where-Object { $_.PSObject.Properties.Name -notcontains 'skip' }).Count
        $tmpRoutes = Join-Path $work 'routes-empty-profile.json'
        $routes | ConvertTo-Json -Depth 12 | Set-Content -LiteralPath $tmpRoutes -Encoding utf8
        $walk = @(& pwsh -NoProfile -File $harness -Verify -RoutesPath $tmpRoutes 2>&1 | ForEach-Object { "$_" })
        $walkExit = $LASTEXITCODE
        $ok = @($walk | Where-Object { $_ -match '^\s*OK\s' }).Count
        $bad = @($walk | Where-Object { $_ -match '^\s*FAIL\s' })
        $leftover = @(Close-ExtraWindows -ProcessId $p1.Id)
        if ($walkExit -eq 0 -and $ok -eq $routable -and $leftover.Count -eq 0) {
            Add-Check 'Walk' 'pass' "$ok of $routable routed surfaces opened and closed with nothing else open; not walked on an empty profile: route $($script:EmptyProfileSkips -join ', ')"
        }
        else {
            Add-Check 'Walk' 'fail' "harness exit $walkExit; $ok of $routable OK; left open afterwards: $(if ($leftover.Count) { $leftover -join ', ' } else { 'nothing' }); $($bad -join ' / ')"
        }
    }
    else { Add-Check 'Walk' 'fail' "not walked: other windows were still open ($(Format-Census @(Get-AppWindowCensus -ProcessId $p1.Id)))" }

    # 8. The outside close.
    $entriesBeforeSecond = @(Get-LogMessages -Lines @(Get-LogLines -DataDir $dataDir)).Count
    $exitSecs = Stop-TestInstance -Process $p1
    if ($exitSecs -lt 0) { Add-Check 'Clean exit' 'fail' "still running $script:ExitTimeoutSeconds s after the outside close" }
    else {
        $lastExit = ''
        try { $lastExit = [string]((Get-Content -LiteralPath (Join-Path $dataDir 'last-exit.json') -Raw | ConvertFrom-Json).state) } catch { }
        $exitLine = @(Get-LogMessages -Lines @(Get-LogLines -DataDir $dataDir)) | Where-Object { $_.Message -match '^ROROROblox exiting \(code 0\)\.' } | Select-Object -Last 1
        if ($p1.ExitCode -eq 0 -and $exitLine -and $lastExit -eq 'clean') { Add-Check 'Clean exit' 'pass' ("exit code 0 in {0:n1} s; the log says exiting (code 0); last-exit.json says clean" -f $exitSecs) }
        else { Add-Check 'Clean exit' 'fail' "exit code $($p1.ExitCode); exit line in log: $([bool]$exitLine); last-exit.json: '$lastExit'" }
    }

    # A second start reads how the first one ended, and raises no Welcome this time.
    if ($exitSecs -ge 0) {
        $entriesBeforeSecond = @(Get-LogMessages -Lines @(Get-LogLines -DataDir $dataDir)).Count
        $p2 = Start-TestInstance -Exe $exe -DataDir $dataDir
        $started.Add($p2)
        $secs2 = Wait-ForMainWindow -Process $p2 -TimeoutSeconds $script:StartTimeoutSeconds
        if ($secs2 -lt 0) { Add-Check 'Second start' 'fail' 'no main window on the second start' }
        else {
            $prev = Wait-ForLogMessage -DataDir $dataDir -Pattern '^Previous session ended: ' -TimeoutSeconds 10 -SkipEntries $entriesBeforeSecond
            [void](Wait-ForLogMessage -DataDir $dataDir -Pattern '^Startup mutex: ' -TimeoutSeconds 25 -SkipEntries $entriesBeforeSecond)
            Start-Sleep -Seconds 2
            $alone = Test-MainWindowAlone -ProcessId $p2.Id
            if ($prev -and $prev.Message -match '^Previous session ended: clean' -and $alone) { Add-Check 'Second start' 'pass' ("main window in {0:n1} s; it read the first exit as clean; no Welcome the second time" -f $secs2) }
            else { Add-Check 'Second start' 'fail' "previous-session line: '$(if ($prev) { $prev.Message } else { 'none' })'; windows: $(Format-Census @(Get-AppWindowCensus -ProcessId $p2.Id))" }
            [void](Close-ExtraWindows -ProcessId $p2.Id)
            $exit2 = Stop-TestInstance -Process $p2
            if ($exit2 -lt 0 -or $p2.ExitCode -ne 0) { Add-Check 'Second exit' 'fail' "exit code $(if ($p2.HasExited) { $p2.ExitCode } else { 'none: still running' })" }
            else { Add-Check 'Second exit' 'pass' ("exit code 0 in {0:n1} s" -f $exit2) }
        }
    }

    # 5. The log, whole.
    $lines = @(Get-LogLines -DataDir $dataDir)
    if ($lines.Count -eq 0) { Add-Check 'Log' 'fail' 'the run wrote no log' }
    else {
        $found = @(Get-LogFindings -Lines $lines -AllowPatterns $allowPatterns)
        $entries = @(Get-LogMessages -Lines $lines)
        if ($found.Count -eq 0) { Add-Check 'Log' 'pass' "$($entries.Count) entries, no error, no unlisted warning" }
        else { Add-Check 'Log' 'fail' ("$($found.Count) finding(s): " + (($found | Select-Object -First 5) -join ' / ')) }
    }

    # 9. Nothing real changed.
    $d = @(Compare-Rows $beforeData @(Get-FolderRows $realData) @('Path') @('Length', 'Ticks'))
    if ($d.Count -eq 0) { Add-Check 'Real data folder' 'pass' "$(@($beforeData).Count) files, 0 differences" } else { Add-Check 'Real data folder' 'fail' ("$($d.Count) difference(s): " + (($d | Select-Object -First 5) -join '; ')) }
    $d = @(Compare-Rows $beforeReg @(Get-RegistryRows) @('Key', 'Name') @('Value'))
    if ($d.Count -eq 0) { Add-Check 'Registry values' 'pass' "$(@($beforeReg).Count) values, 0 differences" } else { Add-Check 'Registry values' 'fail' ("$($d.Count) difference(s): " + (($d | Select-Object -First 5) -join '; ')) }

    $afterClients = @(Get-RobloxClients)
    $verdict = Get-RobloxClientVerdict -Before $beforeClients -After $afterClients
    foreach ($f in $verdict.Failures) { Add-Check 'Roblox clients' 'fail' $f }
    foreach ($n in $verdict.Notes) { Add-Check 'Roblox clients' 'note' $n }
    if ($verdict.Failures.Count -eq 0 -and $verdict.Notes.Count -eq 0) { Add-Check 'Roblox clients' 'pass' "$(@($beforeClients).Count) before, all still running after" }

    $d = @(Compare-Rows $beforeLocal @(Get-FolderRows $robloxLocal) @('Path') @('Length', 'Ticks'))
    if (@($beforeClients).Count -eq 0 -and @($afterClients).Count -eq 0) {
        if ($d.Count -eq 0) { Add-Check 'Roblox LocalStorage' 'pass' "$(@($beforeLocal).Count) files, 0 differences" } else { Add-Check 'Roblox LocalStorage' 'fail' ("$($d.Count) difference(s) with no Roblox client running: " + (($d | Select-Object -First 5) -join '; ')) }
    }
    else { Add-Check 'Roblox LocalStorage' 'note' "$($d.Count) difference(s); a Roblox client was running and writes there itself, so this is not held to zero" }
}
catch {
    if ($_.Exception.Message -ne 'stop') { Add-Check 'The smoke itself' 'fail' "the script threw: $($_.Exception.Message)" }
}
finally {
    # Only what this script started. Polite first; a child that ignores it is ended, and that is a failure.
    foreach ($p in $started) {
        if (-not $p.HasExited) {
            try { [void](Close-ExtraWindows -ProcessId $p.Id) } catch { }
            if ((Stop-TestInstance -Process $p) -lt 0) {
                try { $p.Kill() } catch { }
                Add-Check 'Clean-up' 'fail' "the test instance (pid $($p.Id)) had to be ended by force"
            }
        }
    }
    if (-not $KeepWork) { try { Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue } catch { } }
    else { Write-Host "work folder kept: $work" }
}

# What this version does not run, said every time.
Add-Check 'Seeded profile, network cut (pass B)' 'not-run' 'not built yet: rows, the export window and every surface that needs accounts'
Add-Check 'Nine languages' 'not-run' 'not built yet'
Add-Check 'About page version' 'not-run' 'not built yet'
Add-Check 'Installed package' 'not-run' 'this lane runs the unpacked payload: package identity, protocol and startup-task registration are not exercised'
if ($facts.Contains('architecture') -and $facts.architecture -ne 'x64') { Add-Check 'Architecture' 'note' "this PC started a $($facts.architecture) payload" }

$final = Get-Verdict $script:Checks.ToArray()
$failed = @($script:Checks | Where-Object { $_.Status -eq 'fail' })
$reason = if ($final -eq 'pass') { "$(@($script:Checks | Where-Object { $_.Status -eq 'pass' }).Count) checks passed, $(@($script:Checks | Where-Object { $_.Status -eq 'not-run' }).Count) not run." }
else { "$($failed.Count) check(s) failed: $(@($failed | ForEach-Object { $_.Name }) -join ', ')." }
Write-Host ''
Write-Host ("{0}: {1}" -f $final.ToUpperInvariant(), $reason) -ForegroundColor $(if ($final -eq 'pass') { 'Green' } else { 'Red' })
Write-Report -Verdict $final -Reason $reason -Facts $facts
exit $(if ($final -eq 'pass') { 0 } else { 1 })

#endregion
