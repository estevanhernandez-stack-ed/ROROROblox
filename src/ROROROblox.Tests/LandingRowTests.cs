using System.IO;
using ROROROblox.App.ViewModels;
using ROROROblox.Core;
using ROROROblox.Core.Diagnostics;

namespace ROROROblox.Tests;

/// <summary>
/// Roadmap Now 1, items 5 and 8: the row says what Roblox's client log said happened, the Human check
/// badge joins the health ladder, the row offers the follow mark and never sets it without a click,
/// and the session's History row keeps the reason. Every expected string is written out, so a wording
/// change is a decision and not a side effect.
/// </summary>
public class LandingRowTests
{
    private const string CheckLine = "Stopped at a human check";
    private const string ClearIt = "Clear it in the Roblox app on your phone.";
    private const string Unanswered = "The human check went unanswered.";
    private const string StillOpen = "The window is still open.";
    private const string Dropped278 = "Roblox disconnected this client (278).";

    private static readonly LandingState Check = new(LandingKind.CheckWaiting);
    private static readonly LandingState DropAfterCheck = new(LandingKind.Dropped) { Code = 278, AfterCheck = true };
    private static readonly LandingState Refused = new(LandingKind.JoinRefused);
    private static readonly LandingState Lost = new(LandingKind.ConnectionLost);
    private static readonly LandingState Drop277 = new(LandingKind.Dropped) { Code = 277 };

    private static AccountSummary Row(bool marked = false, bool main = false) =>
        new(new Account(Guid.NewGuid(), "AltFake", "", DateTimeOffset.UnixEpoch, null, IsMain: main) { JoinViaFriend = marked });

    private static AccountSummary With(LandingState state, bool running = true, bool marked = false, bool main = false)
    {
        var row = Row(marked, main);
        row.IsRunning = running;
        row.Landing = state;
        return row;
    }

    // ---- The status line --------------------------------------------------------------------------

    [Fact]
    public void TheStatusLine_SaysWhatHappened_ForEachState()
    {
        Assert.Equal(CheckLine, With(Check).SecondaryStatusText);
        Assert.Equal("Disconnected by Roblox (278)", With(DropAfterCheck).SecondaryStatusText);
        Assert.Equal("Roblox refused this join", With(Refused).SecondaryStatusText);
        Assert.Equal("Lost connection to the game", With(Lost).SecondaryStatusText);
        Assert.Equal("Disconnected by Roblox (277)", With(Drop277).SecondaryStatusText);
    }

    [Fact]
    public void TheStatusLine_IsTheSame_WhetherOrNotTheWindowIsOpen()
    {
        // It is a short label (about 55 px at 900 with several accounts). The window is the facts line's to mention.
        foreach (var state in new[] { Check, DropAfterCheck, Refused, Lost, Drop277 })
        {
            Assert.Equal(With(state).SecondaryStatusText, With(state, running: false).SecondaryStatusText);
            Assert.DoesNotContain(StillOpen, With(state).SecondaryStatusText);
        }
    }

    [Fact]
    public void TheWindowIsOnlyCalledOpen_WhileItIs()
    {
        const string lost = "Roblox lost the connection to the game server.";
        const string dropped = "Roblox disconnected this client (277).";
        Assert.Equal(lost + " " + StillOpen, With(Lost).LandingDetailText);
        Assert.Equal(dropped + " " + StillOpen, With(Drop277).LandingDetailText);
        Assert.True(With(Drop277).ShowLandingDetail);
        Assert.True(With(Drop277).HasFactsLine); // the sentence opens the facts line with no badge

        Assert.Equal(lost, With(Lost, running: false).LandingDetailText);
        Assert.Equal(dropped, With(Drop277, running: false).LandingDetailText);

        // Nothing on record says what a refused join's window does, so nothing is said about it.
        const string refused = "Roblox refused this client's attempt to join a game.";
        Assert.Equal(refused, With(Refused).LandingDetailText);
        Assert.Equal(refused, With(Refused, running: false).LandingDetailText);

        var row = With(Drop277);
        var raised = new List<string?>();
        row.PropertyChanged += (_, e) => raised.Add(e.PropertyName);
        row.IsRunning = false;
        Assert.Contains(nameof(AccountSummary.LandingDetailText), raised);
        Assert.Contains(nameof(AccountSummary.ShowLandingDetail), raised);
        Assert.Contains(nameof(AccountSummary.HasFactsLine), raised);
        Assert.Equal(dropped, row.LandingDetailText);
    }

    [Fact]
    public void ACode_PrintsAsRobloxsOwnNumber_AndNothingElse()
    {
        // No code is given a meaning: 278 after a check and 17 after nothing read the same on this line.
        var row = With(new LandingState(LandingKind.Dropped) { Code = 17 }, running: false);
        Assert.Equal("Disconnected by Roblox (17)", row.SecondaryStatusText);
        Assert.Equal(AccountHealth.Ok, row.Health);
    }

    [Fact]
    public void ACheck_OutranksInAGame_OnTheLine()
    {
        // The case the feature exists for: presence says in a game for hours while the client sits at
        // a puzzle.
        var row = With(Check);
        row.PresenceState = UserPresenceType.InGame;
        row.CurrentGameName = "Pet Sim 99";

        Assert.Equal(CheckLine, row.SecondaryStatusText);
        Assert.Equal("check", row.StatusDot);
    }

    [Fact]
    public void TheSignInStates_StillOutrankTheLog()
    {
        var expired = With(Check);
        expired.SessionExpired = true;
        Assert.Equal("Session expired", expired.SecondaryStatusText);
        Assert.Equal("yellow", expired.StatusDot);

        var verify = With(Check);
        verify.SessionNeedsVerification = true;
        Assert.StartsWith("Needs verification", verify.SecondaryStatusText);
        Assert.Equal("verify", verify.StatusDot);

        var limited = With(Check);
        limited.SessionLimited = true;
        Assert.DoesNotContain("human check", limited.SecondaryStatusText);
        Assert.Equal("magenta", limited.StatusDot);
    }

    [Fact]
    public void WithNothingFromTheLog_TheRowReadsAsItAlwaysDid()
    {
        var row = Row();
        Assert.Equal("Ready", row.SecondaryStatusText);
        Assert.Equal("grey", row.StatusDot);
        Assert.Equal(AccountHealth.Ok, row.Health);
        Assert.False(row.ShowHealthBadge);
        Assert.False(row.ShowLandingDetail);
        Assert.False(row.ShowFollowOffer);
        Assert.False(row.HasFactsLine);
        Assert.Equal(row.SecondaryStatusText, row.CompactStatusText);
        Assert.False(row.CompactStatusIsHumanCheck);

        row.Landing = Check;
        row.Landing = LandingState.None; // joined
        Assert.Equal("Ready", row.SecondaryStatusText);
        Assert.Equal("grey", row.StatusDot);
        Assert.False(row.HasFactsLine);
    }

    // ---- The dot ----------------------------------------------------------------------------------

    [Fact]
    public void TheDot_IsTheCheckColour_ForAllFiveStates_RunningOrNot()
    {
        foreach (var state in new[] { Check, DropAfterCheck, Refused, Lost, Drop277 })
        {
            Assert.Equal("check", With(state).StatusDot);
            Assert.Equal("check", With(state, running: false).StatusDot);
        }
    }

    // ---- The badge --------------------------------------------------------------------------------

    [Fact]
    public void ACheckOnScreen_AndADisconnectAfterOne_SetTheHumanCheckBadge()
    {
        foreach (var state in new[] { Check, DropAfterCheck })
        {
            var row = With(state);
            Assert.Equal(AccountHealth.HumanCheck, row.Health);
            Assert.True(row.ShowHealthBadge);
            Assert.True(row.HasFactsLine);
            Assert.Equal("check", row.HealthKind);
            Assert.Equal("⛨ Human check", row.HealthBadgeText);
            Assert.Equal("Human check, How to clear it", row.HealthBadgeName);
        }
    }

    [Fact]
    public void ARefusedJoin_ALostConnection_AndAPlainDisconnect_HaveNoBadge()
    {
        // The log named no check for these, so the row does not claim one. A refused join still holds
        // automatic launches (CheckPendingHoldTests); it has a status line and no badge.
        foreach (var state in new[] { Refused, Lost, Drop277 })
        {
            var row = With(state);
            Assert.Equal(AccountHealth.Ok, row.Health);
            Assert.False(row.ShowHealthBadge);
            Assert.DoesNotContain("human check", row.LandingDetailText, StringComparison.OrdinalIgnoreCase);
            Assert.False(row.ShowFollowOffer);
            Assert.Equal(row.SecondaryStatusText, row.CompactStatusText);
        }
    }

    [Fact]
    public void TheLadder_PutsHumanCheck_UnderNeedsVerification_AndOverLimited()
    {
        var row = With(Check, marked: true);
        Assert.Equal(AccountHealth.HumanCheck, row.Health);

        row.SessionLimited = true;
        Assert.Equal(AccountHealth.HumanCheck, row.Health);

        row.SessionNeedsVerification = true;
        Assert.Equal(AccountHealth.NeedsVerification, row.Health);

        row.SessionExpired = true;
        Assert.Equal(AccountHealth.Expired, row.Health);

        row.SessionExpired = false;
        row.SessionNeedsVerification = false;
        row.Landing = LandingState.None;
        Assert.Equal(AccountHealth.Limited, row.Health);
    }

    [Fact]
    public void TheBadgeOpensTheHelpPage_AndLaunchesNothing()
    {
        Assert.Equal(MainViewModel.HealthAction.OpenHumanCheckHelp, MainViewModel.HealthActionFor(AccountHealth.HumanCheck));
        Assert.Equal(
            "https://github.com/estevanhernandez-stack-ed/ROROROblox/blob/main/docs/support/roblox-human-check.md",
            MainViewModel.HumanCheckHelpUrl);
    }

    [Fact]
    public void TheHelpPageTheBadgeOpens_IsInTheRepository()
    {
        var dir = AppContext.BaseDirectory;
        while (dir is not null && !Directory.GetFiles(dir, "ROROROblox.slnx").Any())
        {
            dir = Path.GetDirectoryName(dir);
        }
        Assert.NotNull(dir);

        const string marker = "/blob/main/";
        var relative = MainViewModel.HumanCheckHelpUrl[(MainViewModel.HumanCheckHelpUrl.IndexOf(marker, StringComparison.Ordinal) + marker.Length)..];
        Assert.True(File.Exists(Path.Combine(dir!, relative.Replace('/', Path.DirectorySeparatorChar))),
            $"The Human check badge opens {relative}, which is not in the tree.");
    }

    private sealed class RecordingShellOpener : IShellOpener
    {
        public readonly List<string> Opened = [];
        public void Open(string path) => Opened.Add(path);
    }

    [Fact]
    public async Task ClickingTheBadge_OpensThatPage_AndTheLauncherIsNotCalled()
    {
        var launcher = new MainViewModelTests.RecordingSuccessLauncher();
        var shell = new RecordingShellOpener();
        var (vm, store, _, path) = MainViewModelTests.Build(launcher, shellOpener: shell);
        try
        {
            var row = new AccountSummary(await store.AddAsync("AltFake", "", "cookie"));
            vm.Accounts.Add(row);
            await vm.RunHealthActionAsync(row);
            Assert.Empty(shell.Opened); // Ok: nothing

            row.Landing = Check;
            await vm.RunHealthActionAsync(row);

            Assert.Equal(MainViewModel.HumanCheckHelpUrl, Assert.Single(shell.Opened));
            Assert.Empty(launcher.Launches);
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    // ---- The sentence beside the badge ------------------------------------------------------------

    [Fact]
    public void TheFactsLine_SaysWhereACheckClears_AndThatOneWentUnanswered()
    {
        Assert.Equal(ClearIt, With(Check).LandingDetailText);
        Assert.Equal(ClearIt, With(Check, running: false).LandingDetailText);
        Assert.Equal(Dropped278 + " " + Unanswered + " " + StillOpen, With(DropAfterCheck).LandingDetailText);
        Assert.Equal(Dropped278 + " " + Unanswered, With(DropAfterCheck, running: false).LandingDetailText);
        Assert.True(With(Check).ShowLandingDetail);
    }

    [Fact]
    public void TheSentence_FollowsTheWindow()
    {
        var row = With(DropAfterCheck);
        var raised = new List<string?>();
        row.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

        row.IsRunning = false;

        Assert.Contains(nameof(AccountSummary.LandingDetailText), raised);
        Assert.Equal(Dropped278 + " " + Unanswered, row.LandingDetailText);
    }

    [Fact]
    public void TheSentence_NeverSitsBesideABadgeThatSaysSomethingElse()
    {
        var row = With(Check);
        row.SessionNeedsVerification = true; // that badge outranks the check's

        Assert.Equal(AccountHealth.NeedsVerification, row.Health);
        Assert.Equal(string.Empty, row.LandingDetailText);
        Assert.False(row.ShowLandingDetail);
        Assert.False(row.ShowFollowOffer);
        Assert.False(row.CompactStatusIsHumanCheck);
    }

    // ---- The compact row --------------------------------------------------------------------------

    [Fact]
    public void TheCompactRow_ShowsTheBadgesSymbolAndWord_InPlaceOfTheSentence()
    {
        var row = With(Check);
        Assert.Equal("⛨ Human check", row.CompactStatusText);
        Assert.True(row.CompactStatusIsHumanCheck);

        row.Landing = LandingState.None;
        Assert.Equal(row.SecondaryStatusText, row.CompactStatusText);
        Assert.False(row.CompactStatusIsHumanCheck);
    }

    [Fact]
    public void TheCompactText_IsRaised_WheneverTheStatusLineIs()
    {
        var row = Row();
        var raised = new List<string?>();
        row.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

        row.IsRunning = true; // a setter that knows nothing about the compact row

        Assert.Equal(
            raised.Count(n => n == nameof(AccountSummary.SecondaryStatusText)),
            raised.Count(n => n == nameof(AccountSummary.CompactStatusText)));
        Assert.Contains(nameof(AccountSummary.CompactStatusText), raised);
    }

    [Fact]
    public void ThePlayAsPicker_ShowsTheShortBadgeText_LikeEveryOtherHealthState() =>
        Assert.Equal("⛨ Human check", With(Check).PlayAsStatusText);

    // ---- What the row raises ----------------------------------------------------------------------

    [Fact]
    public void SettingTheState_RaisesEverythingThatReadsIt()
    {
        var row = Row();
        var raised = new List<string?>();
        row.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

        row.Landing = Check;

        foreach (var name in new[]
                 {
                     nameof(AccountSummary.StatusDot), nameof(AccountSummary.SecondaryStatusText),
                     nameof(AccountSummary.CompactStatusText), nameof(AccountSummary.CompactStatusIsHumanCheck),
                     nameof(AccountSummary.LandingDetailText), nameof(AccountSummary.ShowLandingDetail),
                     nameof(AccountSummary.ShowFollowOffer), nameof(AccountSummary.HealthKind),
                     nameof(AccountSummary.HealthBadgeText), nameof(AccountSummary.HealthBadgeName),
                     nameof(AccountSummary.ShowHealthBadge), nameof(AccountSummary.HasFactsLine),
                 })
        {
            Assert.Contains(name, raised);
        }
    }

    // ---- The offer (item 8) -----------------------------------------------------------------------

    [Fact]
    public void TheOffer_ShowsUnderAHumanCheck_ForAnUnmarkedAlt_Only()
    {
        Assert.True(With(Check).ShowFollowOffer);
        Assert.True(With(DropAfterCheck, running: false).ShowFollowOffer);

        Assert.False(With(Check, marked: true).ShowFollowOffer);  // already has the mark
        Assert.False(With(Check, main: true).ShowFollowOffer);    // the main has nobody to follow
        Assert.False(With(Refused).ShowFollowOffer);              // no check was named
        Assert.False(Row().ShowFollowOffer);
    }

    [Fact]
    public void TheOffer_GoesWhenTheMarkIsSet_WhenTheAccountBecomesTheMain_AndWhenItJoins()
    {
        var row = With(Check);
        var raised = new List<string?>();
        row.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

        row.JoinViaFriend = true;
        Assert.False(row.ShowFollowOffer);
        Assert.Contains(nameof(AccountSummary.ShowFollowOffer), raised);
        Assert.True(row.ShowFollowMarkBadge); // the follow badge takes its place, and is how it is unset

        row.JoinViaFriend = false;
        Assert.True(row.ShowFollowOffer);

        raised.Clear();
        row.IsMain = true;
        Assert.False(row.ShowFollowOffer);
        Assert.Contains(nameof(AccountSummary.ShowFollowOffer), raised);

        row.IsMain = false;
        row.Landing = LandingState.None;
        Assert.False(row.ShowFollowOffer);
    }

    [Fact]
    public async Task NothingSetsTheMark_WithoutTheClick_AndTheClickSetsAndSavesIt()
    {
        var (vm, store, _, path) = MainViewModelTests.Build();
        try
        {
            await store.AddAsync("MainFake", "", "m"); // the first saved account is the main, which is never offered the mark
            var row = new AccountSummary(await store.AddAsync("AltFake", "", "cookie"));
            vm.Accounts.Add(row);

            // The app names the check in every way it can: live, stale, then the disconnect after it.
            vm.ApplyLanding(new LandingChange(row.Id, Check, Stale: false));
            vm.ApplyLanding(new LandingChange(row.Id, Check, Stale: true));
            vm.ApplyLanding(new LandingChange(row.Id, DropAfterCheck, Stale: false));

            Assert.True(row.ShowFollowOffer);
            Assert.False(row.JoinViaFriend);
            Assert.False((await store.ListAsync()).Single(a => a.Id == row.Id).JoinViaFriend);

            vm.OfferFollowMarkCommand.Execute(row);
            await vm.SetFollowMarkAsync(row); // a second press, or a race with the first: still set

            Assert.True(row.JoinViaFriend);
            Assert.False(row.ShowFollowOffer);
            Assert.True((await store.ListAsync()).Single(a => a.Id == row.Id).JoinViaFriend);
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    [Fact]
    public async Task TheOffer_OnlyEverSets_ItNeverUnsetsAMark()
    {
        var (vm, store, _, path) = MainViewModelTests.Build();
        try
        {
            await store.AddAsync("MainFake", "", "m");
            var row = new AccountSummary(await store.AddAsync("AltFake", "", "cookie"));
            vm.Accounts.Add(row);
            await vm.ToggleJoinViaFriendAsync(row);
            Assert.True(row.JoinViaFriend);

            await vm.SetFollowMarkAsync(row);
            await vm.SetFollowMarkAsync(null);

            Assert.True(row.JoinViaFriend);
            Assert.True((await store.ListAsync()).Single(a => a.Id == row.Id).JoinViaFriend);
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    [Fact]
    public async Task TheOffer_OnceTaken_IsNotMadeAgain_UntilACheckThatComesAfterAJoin()
    {
        var (vm, store, _, path) = MainViewModelTests.Build();
        try
        {
            await store.AddAsync("MainFake", "", "m");
            var row = new AccountSummary(await store.AddAsync("AltFake", "", "cookie"));
            vm.Accounts.Add(row);
            vm.ApplyLanding(new LandingChange(row.Id, Check, Stale: false));
            Assert.True(row.ShowFollowOffer);

            var raised = new List<string?>();
            row.PropertyChanged += (_, e) => raised.Add(e.PropertyName);
            await vm.SetFollowMarkAsync(row);
            Assert.True(row.JoinViaFriend);
            Assert.Contains(nameof(AccountSummary.ShowFollowOffer), raised);

            // They take the mark off again. They have answered: the same run of checks does not ask twice,
            // not at the check, not at the disconnect after it, not after the client closes.
            await vm.ToggleJoinViaFriendAsync(row);
            Assert.False(row.JoinViaFriend);
            Assert.False(row.ShowFollowOffer);

            vm.ApplyLanding(new LandingChange(row.Id, DropAfterCheck, Stale: false));
            Assert.Equal(AccountHealth.HumanCheck, row.Health);
            Assert.False(row.ShowFollowOffer);

            row.IsRunning = false;
            Assert.False(row.ShowFollowOffer);

            // The account joins a game, and later meets another check: a new run, offered once more.
            vm.ApplyLanding(new LandingChange(row.Id, LandingState.None, Stale: false));
            Assert.False(row.ShowFollowOffer);
            vm.ApplyLanding(new LandingChange(row.Id, Check, Stale: false));
            Assert.True(row.ShowFollowOffer);
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    [Fact]
    public void TheOffer_IsNotSpent_ByAnythingButTheClick()
    {
        // The mark set and unset by its own toggle is not an answer to the offer.
        var row = With(Check);
        row.JoinViaFriend = true;
        row.JoinViaFriend = false;
        Assert.True(row.ShowFollowOffer);

        row.Landing = DropAfterCheck;
        Assert.True(row.ShowFollowOffer);
    }

    [Fact]
    public void SpendingTheOffer_TakesItOffTheRow_EvenIfTheMarkWasNeverSaved()
    {
        // The click spends the offer before the mark is written. If that write fails, the row still has to hear it.
        var row = With(Check);
        var raised = new List<string?>();
        row.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

        row.SpendFollowOffer();

        Assert.False(row.ShowFollowOffer);
        Assert.False(row.JoinViaFriend);
        Assert.Equal(new[] { nameof(AccountSummary.ShowFollowOffer) }, raised);

        row.SpendFollowOffer();
        Assert.Single(raised); // spent once
    }

    // ---- The History row --------------------------------------------------------------------------

    [Fact]
    public void TheKeptWord_RoundTrips_ForEveryState_AndAnUnknownWordIsNothing()
    {
        foreach (var state in new[] { Check, DropAfterCheck, Refused, Lost, Drop277 })
        {
            var (reason, code) = SessionLanding.From(state);
            Assert.NotNull(reason);
            Assert.Equal(state, SessionLanding.ToState(reason, code));
        }

        Assert.Equal((null, null), SessionLanding.From(LandingState.None));
        Assert.Null(SessionLanding.ToState(null, null));
        Assert.Null(SessionLanding.ToState("something-a-later-build-wrote", 5));
        Assert.Null(SessionLanding.ToState("", null));
    }

    [Fact]
    public void TheHistoryRow_WordsTheKeptReason_AndNeverCallsAWindowOpen()
    {
        Assert.Equal(CheckLine, LandingText.ForHistory(SessionLanding.CheckWaiting, null));
        Assert.Equal("Roblox refused this join", LandingText.ForHistory(SessionLanding.JoinRefused, null));
        // A History row has no badge, so the row itself says a check was behind this one.
        Assert.Equal("Disconnected by Roblox (278)  ·  " + Unanswered, LandingText.ForHistory(SessionLanding.DroppedAfterCheck, 278));
        Assert.Equal("Disconnected by Roblox (277)", LandingText.ForHistory(SessionLanding.Dropped, 277));
        Assert.Equal("Lost connection to the game", LandingText.ForHistory(SessionLanding.ConnectionLost, null));
        foreach (var word in new[] { SessionLanding.CheckWaiting, SessionLanding.JoinRefused, SessionLanding.DroppedAfterCheck, SessionLanding.Dropped, SessionLanding.ConnectionLost })
        {
            Assert.DoesNotContain(StillOpen, LandingText.ForHistory(word, 5));
        }

        Assert.Null(LandingText.ForHistory(null, null));
        Assert.Null(LandingText.ForHistory("something-a-later-build-wrote", 5));
    }

    private static async Task<(AccountSummary Row, LaunchSession Session)> LaunchedAsync(
        MainViewModel vm, IAccountStore store, MainViewModelTests.RecordingSessionHistoryStore history)
    {
        var row = new AccountSummary(await store.AddAsync("AltFake", "", "cookie")) { RobloxUserId = 12345 };
        vm.Accounts.Add(row);
        await vm.LaunchAccountForPluginAsync(row, new LaunchTarget.FollowFriend(777));
        return (row, Assert.Single(history.Added));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]   // an event already old when it was read raises no alert and is still what happened
    public async Task WhatTheLogSaid_IsKeptOnTheSessionsHistoryRow(bool stale)
    {
        var history = new MainViewModelTests.RecordingSessionHistoryStore();
        var (vm, store, _, path) = MainViewModelTests.Build(new MainViewModelTests.RecordingSuccessLauncher(), sessionHistory: history);
        try
        {
            var (row, session) = await LaunchedAsync(vm, store, history);

            vm.ApplyLanding(new LandingChange(row.Id, Check, stale));

            Assert.Equal((session.Id, SessionLanding.CheckWaiting, (int?)null), Assert.Single(history.Landings));
            Assert.Equal(SessionLanding.CheckWaiting, history.Added[0].LandingReason);

            vm.ApplyLanding(new LandingChange(row.Id, DropAfterCheck, stale));
            Assert.Equal(SessionLanding.DroppedAfterCheck, history.Added[0].LandingReason);
            Assert.Equal(278, history.Added[0].LandingCode);
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    [Fact]
    public async Task AJoin_ClearsTheReason_AndAClientThatOnlyClosed_LeavesIt()
    {
        var history = new MainViewModelTests.RecordingSessionHistoryStore();
        var (vm, store, _, path) = MainViewModelTests.Build(new MainViewModelTests.RecordingSuccessLauncher(), sessionHistory: history);
        try
        {
            var (row, _) = await LaunchedAsync(vm, store, history);

            vm.ApplyLanding(new LandingChange(row.Id, Check, Stale: false));
            vm.ApplyLanding(new LandingChange(row.Id, LandingState.None, Stale: false)); // the check was cleared and it joined
            Assert.Null(history.Added[0].LandingReason);

            // Later the same session is disconnected, and then its window is closed: the row keeps the
            // disconnect, because that is how the session ended.
            vm.ApplyLanding(new LandingChange(row.Id, Drop277, Stale: false));
            vm.ApplyLanding(new LandingChange(row.Id, LandingState.None, Stale: false, ClientClosed: true));

            Assert.Equal(SessionLanding.Dropped, history.Added[0].LandingReason);
            Assert.Equal(277, history.Added[0].LandingCode);
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    [Fact]
    public async Task TheReason_StillReachesTheRow_AfterTheSessionsEndIsStamped()
    {
        // The exit's last read of the client's log can be the one that names what happened, and it
        // arrives after the process exit has stamped the end.
        var history = new MainViewModelTests.RecordingSessionHistoryStore();
        var (vm, store, tracker, path) = MainViewModelTests.Build(new MainViewModelTests.RecordingSuccessLauncher(), sessionHistory: history);
        try
        {
            var (row, session) = await LaunchedAsync(vm, store, history);
            tracker.RaiseAttached(new RobloxProcessEventArgs(row.Id, 4242));
            tracker.RaiseExited(new RobloxProcessEventArgs(row.Id, 4242));
            vm.ApplyPresence(new AccountPresenceEventArgs(row.Id, UserPresenceType.Offline, null, null, DateTimeOffset.UtcNow));
            Assert.Contains(history.Ended, e => e.SessionId == session.Id); // the end is on the row already

            vm.ApplyLanding(new LandingChange(row.Id, Refused, Stale: false));

            Assert.Contains(history.Landings, l => l == (session.Id, SessionLanding.JoinRefused, (int?)null));
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    [Fact]
    public async Task AnAccountWithNoSessionThisRun_WritesNothing()
    {
        var history = new MainViewModelTests.RecordingSessionHistoryStore();
        var (vm, store, _, path) = MainViewModelTests.Build(sessionHistory: history);
        try
        {
            var row = new AccountSummary(await store.AddAsync("AltFake", "", "cookie"));
            vm.Accounts.Add(row);

            vm.ApplyLanding(new LandingChange(row.Id, Check, Stale: true));

            Assert.Empty(history.Landings);
            Assert.True(row.CheckPending); // the row still says it
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    // ---- The store --------------------------------------------------------------------------------

    private static string TempFile() => Path.Combine(Path.GetTempPath(), $"rororo-landing-history-{Guid.NewGuid():N}.json");

    private static LaunchSession Session(DateTimeOffset? ended = null, string? hint = null) => new(
        Guid.NewGuid(), Guid.NewGuid(), "AltFake", null, "Pet Sim 99", 5, false,
        new DateTimeOffset(2026, 12, 11, 1, 0, 0, TimeSpan.Zero), ended, hint);

    [Fact]
    public async Task TheStore_KeepsTheReason_AcrossAReload_AndTouchesNothingElseOnTheRow()
    {
        var file = TempFile();
        try
        {
            var ended = new DateTimeOffset(2026, 12, 11, 2, 0, 0, TimeSpan.Zero);
            var session = Session(ended);
            using (var store = new SessionHistoryStore(file))
            {
                await store.AddAsync(session);
                await store.MarkLandingAsync(session.Id, SessionLanding.DroppedAfterCheck, 278);
            }

            using var reopened = new SessionHistoryStore(file);
            var row = Assert.Single(await reopened.ListAsync());
            Assert.Equal(session with { LandingReason = SessionLanding.DroppedAfterCheck, LandingCode = 278 }, row);
            Assert.Equal(ended, row.EndedAtUtc);
            Assert.Null(row.OutcomeHint);
        }
        finally { if (File.Exists(file)) File.Delete(file); }
    }

    [Fact]
    public async Task TheStore_ClearsTheReason_DropsACodeWithNoWord_AndIgnoresASessionItDoesNotHave()
    {
        var file = TempFile();
        try
        {
            var session = Session();
            using var store = new SessionHistoryStore(file);
            await store.AddAsync(session);

            await store.MarkLandingAsync(session.Id, SessionLanding.Dropped, 277);
            await store.MarkLandingAsync(session.Id, null, null);
            Assert.Equal(session, Assert.Single(await store.ListAsync()));

            await store.MarkLandingAsync(session.Id, null, 277);
            Assert.Null(Assert.Single(await store.ListAsync()).LandingCode);

            await store.MarkLandingAsync(Guid.NewGuid(), SessionLanding.CheckWaiting, null);
            Assert.Equal(session, Assert.Single(await store.ListAsync()));
        }
        finally { if (File.Exists(file)) File.Delete(file); }
    }

    [Fact]
    public async Task TheStore_DoesNotRewriteTheFile_WhenNothingChanged()
    {
        var file = TempFile();
        try
        {
            var session = Session();
            using var store = new SessionHistoryStore(file);
            await store.AddAsync(session);
            await store.MarkLandingAsync(session.Id, SessionLanding.CheckWaiting, null);
            var stamp = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            File.SetLastWriteTimeUtc(file, stamp);

            await store.MarkLandingAsync(session.Id, SessionLanding.CheckWaiting, null); // the same check, read again
            await store.MarkLandingAsync(Guid.NewGuid(), null, null);

            Assert.Equal(stamp, File.GetLastWriteTimeUtc(file));
        }
        finally { if (File.Exists(file)) File.Delete(file); }
    }

    [Fact]
    public async Task ARowWrittenBeforeTheField_ReadsWithNoReason()
    {
        var file = TempFile();
        try
        {
            File.WriteAllText(file,
                """{"version":1,"sessions":[{"id":"11111111-1111-1111-1111-111111111111","accountId":"22222222-2222-2222-2222-222222222222","accountDisplayName":"AltFake","isPrivateServer":false,"launchedAtUtc":"2026-01-01T00:00:00+00:00"}]}""");
            using var store = new SessionHistoryStore(file);

            var row = Assert.Single(await store.ListAsync());

            Assert.Null(row.LandingReason);
            Assert.Null(row.LandingCode);
            Assert.Null(LandingText.ForHistory(row.LandingReason, row.LandingCode));
        }
        finally { if (File.Exists(file)) File.Delete(file); }
    }
}
