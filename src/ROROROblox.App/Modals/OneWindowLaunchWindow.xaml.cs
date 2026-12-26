using System;
using System.ComponentModel;
using System.Threading.Tasks;
using System.Windows;
using ROROROblox.App.AppLifecycle;
using ROROROblox.App.Localization;
using ROROROblox.App.ViewModels;
using ROROROblox.Core;

namespace ROROROblox.App.Modals;

/// <summary>
/// The launch warning: only one Roblox window can open, and a person has clicked a launch. Close Roblox for me,
/// Retry and Turn it on try to take the lock back while the window stays open (they close it as
/// <see cref="OneWindowOutcome.Recovered"/> when it worked); Launch anyway and Cancel answer at once. Anything
/// but a deliberate pick, including closing the window, is <see cref="OneWindowOutcome.Cancel"/>.
/// </summary>
internal partial class OneWindowLaunchWindow : Window
{
    private readonly OneWindowRecovery _recovery;
    private ExternalCloseWatcher? _externalClose;
    private bool _closed;

    public OneWindowOutcome Outcome { get; private set; } = OneWindowOutcome.Cancel;

    /// <summary>True when another process asked for this window to close (see <see cref="ExternalCloseWatcher"/>):
    /// a request to quit, not an answer.</summary>
    public bool ClosedFromOutside { get; private set; }

    public OneWindowLaunchWindow(OneWindowAsk ask, OneWindowRecovery recovery)
    {
        _recovery = recovery;
        InitializeComponent();

        var batch = ask.RequestedCount > 1;
        AccountText.Text = batch
            ? Loc.Format("OneWindow_Batch", ask.RequestedCount)
            : Loc.Format("OneWindow_Account", ask.AccountNames[0]);
        ConsequenceText.Text = batch
            ? Loc.Format("OneWindow_AnywayMeansBatch", ask.AccountNames[0])
            : Loc.Get("OneWindow_AnywayMeans");
        ShowReason(ask.Reason);
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _externalClose ??= new ExternalCloseWatcher(this);
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        // Asked on every attempt so the note is cleared by the close it belongs to.
        if (_externalClose?.TryConsume() ?? false)
        {
            ClosedFromOutside = true;
        }

        base.OnClosing(e);
    }

    protected override void OnClosed(EventArgs e)
    {
        _closed = true;
        base.OnClosed(e);
    }

    /// <summary>The reason line, the buttons that go with it, and the one Enter presses.</summary>
    private void ShowReason(OneWindowReason reason)
    {
        ReasonText.Text = Loc.Get(reason switch
        {
            OneWindowReason.TurnedOff => "OneWindow_Reason_TurnedOff",
            OneWindowReason.LockLost => "OneWindow_Reason_LockLost",
            _ => "OneWindow_Reason_RobloxHoldsLock",
        });

        var turnedOff = reason == OneWindowReason.TurnedOff;
        TurnOnButton.Visibility = turnedOff ? Visibility.Visible : Visibility.Collapsed;
        CloseRobloxButton.Visibility = turnedOff ? Visibility.Collapsed : Visibility.Visible;
        RetryButton.Visibility = turnedOff ? Visibility.Collapsed : Visibility.Visible;
        RetryButton.IsDefault = !turnedOff;
        CancelButton.IsDefault = turnedOff;
    }

    private async void OnCloseRobloxClick(object sender, RoutedEventArgs e)
        => await TryRecoverAsync(_recovery.CloseRobloxAndRecover, "OneWindow_StillHeld");

    private async void OnRetryClick(object sender, RoutedEventArgs e)
        => await TryRecoverAsync(_recovery.Retry, "OneWindow_StillHeld");

    private async void OnTurnOnClick(object sender, RoutedEventArgs e)
    {
        if (!await TryRecoverAsync(_recovery.TurnOn, "OneWindow_TurnOnFailed")
            && _recovery.HolderNow() == NameHolder.Roblox)
        {
            ShowReason(OneWindowReason.RobloxHoldsLock);
        }
    }

    /// <returns>False only when the recovery failed with the window still open.</returns>
    private async Task<bool> TryRecoverAsync(Func<Task<bool>> recover, string failedKey)
    {
        // A second press mid-recovery would race the first.
        ActionButtons.IsEnabled = false;
        StatusLine.Visibility = Visibility.Collapsed;
        try
        {
            var recovered = await recover();
            if (_closed)
            {
                return true; // closed while it ran: that was a Cancel, and it stands
            }

            if (recovered)
            {
                Finish(OneWindowOutcome.Recovered);
                return true;
            }

            StatusLine.Text = Loc.Get(failedKey);
            StatusLine.Visibility = Visibility.Visible;
            return false;
        }
        finally
        {
            ActionButtons.IsEnabled = true;
        }
    }

    private void OnLaunchAnywayClick(object sender, RoutedEventArgs e) => Finish(OneWindowOutcome.LaunchAnyway);

    private void OnCancelClick(object sender, RoutedEventArgs e) => Finish(OneWindowOutcome.Cancel);

    private void Finish(OneWindowOutcome outcome)
    {
        Outcome = outcome;
        Close();
    }

    /// <summary>
    /// Parented to the main window when it is showing. When it is hidden (a Discord join while RoRoRo sits in
    /// the tray) or minimised, the warning stands alone, centred and on top, and the main window is not brought
    /// forward to ask one question.
    /// </summary>
    internal static void Place(Window dialog, Window? main)
    {
        if (main is { IsLoaded: true, IsVisible: true } && main.WindowState != WindowState.Minimized)
        {
            dialog.Owner = main;
            return;
        }

        dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        dialog.Topmost = true;
    }

    /// <summary>
    /// Show the warning and return the answer. An outside close is a Cancel here: the caller starts nothing,
    /// and <see cref="ThreadCloseWatcher"/> quits the app for it.
    /// </summary>
    internal static OneWindowOutcome Ask(OneWindowAsk ask, OneWindowRecovery recovery)
    {
        var dialog = new OneWindowLaunchWindow(ask, recovery);
        Place(dialog, Application.Current?.MainWindow);
        dialog.ShowDialog();
        return dialog.ClosedFromOutside ? OneWindowOutcome.Cancel : dialog.Outcome;
    }
}
