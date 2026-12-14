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

    What this version runs:
      Pass A  the first run on an empty profile, the network on: the signed feeds are read with
              the key these bytes shipped with, and the first-run Welcome is seen and closed.
      Pass B  a profile seeded by tools/SmokeSeed with five made-up accounts, the network cut:
              the child's proxy is a catcher inside this script that records the first line of
              each request, answers 502 and forwards nothing, while a sampler watches the child's
              TCP connections for any address that is not this PC. Both were measured first: with
              no proxy the sampler saw four outside addresses; with it, none, and the catcher
              heard every host the app asked for (known-answers.md).
              Still in pass B, the nine languages: each is picked through the app's own picker
              and three controls are read back against that culture's resx in this tree. The
              app is then closed and started again, and its first frame must be in the last
              language picked.
      Installed  only with -Installed (after passes A and B) or -InstalledOnly (alone), and only
              on a machine with no RoRoRo: the package is installed, started by its identity,
              walked, closed and removed, and what only an installed package has is checked
              (identity, link protocols, the run-on-login task, where the data lands, a clean
              removal). An unsigned package is registered from its unpacked files; a signed
              one is installed as it is. Details and its own lines: scripts/smoke/installed.ps1.
              Without either switch the report lists "Installed package" as not run.

    Lines that do not move:
      - It never starts while a RoRoRo is running, and never closes one it did not start.
      - It launches no account and touches no Roblox client. A RoRoRo start does act on Roblox
        processes by itself (it ends a lone windowless tray client); the report records every
        Roblox client before and after, and fails if a windowed one ended, or a windowless one
        ended while a game was open.
      - RORORO_DATA_DIR is set on the child process only.
      - A seeded profile is never started without the proxy. Its cookies are made-up words, and
        with the network on the app would still send them to Roblox.
      - Dialogs are closed through their own close. The one posted close is the outside close
        that ends the run, which is the thing being tested.
      - The installed pass never runs where a RoRoRo package is installed or the real data
        folder exists: that is exit 2, before anything is changed.

.EXAMPLE
    pwsh scripts/smoke-release.ps1 -Package dist/RORORO-Store-x64-1.44.0.0.msix -Version 1.44.0.0
#>
[CmdletBinding()]
param(
    [string]$Package,
    [string]$Version,
    # The ref whose commit the binary should be stamped with: a tag, a commit, or HEAD.
    # Default: v<Version>. Before the tag exists, the playbook passes HEAD from the release commit.
    [string]$Tag,
    # Fail, instead of noting, when the commit stamped into the binary is not that ref's commit,
    # when the ref names nothing, or when the binary carries no commit. The playbook passes it
    # since 2026-12-11, when the build moved after the release commit (1.44 was built before it).
    [switch]$RequireTagCommit,
    [string]$OutDir,
    [switch]$KeepWork,
    # Run the first pass only. The seeded pass is then listed as not run, by name, and a release
    # gate reading the report must not take that for a pass.
    [switch]$EmptyProfileOnly,
    # After passes A and B, install the package and run it by its identity (the installed pass).
    # A machine with no RoRoRo only: anywhere else this is exit 2, and nothing is changed.
    [switch]$Installed,
    # The installed pass alone. Passes A and B are listed as not run, by name. On a signed
    # package this needs no Windows SDK and no dotnet: it is what a Windows Sandbox can run.
    [switch]$InstalledOnly,
    # For a signed package whose signer this machine does not trust: trust it for the length of
    # the installed pass and remove it afterwards. For a throwaway machine. Needs elevation.
    [switch]$TrustSigner,
    # The commit the binary must be stamped with, given outright instead of read from -Tag. For
    # a lane with no git clone (a Sandbox), handed over by the host that has one.
    [string]$ExpectedCommit,
    [switch]$SelfTest
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$script:ExpectedIdentity = '626LabsLLC.RoRoRoBlox'
$script:ExpectedLanguages = @('en-us', 'pt-br', 'fr', 'de', 'ru', 'pl', 'es', 'tr', 'id')
$script:ProcessName = 'ROROROblox.App'
$script:StartTimeoutSeconds = 15      # measured: 2.8 s and 2.4 s
$script:ExitTimeoutSeconds = 10       # measured: 0.5 s, twice
# What the main window must show on a profile seeded by tools/SmokeSeed: the five rows (one by
# its local name), the note and the saved game. SmokeSeedTests holds these to the seeder's own values.
$script:SeededNames = @('SmokeMain', 'SmokeAltOne', 'Second alt', 'SmokeAltThree', 'SmokeAltFour', 'Made-up note for the smoke run.', 'Smoke Saved Game', 'Smoke Played Game')
# The made-up plugin tools/SmokeSeed installs (1.45): the version on disk, then the newer version its stored check has seen. SmokeSeedTests holds these to the seeder's own.
$script:SeededPluginVersions = @('0.1.0', '0.2.0')

#region Pure parts (covered by -SelfTest)

# Get-AppWindowCensus, Format-Census, Close-ExtraWindows, Test-MainWindowAlone and
# Get-RouteProfileSkip: one copy, shared with scripts/capture-ui.ps1. Loading it touches nothing;
# Initialize-UiaWindows is called once a run is certain to start.
. (Join-Path $PSScriptRoot 'smoke\uia-windows.ps1')
# The language picker and the pure parts of the nine-language check, shared with
# scripts/sweep-languages.ps1.
. (Join-Path $PSScriptRoot 'smoke\ui-language.ps1')
# The installed pass: its pure parts (self-tested below), its machine reads and the pass itself.
. (Join-Path $PSScriptRoot 'smoke\installed.ps1')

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
    # What an installed package registers. Read by local name: the prefixes are the manifest's own.
    $apps = @($m.SelectNodes("//*[local-name()='Application']") | ForEach-Object { $_.GetAttribute('Id') } | Where-Object { $_ })
    $protocols = @($m.SelectNodes("//*[local-name()='Protocol']") | ForEach-Object { $_.GetAttribute('Name') } | Where-Object { $_ })
    $tasks = @($m.SelectNodes("//*[local-name()='StartupTask']") | ForEach-Object { $_.GetAttribute('TaskId') } | Where-Object { $_ })
    return [pscustomobject]@{
        Name          = [string]$id.Name
        Version       = [string]$id.Version
        Architecture  = [string]$id.ProcessorArchitecture
        Capabilities  = $caps
        Languages     = $langs
        ApplicationId = $(if ($apps.Count -gt 0) { [string]$apps[0] } else { '' })
        Protocols     = $protocols
        StartupTasks  = $tasks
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

function Get-StampVerdict {
    # The commit stamped into the binary against the commit a ref names. Both are passed in.
    # Without -Require anything short of a match is a note: 1.44 was built before its release
    # commit and that is on record. With -Require anything short of a match fails, a ref that
    # names nothing included: a requirement that could not be checked has not been met.
    param([string]$Stamped, [string]$RefCommit, [string]$RefName, [string]$ProductVersion, [switch]$Require)
    $short = { param([string]$c) if ($c.Length -gt 8) { $c.Substring(0, 8) } else { $c } }
    $soft = if ($Require) { 'fail' } else { 'note' }
    if (-not $Stamped) {
        return [pscustomobject]@{ Status = $soft; Detail = "the product version '$ProductVersion' carries no commit" }
    }
    if (-not $RefCommit) {
        return [pscustomobject]@{ Status = $soft; Detail = "binary is stamped $(& $short $Stamped); $RefName names no commit in this clone, so it was not compared" }
    }
    if (Test-CommitMatches $Stamped $RefCommit) {
        return [pscustomobject]@{ Status = 'pass'; Detail = "$(& $short $Stamped) is $RefName" }
    }
    return [pscustomobject]@{ Status = $soft; Detail = "binary is stamped $(& $short $Stamped) but $RefName is $(& $short $RefCommit): the package was built from another commit, or from a tree committed afterwards" }
}

function Get-AskedHost {
    # A proxy request line -> the host it names, lower case; anything else -> ''.
    #   "CONNECT presence.roblox.com:443 HTTP/1.1"      "GET http://example.invalid/a.png HTTP/1.1"
    param([string]$RequestLine)
    if ($RequestLine -match '^CONNECT\s+([^:\s]+):\d+\s') { return $Matches[1].ToLowerInvariant() }
    if ($RequestLine -match '^[A-Z]+\s+https?://([^/:\s]+)') { return $Matches[1].ToLowerInvariant() }
    return ''
}

function Get-NetworkCutVerdict {
    # Asked: the request lines the catcher heard. Remote: outside addresses the sampler saw the
    # child connected to. The cut is proven only by both halves: the catcher heard the app (so the
    # proxy was in force) and the sampler, which ran, saw nothing leave.
    param([string[]]$Asked, [string[]]$Remote, [string]$MutexMessage, [int]$Samples)
    $Asked = @(@($Asked) | Where-Object { $_ })
    $Remote = @(@($Remote) | Where-Object { $_ })
    $failures = New-Object System.Collections.Generic.List[string]
    if ($Remote.Count -gt 0) { $failures.Add("the app held $($Remote.Count) connection(s) to outside addresses: $(($Remote | Select-Object -First 6) -join ', ')") }
    if ($Asked.Count -eq 0) { $failures.Add('the catcher heard nothing: the proxy was not in force, so nothing proves the cut') }
    if ($Samples -le 0) { $failures.Add('the connection sampler never ran') }
    if ($MutexMessage -match 'source="RemoteConfig"') { $failures.Add('the compat feed was read from the network: the cut did not hold for that client') }
    $hosts = @($Asked | ForEach-Object { Get-AskedHost $_ } | Where-Object { $_ } | Sort-Object -Unique)
    $summary = "$($Asked.Count) request(s) to $($hosts.Count) host(s), each answered 502 and never forwarded ($($hosts -join ', ')); 0 outside connections over $Samples samples"
    return [pscustomobject]@{ Failures = $failures.ToArray(); Hosts = $hosts; Summary = $summary }
}

function Get-PluginUpdateVerdict {
    # The 1.45 plugin update notice, as seen on a profile with one made-up plugin whose stored check says
    # newer. Seen: what Read-PluginUpdateSurfaces read. The button must be on the main window and on
    # screen, reading ExpectedButton; the Plugins page must carry a text reading ExpectedRow.
    param($Seen, [string]$ExpectedButton, [string]$ExpectedRow)
    $problems = New-Object System.Collections.Generic.List[string]
    if (-not $Seen.ButtonFound) { $problems.Add('the header button ToolbarPluginUpdate is not on the main window') }
    elseif (-not $Seen.ButtonOnScreen) { $problems.Add('the header button ToolbarPluginUpdate is in the tree but not on screen') }
    elseif ($Seen.ButtonName -cne $ExpectedButton) { $problems.Add("the header button reads '$($Seen.ButtonName)', expected '$ExpectedButton'") }
    if (-not $Seen.RowFound) { $problems.Add("the Plugins page shows no row label '$ExpectedRow'") }
    if ($Seen.Failure) { $problems.Add($Seen.Failure) }
    $detail = if ($problems.Count -eq 0) { "the header button reads '$($Seen.ButtonName)' and the Plugins row reads '$ExpectedRow'" } else { $problems -join '; ' }
    return [pscustomobject]@{ Pass = ($problems.Count -eq 0); Detail = $detail }
}

function Get-MissingNames {
    # Which of the expected names are not among the names read off the window.
    param([string[]]$Expected, [string[]]$Seen)
    $seenSet = @{}; foreach ($s in @($Seen)) { if ($s) { $seenSet[$s] = 1 } }
    return @(@($Expected) | Where-Object { -not $seenSet.ContainsKey($_) })
}

function Get-WalkPlan {
    # Which routes a walk on this profile must open, and which it leaves out and why. A route the
    # file itself marks "skip" is no part of either list: it has no route to walk.
    param($Routes, [string]$RunProfile)
    $walked = New-Object System.Collections.Generic.List[string]
    $leftOut = New-Object System.Collections.Generic.List[string]
    foreach ($s in @($Routes.surfaces)) {
        if ($s.PSObject.Properties.Name -contains 'skip') { continue }
        $why = Get-RouteProfileSkip -Surface $s -RunProfile $RunProfile
        if ($why) { $leftOut.Add("$($s.id) $($s.name) ($why)") } else { $walked.Add("$($s.id) $($s.name)") }
    }
    return [pscustomobject]@{ Walked = $walked.ToArray(); LeftOut = $leftOut.ToArray() }
}

function Get-WalkVerdict {
    # The harness prints one "OK <id> <name>" line for each surface that opened and closed with
    # nothing left open. A pass needs exactly the planned surfaces, by id and name: a count would
    # let one surface stand in for another, and an OK for a surface nobody planned is drift too.
    param([string[]]$Planned, [string[]]$Output, [int]$ExitCode, [string[]]$LeftOpen, [string[]]$LeftOut)
    $okd = @(@($Output) | ForEach-Object { if ($_ -match '^\s*OK\s+(\S+)\s+(\S+)') { "$($Matches[1]) $($Matches[2])" } })
    $bad = @(@($Output) | Where-Object { $_ -match '^\s*FAIL\s' } | ForEach-Object { $_.Trim() })
    $missing = @(@($Planned) | Where-Object { $okd -cnotcontains $_ })
    $extra = @($okd | Where-Object { @($Planned) -cnotcontains $_ })
    $twice = @($okd | Group-Object | Where-Object { $_.Count -gt 1 } | ForEach-Object { $_.Name })
    $left = @(@($LeftOpen) | Where-Object { $_ })
    $out = @(@($LeftOut) | Where-Object { $_ })
    $pass = ($ExitCode -eq 0 -and @($Planned).Count -gt 0 -and $missing.Count -eq 0 -and $extra.Count -eq 0 -and
             $twice.Count -eq 0 -and $bad.Count -eq 0 -and $left.Count -eq 0)
    if ($pass) {
        $detail = "$($okd.Count) of $(@($Planned).Count) routed surfaces opened and closed with nothing else open: $($okd -join ', ')"
        if ($out.Count -gt 0) { $detail += "; not walked on this profile: $($out -join ', ')" }
    }
    else {
        $parts = @("harness exit $ExitCode", "$($okd.Count) of $(@($Planned).Count) OK")
        if (@($Planned).Count -eq 0) { $parts += 'the route file planned no surface' }
        if ($missing.Count -gt 0) { $parts += "not opened: $($missing -join ', ')" }
        if ($extra.Count -gt 0) { $parts += "opened but not planned: $($extra -join ', ')" }
        if ($twice.Count -gt 0) { $parts += "reported twice: $($twice -join ', ')" }
        $parts += "left open afterwards: $(if ($left.Count) { $left -join ', ' } else { 'nothing' })"
        if ($bad.Count -gt 0) { $parts += ($bad -join ' / ') }
        $detail = $parts -join '; '
    }
    return [pscustomobject]@{ Pass = $pass; Detail = $detail }
}

function Get-Lane {
    # Where the run happened and what it started, for the report. $OnRunner is "<os> <arch>" on a
    # GitHub runner and '' anywhere else.
    param([bool]$Installed, [bool]$InstalledOnly, [string]$OnRunner, [string]$UserName)
    $where = if ($OnRunner) { "GitHub runner ($OnRunner)" } elseif ($UserName -eq 'WDAGUtilityAccount') { 'Windows Sandbox' } else { 'local' }
    $what = if ($InstalledOnly) { 'installed package' } elseif ($Installed) { 'unpacked package, then installed' } else { 'unpacked package' }
    return "$where, $what"
}

function Get-Verdict {
    # Checks are {Name, Status, Detail}; Status is pass, fail, note or not-run.
    param($Checks)
    if (@(@($Checks) | Where-Object { $_.Status -eq 'fail' }).Count -gt 0) { return 'fail' }
    if (@(@($Checks) | Where-Object { $_.Status -eq 'pass' }).Count -eq 0) { return 'fail' }   # a run that proved nothing is not a pass
    return 'pass'
}

# ---- The leftover-clients dialog (the owner's ruling 3: the smoke runs beside his Roblox clients).
# RoRoRo, started while Roblox clients it did not start are running, asks about them before its
# main window exists. The dialog has three buttons. The smoke may press one of them.
$script:LeftoverKeys = [ordered]@{
    Title = 'LeftoverProcessesWindow_LeftoverRobloxProcesses'
    Continue = 'LeftoverProcessesWindow_Continue'
    CleanUp = 'LeftoverProcessesWindow_CleanUpContinue'
    ClearStrays = 'LeftoverProcessesWindow_ClearStrays'
}

function Get-LeftoverDialogWords {
    # The dialog's title and its three buttons' words, in every language whose resx is in the
    # folder. A second or later start can come up in any of them (the nine-languages check
    # leaves the app in the last one it picked). Never: the two buttons that end Roblox clients.
    param([string]$ResxFolder)
    $titles = New-Object System.Collections.Generic.List[string]
    $continue = New-Object System.Collections.Generic.List[string]
    $never = New-Object System.Collections.Generic.List[string]
    foreach ($culture in @($script:UiLanguageNames.Keys)) {
        $words = $null
        try { $words = Read-ResxStrings -Folder $ResxFolder -Culture $culture -Keys @($script:LeftoverKeys.Values) } catch { continue }
        if (-not $titles.Contains($words[$script:LeftoverKeys.Title])) { $titles.Add($words[$script:LeftoverKeys.Title]) }
        if (-not $continue.Contains($words[$script:LeftoverKeys.Continue])) { $continue.Add($words[$script:LeftoverKeys.Continue]) }
        foreach ($k in $script:LeftoverKeys.CleanUp, $script:LeftoverKeys.ClearStrays) { if (-not $never.Contains($words[$k])) { $never.Add($words[$k]) } }
    }
    return [pscustomobject]@{ Titles = $titles.ToArray(); Continue = $continue.ToArray(); Never = $never.ToArray() }
}

function Get-LeftoverDialog {
    # Windows: census rows {Aid, Name, Enabled}. The leftover-clients dialog among them, or
    # nothing: an enabled window that is not the main window and carries exactly that title.
    param($Windows, [string[]]$Titles)
    return @(@($Windows) | Where-Object { $_ -and [string]$_.Aid -ne 'MainWindow' -and $_.Enabled -and @($Titles) -ccontains [string]$_.Name }) | Select-Object -First 1
}

function Select-ContinueButton {
    # Buttons: {Name}. The one button the smoke may press: the one named Continue in one of the
    # app's languages, by the whole name and by case. Not one of two, and never a name that is
    # also one of the buttons that end clients.
    param($Buttons, [string[]]$ContinueNames, [string[]]$NeverNames)
    $hits = @(@($Buttons) | Where-Object { $_ -and @($ContinueNames) -ccontains [string]$_.Name -and @($NeverNames) -cnotcontains [string]$_.Name })
    if ($hits.Count -eq 1) { return $hits[0] }
    return $null
}

function Get-LeftoverNote {
    # The row a report carries when the dialog came up. Nothing when it did not.
    param([string[]]$Answered)
    $Answered = @(@($Answered) | Where-Object { $_ })
    if ($Answered.Count -eq 0) { return '' }
    return "on $($Answered.Count) start(s) RoRoRo asked about Roblox clients it did not start ('$(@($Answered | Select-Object -Unique) -join "', '")'); each time the smoke pressed that dialog's Continue button and nothing else"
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

    # ---- The installed pass (scripts/smoke/installed.ps1).
    $withApp = $good.Replace('</Package>', '<Applications><Application Id="ROROROblox" Executable="ROROROblox.App.exe"><Extensions><desktop:Extension xmlns:desktop="urn:d" Category="windows.startupTask"><desktop:StartupTask TaskId="RoRoRo" Enabled="false" /></desktop:Extension><uap10:Extension xmlns:uap10="urn:u" Category="windows.protocol"><uap10:Protocol Name="roblox-rororo" /></uap10:Extension><uap10:Extension xmlns:uap10="urn:u" Category="windows.protocol"><uap10:Protocol Name="discord-1" /></uap10:Extension></Extensions></Application></Applications></Package>')
    $mf = Read-ManifestFacts -Xml $withApp
    Assert-That ($mf.ApplicationId -ceq 'ROROROblox' -and (@($mf.Protocols) -join ',') -ceq 'roblox-rororo,discord-1' -and (@($mf.StartupTasks) -join ',') -ceq 'RoRoRo') "the application id, the protocols and the startup task are read from the manifest (got '$($mf.ApplicationId)', '$(@($mf.Protocols) -join ',')', '$(@($mf.StartupTasks) -join ',')')"
    Assert-That ($facts.ApplicationId -eq '' -and @($facts.Protocols).Count -eq 0 -and @($facts.StartupTasks).Count -eq 0) 'a manifest with no application declares no protocol and no task'

    $plan = { param([hashtable]$Over) $a = @{ Signed = $false; SignerTrusted = $false; TrustSigner = $false; DeveloperMode = $false; IsAdmin = $false; InstalledPackages = @(); RealDataExists = $false; HasPayload = $true }; foreach ($k in $Over.Keys) { $a[$k] = $Over[$k] }; Get-InstallPlan @a }
    $pl = & $plan @{ InstalledPackages = @('626LabsLLC.RoRoRoBlox_2.4.0.0_x64__wz1chhb2h2v4a'); IsAdmin = $true; DeveloperMode = $true }
    Assert-That ($pl.Cannot -like '*is installed on this PC as a package (626LabsLLC.RoRoRoBlox_2.4.0.0_x64__wz1chhb2h2v4a)*') 'a machine with a RoRoRo package is refused, and the package is named'
    $pl = & $plan @{ InstalledPackages = @('626LabsLLC.RoRoRoBlox_2.4.0.0_x64__wz1chhb2h2v4a'); Signed = $true; SignerTrusted = $true }
    Assert-That ([bool]$pl.Cannot) 'a machine with a RoRoRo package is refused for a signed package too'
    $pl = & $plan @{ RealDataExists = $true; IsAdmin = $true; DeveloperMode = $true }
    Assert-That ($pl.Cannot -like '*has a RoRoRo data folder*') 'a machine with the real data folder is refused'
    $pl = & $plan @{ DeveloperMode = $true }
    Assert-That (-not $pl.Cannot -and $pl.Route -ceq 'register' -and -not $pl.SetDeveloperMode -and -not $pl.AddTrust) 'an unsigned package with developer mode on is registered, and nothing is changed'
    $pl = & $plan @{ IsAdmin = $true }
    Assert-That (-not $pl.Cannot -and $pl.Route -ceq 'register' -and $pl.SetDeveloperMode -and -not $pl.AddTrust) 'an unsigned package with developer mode off, elevated, turns it on'
    $pl = & $plan @{ }
    Assert-That ($pl.Cannot -like '*developer mode*' -and -not $pl.SetDeveloperMode) 'an unsigned package with developer mode off and no elevation is refused'
    $pl = & $plan @{ DeveloperMode = $true; HasPayload = $false }
    Assert-That ($pl.Cannot -like '*unpacked files*') 'an unsigned package with no unpacked files is refused'
    $pl = & $plan @{ Signed = $true; SignerTrusted = $true; HasPayload = $false }
    Assert-That (-not $pl.Cannot -and $pl.Route -ceq 'install' -and -not $pl.SetDeveloperMode -and -not $pl.AddTrust) 'a signed, trusted package is installed as it is: no developer mode, no elevation, no unpacked files'
    $pl = & $plan @{ Signed = $true; IsAdmin = $true }
    Assert-That ($pl.Cannot -like '*-TrustSigner*' -and -not $pl.AddTrust) 'an untrusted signer is refused unless -TrustSigner is given, even elevated'
    $pl = & $plan @{ Signed = $true; TrustSigner = $true; IsAdmin = $true }
    Assert-That (-not $pl.Cannot -and $pl.Route -ceq 'install' -and $pl.AddTrust -and -not $pl.SetDeveloperMode) 'an untrusted signer with -TrustSigner, elevated, is trusted for the run'
    $pl = & $plan @{ Signed = $true; TrustSigner = $true }
    Assert-That ($pl.Cannot -like '*elevated*' -and -not $pl.AddTrust) 'trusting a signer without elevation is refused'
    $pl = & $plan @{ Signed = $true; SignerTrusted = $true; TrustSigner = $true; IsAdmin = $true }
    Assert-That (-not $pl.AddTrust) 'a signer that is already trusted is not added again'

    $ip = { param([hashtable]$Over) $o = [ordered]@{ Name = '626LabsLLC.RoRoRoBlox'; Version = '2.5.0.0'; Architecture = 'X64'; PackageFamilyName = '626LabsLLC.RoRoRoBlox_wz1chhb2h2v4a' }; foreach ($k in $Over.Keys) { $o[$k] = $Over[$k] }; [pscustomobject]$o }
    Assert-That (@(Get-InstalledIdentityProblems -Package (& $ip @{ }) -Manifest $facts -Version '2.5.0.0').Count -eq 0) 'an installed package that is the manifest has no problems (X64 is x64)'
    $p = @(Get-InstalledIdentityProblems -Package $null -Manifest $facts -Version '2.5.0.0')
    Assert-That ($p.Count -eq 1 -and $p[0] -like '*lists no RoRoRo package*') 'no package after the install is the one problem'
    Assert-That (@(Get-InstalledIdentityProblems -Package (& $ip @{ Version = '2.4.0.0' }) -Manifest $facts -Version '2.5.0.0').Count -eq 1) 'another installed version is a problem'
    Assert-That (@(Get-InstalledIdentityProblems -Package (& $ip @{ Architecture = 'Arm64' }) -Manifest $facts -Version '2.5.0.0').Count -eq 1) 'another installed architecture is a problem'
    $p = @(Get-InstalledIdentityProblems -Package (& $ip @{ PackageFamilyName = '626LabsLLC.RoRoRoBlox_aaaaaaaaaaaaa' }) -Manifest $facts -Version '2.5.0.0')
    Assert-That ($p.Count -eq 1 -and $p[0] -like '*the name or the publisher changed*') 'another package family is a problem: the publisher changed'
    Assert-That (@(Get-InstalledIdentityProblems -Package (& $ip @{ Name = 'Example.Other' }) -Manifest $facts -Version '2.5.0.0').Count -eq 1) 'another installed name is a problem'

    $tgt = '626LabsLLC.RoRoRoBlox_wz1chhb2h2v4a!ROROROblox'
    $both = @('roblox-rororo', 'discord-1'); $as = @{ 'roblox-rororo' = 'AppXa'; 'discord-1' = 'AppXb' }; $ot = @{ AppXa = $tgt; AppXb = $tgt }
    Assert-That (@(Get-RegistrationProblems -Protocols $both -Associations $as -OpenTargets $ot -Schemes $both -ExpectedTarget $tgt).Count -eq 0) 'two protocols that both open the app have no problems'
    $p = @(Get-RegistrationProblems -Protocols @() -Associations @{ } -OpenTargets @{ } -Schemes @() -ExpectedTarget $tgt)
    Assert-That ($p.Count -eq 1 -and $p[0] -like '*does not declare roblox-rororo*') 'a manifest with no protocol is a problem: nothing registered is not a pass'
    $p = @(Get-RegistrationProblems -Protocols @('discord-1') -Associations $as -OpenTargets $ot -Schemes $both -ExpectedTarget $tgt)
    Assert-That ($p.Count -eq 1 -and $p[0] -like '*does not declare roblox-rororo*') 'a manifest that lost the join link is a problem'
    $p = @(Get-RegistrationProblems -Protocols $both -Associations @{ 'roblox-rororo' = 'AppXa' } -OpenTargets $ot -Schemes $both -ExpectedTarget $tgt)
    Assert-That ($p.Count -eq 1 -and $p[0] -like 'discord-1: not registered*') 'a declared protocol Windows did not register is named'
    $p = @(Get-RegistrationProblems -Protocols $both -Associations $as -OpenTargets @{ AppXa = $tgt; AppXb = 'Other_abc!App' } -Schemes $both -ExpectedTarget $tgt)
    Assert-That ($p.Count -eq 1 -and $p[0] -like "discord-1: opens 'Other_abc!App'*") 'a protocol that opens another app is named'
    $p = @(Get-RegistrationProblems -Protocols $both -Associations $as -OpenTargets @{ AppXb = $tgt } -Schemes $both -ExpectedTarget $tgt)
    Assert-That ($p.Count -eq 1 -and $p[0] -like "roblox-rororo: opens ''*") 'a protocol whose handler names no app is a problem'
    $p = @(Get-RegistrationProblems -Protocols $both -Associations $as -OpenTargets $ot -Schemes @('discord-1') -ExpectedTarget $tgt)
    Assert-That ($p.Count -eq 1 -and $p[0] -like 'roblox-rororo: not a link scheme*') 'a protocol that is not a link scheme for the user is named'

    Assert-That (@(Get-StartupTaskProblems -TaskIds @('RoRoRo') -States @{ RoRoRo = 0 }).Count -eq 0) 'a registered startup task that is off has no problems'
    Assert-That (@(Get-StartupTaskProblems -TaskIds @() -States @{ }).Count -eq 1) 'a manifest with no startup task is a problem'
    $p = @(Get-StartupTaskProblems -TaskIds @('RoRoRo') -States @{ })
    Assert-That ($p.Count -eq 1 -and $p[0] -like '*holds no state*') 'a task Windows holds no state for is a problem'
    $p = @(Get-StartupTaskProblems -TaskIds @('RoRoRo') -States @{ RoRoRo = 2 })
    Assert-That ($p.Count -eq 1 -and $p[0] -like '*state 2 (on)*') 'a task that is on at a first start is a problem, and the state is named'
    Assert-That (@(Get-StartupTaskProblems -TaskIds @('RoRoRo') -States @{ RoRoRo = 4 }).Count -eq 1) 'a task on by policy is a problem too'
    Assert-That (@(Get-StartupTaskProblems -TaskIds @('RoRoRo') -States @{ Other = 0 }).Count -eq 1) 'another task''s state does not stand in for this one'

    Assert-That (@(Get-InstalledDataProblems -Title 'RoRoRo' -PackageFileCount 7 -RealFolderExists $false -TestDataLine $false).Count -eq 0) 'data inside the package, no real folder, no test-data mode: no problems'
    Assert-That (@(Get-InstalledDataProblems -Title 'RoRoRo [test data]' -PackageFileCount 7 -RealFolderExists $false -TestDataLine $false).Count -eq 1) 'a test-data title on an installed build is a problem'
    Assert-That (@(Get-InstalledDataProblems -Title 'RoRoRo' -PackageFileCount 7 -RealFolderExists $false -TestDataLine $true).Count -eq 1) 'the test-data warning in an installed build''s log is a problem'
    Assert-That (@(Get-InstalledDataProblems -Title 'RoRoRo' -PackageFileCount 0 -RealFolderExists $false -TestDataLine $false).Count -eq 1) 'nothing written inside the package is a problem'
    $p = @(Get-InstalledDataProblems -Title 'RoRoRo' -PackageFileCount 7 -RealFolderExists $true -TestDataLine $false)
    Assert-That ($p.Count -eq 1 -and $p[0] -like '*was created*') 'the real data folder appearing is a problem'

    Assert-That (@(Get-RemovalProblems -StillInstalled $false -PackageFolderLeft $false -SchemesLeft @() -RealFolderExists $false -NotPutBack @()).Count -eq 0) 'a removal that left nothing has no problems'
    Assert-That (@(Get-RemovalProblems -StillInstalled $true -PackageFolderLeft $false -SchemesLeft @() -RealFolderExists $false -NotPutBack @()).Count -eq 1) 'a package still listed is a problem'
    Assert-That (@(Get-RemovalProblems -StillInstalled $false -PackageFolderLeft $true -SchemesLeft @() -RealFolderExists $false -NotPutBack @()).Count -eq 1) 'a data folder left behind is a problem'
    $p = @(Get-RemovalProblems -StillInstalled $false -PackageFolderLeft $false -SchemesLeft @('roblox-rororo') -RealFolderExists $false -NotPutBack @())
    Assert-That ($p.Count -eq 1 -and $p[0] -like '*roblox-rororo*') 'a link scheme left behind is named'
    Assert-That (@(Get-RemovalProblems -StillInstalled $false -PackageFolderLeft $false -SchemesLeft @() -RealFolderExists $true -NotPutBack @()).Count -eq 1) 'the real data folder after a removal is a problem'
    Assert-That (@(Get-RemovalProblems -StillInstalled $false -PackageFolderLeft $false -SchemesLeft @() -RealFolderExists $false -NotPutBack @('developer mode (x)', 'the signer''s trust (y)')).Count -eq 2) 'each thing not put back is its own problem'

    # The gate requires these rows by name, so each must be a row the pass can write.
    $installedText = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'smoke\installed.ps1'))
    Assert-That (@($script:InstalledRows).Count -eq 11 -and @($script:InstalledRows | Select-Object -Unique).Count -eq 11) "the installed pass names eleven different rows (it names $(@($script:InstalledRows).Count))"
    foreach ($row in $script:InstalledRows) {
        Assert-That ($installedText.Contains("Add-Check '$row' 'fail'") -and ($installedText.Contains("Add-Check '$row' 'pass'") -or $installedText.Contains("Add-Check '$row' `$(if"))) "the installed pass can write '$row' as a pass and as a fail"
    }
    Assert-That ((Get-Lane -Installed $false -InstalledOnly $false -OnRunner '' -UserName 'someone') -ceq 'local, unpacked package') 'the local lane is named as it always was'
    Assert-That ((Get-Lane -Installed $true -InstalledOnly $false -OnRunner 'Windows ARM64' -UserName 'runneradmin') -ceq 'GitHub runner (Windows ARM64), unpacked package, then installed') 'a runner lane that installs is named'
    Assert-That ((Get-Lane -Installed $false -InstalledOnly $true -OnRunner '' -UserName 'WDAGUtilityAccount') -ceq 'Windows Sandbox, installed package') 'the Sandbox lane is named'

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

    $full = 'abcdef1234567890abcdef1234567890abcdef12'
    $other = '1234567890abcdef1234567890abcdef12345678'
    Assert-That ((Get-StampVerdict -Stamped $full -RefCommit $full -RefName 'v2.5.0.0').Status -ceq 'pass') 'a stamp that is the ref passes'
    Assert-That ((Get-StampVerdict -Stamped $full -RefCommit $full -RefName 'v2.5.0.0' -Require).Status -ceq 'pass') 'a stamp that is the ref passes when it is required too'
    Assert-That ((Get-StampVerdict -Stamped $full -RefCommit $other -RefName 'v2.5.0.0').Status -ceq 'note') 'another commit is a note when the match is not required'
    $v = Get-StampVerdict -Stamped $full -RefCommit $other -RefName 'v2.5.0.0' -Require
    Assert-That ($v.Status -ceq 'fail' -and $v.Detail -like '*abcdef12 but v2.5.0.0 is 12345678*') 'another commit fails when the match is required, and both are named'
    Assert-That ((Get-StampVerdict -Stamped $full -RefCommit '' -RefName 'v2.5.0.0').Status -ceq 'note') 'a ref that names nothing is a note when the match is not required'
    $v = Get-StampVerdict -Stamped $full -RefCommit '' -RefName 'v2.5.0.0' -Require
    Assert-That ($v.Status -ceq 'fail' -and $v.Detail -like '*names no commit*') 'a ref that names nothing fails when the match is required: nothing was compared'
    $v = Get-StampVerdict -Stamped '' -RefCommit $full -RefName 'v2.5.0.0' -ProductVersion '2.5.0.0' -Require
    Assert-That ($v.Status -ceq 'fail' -and $v.Detail -like '*carries no commit*') 'a binary with no stamp fails when the match is required'
    Assert-That ((Get-StampVerdict -Stamped '' -RefCommit $full -RefName 'v2.5.0.0' -ProductVersion '2.5.0.0').Status -ceq 'note') 'a binary with no stamp is a note otherwise'

    Assert-That ((Get-AskedHost 'CONNECT Feed.Example.invalid:443 HTTP/1.1') -ceq 'feed.example.invalid') 'a tunnel request names its host, in lower case so one host is counted once'
    Assert-That ((Get-AskedHost 'GET http://Pictures.example.invalid/a.png HTTP/1.1') -ceq 'pictures.example.invalid') 'a plain request names its host, in lower case'
    Assert-That ((Get-AskedHost 'garbage') -eq '') 'a line that is not a request names no host'
    $asked = @('CONNECT feed.example.invalid:443 HTTP/1.1', 'CONNECT feed.example.invalid:443 HTTP/1.1', 'CONNECT other.example.invalid:443 HTTP/1.1')
    $cutOk = 'Startup mutex: name=Example, source="Default", acquired=true.'
    $n = Get-NetworkCutVerdict -Asked $asked -Remote @() -MutexMessage $cutOk -Samples 40
    Assert-That ($n.Failures.Count -eq 0 -and @($n.Hosts).Count -eq 2 -and $n.Summary -like '3 request(s) to 2 host(s)*') 'heard by the catcher and nothing outside is a held cut'
    $n = Get-NetworkCutVerdict -Asked $asked -Remote @('203.0.113.7:443') -MutexMessage $cutOk -Samples 40
    Assert-That ($n.Failures.Count -eq 1 -and $n.Failures[0] -like '*203.0.113.7:443*') 'one outside connection fails the cut and is named'
    $n = Get-NetworkCutVerdict -Asked @() -Remote @() -MutexMessage $cutOk -Samples 40
    Assert-That ($n.Failures.Count -eq 1 -and $n.Failures[0] -like 'the catcher heard nothing*') 'a silent catcher proves nothing, so it fails'
    $n = Get-NetworkCutVerdict -Asked $asked -Remote @() -MutexMessage $cutOk -Samples 0
    Assert-That ($n.Failures.Count -eq 1 -and $n.Failures[0] -like '*sampler never ran*') 'a sampler that never ran fails the cut'
    $n = Get-NetworkCutVerdict -Asked $asked -Remote @() -MutexMessage 'Startup mutex: name=Example, source="RemoteConfig", acquired=true.' -Samples 40
    Assert-That ($n.Failures.Count -eq 1 -and $n.Failures[0] -like 'the compat feed was read*') 'a feed that still read the network fails the cut'

    Assert-That (@(Get-MissingNames -Expected @('One', 'Two') -Seen @('Two', 'Other', 'One')).Count -eq 0) 'every expected name seen is nothing missing'
    $pluginOk = [pscustomobject]@{ ButtonFound = $true; ButtonOnScreen = $true; ButtonName = 'Plugin update'; RowFound = $true; Failure = '' }
    Assert-That (Get-PluginUpdateVerdict -Seen $pluginOk -ExpectedButton 'Plugin update' -ExpectedRow 'Update available (0.1.0 to 0.2.0)').Pass 'a button and a row label as expected pass'
    $noButton = [pscustomobject]@{ ButtonFound = $false; ButtonOnScreen = $false; ButtonName = ''; RowFound = $true; Failure = '' }
    $v = Get-PluginUpdateVerdict -Seen $noButton -ExpectedButton 'Plugin update' -ExpectedRow 'r'
    Assert-That (-not $v.Pass -and $v.Detail.Contains('ToolbarPluginUpdate')) 'a missing header button fails and names it'
    $noRow = [pscustomobject]@{ ButtonFound = $true; ButtonOnScreen = $true; ButtonName = 'Plugin update'; RowFound = $false; Failure = '' }
    Assert-That (-not (Get-PluginUpdateVerdict -Seen $noRow -ExpectedButton 'Plugin update' -ExpectedRow 'r').Pass) 'a missing row label fails'
    $wrongName = [pscustomobject]@{ ButtonFound = $true; ButtonOnScreen = $true; ButtonName = '2 plugin updates'; RowFound = $true; Failure = '' }
    Assert-That (-not (Get-PluginUpdateVerdict -Seen $wrongName -ExpectedButton 'Plugin update' -ExpectedRow 'r').Pass) 'a button with another label fails'
    $missing = @(Get-MissingNames -Expected @('One', 'Two') -Seen @('Two'))
    Assert-That ($missing.Count -eq 1 -and $missing[0] -eq 'One') 'a name not on the window is named'
    Assert-That (@(Get-MissingNames -Expected @('One') -Seen @()).Count -eq 1) 'an empty window is missing everything'

    $pass = [pscustomobject]@{ Name = 'a'; Status = 'pass'; Detail = '' }
    $fail = [pscustomobject]@{ Name = 'b'; Status = 'fail'; Detail = '' }
    $note = [pscustomobject]@{ Name = 'c'; Status = 'note'; Detail = '' }
    $skip = [pscustomobject]@{ Name = 'd'; Status = 'not-run'; Detail = '' }
    Assert-That ((Get-Verdict @($pass, $note, $skip)) -eq 'pass') 'passes with notes and not-run rows are a pass'
    Assert-That ((Get-Verdict @($pass, $fail)) -eq 'fail') 'one failure fails the run'
    Assert-That ((Get-Verdict @($note, $skip)) -eq 'fail') 'a run with no passing check is not a pass'
    Assert-That ((Get-Verdict @()) -eq 'fail') 'a run with no checks is not a pass'

    # The walk: the plan comes from the route file and the profile; the verdict needs every
    # planned surface by id and name.
    $routesFx = [pscustomobject]@{ surfaces = @(
            [pscustomobject]@{ id = '01'; name = 'main-window' },
            [pscustomobject]@{ id = '02'; name = 'main-window-empty'; skip = 'cannot be reached' },
            [pscustomobject]@{ id = '03'; name = 'preferences' },
            [pscustomobject]@{ id = '23'; name = 'export-accounts'; needs = 'accounts' }) }
    $planEmpty = Get-WalkPlan -Routes $routesFx -RunProfile 'empty'
    $planFull = Get-WalkPlan -Routes $routesFx -RunProfile 'accounts'
    Assert-That (($planEmpty.Walked -join '|') -eq '01 main-window|03 preferences') "an empty profile walks what needs nothing (got '$($planEmpty.Walked -join '|')')"
    Assert-That ($planEmpty.LeftOut.Count -eq 1 -and $planEmpty.LeftOut[0] -like '23 export-accounts (*') 'an empty profile names the route it leaves out and why'
    Assert-That (($planFull.Walked -join '|') -eq '01 main-window|03 preferences|23 export-accounts') 'a profile with accounts walks all three'
    Assert-That ($planFull.LeftOut.Count -eq 0) 'a profile with accounts leaves nothing out'
    $okLines = @("  OK   01   main-window  'RoRoRo' (900x600 at 0,0)", "  OK   03   preferences  'Settings' (800x600 at 5,5)", 'All 2 surfaces opened and closed cleanly.')
    $good = Get-WalkVerdict -Planned $planEmpty.Walked -Output $okLines -ExitCode 0 -LeftOpen @() -LeftOut $planEmpty.LeftOut
    Assert-That $good.Pass "every planned surface OK is a pass ($($good.Detail))"
    Assert-That ($good.Detail -like '*01 main-window, 03 preferences*' -and $good.Detail -like '*not walked on this profile: 23 export-accounts*') 'a passing walk names each surface and what it left out'
    Assert-That (-not (Get-WalkVerdict -Planned $planEmpty.Walked -Output $okLines -ExitCode 1 -LeftOpen @() -LeftOut @()).Pass) 'a non-zero harness exit fails the walk'
    Assert-That (-not (Get-WalkVerdict -Planned $planEmpty.Walked -Output $okLines -ExitCode 0 -LeftOpen @('ShellWindow') -LeftOut @()).Pass) 'a window left open afterwards fails the walk'
    $oneShort = Get-WalkVerdict -Planned $planFull.Walked -Output $okLines -ExitCode 0 -LeftOpen @() -LeftOut @()
    Assert-That (-not $oneShort.Pass -and $oneShort.Detail -like '*not opened: 23 export-accounts*') 'a planned surface with no OK line fails, by name'
    $swapped = @("  OK   01   main-window  'x' (1x1 at 0,0)", "  OK   09   plugins  'x' (1x1 at 0,0)")
    $wrongOne = Get-WalkVerdict -Planned $planEmpty.Walked -Output $swapped -ExitCode 0 -LeftOpen @() -LeftOut @()
    Assert-That (-not $wrongOne.Pass -and $wrongOne.Detail -like '*not opened: 03 preferences*' -and $wrongOne.Detail -like '*opened but not planned: 09 plugins*') 'the right count of the wrong surfaces fails'
    $oneMore = @($okLines[0], $okLines[1], "  OK   23   export-accounts  'x' (1x1 at 0,0)")
    $unplanned = Get-WalkVerdict -Planned $planEmpty.Walked -Output $oneMore -ExitCode 0 -LeftOpen @() -LeftOut $planEmpty.LeftOut
    Assert-That (-not $unplanned.Pass -and $unplanned.Detail -like '*opened but not planned: 23 export-accounts*') 'every planned surface plus one the profile leaves out fails'
    $doubled = @($okLines[0], $okLines[0], $okLines[1])
    Assert-That (-not (Get-WalkVerdict -Planned $planEmpty.Walked -Output $doubled -ExitCode 0 -LeftOpen @() -LeftOut @()).Pass) 'a surface reported twice fails'
    $withFail = @($okLines[0], $okLines[1], '  FAIL 03 preferences: left open after its close: ShellWindow')
    Assert-That (-not (Get-WalkVerdict -Planned $planEmpty.Walked -Output $withFail -ExitCode 0 -LeftOpen @() -LeftOut @()).Pass) 'a FAIL line fails the walk even with a zero exit'
    Assert-That (-not (Get-WalkVerdict -Planned @() -Output @() -ExitCode 0 -LeftOpen @() -LeftOut @()).Pass) 'a walk that planned nothing is not a pass'

    # The nine languages. The picker list is held to the manifest's list, the comparison is letter
    # for letter, and the verdict needs every language once, a restart that is not in English,
    # and words that can tell a language from a fallback to English.
    $langKeys = @($script:UiLanguageNames.Keys)
    Assert-That ($langKeys.Count -eq $script:ExpectedLanguages.Count) "the picker list and the manifest list are the same length ($($langKeys.Count) and $($script:ExpectedLanguages.Count))"
    foreach ($m in $script:ExpectedLanguages) {
        $pickerKey = if ($m -eq 'en-us') { 'en' } else { $m }
        Assert-That (@($langKeys | Where-Object { $_ -eq $pickerKey }).Count -eq 1) "the manifest language '$m' has a picker name"
    }
    Assert-That ($langKeys[-1] -ne 'en') 'the last language picked, which the restart must come up in, is not English'
    $probesFx = @([pscustomobject]@{ Label = 'the button'; Aid = 'B'; Key = 'K1' }, [pscustomobject]@{ Label = 'the title'; Aid = 'T'; Key = 'K2' })
    $deWords = @{ K1 = 'Einstellungen'; K2 = 'Info' }
    Assert-That (@(Compare-UiLanguageProbes -Probes $probesFx -Expected $deWords -Seen @{ K1 = 'Einstellungen'; K2 = 'Info' }).Count -eq 0) 'every control in its own words is no problem'
    $oneWrong = @(Compare-UiLanguageProbes -Probes $probesFx -Expected $deWords -Seen @{ K1 = 'Settings'; K2 = 'Info' })
    Assert-That ($oneWrong.Count -eq 1 -and $oneWrong[0] -like "*the button reads 'Settings', expected 'Einstellungen'*") 'a control still in English is named with both words'
    Assert-That (@(Compare-UiLanguageProbes -Probes $probesFx -Expected $deWords -Seen @{ K1 = 'einstellungen'; K2 = 'Info' }).Count -eq 1) 'the comparison is letter for letter, capitals included'
    Assert-That (@(Compare-UiLanguageProbes -Probes $probesFx -Expected $deWords -Seen @{ K1 = 'Einstellungen' }).Count -eq 1) 'a control that was not found is a problem'
    Assert-That (@(Compare-UiLanguageProbes -Probes $probesFx -Expected $deWords -Seen @{ K1 = 'Einstellungen'; K2 = $null }).Count -eq 1) 'a control read as nothing is a problem'
    $byCulture = @{ en = @{ K1 = 'Settings'; K2 = 'About' }; de = $deWords; id = @{ K1 = 'Pengaturan'; K2 = 'About' } }
    $blind = @(Get-UiLanguageBlindSpots -Probes $probesFx -ExpectedByCulture $byCulture)
    Assert-That ($blind.Count -eq 1 -and $blind[0] -like 'id:*the title*') "a word that is the same as English is a blind spot, by language and control ($($blind -join ' | '))"
    Assert-That (@(Get-UiLanguageBlindSpots -Probes $probesFx -ExpectedByCulture @{ de = $deWords }).Count -eq 1) 'no English words to compare against is itself a blind spot'
    $clean = { param($c) [pscustomobject]@{ Culture = $c; Problems = @() } }
    $wanted = @('en', 'de', 'ru')
    $all = @($wanted | ForEach-Object { & $clean $_ })
    $goodLang = Get-UiLanguagesVerdict -Wanted $wanted -Results $all -Restart (& $clean 'ru') -BlindSpots @() -ProbeCount 3 -Trouble @()
    Assert-That ($goodLang.Pass -and $goodLang.Detail -like '3 languages*9 of 9*first frame was in ru*') "three clean languages and a clean restart pass ($($goodLang.Detail))"
    Assert-That (-not (Get-UiLanguagesVerdict -Wanted $wanted -Results $all -Restart $null -BlindSpots @() -ProbeCount 3 -Trouble @()).Pass) 'no restart is not a pass'
    Assert-That (-not (Get-UiLanguagesVerdict -Wanted $wanted -Results $all -Restart (& $clean 'en') -BlindSpots @() -ProbeCount 3 -Trouble @()).Pass) 'a restart in English proves nothing and is not a pass'
    $badRestart = [pscustomobject]@{ Culture = 'ru'; Problems = @("the button reads 'Settings', expected 'X'") }
    Assert-That (-not (Get-UiLanguagesVerdict -Wanted $wanted -Results $all -Restart $badRestart -BlindSpots @() -ProbeCount 3 -Trouble @()).Pass) 'a restart that came up in other words fails'
    $twoLang = Get-UiLanguagesVerdict -Wanted $wanted -Results @($all[0], $all[1]) -Restart (& $clean 'ru') -BlindSpots @() -ProbeCount 3 -Trouble @()
    Assert-That (-not $twoLang.Pass -and $twoLang.Detail -like '*ru: not visited*') 'a language never visited fails, by name'
    Assert-That (-not (Get-UiLanguagesVerdict -Wanted $wanted -Results @($all[0], $all[1], $all[1]) -Restart (& $clean 'ru') -BlindSpots @() -ProbeCount 3 -Trouble @()).Pass) 'the right count with one language twice and one missing fails'
    Assert-That (-not (Get-UiLanguagesVerdict -Wanted $wanted -Results @($all[0], $all[1], $all[2], $all[2]) -Restart (& $clean 'ru') -BlindSpots @() -ProbeCount 3 -Trouble @()).Pass) 'every language and one of them twice fails'
    $oneBad = @($all[0], [pscustomobject]@{ Culture = 'de'; Problems = @("the button reads 'Settings', expected 'Einstellungen'") }, $all[2])
    $badLang = Get-UiLanguagesVerdict -Wanted $wanted -Results $oneBad -Restart (& $clean 'ru') -BlindSpots @() -ProbeCount 3 -Trouble @()
    Assert-That (-not $badLang.Pass -and $badLang.Detail -like "*de: the button reads 'Settings'*") 'a language in the wrong words fails, by name'
    Assert-That (-not (Get-UiLanguagesVerdict -Wanted $wanted -Results $all -Restart (& $clean 'ru') -BlindSpots @('id: same') -ProbeCount 3 -Trouble @()).Pass) 'a blind spot fails the check'
    Assert-That (-not (Get-UiLanguagesVerdict -Wanted $wanted -Results $all -Restart (& $clean 'ru') -BlindSpots @() -ProbeCount 3 -Trouble @('the picker page did not open')).Pass) 'trouble outside any one language fails the check'
    Assert-That (-not (Get-UiLanguagesVerdict -Wanted $wanted -Results $all -Restart (& $clean 'ru') -BlindSpots @() -ProbeCount 0 -Trouble @()).Pass) 'a sweep that read no control is not a pass'
    Assert-That (-not (Get-UiLanguagesVerdict -Wanted $wanted -Results @($all + (& $clean 'xx')) -Restart (& $clean 'ru') -BlindSpots @() -ProbeCount 3 -Trouble @()).Pass) 'a language visited that nobody wanted fails'
    # The words come from this tree's own resx: three keys in nine files, none the same as English.
    $resxDir = Join-Path (Split-Path $PSScriptRoot -Parent) 'src\ROROROblox.App\Properties'
    $realWords = @{}
    foreach ($c in $langKeys) { $realWords[$c] = Read-ResxStrings -Folder $resxDir -Culture $c -Keys @($script:UiLanguageProbes | ForEach-Object { $_.Key }) }
    Assert-That ($realWords['en']['MainWindow_Settings'] -ceq 'Settings') "the English resx is read ('$($realWords['en']['MainWindow_Settings'])')"
    Assert-That ($realWords['ru']['MainWindow_Settings'] -cne 'Settings' -and $realWords['ru']['MainWindow_Settings'].Length -gt 0) 'the Russian resx is read, and is not English'
    Assert-That (@(Get-UiLanguageBlindSpots -Probes $script:UiLanguageProbes -ExpectedByCulture $realWords).Count -eq 0) 'none of the three probed words is the same as English in any of the eight other languages'

    # ---- The leftover-clients dialog: what the smoke may press on it, and what it may never press.
    $lw = Get-LeftoverDialogWords -ResxFolder $resxDir
    Assert-That (@($lw.Titles) -ccontains 'Leftover Roblox processes' -and @($lw.Continue) -ccontains 'Continue') "the dialog's English title and its Continue button are read from the resx ('$(@($lw.Titles)[0])', '$(@($lw.Continue)[0])')"
    Assert-That (@($lw.Never) -ccontains 'Clean up + continue' -and @($lw.Never) -ccontains 'Clear strays') 'the two buttons that end Roblox clients are read from the resx'
    Assert-That (@($lw.Continue | Where-Object { @($lw.Never) -ccontains $_ }).Count -eq 0) 'in no language is Continue the same word as a button that ends clients'
    Assert-That (@($lw.Titles | Where-Object { $_ }).Count -ge 2 -and @($lw.Continue | Where-Object { $_ }).Count -ge 2) 'the words are read in more than one language'
    function New-Win { param([string]$Aid, [string]$Name, [bool]$Enabled = $true) return [pscustomobject]@{ Aid = $Aid; Name = $Name; Enabled = $Enabled } }
    $dialogWin = New-Win '' 'Leftover Roblox processes'
    Assert-That ((Get-LeftoverDialog -Windows @($dialogWin) -Titles $lw.Titles) -eq $dialogWin) 'the dialog alone, before the main window exists, is found'
    Assert-That ((Get-LeftoverDialog -Windows @((New-Win 'MainWindow' 'RoRoRo'), $dialogWin) -Titles $lw.Titles) -eq $dialogWin) 'the dialog beside the main window is found'
    Assert-That ($null -eq (Get-LeftoverDialog -Windows @((New-Win 'MainWindow' 'RoRoRo')) -Titles $lw.Titles)) 'the main window is not the dialog'
    Assert-That ($null -eq (Get-LeftoverDialog -Windows @((New-Win '' 'Stop every Roblox client?')) -Titles $lw.Titles)) 'another dialog is not the leftover dialog'
    Assert-That ($null -eq (Get-LeftoverDialog -Windows @((New-Win '' 'leftover roblox processes')) -Titles $lw.Titles)) 'a title in other capitals is not the dialog'
    Assert-That ($null -eq (Get-LeftoverDialog -Windows @((New-Win '' 'Leftover Roblox processes' $false)) -Titles $lw.Titles)) 'a disabled window (something sits on top of it) is not answered'
    Assert-That ($null -eq (Get-LeftoverDialog -Windows @((New-Win 'MainWindow' 'Leftover Roblox processes')) -Titles $lw.Titles)) 'a main window is never taken for the dialog, whatever its title'
    Assert-That ($null -eq (Get-LeftoverDialog -Windows @($dialogWin) -Titles @())) 'with no titles known nothing is the dialog'
    function New-Btn { param([string]$Name) return [pscustomobject]@{ Name = $Name } }
    $three = @((New-Btn 'Clear strays'), (New-Btn 'Clean up + continue'), (New-Btn 'Continue'), (New-Btn 'Close'))
    $pick = Select-ContinueButton -Buttons $three -ContinueNames $lw.Continue -NeverNames $lw.Never
    Assert-That ($pick -and $pick.Name -ceq 'Continue') 'of the three buttons, Continue is the one pressed'
    Assert-That ($null -eq (Select-ContinueButton -Buttons @((New-Btn 'Clear strays'), (New-Btn 'Clean up + continue'), (New-Btn 'Close')) -ContinueNames $lw.Continue -NeverNames $lw.Never)) 'with no Continue button nothing is pressed'
    Assert-That ($null -eq (Select-ContinueButton -Buttons @((New-Btn 'Continue'), (New-Btn 'Continue')) -ContinueNames $lw.Continue -NeverNames $lw.Never)) 'with two Continue buttons nothing is pressed'
    Assert-That ($null -eq (Select-ContinueButton -Buttons @((New-Btn 'continue')) -ContinueNames $lw.Continue -NeverNames $lw.Never)) 'a name in other capitals is not Continue'
    Assert-That ($null -eq (Select-ContinueButton -Buttons @((New-Btn 'Clean up + continue')) -ContinueNames @('Clean up + continue') -NeverNames $lw.Never)) 'a button that ends clients is never pressed, even if it were handed over as a Continue word'
    foreach ($c in $langKeys) {
        $w = Read-ResxStrings -Folder $resxDir -Culture $c -Keys @($script:LeftoverKeys.Values)
        $pick = Select-ContinueButton -Buttons @((New-Btn $w[$script:LeftoverKeys.ClearStrays]), (New-Btn $w[$script:LeftoverKeys.CleanUp]), (New-Btn $w[$script:LeftoverKeys.Continue])) -ContinueNames $lw.Continue -NeverNames $lw.Never
        Assert-That ($pick -and $pick.Name -ceq $w[$script:LeftoverKeys.Continue]) "in '$c' the button pressed is that language's Continue"
        Assert-That ($null -ne (Get-LeftoverDialog -Windows @((New-Win '' $w[$script:LeftoverKeys.Title])) -Titles $lw.Titles)) "in '$c' the dialog is found by its title"
    }
    Assert-That ((Get-LeftoverNote @()) -eq '') 'a run where the dialog never came up says nothing about it'
    Assert-That ((Get-LeftoverNote @('Leftover Roblox processes', 'Leftover Roblox processes')) -like "on 2 start(s)*('Leftover Roblox processes')*Continue button and nothing else") 'a run where it came up twice says so, once per title'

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

# The window census lives in scripts/smoke/uia-windows.ps1, dot-sourced at the top of the pure
# parts so the self-test can reach Get-RouteProfileSkip.

function Invoke-Walk {
    # Opens and closes every routed surface the profile allows, through the capture harness, and
    # says which ones. Whatever is still open when the harness returns is closed and reported.
    param([int]$ProcessId, [string]$RunProfile, [string]$Harness, [string]$RoutesPath)
    $plan = Get-WalkPlan -Routes (Get-Content -LiteralPath $RoutesPath -Raw | ConvertFrom-Json) -RunProfile $RunProfile
    $output = @(& pwsh -NoProfile -File $Harness -Verify -RoutesPath $RoutesPath -RunProfile $RunProfile 2>&1 | ForEach-Object { "$_" })
    $exit = $LASTEXITCODE
    $leftOpen = @(Close-ExtraWindows -ProcessId $ProcessId)
    return (Get-WalkVerdict -Planned $plan.Walked -Output $output -ExitCode $exit -LeftOpen $leftOpen -LeftOut $plan.LeftOut)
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
        verdict = $Verdict; reason = $Reason; at = (Get-Date).ToString('o'); lane = $script:Lane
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

function Start-NetworkWatch {
    # Two background threads. The catcher is the child's proxy: it reads the first line of each
    # request (never a header, so never a cookie), answers 502 and closes; nothing is forwarded.
    # The sampler lists the child's TCP connections and keeps any remote address that is not this
    # PC. Measured: a sample takes about half a second, and with no proxy it saw all four hosts a
    # start reaches, because the app's clients keep their connections open between requests.
    $state = [hashtable]::Synchronized(@{ Stop = $false; Port = 0; ProcessId = 0; Samples = 0
            Asked = [System.Collections.ArrayList]::Synchronized((New-Object System.Collections.ArrayList))
            Remote = [System.Collections.ArrayList]::Synchronized((New-Object System.Collections.ArrayList)) })
    $catcher = Start-ThreadJob -ArgumentList $state -ScriptBlock {
        param($state)
        $listener = [System.Net.Sockets.TcpListener]::new([System.Net.IPAddress]::Loopback, 0)
        $listener.Start(); $state.Port = $listener.LocalEndpoint.Port
        $reply = [Text.Encoding]::ASCII.GetBytes("HTTP/1.1 502 Bad Gateway`r`nConnection: close`r`nContent-Length: 0`r`n`r`n")
        try {
            while (-not $state.Stop) {
                if (-not $listener.Pending()) { Start-Sleep -Milliseconds 20; continue }
                $client = $listener.AcceptTcpClient()
                try {
                    $client.ReceiveTimeout = 2000
                    $stream = $client.GetStream()
                    $first = [string]([System.IO.StreamReader]::new($stream, [Text.Encoding]::ASCII)).ReadLine()
                    if ($first.Length -gt 200) { $first = $first.Substring(0, 200) }
                    [void]$state.Asked.Add($first)
                    $stream.Write($reply, 0, $reply.Length); $stream.Flush()
                }
                catch { [void]$state.Asked.Add('unreadable request') }
                finally { $client.Close() }
            }
        }
        finally { $listener.Stop() }
    }
    $sw = [Diagnostics.Stopwatch]::StartNew()
    while ($state.Port -eq 0 -and $sw.Elapsed.TotalSeconds -lt 5) { Start-Sleep -Milliseconds 20 }
    if ($state.Port -eq 0) { $state.Stop = $true; throw 'the catcher did not start listening within 5 s' }
    $sampler = Start-ThreadJob -ArgumentList $state -ScriptBlock {
        param($state)
        while (-not $state.Stop) {
            if ($state.ProcessId -ne 0) {
                $rows = @(Get-NetTCPConnection -OwningProcess $state.ProcessId -ErrorAction SilentlyContinue)
                $state.Samples++
                foreach ($row in $rows) {
                    if ([string]$row.State -in @('Listen', 'Bound')) { continue }
                    $address = [string]$row.RemoteAddress
                    if ($address -like '127.*' -or $address -eq '::1' -or $address -eq '0.0.0.0' -or $address -eq '::') { continue }
                    $key = "${address}:$($row.RemotePort)"
                    if (-not $state.Remote.Contains($key)) { [void]$state.Remote.Add($key) }
                }
            }
            Start-Sleep -Milliseconds 100
        }
    }
    return [pscustomobject]@{ State = $state; Jobs = @($catcher, $sampler) }
}

function Stop-NetworkWatch {
    param($Watch)
    if (-not $Watch) { return }
    $Watch.State.Stop = $true
    try { $null = Wait-Job -Job $Watch.Jobs -Timeout 8; Remove-Job -Job $Watch.Jobs -Force } catch { }
}

function Find-InProcess {
    # The first element with this automation id under any top-level element the process owns. A
    # menu and a dialog are each their own top-level element, so the main window is not enough.
    param([int]$ProcessId, [string]$AutomationId)
    $AE = [System.Windows.Automation.AutomationElement]
    $byPid = New-Object System.Windows.Automation.PropertyCondition($AE::ProcessIdProperty, $ProcessId)
    $byId = New-Object System.Windows.Automation.PropertyCondition($AE::AutomationIdProperty, $AutomationId)
    foreach ($top in @($AE::RootElement.FindAll([System.Windows.Automation.TreeScope]::Children, $byPid))) {
        $hit = $top.FindFirst([System.Windows.Automation.TreeScope]::Subtree, $byId)
        if ($hit) { return $hit }
    }
    return $null
}

function Get-MainWindowNames {
    # Every name a Text element under the main window carries: what the window says, as read
    # by a screen reader.
    param([int]$ProcessId)
    $main = Find-InProcess -ProcessId $ProcessId -AutomationId 'MainWindow'
    if (-not $main) { return @() }
    $isText = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty, [System.Windows.Automation.ControlType]::Text)
    $names = New-Object System.Collections.Generic.List[string]
    foreach ($e in @($main.FindAll([System.Windows.Automation.TreeScope]::Descendants, $isText))) {
        try { $n = [string]$e.Current.Name; if ($n) { $names.Add($n) } } catch { }
    }
    return $names.ToArray()
}

function Read-AboutVersion {
    # Opens About from the Tools menu, reads the version it shows, and closes it by its own close.
    # Returns the text, or '' with the step that failed in $script:AboutFailure.
    param([int]$ProcessId)
    $script:AboutFailure = ''
    $tools = Find-InProcess -ProcessId $ProcessId -AutomationId 'ToolbarTools'
    if (-not $tools) { $script:AboutFailure = 'no Tools button'; return '' }
    $tools.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Expand()
    $about = $null
    for ($i = 0; $i -lt 15 -and -not $about; $i++) { Start-Sleep -Milliseconds 200; $about = Find-InProcess -ProcessId $ProcessId -AutomationId 'ToolsAbout' }
    if (-not $about) { $script:AboutFailure = 'no About entry in the Tools menu'; return '' }
    $about.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
    $text = $null
    for ($i = 0; $i -lt 25 -and -not $text; $i++) { Start-Sleep -Milliseconds 200; $text = Find-InProcess -ProcessId $ProcessId -AutomationId 'VersionText' }
    $value = if ($text) { [string]$text.Current.Name } else { $script:AboutFailure = 'the About page opened no element with the id VersionText'; '' }
    [void](Close-ExtraWindows -ProcessId $ProcessId)
    return $value
}

function Read-PluginUpdateSurfaces {
    # Reads the header button, then opens the Plugins page (by the button when it is there, by the Tools
    # menu when it is not, so the row is judged on its own) and looks for the row label. Closes what it
    # opened. Read-only on the app: it invokes only the button and the menu entry a person would use.
    param([int]$ProcessId, [string]$RowLabel)
    $AE = [System.Windows.Automation.AutomationElement]
    $seen = [pscustomobject]@{ ButtonFound = $false; ButtonOnScreen = $false; ButtonName = ''; RowFound = $false; Failure = '' }
    $button = $null
    for ($i = 0; $i -lt 75 -and -not $button; $i++) { $button = Find-InProcess -ProcessId $ProcessId -AutomationId 'ToolbarPluginUpdate'; if (-not $button) { Start-Sleep -Milliseconds 200 } }
    if ($button) {
        $seen.ButtonFound = $true
        $seen.ButtonName = [string]$button.Current.Name
        $seen.ButtonOnScreen = -not $button.Current.IsOffscreen
        try { $button.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke() }
        catch { $seen.Failure = "the header button could not be invoked: $($_.Exception.Message)"; return $seen }
    }
    else {
        $tools = Find-InProcess -ProcessId $ProcessId -AutomationId 'ToolbarTools'
        if (-not $tools) { $seen.Failure = 'no Tools button to open the Plugins page by'; return $seen }
        $tools.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Expand()
        $entry = $null
        for ($i = 0; $i -lt 15 -and -not $entry; $i++) { Start-Sleep -Milliseconds 200; $entry = Find-InProcess -ProcessId $ProcessId -AutomationId 'ToolsPlugins' }
        if (-not $entry) { $seen.Failure = 'no Plugins entry in the Tools menu'; return $seen }
        $entry.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
    }
    $isText = New-Object System.Windows.Automation.PropertyCondition($AE::ControlTypeProperty, [System.Windows.Automation.ControlType]::Text)
    $byPid = New-Object System.Windows.Automation.PropertyCondition($AE::ProcessIdProperty, $ProcessId)
    for ($i = 0; $i -lt 125 -and -not $seen.RowFound; $i++) {
        Start-Sleep -Milliseconds 200
        foreach ($top in @($AE::RootElement.FindAll([System.Windows.Automation.TreeScope]::Children, $byPid))) {
            foreach ($e in @($top.FindAll([System.Windows.Automation.TreeScope]::Descendants, $isText))) {
                try { if ([string]$e.Current.Name -ceq $RowLabel) { $seen.RowFound = $true; break } } catch { }
            }
            if ($seen.RowFound) { break }
        }
    }
    [void](Close-ExtraWindows -ProcessId $ProcessId)
    return $seen
}

function Invoke-Seeder {
    # Builds (if needed) and runs tools/SmokeSeed from this tree against an empty folder.
    param([string]$Project, [string]$Folder)
    $out = @(& dotnet run --project $Project -c Release -- $Folder 2>&1 | ForEach-Object { "$_" })
    return [pscustomobject]@{ ExitCode = $LASTEXITCODE; LastLine = [string](@($out | Where-Object { $_ }) | Select-Object -Last 1) }
}

function Start-TestInstance {
    param([string]$Exe, [string]$DataDir, [string]$ProxyUrl)
    $psi = New-Object System.Diagnostics.ProcessStartInfo
    $psi.FileName = $Exe
    $psi.WorkingDirectory = Split-Path $Exe -Parent
    $psi.UseShellExecute = $false
    $psi.RedirectStandardOutput = $true      # the app writes host start-up lines to stdout (measured)
    $psi.RedirectStandardError = $true
    $psi.EnvironmentVariables['RORORO_DATA_DIR'] = $DataDir     # on the child only
    if ($ProxyUrl) {
        # .NET's default proxy reads these before the Windows settings (measured on these bytes).
        foreach ($name in @('HTTP_PROXY', 'HTTPS_PROXY', 'ALL_PROXY')) { $psi.EnvironmentVariables[$name] = $ProxyUrl }
        $psi.EnvironmentVariables.Remove('NO_PROXY')
    }
    $p = [System.Diagnostics.Process]::Start($psi)
    $p.BeginOutputReadLine(); $p.BeginErrorReadLine()
    return $p
}

# Set once the run knows where the resx is; what the dialog was called each time it was answered.
$script:LeftoverWords = $null
$script:LeftoverAnswers = New-Object System.Collections.Generic.List[string]

function Invoke-LeftoverContinue {
    # Presses Continue on the leftover-clients dialog, if that is what is open. Until 2026-12-11
    # nothing did: the rule was written down and the first start beside a real game window
    # waited fifteen seconds for a main window that sat behind this dialog. Returns $true when
    # the button was pressed.
    param([int]$ProcessId)
    if (-not $script:LeftoverWords) { return $false }
    $dialog = Get-LeftoverDialog -Windows @(Get-AppWindowCensus -ProcessId $ProcessId) -Titles $script:LeftoverWords.Titles
    if (-not $dialog) { return $false }
    try {
        $AE = [System.Windows.Automation.AutomationElement]
        $isButton = New-Object System.Windows.Automation.PropertyCondition($AE::ControlTypeProperty, [System.Windows.Automation.ControlType]::Button)
        $buttons = @($dialog.Element.FindAll([System.Windows.Automation.TreeScope]::Descendants, $isButton) | ForEach-Object { [pscustomobject]@{ Name = [string]$_.Current.Name; Element = $_ } })
        $continue = Select-ContinueButton -Buttons $buttons -ContinueNames $script:LeftoverWords.Continue -NeverNames $script:LeftoverWords.Never
        if (-not $continue) { return $false }
        $continue.Element.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
    }
    catch { return $false }
    $script:LeftoverAnswers.Add([string]$dialog.Name)
    Start-Sleep -Milliseconds 500
    return $true
}

function Wait-ForMainWindow {
    param($Process, [int]$TimeoutSeconds)
    $sw = [Diagnostics.Stopwatch]::StartNew()
    while ($sw.Elapsed.TotalSeconds -lt $TimeoutSeconds) {
        if ($Process.HasExited) { return -1 }
        if (@(@(Get-AppWindowCensus -ProcessId $Process.Id) | Where-Object { $_.Aid -eq 'MainWindow' }).Count -gt 0) { return $sw.Elapsed.TotalSeconds }
        # Beside Roblox clients this RoRoRo did not start, a dialog comes first. Continue, only.
        [void](Invoke-LeftoverContinue -ProcessId $Process.Id)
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
if ($ExpectedCommit -and $ExpectedCommit -notmatch '^[0-9a-f]{7,40}$') { throw "-ExpectedCommit '$ExpectedCommit' is not a commit hash" }
$wantInstalled = [bool]($Installed -or $InstalledOnly)
$script:Lane = Get-Lane -Installed ([bool]$Installed) -InstalledOnly ([bool]$InstalledOnly) -UserName ([string]$env:USERNAME) `
    -OnRunner $(if ($env:GITHUB_ACTIONS -eq 'true') { "$env:RUNNER_OS $env:RUNNER_ARCH" } else { '' })
$three = ConvertTo-ThreePart $Version
$facts = [ordered]@{}

Write-Host "Smoke: $Package"

# ---- Preflight. Read-only. Any miss is exit 2: could not run.
$cannot = $null
if (-not (Test-Path -LiteralPath $Package)) { $cannot = "package not found: $Package" }
$makeappx = $null
$signer = $null
if (-not $cannot -and $wantInstalled) {
    try { $signer = Get-PackageSigner -Path (Resolve-Path -LiteralPath $Package).Path } catch { $cannot = "the package's signature could not be read: $($_.Exception.Message)" }
}
if (-not $cannot) {
    $kits = Join-Path ${env:ProgramFiles(x86)} 'Windows Kits\10\bin'
    if (Test-Path $kits) {
        $makeappx = Get-ChildItem $kits -Directory | Where-Object { $_.Name -match '^10\.' } | Sort-Object Name -Descending |
            ForEach-Object { Join-Path $_.FullName 'x64\makeappx.exe' } | Where-Object { Test-Path $_ } | Select-Object -First 1
    }
    # The installed pass alone, on a signed package, needs no SDK: the package is installed as it is.
    if (-not $makeappx -and -not ($InstalledOnly -and $signer -and $signer.Signed)) { $cannot = 'makeappx.exe not found (Windows SDK)' }
}
$harness = Join-Path $PSScriptRoot 'capture-ui.ps1'
$routesPath = Join-Path $repoRoot 'docs\ui-routes.json'
$allowPath = Join-Path $PSScriptRoot 'smoke\log-allowlist.json'
$seederProject = Join-Path $repoRoot 'tools\SmokeSeed\SmokeSeed.csproj'
$resxFolder = Join-Path $repoRoot 'src\ROROROblox.App\Properties'
# The leftover-clients dialog's words. Without a resx (a kit with no clone) the dialog cannot be
# told apart and is not answered: a start beside Roblox clients then fails as "no main window".
if (Test-Path -LiteralPath (Join-Path $resxFolder 'Strings.resx')) { try { $script:LeftoverWords = Get-LeftoverDialogWords -ResxFolder $resxFolder } catch { } }
$neededFiles = @($harness, $routesPath, $allowPath)
$runsSeeded = -not $EmptyProfileOnly -and -not $InstalledOnly
if ($runsSeeded) { $neededFiles += $seederProject; $neededFiles += (Join-Path $resxFolder 'Strings.resx') }
foreach ($needed in $neededFiles) { if (-not $cannot -and -not (Test-Path -LiteralPath $needed)) { $cannot = "missing: $needed" } }
if (-not $cannot -and $runsSeeded -and -not (Get-Command dotnet -ErrorAction SilentlyContinue)) { $cannot = 'dotnet is not on the path; the seeded pass builds tools/SmokeSeed with it' }
if (-not $cannot) {
    $running = @(Get-Process -Name $script:ProcessName -ErrorAction SilentlyContinue)
    if ($running.Count -gt 0) { $cannot = "RoRoRo is open (pid $(@($running | ForEach-Object { $_.Id }) -join ', ')). Close it and the smoke runs. Nothing was started and nothing was closed." }
}
# The installed pass: is this a machine it may run on, and what would it have to change?
$installPlan = $null
if (-not $cannot -and $wantInstalled) {
    try {
        $installPlan = Get-InstallPlan -Signed $signer.Signed -SignerTrusted (Test-SignerTrusted $signer) -TrustSigner ([bool]$TrustSigner) `
            -DeveloperMode ((Get-DeveloperModeValue) -eq 1) -IsAdmin (Test-IsAdmin) -HasPayload ([bool]$makeappx) `
            -InstalledPackages @(Get-RoRoRoPackages | ForEach-Object { [string]$_.PackageFullName }) `
            -RealDataExists (Test-Path -LiteralPath (Join-Path $env:LOCALAPPDATA 'ROROROblox'))
        if ($installPlan.Cannot) { $cannot = "the installed pass cannot run here: $($installPlan.Cannot)" }
    }
    catch { $cannot = "the installed pass cannot run here: $($_.Exception.Message)" }
}
if ($cannot) {
    Write-Host "COULD NOT RUN: $cannot" -ForegroundColor Yellow
    if (Test-Path -LiteralPath $Package) { $facts.packageFile = Split-Path $Package -Leaf }
    Write-Report -Verdict 'could-not-run' -Reason $cannot -Facts $facts
    exit 2
}

Initialize-UiaWindows
$allowPatterns = @((Get-Content -LiteralPath $allowPath -Raw | ConvertFrom-Json).warnings | ForEach-Object { [string]$_.pattern })
$packageItem = Get-Item -LiteralPath $Package
$facts.packageFile = $packageItem.Name
$facts.packageSha256 = (Get-FileHash -LiteralPath $packageItem.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
$facts.packageBytes = $packageItem.Length

$work = Join-Path ([IO.Path]::GetTempPath()) ("rororo-smoke-" + [Guid]::NewGuid().ToString('N').Substring(0, 12))
$payload = Join-Path $work 'payload'
$dataDir = Join-Path $work 'data-first-run'
$dataSeeded = Join-Path $work 'data-seeded'
$watch = $null
$passBReached = $false
$installedReached = $false
$languagesRan = $false
New-Item -ItemType Directory -Path $dataDir -Force | Out-Null
$started = New-Object System.Collections.Generic.List[object]

try {
    # ---- The bytes.
    if ($makeappx) {
        & $makeappx unpack /p $packageItem.FullName /d $payload /o | Out-Null
        if ($LASTEXITCODE -ne 0) { throw "makeappx unpack failed ($LASTEXITCODE)" }
    }
    else {
        # No SDK here (the installed pass alone, on a signed package). The two files the stamp
        # checks read are taken straight out of the package, which is a zip.
        Expand-PackageEntries -Package $packageItem.FullName -Names @('AppxManifest.xml', 'ROROROblox.App.exe') -Folder $payload
    }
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
    if ($ExpectedCommit) { $tagCommit = $ExpectedCommit; $Tag = 'the commit this run was given' }
    else { try { $tagCommit = [string](& git -C $repoRoot rev-parse --verify --quiet "$Tag^{commit}" 2>$null) } catch { } }
    $stampVerdict = Get-StampVerdict -Stamped $stamped -RefCommit $tagCommit -RefName $Tag -ProductVersion ([string]$vi.ProductVersion) -Require:$RequireTagCommit
    Add-Check 'Stamped commit' $stampVerdict.Status $stampVerdict.Detail

    # ---- The real state, before.
    $realData = Join-Path $env:LOCALAPPDATA 'ROROROblox'
    $robloxLocal = Join-Path $env:LOCALAPPDATA 'Roblox\LocalStorage'
    $beforeData = @(Get-FolderRows $realData)
    $beforeReg = @(Get-RegistryRows)
    $beforeLocal = @(Get-FolderRows $robloxLocal)
    $beforeClients = @(Get-RobloxClients)
    $facts.robloxClientsBefore = "$(@($beforeClients).Count) ($(@(@($beforeClients) | Where-Object { $_.HasWindow }).Count) with a window)"

    # Passes A and B, held in a block so -InstalledOnly can leave them out. The body keeps the
    # indentation it had: scripts/smoke/breaks.ps1 finds its lines by their exact text.
    $unpackedPasses = {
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
    # counts when the main window stood alone before the walk, after each surface's own close,
    # and after the walk. The route file says which routes need a profile with accounts.
    if (Test-MainWindowAlone -ProcessId $p1.Id) {
        $walkA = Invoke-Walk -ProcessId $p1.Id -RunProfile 'empty' -Harness $harness -RoutesPath $routesPath
        Add-Check 'Walk' $(if ($walkA.Pass) { 'pass' } else { 'fail' }) $walkA.Detail
    }
    else { Add-Check 'Walk' 'fail' "not walked: the main window did not stand alone ($(Format-Census @(Get-AppWindowCensus -ProcessId $p1.Id)))" }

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

    # ---- Pass B: a seeded profile, the network cut.
    if (-not $EmptyProfileOnly) {
        New-Item -ItemType Directory -Path $dataSeeded -Force | Out-Null
        $seedRun = Invoke-Seeder -Project $seederProject -Folder $dataSeeded
        $passBReached = $true
        if ($seedRun.ExitCode -ne 0) { Add-Check 'Seeded profile' 'fail' "tools/SmokeSeed exit $($seedRun.ExitCode): $($seedRun.LastLine)"; throw 'stop' }
        Add-Check 'Seeded profile' 'pass' ($seedRun.LastLine.Replace($dataSeeded, 'a new test folder'))

        $watch = Start-NetworkWatch
        $pB = Start-TestInstance -Exe $exe -DataDir $dataSeeded -ProxyUrl "http://127.0.0.1:$($watch.State.Port)"
        $watch.State.ProcessId = $pB.Id
        $started.Add($pB)
        $windowAt = Get-Date
        $secsB = Wait-ForMainWindow -Process $pB -TimeoutSeconds $script:StartTimeoutSeconds
        if ($secsB -lt 0) {
            Add-Check 'Seeded start' 'fail' $(if ($pB.HasExited) { "the process exited with code $($pB.ExitCode)" } else { "no main window in $script:StartTimeoutSeconds s" })
            throw 'stop'
        }
        $mainB = @(@(Get-AppWindowCensus -ProcessId $pB.Id) | Where-Object { $_.Aid -eq 'MainWindow' })[0]
        $warnB = Wait-ForLogMessage -DataDir $dataSeeded -Pattern '^RORORO_DATA_DIR is in use: ' -TimeoutSeconds 10
        if (-not ($mainB.Name -like '*`[test data`]*' -and $warnB -and $warnB.Message.Contains($dataSeeded))) {
            Add-Check 'Seeded start' 'fail' "title '$($mainB.Name)'; warning naming the seeded folder: $([bool]$warnB). Stopping: this run may be on real data."
            throw 'stop'
        }
        $mutexB = Wait-ForLogMessage -DataDir $dataSeeded -Pattern '^Startup mutex: ' -TimeoutSeconds 25
        Start-Sleep -Seconds 3
        if ($mutexB -and (Test-MainWindowAlone -ProcessId $pB.Id)) { Add-Check 'Seeded start' 'pass' ("main window in {0:n1} s in test-data mode; no Welcome on a profile that has seen it" -f $secsB) }
        else { Add-Check 'Seeded start' 'fail' "startup finished: $([bool]$mutexB); windows: $(Format-Census @(Get-AppWindowCensus -ProcessId $pB.Id))" }
        [void](Close-ExtraWindows -ProcessId $pB.Id)

        # The vault these bytes read back: five rows, the rename, the note, the saved game.
        $missing = @(Get-MissingNames -Expected $script:SeededNames -Seen @(Get-MainWindowNames -ProcessId $pB.Id))
        if ($missing.Count -eq 0) { Add-Check 'Seeded rows' 'pass' "the main window shows all $($script:SeededNames.Count) seeded names: $($script:SeededNames -join ', ')" }
        else { Add-Check 'Seeded rows' 'fail' "not on the main window: $($missing -join ', ')" }

        # The version the app tells its user.
        $aboutText = Read-AboutVersion -ProcessId $pB.Id
        if ($aboutText -eq "v$three") { Add-Check 'About page version' 'pass' $aboutText }
        else { Add-Check 'About page version' 'fail' "About shows '$aboutText', expected 'v$three'. $script:AboutFailure" }

        # The 1.45 plugin update notice: the seeded plugin has a stored check that says newer, so the header
        # button must show and the Plugins row must carry the update label. The words come from this tree's
        # resx, the way the nine-languages check gets its own.
        $pluginWords = Read-ResxStrings -Folder $resxFolder -Culture 'en' -Keys @('MainWindow_PluginUpdate_one', 'Plugin_UpdateAvailable')
        $pluginRowLabel = [string]::Format($pluginWords['Plugin_UpdateAvailable'], $script:SeededPluginVersions[0], $script:SeededPluginVersions[1])
        $pluginSeen = Read-PluginUpdateSurfaces -ProcessId $pB.Id -RowLabel $pluginRowLabel
        $pluginVerdict = Get-PluginUpdateVerdict -Seen $pluginSeen -ExpectedButton $pluginWords['MainWindow_PluginUpdate_one'] -ExpectedRow $pluginRowLabel
        Add-Check 'Plugin update notice' $(if ($pluginVerdict.Pass) { 'pass' } else { 'fail' }) $pluginVerdict.Detail

        # Every routed surface, on a profile that has accounts.
        if (Test-MainWindowAlone -ProcessId $pB.Id) {
            $walkB = Invoke-Walk -ProcessId $pB.Id -RunProfile 'accounts' -Harness $harness -RoutesPath $routesPath
            Add-Check 'Seeded walk' $(if ($walkB.Pass) { 'pass' } else { 'fail' }) $walkB.Detail
        }
        else { Add-Check 'Seeded walk' 'fail' "not walked: the main window did not stand alone ($(Format-Census @(Get-AppWindowCensus -ProcessId $pB.Id)))" }

        # Nine languages through the app's own picker, each proved by its own words on three
        # controls. The words come from the culture's resx in this tree. The last one picked
        # stays in force: the restart below must come up in it.
        $langOrder = @($script:UiLanguageNames.Keys)
        $langResults = New-Object System.Collections.Generic.List[object]
        $langTrouble = New-Object System.Collections.Generic.List[string]
        $langBlind = @(); $langWords = @{}
        try {
            $probeKeys = @($script:UiLanguageProbes | ForEach-Object { $_.Key })
            foreach ($c in $langOrder) { $langWords[$c] = Read-ResxStrings -Folder $resxFolder -Culture $c -Keys $probeKeys }
            $langBlind = @(Get-UiLanguageBlindSpots -Probes $script:UiLanguageProbes -ExpectedByCulture $langWords)
            Open-UiLanguagePage -ProcessId $pB.Id
            foreach ($c in $langOrder) {
                $found = @()
                try {
                    Select-UiLanguage -ProcessId $pB.Id -Culture $c
                    $found = @(Wait-UiLanguageProbes -ProcessId $pB.Id -Probes $script:UiLanguageProbes -Expected $langWords[$c])
                }
                catch { $found = @($_.Exception.Message) }
                $langResults.Add([pscustomobject]@{ Culture = $c; Problems = $found })
            }
        }
        catch { $langTrouble.Add("the sweep stopped: $($_.Exception.Message)") }
        [void](Close-ExtraWindows -ProcessId $pB.Id)
        if (-not (Test-MainWindowAlone -ProcessId $pB.Id)) { $langTrouble.Add("after the sweep the main window did not stand alone ($(Format-Census @(Get-AppWindowCensus -ProcessId $pB.Id)))") }

        # The feeds read 30 s after the window is first shown; stay up long enough to hear them.
        $remaining = 40 - ((Get-Date) - $windowAt).TotalSeconds
        if ($remaining -gt 0) { Start-Sleep -Seconds ([int][Math]::Ceiling($remaining)) }

        $exitB = Stop-TestInstance -Process $pB
        if ($exitB -ge 0 -and $pB.ExitCode -eq 0) { Add-Check 'Seeded exit' 'pass' ("exit code 0 in {0:n1} s" -f $exitB) }
        else { Add-Check 'Seeded exit' 'fail' "exit code $(if ($pB.HasExited) { $pB.ExitCode } else { 'none: still running' })" }

        # Closed and started again, still behind the cut: the first frame must be in the last
        # language picked. That is the saved setting applied at startup, a different path from
        # the live switch above, and it proves the pick was saved.
        $langRestart = $null
        $restartCulture = $langOrder[-1]
        if ($exitB -ge 0 -and $langWords.ContainsKey($restartCulture)) {
            $entriesBefore = @(Get-LogMessages -Lines @(Get-LogLines -DataDir $dataSeeded)).Count
            $pC = Start-TestInstance -Exe $exe -DataDir $dataSeeded -ProxyUrl "http://127.0.0.1:$($watch.State.Port)"
            $watch.State.ProcessId = $pC.Id
            $started.Add($pC)
            $restartProblems = New-Object System.Collections.Generic.List[string]
            if ((Wait-ForMainWindow -Process $pC -TimeoutSeconds $script:StartTimeoutSeconds) -lt 0) {
                $restartProblems.Add($(if ($pC.HasExited) { "the process exited with code $($pC.ExitCode)" } else { "no main window in $script:StartTimeoutSeconds s" }))
            }
            else {
                try {
                    $buttonProbe = @($script:UiLanguageProbes | Where-Object { $_.Aid -eq 'ToolbarSettings' })
                    $button = Wait-UiaById -ProcessId $pC.Id -AutomationId 'ToolbarSettings' -TimeoutMs 8000
                    $firstFrame = @{ ($buttonProbe[0].Key) = $(if ($button) { [string]$button.Current.Name } else { $null }) }
                    foreach ($x in @(Compare-UiLanguageProbes -Probes $buttonProbe -Expected $langWords[$restartCulture] -Seen $firstFrame)) { $restartProblems.Add("on the first frame, $x") }
                    [void](Wait-ForLogMessage -DataDir $dataSeeded -Pattern '^Startup mutex: ' -TimeoutSeconds 25 -SkipEntries $entriesBefore)
                    Start-Sleep -Seconds 2
                    [void](Close-ExtraWindows -ProcessId $pC.Id)
                    Open-UiLanguagePage -ProcessId $pC.Id
                    foreach ($x in @(Wait-UiLanguageProbes -ProcessId $pC.Id -Probes $script:UiLanguageProbes -Expected $langWords[$restartCulture] -TimeoutMs 4000)) { $restartProblems.Add($x) }
                }
                catch { $restartProblems.Add($_.Exception.Message) }
                [void](Close-ExtraWindows -ProcessId $pC.Id)
                $exitC = Stop-TestInstance -Process $pC
                if (-not ($exitC -ge 0 -and $pC.ExitCode -eq 0)) { $restartProblems.Add("it did not close cleanly (exit code $(if ($pC.HasExited) { $pC.ExitCode } else { 'none: still running' }))") }
            }
            $langRestart = [pscustomobject]@{ Culture = $restartCulture; Problems = $restartProblems.ToArray() }
        }
        $langVerdict = Get-UiLanguagesVerdict -Wanted $langOrder -Results $langResults.ToArray() -Restart $langRestart -BlindSpots $langBlind -ProbeCount $script:UiLanguageProbes.Count -Trouble $langTrouble.ToArray()
        Add-Check 'Nine languages' $(if ($langVerdict.Pass) { 'pass' } else { 'fail' }) $langVerdict.Detail
        $languagesRan = $true

        Stop-NetworkWatch -Watch $watch
        $cut = Get-NetworkCutVerdict -Asked @($watch.State.Asked.ToArray()) -Remote @($watch.State.Remote.ToArray()) -MutexMessage $(if ($mutexB) { $mutexB.Message } else { '' }) -Samples $watch.State.Samples
        $facts.hostsAskedBehindTheCut = ($cut.Hosts -join ', ')
        if ($cut.Failures.Count -eq 0) { Add-Check 'Network cut' 'pass' $cut.Summary } else { Add-Check 'Network cut' 'fail' ($cut.Failures -join '; ') }
        $watch = $null

        $linesB = @(Get-LogLines -DataDir $dataSeeded)
        if ($linesB.Count -eq 0) { Add-Check 'Seeded log' 'fail' 'the seeded run wrote no log' }
        else {
            $foundB = @(Get-LogFindings -Lines $linesB -AllowPatterns $allowPatterns)
            if ($foundB.Count -eq 0) { Add-Check 'Seeded log' 'pass' "$(@(Get-LogMessages -Lines $linesB).Count) entries, no error, no unlisted warning, with every network read refused" }
            else { Add-Check 'Seeded log' 'fail' ("$($foundB.Count) finding(s): " + (($foundB | Select-Object -First 5) -join ' / ')) }
        }
    }
    }
    if (-not $InstalledOnly) { . $unpackedPasses }

    # ---- The installed pass: the package installed, started by its identity, removed.
    if ($wantInstalled) {
        $installedReached = $true
        Invoke-InstalledPass -Plan $installPlan -PackagePath $packageItem.FullName -Payload $payload -Manifest $manifest -Version $Version -ThreePart $three `
            -Signer $signer -Harness $harness -RoutesPath $routesPath -AllowPatterns $allowPatterns -Started $started -KeepLogsIn (Join-Path $work 'data-installed')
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
    $leftoverNote = Get-LeftoverNote @($script:LeftoverAnswers)
    if ($leftoverNote) { Add-Check 'Leftover clients dialog' 'note' $leftoverNote }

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
    Stop-NetworkWatch -Watch $watch
    # Whatever the installed pass left: the package, developer mode, the signer's trust. Before
    # the work folder goes, because a registered package runs from it.
    if ($wantInstalled) {
        try { foreach ($n in @(Undo-InstalledPass)) { Add-Check 'Clean-up' 'fail' "after the installed pass, not put back: $n" } }
        catch { Add-Check 'Clean-up' 'fail' "the installed pass could not be undone: $($_.Exception.Message)" }
    }
    if (-not $KeepWork) { try { Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue } catch { } }
    else { Write-Host "work folder kept: $work" }
}

# What this version does not run, said every time.
if ($InstalledOnly) {
    Add-Check 'Empty profile, network on (pass A)' 'not-run' 'left out by -InstalledOnly: the unpacked payload was not started'
    Add-Check 'Seeded profile, network cut (pass B)' 'not-run' 'left out by -InstalledOnly: rows, the About version, the export window and every surface that needs accounts'
}
elseif ($EmptyProfileOnly) { Add-Check 'Seeded profile, network cut (pass B)' 'not-run' 'left out by -EmptyProfileOnly: rows, the About version, the export window and every surface that needs accounts' }
elseif (-not $passBReached) { Add-Check 'Seeded profile, network cut (pass B)' 'not-run' 'not reached: the run stopped before it' }
if (-not $languagesRan) { Add-Check 'Nine languages' 'not-run' 'it runs in the seeded pass, which this run left out or did not reach' }
if (-not $wantInstalled) { Add-Check 'Installed package' 'not-run' 'this lane runs the unpacked payload: package identity, protocol and startup-task registration are not exercised' }
elseif (-not $installedReached) { Add-Check 'Installed package' 'not-run' 'not reached: the run stopped before the installed pass' }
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
