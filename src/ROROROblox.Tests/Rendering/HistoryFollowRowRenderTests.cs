using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using ROROROblox.App.History;
using ROROROblox.App.Localization;
using ROROROblox.Core;

namespace ROROROblox.Tests.Rendering;

/// <summary>
/// The History page itself, in Turkish, over three rows: a follow row written before
/// <see cref="LaunchSession.IsFollow"/> existed (English label stored as its game name), a follow row
/// written after it (flag, no name), and an ordinary game. <see cref="SessionGameLabelTests"/> covers
/// the rule; this covers that the page uses it, on screen and in the name a screen reader hears.
/// </summary>
[Collection("MutatesUiCulture")]
public class HistoryFollowRowRenderTests
{
    private static LaunchSession Row(int minutesAgo, string? game, bool isFollow) => new(
        Id: Guid.NewGuid(),
        AccountId: Guid.NewGuid(),
        AccountDisplayName: $"Account {minutesAgo}",
        AccountAvatarUrl: null,
        GameName: game,
        PlaceId: null,               // no place: no Bookmark button, so no API call
        IsPrivateServer: false,
        LaunchedAtUtc: DateTimeOffset.Now.AddMinutes(-minutesAgo),
        EndedAtUtc: DateTimeOffset.Now.AddMinutes(-minutesAgo).AddMinutes(1),
        OutcomeHint: null,
        IsFollow: isFollow);

    private static Window BuildWindow()
    {
        IReadOnlyList<LaunchSession> rows =
        [
            Row(3, "Following a friend", isFollow: false),
            Row(6, null, isFollow: true),
            Row(9, "Adopt Me!", isFollow: false),
        ];
        return ThemedWindowRender.HostPage(
            new SessionHistoryPage(new FixedHistory(rows), new LibraryPageFixtures.MemFavorites(), new LibraryPageFixtures.NullApi()),
            700, 600);
    }

    private static (List<string> Texts, List<string> RowNames) Read(FrameworkElement root)
    {
        var texts = new List<string>();
        var names = new List<string>();
        Walk(root);
        return (texts, names);

        void Walk(DependencyObject node)
        {
            if (node is TextBlock tb) texts.Add(tb.Text);
            if (node is HistoryRowPresenter row) names.Add(AutomationProperties.GetName(row));
            var count = VisualTreeHelper.GetChildrenCount(node);
            for (var i = 0; i < count; i++) Walk(VisualTreeHelper.GetChild(node, i));
        }
    }

    [WindowRenderFact]
    public void FollowRows_OldAndNew_ReadInTheLanguageBeingShown()
    {
        const string turkish = "Bir arkadaşı takip ediyor";
        var theme = LibraryPageFixtures.Themes().Single(t => t.Id == "brand");
        var previous = TranslationSource.Instance.CurrentCulture;
        TranslationSource.Instance.CurrentCulture = new CultureInfo("tr");
        try
        {
            var (texts, names) = ThemedWindowRender.Inspect(theme, "history follow rows [tr]", BuildWindow, Read, raiseLoaded: true);

            // Vacuity floor: the rows are built from OnLoaded, and no rows contain no English.
            Assert.True(names.Count == 3, $"rendered {names.Count} history rows, expected 3; Loaded did not fire or was not drained.");
            Assert.Contains("Adopt Me!", texts);

            Assert.Equal(2, texts.Count(t => t == turkish));
            Assert.DoesNotContain(texts, t => t.Contains("Following a friend", StringComparison.Ordinal));
            Assert.DoesNotContain(texts, t => t == Loc.Get("SessionHistoryRow_UnknownGame"));

            Assert.Equal(2, names.Count(n => n.Contains(turkish, StringComparison.Ordinal)));
            Assert.DoesNotContain(names, n => n.Contains("Following a friend", StringComparison.Ordinal));
        }
        finally
        {
            TranslationSource.Instance.CurrentCulture = previous;
        }
    }

    private sealed class FixedHistory(IReadOnlyList<LaunchSession> rows) : ISessionHistoryStore
    {
        public Task<IReadOnlyList<LaunchSession>> ListAsync() => Task.FromResult(rows);
        public Task AddAsync(LaunchSession session) => Task.CompletedTask;
        public Task MarkEndedAsync(Guid sessionId, DateTimeOffset endedAtUtc, string? outcomeHint = null) => Task.CompletedTask;
        public Task MarkOutcomeAsync(Guid sessionId, string outcomeHint) => Task.CompletedTask;
        public Task UpdateGameAsync(Guid id, string? gameName, long? placeId, Guid? privateServerId) => Task.CompletedTask;
        public Task MarkLandingAsync(Guid sessionId, string? reason, int? code) => Task.CompletedTask;
        public Task ClearAsync() => Task.CompletedTask;
    }
}
