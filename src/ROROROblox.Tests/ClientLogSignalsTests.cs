using ROROROblox.Core.Diagnostics;
using Xunit.Abstractions;

namespace ROROROblox.Tests;

/// <summary>
/// The client-log parser and the fold, against marker lines cut from six real sessions of 2026-12-08 to
/// 12-10 (<c>Fixtures/ClientLogs/PROVENANCE.md</c>). Each fixture has a known outcome; each false friend in
/// them has to come out as nothing. Loosen the path match to any <c>status:403</c> and the tray-client and
/// refused-sign-in fixtures fail here; drop the one-request-number rule and session A reports two refusals.
/// </summary>
public class ClientLogSignalsTests
{
    private const string SessionA = "a-check-mid-session-then-278.log";
    private const string SessionB = "b-follow-refused-check-not-drawn.log";
    private const string SessionC = "c-lost-connection-no-check.log";
    private const string Clean = "clean-three-joins.log";
    private const string RefusedSignInLog = "refused-sign-in.log";
    private const string TrayClient = "tray-client-403s.log";

    private static readonly string[] All = { SessionA, SessionB, SessionC, Clean, RefusedSignInLog, TrayClient };

    private readonly ITestOutputHelper _output;

    public ClientLogSignalsTests(ITestOutputHelper output) => _output = output;

    internal static string[] Fixture(string name)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "ClientLogs", name);
        Assert.True(File.Exists(path), $"{path} is missing; the fixture did not reach the test output.");
        return File.ReadAllLines(path);
    }

    private static List<ClientLogSignal> Signals(IEnumerable<string> lines) =>
        lines.Select(ClientLogSignals.Parse).Where(s => s is not null).Select(s => s!).ToList();

    /// <summary>Every state the fold passes through, in order, with the line's own time.</summary>
    private static List<LandingState> Transitions(IEnumerable<string> lines, out LandingFold fold)
    {
        fold = new LandingFold();
        var seen = new List<LandingState>();
        foreach (var signal in Signals(lines))
        {
            if (fold.Apply(signal))
            {
                seen.Add(fold.State);
            }
        }

        return seen;
    }

    private static DateTimeOffset Utc(string iso) => DateTimeOffset.Parse(iso, System.Globalization.CultureInfo.InvariantCulture);

    // --- The six known answers ---

    [Fact]
    public void SessionA_IsARefusedJoin_ThenTheCheckThreeSecondsOn_ThenADropWith278AfterTheCheck()
    {
        var seen = Transitions(Fixture(SessionA), out var fold);

        Assert.Equal(
            new[] { LandingKind.JoinRefused, LandingKind.CheckWaiting, LandingKind.Dropped },
            seen.Select(s => s.Kind).ToArray());

        Assert.Equal(Utc("2026-12-09T23:50:53.830Z"), seen[0].AtUtc);
        Assert.Equal(JoinRequestKind.JoinGame, seen[0].Request);
        Assert.Equal(3713, seen[0].RequestNumber);
        Assert.True(seen[0].Challenged);

        Assert.Equal(Utc("2026-12-09T23:50:56.045Z"), seen[1].AtUtc);
        Assert.Equal(3713, seen[1].RequestNumber);

        Assert.Equal(Utc("2026-12-09T23:55:49.468Z"), seen[2].AtUtc);
        Assert.Equal(278, seen[2].Code);
        Assert.True(seen[2].AfterCheck);

        Assert.Equal(seen[2], fold.State);
        Assert.True(fold.State.IsCheckPending);
    }

    [Fact]
    public void SessionA_ReportsRequest3713Twice_AndThatIsOneRefusal()
    {
        var refusals = Signals(Fixture(SessionA)).Where(s => s.Kind == ClientLogSignalKind.JoinRefused).ToList();

        // Both lines are refusals as lines: at the refusal, and again at shutdown three hours later.
        Assert.Equal(2, refusals.Count);
        Assert.All(refusals, r => Assert.Equal(3713, r.RequestNumber));
        Assert.Equal(Utc("2026-12-10T03:04:38.118Z"), refusals[1].AtUtc);

        // ...and the fold counts one: the second report does not turn the drop back into a refused join.
        var seen = Transitions(Fixture(SessionA), out var fold);
        Assert.Single(seen, s => s.Kind == LandingKind.JoinRefused);
        Assert.Equal(LandingKind.Dropped, fold.State.Kind);
    }

    [Fact]
    public void SessionB_IsARefusedFollow_AndNeverACheckWaiting()
    {
        var lines = Fixture(SessionB);
        var seen = Transitions(lines, out var fold);

        Assert.Equal(new[] { LandingKind.JoinRefused }, seen.Select(s => s.Kind).ToArray());
        Assert.Equal(JoinRequestKind.PlayWithUser, fold.State.Request);
        Assert.Equal(17, fold.State.RequestNumber);
        Assert.True(fold.State.IsCheckPending);

        // The check page loaded, parsed and initialised, and was never drawn.
        var stages = Signals(lines).Where(s => s.Kind == ClientLogSignalKind.CheckStage).Select(s => s.Stage).ToArray();
        Assert.Equal(new CheckStage?[] { CheckStage.PageLoaded, CheckStage.Parsed, CheckStage.Initialized }, stages);
        Assert.Equal(CheckStage.Initialized, fold.LastCheckStage);
        Assert.False(fold.SawJoin);
    }

    [Fact]
    public void SessionC_IsALostConnection_AndNoRefusal()
    {
        var lines = Fixture(SessionC);
        var seen = Transitions(lines, out var fold);

        Assert.Equal(new[] { LandingKind.ConnectionLost }, seen.Select(s => s.Kind).ToArray());
        Assert.Equal(Utc("2026-12-09T20:50:08.050Z"), fold.State.AtUtc);
        Assert.False(fold.State.IsCheckPending);
        Assert.DoesNotContain(Signals(lines), s => s.Kind is ClientLogSignalKind.JoinRefused or ClientLogSignalKind.CheckStage or ClientLogSignalKind.Dropped);
        Assert.Equal(11, Signals(lines).Count(s => s.Kind == ClientLogSignalKind.Joined));
    }

    [Fact]
    public void ACleanSession_IsThreeJoinsAndNothingElse()
    {
        var lines = Fixture(Clean);
        var seen = Transitions(lines, out var fold);

        Assert.Empty(seen);
        Assert.Equal(LandingState.None, fold.State);
        Assert.True(fold.SawJoin);
        Assert.All(Signals(lines), s => Assert.Equal(ClientLogSignalKind.Joined, s.Kind));
        Assert.Equal(3, Signals(lines).Count);
    }

    [Theory]
    [InlineData(RefusedSignInLog)]
    [InlineData(TrayClient)]
    public void ARefusedSignIn_AndATrayClients403s_AreNoSignalAtAll(string fixture)
    {
        var lines = Fixture(fixture);

        // Vacuity floor: each of these fixtures does hold a 403, on a path that is not a join.
        Assert.Contains(lines, l => l.Contains("status:403", StringComparison.Ordinal));
        Assert.Empty(Signals(lines));
        Assert.Equal(LandingState.None, LandingFold.OfLines(lines).State);
    }

    [Fact]
    public void TheRefusedSignInFixture_IsWhatTheSignInReaderRecognises()
    {
        // The same line the 1.43.1 reader owns: this parser leaves it alone, that one finds it.
        var text = string.Join('\n', Fixture(RefusedSignInLog));

        Assert.True(RefusedSignIn.LogShowsRefusedRedeem(text));
        Assert.Equal(53, RefusedSignIn.RefusedBodySize(text));
    }

    // --- The false friends ---

    [Fact]
    public void ABareClientDisconnect_AndSendingDisconnect285_AreNothing()
    {
        var lines = Fixture(SessionA).Concat(Fixture(SessionC)).ToList();
        var bare = lines.Where(l => l.EndsWith("Client:Disconnect", StringComparison.Ordinal)).ToList();
        var sending = lines.Where(l => l.Contains("Sending disconnect with reason: 285", StringComparison.Ordinal)).ToList();

        // Every teleport writes the bare line: 19 in A, 22 in C. The 285s are from a healthy session.
        Assert.Equal(41, bare.Count);
        Assert.Equal(3, sending.Count);
        Assert.All(bare.Concat(sending), l => Assert.Null(ClientLogSignals.Parse(l)));
    }

    [Fact]
    public void A4xxOnAnyPathButTheTwoJoins_IsNothing()
    {
        var errors = All.SelectMany(Fixture).Where(l => l.Contains("status:4", StringComparison.Ordinal)).ToList();
        var joins = errors.Where(l =>
            l.Contains("gamejoin.roblox.com/v1/join-game\"", StringComparison.Ordinal)
            || l.Contains("gamejoin.roblox.com/v1/play-with-user\"", StringComparison.Ordinal)).ToList();
        var others = errors.Except(joins).ToList();

        Assert.Equal(26, errors.Count);
        Assert.Equal(4, joins.Count);
        Assert.Equal(22, others.Count);
        Assert.Contains(others, l => l.Contains("status:403", StringComparison.Ordinal));

        Assert.All(joins, l => Assert.Equal(ClientLogSignalKind.JoinRefused, ClientLogSignals.Parse(l)!.Kind));
        Assert.All(others, l => Assert.Null(ClientLogSignals.Parse(l)));
    }

    [Fact]
    public void TheSessionHistoryLetters_AndTheFsmWords_AreNothing()
    {
        var fsm = All.SelectMany(Fixture).Where(l => l.Contains("SessionTransitionFSM", StringComparison.Ordinal) || l.Contains("Session Transition FSM", StringComparison.Ordinal)).ToList();

        Assert.True(fsm.Count >= 100, $"only {fsm.Count} session-history lines in the fixtures; the floor is blind.");
        Assert.All(fsm, l => Assert.Null(ClientLogSignals.Parse(l)));
    }

    [Fact]
    public void TheTeleportFailures_BeforeTheDrop_AreNothing()
    {
        var failures = Fixture(SessionA).Where(l => l.Contains("raiseTeleportInitFailedEvent", StringComparison.Ordinal)).ToList();

        Assert.Equal(9, failures.Count);
        Assert.All(failures, l => Assert.Null(ClientLogSignals.Parse(l)));
    }

    // --- What the match is on, and what it is not on ---

    private const string RefusalHead = "2026-12-09T23:50:53.830Z,4547.830078,e35c,12 [DFLog::HttpTraceError] HttpResponse(#3713 0x0) time:69.1ms (net:69.1ms timeInRetryQueue:0.0ms)";

    [Theory]
    [InlineData("status:403  bodySize:82 url:{ \"https://gamejoin.roblox.com/v1/join-game\" } ip:10.0.0.1 external:0 numberOfTimesRetried:0 challengedByGcs", true)]
    [InlineData("status:403 Forbidden bodySize:82 url:{ \"https://gamejoin.roblox.com/v1/join-game\" } ip:10.0.0.1 external:0 numberOfTimesRetried:0 challengedByGcs", true)]
    [InlineData("status:403 bodySize:9999 url:{\"https://gamejoin.roblox.com/v1/join-game\"} ip:10.0.0.1", false)]
    [InlineData("status: 403  bodySize:0 url:{ \"https://gamejoin.roblox.com/v1/join-game?x=1\" }", false)]
    public void ARefusedJoin_IsMatchedOnHostPathAndStatus_NotOnSpacingPhraseOrBodySize(string tail, bool challenged)
    {
        var signal = ClientLogSignals.Parse(RefusalHead + tail);

        Assert.NotNull(signal);
        Assert.Equal(ClientLogSignalKind.JoinRefused, signal!.Kind);
        Assert.Equal(JoinRequestKind.JoinGame, signal.Request);
        Assert.Equal(3713, signal.RequestNumber);
        Assert.Equal(challenged, signal.Challenged);
    }

    [Theory]
    [InlineData("status:200 OK bodySize:900 url:{ \"https://gamejoin.roblox.com/v1/join-game\" }")]
    [InlineData("status:429  bodySize:0 url:{ \"https://gamejoin.roblox.com/v1/join-game\" }")]
    [InlineData("status:4030 bodySize:0 url:{ \"https://gamejoin.roblox.com/v1/join-game\" }")]
    [InlineData("status:403  bodySize:82 url:{ \"https://gamejoin.roblox.com/v1/join-game-instance\" } challengedByGcs")]
    [InlineData("status:403  bodySize:82 url:{ \"https://gamejoin.roblox.com/v1/join-private-game-x\" } challengedByGcs")]
    [InlineData("status:200 OK bodySize:900 url:{ \"https://gamejoin.roblox.com/v1/join-private-game\" }")]
    [InlineData("status:403  bodySize:82 url:{ \"https://apis.roblox.com/v1/join-private-game\" } challengedByGcs")]
    [InlineData("status:403  bodySize:82 url:{ \"https://gamejoin.roblox.com/v2/join-game\" } challengedByGcs")]
    [InlineData("status:403  bodySize:82 url:{ \"https://apis.roblox.com/v1/join-game\" } challengedByGcs")]
    [InlineData("status:403 Forbidden bodySize:53 url:{ \"https://auth.roblox.com/v1/authentication-ticket/redeem\" }")]
    public void AnotherStatus_AnotherPath_OrAnotherHost_IsNothing(string tail)
        => Assert.Null(ClientLogSignals.Parse(RefusalHead + tail));

    [Theory]
    [InlineData("status:403  bodySize:82 url:{ \"https://gamejoin.roblox.com/v1/join-game-instance\" } challengedByGcs", "join-game-instance")]
    [InlineData("status:403  bodySize:82 url:{ \"https://gamejoin.roblox.com/v1/join-private-game-x\" }", "join-private-game-x")]
    public void A403OnAJoinPathWithNoSample_IsNamedForTheRecord_AndIsNotASignal(string tail, string path)
    {
        Assert.Equal(path, ClientLogSignals.UnsampledRefusedJoinPath(RefusalHead + tail));
        Assert.Null(ClientLogSignals.Parse(RefusalHead + tail));
    }

    [Fact]
    public void TheSampledJoins_AndOrdinaryLines_AreNotNamedAsUnsampled()
    {
        Assert.All(All.SelectMany(Fixture), l => Assert.Null(ClientLogSignals.UnsampledRefusedJoinPath(l)));
        Assert.Null(ClientLogSignals.UnsampledRefusedJoinPath(RefusalHead + "status:200 url:{ \"https://gamejoin.roblox.com/v1/join-private-game\" }"));
        Assert.Null(ClientLogSignals.UnsampledRefusedJoinPath(RefusalHead + "status:403  bodySize:82 url:{ \"https://gamejoin.roblox.com/v1/join-private-game\" }"));
    }

    // --- The private-server join (2026-12-15: one case, read from RoRoRo's own log) ---

    [Theory]
    [InlineData("status:403  bodySize:82 url:{ \"https://gamejoin.roblox.com/v1/join-private-game\" } ip:10.0.0.1 external:0 numberOfTimesRetried:0 challengedByGcs", true)]
    [InlineData("status:403 Forbidden bodySize:0 url:{ \"https://gamejoin.roblox.com/v1/join-private-game\" }", false)]
    public void ARefusedPrivateServerJoin_IsARefusedJoin_WithItsOwnRequestKind(string tail, bool challenged)
    {
        var signal = ClientLogSignals.Parse(RefusalHead + tail);

        Assert.NotNull(signal);
        Assert.Equal(ClientLogSignalKind.JoinRefused, signal!.Kind);
        Assert.Equal(JoinRequestKind.PrivateServer, signal.Request);
        Assert.Equal(3713, signal.RequestNumber);
        Assert.Equal(challenged, signal.Challenged);
    }

    [Fact]
    public void AJoinLine_CarriesTheUserId_AndNoOtherLineDoes()
    {
        var joined = Signals(Fixture(SessionA)).Where(s => s.Kind == ClientLogSignalKind.Joined).ToList();

        Assert.Equal(9, joined.Count);
        Assert.All(joined, j => Assert.Equal(1000000001L, j.UserId));
        Assert.All(Signals(All.SelectMany(Fixture)).Where(s => s.Kind != ClientLogSignalKind.Joined), s => Assert.Null(s.UserId));
    }

    [Fact]
    public void ADropCodeWithNoSample_IsItsNumber_AndNothingMore()
    {
        var signal = ClientLogSignals.Parse("2026-12-09T23:55:49.468Z,4843.468750,c7a0,6,Info [DFLog::NetworkClient] Client:Disconnect setting replicator disconnect reason to 267");

        Assert.Equal(ClientLogSignalKind.Dropped, signal!.Kind);
        Assert.Equal(267, signal.Code);
    }

    [Theory]
    [InlineData("2026-12-09T20:50:08.050Z,26543.050781,7ffc,7 [FLog::Network] Client has been disconnected with reason: You were kicked from this experience")]
    [InlineData("2026-12-09T20:50:08.091Z,26543.091797,7ffc,7,Warning [FLog::Network] Lost connection with reason : Lost connection to the game server, please reconnect")]
    [InlineData("[FLog::Network] Client has been disconnected with reason: Lost connection to the game server, please reconnect")]
    [InlineData("2026-12-09T23:55:49.468Z,4843.468750,c7a0,6,Info [DFLog::NetworkClient] Client:Disconnect setting replicator disconnect reason to")]
    [InlineData("")]
    [InlineData(null)]
    public void AnotherReason_ALineWithNoTimestamp_OrAnEmptyOne_IsNothing(string? line)
        => Assert.Null(ClientLogSignals.Parse(line));

    // --- The fold's rules ---

    private static readonly DateTimeOffset T0 = Utc("2026-12-09T23:50:00.000Z");

    private static ClientLogSignal Refused(double at, int number = 7) =>
        new(ClientLogSignalKind.JoinRefused, T0.AddSeconds(at)) { Request = JoinRequestKind.JoinGame, RequestNumber = number, Challenged = true };

    private static ClientLogSignal Private(double at, bool challenged, int number = 11) =>
        new(ClientLogSignalKind.JoinRefused, T0.AddSeconds(at)) { Request = JoinRequestKind.PrivateServer, RequestNumber = number, Challenged = challenged };

    private static ClientLogSignal Stage(double at, CheckStage stage) => new(ClientLogSignalKind.CheckStage, T0.AddSeconds(at)) { Stage = stage };

    private static ClientLogSignal Joined(double at) => new(ClientLogSignalKind.Joined, T0.AddSeconds(at)) { UserId = 5 };

    private static ClientLogSignal Dropped(double at, int code) => new(ClientLogSignalKind.Dropped, T0.AddSeconds(at)) { Code = code };

    private static ClientLogSignal Lost(double at) => new(ClientLogSignalKind.ConnectionLost, T0.AddSeconds(at));

    private static LandingFold Folded(params ClientLogSignal[] signals)
    {
        var fold = new LandingFold();
        foreach (var signal in signals)
        {
            fold.Apply(signal);
        }

        return fold;
    }

    [Fact]
    public void AJoinAfterACheck_ClearsEverything()
    {
        var fold = Folded(Refused(0), Stage(2, CheckStage.Displayed), Joined(90));

        Assert.Equal(LandingState.None, fold.State);
        Assert.False(fold.State.IsCheckPending);
        Assert.True(fold.SawJoin);
        Assert.Null(fold.LastCheckStage);
    }

    [Fact]
    public void AJoinAfterADrop_ClearsIt_AndALaterReportOfTheOldRequestStaysNothing()
    {
        var fold = Folded(Refused(0, 9), Stage(2, CheckStage.Displayed), Dropped(300, 278), Joined(900), Refused(4000, 9));

        Assert.Equal(LandingState.None, fold.State);
    }

    [Fact]
    public void ACheckDrawnWithNoRefusedJoinBeforeIt_ChangesNothing_AndIsCounted()
    {
        var fold = Folded(Joined(0), Stage(50, CheckStage.Displayed));

        Assert.Equal(LandingState.None, fold.State);
        Assert.Equal(1, fold.UnpairedChecksDisplayed);
    }

    [Fact]
    public void ACheckDrawnMoreThanAMinuteAfterTheRefusal_DoesNotBelongToIt()
    {
        var late = Folded(Refused(0), Stage(61, CheckStage.Displayed));
        var inTime = Folded(Refused(0), Stage(60, CheckStage.Displayed));

        Assert.Equal(LandingKind.JoinRefused, late.State.Kind);
        Assert.Equal(1, late.UnpairedChecksDisplayed);
        Assert.Equal(LandingKind.CheckWaiting, inTime.State.Kind);
    }

    [Fact]
    public void TheStagesBeforeDisplayed_DoNotMakeACheckWaiting()
    {
        var fold = Folded(Refused(0), Stage(1, CheckStage.PageLoaded), Stage(1, CheckStage.Parsed), Stage(1, CheckStage.Initialized));

        Assert.Equal(LandingKind.JoinRefused, fold.State.Kind);
        Assert.Equal(CheckStage.Initialized, fold.LastCheckStage);
    }

    [Fact]
    public void APrivateServerRefusalWithNoMark_ChangesNothing_UntilACheckIsDrawn()
    {
        var alone = Folded(Private(0, challenged: false));
        Assert.Equal(LandingState.None, alone.State);
        Assert.False(alone.State.IsCheckPending);
        Assert.NotNull(alone.UnconfirmedRefusal);

        var drawn = Folded(Private(0, challenged: false), Stage(12, CheckStage.Displayed));
        Assert.Equal(LandingKind.CheckWaiting, drawn.State.Kind);
        Assert.Equal(JoinRequestKind.PrivateServer, drawn.State.Request);
        Assert.Equal(11, drawn.State.RequestNumber);
        Assert.False(drawn.State.Challenged);
        Assert.True(drawn.State.IsCheckPending);
        Assert.Equal(0, drawn.UnpairedChecksDisplayed);
        Assert.Null(drawn.UnconfirmedRefusal);
    }

    [Fact]
    public void APrivateServerRefusalWithNoMark_PairsOnlyWithinAMinute_AndOnlyWithDisplayed()
    {
        var late = Folded(Private(0, challenged: false), Stage(61, CheckStage.Displayed));
        Assert.Equal(LandingState.None, late.State);
        Assert.Equal(1, late.UnpairedChecksDisplayed);

        var inTime = Folded(Private(0, challenged: false), Stage(60, CheckStage.Displayed));
        Assert.Equal(LandingKind.CheckWaiting, inTime.State.Kind);

        var notDrawn = Folded(Private(0, challenged: false), Stage(1, CheckStage.PageLoaded), Stage(1, CheckStage.Initialized));
        Assert.Equal(LandingState.None, notDrawn.State);

        var before = Folded(Stage(0, CheckStage.Displayed), Private(5, challenged: false));
        Assert.Equal(LandingState.None, before.State);
    }

    [Fact]
    public void APrivateServerRefusalWithNoMark_IsClearedByAJoin_AndItsRepeatReportCannotRearmIt()
    {
        var joined = Folded(Private(0, challenged: false), Joined(3), Stage(10, CheckStage.Displayed));
        Assert.Equal(LandingState.None, joined.State);
        Assert.Null(joined.UnconfirmedRefusal);

        var repeat = Folded(Private(0, challenged: false, number: 4), Joined(3), Private(4000, challenged: false, number: 4), Stage(4002, CheckStage.Displayed));
        Assert.Equal(LandingState.None, repeat.State);
    }

    [Fact]
    public void APrivateServerRefusalWithTheMark_CountsLikeTheOtherTwoPaths()
    {
        var refused = Folded(Private(0, challenged: true));
        Assert.Equal(LandingKind.JoinRefused, refused.State.Kind);
        Assert.Equal(JoinRequestKind.PrivateServer, refused.State.Request);
        Assert.True(refused.State.IsCheckPending);

        Assert.Equal(LandingKind.CheckWaiting, Folded(Private(0, challenged: true), Stage(3, CheckStage.Displayed)).State.Kind);
    }

    [Fact]
    public void ADropAfterAPairedPrivateServerCheck_RemembersTheCheck()
    {
        var fold = Folded(Private(0, challenged: false), Stage(2, CheckStage.Displayed), Dropped(300, 278));

        Assert.True(fold.State.AfterCheck);
        Assert.True(fold.State.IsCheckPending);
    }

    [Fact]
    public void ADrop_RemembersWhetherACheckWasWaiting()
    {
        Assert.True(Folded(Refused(0), Stage(2, CheckStage.Displayed), Dropped(300, 278)).State.AfterCheck);
        Assert.True(Folded(Refused(0), Stage(2, CheckStage.Displayed), Dropped(300, 278), Dropped(301, 277)).State.AfterCheck);

        var plain = Folded(Joined(0), Dropped(300, 277)).State;
        Assert.False(plain.AfterCheck);
        Assert.False(plain.IsCheckPending);

        var notDrawn = Folded(Refused(0), Dropped(300, 278)).State;
        Assert.False(notDrawn.AfterCheck);
    }

    [Fact]
    public void ALostConnection_DoesNotReplaceAWaitingCheck_OrADropAfterOne()
    {
        Assert.Equal(LandingKind.CheckWaiting, Folded(Refused(0), Stage(2, CheckStage.Displayed), Lost(10)).State.Kind);
        Assert.Equal(LandingKind.Dropped, Folded(Refused(0), Stage(2, CheckStage.Displayed), Dropped(300, 278), Lost(301)).State.Kind);
        Assert.Equal(LandingKind.ConnectionLost, Folded(Joined(0), Dropped(300, 277), Lost(301)).State.Kind);
        Assert.Equal(LandingKind.ConnectionLost, Folded(Refused(0), Lost(5)).State.Kind);
    }

    [Fact]
    public void ASecondRefusedRequest_WhileACheckWaits_DoesNotTakeTheCheckAway()
    {
        var fold = Folded(Refused(0, 1), Stage(2, CheckStage.Displayed), Refused(30, 2));

        Assert.Equal(LandingKind.CheckWaiting, fold.State.Kind);
        Assert.Equal(1, fold.State.RequestNumber);
    }

    [Fact]
    public void RequestNumbers_ArePerLog()
    {
        var fold = new LandingFold();

        Assert.True(fold.Apply(Refused(0, 17), "one.log"));
        fold.Apply(Joined(10), "one.log");
        Assert.True(fold.Apply(Refused(20, 17), "two.log"));
        Assert.False(fold.Apply(Refused(30, 17), "two.log"));
    }

    [Fact]
    public void TwoReadsThatSayTheSameThing_AreTheSameState()
    {
        Assert.Equal(LandingFold.OfLines(Fixture(SessionA)).State, LandingFold.OfLines(Fixture(SessionA)).State);
        Assert.NotEqual(LandingFold.OfLines(Fixture(SessionA)).State, LandingFold.OfLines(Fixture(SessionB)).State);
    }

    // --- The replay: this week's real logs, read by a person against the known answers ---

    private const string ReplayVariable = "RORORO_REPLAY_ROBLOX_LOGS";

    private sealed class ReplayFactAttribute : FactAttribute
    {
        public ReplayFactAttribute()
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(ReplayVariable)))
            {
                Skip = $"Opt-in replay: set {ReplayVariable} to a folder of Roblox client logs (a copy, or Roblox's own) to print one verdict a log.";
            }
        }
    }

    [ReplayFact]
    public void Replay_PrintsOneVerdictALog()
    {
        var folder = Environment.GetEnvironmentVariable(ReplayVariable)!;
        Assert.True(Directory.Exists(folder), $"{folder} is not a folder.");

        var logs = Directory.EnumerateFiles(folder, "*_Player_*.log")
            .Where(p => !Path.GetFileName(p).Contains("CrashHandler", StringComparison.OrdinalIgnoreCase))
            .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
            .ToList();
        _output.WriteLine($"{logs.Count} client logs in the folder.");

        foreach (var path in logs)
        {
            var follower = new ClientLogFollower(path);
            var fold = new LandingFold();
            var joins = 0;
            var ids = new HashSet<long>();
            var unsampled = new HashSet<string>(StringComparer.Ordinal);
            do
            {
                foreach (var line in follower.ReadNew())
                {
                    if (ClientLogSignals.UnsampledRefusedJoinPath(line) is { } other)
                    {
                        unsampled.Add(other);
                    }

                    if (ClientLogSignals.Parse(line) is not { } signal)
                    {
                        continue;
                    }

                    fold.Apply(signal, path);
                    if (signal.Kind == ClientLogSignalKind.Joined)
                    {
                        joins++;
                        if (signal.UserId is { } id) ids.Add(id);
                    }
                }
            }
            while (follower.Behind);

            // The file name's stamp and the verdict; never a line of the log, and the user id only as a count.
            var name = Path.GetFileName(path);
            var state = fold.State;
            _output.WriteLine(
                $"{name[..Math.Min(name.Length, 40)],-40} {follower.Offset / 1024,6} KB  joins {joins,3}  accounts named {ids.Count}  "
                + $"{state.Kind}{(state.Code is { } c ? $" {c}" : "")}{(state.AfterCheck ? " after a check" : "")}"
                + $"{(state.AtUtc is { } at ? $" at {at:HH:mm:ss}Z" : "")}"
                + $"{(fold.LastCheckStage is { } s ? $"  check page: {s}" : "")}"
                + $"{(unsampled.Count > 0 ? $"  UNSAMPLED 403: {string.Join(", ", unsampled)}" : "")}");
        }
    }
}
