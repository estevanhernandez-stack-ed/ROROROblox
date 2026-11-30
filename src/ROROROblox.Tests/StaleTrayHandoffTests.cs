using ROROROblox.App.ViewModels;
using ROROROblox.Core;
using ROROROblox.Core.Diagnostics;

namespace ROROROblox.Tests;

/// <summary>
/// Issue #309: a new client handed to Roblox's dead tray instance dies at start. RoRoRo recognises
/// the crash (exit code, uptime, and the client's own log) and the Roblox line tells the user to close
/// every client. The fixture log is the real one from 2026-11-30, trimmed.
/// </summary>
public class StaleTrayHandoffTests
{
    private const string CrashLog =
        "[FLog::Output] All use of Roblox services must comply with Roblox's Terms of Use.\n" +
        "2026-11-30T19:11:58.152Z,0.152560,b18c,6,Warning [FLog::Output] NoReload Detector: warm start adjustment: 163\n" +
        "2026-11-30T19:11:58.152Z,0.152560,b18c,6,Warning [FLog::Output] NoReload Detector: WebPlay NoReload with Tray only!\n" +
        "2026-11-30T19:11:58.156Z,0.156559,b18c,6 [LOGCHANNELS + 1] RBXCRASH: UnhandledException (class wil::ResultException " +
        "B:\\Client\\WindowsClient\\SingleInstanceGuard.cpp(146)\\RobloxPlayerBeta.exe!00007FF6743A2707: (caller: 00007FF67433F9AC) Exception(1)\n" +
        "    Msg:[Failed to send message ID 49902, result: 0, error: 1400] \n)\n";

    private const string HealthyLog =
        "2026-11-28T19:47:13.386Z,0.386523,ad54,6,Warning [FLog::Systray] Tray treatment is ON)\n" +
        "2026-11-28T19:47:13.389Z,0.389529,ad54,6,Warning [FLog::Output] NoReload: report ELT\n";

    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);

    // --- The exit half ---

    [Theory]
    [InlineData(3.0, true)]
    [InlineData(4.5, true)]
    [InlineData(10.0, true)]
    [InlineData(10.5, false)]
    [InlineData(600.0, false)]
    public void IsCandidateExit_FastFailCode_IsBoundedByUptime(double seconds, bool expected) =>
        Assert.Equal(expected, StaleTrayHandoff.IsCandidateExit(StaleTrayHandoff.FastFailExitCode, TimeSpan.FromSeconds(seconds)));

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(-1073741819)] // 0xC0000005, an access violation: a crash, but not this one
    public void IsCandidateExit_OtherCodes_AreNot(int code) =>
        Assert.False(StaleTrayHandoff.IsCandidateExit(code, TimeSpan.FromSeconds(3)));

    [Fact]
    public void IsCandidateExit_UnknownValues_FailClosed()
    {
        Assert.False(StaleTrayHandoff.IsCandidateExit(null, TimeSpan.FromSeconds(3)));
        Assert.False(StaleTrayHandoff.IsCandidateExit(StaleTrayHandoff.FastFailExitCode, null));
    }

    [Fact]
    public void FastFailExitCode_IsTheSignedValueTheTrackerLogs() =>
        Assert.Equal(-1073740791, StaleTrayHandoff.FastFailExitCode);

    // --- The log half ---

    [Fact]
    public void LogShowsStaleHandoff_TheRealCrashLog_Matches() =>
        Assert.True(StaleTrayHandoff.LogShowsStaleHandoff(CrashLog));

    [Fact]
    public void LogShowsStaleHandoff_ACrashThatDoesNotNameTheGuard_IsNot() =>
        Assert.False(StaleTrayHandoff.LogShowsStaleHandoff(
            "RBXCRASH: UnhandledException (class wil::ResultException )\n"));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(HealthyLog)]
    public void LogShowsStaleHandoff_NoCrash_IsNot(string? text) =>
        Assert.False(StaleTrayHandoff.LogShowsStaleHandoff(text));

    // --- Finding the log ---

    private static string NewLogDir()
    {
        var dir = Path.Combine(Path.GetTempPath(), "rororo-309-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return dir;
    }

    private static string WriteLog(string dir, string name, string text, DateTime createdUtc)
    {
        var path = Path.Combine(dir, name);
        File.WriteAllText(path, text);
        File.SetCreationTimeUtc(path, createdUtc);
        return path;
    }

    [Fact]
    public void AnyLogShowsStaleHandoff_ACrashLogCreatedDuringTheProcessLife_IsFound()
    {
        var dir = NewLogDir();
        try
        {
            var exited = new DateTimeOffset(2026, 11, 30, 19, 12, 1, TimeSpan.Zero);
            WriteLog(dir, "0.748.0.7481526_20261128T194713Z_Player_C168E_last.log", HealthyLog, exited.UtcDateTime.AddDays(-2));
            WriteLog(dir, "0.748.0.7481526_20261130T191158Z_Player_4D7FA_last.log", CrashLog, exited.UtcDateTime.AddSeconds(-3));

            Assert.True(StaleTrayHandoff.AnyLogShowsStaleHandoff(dir, exited, TimeSpan.FromSeconds(3)));
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Fact]
    public void AnyLogShowsStaleHandoff_AnOldCrashLog_IsNotThisExit()
    {
        var dir = NewLogDir();
        try
        {
            var exited = new DateTimeOffset(2026, 11, 30, 19, 12, 1, TimeSpan.Zero);
            WriteLog(dir, "0.748.0.7481526_20261126T233400Z_Player_AAAAA_last.log", CrashLog, exited.UtcDateTime.AddDays(-4));

            Assert.False(StaleTrayHandoff.AnyLogShowsStaleHandoff(dir, exited, TimeSpan.FromSeconds(3)));
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Fact]
    public void AnyLogShowsStaleHandoff_NonPlayerLogs_AreIgnored()
    {
        var dir = NewLogDir();
        try
        {
            var exited = DateTimeOffset.UtcNow;
            WriteLog(dir, "0.748.0.7481526_20261130T191158Z_Studio_4D7FA_last.log", CrashLog, exited.UtcDateTime.AddSeconds(-2));

            Assert.False(StaleTrayHandoff.AnyLogShowsStaleHandoff(dir, exited, TimeSpan.FromSeconds(3)));
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Fact]
    public void AnyLogShowsStaleHandoff_MissingFolder_FailsClosed() =>
        Assert.False(StaleTrayHandoff.AnyLogShowsStaleHandoff(
            Path.Combine(Path.GetTempPath(), "rororo-309-missing-" + Guid.NewGuid().ToString("N")),
            DateTimeOffset.UtcNow, TimeSpan.FromSeconds(3)));

    // --- The view model ---

    private sealed class InlineUi : IUiDispatcher
    {
        public void Invoke(Action action) => action();
    }

    private static void Cleanup(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch (IOException) { }
    }

    private static RobloxProcessEventArgs CrashExit(Guid id) =>
        new(id, 54768) { ExitCode = StaleTrayHandoff.FastFailExitCode, Uptime = TimeSpan.FromSeconds(3) };

    [Fact]
    public async Task ACandidateExitWhoseLogMatches_PutsTheNoticeOnTheLine()
    {
        var (vm, store, tracker, path) = MainViewModelTests.Build(uiDispatcher: new InlineUi());
        try
        {
            var alt = new AccountSummary(await store.AddAsync("Alt", "", "c")) { RobloxUserId = 2 };
            vm.Accounts.Add(alt);
            RobloxProcessEventArgs? seen = null;
            vm.StaleHandoffLogCheck = e => { seen = e; return true; };

            tracker.RaiseAttached(new RobloxProcessEventArgs(alt.Id, 54768));
            tracker.RaiseExited(CrashExit(alt.Id));
            await vm.StaleHandoffCheckTask!.WaitAsync(Limit);

            Assert.True(vm.StaleHandoffShowing);
            Assert.Equal(54768, seen!.Pid);
            Assert.Equal(ROROROblox.App.Localization.Loc.Get("RobloxLine_StaleHandoff"), vm.RobloxLine.Top!.Text);
        }
        finally { Cleanup(path); }
    }

    [Fact]
    public async Task ACandidateExitWhoseLogDoesNotMatch_ShowsNothing()
    {
        var (vm, store, tracker, path) = MainViewModelTests.Build(uiDispatcher: new InlineUi());
        try
        {
            var alt = new AccountSummary(await store.AddAsync("Alt", "", "c")) { RobloxUserId = 2 };
            vm.Accounts.Add(alt);
            vm.StaleHandoffLogCheck = _ => false;

            tracker.RaiseAttached(new RobloxProcessEventArgs(alt.Id, 54768));
            tracker.RaiseExited(CrashExit(alt.Id));
            await vm.StaleHandoffCheckTask!.WaitAsync(Limit);

            Assert.False(vm.StaleHandoffShowing);
        }
        finally { Cleanup(path); }
    }

    [Fact]
    public async Task AnOrdinaryExit_NeverReadsTheLog()
    {
        var (vm, store, tracker, path) = MainViewModelTests.Build(uiDispatcher: new InlineUi());
        try
        {
            var alt = new AccountSummary(await store.AddAsync("Alt", "", "c")) { RobloxUserId = 2 };
            vm.Accounts.Add(alt);
            var calls = 0;
            vm.StaleHandoffLogCheck = _ => { calls++; return true; };

            tracker.RaiseAttached(new RobloxProcessEventArgs(alt.Id, 4242));
            tracker.RaiseExited(new RobloxProcessEventArgs(alt.Id, 4242) { ExitCode = 0, Uptime = TimeSpan.FromHours(2) });

            Assert.Null(vm.StaleHandoffCheckTask);
            Assert.Equal(0, calls);
            Assert.False(vm.StaleHandoffShowing);
        }
        finally { Cleanup(path); }
    }

    [Fact]
    public async Task TheNextLaunch_ClearsTheNotice()
    {
        var launcher = new MainViewModelTests.RecordingSuccessLauncher();
        var (vm, store, tracker, path) = MainViewModelTests.Build(launcher, uiDispatcher: new InlineUi());
        try
        {
            var alt = new AccountSummary(await store.AddAsync("Alt", "", "c")) { RobloxUserId = 2 };
            vm.Accounts.Add(alt);
            vm.StaleHandoffLogCheck = _ => true;
            tracker.RaiseAttached(new RobloxProcessEventArgs(alt.Id, 54768));
            tracker.RaiseExited(CrashExit(alt.Id));
            await vm.StaleHandoffCheckTask!.WaitAsync(Limit);
            Assert.True(vm.StaleHandoffShowing);

            await vm.LaunchAccountForPluginAsync(alt, new LaunchTarget.Place(5)).WaitAsync(Limit);

            Assert.False(vm.StaleHandoffShowing);
        }
        finally { Cleanup(path); }
    }
}
