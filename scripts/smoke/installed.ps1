# The installed-package pass of scripts/smoke-release.ps1, dot-sourced by it and by
# scripts/smoke-gate.ps1 (which reads $script:InstalledRows and nothing else).
#
# What it is for: every other pass starts the unpacked payload, which has no package identity.
# This one installs the package, starts it the way Windows starts it, and checks what only an
# installed package has: its identity, its link protocols, its run-on-login task, where its data
# lands, and that removing it leaves nothing behind.
#
# Lines that do not move:
#   - A clean machine only. Every RoRoRo package shares one identity, so installing this one
#     over a real one replaces it; and an installed RoRoRo writes into %LOCALAPPDATA%\ROROROblox
#     in place when that folder exists, which is real data. Either is exit 2 before any change.
#   - An unsigned package (what the Store gets) is registered from its unpacked files, which
#     needs developer mode. A signed one is installed as it is. The pass turns developer mode on,
#     or trusts the signer (only with -TrustSigner), when it has to, and puts both back.
#   - Nothing is typed and nothing is clicked: the app is started through the shell by its
#     identity and driven through UI Automation, as in the other passes.
#
# Loading this file changes nothing. Measured 2026-12-11 on windows-latest (Server 2025, x64),
# windows-11-arm and Windows Sandbox; the facts are in
# docs/cart-runs/2026-12-11-release-smoke-gate/known-answers.md.

$script:ExpectedFamily = '626LabsLLC.RoRoRoBlox_wz1chhb2h2v4a'
$script:JoinLinkProtocol = 'roblox-rororo'
$script:InstalledStartTimeoutSeconds = 45     # measured: 2.4 s and 2.5 s on runners, 4.1 s in Sandbox
# The rows a complete installed pass writes. The gate requires each as a pass under -RequireInstalled.
$script:InstalledRows = @(
    'Installed identity', 'Installed registrations', 'Installed start', 'Installed data folder',
    'Installed logged version', 'Installed Welcome', 'Installed walk', 'Installed startup task',
    'Installed exit', 'Installed log', 'Installed removal')
$script:StartupTaskStates = @{ 0 = 'off'; 1 = 'turned off by the user'; 2 = 'on'; 3 = 'off by policy'; 4 = 'on by policy' }

#region Pure parts (covered by smoke-release.ps1 -SelfTest)

function Get-InstallPlan {
    # Whether the installed pass may run here, and what it has to change to do it. Read-only facts in.
    param(
        [bool]$Signed, [bool]$SignerTrusted, [bool]$TrustSigner, [bool]$DeveloperMode, [bool]$IsAdmin,
        [string[]]$InstalledPackages = @(), [bool]$RealDataExists, [bool]$HasPayload
    )
    $plan = [ordered]@{ Cannot = ''; Route = ''; SetDeveloperMode = $false; AddTrust = $false }
    $installedNames = @($InstalledPackages | Where-Object { $_ })
    if ($installedNames.Count -gt 0) {
        $plan.Cannot = "RoRoRo is installed on this PC as a package ($($installedNames -join ', ')). Every RoRoRo package has the same identity, so installing this one would replace it. The installed pass runs on a machine with no RoRoRo. Nothing was installed and nothing was removed."
    }
    elseif ($RealDataExists) {
        $plan.Cannot = 'this PC has a RoRoRo data folder (%LOCALAPPDATA%\ROROROblox). An installed RoRoRo writes there when the folder exists, so the installed pass would run on real data. It runs on a machine with no RoRoRo. Nothing was installed.'
    }
    elseif ($Signed) {
        $plan.Route = 'install'
        if (-not $SignerTrusted) {
            if (-not $TrustSigner) { $plan.Cannot = "the package is signed by a certificate this machine does not trust. On a throwaway machine, -TrustSigner trusts it for the run and removes it afterwards. Nothing was installed." }
            elseif (-not $IsAdmin) { $plan.Cannot = 'trusting the package''s signer needs an elevated shell. Nothing was installed.' }
            else { $plan.AddTrust = $true }
        }
    }
    else {
        $plan.Route = 'register'
        if (-not $HasPayload) { $plan.Cannot = 'an unsigned package is registered from its unpacked files, and this run has none (no makeappx). Nothing was installed.' }
        elseif (-not $DeveloperMode) {
            if (-not $IsAdmin) { $plan.Cannot = 'registering an unsigned package needs developer mode, and turning it on needs an elevated shell. Nothing was installed.' }
            else { $plan.SetDeveloperMode = $true }
        }
    }
    return [pscustomobject]$plan
}

function Get-InstalledIdentityProblems {
    # What Windows says is installed, against the package's own manifest and the frozen identity.
    param($Package, $Manifest, [string]$Version)
    $problems = New-Object System.Collections.Generic.List[string]
    if (-not $Package) { $problems.Add('Windows lists no RoRoRo package after the install'); return $problems.ToArray() }
    if ($Package.Name -cne $script:ExpectedIdentity) { $problems.Add("installed name is '$($Package.Name)', expected '$script:ExpectedIdentity'") }
    if ($Package.Version -ne $Version) { $problems.Add("installed version is '$($Package.Version)', expected '$Version'") }
    if ($Package.Architecture -ne $Manifest.Architecture) { $problems.Add("installed architecture is '$($Package.Architecture)', the manifest says '$($Manifest.Architecture)'") }
    if ($Package.PackageFamilyName -cne $script:ExpectedFamily) { $problems.Add("package family is '$($Package.PackageFamilyName)', expected '$script:ExpectedFamily': the name or the publisher changed") }
    return $problems.ToArray()
}

function Get-RegistrationProblems {
    # Each link protocol the manifest declares must lead to this app: the package's association
    # names a ProgId, the ProgId's open verb names the app, and the scheme is one for this user.
    # $Associations: protocol -> ProgId. $OpenTargets: ProgId -> AppUserModelID. $Schemes: the
    # protocols with a URL Protocol value under the user's classes.
    param([string[]]$Protocols = @(), [hashtable]$Associations = @{}, [hashtable]$OpenTargets = @{}, [string[]]$Schemes = @(), [string]$ExpectedTarget)
    $problems = New-Object System.Collections.Generic.List[string]
    $declared = @($Protocols | Where-Object { $_ })
    if ($declared -notcontains $script:JoinLinkProtocol) { $problems.Add("the manifest does not declare $script:JoinLinkProtocol, the join link") }
    foreach ($p in $declared) {
        if (-not $Associations.ContainsKey($p)) { $problems.Add("${p}: not registered to the package"); continue }
        $progId = [string]$Associations[$p]
        $target = if ($OpenTargets.ContainsKey($progId)) { [string]$OpenTargets[$progId] } else { '' }
        if ($target -cne $ExpectedTarget) { $problems.Add("${p}: opens '$target', expected '$ExpectedTarget'") }
        if (@($Schemes) -notcontains $p) { $problems.Add("${p}: not a link scheme for this user") }
    }
    return $problems.ToArray()
}

function Get-StartupTaskProblems {
    # Run-on-login is off until the user turns it on. $States: task id -> the state Windows
    # holds after a start (0 off, 2 on); a task with no state was never registered.
    param([string[]]$TaskIds = @(), [hashtable]$States = @{})
    $problems = New-Object System.Collections.Generic.List[string]
    $declared = @($TaskIds | Where-Object { $_ })
    if ($declared.Count -eq 0) { $problems.Add('the manifest declares no startup task'); return $problems.ToArray() }
    foreach ($id in $declared) {
        if (-not $States.ContainsKey($id)) { $problems.Add("${id}: Windows holds no state for it after a start"); continue }
        $state = [int]$States[$id]
        if ($state -ne 0) {
            $word = if ($script:StartupTaskStates.ContainsKey($state)) { $script:StartupTaskStates[$state] } else { 'unknown' }
            $problems.Add("${id}: state $state ($word) on a first start; run-on-login must be off until the user turns it on")
        }
    }
    return $problems.ToArray()
}

function Get-InstalledDataProblems {
    # An installed RoRoRo ignores RORORO_DATA_DIR and keeps its data inside its package folder
    # on a machine that never had the real one.
    param([string]$Title, [int]$PackageFileCount, [bool]$RealFolderExists, [bool]$TestDataLine)
    $problems = New-Object System.Collections.Generic.List[string]
    if ($Title -like '*`[test data`]*') { $problems.Add("the title reads '$Title': an installed build must not run in test-data mode") }
    if ($TestDataLine) { $problems.Add('the log says RORORO_DATA_DIR is in use: an installed build must ignore it') }
    if ($PackageFileCount -le 0) { $problems.Add('nothing was written under the package''s own data folder') }
    if ($RealFolderExists) { $problems.Add('%LOCALAPPDATA%\ROROROblox was created: the data did not stay inside the package') }
    return $problems.ToArray()
}

function Get-RemovalProblems {
    param([bool]$StillInstalled, [bool]$PackageFolderLeft, [string[]]$SchemesLeft = @(), [bool]$RealFolderExists, [string[]]$NotPutBack = @())
    $problems = New-Object System.Collections.Generic.List[string]
    if ($StillInstalled) { $problems.Add('Windows still lists the package') }
    if ($PackageFolderLeft) { $problems.Add('the package''s data folder is still there') }
    $left = @($SchemesLeft | Where-Object { $_ })
    if ($left.Count -gt 0) { $problems.Add("link schemes still registered for this user: $($left -join ', ')") }
    if ($RealFolderExists) { $problems.Add('%LOCALAPPDATA%\ROROROblox exists after the removal') }
    foreach ($n in @($NotPutBack | Where-Object { $_ })) { $problems.Add("not put back: $n") }
    return $problems.ToArray()
}

#endregion

#region Machine reads and changes

function Invoke-Appx {
    # The Appx cmdlets, run in Windows PowerShell: that is where both lanes were measured, and
    # pwsh reaches the module only through a compatibility session that some builds lack.
    # The script is handed over encoded, so no path in it is re-read by a shell.
    param([string]$Script)
    $text = "`$ProgressPreference = 'SilentlyContinue'; `$ErrorActionPreference = 'Stop'; try { $Script } catch { Write-Output ('ERROR: ' + ((`$_.Exception.Message -split `"``n`")[0])); exit 1 }"
    $encoded = [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($text))
    $out = @(& powershell.exe -NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand $encoded 2>&1 | ForEach-Object { "$_" })
    return [pscustomobject]@{ ExitCode = $LASTEXITCODE; Output = @($out | Where-Object { $_ -and $_ -notmatch '^#< CLIXML' -and $_ -notmatch '^<Objs ' }) }
}

function ConvertTo-QuotedLiteral { param([string]$Text) return "'" + $Text.Replace("'", "''") + "'" }

function Get-RoRoRoPackages {
    # Every RoRoRo package registered for this user, as plain objects. Throws when Windows
    # cannot be asked: no answer is not "none".
    $r = Invoke-Appx ("`$rows = @(Get-AppxPackage -Name $(ConvertTo-QuotedLiteral $script:ExpectedIdentity) | ForEach-Object { [pscustomobject]@{ Name = `$_.Name; Version = [string]`$_.Version; Architecture = [string]`$_.Architecture; PackageFamilyName = `$_.PackageFamilyName; PackageFullName = `$_.PackageFullName; InstallLocation = `$_.InstallLocation; SignatureKind = [string]`$_.SignatureKind } | ConvertTo-Json -Compress }); Write-Output ('[' + (`$rows -join ',') + ']')")
    if ($r.ExitCode -ne 0) { throw "Windows could not be asked for installed packages: $($r.Output -join ' ')" }
    $json = @($r.Output | Where-Object { $_ -like '`[*' }) | Select-Object -Last 1
    if (-not $json) { throw "Windows gave no answer about installed packages: $($r.Output -join ' ')" }
    return @($json | ConvertFrom-Json)
}

function Expand-PackageEntries {
    # A package is a zip. Takes named files out of it without the Windows SDK. Only for names
    # with nothing to decode in them; the whole payload is still unpacked by makeappx.
    param([string]$Package, [string[]]$Names, [string]$Folder)
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    New-Item -ItemType Directory -Path $Folder -Force | Out-Null
    $zip = [IO.Compression.ZipFile]::OpenRead($Package)
    try {
        foreach ($name in $Names) {
            $entry = $zip.GetEntry($name)
            if (-not $entry) { throw "the package has no $name" }
            [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, (Join-Path $Folder $name), $true)
        }
    }
    finally { $zip.Dispose() }
}

function Get-PackageSigner {
    param([string]$Path)
    $sig = Get-AuthenticodeSignature -LiteralPath $Path
    return [pscustomobject]@{ Signed = ($null -ne $sig.SignerCertificate); Status = [string]$sig.Status; Certificate = $sig.SignerCertificate }
}

function Test-SignerTrusted {
    param($Signer)
    if (-not $Signer.Signed) { return $false }
    if ($Signer.Status -eq 'Valid') { return $true }
    return (Test-Path -LiteralPath "Cert:\LocalMachine\TrustedPeople\$($Signer.Certificate.Thumbprint)")
}

function Test-IsAdmin {
    return ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
}

$script:DeveloperModeKey = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\AppModelUnlock'
function Get-DeveloperModeValue {
    # $null when the value is not there.
    $key = Get-Item -LiteralPath $script:DeveloperModeKey -ErrorAction SilentlyContinue
    if (-not $key -or ($key.GetValueNames() -notcontains 'AllowDevelopmentWithoutDevLicense')) { return $null }
    return [int]$key.GetValue('AllowDevelopmentWithoutDevLicense')
}

function Set-DeveloperModeValue {
    # $null removes the value: that is how a machine that never had it is put back.
    param($Value)
    if ($null -eq $Value) { Remove-ItemProperty -LiteralPath $script:DeveloperModeKey -Name 'AllowDevelopmentWithoutDevLicense' -ErrorAction SilentlyContinue; return }
    if (-not (Test-Path -LiteralPath $script:DeveloperModeKey)) { New-Item -Path $script:DeveloperModeKey -Force | Out-Null }
    Set-ItemProperty -LiteralPath $script:DeveloperModeKey -Name 'AllowDevelopmentWithoutDevLicense' -Value ([int]$Value) -Type DWord
}

function Set-SignerTrust {
    param($Certificate, [bool]$Trusted)
    $store = [System.Security.Cryptography.X509Certificates.X509Store]::new('TrustedPeople', 'LocalMachine')
    $store.Open('ReadWrite')
    try { if ($Trusted) { $store.Add($Certificate) } else { $store.Remove($Certificate) } } finally { $store.Close() }
}

function Get-PackageRegistrations {
    # The link protocols Windows registered for the installed package, read from the user's hive.
    param([string]$PackageFullName, [string]$ApplicationId, [string[]]$Protocols)
    $associations = @{}; $openTargets = @{}; $schemes = New-Object System.Collections.Generic.List[string]
    $key = Get-Item -LiteralPath "HKCU:\Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages\$PackageFullName\$ApplicationId\Capabilities\URLAssociations" -ErrorAction SilentlyContinue
    if ($key) { foreach ($name in $key.GetValueNames()) { $associations[$name] = [string]$key.GetValue($name) } }
    foreach ($progId in @($associations.Values)) {
        $open = Get-Item -LiteralPath "HKCU:\Software\Classes\$progId\Shell\open" -ErrorAction SilentlyContinue
        if ($open) { $openTargets[$progId] = [string]$open.GetValue('AppUserModelID') }
    }
    foreach ($p in @($Protocols)) { if (Test-LinkScheme $p) { $schemes.Add($p) } }
    return [pscustomobject]@{ Associations = $associations; OpenTargets = $openTargets; Schemes = $schemes.ToArray() }
}

function Test-LinkScheme {
    param([string]$Protocol)
    $k = Get-Item -LiteralPath "HKCU:\Software\Classes\$Protocol" -ErrorAction SilentlyContinue
    return [bool]($k -and ($k.GetValueNames() -contains 'URL Protocol'))
}

function Get-StartupTaskStates {
    param([string]$Family, [string[]]$TaskIds)
    $states = @{}
    foreach ($id in @($TaskIds)) {
        $k = Get-Item -LiteralPath "HKCU:\Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\SystemAppData\$Family\$id" -ErrorAction SilentlyContinue
        if ($k -and ($k.GetValueNames() -contains 'State')) { $states[$id] = [int]$k.GetValue('State') }
    }
    return $states
}

function Start-InstalledInstance {
    # Starts the app the way Windows does, by its identity, and returns its process with a handle
    # already open (so its exit code can be read later), or $null.
    param([string]$Target, [int]$TimeoutSeconds)
    try { Start-Process "shell:AppsFolder\$Target" } catch { & explorer.exe "shell:AppsFolder\$Target" }
    $sw = [Diagnostics.Stopwatch]::StartNew()
    while ($sw.Elapsed.TotalSeconds -lt $TimeoutSeconds) {
        $p = Get-Process -Name $script:ProcessName -ErrorAction SilentlyContinue | Select-Object -First 1
        if ($p) { try { $null = $p.Handle } catch { }; return $p }
        Start-Sleep -Milliseconds 250
    }
    return $null
}

#endregion

#region The pass

# What the pass changed on the machine, so the smoke's finally can put it back whatever happened.
$script:InstalledState = @{ PackageFullName = ''; Family = ''; DeveloperModeSet = $false; DeveloperModeBefore = $null; TrustAdded = $false; Certificate = $null; DataFolder = ''; KeepLogsIn = '' }

function Undo-InstalledPass {
    # Puts the machine back. Safe to call twice, and when the pass never ran. Returns what could
    # not be put back, by name.
    $notPutBack = New-Object System.Collections.Generic.List[string]
    $s = $script:InstalledState
    if ($s.PackageFullName) {
        # Removing the package removes its data folder. The log goes to the work folder first,
        # which is kept only with -KeepWork: it is what explains a failed row.
        if ($s.DataFolder -and $s.KeepLogsIn -and (Test-Path -LiteralPath $s.DataFolder)) {
            try {
                New-Item -ItemType Directory -Path $s.KeepLogsIn -Force | Out-Null
                Get-ChildItem -LiteralPath $s.DataFolder -Recurse -File -Include '*.log', 'last-exit.json' -ErrorAction SilentlyContinue | ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination $s.KeepLogsIn -Force }
            }
            catch { }
        }
        $r = Invoke-Appx "Remove-AppxPackage -Package $(ConvertTo-QuotedLiteral $s.PackageFullName)"
        if ($r.ExitCode -ne 0 -and @(Get-RoRoRoPackages).Count -gt 0) { $notPutBack.Add("the package ($($r.Output -join ' '))") } else { $s.PackageFullName = '' }
    }
    if ($s.DeveloperModeSet) {
        try { Set-DeveloperModeValue $s.DeveloperModeBefore; $s.DeveloperModeSet = $false } catch { $notPutBack.Add("developer mode ($($_.Exception.Message))") }
    }
    if ($s.TrustAdded) {
        try { Set-SignerTrust -Certificate $s.Certificate -Trusted $false; $s.TrustAdded = $false } catch { $notPutBack.Add("the signer's trust ($($_.Exception.Message))") }
    }
    return $notPutBack.ToArray()
}

function Invoke-InstalledPass {
    # Uses the smoke's own helpers (Add-Check, the log readers, the window census, Invoke-Walk,
    # Stop-TestInstance). A row that fails ends the pass; the smoke's finally then puts the
    # machine back.
    param(
        $Plan, [string]$PackagePath, [string]$Payload, $Manifest, [string]$Version, [string]$ThreePart,
        $Signer, [string]$Harness, [string]$RoutesPath, [string[]]$AllowPatterns, $Started, [string]$KeepLogsIn
    )
    $s = $script:InstalledState
    $s.KeepLogsIn = $KeepLogsIn
    $realData = Join-Path $env:LOCALAPPDATA 'ROROROblox'

    # ---- Install.
    if ($Plan.SetDeveloperMode) { $s.DeveloperModeBefore = Get-DeveloperModeValue; Set-DeveloperModeValue 1; $s.DeveloperModeSet = $true }
    if ($Plan.AddTrust) { $s.Certificate = $Signer.Certificate; Set-SignerTrust -Certificate $Signer.Certificate -Trusted $true; $s.TrustAdded = $true }
    $sw = [Diagnostics.Stopwatch]::StartNew()
    $how = if ($Plan.Route -eq 'register') {
        $r = Invoke-Appx "Add-AppxPackage -Register $(ConvertTo-QuotedLiteral (Join-Path $Payload 'AppxManifest.xml'))"
        'registered from its unpacked files (unsigned: these are the bytes the Store signs)'
    }
    else {
        $r = Invoke-Appx "Add-AppxPackage -Path $(ConvertTo-QuotedLiteral $PackagePath)"
        "installed from the signed package (signer $($Signer.Certificate.Thumbprint))"
    }
    $installSecs = $sw.Elapsed.TotalSeconds
    $packages = @(Get-RoRoRoPackages)
    $pkg = if ($packages.Count -gt 0) { $packages[0] } else { $null }
    if ($pkg) { $s.PackageFullName = [string]$pkg.PackageFullName; $s.Family = [string]$pkg.PackageFamilyName }
    $problems = @(Get-InstalledIdentityProblems -Package $pkg -Manifest $Manifest -Version $Version)
    if ($r.ExitCode -ne 0) { $problems = @("Windows refused the install: $($r.Output -join ' ')") + $problems }
    if ($packages.Count -gt 1) { $problems += "Windows lists $($packages.Count) RoRoRo packages" }
    if ($problems.Count -gt 0) { Add-Check 'Installed identity' 'fail' ($problems -join '; '); throw 'stop' }
    Add-Check 'Installed identity' 'pass' ("{0}, {1} in {2:n0} s, signature {3}, at {4}" -f $pkg.PackageFullName, $how, $installSecs, $pkg.SignatureKind, $pkg.InstallLocation)

    # ---- What Windows registered for it.
    $target = "$($pkg.PackageFamilyName)!$($Manifest.ApplicationId)"
    $reg = $null; $problems = @('not read')
    for ($i = 0; $i -lt 20 -and $problems.Count -gt 0; $i++) {
        if ($i -gt 0) { Start-Sleep -Milliseconds 500 }
        $reg = Get-PackageRegistrations -PackageFullName $pkg.PackageFullName -ApplicationId $Manifest.ApplicationId -Protocols $Manifest.Protocols
        $problems = @(Get-RegistrationProblems -Protocols $Manifest.Protocols -Associations $reg.Associations -OpenTargets $reg.OpenTargets -Schemes $reg.Schemes -ExpectedTarget $target)
    }
    if ($problems.Count -gt 0) { Add-Check 'Installed registrations' 'fail' ($problems -join '; ') }
    else { Add-Check 'Installed registrations' 'pass' "$(@($Manifest.Protocols).Count) link protocol(s) open $target ($(@($Manifest.Protocols) -join ', '))" }

    # ---- Started by its identity.
    $others = @(Get-Process -Name $script:ProcessName -ErrorAction SilentlyContinue)
    if ($others.Count -gt 0) { Add-Check 'Installed start' 'fail' "a RoRoRo was already running before the start (pid $(@($others | ForEach-Object { $_.Id }) -join ', '))"; throw 'stop' }
    $sw.Restart()
    $p = Start-InstalledInstance -Target $target -TimeoutSeconds $script:InstalledStartTimeoutSeconds
    if (-not $p) { Add-Check 'Installed start' 'fail' "no RoRoRo process $script:InstalledStartTimeoutSeconds s after asking the shell for $target"; throw 'stop' }
    $Started.Add($p)
    $left = [Math]::Max(5, $script:InstalledStartTimeoutSeconds - [int]$sw.Elapsed.TotalSeconds)
    if ((Wait-ForMainWindow -Process $p -TimeoutSeconds $left) -lt 0) {
        Add-Check 'Installed start' 'fail' $(if ($p.HasExited) { "the process exited with code $($p.ExitCode)" } else { "no main window in $script:InstalledStartTimeoutSeconds s" })
        throw 'stop'
    }
    $startSecs = $sw.Elapsed.TotalSeconds
    $exePath = ''
    try { $exePath = [string]$p.MainModule.FileName } catch { }
    if (-not $exePath.StartsWith([string]$pkg.InstallLocation, [StringComparison]::OrdinalIgnoreCase)) {
        Add-Check 'Installed start' 'fail' "the process runs from '$exePath', not from the package at $($pkg.InstallLocation)"
        throw 'stop'
    }
    Add-Check 'Installed start' 'pass' ("the shell started {0}: main window in {1:n1} s, running from the package" -f $target, $startSecs)

    # ---- Where its data went, and what it says it is.
    $pkgData = Join-Path $env:LOCALAPPDATA "Packages\$($pkg.PackageFamilyName)\LocalCache\Local\ROROROblox"
    $s.DataFolder = $pkgData
    $starting = Wait-ForLogMessage -DataDir $pkgData -Pattern '^ROROROblox starting \(v' -TimeoutSeconds 15
    $mutex = Wait-ForLogMessage -DataDir $pkgData -Pattern '^Startup mutex: ' -TimeoutSeconds 25
    $messages = @(Get-LogMessages -Lines @(Get-LogLines -DataDir $pkgData))
    $main = @(@(Get-AppWindowCensus -ProcessId $p.Id) | Where-Object { $_.Aid -eq 'MainWindow' })[0]
    $fileCount = @(Get-FolderRows $pkgData).Count
    $problems = @(Get-InstalledDataProblems -Title ([string]$main.Name) -PackageFileCount $fileCount -RealFolderExists (Test-Path -LiteralPath $realData) `
            -TestDataLine (@($messages | Where-Object { $_.Message -match '^RORORO_DATA_DIR is in use: ' }).Count -gt 0))
    if ($problems.Count -gt 0) { Add-Check 'Installed data folder' 'fail' ($problems -join '; ') }
    else { Add-Check 'Installed data folder' 'pass' "$fileCount file(s) under the package's own data folder; %LOCALAPPDATA%\ROROROblox was not created; title '$($main.Name)'" }

    $packagedLine = @($messages | Where-Object { $_.Message -match '^Packaged install: ' }).Count -gt 0
    if ($starting -and $starting.Message -match '^ROROROblox starting \(v([0-9.]+),' -and $Matches[1] -eq $ThreePart -and $packagedLine) {
        Add-Check 'Installed logged version' 'pass' "v$ThreePart; the app says it is a packaged install; $(if ($mutex) { $mutex.Message } else { 'no Startup mutex line' })"
    }
    else {
        $said = if ($starting) { $starting.Message } else { 'no "ROROROblox starting (v…" line' }
        Add-Check 'Installed logged version' 'fail' "expected v$ThreePart and the packaged-install line; the log says: $said; packaged-install line: $packagedLine"
    }

    # ---- First run under its identity: the Welcome, then the walk.
    $sawWelcome = $false
    for ($i = 0; $i -lt 20 -and -not $sawWelcome; $i++) {
        $sawWelcome = @(@(Get-AppWindowCensus -ProcessId $p.Id) | Where-Object { $_.Aid -eq 'WelcomeWindow' }).Count -gt 0
        if (-not $sawWelcome) { Start-Sleep -Milliseconds 500 }
    }
    $censusText = Format-Census @(Get-AppWindowCensus -ProcessId $p.Id)
    $closed = @(Close-ExtraWindows -ProcessId $p.Id)
    if ($sawWelcome -and (Test-MainWindowAlone -ProcessId $p.Id) -and ($closed -join ',') -eq 'WelcomeWindow') { Add-Check 'Installed Welcome' 'pass' "up on a first installed run ($censusText) and closed by its own close" }
    else { Add-Check 'Installed Welcome' 'fail' "saw Welcome: $sawWelcome; windows: $censusText; closed: $($closed -join ', ')" }

    if (Test-MainWindowAlone -ProcessId $p.Id) {
        $walk = Invoke-Walk -ProcessId $p.Id -RunProfile 'empty' -Harness $Harness -RoutesPath $RoutesPath
        Add-Check 'Installed walk' $(if ($walk.Pass) { 'pass' } else { 'fail' }) $walk.Detail
    }
    else { Add-Check 'Installed walk' 'fail' "not walked: the main window did not stand alone ($(Format-Census @(Get-AppWindowCensus -ProcessId $p.Id)))" }

    # ---- Run-on-login, as Windows holds it once the app has asked.
    $states = @{}; $problems = @('not read')
    for ($i = 0; $i -lt 20 -and $problems.Count -gt 0; $i++) {
        if ($i -gt 0) { Start-Sleep -Milliseconds 500 }
        $states = Get-StartupTaskStates -Family $pkg.PackageFamilyName -TaskIds $Manifest.StartupTasks
        $problems = @(Get-StartupTaskProblems -TaskIds $Manifest.StartupTasks -States $states)
    }
    if ($problems.Count -gt 0) { Add-Check 'Installed startup task' 'fail' ($problems -join '; ') }
    else { Add-Check 'Installed startup task' 'pass' "$(@($Manifest.StartupTasks) -join ', '): registered, and off until the user turns it on" }

    # ---- The outside close.
    $exitSecs = Stop-TestInstance -Process $p
    if ($exitSecs -lt 0) { Add-Check 'Installed exit' 'fail' "still running $script:ExitTimeoutSeconds s after the outside close" }
    else {
        $lastExit = ''
        try { $lastExit = [string]((Get-Content -LiteralPath (Join-Path $pkgData 'last-exit.json') -Raw | ConvertFrom-Json).state) } catch { }
        $exitLine = @(Get-LogMessages -Lines @(Get-LogLines -DataDir $pkgData)) | Where-Object { $_.Message -match '^ROROROblox exiting \(code 0\)\.' } | Select-Object -Last 1
        $code = $null
        try { $code = $p.ExitCode } catch { }
        if ($code -eq 0 -and $exitLine -and $lastExit -eq 'clean') { Add-Check 'Installed exit' 'pass' ("exit code 0 in {0:n1} s; the log says exiting (code 0); last-exit.json says clean" -f $exitSecs) }
        else { Add-Check 'Installed exit' 'fail' "exit code $(if ($null -eq $code) { 'not readable' } else { $code }); exit line in log: $([bool]$exitLine); last-exit.json: '$lastExit'" }
    }

    $lines = @(Get-LogLines -DataDir $pkgData)
    if ($lines.Count -eq 0) { Add-Check 'Installed log' 'fail' 'the installed run wrote no log' }
    else {
        $found = @(Get-LogFindings -Lines $lines -AllowPatterns $AllowPatterns)
        if ($found.Count -eq 0) { Add-Check 'Installed log' 'pass' "$(@(Get-LogMessages -Lines $lines).Count) entries, no error, no unlisted warning" }
        else { Add-Check 'Installed log' 'fail' ("$($found.Count) finding(s): " + (($found | Select-Object -First 5) -join ' / ')) }
    }

    # ---- Removed, and the machine put back.
    if ($exitSecs -lt 0) { Add-Check 'Installed removal' 'fail' 'not tried: the app was still running'; throw 'stop' }
    $changed = @()
    if ($s.DeveloperModeSet) { $changed += 'developer mode put back' }
    if ($s.TrustAdded) { $changed += 'the signer''s trust removed' }
    $notPutBack = @(Undo-InstalledPass)
    $schemesLeft = @(@($Manifest.Protocols) | Where-Object { Test-Path -LiteralPath "HKCU:\Software\Classes\$_" })
    $problems = @(Get-RemovalProblems -StillInstalled (@(Get-RoRoRoPackages).Count -gt 0) -PackageFolderLeft (Test-Path -LiteralPath (Join-Path $env:LOCALAPPDATA "Packages\$($pkg.PackageFamilyName)")) `
            -SchemesLeft $schemesLeft -RealFolderExists (Test-Path -LiteralPath $realData) -NotPutBack $notPutBack)
    if ($problems.Count -gt 0) { Add-Check 'Installed removal' 'fail' ($problems -join '; ') }
    else { Add-Check 'Installed removal' 'pass' ("the package, its data folder and its link schemes are gone" + $(if ($changed.Count -gt 0) { '; ' + ($changed -join '; ') } else { '' })) }
}

#endregion
