using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using ROROROblox.App.ViewModels;
using ROROROblox.Core;
using ROROROblox.Core.Diagnostics;
using ROROROblox.Core.Theming;

namespace ROROROblox.Tests.Rendering;

/// <summary>
/// Roadmap Now 1, items 5 and 8, measured off a real <c>MainWindow</c> at its designed 900 px: the
/// facts line says what Roblox's client log said, whole, for every state; the Human check badge and the
/// follow-mark offer sit on that line; the dot takes the amber slot; the compact row shows the badge's
/// own text in the badge's colour. The view-model half is <c>LandingRowTests</c>; this is the half a
/// binding typo or a collapsed element would pass without.
/// <para>
/// WHY THE FACTS LINE CARRIES IT. The mock guessed the status line had 290 px at 900. It does not. A
/// running row alone in the window has 170 px, and the first wording ("Stopped at Roblox's human
/// check", 179 px) was cut there on 2026-12-11. With more than one saved account, which is every real
/// install, the In batches toggle shares the line and about 55 px is left: the capture below showed
/// "Stopped…", "Disconn…", "Roblox r…". So the status line is a short label that fits when it can, and
/// the sentence on the facts line is what must never be cut. The tests here build the window with
/// several accounts for that reason; a single-row window hides the problem.
/// </para>
/// <para>
/// The opt-in capture at the bottom writes the frames compared with the mock
/// (<c>docs/cart-runs/2026-12-10-say-why-not-landed/mocks/row-mocks.html</c>). Account names are
/// made up on purpose.
/// </para>
/// </summary>
public class LandingRowRenderTests
{
    private const string ClearIt = "Clear it in the Roblox app on your phone.";
    private const string StillOpen = "The window is still open.";

    private static readonly LandingState Check = new(LandingKind.CheckWaiting);
    private static readonly LandingState DropAfterCheck = new(LandingKind.Dropped) { Code = 278, AfterCheck = true };
    private static readonly LandingState Drop277 = new(LandingKind.Dropped) { Code = 277 };
    private static readonly LandingState Refused = new(LandingKind.JoinRefused);
    private static readonly LandingState Lost = new(LandingKind.ConnectionLost);

    private readonly Xunit.Abstractions.ITestOutputHelper _output;

    public LandingRowRenderTests(Xunit.Abstractions.ITestOutputHelper output) => _output = output;

    private static AccountSummary Alt(string name, Action<AccountSummary> shape, bool marked = false)
    {
        var row = new AccountSummary(new Account(
            Id: Guid.NewGuid(), DisplayName: name, AvatarUrl: "", CreatedAt: DateTimeOffset.UtcNow,
            LastLaunchedAt: null) { JoinViaFriend = marked });
        shape(row);
        return row;
    }

    private static AccountSummary Running(LandingState state, bool marked = false) =>
        Alt("NovaFake", r => { r.IsRunning = true; r.Landing = state; }, marked);

    /// <summary>Four more accounts, so the row under test is laid out as it is in a real install.</summary>
    private static AccountSummary[] Others() =>
    [
        Alt("PetFake07", r => r.IsRunning = true),
        Alt("AltFake", _ => { }),
        Alt("FarmFake", _ => { }),
        Alt("GemFake", _ => { }),
    ];

    private static Window BuildWindow(bool compact, params AccountSummary[] rows)
    {
        var built = MainViewModelTests.Build();
        foreach (var row in rows)
        {
            built.Vm.Accounts.Add(row);
        }
        if (compact)
        {
            built.Vm.IsCompact = true;
        }
        return new ROROROblox.App.MainWindow(built.Vm);
    }

    private static Theme BuiltIn(string id)
    {
        var scratch = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "rororo-landing-render-" + Guid.NewGuid().ToString("N"));
        var themes = new ThemeStore(scratch).ListAsync().GetAwaiter().GetResult();
        try { if (Directory.Exists(scratch)) Directory.Delete(scratch, recursive: true); } catch (IOException) { }
        return themes.Single(t => t.IsBuiltIn && t.Id == id);
    }

    private static IEnumerable<FrameworkElement> Descendants(DependencyObject root)
    {
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is FrameworkElement fe)
            {
                yield return fe;
            }
            foreach (var deeper in Descendants(child))
            {
                yield return deeper;
            }
        }
    }

    // Not IsVisible: the harness arranges a window it never shows, so IsVisible is false for everything.
    private static bool Shown(FrameworkElement fe) => fe.Visibility == Visibility.Visible && fe.ActualHeight > 0 && fe.ActualWidth > 0;

    private static Color ColourOf(Brush? brush) =>
        brush is SolidColorBrush solid ? solid.Color : throw new InvalidOperationException("not a solid brush: " + brush);

    private static Color Slot(FrameworkElement content, string key) =>
        ColourOf(content.TryFindResource(key) as Brush ?? throw new InvalidOperationException(key + " did not resolve"));

    private sealed record Measured(
        bool BadgeShown, bool BadgeOnFactsLine, bool SentenceOnFactsLine, bool SentenceWhole,
        bool OfferOnFactsLine, bool OfferShown, bool FollowBadgeShown,
        int RowHeight, double StatusActual, double StatusNeeded, string StatusText,
        Color Dot, Color Amber, Color BadgeText, Color VerifyColour);

    /// <summary>
    /// Measures the first row of the window. <paramref name="sentence"/> must be on screen, or this
    /// throws: no caller can pass by measuring nothing.
    /// </summary>
    private static Measured Measure(AccountSummary row, string sentence, bool alone = false) =>
        ThemedWindowRender.Inspect(
            BuiltIn("brand"),
            "MainWindow landing row @96dpi" + (alone ? " (alone)" : " (five accounts)"),
            () => BuildWindow(compact: false, alone ? [row] : [row, .. Others()]),
            content =>
            {
                var border = ThemedWindowRender.Find(
                    content, fe => fe.Name == "AccountRowBorder" && fe.ActualHeight > 0 && ReferenceEquals(fe.DataContext, row),
                    "AccountRowBorder of the row under test");

                var badge = Descendants(border).OfType<Button>().FirstOrDefault(b =>
                    Shown(b) && System.Windows.Automation.AutomationProperties.GetName(b).StartsWith("Human check", StringComparison.Ordinal));
                var badgeText = badge is null ? null : Descendants(badge).OfType<TextBlock>().First(t => t.Text.Contains("Human check"));

                var said = (TextBlock)ThemedWindowRender.Find(
                    border, fe => fe is TextBlock t && t.Text == sentence && Shown(fe), "the sentence '" + sentence + "'");
                var line = VisualTreeHelper.GetParent(said) as WrapPanel;

                // Whole: not trimmed, no wider than its line, and as tall as the same text needs when
                // wrapped at the width it was given.
                var wrapped = new TextBlock
                {
                    Text = said.Text, FontSize = said.FontSize, FontFamily = said.FontFamily, FontWeight = said.FontWeight,
                    FontStyle = said.FontStyle, FontStretch = said.FontStretch, TextWrapping = TextWrapping.Wrap,
                };
                // One pixel over: layout rounding can hand the element a width a hair under its text's,
                // and a probe held to that exact width would wrap a line the real element did not.
                wrapped.Measure(new Size(Math.Ceiling(said.ActualWidth) + 1, double.PositiveInfinity));
                var whole = said.TextTrimming == TextTrimming.None
                            && line is not null && said.ActualWidth <= line.ActualWidth + 0.5
                            && wrapped.DesiredSize.Height <= said.ActualHeight + 0.5;

                var offerText = ROROROblox.App.Localization.Loc.Get("Shell_Landing_FollowOffer");
                var offer = Descendants(border).OfType<Button>().FirstOrDefault(b => b.Content as string == offerText);
                var follow = Descendants(border).OfType<Button>().FirstOrDefault(b =>
                    Shown(b) && System.Windows.Automation.AutomationProperties.GetName(b).StartsWith("Joins by following", StringComparison.Ordinal));

                var status = (TextBlock)ThemedWindowRender.Find(
                    border, fe => fe is TextBlock t && t.Text == row.SecondaryStatusText && Shown(fe), "the status line");
                var statusActual = status.ActualWidth;
                var probe = new TextBlock
                {
                    Text = status.Text, FontSize = status.FontSize, FontFamily = status.FontFamily,
                    FontWeight = status.FontWeight, FontStyle = status.FontStyle, FontStretch = status.FontStretch,
                };
                probe.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));

                var dot = Descendants(border).OfType<Ellipse>().Single(e => e.Width == 8 && e.Height == 8 && Shown(e));

                return new Measured(
                    BadgeShown: badge is not null,
                    BadgeOnFactsLine: badge is not null && ReferenceEquals(VisualTreeHelper.GetParent(badge), line),
                    SentenceOnFactsLine: line is not null && Grid.GetRow(line) == 1,
                    SentenceWhole: whole,
                    OfferOnFactsLine: offer is not null && ReferenceEquals(VisualTreeHelper.GetParent(offer), line),
                    OfferShown: offer is not null && Shown(offer),
                    FollowBadgeShown: follow is not null,
                    RowHeight: (int)Math.Round(border.ActualHeight),
                    StatusActual: statusActual,
                    StatusNeeded: probe.DesiredSize.Width,
                    StatusText: status.Text,
                    Dot: ColourOf(dot.Fill),
                    Amber: Slot(content, "RowExpiredAccentBrush"),
                    BadgeText: badgeText is null ? default : ColourOf(badgeText.Foreground),
                    VerifyColour: Slot(content, "HealthVerifyBrush"));
            });

    // ---- The facts line, in the layout every real install has --------------------------------------

    [WindowRenderFact]
    public void AHumanCheck_AmongOtherAccounts_IsSaidWhole_OnTheFactsLine_WithItsBadgeAndTheOffer()
    {
        var m = Measure(Running(Check), ClearIt);
        _output.WriteLine(m.ToString());

        Assert.True(m.BadgeShown && m.BadgeOnFactsLine, "the Human check badge is not on the facts line");
        Assert.True(m.SentenceOnFactsLine, "the sentence is not on the facts line (the row grid's row 1 WrapPanel)");
        Assert.True(m.SentenceWhole, "the sentence is cut");
        Assert.True(m.OfferOnFactsLine && m.OfferShown, "the follow-mark offer is not shown on the facts line");
        Assert.False(m.FollowBadgeShown);
        Assert.Equal(m.Amber, m.Dot);
        Assert.Equal(m.VerifyColour, m.BadgeText);
    }

    [WindowRenderFact]
    public void ADisconnectAfterACheck_AmongOtherAccounts_SaysAllThreeThings_Whole()
    {
        var m = Measure(Running(DropAfterCheck),
            "Roblox disconnected this client (278). The human check went unanswered. " + StillOpen);
        _output.WriteLine(m.ToString());

        Assert.True(m.BadgeShown && m.BadgeOnFactsLine);
        Assert.True(m.SentenceOnFactsLine && m.SentenceWhole, "the sentence is cut or not on the facts line");
        Assert.True(m.OfferShown);
        Assert.Equal(m.Amber, m.Dot);
    }

    [WindowRenderFact]
    public void TheStatesWithNoBadge_AreStillSaidWhole_OnTheFactsLine()
    {
        foreach (var (state, sentence) in new[]
                 {
                     (Drop277, "Roblox disconnected this client (277). " + StillOpen),
                     (Lost, "Roblox lost the connection to the game server. " + StillOpen),
                     (Refused, "Roblox refused this client's attempt to join a game."),
                 })
        {
            var m = Measure(Running(state), sentence);
            _output.WriteLine($"{state.Kind}: {m}");

            Assert.False(m.BadgeShown, $"{state.Kind} shows a Human check badge and the log named no check");
            Assert.True(m.SentenceOnFactsLine && m.SentenceWhole, $"{state.Kind}: the sentence is cut or not on the facts line");
            Assert.False(m.OfferShown);
            Assert.Equal(m.Amber, m.Dot);
        }
    }

    [WindowRenderFact]
    public void OnAMarkedAccount_TheOfferIsGone_AndTheFollowBadgeStands()
    {
        var m = Measure(Running(Check, marked: true), ClearIt);

        Assert.False(m.OfferShown);
        Assert.True(m.FollowBadgeShown);
        Assert.True(m.BadgeOnFactsLine && m.SentenceOnFactsLine && m.SentenceWhole);
    }

    // ---- The status line's short label, where it has room ------------------------------------------

    [WindowRenderFact]
    public void AloneInTheWindow_EveryShortLabelFitsTheStatusLine()
    {
        // 170 px on a running row with no other account. With others the In batches toggle takes most
        // of it and every status but "Ready" is cut; that is what the facts line above is for.
        foreach (var (state, label, sentence) in new[]
                 {
                     (Check, "Stopped at a human check", ClearIt),
                     (DropAfterCheck, "Disconnected by Roblox (278)", "Roblox disconnected this client (278). The human check went unanswered. " + StillOpen),
                     (Lost, "Lost connection to the game", "Roblox lost the connection to the game server. " + StillOpen),
                     (Refused, "Roblox refused this join", "Roblox refused this client's attempt to join a game."),
                 })
        {
            var m = Measure(Running(state), sentence, alone: true);

            Assert.Equal(label, m.StatusText);
            Assert.True(m.StatusNeeded <= m.StatusActual + 0.5,
                $"'{label}' needs {m.StatusNeeded:F1}px and the status line has {m.StatusActual:F1}px: it is cut.");
        }
    }

    // ---- Height ------------------------------------------------------------------------------------

    [WindowRenderFact]
    public void ARowWhoseFactsLineIsOneLine_IsThePopulatedHeight_BadgeOrNot()
    {
        // One facts line, like every other badge row (HealthBadgeRenderTests). The offer is a small
        // button on that line and the sentence alone is a badge's height: neither adds a pixel.
        Assert.Equal(AccountRowCollapsedRenderTests.PopulatedRowHeight96, Measure(Running(Check), ClearIt, alone: true).RowHeight);
        Assert.Equal(AccountRowCollapsedRenderTests.PopulatedRowHeight96,
            Measure(Running(Drop277), "Roblox disconnected this client (277). " + StillOpen, alone: true).RowHeight);
    }

    // ---- The compact row ---------------------------------------------------------------------------

    [WindowRenderFact]
    public void TheCompactRow_ShowsTheBadgeText_InTheBadgeColour_AndAnOrdinaryRowDoesNot()
    {
        var held = Running(Check);
        var plain = Alt("PetFake07", r => r.IsRunning = true);

        var (heldColour, heldWeight, plainColour, verify, muted) = ThemedWindowRender.Inspect(
            BuiltIn("brand"),
            "MainWindow compact rows @96dpi",
            () => BuildWindow(compact: true, held, plain),
            content =>
            {
                Run StatusRun(string text) =>
                    Descendants(content).OfType<TextBlock>().Where(Shown)
                        .SelectMany(t => t.Inlines.OfType<Run>())
                        .FirstOrDefault(r => r.Text == text)
                    ?? throw new InvalidOperationException($"no compact row shows '{text}'");

                var check = StatusRun("⛨ Human check");
                var ordinary = StatusRun(plain.CompactStatusText);
                return (ColourOf(check.Foreground), check.FontWeight, ColourOf(ordinary.Foreground),
                    Slot(content, "HealthVerifyBrush"), Slot(content, "MutedTextBrush"));
            });

        Assert.Equal(verify, heldColour);
        Assert.Equal(FontWeights.SemiBold, heldWeight);
        Assert.Equal(muted, plainColour);
        Assert.NotEqual(verify, muted);
    }

    // ---- Opt-in capture for the comparison with the mock -------------------------------------------

    private sealed class OptInFactAttribute : FactAttribute
    {
        public OptInFactAttribute()
        {
            if (Environment.GetEnvironmentVariable("RORORO_CAPTURE_ROWS") != "1")
            {
                Skip = "Opt-in capture: set RORORO_CAPTURE_ROWS=1 to write the human-check row PNGs under docs/cart-runs/2026-12-10-say-why-not-landed/mocks/compare/.";
            }
        }
    }

    private static string CompareDir()
    {
        var dir = AppContext.BaseDirectory;
        while (dir is not null && !Directory.GetFiles(dir, "ROROROblox.slnx").Any())
        {
            dir = System.IO.Path.GetDirectoryName(dir);
        }

        Assert.NotNull(dir);
        var target = System.IO.Path.Combine(dir!, "docs", "cart-runs", "2026-12-10-say-why-not-landed", "mocks", "compare");
        Directory.CreateDirectory(target);
        return target;
    }

    private static AccountSummary[] MockRows() =>
    [
        Alt("NovaFake", r => { r.IsRunning = true; r.Landing = Check; }),
        Alt("PetFake07", r => { r.IsRunning = true; r.Landing = DropAfterCheck; }, marked: true),
        Alt("AltFake", r => { r.IsRunning = true; r.Landing = Refused; }),
        Alt("FarmFake", r => { r.IsRunning = true; r.Landing = Lost; }),
        Alt("GemFake", r => { r.IsRunning = true; r.Landing = Drop277; }),
        Alt("IdleFake", _ => { }),
    ];

    private static byte[] Render(Theme theme, double dpi, bool compact) =>
        ThemedWindowRender.Inspect(
            theme,
            $"landing rows [{theme.Id}] @{dpi}dpi compact={compact}",
            () => BuildWindow(compact, MockRows()),
            content =>
            {
                FrameworkElement first = compact
                    ? Descendants(content).OfType<TextBlock>().First(t =>
                        Shown(t) && t.Inlines.OfType<Run>().Any(r => r.Text == "⛨ Human check"))
                    : ThemedWindowRender.Find(content, fe => fe.Name == "AccountRowBorder" && fe.ActualHeight > 0, "AccountRowBorder");
                DependencyObject? node = first;
                while (node is not null and not ItemsControl)
                {
                    node = VisualTreeHelper.GetParent(node);
                }
                var roster = (FrameworkElement)(node ?? throw new InvalidOperationException("no ItemsControl above the row"));

                var ground = content.TryFindResource("BgBrush") as Brush
                    ?? throw new InvalidOperationException("BgBrush did not resolve; refusing to paint a white PNG.");
                var scale = dpi / 96.0;
                var w = (int)Math.Round(roster.ActualWidth * scale);
                var h = (int)Math.Round(roster.ActualHeight * scale);

                var visual = new DrawingVisual();
                using (var dc = visual.RenderOpen())
                {
                    dc.DrawRectangle(ground, null, new Rect(0, 0, roster.ActualWidth, roster.ActualHeight));
                    dc.DrawRectangle(
                        new VisualBrush(roster) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top },
                        null, new Rect(0, 0, roster.ActualWidth, roster.ActualHeight));
                }

                var bitmap = new RenderTargetBitmap(w, h, dpi, dpi, PixelFormats.Pbgra32);
                bitmap.Render(visual);
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(bitmap));
                using var stream = new MemoryStream();
                encoder.Save(stream);
                return stream.ToArray();
            });

    [OptInFact]
    public void WriteTheLandingRowCaptures_ForTheMockComparison()
    {
        var dir = CompareDir();
        foreach (var id in new[] { "brand", "flatline" })
        {
            var theme = BuiltIn(id);
            foreach (var compact in new[] { false, true })
            {
                var png = Render(theme, 96, compact);
                var path = System.IO.Path.Combine(dir, $"item5-rows-{id}-{(compact ? "compact" : "full")}-96dpi.png");
                File.WriteAllBytes(path, png);
                _output.WriteLine($"{id} compact={compact}: {path} ({png.Length} bytes)");
            }
        }
    }
}
