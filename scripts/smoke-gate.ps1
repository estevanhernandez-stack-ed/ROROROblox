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

    -RequireInstalled is the isolated lane's gate: the report must also carry every row of the
    installed pass as a pass (scripts/smoke/installed.ps1), and "Installed package" may no longer
    be listed as not run. A lane that built every package it gates passes -AllowNotStarted none.

    -Release is the release rule (the owner's ruling, 2026-12-11), and it is what stands before
    a Store commit. It asks for:
      - a Store package for x64 and one for arm64, each with a report that holds every row of
        the installed pass (the runner lane's; scripts/smoke/fetch-lane-packages.ps1 brings
        the packages and their reports into dist/);
      - the signed sideload file, with a report of it started unpacked on this PC and a
        report of it installed in Windows Sandbox (scripts/smoke/sandbox-lane.ps1);
      - -Rehearsal <files>: each named rehearsal in a passing rehearsal report for the
        sideload file's bytes; or -NoRehearsal "<why>": the release's own statement that it
        adds nothing that shows only after a Roblox event. One of the two, never neither.
    Nothing may be listed as not started.

    Design: docs/cart-runs/2026-12-11-release-smoke-gate/design.md, section 7.

.EXAMPLE
    pwsh scripts/smoke-gate.ps1 -Version 1.44.0.0

.EXAMPLE
    pwsh scripts/smoke-gate.ps1 -Version 1.45.0.0 -Release -Rehearsal scripts/smoke/rehearsals/1.44-human-check.json
#>
[CmdletBinding()]
param(
    [string]$Version,
    [string]$DistDir,
    [string]$ReportDir,
    # Architectures a release may ship without a start, because nothing here can start them.
    # Named on every run. Remove 'arm64' the day an arm lane exists.
    [string[]]$AllowNotStarted = @('arm64'),
    # Also require the installed pass: every row it writes, as a pass. For a lane that ran the
    # smoke with -Installed on a machine with no RoRoRo. The local lane cannot meet it.
    [switch]$RequireInstalled,
    # The release rule (the owner's ruling, 2026-12-11). Every Store package, x64 and arm64,
    # with the installed pass and nothing allowed as not started; the signed sideload file
    # started unpacked on this PC and installed in Windows Sandbox; and what the release
    # adds that needs a Roblox event rehearsed, or a stated reason it adds nothing of the kind.
    [switch]$Release,
    # With -Release: the rehearsal files (scripts/smoke/rehearsals/*.json) this release must show.
    [string[]]$Rehearsal,
    # With -Release and no -Rehearsal: why this release has none, in a sentence. It is printed.
    [string]$NoRehearsal,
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

# What a Sandbox report (smoke-release.ps1 -InstalledOnly) leaves out: the unpacked passes,
# which the local smoke of the same file covers. The names are smoke-release.ps1's own, and
# the self-test reads them out of that file.
$script:InstalledOnlyNotRun = @('Empty profile, network on (pass A)', 'Seeded profile, network cut (pass B)', 'Nine languages')

# The architectures a release ships as Store packages.
$script:ReleaseArchitectures = @('x64', 'arm64')

# $script:InstalledRows: the rows a complete installed pass writes. One copy, in the file that
# writes them. Loading it changes nothing.
. (Join-Path $PSScriptRoot 'smoke\installed.ps1')

#region Pure parts (covered by -SelfTest)

function Get-GateRequirements {
    # What a report may leave out and what it must hold, for the local lane and for a lane that
    # installs the package.
    param([bool]$RequireInstalled)
    if ($RequireInstalled) { return [pscustomobject]@{ AllowedNotRun = @(); RequiredPass = @($script:RequiredPass) + @($script:InstalledRows) } }
    return [pscustomobject]@{ AllowedNotRun = @($script:AllowedNotRun); RequiredPass = @($script:RequiredPass) }
}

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

function Test-HasProperty { param($Object, [string]$Name) return [bool]($Object -and $Object.PSObject.Properties[$Name]) }

function Test-SmokeReport {
    # A report scripts/smoke-release.ps1 wrote: it names the bytes and lists its checks.
    param($Report)
    return (Test-HasProperty $Report 'packageSha256') -and (Test-HasProperty $Report 'checks') -and (Test-HasProperty $Report 'verdict') -and (Test-HasProperty $Report 'version')
}

function Test-RehearsalReport {
    # A report scripts/smoke/rehearse.ps1 wrote: it names the bytes and what it rehearsed.
    param($Report)
    return (Test-HasProperty $Report 'sha256') -and (Test-HasProperty $Report 'rehearsals') -and (Test-HasProperty $Report 'verdict')
}

function Get-SideloadPackageName { param([string]$Version) return "RORORO-Sideload-x64-$Version.msix" }

function Get-ArchitectureVerdict {
    # A release ships every architecture on the list. One that is missing is not "nothing to
    # gate": it is a package nobody built.
    param($Packages, [string[]]$Required)
    $lines = New-Object System.Collections.Generic.List[string]
    $have = @(@($Packages) | Where-Object { $_ } | ForEach-Object { [string]$_.Architecture })
    foreach ($a in @($Required)) {
        if ($have -notcontains $a) { $lines.Add("FAIL    no Store package for $a was found: a release ships $(@($Required) -join ' and ')") }
    }
    return [pscustomobject]@{ Pass = ($lines.Count -eq 0); Lines = $lines.ToArray() }
}

function Get-SideloadVerdict {
    # The signed sideload file needs two kinds of evidence about the same bytes: started
    # unpacked on this PC (passes A and B), and installed in Windows Sandbox (the installed
    # rows). A single report holding both would do for each; no lane writes one for a signed
    # file, because the PC that signs it has a RoRoRo installed.
    param($Package, $Reports, [string]$Version)
    $lines = New-Object System.Collections.Generic.List[string]
    if (-not $Package) {
        $lines.Add("FAIL    $(Get-SideloadPackageName $Version) was not found: a release ships the signed sideload file")
        return [pscustomobject]@{ Pass = $false; Lines = $lines.ToArray() }
    }
    $unpacked = Get-GateVerdict -Packages @($Package) -Reports $Reports -Version $Version -AllowNotStarted @() -AllowedNotRun $script:AllowedNotRun -RequiredPass $script:RequiredPass
    $installed = Get-GateVerdict -Packages @($Package) -Reports $Reports -Version $Version -AllowNotStarted @() -AllowedNotRun $script:InstalledOnlyNotRun -RequiredPass (@($script:RequiredPass) + @($script:InstalledRows))
    foreach ($l in @($unpacked.Lines)) { $lines.Add($l.Replace("$($Package.Name):", "$($Package.Name), unpacked on this PC:")) }
    foreach ($l in @($installed.Lines)) { $lines.Add($l.Replace("$($Package.Name):", "$($Package.Name), installed in Windows Sandbox:")) }
    if (-not $installed.Pass) { $lines.Add('        the signed sideload file is installed by scripts/smoke/sandbox-lane.ps1 (with -Tag HEAD -RequireTagCommit)') }
    return [pscustomobject]@{ Pass = ($unpacked.Pass -and $installed.Pass); Lines = $lines.ToArray() }
}

function Get-RehearsalGateVerdict {
    # Package: the sideload file {Name, Sha256}. RehearsalReports: parsed <package>.rehearsal.json
    # objects. Required: the names (each rehearsal file's "name") this release must show.
    # NoRehearsal: the stated reason it has none. One of the two must be given, never both.
    param($Package, $RehearsalReports, [string[]]$Required, [string]$NoRehearsal)
    $lines = New-Object System.Collections.Generic.List[string]
    $Required = @(@($Required) | Where-Object { $_ })
    $reason = ([string]$NoRehearsal).Trim()
    if ($Required.Count -gt 0 -and $reason) {
        $lines.Add('FAIL    both -Rehearsal and -NoRehearsal were given: a release either rehearses its new surface or says it has none')
        return [pscustomobject]@{ Pass = $false; Lines = $lines.ToArray() }
    }
    if ($Required.Count -eq 0) {
        if (-not $reason) {
            $lines.Add('FAIL    neither -Rehearsal nor -NoRehearsal was given: name the rehearsal files for what this release adds, or say in a sentence why it has none')
            return [pscustomobject]@{ Pass = $false; Lines = $lines.ToArray() }
        }
        $lines.Add("STATED  no rehearsal for this release: $reason")
        return [pscustomobject]@{ Pass = $true; Lines = $lines.ToArray() }
    }
    if (-not $Package) {
        $lines.Add('FAIL    a rehearsal runs on the installed sideload file, and that file was not found')
        return [pscustomobject]@{ Pass = $false; Lines = $lines.ToArray() }
    }
    $mine = @(@($RehearsalReports) | Where-Object { (Test-RehearsalReport $_) -and [string]$_.sha256 -eq [string]$Package.Sha256 -and [string]$_.verdict -eq 'pass' })
    $pass = $true
    foreach ($name in $Required) {
        $shown = @($mine | Where-Object { @($_.rehearsals | ForEach-Object { [string]$_ }) -contains $name })
        if ($shown.Count -eq 0) {
            $pass = $false
            $lines.Add("FAIL    not rehearsed on these bytes: $name. Run scripts/smoke/sandbox-lane.ps1 on $($Package.Name) with -Rehearsal and its file.")
        }
        else { $lines.Add("PASS    rehearsed on $($Package.Name) (a stand-in, not the event): $name") }
    }
    return [pscustomobject]@{ Pass = $pass; Lines = $lines.ToArray() }
}

function Get-GateVerdict {
    # Packages: {Name, Sha256, Architecture}. Reports: parsed report objects (verdict, version,
    # packageSha256, checks[{name,status}]). Returns {Pass, Lines[], NotStarted[]}.
    param($Packages, $Reports, [string]$Version, [string[]]$AllowNotStarted, [string[]]$AllowedNotRun, [string[]]$RequiredPass)
    $Packages = @(@($Packages) | Where-Object { $_ })
    # Only smoke reports. A rehearsal's report sits in the same folder and has another shape;
    # until 2026-12-11 one beside the smoke reports stopped this script with an error.
    $Reports = @(@($Reports) | Where-Object { Test-SmokeReport $_ })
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
            if ($unproved.Count -gt 0) {
                $hints = @()
                if ($unproved -contains 'Stamped commit') { $hints += 'for the commit stamp, run the smoke with -Tag HEAD -RequireTagCommit' }
                if (@($unproved | Where-Object { $_ -like 'Installed *' }).Count -gt 0) { $hints += 'for the installed rows, run the smoke with -Installed on a machine with no RoRoRo' }
                $why += "did not hold what a release must prove: $($unproved -join '; ')$(if ($hints.Count -gt 0) { " ($($hints -join '; '))" })"
            }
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

function New-GateRecord {
    # What the gate leaves beside the reports, for the Store commit to read
    # (store-listing-console, `submit_write.py commit`, for an app whose config asks for it).
    # Written on every run, pass or fail, so a later failure always replaces an earlier pass.
    # The commit takes only release = true and pass = true, and compares each package it
    # uploaded with the hashes here. Packages: {Name, Sha256, Architecture}.
    param([string]$Version, [bool]$Release, [bool]$Pass, $Packages, [string[]]$Lines, [string]$At)
    return [ordered]@{
        kind = 'rororo-smoke-gate'; version = $Version; release = $Release; pass = $Pass; at = $At
        packages = @(@($Packages) | Where-Object { $_ } | ForEach-Object { [ordered]@{ name = $_.Name; sha256 = $_.Sha256; architecture = $_.Architecture } })
        lines = @($Lines)
    }
}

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
        param([string]$Sha, [string]$Verdict = 'pass', [string]$ReportVersion = '2.5.0.0', [string[]]$NotRun = @('Installed package'), [string]$At = '2026-01-01T10:00:00', [string]$Stamp = 'pass', [string[]]$AlsoPassed = @(), [string[]]$Noted = @())
        $checks = @([pscustomobject]@{ name = 'It started'; status = 'pass' }) + @($NotRun | Where-Object { $_ } | ForEach-Object { [pscustomobject]@{ name = $_; status = 'not-run' } })
        $checks += @($AlsoPassed | Where-Object { $_ } | ForEach-Object { [pscustomobject]@{ name = $_; status = 'pass' } })
        $checks += @($Noted | Where-Object { $_ } | ForEach-Object { [pscustomobject]@{ name = $_; status = 'note' } })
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

    # ---- The isolated lane's gate: the installed pass is required, row by row.
    $local = Get-GateRequirements -RequireInstalled $false
    Assert-That ((@($local.AllowedNotRun) -join '|') -ceq 'Installed package' -and (@($local.RequiredPass) -join '|') -ceq 'Stamped commit') 'without -RequireInstalled the gate asks what it asked before'
    $lane = Get-GateRequirements -RequireInstalled $true
    Assert-That (@($script:InstalledRows).Count -eq 11) "the installed pass has eleven rows (it has $(@($script:InstalledRows).Count))"
    Assert-That (@($lane.AllowedNotRun).Count -eq 0) 'with -RequireInstalled nothing may be left out'
    Assert-That (@($lane.RequiredPass).Count -eq 12 -and @($lane.RequiredPass) -contains 'Stamped commit' -and @($script:InstalledRows | Where-Object { @($lane.RequiredPass) -notcontains $_ }).Count -eq 0) 'with -RequireInstalled the commit stamp and every installed row are required'
    function LaneGate { param($Packages, $Reports) return Get-GateVerdict -Packages $Packages -Reports $Reports -Version '2.5.0.0' -AllowNotStarted @() -AllowedNotRun $lane.AllowedNotRun -RequiredPass $lane.RequiredPass }
    $g = LaneGate @($x64) @(New-Report $shaA -NotRun @() -AlsoPassed $script:InstalledRows)
    Assert-That ($g.Pass) 'a report with every installed row passed passes the lane gate'
    $g = LaneGate @($x64) @(New-Report $shaA)
    Assert-That (-not $g.Pass -and @($g.Lines | Where-Object { $_ -like '*left out what a release needs: Installed package*' -and $_ -like '*run the smoke with -Installed*' }).Count -eq 1) 'a local report fails the lane gate: the installed package was not run'
    foreach ($row in $script:InstalledRows) {
        $others = @($script:InstalledRows | Where-Object { $_ -ne $row })
        $g = LaneGate @($x64) @(New-Report $shaA -NotRun @() -AlsoPassed $others)
        Assert-That (-not $g.Pass -and @($g.Lines | Where-Object { $_ -like "*did not hold what a release must prove: $row*" }).Count -eq 1) "a report without '$row' fails the lane gate, by name"
        $g = LaneGate @($x64) @(New-Report $shaA -NotRun @() -AlsoPassed $others -Noted @($row))
        Assert-That (-not $g.Pass) "a report with '$row' only noted fails the lane gate"
    }
    $g = Gate @($x64) @(New-Report $shaA -NotRun @() -AlsoPassed $script:InstalledRows)
    Assert-That ($g.Pass) 'a report that also ran the installed pass still passes the local gate'
    $g = LaneGate @($x64) @((New-Report $shaA -NotRun @() -AlsoPassed $script:InstalledRows -At '2026-01-01T09:00:00'), (New-Report $shaA -At '2026-01-01T11:00:00'))
    Assert-That ($g.Pass -and @($g.Lines | Where-Object { $_ -like 'PASS*on 2026-01-01 09:00*' }).Count -eq 1) 'a later local run does not erase an earlier installed one'

    # ---- A rehearsal's report in the same folder is not a smoke report, and does not stop the gate.
    $rehearsalShape = [pscustomobject]@{ package = $x64.Name; sha256 = $shaA; verdict = 'pass'; reason = 'r'; rehearsals = @('one'); steps = @() }
    $g = $null
    try { $g = Gate @($x64) @((New-Report $shaA), $rehearsalShape) } catch { }
    Assert-That ($null -ne $g -and $g.Pass) "a rehearsal's report beside the smoke reports does not stop the gate"
    $g = $null
    try { $g = Gate @($x64) @($rehearsalShape) } catch { }
    Assert-That ($null -ne $g -and -not $g.Pass) "and a rehearsal's report alone is not a smoke report for those bytes"
    Assert-That ((Test-SmokeReport (New-Report $shaA)) -and -not (Test-SmokeReport $rehearsalShape) -and (Test-RehearsalReport $rehearsalShape) -and -not (Test-RehearsalReport (New-Report $shaA))) 'the two report shapes are told apart'
    # ---- The Setup lane's report (scripts/smoke/setup-lane.ps1) sits in the same folder too. It
    # is about the Setup file, which is not a Store package: neither shape, and it stops nothing.
    $setupShape = [pscustomobject]@{ verdict = 'pass'; reason = 'r'; lane = 'setup'; version = '2.5.0.0'; setupFile = 'RORORO-win-Setup.exe'; setupSha256 = $shaA; checks = @() }
    Assert-That (-not (Test-SmokeReport $setupShape) -and -not (Test-RehearsalReport $setupShape)) "the Setup lane's report is neither a smoke report nor a rehearsal report"
    $g = $null
    try { $g = Gate @($x64) @((New-Report $shaA), $setupShape) } catch { }
    Assert-That ($null -ne $g -and $g.Pass) "a Setup lane's report beside the smoke reports does not stop the gate"
    $g = $null
    try { $g = Gate @($x64) @($setupShape) } catch { }
    Assert-That ($null -ne $g -and -not $g.Pass) "and a passing Setup report with the same hash is not a smoke report for a Store package"

    # ---- The release rule.
    $smokeSource = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'smoke-release.ps1') -Raw
    foreach ($row in $script:InstalledOnlyNotRun) {
        Assert-That ($smokeSource.Contains("'$row'")) "smoke-release.ps1 still writes a row named '$row' (a Sandbox report may leave it out by that name)"
    }
    Assert-That ((Get-SideloadPackageName '2.5.0.0') -ceq 'RORORO-Sideload-x64-2.5.0.0.msix') 'the sideload file is named as build-msix.ps1 names it'
    Assert-That ((Get-ArchitectureVerdict @($x64, $arm) $script:ReleaseArchitectures).Pass) 'x64 and arm64 together are what a release ships'
    $a = Get-ArchitectureVerdict @($x64) $script:ReleaseArchitectures
    Assert-That (-not $a.Pass -and @($a.Lines | Where-Object { $_ -like 'FAIL*no Store package for arm64*' }).Count -eq 1) 'a release with no arm64 package fails, by name'
    $a = Get-ArchitectureVerdict @($arm) $script:ReleaseArchitectures
    Assert-That (-not $a.Pass -and @($a.Lines | Where-Object { $_ -like 'FAIL*no Store package for x64*' }).Count -eq 1) 'a release with no x64 package fails, by name'
    Assert-That (-not (Get-ArchitectureVerdict @() $script:ReleaseArchitectures).Pass) 'a release with no Store package fails'

    $side = [pscustomobject]@{ Name = 'RORORO-Sideload-x64-2.5.0.0.msix'; Sha256 = $shaC; Architecture = '' }
    $localSide = New-Report $shaC -At '2026-01-01T09:00:00'
    $sandboxSide = New-Report $shaC -NotRun $script:InstalledOnlyNotRun -AlsoPassed $script:InstalledRows -At '2026-01-01T10:00:00'
    $s = Get-SideloadVerdict -Package $side -Reports @($localSide, $sandboxSide) -Version '2.5.0.0'
    Assert-That ($s.Pass -and @($s.Lines | Where-Object { $_ -like 'PASS*unpacked on this PC:*09:00*' }).Count -eq 1 -and @($s.Lines | Where-Object { $_ -like 'PASS*installed in Windows Sandbox:*10:00*' }).Count -eq 1) 'the sideload file passes on a local report and a Sandbox report for the same bytes, each quoted'
    $s = Get-SideloadVerdict -Package $side -Reports @($localSide) -Version '2.5.0.0'
    Assert-That (-not $s.Pass -and @($s.Lines | Where-Object { $_ -like 'FAIL*installed in Windows Sandbox:*' }).Count -eq 1 -and @($s.Lines | Where-Object { $_ -like '*sandbox-lane.ps1*' }).Count -eq 1) 'the sideload file with only a local report fails, and the line names the Sandbox lane'
    $s = Get-SideloadVerdict -Package $side -Reports @($sandboxSide) -Version '2.5.0.0'
    Assert-That (-not $s.Pass -and @($s.Lines | Where-Object { $_ -like 'FAIL*unpacked on this PC:*' }).Count -eq 1) 'the sideload file with only a Sandbox report fails: the unpacked passes were left out'
    $s = Get-SideloadVerdict -Package $side -Reports @($localSide, (New-Report $shaA -NotRun $script:InstalledOnlyNotRun -AlsoPassed $script:InstalledRows)) -Version '2.5.0.0'
    Assert-That (-not $s.Pass) 'a Sandbox report for other bytes does not cover the sideload file'
    $s = Get-SideloadVerdict -Package $side -Reports @($localSide, (New-Report $shaC -NotRun $script:InstalledOnlyNotRun -AlsoPassed $script:InstalledRows -Stamp 'note')) -Version '2.5.0.0'
    Assert-That (-not $s.Pass) 'a Sandbox report whose commit stamp was only noted does not cover the sideload file'
    $s = Get-SideloadVerdict -Package $side -Reports @($localSide, (New-Report $shaC -NotRun $script:InstalledOnlyNotRun -AlsoPassed @($script:InstalledRows | Select-Object -Skip 1))) -Version '2.5.0.0'
    Assert-That (-not $s.Pass) 'a Sandbox report short of one installed row does not cover the sideload file'
    $s = Get-SideloadVerdict -Package $side -Reports @($localSide, (New-Report $shaC -Verdict 'fail' -NotRun $script:InstalledOnlyNotRun -AlsoPassed $script:InstalledRows)) -Version '2.5.0.0'
    Assert-That (-not $s.Pass) 'a failing Sandbox report does not cover the sideload file'
    $s = Get-SideloadVerdict -Package $null -Reports @($localSide, $sandboxSide) -Version '2.5.0.0'
    Assert-That (-not $s.Pass -and $s.Lines[0] -like 'FAIL*RORORO-Sideload-x64-2.5.0.0.msix was not found*') 'a release with no sideload file fails, by name'
    $whole = New-Report $shaC -NotRun @() -AlsoPassed $script:InstalledRows
    Assert-That ((Get-SideloadVerdict -Package $side -Reports @($whole) -Version '2.5.0.0').Pass) 'one report that ran everything, installed pass included, covers both'

    function New-RehearsalReport { param([string]$Sha, [string[]]$Names, [string]$Verdict = 'pass') return [pscustomobject]@{ package = 'p'; sha256 = $Sha; verdict = $Verdict; reason = 'r'; rehearsals = @($Names); steps = @() } }
    $r = Get-RehearsalGateVerdict -Package $side -RehearsalReports @(New-RehearsalReport $shaC @('one', 'two')) -Required @('one', 'two') -NoRehearsal ''
    Assert-That ($r.Pass -and @($r.Lines | Where-Object { $_ -like 'PASS*a stand-in, not the event*' }).Count -eq 2) 'every named rehearsal in a passing report for these bytes passes, and each line says it was a stand-in'
    $r = Get-RehearsalGateVerdict -Package $side -RehearsalReports @(New-RehearsalReport $shaC @('one')) -Required @('one', 'two') -NoRehearsal ''
    Assert-That (-not $r.Pass -and @($r.Lines | Where-Object { $_ -like 'FAIL*not rehearsed on these bytes: two*' }).Count -eq 1) 'a named rehearsal no report shows fails, by name'
    $r = Get-RehearsalGateVerdict -Package $side -RehearsalReports @((New-RehearsalReport $shaC @('one')), (New-RehearsalReport $shaC @('two'))) -Required @('one', 'two') -NoRehearsal ''
    Assert-That ($r.Pass) 'two passing reports may each show one of them'
    $r = Get-RehearsalGateVerdict -Package $side -RehearsalReports @(New-RehearsalReport $shaC @('one') 'fail') -Required @('one') -NoRehearsal ''
    Assert-That (-not $r.Pass) 'a failing rehearsal report shows nothing'
    $r = Get-RehearsalGateVerdict -Package $side -RehearsalReports @(New-RehearsalReport $shaA @('one')) -Required @('one') -NoRehearsal ''
    Assert-That (-not $r.Pass) 'a rehearsal on other bytes shows nothing about these'
    $r = Get-RehearsalGateVerdict -Package $side -RehearsalReports @((New-Report $shaC), (New-RehearsalReport $shaC @('one'))) -Required @('one') -NoRehearsal ''
    Assert-That ($r.Pass) 'a smoke report among the rehearsal reports is passed over'
    $r = Get-RehearsalGateVerdict -Package $side -RehearsalReports @() -Required @() -NoRehearsal 'nothing new that needs a Roblox event'
    Assert-That ($r.Pass -and $r.Lines[0] -ceq 'STATED  no rehearsal for this release: nothing new that needs a Roblox event') 'a stated reason passes and is printed as stated'
    $r = Get-RehearsalGateVerdict -Package $side -RehearsalReports @() -Required @() -NoRehearsal '   '
    Assert-That (-not $r.Pass -and $r.Lines[0] -like 'FAIL*neither -Rehearsal nor -NoRehearsal*') 'neither a rehearsal nor a reason fails: saying nothing is not a statement'
    $r = Get-RehearsalGateVerdict -Package $side -RehearsalReports @(New-RehearsalReport $shaC @('one')) -Required @('one') -NoRehearsal 'none'
    Assert-That (-not $r.Pass) 'a rehearsal and a reason for having none, together, fail'
    $r = Get-RehearsalGateVerdict -Package $null -RehearsalReports @(New-RehearsalReport $shaC @('one')) -Required @('one') -NoRehearsal ''
    Assert-That (-not $r.Pass) 'a rehearsal with no sideload file to match fails'

    # ---- The record the Store commit reads.
    $pk = @([pscustomobject]@{ Name = 'RORORO-Store-x64-2.5.0.0.msix'; Sha256 = ('a' * 64); Architecture = 'x64' }, [pscustomobject]@{ Name = 'RORORO-Store-arm64-2.5.0.0.msix'; Sha256 = ('b' * 64); Architecture = 'arm64' })
    $rec = New-GateRecord -Version '2.5.0.0' -Release $true -Pass $true -Packages $pk -Lines @('PASS    x64', 'PASS    arm64') -At '2026-01-01T00:00:00Z'
    $back = $rec | ConvertTo-Json -Depth 5 | ConvertFrom-Json
    Assert-That ($back.kind -ceq 'rororo-smoke-gate' -and $back.version -ceq '2.5.0.0' -and $back.release -eq $true -and $back.pass -eq $true) 'the record names itself, the version, the rule it ran under and the answer'
    Assert-That (@($back.packages).Count -eq 2 -and $back.packages[0].sha256 -ceq ('a' * 64) -and $back.packages[1].architecture -ceq 'arm64') 'the record names each package by its hash'
    Assert-That (-not (Test-SmokeReport $back) -and -not (Test-RehearsalReport $back)) "the record in the report folder is neither a smoke report nor a rehearsal report, so the next run passes over it"
    $back = New-GateRecord -Version '2.5.0.0' -Release $false -Pass $true -Packages @($pk[0]) -Lines @() -At 'x' | ConvertTo-Json -Depth 5 | ConvertFrom-Json
    Assert-That ($back.release -eq $false -and @($back.packages).Count -eq 1) 'a run without -Release says so, and the commit refuses it'
    $back = New-GateRecord -Version '2.5.0.0' -Release $true -Pass $false -Packages @() -Lines @('FAIL    no Store package') -At 'x' | ConvertTo-Json -Depth 5 | ConvertFrom-Json
    Assert-That ($back.pass -eq $false -and @($back.packages).Count -eq 0) 'a failing run is written too, with no packages if none was found'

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

# The record the Store commit reads. An old one goes first, so a run that stops before its
# answer leaves no record at all rather than an earlier pass.
$recordPath = Join-Path $ReportDir 'smoke-gate.json'
if (Test-Path -LiteralPath $recordPath) { Remove-Item -LiteralPath $recordPath -Force }
function Write-GateRecord {
    param([bool]$Pass, [string[]]$Lines)
    New-Item -ItemType Directory -Path $ReportDir -Force | Out-Null
    $record = New-GateRecord -Version $Version -Release ([bool]$Release) -Pass $Pass -Packages $packages -Lines $Lines -At ((Get-Date).ToUniversalTime().ToString('o'))
    [IO.File]::WriteAllText($recordPath, ($record | ConvertTo-Json -Depth 5), (New-Object Text.UTF8Encoding $false))
    Write-Host "record: $recordPath"
}

$packages = @()
if (Test-Path -LiteralPath $DistDir) {
    $packages = @(Get-ChildItem -LiteralPath $DistDir -File -Filter "RORORO-Store-*-$Version.msix" | Sort-Object Name | ForEach-Object {
            [pscustomobject]@{ Name = $_.Name; Architecture = (Get-PackageArchitecture $_.Name)
                Sha256 = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant() } })
}
$everyReport = @()
if (Test-Path -LiteralPath $ReportDir) {
    $everyReport = @(Get-ChildItem -LiteralPath $ReportDir -File -Filter '*.json' | ForEach-Object {
            try { Get-Content -LiteralPath $_.FullName -Raw | ConvertFrom-Json } catch { Write-Host "unreadable report, ignored: $($_.Name)" -ForegroundColor Yellow } })
}
$reports = @($everyReport | Where-Object { Test-SmokeReport $_ })
$rehearsalReports = @($everyReport | Where-Object { Test-RehearsalReport $_ })

if (-not $Release -and ($Rehearsal -or $NoRehearsal)) { throw '-Rehearsal and -NoRehearsal belong to -Release.' }
if ($Release) {
    # The release rule asks for everything; a switch that asks for less is not combined with it.
    if ($PSBoundParameters.ContainsKey('AllowNotStarted')) { throw '-Release allows nothing as not started; leave -AllowNotStarted out.' }
    $RequireInstalled = $true
    $AllowNotStarted = @()
}

Write-Host "Smoke gate for $Version ($(@($packages).Count) Store package(s) in $DistDir, $(@($reports).Count) smoke report(s), $(@($rehearsalReports).Count) rehearsal report(s))"
if ($Release) { Write-Host '  the release rule: x64 and arm64 Store packages installed on runners, the sideload file unpacked here and installed in Windows Sandbox, the new surface rehearsed or stated as none' -ForegroundColor DarkGray }
$need = Get-GateRequirements -RequireInstalled ([bool]$RequireInstalled)
if ($RequireInstalled) { Write-Host '  the installed pass is required: every row of it, as a pass' -ForegroundColor DarkGray }
# pwsh -File hands '-AllowNotStarted ""' over as one empty string: that is an empty list.
# 'none' is the same list, said in a word a command line can carry.
$AllowNotStarted = @($AllowNotStarted | ForEach-Object { $_ -split ',' } | ForEach-Object { $_.Trim() } | Where-Object { $_ -and $_ -ne 'none' })
$gate = Get-GateVerdict -Packages $packages -Reports $reports -Version $Version -AllowNotStarted $AllowNotStarted -AllowedNotRun $need.AllowedNotRun -RequiredPass $need.RequiredPass
$allLines = @($gate.Lines)
$allPass = [bool]$gate.Pass
if ($Release) {
    $sideName = Get-SideloadPackageName $Version
    $sidePath = Join-Path $DistDir $sideName
    $side = $null
    if (Test-Path -LiteralPath $sidePath) { $side = [pscustomobject]@{ Name = $sideName; Architecture = ''; Sha256 = (Get-FileHash -LiteralPath $sidePath -Algorithm SHA256).Hash.ToLowerInvariant() } }
    # The names a release must show are each rehearsal file's own "name". A file that cannot be
    # read is a failure, not a rehearsal the release does without.
    $requiredNames = @()
    $unreadable = @()
    foreach ($file in @($Rehearsal | ForEach-Object { $_ -split ',' } | ForEach-Object { $_.Trim() } | Where-Object { $_ })) {
        $name = ''
        try { $parsed = Get-Content -LiteralPath $file -Raw | ConvertFrom-Json; if (Test-HasProperty $parsed 'name') { $name = ([string]$parsed.name).Trim() } } catch { }
        if ($name) { $requiredNames += $name } else { $unreadable += $file }
    }
    $parts = @(
        (Get-ArchitectureVerdict -Packages $packages -Required $script:ReleaseArchitectures),
        (Get-SideloadVerdict -Package $side -Reports $reports -Version $Version),
        (Get-RehearsalGateVerdict -Package $side -RehearsalReports $rehearsalReports -Required $requiredNames -NoRehearsal $NoRehearsal)
    )
    foreach ($part in $parts) { $allLines += @($part.Lines); if (-not $part.Pass) { $allPass = $false } }
    foreach ($file in $unreadable) { $allPass = $false; $allLines += "FAIL    the rehearsal file could not be read, or names nothing: $file" }
}
foreach ($line in $allLines) {
    $colour = if ($line -like 'FAIL*') { 'Red' } elseif ($line -like 'PASS*') { 'Green' } elseif ($line -like 'NOT STARTED*' -or $line -like 'STATED*') { 'Yellow' } else { 'DarkGray' }
    Write-Host "  $line" -ForegroundColor $colour
}
Write-Host ''
Write-GateRecord -Pass $allPass -Lines $allLines
if ($allPass) {
    Write-Host 'GATE: pass.' -ForegroundColor Green
    if (@($gate.NotStarted).Count -gt 0) { Write-Host "Shipping without a start: $($gate.NotStarted -join ', '). The release report must say so." -ForegroundColor Yellow }
    exit 0
}
Write-Host 'GATE: fail. Do not commit the Store submission on these packages.' -ForegroundColor Red
exit 1

#endregion
