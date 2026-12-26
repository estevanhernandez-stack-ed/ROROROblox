using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using Microsoft.Extensions.Logging;
using ROROROblox.App.Localization;
using ROROROblox.App.Modals;
using ROROROblox.App.Notices;
using ROROROblox.App.ViewModels;
using ROROROblox.Core;
using ROROROblox.Core.Diagnostics;
using ROROROblox.Tests.Rendering;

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
            memoryWatchdog: new MainViewModelTests.SpyMemoryWatchdog(),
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

    // ---- A batch is asked once (item 8) -------------------------------------------------------------

    /// <summary>Records whose cookie each launch used: the cookie is the account's name here.</summary>
    private sealed class CookieLauncher : IRobloxLauncher
    {
        public List<string> Accounts { get; } = [];

        public Task<LaunchResult> LaunchAsync(string cookie, LaunchTarget target, int? fpsCap = null, long? browserTrackerId = null)
        {
            Accounts.Add(cookie);
            return Task.FromResult<LaunchResult>(new LaunchResult.Started(6000 + Accounts.Count, DateTimeOffset.UtcNow));
        }

        public Task<LaunchResult> LaunchAsync(string cookie, string? placeUrl = null, int? fpsCap = null, long? browserTrackerId = null)
            => throw new NotImplementedException();
    }

    public enum BatchPath { LaunchAll, SquadLaunch }

    public static TheoryData<BatchPath, string> BatchAnswers()
    {
        var data = new TheoryData<BatchPath, string>();
        foreach (var path in Enum.GetValues<BatchPath>())
        {
            foreach (var outcome in Enum.GetNames<OneWindowOutcome>())
            {
                data.Add(path, outcome);
            }
        }

        return data;
    }

    private static async Task<List<AccountSummary>> RowsAsync(Fixture f, params string[] names)
    {
        var rows = new List<AccountSummary>();
        foreach (var name in names)
        {
            var row = new AccountSummary(await f.Store.AddAsync(name, "", name)) { RobloxUserId = rows.Count + 1 };
            rows.Add(row);
            f.Vm.Accounts.Add(row);
        }

        f.Vm.InterLaunchThrottle = TimeSpan.Zero;
        return rows;
    }

    private static Task BatchAsync(Fixture f, BatchPath path) => (path == BatchPath.LaunchAll
        ? f.Vm.LaunchAllForTestAsync()
        : f.Vm.SquadLaunchAsync(new LaunchTarget.PrivateServer(5, "code", PrivateServerCodeKind.LinkCode))).WaitAsync(Limit);

    [Theory]
    [MemberData(nameof(BatchAnswers))]
    public async Task ABatch_IsAskedOnce_BeforeItsFirstLaunch(BatchPath path, string answer)
    {
        var outcome = Enum.Parse<OneWindowOutcome>(answer);
        var launcher = new CookieLauncher();
        var f = Build(launcher);
        try
        {
            var rows = await RowsAsync(f, "One", "Two", "Three", "Four");
            f.Set(MultiInstanceState.Off, NameHolder.Roblox, true);
            f.Vm.StatusBanner = "before";
            var asks = new List<OneWindowAsk>();
            var startedAtTheAsk = -1;
            f.Vm.OneWindowPrompt = (ask, _) =>
            {
                asks.Add(ask);
                startedAtTheAsk = launcher.Accounts.Count;
                return outcome;
            };

            await BatchAsync(f, path);

            var asked = Assert.Single(asks);
            Assert.Equal(OneWindowReason.RobloxHoldsLock, asked.Reason);
            Assert.Equal(rows.Select(r => r.RenderName), asked.AccountNames);
            Assert.Equal(4, asked.RequestedCount);
            Assert.Equal(0, startedAtTheAsk);
            var cut = Loc.Format("OneWindow_BatchCut", rows[0].RenderName, 3);
            switch (outcome)
            {
                case OneWindowOutcome.Recovered:
                    Assert.Equal(["One", "Two", "Three", "Four"], launcher.Accounts);
                    Assert.NotEqual(cut, f.Vm.StatusBanner);
                    break;
                case OneWindowOutcome.LaunchAnyway:
                    Assert.Equal(["One"], launcher.Accounts);
                    Assert.Equal(cut, f.Vm.StatusBanner);
                    break;
                default:
                    Assert.Empty(launcher.Accounts);
                    Assert.Equal("before", f.Vm.StatusBanner);
                    Assert.All(rows, r => Assert.False(r.IsLaunching));
                    break;
            }
        }
        finally { f.Cleanup(); }
    }

    public static TheoryData<BatchPath, MultiInstanceState, NameHolder, bool[]> BatchesOutsideTheState()
    {
        var data = new TheoryData<BatchPath, MultiInstanceState, NameHolder, bool[]>();
        foreach (var path in Enum.GetValues<BatchPath>())
        {
            data.Add(path, MultiInstanceState.On, NameHolder.None, [true]);
            data.Add(path, MultiInstanceState.Off, NameHolder.CompatibleTool, [true]);
            data.Add(path, MultiInstanceState.Off, NameHolder.Roblox, []);
            data.Add(path, MultiInstanceState.Off, NameHolder.Roblox, [false]);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(BatchesOutsideTheState))]
    public async Task ABatch_OutsideTheState_IsNotAsked(BatchPath path, MultiInstanceState state, NameHolder holder, bool[] clients)
    {
        var launcher = new CookieLauncher();
        var f = Build(launcher);
        try
        {
            await RowsAsync(f, "One", "Two");
            f.Set(state, holder, clients);
            var asked = 0;
            f.Vm.OneWindowPrompt = (_, _) => { asked++; return OneWindowOutcome.Cancel; };

            await BatchAsync(f, path);

            Assert.Equal(0, asked);
            Assert.Equal(["One", "Two"], launcher.Accounts);
        }
        finally { f.Cleanup(); }
    }

    [Theory]
    [InlineData(BatchPath.LaunchAll)]
    [InlineData(BatchPath.SquadLaunch)]
    public async Task ABatchOfOne_LaunchedAnyway_SaysNothingWasLeftOut(BatchPath path)
    {
        var launcher = new CookieLauncher();
        var f = Build(launcher);
        try
        {
            var rows = await RowsAsync(f, "One");
            f.Set(MultiInstanceState.Off, NameHolder.Roblox, true);
            var asks = new List<OneWindowAsk>();
            f.Vm.OneWindowPrompt = (ask, _) => { asks.Add(ask); return OneWindowOutcome.LaunchAnyway; };

            await BatchAsync(f, path);

            Assert.Equal(1, Assert.Single(asks).RequestedCount);
            Assert.Equal(["One"], launcher.Accounts);
            Assert.NotEqual(Loc.Format("OneWindow_BatchCut", rows[0].RenderName, 0), f.Vm.StatusBanner);
        }
        finally { f.Cleanup(); }
    }

    /// <summary>A join-via-friend row listed first can't join on its own, so the one window goes to the first
    /// account the batch would have launched.</summary>
    [Theory]
    [InlineData(BatchPath.LaunchAll)]
    [InlineData(BatchPath.SquadLaunch)]
    public async Task ABatchLaunchedAnyway_TakesTheFirstAccountItWouldHaveLaunched(BatchPath path)
    {
        var launcher = new CookieLauncher();
        var f = Build(launcher);
        try
        {
            var rows = await RowsAsync(f, "Main", "Follower", "Direct");
            rows[0].IsSelected = false;
            rows[1].JoinViaFriend = true;
            f.Set(MultiInstanceState.Off, NameHolder.Roblox, true);
            f.Vm.FlaggedLaunchPrompt = _ => throw new InvalidOperationException("must not ask");
            f.Vm.OneWindowPrompt = (_, _) => OneWindowOutcome.LaunchAnyway;

            await BatchAsync(f, path);

            Assert.Equal(["Direct"], launcher.Accounts);
            Assert.Equal(Loc.Format("OneWindow_BatchCut", rows[2].RenderName, 1), f.Vm.StatusBanner);
        }
        finally { f.Cleanup(); }
    }

    /// <summary>The one account a cut batch keeps fails to start: the banner must not say it was launched.</summary>
    [Theory]
    [InlineData(BatchPath.LaunchAll)]
    [InlineData(BatchPath.SquadLaunch)]
    public async Task ABatchLaunchedAnyway_WhoseOneLaunchFails_DoesNotSayItLaunched(BatchPath path)
    {
        var launcher = new FailsOnceLauncher();
        var f = Build(launcher);
        try
        {
            var rows = await RowsAsync(f, "One", "Two");
            rows[0].StampLaunched(DateTimeOffset.UtcNow.AddDays(-1)); // launched before: that is not this launch
            f.Set(MultiInstanceState.Off, NameHolder.Roblox, true);
            f.Vm.OneWindowPrompt = (_, _) => OneWindowOutcome.LaunchAnyway;

            await BatchAsync(f, path);

            Assert.Equal(1, launcher.Calls);
            Assert.NotEqual(Loc.Format("OneWindow_BatchCut", rows[0].RenderName, 1), f.Vm.StatusBanner);
            Assert.NotEmpty(rows[0].StatusText); // the failure is what the person is shown
        }
        finally { f.Cleanup(); }
    }

    // ---- Recycle checks before it stops anything (item 9) -------------------------------------------

    /// <summary>A running alt: its client is tracked and has a window.</summary>
    private static async Task<AccountSummary> RunningAltAsync(Fixture f, params bool[] otherClientsHaveWindows)
    {
        var alt = await AltRowAsync(f);
        f.Tracker.AttachedMap[alt.Id] = new TrackedProcess(AltPid, DateTimeOffset.UtcNow);
        f.Set(MultiInstanceState.Off, NameHolder.Roblox, otherClientsHaveWindows);
        f.Probe.Players.Add(Windowed(AltPid));
        return alt;
    }

    [Fact]
    public async Task Recycle_WhenTheOnlyGameWindowIsItsOwn_IsNotAsked()
    {
        var launcher = new MainViewModelTests.RecordingSuccessLauncher();
        var f = Build(launcher);
        try
        {
            var alt = await RunningAltAsync(f, false); // a tray client beside it: no window
            var asked = 0;
            f.Vm.OneWindowPrompt = (_, _) => { asked++; return OneWindowOutcome.Cancel; };

            Assert.True(await f.Vm.RecycleAccountAsync(alt).WaitAsync(Limit));

            Assert.Equal(0, asked);
            Assert.Equal(alt.Id, Assert.Single(f.Stopper.StoppedAccountIds));
            Assert.Single(launcher.Launches);
        }
        finally { f.Cleanup(); }
    }

    [Theory]
    [InlineData(nameof(OneWindowOutcome.Recovered))]
    [InlineData(nameof(OneWindowOutcome.LaunchAnyway))]
    [InlineData(nameof(OneWindowOutcome.Cancel))]
    public async Task Recycle_WithAnotherAccountsWindowOpen_AsksBeforeItStops(string answer)
    {
        var outcome = Enum.Parse<OneWindowOutcome>(answer);
        var launcher = new MainViewModelTests.RecordingSuccessLauncher();
        var f = Build(launcher);
        try
        {
            var alt = await RunningAltAsync(f, true);
            alt.StatusText = "In game";
            var asks = new List<OneWindowAsk>();
            var stoppedAtTheAsk = -1;
            f.Vm.OneWindowPrompt = (ask, _) =>
            {
                asks.Add(ask);
                stoppedAtTheAsk = f.Stopper.StoppedAccountIds.Count;
                return outcome;
            };

            var recycled = await f.Vm.RecycleAccountAsync(alt).WaitAsync(Limit);

            var asked = Assert.Single(asks); // once: the relaunch does not ask again
            Assert.Equal(OneWindowReason.RobloxHoldsLock, asked.Reason);
            Assert.Equal(alt.RenderName, Assert.Single(asked.AccountNames));
            Assert.Equal(1, asked.RequestedCount);
            Assert.Equal(0, stoppedAtTheAsk);
            var goesOn = outcome != OneWindowOutcome.Cancel;
            Assert.Equal(goesOn, recycled);
            Assert.Equal(goesOn ? 1 : 0, f.Stopper.StoppedAccountIds.Count);
            Assert.Equal(goesOn ? 1 : 0, launcher.Launches.Count);
            if (!goesOn)
            {
                Assert.Equal("In game", alt.StatusText); // its client runs on: nothing to take off the row
            }
        }
        finally { f.Cleanup(); }
    }

    // ---- The warning's buttons, wired as the app wires them (item 7) -------------------------------

    private sealed class NamedMutex : IMutexHolder
    {
        public NameHolder Holder;
        public bool IsHeld => false;
        public string MutexName => "test";
        public event EventHandler? MutexLost { add { } remove { } }
        public bool Acquire() => false;
        public void Release() { }
        public bool IsHeldElsewhere() => Holder != NameHolder.None;
        public NameHolder HeldElsewhereBy() => Holder;
        public MutexAcquireOutcome TryAcquire() => MutexAcquireOutcome.HeldByRoblox;
        public Task<MutexAcquireOutcome> TryAcquireWithRetryAsync(TimeSpan timeout, TimeSpan interval, CancellationToken cancellationToken = default)
            => Task.FromResult(MutexAcquireOutcome.HeldByRoblox);
        public void Dispose() { }
    }

    /// <summary>What the lock-taking work does when a button calls it.</summary>
    public enum Lock { Taken, StillHeld, Throws }

    /// <summary>
    /// The real warning window over the recoveries the view model builds and the app wires, with the two pieces
    /// of work that touch the singleton faked. The button is pressed for real; a failure must leave the window up.
    /// </summary>
    [WindowRenderTheory]
    [InlineData("CloseRobloxButton", Lock.Taken)]
    [InlineData("CloseRobloxButton", Lock.StillHeld)]
    [InlineData("CloseRobloxButton", Lock.Throws)]
    [InlineData("RetryButton", Lock.Taken)]
    [InlineData("RetryButton", Lock.StillHeld)]
    [InlineData("RetryButton", Lock.Throws)]
    [InlineData("TurnOnButton", Lock.Taken)]
    [InlineData("TurnOnButton", Lock.StillHeld)]
    [InlineData("TurnOnButton", Lock.Throws)]
    public async Task APressedButton_TakesTheLockBack_AndTheSameClickLaunches(string button, Lock result)
    {
        var launcher = new MainViewModelTests.RecordingSuccessLauncher();
        var f = Build(launcher);
        try
        {
            var alt = await AltRowAsync(f);
            var turnedOff = button == "TurnOnButton";
            var mutex = new NamedMutex();
            var recoveries = new List<bool>();
            var turnOns = 0;
            bool Work()
            {
                if (result == Lock.Throws) throw new InvalidOperationException("boom");
                if (result == Lock.StillHeld) return false;
                f.Tray.RaiseStatus(MultiInstanceState.On);
                return true;
            }

            App.App.WireOneWindowRecovery(f.Vm, mutex,
                closeRobloxFirst => { recoveries.Add(closeRobloxFirst); return Task.FromResult(Work()); },
                () => { turnOns++; return Work(); },
                log: null);
            mutex.Holder = turnedOff ? NameHolder.None : NameHolder.Roblox;
            f.Tray.RaiseStatus(MultiInstanceState.Off);
            f.Probe.Players.Add(Windowed(900));
            f.Vm.SetContested(true);

            var stayedOpen = false;
            string? statusLine = null;
            f.Vm.OneWindowPrompt = (ask, recovery) => ShowAndPress(ask, recovery, button, w =>
            {
                stayedOpen = w.IsVisible;
                statusLine = w.IsVisible ? ((TextBlock)w.FindName("StatusLine")).Text : null;
            });

            f.Vm.LaunchAccountCommand.Execute(alt);
            if (result == Lock.Taken)
            {
                await UntilAsync(() => launcher.Launches.Count == 1);
            }

            Assert.Equal(result == Lock.Taken ? 1 : 0, launcher.Launches.Count);
            Assert.Equal(result != Lock.Taken, stayedOpen);
            Assert.Equal(result == Lock.Taken ? null : Loc.Get(turnedOff ? "OneWindow_TurnOnFailed" : "OneWindow_StillHeld"), statusLine);
            Assert.Equal(turnedOff ? [] : [button == "CloseRobloxButton"], recoveries);
            Assert.Equal(turnedOff ? 1 : 0, turnOns);
            // The banner comes down with a recovery, as it does from the banner's own buttons.
            if (!turnedOff)
            {
                Assert.Equal(result == Lock.Taken, f.Vm.ContestedBannerText.Length == 0);
            }
        }
        finally { f.Cleanup(); }
    }

    private static OneWindowOutcome ShowAndPress(OneWindowAsk ask, OneWindowRecovery recovery, string button,
        Action<OneWindowLaunchWindow> after) =>
        WindowRenderHost.Run(() =>
        {
            var w = new OneWindowLaunchWindow(ask, recovery)
            {
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = -10000,
                Top = -10000,
                ShowActivated = false,
            };
            Exception? failure = null;
            w.ContentRendered += (_, _) => _ = w.Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
            {
                try
                {
                    var pressed = (Button)w.FindName(button);
                    Assert.True(pressed.IsVisible && pressed.IsEnabled, $"{button} is not clickable");
                    pressed.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                    WindowRenderHost.DrainQueue();
                    after(w);
                }
                catch (Exception ex) { failure = ex; }
                finally { if (w.IsVisible) w.Close(); }
            }));
            w.ShowDialog();
            if (failure is not null)
            {
                throw new InvalidOperationException(failure.Message, failure);
            }

            return w.Outcome;
        }, "one-window warning, wired");

    [Theory]
    [InlineData(NameHolder.Roblox)]
    [InlineData(NameHolder.CompatibleTool)]
    public void TheWiredProbe_AsksTheSingletonWhoHoldsTheName(NameHolder holder)
    {
        var f = Build(new MainViewModelTests.RecordingSuccessLauncher());
        try
        {
            var mutex = new NamedMutex();
            App.App.WireOneWindowRecovery(f.Vm, mutex, _ => Task.FromResult(false), () => false, log: null);
            mutex.Holder = holder; // read when asked, not when wired

            Assert.Equal(holder, f.Vm.NameHolderProbe());
        }
        finally { f.Cleanup(); }
    }

    // ---- The row text of a wait that is over -------------------------------------------------------

    public enum WaitEnd { BackInGame, TurnedOff, StateEnds }

    [Theory]
    [InlineData(WaitEnd.BackInGame)]
    [InlineData(WaitEnd.TurnedOff)]
    [InlineData(WaitEnd.StateEnds)]
    public async Task AWaitThatIsOver_TakesItsRowTextWithIt(WaitEnd end)
    {
        var launcher = new MainViewModelTests.RecordingSuccessLauncher();
        var f = Build(launcher);
        try
        {
            var t0 = DateTimeOffset.UtcNow;
            var alt = await DroppedAltAsync(f, t0);
            f.Set(MultiInstanceState.Off, NameHolder.Roblox, true);
            await f.Vm.RunAutoRejoinAsync(t0.AddMinutes(4)).WaitAsync(Limit);
            Assert.Equal(Loc.Get("OneWindow_RowHeld"), alt.StatusText);

            var textAtStop = "not stopped";
            var exit = f.Vm.WaitForClientExitAsync;
            f.Vm.WaitForClientExitAsync = id =>
            {
                textAtStop = alt.StatusText;
                return exit(id);
            };
            switch (end)
            {
                case WaitEnd.BackInGame:
                    f.Vm.ApplyPresence(P(alt.Id, true, t0.AddMinutes(4.2)));
                    break;
                case WaitEnd.TurnedOff:
                    alt.AutoRejoin = false;
                    break;
                default:
                    f.Set(MultiInstanceState.On, NameHolder.None, true);
                    break;
            }

            await f.Vm.RunAutoRejoinAsync(t0.AddMinutes(4.5)).WaitAsync(Limit);

            Assert.NotEqual(Loc.Get("OneWindow_RowHeld"), alt.StatusText);
            if (end == WaitEnd.StateEnds)
            {
                Assert.Equal(string.Empty, textAtStop); // gone before the stop, not only once the launch writes over it
            }
        }
        finally { f.Cleanup(); }
    }

    [Fact]
    public async Task AWaitThatIsOver_LeavesAnyOtherRowTextAlone()
    {
        var f = Build(new MainViewModelTests.RecordingSuccessLauncher());
        try
        {
            var t0 = DateTimeOffset.UtcNow;
            var alt = await DroppedAltAsync(f, t0);
            f.Set(MultiInstanceState.Off, NameHolder.Roblox, true);
            await f.Vm.RunAutoRejoinAsync(t0.AddMinutes(4)).WaitAsync(Limit);
            alt.StatusText = "something newer";

            f.Vm.ApplyPresence(P(alt.Id, true, t0.AddMinutes(4.2)));
            await f.Vm.RunAutoRejoinAsync(t0.AddMinutes(4.5)).WaitAsync(Limit);

            Assert.Equal("something newer", alt.StatusText);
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
