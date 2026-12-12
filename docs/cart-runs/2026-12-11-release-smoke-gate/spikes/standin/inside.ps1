#Requires -Version 7.0
<#
    Run-list item 11, the spike. Runs INSIDE the isolated machine (Windows Sandbox), never on the
    owner's PC: it refuses where Roblox or RoRoRo already lives.

    The question: can the shipped package, installed, be brought to show a row that only a real
    Roblox event produces, with no test code in the product?

      1. Install the signed package. Fill its data folder with the smoke's made-up profile.
      2. Start a stand-in process named as a Roblox client, titled as RoRoRo titles an account's
         window.
      3. Start RoRoRo by its identity. Answer the leftover-clients dialog with Continue only.
      4. When RoRoRo's log says it attached, write a client log cut from a fixture into this
         machine's own Roblox log folder, its times moved to now and its join lines naming the
         made-up account.
      5. Read the account's row through UI Automation. Write the rest of the fixture. Read again.

    Everything it saw goes to <Results>\rehearsal.json; done.txt is written last.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Package,
    [Parameter(Mandatory)][string]$Fixture,
    [string]$AccountName = 'SmokeAltOne',
    [long]$UserId = 9000000000002,
    # The last fixture line of the first write, and of the second (0: no second write).
    [int]$FirstCut = 0,
    [int]$SecondCut = 0,
    # What the row must show after each write, as regular expressions; '' means the row must show
    # no sentence from the client log at all.
    [string]$ExpectFirst = '',
    [string]$ExpectSecond = '',
    [string]$Kit = 'C:\kit',
    [string]$Results = 'C:\results',
    [int]$ReadTimeoutSeconds = 90
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$script:ExpectedIdentity = '626LabsLLC.RoRoRoBlox'
$script:ProcessName = 'ROROROblox.App'
. (Join-Path $Kit 'repo\scripts\smoke\installed.ps1')
. (Join-Path $Kit 'repo\scripts\smoke\uia-windows.ps1')

$steps = New-Object System.Collections.Generic.List[object]
$record = [ordered]@{ package = (Split-Path $Package -Leaf); fixture = (Split-Path $Fixture -Leaf); account = $AccountName; userId = $UserId; verdict = 'not-finished'; reason = ''; steps = $steps }
$started = Get-Date

function Add-Step {
    param([string]$Name, [string]$Status, [string]$Detail)
    $steps.Add([pscustomobject]@{ name = $Name; status = $Status; detail = $Detail; atSeconds = [math]::Round(((Get-Date) - $started).TotalSeconds, 1) })
    Write-Host ("  {0,-5} {1}: {2}" -f $Status, $Name, $Detail)
}

function Complete-Run {
    param([string]$Verdict, [string]$Reason)
    $record.verdict = $Verdict; $record.reason = $Reason
    New-Item -ItemType Directory -Path $Results -Force | Out-Null
    ($record | ConvertTo-Json -Depth 8) | Set-Content -LiteralPath (Join-Path $Results 'rehearsal.json') -Encoding utf8
    Write-Host "${Verdict}: $Reason"
    Set-Content -LiteralPath (Join-Path $Results 'done.txt') -Value (Get-Date -Format o)
    exit $(switch ($Verdict) { 'held' { 0 } 'refused' { 1 } default { 2 } })
}

function Read-Shared {
    param([string]$Path)
    $fs = [IO.File]::Open($Path, 'Open', 'Read', 'ReadWrite,Delete')
    try { $r = New-Object IO.StreamReader($fs); return $r.ReadToEnd() } finally { $fs.Dispose() }
}

function Get-AppLog {
    param([string]$DataFolder)
    $dir = Join-Path $DataFolder 'logs'
    if (-not (Test-Path -LiteralPath $dir)) { return '' }
    $text = ''
    foreach ($f in @(Get-ChildItem -LiteralPath $dir -File | Sort-Object LastWriteTimeUtc)) { try { $text += (Read-Shared $f.FullName) + "`n" } catch { } }
    return $text
}

function Get-ElementNames {
    # Every named element under a window, in the raw view: a TextBlock inside a row's template is
    # not in the control view. The raw view also lists what is on the window and hidden (a
    # collapsed button is there, off screen), so each element says whether it is on screen, and
    # which list row it sits in (0: none).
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

# What a row can say that only the client log puts there (English; the sandbox is en-US).
$script:LandingWords = 'Human check|Clear it in the Roblox app|Roblox refused this client|Roblox disconnected this client|The human check went unanswered|Roblox lost the connection|Launch this account by following'

function Read-Row {
    # What the client log put on the main window now. Landing: on screen, in the account's own
    # row. Elsewhere: on screen in any other place (another account's row must stay silent).
    # Hidden: on the window and not shown, counted so the record says the reader saw them.
    param([int]$ProcessId)
    $main = @(Get-AppWindowCensus -ProcessId $ProcessId) | Where-Object { $_.Aid -eq 'MainWindow' } | Select-Object -First 1
    if (-not $main) { return [pscustomobject]@{ Landing = @(); Elsewhere = @(); Hidden = 0; All = @(); AccountRow = 0; Rows = 0 } }
    $all = @(Get-ElementNames -Root $main.Element)
    # The account's name is on the window more than once (its own row, and lists that name every
    # account). Its row is the list item naming it that holds the most.
    $candidates = @($all | Where-Object { $_.row -gt 0 -and $_.name -ceq $AccountName } | ForEach-Object { $_.row } | Select-Object -Unique)
    $accountRow = 0
    $most = -1
    foreach ($candidate in $candidates) {
        $size = @($all | Where-Object { $_.row -eq $candidate }).Count
        if ($size -gt $most) { $most = $size; $accountRow = [int]$candidate }
    }
    $matches_ = @($all | Where-Object { $_.name -match $script:LandingWords })
    $landing = @($matches_ | Where-Object { $_.shown -and $accountRow -gt 0 -and $_.row -eq $accountRow } | ForEach-Object { "$($_.type): $($_.name)" })
    $elsewhere = @($matches_ | Where-Object { $_.shown -and ($accountRow -eq 0 -or $_.row -ne $accountRow) } | ForEach-Object { "row $($_.row) $($_.type): $($_.name)" })
    $rows = @($all | Where-Object { $_.row -gt 0 } | ForEach-Object { $_.row } | Select-Object -Unique).Count
    return [pscustomobject]@{ Landing = $landing; Elsewhere = $elsewhere; Hidden = @($matches_ | Where-Object { -not $_.shown }).Count; All = $all; AccountRow = $accountRow; Rows = $rows }
}

function Wait-ForRow {
    # Waits for the account's row to match. For '' it watches the whole time and wants the client
    # log to have put nothing on the window.
    param([int]$ProcessId, [string]$Expect, [int]$TimeoutSeconds)
    $sw = [Diagnostics.Stopwatch]::StartNew()
    $last = $null
    while ($sw.Elapsed.TotalSeconds -lt $TimeoutSeconds) {
        $last = Read-Row -ProcessId $ProcessId
        $text = $last.Landing -join ' | '
        if ($Expect -and $text -match $Expect) { return [pscustomobject]@{ Hit = ($last.Elsewhere.Count -eq 0); Seconds = $sw.Elapsed.TotalSeconds; Row = $last } }
        if (-not $Expect -and ($last.Landing.Count -gt 0 -or $last.Elsewhere.Count -gt 0)) { return [pscustomobject]@{ Hit = $false; Seconds = $sw.Elapsed.TotalSeconds; Row = $last } }
        Start-Sleep -Seconds 2
    }
    return [pscustomobject]@{ Hit = ((-not $Expect) -and $last.AccountRow -gt 0); Seconds = $sw.Elapsed.TotalSeconds; Row = $last }
}

function Format-Read {
    param($Read)
    $row = $Read.Row
    $said = if ($row.Landing.Count) { $row.Landing -join ' | ' } else { 'nothing from the client log' }
    $other = if ($row.Elsewhere.Count) { "; OUTSIDE THE ROW: $($row.Elsewhere -join ' | ')" } else { '' }
    return ("after {0:n0} s, row {1} of {2}: {3}{4} ({5} more on the window and hidden)" -f $Read.Seconds, $row.AccountRow, $row.Rows, $said, $other, $row.Hidden)
}

$stamp = '^(\d{4}-\d\d-\d\dT\d\d:\d\d:\d\d\.\d{3}Z)(,.*)$'
function Get-LineTime {
    param([string]$Line)
    if ($Line -notmatch $stamp) { return $null }
    return [datetime]::ParseExact($Matches[1], 'yyyy-MM-ddTHH:mm:ss.fffZ', [Globalization.CultureInfo]::InvariantCulture, [Globalization.DateTimeStyles]'AssumeUniversal,AdjustToUniversal')
}
function Set-LineTime {
    param([string]$Line, [datetime]$At)
    if ($Line -notmatch $stamp) { return $Line }
    return $At.ToString('yyyy-MM-ddTHH:mm:ss.fff', [Globalization.CultureInfo]::InvariantCulture) + 'Z' + $Matches[2]
}

try {
    # ---- 0. Where this may run.
    $robloxFolder = Join-Path $env:LOCALAPPDATA 'Roblox'
    $realData = Join-Path $env:LOCALAPPDATA 'ROROROblox'
    $refusal = $null
    if (Test-Path -LiteralPath $robloxFolder) { $refusal = "this machine has a Roblox folder ($robloxFolder). The stand-in never runs beside a real Roblox." }
    elseif (Test-Path -LiteralPath $realData) { $refusal = "this machine has a RoRoRo data folder ($realData)." }
    elseif (@(Get-Process -Name 'RobloxPlayerBeta', $script:ProcessName -ErrorAction SilentlyContinue).Count -gt 0) { $refusal = 'a Roblox client or a RoRoRo is running.' }
    elseif (@(Get-RoRoRoPackages).Count -gt 0) { $refusal = 'a RoRoRo package is installed.' }
    if ($refusal) { Add-Step 'Where it runs' 'STOP' $refusal; Complete-Run 'could-not-run' $refusal }
    Add-Step 'Where it runs' 'OK' "no Roblox, no RoRoRo; user $env:USERNAME on $env:COMPUTERNAME"

    $fixtureLines = @(Get-Content -LiteralPath $Fixture)
    if ($FirstCut -le 0) { $FirstCut = $fixtureLines.Count }
    if ($FirstCut -gt $fixtureLines.Count -or $SecondCut -gt $fixtureLines.Count -or ($SecondCut -gt 0 -and $SecondCut -le $FirstCut)) { Complete-Run 'could-not-run' "the cuts ($FirstCut, $SecondCut) do not fit a fixture of $($fixtureLines.Count) lines" }
    if (-not (Get-LineTime $fixtureLines[$FirstCut - 1])) { Complete-Run 'could-not-run' "fixture line $FirstCut has no time" }

    # ---- 1. Install, and seed the package's own data folder.
    Initialize-UiaWindows
    $signer = Get-PackageSigner -Path $Package
    if (-not $signer.Signed) { Complete-Run 'could-not-run' 'the package is not signed' }
    Set-SignerTrust -Certificate $signer.Certificate -Trusted $true
    $install = Invoke-Appx "Add-AppxPackage -Path $(ConvertTo-QuotedLiteral $Package)"
    if ($install.ExitCode -ne 0) { Add-Step 'Install' 'STOP' ($install.Output -join ' '); Complete-Run 'could-not-run' 'the package did not install' }
    $pkg = @(Get-RoRoRoPackages) | Select-Object -First 1
    $family = [string]$pkg.PackageFamilyName
    Add-Step 'Install' 'OK' "$($pkg.PackageFullName)"
    $record.packageFullName = [string]$pkg.PackageFullName

    $dataFolder = Join-Path $env:LOCALAPPDATA "Packages\$family\LocalCache\Local\ROROROblox"
    New-Item -ItemType Directory -Path $dataFolder -Force | Out-Null
    $seedOut = @(& (Join-Path $Kit 'seed\SmokeSeed.exe') $dataFolder 2>&1 | ForEach-Object { "$_" })
    if ($LASTEXITCODE -ne 0) { Add-Step 'Seed' 'STOP' ($seedOut -join ' '); Complete-Run 'could-not-run' 'the made-up profile could not be written into the package data folder' }
    Add-Step 'Seed' 'OK' (($seedOut | Select-Object -Last 1) -replace [regex]::Escape($env:LOCALAPPDATA), '%LOCALAPPDATA%')

    # ---- 2. The stand-in. Compiled here, by this machine's own Windows PowerShell.
    $work = Join-Path $env:TEMP 'rororo-standin'
    New-Item -ItemType Directory -Path $work -Force | Out-Null
    $standInExe = Join-Path $work 'RobloxPlayerBeta.exe'
    $compile = Invoke-Appx ("Add-Type -TypeDefinition (Get-Content -LiteralPath $(ConvertTo-QuotedLiteral (Join-Path $Kit 'standin\StandIn.cs')) -Raw) -OutputAssembly $(ConvertTo-QuotedLiteral $standInExe) -OutputType WindowsApplication -ReferencedAssemblies System.Windows.Forms, System.Drawing")
    if ($compile.ExitCode -ne 0 -or -not (Test-Path -LiteralPath $standInExe)) { Add-Step 'Stand-in' 'STOP' ($compile.Output -join ' '); Complete-Run 'could-not-run' 'the stand-in did not compile' }
    $title = "Roblox - $AccountName"
    $standIn = Start-Process -FilePath $standInExe -ArgumentList "`"$title`"" -PassThru
    $sw = [Diagnostics.Stopwatch]::StartNew()
    while ($sw.Elapsed.TotalSeconds -lt 20) { $standIn.Refresh(); if ($standIn.HasExited -or $standIn.MainWindowTitle) { break }; Start-Sleep -Milliseconds 250 }
    if ($standIn.HasExited -or $standIn.MainWindowTitle -ne $title) { Add-Step 'Stand-in' 'STOP' "exited: $($standIn.HasExited); title '$($standIn.MainWindowTitle)'"; Complete-Run 'could-not-run' 'the stand-in did not open its window' }
    Add-Step 'Stand-in' 'OK' "pid $($standIn.Id), process name $($standIn.ProcessName), window '$title'"

    # ---- 3. RoRoRo, by its identity. The leftover-clients dialog is answered with Continue only.
    $app = Start-InstalledInstance -Target "$family!ROROROblox" -TimeoutSeconds 45
    if (-not $app) { Complete-Run 'could-not-run' 'RoRoRo did not start' }
    $pressed = New-Object System.Collections.Generic.List[string]
    $seenWindows = New-Object System.Collections.Generic.List[string]
    $sw = [Diagnostics.Stopwatch]::StartNew()
    $mainAlone = $false
    while ($sw.Elapsed.TotalSeconds -lt 90 -and -not $app.HasExited) {
        $census = @(Get-AppWindowCensus -ProcessId $app.Id)
        $others = @($census | Where-Object { $_.Aid -ne 'MainWindow' })
        foreach ($w in $others) {
            $label = "$($w.Class) '$($w.Name)'"
            if (-not $seenWindows.Contains($label)) { $seenWindows.Add($label) }
            $buttons = @($w.Element.FindAll([System.Windows.Automation.TreeScope]::Descendants, (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty, [System.Windows.Automation.ControlType]::Button))))
            $continue = $buttons | Where-Object { $_.Current.Name -ceq 'Continue' } | Select-Object -First 1
            if ($continue -and $w.Enabled) {
                $names = @($buttons | ForEach-Object { $_.Current.Name } | Where-Object { $_ }) -join ', '
                $continue.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
                $pressed.Add("Continue on '$($w.Name)' (its buttons: $names)")
                Start-Sleep -Milliseconds 800
            }
        }
        if (@($census | Where-Object { $_.Aid -eq 'MainWindow' }).Count -gt 0 -and $others.Count -eq 0) { $mainAlone = $true; break }
        Start-Sleep -Milliseconds 400
    }
    if ($app.HasExited) { Add-Step 'RoRoRo start' 'STOP' "exited with $($app.ExitCode)"; Complete-Run 'refused' 'RoRoRo exited during start-up with the stand-in running' }
    if (-not $mainAlone) {
        $closed = @(Close-ExtraWindows -ProcessId $app.Id)
        Add-Step 'RoRoRo start' 'NOTE' "windows that stayed and were closed by their own close: $($closed -join ', ')"
    }
    Add-Step 'RoRoRo start' 'OK' ("main window after {0:n1} s; windows seen: {1}; pressed: {2}" -f $sw.Elapsed.TotalSeconds, $(if ($seenWindows.Count) { $seenWindows -join '; ' } else { 'none' }), $(if ($pressed.Count) { $pressed -join '; ' } else { 'nothing' }))

    # ---- 4. The attach, then the client log.
    $attachPattern = "Re-attached pid $($standIn.Id) to account"
    $sw = [Diagnostics.Stopwatch]::StartNew()
    $attached = $false
    while ($sw.Elapsed.TotalSeconds -lt 60) { if ((Get-AppLog $dataFolder) -match [regex]::Escape($attachPattern)) { $attached = $true; break }; Start-Sleep -Milliseconds 300 }
    if (-not $attached) {
        $tail = @((Get-AppLog $dataFolder) -split "`n" | Where-Object { $_ -match 'Roblox|leftover|attach|scan' } | Select-Object -Last 12) -join ' // '
        Add-Step 'Attach' 'STOP' "RoRoRo's log never said it attached to pid $($standIn.Id). Lines near it: $tail"
        $record.appLogTail = @((Get-AppLog $dataFolder) -split "`n" | Select-Object -Last 80)
        Complete-Run 'refused' 'the startup scan did not attach to the stand-in'
    }
    $attachSeenAt = [datetime]::UtcNow
    Add-Step 'Attach' 'OK' ("RoRoRo's log: '$attachPattern' ({0:n1} s after the main window stood alone)" -f $sw.Elapsed.TotalSeconds)

    $logDir = Join-Path $robloxFolder 'logs'
    New-Item -ItemType Directory -Path $logDir -Force | Out-Null
    $now = [datetime]::UtcNow
    $logPath = Join-Path $logDir ("0.750.0.7500000_{0}_Player_5A0CE_last.log" -f $now.ToString('yyyyMMddTHHmmssZ'))
    $firstTime = Get-LineTime $fixtureLines[$FirstCut - 1]
    $delta = $now - $firstTime
    $written = New-Object System.Collections.Generic.List[string]
    for ($i = 0; $i -lt $FirstCut; $i++) {
        $line = $fixtureLines[$i] -replace 'userid:1000000001\b', "userid:$UserId"
        $t = Get-LineTime $line
        if ($t) { $line = Set-LineTime $line ($t + $delta) }
        $written.Add($line)
    }
    [IO.File]::WriteAllLines($logPath, $written)
    Add-Step 'Client log, first write' 'OK' ("{0} lines of {1}, created {2:n1} s after the attach line was seen; last line {3}" -f $FirstCut, (Split-Path $Fixture -Leaf), ([datetime]::UtcNow - $attachSeenAt).TotalSeconds, ($written[$written.Count - 1].Substring(0, [math]::Min(150, $written[$written.Count - 1].Length))))

    # ---- 5. The row. With nothing expected, wait for RoRoRo to say it bound the log, then
    # watch past its next read: silence before the log was read is not an answer.
    if (-not $ExpectFirst) {
        $sw = [Diagnostics.Stopwatch]::StartNew()
        while ($sw.Elapsed.TotalSeconds -lt $ReadTimeoutSeconds -and (Get-AppLog $dataFolder) -notmatch 'Client log bound to account') { Start-Sleep -Seconds 1 }
        Add-Step 'Wait for the bind' $(if ((Get-AppLog $dataFolder) -match 'Client log bound to account') { 'OK' } else { 'MISS' }) ("{0:n0} s" -f $sw.Elapsed.TotalSeconds)
    }
    $first = Wait-ForRow -ProcessId $app.Id -Expect $ExpectFirst -TimeoutSeconds $(if ($ExpectFirst) { $ReadTimeoutSeconds } else { 45 })
    $record.firstRead = [ordered]@{ expect = $ExpectFirst; hit = $first.Hit; seconds = [math]::Round($first.Seconds, 1); landing = @($first.Row.Landing); elsewhere = @($first.Row.Elsewhere); hidden = $first.Row.Hidden; accountRow = $first.Row.AccountRow; rows = $first.Row.Rows }
    Add-Step 'Row, first read' $(if ($first.Hit) { 'OK' } else { 'MISS' }) (Format-Read $first)

    $second = $null
    if ($SecondCut -gt 0) {
        $now2 = [datetime]::UtcNow
        $lastTime = Get-LineTime $fixtureLines[$SecondCut - 1]
        $span = ($lastTime - $firstTime).TotalSeconds
        $k = if ($span -gt 0) { ($now2 - $now).TotalSeconds / $span } else { 0 }
        $more = New-Object System.Collections.Generic.List[string]
        for ($i = $FirstCut; $i -lt $SecondCut; $i++) {
            $line = $fixtureLines[$i] -replace 'userid:1000000001\b', "userid:$UserId"
            $t = Get-LineTime $line
            if ($t) { $line = Set-LineTime $line ($now.AddSeconds(($t - $firstTime).TotalSeconds * $k)) }
            $more.Add($line)
        }
        [IO.File]::AppendAllLines($logPath, $more)
        Add-Step 'Client log, second write' 'OK' ("{0} more lines, through fixture line {1}; {2:n0} s of the real session pressed into {3:n0} s" -f $more.Count, $SecondCut, $span, ($now2 - $now).TotalSeconds)
        $second = Wait-ForRow -ProcessId $app.Id -Expect $ExpectSecond -TimeoutSeconds $ReadTimeoutSeconds
        $record.secondRead = [ordered]@{ expect = $ExpectSecond; hit = $second.Hit; seconds = [math]::Round($second.Seconds, 1); landing = @($second.Row.Landing); elsewhere = @($second.Row.Elsewhere); hidden = $second.Row.Hidden }
        Add-Step 'Row, second read' $(if ($second.Hit) { 'OK' } else { 'MISS' }) (Format-Read $second)
    }

    # ---- What RoRoRo itself wrote about it, and the files.
    $appLog = Get-AppLog $dataFolder
    $record.appLogLines = @($appLog -split "`n" | Where-Object { $_ -match 'Client log|client log|Re-attached|leftover|Leftover|Roblox''s client log|joined a game' } | ForEach-Object { $_.Trim() } | Select-Object -Last 30)
    $record.namedOnWindow = @($(if ($second) { $second.Row.All } else { $first.Row.All }) | Where-Object { $_.type -in 'Text', 'Button' -and $_.row -gt 0 } | Select-Object -First 400)
    New-Item -ItemType Directory -Path $Results -Force | Out-Null
    Set-Content -LiteralPath (Join-Path $Results 'rororo-log.txt') -Value $appLog -Encoding utf8
    Copy-Item -LiteralPath $logPath -Destination (Join-Path $Results 'client-log-as-written.log') -Force

    $ok = $first.Hit -and ($null -eq $second -or $second.Hit)
    $bound = $appLog -match 'Client log bound to account'
    $record.clientLogBound = [bool]$bound
    if (-not $bound) {
        # A row that says nothing proves nothing unless RoRoRo was reading the log.
        Add-Step 'Bind' 'MISS' 'RoRoRo never logged that it bound the client log to the account'
        Complete-Run 'refused' 'the client log was never bound to the account, so what the row showed (or did not) says nothing'
    }
    Add-Step 'Bind' 'OK' (@($appLog -split "`n" | Where-Object { $_ -match 'Client log bound to account' } | Select-Object -Last 1) -join '').Trim().Substring(0, 60)
    if ($ok) { Complete-Run 'held' ("the installed package showed what was expected after each write ({0})" -f $(if ($ExpectFirst) { 'the row spoke' } else { 'the row said nothing' })) }
    Complete-Run 'refused' 'the row did not show what was expected; rehearsal.json has what it showed and what RoRoRo logged'
}
catch {
    Add-Step 'Unexpected' 'STOP' ("{0} (line {1})" -f $_.Exception.Message, $_.InvocationInfo.ScriptLineNumber)
    Complete-Run 'could-not-run' 'the rehearsal script itself failed'
}
