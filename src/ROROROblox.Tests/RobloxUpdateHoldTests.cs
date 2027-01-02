using System.IO;
using ROROROblox.App.Plugins;
using ROROROblox.App.Plugins.Adapters;
using ROROROblox.App.ViewModels;
using ROROROblox.Core;
using ROROROblox.Core.Diagnostics;

namespace ROROROblox.Tests;

/// <summary>
/// While Roblox's installer runs, nothing nobody clicked starts a client: auto-rejoin and the relaunches it
/// owes hold, a plugin's launch is refused with a code, the startup launch and the automatic sign-in reset
/// wait. A person's own click is not held. The updater is faked: no test starts an installer or a client.
/// </summary>
public sealed class RobloxUpdateHoldTests
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);

    private sealed class InlineUi : IUiDispatcher
    {
        public void Invoke(Action action) => action();
    }

    /// <summary>An update that runs until the test ends it.</summary>
    private sealed class HeldUpdater : IRobloxUpdater
    {
        private TaskCompletionSource<RobloxUpdateResult> _end = new();

        public Task<RobloxUpdateResult> UpdateAsync(Version? target, IProgress<string>? progress, CancellationToken ct)
            => _end.Task;

        public void End()
        {
            var ending = _end;
            _end = new();
            ending.SetResult(RobloxUpdateResult.Updated);
        }
    }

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

    private sealed class Rig : IDisposable
    {
        public required MainViewModel Vm;
        public required IAccountStore Store;
        public required MainViewModelTests.FakeRobloxProcessTracker Tracker;
        public required HeldUpdater Updater;
        public required MainViewModelTests.FakeRobloxInstanceStopper Stopper;
        public required string Path;
        private Task? _update;

        public void StartUpdate()
        {
            _update = Vm.RunRobloxUpdateAsync();
            Assert.True(Vm.IsUpdatingRoblox);
        }

        public async Task EndUpdateAsync()
        {
            Updater.End();
            await _update!.WaitAsync(Limit);
            Assert.False(Vm.IsUpdatingRoblox);
        }

        public void Dispose()
        {
            Vm.StopPeriodicRefresh();
            try { File.Delete(Path); } catch (IOException) { }
        }
    }

    private static Rig Build(IRobloxLauncher launcher)
    {
        var updater = new HeldUpdater();
        var stopper = new MainViewModelTests.FakeRobloxInstanceStopper();
        var (vm, store, tracker, path) = MainViewModelTests.Build(
            launcher, instanceStopper: stopper, uiDispatcher: new InlineUi(),
            runningProbe: new SignInResetViewModelTests.ListProbe(), robloxUpdater: updater);
        return new Rig { Vm = vm, Store = store, Tracker = tracker, Updater = updater, Stopper = stopper, Path = path };
    }

    private static AccountPresenceEventArgs P(Guid id, bool inGame, DateTimeOffset at) =>
        inGame ? new(id, UserPresenceType.InGame, 5, "Game", at, new ServerInstance(5, "job-1"))
               : new(id, UserPresenceType.Offline, null, null, at);

    private static async Task<AccountSummary> RunningAltAsync(Rig rig, DateTimeOffset t0)
    {
        await rig.Store.AddAsync("Main", "", "m"); // the main is never rejoined
        var alt = new AccountSummary(await rig.Store.AddAsync("Alt", "", "c")) { AutoRejoin = true, RobloxUserId = 2 };
        rig.Vm.Accounts.Add(alt);
        rig.Vm.WaitForClientExitAsync = id =>
        {
            rig.Tracker.RaiseExited(new RobloxProcessEventArgs(id, 4242));
            return Task.CompletedTask;
        };
        rig.Tracker.RaiseAttached(new RobloxProcessEventArgs(alt.Id, 4242));
        rig.Vm.ApplyPresence(P(alt.Id, true, t0));
        await rig.Vm.RunAutoRejoinAsync(t0).WaitAsync(Limit);
        rig.Vm.ApplyPresence(P(alt.Id, false, t0.AddMinutes(1)));
        return alt;
    }

    [Fact]
    public async Task AutoRejoin_HoldsWhileUpdating_AndResumesWithTheTimeItHad_NotTheTimeOfTheUpdate()
    {
        var launcher = new MainViewModelTests.RecordingSuccessLauncher();
        using var rig = Build(launcher);
        var t0 = DateTimeOffset.UtcNow;
        await RunningAltAsync(rig, t0);
        rig.StartUpdate();

        foreach (var minutes in new[] { 1.5, 4, 6, 30 })
        {
            await rig.Vm.RunAutoRejoinAsync(t0.AddMinutes(minutes)).WaitAsync(Limit);
        }

        Assert.Empty(rig.Stopper.StoppedAccountIds);
        Assert.Empty(launcher.Launches);
        await rig.EndUpdateAsync();

        // Out for 1.5 minutes when the hold began: the first pass after it rejoins nothing.
        await rig.Vm.RunAutoRejoinAsync(t0.AddMinutes(30.5)).WaitAsync(Limit);
        Assert.Empty(launcher.Launches);

        await rig.Vm.RunAutoRejoinAsync(t0.AddMinutes(32.5)).WaitAsync(Limit);
        Assert.Single(rig.Stopper.StoppedAccountIds);
        Assert.Single(launcher.Launches);
    }

    [Fact]
    public async Task ARelaunchAutoRejoinOwes_WaitsForTheUpdate()
    {
        var launcher = new FailsOnceLauncher();
        using var rig = Build(launcher);
        var t0 = DateTimeOffset.UtcNow;
        await RunningAltAsync(rig, t0);
        await rig.Vm.RunAutoRejoinAsync(t0.AddMinutes(4)).WaitAsync(Limit);
        Assert.Equal(1, launcher.Calls); // stopped, and the relaunch did not start: one is owed

        rig.StartUpdate();
        await rig.Vm.RunAutoRejoinAsync(t0.AddMinutes(4.5)).WaitAsync(Limit);
        await rig.Vm.RunAutoRejoinAsync(t0.AddMinutes(9)).WaitAsync(Limit);
        Assert.Equal(1, launcher.Calls);

        await rig.EndUpdateAsync();
        await rig.Vm.RunAutoRejoinAsync(t0.AddMinutes(9.5)).WaitAsync(Limit);
        Assert.Equal(2, launcher.Calls);
    }

    [Fact]
    public async Task AnUpdateThatStartsWhileARejoinsClientExits_LeavesTheRelaunchOwed()
    {
        var launcher = new MainViewModelTests.RecordingSuccessLauncher();
        using var rig = Build(launcher);
        var t0 = DateTimeOffset.UtcNow;
        var alt = await RunningAltAsync(rig, t0);
        rig.Vm.WaitForClientExitAsync = id =>
        {
            rig.Tracker.RaiseExited(new RobloxProcessEventArgs(id, 4242));
            rig.StartUpdate();
            return Task.CompletedTask;
        };

        await rig.Vm.RunAutoRejoinAsync(t0.AddMinutes(4)).WaitAsync(Limit);
        Assert.Equal(alt.Id, Assert.Single(rig.Stopper.StoppedAccountIds));
        Assert.Empty(launcher.Launches);

        await rig.EndUpdateAsync();
        await rig.Vm.RunAutoRejoinAsync(t0.AddMinutes(8)).WaitAsync(Limit);
        Assert.Single(launcher.Launches);
    }

    public static TheoryData<string> PluginRoutes => new() { "default", "follow", "server" };

    [Theory]
    [MemberData(nameof(PluginRoutes))]
    public async Task APluginsLaunch_IsRefusedWhileUpdating_AndStartsAfter(string route)
    {
        var launcher = new MainViewModelTests.RecordingSuccessLauncher();
        using var rig = Build(launcher);
        var alt = new AccountSummary(await rig.Store.AddAsync("Alt", "", "c")) { RobloxUserId = 2 };
        rig.Vm.Accounts.Add(alt);
        var adapter = new MainViewModelLaunchInvokerAdapter(rig.Vm);
        Task<(bool ok, string? failureReason, int processId, string? reasonCode)> Ask() => route switch
        {
            "default" => adapter.RequestLaunchAsync(alt.Id.ToString()),
            "follow" => adapter.RequestLaunchTargetAsync(alt.Id.ToString(), null, followUserId: 987654),
            _ => adapter.RequestLaunchTargetAsync(alt.Id.ToString(), null, null,
                new PluginGameInstance(8737899170, "0a1b2c3d-0000-4000-8000-000000000001")),
        };
        rig.StartUpdate();

        var (ok, _, _, code) = await Ask().WaitAsync(Limit);

        Assert.False(ok);
        Assert.Equal("roblox-updating", code);
        Assert.Equal(PluginLaunchReasonCodes.RobloxUpdating, code);
        Assert.Empty(launcher.Launches);
        Assert.False(alt.IsLaunching);

        await rig.EndUpdateAsync();
        (ok, _, _, code) = await Ask().WaitAsync(Limit);
        await FlaggedLaunchTests.UntilSettledAsync(alt);

        Assert.True(ok);
        Assert.Null(code);
        Assert.Single(launcher.Launches);
    }

    private static async Task<AccountSummary> AddMainAsync(Rig rig)
    {
        var main = new AccountSummary(await rig.Store.AddAsync("Main", "", "m")) { RobloxUserId = 1, IsMain = true };
        rig.Vm.Accounts.Add(main);
        return main;
    }

    [Fact]
    public async Task TheStartupLaunch_WaitsForTheUpdate_ThenLaunches()
    {
        var launcher = new MainViewModelTests.RecordingSuccessLauncher();
        using var rig = Build(launcher);
        await AddMainAsync(rig);
        var tick = new TaskCompletionSource();
        rig.Vm.RobloxUpdateHoldDelay = _ => tick.Task;
        rig.StartUpdate();

        var startup = rig.Vm.StartMainOnStartupAsync();
        Assert.False(startup.IsCompleted);
        Assert.Empty(launcher.Launches);

        await rig.EndUpdateAsync();
        tick.SetResult();
        await startup.WaitAsync(Limit);

        Assert.Single(launcher.Launches);
    }

    [Fact]
    public async Task TheStartupLaunch_GivesUpWaitingAtTheCap_AndProceeds()
    {
        var launcher = new MainViewModelTests.RecordingSuccessLauncher();
        using var rig = Build(launcher);
        await AddMainAsync(rig);
        var waited = TimeSpan.Zero;
        rig.Vm.RobloxUpdateHoldDelay = d => { waited += d; return Task.CompletedTask; };
        rig.StartUpdate();

        await rig.Vm.StartMainOnStartupAsync().WaitAsync(Limit);

        Assert.Equal(MainViewModel.RobloxUpdateHoldCap, waited);
        Assert.Single(launcher.Launches);
        await rig.EndUpdateAsync();
    }

    [Fact]
    public async Task APersonsOwnClickOnLaunch_IsNotHeld()
    {
        var launcher = new MainViewModelTests.RecordingSuccessLauncher();
        using var rig = Build(launcher);
        var alt = new AccountSummary(await rig.Store.AddAsync("Alt", "", "c")) { RobloxUserId = 2 };
        rig.Vm.Accounts.Add(alt);
        rig.StartUpdate();

        rig.Vm.LaunchAccountCommand.Execute(alt);
        var deadline = DateTime.UtcNow + Limit;
        while (launcher.Launches.Count == 0 && DateTime.UtcNow < deadline)
        {
            await Task.Delay(10);
        }
        await FlaggedLaunchTests.UntilSettledAsync(alt);

        Assert.Single(launcher.Launches);
        await rig.EndUpdateAsync();
    }
}
