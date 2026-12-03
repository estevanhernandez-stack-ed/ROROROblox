using ROROROblox.App.ViewModels;
using ROROROblox.Core;
using ROROROblox.Core.Diagnostics;

namespace ROROROblox.Tests;

/// <summary>
/// Issue #309, the trigger fix: never end the tray client Roblox's record names while another client
/// runs, and adopt the launch Roblox hands to it instead of losing the game (#241).
/// </summary>
public class TrayHandoffTests
{
    private const string TrayCmd = "\"C:\\Roblox\\Versions\\v1\\RobloxPlayerBeta.exe\" --launch-to-tray";
    private const string GameCmd = "\"C:\\Roblox\\Versions\\v1\\RobloxPlayerBeta.exe\" roblox-player:1+launchmode:play";
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 20, 0, 0, TimeSpan.Zero);

    private static RobloxProcessInfo Tray(int pid, double ageSeconds = 30) => new(pid, false, TrayCmd, Now.AddSeconds(-ageSeconds));
    private static RobloxProcessInfo Game(int pid) => new(pid, true, GameCmd, Now.AddHours(-1));

    private static TrayHandoffPlan Plan(TrayRecord record, TimeSpan? minAge = null, Func<int, bool>? tracked = null, params RobloxProcessInfo[] players) =>
        TrayHandoff.Plan(players, tracked ?? (_ => false), minAge, Now, record);

    // --- The plan ---

    [Fact]
    public void RecordedTray_WhileAGameRuns_IsKept_AndIsTheHandoff()
    {
        var plan = Plan(TrayRecord.Named(101), null, null, Tray(101), Game(404));

        Assert.Empty(plan.Stop);
        Assert.Equal([101], plan.Kept);
        Assert.Equal(101, plan.HandoffPid);
    }

    [Fact]
    public void TraysTheRecordDoesNotName_AreStillEnded_WhileAGameRuns()
    {
        var plan = Plan(TrayRecord.Named(101), null, null, Tray(101), Tray(102), Tray(103), Game(404));

        Assert.Equal([102, 103], plan.Stop);
        Assert.Equal([101], plan.Kept);
        Assert.Equal(101, plan.HandoffPid);
    }

    [Fact]
    public void NoRecord_TheOldClearStands()
    {
        var plan = Plan(TrayRecord.Absent, null, null, Tray(101), Game(404));

        Assert.Equal([101], plan.Stop);
        Assert.Empty(plan.Kept);
        Assert.Null(plan.HandoffPid);
    }

    [Fact]
    public void UnreadableRecord_WhileAGameRuns_KeepsEveryTray_AndNamesNoHandoff()
    {
        var plan = Plan(TrayRecord.Unreadable, null, null, Tray(101), Tray(102), Game(404));

        Assert.Empty(plan.Stop);
        Assert.Equal([101, 102], plan.Kept);
        Assert.Null(plan.HandoffPid);
    }

    [Fact]
    public void OnlyTraysRunning_AllAreEnded_EvenTheRecordedOne()
    {
        // Nothing else holds the section, so it dies with them and no record survives to poison anything.
        var plan = Plan(TrayRecord.Named(101), null, null, Tray(101), Tray(102));

        Assert.Equal([101, 102], plan.Stop);
        Assert.Empty(plan.Kept);
        Assert.Null(plan.HandoffPid);
    }

    [Fact]
    public void RecordNamingATrackedOrWindowedClient_IsNeverAHandoff()
    {
        var tracked = Plan(TrayRecord.Named(101), null, pid => pid == 101, Tray(101), Game(404));
        var windowed = Plan(TrayRecord.Named(404), null, null, Game(404), Game(405));

        Assert.Null(tracked.HandoffPid);
        Assert.Null(windowed.HandoffPid);
    }

    [Fact]
    public void RecordNamingAPidNotRunning_EndsTheIdleTrays_AndNamesNoHandoff()
    {
        var plan = Plan(TrayRecord.Named(999), null, null, Tray(101), Game(404));

        Assert.Equal([101], plan.Stop);
        Assert.Null(plan.HandoffPid);
    }

    [Fact]
    public void TheSweepersAgeFloor_LeavesAYoungTrayAlone_ButItIsStillTheHandoff()
    {
        var plan = Plan(TrayRecord.Named(101), TimeSpan.FromMinutes(2), null, Tray(101, ageSeconds: 10), Game(404));

        Assert.Empty(plan.Stop);
        Assert.Empty(plan.Kept);
        Assert.Equal(101, plan.HandoffPid);
    }

    [Fact]
    public void TheSweeper_KeepsAnOldRecordedTray_WhileAGameRuns()
    {
        // The 2026-11-29 trigger: the idle sweeper ended a 134 s old recorded tray client.
        var plan = Plan(TrayRecord.Named(101), TimeSpan.FromMinutes(2), null, Tray(101, ageSeconds: 134), Game(404));

        Assert.Empty(plan.Stop);
        Assert.Equal([101], plan.Kept);
    }

    // --- The exit and the record's address ---

    [Theory]
    [InlineData(0, 4.5, true)]
    [InlineData(0, 15.0, true)]
    [InlineData(0, 16.0, false)]
    [InlineData(-1073740791, 3.0, false)]
    [InlineData(1, 4.0, false)]
    public void IsHandoffExit_IsACleanQuickExit(int code, double seconds, bool expected) =>
        Assert.Equal(expected, TrayHandoff.IsHandoffExit(code, TimeSpan.FromSeconds(seconds)));

    [Fact]
    public void IsHandoffExit_UnknownValues_FailClosed()
    {
        Assert.False(TrayHandoff.IsHandoffExit(null, TimeSpan.FromSeconds(4)));
        Assert.False(TrayHandoff.IsHandoffExit(0, null));
    }

    [Theory]
    [InlineData("\"C:\\R\\RobloxPlayerBeta.exe\" --launch-to-tray", "C:\\R\\RobloxPlayerBeta.exe")]
    [InlineData("C:\\R\\RobloxPlayerBeta.exe --launch-to-tray", "C:\\R\\RobloxPlayerBeta.exe")]
    [InlineData("C:\\R\\RobloxPlayerBeta.exe", "C:\\R\\RobloxPlayerBeta.exe")]
    [InlineData("", null)]
    [InlineData(null, null)]
    [InlineData("\"unterminated", null)]
    public void ExePathFromCommandLine_ReadsTheFirstToken(string? commandLine, string? expected) =>
        Assert.Equal(expected, TrayHandoff.ExePathFromCommandLine(commandLine));

    [Fact]
    public void SectionName_MatchesTheNameMeasuredOnALiveInstall() =>
        Assert.Equal(
            "Local\\D:_Games_Roblox_Versions_version-2c6fd5e09aaf4cfa_RobloxPlayerBeta.exe.shm",
            TrayHandoff.SectionName("D:\\Games\\Roblox\\Versions\\version-2c6fd5e09aaf4cfa\\RobloxPlayerBeta.exe"));

    [Fact]
    public void ReadRecord_NoPlayers_IsAbsent() =>
        Assert.Equal(TrayRecordKind.Absent, TrayHandoff.ReadRecord([]).Kind);

    [Fact]
    public void ReadRecord_TwoInstalls_IsUnreadable() =>
        Assert.Equal(TrayRecordKind.Unreadable, TrayHandoff.ReadRecord([
            new RobloxProcessInfo(1, true, "\"C:\\A\\RobloxPlayerBeta.exe\" x"),
            new RobloxProcessInfo(2, true, "\"C:\\B\\RobloxPlayerBeta.exe\" y"),
        ]).Kind);

    [Fact]
    public void ReadRecord_AnInstallWithNoSection_IsAbsent() =>
        Assert.Equal(TrayRecordKind.Absent, TrayHandoff.ReadRecord([
            new RobloxProcessInfo(1, true, $"\"C:\\nowhere-{Guid.NewGuid():N}\\RobloxPlayerBeta.exe\" x"),
        ]).Kind);

    // --- The view model adopts the handoff ---

    private sealed class InlineUi : IUiDispatcher
    {
        public void Invoke(Action action) => action();
    }

    private static void Cleanup(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch (IOException) { }
    }

    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);

    /// <summary>The pid of the game whose close left the tray client behind.</summary>
    private const int OwnerGamePid = 51064;

    /// <summary>The account's game closes now, which is what leaves a tray client signed in as it.</summary>
    private static void GameCloses(MainViewModelTests.FakeRobloxProcessTracker tracker, AccountSummary account, int pid = OwnerGamePid) =>
        tracker.RaiseExited(new RobloxProcessEventArgs(account.Id, pid) { ExitCode = 0, Uptime = TimeSpan.FromMinutes(58) });

    private static (MainViewModel Vm, MainViewModelTests.FakeRobloxProcessTracker Tracker, List<(Guid, int)> Adopted, string Path, IAccountStore Store)
        BuildWithHandoff(int? handoffPid, int? parentPid = OwnerGamePid)
    {
        var stopper = new MainViewModelTests.FakeRobloxInstanceStopper
        {
            // The tray client is a child of the game that left it, started as that game closed (1.42.1).
            HandoffPlan = handoffPid is { } p
                ? new TrayHandoffPlan([], [p], p, null, parentPid, DateTimeOffset.UtcNow)
                : TrayHandoffPlan.Nothing,
        };
        var (vm, store, tracker, path) = MainViewModelTests.Build(
            new MainViewModelTests.RecordingSuccessLauncher(), instanceStopper: stopper, uiDispatcher: new InlineUi());
        var adopted = new List<(Guid, int)>();
        tracker.OnAttachExisting = (id, pid) => { adopted.Add((id, pid)); return true; };
        vm.HandoffPollDelay = _ => Task.CompletedTask;
        return (vm, tracker, adopted, path, store);
    }

    [Fact]
    public async Task ALaunchHandedToTheRecordedTray_IsAdoptedOnceItHasAWindow()
    {
        var (vm, tracker, adopted, path, store) = BuildWithHandoff(73068);
        try
        {
            var alt = new AccountSummary(await store.AddAsync("Alt", "", "c")) { RobloxUserId = 2 };
            vm.Accounts.Add(alt);
            var checks = 0;
            vm.TrayClientWindowState = pid => ++checks >= 3; // no window, no window, then the game
            GameCloses(tracker, alt);

            await vm.LaunchAccountForPluginAsync(alt, new LaunchTarget.Place(5)).WaitAsync(Limit);
            Assert.True(vm.HasPendingHandoff(alt.Id));

            tracker.RaiseAttached(new RobloxProcessEventArgs(alt.Id, 9001));
            tracker.RaiseExited(new RobloxProcessEventArgs(alt.Id, 9001) { ExitCode = 0, Uptime = TimeSpan.FromSeconds(4.5) });
            await vm.TrayHandoffTask!.WaitAsync(Limit);

            Assert.Equal([(alt.Id, 73068)], adopted);
            Assert.False(vm.HasPendingHandoff(alt.Id));
        }
        finally { Cleanup(path); }
    }

    [Fact]
    public async Task ALauncherThatCrashed_IsNotAHandoff()
    {
        var (vm, tracker, adopted, path, store) = BuildWithHandoff(73068);
        try
        {
            var alt = new AccountSummary(await store.AddAsync("Alt", "", "c")) { RobloxUserId = 2 };
            vm.Accounts.Add(alt);
            vm.TrayClientWindowState = _ => true;
            vm.StaleHandoffLogCheck = _ => false;
            GameCloses(tracker, alt);

            await vm.LaunchAccountForPluginAsync(alt, new LaunchTarget.Place(5)).WaitAsync(Limit);
            tracker.RaiseAttached(new RobloxProcessEventArgs(alt.Id, 9001));
            tracker.RaiseExited(new RobloxProcessEventArgs(alt.Id, 9001) { ExitCode = StaleTrayHandoff.FastFailExitCode, Uptime = TimeSpan.FromSeconds(3) });

            Assert.Null(vm.TrayHandoffTask);
            Assert.Empty(adopted);
        }
        finally { Cleanup(path); }
    }

    [Fact]
    public async Task ATrayThatExitsInsteadOfShowingAGame_IsNotAdopted()
    {
        var (vm, tracker, adopted, path, store) = BuildWithHandoff(73068);
        try
        {
            var alt = new AccountSummary(await store.AddAsync("Alt", "", "c")) { RobloxUserId = 2 };
            vm.Accounts.Add(alt);
            vm.TrayClientWindowState = _ => null;
            GameCloses(tracker, alt);

            await vm.LaunchAccountForPluginAsync(alt, new LaunchTarget.Place(5)).WaitAsync(Limit);
            tracker.RaiseAttached(new RobloxProcessEventArgs(alt.Id, 9001));
            tracker.RaiseExited(new RobloxProcessEventArgs(alt.Id, 9001) { ExitCode = 0, Uptime = TimeSpan.FromSeconds(4) });
            await vm.TrayHandoffTask!.WaitAsync(Limit);

            Assert.Empty(adopted);
        }
        finally { Cleanup(path); }
    }

    // --- 1.42.1: a tray client belongs to the account whose game left it ---

    [Fact]
    public async Task ATrayLeftByAnotherAccount_HoldsTheLaunch_AndNamesItsOwner()
    {
        // 2026-12-03: PapasbbBri's game closed and left a tray client; ItsJustEstePapa's launch was handed
        // to it and ran as PapasbbBri in a window titled ItsJustEstePapa.
        var stopper = new MainViewModelTests.FakeRobloxInstanceStopper
        {
            HandoffPlan = new TrayHandoffPlan([], [3336], 3336, null, OwnerGamePid, DateTimeOffset.UtcNow),
        };
        var launcher = new MainViewModelTests.RecordingSuccessLauncher();
        var (vm, store, tracker, path) = MainViewModelTests.Build(launcher, instanceStopper: stopper, uiDispatcher: new InlineUi());
        try
        {
            var owner = new AccountSummary(await store.AddAsync("PapasFake", "", "c1")) { RobloxUserId = 1 };
            var other = new AccountSummary(await store.AddAsync("EstePapaFake", "", "c2")) { RobloxUserId = 2 };
            vm.Accounts.Add(owner);
            vm.Accounts.Add(other);
            GameCloses(tracker, owner);

            await vm.LaunchAccountForPluginAsync(other, new LaunchTarget.Place(5)).WaitAsync(Limit);

            Assert.Empty(launcher.Launches);                 // no ticket asked for, no client started
            Assert.False(vm.HasPendingHandoff(other.Id));
            Assert.False(other.IsLaunching);
            Assert.True(vm.HandoffRefusedShowing);
            Assert.Equal(owner.RenderName, vm.HandoffRefusedOwner);
        }
        finally { Cleanup(path); }
    }

    [Fact]
    public async Task TheOwnersNextLaunch_UsesTheTrayClient_AndClearsTheNotice()
    {
        var stopper = new MainViewModelTests.FakeRobloxInstanceStopper
        {
            HandoffPlan = new TrayHandoffPlan([], [3336], 3336, null, OwnerGamePid, DateTimeOffset.UtcNow),
        };
        var launcher = new MainViewModelTests.RecordingSuccessLauncher();
        var (vm, store, tracker, path) = MainViewModelTests.Build(launcher, instanceStopper: stopper, uiDispatcher: new InlineUi());
        try
        {
            var owner = new AccountSummary(await store.AddAsync("PapasFake", "", "c1")) { RobloxUserId = 1 };
            var other = new AccountSummary(await store.AddAsync("EstePapaFake", "", "c2")) { RobloxUserId = 2 };
            vm.Accounts.Add(owner);
            vm.Accounts.Add(other);
            GameCloses(tracker, owner);
            await vm.LaunchAccountForPluginAsync(other, new LaunchTarget.Place(5)).WaitAsync(Limit);
            Assert.True(vm.HandoffRefusedShowing);

            await vm.LaunchAccountForPluginAsync(owner, new LaunchTarget.Place(5)).WaitAsync(Limit);

            Assert.Single(launcher.Launches);
            Assert.True(vm.HasPendingHandoff(owner.Id));
            Assert.False(vm.HandoffRefusedShowing);
        }
        finally { Cleanup(path); }
    }

    [Fact]
    public async Task ATrayWhoseOwnerIsUnknown_HoldsTheLaunch_WithNoName()
    {
        // No tracked game exit matches the tray client's parent: a hand-started Roblox left it, or RoRoRo
        // started after it did. Unknown is never adopted.
        var (vm, tracker, adopted, path, store) = BuildWithHandoff(3336);
        try
        {
            var alt = new AccountSummary(await store.AddAsync("Alt", "", "c")) { RobloxUserId = 2 };
            vm.Accounts.Add(alt);

            await vm.LaunchAccountForPluginAsync(alt, new LaunchTarget.Place(5)).WaitAsync(Limit);

            Assert.False(vm.HasPendingHandoff(alt.Id));
            Assert.True(vm.HandoffRefusedShowing);
            Assert.Equal(string.Empty, vm.HandoffRefusedOwner);
            Assert.Empty(adopted);
        }
        finally { Cleanup(path); }
    }

    [Fact]
    public async Task AnUnreadableParent_HoldsTheLaunch()
    {
        var (vm, tracker, adopted, path, store) = BuildWithHandoff(3336, parentPid: null);
        try
        {
            var alt = new AccountSummary(await store.AddAsync("Alt", "", "c")) { RobloxUserId = 2 };
            vm.Accounts.Add(alt);
            GameCloses(tracker, alt);

            await vm.LaunchAccountForPluginAsync(alt, new LaunchTarget.Place(5)).WaitAsync(Limit);

            Assert.False(vm.HasPendingHandoff(alt.Id));
            Assert.True(vm.HandoffRefusedShowing);
        }
        finally { Cleanup(path); }
    }

    [Fact]
    public async Task NoHandoffNamed_AQuickCleanExit_AdoptsNothing()
    {
        var (vm, tracker, adopted, path, store) = BuildWithHandoff(null);
        try
        {
            var alt = new AccountSummary(await store.AddAsync("Alt", "", "c")) { RobloxUserId = 2 };
            vm.Accounts.Add(alt);
            vm.TrayClientWindowState = _ => true;

            await vm.LaunchAccountForPluginAsync(alt, new LaunchTarget.Place(5)).WaitAsync(Limit);
            Assert.False(vm.HasPendingHandoff(alt.Id));
            tracker.RaiseAttached(new RobloxProcessEventArgs(alt.Id, 9001));
            tracker.RaiseExited(new RobloxProcessEventArgs(alt.Id, 9001) { ExitCode = 0, Uptime = TimeSpan.FromSeconds(4) });

            Assert.Null(vm.TrayHandoffTask);
            Assert.Empty(adopted);
        }
        finally { Cleanup(path); }
    }
}
