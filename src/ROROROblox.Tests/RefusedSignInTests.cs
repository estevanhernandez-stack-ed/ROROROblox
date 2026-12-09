using ROROROblox.App.Localization;
using ROROROblox.App.Notices;
using ROROROblox.App.ViewModels;
using ROROROblox.Core;
using ROROROblox.Core.Diagnostics;

namespace ROROROblox.Tests;

/// <summary>
/// Roblox's refused sign-in (1.43.1): a client's own log shows a 403 on the ticket redeem. The fixture
/// lines are measured from real Roblox client logs, 2026-12-08 and 2026-12-09, exactly as logged.
/// </summary>
public class RefusedSignInTests
{
    internal const string RefusedLine =
        "2026-12-09T13:13:28.388Z,0.388872,56bc,12 [DFLog::HttpTraceError] HttpResponse(#15 0x209852400f8) time:50.4ms (net:50.4ms timeInRetryQueue:0.0ms)status:403 Forbidden bodySize:53 url:{ \"https://auth.roblox.com/v1/authentication-ticket/redeem\" } ip:128.116.95.3 external:0 numberOfTimesRetried:0";

    private const string RefusedFollowUps =
        "2026-12-09T13:13:28.388Z,0.388872,60bc,6,Warning [FLog::Warning] WebLogin HTTP error, statusCode: 403\n" +
        "2026-12-09T13:13:31.680Z,3.680912,60bc,6 [FLog::Warning] WebLogin authentication is failed and App is quitting\n" +
        "2026-12-09T13:13:31.680Z,3.680912,60bc,6 [FLog::Warning] Failed to setup Universal App web login";

    private const string PassedLine =
        "2026-12-09T13:27:45.423Z,0.423466,8f00,6,Warning [DFLog::WebLoginController] Received web login response, length: 18";

    private const string UserChannel =
        "2026-12-09T13:12:44.337Z,0.337916,2720,12 [DFLog::HttpTraceError] HttpResponse(#11 0x1dc81cf4df8) time:58.4ms (net:58.3ms timeInRetryQueue:0.0ms)status:403  bodySize:54 url:{ \"https://clientsettings.roblox.com/v2/user-channel?binaryType=WindowsPlayer\" } ip:128.116.95.3 external:0 numberOfTimesRetried:0";

    private const string PlatformChat =
        "2026-12-09T04:08:46.837Z,7.837200,dbfc,12 [DFLog::HttpTraceError] HttpResponse(#126 0x1e03ff2bdf8) time:41.1ms (net:41.0ms timeInRetryQueue:0.0ms)status:403 Forbidden bodySize:141 url:{ \"https://apis.roblox.com/platform-chat-api/v1/get-conversation-metadata\" } ip:128.116.95.3 external:0 numberOfTimesRetried:0";

    private const string PlayWithUser =
        "2026-12-09T04:39:40.233Z,1.233580,dfc4,12 [DFLog::HttpTraceError] HttpResponse(#17 0x19c1b7d46f8) time:114.1ms (net:114.1ms timeInRetryQueue:0.0ms)status:403  bodySize:82 url:{ \"https://gamejoin.roblox.com/v1/play-with-user\" } ip:128.116.95.3 external:0 numberOfTimesRetried:0 challengedByGcs";

    private const string RedeemAnswered200 =
        "2026-12-09T13:27:45.400Z,0.400000,8f00,12 [DFLog::HttpTraceError] HttpResponse(#15 0x209852400f8) time:50.4ms (net:50.4ms timeInRetryQueue:0.0ms)status:200 OK bodySize:18 url:{ \"https://auth.roblox.com/v1/authentication-ticket/redeem\" } ip:128.116.95.3 external:0 numberOfTimesRetried:0";

    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);

    // --- The line ---

    [Fact]
    public void TheMeasuredRefusedLine_Matches() =>
        Assert.True(RefusedSignIn.LogShowsRefusedRedeem(RefusedLine));

    [Fact]
    public void TheWholeMeasuredRefusedLog_Matches_AndReadsTheBodySize()
    {
        var log = PlatformChat + "\n" + RefusedLine + "\n" + RefusedFollowUps + "\n";

        Assert.True(RefusedSignIn.LogShowsRefusedRedeem(log));
        Assert.Equal(53, RefusedSignIn.RefusedBodySize(log));
    }

    [Fact]
    public void ARefusedLineWithAnotherBodySize_StillMatches_BecauseTheSizeIsNeverMatchedOn()
    {
        var line = RefusedLine.Replace("bodySize:53", "bodySize:61", StringComparison.Ordinal);

        Assert.True(RefusedSignIn.LogShowsRefusedRedeem(line));
        Assert.Equal(61, RefusedSignIn.RefusedBodySize(line));
    }

    [Fact]
    public void ThePassingLog_DoesNotMatch() =>
        Assert.False(RefusedSignIn.LogShowsRefusedRedeem(PassedLine));

    [Fact]
    public void ARedeemThatAnswered200_DoesNotMatch() =>
        Assert.False(RefusedSignIn.LogShowsRefusedRedeem(RedeemAnswered200));

    [Fact]
    public void TheRedeemUrlAnd403OnDifferentLines_DoNotMatch()
    {
        var log = RedeemAnswered200 + "\n" + UserChannel + "\n";

        Assert.False(RefusedSignIn.LogShowsRefusedRedeem(log));
        Assert.Null(RefusedSignIn.RefusedBodySize(log));
    }

    [Theory]
    [InlineData("user-channel", UserChannel)]
    [InlineData("platform-chat", PlatformChat)]
    [InlineData("play-with-user", PlayWithUser)]
    public void TheOtherMeasured403s_DoNotMatch(string name, string line)
    {
        Assert.NotEmpty(name);
        Assert.False(RefusedSignIn.LogShowsRefusedRedeem(line));
    }

    [Fact]
    public void JoinGame_WithTheHumanChecksShape_DoesNotMatch() =>
        Assert.False(RefusedSignIn.LogShowsRefusedRedeem(PlayWithUser.Replace("play-with-user", "join-game", StringComparison.Ordinal)));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void NoText_IsNotThis(string? text) =>
        Assert.False(RefusedSignIn.LogShowsRefusedRedeem(text));

    // --- The folder ---

    private static string TempDir()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"rororo-refused-{Guid.NewGuid():N}");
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

    private static void Remove(string dir)
    {
        try { Directory.Delete(dir, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    private static readonly DateTime Base = new(2026, 12, 9, 13, 13, 0, DateTimeKind.Utc);

    [Fact]
    public void ARefusedLogCreatedInsideTheWindow_IsFound_AndTheBodySizeComesBack()
    {
        var dir = TempDir();
        try
        {
            WriteLog(dir, "0.1_20261209T131328Z_Player_ABCD_last.log", RefusedLine + "\n" + RefusedFollowUps, Base.AddSeconds(28));

            Assert.True(RefusedSignIn.AnyLogShowsRefusedRedeem(dir, Base, Base.AddMinutes(1)));
            Assert.True(RefusedSignIn.FindRefusedBodySize(dir, Base, Base.AddMinutes(1), out var size));
            Assert.Equal(53, size);
        }
        finally { Remove(dir); }
    }

    [Fact]
    public void ARefusedLogCreatedOutsideTheWindow_IsNotFound()
    {
        var dir = TempDir();
        try
        {
            WriteLog(dir, "0.1_old_Player_ABCD_last.log", RefusedLine, Base.AddMinutes(-30));
            WriteLog(dir, "0.1_new_Player_ABCD_last.log", RefusedLine, Base.AddMinutes(30));

            Assert.False(RefusedSignIn.AnyLogShowsRefusedRedeem(dir, Base, Base.AddMinutes(1)));
        }
        finally { Remove(dir); }
    }

    [Fact]
    public void APassingLogInsideTheWindow_IsNotFound_AndAFileThatIsNotAPlayerLogIsNotRead()
    {
        var dir = TempDir();
        try
        {
            WriteLog(dir, "0.1_a_Player_ABCD_last.log", PassedLine, Base.AddSeconds(5));
            WriteLog(dir, "0.1_b_Studio_ABCD_last.log", RefusedLine, Base.AddSeconds(5));

            Assert.False(RefusedSignIn.AnyLogShowsRefusedRedeem(dir, Base, Base.AddMinutes(1)));
        }
        finally { Remove(dir); }
    }

    [Fact]
    public void AMissingFolder_IsFalseAndDoesNotThrow() =>
        Assert.False(RefusedSignIn.AnyLogShowsRefusedRedeem(
            Path.Combine(Path.GetTempPath(), $"rororo-no-such-{Guid.NewGuid():N}"), Base, Base.AddMinutes(1)));

    [Fact]
    public void ALogHeldOpenForExclusiveUse_IsNotThis_AndDoesNotThrow()
    {
        var dir = TempDir();
        try
        {
            var path = WriteLog(dir, "0.1_locked_Player_ABCD_last.log", RefusedLine, Base.AddSeconds(5));
            using var hold = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

            Assert.False(RefusedSignIn.AnyLogShowsRefusedRedeem(dir, Base, Base.AddMinutes(1)));
        }
        finally { Remove(dir); }
    }

    [Fact]
    public void ALogAnotherProcessIsStillWriting_IsReadShared()
    {
        var dir = TempDir();
        try
        {
            var path = WriteLog(dir, "0.1_live_Player_ABCD_last.log", RefusedLine, Base.AddSeconds(5));
            using var writer = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);

            Assert.True(RefusedSignIn.AnyLogShowsRefusedRedeem(dir, Base, Base.AddMinutes(1)));
        }
        finally { Remove(dir); }
    }

    [Fact]
    public void ALogPastTheCap_IsReadOnlyToTheCap()
    {
        var dir = TempDir();
        try
        {
            var padding = new string('x', RefusedSignIn.MaxLogBytes + 10) + "\n";
            WriteLog(dir, "0.1_big_Player_ABCD_last.log", padding + RefusedLine, Base.AddSeconds(5));

            Assert.False(RefusedSignIn.AnyLogShowsRefusedRedeem(dir, Base, Base.AddMinutes(1)));
        }
        finally { Remove(dir); }
    }

    // --- The view model ---

    private sealed class InlineUi : IUiDispatcher
    {
        public void Invoke(Action action) => action();
    }

    private static void Cleanup(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch (IOException) { }
    }

    private static RobloxProcessEventArgs Attached(Guid id, int pid = 4242) => new(id, pid);

    private static RobloxProcessEventArgs Exited(Guid id, double seconds, int pid = 4242) =>
        new(id, pid) { ExitCode = 0, Uptime = TimeSpan.FromSeconds(seconds) };

    [Fact]
    public async Task TenSecondsAfterAnAttach_ARefusedLogRaisesTheNoticeAndTheRowText()
    {
        var (vm, store, tracker, path) = MainViewModelTests.Build(uiDispatcher: new InlineUi());
        try
        {
            var alt = new AccountSummary(await store.AddAsync("Alt", "", "c")) { RobloxUserId = 2 };
            vm.Accounts.Add(alt);
            TimeSpan? waited = null;
            vm.SignInCheckDelay = d => { waited = d; return Task.CompletedTask; };
            var calls = 0;
            vm.RefusedSignInLogCheck = (_, _) => { calls++; return (true, 53); };

            tracker.RaiseAttached(Attached(alt.Id));
            await vm.SignInCheckTask!.WaitAsync(Limit);

            Assert.Equal(TimeSpan.FromSeconds(10), waited);
            Assert.Equal(1, calls);
            Assert.True(vm.SignInRefusedShowing);
            Assert.Equal(Loc.Get("RobloxLine_SignInRefused"), vm.RobloxLine.Top!.Text);
            Assert.Equal(RobloxNoticeTone.Warning, vm.RobloxLine.Top.Tone);
            Assert.Equal(Loc.Get("Shell_Status_SignInRefused"), alt.StatusText);
        }
        finally { vm.StopPeriodicRefresh(); Cleanup(path); }
    }

    [Fact]
    public async Task NothingIsReadBeforeTheDelayEnds()
    {
        var (vm, store, tracker, path) = MainViewModelTests.Build(uiDispatcher: new InlineUi());
        try
        {
            var alt = new AccountSummary(await store.AddAsync("Alt", "", "c")) { RobloxUserId = 2 };
            vm.Accounts.Add(alt);
            var gate = new TaskCompletionSource();
            vm.SignInCheckDelay = _ => gate.Task;
            var calls = 0;
            vm.RefusedSignInLogCheck = (_, _) => { calls++; return (true, 53); };

            tracker.RaiseAttached(Attached(alt.Id));
            Assert.Equal(0, calls);
            Assert.False(vm.SignInRefusedShowing);

            gate.SetResult();
            await vm.SignInCheckTask!.WaitAsync(Limit);
            Assert.Equal(1, calls);
        }
        finally { vm.StopPeriodicRefresh(); Cleanup(path); }
    }

    [Fact]
    public async Task AShortExit_WhoseAttachCheckHasNotRun_ReadsTheLogAtExit()
    {
        var (vm, store, tracker, path) = MainViewModelTests.Build(uiDispatcher: new InlineUi());
        try
        {
            var alt = new AccountSummary(await store.AddAsync("Alt", "", "c")) { RobloxUserId = 2 };
            vm.Accounts.Add(alt);
            vm.SignInCheckDelay = _ => new TaskCompletionSource().Task; // the attach check never gets to run
            var calls = 0;
            vm.RefusedSignInLogCheck = (_, _) => { calls++; return (true, 53); };

            tracker.RaiseAttached(Attached(alt.Id));
            tracker.RaiseExited(Exited(alt.Id, seconds: 6));
            await vm.SignInCheckTask!.WaitAsync(Limit);

            Assert.Equal(1, calls);
            Assert.True(vm.SignInRefusedShowing);
            Assert.Equal(Loc.Get("Shell_Status_SignInRefused"), alt.StatusText);
        }
        finally { vm.StopPeriodicRefresh(); Cleanup(path); }
    }

    [Fact]
    public async Task ALaunchIsReadOnce_WhenTheAttachCheckRanBeforeTheExit()
    {
        var (vm, store, tracker, path) = MainViewModelTests.Build(uiDispatcher: new InlineUi());
        try
        {
            var alt = new AccountSummary(await store.AddAsync("Alt", "", "c")) { RobloxUserId = 2 };
            vm.Accounts.Add(alt);
            vm.SignInCheckDelay = _ => Task.CompletedTask;
            var calls = 0;
            vm.RefusedSignInLogCheck = (_, _) => { calls++; return (true, 53); };

            tracker.RaiseAttached(Attached(alt.Id));
            await vm.SignInCheckTask!.WaitAsync(Limit);
            tracker.RaiseExited(Exited(alt.Id, seconds: 12));
            await vm.SignInCheckTask!.WaitAsync(Limit);

            Assert.Equal(1, calls);
        }
        finally { vm.StopPeriodicRefresh(); Cleanup(path); }
    }

    [Fact]
    public async Task ALongLivedClient_IsNotReadAtExit()
    {
        var (vm, store, tracker, path) = MainViewModelTests.Build(uiDispatcher: new InlineUi());
        try
        {
            var alt = new AccountSummary(await store.AddAsync("Alt", "", "c")) { RobloxUserId = 2 };
            vm.Accounts.Add(alt);
            vm.SignInCheckDelay = _ => new TaskCompletionSource().Task;
            var calls = 0;
            vm.RefusedSignInLogCheck = (_, _) => { calls++; return (true, 53); };

            tracker.RaiseAttached(Attached(alt.Id));
            var attachTask = vm.SignInCheckTask;
            tracker.RaiseExited(Exited(alt.Id, seconds: 90));

            Assert.Same(attachTask, vm.SignInCheckTask);
            Assert.Equal(0, calls);
            Assert.False(vm.SignInRefusedShowing);
        }
        finally { vm.StopPeriodicRefresh(); Cleanup(path); }
    }

    [Fact]
    public async Task ALaterAttachCheckWithNoRefusal_ClearsTheNoticeAndTheRowText()
    {
        var launcher = new MainViewModelTests.RecordingSuccessLauncher();
        var (vm, store, tracker, path) = MainViewModelTests.Build(launcher, uiDispatcher: new InlineUi());
        try
        {
            var alt = new AccountSummary(await store.AddAsync("Alt", "", "c")) { RobloxUserId = 2 };
            vm.Accounts.Add(alt);
            vm.SignInCheckDelay = _ => Task.CompletedTask;
            var refused = true;
            vm.RefusedSignInLogCheck = (_, _) => (refused, refused ? 53 : null);

            tracker.RaiseAttached(Attached(alt.Id, 100));
            await vm.SignInCheckTask!.WaitAsync(Limit);
            Assert.True(vm.SignInRefusedShowing);

            // The next launch's own dispatch; its client signs in.
            refused = false;
            await vm.LaunchAccountForPluginAsync(alt, new LaunchTarget.Place(5)).WaitAsync(Limit);
            tracker.RaiseAttached(Attached(alt.Id, 200));
            await vm.SignInCheckTask!.WaitAsync(Limit);

            Assert.False(vm.SignInRefusedShowing);
            Assert.Null(vm.RobloxLine.Top);
            Assert.NotEqual(Loc.Get("Shell_Status_SignInRefused"), alt.StatusText);
        }
        finally { vm.StopPeriodicRefresh(); Cleanup(path); }
    }

    [Fact]
    public async Task ALaunchDispatchSetsTheWindowTheCheckReads_FiveSecondsBeforeTheDispatch()
    {
        var launcher = new MainViewModelTests.RecordingSuccessLauncher();
        var (vm, store, tracker, path) = MainViewModelTests.Build(launcher, uiDispatcher: new InlineUi());
        try
        {
            var alt = new AccountSummary(await store.AddAsync("Alt", "", "c")) { RobloxUserId = 2 };
            vm.Accounts.Add(alt);
            vm.SignInCheckDelay = _ => Task.CompletedTask;
            DateTimeOffset from = default, to = default;
            vm.RefusedSignInLogCheck = (f, t) => { from = f; to = t; return (false, null); };

            var before = DateTimeOffset.UtcNow;
            await vm.LaunchAccountForPluginAsync(alt, new LaunchTarget.Place(5)).WaitAsync(Limit);
            var after = DateTimeOffset.UtcNow;
            tracker.RaiseAttached(Attached(alt.Id));
            await vm.SignInCheckTask!.WaitAsync(Limit);

            Assert.InRange(from, before - TimeSpan.FromSeconds(5) - TimeSpan.FromSeconds(1), after - TimeSpan.FromSeconds(5));
            Assert.True(to >= after);
        }
        finally { vm.StopPeriodicRefresh(); Cleanup(path); }
    }

    [Fact]
    public async Task ACheckThatThrows_ShowsNothingAndDoesNotCrash()
    {
        var (vm, store, tracker, path) = MainViewModelTests.Build(uiDispatcher: new InlineUi());
        try
        {
            var alt = new AccountSummary(await store.AddAsync("Alt", "", "c")) { RobloxUserId = 2 };
            vm.Accounts.Add(alt);
            vm.SignInCheckDelay = _ => Task.CompletedTask;
            vm.RefusedSignInLogCheck = (_, _) => throw new IOException("locked");

            tracker.RaiseAttached(Attached(alt.Id));
            await vm.SignInCheckTask!.WaitAsync(Limit);

            Assert.False(vm.SignInRefusedShowing);
        }
        finally { vm.StopPeriodicRefresh(); Cleanup(path); }
    }
}
