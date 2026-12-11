# Run-list item 9 spike. Runs INSIDE Windows Sandbox, started by the logon command, under
# Windows PowerShell 5.1 (the only PowerShell a fresh sandbox has). Reads C:\kit (read-only),
# writes C:\results. Nothing here touches the host.
$ErrorActionPreference = 'Continue'
$results = 'C:\results'
$answers = Join-Path $results 'answers.txt'
function Note([string]$Text) { $line = "{0}  {1}" -f (Get-Date -Format 'HH:mm:ss'), $Text; Add-Content -Path $answers -Value $line; Write-Host $line }
function Step([string]$Name, [scriptblock]$Body) {
    try { & $Body } catch { Note "STOPPED at '$Name': $($_.Exception.Message)" }
}
function Shot([string]$Name) {
    try {
        Add-Type -AssemblyName System.Drawing, System.Windows.Forms
        $b = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
        $bmp = New-Object System.Drawing.Bitmap $b.Width, $b.Height
        $g = [System.Drawing.Graphics]::FromImage($bmp)
        $g.CopyFromScreen($b.Location, [System.Drawing.Point]::Empty, $b.Size)
        $bmp.Save((Join-Path $results "$Name.png"), [System.Drawing.Imaging.ImageFormat]::Png)
        $g.Dispose(); $bmp.Dispose()
        Note "screenshot $Name.png ($($b.Width)x$($b.Height))"
    } catch { Note "screenshot $Name failed: $($_.Exception.Message)" }
}
function Wait-Window([int]$Seconds) {
    $sw = [Diagnostics.Stopwatch]::StartNew()
    while ($sw.Elapsed.TotalSeconds -lt $Seconds) {
        $p = Get-Process ROROROblox.App -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne 0 } | Select-Object -First 1
        if ($p) { return [pscustomobject]@{ Process = $p; Seconds = [math]::Round($sw.Elapsed.TotalSeconds, 1) } }
        Start-Sleep -Milliseconds 300
    }
    return $null
}
function Show-Extensions {
    $ext = 'HKCU:\Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\PackageRepository\Extensions'
    foreach ($kind in 'windows.protocol', 'windows.startupTask') {
        $key = Join-Path $ext $kind
        if (Test-Path $key) {
            $hits = @(Get-ChildItem $key -Recurse -ErrorAction SilentlyContinue | Where-Object { $_.Name -match 'rororo|RoRoRo|discord-' } | ForEach-Object { $_.PSChildName } | Select-Object -Unique)
            Note "$kind entries naming the app: $($hits.Count) ($($hits -join '; '))"
        } else { Note "${kind}: no key" }
    }
    foreach ($scheme in 'roblox-rororo') { Note "HKCU\Software\Classes\${scheme} exists: $(Test-Path "HKCU:\Software\Classes\$scheme")" }
}
function Show-Data([string]$Family) {
    $real = Join-Path $env:LOCALAPPDATA 'ROROROblox'
    $redirected = Join-Path $env:LOCALAPPDATA "Packages\$Family\LocalCache\Local\ROROROblox"
    Note "real data folder: $(Test-Path $real), $(@(Get-ChildItem $real -Recurse -File -ErrorAction SilentlyContinue).Count) file(s)"
    Note "package data folder: $(Test-Path $redirected), $(@(Get-ChildItem $redirected -Recurse -File -ErrorAction SilentlyContinue).Count) file(s)"
    return @($real, $redirected)
}
function Copy-Logs([string[]]$Folders, [string]$Prefix) {
    foreach ($folder in $Folders) {
        Get-ChildItem $folder -Recurse -File -Filter *.log -ErrorAction SilentlyContinue | ForEach-Object {
            try {
                $stream = [IO.File]::Open($_.FullName, 'Open', 'Read', 'ReadWrite'); $reader = New-Object IO.StreamReader($stream)
                $text = $reader.ReadToEnd(); $reader.Dispose(); $stream.Dispose()
                Set-Content -Path (Join-Path $results "$Prefix-$($_.Name)") -Value $text
                $first = @($text -split "`n" | Where-Object { $_ -match 'starting \(v' } | Select-Object -First 1)
                Note "log $($_.Name): $(@($text -split "`n").Count) line(s); $($first -join '')"
            } catch { Note "log $($_.Name) could not be read: $($_.Exception.Message)" }
        }
    }
}

New-Item -ItemType Directory -Force $results | Out-Null
Set-Content -Path $answers -Value "Windows Sandbox spike, started $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss') inside the sandbox"
Note "os: $((Get-CimInstance Win32_OperatingSystem).Caption) $([Environment]::OSVersion.Version); user $env:USERNAME; interactive $([Environment]::UserInteractive); session $((Get-Process -Id $PID).SessionId)"
Note "windows powershell $($PSVersionTable.PSVersion); pwsh on the path: $([bool](Get-Command pwsh -ErrorAction SilentlyContinue)); kit pwsh: $(Test-Path C:\kit\pwsh\pwsh.exe)"
Note "network: $(try { (Test-NetConnection -ComputerName 1.1.1.1 -Port 443 -WarningAction SilentlyContinue -InformationLevel Quiet) } catch { 'check failed' })"
$admin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
Note "elevated: $admin"

# ---- 1. The sideload package, installed for real, its certificate trusted in here only ----
$family = $null
Step 'trust the certificate' {
    # signer.cer is the public certificate read out of the package's own signature on the host.
    $cert = Import-Certificate -FilePath C:\kit\signer.cer -CertStoreLocation Cert:\LocalMachine\TrustedPeople -ErrorAction Stop
    Note "certificate trusted in LocalMachine\TrustedPeople: $($cert.Subject) $($cert.Thumbprint)"
}
Step 'install the sideload package' {
    $sw = [Diagnostics.Stopwatch]::StartNew()
    try {
        Add-AppxPackage -Path C:\kit\RORORO-Sideload-x64-1.44.0.0.msix -ErrorAction Stop
        Note 'install: TrustedPeople alone was enough'
    } catch {
        Note "install with TrustedPeople alone failed: $(($_.Exception.Message -split "`n")[0])"
        Import-Certificate -FilePath C:\kit\signer.cer -CertStoreLocation Cert:\LocalMachine\Root -ErrorAction Stop | Out-Null
        Note 'certificate also trusted in LocalMachine\Root; trying again'
        Add-AppxPackage -Path C:\kit\RORORO-Sideload-x64-1.44.0.0.msix -ErrorAction Stop
    }
    $pkg = Get-AppxPackage -Name 626LabsLLC.RoRoRoBlox
    if (-not $pkg) { throw 'not registered after Add-AppxPackage' }
    $script:family = $pkg.PackageFamilyName
    Note "INSTALLED in $([int]$sw.Elapsed.TotalSeconds) s: $($pkg.Name) $($pkg.Version) $($pkg.Architecture); family $($pkg.PackageFamilyName); signature $($pkg.SignatureKind)"
    Note "install location: $($pkg.InstallLocation)"
    Show-Extensions
}
Step 'start the installed app by its identity' {
    if (-not $family) { throw 'no package' }
    Start-Process "shell:AppsFolder\$family!ROROROblox"
    $w = Wait-Window 60
    if (-not $w) { Note "NO WINDOW after 60 s; processes: $(@(Get-Process ROROROblox.App -ErrorAction SilentlyContinue).Count)"; return }
    Note "WINDOW: '$($w.Process.MainWindowTitle)' in $($w.Seconds) s; process at $($w.Process.Path)"
    Start-Sleep -Seconds 4
    Shot '1-installed-first-frame'
}
Step 'walk the installed app' {
    if (-not (Get-Process ROROROblox.App -ErrorAction SilentlyContinue)) { throw 'the app is not running' }
    $sw = [Diagnostics.Stopwatch]::StartNew()
    & C:\kit\pwsh\pwsh.exe -NoProfile -ExecutionPolicy Bypass -File C:\kit\walk.ps1 *> (Join-Path $results 'walk.txt')
    Note "WALK exit $LASTEXITCODE in $([int]$sw.Elapsed.TotalSeconds) s; OK lines: $(@(Select-String -Path (Join-Path $results 'walk.txt') -Pattern '^\s+OK ').Count); FAIL lines: $(@(Select-String -Path (Join-Path $results 'walk.txt') -Pattern '^\s+FAIL').Count)"
    Shot '2-installed-after-walk'
}
Step 'where the data landed' {
    $folders = Show-Data $family
    Copy-Logs $folders 'installed'
}
Step 'remove the sideload package' {
    Get-Process ROROROblox.App -ErrorAction SilentlyContinue | Stop-Process -Force
    Start-Sleep -Seconds 2
    Get-AppxPackage -Name 626LabsLLC.RoRoRoBlox | Remove-AppxPackage -ErrorAction Stop
    Note "sideload package removed; still registered: $([bool](Get-AppxPackage -Name 626LabsLLC.RoRoRoBlox)); package data folder left: $(Test-Path (Join-Path $env:LOCALAPPDATA "Packages\$family"))"
}

# ---- 2. The unpacked Store payload, registered (the bytes the Store gets, which no certificate here signs) ----
Step 'register the unpacked Store payload' {
    New-Item -ItemType Directory -Force C:\work | Out-Null
    Copy-Item C:\kit\store-payload C:\work\store-payload -Recurse -Force
    reg add "HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\AppModelUnlock" /v AllowDevelopmentWithoutDevLicense /t REG_DWORD /d 1 /f | Out-Null
    Note "developer mode switch set (reg exit $LASTEXITCODE)"
    $sw = [Diagnostics.Stopwatch]::StartNew()
    Add-AppxPackage -Register C:\work\store-payload\AppxManifest.xml -ErrorAction Stop
    $pkg = Get-AppxPackage -Name 626LabsLLC.RoRoRoBlox
    if (-not $pkg) { throw 'not registered after Add-AppxPackage -Register' }
    Note "REGISTERED in $([int]$sw.Elapsed.TotalSeconds) s: $($pkg.Name) $($pkg.Version) $($pkg.Architecture); signature $($pkg.SignatureKind); development mode $($pkg.IsDevelopmentMode); location $($pkg.InstallLocation)"
    Show-Extensions
    Start-Process "shell:AppsFolder\$($pkg.PackageFamilyName)!ROROROblox"
    $w = Wait-Window 60
    if (-not $w) { Note 'NO WINDOW from the registered Store payload after 60 s'; return }
    Note "WINDOW from the registered Store payload: '$($w.Process.MainWindowTitle)' in $($w.Seconds) s; process at $($w.Process.Path)"
    Start-Sleep -Seconds 4
    Shot '3-registered-store-payload'
    $folders = Show-Data $pkg.PackageFamilyName
    Copy-Logs $folders 'registered'
    Get-Process ROROROblox.App -ErrorAction SilentlyContinue | Stop-Process -Force
}

Note 'done'
Set-Content -Path (Join-Path $results 'done.txt') -Value (Get-Date -Format o)
