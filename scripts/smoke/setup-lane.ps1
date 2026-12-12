#Requires -Version 7.0
<#
.SYNOPSIS
    Runs the Velopack Setup.exe in Windows Sandbox: installs it, starts what it installed,
    and removes it. The owner's PC is the host and is not touched.

.DESCRIPTION
    The direct-download channel is RORORO-win-Setup.exe, built by release.yml when the tag is
    pushed and attached to the drafted release. The Store packages and the sideload file are
    started before a release by the other lanes; until 2026-12-11 nothing started the Setup.

    This script builds a small kit (the Setup, scripts/smoke/setup-installed.ps1 and the log
    allow-list), starts a sandbox that sees the kit read-only, runs setup-installed.ps1 there
    under the Windows PowerShell a sandbox comes with, waits for its report, and ends the
    sandbox. The report is filed under -OutDir as <Setup name>.setup.json (with a .md), and
    the app's own log of the two starts beside it under setup-logs\.

    Exit 0  the Setup installed, the installed app started and exited cleanly twice, and the
            uninstall took away what it must.
    Exit 1  a check failed. The report names it.
    Exit 2  could not run: no Windows Sandbox, one is already running, no Setup file, or the
            sandbox never finished. Never a pass.

    What it does on this PC, and nothing else:
      - It opens the Windows Sandbox window on the desktop for the length of the run (about
        two minutes). A sandbox with no window has no logon session and runs nothing.
      - It writes a kit folder and a results folder under %TEMP%, and the report under -OutDir.
      - It ends only the sandbox it started, by its id.
    The sandbox has no network, no clipboard and no devices. Nothing in it reaches this PC
    except the results folder. The Setup is never run on this PC.

    The Setup exists only after the tag is pushed, so this lane sits late: after release.yml
    has drafted the release, before GitHub Latest (docs/store/release-playbook.md, Phase 6).

    Measured 2026-12-11 on the shipped 1.44.0.0 Setup:
    docs/cart-runs/2026-12-11-release-smoke-gate/known-answers.md, "The Setup file".

.EXAMPLE
    gh release download v1.45.0.0 --pattern RORORO-win-Setup.exe --dir dist/setup-1.45.0.0
    pwsh scripts/smoke/setup-lane.ps1 -Setup dist/setup-1.45.0.0/RORORO-win-Setup.exe -Version 1.45.0.0 -RequireTagCommit
#>
[CmdletBinding()]
param(
    [string]$Setup,
    [string]$Version,
    # The ref whose commit the binary should be stamped with. Default: v<Version>. It is read
    # here, on the host: the sandbox has no clone.
    [string]$Tag,
    [switch]$RequireTagCommit,
    [string]$OutDir,
    [int]$TimeoutMinutes = 12,
    [int]$MemoryMB = 4096,
    # Keep the kit and the raw results folder, and say where they are.
    [switch]$KeepKit,
    [switch]$SelfTest
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

#region Pure parts (covered by -SelfTest)

function Test-VersionShape { param([string]$Value) return $Value -match '^\d+\.\d+\.\d+\.0$' }

function Get-SetupSandboxConfig {
    # The sandbox's configuration, as the one line of XML `wsb start --config` takes. The kit is
    # read-only in the sandbox; the results folder is the only thing it can write on this PC.
    param([string]$KitFolder, [string]$ResultsFolder, [int]$MemoryMB)
    $esc = { param([string]$t) [Security.SecurityElement]::Escape($t) }
    return ('<Configuration>' +
        '<Networking>Disable</Networking><ClipboardRedirection>Disable</ClipboardRedirection><PrinterRedirection>Disable</PrinterRedirection>' +
        '<AudioInput>Disable</AudioInput><VideoInput>Disable</VideoInput>' +
        "<MemoryInMB>$MemoryMB</MemoryInMB>" +
        '<MappedFolders>' +
        "<MappedFolder><HostFolder>$(& $esc $KitFolder)</HostFolder><SandboxFolder>C:\kit</SandboxFolder><ReadOnly>true</ReadOnly></MappedFolder>" +
        "<MappedFolder><HostFolder>$(& $esc $ResultsFolder)</HostFolder><SandboxFolder>C:\results</SandboxFolder><ReadOnly>false</ReadOnly></MappedFolder>" +
        '</MappedFolders>' +
        '<LogonCommand><Command>powershell.exe -NoProfile -ExecutionPolicy Bypass -File C:\kit\run.ps1</Command></LogonCommand>' +
        '</Configuration>')
}

function Get-SetupRunScript {
    # What the sandbox runs at logon, under the Windows PowerShell it comes with.
    param([string]$SetupName, [string]$Version, [string]$ExpectedCommit, [string]$ExpectedCommitName, [bool]$RequireTagCommit)
    $laneArgs = "-Setup 'C:\kit\$SetupName' -Version '$Version' -OutDir 'C:\results\report' -AllowList 'C:\kit\log-allowlist.json'"
    if ($ExpectedCommit) { $laneArgs += " -ExpectedCommit '$ExpectedCommit' -ExpectedCommitName '$ExpectedCommitName'" }
    if ($RequireTagCommit) { $laneArgs += ' -RequireTagCommit' }
    return @(
        '$ErrorActionPreference = ''Continue'''
        'New-Item -ItemType Directory -Force C:\results | Out-Null'
        "& powershell.exe -NoProfile -ExecutionPolicy Bypass -File C:\kit\setup-installed.ps1 $laneArgs *> C:\results\console.txt"
        'Set-Content -Path C:\results\exit.txt -Value $LASTEXITCODE'
        'Set-Content -Path C:\results\done.txt -Value (Get-Date -Format o)'
    ) -join "`r`n"
}

function Get-SandboxId {
    # `wsb start` prints the new sandbox's id among its lines; `wsb list` prints one id a line.
    param([string[]]$Lines)
    foreach ($line in @($Lines)) { if ($line -match '([0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12})') { return $Matches[1] } }
    return ''
}

function Get-SetupLaneAnswer {
    # The sandbox's answer, from what it left in the results folder. Anything short of a
    # finished run with a readable report about these bytes is "could not run", never a pass.
    param([bool]$Finished, [string]$ExitText, $Report, [string]$Sha256, [int]$TimeoutMinutes)
    if (-not $Finished) { return [pscustomobject]@{ Exit = 2; Line = "COULD NOT RUN: the sandbox did not finish in $TimeoutMinutes minutes. Nothing can be said about the Setup." } }
    $code = -1
    if (-not [int]::TryParse(([string]$ExitText).Trim(), [ref]$code) -or $code -notin 0, 1, 2) { return [pscustomobject]@{ Exit = 2; Line = "COULD NOT RUN: the lane in the sandbox left no exit code ('$ExitText')." } }
    if (-not $Report) { return [pscustomobject]@{ Exit = 2; Line = "COULD NOT RUN: the lane in the sandbox exited $code and left no report." } }
    $verdict = [string]$Report.verdict
    $theirs = if ($Report.PSObject.Properties['setupSha256']) { [string]$Report.setupSha256 } else { '' }
    if ($code -ne 2 -and $theirs -ne $Sha256) { return [pscustomobject]@{ Exit = 2; Line = "COULD NOT RUN: the report is about other bytes (sha256 '$theirs'), not the Setup handed over ($Sha256)." } }
    if ($code -eq 0 -and $verdict -ne 'pass') { return [pscustomobject]@{ Exit = 1; Line = "FAIL: the lane exited 0 but its report says '$verdict'." } }
    $word = switch ($code) { 0 { 'PASS' } 1 { 'FAIL' } default { 'COULD NOT RUN' } }
    return [pscustomobject]@{ Exit = $code; Line = "${word}: $($Report.reason)" }
}

function Get-LogLinePattern {
    # The line of a script that holds the log-line pattern, trimmed. The Setup lane reads the
    # app's log with a copy of the smoke's reader, because it runs where PowerShell 7 is not.
    param([string]$ScriptText)
    foreach ($line in ($ScriptText -split "`r?`n")) { if ($line -match '^\s*if \(\$Line -match ''\^\\d\{4\}') { return $line.Trim() } }
    return ''
}

#endregion

#region SelfTest

function Invoke-SelfTest {
    $failures = New-Object System.Collections.Generic.List[string]
    function Assert-That { param([bool]$Condition, [string]$Message) if (-not $Condition) { $failures.Add($Message) } }

    $cfg = Get-SetupSandboxConfig -KitFolder 'C:\Temp\a & b\kit' -ResultsFolder 'C:\Temp\results' -MemoryMB 4096
    $xml = $null
    try { $xml = [xml]$cfg } catch { }
    Assert-That ($null -ne $xml) 'the configuration is well-formed XML, with an ampersand in a path'
    if ($xml) {
        $folders = @($xml.Configuration.MappedFolders.MappedFolder)
        Assert-That ($folders.Count -eq 2 -and $folders[0].HostFolder -ceq 'C:\Temp\a & b\kit' -and $folders[0].ReadOnly -ceq 'true') 'the kit is mapped read-only, its path intact'
        Assert-That ($folders[1].SandboxFolder -ceq 'C:\results' -and $folders[1].ReadOnly -ceq 'false') 'the results folder is the one writable folder'
        Assert-That ($xml.Configuration.Networking -ceq 'Disable') 'the sandbox has no network'
        Assert-That ($xml.Configuration.MemoryInMB -ceq '4096') 'the sandbox is given its memory'
    }
    Assert-That ($cfg -notmatch "`n") 'the configuration is one line'

    $run = Get-SetupRunScript -SetupName 'RORORO-win-Setup.exe' -Version '2.5.0.0' -ExpectedCommit 'abcdef1234' -ExpectedCommitName 'v2.5.0.0' -RequireTagCommit $true
    Assert-That ($run -like "*setup-installed.ps1 -Setup 'C:\kit\RORORO-win-Setup.exe' -Version '2.5.0.0' -OutDir 'C:\results\report' -AllowList 'C:\kit\log-allowlist.json'*") 'the sandbox runs the lane on the kit''s Setup, with the allow-list'
    Assert-That ($run -like "*-ExpectedCommit 'abcdef1234' -ExpectedCommitName 'v2.5.0.0' -RequireTagCommit*") 'the commit read on the host is handed over by name, and required when asked'
    Assert-That ($run -like '*& powershell.exe *' -and $run -notlike '*pwsh*') 'it runs under the PowerShell the sandbox has'
    $run = Get-SetupRunScript -SetupName 's.exe' -Version '2.5.0.0' -ExpectedCommit '' -ExpectedCommitName '' -RequireTagCommit $false
    Assert-That ($run -notlike '*-ExpectedCommit*' -and $run -notlike '*-RequireTagCommit*') 'with no commit to hand over, none is'
    Assert-That ($run -like '*C:\results\done.txt*' -and $run.IndexOf('exit.txt') -lt $run.IndexOf('done.txt')) 'the exit code is written before the done marker'

    Assert-That ((Get-SandboxId @('Windows Sandbox environment started successfully:', 'Id: 0b1c2d3e-aaaa-bbbb-cccc-0123456789ab')) -ceq '0b1c2d3e-aaaa-bbbb-cccc-0123456789ab') 'the id is read out of the start lines'
    Assert-That ((Get-SandboxId @('nothing here')) -eq '') 'no id is no id'

    $sha = 'a' * 64
    $pass = [pscustomobject]@{ verdict = 'pass'; reason = '10 checks passed, 5 not run.'; setupSha256 = $sha }
    $fail = [pscustomobject]@{ verdict = 'fail'; reason = '1 check(s) failed: Setup exit.'; setupSha256 = $sha }
    $refused = [pscustomobject]@{ verdict = 'could-not-run'; reason = 'this machine has a Roblox folder.' }
    Assert-That ((Get-SetupLaneAnswer -Finished $true -ExitText "0`r`n" -Report $pass -Sha256 $sha -TimeoutMinutes 12).Exit -eq 0) 'a finished run that passed is 0'
    Assert-That ((Get-SetupLaneAnswer -Finished $true -ExitText '1' -Report $fail -Sha256 $sha -TimeoutMinutes 12).Exit -eq 1) 'a finished run that failed is 1'
    Assert-That ((Get-SetupLaneAnswer -Finished $true -ExitText '2' -Report $refused -Sha256 $sha -TimeoutMinutes 12).Exit -eq 2) 'a lane that refused inside is 2'
    $a = Get-SetupLaneAnswer -Finished $false -ExitText '0' -Report $pass -Sha256 $sha -TimeoutMinutes 12
    Assert-That ($a.Exit -eq 2 -and $a.Line -like '*did not finish in 12 minutes*') 'a sandbox that never finished is 2, whatever it left'
    Assert-That ((Get-SetupLaneAnswer -Finished $true -ExitText '' -Report $pass -Sha256 $sha -TimeoutMinutes 12).Exit -eq 2) 'no exit code is 2'
    Assert-That ((Get-SetupLaneAnswer -Finished $true -ExitText '7' -Report $pass -Sha256 $sha -TimeoutMinutes 12).Exit -eq 2) 'an exit code the lane never gives is 2'
    Assert-That ((Get-SetupLaneAnswer -Finished $true -ExitText '0' -Report $null -Sha256 $sha -TimeoutMinutes 12).Exit -eq 2) 'an exit code with no report is 2'
    Assert-That ((Get-SetupLaneAnswer -Finished $true -ExitText '0' -Report $fail -Sha256 $sha -TimeoutMinutes 12).Exit -eq 1) 'exit 0 with a report that does not say pass is not a pass'
    $a = Get-SetupLaneAnswer -Finished $true -ExitText '0' -Report $pass -Sha256 ('b' * 64) -TimeoutMinutes 12
    Assert-That ($a.Exit -eq 2 -and $a.Line -like '*other bytes*') 'a passing report about other bytes says nothing about these'

    # The log reader in setup-installed.ps1 is a copy of the smoke's. If one pattern moves and
    # the other does not, the Setup lane reads a log it no longer understands.
    $scriptsDir = Split-Path $PSScriptRoot -Parent
    $mine = Get-LogLinePattern (Get-Content -LiteralPath (Join-Path $PSScriptRoot 'setup-installed.ps1') -Raw)
    $theirs = Get-LogLinePattern (Get-Content -LiteralPath (Join-Path $scriptsDir 'smoke-release.ps1') -Raw)
    Assert-That ($mine -and $theirs) 'the log-line pattern is found in both scripts'
    Assert-That ($mine -ceq $theirs) 'the Setup lane reads a log line by the same pattern as the smoke'
    Assert-That ((Get-LogLinePattern "function X {`n    return 1`n}") -eq '') 'a script with no such line gives nothing'

    # The in-sandbox script's own self-test, under both PowerShells where both exist: it has to
    # run under the one a sandbox comes with.
    $inner = Join-Path $PSScriptRoot 'setup-installed.ps1'
    $shells = @((Get-Process -Id $PID).Path)
    $windowsPowerShell = Get-Command powershell.exe -ErrorAction SilentlyContinue
    if ($windowsPowerShell) { $shells += $windowsPowerShell.Source }
    foreach ($shell in $shells) {
        $out = @(& $shell -NoProfile -ExecutionPolicy Bypass -File $inner -SelfTest 2>&1 | ForEach-Object { "$_" })
        Assert-That ($LASTEXITCODE -eq 0) "setup-installed.ps1 -SelfTest passes under $(Split-Path $shell -Leaf): $(@($out | Select-Object -Last 3) -join ' ')"
    }
    $text = [IO.File]::ReadAllBytes($inner)
    Assert-That (@($text | Where-Object { $_ -gt 127 }).Count -eq 0) 'setup-installed.ps1 is ASCII: Windows PowerShell reads a file with no mark as the system code page'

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

#region The run

if (-not $Setup -or -not $Version) { throw 'give -Setup and -Version (or -SelfTest).' }
if (-not (Test-VersionShape $Version)) { throw "'$Version' is not a four-part version ending in .0" }
$scriptsDir = Split-Path $PSScriptRoot -Parent
$repoRoot = Split-Path $scriptsDir -Parent
if (-not $OutDir) { $OutDir = Join-Path $repoRoot "dist\smoke\$Version" }
if (-not $Tag) { $Tag = "v$Version" }

# ---- Preflight. Read-only. Any miss is exit 2.
$cannot = $null
$wsb = Get-Command wsb -ErrorAction SilentlyContinue
if (-not (Test-Path -LiteralPath $Setup)) { $cannot = "Setup file not found: $Setup" }
elseif (-not $wsb) { $cannot = 'Windows Sandbox is not on this PC (no wsb command). It is a Windows feature: "Windows Sandbox" under Turn Windows features on or off.' }
if (-not $cannot) {
    $Setup = (Resolve-Path -LiteralPath $Setup).Path
    $running = @(& wsb list 2>&1 | ForEach-Object { "$_" } | Where-Object { Get-SandboxId @($_) })
    if ($running.Count -gt 0) { $cannot = "a Windows Sandbox is already running ($(@($running | ForEach-Object { Get-SandboxId @($_) }) -join ', ')). This lane starts its own and ends only its own. Close that one and run again." }
}
foreach ($n in @((Join-Path $PSScriptRoot 'setup-installed.ps1'), (Join-Path $PSScriptRoot 'log-allowlist.json'))) { if (-not $cannot -and -not (Test-Path -LiteralPath $n)) { $cannot = "missing: $n" } }
$expected = ''
if (-not $cannot) {
    try { $expected = [string](& git -C $repoRoot rev-parse --verify --quiet "$Tag^{commit}" 2>$null) } catch { }
    if (-not $expected -and $RequireTagCommit) { $cannot = "$Tag names no commit in this clone, and -RequireTagCommit was given." }
}
if ($cannot) { Write-Host "COULD NOT RUN: $cannot" -ForegroundColor Yellow; exit 2 }

$stem = [IO.Path]::GetFileNameWithoutExtension($Setup)
$sha = (Get-FileHash -LiteralPath $Setup -Algorithm SHA256).Hash.ToLowerInvariant()
$work = Join-Path ([IO.Path]::GetTempPath()) ("rororo-setup-" + [Guid]::NewGuid().ToString('N').Substring(0, 12))
$kit = Join-Path $work 'kit'
$results = Join-Path $work 'results'
$id = ''
$answer = $null
Write-Host "Setup lane: $Setup"
Write-Host ("  {0:n0} bytes, sha256 {1}" -f (Get-Item -LiteralPath $Setup).Length, $sha)

try {
    # ---- The kit: the Setup, the lane's script and the allow-list. Nothing else.
    New-Item -ItemType Directory -Path $kit, $results -Force | Out-Null
    Copy-Item -LiteralPath $Setup -Destination $kit -Force
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'setup-installed.ps1'), (Join-Path $PSScriptRoot 'log-allowlist.json') -Destination $kit -Force
    Set-Content -LiteralPath (Join-Path $kit 'run.ps1') -Value (Get-SetupRunScript -SetupName (Split-Path $Setup -Leaf) -Version $Version -ExpectedCommit $expected -ExpectedCommitName $Tag -RequireTagCommit ([bool]$RequireTagCommit)) -Encoding ascii

    # ---- The sandbox. Started without a window it has no logon session and runs nothing, so
    # the window is opened; `wsb connect` holds its console, so it gets its own process.
    $sw = [Diagnostics.Stopwatch]::StartNew()
    $startLines = @(& wsb start --config (Get-SetupSandboxConfig -KitFolder $kit -ResultsFolder $results -MemoryMB $MemoryMB) 2>&1 | ForEach-Object { "$_" })
    $id = Get-SandboxId $startLines
    if (-not $id) { Write-Host "COULD NOT RUN: the sandbox did not start: $($startLines -join ' ')" -ForegroundColor Yellow; exit 2 }
    Write-Host ("  sandbox {0} started in {1:n0} s; its window is opening" -f $id, $sw.Elapsed.TotalSeconds)
    Start-Process -FilePath $wsb.Source -ArgumentList "connect --id $id" -WindowStyle Hidden

    $done = Join-Path $results 'done.txt'
    $deadline = (Get-Date).AddMinutes($TimeoutMinutes)
    while (-not (Test-Path -LiteralPath $done) -and (Get-Date) -lt $deadline) { Start-Sleep -Seconds 3 }
    $finished = Test-Path -LiteralPath $done
    Write-Host ("  the sandbox {0} after {1:n0} s" -f $(if ($finished) { 'finished' } else { 'did not finish' }), $sw.Elapsed.TotalSeconds)

    # ---- Its answer.
    $exitText = ''
    try { $exitText = Get-Content -LiteralPath (Join-Path $results 'exit.txt') -Raw } catch { }
    $report = $null
    $reportJson = Join-Path $results "report\$stem.setup.json"
    if (Test-Path -LiteralPath $reportJson) { try { $report = Get-Content -LiteralPath $reportJson -Raw | ConvertFrom-Json } catch { } }
    $console = Join-Path $results 'console.txt'
    if (Test-Path -LiteralPath $console) {
        Get-Content -LiteralPath $console | Where-Object { $_ -match '^\s+(PASS|FAIL|NOTE|NOT-RUN)\s' -or $_ -match '^(PASS|FAIL|COULD NOT RUN)' } | ForEach-Object { Write-Host "  | $_" }
    }
    $answer = Get-SetupLaneAnswer -Finished $finished -ExitText $exitText -Report $report -Sha256 $sha -TimeoutMinutes $TimeoutMinutes
    if ($report) {
        New-Item -ItemType Directory -Path $OutDir -Force | Out-Null
        foreach ($file in @(Get-ChildItem -Path (Join-Path $results "report\$stem.setup.*") -File)) { Copy-Item -LiteralPath $file.FullName -Destination $OutDir -Force }
        $logs = Join-Path $results 'report\setup-logs'
        if (Test-Path -LiteralPath $logs) { Copy-Item -LiteralPath $logs -Destination $OutDir -Recurse -Force }
        Write-Host "report: $(Join-Path $OutDir "$stem.setup.json")"
    }
}
finally {
    # Only the sandbox this script started.
    if ($id) { & wsb stop --id $id 2>&1 | Out-Null }
    if ($KeepKit) { Write-Host "kit and raw results kept: $work" }
    else { try { Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue } catch { } }
}

Write-Host ''
Write-Host $answer.Line -ForegroundColor $(switch ($answer.Exit) { 0 { 'Green' } 1 { 'Red' } default { 'Yellow' } })
exit $answer.Exit

#endregion
