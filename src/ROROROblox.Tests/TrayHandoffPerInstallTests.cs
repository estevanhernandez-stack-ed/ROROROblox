using ROROROblox.App.ViewModels;
using ROROROblox.Core;
using ROROROblox.Core.Diagnostics;

namespace ROROROblox.Tests;

/// <summary>
/// Issue #309 on a Roblox update day (live 2026-11-30): clients of two installs run side by side, each install
/// has its own tray record, and Roblox's update can leave the old install's record naming a client that is
/// gone. The plan judges each install against its own record, hands off on the install the next launch runs
/// from, and names the clients that hold a stale record.
/// </summary>
public class TrayHandoffPerInstallTests
{
    private const string Old = "C:\\Roblox\\Versions\\version-2c6fd5e09aaf4cfa\\RobloxPlayerBeta.exe";
    private const string New = "C:\\Roblox\\Versions\\version-a6be0dc9d0dd480e\\RobloxPlayerBeta.exe";
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 20, 3, 50, TimeSpan.Zero);

    private static RobloxProcessInfo Tray(string install, int pid) =>
        new(pid, false, $"\"{install}\" --launch-to-tray", Now.AddMinutes(-90));

    private static RobloxProcessInfo Game(string install, int pid) =>
        new(pid, true, $"\"{install}\" roblox-player:1+launchmode:play", Now.AddHours(-5));

    /// <summary>Tonight's machine: two 0.748 games (one an adopted tray client), one idle 0.749 tray client.</summary>
    private static RobloxProcessInfo[] UpdateDay() =>
    [
        Game(Old, 64092),
        new(72264, true, $"\"{Old}\" --launch-to-tray", Now.AddHours(-5)), // a tray client that took a launch: windowed now
        Tray(New, 70352),
    ];

    private static TrayRecord UpdateDayRecords(string install) =>
        string.Equals(install, Old, StringComparison.OrdinalIgnoreCase) ? TrayRecord.Named(54928) : TrayRecord.Named(70352);

    private static TrayHandoffPlan Plan(RobloxProcessInfo[] players, Func<string, TrayRecord> records, string? launchInstall, Func<int, bool>? tracked = null) =>
        TrayHandoff.Plan(players, tracked ?? (_ => false), null, Now, records, launchInstall);

    // --- The plan, per install ---

    [Fact]
    public void UpdateDay_TheNewInstallsLoneTrayClient_IsEnded_SoTheLaunchStartsFresh()
    {
        // 20:03: the handler named 0.749, and 70352 was its only client. Before this fix the mixed installs
        // read as unreadable, 70352 was kept, took the launch, and ran a game no row owned. Only 0.749's
        // clients hold 0.749's record, so ending its last one takes the record with it: the launch then
        // starts its own client, which the tracker attaches to directly.
        var plan = Plan(UpdateDay(), UpdateDayRecords, New);

        Assert.Equal([70352], plan.Stop);
        Assert.Empty(plan.Kept);
        Assert.Null(plan.HandoffPid);
        Assert.Null(plan.Stale);
    }

    [Fact]
    public void UpdateDay_ATrayClientBesideAGameOfTheSameInstall_IsTheHandoff()
    {
        var players = UpdateDay().Append(Game(New, 80000)).ToArray();

        var plan = Plan(players, UpdateDayRecords, New);

        Assert.Equal(70352, plan.HandoffPid);
        Assert.Equal([70352], plan.Kept);
        Assert.Empty(plan.Stop);
        Assert.Null(plan.Stale);
    }

    [Fact]
    public void UpdateDay_LaunchingFromTheOldInstall_NamesItsClientsAsHoldingAStaleRecord()
    {
        // 20:05: Roblox re-pointed the handler at 0.748, whose record named 54928, a tray client the update
        // had ended. That launch crashed; closing 64092 and 72264 is the cure, and 70352 is not involved.
        var plan = Plan(UpdateDay(), UpdateDayRecords, Old);

        Assert.Null(plan.HandoffPid);
        Assert.Equal(Old, plan.Stale!.Install);
        Assert.Equal(54928, plan.Stale.RecordedPid);
        Assert.False(plan.Stale.WindowGone);
        Assert.Equal([64092, 72264], plan.Stale.Holders);
        Assert.Equal([70352], plan.Stop); // alone in its install, so ending it is safe and unrelated
        Assert.Empty(plan.Kept);
    }

    [Fact]
    public void ARecordWhoseWindowIsGone_IsStale_EvenThoughThePidRuns()
    {
        var players = new[] { Tray(Old, 101), Game(Old, 404) };

        var plan = Plan(players, _ => TrayRecord.Named(101, windowGone: true), Old);

        Assert.Null(plan.HandoffPid);
        Assert.Equal(101, plan.Stale!.RecordedPid);
        Assert.True(plan.Stale.WindowGone);
        Assert.Equal([101, 404], plan.Stale.Holders);
    }

    [Fact]
    public void ATrayClientAloneInItsInstall_IsEnded_WhileAnotherInstallsGameRuns()
    {
        // Only clients of the same install hold its record, so a game of another install keeps nothing alive.
        var players = new[] { Tray(Old, 101), Game(New, 404) };

        var plan = Plan(players, _ => TrayRecord.Named(101), New);

        Assert.Equal([101], plan.Stop);
        Assert.Empty(plan.Kept);
        Assert.Null(plan.HandoffPid);
    }

    [Fact]
    public void AClientOfUnknownInstall_CountsAsAHolderOfEveryRecord()
    {
        // Its command line could not be read, so it may hold this record: the recorded tray client stays.
        var players = new[] { Tray(Old, 101), new RobloxProcessInfo(404, true, null) };

        var plan = Plan(players, _ => TrayRecord.Named(101), Old);

        Assert.Empty(plan.Stop);
        Assert.Equal([101], plan.Kept);
        Assert.Equal(101, plan.HandoffPid);
    }

    [Fact]
    public void AHandlerOwnedByAStrap_StillHandsOff_WhenOneInstallRuns()
    {
        var players = new[] { Tray(Old, 101), Game(Old, 404) };

        var plan = Plan(players, _ => TrayRecord.Named(101), "D:\\Tools\\Bloxstrap\\Bloxstrap.exe");

        Assert.Equal(101, plan.HandoffPid);
    }

    [Fact]
    public void AHandlerNamingAnInstallWithNoClient_MeansAFreshRecord_NoHandoffNoStale()
    {
        var players = new[] { Tray(Old, 101), Game(Old, 404) };

        var plan = Plan(players, _ => TrayRecord.Named(999), New);

        Assert.Null(plan.HandoffPid);
        Assert.Null(plan.Stale);
    }

    [Fact]
    public void AnUnreadHandler_WithTwoInstalls_ClaimsNoHandoffAndNoStale_ButStillKeepsARecordedTrayClient()
    {
        var players = UpdateDay().Append(Game(New, 80000)).ToArray();

        var plan = Plan(players, UpdateDayRecords, null);

        Assert.Null(plan.HandoffPid);
        Assert.Null(plan.Stale);
        Assert.Equal([70352], plan.Kept);
        Assert.Empty(plan.Stop);
    }

    [Fact]
    public void AnUnreadableRecord_KeepsThatInstallsIdleTrayClients_AndClaimsNothing()
    {
        var players = new[] { Tray(Old, 101), Tray(Old, 102), Game(Old, 404) };

        var plan = Plan(players, _ => throw new UnauthorizedAccessException(), Old);

        Assert.Equal([101, 102], plan.Kept);
        Assert.Empty(plan.Stop);
        Assert.Null(plan.HandoffPid);
        Assert.Null(plan.Stale);
    }

    [Fact]
    public void ARecordNamingNoProcess_IsNotStale()
    {
        var players = new[] { Game(Old, 404) };

        Assert.Null(Plan(players, _ => TrayRecord.Named(0), Old).Stale);
    }

    [Theory]
    [InlineData(Old, Old)]
    [InlineData("c:\\roblox\\versions\\VERSION-2C6FD5E09AAF4CFA\\robloxplayerbeta.exe", Old)]
    [InlineData(New, null)]
    public void TargetInstall_MatchesTheHandlerIgnoringCase(string handler, string? expected) =>
        Assert.Equal(expected, TrayHandoff.TargetInstall([Old], handler));

    // --- The stopper reads each install and logs what it read ---

    [Fact]
    public void Stopper_ReadsEachInstall_AndLogsTheVersionFolders_NotTheUsersPath()
    {
        var log = new CapturingLogger<RobloxInstanceStopper>();
        var stopper = new RobloxInstanceStopper(
            new FakeProbe(UpdateDay().Append(Game(New, 80000)).ToArray()), killByPid: _ => { }, log: log, waitForExitByPid: (_, _) => true,
            readInstallRecord: UpdateDayRecords, readLaunchInstall: () => New);

        var plan = stopper.ClearIdleTrayClientsForLaunch(_ => false);

        Assert.Equal(70352, plan.HandoffPid);
        var lines = log.Snapshot();
        Assert.Contains(lines, l => l.Contains("version-2c6fd5e09aaf4cfa names pid 54928 (not running)")
                                    && l.Contains("version-a6be0dc9d0dd480e names pid 70352"));
        Assert.DoesNotContain(lines, l => l.Contains("C:\\Roblox"));
    }

    [Fact]
    public void Stopper_WarnsOnceAboutAStaleRecord_AcrossSweeps_AndSaysWhenItClears()
    {
        var log = new CapturingLogger<RobloxInstanceStopper>();
        var players = UpdateDay();
        var probe = new FakeProbe(players);
        var stopper = new RobloxInstanceStopper(
            probe, killByPid: _ => { }, log: log, waitForExitByPid: (_, _) => true,
            readInstallRecord: UpdateDayRecords, readLaunchInstall: () => Old);

        stopper.StopIdleTrayClients(_ => false, TimeSpan.FromSeconds(30));
        stopper.StopIdleTrayClients(_ => false, TimeSpan.FromSeconds(30));
        stopper.ClearIdleTrayClientsForLaunch(_ => false);

        var warnings = log.Snapshot().Where(l => l.Contains("names pid 54928, which is not running")).ToList();
        Assert.Single(warnings);
        Assert.Contains("pid 64092, 72264 close", warnings[0]);

        probe.Players = [Tray(New, 70352)]; // the old install's clients were closed
        stopper.StopIdleTrayClients(_ => false, TimeSpan.FromSeconds(30));

        Assert.Contains(log.Snapshot(), l => l.Contains("no longer stale"));
    }

    private sealed class FakeProbe(RobloxProcessInfo[] players) : IRobloxRunningProbe
    {
        public RobloxProcessInfo[] Players { get; set; } = players;
        public IReadOnlyList<int> GetRunningPlayerPids() => Players.Select(p => p.Pid).ToArray();
        public IReadOnlyList<RobloxProcessInfo> GetRunningPlayers() => Players;
    }

    // --- The notice names the clients holding the stale record ---

    private sealed class InlineUi : IUiDispatcher
    {
        public void Invoke(Action action) => action();
    }

    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);

    private static void Cleanup(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch (IOException) { }
    }

    private static async Task<(MainViewModel Vm, MainViewModelTests.FakeRobloxProcessTracker Tracker, AccountSummary Alt, AccountSummary A, AccountSummary B, string Path)>
        LaunchIntoAStaleRecord(int[] holders, ToggleStreamerIdentity? streamer = null)
    {
        var stopper = new MainViewModelTests.FakeRobloxInstanceStopper
        {
            HandoffPlan = new TrayHandoffPlan([], [], null, new StaleTrayRecord(Old, 54928, false, holders)),
        };
        var (vm, store, tracker, path) = MainViewModelTests.Build(
            new MainViewModelTests.RecordingSuccessLauncher(), instanceStopper: stopper, uiDispatcher: new InlineUi(),
            streamerIdentity: streamer);
        var alt = new AccountSummary(await store.AddAsync("Papa", "", "c1")) { RobloxUserId = 2 };
        var a = new AccountSummary(await store.AddAsync("estehernandez", "", "c2")) { RobloxUserId = 3 };
        var b = new AccountSummary(await store.AddAsync("CECPapa", "", "c3")) { RobloxUserId = 4 };
        vm.Accounts.Add(alt);
        vm.Accounts.Add(a);
        vm.Accounts.Add(b);
        if (streamer is not null) { foreach (var row in vm.Accounts) { row.AttachIdentityProvider(streamer); } }
        tracker.AttachedMap[a.Id] = new TrackedProcess(64092, DateTimeOffset.UtcNow);
        tracker.AttachedMap[b.Id] = new TrackedProcess(72264, DateTimeOffset.UtcNow);
        vm.StaleHandoffLogCheck = _ => true;

        await vm.LaunchAccountForPluginAsync(alt, new LaunchTarget.Place(5)).WaitAsync(Limit);
        tracker.RaiseAttached(new RobloxProcessEventArgs(alt.Id, 71028));
        tracker.RaiseExited(new RobloxProcessEventArgs(alt.Id, 71028) { ExitCode = StaleTrayHandoff.FastFailExitCode, Uptime = TimeSpan.FromSeconds(3) });
        await vm.StaleHandoffCheckTask!.WaitAsync(Limit);
        return (vm, tracker, alt, a, b, path);
    }

    [Fact]
    public async Task ACrashOnAStaleRecord_NamesTheAccountsWhoseClientsHoldIt()
    {
        var (vm, _, _, a, b, path) = await LaunchIntoAStaleRecord([64092, 72264]);
        try
        {
            Assert.True(vm.StaleHandoffShowing);
            Assert.Equal($"{a.RenderName}, {b.RenderName}", vm.StaleHandoffNames);
            Assert.Equal(
                ROROROblox.App.Localization.Loc.Format("RobloxLine_StaleHandoff_Named", $"{a.RenderName}, {b.RenderName}"),
                vm.RobloxLine.Top!.Text);
        }
        finally { Cleanup(path); }
    }

    [Fact]
    public async Task TurningStreamerModeOn_MasksTheNamesInTheStaleRecordLine() // #359
    {
        var streamer = new ToggleStreamerIdentity();
        var (vm, _, _, _, _, path) = await LaunchIntoAStaleRecord([64092, 72264], streamer);
        try
        {
            Assert.Contains("estehernandez", vm.RobloxLine.Top!.Text);

            await streamer.SetActiveAsync(true);

            Assert.DoesNotContain("estehernandez", vm.RobloxLine.Top!.Text);
            Assert.DoesNotContain("CECPapa", vm.RobloxLine.Top!.Text);
        }
        finally { Cleanup(path); }
    }

    [Fact]
    public async Task AHolderNoRowOwns_FallsBackToClosingEveryWindow()
    {
        var (vm, _, _, _, _, path) = await LaunchIntoAStaleRecord([64092, 72264, 70000]);
        try
        {
            Assert.True(vm.StaleHandoffShowing);
            Assert.Equal(string.Empty, vm.StaleHandoffNames);
            Assert.Equal(ROROROblox.App.Localization.Loc.Get("RobloxLine_StaleHandoff"), vm.RobloxLine.Top!.Text);
        }
        finally { Cleanup(path); }
    }

    [Fact]
    public async Task TheNextLaunch_ClearsTheNamedNotice()
    {
        var (vm, _, alt, _, _, path) = await LaunchIntoAStaleRecord([64092, 72264]);
        try
        {
            await vm.LaunchAccountForPluginAsync(alt, new LaunchTarget.Place(5)).WaitAsync(Limit);

            Assert.False(vm.StaleHandoffShowing);
            Assert.Equal(string.Empty, vm.StaleHandoffNames);
        }
        finally { Cleanup(path); }
    }
}
