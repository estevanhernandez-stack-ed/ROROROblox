using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ROROROblox.App.History;
using ROROROblox.App.Localization;
using ROROROblox.App.ViewModels;
using ROROROblox.Core;

namespace ROROROblox.Tests.Rendering;

/// <summary>
/// The day-streak tile's sub line ("best: 12 days · longest session 169h 35m") is shown whole, in
/// every language, at the narrowest page the shell allows.
/// <para>
/// Seen 2026-12-06 on the live Turkish History frame: the line had no wrap and no trimming, so a
/// three-digit hour count ran past the tile and was cut by it, mid-number. Nothing measured it,
/// because every fixture until then used a two-digit session and English.
/// </para>
/// <para>
/// MEASURED AGAINST THE TILE, NOT THE TEXTBLOCK. An unwrapped TextBlock is arranged at its full
/// text width and then clipped by its parent, so "the text fits its TextBlock" can never fail
/// (<see cref="ShellRailLabelTests"/> records the same trap). What is compared is the width the
/// text needs against the tile's inner width.
/// </para>
/// </summary>
[Collection("MutatesUiCulture")]
public class HistoryStreakCaptionFitTests
{
    /// <summary>The shell's MinWidth is 800: less its 28 + 28 margin, the 164 rail and the page host's 16 gap.</summary>
    private const double NarrowestPageWidth = 800 - 56 - 164 - 16;
    private const double PageHeight = 592;

    private readonly Xunit.Abstractions.ITestOutputHelper _output;

    public HistoryStreakCaptionFitTests(Xunit.Abstractions.ITestOutputHelper output) => _output = output;

    private static Window BuildWindow()
    {
        var now = DateTimeOffset.UtcNow;
        var account = new AccountSummary(new Account(
            Guid.NewGuid(), "NovaBuilds", "", now.AddDays(-60), now.AddMinutes(-20), IsMain: true, RobloxUserId: 1001));
        IReadOnlyList<AccountSummary> roster = [account];

        // A week-long session (three-digit hours) and a best streak above the current one, which
        // picks the longer of the two captions.
        var stats = SessionStats.Empty with
        {
            Accounts = new Dictionary<Guid, AccountStat>
            {
                [account.Id] = new AccountStat(212, TimeSpan.FromHours(1840), now.AddMinutes(-20), 3, 12),
            },
            Games = new Dictionary<long, GameStat>
            {
                [8737899170] = new GameStat("Pet Simulator 99", 212, TimeSpan.FromHours(1840), now.AddMinutes(-20)),
            },
            PeakConcurrentAlts = 5,
            Longest = new LongestSession(new TimeSpan(169, 35, 0), account.Id, 8737899170, now.AddDays(-4)),
            Streak = new StreakRecord(3, 12, null, null),
        };

        var page = new SessionHistoryPage(
            new LibraryPageFixtures.MemHistory(), new LibraryPageFixtures.MemFavorites(), new LibraryPageFixtures.NullApi(),
            stats: new FixedStats(stats), roster: () => roster);
        return ThemedWindowRender.HostPage(page, NarrowestPageWidth, PageHeight);
    }

    private sealed record Measured(
        string Text, double OneLineWidth, double ShownWidth, double TileInnerWidth, double Lines,
        TextWrapping Wrap, TextTrimming Trimming);

    private static Measured Measure(FrameworkElement root)
    {
        // After it raises Loaded the harness lays the content out at its DESIRED size, measured
        // unconstrained, so every tile comes back exactly as wide as its text and nothing can be
        // cut (this test's first run: nine languages, nine tiles within a pixel of their captions).
        // The shell gives the page a fixed width; lay it out at that.
        root.Measure(new Size(NarrowestPageWidth, PageHeight));
        root.Arrange(new Rect(0, 0, NarrowestPageWidth, PageHeight));
        root.UpdateLayout();
        WindowRenderHost.DrainQueue();

        var caption = (TextBlock)ThemedWindowRender.Find(root, fe => fe is TextBlock { Name: "StreakCaption" }, "StreakCaption");

        DependencyObject? node = caption;
        Border? tile = null;
        while (node is not null && tile is null)
        {
            node = VisualTreeHelper.GetParent(node);
            tile = node as Border;
        }
        if (tile is null) throw new InvalidOperationException("StreakCaption has no Border above it; the tile markup changed.");

        var ft = new FormattedText(caption.Text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface(caption.FontFamily, caption.FontStyle, caption.FontWeight, caption.FontStretch), caption.FontSize,
            Brushes.White, VisualTreeHelper.GetDpi(caption).PixelsPerDip);
        var oneLine = ft.WidthIncludingTrailingWhitespace;
        var lineHeight = caption.FontFamily.LineSpacing * caption.FontSize;
        var shown = caption.TextWrapping == TextWrapping.NoWrap ? oneLine : caption.ActualWidth;
        return new Measured(
            caption.Text, oneLine, shown, tile.ActualWidth - tile.Padding.Left - tile.Padding.Right,
            caption.ActualHeight / lineHeight, caption.TextWrapping, caption.TextTrimming);
    }

    [WindowRenderFact]
    public void TheStreakCaption_IsShownWhole_InEveryLanguage_AtTheNarrowestPage()
    {
        var theme = LibraryPageFixtures.Themes().Single(t => t.Id == "brand");
        var offenders = new List<string>();
        var neededMoreThanOneLine = 0;
        var seen = 0;
        var previous = TranslationSource.Instance.CurrentCulture;
        try
        {
            foreach (var culture in UiCulture.Candidates.Select(c => c.CultureName))
            {
                TranslationSource.Instance.CurrentCulture = new CultureInfo(culture);
                var label = culture.Length == 0 ? "en" : culture;
                var m = ThemedWindowRender.Inspect(theme, $"history streak tile [{label}]", BuildWindow, Measure, raiseLoaded: true);
                seen++;
                _output.WriteLine($"{label,-6} needs {m.OneLineWidth,6:F1} of {m.TileInnerWidth,6:F1} DIP, {m.Lines:F1} lines, {m.Wrap}: {m.Text}");

                // Vacuity floor: the stats block is built from OnLoaded. An empty caption is what an
                // unfired Loaded looks like, and an empty string fits anywhere.
                Assert.True(m.Text.Contains("169", StringComparison.Ordinal),
                    $"[{label}] the streak caption reads '{m.Text}', without the fixture's 169-hour session; the stats block did not render.");

                if (m.OneLineWidth > m.TileInnerWidth + 0.5) neededMoreThanOneLine++;
                if (m.ShownWidth > m.TileInnerWidth + 0.5)
                    offenders.Add($"[{label}] '{m.Text}' is cut: it needs {m.ShownWidth:F1} DIP of a {m.TileInnerWidth:F1} DIP tile");
                if (m.Trimming != TextTrimming.None)
                    offenders.Add($"[{label}] '{m.Text}' is trimmed ({m.Trimming}); the line carries two facts and an ellipsis hides the second");
                if (m.Lines > 2.3)
                    offenders.Add($"[{label}] '{m.Text}' runs to {m.Lines:F1} lines");
            }
        }
        finally
        {
            TranslationSource.Instance.CurrentCulture = previous;
        }

        Assert.Equal(UiCulture.Candidates.Count, seen);
        // Second floor: if no language needs a second line at this width, the fixture is too short
        // to prove anything about the wrap.
        Assert.True(neededMoreThanOneLine >= 1,
            "No language's caption was wider than the tile, so this run could not tell a wrapping caption from a cut one. Lengthen the fixture.");
        Assert.True(offenders.Count == 0, string.Join("\n", offenders));
    }

    private sealed class FixedStats(SessionStats stats) : ISessionStatsStore
    {
        public Task ApplyAsync(StatsEvent statsEvent) => Task.CompletedTask;
        public Task<SessionStats> ReadAsync() => Task.FromResult(stats);
        public Task ClearAsync() => Task.CompletedTask;
    }
}
