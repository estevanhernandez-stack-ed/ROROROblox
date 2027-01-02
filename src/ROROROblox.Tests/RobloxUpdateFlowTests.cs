using System.IO;
using ROROROblox.App.Localization;
using ROROROblox.App.Notices;
using ROROROblox.App.Update;
using ROROROblox.App.ViewModels;
using ROROROblox.Core;
using ROROROblox.Core.Diagnostics;
using ROROROblox.Core.Feeds;

namespace ROROROblox.Tests;

/// <summary>
/// Update Roblox from the view model down, with the updater, the process scan and the window faked: no test
/// starts an installer or a client, or constructs a Window.
/// </summary>
public sealed class RobloxUpdateFlowTests : IDisposable
{
    private static readonly Version Latest = new(0, 751, 0, 7511608);

    private readonly FakeUpdater _updater = new();
    private readonly FakeProbeRunning _running = new();
    private readonly FakeStrap _strap = new();
    private readonly RecordingStopper _stopper = new();
    private readonly List<UpdateRobloxAsk> _asked = [];
    private readonly Queue<UpdateRobloxChoice> _answers = new();
    private readonly List<string> _paths = [];
    private readonly HashSet<int> _stubborn = [];
    private readonly List<Guid> _closed = [];
    private MainViewModel _vm = null!;
    private MainViewModelTests.FakeRobloxProcessTracker _tracker = null!;
    private IAccountStore _store = null!;
    private bool _installed = true;

    public void Dispose()
    {
        foreach (var path in _paths)
        {
            try { File.Delete(path); } catch (IOException) { }
        }
    }

    private void Build()
    {
        var (vm, store, tracker, path) = MainViewModelTests.Build(
            bloxstrapDetector: _strap,
            runningProbe: _running,
            instanceStopper: _stopper,
            robloxUpdater: _updater,
            robloxInstalled: () => _installed);
        _paths.Add(path);
        (_vm, _store, _tracker) = (vm, store, tracker);
        _vm.RobloxVersionRead = () => Latest;
        _vm.UpdateRobloxPrompt = ask =>
        {
            _asked.Add(ask);
            return _answers.Dequeue();
        };
        _vm.RobloxUpdateFlow!.Delay = _ => Task.CompletedTask;
        _tracker.OnRequestClose = id =>
        {
            if (!_tracker.AttachedMap.Remove(id, out var client)) return;
            if (!_stubborn.Contains(client.Pid)) _running.Players.RemoveAll(p => p.Pid == client.Pid);
            _closed.Add(id);
        };
    }

    /// <summary>A row with an open game window RoRoRo launched; Stop takes the process away.</summary>
    private async Task<AccountSummary> OpenGame(string name, int pid, bool exits = true)
    {
        var row = new AccountSummary(await _store.AddAsync(name, "", "cookie")) { IsRunning = true, RunningPid = pid };
        _vm.Accounts.Add(row);
        _tracker.AttachedMap[row.Id] = new TrackedProcess(pid, DateTimeOffset.UtcNow);
        _running.Players.Add(new RobloxProcessInfo(pid, HasWindow: true));
        if (!exits) _stubborn.Add(pid);
        return row;
    }

    [Fact]
    public async Task NoGamesOpen_UpdatesWithTheHeldVersion_AndSaysIt()
    {
        Build();
        _vm.SetRobloxFeedReadings(
            new RobloxUpdateState(RobloxUpdateKind.Pending, RobloxUpdateDirection.Newer, Latest), RobloxStatusReading.None);

        Assert.Equal(RobloxUpdateResult.Updated, await _vm.RunRobloxUpdateAsync());

        Assert.Equal([Latest], _updater.Targets);
        Assert.Empty(_asked);
        Assert.Equal(Loc.Format("Shell_RobloxUpdate_Updated", "0.751"), _vm.StatusBanner);
        Assert.False(_vm.IsUpdatingRoblox);
    }

    [Theory]
    [InlineData(RobloxUpdateDirection.None)]
    [InlineData(RobloxUpdateDirection.Older)]
    public async Task NoNewerReading_GivesTheUpdaterNoTarget(RobloxUpdateDirection direction)
    {
        Build();
        _vm.SetRobloxFeedReadings(
            new RobloxUpdateState(RobloxUpdateKind.Pending, direction, Latest), RobloxStatusReading.None);

        await _vm.RunRobloxUpdateAsync();

        Assert.Equal([null], _updater.Targets);
    }

    [Theory]
    [InlineData(RobloxUpdateResult.AlreadyCurrent, "Shell_RobloxUpdate_AlreadyCurrent")]
    [InlineData(RobloxUpdateResult.DidNotFinish, "Shell_RobloxUpdate_DidNotFinish")]
    [InlineData(RobloxUpdateResult.TookTooLong, "Shell_RobloxUpdate_TookTooLong")]
    [InlineData(RobloxUpdateResult.NotInstalled, "Shell_RobloxUpdate_Tooltip_NotInstalled")]
    [InlineData(RobloxUpdateResult.StrapManaged, "Shell_RobloxUpdate_Tooltip_Strap")]
    public async Task EachResult_HasItsOwnSentence(RobloxUpdateResult result, string key)
    {
        Build();
        _updater.Result = result;

        await _vm.RunRobloxUpdateAsync();

        Assert.Equal(Loc.Get(key), _vm.StatusBanner);
    }

    [Fact]
    public async Task AWindowlessTrayClient_IsNotAnOpenGame()
    {
        Build();
        _running.Players.Add(new RobloxProcessInfo(9, HasWindow: false, "RobloxPlayerBeta.exe --launch-to-tray"));

        await _vm.RunRobloxUpdateAsync();

        Assert.Empty(_asked);
        Assert.Single(_updater.Targets);
        Assert.Empty(_stopper.Stopped);
    }

    [Fact]
    public async Task Cancel_ClosesNothing_AndStartsNothing()
    {
        Build();
        await OpenGame("Alt", 11);
        _answers.Enqueue(UpdateRobloxChoice.Cancel);

        Assert.Null(await _vm.RunRobloxUpdateAsync());

        var ask = Assert.Single(_asked);
        Assert.Equal(["Alt"], ask.AccountNames);
        Assert.False(ask.OtherGameOpen);
        Assert.Empty(_updater.Targets);
        Assert.Single(_running.Players);
        Assert.True(_vm.UpdateRobloxCommand.CanExecute(null));
    }

    [Fact]
    public async Task KeepThem_UpdatesWithTheGamesStillOpen()
    {
        Build();
        await OpenGame("Alt", 11);
        _answers.Enqueue(UpdateRobloxChoice.KeepThem);

        await _vm.RunRobloxUpdateAsync();

        Assert.Single(_updater.Targets);
        Assert.Single(_running.Players);
        Assert.Empty(_stopper.Stopped);
    }

    [Fact]
    public async Task CloseThem_StopsOnlyOurWindowedClients_ThenUpdates()
    {
        Build();
        var alt = await OpenGame("Alt", 11);
        var main = await OpenGame("Main", 12);
        _running.Players.Add(new RobloxProcessInfo(9, HasWindow: false, "RobloxPlayerBeta.exe --launch-to-tray"));
        _answers.Enqueue(UpdateRobloxChoice.CloseThem);
        _updater.OnUpdate = () => Assert.Equal([9], _running.Players.Select(p => p.Pid));

        Assert.Equal(RobloxUpdateResult.Updated, await _vm.RunRobloxUpdateAsync());

        Assert.Single(_asked);
        // The per-account Stop for each of ours, never Stop all.
        Assert.Equal([alt.Id, main.Id], _closed);
        Assert.Equal(0, _stopper.StopAllCalls);
        Assert.Empty(_stopper.Stopped);
    }

    [Fact]
    public async Task AGameThatWillNotClose_IsNamed_AndTheUpdateDoesNotStart()
    {
        Build();
        await OpenGame("Alt", 11, exits: false);
        _answers.Enqueue(UpdateRobloxChoice.CloseThem);
        _answers.Enqueue(UpdateRobloxChoice.Cancel);

        Assert.Null(await _vm.RunRobloxUpdateAsync());

        Assert.Empty(_updater.Targets);
        Assert.True(_asked[1].NotClosed);
        Assert.Equal(["Alt"], _asked[1].AccountNames);
        Assert.Equal(Loc.Format("Shell_RobloxUpdate_Choice_NotClosed", "Alt"), _vm.StatusBanner);
    }

    [Fact]
    public async Task TryAgain_AfterTheUserClosedAGameRoRoRoDidNotLaunch_Updates()
    {
        Build();
        _running.Players.Add(new RobloxProcessInfo(40, HasWindow: true));
        var asks = 0;
        _vm.UpdateRobloxPrompt = ask =>
        {
            _asked.Add(ask);
            if (++asks == 1) return UpdateRobloxChoice.CloseThem;
            _running.Players.Clear();
            return UpdateRobloxChoice.TryAgain;
        };

        Assert.Equal(RobloxUpdateResult.Updated, await _vm.RunRobloxUpdateAsync());

        Assert.True(_asked[0].OtherGameOpen);
        Assert.Empty(_asked[0].AccountNames);
        Assert.True(_asked[1].NotClosed);
        Assert.Single(_updater.Targets);
    }

    [Fact]
    public async Task ASecondClick_WhileOneRuns_DoesNothing()
    {
        Build();
        var release = new TaskCompletionSource<RobloxUpdateResult>();
        _updater.Pending = release.Task;

        var first = _vm.RunRobloxUpdateAsync();

        Assert.True(_vm.IsUpdatingRoblox);
        Assert.False(_vm.UpdateRobloxCommand.CanExecute(null));
        Assert.Equal(Loc.Get("Shell_RobloxUpdate_Progress"), _vm.UpdateRobloxLabel);
        Assert.Null(await _vm.RunRobloxUpdateAsync());

        release.SetResult(RobloxUpdateResult.Updated);
        await first;

        Assert.Single(_updater.Targets);
        Assert.False(_vm.IsUpdatingRoblox);
        Assert.True(_vm.UpdateRobloxCommand.CanExecute(null));
        Assert.Equal(Loc.Get("Shell_RobloxUpdate_MenuItem"), _vm.UpdateRobloxLabel);
    }

    [Fact]
    public async Task AnUpdaterThatThrows_SaysDidNotFinish_AndReleases()
    {
        Build();
        _updater.OnUpdate = () => throw new InvalidOperationException("boom");

        Assert.Equal(RobloxUpdateResult.DidNotFinish, await _vm.RunRobloxUpdateAsync());

        Assert.False(_vm.IsUpdatingRoblox);
        Assert.True(_vm.UpdateRobloxCommand.CanExecute(null));
    }

    [Fact]
    public async Task UnderAStrap_TheControlIsDisabled_AndNothingStarts()
    {
        _strap.Handling = true;
        Build();

        Assert.False(_vm.UpdateRobloxCommand.CanExecute(null));
        Assert.Equal(Loc.Get("Shell_RobloxUpdate_Tooltip_Strap"), _vm.UpdateRobloxTooltip);
        Assert.Equal(RobloxUpdateResult.StrapManaged, await _vm.RunRobloxUpdateAsync());
        Assert.Empty(_updater.Targets);
    }

    [Fact]
    public async Task WithRobloxNotInstalled_TheControlIsDisabled_AndNothingStarts()
    {
        _installed = false;
        Build();

        Assert.False(_vm.UpdateRobloxCommand.CanExecute(null));
        Assert.Equal(Loc.Get("Shell_RobloxUpdate_Tooltip_NotInstalled"), _vm.UpdateRobloxTooltip);
        Assert.Equal(RobloxUpdateResult.NotInstalled, await _vm.RunRobloxUpdateAsync());
        Assert.Empty(_updater.Targets);
    }

    [Theory]
    [InlineData(RobloxUpdateDirection.Newer, true)]
    [InlineData(RobloxUpdateDirection.Older, false)]
    public void TheUpdateNotice_CarriesTheButton_OnlyForANewerRoblox(RobloxUpdateDirection direction, bool button)
    {
        var state = RobloxNoticeResolver.Resolve(new RobloxLineInputs(
            ContestedText: string.Empty,
            Status: RobloxStatusReading.None,
            KnownIssueText: string.Empty,
            DriftText: string.Empty,
            Update: new RobloxUpdateState(RobloxUpdateKind.Pending, direction, Latest),
            HoldBannerShowing: false,
            HasMultipleAccounts: false,
            Compact: false));

        Assert.Equal(button, state.Top!.WithAction);
    }

    private sealed class FakeUpdater : IRobloxUpdater
    {
        public RobloxUpdateResult Result = RobloxUpdateResult.Updated;
        public Task<RobloxUpdateResult>? Pending;
        public Action? OnUpdate;
        public readonly List<Version?> Targets = [];

        public Task<RobloxUpdateResult> UpdateAsync(Version? target, IProgress<string>? progress, CancellationToken ct)
        {
            Targets.Add(target);
            OnUpdate?.Invoke();
            progress?.Report(RobloxUpdateProgress.Installing);
            return Pending ?? Task.FromResult(Result);
        }
    }

    private sealed class FakeProbeRunning : IRobloxRunningProbe
    {
        public readonly List<RobloxProcessInfo> Players = [];
        public IReadOnlyList<int> GetRunningPlayerPids() => Players.Select(p => p.Pid).ToList();
        public IReadOnlyList<RobloxProcessInfo> GetRunningPlayers() => Players.ToList();
    }

    private sealed class FakeStrap : IBloxstrapDetector
    {
        public bool Handling;
        public bool IsBloxstrapHandler() => false;
        public bool IsStrapHandlingLaunches() => Handling;
    }

    private sealed class RecordingStopper : IRobloxInstanceStopper
    {
        public readonly List<Guid> Stopped = [];
        public int StopAllCalls;
        public int StopAll() { StopAllCalls++; return 0; }
        public bool StopAccount(Guid accountId) { Stopped.Add(accountId); return true; }
        public int StopWindowless() => 0;
        public int StopIdleTrayClients(Func<int, bool> isTracked, TimeSpan? minAge) => 0;
    }
}
