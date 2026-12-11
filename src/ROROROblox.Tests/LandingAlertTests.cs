using System.IO;
using ROROROblox.App.ViewModels;
using ROROROblox.Core;
using ROROROblox.Core.Diagnostics;
using ROROROblox.Core.Discord;
using ROROROblox.Tests.Discord;

namespace ROROROblox.Tests;

/// <summary>
/// Roadmap Now 1, item 6: the dropped-out alert carries the reason Roblox's client log gave, and is
/// raised at the moment that reason is true. Sessions A and C are the two real ones from 2026-12-09:
/// A stopped at a human check at 23:50:56 and nobody was told for three hours; C lost its connection
/// at 20:50:08 with its window still open.
/// </summary>
public class LandingAlertTests : IDisposable
{
    private const long PetSim = 8737899170;
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "rororo-landing-alerts-" + Guid.NewGuid().ToString("N"));
    private readonly FakeClock _clock = new();

    public LandingAlertTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    private sealed class FakeClock : IClock
    {
        public DateTimeOffset UtcNow { get; set; }
    }

    // ---- The wording, per destination ------------------------------------------------------------

    private static AlertTrigger Trigger(string name, DropReason? reason, string? game = "Pet Simulator 99!") =>
        new(AlertKind.AccountDroppedOut, Guid.NewGuid(), name, $"real_{name}", game, null, DateTimeOffset.UnixEpoch, Reason: reason);

    private static readonly DropReason Check = new(LandingKind.CheckWaiting, WindowOpen: true);

    [Fact]
    public void OneAccountAtACheck_SaysSoInTheTitle_AndWhereItClearsInTheBody()
    {
        var payload = WebhookPayload.ForAlert(AlertKind.AccountDroppedOut, [Trigger("MangoAlt", Check)]);

        Assert.Equal("MangoAlt is stopped at a human check", payload.Title);
        Assert.Equal(
            "• MangoAlt — Pet Simulator 99! · Roblox is asking for a human check. Clear it in the Roblox app on your phone.",
            payload.Body);
    }

    [Fact]
    public void SeveralAccountsAtAChecks_AreCounted_AndEachLineSaysIt()
    {
        var payload = WebhookPayload.ForAlert(AlertKind.AccountDroppedOut, [Trigger("A", Check), Trigger("B", Check, game: null)]);

        Assert.Equal("2 accounts are stopped at a human check", payload.Title);
        Assert.Equal(2, payload.Body.Split('\n').Length);
        Assert.Contains("• B · Roblox is asking for a human check.", payload.Body);
    }

    [Fact]
    public void AMixedBatch_KeepsDroppedOut_AndEachLineKeepsItsOwnReason()
    {
        var payload = WebhookPayload.ForAlert(AlertKind.AccountDroppedOut,
        [
            Trigger("A", Check),
            Trigger("B", new DropReason(LandingKind.Dropped, 278, AfterCheck: true, WindowOpen: true)),
            Trigger("C", new DropReason(LandingKind.Dropped, 277)),
            Trigger("D", new DropReason(LandingKind.ConnectionLost, WindowOpen: true)),
            Trigger("E", reason: null),
        ]);

        Assert.Equal("5 accounts dropped out", payload.Title);
        var lines = payload.Body.Split('\n');
        Assert.EndsWith("· Roblox is asking for a human check. Clear it in the Roblox app on your phone.", lines[0]);
        Assert.EndsWith("· Roblox disconnected it (278) after the human check went unanswered. The window is still open.", lines[1]);
        Assert.EndsWith("· Roblox disconnected it (code 277).", lines[2]);
        Assert.EndsWith("· Roblox lost the connection to the game server. The window is still open.", lines[3]);
        Assert.Equal("• E — Pet Simulator 99!", lines[4]);
    }

    [Fact]
    public void ADropOutWithNoReason_ReadsExactlyAsItDidBefore()
    {
        var payload = WebhookPayload.ForAlert(AlertKind.AccountDroppedOut, [Trigger("BaronBloxwell", reason: null)]);

        Assert.Equal("BaronBloxwell dropped out", payload.Title);
        Assert.Equal("• BaronBloxwell — Pet Simulator 99!", payload.Body);
    }

    [Fact]
    public void ACodeRobloxHasNotExplained_IsPrintedAsANumber_AndNothingElse()
    {
        foreach (var code in new[] { 267, 277, 542 })
        {
            var sentence = WebhookPayload.DropReasonSentence(new DropReason(LandingKind.Dropped, code));
            Assert.Equal($"Roblox disconnected it (code {code}).", sentence);
        }
    }

    [Fact]
    public void ARefusedJoinWithNoCheckDrawn_AndNothingAtAll_GiveAnAlertNoReason()
    {
        Assert.Null(DropReason.From(new LandingState(LandingKind.JoinRefused), windowOpen: true));
        Assert.Null(DropReason.From(LandingState.None, windowOpen: true));
    }

    public static TheoryData<string, bool> Destinations => new()
    {
        { "remote", false }, { "toast", false }, { "remote", true }, { "toast", true },
    };

    [Theory]
    [MemberData(nameof(Destinations))]
    public void EveryDestination_CarriesTheReason_AndNoLineOfRobloxsLog(string envelope, bool realNames)
    {
        var limits = envelope == "toast" ? PayloadLimits.Toast : PayloadLimits.Remote;
        var state = LandingFold.OfLines(ClientLogSignalsTests.Fixture("a-check-mid-session-then-278.log"), "a").State;
        var reasons = new[]
        {
            Check,
            DropReason.From(state, windowOpen: true)!,
            new DropReason(LandingKind.ConnectionLost, WindowOpen: true),
        };

        foreach (var reason in reasons)
        {
            var payload = WebhookPayload.ForAlert(
                AlertKind.AccountDroppedOut, [Trigger("MangoAlt", reason)], useRealNames: realNames, limits: limits);
            var text = payload.Title + "\n" + payload.Body;

            Assert.Contains(WebhookPayload.DropReasonSentence(reason)!, text);
            Assert.Contains(realNames ? "real_MangoAlt" : "MangoAlt", payload.Title);
            Assert.True(payload.Title.Length <= limits.Title && payload.Body.Length <= limits.Body);
            foreach (var logWord in new[] { "HttpTraceError", "gamejoin", "status:403", "FLog", "challengeDisplayed", "replicator", "http", "userid" })
            {
                Assert.DoesNotContain(logWord, text, StringComparison.OrdinalIgnoreCase);
            }
        }
    }

    [Fact]
    public void TheToastTitle_CutsALongName_NeverTheWords()
    {
        var payload = WebhookPayload.ForAlert(
            AlertKind.AccountDroppedOut, [Trigger(new string('x', 80), Check)], limits: PayloadLimits.Toast);

        Assert.True(payload.Title.Length <= PayloadLimits.Toast.Title);
        Assert.EndsWith(" is stopped at a human check", payload.Title);
    }

    // ---- The view model: when it is raised -------------------------------------------------------

    private sealed record Rig(
        MainViewModel Vm, AccountSummary Row, MainViewModelTests.FakeRobloxProcessTracker Tracker, List<AlertTrigger> Raised, string Path);

    private static async Task<Rig> RunningInGameAsync(long? robloxUserId = 12345)
    {
        var (vm, store, tracker, path) = MainViewModelTests.Build(launcher: new MainViewModelTests.RecordingSuccessLauncher());
        var row = new AccountSummary(await store.AddAsync("Alt", "", "cookie")) { RobloxUserId = robloxUserId };
        vm.Accounts.Add(row);
        await vm.LaunchAccountForPluginAsync(row, new LaunchTarget.Place(PlaceId: PetSim));
        tracker.AttachedMap[row.Id] = new TrackedProcess(9001, DateTimeOffset.UtcNow);
        tracker.RaiseAttached(new RobloxProcessEventArgs(row.Id, 9001));
        if (robloxUserId is not null)
        {
            vm.ApplyPresence(new AccountPresenceEventArgs(row.Id, UserPresenceType.InGame, PetSim, "Pet Sim 99", DateTimeOffset.UtcNow.AddMinutes(-5)));
        }
        var raised = new List<AlertTrigger>();
        vm.AlertsRaised += (_, t) => raised.AddRange(t);
        vm.IsShuttingDown = static () => false;
        return new Rig(vm, row, tracker, raised, path);
    }

    private static void Cleanup(Rig rig)
    {
        rig.Vm.StopPeriodicRefresh();
        try { if (File.Exists(rig.Path)) File.Delete(rig.Path); } catch { }
    }

    private static void Exit(Rig rig)
    {
        rig.Tracker.AttachedMap.Remove(rig.Row.Id);
        rig.Tracker.RaiseExited(new RobloxProcessEventArgs(rig.Row.Id, 9001) { OccurredAtUtc = DateTimeOffset.UtcNow });
    }

    private static void Presence(Rig rig, UserPresenceType type) =>
        rig.Vm.ApplyPresence(type == UserPresenceType.InGame
            ? new AccountPresenceEventArgs(rig.Row.Id, type, PetSim, "Pet Sim 99", DateTimeOffset.UtcNow)
            : new AccountPresenceEventArgs(rig.Row.Id, type, null, null, DateTimeOffset.UtcNow));

    private static LandingChange Now(Rig rig, LandingKind kind, int? code = null, bool afterCheck = false, bool stale = false) =>
        new(rig.Row.Id, new LandingState(kind) { AtUtc = DateTimeOffset.UtcNow, Code = code, AfterCheck = afterCheck }, stale);

    private static LandingChange Joined(Rig rig) => new(rig.Row.Id, LandingState.None, Stale: false);

    private static LandingChange ClientClosed(Rig rig) => new(rig.Row.Id, LandingState.None, Stale: false, ClientClosed: true);

    /// <summary>A watch on this test's own folder and clock, feeding the view model what it reads.</summary>
    private ClientLogWatch WatchInto(Rig rig)
    {
        var watch = new ClientLogWatch(() => _dir, _clock, (_, ct) => Task.Delay(Timeout.Infinite, ct));
        watch.Changed += (_, change) => rig.Vm.ApplyLanding(change with { AccountId = rig.Row.Id });
        return watch;
    }

    private string WriteLog(DateTimeOffset createdUtc, IEnumerable<string> lines)
    {
        var path = Path.Combine(_dir, "0.750.0.7502041_20261209T000000Z_Player_AAAAA_last.log");
        File.WriteAllLines(path, lines);
        File.SetCreationTimeUtc(path, createdUtc.UtcDateTime);
        return path;
    }

    private static long UserIdNamedIn(string[] lines) =>
        lines.Select(ClientLogSignals.Parse).First(s => s is { Kind: ClientLogSignalKind.Joined, UserId: not null })!.UserId!.Value;

    private static DateTimeOffset FirstLineTime(string[] lines)
    {
        Assert.True(ClientLogSignals.TryParseTime(lines[0], out var at));
        return at;
    }

    [Fact]
    public async Task SessionA_RaisesExactlyOneAlert_AtTheCheck_AndNothingAtItsDropOrItsExit()
    {
        var rig = await RunningInGameAsync();
        try
        {
            var lines = ClientLogSignalsTests.Fixture("a-check-mid-session-then-278.log");
            var refusal = Array.FindIndex(lines, l => l.Contains("gamejoin.roblox.com/v1/join-game", StringComparison.Ordinal));
            var start = FirstLineTime(lines);
            var account = Guid.NewGuid();

            using var watch = WatchInto(rig);
            watch.OnAttached(account, UserIdNamedIn(lines), 100, start.AddSeconds(-2));
            var path = WriteLog(start, lines[..(refusal + 5)]);

            // Read fourteen seconds after the check was drawn.
            _clock.UtcNow = new DateTimeOffset(2026, 12, 9, 23, 51, 10, TimeSpan.Zero);
            watch.Poll();

            var alert = Assert.Single(rig.Raised);
            Assert.Equal(AlertKind.AccountDroppedOut, alert.Kind);
            Assert.Equal(rig.Row.Id, alert.AccountId);
            Assert.Equal(LandingKind.CheckWaiting, alert.Reason!.Kind);
            Assert.True(alert.Reason.WindowOpen);
            Assert.Equal("Pet Sim 99", alert.GameName);
            Assert.Equal(new DateTimeOffset(2026, 12, 9, 23, 50, 56, 45, TimeSpan.Zero), alert.OccurredAtUtc);
            var payload = WebhookPayload.ForAlert(AlertKind.AccountDroppedOut, [alert]);
            Assert.Contains("Clear it in the Roblox app on your phone.", payload.Body);

            // The 278, five minutes on, then presence reading out of a game with the window still open.
            File.AppendAllLines(path, lines[(refusal + 5)..]);
            _clock.UtcNow = new DateTimeOffset(2026, 12, 9, 23, 56, 0, TimeSpan.Zero);
            watch.Poll();
            Assert.Equal(LandingKind.Dropped, watch.StateFor(account).Kind);
            Presence(rig, UserPresenceType.OnlineWebsite);
            Assert.Single(rig.Raised);

            // The window is closed three hours later. Presence went back to a game in between (a phone).
            Presence(rig, UserPresenceType.InGame);
            watch.OnExited(account, 100);
            await watch.LastExitRead!.WaitAsync(Limit);
            Exit(rig);
            Presence(rig, UserPresenceType.Offline);

            Assert.Single(rig.Raised);
        }
        finally { Cleanup(rig); }
    }

    [Fact]
    public async Task SessionC_RaisesNothingUntilPresenceReadsOutOfAGame_ThenOne_WithItsReason()
    {
        var rig = await RunningInGameAsync();
        try
        {
            var lines = ClientLogSignalsTests.Fixture("c-lost-connection-no-check.log");
            var lost = Array.FindIndex(lines, l => l.Contains("Lost connection to the game server", StringComparison.Ordinal));
            Assert.True(lost > 0, "the fixture is not shaped the way this test reads it.");
            var start = FirstLineTime(lines);
            var account = Guid.NewGuid();

            using var watch = WatchInto(rig);
            watch.OnAttached(account, UserIdNamedIn(lines), 100, start.AddSeconds(-2));
            WriteLog(start, lines[..(lost + 1)]);

            _clock.UtcNow = new DateTimeOffset(2026, 12, 9, 20, 50, 30, TimeSpan.Zero);
            watch.Poll();
            Assert.Equal(LandingKind.ConnectionLost, watch.StateFor(account).Kind);
            Assert.Empty(rig.Raised);

            // Presence still reads the game it was in. Nothing yet: a client can reconnect.
            Presence(rig, UserPresenceType.InGame);
            Presence(rig, UserPresenceType.InGame);
            Assert.Empty(rig.Raised);

            Presence(rig, UserPresenceType.OnlineWebsite);

            var alert = Assert.Single(rig.Raised);
            Assert.Equal(new DropReason(LandingKind.ConnectionLost, WindowOpen: true), alert.Reason);
            Assert.Equal("Pet Sim 99", alert.GameName);
            Assert.Equal(
                "• Alt — Pet Sim 99 · Roblox lost the connection to the game server. The window is still open.",
                WebhookPayload.ForAlert(AlertKind.AccountDroppedOut, [alert]).Body);

            // More reads, then the window closes: the same news is not sent again.
            Presence(rig, UserPresenceType.OnlineWebsite);
            Exit(rig);
            Presence(rig, UserPresenceType.Offline);
            Assert.Single(rig.Raised);
        }
        finally { Cleanup(rig); }
    }

    [Fact]
    public async Task ACheckAlreadyOldWhenItIsRead_RaisesNothing()
    {
        var rig = await RunningInGameAsync();
        try
        {
            var lines = ClientLogSignalsTests.Fixture("a-check-mid-session-then-278.log");
            var refusal = Array.FindIndex(lines, l => l.Contains("gamejoin.roblox.com/v1/join-game", StringComparison.Ordinal));
            var start = FirstLineTime(lines);
            var account = Guid.NewGuid();

            using var watch = WatchInto(rig);
            watch.OnAttached(account, UserIdNamedIn(lines), 100, start.AddSeconds(-2));
            WriteLog(start, lines[..(refusal + 5)]);

            // A log being caught up: the check was drawn at 23:50:56 and is read at 23:55.
            _clock.UtcNow = new DateTimeOffset(2026, 12, 9, 23, 55, 0, TimeSpan.Zero);
            watch.Poll();

            Assert.Equal(LandingKind.CheckWaiting, watch.StateFor(account).Kind);
            Assert.Empty(rig.Raised);

            // And nothing was marked as said, so the ordinary close alert still goes out.
            Presence(rig, UserPresenceType.InGame);
            Exit(rig);
            Presence(rig, UserPresenceType.Offline);
            Assert.Null(Assert.Single(rig.Raised).Reason);
        }
        finally { Cleanup(rig); }
    }

    [Fact]
    public async Task ARefusedJoinWithNoCheckDrawn_RaisesNothing()
    {
        var rig = await RunningInGameAsync();
        try
        {
            rig.Vm.ApplyLanding(Now(rig, LandingKind.JoinRefused));
            Presence(rig, UserPresenceType.OnlineWebsite);

            Assert.Empty(rig.Raised);
        }
        finally { Cleanup(rig); }
    }

    [Fact]
    public async Task AJoin_EndsTheSilence_TheNextCheckIsNewNews_AndALaterCloseStillAlerts()
    {
        var rig = await RunningInGameAsync();
        try
        {
            rig.Vm.ApplyLanding(Now(rig, LandingKind.CheckWaiting));
            rig.Vm.ApplyLanding(Joined(rig));
            rig.Vm.ApplyLanding(Now(rig, LandingKind.CheckWaiting));
            Assert.Equal(2, rig.Raised.Count);

            // Cleared on the phone, played on, and then the client went down hours later.
            rig.Vm.ApplyLanding(Joined(rig));
            Presence(rig, UserPresenceType.InGame);
            Exit(rig);
            Presence(rig, UserPresenceType.Offline);

            Assert.Equal(3, rig.Raised.Count);
            Assert.Null(rig.Raised[2].Reason);
        }
        finally { Cleanup(rig); }
    }

    [Fact]
    public async Task TheClientClosing_DoesNotCountAsAJoin_SoTheCloseAlertIsStillSwallowed()
    {
        var rig = await RunningInGameAsync();
        try
        {
            rig.Vm.ApplyLanding(Now(rig, LandingKind.ConnectionLost));
            Presence(rig, UserPresenceType.OnlineWebsite);
            Assert.Single(rig.Raised);

            // Presence flips back (a phone), the client exits, and the watch reports the exit.
            Presence(rig, UserPresenceType.InGame);
            Exit(rig);
            rig.Vm.ApplyLanding(ClientClosed(rig));
            Presence(rig, UserPresenceType.Offline);

            Assert.Single(rig.Raised);
        }
        finally { Cleanup(rig); }
    }

    [Fact]
    public async Task ADropPresenceNeverConfirmedBeforeTheWindowClosed_RidesTheCloseAlert_WithTheWindowShut()
    {
        var rig = await RunningInGameAsync();
        try
        {
            rig.Vm.ApplyLanding(Now(rig, LandingKind.Dropped, code: 277));
            Presence(rig, UserPresenceType.InGame);
            Assert.Empty(rig.Raised);

            Exit(rig);
            Presence(rig, UserPresenceType.Offline);

            var alert = Assert.Single(rig.Raised);
            Assert.Equal(new DropReason(LandingKind.Dropped, 277), alert.Reason);
            Assert.Equal(
                "• Alt — Pet Sim 99 · Roblox disconnected it (code 277).",
                WebhookPayload.ForAlert(AlertKind.AccountDroppedOut, [alert]).Body);
        }
        finally { Cleanup(rig); }
    }

    [Fact]
    public async Task ADropPresenceAlreadyAgreesWith_IsRaisedAtOnce()
    {
        var rig = await RunningInGameAsync();
        try
        {
            var droppedAt = DateTimeOffset.UtcNow.AddSeconds(-20);
            Presence(rig, UserPresenceType.OnlineWebsite); // read after the drop, before the log was
            Assert.Empty(rig.Raised);

            rig.Vm.ApplyLanding(new LandingChange(rig.Row.Id, new LandingState(LandingKind.Dropped) { AtUtc = droppedAt, Code = 277 }, Stale: false));

            Assert.Equal(new DropReason(LandingKind.Dropped, 277, WindowOpen: true), Assert.Single(rig.Raised).Reason);
        }
        finally { Cleanup(rig); }
    }

    [Fact]
    public async Task AnAccountPresenceCannotSee_HasNothingToWaitFor()
    {
        var rig = await RunningInGameAsync(robloxUserId: null);
        try
        {
            rig.Vm.ApplyLanding(Now(rig, LandingKind.ConnectionLost));

            Assert.Equal(LandingKind.ConnectionLost, Assert.Single(rig.Raised).Reason!.Kind);
        }
        finally { Cleanup(rig); }
    }

    [Fact]
    public async Task ANewClient_IsANewSession_ForWhatWasSaidAndWhatWasWaiting()
    {
        var rig = await RunningInGameAsync();
        try
        {
            rig.Vm.ApplyLanding(Now(rig, LandingKind.CheckWaiting));
            rig.Tracker.RaiseAttached(new RobloxProcessEventArgs(rig.Row.Id, 9002));
            rig.Vm.ApplyLanding(Now(rig, LandingKind.CheckWaiting));

            Assert.Equal(2, rig.Raised.Count);
        }
        finally { Cleanup(rig); }
    }

    [Fact]
    public async Task AStopTheUserAskedFor_AndAnAppOnItsWayOut_RaiseNothing()
    {
        var rig = await RunningInGameAsync();
        try
        {
            rig.Vm.ExpectClose(rig.Row.Id);
            rig.Vm.ApplyLanding(Now(rig, LandingKind.CheckWaiting));
            Assert.Empty(rig.Raised);

            rig.Vm.IsShuttingDown = static () => true;
            rig.Vm.ApplyLanding(Now(rig, LandingKind.ConnectionLost));
            Presence(rig, UserPresenceType.OnlineWebsite);
            Assert.Empty(rig.Raised);
        }
        finally { Cleanup(rig); }
    }

    [Fact]
    public async Task AMutedAccount_RaisesNoAlertAtACheck_AndTheSameAccountUnmutedDoes()
    {
        var (vm, row, configStore) = DiscordTestHarness.VmWithConfigStore();
        try
        {
            var raised = new List<AlertTrigger>();
            vm.AlertsRaised += (_, t) => raised.AddRange(t);
            vm.IsShuttingDown = static () => false;
            vm.ApplyLanding(new LandingChange(row.Id, new LandingState(LandingKind.CheckWaiting) { AtUtc = DateTimeOffset.UtcNow }, Stale: false));
            var trigger = Assert.Single(raised);

            var unmuted = (await configStore.LoadAsync()) with { DroppedOutDestination = AlertDestination.Local };
            Assert.Single(AlertRouter.Route([trigger], unmuted, new Dictionary<AlertCooldownKey, DateTimeOffset>(), DateTimeOffset.UtcNow));

            await vm.SetAlertsMutedAsync(row, muted: true);
            var muted = (await configStore.LoadAsync()) with { DroppedOutDestination = AlertDestination.Local };
            Assert.Empty(AlertRouter.Route([trigger], muted, new Dictionary<AlertCooldownKey, DateTimeOffset>(), DateTimeOffset.UtcNow));
        }
        finally { vm.StopPeriodicRefresh(); }
    }

    [Fact]
    public void TheAlertPath_IsWiredToTheWatch_AndNoLaunchWaitsOnIt()
    {
        var source = File.ReadAllText(Path.Combine(RepoRoot(), "src", "ROROROblox.App", "ViewModels", "MainViewModel.cs"));

        Assert.Contains("ClientLogs.Changed += (_, change) => _ui.Invoke(() => ApplyLanding(change));", source);
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "ROROROblox.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("ROROROblox.slnx not found above the test output.");
    }
}
