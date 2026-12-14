#Requires -Version 7.0
<#
.SYNOPSIS
    Breaks a RoRoRo package, or the smoke's own surroundings, one way at a time, and checks that
    scripts/smoke-release.ps1 exits 1 with the right check named.

.DESCRIPTION
    A check that has never been seen failing proves nothing. This script runs the real smoke
    against a good package first (it must exit 0), then once per break, and prints a table:
    CAUGHT, SURVIVED, or NOT APPLIED.

    Three kinds of break:
      flag      the good package, asked for the wrong way (another version).
      payload   the package unpacked, altered and packed again (a required DLL removed, or a
                line of its manifest changed).
      patched   a copy of smoke-release.ps1 with one or two lines changed, so the run meets a
                condition a good package never produces: a damaged or wrong-shaped seeded file,
                a route that names a control that is not there, a child ended by force, a file
                written into the folder the run must leave alone. The copy sits beside the
                original for the length of one run (its paths are worked out from where it
                sits) and is deleted in a finally. If the line to change is not in the script
                exactly once, the break is NOT APPLIED, and that is a failure of this script,
                not a pass.

    Lines that do not move:
      - The real data folder is never the target. The break that writes into "the real folder"
        points the copy at a decoy first; if that change cannot be made the write is not made.
      - The seeded profile is still started only behind the smoke's own network cut. No break
        touches the proxy.
      - Reports go to a scratch folder, never to dist/smoke: a break's report is not evidence
        about a release.
      - Like the smoke, it does not run beside a RoRoRo, and stops nothing it did not start.
      - A break of the installed pass (Lane = 'installed') runs only with -InstalledLane, on a
        machine with no RoRoRo. Anywhere else it is left out and named, never counted as caught.

    Exit 0  the good package passed and every break was caught.
    Exit 1  a break survived, was not applied, or the good package did not pass.
    Exit 2  the smoke could not run (RoRoRo is open, or a tool is missing).

.EXAMPLE
    pwsh scripts/smoke/breaks.ps1 -Package dist/RORORO-Store-x64-1.44.0.0.msix -Version 1.44.0.0
#>
[CmdletBinding()]
param(
    [string]$Package,
    [string]$Version,
    # Run only these breaks, by name. The good package is still run first unless -SkipBaseline.
    [string[]]$Only = @(),
    [switch]$SkipBaseline,
    # Also run the breaks of the installed pass. Only on a machine with no RoRoRo: the smoke
    # itself answers 2 anywhere else.
    [switch]$InstalledLane,
    [switch]$List
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$scriptsDir = Split-Path $PSScriptRoot -Parent
$smoke = Join-Path $scriptsDir 'smoke-release.ps1'

# Each break: what it is, how it is made, which checks must fail, and (where it says more than
# the name does) a word the failing check's evidence must carry.
#   Flags     extra arguments for the smoke.
#   Version   ask for this version instead of the real one.
#   Remove    payload files to delete before packing again.
#   Edits     (optional) triples for a payload file: the file, text that must occur in it
#             exactly once, and what replaces it.
#   Lane      (optional) 'installed': the break is of the installed pass; see -InstalledLane.
#   Patches   pairs of text in smoke-release.ps1: the first must occur exactly once.
#   Decoy     make a decoy folder and hand it to the copy as RORORO_SMOKE_BREAK_DECOY.
$breaks = @(
    [pscustomobject]@{
        Name = 'other-version'; Kind = 'flag'
        What = 'the good package, asked for as the next version'
        Version = 'next'; Flags = @('-EmptyProfileOnly'); Remove = @(); Patches = @(); Decoy = $false
        MustFail = @('Manifest', 'File version', 'Logged version'); Evidence = $null
    }
    [pscustomobject]@{
        Name = 'missing-dll'; Kind = 'payload'
        What = 'ROROROblox.Core.dll removed from the package'
        Version = $null; Flags = @('-EmptyProfileOnly'); Remove = @('ROROROblox.Core.dll'); Patches = @(); Decoy = $false
        MustFail = @('It started'); Evidence = 'exited with code'
    }
    [pscustomobject]@{
        Name = 'renamed-route'; Kind = 'patched'
        What = 'one route asks for a control id the app does not have'
        Version = $null; Flags = @('-EmptyProfileOnly'); Remove = @(); Decoy = $false
        Patches = @(, @(
                '$routesPath = Join-Path $repoRoot ''docs\ui-routes.json''',
                '$routesPath = Join-Path $repoRoot ''docs\ui-routes.json''; $breakRoutes = Get-Content -LiteralPath $routesPath -Raw | ConvertFrom-Json; (@($breakRoutes.surfaces | Where-Object { $_.name -eq ''preferences-accounts'' })[0]).open[1].aid = ''NavAccountsRenamed''; $routesPath = Join-Path ([IO.Path]::GetTempPath()) "rororo-break-routes-$PID.json"; $breakRoutes | ConvertTo-Json -Depth 12 | Set-Content -LiteralPath $routesPath -Encoding utf8'))
        MustFail = @('Walk'); Evidence = 'preferences-accounts'
    }
    [pscustomobject]@{
        Name = 'leaves-window-open'; Kind = 'patched'
        What = 'one route closes its dialog and leaves the Settings window behind it open'
        Version = $null; Flags = @('-EmptyProfileOnly'); Remove = @(); Decoy = $false
        Patches = @(, @(
                '$routesPath = Join-Path $repoRoot ''docs\ui-routes.json''',
                '$routesPath = Join-Path $repoRoot ''docs\ui-routes.json''; $breakRoutes = Get-Content -LiteralPath $routesPath -Raw | ConvertFrom-Json; $breakOne = @($breakRoutes.surfaces | Where-Object { $_.name -eq ''import-accounts'' })[0]; $breakOne.close = @($breakOne.close[0]); $routesPath = Join-Path ([IO.Path]::GetTempPath()) "rororo-break-routes-$PID.json"; $breakRoutes | ConvertTo-Json -Depth 12 | Set-Content -LiteralPath $routesPath -Encoding utf8'))
        MustFail = @('Walk'); Evidence = 'left open after its close: ShellWindow'
    }
    [pscustomobject]@{
        Name = 'forced-end'; Kind = 'patched'
        What = 'the first instance is ended by force instead of closed'
        Version = $null; Flags = @('-EmptyProfileOnly'); Remove = @(); Decoy = $false
        Patches = @(, @(
                '    $exitSecs = Stop-TestInstance -Process $p1',
                '    $p1.Kill(); [void]$p1.WaitForExit(10000); $exitSecs = 0.1'))
        MustFail = @('Clean exit'); Evidence = $null
    }
    [pscustomobject]@{
        Name = 'decoy-write'; Kind = 'patched'
        What = 'a file is written into the folder the run must leave alone (a decoy stands in for it)'
        Version = $null; Flags = @('-EmptyProfileOnly'); Remove = @(); Decoy = $true
        Patches = @(
            @('    $realData = Join-Path $env:LOCALAPPDATA ''ROROROblox''',
                '    $realData = $env:RORORO_SMOKE_BREAK_DECOY; if (-not $realData -or -not (Test-Path -LiteralPath $realData) -or $realData -eq (Join-Path $env:LOCALAPPDATA ''ROROROblox'')) { throw ''the decoy is not in place'' }'),
            @('    Add-Check ''It started'' ''pass'' ("main window in {0:n1} s" -f $secs)',
                '    Add-Check ''It started'' ''pass'' ("main window in {0:n1} s" -f $secs); Set-Content -LiteralPath (Join-Path $env:RORORO_SMOKE_BREAK_DECOY ''written-during-the-run.txt'') -Value ''x'''))
        MustFail = @('Real data folder'); Evidence = 'written-during-the-run.txt'
    }
    [pscustomobject]@{
        Name = 'wrong-shape-store'; Kind = 'patched'
        What = 'the seeded saved-games file gains an empty row; the app drops the row and says so'
        Version = $null; Flags = @(); Remove = @(); Decoy = $false
        Patches = @(, @(
                '        Add-Check ''Seeded profile'' ''pass'' ($seedRun.LastLine.Replace($dataSeeded, ''a new test folder''))',
                '        Add-Check ''Seeded profile'' ''pass'' ($seedRun.LastLine.Replace($dataSeeded, ''a new test folder'')); $favPath = Join-Path $dataSeeded ''favorites.json''; $favText = Get-Content -LiteralPath $favPath -Raw; $favCut = $favText.LastIndexOf('']''); Set-Content -LiteralPath $favPath -Value ($favText.Substring(0, $favCut) + '', null '' + $favText.Substring($favCut)) -NoNewline -Encoding utf8'))
        MustFail = @('Seeded log'); Evidence = 'favorites.json'
    }
    [pscustomobject]@{
        Name = 'unreadable-store'; Kind = 'patched'
        What = 'the seeded saved-games file is cut short and is no longer JSON; the app reads it as empty'
        Version = $null; Flags = @(); Remove = @(); Decoy = $false
        Patches = @(, @(
                '        Add-Check ''Seeded profile'' ''pass'' ($seedRun.LastLine.Replace($dataSeeded, ''a new test folder''))',
                '        Add-Check ''Seeded profile'' ''pass'' ($seedRun.LastLine.Replace($dataSeeded, ''a new test folder'')); $favPath = Join-Path $dataSeeded ''favorites.json''; $favText = Get-Content -LiteralPath $favPath -Raw; $favCut = $favText.LastIndexOf('']''); Set-Content -LiteralPath $favPath -Value $favText.Substring(0, $favCut) -NoNewline -Encoding utf8'))
        MustFail = @('Seeded rows'); Evidence = 'Smoke Saved Game'
    }
    [pscustomobject]@{
        Name = 'plugin-check-removed'; Kind = 'patched'
        What = 'the seeded plugin-updates.json is deleted; the plugin stays installed but nothing says it has a newer version'
        Version = $null; Flags = @(); Remove = @(); Decoy = $false
        Patches = @(, @(
                '        Add-Check ''Seeded profile'' ''pass'' ($seedRun.LastLine.Replace($dataSeeded, ''a new test folder''))',
                '        Add-Check ''Seeded profile'' ''pass'' ($seedRun.LastLine.Replace($dataSeeded, ''a new test folder'')); Remove-Item -LiteralPath (Join-Path $dataSeeded ''plugin-updates.json'') -Force'))
        MustFail = @('Plugin update notice'); Evidence = 'ToolbarPluginUpdate'
    }
    [pscustomobject]@{
        Name = 'damaged-vault'; Kind = 'patched'
        What = 'the seeded accounts file is overwritten with words; the app recovers the rows from its backup and says so'
        Version = $null; Flags = @(); Remove = @(); Decoy = $false
        Patches = @(, @(
                '        Add-Check ''Seeded profile'' ''pass'' ($seedRun.LastLine.Replace($dataSeeded, ''a new test folder''))',
                '        Add-Check ''Seeded profile'' ''pass'' ($seedRun.LastLine.Replace($dataSeeded, ''a new test folder'')); Set-Content -LiteralPath (Join-Path $dataSeeded ''accounts.dat'') -Value ''not a vault'' -NoNewline -Encoding utf8'))
        MustFail = @('Seeded log'); Evidence = 'accounts.dat was unreadable'
    }
    [pscustomobject]@{
        Name = 'damaged-vault-and-backup'; Kind = 'patched'
        What = 'the seeded accounts file and its backup are both overwritten with words'
        Version = $null; Flags = @(); Remove = @(); Decoy = $false
        Patches = @(, @(
                '        Add-Check ''Seeded profile'' ''pass'' ($seedRun.LastLine.Replace($dataSeeded, ''a new test folder''))',
                '        Add-Check ''Seeded profile'' ''pass'' ($seedRun.LastLine.Replace($dataSeeded, ''a new test folder'')); foreach ($vault in @(''accounts.dat'', ''accounts.dat.bak'')) { Set-Content -LiteralPath (Join-Path $dataSeeded $vault) -Value ''not a vault'' -NoNewline -Encoding utf8 }'))
        MustFail = @('Seeded rows'); Evidence = 'SmokeMain'
    }
    [pscustomobject]@{
        Name = 'missing-language'; Kind = 'payload'
        What = 'the Turkish satellite assembly removed from the package'
        Version = $null; Flags = @(); Remove = @('tr\ROROROblox.App.resources.dll'); Decoy = $false
        Patches = @()
        MustFail = @('Nine languages'); Evidence = 'tr: '
    }
    [pscustomobject]@{
        Name = 'wrong-word'; Kind = 'patched'
        What = 'the smoke is told the Polish Settings title is another word'
        Version = $null; Flags = @(); Remove = @(); Decoy = $false
        Patches = @(, @(
                '            Open-UiLanguagePage -ProcessId $pB.Id',
                '            $langWords[''pl''][''Shell_Title_Settings''] = ''Not the Polish word''; Open-UiLanguagePage -ProcessId $pB.Id'))
        MustFail = @('Nine languages'); Evidence = 'pl: the Settings window title reads'
    }
    [pscustomobject]@{
        Name = 'vault-access-denied'; Kind = 'patched'
        What = 'this user is denied read on the seeded accounts file; the app logs an error and shows an empty list'
        Version = $null; Flags = @(); Remove = @(); Decoy = $false
        Patches = @(, @(
                '        Add-Check ''Seeded profile'' ''pass'' ($seedRun.LastLine.Replace($dataSeeded, ''a new test folder''))',
                '        Add-Check ''Seeded profile'' ''pass'' ($seedRun.LastLine.Replace($dataSeeded, ''a new test folder'')); & icacls (Join-Path $dataSeeded ''accounts.dat'') /deny "${env:USERNAME}:(R)" | Out-Null'))
        MustFail = @('Seeded log'); Evidence = '[ERR]'
    }
    [pscustomobject]@{
        Name = 'startup-task-on'; Kind = 'payload'; Lane = 'installed'
        What = 'the manifest turns run-on-login on without the user asking'
        Version = $null; Flags = @('-InstalledOnly'); Remove = @(); Patches = @(); Decoy = $false
        Edits = @(, @('AppxManifest.xml', 'TaskId="RoRoRo" Enabled="false"', 'TaskId="RoRoRo" Enabled="true"'))
        MustFail = @('Installed startup task'); Evidence = 'state 2'
    }
)

if ($List) {
    foreach ($b in $breaks) { '{0,-26} {1,-8} {2}' -f $b.Name, $b.Kind, $b.What }
    exit 0
}

if (-not $Package -or -not $Version) { throw 'give -Package and -Version (or -List).' }
if (-not (Test-Path -LiteralPath $Package)) { Write-Host "COULD NOT RUN: package not found: $Package" -ForegroundColor Yellow; exit 2 }
$Package = (Resolve-Path -LiteralPath $Package).Path
# pwsh -File hands '-Only a,b' over as one string.
$Only = @($Only | ForEach-Object { $_ -split ',' } | ForEach-Object { $_.Trim() } | Where-Object { $_ })
$unknown = @($Only | Where-Object { @($breaks | ForEach-Object { $_.Name }) -notcontains $_ })
if ($unknown.Count -gt 0) { throw "no such break: $($unknown -join ', '). -List names them." }
$chosen = @(if ($Only.Count -gt 0) { $breaks | Where-Object { $Only -contains $_.Name } } else { $breaks })
# Breaks of the installed pass run only where that pass can.
$laneOf = { param($b) if ($b.PSObject.Properties['Lane']) { [string]$b.Lane } else { '' } }
$leftOut = @($chosen | Where-Object { (& $laneOf $_) -eq 'installed' -and -not $InstalledLane })
$chosen = @($chosen | Where-Object { (& $laneOf $_) -ne 'installed' -or $InstalledLane })
foreach ($b in $leftOut) { Write-Host "left out here: $($b.Name) (it breaks the installed pass, which runs on a machine with no RoRoRo; -InstalledLane runs it there)" -ForegroundColor DarkGray }
if ($chosen.Count -eq 0) { Write-Host 'COULD NOT RUN: every break asked for is of the installed pass, and -InstalledLane was not given.' -ForegroundColor Yellow; exit 2 }

function Get-NextVersion {
    param([string]$V)
    $parts = $V.Split('.')
    return '{0}.{1}.{2}.0' -f $parts[0], $parts[1], ([int]$parts[2] + 1)
}

function Find-Makeappx {
    $kits = Join-Path ${env:ProgramFiles(x86)} 'Windows Kits\10\bin'
    if (-not (Test-Path $kits)) { return $null }
    return Get-ChildItem $kits -Directory | Where-Object { $_.Name -match '^10\.' } | Sort-Object Name -Descending |
        ForEach-Object { Join-Path $_.FullName 'x64\makeappx.exe' } | Where-Object { Test-Path $_ } | Select-Object -First 1
}

function New-BrokenPackage {
    # The package unpacked, some files removed or edited, packed again under the same file name
    # in a scratch folder. Unsigned, which is all the smoke needs: it unpacks it, and registers
    # an unsigned package from its files. $null when an edit's text is not in its file exactly
    # once: the break cannot be made.
    param([string]$Source, [string[]]$Remove, [object[]]$Edits = @(), [string]$Folder, [string]$Makeappx)
    $payload = Join-Path $Folder 'payload'
    New-Item -ItemType Directory -Path $payload -Force | Out-Null
    & $Makeappx unpack /p $Source /d $payload /o | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "makeappx unpack failed ($LASTEXITCODE)" }
    foreach ($name in $Remove) {
        $victim = Join-Path $payload $name
        if (-not (Test-Path -LiteralPath $victim)) { throw "the package has no $name to remove" }
        Remove-Item -LiteralPath $victim -Recurse -Force
    }
    foreach ($edit in @($Edits)) {
        $file = Join-Path $payload ([string]$edit[0])
        $text = if (Test-Path -LiteralPath $file) { [IO.File]::ReadAllText($file) } else { '' }
        $count = ([regex]::Matches($text, [regex]::Escape([string]$edit[1]))).Count
        if ($count -ne 1) { Write-Host "    the text to change occurs $count times in the package's $($edit[0])" -ForegroundColor Yellow; return $null }
        [IO.File]::WriteAllText($file, $text.Replace([string]$edit[1], [string]$edit[2]))
    }
    foreach ($made in @('AppxBlockMap.xml', 'AppxSignature.p7x', '[Content_Types].xml')) {
        $p = Join-Path $payload $made
        if (Test-Path -LiteralPath $p) { Remove-Item -LiteralPath $p -Force }
    }
    $meta = Join-Path $payload 'AppxMetadata'
    if (Test-Path -LiteralPath $meta) { Remove-Item -LiteralPath $meta -Recurse -Force }
    $out = Join-Path $Folder (Split-Path $Source -Leaf)
    & $Makeappx pack /d $payload /p $out /nv /o | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "makeappx pack failed ($LASTEXITCODE)" }
    Remove-Item -LiteralPath $payload -Recurse -Force
    return $out
}

function New-PatchedSmoke {
    # A copy of smoke-release.ps1 beside the original with each pair applied. $null when a
    # pair's first text is not in the script exactly once: the break cannot be made.
    param([string]$Name, [object[]]$Patches)
    $text = [IO.File]::ReadAllText($smoke)
    foreach ($pair in $Patches) {
        $count = ([regex]::Matches($text, [regex]::Escape([string]$pair[0]))).Count
        if ($count -ne 1) { Write-Host "    the line to change occurs $count times in smoke-release.ps1" -ForegroundColor Yellow; return $null }
        $text = $text.Replace([string]$pair[0], [string]$pair[1])
    }
    $copy = Join-Path $scriptsDir "smoke-release.break-$Name.ps1"
    [IO.File]::WriteAllText($copy, $text)
    return $copy
}

function Invoke-Smoke {
    # Runs a smoke script and returns its exit code and the checks its report holds.
    param([string]$Script, [string]$PackagePath, [string]$AskedVersion, [string[]]$Flags, [string]$OutDir)
    $smokeArgs = @('-NoProfile', '-File', $Script, '-Package', $PackagePath, '-Version', $AskedVersion, '-OutDir', $OutDir) + @($Flags)
    $null = & pwsh @smokeArgs 2>&1
    $code = $LASTEXITCODE
    $checks = @()
    $report = Join-Path $OutDir (([IO.Path]::GetFileNameWithoutExtension($PackagePath)) + '.json')
    if (Test-Path -LiteralPath $report) { $checks = @((Get-Content -LiteralPath $report -Raw | ConvertFrom-Json).checks) }
    return [pscustomobject]@{ ExitCode = $code; Checks = $checks }
}

$makeappx = Find-Makeappx
if (-not $makeappx) { Write-Host 'COULD NOT RUN: makeappx.exe not found (Windows SDK)' -ForegroundColor Yellow; exit 2 }
$running = @(Get-Process -Name 'ROROROblox.App' -ErrorAction SilentlyContinue)
if ($running.Count -gt 0) { Write-Host "COULD NOT RUN: RoRoRo is open (pid $(@($running | ForEach-Object { $_.Id }) -join ', ')). Nothing was started and nothing was closed." -ForegroundColor Yellow; exit 2 }

$work = Join-Path ([IO.Path]::GetTempPath()) ("rororo-smoke-breaks-" + [Guid]::NewGuid().ToString('N').Substring(0, 12))
New-Item -ItemType Directory -Path $work -Force | Out-Null
$rows = New-Object System.Collections.Generic.List[object]
$couldNotRun = $false

try {
    if (-not $SkipBaseline) {
        Write-Host 'good package ...'
        $r = Invoke-Smoke -Script $smoke -PackagePath $Package -AskedVersion $Version -Flags @() -OutDir (Join-Path $work 'baseline')
        if ($r.ExitCode -eq 2) { $couldNotRun = $true }
        $failedNames = @($r.Checks | Where-Object { $_.status -eq 'fail' } | ForEach-Object { $_.name })
        $rows.Add([pscustomobject]@{ Name = '(the good package)'; Result = $(if ($r.ExitCode -eq 0) { 'PASSED' } else { 'DID NOT PASS' }); Exit = $r.ExitCode; Failed = ($failedNames -join ', ') })
    }

    foreach ($b in $chosen) {
        if ($couldNotRun) { break }
        Write-Host "$($b.Name) ..."
        $folder = Join-Path $work $b.Name
        New-Item -ItemType Directory -Path $folder -Force | Out-Null
        $script = $smoke
        $copy = $null
        $packagePath = $Package
        $asked = if ($b.Version -eq 'next') { Get-NextVersion $Version } else { $Version }
        try {
            $edits = @(if ($b.PSObject.Properties['Edits']) { $b.Edits })
            if (@($b.Remove).Count -gt 0 -or $edits.Count -gt 0) {
                $packagePath = New-BrokenPackage -Source $Package -Remove $b.Remove -Edits $edits -Folder $folder -Makeappx $makeappx
                if (-not $packagePath) { $rows.Add([pscustomobject]@{ Name = $b.Name; Result = 'NOT APPLIED'; Exit = ''; Failed = '' }); continue }
            }
            if (@($b.Patches).Count -gt 0) {
                $copy = New-PatchedSmoke -Name $b.Name -Patches $b.Patches
                if (-not $copy) { $rows.Add([pscustomobject]@{ Name = $b.Name; Result = 'NOT APPLIED'; Exit = ''; Failed = '' }); continue }
                $script = $copy
            }
            if ($b.Decoy) {
                $decoy = Join-Path $folder 'decoy-real-folder'
                New-Item -ItemType Directory -Path $decoy -Force | Out-Null
                Set-Content -LiteralPath (Join-Path $decoy 'already-here.txt') -Value 'a file that was there before the run'
                $env:RORORO_SMOKE_BREAK_DECOY = $decoy
            }
            $r = Invoke-Smoke -Script $script -PackagePath $packagePath -AskedVersion $asked -Flags $b.Flags -OutDir (Join-Path $folder 'report')
        }
        finally {
            if ($copy -and (Test-Path -LiteralPath $copy)) { Remove-Item -LiteralPath $copy -Force }
            Remove-Item Env:\RORORO_SMOKE_BREAK_DECOY -ErrorAction SilentlyContinue
        }
        if ($r.ExitCode -eq 2) { $couldNotRun = $true; $rows.Add([pscustomobject]@{ Name = $b.Name; Result = 'COULD NOT RUN'; Exit = 2; Failed = '' }); continue }

        $failed = @($r.Checks | Where-Object { $_.status -eq 'fail' })
        $failedNames = @($failed | ForEach-Object { $_.name })
        $missing = @($b.MustFail | Where-Object { $failedNames -notcontains $_ })
        $evidenceOk = $true
        if ($b.Evidence) {
            $evidenceOk = @($failed | Where-Object { $b.MustFail -contains $_.name -and ([string]$_.detail).Contains($b.Evidence) }).Count -gt 0
        }
        $caught = ($r.ExitCode -eq 1 -and $missing.Count -eq 0 -and $evidenceOk)
        $why = if ($caught) { '' } elseif ($r.ExitCode -ne 1) { " (exit $($r.ExitCode))" } elseif ($missing.Count -gt 0) { " (did not fail: $($missing -join ', '))" } else { " (the failing check does not mention '$($b.Evidence)')" }
        $rows.Add([pscustomobject]@{ Name = $b.Name; Result = $(if ($caught) { 'CAUGHT' } else { 'SURVIVED' + $why }); Exit = $r.ExitCode; Failed = ($failedNames -join ', ') })
        foreach ($f in $failed) { Write-Host ("    {0}: {1}" -f $f.name, $f.detail) }
    }
}
finally {
    Get-ChildItem -LiteralPath $scriptsDir -Filter 'smoke-release.break-*.ps1' -ErrorAction SilentlyContinue | Remove-Item -Force -ErrorAction SilentlyContinue
    try { Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue } catch { }
}

Write-Host ''
foreach ($row in $rows) { Write-Host ('{0,-26} {1,-14} exit {2,-2} {3}' -f $row.Name, $row.Result, $row.Exit, $row.Failed) }
Write-Host ''
if ($couldNotRun) { Write-Host 'COULD NOT RUN: the smoke answered 2. Close RoRoRo and run again.' -ForegroundColor Yellow; exit 2 }
$bad = @($rows | Where-Object { $_.Result -notin @('CAUGHT', 'PASSED') })
if ($bad.Count -eq 0) {
    $tail = if ($SkipBaseline) { '; the good package was not run (-SkipBaseline)' } else { ', and the good package passed' }
    if ($leftOut.Count -gt 0) { $tail += "; left out here: $(@($leftOut | ForEach-Object { $_.Name }) -join ', ')" }
    Write-Host "Every break was caught ($(@($rows | Where-Object { $_.Result -eq 'CAUGHT' }).Count))$tail." -ForegroundColor Green
    exit 0
}
Write-Host "$($bad.Count) row(s) are not what they must be: $(@($bad | ForEach-Object { $_.Name }) -join ', ')." -ForegroundColor Red
exit 1
