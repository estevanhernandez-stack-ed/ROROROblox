#Requires -Version 7.0
<#
.SYNOPSIS
    Installs a signed RoRoRo package inside Windows Sandbox and runs the smoke's installed pass
    on it there. The owner's PC is the host and is not touched.

.DESCRIPTION
    The installed pass of scripts/smoke-release.ps1 needs a machine with no RoRoRo, and this PC
    has one. Windows Sandbox is a throwaway Windows on this PC: this script builds a small kit
    (a copy of PowerShell 7, the package, the smoke scripts), starts a sandbox that sees the kit
    read-only, runs

        smoke-release.ps1 -InstalledOnly -TrustSigner

    in it, waits for the report, and ends the sandbox. The package's signer is trusted inside
    the sandbox only, and the sandbox is gone afterwards.

    With -Rehearsal it then runs scripts/smoke/rehearse.ps1 in the same sandbox: a release's
    new surface, brought up on the installed package by a stand-in client and a client log cut
    from a fixture. Its report sits beside the smoke's as <package>.rehearsal.json. The
    sandbox has no network, which is the only place the made-up profile is ever started.

    The smoke's report is filed under -OutDir as <package>.sandbox.json (with a .md), not as
    <package>.json. That name is the local smoke's report for the same file, and until
    2026-12-11 this script wrote over it: a release that ran both kept one. The release
    gate (scripts/smoke-gate.ps1 -Release) needs both.

    For signed packages (the sideload build). The Store packages are unsigned until the Store
    signs them; .github/workflows/smoke-lane.yml registers and runs those on a runner.

    Exit 0  the installed pass passed in the sandbox (and every rehearsal, when asked for).
    Exit 1  a check failed, or a rehearsed row did not show what its file says. The report names it.
    Exit 2  could not run: no Windows Sandbox, one is already running, the package is not
            signed, or the sandbox never finished. Never a pass.

    What it does on this PC, and nothing else:
      - It opens the Windows Sandbox window on the desktop for the length of the run (a few
        minutes). A sandbox with no window has no logon session and runs nothing (measured).
      - It writes a kit folder and a results folder under %TEMP%, and the report under -OutDir.
      - It ends only the sandbox it started, by its id.
    The sandbox has no network, no clipboard and no devices. Nothing in it reaches this PC
    except the results folder.

    Measured 2026-12-11: docs/cart-runs/2026-12-11-release-smoke-gate/known-answers.md.

.EXAMPLE
    pwsh scripts/smoke/sandbox-lane.ps1 -Package dist/RORORO-Sideload-x64-1.44.0.0.msix -Version 1.44.0.0

.EXAMPLE
    pwsh scripts/smoke/sandbox-lane.ps1 -Package dist/RORORO-Sideload-x64-1.44.0.0.msix -Version 1.44.0.0 -Rehearsal scripts/smoke/rehearsals/1.44-human-check.json
#>
[CmdletBinding()]
param(
    [string]$Package,
    [string]$Version,
    # The ref whose commit the binary should be stamped with. Default: v<Version>. It is read
    # here, on the host: the sandbox has no clone.
    [string]$Tag,
    [switch]$RequireTagCommit,
    # Rehearsal files (scripts/smoke/rehearsals/*.json) to run in the sandbox after the smoke.
    # Several: one value with commas between them, which is what a command line can carry.
    [string[]]$Rehearsal,
    [string]$OutDir,
    [int]$TimeoutMinutes = 15,
    # Keep the kit and the raw results folder, and say where they are.
    [switch]$KeepKit,
    [switch]$SelfTest
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# The signature reader, shared with the smoke. Loading it changes nothing.
$script:ExpectedIdentity = '626LabsLLC.RoRoRoBlox'
. (Join-Path $PSScriptRoot 'installed.ps1')

#region Pure parts (covered by -SelfTest)

function Test-VersionShape { param([string]$Value) return $Value -match '^\d+\.\d+\.\d+\.0$' }

function Get-SandboxConfig {
    # The sandbox's configuration, as the one line of XML `wsb start --config` takes. The kit is
    # read-only in the sandbox; the results folder is the only thing it can write on this PC.
    param([string]$KitFolder, [string]$ResultsFolder)
    $esc = { param([string]$t) [Security.SecurityElement]::Escape($t) }
    return ('<Configuration>' +
        '<Networking>Disable</Networking><ClipboardRedirection>Disable</ClipboardRedirection><PrinterRedirection>Disable</PrinterRedirection>' +
        '<AudioInput>Disable</AudioInput><VideoInput>Disable</VideoInput>' +
        '<MappedFolders>' +
        "<MappedFolder><HostFolder>$(& $esc $KitFolder)</HostFolder><SandboxFolder>C:\kit</SandboxFolder><ReadOnly>true</ReadOnly></MappedFolder>" +
        "<MappedFolder><HostFolder>$(& $esc $ResultsFolder)</HostFolder><SandboxFolder>C:\results</SandboxFolder><ReadOnly>false</ReadOnly></MappedFolder>" +
        '</MappedFolders>' +
        '<LogonCommand><Command>powershell.exe -NoProfile -ExecutionPolicy Bypass -File C:\kit\run.ps1</Command></LogonCommand>' +
        '</Configuration>')
}

function Get-SandboxRunScript {
    # What the sandbox runs at logon, under the Windows PowerShell it comes with. The kit's
    # PowerShell 7 goes on the path because the smoke starts its walk with `pwsh`.
    # RehearsalNames: the rehearsal files' names, as they sit in the kit's rehearsals folder.
    param([string]$PackageName, [string]$Version, [string]$ExpectedCommit, [bool]$RequireTagCommit, [string[]]$RehearsalNames)
    $smokeArgs = "-Package 'C:\kit\$PackageName' -Version '$Version' -InstalledOnly -TrustSigner -OutDir 'C:\results\report'"
    if ($ExpectedCommit) { $smokeArgs += " -ExpectedCommit '$ExpectedCommit'" }
    if ($RequireTagCommit) { $smokeArgs += ' -RequireTagCommit' }
    $lines = @(
        '$ErrorActionPreference = ''Continue'''
        '$env:PATH = "C:\kit\pwsh;$env:PATH"'
        '$env:PSExecutionPolicyPreference = ''Bypass'''
        'New-Item -ItemType Directory -Force C:\results | Out-Null'
        "& C:\kit\pwsh\pwsh.exe -NoProfile -ExecutionPolicy Bypass -File C:\kit\repo\scripts\smoke-release.ps1 $smokeArgs *> C:\results\console.txt"
        'Set-Content -Path C:\results\exit.txt -Value $LASTEXITCODE'
    )
    $names = @($RehearsalNames | Where-Object { $_ })
    if ($names.Count -gt 0) {
        # After the smoke, which has removed the package it installed: the rehearsal installs it again.
        $files = @($names | ForEach-Object { "'C:\kit\rehearsals\$_'" }) -join ', '
        $lines += "& C:\kit\pwsh\pwsh.exe -NoProfile -ExecutionPolicy Bypass -File C:\kit\repo\scripts\smoke\rehearse.ps1 -Package 'C:\kit\$PackageName' -Rehearsal $files -FixtureRoot 'C:\kit\repo' -SeederExe 'C:\kit\seed\SmokeSeed.exe' -OutDir 'C:\results\report' *> C:\results\rehearsal-console.txt"
        $lines += 'Set-Content -Path C:\results\rehearsal-exit.txt -Value $LASTEXITCODE'
    }
    $lines += 'Set-Content -Path C:\results\done.txt -Value (Get-Date -Format o)'
    return $lines -join "`r`n"
}

function Get-SandboxId {
    # `wsb start` prints the new sandbox's id among its lines; `wsb list` prints one id a line.
    param([string[]]$Lines)
    foreach ($line in @($Lines)) { if ($line -match '([0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12})') { return $Matches[1] } }
    return ''
}

function Get-LaneAnswer {
    # The sandbox's answer, from what it left in the results folder. Anything short of a
    # finished run with a readable report is "could not run", never a pass.
    param([bool]$Finished, [string]$ExitText, $Report, [int]$TimeoutMinutes)
    if (-not $Finished) { return [pscustomobject]@{ Exit = 2; Line = "COULD NOT RUN: the sandbox did not finish in $TimeoutMinutes minutes. Nothing can be said about the package." } }
    $code = -1
    if (-not [int]::TryParse(([string]$ExitText).Trim(), [ref]$code) -or $code -notin 0, 1, 2) { return [pscustomobject]@{ Exit = 2; Line = "COULD NOT RUN: the smoke in the sandbox left no exit code ('$ExitText')." } }
    if (-not $Report) { return [pscustomobject]@{ Exit = 2; Line = "COULD NOT RUN: the smoke in the sandbox exited $code and left no report." } }
    $verdict = [string]$Report.verdict
    if ($code -eq 0 -and $verdict -ne 'pass') { return [pscustomobject]@{ Exit = 1; Line = "FAIL: the smoke exited 0 but its report says '$verdict'." } }
    $word = switch ($code) { 0 { 'PASS' } 1 { 'FAIL' } default { 'COULD NOT RUN' } }
    return [pscustomobject]@{ Exit = $code; Line = "${word}: $($Report.reason)" }
}

function Get-RehearsalAnswer {
    # The rehearsal's answer, read the same way: a finished run with a readable report whose
    # verdict agrees with its exit code, or "could not run".
    param([string]$ExitText, $Report)
    $code = -1
    if (-not [int]::TryParse(([string]$ExitText).Trim(), [ref]$code) -or $code -notin 0, 1, 2) { return [pscustomobject]@{ Exit = 2; Line = "REHEARSAL COULD NOT RUN: it left no exit code ('$ExitText')." } }
    if (-not $Report) { return [pscustomobject]@{ Exit = 2; Line = "REHEARSAL COULD NOT RUN: it exited $code and left no report." } }
    $verdict = [string]$Report.verdict
    if ($code -eq 0 -and $verdict -ne 'pass') { return [pscustomobject]@{ Exit = 1; Line = "REHEARSAL FAIL: it exited 0 but its report says '$verdict'." } }
    $word = switch ($code) { 0 { 'REHEARSAL PASS' } 1 { 'REHEARSAL FAIL' } default { 'REHEARSAL COULD NOT RUN' } }
    return [pscustomobject]@{ Exit = $code; Line = "${word}: $($Report.reason)" }
}

function Join-LaneAnswers {
    # One exit for the lane: a failure anywhere is a failure; otherwise anything that could
    # not run is "could not run"; a pass needs both to have passed.
    param($Smoke, $Rehearsal)
    if (-not $Rehearsal) { return $Smoke }
    $exit = if ($Smoke.Exit -eq 1 -or $Rehearsal.Exit -eq 1) { 1 } elseif ($Smoke.Exit -eq 2 -or $Rehearsal.Exit -eq 2) { 2 } else { 0 }
    return [pscustomobject]@{ Exit = $exit; Line = "$($Smoke.Line)`n$($Rehearsal.Line)" }
}

function Get-FileList {
    # -Rehearsal as it arrives: an array from a PowerShell caller, or one string with commas
    # from `pwsh -File`, which hands a list over as a single value.
    param([string[]]$Values)
    return @(@($Values) | Where-Object { $_ } | ForEach-Object { $_ -split ',' } | ForEach-Object { $_.Trim() } | Where-Object { $_ })
}

function Get-FiledReportName {
    # The name a file from the sandbox's report folder is filed under on this PC. The smoke
    # inside writes <stem>.json, which is also what the local smoke of the same package
    # writes here; filed under that name, the later run erased the earlier one's evidence.
    # The rehearsal's file already has a name of its own.
    param([string]$FileName, [string]$Stem)
    if ($FileName -eq "$Stem.json") { return "$Stem.sandbox.json" }
    if ($FileName -eq "$Stem.md") { return "$Stem.sandbox.md" }
    return $FileName
}

function Get-RehearsalNeeds {
    # What a rehearsal file needs in the kit, or why it cannot be used. Pure given the file.
    param($File, [string]$FileName)
    $fixture = if ($null -ne $File -and $File.PSObject.Properties.Name -contains 'fixture') { [string]$File.fixture } else { '' }
    if (-not $fixture) { return [pscustomobject]@{ Problem = "$FileName names no fixture"; Fixture = '' } }
    if ([IO.Path]::IsPathRooted($fixture) -or $fixture -match '(^|[\\/])\.\.([\\/]|$)') { return [pscustomobject]@{ Problem = "$FileName names a fixture outside the repo ($fixture)"; Fixture = '' } }
    return [pscustomobject]@{ Problem = $null; Fixture = ($fixture -replace '/', '\') }
}

#endregion

#region SelfTest

function Invoke-SelfTest {
    $failures = New-Object System.Collections.Generic.List[string]
    function Assert-That { param([bool]$Condition, [string]$Message) if (-not $Condition) { $failures.Add($Message) } }

    $cfg = Get-SandboxConfig -KitFolder 'C:\Temp\a & b\kit' -ResultsFolder 'C:\Temp\results'
    $xml = $null
    try { $xml = [xml]$cfg } catch { }
    Assert-That ($null -ne $xml) 'the configuration is well-formed XML, with an ampersand in a path'
    if ($xml) {
        $folders = @($xml.Configuration.MappedFolders.MappedFolder)
        Assert-That ($folders.Count -eq 2 -and $folders[0].HostFolder -ceq 'C:\Temp\a & b\kit' -and $folders[0].ReadOnly -ceq 'true') 'the kit is mapped read-only, its path intact'
        Assert-That ($folders[1].SandboxFolder -ceq 'C:\results' -and $folders[1].ReadOnly -ceq 'false') 'the results folder is the one writable folder'
        Assert-That ($xml.Configuration.Networking -ceq 'Disable') 'the sandbox has no network'
    }
    Assert-That ($cfg -notmatch "`n") 'the configuration is one line'

    $run = Get-SandboxRunScript -PackageName 'RORORO-Sideload-x64-2.5.0.0.msix' -Version '2.5.0.0' -ExpectedCommit 'abcdef1234' -RequireTagCommit $true
    Assert-That ($run -like "*-Package 'C:\kit\RORORO-Sideload-x64-2.5.0.0.msix' -Version '2.5.0.0' -InstalledOnly -TrustSigner*") 'the sandbox runs the installed pass alone, trusting the signer there'
    Assert-That ($run -like "*-ExpectedCommit 'abcdef1234' -RequireTagCommit*") 'the commit read on the host is handed over, and required when asked'
    $run = Get-SandboxRunScript -PackageName 'p.msix' -Version '2.5.0.0' -ExpectedCommit '' -RequireTagCommit $false
    Assert-That ($run -notlike '*-ExpectedCommit*' -and $run -notlike '*-RequireTagCommit*') 'with no commit to hand over, none is'
    Assert-That ($run -like '*C:\results\done.txt*' -and $run.IndexOf('exit.txt') -lt $run.IndexOf('done.txt')) 'the exit code is written before the done marker'
    Assert-That ($run -notlike '*-Installed *' -and $run -notlike '*Remove-*' -and $run -notlike '*Stop-Process*') 'the sandbox script starts the smoke and nothing else'
    Assert-That ($run -notlike '*rehearse.ps1*' -and $run -notlike '*rehearsal-exit*') 'with no rehearsal asked for, none is run'
    $run = Get-SandboxRunScript -PackageName 'p.msix' -Version '2.5.0.0' -ExpectedCommit '' -RequireTagCommit $false -RehearsalNames @('a.json', 'b.json')
    Assert-That ($run -like "*rehearse.ps1 -Package 'C:\kit\p.msix' -Rehearsal 'C:\kit\rehearsals\a.json', 'C:\kit\rehearsals\b.json' -FixtureRoot 'C:\kit\repo' -SeederExe 'C:\kit\seed\SmokeSeed.exe' -OutDir 'C:\results\report'*") 'a rehearsal is run on the same package, from the kit, into the same report folder'
    Assert-That ($run.IndexOf('smoke-release.ps1') -lt $run.IndexOf('rehearse.ps1') -and $run.IndexOf('rehearsal-exit.txt') -gt $run.IndexOf('rehearse.ps1') -and $run.IndexOf('rehearsal-exit.txt') -lt $run.IndexOf('done.txt')) 'the rehearsal runs after the smoke, and its exit code is written before the done marker'
    Assert-That ($run.IndexOf('exit.txt') -lt $run.IndexOf('rehearse.ps1')) 'the smoke''s own exit code is written before the rehearsal starts'

    Assert-That ((Get-SandboxId @('Windows Sandbox environment started successfully:', 'Id: 0b1c2d3e-aaaa-bbbb-cccc-0123456789ab')) -ceq '0b1c2d3e-aaaa-bbbb-cccc-0123456789ab') 'the id is read out of the start lines'
    Assert-That ((Get-SandboxId @('nothing here')) -eq '') 'no id is no id'

    $pass = [pscustomobject]@{ verdict = 'pass'; reason = '14 checks passed, 3 not run.' }
    $fail = [pscustomobject]@{ verdict = 'fail'; reason = '1 check(s) failed: Installed walk.' }
    Assert-That ((Get-LaneAnswer -Finished $true -ExitText "0`r`n" -Report $pass -TimeoutMinutes 15).Exit -eq 0) 'a finished run that passed is 0'
    Assert-That ((Get-LaneAnswer -Finished $true -ExitText '1' -Report $fail -TimeoutMinutes 15).Exit -eq 1) 'a finished run that failed is 1'
    Assert-That ((Get-LaneAnswer -Finished $true -ExitText '2' -Report ([pscustomobject]@{ verdict = 'could-not-run'; reason = 'x' }) -TimeoutMinutes 15).Exit -eq 2) 'a run that could not run inside is 2'
    $a = Get-LaneAnswer -Finished $false -ExitText '0' -Report $pass -TimeoutMinutes 15
    Assert-That ($a.Exit -eq 2 -and $a.Line -like '*did not finish in 15 minutes*') 'a sandbox that never finished is 2, whatever it left'
    Assert-That ((Get-LaneAnswer -Finished $true -ExitText '' -Report $pass -TimeoutMinutes 15).Exit -eq 2) 'no exit code is 2'
    Assert-That ((Get-LaneAnswer -Finished $true -ExitText '7' -Report $pass -TimeoutMinutes 15).Exit -eq 2) 'an exit code the smoke never gives is 2'
    Assert-That ((Get-LaneAnswer -Finished $true -ExitText '0' -Report $null -TimeoutMinutes 15).Exit -eq 2) 'an exit code with no report is 2'
    Assert-That ((Get-LaneAnswer -Finished $true -ExitText '0' -Report $fail -TimeoutMinutes 15).Exit -eq 1) 'exit 0 with a report that does not say pass is not a pass'

    $rPass = [pscustomobject]@{ verdict = 'pass'; reason = '3 reading(s) held.' }
    $rFail = [pscustomobject]@{ verdict = 'fail'; reason = '1 step(s) did not show it.' }
    Assert-That ((Get-RehearsalAnswer -ExitText '0' -Report $rPass).Exit -eq 0) 'a rehearsal that passed is 0'
    Assert-That ((Get-RehearsalAnswer -ExitText '1' -Report $rFail).Exit -eq 1) 'a rehearsal that failed is 1'
    Assert-That ((Get-RehearsalAnswer -ExitText '' -Report $rPass).Exit -eq 2) 'a rehearsal with no exit code could not run'
    Assert-That ((Get-RehearsalAnswer -ExitText '0' -Report $null).Exit -eq 2) 'a rehearsal with no report could not run'
    Assert-That ((Get-RehearsalAnswer -ExitText '0' -Report $rFail).Exit -eq 1) 'a rehearsal that exited 0 with a failing report is not a pass'
    $s0 = [pscustomobject]@{ Exit = 0; Line = 's' }; $s1 = [pscustomobject]@{ Exit = 1; Line = 's' }; $s2 = [pscustomobject]@{ Exit = 2; Line = 's' }
    Assert-That ((Join-LaneAnswers $s0 $null).Exit -eq 0 -and (Join-LaneAnswers $s1 $null).Exit -eq 1) 'with no rehearsal the smoke''s answer stands'
    Assert-That ((Join-LaneAnswers $s0 $s0).Exit -eq 0) 'both passed is a pass'
    Assert-That ((Join-LaneAnswers $s0 $s1).Exit -eq 1 -and (Join-LaneAnswers $s1 $s0).Exit -eq 1) 'a failure in either is a failure'
    Assert-That ((Join-LaneAnswers $s0 $s2).Exit -eq 2 -and (Join-LaneAnswers $s2 $s0).Exit -eq 2) 'a pass beside something that could not run is not a pass'
    Assert-That ((Join-LaneAnswers $s2 $s1).Exit -eq 1 -and (Join-LaneAnswers $s1 $s2).Exit -eq 1) 'a failure beside something that could not run is still a failure'
    Assert-That ((Join-LaneAnswers $s0 ([pscustomobject]@{ Exit = 0; Line = 'r' })).Line -ceq "s`nr") 'both lines are given'

    $needs = Get-RehearsalNeeds ([pscustomobject]@{ fixture = 'src/ROROROblox.Tests/Fixtures/ClientLogs/a.log' }) 'x.json'
    Assert-That ($null -eq $needs.Problem -and $needs.Fixture -ceq 'src\ROROROblox.Tests\Fixtures\ClientLogs\a.log') 'a fixture inside the repo is taken, by its path from the root'
    Assert-That ((Get-RehearsalNeeds ([pscustomobject]@{ fixture = '..\..\elsewhere.log' }) 'x.json').Problem -like '*outside the repo*') 'a fixture path that climbs out is refused'
    Assert-That ((Get-RehearsalNeeds ([pscustomobject]@{ fixture = 'C:\Temp\a.log' }) 'x.json').Problem -like '*outside the repo*') 'a rooted fixture path is refused'
    Assert-That ((Get-RehearsalNeeds ([pscustomobject]@{ name = 'n' }) 'x.json').Problem -like '*names no fixture*') 'a file with no fixture is refused'

    Assert-That (((Get-FileList @('a.json,b.json', ' c.json ')) -join '|') -ceq 'a.json|b.json|c.json') 'a list given with commas is taken apart, and one given as an array is kept'
    Assert-That (@(Get-FileList @()).Count -eq 0 -and @(Get-FileList @('', ' , ')).Count -eq 0) 'no rehearsal files is an empty list'
    Assert-That ((Get-FiledReportName 'p-1.0.0.0.json' 'p-1.0.0.0') -ceq 'p-1.0.0.0.sandbox.json') "the sandbox's smoke report is filed under its own name, not over the local smoke's"
    Assert-That ((Get-FiledReportName 'p-1.0.0.0.md' 'p-1.0.0.0') -ceq 'p-1.0.0.0.sandbox.md') 'and so is the page beside it'
    Assert-That ((Get-FiledReportName 'p-1.0.0.0.rehearsal.json' 'p-1.0.0.0') -ceq 'p-1.0.0.0.rehearsal.json') "the rehearsal's report keeps its name"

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

if (-not $Package -or -not $Version) { throw 'give -Package and -Version (or -SelfTest).' }
if (-not (Test-VersionShape $Version)) { throw "'$Version' is not a four-part version ending in .0" }
$scriptsDir = Split-Path $PSScriptRoot -Parent
$repoRoot = Split-Path $scriptsDir -Parent
if (-not $OutDir) { $OutDir = Join-Path $repoRoot "dist\smoke\$Version" }
if (-not $Tag) { $Tag = "v$Version" }

# ---- Preflight. Read-only. Any miss is exit 2.
$cannot = $null
$wsb = Get-Command wsb -ErrorAction SilentlyContinue
if (-not (Test-Path -LiteralPath $Package)) { $cannot = "package not found: $Package" }
elseif (-not $wsb) { $cannot = 'Windows Sandbox is not on this PC (no wsb command). It is a Windows feature: "Windows Sandbox" under Turn Windows features on or off.' }
$signer = $null
if (-not $cannot) {
    $Package = (Resolve-Path -LiteralPath $Package).Path
    $signer = Get-PackageSigner -Path $Package
    if (-not $signer.Signed) { $cannot = 'the package is not signed. This lane installs a signed package (the sideload build); the Store packages run on a runner (.github/workflows/smoke-lane.yml).' }
}
if (-not $cannot) {
    $running = @(& wsb list 2>&1 | ForEach-Object { "$_" } | Where-Object { Get-SandboxId @($_) })
    if ($running.Count -gt 0) { $cannot = "a Windows Sandbox is already running ($(@($running | ForEach-Object { Get-SandboxId @($_) }) -join ', ')). This lane starts its own and ends only its own. Close that one and run again." }
}
$needed = @(
    (Join-Path $scriptsDir 'smoke-release.ps1'), (Join-Path $scriptsDir 'capture-ui.ps1'), (Join-Path $repoRoot 'docs\ui-routes.json'),
    (Join-Path $PSScriptRoot 'installed.ps1'), (Join-Path $PSScriptRoot 'uia-windows.ps1'), (Join-Path $PSScriptRoot 'ui-language.ps1'), (Join-Path $PSScriptRoot 'log-allowlist.json'))
foreach ($n in $needed) { if (-not $cannot -and -not (Test-Path -LiteralPath $n)) { $cannot = "missing: $n" } }
# What each rehearsal needs: its fixture, the rehearsal script, the stand-in's source, and a
# seeder that can be published with its own runtime (the sandbox has no .NET).
$rehearsals = New-Object System.Collections.Generic.List[object]
foreach ($r in @(Get-FileList $Rehearsal)) {
    if ($cannot) { break }
    if (-not (Test-Path -LiteralPath $r)) { $cannot = "rehearsal file not found: $r"; break }
    $file = $null
    try { $file = Get-Content -LiteralPath $r -Raw | ConvertFrom-Json } catch { }
    $needs = Get-RehearsalNeeds $file (Split-Path $r -Leaf)
    if ($needs.Problem) { $cannot = $needs.Problem; break }
    if (-not (Test-Path -LiteralPath (Join-Path $repoRoot $needs.Fixture))) { $cannot = "$(Split-Path $r -Leaf): fixture not found: $($needs.Fixture)"; break }
    $rehearsals.Add([pscustomobject]@{ Path = (Resolve-Path -LiteralPath $r).Path; Name = (Split-Path $r -Leaf); Fixture = $needs.Fixture })
}
if (-not $cannot -and $rehearsals.Count -gt 0) {
    foreach ($n in @((Join-Path $PSScriptRoot 'rehearse.ps1'), (Join-Path $PSScriptRoot 'standin\StandIn.cs'), (Join-Path $repoRoot 'tools\SmokeSeed\SmokeSeed.csproj'))) { if (-not $cannot -and -not (Test-Path -LiteralPath $n)) { $cannot = "missing: $n" } }
    if (-not $cannot -and -not (Get-Command dotnet -ErrorAction SilentlyContinue)) { $cannot = 'a rehearsal needs the .NET SDK on this PC, to publish the seeder for the sandbox.' }
    if (-not $cannot -and @($rehearsals | Group-Object Name | Where-Object { $_.Count -gt 1 }).Count -gt 0) { $cannot = 'two rehearsal files have the same file name.' }
}
$expected = ''
if (-not $cannot) {
    try { $expected = [string](& git -C $repoRoot rev-parse --verify --quiet "$Tag^{commit}" 2>$null) } catch { }
    if (-not $expected -and $RequireTagCommit) { $cannot = "$Tag names no commit in this clone, and -RequireTagCommit was given." }
}
if ($cannot) { Write-Host "COULD NOT RUN: $cannot" -ForegroundColor Yellow; exit 2 }

$stem = [IO.Path]::GetFileNameWithoutExtension($Package)
$work = Join-Path ([IO.Path]::GetTempPath()) ("rororo-sandbox-" + [Guid]::NewGuid().ToString('N').Substring(0, 12))
$kit = Join-Path $work 'kit'
$results = Join-Path $work 'results'
$id = ''
$answer = $null
Write-Host "Sandbox lane: $Package"
Write-Host "  signed by $($signer.Certificate.Thumbprint) ($($signer.Certificate.Subject)); trusted inside the sandbox only"

try {
    # ---- The kit: PowerShell 7 as it is installed here, the package, and the smoke's own files.
    New-Item -ItemType Directory -Path (Join-Path $kit 'repo\scripts\smoke'), (Join-Path $kit 'repo\docs'), $results -Force | Out-Null
    Copy-Item -LiteralPath $PSHOME -Destination (Join-Path $kit 'pwsh') -Recurse -Force
    Copy-Item -LiteralPath $Package -Destination $kit -Force
    Copy-Item -LiteralPath (Join-Path $scriptsDir 'smoke-release.ps1'), (Join-Path $scriptsDir 'capture-ui.ps1') -Destination (Join-Path $kit 'repo\scripts') -Force
    Copy-Item -Path (Join-Path $PSScriptRoot '*') -Destination (Join-Path $kit 'repo\scripts\smoke') -Force
    Copy-Item -LiteralPath (Join-Path $repoRoot 'docs\ui-routes.json') -Destination (Join-Path $kit 'repo\docs') -Force
    if ($rehearsals.Count -gt 0) {
        New-Item -ItemType Directory -Path (Join-Path $kit 'rehearsals'), (Join-Path $kit 'repo\scripts\smoke\standin') -Force | Out-Null
        Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'standin\StandIn.cs') -Destination (Join-Path $kit 'repo\scripts\smoke\standin') -Force
        foreach ($r in $rehearsals) {
            Copy-Item -LiteralPath $r.Path -Destination (Join-Path $kit 'rehearsals') -Force
            $target = Join-Path (Join-Path $kit 'repo') $r.Fixture
            New-Item -ItemType Directory -Path (Split-Path $target -Parent) -Force | Out-Null
            Copy-Item -LiteralPath (Join-Path $repoRoot $r.Fixture) -Destination $target -Force
        }
        # The seeder with its own runtime: the made-up vault is sealed for the user who writes it,
        # so it has to be written inside the sandbox.
        $publish = @(& dotnet publish (Join-Path $repoRoot 'tools\SmokeSeed\SmokeSeed.csproj') -c Release -r win-x64 --self-contained true -o (Join-Path $kit 'seed') --nologo -v q 2>&1 | ForEach-Object { "$_" })
        if ($LASTEXITCODE -ne 0 -or -not (Test-Path -LiteralPath (Join-Path $kit 'seed\SmokeSeed.exe'))) { Write-Host "COULD NOT RUN: the seeder did not publish: $(@($publish | Select-Object -Last 3) -join ' ')" -ForegroundColor Yellow; exit 2 }
        Write-Host "  rehearsals: $(@($rehearsals | ForEach-Object { $_.Name }) -join ', ')"
    }
    Set-Content -LiteralPath (Join-Path $kit 'run.ps1') -Value (Get-SandboxRunScript -PackageName (Split-Path $Package -Leaf) -Version $Version -ExpectedCommit $expected -RequireTagCommit ([bool]$RequireTagCommit) -RehearsalNames @($rehearsals | ForEach-Object { $_.Name })) -Encoding ascii
    Write-Host ("  kit: {0:n0} MB" -f ((Get-ChildItem -LiteralPath $kit -Recurse -File | Measure-Object Length -Sum).Sum / 1MB))

    # ---- The sandbox. Started without a window it has no logon session and runs nothing, so
    # the window is opened; `wsb connect` holds its console, so it gets its own process.
    $sw = [Diagnostics.Stopwatch]::StartNew()
    $startLines = @(& wsb start --config (Get-SandboxConfig -KitFolder $kit -ResultsFolder $results) 2>&1 | ForEach-Object { "$_" })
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
    $reportJson = Join-Path $results "report\$stem.json"
    if (Test-Path -LiteralPath $reportJson) { try { $report = Get-Content -LiteralPath $reportJson -Raw | ConvertFrom-Json } catch { } }
    $console = Join-Path $results 'console.txt'
    if (Test-Path -LiteralPath $console) {
        Get-Content -LiteralPath $console | Where-Object { $_ -match '^\s+(PASS|FAIL|NOTE|NOT-RUN)\s' -or $_ -match '^(PASS|FAIL|COULD NOT RUN)' } | ForEach-Object { Write-Host "  | $_" }
    }
    $answer = Get-LaneAnswer -Finished $finished -ExitText $exitText -Report $report -TimeoutMinutes $TimeoutMinutes
    $rehearsalReport = $null
    if ($rehearsals.Count -gt 0) {
        $rehearsalExit = ''
        try { $rehearsalExit = Get-Content -LiteralPath (Join-Path $results 'rehearsal-exit.txt') -Raw } catch { }
        $rehearsalJson = Join-Path $results "report\$stem.rehearsal.json"
        if (Test-Path -LiteralPath $rehearsalJson) { try { $rehearsalReport = Get-Content -LiteralPath $rehearsalJson -Raw | ConvertFrom-Json } catch { } }
        $rehearsalConsole = Join-Path $results 'rehearsal-console.txt'
        if (Test-Path -LiteralPath $rehearsalConsole) {
            Get-Content -LiteralPath $rehearsalConsole | Where-Object { $_ -match '^\s+(OK|FAIL|STOP)\s' -or $_ -match '^(PASS|FAIL|COULD NOT RUN)' } | ForEach-Object { Write-Host "  | $_" }
        }
        $answer = Join-LaneAnswers $answer (Get-RehearsalAnswer -ExitText $rehearsalExit -Report $rehearsalReport)
    }
    if ($report -or $rehearsalReport) {
        New-Item -ItemType Directory -Path $OutDir -Force | Out-Null
        foreach ($file in @(Get-ChildItem -Path (Join-Path $results "report\$stem.*") -File)) {
            Copy-Item -LiteralPath $file.FullName -Destination (Join-Path $OutDir (Get-FiledReportName $file.Name $stem)) -Force
        }
        if ($report) { Write-Host "report: $(Join-Path $OutDir "$stem.sandbox.json")" }
        if ($rehearsalReport) { Write-Host "rehearsal report: $(Join-Path $OutDir "$stem.rehearsal.json")" }
    }
}
finally {
    # Only the sandbox this script started.
    if ($id) { & wsb stop --id $id 2>&1 | Out-Null }
    if ($KeepKit) { Write-Host "kit and raw results kept: $work" }
    else { try { Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue } catch { } }
}

Write-Host ''
foreach ($line in @($answer.Line -split "`n")) { Write-Host $line -ForegroundColor $(switch ($answer.Exit) { 0 { 'Green' } 1 { 'Red' } default { 'Yellow' } }) }
exit $answer.Exit

#endregion
