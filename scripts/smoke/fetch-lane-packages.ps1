#Requires -Version 7.0
<#
.SYNOPSIS
    Brings the Store packages a runner built, smoked and installed into dist/, with their reports.

.DESCRIPTION
    The owner's ruling, 2026-12-11: the Store packages a release ships are the ones
    .github/workflows/smoke-lane.yml built on the release commit, x64 and arm64. Those are the
    bytes the lane started, installed, walked and gated. A package built again on this PC is
    other bytes, and no lane can install it here, so nothing is rebuilt: this script fetches.

    It finds the smoke-lane run for a commit (HEAD unless told), requires that run to be a
    success on exactly that commit, downloads its two artifacts into a new folder under %TEMP%,
    and for each architecture requires:

      - one Store package for the version;
      - a report beside it that passes, for that version and architecture, written on a
        GitHub runner, whose packageSha256 is the SHA-256 of the file that came down.

    Only then does it copy the package to dist/ and the report to dist/smoke/<version>/ as
    <package>.runner.json, where scripts/smoke-gate.ps1 -Release reads it. The name is its
    own so that a local smoke of the same file, which writes <package>.json, cannot write
    over the runner's evidence. Either both architectures land or neither does.

    Exit 0  both packages and their reports are in place.
    Exit 1  something did not hold: the run is not a success on that commit, a file is missing,
            a hash disagrees with its report, or dist/ already holds other bytes under that name.
    Exit 2  could not run: no gh, no git, or no such run.

    What it does on this PC, and nothing else: it downloads two artifacts of this repo's own
    workflow (about 110 MB each), writes under %TEMP% and under dist/, and removes its download
    folder. It builds nothing, signs nothing and submits nothing.

    It does not write over a Store package that is already in dist/ under the same name with
    other bytes (one built on this PC). -ReplaceLocal moves that file aside as
    <name>.built-here and never deletes it.

.EXAMPLE
    gh workflow run smoke-lane.yml --ref main ; gh run watch
    pwsh scripts/smoke/fetch-lane-packages.ps1 -Version 1.45.0.0
#>
[CmdletBinding()]
param(
    [string]$Version,
    # The release commit. Default: HEAD of this clone.
    [string]$Commit,
    # A smoke-lane run to take. Default: the newest successful one on the commit.
    [string]$RunId,
    [string]$DistDir,
    [switch]$ReplaceLocal,
    # Keep the download folder, and say where it is.
    [switch]$KeepDownload,
    [switch]$SelfTest
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$script:Workflow = 'smoke-lane'
$script:Architectures = @('x64', 'arm64')

#region Pure parts (covered by -SelfTest)

function Test-VersionShape { param([string]$Value) return $Value -match '^\d+\.\d+\.\d+\.0$' }

function Test-CommitShape { param([string]$Value) return $Value -match '^[0-9a-f]{40}$' }

function Get-Field {
    # A property of a parsed JSON object, or '' when it is not there.
    param($Object, [string]$Name)
    if ($Object -and $Object.PSObject.Properties[$Name]) { return $Object.PSObject.Properties[$Name].Value }
    return ''
}

function Select-LaneRun {
    # Runs: what `gh run list --json databaseId,headSha,conclusion,workflowName,createdAt` gave.
    # The newest run of the lane that succeeded on exactly this commit, or why there is none.
    param($Runs, [string]$Commit)
    $mine = @(@($Runs) | Where-Object { $_ -and [string](Get-Field $_ 'workflowName') -eq $script:Workflow -and [string](Get-Field $_ 'headSha') -eq $Commit })
    if ($mine.Count -eq 0) { return [pscustomobject]@{ Run = $null; Problem = "no $($script:Workflow) run was made on $Commit. Start one: gh workflow run smoke-lane.yml --ref <the branch that commit is the tip of>" } }
    $good = @($mine | Where-Object { [string](Get-Field $_ 'conclusion') -eq 'success' } | Sort-Object { [string](Get-Field $_ 'createdAt') } -Descending)
    if ($good.Count -eq 0) {
        $said = @($mine | ForEach-Object { $c = [string](Get-Field $_ 'conclusion'); if ($c) { $c } else { 'not finished' } }) -join ', '
        return [pscustomobject]@{ Run = $null; Problem = "the $($script:Workflow) run(s) on $Commit did not succeed ($said). A lane that did not pass hands over nothing." }
    }
    return [pscustomobject]@{ Run = $good[0]; Problem = '' }
}

function Test-TakenRun {
    # A run named by -RunId is held to the same rule as one that was looked up.
    param($Run, [string]$Commit)
    if (-not $Run) { return 'the run could not be read' }
    if ([string](Get-Field $Run 'workflowName') -ne $script:Workflow) { return "run $(Get-Field $Run 'databaseId') is a '$(Get-Field $Run 'workflowName')' run, not $($script:Workflow)" }
    if ([string](Get-Field $Run 'headSha') -ne $Commit) { return "run $(Get-Field $Run 'databaseId') was made on $(Get-Field $Run 'headSha'), not on $Commit" }
    if ([string](Get-Field $Run 'conclusion') -ne 'success') { return "run $(Get-Field $Run 'databaseId') did not succeed ('$(Get-Field $Run 'conclusion')')" }
    return ''
}

function Get-PackageName { param([string]$Architecture, [string]$Version) return "RORORO-Store-$Architecture-$Version.msix" }

function Get-RunnerReportName {
    # The name a runner's report is filed under on this PC: <package>.runner.json and .md.
    # <package>.json is what a local smoke of the same file writes.
    param([string]$PackageName, [string]$Extension)
    return ([IO.Path]::GetFileNameWithoutExtension($PackageName)) + '.runner.' + $Extension.TrimStart('.')
}

function Test-LaneArtifact {
    # Folder: one downloaded artifact (lane-out/ of one runner). What the lane must have left
    # in it for this architecture, checked against the file's own hash.
    param([string]$Folder, [string]$Architecture, [string]$Version)
    $name = Get-PackageName $Architecture $Version
    $stem = [IO.Path]::GetFileNameWithoutExtension($name)
    $package = Join-Path $Folder "packages\$name"
    $reportJson = Join-Path $Folder "reports\$Version\$stem.json"
    $reportMd = Join-Path $Folder "reports\$Version\$stem.md"
    $answer = [pscustomobject]@{ Problem = ''; Name = $name; Package = $package; ReportJson = $reportJson; ReportMd = $reportMd; Sha256 = ''; Bytes = 0; Summary = '' }
    if (-not (Test-Path -LiteralPath $package -PathType Leaf)) { $answer.Problem = "the $Architecture artifact holds no packages\$name"; return $answer }
    if (-not (Test-Path -LiteralPath $reportJson -PathType Leaf)) { $answer.Problem = "the $Architecture artifact holds no report for $name"; return $answer }
    $answer.Bytes = (Get-Item -LiteralPath $package).Length
    $answer.Sha256 = (Get-FileHash -LiteralPath $package -Algorithm SHA256).Hash.ToLowerInvariant()
    $report = $null
    try { $report = Get-Content -LiteralPath $reportJson -Raw | ConvertFrom-Json } catch { }
    if (-not $report) { $answer.Problem = "the report for $name could not be read"; return $answer }
    $reportSha = ([string](Get-Field $report 'packageSha256')).ToLowerInvariant()
    if ($reportSha -ne $answer.Sha256) { $answer.Problem = "the report for $name is about other bytes: it names $reportSha and the file that came down is $($answer.Sha256)"; return $answer }
    if ([string](Get-Field $report 'verdict') -ne 'pass') { $answer.Problem = "the report for $name does not pass ('$(Get-Field $report 'verdict')')"; return $answer }
    if ([string](Get-Field $report 'version') -ne $Version) { $answer.Problem = "the report for $name is for version '$(Get-Field $report 'version')'"; return $answer }
    if ([string](Get-Field $report 'architecture') -ne $Architecture) { $answer.Problem = "the report for $name says the package is '$(Get-Field $report 'architecture')'"; return $answer }
    if ([string](Get-Field $report 'lane') -notlike 'GitHub runner*') { $answer.Problem = "the report for $name was not written on a runner (its lane is '$(Get-Field $report 'lane')')"; return $answer }
    $answer.Summary = [string](Get-Field $report 'reason')
    return $answer
}

function Get-PlacementProblem {
    # What stands in the way of putting a fetched package in dist/. The same bytes already
    # there are no problem; other bytes under that name are, unless they may be moved aside.
    param([string]$ExistingSha, [string]$IncomingSha, [bool]$ReplaceLocal, [string]$Name)
    if (-not $ExistingSha -or $ExistingSha -eq $IncomingSha) { return '' }
    if ($ReplaceLocal) { return '' }
    return "dist/ already holds a $Name with other bytes ($($ExistingSha.Substring(0, 12))...), built somewhere else. The runner's package is the one a release ships: run again with -ReplaceLocal to move that file aside."
}

#endregion

#region SelfTest

function Invoke-SelfTest {
    $failures = New-Object System.Collections.Generic.List[string]
    function Assert-That { param([bool]$Condition, [string]$Message) if (-not $Condition) { $failures.Add($Message) } }

    Assert-That (Test-VersionShape '2.5.0.0') 'a four-part version ending in 0 is accepted'
    Assert-That (-not (Test-VersionShape '2.5.0')) 'a three-part version is refused'
    $c1 = 'a' * 40; $c2 = 'b' * 40
    Assert-That ((Test-CommitShape $c1) -and -not (Test-CommitShape 'abc1234') -and -not (Test-CommitShape 'HEAD')) 'a commit is a full 40-character hash, not a short one or a name'
    Assert-That ((Get-PackageName 'arm64' '2.5.0.0') -ceq 'RORORO-Store-arm64-2.5.0.0.msix') 'the package is named as finalize-store-build.ps1 names it'
    Assert-That ((Get-RunnerReportName 'RORORO-Store-x64-2.5.0.0.msix' 'json') -ceq 'RORORO-Store-x64-2.5.0.0.runner.json' -and (Get-RunnerReportName 'RORORO-Store-x64-2.5.0.0.msix' '.md') -ceq 'RORORO-Store-x64-2.5.0.0.runner.md') "a runner's report is filed under its own name, not the local smoke's"

    function New-Run { param([string]$Id, [string]$Sha, [string]$Conclusion = 'success', [string]$Workflow = 'smoke-lane', [string]$At = '2026-01-01T10:00:00Z') return [pscustomobject]@{ databaseId = $Id; headSha = $Sha; conclusion = $Conclusion; workflowName = $Workflow; createdAt = $At } }
    $s = Select-LaneRun @((New-Run '1' $c1)) $c1
    Assert-That ($s.Run -and $s.Run.databaseId -eq '1' -and -not $s.Problem) 'a successful lane run on the commit is taken'
    $s = Select-LaneRun @((New-Run '1' $c2)) $c1
    Assert-That (-not $s.Run -and $s.Problem -like '*no smoke-lane run was made on*') 'a run on another commit is not taken'
    $s = Select-LaneRun @((New-Run '1' $c1 'failure')) $c1
    Assert-That (-not $s.Run -and $s.Problem -like '*did not succeed (failure)*') 'a failed run on the commit is not taken, and its conclusion is named'
    $s = Select-LaneRun @((New-Run '1' $c1 '')) $c1
    Assert-That (-not $s.Run -and $s.Problem -like '*not finished*') 'a run still going is not taken'
    $s = Select-LaneRun @((New-Run '1' $c1 'success' 'ci')) $c1
    Assert-That (-not $s.Run) 'a run of another workflow on the commit is not taken'
    $s = Select-LaneRun @((New-Run '1' $c1 'success' 'smoke-lane' '2026-01-01T09:00:00Z'), (New-Run '2' $c1 'failure' 'smoke-lane' '2026-01-01T11:00:00Z'), (New-Run '3' $c1 'success' 'smoke-lane' '2026-01-01T10:00:00Z')) $c1
    Assert-That ($s.Run -and $s.Run.databaseId -eq '3') 'of several, the newest successful one is taken'
    $s = Select-LaneRun @() $c1
    Assert-That (-not $s.Run -and $s.Problem) 'no runs at all is a problem, not a pass'

    Assert-That ((Test-TakenRun (New-Run '9' $c1) $c1) -eq '') 'a named run that succeeded on the commit is accepted'
    Assert-That ((Test-TakenRun (New-Run '9' $c2) $c1) -like '*was made on*') 'a named run on another commit is refused'
    Assert-That ((Test-TakenRun (New-Run '9' $c1 'cancelled') $c1) -like '*did not succeed*') 'a named run that did not succeed is refused'
    Assert-That ((Test-TakenRun (New-Run '9' $c1 'success' 'release') $c1) -like '*not smoke-lane*') 'a named run of another workflow is refused'
    Assert-That ((Test-TakenRun $null $c1) -ne '') 'a run that could not be read is refused'

    Assert-That ((Get-PlacementProblem '' ('c' * 64) $false 'p.msix') -eq '') 'an empty dist/ takes the package'
    Assert-That ((Get-PlacementProblem ('c' * 64) ('c' * 64) $false 'p.msix') -eq '') 'the same bytes already there are no problem'
    Assert-That ((Get-PlacementProblem ('d' * 64) ('c' * 64) $false 'p.msix') -like '*other bytes*-ReplaceLocal*') 'other bytes under that name are refused, and the way through is named'
    Assert-That ((Get-PlacementProblem ('d' * 64) ('c' * 64) $true 'p.msix') -eq '') 'with -ReplaceLocal other bytes may be moved aside'

    # A made-up artifact folder, in a new folder under %TEMP% that is removed afterwards.
    $work = Join-Path ([IO.Path]::GetTempPath()) ("rororo-fetch-selftest-" + [guid]::NewGuid().ToString('N').Substring(0, 8))
    try {
        function New-Artifact {
            param([string]$Folder, [string]$Architecture = 'x64', [string]$Verdict = 'pass', [string]$ReportVersion = '2.5.0.0', [string]$Lane = 'GitHub runner (Windows), unpacked package, then installed', [string]$ReportArch, [string]$Sha, [switch]$NoPackage, [switch]$NoReport, [switch]$BadJson)
            $name = Get-PackageName $Architecture '2.5.0.0'
            New-Item -ItemType Directory -Force -Path (Join-Path $Folder 'packages'), (Join-Path $Folder 'reports\2.5.0.0') | Out-Null
            $package = Join-Path $Folder "packages\$name"
            if (-not $NoPackage) { Set-Content -LiteralPath $package -Value "made-up bytes for $Architecture" -NoNewline -Encoding ascii }
            $real = if ($NoPackage) { 'e' * 64 } else { (Get-FileHash -LiteralPath $package -Algorithm SHA256).Hash.ToLowerInvariant() }
            if (-not $Sha) { $Sha = $real }
            if (-not $ReportArch) { $ReportArch = $Architecture }
            $json = Join-Path $Folder ("reports\2.5.0.0\" + [IO.Path]::GetFileNameWithoutExtension($name) + '.json')
            if ($BadJson) { Set-Content -LiteralPath $json -Value '{ not json' -Encoding utf8 }
            elseif (-not $NoReport) { [pscustomobject]@{ verdict = $Verdict; reason = '37 checks passed, 0 not run.'; version = $ReportVersion; architecture = $ReportArch; lane = $Lane; packageSha256 = $Sha; checks = @() } | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath $json -Encoding utf8 }
        }
        function New-Case { $script:caseNumber++; return (Join-Path $work "case$($script:caseNumber)") }
        $script:caseNumber = 0

        $f = New-Case; New-Artifact $f
        $a = Test-LaneArtifact -Folder $f -Architecture 'x64' -Version '2.5.0.0'
        Assert-That (-not $a.Problem -and $a.Sha256.Length -eq 64 -and $a.Bytes -gt 0 -and $a.Summary -like '37 checks passed*') "a package with a passing runner report for its own bytes is accepted ($($a.Problem))"
        $f = New-Case; New-Artifact $f -Architecture 'arm64'
        Assert-That (-not (Test-LaneArtifact -Folder $f -Architecture 'arm64' -Version '2.5.0.0').Problem) 'and so is the arm64 one'
        Assert-That ((Test-LaneArtifact -Folder $f -Architecture 'x64' -Version '2.5.0.0').Problem -like '*holds no packages*') 'an artifact for another architecture does not stand in'
        $f = New-Case; New-Artifact $f -Sha ('f' * 64)
        Assert-That ((Test-LaneArtifact -Folder $f -Architecture 'x64' -Version '2.5.0.0').Problem -like '*about other bytes*') 'a report that names another hash is refused'
        $f = New-Case; New-Artifact $f -Verdict 'fail'
        Assert-That ((Test-LaneArtifact -Folder $f -Architecture 'x64' -Version '2.5.0.0').Problem -like "*does not pass ('fail')*") 'a failing report is refused'
        $f = New-Case; New-Artifact $f -ReportVersion '2.4.0.0'
        Assert-That ((Test-LaneArtifact -Folder $f -Architecture 'x64' -Version '2.5.0.0').Problem -like "*for version '2.4.0.0'*") 'a report for another version is refused'
        $f = New-Case; New-Artifact $f -ReportArch 'arm64'
        Assert-That ((Test-LaneArtifact -Folder $f -Architecture 'x64' -Version '2.5.0.0').Problem -like "*says the package is 'arm64'*") 'a report for another architecture is refused'
        $f = New-Case; New-Artifact $f -Lane 'local, unpacked package'
        Assert-That ((Test-LaneArtifact -Folder $f -Architecture 'x64' -Version '2.5.0.0').Problem -like '*not written on a runner*') 'a report that was not written on a runner is refused'
        $f = New-Case; New-Artifact $f -NoReport
        Assert-That ((Test-LaneArtifact -Folder $f -Architecture 'x64' -Version '2.5.0.0').Problem -like '*holds no report*') 'a package with no report is refused'
        $f = New-Case; New-Artifact $f -BadJson
        Assert-That ((Test-LaneArtifact -Folder $f -Architecture 'x64' -Version '2.5.0.0').Problem -like '*could not be read*') 'a report that does not parse is refused'
        $f = New-Case; New-Artifact $f -NoPackage
        Assert-That ((Test-LaneArtifact -Folder $f -Architecture 'x64' -Version '2.5.0.0').Problem -like '*holds no packages*') 'a report with no package is refused'
    }
    finally { try { Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue } catch { } }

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

#region The fetch

if (-not $Version) { throw 'give -Version (or -SelfTest).' }
if (-not (Test-VersionShape $Version)) { throw "'$Version' is not a four-part version ending in .0" }
$repoRoot = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
if (-not $DistDir) { $DistDir = Join-Path $repoRoot 'dist' }

function Stop-CouldNotRun { param([string]$Why) Write-Host "COULD NOT RUN: $Why" -ForegroundColor Yellow; exit 2 }
function Stop-Failed { param([string]$Why) Write-Host "FAIL: $Why" -ForegroundColor Red; Write-Host 'Nothing was put in dist/.' -ForegroundColor Red; exit 1 }

if (-not (Get-Command gh -ErrorAction SilentlyContinue)) { Stop-CouldNotRun 'gh (the GitHub CLI) was not found.' }
if (-not (Get-Command git -ErrorAction SilentlyContinue)) { Stop-CouldNotRun 'git was not found.' }

Push-Location $repoRoot
$work = ''
try {
    if (-not $Commit) { $Commit = ([string](& git rev-parse HEAD 2>$null)).Trim() }
    if (-not (Test-CommitShape $Commit)) { Stop-CouldNotRun "'$Commit' is not a full commit hash." }
    Write-Host "Store packages for $Version from the lane's run on $Commit"

    $fields = 'databaseId,headSha,conclusion,workflowName,createdAt,url'
    $run = $null
    if ($RunId) {
        $text = (& gh run view $RunId --json $fields 2>&1 | Out-String)
        if ($LASTEXITCODE -ne 0) { Stop-CouldNotRun "run $RunId could not be read: $($text.Trim())" }
        try { $run = $text | ConvertFrom-Json } catch { Stop-CouldNotRun "run $RunId could not be read." }
        $problem = Test-TakenRun $run $Commit
        if ($problem) { Stop-Failed $problem }
    }
    else {
        $text = (& gh run list --workflow smoke-lane.yml --commit $Commit --limit 20 --json $fields 2>&1 | Out-String)
        if ($LASTEXITCODE -ne 0) { Stop-CouldNotRun "the lane's runs could not be listed: $($text.Trim())" }
        $runs = @()
        try { $runs = @($text | ConvertFrom-Json) } catch { Stop-CouldNotRun "the lane's runs could not be read." }
        $chosen = Select-LaneRun $runs $Commit
        if (-not $chosen.Run) { Stop-CouldNotRun $chosen.Problem }
        $run = $chosen.Run
    }
    $id = [string]$run.databaseId
    Write-Host "  run $id, $($run.conclusion), started $($run.createdAt): $($run.url)"

    # ---- Down, each artifact into its own new folder.
    $work = Join-Path ([IO.Path]::GetTempPath()) ("rororo-lane-fetch-" + [guid]::NewGuid().ToString('N').Substring(0, 8))
    $found = @()
    foreach ($arch in $script:Architectures) {
        $folder = Join-Path $work $arch
        New-Item -ItemType Directory -Force -Path $folder | Out-Null
        $sw = [Diagnostics.Stopwatch]::StartNew()
        $text = (& gh run download $id --name "smoke-lane-$arch" --dir $folder 2>&1 | Out-String)
        if ($LASTEXITCODE -ne 0) { Stop-Failed "the $arch artifact of run $id did not come down: $($text.Trim()) (artifacts are kept for a limited number of days)" }
        $a = Test-LaneArtifact -Folder $folder -Architecture $arch -Version $Version
        if ($a.Problem) { Stop-Failed $a.Problem }
        Write-Host ("  {0}: {1:N1} MB in {2:n0} s, sha256 {3}; its report passes ({4})" -f $a.Name, ($a.Bytes / 1MB), $sw.Elapsed.TotalSeconds, $a.Sha256, $a.Summary)
        $found += $a
    }

    # ---- Into dist/, only when every architecture held and nothing is in the way.
    $moves = @()
    foreach ($a in $found) {
        $target = Join-Path $DistDir $a.Name
        $existing = if (Test-Path -LiteralPath $target -PathType Leaf) { (Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash.ToLowerInvariant() } else { '' }
        $problem = Get-PlacementProblem -ExistingSha $existing -IncomingSha $a.Sha256 -ReplaceLocal ([bool]$ReplaceLocal) -Name $a.Name
        if ($problem) { Stop-Failed $problem }
        if ($existing -and $existing -ne $a.Sha256) { $moves += $target }
    }
    $reportDir = Join-Path $DistDir "smoke\$Version"
    New-Item -ItemType Directory -Force -Path $DistDir, $reportDir | Out-Null
    foreach ($target in $moves) {
        $aside = "$target.built-here"
        if (Test-Path -LiteralPath $aside) { $aside = "$target.built-here-$((Get-Date).ToString('yyyyMMdd-HHmmss'))" }
        Move-Item -LiteralPath $target -Destination $aside
        Write-Host "  moved aside: $aside" -ForegroundColor Yellow
    }
    foreach ($a in $found) {
        Copy-Item -LiteralPath $a.Package -Destination (Join-Path $DistDir $a.Name) -Force
        Copy-Item -LiteralPath $a.ReportJson -Destination (Join-Path $reportDir (Get-RunnerReportName $a.Name 'json')) -Force
        if (Test-Path -LiteralPath $a.ReportMd -PathType Leaf) { Copy-Item -LiteralPath $a.ReportMd -Destination (Join-Path $reportDir (Get-RunnerReportName $a.Name 'md')) -Force }
        $landed = (Get-FileHash -LiteralPath (Join-Path $DistDir $a.Name) -Algorithm SHA256).Hash.ToLowerInvariant()
        if ($landed -ne $a.Sha256) { Stop-Failed "$($a.Name) in dist/ is not the bytes that came down" }
    }
    Write-Host ''
    Write-Host "PASS: $($found.Count) Store packages from run $id are in $DistDir, with their reports in $reportDir." -ForegroundColor Green
    Write-Host "Next: pwsh scripts/smoke-gate.ps1 -Version $Version -Release ..."
    exit 0
}
finally {
    Pop-Location
    if ($work -and (Test-Path -LiteralPath $work)) {
        if ($KeepDownload) { Write-Host "download kept: $work" }
        else { try { Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue } catch { } }
    }
}

#endregion
