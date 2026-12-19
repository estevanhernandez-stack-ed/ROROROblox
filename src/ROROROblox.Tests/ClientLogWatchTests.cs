using System.Globalization;
using ROROROblox.Core.Diagnostics;

namespace ROROROblox.Tests;

/// <summary>
/// Whose log is it, and what does the account's state become. Every test writes its own folder; none reads
/// Roblox's. Nothing sleeps: the clock is a field and the loop's delay is held by the test.
/// <para>
/// Bind on any line that holds a user id and <see cref="ALogWhoseJoinLineNamesAnotherAccount_IsNeverBound"/>
/// fails; that is session B, whose log named two other saved accounts and not its own.
/// </para>
/// </summary>
public class ClientLogWatchTests : IDisposable
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 9, 22, 35, 3, TimeSpan.Zero);
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);

    private const long UserA = 1000000001;
    private const long UserB = 1000000002;
    private const long Stranger = 1000000099;

    private static readonly Guid A = Guid.Parse("aaaaaaaa-0000-4000-8000-000000000001");
    private static readonly Guid B = Guid.Parse("bbbbbbbb-0000-4000-8000-000000000002");

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "rororo-logwatch-" + Guid.NewGuid().ToString("N"));
    private readonly FakeClock _clock = new() { UtcNow = T0 };
    private readonly List<LandingChange> _changes = new();
    private readonly List<LandingEnded> _ended = new();
    private int _directoryReads;

    public ClientLogWatchTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    private sealed class FakeClock : IClock
    {
        public DateTimeOffset UtcNow { get; set; }
    }

    /// <summary>A watch whose loop never reads by itself: the delay ends only when the watch is disposed.</summary>
    private ClientLogWatch Watch()
    {
        var watch = new ClientLogWatch(
            () => { Interlocked.Increment(ref _directoryReads); return _dir; },
            _clock,
            (_, ct) => Task.Delay(Timeout.Infinite, ct));
        watch.Changed += (_, c) => _changes.Add(c);
        watch.Ended += (_, e) => _ended.Add(e);
        return watch;
    }

    private void At(double secondsAfterT0) => _clock.UtcNow = T0.AddSeconds(secondsAfterT0);

    private sealed class RecordingExcerpts : IClientLogExcerpts
    {
        public List<ClientLogExcerptRequest> Kept { get; } = new();
        public void Keep(ClientLogExcerptRequest request) => Kept.Add(request);
    }

    /// <summary>A watch like <see cref="Watch()"/> that notes unsampled refusals for excerpts (1.46).</summary>
    private ClientLogWatch Watch(IClientLogExcerpts excerpts)
    {
        var watch = new ClientLogWatch(() => _dir, _clock, (_, ct) => Task.Delay(Timeout.Infinite, ct), excerpts: excerpts);
        watch.Changed += (_, c) => _changes.Add(c);
        watch.Ended += (_, e) => _ended.Add(e);
        return watch;
    }

    /// <summary>A 403 on a join path with no known-answer row.</summary>
    private static string RefusedInstance(double at) =>
        $"{Stamp(at)},4547.830078,e35c,12 [DFLog::HttpTraceError] HttpResponse(#3800 0x0) time:69.1ms (net:69.1ms timeInRetryQueue:0.0ms)status:403  bodySize:82 url:{{ \"https://gamejoin.roblox.com/v1/join-game-instance\" }} ip:10.0.0.1 external:0 numberOfTimesRetried:0";


    private static string Stamp(double at) =>
        T0.AddSeconds(at).UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);

    private static string Tick(double at) => $"{Stamp(at)},1.000000,e8e4,6 [FLog::Output] a line of no interest";

    private static string Join(double at, long userId) =>
        $"{Stamp(at)},1.017908,c7a0,6 [FLog::GameJoinLoadTime] Report game_join_loadtime: placeid:8737899170, join_time:0, universeid:3317771874, referral_page:, sid:00000000-0000-4000-8000-000000000001, clienttime:0, userid:{userId}, ";

    private static string Refused(double at, int number = 3713) =>
        $"{Stamp(at)},4547.830078,e35c,12 [DFLog::HttpTraceError] HttpResponse(#{number} 0x0) time:69.1ms (net:69.1ms timeInRetryQueue:0.0ms)status:403  bodySize:82 url:{{ \"https://gamejoin.roblox.com/v1/join-game\" }} ip:10.0.0.1 external:0 numberOfTimesRetried:0 challengedByGcs";

    /// <summary>A refused private-server join. Whether Roblox marks it <c>challengedByGcs</c> is not known: the one case's line was lost.</summary>
    private static string RefusedPrivate(double at, bool mark, int number = 4100) =>
        $"{Stamp(at)},12.830078,e35c,12 [DFLog::HttpTraceError] HttpResponse(#{number} 0x0) time:69.1ms (net:69.1ms timeInRetryQueue:0.0ms)status:403  bodySize:82 url:{{ \"https://gamejoin.roblox.com/v1/join-private-game\" }} ip:10.0.0.1 external:0 numberOfTimesRetried:0" + (mark ? " challengedByGcs" : "");

    private static string Displayed(double at) =>
        $"{Stamp(at)},4550.045898,f160,6,Warning [FLog::NewWebView2Browser] Webview handles hybrid javascript event {{\"moduleID\":\"Navigation\",\"functionName\":\"navigateToFeature\",\"params\":{{\"params\":{{\"feature\":\"challengeDisplayed\",\"data\":{{\"displayed\":true}}}}}},\"callbackID\":\"cb\"}}";

    private static string Drop(double at, int code) =>
        $"{Stamp(at)},4843.468750,c7a0,6,Info [DFLog::NetworkClient] Client:Disconnect setting replicator disconnect reason to {code}";

    /// <summary>Writes a log created <paramref name="createdAt"/> seconds after T0. The name is shaped like Roblox's.</summary>
    private string Log(string id, double createdAt, params string[] lines)
    {
        var path = Path.Combine(_dir, $"0.750.0.7502041_20261209T223506Z_Player_{id}_last.log");
        File.WriteAllLines(path, lines);
        File.SetCreationTimeUtc(path, T0.AddSeconds(createdAt).UtcDateTime);
        return path;
    }

    private static void Append(string path, params string[] lines) => File.AppendAllLines(path, lines);

    // --- Rule 2: time, for a launch alone ---

    [Fact]
    public void ALoneLaunch_IsBoundByTime_OnceTheWindowHasClosed()
    {
        using var watch = Watch();
        watch.OnAttached(A, UserA, 100, T0);
        Log("AAAAA", 2.5, Tick(3), Refused(20), Displayed(22));

        // Too soon: another account could still attach beside it.
        At(14);
        watch.Poll();
        Assert.Equal(LandingState.None, watch.StateFor(A));
        Assert.Empty(_changes);

        At(30);
        watch.Poll();

        Assert.Equal(LandingKind.CheckWaiting, watch.StateFor(A).Kind);
        Assert.True(watch.IsCheckPending(A));
        var change = Assert.Single(_changes);
        Assert.Equal(A, change.AccountId);
        Assert.Equal(T0.AddSeconds(22), change.State.AtUtc);
        Assert.False(change.Stale);
    }

    [Fact]
    public void ALogCreatedOutsideTheWindow_IsNotBoundByTime()
    {
        using var watch = Watch();
        watch.OnAttached(A, UserA, 100, T0);
        Log("EARLY", -4.5, Tick(-4), Refused(20), Displayed(22), Tick(25));
        Log("LATER", 10.5, Tick(11), Refused(20, 9), Displayed(22), Tick(25));

        At(30);
        watch.Poll();
        At(60);
        watch.Poll();

        Assert.Equal(LandingState.None, watch.StateFor(A));
        Assert.Empty(_changes);
    }

    [Fact]
    public void ALaunchMayOwnTwoLogs()
    {
        using var watch = Watch();
        watch.OnAttached(A, UserA, 100, T0);
        Log("FIRST", -2.3, Tick(-2));
        Log("SECND", 8.0, Tick(8), Refused(20), Displayed(22));

        At(30);
        watch.Poll();

        Assert.Equal(LandingKind.CheckWaiting, watch.StateFor(A).Kind);
    }

    [Fact]
    public void ACrashHandlerLog_IsNeverFollowed()
    {
        using var watch = Watch();
        watch.OnAttached(A, UserA, 100, T0);
        var path = Path.Combine(_dir, "0.750.0.7502041_20261209T223506Z_Player_AAAAA_CrashHandler_last.log");
        File.WriteAllLines(path, new[] { Refused(20), Displayed(22) });
        File.SetCreationTimeUtc(path, T0.AddSeconds(2).UtcDateTime);

        At(30);
        watch.Poll();

        Assert.Equal(LandingState.None, watch.StateFor(A));
    }

    // --- Rule 1: the join line ---

    [Fact]
    public void ALogWhoseJoinLineNamesTheAccount_IsBound_WhateverElseIsAround()
    {
        using var watch = Watch();
        watch.OnAttached(A, UserA, 100, T0);
        watch.OnAttached(B, UserB, 200, T0.AddSeconds(1));
        Log("AAAAA", 2.5, Join(4, UserA), Refused(20), Displayed(22));

        // Before the window closes, and with another launch a second away: the join line is enough.
        At(25);
        watch.Poll();

        Assert.Equal(LandingKind.CheckWaiting, watch.StateFor(A).Kind);
        Assert.Equal(LandingState.None, watch.StateFor(B));
    }

    [Fact]
    public void ALogWhoseJoinLineNamesAnotherAccount_IsNeverBound()
    {
        using var watch = Watch();
        watch.OnAttached(A, UserA, 100, T0);
        Log("OTHER", 2.5, Join(4, Stranger), Refused(20), Displayed(22));

        At(30);
        watch.Poll();
        At(60);
        watch.Poll();

        Assert.Equal(LandingState.None, watch.StateFor(A));
        Assert.Empty(_changes);
    }

    [Fact]
    public void ALogNamingTwoAccounts_IsNobodys()
    {
        using var watch = Watch();
        watch.OnAttached(A, UserA, 100, T0);
        Log("MIXED", 2.5, Join(4, UserA), Join(9, Stranger), Refused(20), Displayed(22));

        At(30);
        watch.Poll();

        Assert.Equal(LandingState.None, watch.StateFor(A));
    }

    [Fact]
    public void ATimeBoundLogThatLaterNamesAnotherAccount_IsUnbound_AndItsStateIsWithdrawn()
    {
        using var watch = Watch();
        watch.OnAttached(A, UserA, 100, T0);
        var path = Log("AAAAA", 2.5, Tick(3), Refused(20), Displayed(22));

        At(30);
        watch.Poll();
        Assert.Equal(LandingKind.CheckWaiting, watch.StateFor(A).Kind);

        // (A join would clear the check anyway. The id on it is what unbinds the log for good.)
        Append(path, Join(40, Stranger), Refused(50, 9), Displayed(52));
        At(60);
        watch.Poll();

        Assert.Equal(LandingState.None, watch.StateFor(A));
        Assert.Equal(new[] { LandingKind.CheckWaiting, LandingKind.None }, _changes.Select(c => c.State.Kind).ToArray());
    }

    [Fact]
    public void AnAccountWithNoKnownUserId_IsStillBoundByTime()
    {
        using var watch = Watch();
        watch.OnAttached(A, robloxUserId: null, 100, T0);
        Log("AAAAA", 2.5, Tick(3), Drop(20, 277));

        At(30);
        watch.Poll();

        Assert.Equal(LandingKind.Dropped, watch.StateFor(A).Kind);
        Assert.Equal(277, watch.StateFor(A).Code);
    }

    // --- Rule 3: elimination, in a burst ---

    [Fact]
    public void TwoLaunchesTwoSecondsApart_ShowNothing_UntilOneJoins_ThenTheOtherIsBoundByElimination()
    {
        using var watch = Watch();
        watch.OnAttached(A, UserA, 100, T0);
        watch.OnAttached(B, UserB, 200, T0.AddSeconds(2));
        var checkd = Log("CHECK", 3.0, Tick(3), Refused(20), Displayed(22));
        var quiet = Log("QUIET", 4.5, Tick(5));

        // Two unbound logs: time cannot say whose the check is, so nobody's row says it.
        At(30);
        watch.Poll();
        Assert.Equal(LandingState.None, watch.StateFor(A));
        Assert.Equal(LandingState.None, watch.StateFor(B));
        Assert.Empty(_changes);

        // A joins in the quiet log. One log and one launch are left.
        Append(quiet, Join(40, UserA));
        Append(checkd, Tick(41));
        At(60);
        watch.Poll();

        Assert.Equal(LandingState.None, watch.StateFor(A));
        Assert.Equal(LandingKind.CheckWaiting, watch.StateFor(B).Kind);
        var change = Assert.Single(_changes);
        Assert.Equal(B, change.AccountId);
    }

    /// <summary>The 2026-12-15 05:30 case: a squad relaunch into a private server; one log never joins.</summary>
    [Fact]
    public void APrivateServerRefusalWithNoMark_ThenACheckOnScreen_IsACheckWaiting_ByElimination()
    {
        using var watch = Watch();
        watch.OnAttached(A, UserA, 100, T0);
        watch.OnAttached(B, UserB, 200, T0.AddSeconds(2));
        Log("JOINS", 3.0, Tick(3), Join(12, UserA));
        Log("CHECK", 4.5, Tick(5), RefusedPrivate(15, mark: false), Displayed(27));

        At(60);
        watch.Poll();

        Assert.Equal(LandingState.None, watch.StateFor(A));
        var state = watch.StateFor(B);
        Assert.Equal(LandingKind.CheckWaiting, state.Kind);
        Assert.Equal(JoinRequestKind.PrivateServer, state.Request);
        Assert.True(watch.IsCheckPending(B));
        Assert.Equal(B, Assert.Single(_changes).AccountId);
    }

    [Fact]
    public void APrivateServerRefusalWithNoMark_AndNoCheckAfterIt_ShowsNothing()
    {
        using var watch = Watch();
        watch.OnAttached(A, UserA, 100, T0);
        Log("AAAAA", 2.5, Tick(3), RefusedPrivate(15, mark: false), Tick(80));

        At(90);
        watch.Poll();

        Assert.Equal(LandingState.None, watch.StateFor(A));
        Assert.False(watch.IsCheckPending(A));
        Assert.Empty(_changes);
    }

    [Fact]
    public void APrivateServerRefusalWithTheMark_IsCheckPendingAtOnce()
    {
        using var watch = Watch();
        watch.OnAttached(A, UserA, 100, T0);
        Log("AAAAA", 2.5, Tick(3), RefusedPrivate(15, mark: true));

        At(30);
        watch.Poll();

        Assert.Equal(LandingKind.JoinRefused, watch.StateFor(A).Kind);
        Assert.True(watch.IsCheckPending(A));
    }

    [Fact]
    public void ABurstWithALogTooMany_IsNotSettledByElimination()
    {
        using var watch = Watch();
        watch.OnAttached(A, UserA, 100, T0);
        watch.OnAttached(B, UserB, 200, T0.AddSeconds(2));
        Log("CHECK", 3.0, Tick(3), Refused(20), Displayed(22), Tick(41));
        Log("JOINA", 4.5, Join(40, UserA));
        Log("EXTRA", 4.0, Tick(5), Tick(41));

        At(60);
        watch.Poll();

        Assert.Equal(LandingState.None, watch.StateFor(B));
        Assert.Empty(_changes);
    }

    [Fact]
    public void LaunchesFarEnoughApart_AreEachAlone()
    {
        using var watch = Watch();
        watch.OnAttached(A, UserA, 100, T0);
        watch.OnAttached(B, UserB, 200, T0.AddSeconds(9));
        Log("AAAAA", 2.5, Tick(3), Refused(20), Displayed(22));
        Log("BBBBB", 11.5, Tick(12), Drop(30, 277));

        At(40);
        watch.Poll();

        Assert.Equal(LandingKind.CheckWaiting, watch.StateFor(A).Kind);
        Assert.Equal(LandingKind.Dropped, watch.StateFor(B).Kind);
    }

    // --- A client that was running before RoRoRo started ---

    [Fact]
    public void AClientAlreadyRunning_IsBoundByItsJoinLine_AndAnOldEventIsMarkedStale()
    {
        using var watch = Watch();
        Log("OLDER", -7200, Join(-7199, UserA), Drop(-3600, 278), Tick(-20), Tick(1));
        watch.OnAttached(A, UserA, 100, T0);

        At(10);
        watch.Poll();

        var change = Assert.Single(_changes);
        Assert.Equal(A, change.AccountId);
        Assert.Equal(LandingKind.Dropped, change.State.Kind);
        Assert.Equal(278, change.State.Code);
        Assert.True(change.Stale);
    }

    [Fact]
    public void TheLogOfAnEarlierClientOfTheSameAccount_SaysNothingAboutThisOne()
    {
        using var watch = Watch();
        // Closed three minutes ago with a drop on record; still inside "written lately", and it names the account.
        Log("EARLR", -7200, Join(-7199, UserA), Drop(-3600, 278), Tick(-180));
        watch.OnAttached(A, UserA, 100, T0);

        At(10);
        watch.Poll();
        At(40);
        watch.Poll();

        Assert.Equal(LandingState.None, watch.StateFor(A));
        Assert.Empty(_changes);
    }

    [Fact]
    public void AnOldQuietLog_IsNotEvenFollowed()
    {
        using var watch = Watch();
        var path = Log("QUIET", -7200, Join(-7199, UserA), Tick(-900));
        watch.OnAttached(A, UserA, 100, T0);

        At(10);
        watch.Poll();
        Append(path, Refused(15), Displayed(17));
        At(40);
        watch.Poll();

        Assert.Equal(LandingState.None, watch.StateFor(A));
    }

    // --- Session A, as it was written ---

    [Fact]
    public void SessionA_FedInThreeReads_PublishesTheCheck_ThenTheDrop()
    {
        var lines = ClientLogSignalsTests.Fixture("a-check-mid-session-then-278.log");
        var refusal = Array.FindIndex(lines, l => l.Contains("gamejoin.roblox.com/v1/join-game", StringComparison.Ordinal));
        var drop = Array.FindIndex(lines, l => l.Contains("disconnect reason to 278", StringComparison.Ordinal));
        Assert.True(refusal > 60 && drop > refusal, "the fixture is not shaped the way this test reads it.");

        using var watch = Watch();
        watch.OnAttached(A, UserA, 100, T0);
        var path = Log("AAAAA", 3.0, lines[..refusal]);

        _clock.UtcNow = new DateTimeOffset(2026, 12, 9, 23, 40, 0, TimeSpan.Zero);
        watch.Poll();
        Assert.Equal(LandingState.None, watch.StateFor(A));
        Assert.Empty(_changes);

        // The refusal and the four check-page lines, read fourteen seconds after the check was drawn.
        Append(path, lines[refusal..(refusal + 5)]);
        _clock.UtcNow = new DateTimeOffset(2026, 12, 9, 23, 51, 10, TimeSpan.Zero);
        watch.Poll();

        var check = Assert.Single(_changes);
        Assert.Equal(LandingKind.CheckWaiting, check.State.Kind);
        Assert.Equal(new DateTimeOffset(2026, 12, 9, 23, 50, 56, 45, TimeSpan.Zero), check.State.AtUtc);
        Assert.False(check.Stale);
        Assert.True(watch.IsCheckPending(A));

        // The rest: the failed teleports, the 278, and the second report of request 3713 at shutdown.
        Append(path, lines[(refusal + 5)..]);
        _clock.UtcNow = new DateTimeOffset(2026, 12, 9, 23, 56, 0, TimeSpan.Zero);
        watch.Poll();

        Assert.Equal(new[] { LandingKind.CheckWaiting, LandingKind.Dropped }, _changes.Select(c => c.State.Kind).ToArray());
        Assert.Equal(278, watch.StateFor(A).Code);
        Assert.True(watch.StateFor(A).AfterCheck);
        Assert.False(_changes[1].Stale);
        Assert.True(watch.IsCheckPending(A));
    }

    // --- The exit, and what outlives it ---

    [Fact]
    public async Task AnExit_GetsOneLastRead_ReportsTheEnd_AndAPendingCheckOutlivesTheClient()
    {
        using var watch = Watch();
        watch.OnAttached(A, UserA, 100, T0);
        var path = Log("AAAAA", 2.5, Join(4, UserA));
        At(30);
        watch.Poll();

        // Written after the last timed read; only the read at exit can see it.
        Append(path, Refused(40), Displayed(42), Drop(300, 278));
        At(310);
        watch.OnExited(A, 100);
        await watch.LastExitRead!.WaitAsync(Limit);

        var end = Assert.Single(_ended);
        Assert.Equal(A, end.AccountId);
        Assert.Equal(100, end.Pid);
        Assert.Equal(LandingKind.Dropped, end.FinalState.Kind);
        Assert.True(end.FinalState.AfterCheck);

        Assert.False(watch.IsTracking(A));
        Assert.True(watch.IsCheckPending(A));
        Assert.Equal(LandingKind.Dropped, watch.StateFor(A).Kind);
    }

    [Fact]
    public async Task ADropWithNoCheck_IsReportedAtTheEnd_AndIsNotTrueOfTheAccountAfterIt()
    {
        using var watch = Watch();
        watch.OnAttached(A, UserA, 100, T0);
        Log("AAAAA", 2.5, Join(4, UserA), Drop(20, 277));
        At(30);
        watch.Poll();
        Assert.Equal(LandingKind.Dropped, watch.StateFor(A).Kind);

        At(60);
        watch.OnExited(A, 100);
        await watch.LastExitRead!.WaitAsync(Limit);

        Assert.Equal(277, Assert.Single(_ended).FinalState.Code);
        Assert.Equal(LandingState.None, watch.StateFor(A));
        Assert.Equal(new[] { LandingKind.Dropped, LandingKind.None }, _changes.Select(c => c.State.Kind).ToArray());
    }

    [Fact]
    public async Task ARelaunchThatHasNotJoined_IsStillCheckPending_AndOneThatJoinsIsNot()
    {
        using var watch = Watch();
        watch.OnAttached(A, UserA, 100, T0);
        Log("FIRST", 2.5, Tick(3), Refused(20), Displayed(22));
        At(30);
        watch.Poll();
        watch.OnExited(A, 100);
        await watch.LastExitRead!.WaitAsync(Limit);
        Assert.True(watch.IsCheckPending(A));

        // Launched again. Its own log says nothing yet.
        watch.OnAttached(A, UserA, 101, T0.AddSeconds(600));
        var second = Log("SECND", 602.5, Tick(603));
        At(630);
        watch.Poll();
        Assert.True(watch.IsCheckPending(A));
        Assert.Equal(LandingKind.CheckWaiting, watch.StateFor(A).Kind);

        // It joins: the check is behind it.
        Append(second, Join(640, UserA));
        At(660);
        watch.Poll();

        Assert.False(watch.IsCheckPending(A));
        Assert.Equal(LandingState.None, watch.StateFor(A));
        Assert.Equal(new[] { LandingKind.CheckWaiting, LandingKind.None }, _changes.Select(c => c.State.Kind).ToArray());
    }

    [Fact]
    public async Task TheExitOfAnOlderClientTheAccountReplaced_IsIgnored()
    {
        using var watch = Watch();
        watch.OnAttached(A, UserA, 100, T0);
        watch.OnAttached(A, UserA, 101, T0.AddSeconds(60));

        watch.OnExited(A, 100);

        Assert.Null(watch.LastExitRead);
        Assert.True(watch.IsTracking(A));

        watch.OnExited(A, 101);
        await watch.LastExitRead!.WaitAsync(Limit);
        Assert.False(watch.IsTracking(A));
        Assert.Equal(101, Assert.Single(_ended).Pid);
    }

    [Fact]
    public async Task ARelaunch_DoesNotInheritTheEarlierClientsLog()
    {
        using var watch = Watch();
        watch.OnAttached(A, UserA, 100, T0);
        var first = Log("FIRST", 2.5, Join(4, UserA), Drop(20, 277));
        At(30);
        watch.Poll();
        watch.OnExited(A, 100);
        await watch.LastExitRead!.WaitAsync(Limit);
        _changes.Clear();

        // Relaunched at once: the first client's log was created inside the new launch's window too.
        watch.OnAttached(A, UserA, 101, T0.AddSeconds(5));
        Append(first, Refused(40), Displayed(42));
        At(60);
        watch.Poll();

        Assert.Equal(LandingState.None, watch.StateFor(A));
        Assert.Empty(_changes);
    }

    // --- The loop, and what a handler may touch ---

    [Fact]
    public async Task TheLoop_RunsOnlyWhileAClientIsAlive_AndWaitsThirtySecondsBetweenReads()
    {
        var waits = new List<TimeSpan>();
        var asked = new SemaphoreSlim(0);
        TaskCompletionSource? pending = null;
        using var watch = new ClientLogWatch(
            () => _dir,
            _clock,
            (wait, _) =>
            {
                lock (waits) { waits.Add(wait); }
                pending = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                asked.Release();
                return pending.Task;
            });

        Assert.False(watch.LoopRunning);

        watch.OnAttached(A, UserA, 100, T0);
        Assert.True(await asked.WaitAsync(Limit));
        Assert.True(watch.LoopRunning);
        Assert.Equal(TimeSpan.FromSeconds(30), waits[0]);

        // A read with the client alive: the loop goes round again.
        pending!.SetResult();
        Assert.True(await asked.WaitAsync(Limit));
        Assert.True(watch.LoopRunning);

        // The client exits. The next turn of the loop finds nobody and ends.
        watch.OnExited(A, 100);
        await watch.LastExitRead!.WaitAsync(Limit);
        pending!.SetResult();

        Assert.True(SpinWait.SpinUntil(() => !watch.LoopRunning, Limit));
        Assert.False(await asked.WaitAsync(TimeSpan.FromMilliseconds(200)));
        lock (waits) { Assert.Equal(2, waits.Count); }

        // A later launch starts it again.
        watch.OnAttached(A, UserA, 101, T0.AddSeconds(900));
        Assert.True(await asked.WaitAsync(Limit));
        Assert.True(watch.LoopRunning);
    }

    [Fact]
    public async Task StoppingTimedReads_EndsTheLoop_StartsNoOther_AndLeavesTheWatchReadable()
    {
        var asked = new SemaphoreSlim(0);
        using var watch = new ClientLogWatch(
            () => _dir,
            _clock,
            (_, ct) => { asked.Release(); return Task.Delay(Timeout.Infinite, ct); });
        watch.Changed += (_, c) => _changes.Add(c);
        watch.Ended += (_, e) => _ended.Add(e);

        watch.OnAttached(A, UserA, 100, T0);
        Assert.True(await asked.WaitAsync(Limit));
        Assert.True(watch.LoopRunning);

        watch.StopTimedReads();
        Assert.True(SpinWait.SpinUntil(() => !watch.LoopRunning, Limit));

        // No loop for a later attach either...
        watch.OnAttached(B, UserB, 200, T0.AddSeconds(60));
        Assert.False(watch.LoopRunning);
        Assert.False(await asked.WaitAsync(TimeSpan.FromMilliseconds(200)));

        // ...and everything else still works: tracked, read by hand, read at exit.
        Assert.True(watch.IsTracking(A));
        Assert.True(watch.IsTracking(B));
        var path = Log("AAAAA", 2.5, Tick(3), Refused(20), Displayed(22));
        At(30);
        watch.Poll();
        Assert.Equal(LandingKind.CheckWaiting, watch.StateFor(A).Kind);

        Append(path, Drop(300, 278));
        At(310);
        watch.OnExited(A, 100);
        await watch.LastExitRead!.WaitAsync(Limit);
        Assert.Equal(LandingKind.Dropped, Assert.Single(_ended).FinalState.Kind);
    }

    [Fact]
    public void TheHandlers_AndTheStateReads_NeverTouchTheFolder()
    {
        using var watch = Watch();

        watch.Poll();
        Assert.Equal(0, _directoryReads);

        watch.OnAttached(A, UserA, 100, T0);
        _ = watch.StateFor(A);
        _ = watch.IsCheckPending(A);
        _ = watch.IsTracking(A);
        Assert.Equal(0, _directoryReads);

        At(30);
        watch.Poll();
        Assert.Equal(1, _directoryReads);
    }

    [Fact]
    public void TheState_IsMemory_ItOutlivesTheFolder()
    {
        using var watch = Watch();
        watch.OnAttached(A, UserA, 100, T0);
        Log("AAAAA", 2.5, Tick(3), Refused(20), Displayed(22));
        At(30);
        watch.Poll();

        Directory.Delete(_dir, recursive: true);
        At(60);
        watch.Poll();

        Assert.Equal(LandingKind.CheckWaiting, watch.StateFor(A).Kind);
    }

    [Fact]
    public void AMissingFolder_OrAThrowingSeam_IsNothing()
    {
        using var missing = new ClientLogWatch(() => Path.Combine(_dir, "nope"), _clock, (_, ct) => Task.Delay(Timeout.Infinite, ct));
        missing.OnAttached(A, UserA, 100, T0);
        At(30);
        missing.Poll();
        Assert.Equal(LandingState.None, missing.StateFor(A));

        using var throwing = new ClientLogWatch(() => throw new InvalidOperationException("no folder"), _clock, (_, ct) => Task.Delay(Timeout.Infinite, ct));
        throwing.OnAttached(A, UserA, 100, T0);
        throwing.Poll();
        Assert.Equal(LandingState.None, throwing.StateFor(A));
    }

    [Fact]
    public void AfterDispose_NothingIsTrackedOrRead()
    {
        var watch = Watch();
        watch.OnAttached(A, UserA, 100, T0);
        watch.Dispose();

        watch.OnAttached(B, UserB, 200, T0);
        At(30);
        watch.Poll();

        Assert.False(watch.IsTracking(B));
        Assert.Equal(0, _directoryReads);
        Assert.True(SpinWait.SpinUntil(() => !watch.LoopRunning, Limit));
    }

    [Fact]
    public void ASubscriberThatThrows_DoesNotStopTheRead()
    {
        using var watch = Watch();
        watch.Changed += (_, _) => throw new InvalidOperationException("a bad subscriber");
        watch.OnAttached(A, UserA, 100, T0);
        Log("AAAAA", 2.5, Tick(3), Drop(20, 277));

        At(30);
        watch.Poll();

        Assert.Equal(LandingKind.Dropped, watch.StateFor(A).Kind);
    }

    // ---- excerpts of unsampled refusals (1.46) --------------------------------------------------

    [Fact]
    public void AnUnsampledRefusal_IsHandedOverOnce_OnlyAfterTheLinesAfterItHadTimeToArrive()
    {
        var excerpts = new RecordingExcerpts();
        using var watch = Watch(excerpts);
        watch.OnAttached(A, UserA, 100, T0);
        var path = Log("INST1", 1.0, Tick(2), RefusedInstance(10), Tick(12));

        At(30);
        watch.Poll();
        Assert.Empty(excerpts.Kept);

        At(89);
        watch.Poll();
        Assert.Empty(excerpts.Kept);

        At(91);
        watch.Poll();
        var request = Assert.Single(excerpts.Kept);
        Assert.Equal(path, request.LogPath);
        Assert.Equal("join-game-instance", request.Shape);
        Assert.Equal(RefusedInstance(10), request.RefusedLine);
        Assert.Equal(T0.AddSeconds(30), request.DetectedAtUtc);

        Append(path, RefusedInstance(95));
        At(200);
        watch.Poll();
        Assert.Single(excerpts.Kept);
    }

    [Fact]
    public void AClientThatClosesSoonAfter_HasItsExcerptHandedOverAtOnce()
    {
        // The loop stops when no client is left, so a closed client's excerpt cannot wait for the delay.
        var excerpts = new RecordingExcerpts();
        using var watch = Watch(excerpts);
        watch.OnAttached(A, UserA, 100, T0);
        Log("INST2", 1.0, Tick(2), RefusedInstance(10), Tick(12));

        At(30);
        watch.Poll();
        Assert.Empty(excerpts.Kept);

        watch.OnExited(A, 100);
        At(35);
        watch.Poll();

        Assert.Equal("join-game-instance", Assert.Single(excerpts.Kept).Shape);
    }

    [Fact]
    public void OnlyTheUnsampledShapesAreKept_NeverAShapeTheWatchReads()
    {
        var excerpts = new RecordingExcerpts();
        using var watch = Watch(excerpts);
        watch.OnAttached(A, UserA, 100, T0);
        watch.OnAttached(B, UserB, 200, T0.AddSeconds(20));
        Log("KNOWN", 1.0, Tick(2), Refused(10), RefusedPrivate(12, mark: true), Tick(14));
        Log("UNMRK", 21.0, Tick(22), RefusedPrivate(25, mark: false), Tick(27));

        At(200);
        watch.Poll();
        At(400);
        watch.Poll();

        Assert.Equal("join-private-game", Assert.Single(excerpts.Kept).Shape);
    }
}
