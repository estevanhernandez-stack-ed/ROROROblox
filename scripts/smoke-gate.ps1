#Requires -Version 7.0
<#
.SYNOPSIS
    The gate before a Store commit: were the bytes about to ship ever started?

.DESCRIPTION
    Finds the Store packages for a version in dist/, hashes each, and passes only when a passing
    smoke report under dist/smoke/<version>/ names that hash. A report is evidence about bytes,
    so the match is by SHA-256, never by file name or date: a package rebuilt after its smoke has
    another hash and no report.

    Exit 0  every package that this PC can start has a passing report for its exact bytes.
    Exit 1  anything else: no package, no report, a report for other bytes, a failing or
            could-not-run report, or a report that left out a pass the gate requires.

    What it does not hide: every check a report lists as not run is printed, and so is every
    package that was not started at all. arm64 is in that second list by the owner's ruling of
    2026-12-11 (no arm lane exists yet); it is named on every run until one does.

    Design: docs/cart-runs/2026-12-11-release-smoke-gate/design.md, section 7.

.EXAMPLE
    pwsh scripts/smoke-gate.ps1 -Version 1.44.0.0
#>
[CmdletBinding()]
param(
    [string]$Version,
    [string]$DistDir,
    [string]$ReportDir,
    # Architectures a release may ship without a start, because nothing here can start them.
    # Named on every run. Remove 'arm64' the day an arm lane exists.
    [string[]]$AllowNotStarted = @('arm64'),
    [switch]$SelfTest
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# Checks a passing report may still list as not run. Anything else not run fails the gate: a
# report made with -EmptyProfileOnly is not a release's evidence.
#   'Installed package'  the local lane runs an unpacked package; the isolated lane covers it.
# 'Nine languages' was on this list until 2026-12-11, while the check was not built. A report made
# before that day lists it as not run and no longer passes this gate; run the smoke again.
$script:AllowedNotRun = @('Installed package')

# Checks a report must carry as a pass, not as a note. The commit stamp is only noted unless the
# smoke is run with -RequireTagCommit, and a note there means nothing held the build to the
# release commit (1.44's binaries were stamped 26 files behind their own contents).
$script:RequiredPass = @('Stamped commit')

#region Pure parts (covered by -SelfTest)

function Test-VersionShape { param([string]$Value) return $Value -match '^\d+\.\d+\.\d+\.0$' }

function Get-PackageArchitecture {
    # "RORORO-Store-arm64-1.44.0.0.msix" -> "arm64"; anything else -> ''.
    param([string]$FileName)
    if ($FileName -match '^RORORO-Store-([A-Za-z0-9]+)-\d+\.\d+\.\d+\.\d+\.msix$') { return $Matches[1].ToLowerInvariant() }
    return ''
}

function Get-ReportTime {
    # A report's 'at', as a time. ConvertFrom-Json hands an ISO stamp back as a DateTime, and a
    # DateTime turned into text prints month first, so text order breaks at every new year.
    param($Report)
    $at = $Report.at
    if ($at -is [datetime]) { return $at }
    if ($at -is [datetimeoffset]) { return $at.LocalDateTime }
    $parsed = [datetime]::MinValue
    if ([datetime]::TryParse([string]$at, [Globalization.CultureInfo]::InvariantCulture, [Globalization.DateTimeStyles]::RoundtripKind, [ref]$parsed)) { return $parsed }
    return [datetime]::MinValue
}

function Get-GateVerdict {
    # Packages: {Name, Sha256, Architecture}. Reports: parsed report objects (verdict, version,
    # packageSha256, checks[{name,status}]). Returns {Pass, Lines[], NotStarted[]}.
    param($Packages, $Reports, [string]$Version, [string[]]$AllowNotStarted, [string[]]$AllowedNotRun, [string[]]$RequiredPass)
    $Packages = @(@($Packages) | Where-Object { $_ })
    $Reports = @(@($Reports) | Where-Object { $_ })
    $lines = New-Object System.Collections.Generic.List[string]
    $notStarted = New-Object System.Collections.Generic.List[string]
    $pass = $true
    if ($Packages.Count -eq 0) {
        $lines.Add("FAIL    no Store package for $Version was found: nothing to gate is not a pass")
        return [pscustomobject]@{ Pass = $false; Lines = $lines.ToArray(); NotStarted = @() }
    }
    $startedAny = $false
    foreach ($p in $Packages) {
        $mine = @($Reports | Where-Object { [string]$_.packageSha256 -eq [string]$p.Sha256 })
        if ($mine.Count -eq 0) {
            if (@($AllowNotStarted) -contains $p.Architecture) {
                $notStarted.Add($p.Name)
                $lines.Add("NOT STARTED  $($p.Name): no report names these bytes. Allowed for $($p.Architecture) until a lane can start it; say so in the release report.")
            }
            else {
                $pass = $false
                $lines.Add("FAIL    $($p.Name): no report names these bytes ($($p.Sha256.Substring(0, 12))...). Run scripts/smoke-release.ps1 on this file.")
            }
            continue
        }
        $good = @($mine | Where-Object { [string]$_.verdict -eq 'pass' -and [string]$_.version -eq $Version })
        if ($good.Count -eq 0) {
            $pass = $false
            $why = @($mine | ForEach-Object { "$($_.verdict)$(if ([string]$_.version -ne $Version) { " for version $($_.version)" })" }) -join '; '
            $lines.Add("FAIL    $($p.Name): its report does not pass ($why)")
            continue
        }
        # A passing report is complete when everything it did not run is on the allowed list and
        # every required check is in it as a pass. Any complete passing report is evidence for
        # these bytes; the newest one is the one quoted.
        $newestFirst = @($good | Sort-Object { Get-ReportTime $_ } -Descending)
        $r = $null
        foreach ($candidate in $newestFirst) {
            $left = @(@($candidate.checks) | Where-Object { [string]$_.status -eq 'not-run' -and @($AllowedNotRun) -notcontains [string]$_.name })
            $unproved = @(@($RequiredPass) | Where-Object { $need = $_; $need -and @(@($candidate.checks) | Where-Object { [string]$_.name -eq $need -and [string]$_.status -eq 'pass' }).Count -eq 0 })
            if ($left.Count -eq 0 -and $unproved.Count -eq 0) { $r = $candidate; break }
        }
        if (-not $r) {
            $pass = $false
            $newest = $newestFirst[0]
            $refused = @(@($newest.checks) | Where-Object { [string]$_.status -eq 'not-run' -and @($AllowedNotRun) -notcontains [string]$_.name } | ForEach-Object { [string]$_.name })
            $unproved = @(@($RequiredPass) | Where-Object { $need = $_; $need -and @(@($newest.checks) | Where-Object { [string]$_.name -eq $need -and [string]$_.status -eq 'pass' }).Count -eq 0 })
            $why = @()
            if ($refused.Count -gt 0) { $why += "left out what a release needs: $($refused -join '; ')" }
            if ($unproved.Count -gt 0) { $why += "did not hold what a release must prove: $($unproved -join '; ') (for the commit stamp, run the smoke with -Tag HEAD -RequireTagCommit)" }
            $lines.Add("FAIL    $($p.Name): the report passes but $($why -join ', and ')")
            continue
        }
        $notRun = @(@($r.checks) | Where-Object { [string]$_.status -eq 'not-run' } | ForEach-Object { [string]$_.name })
        $startedAny = $true
        $passed = @(@($r.checks) | Where-Object { [string]$_.status -eq 'pass' }).Count
        $lines.Add("PASS    $($p.Name): started and passed $passed checks on $((Get-ReportTime $r).ToString('yyyy-MM-dd HH:mm')) ($($p.Sha256.Substring(0, 12))...)")
        foreach ($n in $notRun) { $lines.Add("        not run in that report: $n") }
    }
    if ($pass -and -not $startedAny) {
        $pass = $false
        $lines.Add('FAIL    no package was started: a release with every package on the not-started list has no evidence at all')
    }
    return [pscustomobject]@{ Pass = $pass; Lines = $lines.ToArray(); NotStarted = $notStarted.ToArray() }
}

#endregion

#region SelfTest

function Invoke-SelfTest {
    $failures = New-Object System.Collections.Generic.List[string]
    function Assert-That { param([bool]$Condition, [string]$Message) if (-not $Condition) { $failures.Add($Message) } }

    Assert-That (Test-VersionShape '2.5.0.0') 'a four-part version ending in 0 is accepted'
    Assert-That (-not (Test-VersionShape '2.5.0')) 'a three-part version is refused'
    Assert-That ((Get-PackageArchitecture 'RORORO-Store-ARM64-2.5.0.0.msix') -ceq 'arm64') 'the architecture is read from a Store package name, lower case'
    Assert-That ((Get-PackageArchitecture 'RORORO-Sideload-x64-2.5.0.0.msix') -eq '') 'a sideload package is not a Store package'

    $shaA = 'a' * 64; $shaB = 'b' * 64; $shaC = 'c' * 64
    $x64 = [pscustomobject]@{ Name = 'RORORO-Store-x64-2.5.0.0.msix'; Sha256 = $shaA; Architecture = 'x64' }
    $arm = [pscustomobject]@{ Name = 'RORORO-Store-arm64-2.5.0.0.msix'; Sha256 = $shaB; Architecture = 'arm64' }
    $allowed = @('Installed package')
    Assert-That (($script:AllowedNotRun -join '|') -ceq 'Installed package') "the one check a release report may leave out is the installed package (the list is '$($script:AllowedNotRun -join '|')')"
    function New-Report {
        param([string]$Sha, [string]$Verdict = 'pass', [string]$ReportVersion = '2.5.0.0', [string[]]$NotRun = @('Installed package'), [string]$At = '2026-01-01T10:00:00', [string]$Stamp = 'pass')
        $checks = @([pscustomobject]@{ name = 'It started'; status = 'pass' }) + @($NotRun | ForEach-Object { [pscustomobject]@{ name = $_; status = 'not-run' } })
        if ($Stamp) { $checks += [pscustomobject]@{ name = 'Stamped commit'; status = $Stamp } }
        return [pscustomobject]@{ verdict = $Verdict; version = $ReportVersion; packageSha256 = $Sha; at = $At; checks = $checks }
    }
    function Gate { param($Packages, $Reports, [string[]]$Allow = @('arm64')) return Get-GateVerdict -Packages $Packages -Reports $Reports -Version '2.5.0.0' -AllowNotStarted $Allow -AllowedNotRun $allowed -RequiredPass @('Stamped commit') }
    Assert-That (($script:RequiredPass -join '|') -ceq 'Stamped commit') "the gate requires the commit stamp as a pass (the list is '$($script:RequiredPass -join '|')')"

    $g = Gate @($x64, $arm) @(New-Report $shaA)
    Assert-That ($g.Pass -and @($g.NotStarted).Count -eq 1 -and $g.NotStarted[0] -eq $arm.Name) 'a matching passing report passes, and arm64 is named as not started'
    Assert-That (@($g.Lines | Where-Object { $_ -like '*not run in that report: Installed package*' }).Count -eq 1) 'what the report did not run is printed'
    $g = Gate @($x64, $arm) @(New-Report $shaC)
    Assert-That (-not $g.Pass -and @($g.Lines | Where-Object { $_ -like 'FAIL*x64*no report names these bytes*' }).Count -eq 1) 'a report for other bytes fails'
    $g = Gate @($x64, $arm) @(New-Report $shaA -Verdict 'fail')
    Assert-That (-not $g.Pass) 'a failing report fails'
    $g = Gate @($x64, $arm) @(New-Report $shaA -Verdict 'could-not-run')
    Assert-That (-not $g.Pass) 'a could-not-run report fails'
    $g = Gate @($x64, $arm) @()
    Assert-That (-not $g.Pass) 'no report fails'
    $g = Gate @() @(New-Report $shaA)
    Assert-That (-not $g.Pass -and $g.Lines[0] -like '*nothing to gate is not a pass*') 'no package fails'
    $g = Gate @($x64) @(New-Report $shaA -ReportVersion '2.4.0.0')
    Assert-That (-not $g.Pass) 'a passing report for another version fails'
    $g = Gate @($x64) @(New-Report $shaA -NotRun @('Installed package', 'Seeded profile, network cut (pass B)'))
    Assert-That (-not $g.Pass -and @($g.Lines | Where-Object { $_ -like '*left out what a release needs: Seeded profile*' }).Count -eq 1) 'a report that left out the seeded pass fails, by name'
    $g = Gate @($x64) @(New-Report $shaA -Stamp 'note')
    Assert-That (-not $g.Pass -and @($g.Lines | Where-Object { $_ -like '*did not hold what a release must prove: Stamped commit*' }).Count -eq 1) 'a report whose commit stamp was only noted fails, by name'
    $g = Gate @($x64) @(New-Report $shaA -Stamp '')
    Assert-That (-not $g.Pass) 'a report with no commit stamp row fails'
    $g = Gate @($x64) @((New-Report $shaA -At '2026-01-01T09:00:00'), (New-Report $shaA -Stamp 'note' -At '2026-01-01T11:00:00'))
    Assert-That ($g.Pass -and @($g.Lines | Where-Object { $_ -like 'PASS*on 2026-01-01 09:00*' }).Count -eq 1) 'a later run without the stamp held does not erase an earlier complete one'
    $g = Gate @($x64) @(New-Report $shaA -NotRun @('Installed package', 'Nine languages'))
    Assert-That (-not $g.Pass -and @($g.Lines | Where-Object { $_ -like '*left out what a release needs: Nine languages*' }).Count -eq 1) 'a report that left out the nine languages fails, by name'
    $g = Gate @($x64) @((New-Report $shaA -Verdict 'fail' -At '2026-01-01T09:00:00'), (New-Report $shaA -At '2026-01-01T11:00:00'))
    Assert-That ($g.Pass) 'an earlier failed run does not outvote a later pass on the same bytes'
    $g = Gate @($x64) @((New-Report $shaA -At '2026-01-01T09:00:00'), (New-Report $shaA -At '2026-01-01T11:00:00'))
    Assert-That ($g.Pass -and @($g.Lines | Where-Object { $_ -like 'PASS*on 2026-01-01 11:00*' }).Count -eq 1) 'of two complete passing reports the newest is the one quoted'
    $partial = @('Installed package', 'Seeded profile, network cut (pass B)')
    $g = Gate @($x64) @((New-Report $shaA -At '2026-01-01T09:00:00'), (New-Report $shaA -NotRun $partial -At '2026-01-01T11:00:00'))
    Assert-That ($g.Pass -and @($g.Lines | Where-Object { $_ -like 'PASS*on 2026-01-01 09:00*' }).Count -eq 1) 'a later first-pass-only run does not erase an earlier complete one, and the complete one is quoted'
    $g = Gate @($x64) @((New-Report $shaA -NotRun $partial -At '2026-01-01T09:00:00'), (New-Report $shaA -NotRun $partial -At '2026-01-01T11:00:00'))
    Assert-That (-not $g.Pass) 'two first-pass-only runs do not add up to a complete one'
    # As read back from a file, 'at' is a DateTime, and as text it prints month first: 31 December
    # then sorts after the 1 January that follows it. As a time it does not.
    $december = New-Report $shaA; $december.at = [datetime]'2026-12-31T10:00:00'
    $january = New-Report $shaA; $january.at = [datetime]'2027-01-01T10:00:00'
    $g = Gate @($x64) @($january, $december)
    Assert-That ($g.Pass -and @($g.Lines | Where-Object { $_ -like 'PASS*on 2027-01-01 10:00*' }).Count -eq 1) 'reports are ordered by time, not by how a date prints'
    $g = Gate @($arm) @()
    Assert-That (-not $g.Pass -and @($g.Lines | Where-Object { $_ -like '*no package was started*' }).Count -eq 1) 'arm64 alone, not started, is not a pass'
    $g = Gate @($x64, $arm) @(New-Report $shaA) -Allow @()
    Assert-That (-not $g.Pass) 'with nothing on the not-started list, arm64 without a report fails'
    $g = Gate @($x64, $arm) @((New-Report $shaA), (New-Report $shaB))
    Assert-That ($g.Pass -and @($g.NotStarted).Count -eq 0) 'when arm64 has its own report nothing is listed as not started'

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

#region The gate

if (-not $Version) { throw 'give -Version (or -SelfTest).' }
if (-not (Test-VersionShape $Version)) { throw "'$Version' is not a four-part version ending in .0" }
$repoRoot = Split-Path $PSScriptRoot -Parent
if (-not $DistDir) { $DistDir = Join-Path $repoRoot 'dist' }
if (-not $ReportDir) { $ReportDir = Join-Path $DistDir "smoke\$Version" }

$packages = @()
if (Test-Path -LiteralPath $DistDir) {
    $packages = @(Get-ChildItem -LiteralPath $DistDir -File -Filter "RORORO-Store-*-$Version.msix" | Sort-Object Name | ForEach-Object {
            [pscustomobject]@{ Name = $_.Name; Architecture = (Get-PackageArchitecture $_.Name)
                Sha256 = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant() } })
}
$reports = @()
if (Test-Path -LiteralPath $ReportDir) {
    $reports = @(Get-ChildItem -LiteralPath $ReportDir -File -Filter '*.json' | ForEach-Object {
            try { Get-Content -LiteralPath $_.FullName -Raw | ConvertFrom-Json } catch { Write-Host "unreadable report, ignored: $($_.Name)" -ForegroundColor Yellow } })
}

Write-Host "Smoke gate for $Version ($(@($packages).Count) Store package(s) in $DistDir, $(@($reports).Count) report(s))"
$gate = Get-GateVerdict -Packages $packages -Reports $reports -Version $Version -AllowNotStarted $AllowNotStarted -AllowedNotRun $script:AllowedNotRun -RequiredPass $script:RequiredPass
foreach ($line in $gate.Lines) {
    $colour = if ($line -like 'FAIL*') { 'Red' } elseif ($line -like 'PASS*') { 'Green' } elseif ($line -like 'NOT STARTED*') { 'Yellow' } else { 'DarkGray' }
    Write-Host "  $line" -ForegroundColor $colour
}
Write-Host ''
if ($gate.Pass) {
    Write-Host 'GATE: pass.' -ForegroundColor Green
    if (@($gate.NotStarted).Count -gt 0) { Write-Host "Shipping without a start: $($gate.NotStarted -join ', '). The release report must say so." -ForegroundColor Yellow }
    exit 0
}
Write-Host 'GATE: fail. Do not commit the Store submission on these packages.' -ForegroundColor Red
exit 1

#endregion
