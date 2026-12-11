# ROROROblox -- Microsoft Store final-mile build.
#
# Wraps scripts/build-msix.ps1 -Store with the Partner Center reservation values inlined
# into Package.appxmanifest in one shot. Saves you hand-editing XML attributes and getting
# a build rejection on identity mismatch.
#
# Run from repo root with the four values Partner Center gave you:
#
#   powershell -ExecutionPolicy Bypass -File scripts/finalize-store-build.ps1 `
#       -IdentityName       "626LabsLLC.RoRoRoBlox" `
#       -PublisherCN        "CN=YOUR-RESERVATION-CN" `
#       -PublisherDisplayName "626Labs LLC" `
#       -Version            "1.1.0.0"
#
# PublisherDisplayName has NO space: Partner Center holds "626Labs LLC", and this value must
# match it byte for byte or the submission is rejected on identity mismatch. It reads like a
# typo and it is not — do not "correct" it. (This example previously said "626 Labs LLC",
# which would have failed for anyone who copy-pasted it.)
#
# What it does:
#   1. Reads src/ROROROblox.App/Package.appxmanifest, updates the four identity-related
#      attributes in place (with safety preview), writes back.
#   2. Runs scripts/build-msix.ps1 -Store -- unsigned package; Partner Center signs after
#      upload. Logo gate runs; build aborts if any required asset is missing.
#   3. Reports the .msix path. That's the file to upload at Partner Center.
#
# Pass -RestoreManifest to roll back the manifest after the build (useful for keeping the
# committed file as a placeholder while iterating with different reservation values during
# resubmission cycles).
#
# Pass -StampOnly to patch the manifest and the csproj and stop there, with no build. The
# release order since 2026-12-11 is stamp, commit, then build from that commit: the SDK writes
# HEAD's commit into the binary, and 1.44.0.0 was built from the stamped tree before its
# release commit, so its binary names a commit 26 files behind its own contents. Run with
# -StampOnly, commit, then run again without it; the second run finds nothing to change.

[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$IdentityName,

    [Parameter(Mandatory = $true)]
    [string]$PublisherCN,

    [Parameter(Mandatory = $true)]
    [string]$PublisherDisplayName,

    [Parameter(Mandatory = $true)]
    [string]$Version,

    [string]$RepoRoot,
    [switch]$RestoreManifest,
    [switch]$DryRun,

    # Patch the manifest and the csproj, build nothing. See the header.
    [switch]$StampOnly,

    # x64 (default) or arm64. Passed through to build-msix.ps1, which stamps the staged
    # manifest's ProcessorArchitecture and suffixes the artifact name for arm64. A full
    # Store submission uploads BOTH packages (same version) in one submission.
    [ValidateSet('x64', 'arm64')]
    [string]$Architecture = 'x64'
)

$ErrorActionPreference = 'Stop'

if ($StampOnly -and $RestoreManifest) {
    throw '-StampOnly and -RestoreManifest cancel each other: one keeps the stamp to commit it, the other rolls it back.'
}

# Resolve repo root in the BODY -- $PSScriptRoot in a param() default doesn't populate
# reliably under Windows PowerShell 5.1 (the default `powershell.exe`). pwsh 7 handles it
# fine but we don't get to assume the invocation shell.
if (-not $RepoRoot) {
    $RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
}

# Sanity-check the inputs before we touch the manifest.
if ($IdentityName -notmatch '^[A-Za-z0-9.\-]+$') {
    throw "IdentityName '$IdentityName' looks malformed. Expected something like '626Labs.ROROROblox' (alnum + dots + dashes only)."
}
if ($PublisherCN -notmatch '^CN=') {
    throw "PublisherCN must start with 'CN='. Got: $PublisherCN"
}
if ($Version -notmatch '^\d+\.\d+\.\d+\.\d+$') {
    throw "Version must be four-part (e.g. '1.1.0.0'). Got: $Version"
}
# Microsoft Store requires the 4th component (revision) to be 0 -- non-zero
# revisions get rejected at upload validation:
#   "Apps are not allowed to have a Version with a revision number other than
#    zero specified in the app manifest."
# Bump the third component (build) for resubmissions instead, e.g. 1.1.0.0 -> 1.1.1.0.
if ($Version -notmatch '\.0$') {
    throw "Version revision (4th component) must be 0 for Microsoft Store submissions. Got: $Version. Bump the build component (3rd) instead, e.g. 1.1.0.0 -> 1.1.1.0."
}

$manifestPath = Join-Path $RepoRoot 'src\ROROROblox.App\Package.appxmanifest'
if (-not (Test-Path $manifestPath)) {
    throw "Manifest not found at $manifestPath"
}

# Snapshot the manifest so -RestoreManifest can roll back later.
$backupPath = Join-Path $env:TEMP "ROROROblox.Package.appxmanifest.$(Get-Date -Format 'yyyyMMdd-HHmmss').bak"
Copy-Item $manifestPath $backupPath -Force
Write-Host "[finalize] Backed up manifest to $backupPath" -ForegroundColor Gray

# Load and patch.
# -Encoding UTF8 is load-bearing. Windows PowerShell's Get-Content defaults to the ANSI
# codepage, so a UTF-8 em-dash in a comment was read as three Latin-1 characters and written
# back out as UTF-8 -- tripling in length on EVERY release. Traced across three tags: 12
# characters at v1.26, 50 at v1.27, 182 by the v1.28 build, all from one em-dash. Inert
# because it sat in an XML comment, and growing geometrically regardless. The write side was
# always careful; only the read side was not.
[xml]$manifest = Get-Content $manifestPath -Raw -Encoding UTF8

$identityNode = $manifest.Package.Identity
$beforeName = $identityNode.Name
$beforePublisher = $identityNode.Publisher
$beforeVersion = $identityNode.Version
$identityNode.Name = $IdentityName
$identityNode.Publisher = $PublisherCN
$identityNode.Version = $Version

$propertiesNode = $manifest.Package.Properties
$beforeDisplay = $propertiesNode.PublisherDisplayName
$propertiesNode.PublisherDisplayName = $PublisherDisplayName

Write-Host ''
Write-Host '[finalize] Identity diff:' -ForegroundColor Cyan
Write-Host "    Name                   : $beforeName -> $IdentityName"
Write-Host "    Publisher              : $beforePublisher -> $PublisherCN"
Write-Host "    Version                : $beforeVersion -> $Version"
Write-Host "    PublisherDisplayName   : $beforeDisplay -> $PublisherDisplayName"
Write-Host ''

if ($DryRun) {
    Write-Host '[finalize] -DryRun specified; manifest NOT written, build NOT run.' -ForegroundColor Yellow
    exit 0
}

# UTF-8 BOM-less write to match the existing manifest encoding (System.Xml's Save method
# writes BOM by default; we reformat to match).
$utf8NoBom = New-Object System.Text.UTF8Encoding $false
$writerSettings = New-Object System.Xml.XmlWriterSettings
$writerSettings.Indent = $true
$writerSettings.IndentChars = '    '
$writerSettings.Encoding = $utf8NoBom
$writerSettings.OmitXmlDeclaration = $false
$writer = [System.Xml.XmlWriter]::Create($manifestPath, $writerSettings)
try { $manifest.Save($writer) } finally { $writer.Close() }
Write-Host '[finalize] Manifest patched.' -ForegroundColor Green

# Also patch the .NET assembly version in src\ROROROblox.App\ROROROblox.App.csproj so the
# About box (which reads Assembly.GetName().Version) shows the same version Microsoft sees.
# Drift between manifest and csproj is exactly the v1.1.0.0 bug -- About showed 1.0.0 because
# csproj had no <Version> override and the assembly defaulted to 1.0.0.0.
$csprojPath = Join-Path $RepoRoot 'src\ROROROblox.App\ROROROblox.App.csproj'
if (Test-Path $csprojPath) {
    $csproj = Get-Content $csprojPath -Raw
    $beforeCsproj = $csproj
    $csproj = $csproj -replace '<Version>[^<]*</Version>', "<Version>$Version</Version>"
    if ($csproj -ne $beforeCsproj) {
        Set-Content -Path $csprojPath -Value $csproj -NoNewline -Encoding UTF8
        Write-Host "[finalize] csproj <Version> patched -> $Version" -ForegroundColor Green
    } else {
        Write-Host "[finalize] csproj <Version> already $Version (or element absent); no change" -ForegroundColor Yellow
    }
}
Write-Host ''

if ($StampOnly) {
    Write-Host '[finalize] -StampOnly specified; version stamped, build NOT run.' -ForegroundColor Yellow
    Write-Host '[finalize] Commit the stamp, then run again without -StampOnly from that commit.' -ForegroundColor Yellow
    exit 0
}

# Run the Store build (unsigned -- Partner Center signs after upload).
$buildScript = Join-Path $RepoRoot 'scripts\build-msix.ps1'
Write-Host "[finalize] Running scripts/build-msix.ps1 -Store -Runtime win-$Architecture..." -ForegroundColor Cyan
& powershell -ExecutionPolicy Bypass -File $buildScript -Store -Runtime "win-$Architecture"
$buildExit = $LASTEXITCODE

# Optional rollback so the committed manifest stays as a placeholder.
if ($RestoreManifest) {
    Copy-Item $backupPath $manifestPath -Force
    Write-Host "[finalize] Manifest rolled back to pre-finalize state (backup: $backupPath)" -ForegroundColor Yellow
}

if ($buildExit -ne 0) {
    Write-Host "[finalize] Build failed (exit $buildExit). Manifest backup at: $backupPath" -ForegroundColor Red
    exit $buildExit
}

# Report the artefact. Name must match what build-msix.ps1 packs:
# RORORO-Store-<arch>-<version>.msix, which is the shape Partner Center already lists.
$msixPath = Join-Path $RepoRoot "dist\RORORO-Store-$Architecture-$Version.msix"
if (Test-Path $msixPath) {
    $info = Get-Item $msixPath
    Write-Host ''
    Write-Host '[finalize] DONE.' -ForegroundColor Green
    Write-Host "[finalize] MSIX: $($info.FullName) ($([Math]::Round($info.Length / 1MB, 2)) MB)" -ForegroundColor Green
    Write-Host '[finalize] Upload this file to Partner Center.' -ForegroundColor Green
    Write-Host ''
    Write-Host '[finalize] Reminder: also paste from docs/store/listing-copy.md, fill the' -ForegroundColor Cyan
    Write-Host '[finalize] age-rating questionnaire from docs/store/age-rating.md, point the' -ForegroundColor Cyan
    Write-Host '[finalize] privacy URL at the GitHub Pages site, and upload the screenshots.' -ForegroundColor Cyan
} else {
    Write-Host "[finalize] Build reported success but $msixPath does not exist. Investigate." -ForegroundColor Red
    exit 1
}
