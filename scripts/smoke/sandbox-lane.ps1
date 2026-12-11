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

    For signed packages (the sideload build). The Store packages are unsigned until the Store
    signs them; .github/workflows/smoke-lane.yml registers and runs those on a runner.

    Exit 0  the installed pass passed in the sandbox.
    Exit 1  a check failed. The report names it.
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
#>
[CmdletBinding()]
param(
    [string]$Package,
    [string]$Version,
    # The ref whose commit the binary should be stamped with. Default: v<Version>. It is read
    # here, on the host: the sandbox has no clone.
    [string]$Tag,
    [switch]$RequireTagCommit,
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
    param([string]$PackageName, [string]$Version, [string]$ExpectedCommit, [bool]$RequireTagCommit)
    $smokeArgs = "-Package 'C:\kit\$PackageName' -Version '$Version' -InstalledOnly -TrustSigner -OutDir 'C:\results\report'"
    if ($ExpectedCommit) { $smokeArgs += " -ExpectedCommit '$ExpectedCommit'" }
    if ($RequireTagCommit) { $smokeArgs += ' -RequireTagCommit' }
    return @(
        '$ErrorActionPreference = ''Continue'''
        '$env:PATH = "C:\kit\pwsh;$env:PATH"'
        '$env:PSExecutionPolicyPreference = ''Bypass'''
        'New-Item -ItemType Directory -Force C:\results | Out-Null'
        "& C:\kit\pwsh\pwsh.exe -NoProfile -ExecutionPolicy Bypass -File C:\kit\repo\scripts\smoke-release.ps1 $smokeArgs *> C:\results\console.txt"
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
    Set-Content -LiteralPath (Join-Path $kit 'run.ps1') -Value (Get-SandboxRunScript -PackageName (Split-Path $Package -Leaf) -Version $Version -ExpectedCommit $expected -RequireTagCommit ([bool]$RequireTagCommit)) -Encoding ascii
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
    if ($report) {
        New-Item -ItemType Directory -Path $OutDir -Force | Out-Null
        Copy-Item -Path (Join-Path $results "report\$stem.*") -Destination $OutDir -Force
        Write-Host "report: $(Join-Path $OutDir "$stem.json")"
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
