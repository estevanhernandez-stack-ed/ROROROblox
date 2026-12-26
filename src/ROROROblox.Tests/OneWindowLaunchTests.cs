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

        public int Refusals(Guid accountId) => Lines.Count(l => l.Level == LogLevel.Information
            && l.Message.StartsWith($"Launch for {accountId} not sent: one-window state (", StringComparison.Ordinal)
            && l.Message.EndsWith("); automatic launches are refused.", StringComparison.Ordinal));

        public bool Refused(Guid accountId) => Refusals(accountId) > 0;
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

    private const int AltPid = 4242;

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
        f.Tracker.AttachedMap[alt.Id] = new TrackedProcess(AltPid, t0);
        f.Tracker.RaiseAttached(new RobloxProcessEventArgs(alt.Id, AltPid));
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
    public async Task AutoRejoin_InTheOneWindowState_StopsNothing_SaysWhyOnce_AndRejoinsWhenItEnds(MultiInstanceState state, NameHolder holder)
    {
        var launcher = new MainViewModelTests.RecordingSuccessLauncher();
        var f = Build(launcher);
        try
        {
            var t0 = DateTimeOffset.UtcNow;
            var alt = await DroppedAltAsync(f, t0);
            f.Set(state, holder, true);
            f.Probe.Players.Add(Windowed(AltPid)); // its own window, and another account's

            foreach (var minutes in new[] { 4.0, 4.5, 5, 30 })
            {
                await f.Vm.RunAutoRejoinAsync(t0.AddMinutes(minutes)).WaitAsync(Limit);
            }

            Assert.Empty(f.Stopper.StoppedAccountIds);
            Assert.Empty(launcher.Launches);
            Assert.Equal(Loc.Get("OneWindow_RowHeld"), alt.StatusText);
            Assert.Equal(1, f.Log.Refusals(alt.Id)); // once per wait, not once per tick
            Assert.True(alt.AutoRejoin);

            // The state ends. No client was stopped, so the standing request is still good: no budget was spent.
            f.Set(MultiInstanceState.On, NameHolder.None, true);
            await f.Vm.RunAutoRejoinAsync(t0.AddMinutes(31)).WaitAsync(Limit);
            Assert.Equal(alt.Id, Assert.Single(f.Stopper.StoppedAccountIds));
            Assert.Single(launcher.Launches);
        }
        finally { f.Cleanup(); }
    }

    [Fact]
    public async Task AutoRejoin_WhenTheOnlyGameWindowIsItsOwn_StopsAndRelaunches()
    {
        var launcher = new MainViewModelTests.RecordingSuccessLauncher();
        var f = Build(launcher);
        try
        {
            var t0 = DateTimeOffset.UtcNow;
            var alt = await DroppedAltAsync(f, t0);
            f.Set(MultiInstanceState.Off, NameHolder.Roblox);
            f.Probe.Players.Add(Windowed(AltPid));
            f.Vm.WaitForClientExitAsync = id =>
            {
                f.Probe.Players.Clear(); // the stop took its window with it
                f.Tracker.RaiseExited(new RobloxProcessEventArgs(id, AltPid));
                return Task.CompletedTask;
            };

            await f.Vm.RunAutoRejoinAsync(t0.AddMinutes(4)).WaitAsync(Limit);

            Assert.Equal(alt.Id, Assert.Single(f.Stopper.StoppedAccountIds));
            Assert.Single(launcher.Launches);
            Assert.Equal(0, f.Log.Refusals(alt.Id));
        }
        finally { f.Cleanup(); }
    }

    [Fact]
    public async Task AutoRejoin_AGameWindowThatOpensWhileTheClientExits_StillRefusesTheRelaunch_AndOwesNothing()
    {
        var launcher = new MainViewModelTests.RecordingSuccessLauncher();
        var f = Build(launcher);
        try
        {
            var t0 = DateTimeOffset.UtcNow;
            var alt = await DroppedAltAsync(f, t0);
            f.Set(MultiInstanceState.Off, NameHolder.Roblox);
            f.Vm.WaitForClientExitAsync = id =>
            {
                f.Probe.Players.Add(Windowed(900));
                f.Tracker.RaiseExited(new RobloxProcessEventArgs(id, AltPid));
                return Task.CompletedTask;
            };

            await f.Vm.RunAutoRejoinAsync(t0.AddMinutes(4)).WaitAsync(Limit);

            Assert.Single(f.Stopper.StoppedAccountIds);
            Assert.Empty(launcher.Launches);
            Assert.Equal(Loc.Get("OneWindow_RowHeld"), alt.StatusText);
            Assert.False(alt.IsLaunching);
            Assert.Equal(1, f.Log.Refusals(alt.Id));

            // The client was stopped: this one is dropped, not retried.
            f.Set(MultiInstanceState.On, NameHolder.None);
            await f.Vm.RunAutoRejoinAsync(t0.AddMinutes(30)).WaitAsync(Limit);
            Assert.Empty(launcher.Launches);
        }
        finally { f.Cleanup(); }
    }

    // ---- The launch at startup, and the button that shares its work --------------------------------

    private static async Task<AccountSummary> MainRowAsync(Fixture f)
    {
        var main = new AccountSummary(await f.Store.AddAsync("Main", "", "m")) { RobloxUserId = 1, IsMain = true };
        f.Vm.Accounts.Add(main);
        return main;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]  // the twin: no game window, and the main is launched
    public async Task TheStartupLaunchOfTheMain_IsRefused_InTheOneWindowState(bool gameWindowOpen)
    {
        var launcher = new MainViewModelTests.RecordingSuccessLauncher();
        var f = Build(launcher);
        try
        {
            var main = await MainRowAsync(f);
            f.Set(MultiInstanceState.Off, NameHolder.Roblox, gameWindowOpen ? [true] : []);

            await f.Vm.StartMainOnStartupAsync().WaitAsync(Limit);

            Assert.Equal(gameWindowOpen ? 0 : 1, launcher.Launches.Count);
            Assert.Equal(gameWindowOpen ? 1 : 0, f.Log.Refusals(main.Id));
            if (gameWindowOpen)
            {
                Assert.Equal(Loc.Get("OneWindow_RowHeld"), main.StatusText);
            }
        }
        finally { f.Cleanup(); }
    }

    [Fact]
    public async Task TheStartButton_IsAPersonsClick_SoItIsAsked_NotRefused()
    {
        var launcher = new MainViewModelTests.RecordingSuccessLauncher();
        var f = Build(launcher);
        try
        {
            var main = await MainRowAsync(f);
            f.Set(MultiInstanceState.Off, NameHolder.Roblox, true);
            var asks = new List<OneWindowAsk>();
            f.Vm.OneWindowPrompt = (ask, _) => { asks.Add(ask); return OneWindowOutcome.LaunchAnyway; };

            f.Vm.StartMainCommand.Execute(null); // fire-and-forget, and the cookie read is real file I/O
            await UntilAsync(() => launcher.Launches.Count > 0);

            Assert.Single(launcher.Launches);
            Assert.Single(asks);
            Assert.Equal(0, f.Log.Refusals(main.Id));
        }
        finally { f.Cleanup(); }
    }

    // ---- A person's launch is asked (item 6) -------------------------------------------------------

    private static async Task UntilAsync(Func<bool> done)
    {
        var deadline = DateTime.UtcNow + Limit;
        while (!done() && DateTime.UtcNow < deadline)
        {
            await Task.Delay(5);
        }
    }

    public enum PersonPath { LaunchButton, LibraryPlay, JoinByLink }

    public static TheoryData<PersonPath, string> PersonLaunches()
    {
        var data = new TheoryData<PersonPath, string>();
        foreach (var path in Enum.GetValues<PersonPath>())
        {
            foreach (var outcome in Enum.GetNames<OneWindowOutcome>())
            {
                data.Add(path, outcome);
            }
        }

        return data;
    }

    private static async Task<AccountSummary> AltRowAsync(Fixture f)
    {
        var alt = new AccountSummary(await f.Store.AddAsync("Alt", "", "c")) { RobloxUserId = 2 };
        f.Vm.Accounts.Add(alt);
        return alt;
    }

    private static async Task ClickAsync(Fixture f, PersonPath path, AccountSummary row)
    {
        switch (path)
        {
            case PersonPath.LaunchButton:
                f.Vm.LaunchAccountCommand.Execute(row); // fire-and-forget
                break;
            case PersonPath.LibraryPlay:
                await f.Vm.LaunchAccountByIdAsync(row.Id, new LaunchTarget.Home()).WaitAsync(Limit);
                break;
            default:
                f.Vm.JoinByLinkPicker = _ => (new LaunchTarget.Home(), false);
                await f.Vm.OpenJoinByLinkAsync(row).WaitAsync(Limit);
                break;
        }
    }

    [Theory]
    [MemberData(nameof(PersonLaunches))]
    public async Task APersonsLaunch_IsAskedOnce_BeforeAnyClientStarts(PersonPath path, string answer)
    {
        var outcome = Enum.Parse<OneWindowOutcome>(answer);
        var launcher = new MainViewModelTests.RecordingSuccessLauncher();
        var f = Build(launcher);
        try
        {
            var row = await AltRowAsync(f);
            row.StatusText = "Closed";
            f.Set(MultiInstanceState.Off, NameHolder.Roblox, true);
            var asks = new List<OneWindowAsk>();
            var startedAtTheAsk = -1;
            var launchingAtTheAsk = true;
            f.Vm.OneWindowPrompt = (ask, _) =>
            {
                asks.Add(ask);
                startedAtTheAsk = launcher.Launches.Count;
                launchingAtTheAsk = row.IsLaunching;
                return outcome;
            };

            await ClickAsync(f, path, row);
            var goesOn = outcome != OneWindowOutcome.Cancel;
            if (goesOn)
            {
                await UntilAsync(() => launcher.Launches.Count > 0);
            }

            var asked = Assert.Single(asks);
            Assert.Equal(OneWindowReason.RobloxHoldsLock, asked.Reason);
            Assert.Equal(row.RenderName, Assert.Single(asked.AccountNames));
            Assert.Equal(1, asked.RequestedCount);
            Assert.Equal(0, startedAtTheAsk);
            Assert.False(launchingAtTheAsk);
            Assert.Equal(goesOn ? 1 : 0, launcher.Launches.Count);
            if (!goesOn)
            {
                Assert.Equal(string.Empty, row.StatusText);
                Assert.False(row.IsLaunching);
            }
        }
        finally { f.Cleanup(); }
    }

    [Theory]
    [InlineData(MultiInstanceState.Off, NameHolder.None, OneWindowReason.TurnedOff)]
    [InlineData(MultiInstanceState.Error, NameHolder.None, OneWindowReason.LockLost)]
    public async Task TheQuestion_CarriesTheReason(MultiInstanceState state, NameHolder holder, OneWindowReason reason)
    {
        var f = Build(new MainViewModelTests.RecordingSuccessLauncher());
        try
        {
            var row = await AltRowAsync(f);
            f.Set(state, holder, true);
            var asks = new List<OneWindowAsk>();
            f.Vm.OneWindowPrompt = (ask, _) => { asks.Add(ask); return OneWindowOutcome.Cancel; };

            await ClickAsync(f, PersonPath.LibraryPlay, row);

            Assert.Equal(reason, Assert.Single(asks).Reason);
        }
        finally { f.Cleanup(); }
    }

    [Theory]
    [MemberData(nameof(OutsideTheState))]
    public async Task APersonsLaunch_OutsideTheState_IsNotAsked(MultiInstanceState state, NameHolder holder, bool[] clients)
    {
        var launcher = new MainViewModelTests.RecordingSuccessLauncher();
        var f = Build(launcher);
        try
        {
            var row = await AltRowAsync(f);
            f.Set(state, holder, clients);
            var asked = 0;
            f.Vm.OneWindowPrompt = (_, _) => { asked++; return OneWindowOutcome.Cancel; };

            await ClickAsync(f, PersonPath.LibraryPlay, row);

            Assert.Equal(0, asked);
            Assert.Single(launcher.Launches);
        }
        finally { f.Cleanup(); }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]  // nothing wired yet (App does that): every recovery reports failure
    public async Task TheQuestionsRecovery_ReachesTheViewModelsSeams(bool wired)
    {
        var f = Build(new MainViewModelTests.RecordingSuccessLauncher());
        try
        {
            var row = await AltRowAsync(f);
            f.Set(MultiInstanceState.Off, NameHolder.Roblox, true);
            var calls = new List<string>();
            if (wired)
            {
                f.Vm.RecoverMultiInstance = closeFirst => { calls.Add($"recover:{closeFirst}"); return Task.FromResult(true); };
                f.Vm.TurnMultiInstanceOn = () => { calls.Add("turnOn"); return Task.FromResult(true); };
            }

            var results = new List<bool>();
            NameHolder? holderNow = null;
            f.Vm.OneWindowPrompt = (_, recovery) =>
            {
                results.Add(recovery.CloseRobloxAndRecover().Result);
                results.Add(recovery.Retry().Result);
                results.Add(recovery.TurnOn().Result);
                holderNow = recovery.HolderNow();
                return OneWindowOutcome.Cancel;
            };

            await ClickAsync(f, PersonPath.LibraryPlay, row);

            Assert.Equal([wired, wired, wired], results);
            Assert.Equal(wired ? ["recover:True", "recover:False", "turnOn"] : Array.Empty<string>(), calls);
            Assert.Equal(NameHolder.Roblox, holderNow);
        }
        finally { f.Cleanup(); }
    }

    // ---- Before the tray has said anything ---------------------------------------------------------

    [Fact]
    public void BeforeTheTraysFirstStatus_TheStateIsUnknown_AndNothingIsAskedOrRefused()
    {
        var f = Build(new MainViewModelTests.RecordingSuccessLauncher());
        try
        {
            // Plugins start before the tray's first status: the lock can be held while the field still says Off.
            f.Probe.Players.Add(Windowed(900));

            Assert.IsType<OneWindowVerdict.Go>(f.Vm.CheckOneWindow(LaunchOrigin.Person));
            Assert.IsType<OneWindowVerdict.Go>(f.Vm.CheckOneWindow(LaunchOrigin.Automatic));

            f.Tray.RaiseStatus(MultiInstanceState.Off);

            Assert.IsType<OneWindowVerdict.Ask>(f.Vm.CheckOneWindow(LaunchOrigin.Person));
            Assert.IsType<OneWindowVerdict.Refuse>(f.Vm.CheckOneWindow(LaunchOrigin.Automatic));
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
