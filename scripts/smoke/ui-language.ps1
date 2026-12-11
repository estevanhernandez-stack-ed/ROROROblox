#Requires -Version 7.0
# Switching the app's language through its own picker, and proving the switch by reading words
# back off the window.
#
# One copy, dot-sourced by scripts/smoke-release.ps1 and scripts/sweep-languages.ps1, after
# scripts/smoke/uia-windows.ps1 (Initialize-UiaWindows loads the UI Automation assemblies).
#
# What is known about the picker, from sweep-languages.ps1 (measured on v1.27 and later):
#   - Its entries are native names (Français, Deutsch, Русский). They are literals in
#     UiCulture.Candidates, so they do not move with the language the app is showing.
#   - An entry's UI Automation name is the record's ToString(), not its display name:
#       "CultureOption { CultureName = pl, DisplayName = Polski }"
#     so an entry is matched on the DisplayName fragment, or on the bare name should that be fixed.
#   - The switch is live: no restart. A language saved in settings.json is applied at startup.
#
# Nothing here sends a key or moves the mouse.

# Culture -> the name the picker shows for it. The order is the order a sweep visits them.
$script:UiLanguageNames = [ordered]@{
    'en' = 'English'; 'de' = 'Deutsch'; 'es' = 'Español'; 'fr' = 'Français'; 'id' = 'Bahasa Indonesia'
    'pl' = 'Polski'; 'pt-BR' = 'Português (Brasil)'; 'tr' = 'Türkçe'; 'ru' = 'Русский'
}

# Three controls with stable ids, and the resource key each one's words come from. One is on the
# main window, one is a window title, one is a tab: three different ways a string reaches the screen.
$script:UiLanguageProbes = @(
    [pscustomobject]@{ Label = 'the Settings button'; Aid = 'ToolbarSettings'; Key = 'MainWindow_Settings' }
    [pscustomobject]@{ Label = 'the Settings window title'; Aid = 'ShellWindow'; Key = 'Shell_Title_Settings' }
    [pscustomobject]@{ Label = 'the Appearance tab'; Aid = 'NavAppearance'; Key = 'SettingsPage_Appearance' }
)

#region Pure parts

function Read-ResxStrings {
    # The values a culture's resx holds for these keys. 'en' is the neutral Strings.resx.
    param([string]$Folder, [string]$Culture, [string[]]$Keys)
    $file = if ($Culture -eq 'en') { 'Strings.resx' } else { "Strings.$Culture.resx" }
    $path = Join-Path $Folder $file
    if (-not (Test-Path -LiteralPath $path)) { throw "no resx for '$Culture' at $path" }
    [xml]$doc = Get-Content -LiteralPath $path -Raw -Encoding utf8
    $out = @{}
    foreach ($key in $Keys) {
        $nodes = @($doc.root.data | Where-Object { $_.name -ceq $key })
        if ($nodes.Count -ne 1) { throw "'$key' is in $file $($nodes.Count) times, expected once" }
        $out[$key] = [string]$nodes[0].value
    }
    return $out
}

function Compare-UiLanguageProbes {
    # What the window says against what the culture's resx says, letter for letter. Returns one
    # line per control that differs; none means every control matched.
    param($Probes, [hashtable]$Expected, [hashtable]$Seen)
    $out = New-Object System.Collections.Generic.List[string]
    foreach ($p in @($Probes)) {
        $want = [string]$Expected[$p.Key]
        if (-not $Seen.ContainsKey($p.Key) -or $null -eq $Seen[$p.Key]) { $out.Add("$($p.Label) was not found (expected '$want')"); continue }
        $got = [string]$Seen[$p.Key]
        if ($got -cne $want) { $out.Add("$($p.Label) reads '$got', expected '$want'") }
    }
    return $out.ToArray()
}

function Get-UiLanguageBlindSpots {
    # A control whose word is the same in a language as in English cannot tell that language from
    # a fallback to English. Returns one line per such control; the sweep proves nothing where
    # this is not empty.
    param($Probes, [hashtable]$ExpectedByCulture)
    $out = New-Object System.Collections.Generic.List[string]
    $english = $ExpectedByCulture['en']
    if (-not $english) { return @('no English words to compare against') }
    foreach ($culture in @($ExpectedByCulture.Keys | Sort-Object)) {
        if ($culture -eq 'en') { continue }
        foreach ($p in @($Probes)) {
            if ([string]$ExpectedByCulture[$culture][$p.Key] -ceq [string]$english[$p.Key]) {
                $out.Add("${culture}: $($p.Label) is '$($english[$p.Key])', the same as English")
            }
        }
    }
    return $out.ToArray()
}

function Get-UiLanguagesVerdict {
    # Results: one {Culture, Problems} per language visited through the picker. Restart: the same
    # shape for the language read back on the first frame after a restart, or $null if that never
    # ran. A pass needs every wanted culture exactly once, nothing wrong in any, no blind spot, and
    # a restart that came up in a language that is not English.
    param([string[]]$Wanted, $Results, $Restart, [string[]]$BlindSpots, [int]$ProbeCount, [string[]]$Trouble)
    $problems = New-Object System.Collections.Generic.List[string]
    foreach ($t in @($Trouble | Where-Object { $_ })) { $problems.Add($t) }
    foreach ($b in @($BlindSpots | Where-Object { $_ })) { $problems.Add("proves nothing: $b") }
    $seen = @(@($Results) | ForEach-Object { [string]$_.Culture })
    foreach ($w in @($Wanted)) {
        $n = @($seen | Where-Object { $_ -ceq $w }).Count
        if ($n -eq 0) { $problems.Add("${w}: not visited") }
        elseif ($n -gt 1) { $problems.Add("${w}: visited $n times") }
    }
    foreach ($s in $seen) { if (@($Wanted) -cnotcontains $s) { $problems.Add("${s}: visited but not wanted") } }
    foreach ($r in @($Results)) { foreach ($p in @($r.Problems | Where-Object { $_ })) { $problems.Add("$($r.Culture): $p") } }
    if ($ProbeCount -lt 1) { $problems.Add('no control was read') }
    if (-not $Restart) { $problems.Add('the restart never ran') }
    else {
        if ([string]$Restart.Culture -eq 'en') { $problems.Add('the restart was in English, which a start with no saved language also shows') }
        foreach ($p in @($Restart.Problems | Where-Object { $_ })) { $problems.Add("after a restart in $($Restart.Culture): $p") }
    }
    if ($problems.Count -gt 0) { return [pscustomobject]@{ Pass = $false; Detail = ($problems -join '; ') } }
    $total = @($Wanted).Count * $ProbeCount
    return [pscustomobject]@{ Pass = $true; Detail = "$(@($Wanted).Count) languages through the picker, $total of $total controls in their own words ($($seen -join ', ')); closed and started again, the first frame was in $($Restart.Culture): $ProbeCount of $ProbeCount" }
}

#endregion

#region The window

function Find-UiaById {
    # The first element with this automation id under any top-level element the process owns.
    param([int]$ProcessId, [string]$AutomationId)
    $AE = [System.Windows.Automation.AutomationElement]
    $byPid = New-Object System.Windows.Automation.PropertyCondition($AE::ProcessIdProperty, $ProcessId)
    $byId = New-Object System.Windows.Automation.PropertyCondition($AE::AutomationIdProperty, $AutomationId)
    foreach ($top in @($AE::RootElement.FindAll([System.Windows.Automation.TreeScope]::Children, $byPid))) {
        $hit = $top.FindFirst([System.Windows.Automation.TreeScope]::Subtree, $byId)
        if ($hit) { return $hit }
    }
    return $null
}

function Wait-UiaById {
    param([int]$ProcessId, [string]$AutomationId, [int]$TimeoutMs = 6000)
    $sw = [Diagnostics.Stopwatch]::StartNew()
    do {
        $hit = Find-UiaById -ProcessId $ProcessId -AutomationId $AutomationId
        if ($hit) { return $hit }
        Start-Sleep -Milliseconds 200
    } while ($sw.ElapsedMilliseconds -lt $TimeoutMs)
    return $null
}

function Open-UiLanguagePage {
    # Settings, then its Appearance tab, where the picker is. Leaves the Settings window open.
    param([int]$ProcessId)
    $settings = Wait-UiaById -ProcessId $ProcessId -AutomationId 'ToolbarSettings'
    if (-not $settings) { throw 'no Settings button on the main window' }
    $settings.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
    $nav = Wait-UiaById -ProcessId $ProcessId -AutomationId 'NavAppearance' -TimeoutMs 8000
    if (-not $nav) { throw 'the Settings window did not show an Appearance tab' }
    $nav.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
    if (-not (Wait-UiaById -ProcessId $ProcessId -AutomationId 'LanguagePicker')) { throw 'no language picker on the Appearance tab' }
}

function Select-UiLanguage {
    # Picks a language by the name the picker shows for it. The Appearance tab must be open.
    param([int]$ProcessId, [string]$Culture)
    $native = [string]$script:UiLanguageNames[$Culture]
    if (-not $native) { throw "no picker name is known for '$Culture'" }
    $picker = Wait-UiaById -ProcessId $ProcessId -AutomationId 'LanguagePicker'
    if (-not $picker) { throw 'no language picker on the Appearance tab' }
    $expand = $picker.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern)
    $expand.Expand()
    $isItem = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::ControlTypeProperty, [System.Windows.Automation.ControlType]::ListItem)
    $item = $null
    for ($i = 0; $i -lt 15 -and -not $item; $i++) {
        Start-Sleep -Milliseconds 200
        $item = @($picker.FindAll([System.Windows.Automation.TreeScope]::Subtree, $isItem)) | Where-Object {
            $name = [string]$_.Current.Name
            $name -ceq $native -or $name.Contains("DisplayName = $native }") -or $name.Contains("DisplayName = $native,")
        } | Select-Object -First 1
    }
    if (-not $item) {
        try { $expand.Collapse() } catch { }
        throw "the picker does not offer '$native'"
    }
    $item.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
    Start-Sleep -Milliseconds 300
    try { $expand.Collapse() } catch { }
}

function Read-UiLanguageProbes {
    # What each probed control says right now, by resource key. A control that is not there is $null.
    param([int]$ProcessId, $Probes)
    $seen = @{}
    foreach ($p in @($Probes)) {
        $el = Find-UiaById -ProcessId $ProcessId -AutomationId $p.Aid
        $seen[$p.Key] = if ($el) { try { [string]$el.Current.Name } catch { $null } } else { $null }
    }
    return $seen
}

function Wait-UiLanguageProbes {
    # A live switch repaints over a moment. Reads until every control matches or the time is up,
    # and returns what was wrong on the last read (nothing, when it matched).
    param([int]$ProcessId, $Probes, [hashtable]$Expected, [int]$TimeoutMs = 6000)
    $sw = [Diagnostics.Stopwatch]::StartNew()
    do {
        $problems = @(Compare-UiLanguageProbes -Probes $Probes -Expected $Expected -Seen (Read-UiLanguageProbes -ProcessId $ProcessId -Probes $Probes))
        if ($problems.Count -eq 0) { return @() }
        Start-Sleep -Milliseconds 250
    } while ($sw.ElapsedMilliseconds -lt $TimeoutMs)
    return $problems
}

function Set-UiLanguage {
    # The whole switch for a caller that wants one language and the main window back: open the
    # page, pick, prove it on the Settings button, close. $SettingsWord is that culture's word for
    # the button (Read-ResxStrings ... 'MainWindow_Settings').
    param([int]$ProcessId, [string]$Culture, [string]$SettingsWord)
    Open-UiLanguagePage -ProcessId $ProcessId
    try {
        Select-UiLanguage -ProcessId $ProcessId -Culture $Culture
        $probe = @($script:UiLanguageProbes | Where-Object { $_.Aid -eq 'ToolbarSettings' })
        $problems = @(Wait-UiLanguageProbes -ProcessId $ProcessId -Probes $probe -Expected @{ ($probe[0].Key) = $SettingsWord })
        if ($problems.Count -gt 0) { throw "after picking '$($script:UiLanguageNames[$Culture])': $($problems -join '; ')" }
    }
    finally { [void](Close-ExtraWindows -ProcessId $ProcessId) }
}

#endregion
