using System.Globalization;
using ROROROblox.App.Localization;
using ROROROblox.App.Notices;
using ROROROblox.App.ViewModels;
using ROROROblox.Core;
using ROROROblox.Core.Compat;
using ROROROblox.Core.Diagnostics;

namespace ROROROblox.Tests;

/// <summary>
/// The drift sentence on the Roblox line, and what clears it: a client RoRoRo launched joining a game on
/// that version.
/// </summary>
[Collection("MutatesUiCulture")]
public class CompatDriftLineTests : IDisposable
{
    private static readonly Version Installed = new(0, 751, 0, 7511608);
    private const string Sentence = "Roblox updated to 0.751. RoRoRo hasn't run this version yet.";

    private static readonly CompatCheckResult Drifted = new(
        HasDrift: true,
        Drift: new CompatDrift(CompatDriftDirection.UpdatedTo, "0.751.0.7511608", "0.729.24.7290838"));

    private readonly CultureInfo _previous = TranslationSource.Instance.CurrentCulture;

    public CompatDriftLineTests() => TranslationSource.Instance.CurrentCulture = new CultureInfo("en");

    public void Dispose() => TranslationSource.Instance.CurrentCulture = _previous;

    private sealed class InlineUi : IUiDispatcher
    {
        public void Invoke(Action action) => action();
    }

    private sealed class MemorySeen : ISeenWorkingVersion
    {
        public Version? Stored { get; set; }
        public Version? Read() => Stored;

        public void Record(Version version)
        {
            if (Stored is null || version > Stored) Stored = version;
        }
    }

    private sealed class Strap : IBloxstrapDetector
    {
        public bool Handling { get; set; }
        public bool IsBloxstrapHandler() => false;
        public bool IsStrapHandlingLaunches() => Handling;
    }

    private static async Task<(MainViewModel Vm, AccountSummary Alt, MainViewModelTests.FakeRobloxProcessTracker Tracker, MemorySeen Seen, string Path)> BuildAsync(
        Strap? strap = null)
    {
        var seen = new MemorySeen();
        var (vm, store, tracker, path) = MainViewModelTests.Build(uiDispatcher: new InlineUi(), compatResult: Drifted, seenWorking: seen,
            bloxstrapDetector: strap ?? new Strap());
        vm.SignInCheckDelay = _ => Task.CompletedTask;
        vm.RobloxVersionRead = () => Installed;
        var alt = new AccountSummary(await store.AddAsync("Alt", "", "c")) { RobloxUserId = 2 };
        vm.Accounts.Add(alt);
        await vm.LoadCompatBannerAsync();
        return (vm, alt, tracker, seen, path);
    }

    private static void Cleanup(MainViewModel vm, string path)
    {
        vm.StopPeriodicRefresh();
        try { if (File.Exists(path)) File.Delete(path); } catch (IOException) { }
    }

    private static string? Line(MainViewModel vm) => vm.RobloxLine.Top?.Text;

    private static AccountPresenceEventArgs InGame(Guid id, DateTimeOffset at) =>
        new(id, UserPresenceType.InGame, placeId: 1, gameName: "Game", occurredAtUtc: at);

    [Fact]
    public void TheSentence_ShowsTheVersionAsMajorMinor()
    {
        Assert.Equal(Sentence, CoreMessageCatalog.For(Drifted.Drift!));
    }

    [Fact]
    public void ADowngrade_KeepsItsWords()
    {
        var text = CoreMessageCatalog.For(new CompatDrift(CompatDriftDirection.DowngradedTo, "0.600.0.1", "0.751.0.7511608"));

        Assert.StartsWith("Roblox downgraded to 0.600.0.1.", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ALoadedDrift_IsOnTheRobloxLine()
    {
        var (vm, _, _, _, path) = await BuildAsync();
        try { Assert.Equal(Sentence, Line(vm)); }
        finally { Cleanup(vm, path); }
    }

    [Fact]
    public async Task UnderAStrap_TheSentenceIsNotSaid()
    {
        var (vm, _, _, _, path) = await BuildAsync(new Strap { Handling = true });
        try { Assert.NotEqual(Sentence, Line(vm)); }
        finally { Cleanup(vm, path); }
    }

    [Fact]
    public async Task AStrapInstalledOrRemovedLater_IsHonouredAtTheNextDraw()
    {
        var strap = new Strap();
        var (vm, _, _, _, path) = await BuildAsync(strap);
        try
        {
            strap.Handling = true;
            await vm.LoadCompatBannerAsync();
            Assert.NotEqual(Sentence, Line(vm));

            strap.Handling = false;
            await vm.LoadCompatBannerAsync();
            Assert.Equal(Sentence, Line(vm));
        }
        finally { Cleanup(vm, path); }
    }

    [Fact]
    public async Task UnderAStrap_AJoinRecordsNothing()
    {
        var (vm, alt, tracker, seen, path) = await BuildAsync(new Strap { Handling = true });
        try
        {
            tracker.RaiseAttached(new RobloxProcessEventArgs(alt.Id, 4242));
            vm.ApplyPresence(InGame(alt.Id, DateTimeOffset.UtcNow.AddSeconds(1)));

            Assert.Null(seen.Stored);
        }
        finally { Cleanup(vm, path); }
    }

    [Fact]
    public async Task ALaunchThatNeverJoins_RecordsNothing()
    {
        var (vm, alt, tracker, seen, path) = await BuildAsync();
        try
        {
            tracker.RaiseAttached(new RobloxProcessEventArgs(alt.Id, 4242));
            tracker.RaiseExited(new RobloxProcessEventArgs(alt.Id, 4242) { ExitCode = 1, Uptime = TimeSpan.FromSeconds(3) });
            // A presence reading with no client of ours: the account is playing somewhere else.
            vm.ApplyPresence(InGame(alt.Id, DateTimeOffset.UtcNow.AddSeconds(1)));

            Assert.Null(seen.Stored);
            Assert.Equal(Sentence, Line(vm));
        }
        finally { Cleanup(vm, path); }
    }

    [Fact]
    public async Task PresenceInGame_ForARunningClient_RecordsAndClears()
    {
        var (vm, alt, tracker, seen, path) = await BuildAsync();
        try
        {
            tracker.RaiseAttached(new RobloxProcessEventArgs(alt.Id, 4242));
            vm.ApplyPresence(InGame(alt.Id, DateTimeOffset.UtcNow.AddSeconds(1)));

            Assert.Equal(Installed, seen.Stored);
            Assert.NotEqual(Sentence, Line(vm));

            // The next check reads the same drift from a checker that did not consult the record.
            await vm.LoadCompatBannerAsync();
            Assert.NotEqual(Sentence, Line(vm));
        }
        finally { Cleanup(vm, path); }
    }

    [Fact]
    public async Task TheVersionRecorded_IsTheOneTheClientStartedOn()
    {
        var (vm, alt, tracker, seen, path) = await BuildAsync();
        try
        {
            var old = new Version(0, 750, 0, 1);
            vm.RobloxVersionRead = () => old;
            tracker.RaiseAttached(new RobloxProcessEventArgs(alt.Id, 4242));
            vm.RobloxVersionRead = () => Installed; // Roblox updates while the game stays open.
            vm.ApplyPresence(InGame(alt.Id, DateTimeOffset.UtcNow.AddSeconds(1)));

            Assert.Equal(old, seen.Stored);
            Assert.Equal(Sentence, Line(vm));
        }
        finally { Cleanup(vm, path); }
    }

    [Fact]
    public async Task AJoinInTheClientsLog_RecordsAndClears()
    {
        // The folder the test host already points away from Roblox's; the user id is this test's own.
        var logs = MainViewModel.SignInLogDirectory;
        Directory.CreateDirectory(logs);
        var log = System.IO.Path.Combine(logs, $"0.751.0_Player_{Guid.NewGuid():N}.log");
        var (vm, alt, tracker, seen, path) = await BuildAsync();
        alt.RobloxUserId = 918273645;
        try
        {
            tracker.RaiseAttached(new RobloxProcessEventArgs(alt.Id, 4242));
            var stamp = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture);
            File.WriteAllText(log,
                $"{stamp},1.0,1a2b,6 [FLog::GameJoinLoadTime] Report game_join_loadtime: placeid:1, userid:918273645, \n");

            vm.ClientLogs.Poll();

            Assert.Equal(Installed, seen.Stored);
            Assert.NotEqual(Sentence, Line(vm));
        }
        finally
        {
            Cleanup(vm, path);
            try { File.Delete(log); } catch (IOException) { }
        }
    }
}
