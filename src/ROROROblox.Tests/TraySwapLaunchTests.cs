using ROROROblox.App.ViewModels;
using ROROROblox.Core;
using ROROROblox.Core.Diagnostics;

namespace ROROROblox.Tests;

/// <summary>
/// 1.42.2: a launch Roblox would hand to a tray client is no longer held. The tray client is replaced
/// with one that starts after the launch's identity stamp (<see cref="TraySwapper"/>), and the launch
/// goes ahead into that. Since 2026-12-06 that is every such launch, the one from the account whose
/// game left the tray client included. Any doubt falls back to the 1.42.1 hold, which
/// <see cref="TrayHandoffTests"/> still pins with no swapper present.
/// </summary>
public class TraySwapLaunchTests
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);

    private const int OwnerGamePid = 51064;
    internal const int OldTray = 3336;
    internal const int FreshTray = 61520;

    private sealed class InlineUi : IUiDispatcher
    {
        public void Invoke(Action action) => action();
    }

    internal sealed class FakeTraySwapper : ITraySwapper
    {
        public TraySwapResult Result = new(TraySwapOutcome.Swapped, FreshTray);
        public Action? OnSwapped;
        public readonly List<(int TrayPid, string StoredName, string? ReadBack)> Calls = [];

        public Task<TraySwapResult> SwapAsync(int trayPid, string storedName, Func<string?> readStoredName, CancellationToken ct = default)
        {
            Calls.Add((trayPid, storedName, readStoredName()));
            if (Result.Outcome == TraySwapOutcome.Swapped)
            {
                OnSwapped?.Invoke();
            }

            return Task.FromResult(Result);
        }
    }

    private sealed class RefusingLauncher : IRobloxLauncher
    {
        public Task<LaunchResult> LaunchAsync(string cookie, LaunchTarget target, int? fpsCap = null, long? browserTrackerId = null) =>
            Task.FromResult<LaunchResult>(new LaunchResult.Failed(LaunchFailureKind.ProcessStartFailed, "test launch refused"));

        public Task<LaunchResult> LaunchAsync(string cookie, string? placeUrl = null, int? fpsCap = null, long? browserTrackerId = null) =>
            throw new NotImplementedException();
    }

    private static TrayHandoffPlan HandoffTo(int trayPid, int? parentPid = OwnerGamePid) =>
        new([], [trayPid], trayPid, null, parentPid, DateTimeOffset.UtcNow);

    private static void GameCloses(MainViewModelTests.FakeRobloxProcessTracker tracker, AccountSummary account, int pid = OwnerGamePid) =>
        tracker.RaiseExited(new RobloxProcessEventArgs(account.Id, pid) { ExitCode = 0, Uptime = TimeSpan.FromMinutes(58) });

    private sealed class Rig : IDisposable
    {
        public required MainViewModel Vm;
        public required IAccountStore Store;
        public required MainViewModelTests.FakeRobloxProcessTracker Tracker;
        public required MainViewModelTests.FakeRobloxInstanceStopper Stopper;
        public required FakeTraySwapper Swapper;
        public required string AccountsPath;
        public required string IdentityDir;
        public readonly List<(Guid, int)> Adopted = [];

        public string IdentityFile => Path.Combine(IdentityDir, "appStorage.json");

        public async Task<AccountSummary> AddAsync(string name, long? userId)
        {
            var row = new AccountSummary(await Store.AddAsync(name, "", $"cookie-{name}")) { RobloxUserId = userId };
            Vm.Accounts.Add(row);
            return row;
        }

        public void Dispose()
        {
            Vm.StopPeriodicRefresh();
            try { if (File.Exists(AccountsPath)) File.Delete(AccountsPath); } catch (IOException) { }
            try { Directory.Delete(IdentityDir, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }

    /// <summary>
    /// A view model with a tray client waiting (<see cref="OldTray"/>), a swapper that succeeds, and its
    /// own copy of Roblox's stored identity. After a successful swap the pre-launch clear names
    /// <see cref="FreshTray"/>, as Roblox's record did live.
    /// </summary>
    private static Rig Build(IRobloxLauncher? launcher = null, bool withSwapper = true, ToggleStreamerIdentity? streamer = null)
    {
        var stopper = new MainViewModelTests.FakeRobloxInstanceStopper { HandoffPlan = HandoffTo(OldTray) };
        var swapper = new FakeTraySwapper();
        swapper.OnSwapped = () => stopper.HandoffPlan = HandoffTo(FreshTray, parentPid: 4242);
        var (vm, store, tracker, path) = MainViewModelTests.Build(
            launcher ?? new MainViewModelTests.RecordingSuccessLauncher(), instanceStopper: stopper, uiDispatcher: new InlineUi(),
            streamerIdentity: streamer);

        var dir = Path.Combine(Path.GetTempPath(), $"rororo-trayswap-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        var rig = new Rig { Vm = vm, Store = store, Tracker = tracker, Stopper = stopper, Swapper = swapper, AccountsPath = path, IdentityDir = dir };
        File.WriteAllText(rig.IdentityFile, """{"Username":"SentinelFake","DisplayName":"SentinelFake","UserId":"1"}""");
        vm.AppStoragePath = rig.IdentityFile;
        vm.HandoffPollDelay = _ => Task.CompletedTask;
        tracker.OnAttachExisting = (id, pid) => { rig.Adopted.Add((id, pid)); return true; };
        if (withSwapper)
        {
            vm.TraySwapper = swapper;
        }

        return rig;
    }

    [Fact]
    public async Task ATrayLeftByAnotherAccount_IsSwapped_AndTheLaunchGoesAhead()
    {
        var launcher = new MainViewModelTests.RecordingSuccessLauncher();
        using var rig = Build(launcher);
        var owner = await rig.AddAsync("PapasFake", 1);
        var other = await rig.AddAsync("EstePapaFake", 2);
        GameCloses(rig.Tracker, owner);

        await rig.Vm.LaunchAccountForPluginAsync(other, new LaunchTarget.Place(5)).WaitAsync(Limit);

        Assert.Single(launcher.Launches);
        Assert.False(rig.Vm.HandoffRefusedShowing);
        Assert.True(rig.Vm.HasPendingHandoff(other.Id));
        Assert.Equal(OldTray, Assert.Single(rig.Swapper.Calls).TrayPid);
    }

    [Fact]
    public async Task AfterASwap_TheFreshTrayClientIsTheOneAdopted()
    {
        using var rig = Build();
        var owner = await rig.AddAsync("PapasFake", 1);
        var other = await rig.AddAsync("EstePapaFake", 2);
        GameCloses(rig.Tracker, owner);
        rig.Vm.TrayClientWindowState = _ => true;

        await rig.Vm.LaunchAccountForPluginAsync(other, new LaunchTarget.Place(5)).WaitAsync(Limit);
        rig.Tracker.RaiseAttached(new RobloxProcessEventArgs(other.Id, 9001));
        rig.Tracker.RaiseExited(new RobloxProcessEventArgs(other.Id, 9001) { ExitCode = 0, Uptime = TimeSpan.FromSeconds(5) });
        await rig.Vm.TrayHandoffTask!.WaitAsync(Limit);

        Assert.Equal([(other.Id, FreshTray)], rig.Adopted);
    }

    [Fact]
    public async Task ATrayWhoseOwnerIsUnknown_IsSwappedToo()
    {
        // Roblox restarts its tray client on a timer; the new one's parent is the old tray client, not a
        // game (2026-12-03, appRestartTimer). No owner can be named, and none is needed.
        using var rig = Build();
        var alt = await rig.AddAsync("AltFake", 2);

        await rig.Vm.LaunchAccountForPluginAsync(alt, new LaunchTarget.Place(5)).WaitAsync(Limit);

        Assert.True(rig.Vm.HasPendingHandoff(alt.Id));
        Assert.False(rig.Vm.HandoffRefusedShowing);
    }

    [Fact]
    public async Task TheSwapper_IsGivenTheStampedName_AndReadsItFromTheStoredIdentity()
    {
        using var rig = Build();
        var alt = await rig.AddAsync("AltFake", 2);

        await rig.Vm.LaunchAccountForPluginAsync(alt, new LaunchTarget.Place(5)).WaitAsync(Limit);

        var call = Assert.Single(rig.Swapper.Calls);
        Assert.Equal("AltFake", call.StoredName);
        Assert.Equal("AltFake", call.ReadBack); // the launch's stamp, read from the file the fresh client will read
    }

    [Theory]
    [InlineData(TraySwapOutcome.InstallUnreadable)]
    [InlineData(TraySwapOutcome.StoredNameMismatch)]
    [InlineData(TraySwapOutcome.StartFailed)]
    [InlineData(TraySwapOutcome.RecordNotTaken)]
    public async Task ASwapThatDoesNotComplete_HoldsTheLaunch(TraySwapOutcome outcome)
    {
        var launcher = new MainViewModelTests.RecordingSuccessLauncher();
        using var rig = Build(launcher);
        rig.Swapper.Result = new TraySwapResult(outcome);
        var alt = await rig.AddAsync("AltFake", 2);

        await rig.Vm.LaunchAccountForPluginAsync(alt, new LaunchTarget.Place(5)).WaitAsync(Limit);

        Assert.Empty(launcher.Launches);
        Assert.False(rig.Vm.HasPendingHandoff(alt.Id));
        Assert.True(rig.Vm.HandoffRefusedShowing);
        Assert.Equal(string.Empty, rig.Vm.HandoffRefusedOwner);
    }

    [Fact]
    public async Task AfterASwap_APlanThatNamesAnotherTrayClient_HoldsTheLaunch()
    {
        // The swapper saw Roblox's record name the fresh client, and the clear right after disagrees.
        var launcher = new MainViewModelTests.RecordingSuccessLauncher();
        using var rig = Build(launcher);
        rig.Swapper.OnSwapped = null; // the plan keeps naming the old tray client
        var alt = await rig.AddAsync("AltFake", 2);

        await rig.Vm.LaunchAccountForPluginAsync(alt, new LaunchTarget.Place(5)).WaitAsync(Limit);

        Assert.Empty(launcher.Launches);
        Assert.True(rig.Vm.HandoffRefusedShowing);
    }

    [Fact]
    public async Task AnAccountWithNoUserId_IsHeld_BecauseNothingStampedItsName()
    {
        var launcher = new MainViewModelTests.RecordingSuccessLauncher();
        using var rig = Build(launcher);
        var alt = await rig.AddAsync("AltFake", userId: null);

        await rig.Vm.LaunchAccountForPluginAsync(alt, new LaunchTarget.Place(5)).WaitAsync(Limit);

        Assert.Empty(rig.Swapper.Calls);
        Assert.Empty(launcher.Launches);
        Assert.True(rig.Vm.HandoffRefusedShowing);
    }

    // --- The account whose game left the tray client gets a fresh one too ---

    [Fact]
    public async Task TheTrayClientTheAccountsOwnGameLeft_IsReplacedToo_AndTheFreshOneIsAdopted()
    {
        // Live 2026-12-06, 23:31 and again 23:35: an account's relaunch went straight into the tray client
        // its own game had left, and Roblox's human check came up under another account's name. The stamp
        // line read "was" that other account both times. A tray client carries the name the stored
        // identity held when it started, which is the last name any client wrote, not its parent's.
        using var rig = Build();
        var owner = await rig.AddAsync("LeonFake", 1);
        await rig.AddAsync("EstePapaFake", 2); // launched in between; its name is what the old tray client read
        GameCloses(rig.Tracker, owner);
        rig.Vm.TrayClientWindowState = _ => true;

        await rig.Vm.LaunchAccountForPluginAsync(owner, new LaunchTarget.Place(5)).WaitAsync(Limit);
        rig.Tracker.RaiseAttached(new RobloxProcessEventArgs(owner.Id, 9001));
        rig.Tracker.RaiseExited(new RobloxProcessEventArgs(owner.Id, 9001) { ExitCode = 0, Uptime = TimeSpan.FromSeconds(5) });
        await rig.Vm.TrayHandoffTask!.WaitAsync(Limit);

        var call = Assert.Single(rig.Swapper.Calls);
        Assert.Equal(OldTray, call.TrayPid);
        Assert.Equal("LeonFake", call.StoredName);
        Assert.Equal([(owner.Id, FreshTray)], rig.Adopted);
    }

    [Theory]
    [InlineData(TraySwapOutcome.InstallUnreadable)]
    [InlineData(TraySwapOutcome.StoredNameMismatch)]
    [InlineData(TraySwapOutcome.StartFailed)]
    [InlineData(TraySwapOutcome.RecordNotTaken)]
    public async Task TheOwnersLaunch_IsHeld_WhenItsTrayClientCannotBeReplaced(TraySwapOutcome outcome)
    {
        // The old tray client is never the fallback: nothing shows which name it carries.
        var launcher = new MainViewModelTests.RecordingSuccessLauncher();
        using var rig = Build(launcher);
        rig.Swapper.Result = new TraySwapResult(outcome);
        var owner = await rig.AddAsync("LeonFake", 1);
        GameCloses(rig.Tracker, owner);

        await rig.Vm.LaunchAccountForPluginAsync(owner, new LaunchTarget.Place(5)).WaitAsync(Limit);

        Assert.Empty(launcher.Launches);
        Assert.False(rig.Vm.HasPendingHandoff(owner.Id));
        Assert.True(rig.Vm.HandoffRefusedShowing);
    }

    [Fact]
    public async Task AHeldLaunch_NamesNoAccount_EvenWhenRoRoRoKnowsWhoseGameLeftTheTrayClient()
    {
        // Until 2026-12-06 the notice said "Roblox would have opened it as <owner>. Launch <owner> first".
        // Whose game left a tray client does not say whose name it carries, and the owner's launch is
        // no longer a way to use it up.
        using var rig = Build();
        rig.Swapper.Result = new TraySwapResult(TraySwapOutcome.RecordNotTaken);
        var owner = await rig.AddAsync("PapasFake", 1);
        var other = await rig.AddAsync("EstePapaFake", 2);
        GameCloses(rig.Tracker, owner);

        await rig.Vm.LaunchAccountForPluginAsync(other, new LaunchTarget.Place(5)).WaitAsync(Limit);

        Assert.True(rig.Vm.HandoffRefusedShowing);
        Assert.Equal(string.Empty, rig.Vm.HandoffRefusedOwner);
    }

    [Fact]
    public async Task ALaunchThatGoesAhead_ClearsTheHoldNotice()
    {
        var launcher = new MainViewModelTests.RecordingSuccessLauncher();
        using var rig = Build(launcher);
        var alt = await rig.AddAsync("AltFake", 2);
        rig.Swapper.Result = new TraySwapResult(TraySwapOutcome.StartFailed);
        await rig.Vm.LaunchAccountForPluginAsync(alt, new LaunchTarget.Place(5)).WaitAsync(Limit);
        Assert.True(rig.Vm.HandoffRefusedShowing);

        rig.Swapper.Result = new TraySwapResult(TraySwapOutcome.Swapped, FreshTray);
        await rig.Vm.LaunchAccountForPluginAsync(alt, new LaunchTarget.Place(5)).WaitAsync(Limit);

        Assert.Single(launcher.Launches);
        Assert.True(rig.Vm.HasPendingHandoff(alt.Id));
        Assert.False(rig.Vm.HandoffRefusedShowing);
    }

    // --- One handoff at a time ---

    [Fact]
    public async Task ASecondLaunch_WaitsUntilTheFirstHandoffIsAdopted()
    {
        // Live 2026-10-26: two launches handed to one tray client seconds apart gave one game and a lost
        // launch. With a swap in play the second launch would also end the tray client the first is loading in.
        var launcher = new MainViewModelTests.RecordingSuccessLauncher();
        using var rig = Build(launcher);
        var first = await rig.AddAsync("FirstFake", 1);
        var second = await rig.AddAsync("SecondFake", 2);
        rig.Vm.TrayClientWindowState = _ => true;

        await rig.Vm.LaunchAccountForPluginAsync(first, new LaunchTarget.Place(5)).WaitAsync(Limit);
        var clearsAfterFirst = rig.Stopper.StopIdleTrayClientsCalls;
        var secondLaunch = rig.Vm.LaunchAccountForPluginAsync(second, new LaunchTarget.Place(5));
        await Task.Delay(150);

        Assert.False(secondLaunch.IsCompleted);
        Assert.Equal(clearsAfterFirst, rig.Stopper.StopIdleTrayClientsCalls); // not even looked at the tray clients yet
        Assert.Single(launcher.Launches);

        rig.Stopper.HandoffPlan = TrayHandoffPlan.Nothing; // the fresh tray client now runs the first game
        rig.Tracker.RaiseAttached(new RobloxProcessEventArgs(first.Id, 9001));
        rig.Tracker.RaiseExited(new RobloxProcessEventArgs(first.Id, 9001) { ExitCode = 0, Uptime = TimeSpan.FromSeconds(5) });
        await secondLaunch.WaitAsync(Limit);

        Assert.Equal(2, launcher.Launches.Count);
        Assert.Equal([(first.Id, FreshTray)], rig.Adopted);
    }

    [Fact]
    public async Task ALaunchThatDoesNotStart_DoesNotMakeTheNextOneWait()
    {
        using var rig = Build(new RefusingLauncher());
        var first = await rig.AddAsync("FirstFake", 1);
        var second = await rig.AddAsync("SecondFake", 2);

        await rig.Vm.LaunchAccountForPluginAsync(first, new LaunchTarget.Place(5)).WaitAsync(Limit);
        await rig.Vm.LaunchAccountForPluginAsync(second, new LaunchTarget.Place(5)).WaitAsync(Limit);

        Assert.Equal(2, rig.Swapper.Calls.Count); // the second reached its own swap instead of waiting out the first
    }

    [Fact]
    public async Task ALauncherThatCrashes_DoesNotMakeTheNextOneWait()
    {
        var launcher = new MainViewModelTests.RecordingSuccessLauncher();
        using var rig = Build(launcher);
        var first = await rig.AddAsync("FirstFake", 1);
        var second = await rig.AddAsync("SecondFake", 2);
        rig.Vm.StaleHandoffLogCheck = _ => false;

        await rig.Vm.LaunchAccountForPluginAsync(first, new LaunchTarget.Place(5)).WaitAsync(Limit);
        rig.Tracker.RaiseAttached(new RobloxProcessEventArgs(first.Id, 9001));
        rig.Tracker.RaiseExited(new RobloxProcessEventArgs(first.Id, 9001) { ExitCode = StaleTrayHandoff.FastFailExitCode, Uptime = TimeSpan.FromSeconds(3) });
        await rig.Vm.LaunchAccountForPluginAsync(second, new LaunchTarget.Place(5)).WaitAsync(Limit);

        Assert.Equal(2, launcher.Launches.Count);
    }

    [Fact]
    public async Task ASecondLaunch_ThatGaveUpWaiting_NeverTakesTheTrayClientAnotherLaunchIsUsing()
    {
        var launcher = new MainViewModelTests.RecordingSuccessLauncher();
        using var rig = Build(launcher);
        var first = await rig.AddAsync("FirstFake", 1);
        var second = await rig.AddAsync("SecondFake", 2);
        rig.Vm.HandoffGateWait = TimeSpan.FromMilliseconds(50);

        await rig.Vm.LaunchAccountForPluginAsync(first, new LaunchTarget.Place(5)).WaitAsync(Limit);
        // The first launch is still on its way to FreshTray (a slow Roblox install, say) when the second gives up waiting.
        await rig.Vm.LaunchAccountForPluginAsync(second, new LaunchTarget.Place(5)).WaitAsync(Limit);

        Assert.Single(rig.Swapper.Calls);        // only the first launch swapped
        Assert.Single(launcher.Launches);
        Assert.True(rig.Vm.HandoffRefusedShowing);
        Assert.Equal(first.RenderName, rig.Vm.HandoffRefusedOwner);
    }

    [Fact]
    public async Task TurningStreamerModeOn_MasksTheOwnerInTheHandoffRefusedLine() // #359
    {
        var streamer = new ToggleStreamerIdentity();
        using var rig = Build(new MainViewModelTests.RecordingSuccessLauncher(), streamer: streamer);
        var first = await rig.AddAsync("FirstFake", 1);
        var second = await rig.AddAsync("SecondFake", 2);
        first.AttachIdentityProvider(streamer);
        second.AttachIdentityProvider(streamer);
        rig.Vm.HandoffGateWait = TimeSpan.FromMilliseconds(50);

        await rig.Vm.LaunchAccountForPluginAsync(first, new LaunchTarget.Place(5)).WaitAsync(Limit);
        await rig.Vm.LaunchAccountForPluginAsync(second, new LaunchTarget.Place(5)).WaitAsync(Limit);
        Assert.Contains("FirstFake", rig.Vm.RobloxLine.Top!.Text);

        await streamer.SetActiveAsync(true);

        Assert.DoesNotContain("FirstFake", rig.Vm.RobloxLine.Top!.Text);
        Assert.Equal(first.RenderName, rig.Vm.HandoffRefusedOwner);
    }
}
