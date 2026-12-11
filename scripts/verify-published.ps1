#Requires -Version 7.0
<#
.SYNOPSIS
    Answers one question after a release: is this version live everywhere a user gets it from?

.DESCRIPTION
    Read-only, against public pages. It signs in to nothing and downloads nothing beyond three small
    JSON bodies; the Setup link is checked with a HEAD request.

    Checks, one line each:
      1. The Store's public catalog serves the version for x64 and for arm64.
      2. GitHub's latest release is this tag, and is neither a draft nor a pre-release.
      3. The files a running app reads from the latest release are attached.
      4. The Velopack update feed (releases.win.json) names the version.
      5. The Setup download link answers.
      6. The privacy page answers, and so does every extra page given with -Page.

    The catalog lags the Publish click in Partner Center: measured at 7 to 8 minutes on 1.43.1 and
    on 1.44. -WaitMinutes polls check 1 instead of failing on the first read. Check 1 passing is
    the precondition for setting GitHub Latest, so run with -StoreOnly before that step and with no
    switch after it.

    Exit 0: every check passed. Exit 1: at least one did not, and each failure is named.

.EXAMPLE
    pwsh scripts/verify-published.ps1 -Version 1.44.0.0 -StoreOnly -WaitMinutes 20
    pwsh scripts/verify-published.ps1 -Version 1.44.0.0
#>
[CmdletBinding()]
param(
    [string]$Version,
    [int]$WaitMinutes = 0,
    [switch]$StoreOnly,
    [string[]]$Page = @(),
    [string]$StoreId = '9NMJCS390KWB',
    [string]$PackageName = '626LabsLLC.RoRoRoBlox',
    [string]$Repo = 'estevanhernandez-stack-ed/ROROROblox',
    [string]$PrivacyPage = 'https://estevanhernandez-stack-ed.github.io/ROROROblox/privacy/',
    [switch]$SelfTest
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# A plain client name. This is a release script, not the app; the app's own User-Agent rule
# (RORORO/<version>) is about what the shipped binary sends.
$script:Headers = @{ 'User-Agent' = 'RORORO-release-check' }

# The files every running RoRoRo expects on the latest release. A release without one of these
# does not fail loudly in the app: it keeps the last-known mutex name, or shows an empty page.
$script:FeedFiles = @(
    'roblox-compat.json', 'roblox-compat.json.sig',
    'known-issues.json', 'known-issues.json.sig',
    'plugins-catalog.json', 'releases.win.json', 'RORORO-win-Setup.exe'
)

#region Pure parts (covered by -SelfTest)

function Test-VersionShape {
    param([string]$Value)
    # Four parts, the fourth always 0: the Store rejects anything else.
    return $Value -match '^\d+\.\d+\.\d+\.0$'
}

function Get-CatalogArchitectures {
    # Which architectures the catalog body serves for exactly this version. A match on another
    # version (the one being replaced) must not count, so the version is part of the pattern and
    # is followed by the underscore that ends it: 1.44.0.0 must not match 1.44.0.01.
    param([string]$Body, [string]$PackageName, [string]$Version)
    $pattern = [regex]::Escape($PackageName) + '_' + [regex]::Escape($Version) + '_([a-z0-9]+)__'
    $found = [regex]::Matches($Body, $pattern) | ForEach-Object { $_.Groups[1].Value }
    return @($found | Sort-Object -Unique)
}

function Get-ReleaseFacts {
    # From the body of GET /repos/<repo>/releases/latest.
    param([string]$Json)
    $r = $Json | ConvertFrom-Json
    return [pscustomobject]@{
        Tag        = [string]$r.tag_name
        Draft      = [bool]$r.draft
        PreRelease = [bool]$r.prerelease
        Assets     = @($r.assets | ForEach-Object { [string]$_.name })
    }
}

function Get-MissingAssets {
    param([string[]]$Attached, [string[]]$Expected)
    return @($Expected | Where-Object { $Attached -notcontains $_ })
}

function Test-FeedNamesVersion {
    # releases.win.json carries three-part versions. It must hold a Full package for this one:
    # a feed with only a Delta cannot install a fresh copy.
    param([string]$Json, [string]$Version)
    $three = ($Version -split '\.')[0..2] -join '.'
    try { $feed = $Json | ConvertFrom-Json } catch { return $false }
    if (-not ($feed.PSObject.Properties.Name -contains 'Assets')) { return $false }
    $full = @($feed.Assets | Where-Object { $_.Version -eq $three -and $_.Type -eq 'Full' })
    return $full.Count -gt 0
}

#endregion

#region SelfTest

function Invoke-SelfTest {
    $failures = New-Object System.Collections.Generic.List[string]
    function Assert-That {
        param([bool]$Condition, [string]$Message)
        if (-not $Condition) { $failures.Add($Message) }
    }

    Assert-That (Test-VersionShape '1.44.0.0') 'a four-part version ending in 0 is accepted'
    Assert-That (-not (Test-VersionShape '1.44.0')) 'a three-part version is refused'
    Assert-That (-not (Test-VersionShape '1.44.0.1')) 'a fourth part other than 0 is refused'
    Assert-That (-not (Test-VersionShape 'v1.44.0.0')) 'a leading v is refused'

    # Made-up catalog bodies, in the shape the real one has: package full names inside a larger
    # JSON text. The publisher hash is a made-up value.
    $both = '{"a":"Example.App_2.5.0.0_x64__abcd1234efgh5","b":"Example.App_2.5.0.0_arm64__abcd1234efgh5"}'
    $arch = @(Get-CatalogArchitectures -Body $both -PackageName 'Example.App' -Version '2.5.0.0')
    Assert-That (($arch -join ',') -eq 'arm64,x64') "both architectures are found (got '$($arch -join ',')')"

    $old = '{"a":"Example.App_2.4.0.0_x64__abcd1234efgh5","b":"Example.App_2.4.0.0_arm64__abcd1234efgh5"}'
    $arch = @(Get-CatalogArchitectures -Body $old -PackageName 'Example.App' -Version '2.5.0.0')
    Assert-That ($arch.Count -eq 0) 'the previous version does not count as this one'

    $half = '{"a":"Example.App_2.5.0.0_x64__abcd1234efgh5","b":"Example.App_2.4.0.0_arm64__abcd1234efgh5"}'
    $arch = @(Get-CatalogArchitectures -Body $half -PackageName 'Example.App' -Version '2.5.0.0')
    Assert-That (($arch -join ',') -eq 'x64') 'a catalog serving only x64 reports only x64'

    $longer = '{"a":"Example.App_2.5.0.01_x64__abcd1234efgh5"}'
    $arch = @(Get-CatalogArchitectures -Body $longer -PackageName 'Example.App' -Version '2.5.0.0')
    Assert-That ($arch.Count -eq 0) 'a longer version that starts with this one does not count'

    $other = '{"a":"Example.Apple_2.5.0.0_x64__abcd1234efgh5"}'
    $arch = @(Get-CatalogArchitectures -Body $other -PackageName 'Example.App' -Version '2.5.0.0')
    Assert-That ($arch.Count -eq 0) 'another package whose name starts the same does not count'

    $release = '{"tag_name":"v2.5.0.0","draft":false,"prerelease":false,"assets":[{"name":"one.json"},{"name":"two.exe"}]}'
    $facts = Get-ReleaseFacts -Json $release
    Assert-That ($facts.Tag -eq 'v2.5.0.0') 'the tag is read'
    Assert-That (-not $facts.Draft -and -not $facts.PreRelease) 'draft and pre-release read as false'
    Assert-That (($facts.Assets -join ',') -eq 'one.json,two.exe') 'asset names are read'

    $pre = '{"tag_name":"v2.5.0.0","draft":false,"prerelease":true,"assets":[]}'
    $facts = Get-ReleaseFacts -Json $pre
    Assert-That ($facts.PreRelease) 'a pre-release reads as one'
    Assert-That ($facts.Assets.Count -eq 0) 'a release with no assets reads as none, not as one empty name'

    $missing = @(Get-MissingAssets -Attached @('one.json') -Expected @('one.json', 'two.exe'))
    Assert-That (($missing -join ',') -eq 'two.exe') 'a missing asset is named'
    $missing = @(Get-MissingAssets -Attached @('one.json', 'two.exe') -Expected @('one.json', 'two.exe'))
    Assert-That ($missing.Count -eq 0) 'nothing is missing when everything is attached'

    $feed = '{"Assets":[{"PackageId":"X","Version":"2.5.0","Type":"Full"},{"PackageId":"X","Version":"2.5.0","Type":"Delta"}]}'
    Assert-That (Test-FeedNamesVersion -Json $feed -Version '2.5.0.0') 'a feed with a Full package for the version passes'
    $deltaOnly = '{"Assets":[{"PackageId":"X","Version":"2.5.0","Type":"Delta"}]}'
    Assert-That (-not (Test-FeedNamesVersion -Json $deltaOnly -Version '2.5.0.0')) 'a feed with only a Delta fails'
    $oldFeed = '{"Assets":[{"PackageId":"X","Version":"2.4.0","Type":"Full"}]}'
    Assert-That (-not (Test-FeedNamesVersion -Json $oldFeed -Version '2.5.0.0')) 'a feed for the previous version fails'
    Assert-That (-not (Test-FeedNamesVersion -Json '<html>not json</html>' -Version '2.5.0.0')) 'a body that is not JSON fails instead of throwing'
    Assert-That (-not (Test-FeedNamesVersion -Json '{"other":1}' -Version '2.5.0.0')) 'JSON without an Assets list fails'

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

#region Network reads

function Get-Text {
    # Returns the body, or $null with the reason recorded. Never throws: a page that does not
    # answer is a failed check with a name, not a stack trace.
    param([string]$Uri, [ref]$Reason)
    try {
        $r = Invoke-WebRequest -Uri $Uri -Headers $script:Headers -TimeoutSec 30 -MaximumRedirection 5 -SkipHttpErrorCheck
        if ([int]$r.StatusCode -ne 200) { $Reason.Value = "HTTP $([int]$r.StatusCode)"; return $null }
        $content = $r.Content
        if ($content -is [byte[]]) { $content = [System.Text.Encoding]::UTF8.GetString($content) }
        return [string]$content
    }
    catch { $Reason.Value = $_.Exception.Message; return $null }
}

function Get-HeadStatus {
    param([string]$Uri)
    try {
        $r = Invoke-WebRequest -Uri $Uri -Method Head -Headers $script:Headers -TimeoutSec 30 -MaximumRedirection 5 -SkipHttpErrorCheck
        return [int]$r.StatusCode
    }
    catch { return 0 }
}

#endregion

if (-not $Version) { throw 'give -Version, for example -Version 1.44.0.0 (or -SelfTest).' }
if (-not (Test-VersionShape $Version)) { throw "'$Version' is not a four-part version ending in .0" }

$results = New-Object System.Collections.Generic.List[object]
function Add-Result {
    param([string]$Name, [bool]$Ok, [string]$Detail)
    $results.Add([pscustomobject]@{ Name = $Name; Ok = $Ok; Detail = $Detail })
    $mark = if ($Ok) { 'OK  ' } else { 'FAIL' }
    $colour = if ($Ok) { 'Green' } else { 'Red' }
    Write-Host ("  {0} {1}: {2}" -f $mark, $Name, $Detail) -ForegroundColor $colour
}

Write-Host "Is $Version live?"

# 1. The Store catalog, polled when asked to.
$catalogUri = "https://displaycatalog.mp.microsoft.com/v7.0/products/${StoreId}?market=US&languages=en-US"
$deadline = (Get-Date).AddMinutes($WaitMinutes)
$archs = @()
$catalogReason = ''
$reads = 0
while ($true) {
    $reads++
    $reason = ''
    $body = Get-Text -Uri $catalogUri -Reason ([ref]$reason)
    if ($null -ne $body) {
        # @(): a function's empty or one-element result arrives unwrapped, and .Count on that
        # throws under strict mode.
        $archs = @(Get-CatalogArchitectures -Body $body -PackageName $PackageName -Version $Version)
        $catalogReason = ''
    }
    else { $catalogReason = $reason }
    if (($archs -contains 'x64') -and ($archs -contains 'arm64')) { break }
    if ((Get-Date) -ge $deadline) { break }
    Start-Sleep -Seconds 30
}
$served = if ($archs.Count -gt 0) { $archs -join ', ' } else { 'neither architecture' }
$detail = "serves $served after $reads read(s)"
if ($catalogReason) { $detail += " (last read: $catalogReason)" }
Add-Result 'Store catalog, x64' ($archs -contains 'x64') $detail
Add-Result 'Store catalog, arm64' ($archs -contains 'arm64') $detail

if (-not $StoreOnly) {
    $tag = "v$Version"

    # 2 and 3. The latest release.
    $reason = ''
    $json = Get-Text -Uri "https://api.github.com/repos/$Repo/releases/latest" -Reason ([ref]$reason)
    if ($null -eq $json) {
        Add-Result 'GitHub latest release' $false "could not be read ($reason)"
        Add-Result 'Release files attached' $false 'not checked: the release could not be read'
    }
    else {
        $facts = Get-ReleaseFacts -Json $json
        $isLatest = ($facts.Tag -eq $tag) -and (-not $facts.Draft) -and (-not $facts.PreRelease)
        $state = if ($facts.Draft) { ', a draft' } elseif ($facts.PreRelease) { ', a pre-release' } else { '' }
        Add-Result 'GitHub latest release' $isLatest "latest is $($facts.Tag)$state; expected $tag"

        $expected = $script:FeedFiles + @("RORORO-Sideload-x64-$Version.msix", 'dev-cert.cer')
        $missing = @(Get-MissingAssets -Attached $facts.Assets -Expected $expected)
        if ($facts.Tag -ne $tag) {
            Add-Result 'Release files attached' $false "not checked against $tag`: latest is $($facts.Tag)"
        }
        elseif ($missing.Count -gt 0) {
            Add-Result 'Release files attached' $false "missing: $($missing -join ', ')"
        }
        else {
            Add-Result 'Release files attached' $true "$($expected.Count) of $($expected.Count)"
        }
    }

    # 4. The update feed, through the same link an installed copy follows.
    $reason = ''
    $feed = Get-Text -Uri "https://github.com/$Repo/releases/latest/download/releases.win.json" -Reason ([ref]$reason)
    if ($null -eq $feed) { Add-Result 'Update feed' $false "could not be read ($reason)" }
    else {
        $three = ($Version -split '\.')[0..2] -join '.'
        Add-Result 'Update feed' (Test-FeedNamesVersion -Json $feed -Version $Version) "expects a Full package for $three"
    }

    # 5. The Setup link. HEAD only: nothing is downloaded.
    $status = Get-HeadStatus -Uri "https://github.com/$Repo/releases/latest/download/RORORO-win-Setup.exe"
    Add-Result 'Setup download link' ($status -eq 200) "HTTP $status"

    # 6. Pages.
    foreach ($uri in @($PrivacyPage) + $Page) {
        $status = Get-HeadStatus -Uri $uri
        Add-Result "Page $uri" ($status -eq 200) "HTTP $status"
    }
}

$failed = @($results | Where-Object { -not $_.Ok })
Write-Host ''
if ($failed.Count -gt 0) {
    Write-Host "$($failed.Count) of $($results.Count) checks failed. $Version is not live everywhere." -ForegroundColor Red
    exit 1
}
$scope = if ($StoreOnly) { 'on the Store catalog' } else { 'everywhere checked' }
Write-Host "All $($results.Count) checks passed. $Version is live $scope." -ForegroundColor Green
exit 0
