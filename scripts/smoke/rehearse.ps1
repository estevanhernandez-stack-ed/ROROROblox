#Requires -Version 7.0
<#
.SYNOPSIS
    Rehearses a release's new surface on an installed package, on an isolated machine: a row
    that only a real Roblox event produces is brought up with a stand-in client and a client
    log cut from a fixture, and read back through UI Automation.

.DESCRIPTION
    Some of what a release adds shows only after something happens in a real Roblox client
    (1.44's row for a human check is the first). No smoke of a fresh or seeded profile reaches
    it. This does, with no test code in the product:

      1. The signed package is installed and its data folder is filled with the smoke's
         made-up profile (tools/SmokeSeed).
      2. A stand-in process named as a Roblox client opens a window titled as RoRoRo titles an
         account's window. It is compiled here, from scripts/smoke/standin/StandIn.cs.
      3. RoRoRo is started by its identity. Its leftover-clients dialog is answered with
         Continue and nothing else is pressed. Its startup scan attaches to the stand-in.
      4. A client log is written into this machine's own Roblox log folder: lines cut from a
         fixture, their times moved to now, their join lines naming the made-up account.
      5. The account's row is read. Each step of the rehearsal file writes more of the fixture
         and says what the row must then show. A control writes the log up to just before
         the event and wants the row to say nothing.

    A rehearsal file (scripts/smoke/rehearsals/*.json) names the fixture, the account, the
    steps and the control. Each release adds one for its own surface, or its packet says why
    it has none.

    WHERE IT RUNS. Only on a machine that is thrown away: Windows Sandbox, through
    scripts/smoke/sandbox-lane.ps1 -Rehearsal. It refuses (exit 2, nothing changed) where
      - Roblox has a folder (the log folder there is the real one, and RoRoRo would treat the
        stand-in as a real client beside real ones),
      - RoRoRo has a package or a data folder,
      - a Roblox client or a RoRoRo is running, or
      - the machine has a way out to a network: the made-up profile carries made-up cookies,
        and a seeded profile is never started where they could be sent to Roblox.
    So it never runs on the owner's PC, and not on a GitHub runner either.

    A rehearsal is not the event. A real human check read against the release is still owed
    by whoever meets one.

    Exit 0  every rehearsal showed what its file says.
    Exit 1  a row did not. The report says what it showed and what RoRoRo logged.
    Exit 2  could not run. Never a pass.

.EXAMPLE
    pwsh scripts/smoke/sandbox-lane.ps1 -Package dist/RORORO-Sideload-x64-1.44.0.0.msix -Version 1.44.0.0 -Rehearsal scripts/smoke/rehearsals/1.44-human-check.json
#>
[CmdletBinding()]
param(
    [string]$Package,
    [string[]]$Rehearsal,
    # The folder the rehearsal files' fixture paths are relative to. Default: the repo root.
    [string]$FixtureRoot,
    # tools/SmokeSeed published with its own runtime.
    [string]$SeederExe,
    [string]$StandInSource,
    [string]$OutDir,
    [int]$ReadTimeoutSeconds = 90,
    [switch]$SelfTest
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$script:ExpectedIdentity = '626LabsLLC.RoRoRoBlox'
$script:ProcessName = 'ROROROblox.App'
$script:ClientProcessName = 'RobloxPlayerBeta'
$script:SilentWatchSeconds = 45      # longer than one of RoRoRo's reads of a client log (30 s)
. (Join-Path $PSScriptRoot 'installed.ps1')
. (Join-Path $PSScriptRoot 'uia-windows.ps1')

#region Pure parts (covered by -SelfTest)

function Get-RehearsalProblems {
    # What is wrong with a rehearsal file, as sentences; none when it can be run.
    param($File, [int]$FixtureLines)
    $problems = New-Object System.Collections.Generic.List[string]
    $has = { param($o, [string]$n) $null -ne $o -and $o.PSObject.Properties.Name -contains $n }
    foreach ($field in 'name', 'fixture', 'account', 'userId', 'onlyThisSurface', 'steps') { if (-not (& $has $File $field)) { $problems.Add("no '$field'") } }
    if ($problems.Count -gt 0) { return $problems.ToArray() }
    if (-not [string]$File.name) { $problems.Add("'name' is empty") }
    if (-not [string]$File.account) { $problems.Add("'account' is empty") }
    if ([long]$File.userId -lt 9000000000000) { $problems.Add("'userId' $($File.userId) is not a made-up id (the seeder's sit above 9,000,000,000,000)") }
    if (@($File.onlyThisSurface | Where-Object { [string]$_ }).Count -eq 0) { $problems.Add("'onlyThisSurface' names nothing, so a silent row could not be told from a speaking one") }
    $steps = @($File.steps)
    if ($steps.Count -eq 0) { $problems.Add('no steps') }
    $last = 0
    for ($i = 0; $i -lt $steps.Count; $i++) {
        $s = $steps[$i]
        if (-not (& $has $s 'through') -or -not (& $has $s 'expect')) { $problems.Add("step $($i + 1) needs 'through' and 'expect'"); continue }
        $through = [int]$s.through
        if ($through -le $last) { $problems.Add("step $($i + 1) ends at line $through, not after line $last") }
        if ($through -gt $FixtureLines) { $problems.Add("step $($i + 1) ends at line $through of a fixture with $FixtureLines") }
        if (@($s.expect | Where-Object { [string]$_ }).Count -eq 0) { $problems.Add("step $($i + 1) expects nothing; a step that expects nothing proves nothing") }
        $last = $through
    }
    if (& $has $File 'control') {
        if (-not (& $has $File.control 'through')) { $problems.Add("the control needs 'through'") }
        else {
            $c = [int]$File.control.through
            if ($c -lt 1) { $problems.Add('the control writes nothing') }
            if ($steps.Count -gt 0 -and (& $has $steps[0] 'through') -and $c -ge [int]$steps[0].through) { $problems.Add("the control ends at line $c, which is not before the first step's line $($steps[0].through): it would hold the event") }
        }
    }
    else { $problems.Add('no control: without a log that lacks the event, a row that speaks proves less') }
    return $problems.ToArray()
}

$script:StampPattern = '^(\d{4}-\d\d-\d\dT\d\d:\d\d:\d\d\.\d{3}Z)(,.*)$'

function Get-LineTime {
    # A client log line's own time, or $null for a line with none.
    param([string]$Line)
    if ($Line -notmatch $script:StampPattern) { return $null }
    return [datetime]::ParseExact($Matches[1], 'yyyy-MM-ddTHH:mm:ss.fffZ', [Globalization.CultureInfo]::InvariantCulture, [Globalization.DateTimeStyles]'AssumeUniversal,AdjustToUniversal')
}

function Set-LineTime {
    param([string]$Line, [datetime]$At)
    if ($Line -notmatch $script:StampPattern) { return $Line }
    return $At.ToString('yyyy-MM-ddTHH:mm:ss.fff', [Globalization.CultureInfo]::InvariantCulture) + 'Z' + $Matches[2]
}

function ConvertTo-LiveLines {
    # Fixture lines From..Through (1-based, inclusive) as a live client would have written them.
    # The first write keeps the session's own pace and ends now: every time moves by one
    # amount. A later write presses the time since the last write into the time that has
    # really passed, so the file's times never run backwards or ahead of the clock.
    # PreviousFixture / PreviousWall: the fixture time and the wall time of the last line
    # already written; both $null for the first write.
    param([string[]]$Fixture, [int]$From, [int]$Through, [long]$UserId, [datetime]$Now, $PreviousFixture, $PreviousWall)
    $endTime = $null
    for ($i = $Through; $i -ge $From -and -not $endTime; $i--) { $endTime = Get-LineTime $Fixture[$i - 1] }
    $out = New-Object System.Collections.Generic.List[string]
    $k = 0.0
    if ($PreviousFixture -and $endTime) {
        $span = ($endTime - $PreviousFixture).TotalSeconds
        if ($span -gt 0) { $k = [math]::Max(0.0, ($Now - $PreviousWall).TotalSeconds) / $span }
    }
    for ($i = $From; $i -le $Through; $i++) {
        $line = $Fixture[$i - 1] -replace 'userid:1000000001\b', "userid:$UserId"
        $t = Get-LineTime $line
        if ($t -and $endTime) {
            # The last line is written now, to the tick; the others keep their place before it.
            $at = if ($t -eq $endTime) { $Now } elseif ($PreviousFixture) { $PreviousWall.AddSeconds([math]::Max(0.0, ($t - $PreviousFixture).TotalSeconds) * $k) } else { $Now + ($t - $endTime) }
            $line = Set-LineTime $line $at
        }
        $out.Add($line)
    }
    return [pscustomobject]@{ Lines = $out.ToArray(); EndFixture = $endTime; EndWall = $(if ($endTime) { $Now } else { $PreviousWall }) }
}

function Get-RowReading {
    # What the surface put on the main window, from every named element on it.
    #   Landing    on screen, in the account's own row
    #   Elsewhere  on screen anywhere else: another account's row must stay silent
    #   Hidden     on the window and not shown (a collapsed button is in the raw view)
    # The account's name is on the window more than once (its row, and lists that name every
    # account); its row is the list item naming it that holds the most.
    param($Elements, [string]$AccountName, [string[]]$Words)
    $all = @($Elements)
    $accountRow = 0
    $most = -1
    foreach ($candidate in @($all | Where-Object { $_.row -gt 0 -and $_.name -ceq $AccountName } | ForEach-Object { $_.row } | Select-Object -Unique)) {
        $size = @($all | Where-Object { $_.row -eq $candidate }).Count
        if ($size -gt $most) { $most = $size; $accountRow = [int]$candidate }
    }
    $said = @($all | Where-Object { $name = $_.name; @($Words | Where-Object { $_ -and $name.IndexOf($_, [StringComparison]::Ordinal) -ge 0 }).Count -gt 0 })
    return [pscustomobject]@{
        AccountRow = $accountRow
        Rows       = @($all | Where-Object { $_.row -gt 0 } | ForEach-Object { $_.row } | Select-Object -Unique).Count
        Landing    = @($said | Where-Object { $_.shown -and $accountRow -gt 0 -and $_.row -eq $accountRow } | ForEach-Object { [string]$_.name })
        Elsewhere  = @($said | Where-Object { $_.shown -and ($accountRow -eq 0 -or $_.row -ne $accountRow) } | ForEach-Object { "row $($_.row): $($_.name)" })
        Hidden     = @($said | Where-Object { -not $_.shown }).Count
    }
}

function Get-ReadingProblems {
    # Why a reading is not what was wanted; none when it is. Expect: every string must be in
    # some shown element of the account's row. An empty Expect wants the surface silent.
    param($Reading, [string[]]$Expect)
    $problems = New-Object System.Collections.Generic.List[string]
    if ($Reading.AccountRow -le 0) { $problems.Add("the account's row was not found on the window"); return $problems.ToArray() }
    $wanted = @($Expect | Where-Object { $_ })
    foreach ($e in $wanted) {
        if (@($Reading.Landing | Where-Object { $_.IndexOf($e, [StringComparison]::Ordinal) -ge 0 }).Count -eq 0) { $problems.Add("the row does not show '$e'") }
    }
    if ($wanted.Count -eq 0 -and @($Reading.Landing).Count -gt 0) { $problems.Add("the row shows $(@($Reading.Landing | ForEach-Object { "'$_'" }) -join ', ') and should show nothing") }
    if (@($Reading.Elsewhere).Count -gt 0) { $problems.Add("outside the account's row: $(@($Reading.Elsewhere) -join '; ')") }
    return $problems.ToArray()
}

function Get-RehearsalRefusal {
    # Why this machine may not run a rehearsal, or $null when it may. Pure.
    param([bool]$RobloxFolder, [bool]$DataFolder, [string[]]$Running, [string[]]$Packages, [string[]]$Gateways)
    if ($RobloxFolder) { return 'this machine has a Roblox folder. Its log folder is the real one, and the stand-in never runs beside a real Roblox.' }
    if ($DataFolder) { return 'this machine has a RoRoRo data folder.' }
    if (@($Packages | Where-Object { $_ }).Count -gt 0) { return "a RoRoRo package is installed ($(@($Packages) -join ', '))." }
    if (@($Running | Where-Object { $_ }).Count -gt 0) { return "a Roblox client or a RoRoRo is running ($(@($Running) -join ', '))." }
    if (@($Gateways | Where-Object { $_ }).Count -gt 0) { return "this machine has a way out to a network (gateway $(@($Gateways) -join ', ')). The made-up profile is never started where its made-up cookies could be sent to Roblox." }
    return $null
}

function ConvertTo-ValuePattern {
    # A shipped string as a pattern: "{0}" stands for anything.
    param([string]$Value)
    return '^' + ([regex]::Escape($Value) -replace '\\\{\d+}', '.+') + '$'
}

function Test-ShippedString {
    # A sentence a rehearsal waits for is one the app ships: equal to a string's English value,
    # with anything where the value has a placeholder.
    param([string]$Text, [string[]]$Values)
    foreach ($v in $Values) { if ($v -and $Text -cmatch (ConvertTo-ValuePattern $v)) { return $true } }
    return $false
}

function Get-RehearsalVerdict {
    # One answer for a run. Steps: objects with .status ('OK', 'FAIL', 'STOP').
    param($Steps, [bool]$Finished)
    $failed = @(@($Steps) | Where-Object { $_.status -eq 'FAIL' })
    $stopped = @(@($Steps) | Where-Object { $_.status -eq 'STOP' })
    if ($failed.Count -gt 0) { return [pscustomobject]@{ Verdict = 'fail'; Exit = 1; Reason = "$($failed.Count) step(s) did not show what the rehearsal says: $(@($failed | ForEach-Object { $_.name }) -join '; ')." } }
    if ($stopped.Count -gt 0 -or -not $Finished) { return [pscustomobject]@{ Verdict = 'could-not-run'; Exit = 2; Reason = $(if ($stopped.Count -gt 0) { "stopped at: $($stopped[0].name): $($stopped[0].detail)" } else { 'the rehearsal did not finish' }) } }
    return [pscustomobject]@{ Verdict = 'pass'; Exit = 0; Reason = "$(@(@($Steps) | Where-Object { $_.status -eq 'OK' -and $_.reads }).Count) reading(s) of the installed package showed what the rehearsal says." }
}

#endregion

#region SelfTest

function Invoke-SelfTest {
    $failures = New-Object System.Collections.Generic.List[string]
    function Assert-That { param([bool]$Condition, [string]$Message) if (-not $Condition) { $failures.Add($Message) } }
    function Test-Any { param($Items, [string]$Like) return @(@($Items) | Where-Object { $_ -like $Like }).Count -gt 0 }

    # ---- The rehearsal file.
    $good = '{"name":"n","fixture":"f.log","account":"SmokeAltOne","userId":9000000000002,"onlyThisSurface":["Human check"],"control":{"through":3},"steps":[{"through":5,"expect":["a"]},{"through":8,"expect":["b"]}]}'
    $load = { param([string]$json) $json | ConvertFrom-Json }
    Assert-That (@(Get-RehearsalProblems (& $load $good) 10).Count -eq 0) 'a whole rehearsal file has no problems'
    Assert-That (@(Get-RehearsalProblems (& $load $good) 7).Count -eq 1) 'a step past the end of the fixture is a problem'
    Assert-That (Test-Any (Get-RehearsalProblems (& $load ($good -replace '"through":8', '"through":5')) 10) '*not after line 5*') 'steps must move forward'
    Assert-That (Test-Any (Get-RehearsalProblems (& $load ($good -replace '"expect":\["b"\]', '"expect":[]')) 10) '*expects nothing*') 'a step that expects nothing is refused'
    Assert-That (Test-Any (Get-RehearsalProblems (& $load ($good -replace '"control":\{"through":3\}', '"control":{"through":5}')) 10) '*would hold the event*') 'a control that reaches the first step is refused'
    Assert-That (Test-Any (Get-RehearsalProblems (& $load ($good -replace '"control":\{"through":3\},', '')) 10) '*no control*') 'a rehearsal with no control is refused'
    Assert-That (Test-Any (Get-RehearsalProblems (& $load ($good -replace '9000000000002', '5400534998')) 10) '*not a made-up id*') 'a user id that could be real is refused'
    Assert-That (Test-Any (Get-RehearsalProblems (& $load ($good -replace '\["Human check"\]', '[]')) 10) '*names nothing*') 'a rehearsal that cannot tell silence from speech is refused'
    Assert-That (Test-Any (Get-RehearsalProblems (& $load '{"name":"n"}') 10) "*no 'steps'*") 'a missing field is named'

    # ---- The times.
    $fx = @(
        '2026-12-09T22:35:07.017Z,1.0,c7a0,6 [FLog::GameJoinLoadTime] Report game_join_loadtime: placeid:1, userid:1000000001, x',
        'a line with no time',
        '2026-12-09T23:50:53.830Z,4547.8,e35c,12 [DFLog::HttpTraceError] status:403 url:{ "https://gamejoin.roblox.com/v1/join-game" }',
        '2026-12-09T23:50:56.045Z,4550.0,f160,6,Warning challengeDisplayed',
        '2026-12-09T23:53:00.000Z,4674.0,f160,6 something between',
        '2026-12-09T23:55:49.468Z,4843.4,c7a0,6,Info Client:Disconnect setting replicator disconnect reason to 278')
    $now = [datetime]::new(2027, 1, 2, 3, 4, 5, [DateTimeKind]::Utc)
    $first = ConvertTo-LiveLines -Fixture $fx -From 1 -Through 4 -UserId 9000000000002 -Now $now -PreviousFixture $null -PreviousWall $null
    Assert-That ($first.Lines.Count -eq 4) 'the first write holds its four lines'
    Assert-That ((Get-LineTime $first.Lines[3]) -eq $now) 'the last line of the first write is now'
    Assert-That (((Get-LineTime $first.Lines[3]) - (Get-LineTime $first.Lines[2])).TotalSeconds -eq 2.215) 'the first write keeps the session''s own pace'
    Assert-That ($first.Lines[0] -like '*userid:9000000000002,*' -and $first.Lines[0] -notlike '*1000000001*') 'the join line names the made-up account'
    Assert-That ($first.Lines[1] -ceq 'a line with no time') 'a line with no time is written as it is'
    Assert-That ($first.Lines[3] -like '*,4550.0,f160,6,Warning challengeDisplayed') 'the rest of a line is untouched'
    $later = $now.AddSeconds(30)
    $second = ConvertTo-LiveLines -Fixture $fx -From 5 -Through 6 -UserId 9000000000002 -Now $later -PreviousFixture $first.EndFixture -PreviousWall $first.EndWall
    Assert-That ((Get-LineTime $second.Lines[1]) -eq $later) 'the last line of a later write is the moment it is written'
    $mid = Get-LineTime $second.Lines[0]
    Assert-That ($mid -gt $now -and $mid -lt $later) 'a later write''s lines fall between the two writes, in order'
    $same = ConvertTo-LiveLines -Fixture $fx -From 5 -Through 6 -UserId 1 -Now $now -PreviousFixture $first.EndFixture -PreviousWall $first.EndWall
    Assert-That ((Get-LineTime $same.Lines[0]) -eq $now -and (Get-LineTime $same.Lines[1]) -eq $now) 'no time passed between writes: no line runs ahead of the clock'
    Assert-That ($null -eq (Get-LineTime 'no stamp') -and (Set-LineTime 'no stamp' $now) -ceq 'no stamp') 'a line with no stamp has no time and takes none'

    # ---- The reading.
    $el = { param([string]$name, [int]$row, [bool]$shown = $true) [pscustomobject]@{ type = 'Text'; name = $name; aid = ''; shown = $shown; row = $row } }
    $words = @('Human check', 'Clear it in the Roblox app', 'Launch this account by following')
    $window = @(
        (& $el 'SmokeMain' 1), (& $el 'Launch' 1), (& $el 'Launch this account by following from now on' 1 $false),
        (& $el 'SmokeMain' 2), (& $el 'SmokeAltOne' 3),
        (& $el 'SmokeAltOne' 4), (& $el 'Launch' 4), (& $el 'Human check' 4), (& $el 'Clear it in the Roblox app on your phone.' 4), (& $el 'Something else' 4),
        (& $el 'Launch this account by following from now on' 4 $false),
        (& $el 'SmokeAltTwo' 5), (& $el 'Launch this account by following from now on' 5 $false),
        (& $el 'A title' 0))
    $r = Get-RowReading -Elements $window -AccountName 'SmokeAltOne' -Words $words
    Assert-That ($r.AccountRow -eq 4) 'the account''s row is the list item naming it that holds the most, not a list of names'
    Assert-That ($r.Rows -eq 5) 'the rows are counted'
    Assert-That ($r.Landing.Count -eq 2 -and $r.Landing[1] -ceq 'Clear it in the Roblox app on your phone.') 'what the surface shows in the row is read'
    Assert-That ($r.Elsewhere.Count -eq 0 -and $r.Hidden -eq 3) 'a hidden element is counted and is not something shown, in the account''s own row too'
    Assert-That (@(Get-ReadingProblems $r @('Human check', 'Clear it in the Roblox app on your phone.')).Count -eq 0) 'a row that shows both sentences has no problems'
    Assert-That (Test-Any (Get-ReadingProblems $r @('Roblox disconnected this client (278).')) "*does not show 'Roblox disconnected this client (278).'*") 'a sentence that is not there is named'
    Assert-That (Test-Any (Get-ReadingProblems $r @()) '*should show nothing*') 'a row that speaks when silence was wanted is a problem'
    $other = @($window) + @((& $el 'Human check' 5))
    $r2 = Get-RowReading -Elements $other -AccountName 'SmokeAltOne' -Words $words
    Assert-That ($r2.Elsewhere.Count -eq 1 -and (Test-Any (Get-ReadingProblems $r2 @('Human check')) "*outside the account's row*")) 'the surface on another account''s row is a problem even when the row is right'
    Assert-That ($r2.Landing.Count -eq 2) 'what another row shows is not counted as the account''s row'
    $quiet = @($window | Where-Object { $_.name -notmatch 'Human check|Clear it' })
    $r3 = Get-RowReading -Elements $quiet -AccountName 'SmokeAltOne' -Words $words
    Assert-That ($r3.Landing.Count -eq 0 -and @(Get-ReadingProblems $r3 @()).Count -eq 0) 'a silent row is what a control wants, with the row''s collapsed button still on the window'
    Assert-That (Test-Any (Get-ReadingProblems $r3 @('Human check')) "*does not show 'Human check'*") 'a silent row is a problem when a sentence was wanted'
    $r4 = Get-RowReading -Elements (@($quiet) + @((& $el 'Human check' 5))) -AccountName 'SmokeAltOne' -Words $words
    Assert-That ($r4.Landing.Count -eq 0 -and (Test-Any (Get-ReadingProblems $r4 @('Human check')) "*does not show 'Human check'*")) 'a sentence on another row does not stand in for the account''s row'
    # Two accounts whose names differ by a letter or by capitals: the row is the one named exactly.
    $twins = @(
        (& $el 'SmokeAltOne' 1), (& $el 'Launch' 1),
        (& $el 'SmokeAltOneB' 2), (& $el 'Launch' 2), (& $el 'Human check' 2), (& $el 'Something else' 2),
        (& $el 'smokealtone' 3), (& $el 'Launch' 3), (& $el 'Something else' 3), (& $el 'More' 3))
    $r5 = Get-RowReading -Elements $twins -AccountName 'SmokeAltOne' -Words $words
    Assert-That ($r5.AccountRow -eq 1 -and $r5.Landing.Count -eq 0 -and $r5.Elsewhere.Count -eq 1) 'a longer name or the same name in other capitals is another account''s row'
    $gone = Get-RowReading -Elements @((& $el 'SmokeMain' 1)) -AccountName 'SmokeAltOne' -Words $words
    Assert-That ($gone.AccountRow -eq 0 -and (Test-Any (Get-ReadingProblems $gone @()) '*was not found*')) 'a window without the account is a problem, never a silent pass'
    $caseOnly = Get-RowReading -Elements @((& $el 'SmokeAltOne' 1), (& $el 'stopped at a human check' 1)) -AccountName 'SmokeAltOne' -Words $words
    Assert-That ($caseOnly.Landing.Count -eq 0) 'the words are matched as written, capitals included'

    # ---- Where it may run.
    Assert-That ($null -eq (Get-RehearsalRefusal -RobloxFolder $false -DataFolder $false -Running @() -Packages @() -Gateways @())) 'a machine with none of it may run'
    Assert-That ((Get-RehearsalRefusal -RobloxFolder $true -DataFolder $false -Running @() -Packages @() -Gateways @()) -like '*Roblox folder*') 'a Roblox folder refuses'
    Assert-That ((Get-RehearsalRefusal -RobloxFolder $false -DataFolder $true -Running @() -Packages @() -Gateways @()) -like '*data folder*') 'a RoRoRo data folder refuses'
    Assert-That ((Get-RehearsalRefusal -RobloxFolder $false -DataFolder $false -Running @() -Packages @('626LabsLLC.RoRoRoBlox_1.43.0.0_x64__x') -Gateways @()) -like '*package is installed*') 'an installed RoRoRo refuses'
    Assert-That ((Get-RehearsalRefusal -RobloxFolder $false -DataFolder $false -Running @('RobloxPlayerBeta 41') -Packages @() -Gateways @()) -like '*is running*') 'a running client refuses'
    Assert-That ((Get-RehearsalRefusal -RobloxFolder $false -DataFolder $false -Running @() -Packages @() -Gateways @('10.0.0.1')) -like '*way out to a network*') 'a machine with a gateway refuses: the made-up cookies stay in'

    # ---- Shipped strings.
    Assert-That ((ConvertTo-ValuePattern 'Roblox disconnected this client ({0}).') -ceq '^Roblox\ disconnected\ this\ client\ \(.+\)\.$') 'a placeholder stands for anything'
    $values = @('Human check', 'Roblox disconnected this client ({0}).', 'Clear it in the Roblox app on your phone.')
    Assert-That (Test-ShippedString 'Roblox disconnected this client (278).' $values) 'a sentence with its number is a shipped string'
    Assert-That (Test-ShippedString 'Human check' $values) 'a whole value is a shipped string'
    Assert-That (-not (Test-ShippedString 'Human' $values)) 'part of a value is not'
    Assert-That (-not (Test-ShippedString 'human check' $values)) 'another case is not'
    Assert-That (-not (Test-ShippedString 'Roblox disconnected this client.' $values)) 'a sentence the app does not ship is not'

    # ---- The verdict.
    $ok = [pscustomobject]@{ name = 'a'; status = 'OK'; detail = ''; reads = $true }
    $plain = [pscustomobject]@{ name = 'install'; status = 'OK'; detail = ''; reads = $false }
    $bad = [pscustomobject]@{ name = 'the row after step 2'; status = 'FAIL'; detail = 'x'; reads = $true }
    $stop = [pscustomobject]@{ name = 'Install'; status = 'STOP'; detail = 'no'; reads = $false }
    $v = Get-RehearsalVerdict -Steps @($plain, $ok, $ok) -Finished $true
    Assert-That ($v.Exit -eq 0 -and $v.Verdict -ceq 'pass' -and $v.Reason -like '2 reading(s)*') 'readings that held are a pass, counted'
    Assert-That ((Get-RehearsalVerdict -Steps @($ok, $bad) -Finished $true).Exit -eq 1) 'a reading that did not hold is a fail'
    Assert-That ((Get-RehearsalVerdict -Steps @($ok, $stop) -Finished $true).Exit -eq 2) 'a stop is could-not-run'
    Assert-That ((Get-RehearsalVerdict -Steps @($bad, $stop) -Finished $true).Exit -eq 1) 'a fail beside a stop is still a fail'
    Assert-That ((Get-RehearsalVerdict -Steps @($ok) -Finished $false).Exit -eq 2) 'a run that did not finish is never a pass'

    # ---- The rehearsal files in this tree, against the fixtures, the seeder and the app's strings.
    $repo = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
    $files = @(Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'rehearsals') -Filter '*.json' -ErrorAction SilentlyContinue)
    Assert-That ($files.Count -ge 1) 'there is at least one rehearsal file'
    $resx = Join-Path $repo 'src\ROROROblox.App\Properties\Strings.resx'
    $seeder = Join-Path $repo 'tools\SmokeSeed\SmokeSeeder.cs'
    $values = @()
    if (Test-Path -LiteralPath $resx) { $values = @(([xml](Get-Content -LiteralPath $resx -Raw)).root.data | ForEach-Object { [string]$_.value }) }
    foreach ($f in $files) {
        $file = $null
        try { $file = Get-Content -LiteralPath $f.FullName -Raw | ConvertFrom-Json } catch { }
        Assert-That ($null -ne $file) "$($f.Name) is JSON"
        if (-not $file) { continue }
        $fixture = Join-Path $repo ([string]$file.fixture)
        Assert-That (Test-Path -LiteralPath $fixture) "$($f.Name): its fixture exists ($($file.fixture))"
        if (-not (Test-Path -LiteralPath $fixture)) { continue }
        $lines = @(Get-Content -LiteralPath $fixture)
        $problems = @(Get-RehearsalProblems $file $lines.Count)
        Assert-That ($problems.Count -eq 0) "$($f.Name) can be run ($($problems -join '; '))"
        if ($problems.Count -gt 0) { continue }
        foreach ($s in @($file.steps)) { Assert-That ($null -ne (Get-LineTime $lines[[int]$s.through - 1])) "$($f.Name): the line a step ends on (line $($s.through)) has a time" }
        Assert-That ($null -ne (Get-LineTime $lines[[int]$file.control.through - 1])) "$($f.Name): the line the control ends on has a time"
        if (Test-Path -LiteralPath $seeder) {
            $digits = ([string]$file.userId)
            $grouped = ($digits -replace '(?<=\d)(?=(\d{3})+$)', '_')
            Assert-That ((Get-Content -LiteralPath $seeder -Raw) -match ('new\("' + [regex]::Escape([string]$file.account) + '",\s*' + [regex]::Escape($grouped) + ',')) "$($f.Name): the seeder makes $($file.account) with user id $($file.userId)"
        }
        if ($values.Count -gt 0) {
            foreach ($e in @(@($file.steps) | ForEach-Object { $_.expect })) { Assert-That (Test-ShippedString ([string]$e) $values) "$($f.Name): '$e' is a string the app ships" }
            foreach ($w in @($file.onlyThisSurface)) { Assert-That (@($values | Where-Object { $_.IndexOf([string]$w, [StringComparison]::Ordinal) -ge 0 }).Count -gt 0) "$($f.Name): '$w' is in a string the app ships" }
            foreach ($e in @(@($file.steps) | ForEach-Object { $_.expect })) { Assert-That (@(@($file.onlyThisSurface) | Where-Object { ([string]$e).IndexOf([string]$_, [StringComparison]::Ordinal) -ge 0 }).Count -gt 0) "$($f.Name): '$e' holds one of the words the reader looks for" }
        }
    }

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

#region Machine parts

function Read-Shared {
    param([string]$Path)
    $fs = [IO.File]::Open($Path, 'Open', 'Read', 'ReadWrite,Delete')
    try { return (New-Object IO.StreamReader($fs)).ReadToEnd() } finally { $fs.Dispose() }
}

function Get-AppLog {
    param([string]$DataFolder)
    $dir = Join-Path $DataFolder 'logs'
    if (-not (Test-Path -LiteralPath $dir)) { return '' }
    $text = ''
    foreach ($f in @(Get-ChildItem -LiteralPath $dir -File | Sort-Object LastWriteTimeUtc)) { try { $text += (Read-Shared $f.FullName) + "`n" } catch { } }
    return $text
}

function Get-Gateways {
    # Every gateway of an interface that is up. None: nothing leaves this machine.
    $out = New-Object System.Collections.Generic.List[string]
    foreach ($nic in [System.Net.NetworkInformation.NetworkInterface]::GetAllNetworkInterfaces()) {
        if ($nic.OperationalStatus -ne 'Up' -or $nic.NetworkInterfaceType -eq 'Loopback') { continue }
        foreach ($g in $nic.GetIPProperties().GatewayAddresses) { if ($g.Address -and "$($g.Address)" -notin '0.0.0.0', '::') { $out.Add("$($g.Address)") } }
    }
    return $out.ToArray()
}

function Get-ElementNames {
    # Every named element under a window, in the raw view: a TextBlock inside a row's template
    # is not in the control view. The raw view also lists what is on the window and hidden, so
    # each element says whether it is on screen, and which list row it sits in (0: none).
    param($Root, [int]$Max = 8000)
    $walker = [System.Windows.Automation.TreeWalker]::RawViewWalker
    $out = New-Object System.Collections.Generic.List[object]
    $stack = New-Object System.Collections.Stack
    $stack.Push(@($Root, 0))
    $seen = 0
    $rows = 0
    while ($stack.Count -gt 0 -and $seen -lt $Max) {
        $pair = $stack.Pop(); $e = $pair[0]; $row = $pair[1]; $seen++
        try {
            $type = ($e.Current.ControlType.ProgrammaticName -replace '^ControlType\.', '')
            if ($type -in 'ListItem', 'DataItem') { $rows++; $row = $rows }
            $name = [string]$e.Current.Name
            if ($name) {
                $shown = (-not $e.Current.IsOffscreen) -and (-not $e.Current.BoundingRectangle.IsEmpty)
                $out.Add([pscustomobject]@{ type = $type; name = $name; aid = [string]$e.Current.AutomationId; shown = $shown; row = $row })
            }
            $kids = New-Object System.Collections.Generic.List[object]
            $child = $walker.GetFirstChild($e)
            while ($child) { $kids.Add($child); $child = $walker.GetNextSibling($child) }
            for ($i = $kids.Count - 1; $i -ge 0; $i--) { $stack.Push(@($kids[$i], $row)) }
        }
        catch { }
    }
    return $out.ToArray()
}

function Read-Surface {
    param([int]$ProcessId, [string]$AccountName, [string[]]$Words)
    $main = @(Get-AppWindowCensus -ProcessId $ProcessId) | Where-Object { $_.Aid -eq 'MainWindow' } | Select-Object -First 1
    if (-not $main) { return Get-RowReading -Elements @() -AccountName $AccountName -Words $Words }
    return Get-RowReading -Elements @(Get-ElementNames -Root $main.Element) -AccountName $AccountName -Words $Words
}

function Wait-ForReading {
    # Reads until the reading has no problems, or the time runs out. For a silent reading it
    # watches the whole time: silence has to last.
    param([int]$ProcessId, [string]$AccountName, [string[]]$Words, [string[]]$Expect, [int]$TimeoutSeconds)
    $silent = @($Expect | Where-Object { $_ }).Count -eq 0
    $sw = [Diagnostics.Stopwatch]::StartNew()
    $reading = $null; $problems = @('never read')
    while ($sw.Elapsed.TotalSeconds -lt $TimeoutSeconds) {
        $reading = Read-Surface -ProcessId $ProcessId -AccountName $AccountName -Words $Words
        $problems = @(Get-ReadingProblems $reading $Expect)
        if ($silent -and $problems.Count -gt 0) { break }
        if (-not $silent -and $problems.Count -eq 0) { break }
        Start-Sleep -Seconds 2
    }
    return [pscustomobject]@{ Reading = $reading; Problems = $problems; Seconds = $sw.Elapsed.TotalSeconds }
}

function Format-Reading {
    param($Result)
    $r = $Result.Reading
    $said = if (@($r.Landing).Count) { @($r.Landing | ForEach-Object { "'$_'" }) -join ', ' } else { 'nothing from this surface' }
    return ("after {0:n0} s, row {1} of {2}: {3}; {4} more on the window and hidden{5}" -f $Result.Seconds, $r.AccountRow, $r.Rows, $said, $r.Hidden, $(if ($Result.Problems.Count) { '. ' + ($Result.Problems -join '; ') } else { '' }))
}

function Start-Session {
    # The stand-in, then RoRoRo, then the attach. Returns the two processes and when RoRoRo's
    # log said it attached, or a .Stop reason.
    param([string]$StandInExe, [string]$Title, [string]$Family, [string]$DataFolder)
    $standIn = Start-Process -FilePath $StandInExe -ArgumentList "`"$Title`"" -PassThru
    $sw = [Diagnostics.Stopwatch]::StartNew()
    while ($sw.Elapsed.TotalSeconds -lt 20) { $standIn.Refresh(); if ($standIn.HasExited -or $standIn.MainWindowTitle) { break }; Start-Sleep -Milliseconds 250 }
    if ($standIn.HasExited -or $standIn.MainWindowTitle -cne $Title) { return [pscustomobject]@{ Stop = "the stand-in did not open its window (exited: $($standIn.HasExited))"; StandIn = $standIn; App = $null } }

    $before = (Get-AppLog $DataFolder).Length
    $app = Start-InstalledInstance -Target "$Family!ROROROblox" -TimeoutSeconds $script:InstalledStartTimeoutSeconds
    if (-not $app) { return [pscustomobject]@{ Stop = 'RoRoRo did not start'; StandIn = $standIn; App = $null } }
    $pressed = New-Object System.Collections.Generic.List[string]
    $sw = [Diagnostics.Stopwatch]::StartNew()
    $alone = $false
    while ($sw.Elapsed.TotalSeconds -lt 90 -and -not $app.HasExited) {
        $census = @(Get-AppWindowCensus -ProcessId $app.Id)
        $others = @($census | Where-Object { $_.Aid -ne 'MainWindow' })
        foreach ($w in $others) {
            if (-not $w.Enabled) { continue }
            $buttons = @($w.Element.FindAll([System.Windows.Automation.TreeScope]::Descendants, (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty, [System.Windows.Automation.ControlType]::Button))))
            # Continue, by its whole name. "Clean up + continue" ends clients and is never pressed.
            $continue = $buttons | Where-Object { $_.Current.Name -ceq 'Continue' } | Select-Object -First 1
            if ($continue) {
                $continue.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
                $pressed.Add("Continue on '$($w.Name)'")
                Start-Sleep -Milliseconds 800
            }
        }
        if (@($census | Where-Object { $_.Aid -eq 'MainWindow' }).Count -gt 0 -and $others.Count -eq 0) { $alone = $true; break }
        Start-Sleep -Milliseconds 400
    }
    if ($app.HasExited) { return [pscustomobject]@{ Stop = "RoRoRo exited during start-up (code $($app.ExitCode))"; StandIn = $standIn; App = $app } }
    if (-not $alone) { return [pscustomobject]@{ Stop = "RoRoRo's main window never stood alone: $(Format-Census @(Get-AppWindowCensus -ProcessId $app.Id))"; StandIn = $standIn; App = $app } }

    $needle = "Re-attached pid $($standIn.Id) to account"
    $sw = [Diagnostics.Stopwatch]::StartNew()
    while ($sw.Elapsed.TotalSeconds -lt 60) {
        $log = Get-AppLog $DataFolder
        if ($log.Length -gt $before -and $log.Substring($before).Contains($needle)) { return [pscustomobject]@{ Stop = $null; StandIn = $standIn; App = $app; Pressed = $pressed.ToArray(); AttachSeenUtc = [datetime]::UtcNow; LogOffset = $before } }
        Start-Sleep -Milliseconds 300
    }
    return [pscustomobject]@{ Stop = "RoRoRo's log never said it attached to the stand-in (pid $($standIn.Id))"; StandIn = $standIn; App = $app }
}

function Stop-Session {
    # RoRoRo by the outside close; the stand-in, which this script started, by its id.
    param($Session)
    $exit = 'not started'
    if ($Session.App -and -not $Session.App.HasExited) {
        & taskkill /PID $Session.App.Id 2>&1 | Out-Null
        $exit = if ($Session.App.WaitForExit(20000)) { $Session.App.WaitForExit(); "exit code $($Session.App.ExitCode)" } else { 'did not exit in 20 s' }
    }
    if ($Session.StandIn -and -not $Session.StandIn.HasExited) { try { Stop-Process -Id $Session.StandIn.Id -Force -ErrorAction Stop; [void]$Session.StandIn.WaitForExit(5000) } catch { } }
    return $exit
}

#endregion

#region The run

if (-not $Package -or -not $Rehearsal -or -not $SeederExe -or -not $OutDir) { throw 'give -Package, -Rehearsal, -SeederExe and -OutDir (or -SelfTest).' }
if (-not $FixtureRoot) { $FixtureRoot = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent }
if (-not $StandInSource) { $StandInSource = Join-Path $PSScriptRoot 'standin\StandIn.cs' }

$steps = New-Object System.Collections.Generic.List[object]
$started = Get-Date
$stem = [IO.Path]::GetFileNameWithoutExtension($Package)
$record = [ordered]@{
    package = (Split-Path $Package -Leaf); sha256 = ''; lane = 'Windows Sandbox, installed package, stand-in client'
    machine = "$env:USERNAME on $env:COMPUTERNAME"; verdict = 'could-not-run'; reason = ''; rehearsals = @(); steps = $steps; rororoLog = @()
}

function Add-Step {
    param([string]$Name, [string]$Status, [string]$Detail, [bool]$Reads = $false)
    $steps.Add([pscustomobject]@{ name = $Name; status = $Status; detail = $Detail; reads = $Reads; atSeconds = [math]::Round(((Get-Date) - $started).TotalSeconds, 1) })
    Write-Host ("  {0,-5} {1}: {2}" -f $Status, $Name, $Detail) -ForegroundColor $(switch ($Status) { 'OK' { 'Gray' } 'FAIL' { 'Red' } default { 'Yellow' } })
}

$finished = $false
$session = $null
$trusted = $null
$installed = ''
$dataFolder = ''
try {
    foreach ($p in @($Package, $SeederExe, $StandInSource) + @($Rehearsal)) { if (-not (Test-Path -LiteralPath $p)) { Add-Step 'Preflight' 'STOP' "not found: $p"; throw 'stop' } }
    $record.sha256 = (Get-FileHash -LiteralPath $Package -Algorithm SHA256).Hash.ToLowerInvariant()
    $plans = New-Object System.Collections.Generic.List[object]
    foreach ($path in @($Rehearsal)) {
        $file = Get-Content -LiteralPath $path -Raw | ConvertFrom-Json
        $fixture = Join-Path $FixtureRoot ([string]$file.fixture)
        if (-not (Test-Path -LiteralPath $fixture)) { Add-Step 'Preflight' 'STOP' "$(Split-Path $path -Leaf): fixture not found: $fixture"; throw 'stop' }
        $lines = @(Get-Content -LiteralPath $fixture)
        $problems = @(Get-RehearsalProblems $file $lines.Count)
        if ($problems.Count -gt 0) { Add-Step 'Preflight' 'STOP' "$(Split-Path $path -Leaf): $($problems -join '; ')"; throw 'stop' }
        $plans.Add([pscustomobject]@{ File = $file; Lines = $lines; Name = [string]$file.name })
    }
    $record.rehearsals = @($plans | ForEach-Object { $_.Name })

    # ---- Where it may run. Read-only; a refusal changes nothing.
    $robloxFolder = Join-Path $env:LOCALAPPDATA 'Roblox'
    $refusal = Get-RehearsalRefusal -RobloxFolder (Test-Path -LiteralPath $robloxFolder) -DataFolder (Test-Path -LiteralPath (Join-Path $env:LOCALAPPDATA 'ROROROblox')) `
        -Running @(Get-Process -Name $script:ClientProcessName, $script:ProcessName -ErrorAction SilentlyContinue | ForEach-Object { "$($_.ProcessName) $($_.Id)" }) `
        -Packages @(Get-RoRoRoPackages | ForEach-Object { [string]$_.PackageFullName }) -Gateways @(Get-Gateways)
    if ($refusal) { Add-Step 'Where it runs' 'STOP' $refusal; throw 'stop' }
    Add-Step 'Where it runs' 'OK' 'no Roblox, no RoRoRo, no way out to a network'

    # ---- Install, seed, and make the stand-in.
    Initialize-UiaWindows
    $signer = Get-PackageSigner -Path $Package
    if (-not $signer.Signed) { Add-Step 'Install' 'STOP' 'the package is not signed'; throw 'stop' }
    Set-SignerTrust -Certificate $signer.Certificate -Trusted $true
    $trusted = $signer.Certificate
    $install = Invoke-Appx "Add-AppxPackage -Path $(ConvertTo-QuotedLiteral $Package)"
    if ($install.ExitCode -ne 0) { Add-Step 'Install' 'STOP' ($install.Output -join ' '); throw 'stop' }
    $pkg = @(Get-RoRoRoPackages) | Select-Object -First 1
    $installed = [string]$pkg.PackageFullName
    $family = [string]$pkg.PackageFamilyName
    Add-Step 'Install' 'OK' $installed

    $dataFolder = Join-Path $env:LOCALAPPDATA "Packages\$family\LocalCache\Local\ROROROblox"
    New-Item -ItemType Directory -Path $dataFolder -Force | Out-Null
    $seedOut = @(& $SeederExe $dataFolder 2>&1 | ForEach-Object { "$_" })
    if ($LASTEXITCODE -ne 0) { Add-Step 'Made-up profile' 'STOP' ($seedOut -join ' '); throw 'stop' }
    Add-Step 'Made-up profile' 'OK' ((($seedOut | Select-Object -Last 1) -replace [regex]::Escape($env:LOCALAPPDATA), '%LOCALAPPDATA%'))

    $work = Join-Path ([IO.Path]::GetTempPath()) 'rororo-rehearsal'
    New-Item -ItemType Directory -Path $work -Force | Out-Null
    $standInExe = Join-Path $work "$($script:ClientProcessName).exe"
    $compile = Invoke-Appx ("Add-Type -TypeDefinition (Get-Content -LiteralPath $(ConvertTo-QuotedLiteral $StandInSource) -Raw) -OutputAssembly $(ConvertTo-QuotedLiteral $standInExe) -OutputType WindowsApplication -ReferencedAssemblies System.Windows.Forms, System.Drawing")
    if ($compile.ExitCode -ne 0 -or -not (Test-Path -LiteralPath $standInExe)) { Add-Step 'Stand-in' 'STOP' "it did not compile: $($compile.Output -join ' ')"; throw 'stop' }
    Add-Step 'Stand-in' 'OK' 'compiled on this machine'

    $logDir = Join-Path $robloxFolder 'logs'
    New-Item -ItemType Directory -Path $logDir -Force | Out-Null

    foreach ($plan in $plans) {
        $file = $plan.File
        $account = [string]$file.account
        $words = @($file.onlyThisSurface | ForEach-Object { [string]$_ })
        $title = "Roblox - $account"
        # The control first, in its own session; then the steps in one session.
        $parts = @([pscustomobject]@{ Label = 'control'; Cuts = @([pscustomobject]@{ through = [int]$file.control.through; expect = @() }) },
            [pscustomobject]@{ Label = 'steps'; Cuts = @($file.steps) })
        foreach ($part in $parts) {
            $tag = "$($plan.Name), $($part.Label)"
            $session = Start-Session -StandInExe $standInExe -Title $title -Family $family -DataFolder $dataFolder
            if ($session.Stop) { Add-Step "${tag}: start" 'STOP' $session.Stop; throw 'stop' }
            Add-Step "${tag}: start" 'OK' "stand-in pid $($session.StandIn.Id) titled '$title'; pressed $(if ($session.Pressed.Count) { $session.Pressed -join ', ' } else { 'nothing' }); RoRoRo's log says it attached"

            $logPath = Join-Path $logDir ("0.750.0.7500000_{0}_Player_5A0CE_last.log" -f [datetime]::UtcNow.ToString('yyyyMMddTHHmmssZ'))
            $from = 1; $prevFixture = $null; $prevWall = $null; $n = 0
            foreach ($cut in $part.Cuts) {
                $n++
                $live = ConvertTo-LiveLines -Fixture $plan.Lines -From $from -Through ([int]$cut.through) -UserId ([long]$file.userId) -Now ([datetime]::UtcNow) -PreviousFixture $prevFixture -PreviousWall $prevWall
                if ($from -eq 1) { [IO.File]::WriteAllLines($logPath, [string[]]$live.Lines) } else { [IO.File]::AppendAllLines($logPath, [string[]]$live.Lines) }
                $prevFixture = $live.EndFixture; $prevWall = $live.EndWall; $from = [int]$cut.through + 1
                $expect = @($cut.expect | ForEach-Object { [string]$_ } | Where-Object { $_ })
                $what = if ($part.Label -eq 'control') { 'the row after a log with no event' } else { "the row after step $n (fixture line $($cut.through))" }
                if ($expect.Count -eq 0) {
                    # Silence before RoRoRo has read the log is no answer: wait for it to say it bound the log.
                    $sw = [Diagnostics.Stopwatch]::StartNew()
                    $bound = $false
                    while ($sw.Elapsed.TotalSeconds -lt $ReadTimeoutSeconds -and -not $bound) { $bound = (Get-AppLog $dataFolder).Substring($session.LogOffset).Contains('Client log bound to account'); if (-not $bound) { Start-Sleep -Seconds 1 } }
                    if (-not $bound) { Add-Step "${tag}: $what" 'FAIL' "RoRoRo never logged that it bound the client log in $ReadTimeoutSeconds s, so a silent row says nothing" $true; continue }
                    $result = Wait-ForReading -ProcessId $session.App.Id -AccountName $account -Words $words -Expect @() -TimeoutSeconds $script:SilentWatchSeconds
                }
                else { $result = Wait-ForReading -ProcessId $session.App.Id -AccountName $account -Words $words -Expect $expect -TimeoutSeconds $ReadTimeoutSeconds }
                Add-Step "${tag}: $what" $(if ($result.Problems.Count -eq 0) { 'OK' } else { 'FAIL' }) (Format-Reading $result) $true
            }
            $log = (Get-AppLog $dataFolder).Substring($session.LogOffset)
            $record.rororoLog += @($log -split "`n" | Where-Object { $_ -match 'leftover|Re-attached|Client log bound|client log says|joined a game' } | ForEach-Object { ($_.Trim() -replace '^\S+ \S+ \S+ ', '') } | Select-Object -Last 12)
            if (-not $log.Contains('Client log bound to account')) { Add-Step "${tag}: bound" 'FAIL' 'RoRoRo never logged that it bound the client log to the account' $true }
            $exit = Stop-Session $session
            $session = $null
            Remove-Item -LiteralPath $logPath -Force -ErrorAction SilentlyContinue
            Add-Step "${tag}: end" $(if ($exit -eq 'exit code 0') { 'OK' } else { 'FAIL' }) "RoRoRo closed from outside: $exit; the stand-in ended; the written log removed"
        }
    }
    $finished = $true
}
catch {
    if ("$($_.Exception.Message)" -ne 'stop') { Add-Step 'Unexpected' 'STOP' ("{0} (line {1})" -f $_.Exception.Message, $_.InvocationInfo.ScriptLineNumber) }
}
finally {
    # Put back what this run added, on a machine that is thrown away anyway.
    if ($session) { try { [void](Stop-Session $session) } catch { } }
    if ($installed) { try { [void](Invoke-Appx "Remove-AppxPackage -Package $(ConvertTo-QuotedLiteral $installed)") } catch { } }
    if ($trusted) { try { Set-SignerTrust -Certificate $trusted -Trusted $false } catch { } }
}

$verdict = Get-RehearsalVerdict -Steps $steps.ToArray() -Finished $finished
$record.verdict = $verdict.Verdict; $record.reason = $verdict.Reason
New-Item -ItemType Directory -Path $OutDir -Force | Out-Null
($record | ConvertTo-Json -Depth 6) | Set-Content -LiteralPath (Join-Path $OutDir "$stem.rehearsal.json") -Encoding utf8
Write-Host ''
Write-Host ("{0}: {1}" -f $(switch ($verdict.Exit) { 0 { 'PASS' } 1 { 'FAIL' } default { 'COULD NOT RUN' } }), $verdict.Reason) -ForegroundColor $(switch ($verdict.Exit) { 0 { 'Green' } 1 { 'Red' } default { 'Yellow' } })
exit $verdict.Exit

#endregion
