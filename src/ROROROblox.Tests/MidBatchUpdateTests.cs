using System.IO;
using ROROROblox.App.Localization;
using ROROROblox.App.Update;
using ROROROblox.App.ViewModels;
using ROROROblox.Core;
using ROROROblox.Core.Diagnostics;

namespace ROROROblox.Tests;

/// <summary>
/// A batch that meets a Roblox install anyway (update-action spec section 10): the accounts not launched yet
/// wait for it and go on by themselves, or are left alone at the cap. The installer scan, the launcher and
/// the wait are faked, so nothing here sleeps or starts a process.
/// </summary>
public sealed class MidBatchUpdateTests : IDisposable
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);

    private readonly Probe _probe = new();
    private readonly Launcher _launcher = new();
    private readonly Strap _strap = new();
    private readonly List<TimeSpan> _waits = [];
    private MainViewModel _vm = null!;
    private string _path = string.Empty;

    public void Dispose()
    {
        try { File.Delete(_path); } catch (IOException) { }
    }

    private async Task<List<AccountSummary>> Build(params string[] names)
    {
        var (vm, store, _, path) = MainViewModelTests.Build(_launcher, bloxstrapDetector: _strap, updateProbe: _probe);
        (_vm, _path) = (vm, path);
        vm.InterLaunchThrottle = TimeSpan.Zero;
        vm.AnchorWait = TimeSpan.FromMilliseconds(50);
        vm.MidBatchInstallDelay = d =>
        {
            _waits.Add(d);
            return Task.CompletedTask;
        };

        var rows = new List<AccountSummary>();
        foreach (var name in names)
        {
            var row = new AccountSummary(await store.AddAsync(name, "", name)) { IsSelected = true };
            vm.Accounts.Add(row);
            rows.Add(row);
        }

        return rows;
    }

    private Task LaunchAll() => _vm.LaunchAllForTestAsync().WaitAsync(Limit);

    /// <summary>The installer appears once the first client has been started.</summary>
    private void InstallStartsAfterTheFirstLaunch()
        => _launcher.OnLaunch = () =>
        {
            if (_launcher.Cookies.Count == 1) _probe.InstallerRunning = true;
        };

    [Fact]
    public async Task AnInstallAfterTheFirstLaunch_HoldsTheRest_ThenLaunchesThemInOrder()
    {
        await Build("Main", "AltA", "AltB");
        InstallStartsAfterTheFirstLaunch();
        _vm.MidBatchInstallDelay = d =>
        {
            _waits.Add(d);
            Assert.Equal(["Main"], _launcher.Cookies);
            Assert.Equal(Loc.Get("Shell_RobloxUpdate_InstallingMidBatch"), _vm.StatusBanner);
            if (_waits.Count == 3) _probe.InstallerRunning = false;
            return Task.CompletedTask;
        };

        await LaunchAll();

        Assert.Equal(["Main", "AltA", "AltB"], _launcher.Cookies);
        Assert.Equal(3, _waits.Count);
        Assert.All(_waits, w => Assert.Equal(TimeSpan.FromSeconds(2), w));
        Assert.NotEqual(Loc.Get("Shell_RobloxUpdate_InstallingMidBatch"), _vm.StatusBanner);
    }

    [Fact]
    public async Task NoInstaller_NothingWaits()
    {
        await Build("Main", "AltA", "AltB");

        await LaunchAll();

        Assert.Equal(["Main", "AltA", "AltB"], _launcher.Cookies);
        Assert.Empty(_waits);
    }

    [Fact]
    public async Task AnInstallAlreadyRunning_DoesNotHoldTheFirstLaunch()
    {
        await Build("Main");
        _probe.InstallerRunning = true;

        await LaunchAll();

        Assert.Equal(["Main"], _launcher.Cookies);
        Assert.Empty(_waits);
    }

    [Fact]
    public async Task AtTheCap_TheRestAreNotLaunched_AndTheBatchSaysItIsHeld()
    {
        await Build("Main", "AltA", "AltB");
        InstallStartsAfterTheFirstLaunch();

        await LaunchAll();

        Assert.Equal(["Main"], _launcher.Cookies);
        Assert.Equal(150, _waits.Count); // 5 minutes of 2 s looks
        Assert.Equal(Loc.Get("Shell_RobloxUpdate_HeldMidBatch"), _vm.StatusBanner);
        Assert.False(_vm.IsBusy);
    }

    [Fact]
    public async Task UnderAStrap_NothingWaits()
    {
        _strap.Handling = true;
        await Build("Main", "Alt");
        InstallStartsAfterTheFirstLaunch();

        await LaunchAll();

        Assert.Equal(["Main", "Alt"], _launcher.Cookies);
        Assert.Empty(_waits);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AFollowRowAfterTheDirectBatch_IsHeldToo(bool squad)
    {
        var rows = await Build("Main", "Alt");
        rows[1].JoinViaFriend = true;
        _vm.FlaggedLaunchPrompt = _ => new FlaggedLaunchChoice.FollowAccount(42);
        InstallStartsAfterTheFirstLaunch();

        var batch = squad
            ? _vm.SquadLaunchAsync(new LaunchTarget.PrivateServer(5, "code", PrivateServerCodeKind.LinkCode))
            : _vm.LaunchAllForTestAsync();
        await batch.WaitAsync(Limit);

        Assert.Equal(["Main"], _launcher.Cookies);
        Assert.Equal(150, _waits.Count);
        Assert.Equal(Loc.Get("Shell_RobloxUpdate_HeldMidBatch"), _vm.StatusBanner);
    }

    [Fact]
    public async Task AfterThePreWarmHold_ALaterInstallStillHoldsTheRest()
    {
        var rows = await Build("Main", "AltA", "AltB");
        _probe.State = new RobloxUpdateState(RobloxUpdateKind.Pending, RobloxUpdateDirection.Older, new Version(0, 751, 0, 1));
        _launcher.OnLaunch = () =>
        {
            rows[0].IsRunning = true; // #1 attached: the pre-warm hold releases
            if (_launcher.Cookies.Count == 2) _probe.InstallerRunning = true;
        };
        _vm.MidBatchInstallDelay = d =>
        {
            _waits.Add(d);
            Assert.Equal(["Main", "AltA"], _launcher.Cookies);
            _probe.InstallerRunning = false;
            return Task.CompletedTask;
        };

        await LaunchAll();

        Assert.Equal(["Main", "AltA", "AltB"], _launcher.Cookies);
        Assert.Single(_waits);
    }

    private sealed class Probe : IRobloxUpdateProbe
    {
        public RobloxUpdateState State = new(RobloxUpdateKind.Current);
        public bool InstallerRunning;
        public bool IsInstallerRunning() => InstallerRunning;
        public bool IsUpdateChurnActive() => false;
        public Task<bool> IsUpdatePendingAsync(CancellationToken ct = default) => Task.FromResult(State.Kind == RobloxUpdateKind.Pending);
        public Task<RobloxUpdateState> GetUpdateStateAsync(CancellationToken ct = default) => Task.FromResult(State);
        public RobloxUpdateState CompareInstalledTo(Version latest) => State;
    }

    /// <summary>Records which account started, by its cookie (the account's name here).</summary>
    private sealed class Launcher : IRobloxLauncher
    {
        private int _nextPid = 5000;
        public readonly List<string> Cookies = [];
        public Action? OnLaunch;

        public Task<LaunchResult> LaunchAsync(string cookie, LaunchTarget target, int? fpsCap = null, long? browserTrackerId = null)
        {
            Cookies.Add(cookie);
            OnLaunch?.Invoke();
            return Task.FromResult<LaunchResult>(new LaunchResult.Started(_nextPid++, DateTimeOffset.UtcNow));
        }

        public Task<LaunchResult> LaunchAsync(string cookie, string? placeUrl = null, int? fpsCap = null, long? browserTrackerId = null)
            => throw new NotImplementedException();
    }

    private sealed class Strap : IBloxstrapDetector
    {
        public bool Handling;
        public bool IsBloxstrapHandler() => false;
        public bool IsStrapHandlingLaunches() => Handling;
    }
}
