using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using ROROROblox.App.Localization;
using ROROROblox.App.Modals;
using ROROROblox.App.ViewModels;
using ROROROblox.Core;
using ROROROblox.Tests.Rendering;

namespace ROROROblox.Tests;

/// <summary>
/// The launch warning itself (launch-warning item 6): the four lines, which buttons each reason shows, which one
/// Enter presses, and what a recovery button does while it runs and after it fails. Real windows, shown
/// off-screen on the shared render host; the recoveries are fakes, so nothing touches the singleton or Roblox.
/// </summary>
public class OneWindowLaunchWindowTests
{
    private static readonly string[] ButtonNames =
        ["TurnOnButton", "CloseRobloxButton", "RetryButton", "LaunchAnywayButton", "CancelButton"];

    private sealed class Fakes
    {
        public Func<Task<bool>> CloseRoblox = () => Task.FromResult(false);
        public Func<Task<bool>> Retry = () => Task.FromResult(false);
        public Func<Task<bool>> TurnOn = () => Task.FromResult(false);
        public NameHolder Holder = NameHolder.None;

        public OneWindowRecovery Recovery => new(
            () => CloseRoblox(), () => Retry(), () => TurnOn(), () => Holder);
    }

    private static OneWindowAsk One(OneWindowReason reason) => new(reason, ["Alt"], 1);

    /// <summary>Shows the window modally off-screen, runs <paramref name="script"/> once it has rendered, closes
    /// it if the script left it open, and returns what the script threw as the test's failure.</summary>
    private static OneWindowOutcome Show(OneWindowAsk ask, Fakes fakes, Action<OneWindowLaunchWindow> script) =>
        WindowRenderHost.Run(() =>
        {
            var w = new OneWindowLaunchWindow(ask, fakes.Recovery)
            {
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = -10000,
                Top = -10000,
                ShowActivated = false,
            };
            Exception? failure = null;
            w.ContentRendered += (_, _) => _ = w.Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
            {
                try { script(w); }
                catch (Exception ex) { failure = ex; }
                finally { if (w.IsVisible) w.Close(); }
            }));
            w.ShowDialog();
            if (failure is not null)
            {
                throw new InvalidOperationException(failure.Message, failure);
            }

            return w.Outcome;
        }, "one-window warning");

    private static Button Named(Window w, string name) => (Button)w.FindName(name);

    private static string Text(Window w, string name) => ((TextBlock)w.FindName(name)).Text;

    private static void Click(Window w, string name)
    {
        var button = Named(w, name);
        Assert.True(button.IsVisible && button.IsEnabled, $"{name} is not clickable");
        button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
    }

    private static string[] Visible(Window w) => [.. ButtonNames.Where(n => Named(w, n).Visibility == Visibility.Visible)];

    private static string[] Defaults(Window w) => [.. ButtonNames.Where(n => Named(w, n).IsDefault)];

    private static void AssertHeldButtons(Window w)
    {
        Assert.Equal(["CloseRobloxButton", "RetryButton", "LaunchAnywayButton", "CancelButton"], Visible(w));
        Assert.Equal(["RetryButton"], Defaults(w));
        Assert.True(Named(w, "CancelButton").IsCancel);
    }

    [WindowRenderFact]
    public void RobloxHoldingTheLock_ShowsTheFourLines_AndRetryIsTheDefault()
        => Show(One(OneWindowReason.RobloxHoldsLock), new Fakes(), w =>
        {
            Assert.Equal(Loc.Get("OneWindow_Title"), Text(w, "TitleText"));
            Assert.Equal(Loc.Get("OneWindow_Reason_RobloxHoldsLock"), Text(w, "ReasonText"));
            Assert.Equal(Loc.Format("OneWindow_Account", "Alt"), Text(w, "AccountText"));
            Assert.Equal(Loc.Get("OneWindow_AnywayMeans"), Text(w, "ConsequenceText"));
            Assert.Equal(Visibility.Collapsed, ((TextBlock)w.FindName("StatusLine")).Visibility);
            AssertHeldButtons(w);
            foreach (var name in ButtonNames)
            {
                Assert.Equal((string)Named(w, name).Content, AutomationProperties.GetName(Named(w, name)));
            }
        });

    [WindowRenderFact]
    public void ALostLock_ShowsItsReason_AndTheSameButtons()
        => Show(One(OneWindowReason.LockLost), new Fakes(), w =>
        {
            Assert.Equal(Loc.Get("OneWindow_Reason_LockLost"), Text(w, "ReasonText"));
            AssertHeldButtons(w);
        });

    [WindowRenderFact]
    public void TurnedOff_OffersTurnItOn_AndCancelIsTheDefault()
        => Show(One(OneWindowReason.TurnedOff), new Fakes(), w =>
        {
            Assert.Equal(Loc.Get("OneWindow_Reason_TurnedOff"), Text(w, "ReasonText"));
            Assert.Equal(["TurnOnButton", "LaunchAnywayButton", "CancelButton"], Visible(w));
            Assert.Equal(["CancelButton"], Defaults(w));
            Assert.True(Named(w, "CancelButton").IsCancel);
        });

    [WindowRenderFact]
    public void ABatch_SaysHowMany_AndThatOnlyTheFirstOpens()
        => Show(new OneWindowAsk(OneWindowReason.RobloxHoldsLock, ["First", "Second", "Third"], 3), new Fakes(), w =>
        {
            Assert.Equal(Loc.Format("OneWindow_Batch", 3), Text(w, "AccountText"));
            Assert.Equal(Loc.Format("OneWindow_AnywayMeansBatch", "First"), Text(w, "ConsequenceText"));
        });

    [WindowRenderFact]
    public void LaunchAnyway_And_Cancel_And_TheCloseButton_GiveTheirOutcomes()
    {
        Assert.Equal(OneWindowOutcome.LaunchAnyway,
            Show(One(OneWindowReason.RobloxHoldsLock), new Fakes(), w => Click(w, "LaunchAnywayButton")));
        Assert.Equal(OneWindowOutcome.Cancel,
            Show(One(OneWindowReason.RobloxHoldsLock), new Fakes(), w => Click(w, "CancelButton")));
        Assert.Equal(OneWindowOutcome.Cancel,
            Show(One(OneWindowReason.RobloxHoldsLock), new Fakes(), w => w.Close()));
    }

    [WindowRenderTheory]
    [InlineData("RetryButton", OneWindowReason.RobloxHoldsLock)]
    [InlineData("CloseRobloxButton", OneWindowReason.RobloxHoldsLock)]
    [InlineData("TurnOnButton", OneWindowReason.TurnedOff)]
    public void ARecoveryThatWorks_ClosesTheWindow_AsRecovered(string button, OneWindowReason reason)
    {
        var fakes = new Fakes
        {
            Retry = () => Task.FromResult(true),
            CloseRoblox = () => Task.FromResult(true),
            TurnOn = () => Task.FromResult(true),
        };

        var outcome = Show(One(reason), fakes, w =>
        {
            Click(w, button);
            Assert.False(w.IsVisible);
        });

        Assert.Equal(OneWindowOutcome.Recovered, outcome);
    }

    [WindowRenderTheory]
    [InlineData("RetryButton")]
    [InlineData("CloseRobloxButton")]
    public void ARecoveryThatFails_DisablesEveryButtonWhileItRuns_ThenStaysOpenAndSaysSo(string button)
    {
        var pending = new TaskCompletionSource<bool>();
        var fakes = new Fakes { Retry = () => pending.Task, CloseRoblox = () => pending.Task };

        var outcome = Show(One(OneWindowReason.RobloxHoldsLock), fakes, w =>
        {
            Click(w, button);
            Assert.All(ButtonNames, n => Assert.False(Named(w, n).IsEnabled, $"{n} stayed enabled"));

            pending.SetResult(false);
            WindowRenderHost.DrainQueue();

            Assert.True(w.IsVisible);
            Assert.All(ButtonNames, n => Assert.True(Named(w, n).IsEnabled, $"{n} stayed disabled"));
            var line = (TextBlock)w.FindName("StatusLine");
            Assert.Equal(Visibility.Visible, line.Visibility);
            Assert.Equal(Loc.Get("OneWindow_StillHeld"), line.Text);
            AssertHeldButtons(w);
        });

        Assert.Equal(OneWindowOutcome.Cancel, outcome);
    }

    [WindowRenderFact]
    public void TurnItOn_WhenRobloxTookTheName_SwitchesToTheRobloxWordingAndButtons()
    {
        var fakes = new Fakes();
        fakes.TurnOn = () => { fakes.Holder = NameHolder.Roblox; return Task.FromResult(false); };

        Show(One(OneWindowReason.TurnedOff), fakes, w =>
        {
            Click(w, "TurnOnButton");

            Assert.True(w.IsVisible);
            Assert.Equal(Loc.Get("OneWindow_Reason_RobloxHoldsLock"), Text(w, "ReasonText"));
            Assert.Equal(Loc.Get("OneWindow_TurnOnFailed"), Text(w, "StatusLine"));
            AssertHeldButtons(w);
        });
    }

    [WindowRenderFact]
    public void TurnItOn_ThatFailsWithNobodyHoldingTheName_KeepsItsWording()
        => Show(One(OneWindowReason.TurnedOff), new Fakes(), w =>
        {
            Click(w, "TurnOnButton");

            Assert.True(w.IsVisible);
            Assert.Equal(Loc.Get("OneWindow_Reason_TurnedOff"), Text(w, "ReasonText"));
            Assert.Equal(Loc.Get("OneWindow_TurnOnFailed"), Text(w, "StatusLine"));
            Assert.Equal(["CancelButton"], Defaults(w));
        });

    [WindowRenderFact]
    public void ARecoveryThatFinishesAfterTheWindowWasClosed_ChangesNothing()
    {
        var pending = new TaskCompletionSource<bool>();
        var fakes = new Fakes { Retry = () => pending.Task };

        var outcome = Show(One(OneWindowReason.RobloxHoldsLock), fakes, w =>
        {
            Click(w, "RetryButton");
            w.Close();
            pending.SetResult(true);
            WindowRenderHost.DrainQueue(); // a DialogResult set on a closed window would throw on this pump
        });

        Assert.Equal(OneWindowOutcome.Cancel, outcome);
    }

    [WindowRenderTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheOwner_IsTheMainWindowWhenItIsShowing_OtherwiseTheWarningStandsAloneOnTop(bool mainShowing)
        => WindowRenderHost.Run(() =>
        {
            // An explicit style: the app's implicit Window style cannot be applied to a bare Window being shown.
            var main = new Window { Style = new Style(typeof(Window)), Left = -10000, Top = -10000, Width = 100, Height = 100, ShowActivated = false, ShowInTaskbar = false };
            try
            {
                main.Show();
                if (!mainShowing)
                {
                    main.Hide(); // the tray-resident app, X-closed
                }

                var w = new OneWindowLaunchWindow(One(OneWindowReason.RobloxHoldsLock), new Fakes().Recovery);
                OneWindowLaunchWindow.Place(w, main);

                Assert.Equal(mainShowing ? main : null, w.Owner);
                Assert.Equal(!mainShowing, w.Topmost);
                Assert.Equal(mainShowing ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen, w.WindowStartupLocation);
                Assert.Equal(mainShowing, main.IsVisible);
                w.Close();
                return true;
            }
            finally { main.Close(); }
        }, "one-window warning owner");

    [WindowRenderFact]
    public void APostedClose_IsReportedAsFromOutside_AndIsACancel()
        => WindowRenderHost.Run(() =>
        {
            var w = new OneWindowLaunchWindow(One(OneWindowReason.RobloxHoldsLock), new Fakes().Recovery)
            {
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = -10000,
                Top = -10000,
                ShowActivated = false,
            };
            w.ContentRendered += (_, _) =>
                _ = PostMessage(new System.Windows.Interop.WindowInteropHelper(w).Handle, 0x0010, IntPtr.Zero, IntPtr.Zero);
            var guard = new DispatcherTimer { Interval = TestWaits.Liveness };
            guard.Tick += (_, _) => { guard.Stop(); w.Close(); };
            guard.Start();
            try { w.ShowDialog(); }
            finally { guard.Stop(); }

            Assert.True(w.ClosedFromOutside);
            Assert.Equal(OneWindowOutcome.Cancel, w.Outcome);
            return true;
        }, "one-window warning posted close");

    [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "PostMessageW")]
    private static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
}
