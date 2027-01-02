using System.ComponentModel;
using System.IO;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using ROROROblox.Core;
using ROROROblox.Core.Diagnostics;

namespace ROROROblox.Tests;

/// <summary>
/// <see cref="RobloxUpdater"/> with every seam faked. No test starts a process, reads the registry for
/// a version, or waits on the real clock: the installer is a path the fake starter only records.
/// </summary>
public sealed class RobloxUpdaterTests : IDisposable
{
    private const string Old = "0, 750, 0, 7500000";
    private const string New = "0, 751, 0, 7511608";
    private static readonly Version Target = new(0, 751, 0, 7511608);

    private readonly string _folder = Directory.CreateTempSubdirectory("rororo-updater-").FullName;
    private readonly FakeTimeProvider _clock = new();
    private readonly FakeStrap _strap = new();
    private readonly FakeProbe _probe = new();
    private readonly FakeStarter _starter = new();
    private readonly ListLogger _log = new();
    private readonly List<string> _progress = [];
    private string? _version = Old;

    public RobloxUpdaterTests()
    {
        File.WriteAllText(Path.Combine(_folder, RobloxInstallerLocator.InstallerFileName), "not a program");
        // Default script: the installer appears when started, and is gone at the next look.
        _starter.OnStart = () => _probe.Running = true;
        _probe.OnPoll = _ => _probe.Running = false;
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private string InstallerPath => Path.Combine(_folder, RobloxInstallerLocator.InstallerFileName);

    private RobloxUpdater Updater(string? playerPath = "")
        => new(
            _strap,
            () => _probe,
            _starter,
            new RobloxInstallerLocator(() => playerPath == "" ? Path.Combine(_folder, "RobloxPlayerBeta.exe") : playerPath),
            _clock,
            _log,
            () => _version);

    private async Task<RobloxUpdateResult> Run(Version? target, string? playerPath = "")
    {
        var task = Updater(playerPath).UpdateAsync(target, new Sink(_progress), CancellationToken.None);
        return await Drive(task);
    }

    private async Task<RobloxUpdateResult> Drive(Task<RobloxUpdateResult> task)
    {
        for (var i = 0; i < 2000 && !task.IsCompleted; i++)
        {
            _clock.Advance(RobloxUpdater.PollInterval);
            await Task.Delay(1);
        }

        Assert.True(task.IsCompleted, "the updater did not finish");
        return await task;
    }

    [Fact]
    public async Task Strap_StartsNothing()
    {
        _strap.Handling = true;

        Assert.Equal(RobloxUpdateResult.StrapManaged, await Run(Target));
        Assert.Empty(_starter.Started);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("elsewhere")]
    public async Task NoInstaller_IsNotInstalled(string? folder)
    {
        var playerPath = folder is null ? null : Path.Combine(_folder, folder, "RobloxPlayerBeta.exe");

        Assert.Equal(RobloxUpdateResult.NotInstalled, await Run(Target, playerPath));
        Assert.Empty(_starter.Started);
    }

    [Fact]
    public async Task Parity_IsUpdated_WithTheInstallerStillRunning()
    {
        _probe.OnPoll = poll => { if (poll == 3) _version = New; };

        Assert.Equal(RobloxUpdateResult.Updated, await Run(Target));
        Assert.Equal([InstallerPath], _starter.Started);
        Assert.True(_probe.Running);
        Assert.Equal(0, _probe.StateReads);
        Assert.Equal([RobloxUpdateProgress.Starting, RobloxUpdateProgress.Installing], _progress);
    }

    [Theory]
    [InlineData(RobloxUpdateKind.Current, RobloxUpdateResult.Updated)]
    [InlineData(RobloxUpdateKind.Pending, RobloxUpdateResult.DidNotFinish)]
    [InlineData(RobloxUpdateKind.Unknown, RobloxUpdateResult.DidNotFinish)]
    public async Task ExitShortOfTarget_ReadsTheLatestOnce(RobloxUpdateKind kind, RobloxUpdateResult expected)
    {
        _probe.State = new RobloxUpdateState(kind);

        Assert.Equal(expected, await Run(Target));
        Assert.Equal(1, _probe.StateReads);
        Assert.Equal(RobloxUpdateProgress.Confirming, _progress[^1]);
    }

    [Fact]
    public async Task StillRunningAtTheCap_TookTooLong_AndIsLeftRunning()
    {
        _probe.OnPoll = _ => { };

        var task = Updater().UpdateAsync(Target, null, CancellationToken.None);
        var start = _clock.GetUtcNow();

        Assert.Equal(RobloxUpdateResult.TookTooLong, await Drive(task));
        Assert.True(_clock.GetUtcNow() - start >= RobloxUpdater.TimeCap);
        Assert.True(_probe.Running);
        Assert.Single(_starter.Started);
    }

    [Theory]
    [InlineData(Old, New, RobloxUpdateResult.Updated)]
    [InlineData(Old, Old, RobloxUpdateResult.AlreadyCurrent)]
    [InlineData(New, Old, RobloxUpdateResult.AlreadyCurrent)]
    [InlineData(null, New, RobloxUpdateResult.Updated)]
    [InlineData(Old, null, RobloxUpdateResult.DidNotFinish)]
    public async Task NoTarget_ComparesBeforeAndAfterTheExit(string? before, string? after, RobloxUpdateResult expected)
    {
        _version = before;
        _probe.OnPoll = poll =>
        {
            if (poll < 3) return;
            _version = after;
            _probe.Running = false;
        };

        Assert.Equal(expected, await Run(null));
        Assert.Equal(3, _probe.Polls);
        Assert.Equal(expected == RobloxUpdateResult.AlreadyCurrent ? 1 : 0, _probe.StateReads);
    }

    [Theory]
    [InlineData(RobloxUpdateKind.Pending, RobloxUpdateDirection.Newer, RobloxUpdateResult.DidNotFinish)]
    [InlineData(RobloxUpdateKind.Pending, RobloxUpdateDirection.Older, RobloxUpdateResult.AlreadyCurrent)]
    [InlineData(RobloxUpdateKind.Current, RobloxUpdateDirection.None, RobloxUpdateResult.AlreadyCurrent)]
    [InlineData(RobloxUpdateKind.Unknown, RobloxUpdateDirection.None, RobloxUpdateResult.AlreadyCurrent)]
    public async Task NoTarget_UnchangedVersion_AsksTheLatestOnce(
        RobloxUpdateKind kind, RobloxUpdateDirection direction, RobloxUpdateResult expected)
    {
        _probe.State = new RobloxUpdateState(kind, direction);

        Assert.Equal(expected, await Run(null));
        Assert.Equal(1, _probe.StateReads);
    }

    [Fact]
    public async Task TargetAlreadyMet_RunsToTheExit_AndSaysAlreadyCurrent()
    {
        _version = New;
        _probe.OnPoll = poll => { if (poll == 3) _probe.Running = false; };

        Assert.Equal(RobloxUpdateResult.AlreadyCurrent, await Run(Target));
        Assert.Single(_starter.Started);
        Assert.Equal(3, _probe.Polls);
        Assert.Equal(1, _probe.StateReads);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task InstallerAlreadyRunning_IsWaitedOn_NotStartedAgain(bool installerOnDisk)
    {
        _probe.Running = true;
        _probe.OnPoll = poll =>
        {
            if (poll < 2) return;
            _version = New;
            _probe.Running = false;
        };
        var playerPath = installerOnDisk ? "" : null;

        Assert.Equal(RobloxUpdateResult.Updated, await Run(Target, playerPath));
        Assert.Empty(_starter.Started);
        Assert.Equal(RobloxUpdateProgress.WaitingOnRunning, _progress[0]);
    }

    [Fact]
    public async Task StartThatThrows_IsDidNotFinish_AndLogsNoPath()
    {
        _starter.OnStart = () => throw new Win32Exception(1223, $"cannot start {InstallerPath}");

        Assert.Equal(RobloxUpdateResult.DidNotFinish, await Run(Target));
        Assert.Contains("1223", Assert.Single(_log.Lines));
        Assert.DoesNotContain(_folder, _log.Lines[0]);
    }

    [Fact]
    public async Task NoLogLine_CarriesAPath()
    {
        _probe.State = new RobloxUpdateState(RobloxUpdateKind.Pending);

        await Run(Target);

        Assert.NotEmpty(_log.Lines);
        Assert.All(_log.Lines, line => Assert.DoesNotContain(_folder, line));
    }

    [Fact]
    public async Task Cancel_StopsTheWaiting()
    {
        _probe.OnPoll = _ => { };
        using var cts = new CancellationTokenSource();
        var task = Updater().UpdateAsync(Target, null, cts.Token);

        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task);
        Assert.True(_probe.Running);
    }

    [Fact]
    public async Task CancelledBeforeTheCall_StartsNothing()
    {
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => Updater().UpdateAsync(Target, null, new CancellationToken(canceled: true)));

        Assert.Empty(_starter.Started);
    }

    [Fact]
    public void TheApp_RegistersOneUpdater()
    {
        var services = new ServiceCollection();
        global::ROROROblox.App.App.ConfigureServices(services, NullLoggerFactory.Instance);

        var registration = Assert.Single(services, d => d.ServiceType == typeof(IRobloxUpdater));
        Assert.Equal(ServiceLifetime.Singleton, registration.Lifetime);
    }

    private sealed class Sink(List<string> into) : IProgress<string>
    {
        public void Report(string value) => into.Add(value);
    }

    private sealed class FakeStrap : IBloxstrapDetector
    {
        public bool Handling;
        public bool IsBloxstrapHandler() => Handling;
        public bool IsStrapHandlingLaunches() => Handling;
    }

    private sealed class FakeStarter : IProcessStarter
    {
        public readonly List<string> Started = [];
        public Action? OnStart;

        public int StartViaShell(string fileNameOrUri)
        {
            OnStart?.Invoke();
            Started.Add(fileNameOrUri);
            return 4242;
        }
    }

    /// <summary>
    /// <see cref="OnPoll"/> runs on every look after the first (the first is the "is one already
    /// running" check) and before the answer is taken.
    /// </summary>
    private sealed class FakeProbe : IRobloxUpdateProbe
    {
        private int _looks;
        public bool Running;
        public Action<int>? OnPoll;
        public RobloxUpdateState State = RobloxUpdateState.Unknown;
        public int StateReads;
        public int Polls => Math.Max(0, _looks - 1);

        public bool IsInstallerRunning()
        {
            if (++_looks > 1) OnPoll?.Invoke(Polls);
            return Running;
        }

        public Task<RobloxUpdateState> GetUpdateStateAsync(CancellationToken ct = default)
        {
            StateReads++;
            return Task.FromResult(State);
        }

        public Task<bool> IsUpdatePendingAsync(CancellationToken ct = default) => throw new NotSupportedException();
        public RobloxUpdateState CompareInstalledTo(Version latest) => throw new NotSupportedException();
        public bool IsUpdateChurnActive() => throw new NotSupportedException();
    }

    private sealed class ListLogger : ILogger<RobloxUpdater>
    {
        public readonly List<string> Lines = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => Lines.Add(formatter(state, exception) + exception);
    }
}
