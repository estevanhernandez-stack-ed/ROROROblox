using System.IO;
using ROROROblox.App.Localization;
using ROROROblox.App.Update;
using ROROROblox.App.ViewModels;
using ROROROblox.Core;
using ROROROblox.Core.Diagnostics;

namespace ROROROblox.Tests;

/// <summary>
/// The offer in front of a batch: when it shows, and what each answer launches. The updater, the update
/// probe, the launcher and the window are faked.
/// </summary>
public sealed class UpdateBeforeBatchTests : IDisposable
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);
    private static readonly Version Latest = new(0, 751, 0, 7511608);
    private static readonly RobloxUpdateState Behind = new(RobloxUpdateKind.Pending, RobloxUpdateDirection.Newer, Latest);
    private static readonly RobloxUpdateState UpToDate = new(RobloxUpdateKind.Current);

    private readonly Probe _probe = new() { State = Behind };
    private readonly Updater _updater = new();
    private readonly Launcher _launcher = new();
    private readonly Strap _strap = new();
    private readonly Queue<UpdateBeforeBatchChoice> _answers = new();
    private int _asked;
    private MainViewModel _vm = null!;
    private IAccountStore _store = null!;
    private string _path = string.Empty;

    public void Dispose()
    {
        try { File.Delete(_path); } catch (IOException) { }
    }

    private async Task<List<AccountSummary>> Build(params string[] names)
    {
        var (vm, store, _, path) = MainViewModelTests.Build(
            _launcher,
            bloxstrapDetector: _strap,
            updateProbe: _probe,
            robloxUpdater: _updater,
            robloxInstalled: () => true);
        (_vm, _store, _path) = (vm, store, path);
        vm.InterLaunchThrottle = TimeSpan.Zero;
        vm.ServerVerificationPollInterval = TimeSpan.Zero;
        vm.ServerVerificationMaxWait = TimeSpan.Zero;
        vm.SquadServerResolveMaxWait = TimeSpan.Zero;
        vm.AnchorWait = TimeSpan.FromMilliseconds(50);
        vm.UpdateBeforeBatchPrompt = () =>
        {
            _asked++;
            return _answers.Dequeue();
        };

        var rows = new List<AccountSummary>();
        foreach (var name in names)
        {
            var row = new AccountSummary(await _store.AddAsync(name, "", name)) { IsSelected = true };
            vm.Accounts.Add(row);
            rows.Add(row);
        }

        return rows;
    }

    private Task LaunchAll() => _vm.LaunchAllForTestAsync().WaitAsync(Limit);

    [Theory]
    [InlineData(RobloxUpdateResult.Updated)]
    [InlineData(RobloxUpdateResult.AlreadyCurrent)]
    public async Task UpdateFirst_ThatSucceeds_LaunchesTheSameAccountsInTheSameOrder(RobloxUpdateResult result)
    {
        await Build("Main", "AltA", "AltB");
        _answers.Enqueue(UpdateBeforeBatchChoice.UpdateFirst);
        _updater.Result = result;
        _updater.OnUpdate = () =>
        {
            Assert.Empty(_launcher.Cookies); // nothing starts before the update
            _probe.State = UpToDate;
        };

        await LaunchAll();

        Assert.Equal(1, _asked);
        Assert.Single(_updater.Targets);
        Assert.Equal(["Main", "AltA", "AltB"], _launcher.Cookies);
        Assert.Equal(2, _probe.Reads); // the gate, then a fresh read after the update
    }

    [Theory]
    [InlineData(RobloxUpdateResult.DidNotFinish)]
    [InlineData(RobloxUpdateResult.TookTooLong)]
    public async Task UpdateFirst_ThatFails_LaunchesNothing_AndSaysTheBatchIsHeld(RobloxUpdateResult result)
    {
        await Build("Main", "Alt");
        _answers.Enqueue(UpdateBeforeBatchChoice.UpdateFirst);
        _updater.Result = result;

        await LaunchAll();

        Assert.Empty(_launcher.Cookies);
        Assert.Equal(Loc.Get("Shell_RobloxUpdate_Held"), _vm.StatusBanner);
        Assert.False(_vm.IsBusy);
    }

    [Fact]
    public async Task Cancel_LaunchesNothing_AndStartsNoUpdate()
    {
        await Build("Main", "Alt");
        _answers.Enqueue(UpdateBeforeBatchChoice.Cancel);

        await LaunchAll();

        Assert.Empty(_launcher.Cookies);
        Assert.Empty(_updater.Targets);
        Assert.Equal(string.Empty, _vm.StatusBanner);
        Assert.False(_vm.IsBusy);
    }

    [Fact]
    public async Task LaunchAnyway_KeepsThePreWarmHold()
    {
        var rows = await Build("Main", "Alt");
        _answers.Enqueue(UpdateBeforeBatchChoice.LaunchAnyway);

        var batch = _vm.LaunchAllForTestAsync();
        var deadline = DateTime.UtcNow + Limit;
        while (!_vm.RobloxUpdating && DateTime.UtcNow < deadline) await Task.Delay(10);

        Assert.True(_vm.RobloxUpdating);
        Assert.Equal(["Main"], _launcher.Cookies);
        rows[0].IsRunning = true; // #1 attached: the hold releases
        await batch.WaitAsync(Limit);

        Assert.Equal(["Main", "Alt"], _launcher.Cookies);
        Assert.Empty(_updater.Targets);
    }

    [Fact]
    public async Task SquadLaunch_AsksToo_AndCancelLaunchesNothing()
    {
        await Build("Main", "Alt");
        _answers.Enqueue(UpdateBeforeBatchChoice.Cancel);

        await _vm.SquadLaunchAsync(new LaunchTarget.PrivateServer(5, "code", PrivateServerCodeKind.LinkCode)).WaitAsync(Limit);

        Assert.Equal(1, _asked);
        Assert.Empty(_launcher.Cookies);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Cancel_WithAFollowRowInTheBatch_AsksNothingFurther(bool squad)
    {
        var rows = await Build("Main", "Alt");
        rows[1].JoinViaFriend = true;
        _vm.FlaggedLaunchPrompt = _ => throw new InvalidOperationException("must not ask");
        _answers.Enqueue(UpdateBeforeBatchChoice.Cancel);

        var batch = squad
            ? _vm.SquadLaunchAsync(new LaunchTarget.PrivateServer(5, "code", PrivateServerCodeKind.LinkCode))
            : _vm.LaunchAllForTestAsync();
        await batch.WaitAsync(Limit);

        Assert.Equal(1, _asked);
        Assert.Empty(_launcher.Cookies);
    }

    [Theory]
    [InlineData(RobloxUpdateKind.Current, RobloxUpdateDirection.None)]
    [InlineData(RobloxUpdateKind.Unknown, RobloxUpdateDirection.None)]
    public async Task NotBehind_NoOffer(RobloxUpdateKind kind, RobloxUpdateDirection direction)
    {
        await Build("Main", "Alt");
        _probe.State = new RobloxUpdateState(kind, direction, Latest);

        await LaunchAll();

        Assert.Equal(0, _asked);
        Assert.Equal(["Main", "Alt"], _launcher.Cookies);
    }

    [Fact]
    public async Task AnOlderRoblox_NoOffer()
    {
        var rows = await Build("Main", "Alt");
        _probe.State = new RobloxUpdateState(RobloxUpdateKind.Pending, RobloxUpdateDirection.Older, Latest);
        _launcher.OnLaunch = () => rows[0].IsRunning = true; // release the pre-warm hold

        await LaunchAll();

        Assert.Equal(0, _asked);
        Assert.Equal(["Main", "Alt"], _launcher.Cookies);
    }

    [Fact]
    public async Task UnderAStrap_NoOffer()
    {
        _strap.Handling = true;
        await Build("Main", "Alt");

        await LaunchAll();

        Assert.Equal(0, _asked);
        Assert.Equal(["Main", "Alt"], _launcher.Cookies);
    }

    [Fact]
    public async Task OneAccount_NoOffer()
    {
        await Build("Main");

        await LaunchAll();

        Assert.Equal(0, _asked);
        Assert.Equal(["Main"], _launcher.Cookies);
    }

    [Fact]
    public async Task ADispatchNobodyClickedFor_NoOffer()
    {
        var rows = await Build("Main", "Alt");
        _launcher.OnLaunch = () => rows[0].IsRunning = true;

        var launched = await _vm.DispatchBatchAsync(rows, overrideTarget: null, (_, _, _) => string.Empty).WaitAsync(Limit);

        Assert.True(launched);
        Assert.Equal(0, _asked);
        Assert.Equal(["Main", "Alt"], _launcher.Cookies);
    }

    private sealed class Probe : IRobloxUpdateProbe
    {
        public RobloxUpdateState State = RobloxUpdateState.Unknown;
        public int Reads;
        public bool IsInstallerRunning() => false;
        public bool IsUpdateChurnActive() => false;
        public Task<bool> IsUpdatePendingAsync(CancellationToken ct = default) => Task.FromResult(State.Kind == RobloxUpdateKind.Pending);
        public Task<RobloxUpdateState> GetUpdateStateAsync(CancellationToken ct = default) { Reads++; return Task.FromResult(State); }
        public RobloxUpdateState CompareInstalledTo(Version latest) => State;
    }

    private sealed class Updater : IRobloxUpdater
    {
        public RobloxUpdateResult Result = RobloxUpdateResult.Updated;
        public Action? OnUpdate;
        public readonly List<Version?> Targets = [];

        public Task<RobloxUpdateResult> UpdateAsync(Version? target, IProgress<string>? progress, CancellationToken ct)
        {
            Targets.Add(target);
            OnUpdate?.Invoke();
            return Task.FromResult(Result);
        }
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
