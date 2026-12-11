using System.IO;
using ROROROblox.App.Plugins;
using ROROROblox.App.Plugins.Adapters;
using ROROROblox.App.ViewModels;
using ROROROblox.Core;
using ROROROblox.Core.Diagnostics;
using ROROROblox.Core.Discord;

namespace ROROROblox.Tests;

/// <summary>
/// Roadmap Now 1, item 7: nothing automatic launches an account while Roblox's human check stands
/// between it and a game. Auto-rejoin holds, a relaunch auto-rejoin owes is not made, a plugin's
/// launch is refused with a code, and Launch All leaves the account out and counts it. A person's own
/// click still launches, and a join lifts every hold. Each test has a twin without the check, so a
/// hold that is removed shows up as a launch.
/// </summary>
public class CheckPendingHoldTests
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);

    private sealed class InlineUi : IUiDispatcher
    {
        public void Invoke(Action action) => action();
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

    private static void Cleanup(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch (IOException) { }
    }

    private static AccountPresenceEventArgs P(Guid id, bool inGame, DateTimeOffset at) =>
        inGame ? new(id, UserPresenceType.InGame, 5, "Game", at, new ServerInstance(5, "job-1"))
               : new(id, UserPresenceType.Offline, null, null, at);

    private static LandingState CheckWaiting(DateTimeOffset at) => new(LandingKind.CheckWaiting) { AtUtc = at };

    private static LandingChange Says(AccountSummary row, LandingState state, bool stale = false) => new(row.Id, state, stale);

    private static LandingChange Joined(AccountSummary row) => new(row.Id, LandingState.None, Stale: false);

    // ---- The three states that count, and the two that do not ------------------------------------

    [Fact]
    public void TheRow_IsCheckPending_ForACheck_ARefusedJoin_AndADropAfterACheck_Only()
    {
        var row = new AccountSummary(new Account(Guid.NewGuid(), "Alt", "", DateTimeOffset.UnixEpoch, null));
        Assert.False(row.CheckPending);

        foreach (var held in new[]
                 {
                     new LandingState(LandingKind.CheckWaiting),
                     new LandingState(LandingKind.JoinRefused),
                     new LandingState(LandingKind.Dropped) { Code = 278, AfterCheck = true },
                 })
        {
            row.Landing = held;
            Assert.True(row.CheckPending, held.ToString());
        }

        foreach (var free in new[]
                 {
                     new LandingState(LandingKind.Dropped) { Code = 277 },
                     new LandingState(LandingKind.ConnectionLost),
                     LandingState.None,
                 })
        {
            row.Landing = free;
            Assert.False(row.CheckPending, free.ToString());
        }
    }

    [Fact]
    public void TheRow_SaysWhenTheHoldBeginsAndEnds_AndNotInBetween()
    {
        var row = new AccountSummary(new Account(Guid.NewGuid(), "Alt", "", DateTimeOffset.UnixEpoch, null));
        var raised = new List<string?>();
        row.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

        row.Landing = new LandingState(LandingKind.JoinRefused);
        row.Landing = new LandingState(LandingKind.CheckWaiting);   // still held: no second notice
        row.Landing = LandingState.None;

        Assert.Equal(2, raised.Count(n => n == nameof(AccountSummary.CheckPending)));
        Assert.Equal(3, raised.Count(n => n == nameof(AccountSummary.Landing)));
    }

    // ---- The monitor ------------------------------------------------------------------------------

    private static AutoRejoinCandidate Candidate(Guid id, bool inGame, bool checkPending) =>
        new(id, Enabled: true, IsMain: false, IsRunning: true, InGame: inGame, CurrentServer: null,
            StopInProgress: false, PresenceKnown: true, CheckPending: checkPending);

    [Theory]
    [InlineData(true)]   // was in a game, then stopped at a check: the 3-minute limit
    [InlineData(false)]  // never joined since launch: the 5-minute first-join grace
    public void TheMonitor_NeverRejoinsACheckPendingAccount_AndDoesRejoinTheSameAccountWithoutTheCheck(bool everInGame)
    {
        var t0 = new DateTimeOffset(2026, 12, 9, 23, 50, 0, TimeSpan.Zero);
        foreach (var checkPending in new[] { true, false })
        {
            var monitor = new AutoRejoinMonitor();
            var id = Guid.NewGuid();
            if (everInGame)
            {
                Assert.Empty(monitor.Tick(t0.AddMinutes(-1), [Candidate(id, inGame: true, checkPending: false)]));
            }

            var actions = new List<AutoRejoinAction>();
            foreach (var minutes in new[] { 0.0, 1, 3, 3.5, 5, 5.5, 30, 180 })
            {
                actions.AddRange(monitor.Tick(t0.AddMinutes(minutes), [Candidate(id, inGame: false, checkPending)]));
            }

            if (checkPending)
            {
                Assert.Empty(actions);
            }
            else
            {
                Assert.Contains(actions, a => a is AutoRejoinAction.Rejoin);
            }
        }
    }

    [Fact]
    public void TheMonitor_DoesNotCountTimeAtACheck_AsOutOfGameTime_OnceItClears()
    {
        var monitor = new AutoRejoinMonitor();
        var id = Guid.NewGuid();
        var t0 = new DateTimeOffset(2026, 12, 9, 23, 50, 0, TimeSpan.Zero);

        Assert.Empty(monitor.Tick(t0, [Candidate(id, inGame: true, checkPending: false)]));
        Assert.Empty(monitor.Tick(t0.AddMinutes(1), [Candidate(id, inGame: false, checkPending: true)]));
        Assert.Empty(monitor.Tick(t0.AddMinutes(11), [Candidate(id, inGame: false, checkPending: true)]));

        // The check is gone and it is still not in a game. One minute had passed before the check and
        // ten at it: the clock reads one minute, not eleven.
        Assert.Empty(monitor.Tick(t0.AddMinutes(11.5), [Candidate(id, inGame: false, checkPending: false)]));
        Assert.Empty(monitor.Tick(t0.AddMinutes(13), [Candidate(id, inGame: false, checkPending: false)]));
        Assert.IsType<AutoRejoinAction.Rejoin>(
            Assert.Single(monitor.Tick(t0.AddMinutes(14), [Candidate(id, inGame: false, checkPending: false)])));
    }

    // ---- Auto-rejoin through the view model -------------------------------------------------------

    private static async Task<AccountSummary> RunningAltAsync(
        MainViewModel vm, IAccountStore store, MainViewModelTests.FakeRobloxProcessTracker tracker, DateTimeOffset t0)
    {
        await store.AddAsync("Main", "", "m"); // the first saved account is the main, which is never rejoined
        var alt = new AccountSummary(await store.AddAsync("Alt", "", "c")) { AutoRejoin = true, RobloxUserId = 2 };
        vm.Accounts.Add(alt);
        vm.WaitForClientExitAsync = id =>
        {
            tracker.RaiseExited(new RobloxProcessEventArgs(id, 4242));
            return Task.CompletedTask;
        };
        tracker.RaiseAttached(new RobloxProcessEventArgs(alt.Id, 4242));
        vm.ApplyPresence(P(alt.Id, true, t0));
        await vm.RunAutoRejoinAsync(t0).WaitAsync(Limit);
        vm.ApplyPresence(P(alt.Id, false, t0.AddMinutes(1)));
        return alt;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]   // an event already old when it was read raises nothing, and still holds
    public async Task AutoRejoin_NeitherStopsNorRelaunches_AnAccountStoppedAtACheck(bool stale)
    {
        var launcher = new MainViewModelTests.RecordingSuccessLauncher();
        var stopper = new MainViewModelTests.FakeRobloxInstanceStopper();
        var (vm, store, tracker, path) = MainViewModelTests.Build(launcher, instanceStopper: stopper, uiDispatcher: new InlineUi());
        try
        {
            var t0 = DateTimeOffset.UtcNow;
            var alt = await RunningAltAsync(vm, store, tracker, t0);

            vm.ApplyLanding(Says(alt, CheckWaiting(t0.AddMinutes(1)), stale));
            Assert.True(alt.CheckPending);

            foreach (var minutes in new[] { 1.5, 4, 6, 30, 180 })
            {
                await vm.RunAutoRejoinAsync(t0.AddMinutes(minutes)).WaitAsync(Limit);
            }

            Assert.Empty(stopper.StoppedAccountIds);
            Assert.Empty(launcher.Launches);
            Assert.True(alt.AutoRejoin); // held, not paused: the window is still open and nothing was stopped
        }
        finally { Cleanup(path); }
    }

    [Fact]
    public async Task AutoRejoin_TheSameAccountWithNoCheck_IsStoppedAndRelaunched()
    {
        var launcher = new MainViewModelTests.RecordingSuccessLauncher();
        var stopper = new MainViewModelTests.FakeRobloxInstanceStopper();
        var (vm, store, tracker, path) = MainViewModelTests.Build(launcher, instanceStopper: stopper, uiDispatcher: new InlineUi());
        try
        {
            var t0 = DateTimeOffset.UtcNow;
            var alt = await RunningAltAsync(vm, store, tracker, t0);

            await vm.RunAutoRejoinAsync(t0.AddMinutes(4)).WaitAsync(Limit);

            Assert.Equal(alt.Id, Assert.Single(stopper.StoppedAccountIds));
            Assert.Single(launcher.Launches);
        }
        finally { Cleanup(path); }
    }

    [Fact]
    public async Task AJoin_LiftsTheHold_AndTheNextDropIsRejoinedAgain()
    {
        var launcher = new MainViewModelTests.RecordingSuccessLauncher();
        var stopper = new MainViewModelTests.FakeRobloxInstanceStopper();
        var (vm, store, tracker, path) = MainViewModelTests.Build(launcher, instanceStopper: stopper, uiDispatcher: new InlineUi());
        try
        {
            var t0 = DateTimeOffset.UtcNow;
            var alt = await RunningAltAsync(vm, store, tracker, t0);
            vm.ApplyLanding(Says(alt, CheckWaiting(t0.AddMinutes(1))));
            await vm.RunAutoRejoinAsync(t0.AddMinutes(20)).WaitAsync(Limit);
            Assert.Empty(stopper.StoppedAccountIds);

            // The person cleared the check and the client joined.
            vm.ApplyLanding(Joined(alt));
            Assert.False(alt.CheckPending);
            vm.ApplyPresence(P(alt.Id, true, t0.AddMinutes(21)));
            await vm.RunAutoRejoinAsync(t0.AddMinutes(21)).WaitAsync(Limit);

            // Later it drops for an ordinary reason: auto-rejoin does its job again.
            vm.ApplyPresence(P(alt.Id, false, t0.AddMinutes(22)));
            await vm.RunAutoRejoinAsync(t0.AddMinutes(26)).WaitAsync(Limit);

            Assert.Equal(alt.Id, Assert.Single(stopper.StoppedAccountIds));
            Assert.Single(launcher.Launches);
        }
        finally { Cleanup(path); }
    }

    [Fact]
    public async Task ARejoinAlreadyUnderWay_WhoseExitReadNamesTheCheck_IsNotRelaunched_AndThePauseSaysWhy()
    {
        var launcher = new MainViewModelTests.RecordingSuccessLauncher();
        var stopper = new MainViewModelTests.FakeRobloxInstanceStopper();
        var (vm, store, tracker, path) = MainViewModelTests.Build(launcher, instanceStopper: stopper, uiDispatcher: new InlineUi());
        try
        {
            var raised = new List<AlertTrigger>();
            vm.AlertsRaised += (_, triggers) => raised.AddRange(triggers);
            var t0 = DateTimeOffset.UtcNow;
            var alt = await RunningAltAsync(vm, store, tracker, t0);

            // The tick decides with no check on record. The stop lands, the client exits, and the last
            // read of its log is the one that finds the refused join.
            vm.WaitForClientExitAsync = id =>
            {
                tracker.RaiseExited(new RobloxProcessEventArgs(id, 4242));
                vm.ApplyLanding(Says(alt, new LandingState(LandingKind.JoinRefused) { AtUtc = t0.AddMinutes(4) }));
                return Task.CompletedTask;
            };

            await vm.RunAutoRejoinAsync(t0.AddMinutes(4)).WaitAsync(Limit);

            Assert.Equal(alt.Id, Assert.Single(stopper.StoppedAccountIds));
            Assert.Empty(launcher.Launches);

            var paused = Assert.Single(raised, t => t.Kind == AlertKind.AutoRejoinPaused);
            Assert.Equal(AutoRejoinPauseReason.HumanCheck, paused.PauseReason);
            Assert.Equal(LandingKind.JoinRefused, paused.Reason?.Kind);
            Assert.False(alt.AutoRejoin);
            Assert.False((await store.ListAsync()).Single(a => a.Id == alt.Id).AutoRejoin);

            // And it stays that way: no later pass brings the client back.
            await vm.RunAutoRejoinAsync(t0.AddMinutes(5)).WaitAsync(Limit);
            await vm.RunAutoRejoinAsync(t0.AddMinutes(30)).WaitAsync(Limit);
            Assert.Empty(launcher.Launches);
            Assert.Single(raised, t => t.Kind == AlertKind.AutoRejoinPaused);
        }
        finally { Cleanup(path); }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]  // the twin: with no check the owed relaunch is made
    public async Task ARelaunchAutoRejoinOwes_IsDropped_WhenACheckTurnsUp(bool checkTurnsUp)
    {
        var launcher = new FailsOnceLauncher();
        var stopper = new MainViewModelTests.FakeRobloxInstanceStopper();
        var (vm, store, tracker, path) = MainViewModelTests.Build(launcher, instanceStopper: stopper, uiDispatcher: new InlineUi());
        try
        {
            var raised = new List<AlertTrigger>();
            vm.AlertsRaised += (_, triggers) => raised.AddRange(triggers);
            var t0 = DateTimeOffset.UtcNow;
            var alt = await RunningAltAsync(vm, store, tracker, t0);

            await vm.RunAutoRejoinAsync(t0.AddMinutes(4)).WaitAsync(Limit);
            Assert.False(alt.IsRunning);
            Assert.Equal(1, launcher.Calls); // stopped, and the relaunch did not start: one is owed

            if (checkTurnsUp)
            {
                vm.ApplyLanding(Says(alt, CheckWaiting(t0.AddMinutes(4))));
            }

            await vm.RunAutoRejoinAsync(t0.AddMinutes(4.5)).WaitAsync(Limit);
            await vm.RunAutoRejoinAsync(t0.AddMinutes(5)).WaitAsync(Limit);

            if (checkTurnsUp)
            {
                Assert.Equal(1, launcher.Calls);
                var paused = Assert.Single(raised, t => t.Kind == AlertKind.AutoRejoinPaused);
                Assert.Equal(AutoRejoinPauseReason.HumanCheck, paused.PauseReason);
                Assert.Equal(LandingKind.CheckWaiting, paused.Reason?.Kind);
                Assert.False(alt.AutoRejoin);
            }
            else
            {
                Assert.Equal(2, launcher.Calls);
                Assert.DoesNotContain(raised, t => t.Kind == AlertKind.AutoRejoinPaused);
                Assert.True(alt.AutoRejoin);
            }
        }
        finally { Cleanup(path); }
    }

    [Fact]
    public async Task ACheckPendingClientThatCloses_IsNotPaused_AndRaisesNoSecondAlert()
    {
        // Auto-rejoin never relaunches a closed client, so there is nothing to pause: the check's own
        // alert already went out, and a join after the person's launch puts auto-rejoin back to work.
        var launcher = new MainViewModelTests.RecordingSuccessLauncher();
        var stopper = new MainViewModelTests.FakeRobloxInstanceStopper();
        var (vm, store, tracker, path) = MainViewModelTests.Build(launcher, instanceStopper: stopper, uiDispatcher: new InlineUi());
        try
        {
            var raised = new List<AlertTrigger>();
            vm.AlertsRaised += (_, triggers) => raised.AddRange(triggers);
            var t0 = DateTimeOffset.UtcNow;
            var alt = await RunningAltAsync(vm, store, tracker, t0);
            vm.ApplyLanding(Says(alt, CheckWaiting(t0)));
            Assert.Single(raised); // the check's alert

            tracker.RaiseExited(new RobloxProcessEventArgs(alt.Id, 4242));
            vm.ApplyPresence(P(alt.Id, false, t0.AddMinutes(2)));
            await vm.RunAutoRejoinAsync(t0.AddMinutes(10)).WaitAsync(Limit);

            Assert.Single(raised);
            Assert.True(alt.AutoRejoin);
            Assert.True(alt.CheckPending); // outlives the client, until a join
            Assert.Empty(launcher.Launches);
        }
        finally { Cleanup(path); }
    }

    // ---- A plugin's launch ------------------------------------------------------------------------

    public static TheoryData<string> PluginRoutes => new() { "default", "follow", "server" };

    private static Task<(bool ok, string? failureReason, int processId, string? reasonCode)> PluginLaunchAsync(
        MainViewModel vm, AccountSummary row, string route)
    {
        var adapter = new MainViewModelLaunchInvokerAdapter(vm);
        return route switch
        {
            "default" => adapter.RequestLaunchAsync(row.Id.ToString()),
            "follow" => adapter.RequestLaunchTargetAsync(row.Id.ToString(), null, followUserId: 987654),
            _ => adapter.RequestLaunchTargetAsync(row.Id.ToString(), null, null,
                new PluginGameInstance(8737899170, "0a1b2c3d-0000-4000-8000-000000000001")),
        };
    }

    [Theory]
    [MemberData(nameof(PluginRoutes))]
    public async Task APluginsLaunch_OfACheckPendingAccount_IsRefusedWithTheCode_AndStartsNoClient(string route)
    {
        var launcher = new MainViewModelTests.RecordingSuccessLauncher();
        var (vm, store, _, path) = MainViewModelTests.Build(launcher, uiDispatcher: new InlineUi());
        try
        {
            var alt = new AccountSummary(await store.AddAsync("Alt", "", "c")) { RobloxUserId = 2 };
            vm.Accounts.Add(alt);
            vm.ApplyLanding(Says(alt, new LandingState(LandingKind.Dropped) { Code = 278, AfterCheck = true }, stale: true));

            var (ok, reason, _, code) = await PluginLaunchAsync(vm, alt, route).WaitAsync(Limit);

            Assert.False(ok);
            Assert.Equal(PluginLaunchReasonCodes.HumanCheckPending, code);
            Assert.Equal("human-check-pending", code);
            Assert.Contains("human check", reason);
            Assert.Empty(launcher.Launches);
            Assert.False(alt.IsLaunching);
        }
        finally { Cleanup(path); }
    }

    [Theory]
    [MemberData(nameof(PluginRoutes))]
    public async Task APluginsLaunch_OfTheSameAccount_OnceItHasJoined_Starts(string route)
    {
        var launcher = new MainViewModelTests.RecordingSuccessLauncher();
        var (vm, store, _, path) = MainViewModelTests.Build(launcher, uiDispatcher: new InlineUi());
        try
        {
            var alt = new AccountSummary(await store.AddAsync("Alt", "", "c")) { RobloxUserId = 2 };
            vm.Accounts.Add(alt);
            vm.ApplyLanding(Says(alt, new LandingState(LandingKind.JoinRefused), stale: true));
            vm.ApplyLanding(Joined(alt));

            var (ok, _, _, code) = await PluginLaunchAsync(vm, alt, route).WaitAsync(Limit);
            await FlaggedLaunchTests.UntilSettledAsync(alt);

            Assert.True(ok);
            Assert.Null(code);
            Assert.Single(launcher.Launches);
        }
        finally { Cleanup(path); }
    }

    // ---- Launch All -------------------------------------------------------------------------------

    private static void Quick(MainViewModel vm)
    {
        vm.InterLaunchThrottle = TimeSpan.Zero;
        vm.ServerVerificationPollInterval = TimeSpan.Zero;
        vm.ServerVerificationMaxWait = TimeSpan.Zero;
        vm.SquadServerResolveMaxWait = TimeSpan.Zero;
        vm.AnchorWait = TimeSpan.FromMilliseconds(50);
    }

    [Fact]
    public async Task LaunchAll_LeavesACheckPendingAccountOut_AndCountsItInTheBanner()
    {
        var launcher = new MainViewModelTests.RecordingSuccessLauncher();
        var (vm, store, _, path) = MainViewModelTests.Build(launcher, uiDispatcher: new InlineUi());
        try
        {
            var free = new AccountSummary(await store.AddAsync("Free", "", "c1")) { RobloxUserId = 1, IsSelected = true };
            var held = new AccountSummary(await store.AddAsync("Held", "", "c2")) { RobloxUserId = 2, IsSelected = true };
            vm.Accounts.Add(free);
            vm.Accounts.Add(held);
            vm.ApplyLanding(Says(held, CheckWaiting(DateTimeOffset.UtcNow), stale: true));
            Quick(vm);

            await vm.LaunchAllForTestAsync().WaitAsync(Limit);

            Assert.Single(launcher.Launches);
            Assert.False(held.IsLaunching);
            Assert.False(held.IsRunning);
            Assert.Contains("1 at a human check", vm.StatusBanner);
        }
        finally { Cleanup(path); }
    }

    [Fact]
    public async Task LaunchAll_WithOnlyACheckPendingAccount_LaunchesNothing_AndSaysWhy()
    {
        var launcher = new MainViewModelTests.RecordingSuccessLauncher();
        var (vm, store, _, path) = MainViewModelTests.Build(launcher, uiDispatcher: new InlineUi());
        try
        {
            var held = new AccountSummary(await store.AddAsync("Held", "", "c2")) { RobloxUserId = 2, IsSelected = true };
            vm.Accounts.Add(held);
            vm.ApplyLanding(Says(held, new LandingState(LandingKind.JoinRefused), stale: true));
            Quick(vm);

            await vm.LaunchAllForTestAsync().WaitAsync(Limit);

            Assert.Empty(launcher.Launches);
            Assert.Equal("Nothing to launch — 1 at a human check.", vm.StatusBanner);
        }
        finally { Cleanup(path); }
    }

    [Fact]
    public async Task LaunchAll_IncludesTheAccountAgain_OnceItHasJoinedAndClosed()
    {
        var launcher = new MainViewModelTests.RecordingSuccessLauncher();
        var (vm, store, _, path) = MainViewModelTests.Build(launcher, uiDispatcher: new InlineUi());
        try
        {
            var held = new AccountSummary(await store.AddAsync("Held", "", "c2")) { RobloxUserId = 2, IsSelected = true };
            vm.Accounts.Add(held);
            vm.ApplyLanding(Says(held, CheckWaiting(DateTimeOffset.UtcNow), stale: true));
            vm.ApplyLanding(Joined(held));
            Quick(vm);

            await vm.LaunchAllForTestAsync().WaitAsync(Limit);

            Assert.Single(launcher.Launches);
        }
        finally { Cleanup(path); }
    }

    private static LaunchCandidate Pick(bool selected = true, bool expired = false, bool limited = false,
        bool running = false, bool launching = false, bool checkPending = false) =>
        new(selected, expired, limited, InGame: false, running, launching, "Alt", checkPending);

    [Fact]
    public void Eligibility_CountsACheckPendingAccountOnce_AfterTheStatesThatAlreadyExplainIt()
    {
        var result = LaunchEligibility.Compute(
        [
            Pick(),                                         // eligible
            Pick(checkPending: true),                       // held for the check
            Pick(checkPending: true, running: true),        // its window is still open: running
            Pick(checkPending: true, expired: true),        // expired says more
            Pick(checkPending: true, limited: true),        // limited says more
            Pick(checkPending: true, selected: false),      // not asked for
            Pick(checkPending: true, launching: true),      // a person's own launch is already under way
        ]);

        Assert.Single(result.Eligible);
        Assert.Equal(new LaunchBreakdown(Running: 1, Expired: 1, Limited: 1, Deselected: 1, CheckPending: 2), result.Breakdown);
        Assert.Equal(
            "Launching. 1 client dispatched. (1 already running, 1 expired, 1 limited, 2 at a human check, 1 deselected.)",
            result.PartialBanner(1, "Launching"));
    }

    // ---- A person's own click ---------------------------------------------------------------------

    [Fact]
    public async Task APersonsOwnClickOnLaunch_GoesThrough_ForACheckPendingAccount()
    {
        // The owner's ruling, 2026-12-10: no gate. RoRoRo cannot see a check cleared on a phone, so the
        // launch is the only test there is, and its join is what lifts the holds.
        var launcher = new MainViewModelTests.RecordingSuccessLauncher();
        var (vm, store, _, path) = MainViewModelTests.Build(launcher, uiDispatcher: new InlineUi());
        try
        {
            var held = new AccountSummary(await store.AddAsync("Held", "", "c2")) { RobloxUserId = 2 };
            vm.Accounts.Add(held);
            vm.ApplyLanding(Says(held, CheckWaiting(DateTimeOffset.UtcNow), stale: true));

            vm.LaunchAccountCommand.Execute(held);
            var deadline = DateTime.UtcNow.AddSeconds(10);
            while (launcher.Launches.Count == 0 && DateTime.UtcNow < deadline)
            {
                await Task.Delay(10);
            }
            await FlaggedLaunchTests.UntilSettledAsync(held);

            Assert.Single(launcher.Launches);
            Assert.True(held.CheckPending); // a launch is not a join: the hold stays until the log says it joined
        }
        finally { Cleanup(path); }
    }

    // ---- What the pause says ----------------------------------------------------------------------

    private static AlertTrigger Paused(DropReason? reason) => new(
        AlertKind.AutoRejoinPaused, Guid.NewGuid(), "MangoAlt", "real_MangoAlt", null, null, DateTimeOffset.UnixEpoch,
        PauseReason: AutoRejoinPauseReason.HumanCheck, Reason: reason);

    [Fact]
    public void ThePause_SaysWhichThingStoodInTheWay_AndNeverCallsARefusedJoinACheck()
    {
        const string tail = " Auto-rejoin is paused for it until you turn it back on.";

        Assert.Equal(
            "• RoRoRo did not restart MangoAlt: Roblox is asking it for a human check. Clear it in the Roblox app on your phone." + tail,
            WebhookPayload.ForAlert(AlertKind.AutoRejoinPaused, [Paused(new DropReason(LandingKind.CheckWaiting))]).Body);

        Assert.Equal(
            "• RoRoRo did not restart MangoAlt: Roblox disconnected it (278) after a human check went unanswered. Clear the check in the Roblox app on your phone." + tail,
            WebhookPayload.ForAlert(AlertKind.AutoRejoinPaused, [Paused(new DropReason(LandingKind.Dropped, 278, AfterCheck: true))]).Body);

        var refused = WebhookPayload.ForAlert(AlertKind.AutoRejoinPaused, [Paused(new DropReason(LandingKind.JoinRefused))]).Body;
        Assert.Equal("• RoRoRo did not restart MangoAlt: Roblox refused its last join." + tail, refused);
        Assert.DoesNotContain("human check", refused);

        // The other two reasons keep their own sentences.
        var repeated = new AlertTrigger(AlertKind.AutoRejoinPaused, Guid.NewGuid(), "MangoAlt", "real", null, null,
            DateTimeOffset.UnixEpoch, PauseReason: AutoRejoinPauseReason.RepeatedDrops);
        Assert.Contains("dropped out 4 times in an hour", WebhookPayload.ForAlert(AlertKind.AutoRejoinPaused, [repeated]).Body);
    }

    [Fact]
    public void ThePause_FitsAToast_WithTheLongestNameRobloxAllows()
    {
        var trigger = new AlertTrigger(
            AlertKind.AutoRejoinPaused, Guid.NewGuid(), new string('W', 20), new string('W', 20), null, null,
            DateTimeOffset.UnixEpoch, PauseReason: AutoRejoinPauseReason.HumanCheck,
            Reason: new DropReason(LandingKind.Dropped, 278, AfterCheck: true));

        var toast = WebhookPayload.ForAlert(AlertKind.AutoRejoinPaused, [trigger], limits: PayloadLimits.Toast);

        Assert.EndsWith("until you turn it back on.", toast.Body);
        Assert.Contains("Clear the check in the Roblox app on your phone.", toast.Body);
    }
}
