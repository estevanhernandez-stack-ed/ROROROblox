using ROROROblox.App.Localization;
using ROROROblox.App.Notices;
using ROROROblox.App.ViewModels;
using ROROROblox.Core;
using ROROROblox.Core.Diagnostics;

namespace ROROROblox.Tests;

/// <summary>
/// The reset button on the Roblox line (1.43.1, item 2): its label, its one click, its guards and what the
/// relaunch's own sign-in check makes of it. Processes, the reset and the log read are fakes; nothing sleeps,
/// nothing is launched, no Roblox process is touched.
/// </summary>
public class SignInResetViewModelTests
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);

    private sealed class InlineUi : IUiDispatcher
    {
        public void Invoke(Action action) => action();
    }

    internal sealed class ListProbe : IRobloxRunningProbe
    {
        public List<RobloxProcessInfo> Players { get; } = [];
        public IReadOnlyList<int> GetRunningPlayerPids() => Players.Select(p => p.Pid).ToList();
        public int Reads;
        public Action<int>? OnRead;
        public IReadOnlyList<RobloxProcessInfo> GetRunningPlayers()
        {
            var snapshot = Players.ToList();
            OnRead?.Invoke(Interlocked.Increment(ref Reads));
            return snapshot;
        }
    }

    /// <summary>A tray that keeps every balloon it was asked to show: title, body and the account a click would focus.</summary>
    internal sealed class RecordingTray : ITrayService
    {
        public List<(string Title, string Body, Guid? Account)> Toasts { get; } = [];
        public void ShowToast(string title, string message, Guid? accountId = null)
        {
            lock (Toasts)
            {
                Toasts.Add((title, message, accountId));
            }
        }

        public void Show() { }
        public void UpdateStatus(MultiInstanceState state) { }
        public void SetMemoryWarning(bool active) { }
        public void Dispose() { }
        public event EventHandler<MultiInstanceState>? StatusChanged;
        public void RaiseStatus(MultiInstanceState state) => StatusChanged?.Invoke(this, state);
        public event EventHandler? RequestOpenMainWindow { add { } remove { } }
        public event EventHandler? RequestToggleMutex { add { } remove { } }
        public event EventHandler? RequestStopAllInstances { add { } remove { } }
        public event EventHandler? RequestUpdateRoblox { add { } remove { } }
        public event EventHandler? RequestQuit { add { } remove { } }
        public event EventHandler? RequestOpenDiagnostics { add { } remove { } }
        public event EventHandler? RequestOpenLogs { add { } remove { } }
        public event EventHandler? RequestOpenPreferences { add { } remove { } }
        public event EventHandler? RequestOpenHistory { add { } remove { } }
        public event EventHandler? RequestOpenPlugins { add { } remove { } }
        public event EventHandler? RequestActivateMain { add { } remove { } }
        public event EventHandler<Guid>? RequestFocusAccount { add { } remove { } }
    }

    internal sealed class Rig
    {
        public required MainViewModel Vm;
        public required RecordingTray Tray;
        public required MainViewModelTests.RecordingSuccessLauncher Launcher;
        public required MainViewModelTests.FakeRobloxProcessTracker Tracker;
        public required AccountSummary Alt;
        public required AccountSummary Other;
        public required string StorePath;
        public required ListProbe Probe;
        public required MainViewModelTests.FakeAppSettings Settings;
        public int Resets;
        /// <summary>Calls of the reset that leaves games open: account, the refused pid, and whether it was asked to end the tracked client.</summary>
        public List<(Guid Account, int Pid, bool EndTracked)> GentleResets { get; } = [];
        public SignInResetResult GentleResult = SignInResetResult.Reset;
        public int CloseAllExpected;
        public SignInResetResult ResetResult = SignInResetResult.Reset;
        public TaskCompletionSource? ResetGate;
        public bool Refused = true;

        public async Task WaitForAsync(Func<bool> condition)
        {
            var deadline = DateTime.UtcNow + Limit;
            while (!condition())
            {
                Assert.True(DateTime.UtcNow < deadline, "timed out waiting for the view model");
                await Task.Delay(5);
            }
        }

        /// <summary>The account's launch, then its client attaching, then the check reading a refused log.</summary>
        public async Task RefuseALaunchAsync(LaunchTarget target, int pid = 100)
        {
            await Vm.LaunchAccountForPluginAsync(Alt, target).WaitAsync(Limit);
            Tracker.RaiseAttached(new RobloxProcessEventArgs(Alt.Id, pid));
            await Vm.SignInCheckTask!.WaitAsync(Limit);
        }

        public async Task AttachAndCheckAsync(Guid id, int pid)
        {
            Tracker.RaiseAttached(new RobloxProcessEventArgs(id, pid));
            await Vm.SignInCheckTask!.WaitAsync(Limit);
        }
    }

    internal static async Task<Rig> BuildAsync(bool autoReset = false, ToggleStreamerIdentity? streamer = null, IRobloxUpdater? updater = null)
    {
        var launcher = new MainViewModelTests.RecordingSuccessLauncher();
        var probe = new ListProbe();
        var settings = new MainViewModelTests.FakeAppSettings { AutoResetRobloxSignIn = autoReset };
        var tray = new RecordingTray();
        var (vm, store, tracker, path) = MainViewModelTests.Build(launcher, tray: tray, uiDispatcher: new InlineUi(), runningProbe: probe, settings: settings, streamerIdentity: streamer, robloxUpdater: updater);
        var alt = new AccountSummary(await store.AddAsync("Alt", "", "c")) { RobloxUserId = 2 };
        var other = new AccountSummary(await store.AddAsync("Bob", "", "c")) { RobloxUserId = 3 };
        vm.Accounts.Add(alt);
        vm.Accounts.Add(other);
        // Multi-instance on, as in a normal session: these rigs open game windows, and with the lock not
        // held a second window would be its own subject (OneWindowLaunchTests).
        tray.RaiseStatus(MultiInstanceState.On);
        if (streamer is not null) { alt.AttachIdentityProvider(streamer); other.AttachIdentityProvider(streamer); }
        var rig = new Rig { Vm = vm, Tray = tray, Launcher = launcher, Tracker = tracker, Alt = alt, Other = other, StorePath = path, Probe = probe, Settings = settings };
        vm.SignInCheckDelay = _ => Task.CompletedTask;
        vm.SignInResetRelaunchDelay = _ => new TaskCompletionSource().Task;
        vm.RefusedSignInLogCheck = (_, _) => (rig.Refused, rig.Refused ? 53 : null);
        vm.ExpectCloseForAllObserved = () => rig.CloseAllExpected++;
        vm.SignInGentleResetRun = (account, pid, endTracked) =>
        {
            lock (rig.GentleResets)
            {
                rig.GentleResets.Add((account, pid, endTracked));
            }

            return Task.FromResult(rig.GentleResult);
        };
        vm.SignInResetRun = async () =>
        {
            Interlocked.Increment(ref rig.Resets);
            if (rig.ResetGate is { } gate)
            {
                await gate.Task;
            }

            return rig.ResetResult;
        };
        return rig;
    }

    internal static void Cleanup(Rig rig)
    {
        rig.Vm.StopPeriodicRefresh();
        try { if (File.Exists(rig.StorePath)) File.Delete(rig.StorePath); } catch (IOException) { }
    }

    private static RobloxProcessInfo Windowed(int pid) => new(pid, HasWindow: true);

    private static RobloxProcessInfo Windowless(int pid) => new(pid, HasWindow: false);

    // --- the label ---

    [Fact]
    public async Task TheCount_IsOfWindowedClients_ExcludingTheRefusedOne_AndWindowlessOnes_AndTheLabelNamesThemOnlyOnceTheGentleResetIsSpent()
    {
        var rig = await BuildAsync();
        try
        {
            rig.Probe.Players.AddRange([Windowed(100), Windowed(200), Windowed(300), Windowless(400)]);

            await rig.RefuseALaunchAsync(new LaunchTarget.Place(5), pid: 100);

            Assert.Equal(SignInLineState.Refused, rig.Vm.SignInState);
            Assert.True(rig.Vm.RobloxLine.Top!.ShowResetSignIn);
            Assert.Equal(2, rig.Vm.SignInOpenGames);
            // The first click closes none of them, so the button does not speak of closing.
            Assert.Equal(Loc.Get("RobloxLine_SignInResetAction"), rig.Vm.RobloxLine.Top.ResetSignInLabel);

            await rig.Vm.ResetSignInAsync(); // the gentle reset
            rig.Probe.Players.RemoveAll(p => p.Pid == 100);
            rig.Probe.Players.Add(Windowed(6000));
            await rig.AttachAndCheckAsync(rig.Alt.Id, 6000); // refused again

            Assert.Equal(2, rig.Vm.SignInOpenGames);
            Assert.Equal(Loc.Plural("RobloxLine_SignInResetAction_Close", 2), rig.Vm.RobloxLine.Top!.ResetSignInLabel);
        }
        finally { Cleanup(rig); }
    }

    [Fact]
    public async Task TheLabel_ForNoGamesOpen_IsThePlainResetWords()
    {
        var rig = await BuildAsync();
        try
        {
            rig.Probe.Players.AddRange([Windowed(100), Windowless(400)]); // the refused client's own, and a tray client

            await rig.RefuseALaunchAsync(new LaunchTarget.Place(5), pid: 100);

            Assert.Equal(0, rig.Vm.SignInOpenGames);
            Assert.Equal(Loc.Get("RobloxLine_SignInResetAction"), rig.Vm.RobloxLine.Top!.ResetSignInLabel);
        }
        finally { Cleanup(rig); }
    }

    [Fact]
    public async Task TheLabel_ForOneGame_UsesTheSingularForm_AndFollowsEveryAttachAndExit()
    {
        var rig = await BuildAsync();
        try
        {
            rig.Probe.Players.AddRange([Windowed(100), Windowed(900)]);
            await rig.RefuseALaunchAsync(new LaunchTarget.Place(5), pid: 100);
            Assert.Equal(Loc.Get("RobloxLine_SignInResetAction"), rig.Vm.RobloxLine.Top!.ResetSignInLabel);

            // The gentle reset is used and the refusal comes back; the one game that was open closes.
            await rig.Vm.ResetSignInAsync();
            rig.Probe.Players.Clear();
            rig.Probe.Players.Add(Windowed(6000));
            await rig.AttachAndCheckAsync(rig.Alt.Id, 6000);
            Assert.True(rig.Vm.SignInGentleSpent);
            Assert.Equal(Loc.Get("RobloxLine_SignInResetAction"), rig.Vm.RobloxLine.Top!.ResetSignInLabel);

            // Another game opens, and RoRoRo sees a client attach (its own sign-in read is still waiting).
            rig.Vm.SignInCheckDelay = _ => new TaskCompletionSource().Task;
            rig.Probe.Players.Add(Windowed(200));
            rig.Tracker.RaiseAttached(new RobloxProcessEventArgs(rig.Other.Id, 200));
            await rig.Vm.SignInOpenGamesTask!.WaitAsync(Limit);
            Assert.Equal(Loc.Plural("RobloxLine_SignInResetAction_Close", 1), rig.Vm.RobloxLine.Top!.ResetSignInLabel);

            // It closes again.
            rig.Probe.Players.RemoveAll(p => p.Pid == 200);
            rig.Tracker.RaiseExited(new RobloxProcessEventArgs(rig.Other.Id, 200) { ExitCode = 0, Uptime = TimeSpan.FromMinutes(5) });
            await rig.Vm.SignInOpenGamesTask!.WaitAsync(Limit);
            Assert.Equal(Loc.Get("RobloxLine_SignInResetAction"), rig.Vm.RobloxLine.Top!.ResetSignInLabel);
        }
        finally { Cleanup(rig); }
    }

    [Fact]
    public async Task TheButton_ShowsOnlyForRefused_ClientsStillRunning_AndFileBusy()
    {
        var rig = await BuildAsync();
        try
        {
            Assert.Null(rig.Vm.RobloxLine.Top);

            await rig.RefuseALaunchAsync(new LaunchTarget.Place(5));
            Assert.True(rig.Vm.RobloxLine.Top!.ShowResetSignIn);

            rig.ResetResult = SignInResetResult.ClientsStillRunning;
            await rig.Vm.ResetSignInAsync();
            Assert.Equal(SignInLineState.ClientsStillRunning, rig.Vm.SignInState);
            Assert.True(rig.Vm.RobloxLine.Top!.ShowResetSignIn);

            rig.ResetResult = SignInResetResult.RenameFailed;
            await rig.Vm.ResetSignInAsync();
            Assert.Equal(SignInLineState.FileBusy, rig.Vm.SignInState);
            Assert.True(rig.Vm.RobloxLine.Top!.ShowResetSignIn);
            Assert.Equal(2, rig.Resets);
            Assert.Single(rig.Launcher.Launches); // neither "nothing was reset" outcome launched again
        }
        finally { Cleanup(rig); }
    }

    // --- the click ---

    [Fact]
    public async Task OneClick_IsExactlyOneReset_AndExactlyOneLaunch_WithTheOriginalTarget()
    {
        var rig = await BuildAsync();
        try
        {
            var target = new LaunchTarget.Place(8888);
            await rig.RefuseALaunchAsync(target);
            Assert.Equal(target, Assert.Single(rig.Launcher.Launches));

            await rig.Vm.ResetSignInAsync();

            Assert.Equal(1, rig.Resets);
            Assert.Equal(2, rig.Launcher.Launches.Count);
            Assert.Equal(target, rig.Launcher.Launches[1]);
            Assert.Equal(SignInLineState.Resetting, rig.Vm.SignInState);
            Assert.Equal(Loc.Get("RobloxLine_SignInResetting"), rig.Vm.RobloxLine.Top!.Text);
            Assert.False(rig.Vm.RobloxLine.Top.ShowResetSignIn);
        }
        finally { Cleanup(rig); }
    }

    [Fact]
    public async Task ASecondClick_WhileResetting_DoesNothing()
    {
        var rig = await BuildAsync();
        try
        {
            await rig.RefuseALaunchAsync(new LaunchTarget.Place(5));
            rig.ResetGate = new TaskCompletionSource();

            var first = rig.Vm.ResetSignInAsync();
            await rig.WaitForAsync(() => rig.Vm.SignInState == SignInLineState.Resetting && rig.Resets == 1);

            await rig.Vm.ResetSignInAsync(); // the second click
            rig.Vm.ResetSignInCommand.Execute(null); // and by the command the button is bound to

            rig.ResetGate.SetResult();
            await first.WaitAsync(Limit);
            await rig.Vm.ResetSignInAsync(); // a third, after the first finished: the state is still Resetting

            Assert.Equal(1, rig.Resets);
            Assert.Equal(2, rig.Launcher.Launches.Count);
        }
        finally { Cleanup(rig); }
    }

    [Fact]
    public async Task AClick_ThatWouldCloseMoreGamesThanTheLabelShowed_ResetsNothing_AndRefreshesTheLabel()
    {
        var rig = await BuildAsync();
        try
        {
            // The gentle reset is spent, with nothing else open when the refusal came back: the label is the plain one.
            rig.Probe.Players.AddRange([Windowed(100), Windowed(900)]);
            await rig.RefuseALaunchAsync(new LaunchTarget.Place(5), pid: 100);
            await rig.Vm.ResetSignInAsync();
            rig.Probe.Players.Clear();
            await rig.AttachAndCheckAsync(rig.Alt.Id, 6000);
            Assert.Equal(Loc.Get("RobloxLine_SignInResetAction"), rig.Vm.RobloxLine.Top!.ResetSignInLabel);
            var launchesBefore = rig.Launcher.Launches.Count;

            rig.Probe.Players.AddRange([Windowed(200), Windowed(300)]); // two games open since

            await rig.Vm.ResetSignInAsync();

            Assert.Equal(0, rig.Resets);
            Assert.Single(rig.GentleResets);
            Assert.Equal(launchesBefore, rig.Launcher.Launches.Count);
            Assert.Equal(SignInLineState.Refused, rig.Vm.SignInState);
            Assert.Equal(Loc.Plural("RobloxLine_SignInResetAction_Close", 2), rig.Vm.RobloxLine.Top!.ResetSignInLabel);

            // The label now says what the click will do, so the next click is the consent.
            await rig.Vm.ResetSignInAsync();
            Assert.Equal(1, rig.Resets);
        }
        finally { Cleanup(rig); }
    }

    [Fact]
    public async Task AClick_WhenFewerGamesAreOpenThanTheLabelShowed_StillResets()
    {
        var rig = await BuildAsync();
        try
        {
            rig.Probe.Players.AddRange([Windowed(200), Windowed(300)]);
            await rig.RefuseALaunchAsync(new LaunchTarget.Place(5));
            Assert.Equal(2, rig.Vm.SignInOpenGames);

            rig.Probe.Players.Clear(); // the user closed them first

            await rig.Vm.ResetSignInAsync();

            Assert.Equal(1, rig.Resets);
        }
        finally { Cleanup(rig); }
    }

    [Fact]
    public async Task ARelaunchWhoseCheckFindsNoRefusal_GivesTheInfoNotice_NamingTheAccount()
    {
        var rig = await BuildAsync();
        try
        {
            await rig.RefuseALaunchAsync(new LaunchTarget.Place(5));
            await rig.Vm.ResetSignInAsync();

            rig.Refused = false;
            await rig.AttachAndCheckAsync(rig.Alt.Id, 6000);

            Assert.Equal(SignInLineState.Reset, rig.Vm.SignInState);
            Assert.Equal(Loc.Format("RobloxLine_SignInReset", "Alt"), rig.Vm.RobloxLine.Top!.Text);
            Assert.Equal(RobloxNoticeTone.Info, rig.Vm.RobloxLine.Top.Tone);
            Assert.False(rig.Vm.RobloxLine.Top.ShowResetSignIn);
            Assert.False(rig.Vm.SignInResetLatched);
        }
        finally { Cleanup(rig); }
    }

    [Fact]
    public async Task TurningStreamerModeOn_MasksTheNameInTheResetWorkedLine() // #359
    {
        var streamer = new ToggleStreamerIdentity();
        var rig = await BuildAsync(streamer: streamer);
        try
        {
            await rig.RefuseALaunchAsync(new LaunchTarget.Place(5));
            await rig.Vm.ResetSignInAsync();
            rig.Refused = false;
            await rig.AttachAndCheckAsync(rig.Alt.Id, 6000);
            Assert.Equal(Loc.Format("RobloxLine_SignInReset", "Alt"), rig.Vm.RobloxLine.Top!.Text);

            await streamer.SetActiveAsync(true);

            Assert.Equal(Loc.Format("RobloxLine_SignInReset", rig.Alt.RenderName), rig.Vm.RobloxLine.Top!.Text);
            Assert.NotEqual("Alt", rig.Alt.RenderName);
        }
        finally { Cleanup(rig); }
    }

    [Fact]
    public async Task ARelaunchThatIsRefusedAgain_GivesStillRefused_HidesTheButton_AndLatchesTheReset()
    {
        var rig = await BuildAsync();
        try
        {
            await rig.RefuseALaunchAsync(new LaunchTarget.Place(5));
            await rig.Vm.ResetSignInAsync();

            await rig.AttachAndCheckAsync(rig.Alt.Id, 6000); // still refused

            Assert.Equal(SignInLineState.StillRefused, rig.Vm.SignInState);
            Assert.True(rig.Vm.SignInResetLatched);
            Assert.Equal(Loc.Get("RobloxLine_SignInStillRefused"), rig.Vm.RobloxLine.Top!.Text);
            Assert.False(rig.Vm.RobloxLine.Top.ShowResetSignIn);

            // A further click runs no reset and launches nothing.
            await rig.Vm.ResetSignInAsync();
            rig.Vm.ResetSignInCommand.Execute(null);
            Assert.Equal(1, rig.Resets);
            Assert.Equal(2, rig.Launcher.Launches.Count);

            // A later launch that is refused again stays latched: still no button.
            await rig.Vm.LaunchAccountForPluginAsync(rig.Alt, new LaunchTarget.Place(5)).WaitAsync(Limit);
            await rig.AttachAndCheckAsync(rig.Alt.Id, 6100);
            Assert.Equal(SignInLineState.StillRefused, rig.Vm.SignInState);
            Assert.False(rig.Vm.RobloxLine.Top!.ShowResetSignIn);
        }
        finally { Cleanup(rig); }
    }

    [Fact]
    public async Task ALaterLaunchThatPassesSignIn_ClearsTheLatch_SoAResetIsOfferedAgain()
    {
        var rig = await BuildAsync();
        try
        {
            await rig.RefuseALaunchAsync(new LaunchTarget.Place(5));
            await rig.Vm.ResetSignInAsync();
            await rig.AttachAndCheckAsync(rig.Alt.Id, 6000); // refused again: latched
            Assert.True(rig.Vm.SignInResetLatched);

            rig.Refused = false;
            await rig.Vm.LaunchAccountForPluginAsync(rig.Alt, new LaunchTarget.Place(5)).WaitAsync(Limit);
            await rig.AttachAndCheckAsync(rig.Alt.Id, 6100);

            Assert.False(rig.Vm.SignInResetLatched);
            Assert.Equal(SignInLineState.None, rig.Vm.SignInState);

            // Roblox refuses again, much later: the button is back and works.
            rig.Refused = true;
            await rig.Vm.LaunchAccountForPluginAsync(rig.Alt, new LaunchTarget.Place(5)).WaitAsync(Limit);
            await rig.AttachAndCheckAsync(rig.Alt.Id, 6200);
            Assert.True(rig.Vm.RobloxLine.Top!.ShowResetSignIn);
            await rig.Vm.ResetSignInAsync();
            Assert.Equal(2, rig.Resets);
        }
        finally { Cleanup(rig); }
    }

    [Fact]
    public async Task ALaunchRequestedWhileResetting_IsRefusedUpFront_ButTheResetsOwnRelaunchIsNot()
    {
        var rig = await BuildAsync();
        try
        {
            await rig.RefuseALaunchAsync(new LaunchTarget.Place(5));
            rig.ResetGate = new TaskCompletionSource();

            var click = rig.Vm.ResetSignInAsync();
            await rig.WaitForAsync(() => rig.Vm.SignInState == SignInLineState.Resetting && rig.Resets == 1);

            await rig.Vm.LaunchAccountForPluginAsync(rig.Other, new LaunchTarget.Place(7)).WaitAsync(Limit);
            Assert.Single(rig.Launcher.Launches); // Bob was not launched
            Assert.Equal(Loc.Get("RobloxLine_SignInResetting"), rig.Other.StatusText);
            Assert.False(rig.Other.IsLaunching);

            rig.ResetGate.SetResult();
            await click.WaitAsync(Limit);

            Assert.Equal(2, rig.Launcher.Launches.Count); // the reset's own relaunch went through
            Assert.Equal(new LaunchTarget.Place(5), rig.Launcher.Launches[1]);
            Assert.Equal(SignInLineState.Resetting, rig.Vm.SignInState); // until the relaunch is read

            rig.Refused = false;
            await rig.AttachAndCheckAsync(rig.Alt.Id, 6000);
            Assert.Equal(SignInLineState.Reset, rig.Vm.SignInState);
            Assert.NotEqual(Loc.Get("RobloxLine_SignInResetting"), rig.Other.StatusText);
        }
        finally { Cleanup(rig); }
    }

    [Fact]
    public async Task ARelaunchThatNeverAttaches_GivesTheLineBack()
    {
        var rig = await BuildAsync();
        try
        {
            var gate = new TaskCompletionSource();
            rig.Vm.SignInResetRelaunchDelay = _ => gate.Task;
            await rig.RefuseALaunchAsync(new LaunchTarget.Place(5));
            await rig.Vm.ResetSignInAsync();
            Assert.Equal(SignInLineState.Resetting, rig.Vm.SignInState);

            gate.SetResult();
            await rig.WaitForAsync(() => rig.Vm.SignInState == SignInLineState.None);

            Assert.Null(rig.Vm.RobloxLine.Top);
        }
        finally { Cleanup(rig); }
    }

    [Fact]
    public async Task ThePassingAndNothingWasResetSentences_ClearAtTheNextLaunchDispatch()
    {
        var rig = await BuildAsync();
        try
        {
            await rig.RefuseALaunchAsync(new LaunchTarget.Place(5));
            rig.ResetResult = SignInResetResult.RenameFailed;
            await rig.Vm.ResetSignInAsync();
            Assert.Equal(SignInLineState.FileBusy, rig.Vm.SignInState);

            await rig.Vm.LaunchAccountForPluginAsync(rig.Other, new LaunchTarget.Place(7)).WaitAsync(Limit);

            Assert.Equal(SignInLineState.None, rig.Vm.SignInState);
            Assert.Null(rig.Vm.RobloxLine.Top);
        }
        finally { Cleanup(rig); }
    }

    [Fact]
    public async Task AReset_WhoseRelaunchDoesNotStart_GoesBackToNone()
    {
        var rig = await BuildAsync();
        try
        {
            await rig.RefuseALaunchAsync(new LaunchTarget.Place(5));
            rig.Alt.SessionRefused = true; // the ordinary launch path declines this account

            await rig.Vm.ResetSignInAsync();

            Assert.Equal(1, rig.Resets);
            Assert.Single(rig.Launcher.Launches);
            Assert.Equal(SignInLineState.None, rig.Vm.SignInState);
        }
        finally { Cleanup(rig); }
    }

    // --- the opt-in button (item 3) ---

    [Fact]
    public async Task AClickedReset_ThatWorked_WithTheSettingOff_OffersTheOptInButton_AndAClickTurnsTheSettingOn()
    {
        var rig = await BuildAsync();
        try
        {
            await rig.RefuseALaunchAsync(new LaunchTarget.Place(5));
            await rig.Vm.ResetSignInAsync();
            rig.Refused = false;
            await rig.AttachAndCheckAsync(rig.Alt.Id, 6000);

            var top = rig.Vm.RobloxLine.Top!;
            Assert.Equal(SignInLineState.Reset, rig.Vm.SignInState);
            Assert.Equal(Loc.Format("RobloxLine_SignInReset", "Alt"), top.Text);
            Assert.True(top.ShowOptInSignIn);
            Assert.True(top.HasActions);
            Assert.Equal(Loc.Get("RobloxLine_SignInOptIn"), top.OptInSignInLabel);
            Assert.False(rig.Settings.AutoResetRobloxSignIn);

            rig.Vm.EnableAutoResetSignInCommand.Execute(null);
            await rig.WaitForAsync(() => rig.Settings.AutoResetRobloxSignIn);
            await rig.WaitForAsync(() => !rig.Vm.RobloxLine.Top!.ShowOptInSignIn);

            // The sentence stays; the button is gone.
            Assert.Equal(Loc.Format("RobloxLine_SignInReset", "Alt"), rig.Vm.RobloxLine.Top!.Text);
            Assert.Equal(SignInLineState.Reset, rig.Vm.SignInState);
        }
        finally { Cleanup(rig); }
    }

    [Fact]
    public async Task AClickedReset_ThatWorked_WithTheSettingAlreadyOn_OffersNoOptIn()
    {
        var rig = await BuildAsync(autoReset: true);
        try
        {
            rig.Probe.Players.Add(Windowed(300)); // a game is open, so the click (not the automatic path) does the reset
            await rig.RefuseALaunchAsync(new LaunchTarget.Place(5));
            Assert.Equal(0, rig.Resets);
            await rig.Vm.ResetSignInAsync();
            rig.Refused = false;
            await rig.AttachAndCheckAsync(rig.Alt.Id, 6000);

            Assert.Equal(SignInLineState.Reset, rig.Vm.SignInState);
            Assert.Equal(Loc.Format("RobloxLine_SignInReset", "Alt"), rig.Vm.RobloxLine.Top!.Text);
            Assert.False(rig.Vm.RobloxLine.Top.ShowOptInSignIn);
        }
        finally { Cleanup(rig); }
    }

    [Fact]
    public async Task TheOptInButton_GoesAtTheNextLaunchDispatch_WithTheSentence()
    {
        var rig = await BuildAsync();
        try
        {
            await rig.RefuseALaunchAsync(new LaunchTarget.Place(5));
            await rig.Vm.ResetSignInAsync();
            rig.Refused = false;
            await rig.AttachAndCheckAsync(rig.Alt.Id, 6000);
            Assert.True(rig.Vm.RobloxLine.Top!.ShowOptInSignIn);

            await rig.Vm.LaunchAccountForPluginAsync(rig.Other, new LaunchTarget.Place(7)).WaitAsync(Limit);

            Assert.Null(rig.Vm.RobloxLine.Top);
        }
        finally { Cleanup(rig); }
    }

    // --- the automatic path (item 3) ---

    [Fact]
    public async Task WithTheSettingOff_ARecognisedRefusal_RunsNoReset_AndShowsRefusedWithTheButton()
    {
        var rig = await BuildAsync(autoReset: false);
        try
        {
            await rig.RefuseALaunchAsync(new LaunchTarget.Place(5));

            Assert.Equal(0, rig.Resets);
            Assert.Single(rig.Launcher.Launches);
            Assert.Null(rig.Vm.SignInAutoResetTask);
            Assert.Equal(SignInLineState.Refused, rig.Vm.SignInState);
            Assert.True(rig.Vm.RobloxLine.Top!.ShowResetSignIn);
        }
        finally { Cleanup(rig); }
    }

    [Fact]
    public async Task WithTheSettingOn_AndAnotherGamesWindowOpen_NothingRunsAutomatically_AndRefusedShowsTheButton()
    {
        var rig = await BuildAsync(autoReset: true);
        try
        {
            rig.Probe.Players.Add(Windowed(300)); // another game, not the refused client

            await rig.RefuseALaunchAsync(new LaunchTarget.Place(5), pid: 100);

            Assert.Equal(0, rig.Resets);
            Assert.Single(rig.Launcher.Launches);
            Assert.Null(rig.Vm.SignInAutoResetTask);
            Assert.Equal(SignInLineState.Refused, rig.Vm.SignInState);
            Assert.True(rig.Vm.RobloxLine.Top!.ShowResetSignIn);
            Assert.Equal(1, rig.Vm.SignInOpenGames);
        }
        finally { Cleanup(rig); }
    }

    [Fact]
    public async Task TheAutomaticReset_WaitsForARobloxUpdate_BeforeItTouchesAnything()
    {
        var updating = new TaskCompletionSource<RobloxUpdateResult>();
        var tick = new TaskCompletionSource();
        var rig = await BuildAsync(autoReset: true, updater: new PendingUpdater(updating.Task));
        try
        {
            rig.Vm.RobloxUpdateHoldDelay = _ => tick.Task;
            var update = rig.Vm.RunRobloxUpdateAsync();

            await rig.RefuseALaunchAsync(new LaunchTarget.Place(8888), pid: 100);

            Assert.False(rig.Vm.SignInAutoResetTask!.IsCompleted);
            Assert.Equal(0, rig.Resets);
            Assert.Single(rig.Launcher.Launches);
            Assert.Equal(SignInLineState.Refused, rig.Vm.SignInState);

            updating.SetResult(RobloxUpdateResult.Updated);
            await update.WaitAsync(Limit);
            tick.SetResult();
            await rig.Vm.SignInAutoResetTask!.WaitAsync(Limit);

            Assert.Equal(1, rig.Resets);
            Assert.Equal(2, rig.Launcher.Launches.Count);
        }
        finally { Cleanup(rig); }
    }

    private sealed class PendingUpdater(Task<RobloxUpdateResult> result) : IRobloxUpdater
    {
        public Task<RobloxUpdateResult> UpdateAsync(Version? target, IProgress<string>? progress, CancellationToken ct) => result;
    }

    [Fact]
    public async Task WithTheSettingOn_AndNoGameOpen_ExactlyOneResetAndOneRelaunchRun_WithNoClick_AndThePassingRelaunchGivesTheAutomaticSentence()
    {
        var rig = await BuildAsync(autoReset: true);
        try
        {
            rig.Probe.Players.AddRange([Windowed(100), Windowless(400)]); // the refused client's own, and a tray client
            var target = new LaunchTarget.Place(8888);

            await rig.RefuseALaunchAsync(target, pid: 100);
            await rig.Vm.SignInAutoResetTask!.WaitAsync(Limit);

            Assert.Equal(1, rig.Resets);
            Assert.Equal(2, rig.Launcher.Launches.Count);
            Assert.Equal(target, rig.Launcher.Launches[1]);
            Assert.Equal(SignInLineState.Resetting, rig.Vm.SignInState);

            rig.Refused = false;
            await rig.AttachAndCheckAsync(rig.Alt.Id, 6000);

            Assert.Equal(SignInLineState.Reset, rig.Vm.SignInState);
            Assert.Equal(Loc.Format("RobloxLine_SignInResetAuto", "Alt"), rig.Vm.RobloxLine.Top!.Text);
            Assert.Equal(RobloxNoticeTone.Info, rig.Vm.RobloxLine.Top.Tone);
            Assert.False(rig.Vm.RobloxLine.Top.ShowOptInSignIn); // never after an automatic reset
            Assert.False(rig.Vm.RobloxLine.Top.ShowResetSignIn);
            Assert.Equal(1, rig.Resets);
        }
        finally { Cleanup(rig); }
    }

    [Fact]
    public async Task AfterAnAutomaticReset_ASecondRefusalBeforeAnyLaunchPasses_RunsNoSecondAutomaticReset_AndALaunchThatPassesReArmsIt()
    {
        var rig = await BuildAsync(autoReset: true);
        try
        {
            await rig.RefuseALaunchAsync(new LaunchTarget.Place(5));
            await rig.Vm.SignInAutoResetTask!.WaitAsync(Limit);
            Assert.Equal(1, rig.Resets);

            // The relaunch's client quits before it could be read: the reset gives the line back, the latch is NOT set.
            rig.Refused = false;
            rig.Tracker.RaiseExited(new RobloxProcessEventArgs(rig.Alt.Id, 6000) { ExitCode = 0, Uptime = TimeSpan.FromSeconds(3) });
            await rig.WaitForAsync(() => rig.Vm.SignInState == SignInLineState.None);
            Assert.False(rig.Vm.SignInResetLatched);

            // Roblox refuses a fresh launch: the flag, not the latch, holds the second automatic reset back.
            rig.Refused = true;
            await rig.RefuseALaunchAsync(new LaunchTarget.Place(5), pid: 6100);
            Assert.Equal(1, rig.Resets);
            Assert.Equal(SignInLineState.Refused, rig.Vm.SignInState);
            Assert.True(rig.Vm.RobloxLine.Top!.ShowResetSignIn);

            // A launch that passes sign-in re-arms it.
            rig.Refused = false;
            await rig.Vm.LaunchAccountForPluginAsync(rig.Alt, new LaunchTarget.Place(5)).WaitAsync(Limit);
            await rig.AttachAndCheckAsync(rig.Alt.Id, 6200);
            Assert.Equal(SignInLineState.None, rig.Vm.SignInState);

            rig.Refused = true;
            await rig.RefuseALaunchAsync(new LaunchTarget.Place(5), pid: 6300);
            await rig.Vm.SignInAutoResetTask!.WaitAsync(Limit);
            Assert.Equal(2, rig.Resets);
        }
        finally { Cleanup(rig); }
    }

    [Fact]
    public async Task AGameThatOpensBetweenTheRecognitionAndTheAutomaticResetsStart_StopsIt_AndLeavesRefusedWithTheButton()
    {
        var rig = await BuildAsync(autoReset: true);
        try
        {
            // Read 1 is the recognition's count (none open); a game opens right after it, so read 2, at the reset's start, finds one.
            await rig.Vm.LaunchAccountForPluginAsync(rig.Alt, new LaunchTarget.Place(5)).WaitAsync(Limit);
            var armed = false;
            var opened = false;
            rig.Vm.RefusedSignInLogCheck = (_, _) => { armed = true; return (true, 53); };
            rig.Probe.OnRead = _ =>
            {
                // The first count after the log was read is the recognition's; the game opens right after it.
                if (armed && !opened)
                {
                    opened = true;
                    rig.Probe.Players.Add(Windowed(300));
                }
            };

            await rig.AttachAndCheckAsync(rig.Alt.Id, 100);
            await rig.Vm.SignInAutoResetTask!.WaitAsync(Limit);

            Assert.Equal(0, rig.Resets);
            Assert.Single(rig.Launcher.Launches);
            Assert.Equal(SignInLineState.Refused, rig.Vm.SignInState);
            Assert.True(rig.Vm.RobloxLine.Top!.ShowResetSignIn);
            // The count follows the game that opened; the button does not speak of closing it, because a click now
            // ends only the refused client (the gentle reset is untried).
            Assert.Equal(1, rig.Vm.SignInOpenGames);
            Assert.Empty(rig.GentleResets);
            Assert.Equal(Loc.Get("RobloxLine_SignInResetAction"), rig.Vm.RobloxLine.Top.ResetSignInLabel);
        }
        finally { Cleanup(rig); }
    }

    // --- the reset that leaves the games open (the owner's ruling, 2026-12-09) ---

    [Fact]
    public async Task WithAGameOpen_TheFirstClick_EndsOnlyTheRefusedClient_ClosesNoGame_AndLaunchesAgain()
    {
        var rig = await BuildAsync();
        try
        {
            var target = new LaunchTarget.Place(8888);
            rig.Probe.Players.AddRange([Windowed(100), Windowed(200), Windowless(400)]);
            rig.Tracker.AttachedMap[rig.Alt.Id] = new TrackedProcess(100, DateTimeOffset.UtcNow);
            await rig.RefuseALaunchAsync(target, pid: 100);

            await rig.Vm.ResetSignInAsync();

            // The guarantee: the reset that ends every client never ran, and nothing was told to expect every game to close.
            Assert.Equal(0, rig.Resets);
            Assert.Equal(0, rig.CloseAllExpected);
            Assert.Equal((rig.Alt.Id, 100, true), Assert.Single(rig.GentleResets));
            Assert.Equal(2, rig.Launcher.Launches.Count);
            Assert.Equal(target, rig.Launcher.Launches[1]);
            Assert.Equal(SignInLineState.Resetting, rig.Vm.SignInState);
        }
        finally { Cleanup(rig); }
    }

    [Fact]
    public async Task TheGentleReset_IsNotAskedToEndAClient_WhenTheAccountsTrackedClientIsNotTheRefusedOne()
    {
        var rig = await BuildAsync();
        try
        {
            rig.Probe.Players.AddRange([Windowed(100), Windowed(200)]);
            await rig.RefuseALaunchAsync(new LaunchTarget.Place(5), pid: 100);
            rig.Tracker.AttachedMap[rig.Alt.Id] = new TrackedProcess(777, DateTimeOffset.UtcNow); // another client attached since

            await rig.Vm.ResetSignInAsync();

            Assert.Equal((rig.Alt.Id, 100, false), Assert.Single(rig.GentleResets));
            Assert.Equal(0, rig.Resets);
        }
        finally { Cleanup(rig); }
    }

    [Fact]
    public async Task AGentleReset_WhoseRelaunchSignsIn_GivesTheInfoNotice_AndTheNextRefusalIsGentleAgain()
    {
        var rig = await BuildAsync();
        try
        {
            rig.Probe.Players.AddRange([Windowed(100), Windowed(200)]);
            await rig.RefuseALaunchAsync(new LaunchTarget.Place(5), pid: 100);
            await rig.Vm.ResetSignInAsync();

            rig.Refused = false;
            await rig.AttachAndCheckAsync(rig.Alt.Id, 6000);

            Assert.Equal(SignInLineState.Reset, rig.Vm.SignInState);
            Assert.Equal(Loc.Format("RobloxLine_SignInReset", "Alt"), rig.Vm.RobloxLine.Top!.Text);
            Assert.False(rig.Vm.SignInGentleSpent);
            Assert.False(rig.Vm.SignInResetLatched);

            // A new refusal later, with a game still open: the gentle reset is offered again.
            rig.Refused = true;
            await rig.Vm.LaunchAccountForPluginAsync(rig.Alt, new LaunchTarget.Place(5)).WaitAsync(Limit);
            await rig.AttachAndCheckAsync(rig.Alt.Id, 6100);
            await rig.Vm.ResetSignInAsync();
            Assert.Equal(2, rig.GentleResets.Count);
            Assert.Equal(0, rig.Resets);
        }
        finally { Cleanup(rig); }
    }

    [Fact]
    public async Task AGentleReset_WhoseRelaunchIsRefused_DoesNotLatch_SaysSo_NamesTheWindows_AndTheNextClickClosesThem_ThenLatches()
    {
        var rig = await BuildAsync();
        try
        {
            rig.Probe.Players.AddRange([Windowed(100), Windowed(200)]);
            await rig.RefuseALaunchAsync(new LaunchTarget.Place(5), pid: 100);
            await rig.Vm.ResetSignInAsync();
            rig.Probe.Players.RemoveAll(p => p.Pid == 100);
            rig.Probe.Players.Add(Windowed(6000));

            await rig.AttachAndCheckAsync(rig.Alt.Id, 6000); // refused again, the game still open

            Assert.Equal(SignInLineState.Refused, rig.Vm.SignInState);
            Assert.False(rig.Vm.SignInResetLatched);
            Assert.True(rig.Vm.SignInGentleSpent);
            Assert.Equal(Loc.Get("RobloxLine_SignInStillRefusedGamesOpen"), rig.Vm.RobloxLine.Top!.Text);
            Assert.True(rig.Vm.RobloxLine.Top.ShowResetSignIn);
            Assert.Equal(Loc.Plural("RobloxLine_SignInResetAction_Close", 1), rig.Vm.RobloxLine.Top.ResetSignInLabel);

            // The second click is the reset that closes every Roblox window.
            await rig.Vm.ResetSignInAsync();
            Assert.Equal(1, rig.Resets);
            Assert.Equal(1, rig.CloseAllExpected);
            Assert.Single(rig.GentleResets);
            Assert.Equal(3, rig.Launcher.Launches.Count);

            // Refused after that one too: the end, as before.
            await rig.AttachAndCheckAsync(rig.Alt.Id, 6100);
            Assert.Equal(SignInLineState.StillRefused, rig.Vm.SignInState);
            Assert.True(rig.Vm.SignInResetLatched);
            Assert.False(rig.Vm.RobloxLine.Top!.ShowResetSignIn);
        }
        finally { Cleanup(rig); }
    }

    [Theory]
    [InlineData(SignInResetResult.ClientsStillRunning, nameof(SignInLineState.ClientsStillRunning))]
    [InlineData(SignInResetResult.RenameFailed, nameof(SignInLineState.FileBusy))]
    public async Task AGentleReset_ThatSetNothingAside_IsNotSpent_LaunchesNothing_AndTheNextClickIsGentleAgain(SignInResetResult result, string stateName)
    {
        var rig = await BuildAsync();
        try
        {
            rig.Probe.Players.AddRange([Windowed(100), Windowed(200)]);
            await rig.RefuseALaunchAsync(new LaunchTarget.Place(5), pid: 100);
            rig.GentleResult = result;

            await rig.Vm.ResetSignInAsync();

            Assert.Equal(Enum.Parse<SignInLineState>(stateName), rig.Vm.SignInState);
            Assert.False(rig.Vm.SignInGentleSpent);
            Assert.Single(rig.Launcher.Launches);
            Assert.Equal(Loc.Get("RobloxLine_SignInResetAction"), rig.Vm.RobloxLine.Top!.ResetSignInLabel);

            rig.GentleResult = SignInResetResult.Reset;
            await rig.Vm.ResetSignInAsync();
            Assert.Equal(2, rig.GentleResets.Count);
            Assert.Equal(0, rig.Resets);
            Assert.Equal(2, rig.Launcher.Launches.Count);
        }
        finally { Cleanup(rig); }
    }

    [Fact]
    public async Task AGameThatOpenedSinceTheLabel_WithTheGentleResetUntried_GetsTheGentleReset_NotTheOneThatClosesIt()
    {
        var rig = await BuildAsync();
        try
        {
            await rig.RefuseALaunchAsync(new LaunchTarget.Place(5)); // nothing else open: the plain label
            rig.Probe.Players.AddRange([Windowed(200), Windowed(300)]); // two games open since

            await rig.Vm.ResetSignInAsync();

            Assert.Equal(0, rig.Resets);
            Assert.Equal(0, rig.CloseAllExpected);
            Assert.Single(rig.GentleResets);
        }
        finally { Cleanup(rig); }
    }

    [Fact]
    public async Task WithTheSettingOn_AFailedGentleReset_RunsNothingAutomatically()
    {
        var rig = await BuildAsync(autoReset: true);
        try
        {
            rig.Probe.Players.AddRange([Windowed(100), Windowed(200)]);
            await rig.RefuseALaunchAsync(new LaunchTarget.Place(5), pid: 100);
            Assert.Null(rig.Vm.SignInAutoResetTask); // a game is open: the button, not the automatic reset

            await rig.Vm.ResetSignInAsync(); // gentle
            rig.Probe.Players.Clear(); // and every game has closed by the time the refusal comes back
            await rig.AttachAndCheckAsync(rig.Alt.Id, 6000);

            Assert.Null(rig.Vm.SignInAutoResetTask);
            Assert.Equal(0, rig.Resets);
            Assert.Equal(SignInLineState.Refused, rig.Vm.SignInState);
            Assert.True(rig.Vm.RobloxLine.Top!.ShowResetSignIn);
        }
        finally { Cleanup(rig); }
    }

    [Fact]
    public async Task TheResetsOwnRelaunchBeingRefused_NeverRunsAnAutomaticResetAgain()
    {
        var rig = await BuildAsync(autoReset: true);
        try
        {
            await rig.RefuseALaunchAsync(new LaunchTarget.Place(5));
            await rig.Vm.SignInAutoResetTask!.WaitAsync(Limit);

            await rig.AttachAndCheckAsync(rig.Alt.Id, 6000); // still refused

            Assert.Equal(SignInLineState.StillRefused, rig.Vm.SignInState);
            Assert.True(rig.Vm.SignInResetLatched);
            Assert.Equal(1, rig.Resets);
            Assert.Equal(2, rig.Launcher.Launches.Count);
        }
        finally { Cleanup(rig); }
    }

    // --- the balloon that says where the fix is ---

    [Fact]
    public async Task ARefusalTheLineAsksAClickFor_ShowsOneBalloon_ThatNamesTheButton_AndCarriesTheRefusedAccount()
    {
        var rig = await BuildAsync();
        try
        {
            await rig.RefuseALaunchAsync(new LaunchTarget.Place(5));

            var toast = Assert.Single(rig.Tray.Toasts);
            Assert.Equal(Loc.Get("SignInToast_Title"), toast.Title);
            Assert.Equal(Loc.Format("SignInToast_Body", Loc.Get("RobloxLine_SignInResetAction")), toast.Body);
            // The button the balloon names is the button the line is showing, word for word.
            Assert.Contains(rig.Vm.RobloxLine.Top!.ResetSignInLabel!, toast.Body);
            // A click on the balloon brings the window forward on this account's row.
            Assert.Equal(rig.Alt.Id, toast.Account);
        }
        finally { Cleanup(rig); }
    }

    [Fact]
    public async Task WhileRoRoRosWindowIsInFront_NoBalloonIsShown_AndTheNextRefusalBehindAnotherWindowStillGetsOne()
    {
        var rig = await BuildAsync();
        try
        {
            rig.Vm.SetMainWindowActive(true);
            await rig.RefuseALaunchAsync(new LaunchTarget.Place(5));
            Assert.Equal(SignInLineState.Refused, rig.Vm.SignInState); // the line says it, in the window in front
            Assert.Empty(rig.Tray.Toasts);

            // The one balloon was not spent on a moment it was not shown in.
            rig.Vm.SetMainWindowActive(false);
            await rig.RefuseALaunchAsync(new LaunchTarget.Place(5), pid: 101);
            Assert.Single(rig.Tray.Toasts);
        }
        finally { Cleanup(rig); }
    }

    [Fact]
    public async Task ASecondRefusalInTheSameRun_ShowsNoSecondBalloon_AndALaunchThatPassesSignInReArmsIt()
    {
        var rig = await BuildAsync();
        try
        {
            await rig.RefuseALaunchAsync(new LaunchTarget.Place(5));
            await rig.RefuseALaunchAsync(new LaunchTarget.Place(5), pid: 101);
            await rig.Vm.LaunchAccountForPluginAsync(rig.Other, new LaunchTarget.Place(5)).WaitAsync(Limit);
            await rig.AttachAndCheckAsync(rig.Other.Id, 102); // another account, refused too
            Assert.Single(rig.Tray.Toasts);

            rig.Refused = false;
            await rig.Vm.LaunchAccountForPluginAsync(rig.Alt, new LaunchTarget.Place(5)).WaitAsync(Limit);
            await rig.AttachAndCheckAsync(rig.Alt.Id, 103); // a launch passes: the refusal is over
            Assert.Equal(SignInLineState.None, rig.Vm.SignInState);

            rig.Refused = true;
            await rig.RefuseALaunchAsync(new LaunchTarget.Place(5), pid: 104); // a new refusal, days later
            Assert.Equal(2, rig.Tray.Toasts.Count);
        }
        finally { Cleanup(rig); }
    }

    [Fact]
    public async Task WhenTheAutomaticResetRuns_NoBalloonIsShown_BecauseNoClickIsAskedFor()
    {
        var rig = await BuildAsync(autoReset: true);
        try
        {
            await rig.RefuseALaunchAsync(new LaunchTarget.Place(5));
            await rig.Vm.SignInAutoResetTask!.WaitAsync(Limit);
            Assert.Equal(1, rig.Resets);

            rig.Refused = false;
            await rig.AttachAndCheckAsync(rig.Alt.Id, 6000);
            Assert.Equal(SignInLineState.Reset, rig.Vm.SignInState);

            Assert.Empty(rig.Tray.Toasts);
        }
        finally { Cleanup(rig); }
    }

    [Fact]
    public async Task WithTheSettingOn_AndAGameOpen_TheLineAsksForAClick_SoTheBalloonIsShown()
    {
        var rig = await BuildAsync(autoReset: true);
        try
        {
            rig.Probe.Players.Add(Windowed(300));
            await rig.RefuseALaunchAsync(new LaunchTarget.Place(5), pid: 100);

            Assert.Null(rig.Vm.SignInAutoResetTask);
            Assert.Single(rig.Tray.Toasts);
        }
        finally { Cleanup(rig); }
    }

    [Fact]
    public async Task ARefusalThatComesBackAfterAReset_ShowsNoSecondBalloon_NeitherForTheButtonThatClosesWindows_NorForTheEnd()
    {
        var rig = await BuildAsync();
        try
        {
            rig.Probe.Players.AddRange([Windowed(100), Windowed(200)]);
            await rig.RefuseALaunchAsync(new LaunchTarget.Place(5), pid: 100);
            Assert.Single(rig.Tray.Toasts);

            await rig.Vm.ResetSignInAsync(); // the reset that leaves the game open
            await rig.AttachAndCheckAsync(rig.Alt.Id, 6000); // refused again: the button now closes windows
            Assert.Equal(SignInLineState.Refused, rig.Vm.SignInState);
            Assert.Single(rig.Tray.Toasts); // the user just clicked in RoRoRo; they are looking at it

            await rig.Vm.ResetSignInAsync(); // the reset that closes them
            await rig.AttachAndCheckAsync(rig.Alt.Id, 6100); // refused again: the end, no button
            Assert.Equal(SignInLineState.StillRefused, rig.Vm.SignInState);

            await rig.RefuseALaunchAsync(new LaunchTarget.Place(5), pid: 6200); // and a later launch, still refused
            Assert.Equal(SignInLineState.StillRefused, rig.Vm.SignInState);
            Assert.Single(rig.Tray.Toasts); // there is no button to point at
        }
        finally { Cleanup(rig); }
    }
}
