#Requires -Version 7.0
<#
    Run-list item 11, the spike: the host half. Builds a kit, starts a Windows Sandbox with no
    network, runs inside.ps1 there, and copies what it wrote to -OutDir.

    On this PC it does what scripts/smoke/sandbox-lane.ps1 does and no more: a kit and a results
    folder under %TEMP%, the Sandbox window open for the run, and only the sandbox it started is
    ended. The stand-in is compiled inside the sandbox; no file named as a Roblox client is made
    here.

    Exit 0: the row showed what was expected. 1: the shipped code refused the stand-in somewhere
    (rehearsal.json says where). 2: could not run.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Package,
    [Parameter(Mandatory)][string]$Fixture,       # a file name under src/ROROROblox.Tests/Fixtures/ClientLogs
    [int]$FirstCut = 0,
    [int]$SecondCut = 0,
    [string]$ExpectFirst = '',
    [string]$ExpectSecond = '',
    [Parameter(Mandatory)][string]$OutDir,
    [int]$TimeoutMinutes = 12,
    [switch]$KeepKit
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..\..\..')).Path
$smokeDir = Join-Path $repoRoot 'scripts\smoke'
$fixturePath = Join-Path $repoRoot "src\ROROROblox.Tests\Fixtures\ClientLogs\$Fixture"

function Get-SandboxId {
    param([string[]]$Lines)
    foreach ($line in @($Lines)) { if ($line -match '([0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12})') { return $Matches[1] } }
    return ''
}

$wsb = Get-Command wsb -ErrorAction SilentlyContinue
$cannot = $null
if (-not $wsb) { $cannot = 'Windows Sandbox is not on this PC.' }
elseif (-not (Test-Path -LiteralPath $Package)) { $cannot = "package not found: $Package" }
elseif (-not (Test-Path -LiteralPath $fixturePath)) { $cannot = "fixture not found: $fixturePath" }
elseif (@(& wsb list 2>&1 | ForEach-Object { "$_" } | Where-Object { Get-SandboxId @($_) }).Count -gt 0) { $cannot = 'a Windows Sandbox is already running.' }
if ($cannot) { Write-Host "COULD NOT RUN: $cannot" -ForegroundColor Yellow; exit 2 }
$Package = (Resolve-Path -LiteralPath $Package).Path

$work = Join-Path ([IO.Path]::GetTempPath()) ("rororo-standin-" + [Guid]::NewGuid().ToString('N').Substring(0, 12))
$kit = Join-Path $work 'kit'
$results = Join-Path $work 'results'
$id = ''
$exit = 2
try {
    New-Item -ItemType Directory -Path (Join-Path $kit 'repo\scripts\smoke'), (Join-Path $kit 'standin'), (Join-Path $kit 'fixtures'), $results -Force | Out-Null
    Copy-Item -LiteralPath $PSHOME -Destination (Join-Path $kit 'pwsh') -Recurse -Force
    Copy-Item -LiteralPath $Package -Destination $kit -Force
    Copy-Item -LiteralPath (Join-Path $smokeDir 'installed.ps1'), (Join-Path $smokeDir 'uia-windows.ps1') -Destination (Join-Path $kit 'repo\scripts\smoke') -Force
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'StandIn.cs'), (Join-Path $PSScriptRoot 'inside.ps1') -Destination (Join-Path $kit 'standin') -Force
    Copy-Item -LiteralPath $fixturePath -Destination (Join-Path $kit 'fixtures') -Force

    # The seeder, with its own runtime: the sandbox has no .NET SDK, and the vault is sealed for
    # the user who runs it, so it has to be written there.
    $publish = @(& dotnet publish (Join-Path $repoRoot 'tools\SmokeSeed\SmokeSeed.csproj') -c Release -r win-x64 --self-contained true -o (Join-Path $kit 'seed') --nologo -v q 2>&1 | ForEach-Object { "$_" })
    if ($LASTEXITCODE -ne 0 -or -not (Test-Path -LiteralPath (Join-Path $kit 'seed\SmokeSeed.exe'))) { Write-Host "COULD NOT RUN: the seeder did not publish: $(@($publish | Select-Object -Last 3) -join ' ')" -ForegroundColor Yellow; exit 2 }

    # Windows PowerShell drops an empty argument to a program, so an empty expectation is left out.
    $insideArgs = "-Package 'C:\kit\$(Split-Path $Package -Leaf)' -Fixture 'C:\kit\fixtures\$Fixture' -FirstCut $FirstCut -SecondCut $SecondCut"
    if ($ExpectFirst) { $insideArgs += " -ExpectFirst '$($ExpectFirst.Replace("'", "''"))'" }
    if ($ExpectSecond) { $insideArgs += " -ExpectSecond '$($ExpectSecond.Replace("'", "''"))'" }
    Set-Content -LiteralPath (Join-Path $kit 'run.ps1') -Encoding ascii -Value (@(
            '$ErrorActionPreference = ''Continue'''
            '$env:PATH = "C:\kit\pwsh;$env:PATH"'
            '$env:PSExecutionPolicyPreference = ''Bypass'''
            'New-Item -ItemType Directory -Force C:\results | Out-Null'
            "& C:\kit\pwsh\pwsh.exe -NoProfile -ExecutionPolicy Bypass -File C:\kit\standin\inside.ps1 $insideArgs *> C:\results\console.txt"
            'Set-Content -Path C:\results\exit.txt -Value $LASTEXITCODE'
            'if (-not (Test-Path C:\results\done.txt)) { Set-Content -Path C:\results\done.txt -Value (Get-Date -Format o) }'
        ) -join "`r`n")
    Write-Host ("kit: {0:n0} MB" -f ((Get-ChildItem -LiteralPath $kit -Recurse -File | Measure-Object Length -Sum).Sum / 1MB))

    $esc = { param([string]$t) [Security.SecurityElement]::Escape($t) }
    $config = '<Configuration><Networking>Disable</Networking><ClipboardRedirection>Disable</ClipboardRedirection><PrinterRedirection>Disable</PrinterRedirection>' +
        '<AudioInput>Disable</AudioInput><VideoInput>Disable</VideoInput><MappedFolders>' +
        "<MappedFolder><HostFolder>$(& $esc $kit)</HostFolder><SandboxFolder>C:\kit</SandboxFolder><ReadOnly>true</ReadOnly></MappedFolder>" +
        "<MappedFolder><HostFolder>$(& $esc $results)</HostFolder><SandboxFolder>C:\results</SandboxFolder><ReadOnly>false</ReadOnly></MappedFolder>" +
        '</MappedFolders><LogonCommand><Command>powershell.exe -NoProfile -ExecutionPolicy Bypass -File C:\kit\run.ps1</Command></LogonCommand></Configuration>'

    $sw = [Diagnostics.Stopwatch]::StartNew()
    $id = Get-SandboxId @(& wsb start --config $config 2>&1 | ForEach-Object { "$_" })
    if (-not $id) { Write-Host 'COULD NOT RUN: the sandbox did not start.' -ForegroundColor Yellow; exit 2 }
    Start-Process -FilePath $wsb.Source -ArgumentList "connect --id $id" -WindowStyle Hidden
    $done = Join-Path $results 'done.txt'
    $exitFile = Join-Path $results 'exit.txt'
    $deadline = (Get-Date).AddMinutes($TimeoutMinutes)
    while (-not ((Test-Path -LiteralPath $done) -and (Test-Path -LiteralPath $exitFile)) -and (Get-Date) -lt $deadline) { Start-Sleep -Seconds 3 }
    Write-Host ("the sandbox {0} after {1:n0} s" -f $(if (Test-Path -LiteralPath $exitFile) { 'finished' } else { 'did not finish' }), $sw.Elapsed.TotalSeconds)

    New-Item -ItemType Directory -Path $OutDir -Force | Out-Null
    Copy-Item -Path (Join-Path $results '*') -Destination $OutDir -Recurse -Force -ErrorAction SilentlyContinue
    $console = Join-Path $results 'console.txt'
    if (Test-Path -LiteralPath $console) { Get-Content -LiteralPath $console | ForEach-Object { Write-Host "  | $_" } }
    $code = -1
    if ((Test-Path -LiteralPath $exitFile) -and [int]::TryParse((Get-Content -LiteralPath $exitFile -Raw).Trim(), [ref]$code) -and $code -in 0, 1, 2) { $exit = $code }
    Write-Host "results: $OutDir"
}
finally {
    if ($id) { & wsb stop --id $id 2>&1 | Out-Null }
    if ($KeepKit) { Write-Host "kit kept: $work" }
    else { try { Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue } catch { } }
}
exit $exit
