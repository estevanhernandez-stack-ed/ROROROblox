# A plain window that answers for a few seconds and then stops pumping messages for a while.
# It is a probe for one question: does a title write from another process wait on a window
# that is not answering? It is not named for, and has nothing to do with, any Roblox client.
param(
    [Parameter(Mandatory)] [string] $HandleFile,
    [int] $AnswerSeconds = 4,
    [int] $FrozenSeconds = 40
)
Add-Type -AssemblyName System.Windows.Forms
$form = New-Object System.Windows.Forms.Form
$form.Text = 'hang-probe-window'
$form.Width = 420
$form.Height = 160
$timer = New-Object System.Windows.Forms.Timer
$timer.Interval = $AnswerSeconds * 1000
$timer.Add_Tick({
    $timer.Stop()
    [System.Threading.Thread]::Sleep($FrozenSeconds * 1000)   # the UI thread stops pumping here
    $form.Close()
})
$form.Add_Shown({
    Set-Content -LiteralPath $HandleFile -Value ("{0} {1}" -f $form.Handle.ToInt64(), $PID) -Encoding ascii
    $timer.Start()
})
[System.Windows.Forms.Application]::Run($form)
