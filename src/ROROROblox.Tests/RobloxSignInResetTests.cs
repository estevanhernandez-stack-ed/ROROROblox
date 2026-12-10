using ROROROblox.Core.Diagnostics;
using Xunit;

namespace ROROROblox.Tests;

/// <summary>
/// The reset of Roblox's saved sign-in (1.43.1). Processes are fakes and nothing sleeps; the rename runs
/// against REAL files in a temp folder, because the promise is about what the file system does.
/// </summary>
public class RobloxSignInResetTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"rororo-signin-reset-{Guid.NewGuid():N}");
    private string File1 => Path.Combine(_dir, "RobloxCookies.dat");
    private string Aside => File1 + ".rororo-aside";

    public RobloxSignInResetTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    internal sealed class CountingStopper : IRobloxInstanceStopper
    {
        public int StopAllCalls;
        public List<Guid> StopAccountCalls { get; } = [];
        public Action? OnStopAccount;
        public int StopAll() { StopAllCalls++; return 1; }
        public bool StopAccount(Guid accountId) { StopAccountCalls.Add(accountId); OnStopAccount?.Invoke(); return true; }
        public int StopWindowless() => 0;
        public int StopIdleTrayClients(Func<int, bool> isTracked, TimeSpan? minAge) => 0;
        public TrayHandoffPlan ClearIdleTrayClientsForLaunch(Func<int, bool> isTracked) => TrayHandoffPlan.Nothing;
    }

    /// <summary>Lists clients until <c>lookBeforeEmpty</c> looks have happened (-1: forever).</summary>
    internal sealed class ScriptedProbe(int lookBeforeEmpty) : IRobloxRunningProbe
    {
        public int Looks;
        public IReadOnlyList<int> GetRunningPlayerPids() =>
            lookBeforeEmpty >= 0 && Looks++ >= lookBeforeEmpty ? [] : [4242];

        public IReadOnlyList<RobloxProcessInfo> GetRunningPlayers() => [];
    }

    private sealed class ThrowingProbe : IRobloxRunningProbe
    {
        public IReadOnlyList<int> GetRunningPlayerPids() => throw new InvalidOperationException("no list");
        public IReadOnlyList<RobloxProcessInfo> GetRunningPlayers() => throw new InvalidOperationException("no list");
    }

    /// <summary>A process list a test edits: the refused client and the user's other clients.</summary>
    private sealed class PidListProbe(params int[] pids) : IRobloxRunningProbe
    {
        public List<int> Pids { get; } = [.. pids];
        public IReadOnlyList<int> GetRunningPlayerPids() => Pids.ToList();
        public IReadOnlyList<RobloxProcessInfo> GetRunningPlayers() => [];
    }

    // --- the reset that leaves the other clients running ---

    [Fact]
    public async Task Gentle_EndsOnlyTheRefusedAccountsClient_NeverStopAll_AndSetsTheFileAside_WhileOtherClientsRun()
    {
        File.WriteAllText(File1, "bytes");
        var account = Guid.NewGuid();
        var stopper = new CountingStopper();
        var probe = new PidListProbe(100, 200, 300); // the refused client, a game, a tray client
        stopper.OnStopAccount = () => probe.Pids.Remove(100);

        var result = await Build(stopper, probe).ResetLeavingOtherClientsAsync(account, refusedPid: 100, endTrackedClient: true);

        Assert.Equal(SignInResetResult.Reset, result);
        Assert.Equal(0, stopper.StopAllCalls);
        Assert.Equal(account, Assert.Single(stopper.StopAccountCalls));
        Assert.Equal([200, 300], probe.Pids); // still running: nothing here ends them
        Assert.False(File.Exists(File1));
        Assert.Equal("bytes", File.ReadAllText(Aside));
    }

    [Fact]
    public async Task Gentle_RenamesNothing_WhileTheRefusedClientIsStillListed_AndWaitsTheWholeWait()
    {
        File.WriteAllText(File1, "secret-bytes");
        var stopper = new CountingStopper(); // its StopAccount does not remove the pid: the client will not die
        var waits = new List<TimeSpan>();

        var result = await Build(stopper, new PidListProbe(100, 200), waits).ResetLeavingOtherClientsAsync(Guid.NewGuid(), 100, endTrackedClient: true);

        Assert.Equal(SignInResetResult.ClientsStillRunning, result);
        Assert.Equal(0, stopper.StopAllCalls);
        Assert.True(File.Exists(File1));
        Assert.False(File.Exists(Aside));
        Assert.Equal(15, waits.Sum(w => w.TotalSeconds));
    }

    [Fact]
    public async Task Gentle_ToldNotToEndAClient_EndsNone_AndStillSetsTheFileAside_OnceTheRefusedPidIsGone()
    {
        File.WriteAllText(File1, "bytes");
        var stopper = new CountingStopper();

        var result = await Build(stopper, new PidListProbe(200)).ResetLeavingOtherClientsAsync(Guid.NewGuid(), 100, endTrackedClient: false);

        Assert.Equal(SignInResetResult.Reset, result);
        Assert.Empty(stopper.StopAccountCalls);
        Assert.Equal(0, stopper.StopAllCalls);
        Assert.True(File.Exists(Aside));
    }

    [Fact]
    public async Task Gentle_AProbeThatCannotListProcesses_FailsClosed_RenamesNothing()
    {
        File.WriteAllText(File1, "x");

        var result = await Build(new CountingStopper(), new ThrowingProbe()).ResetLeavingOtherClientsAsync(Guid.NewGuid(), 100, endTrackedClient: true);

        Assert.Equal(SignInResetResult.ClientsStillRunning, result);
        Assert.True(File.Exists(File1));
        Assert.False(File.Exists(Aside));
    }

    [Fact]
    public async Task Gentle_WithNoStoredFile_IsAReset()
    {
        var result = await Build(new CountingStopper(), new PidListProbe(200)).ResetLeavingOtherClientsAsync(Guid.NewGuid(), 100, endTrackedClient: true);

        Assert.Equal(SignInResetResult.ResetFileAbsent, result);
    }

    private RobloxSignInReset Build(IRobloxInstanceStopper stopper, IRobloxRunningProbe probe, List<TimeSpan>? waits = null) =>
        new(stopper, probe, () => File1, t => { waits?.Add(t); return Task.CompletedTask; });

    [Fact]
    public async Task ClientsStillRunningAfterTheWait_RenamesNothing()
    {
        File.WriteAllText(File1, "secret-bytes");
        var stopper = new CountingStopper();
        var waits = new List<TimeSpan>();

        var result = await Build(stopper, new ScriptedProbe(-1), waits).ResetAsync();

        Assert.Equal(SignInResetResult.ClientsStillRunning, result);
        Assert.Equal(1, stopper.StopAllCalls);
        Assert.True(File.Exists(File1));
        Assert.False(File.Exists(Aside));
        Assert.Equal("secret-bytes", File.ReadAllText(File1));
        Assert.Equal(15, waits.Sum(w => w.TotalSeconds)); // the wait is the whole 15 s, polled
    }

    [Fact]
    public async Task AProbeThatCannotListProcesses_FailsClosed_RenamesNothing()
    {
        File.WriteAllText(File1, "x");

        var result = await Build(new CountingStopper(), new ThrowingProbe()).ResetAsync();

        Assert.Equal(SignInResetResult.ClientsStillRunning, result);
        Assert.True(File.Exists(File1));
        Assert.False(File.Exists(Aside));
    }

    [Fact]
    public async Task ClientsThatExitDuringTheWait_ThenTheFileIsSetAside()
    {
        File.WriteAllText(File1, "bytes");

        var result = await Build(new CountingStopper(), new ScriptedProbe(3)).ResetAsync();

        Assert.Equal(SignInResetResult.Reset, result);
        Assert.False(File.Exists(File1));
        Assert.Equal("bytes", File.ReadAllText(Aside));
    }

    [Fact]
    public async Task TheRenameSucceeds_OnAFileAnotherHandleHoldsOpenWithDeleteSharingOnly()
    {
        File.WriteAllText(File1, "held");
        using var holder = new FileStream(File1, FileMode.Open, FileAccess.Read, FileShare.Delete);

        // Proof the setup means something: any read or write open of the file throws while the holder lives.
        Assert.Throws<IOException>(() => { using var _ = new FileStream(File1, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete); });
        Assert.Throws<IOException>(() => { using var _ = new FileStream(File1, FileMode.Open, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete); });

        var result = await Build(new CountingStopper(), new ScriptedProbe(0)).ResetAsync();

        Assert.Equal(SignInResetResult.Reset, result);
        Assert.False(File.Exists(File1));
        Assert.True(File.Exists(Aside));
    }

    [Fact]
    public async Task AnOlderAside_IsReplaced()
    {
        File.WriteAllText(Aside, "old");
        File.WriteAllText(File1, "new");

        var result = await Build(new CountingStopper(), new ScriptedProbe(0)).ResetAsync();

        Assert.Equal(SignInResetResult.Reset, result);
        Assert.Equal("new", File.ReadAllText(Aside));
        Assert.False(File.Exists(File1));
        Assert.Equal(1, Directory.GetFiles(_dir).Length); // one aside is kept, not a pile
    }

    [Fact]
    public async Task AMissingFile_IsSuccess_AndSaysItWasAbsent()
    {
        var result = await Build(new CountingStopper(), new ScriptedProbe(0)).ResetAsync();

        Assert.Equal(SignInResetResult.ResetFileAbsent, result);
        Assert.Empty(Directory.GetFiles(_dir));
    }

    [Fact]
    public async Task AMissingFolder_IsAbsent_NotAnError()
    {
        var reset = new RobloxSignInReset(
            new CountingStopper(), new ScriptedProbe(0), () => Path.Combine(_dir, "nope", "RobloxCookies.dat"), _ => Task.CompletedTask);

        Assert.Equal(SignInResetResult.ResetFileAbsent, await reset.ResetAsync());
    }

    [Fact]
    public async Task ARenameThatCannotHappen_ReturnsRenameFailed_AndDoesNotThrow()
    {
        File.WriteAllText(File1, "kept");
        // A directory squatting on the aside's name: File.Move cannot replace it.
        Directory.CreateDirectory(Aside);
        File.WriteAllText(Path.Combine(Aside, "x"), "x");

        var result = await Build(new CountingStopper(), new ScriptedProbe(0)).ResetAsync();

        Assert.Equal(SignInResetResult.RenameFailed, result);
        Assert.Equal("kept", File.ReadAllText(File1));
    }

    [Fact]
    public async Task ARenameBlockedByAHolderWithoutDeleteSharing_ReturnsRenameFailed()
    {
        File.WriteAllText(File1, "held");
        using var holder = new FileStream(File1, FileMode.Open, FileAccess.Read, FileShare.Read);

        var result = await Build(new CountingStopper(), new ScriptedProbe(0)).ResetAsync();

        Assert.Equal(SignInResetResult.RenameFailed, result);
        Assert.True(File.Exists(File1));
    }
}
