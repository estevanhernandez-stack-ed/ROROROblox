using System.IO;
using Microsoft.Extensions.Logging;
using ROROROblox.App.Localization;
using ROROROblox.App.Notices;
using ROROROblox.App.ViewModels;
using ROROROblox.Core;
using ROROROblox.Core.Diagnostics;

namespace ROROROblox.Tests;

/// <summary>
/// The one-window state at the view model: Multi-Instance not on and a game window open, so a second
/// launch would go to the window already there. Nothing automatic may start a client then. Each refusal
/// fixture holds a game window open, and each has a twin outside the state that must launch as before.
/// </summary>
public class OneWindowLaunchTests
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);

    private sealed class InlineUi : IUiDispatcher
    {
        public void Invoke(Action action) => action();
    }

    private sealed class LogSink : ILogger<MainViewModel>
    {
        public List<(LogLevel Level, string Message)> Lines { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            lock (Lines)
            {
                Lines.Add((logLevel, formatter(state, exception)));
            }
        }

        public bool Refused(Guid accountId) => Lines.Any(l => l.Level == LogLevel.Information
            && l.Message.StartsWith($"Launch for {accountId} not sent: one-window state (", StringComparison.Ordinal)
            && l.Message.EndsWith("); automatic launches are refused.", StringComparison.Ordinal));
    }

    /// <summary>The first launch fails outright; later ones start. Leaves auto-rejoin owing a relaunch.</summary>
    private sealed class FailsOnceLauncher : IRobloxLauncher
    {
        public int Calls;
        public Task<LaunchResult> LaunchAsync(string cookie, LaunchTarget target, int? fpsCap = null, long? browserTrackerId = null)
        {
            Calls++;
            return Task.FromResult<LaunchResult>(Calls == 1
                ? new LaunchResult.Failed(LaunchFailureKind.ProcessStartFailed, "test")
                : new LaunchResult.Started(9000 + Calls, DateTimeOffset.UtcNow));
        }

        public Task<LaunchResult> LaunchAsync(string cookie, string? placeUrl = null, int? fpsCap = null, long? browserTrackerId = null)
            => throw new NotImplementedException();
    }

    private static RobloxProcessInfo Windowed(int pid) => new(pid, HasWindow: true);

    /// <summary>The states that are not the one-window state: a launch there works, so nothing is refused.</summary>
    public static TheoryData<MultiInstanceState, NameHolder, bool[]> OutsideTheState => new()
    {
        { MultiInstanceState.On, NameHolder.None, [true] },
        { MultiInstanceState.Off, NameHolder.CompatibleTool, [true] },
        { MultiInstanceState.Off, NameHolder.Roblox, [] },
        { MultiInstanceState.Off, NameHolder.Roblox, [false] }, // a tray client: no window, so no window to hand to
    };

    private sealed class Fixture
    {
        public required MainViewModel Vm;
        public required SignInResetViewModelTests.RecordingTray Tray;
        public required SignInResetViewModelTests.ListProbe Probe;
        public required MainViewModelTests.FakeRobloxProcessTracker Tracker;
        public required MainViewModelTests.FakeRobloxInstanceStopper Stopper;
        public required IAccountStore Store;
        public required LogSink Log;
        public required string Path;

        public void Set(MultiInstanceState state, NameHolder holder, params bool[] clientsHaveWindows)
        {
            Tray.RaiseStatus(state);
            Vm.NameHolderProbe = () => holder;
            Probe.Players.Clear();
            Probe.Players.AddRange(clientsHaveWindows.Select((window, i) => new RobloxProcessInfo(700 + i, window)));
        }

        public void Cleanup()
        {
            Vm.StopPeriodicRefresh();
            try { if (File.Exists(Path)) File.Delete(Path); } catch (IOException) { }
        }
    }

    private static Fixture Build(IRobloxLauncher launcher)
    {
        var tray = new SignInResetViewModelTests.RecordingTray();
        var probe = new SignInResetViewModelTests.ListProbe();
        var stopper = new MainViewModelTests.FakeRobloxInstanceStopper();
        var log = new LogSink();
        var (vm, store, tracker, path) = MainViewModelTests.Build(launcher, instanceStopper: stopper, tray: tray,
            uiDispatcher: new InlineUi(), runningProbe: probe, log: log);
        return new Fixture { Vm = vm, Tray = tray, Probe = probe, Tracker = tracker, Stopper = stopper, Store = store, Log = log, Path = path };
    }

    private static AccountPresenceEventArgs P(Guid id, bool inGame, DateTimeOffset at) =>
        inGame ? new(id, UserPresenceType.InGame, 5, "Game", at, new ServerInstance(5, "job-1"))
               : new(id, UserPresenceType.Offline, null, null, at);

    /// <summary>An auto-rejoin alt that was in a game and has dropped out of it, its client still open.</summary>
    private static async Task<AccountSummary> DroppedAltAsync(Fixture f, DateTimeOffset t0)
    {
        await f.Store.AddAsync("Main", "", "m"); // the first saved account is the main, which is never rejoined
        var alt = new AccountSummary(await f.Store.AddAsync("Alt", "", "c")) { AutoRejoin = true, RobloxUserId = 2 };
        f.Vm.Accounts.Add(alt);
        f.Vm.WaitForClientExitAsync = id =>
        {
            f.Tracker.RaiseExited(new RobloxProcessEventArgs(id, 4242));
            return Task.CompletedTask;
        };
        f.Tracker.RaiseAttached(new RobloxProcessEventArgs(alt.Id, 4242));
        f.Vm.ApplyPresence(P(alt.Id, true, t0));
        await f.Vm.RunAutoRejoinAsync(t0).WaitAsync(Limit);
        f.Vm.ApplyPresence(P(alt.Id, false, t0.AddMinutes(1)));
        return alt;
    }

    // ---- Auto-rejoin -------------------------------------------------------------------------------

    [Theory]
    [InlineData(MultiInstanceState.Off, NameHolder.Roblox)]
    [InlineData(MultiInstanceState.Off, NameHolder.None)]
    [InlineData(MultiInstanceState.Error, NameHolder.None)]
    public async Task AutoRejoin_InTheOneWindowState_StartsNoClient_SaysWhy_AndOwesNothing(MultiInstanceState state, NameHolder holder)
    {
        var launcher = new MainViewModelTests.RecordingSuccessLauncher();
        var f = Build(launcher);
        try
        {
            var t0 = DateTimeOffset.UtcNow;
            var alt = await DroppedAltAsync(f, t0);
            f.Set(state, holder, true);

            await f.Vm.RunAutoRejoinAsync(t0.AddMinutes(4)).WaitAsync(Limit);

            Assert.Equal(alt.Id, Assert.Single(f.Stopper.StoppedAccountIds));
            Assert.Empty(launcher.Launches);
            Assert.Equal(Loc.Get("OneWindow_RowHeld"), alt.StatusText);
            Assert.False(alt.IsLaunching);
            Assert.True(f.Log.Refused(alt.Id));

            // The state ends. Nothing refused is retried on its own.
            f.Set(MultiInstanceState.On, NameHolder.None, true);
            await f.Vm.RunAutoRejoinAsync(t0.AddMinutes(4.5)).WaitAsync(Limit);
            await f.Vm.RunAutoRejoinAsync(t0.AddMinutes(30)).WaitAsync(Limit);
            Assert.Empty(launcher.Launches);
            Assert.True(alt.AutoRejoin); // not paused: the next drop is rejoined as usual
        }
        finally { f.Cleanup(); }
    }

    [Theory]
    [MemberData(nameof(OutsideTheState))]
    public async Task AutoRejoin_OutsideTheState_RelaunchesAsBefore(MultiInstanceState state, NameHolder holder, bool[] clients)
    {
        var launcher = new MainViewModelTests.RecordingSuccessLauncher();
        var f = Build(launcher);
        try
        {
            var t0 = DateTimeOffset.UtcNow;
            var alt = await DroppedAltAsync(f, t0);
            f.Set(state, holder, clients);

            await f.Vm.RunAutoRejoinAsync(t0.AddMinutes(4)).WaitAsync(Limit);

            Assert.Single(launcher.Launches);
            Assert.False(f.Log.Refused(alt.Id));
        }
        finally { f.Cleanup(); }
    }

    // ---- The relaunch auto-rejoin owes -------------------------------------------------------------

    [Theory]
    [InlineData(true)]
    [InlineData(false)]  // the twin: with no game window the owed relaunch is made
    public async Task ARelaunchAutoRejoinOwes_IsDropped_InTheOneWindowState(bool gameWindowOpens)
    {
        var launcher = new FailsOnceLauncher();
        var f = Build(launcher);
        try
        {
            var t0 = DateTimeOffset.UtcNow;
            var alt = await DroppedAltAsync(f, t0);
            f.Set(MultiInstanceState.Off, NameHolder.Roblox); // no window yet
            await f.Vm.RunAutoRejoinAsync(t0.AddMinutes(4)).WaitAsync(Limit);
            Assert.Equal(1, launcher.Calls); // stopped, and the relaunch did not start: one is owed

            if (gameWindowOpens)
            {
                f.Set(MultiInstanceState.Off, NameHolder.Roblox, true);
            }

            await f.Vm.RunAutoRejoinAsync(t0.AddMinutes(4.5)).WaitAsync(Limit);

            if (!gameWindowOpens)
            {
                Assert.Equal(2, launcher.Calls);
                return;
            }

            Assert.Equal(1, launcher.Calls);
            Assert.Equal(Loc.Get("OneWindow_RowHeld"), alt.StatusText);
            Assert.True(f.Log.Refused(alt.Id));

            f.Set(MultiInstanceState.On, NameHolder.None);
            await f.Vm.RunAutoRejoinAsync(t0.AddMinutes(5)).WaitAsync(Limit);
            await f.Vm.RunAutoRejoinAsync(t0.AddMinutes(30)).WaitAsync(Limit);
            Assert.Equal(1, launcher.Calls); // dropped, not held for later
        }
        finally { f.Cleanup(); }
    }

    // ---- A plugin's launch, at the view model's seam -----------------------------------------------

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task APluginsLaunch_AtTheViewModelSeam_IsRefusedOnlyWithAGameWindowOpen(bool gameWindowOpen)
    {
        var launcher = new MainViewModelTests.RecordingSuccessLauncher();
        var f = Build(launcher);
        try
        {
            var alt = new AccountSummary(await f.Store.AddAsync("Alt", "", "c")) { RobloxUserId = 2 };
            f.Vm.Accounts.Add(alt);
            f.Set(MultiInstanceState.Off, NameHolder.Roblox, gameWindowOpen ? [true] : []);

            await f.Vm.LaunchAccountForPluginAsync(alt, new LaunchTarget.Home()).WaitAsync(Limit);

            Assert.Equal(gameWindowOpen ? 0 : 1, launcher.Launches.Count);
            Assert.Equal(gameWindowOpen, f.Log.Refused(alt.Id));
        }
        finally { f.Cleanup(); }
    }

    // ---- The automatic sign-in reset's relaunch ----------------------------------------------------

    [Theory]
    [InlineData(true)]
    [InlineData(false)]  // the twin: no window appears, and the reset's relaunch is made
    public async Task TheAutomaticSignInResetsRelaunch_IsRefused_WhenAGameWindowIsOpenByThen(bool gameWindowOpens)
    {
        var rig = await SignInResetViewModelTests.BuildAsync(autoReset: true);
        try
        {
            rig.Probe.Players.Add(Windowed(100)); // the refused client's own
            rig.Vm.SignInResetRun = () =>
            {
                Interlocked.Increment(ref rig.Resets);
                rig.Probe.Players.Clear();
                if (gameWindowOpens)
                {
                    // Between the reset and its relaunch: a game window, and Roblox holding the name.
                    rig.Probe.Players.Add(Windowed(900));
                    rig.Vm.NameHolderProbe = () => NameHolder.Roblox;
                    rig.Tray.RaiseStatus(MultiInstanceState.Off);
                }

                return Task.FromResult(SignInResetResult.Reset);
            };

            await rig.RefuseALaunchAsync(new LaunchTarget.Place(5), pid: 100);
            await rig.Vm.SignInAutoResetTask!.WaitAsync(Limit);

            Assert.Equal(1, rig.Resets);
            Assert.Equal(gameWindowOpens ? 1 : 2, rig.Launcher.Launches.Count);
            if (gameWindowOpens)
            {
                Assert.Equal(Loc.Get("OneWindow_RowHeld"), rig.Alt.StatusText);
                Assert.Equal(SignInLineState.None, rig.Vm.SignInState);
            }
        }
        finally { SignInResetViewModelTests.Cleanup(rig); }
    }
}
