#Requires -Version 7.0
<#
  Captures the store surfaces in every language WITHOUT restarting the app.

  Why not -Language: that path restarts, and a restart while real clients are running raises the
  leftover-processes dialog every single time -- which is correct app behaviour (a windowed client
  must be asked about) and fatal to an unattended sweep. v1.27 switches language live, so the
  picker is the right lever. It is also the feature whose own hint used to say "next time you open
  RoRoRo", which is how we found that copy was stale.

  Picker entries are NATIVE names (Français, Deutsch, Русский) and are literals in
  UiCulture.Candidates, so they do not move with the current UI culture.

  The switch itself lives in scripts/smoke/ui-language.ps1 since 2026-12-11, one copy shared with
  the release smoke. The proof is stricter than it was: the Settings button must read that
  culture's own word from its resx, not merely something other than "Settings".
#>
param(
    [string[]]$Cultures = @('en','fr','de','ru','pt-BR','es'),
    [string]$Theme = 'brand'
)
$ErrorActionPreference = 'Stop'

. (Join-Path $PSScriptRoot 'smoke\uia-windows.ps1')
. (Join-Path $PSScriptRoot 'smoke\ui-language.ps1')
Initialize-UiaWindows

$SURFACES = @('01','05','08','07','06','09','10')
$engine = Join-Path $PSScriptRoot 'capture-ui.ps1'
$resxFolder = Join-Path $PSScriptRoot '..\src\ROROROblox.App\Properties'

function Get-AppProcessId {
    $p = Get-Process -Name 'ROROROblox.App' -ErrorAction SilentlyContinue |
         Where-Object { $_.MainWindowHandle -ne 0 } | Select-Object -First 1
    if (-not $p) { throw 'RoRoRo is not running with a main window.' }
    return $p.Id
}

foreach ($c in $Cultures) {
    Write-Host "`n=== $c ===" -ForegroundColor Cyan
    $word = (Read-ResxStrings -Folder $resxFolder -Culture $c -Keys @('MainWindow_Settings'))['MainWindow_Settings']
    # Opens Settings > Appearance, picks the language by its native name, waits for the Settings
    # button to read this culture's word, and closes back to the main window. Throws if it does not.
    Set-UiLanguage -ProcessId (Get-AppProcessId) -Culture $c -SettingsWord $word
    Write-Host "  language now: Settings button reads '$word'" -ForegroundColor Green
    $out = Join-Path $PSScriptRoot "..\docs\store\screenshots\$c"
    & $engine -StoreFrame -Theme $Theme -OutDir $out -Surface $SURFACES
}
Write-Host "`nsweep complete." -ForegroundColor Cyan
