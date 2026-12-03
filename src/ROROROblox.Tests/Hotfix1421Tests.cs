using System.Globalization;
using ROROROblox.App.Localization;
using ROROROblox.App.Notices;
using ROROROblox.App.ViewModels;
using ROROROblox.Core;
using ROROROblox.Core.Diagnostics;
using ROROROblox.Core.Feeds;

namespace ROROROblox.Tests;

/// <summary>
/// 1.42.1. Two things seen live on 2026-12-03: a launch handed to another account's tray client ran as
/// that account, and accounts Roblox kept refusing could still be launched into a join that could only
/// fail, under a line that said to wait.
/// </summary>
public class TrayOwnerTests
{
    private static readonly Guid Papas = Guid.Parse("a2a37ba8-0000-0000-0000-000000000001");
    private static readonly Guid EstePapa = Guid.Parse("cd708455-0000-0000-0000-000000000002");

    // The morning's times, as RoRoRo's log and the process list recorded them (UTC).
    private static readonly DateTimeOffset PapasGameExit = new(2026, 12, 3, 14, 43, 30, 520, TimeSpan.Zero);
    private static readonly DateTimeOffset TrayStarted = new(2026, 12, 3, 14, 43, 30, TimeSpan.Zero);

    [Fact]
    public void TheMorningOf1203_TheTrayClientIsPapass_SoOnlyPapasMayUseIt()
    {
        ClientExit[] exits = [new(51064, Papas, PapasGameExit)];

        var owner = TrayOwner.Resolve(parentPid: 51064, TrayStarted, exits);

        Assert.Equal(Papas, owner);
        Assert.False(TrayOwner.MayAdopt(EstePapa, owner)); // the launch that hopped
        Assert.True(TrayOwner.MayAdopt(Papas, owner));
    }

    [Fact]
    public void ATrayStartedTwoSecondsBeforeItsParentsExitWasSeen_StillResolves()
    {
        // Measured the same day: tray 468 started 10:08:55, its parent's exit was logged 10:08:56.602.
        var exit = new DateTimeOffset(2026, 12, 3, 16, 8, 56, 602, TimeSpan.Zero);
        ClientExit[] exits = [new(3336, EstePapa, exit)];

        Assert.Equal(EstePapa, TrayOwner.Resolve(3336, exit.AddSeconds(-1.6), exits));
    }

    [Fact]
    public void ARecycledPid_IsNotAnOwner()
    {
        // The same pid belonged to a tracked client that exited an hour before the tray client started.
        ClientExit[] exits = [new(51064, Papas, TrayStarted.AddHours(-1))];

        Assert.Null(TrayOwner.Resolve(51064, TrayStarted, exits));
    }

    [Fact]
    public void TwoExitsOfOnePid_TheOneAtTheTraysStartWins()
    {
        ClientExit[] exits =
        [
            new(51064, EstePapa, TrayStarted.AddSeconds(-25)),
            new(51064, Papas, TrayStarted.AddMilliseconds(500)),
        ];

        Assert.Equal(Papas, TrayOwner.Resolve(51064, TrayStarted, exits));
    }

    [Theory]
    [InlineData(null, true)]   // parent unreadable
    [InlineData(51064, false)] // start time unreadable
    [InlineData(99999, true)]  // a parent RoRoRo never tracked
    public void WhatCannotBeRead_IsUnknown_AndUnknownIsNeverAdopted(int? parentPid, bool hasStart)
    {
        ClientExit[] exits = [new(51064, Papas, PapasGameExit)];

        var owner = TrayOwner.Resolve(parentPid, hasStart ? TrayStarted : null, exits);

        Assert.Null(owner);
        Assert.False(TrayOwner.MayAdopt(Papas, owner));
        Assert.False(TrayOwner.MayAdopt(EstePapa, owner));
    }

    [Fact]
    public void NoExitsAtAll_IsUnknown() => Assert.Null(TrayOwner.Resolve(51064, TrayStarted, []));

    // --- The plan carries what the owner check needs ---

    private const string TrayCmd = "\"C:\\Roblox\\Versions\\v1\\RobloxPlayerBeta.exe\" --launch-to-tray";
    private const string GameCmd = "\"C:\\Roblox\\Versions\\v1\\RobloxPlayerBeta.exe\" roblox-player:1+launchmode:play";

    [Fact]
    public void TheHandoff_CarriesTheTrayClientsParentAndStart()
    {
        RobloxProcessInfo[] players =
        [
            new(3336, false, TrayCmd, TrayStarted, ParentPid: 51064),
            new(404, true, GameCmd, TrayStarted.AddHours(-1), ParentPid: 7),
        ];

        var plan = TrayHandoff.Plan(players, _ => false, null, TrayStarted.AddMinutes(5), TrayRecord.Named(3336));

        Assert.Equal(3336, plan.HandoffPid);
        Assert.Equal(51064, plan.HandoffParentPid);
        Assert.Equal(TrayStarted, plan.HandoffStartedAt);
    }

    [Fact]
    public void NoHandoff_CarriesNoParent()
    {
        RobloxProcessInfo[] players = [new(3336, false, TrayCmd, TrayStarted, ParentPid: 51064)];

        // Nothing else runs: the tray client is ended, so there is no handoff to own.
        var plan = TrayHandoff.Plan(players, _ => false, null, TrayStarted.AddMinutes(5), TrayRecord.Named(3336));

        Assert.Null(plan.HandoffPid);
        Assert.Null(plan.HandoffParentPid);
        Assert.Null(plan.HandoffStartedAt);
    }

    [Fact]
    public void ProcessParent_ReadsThisProcesssParent_AndNeverThrowsOnAGonePid()
    {
        var parent = ProcessParent.TryRead(Environment.ProcessId);

        Assert.True(parent is > 0, "the test host has a parent process");
        Assert.NotEqual(Environment.ProcessId, parent);
        Assert.Null(ProcessParent.TryRead(int.MaxValue - 7));
    }
}

/// <summary>Refused, waited, refused again: the row says sign in again and a launch sends no join.</summary>
[Collection("MutatesUiCulture")]
public class SignInAgainTests : IDisposable
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 3, 13, 40, 0, TimeSpan.Zero);
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);

    private readonly CultureInfo _previous = TranslationSource.Instance.CurrentCulture;

    public SignInAgainTests() => TranslationSource.Instance.CurrentCulture = new CultureInfo("en");

    public void Dispose() => TranslationSource.Instance.CurrentCulture = _previous;

    private sealed class InlineUi : IUiDispatcher
    {
        public void Invoke(Action action) => action();
    }

    private sealed class CountingCapture : ICookieCapture
    {
        public int Calls;

        public Task<CookieCaptureResult> CaptureAsync()
        {
            Calls++;
            return Task.FromResult<CookieCaptureResult>(new CookieCaptureResult.Cancelled());
        }
    }

    private sealed class FakeClock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now = now;

        public override DateTimeOffset GetUtcNow() => Now;
    }

    private static void Cleanup(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch (IOException) { }
    }

    // --- The backoff says when waiting has been tried ---

    [Fact]
    public void TheBackoff_RaisesRefused_WithTheCountInARow_OnOneSignIn()
    {
        var clock = new FakeClock(T0);
        var backoff = new AccountBackoff(clock);
        var id = Guid.NewGuid();
        var seen = new List<(Guid, int)>();
        backoff.Refused += (a, n) => seen.Add((a, n));

        backoff.RecordRefusal(id, cookieGeneration: 1, 403, "presence");
        clock.Now = T0 + AccountBackoff.FirstPause;
        backoff.RecordRefusal(id, cookieGeneration: 1, 403, "the account facts check");

        Assert.Equal([(id, 1), (id, 2)], seen);
        Assert.Equal(2, AccountBackoff.RefusedAfterWaiting);
    }

    [Fact]
    public void ANewSignIn_StartsTheCountAgain()
    {
        var backoff = new AccountBackoff(new FakeClock(T0));
        var id = Guid.NewGuid();
        var seen = new List<int>();
        backoff.Refused += (_, n) => seen.Add(n);

        backoff.RecordRefusal(id, cookieGeneration: 1, 403, "presence");
        backoff.RecordRefusal(id, cookieGeneration: 2, 403, "presence"); // re-login replaced the cookie

        Assert.Equal([1, 1], seen);
    }

    [Fact]
    public void AnAnswer_StartsTheCountAgain()
    {
        var backoff = new AccountBackoff(new FakeClock(T0));
        var id = Guid.NewGuid();
        var seen = new List<int>();
        backoff.Refused += (_, n) => seen.Add(n);

        backoff.RecordRefusal(id, 1, 403, "presence");
        backoff.RecordSuccess(id);
        backoff.RecordRefusal(id, 1, 403, "presence");

        Assert.Equal([1, 1], seen);
    }

    [Fact]
    public void ASubscriberThatThrows_DoesNotBreakTheBackoff()
    {
        var backoff = new AccountBackoff(new FakeClock(T0));
        var id = Guid.NewGuid();
        backoff.Refused += (_, _) => throw new InvalidOperationException("boom");

        backoff.RecordRefusal(id, 1, 403, "presence");

        Assert.True(backoff.IsPaused(id, 1));
    }

    // --- The row ---

    [Fact]
    public async Task ARefusedRow_SaysSignInAgain_OnTheBadgeAndTheLine()
    {
        var (vm, store, _, path) = MainViewModelTests.Build(uiDispatcher: new InlineUi());
        try
        {
            var row = new AccountSummary(await store.AddAsync("Alt", "", "c")) { RobloxUserId = 2 };
            vm.Accounts.Add(row);

            vm.ApplySessionLimited(row.Id);
            Assert.Equal("Limited by Roblox", row.HealthWord);
            Assert.Equal("Limited by Roblox — re-capture or wait", row.SecondaryStatusText);

            vm.ApplySessionRefused(row.Id);

            Assert.True(row.SessionRefused);
            Assert.True(row.SessionLimited);            // same colour, same gates as Limited
            Assert.Equal("limited", row.HealthKind);
            Assert.Equal("Sign in again", row.HealthWord);
            Assert.Equal("Roblox is refusing this account — sign in again", row.SecondaryStatusText);
            Assert.Equal("Sign in again, Re-authenticate", row.HealthBadgeName);
            Assert.True(row.ShowHealthBadge);
        }
        finally { Cleanup(path); }
    }

    [Fact]
    public async Task TheSecondRefusalInARow_FlipsTheRow_TheFirstDoesNot()
    {
        var (vm, store, _, path) = MainViewModelTests.Build(uiDispatcher: new InlineUi());
        try
        {
            var clock = new FakeClock(T0);
            var backoff = new AccountBackoff(clock);
            vm.AccountBackoff = backoff;
            var row = new AccountSummary(await store.AddAsync("Alt", "", "c")) { RobloxUserId = 2 };
            vm.Accounts.Add(row);

            backoff.RecordRefusal(row.Id, 1, 403, "presence");
            Assert.False(row.SessionRefused);

            clock.Now = T0 + AccountBackoff.FirstPause;
            backoff.RecordRefusal(row.Id, 1, 403, "presence");

            Assert.True(row.SessionRefused);
            Assert.True(row.SessionLimited);
        }
        finally { Cleanup(path); }
    }

    [Fact]
    public async Task AnExpiredRow_StaysExpired()
    {
        var (vm, store, _, path) = MainViewModelTests.Build(uiDispatcher: new InlineUi());
        try
        {
            var row = new AccountSummary(await store.AddAsync("Alt", "", "c")) { RobloxUserId = 2, SessionExpired = true };
            vm.Accounts.Add(row);

            vm.ApplySessionRefused(row.Id);

            Assert.False(row.SessionRefused);
            Assert.Equal("Session expired", row.HealthWord);
        }
        finally { Cleanup(path); }
    }

    [Fact]
    public async Task APresenceAnswer_ClearsIt()
    {
        var (vm, store, _, path) = MainViewModelTests.Build(uiDispatcher: new InlineUi());
        try
        {
            var row = new AccountSummary(await store.AddAsync("Alt", "", "c")) { RobloxUserId = 2 };
            vm.Accounts.Add(row);
            vm.ApplySessionRefused(row.Id);

            vm.ApplyPresence(new AccountPresenceEventArgs(row.Id, UserPresenceType.OnlineWebsite, null, null, T0));

            Assert.False(row.SessionRefused);
            Assert.False(row.SessionLimited);
        }
        finally { Cleanup(path); }
    }

    // --- A launch sends no join ---

    [Fact]
    public async Task TheRowsLaunch_OpensTheSignIn_AndSendsNoJoin()
    {
        var launcher = new MainViewModelTests.RecordingSuccessLauncher();
        var capture = new CountingCapture();
        var (vm, store, _, path) = MainViewModelTests.Build(launcher, cookieCapture: capture, uiDispatcher: new InlineUi());
        try
        {
            var row = new AccountSummary(await store.AddAsync("Alt", "", "c")) { RobloxUserId = 2 };
            vm.Accounts.Add(row);
            vm.ApplySessionRefused(row.Id);

            vm.LaunchAccountCommand.Execute(row);

            Assert.Equal(1, capture.Calls);
            Assert.Empty(launcher.Launches);
        }
        finally { Cleanup(path); }
    }

    [Fact]
    public async Task AHealthyRowsLaunch_StillLaunches()
    {
        var launcher = new MainViewModelTests.RecordingSuccessLauncher();
        var capture = new CountingCapture();
        var (vm, store, _, path) = MainViewModelTests.Build(launcher, cookieCapture: capture, uiDispatcher: new InlineUi());
        try
        {
            var row = new AccountSummary(await store.AddAsync("Alt", "", "c")) { RobloxUserId = 2 };
            vm.Accounts.Add(row);

            await vm.LaunchAccountForPluginAsync(row, new LaunchTarget.Place(5)).WaitAsync(Limit);

            Assert.Equal(0, capture.Calls);
            Assert.Single(launcher.Launches);
        }
        finally { Cleanup(path); }
    }

    [Fact]
    public async Task EveryOtherLaunchPath_SendsNoJoinEither()
    {
        var launcher = new MainViewModelTests.RecordingSuccessLauncher();
        var (vm, store, _, path) = MainViewModelTests.Build(launcher, uiDispatcher: new InlineUi());
        try
        {
            var row = new AccountSummary(await store.AddAsync("Alt", "", "c")) { RobloxUserId = 2 };
            vm.Accounts.Add(row);
            vm.ApplySessionRefused(row.Id);

            await vm.LaunchAccountForPluginAsync(row, new LaunchTarget.Place(5)).WaitAsync(Limit);

            Assert.Empty(launcher.Launches);
            Assert.False(row.IsLaunching);
        }
        finally { Cleanup(path); }
    }

    [Fact]
    public async Task ALaunchThatStarts_ClearsIt()
    {
        var launcher = new MainViewModelTests.RecordingSuccessLauncher();
        var (vm, store, _, path) = MainViewModelTests.Build(launcher, uiDispatcher: new InlineUi());
        try
        {
            var row = new AccountSummary(await store.AddAsync("Alt", "", "c")) { RobloxUserId = 2 };
            vm.Accounts.Add(row);
            vm.ApplySessionLimited(row.Id); // limited alone still launches: Roblox may answer the ticket

            await vm.LaunchAccountForPluginAsync(row, new LaunchTarget.Place(5)).WaitAsync(Limit);

            Assert.Single(launcher.Launches);
            Assert.False(row.SessionRefused);
        }
        finally { Cleanup(path); }
    }

    // --- The Roblox line ---

    private static RobloxLineInputs Quiet() => new(
        ContestedText: "",
        Status: RobloxStatusReading.None,
        KnownIssueText: "",
        DriftText: "",
        Update: RobloxUpdateState.Unknown,
        HoldBannerShowing: false,
        HasMultipleAccounts: true,
        Compact: false);

    [Fact]
    public void AHeldLaunch_NamesTheOwner_AndTheCureThatKeepsWindowsOpen()
    {
        var state = RobloxNoticeResolver.Resolve(Quiet() with { HandoffRefused = true, HandoffRefusedOwner = "PapasFake" });

        Assert.Equal(RobloxNoticeKind.HandoffRefused, state.Top!.Kind);
        Assert.Equal(RobloxNoticeTone.Warning, state.Top.Tone);
        Assert.False(state.Top.WithLink);
        Assert.Equal(
            "That launch was held: Roblox would have opened it as PapasFake. Launch PapasFake first, or close every Roblox window.",
            state.Top.Text);
        Assert.Empty(state.More);
    }

    [Fact]
    public void AHeldLaunch_WithNoKnownOwner_SaysToCloseEveryWindow()
    {
        var state = RobloxNoticeResolver.Resolve(Quiet() with { HandoffRefused = true });

        Assert.Equal(
            "That launch was held: Roblox would have opened it as a different user. Close every Roblox window, then launch again.",
            state.Top!.Text);
    }

    [Fact]
    public void AStaleHandoff_StillComesFirst()
    {
        var state = RobloxNoticeResolver.Resolve(Quiet() with { StaleHandoff = true, HandoffRefused = true });

        Assert.Equal(RobloxNoticeKind.StaleHandoff, state.Top!.Kind);
        Assert.Equal(RobloxNoticeKind.HandoffRefused, Assert.Single(state.More).Kind);
    }
}
