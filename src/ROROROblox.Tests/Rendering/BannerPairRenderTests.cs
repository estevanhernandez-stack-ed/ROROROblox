using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using ROROROblox.Core;
using ROROROblox.Core.Theming;

namespace ROROROblox.Tests.Rendering;

/// <summary>
/// The Bloxstrap warning banner, rendered on a real <c>MainWindow</c> under every built-in theme. It
/// was a pair with the compat banner until 2027-01-01, when that one became a sentence on the Roblox
/// line.
/// <para>
/// WHAT THIS ADDS OVER <c>BannerRecipeTests</c>: <b>the <c>▲</c> actually rasterises.</b>
/// <c>ExpiredRowRedundancyTests</c> pins the codepoint IN THE MARKUP, which stays green if the font
/// stack has no glyph for U+25B2 and WPF falls back to a box or to nothing.
/// </para>
/// </summary>
public class BannerPairRenderTests
{
    private readonly Xunit.Abstractions.ITestOutputHelper _output;

    public BannerPairRenderTests(Xunit.Abstractions.ITestOutputHelper output) => _output = output;

    /// <summary>
    /// A MainWindow with the banner on. It needs a detector saying Bloxstrap IS the handler AND
    /// settings saying the warning was not dismissed, because its setter is private and the value is
    /// computed in the view model's constructor.
    /// </summary>
    private static Window BuildWindowWithTheBanner()
    {
        var built = MainViewModelTests.Build(
            settings: new MainViewModelTests.FakeAppSettings { BloxstrapWarningDismissed = false },
            bloxstrapDetector: new BloxstrapIsTheHandler());

        return new ROROROblox.App.MainWindow(built.Vm);
    }

    private static string VisibilityPath(DependencyObject o) =>
        o is Border b
            ? BindingOperations.GetBindingExpression(b, UIElement.VisibilityProperty)?.ParentBinding.Path.Path ?? ""
            : "";

    /// <summary>
    /// The glyph, in pixels. Renders the banner and counts accent-coloured pixels — a claim
    /// about the FONT resolving U+25B2, not about the markup carrying it.
    /// </summary>
    [WindowRenderFact]
    public void TheWarnGlyphActuallyRasterises()
    {
        foreach (var theme in BuiltInThemes())
        {
            var sample = ThemedWindowRender.MeasureRegion(
                theme,
                $"MainWindow Bloxstrap banner [{theme.Id}]",
                BuildWindowWithTheBanner,
                content => ThemedWindowRender.Find(
                    content,
                    fe => VisibilityPath(fe) == "BloxstrapWarningVisible" && fe.ActualHeight > 0,
                    "the Border shown by BloxstrapWarningVisible"));

            var accent = ResolveSlot(theme, ThemeSlots.RowExpiredAccent);
            var accentPixels = sample.Histogram
                .Where(h => string.Equals(h.Colour, accent, StringComparison.OrdinalIgnoreCase))
                .Sum(h => h.Count);

            _output.WriteLine($"{theme.Id,-14} banner {sample.Width}x{sample.Height}  accent {accent} x{accentPixels}");

            Assert.True(accentPixels > 100,
                $"Theme '{theme.Id}': only {accentPixels} pixels of the accent {accent} in the "
                + "rendered banner. The banner's text and its ▲ are both painted in the "
                + "accent, so a count this low means they did not rasterise — a missing font for "
                + "U+25B2 looks exactly like this, and every markup-reading gate stays green through "
                + "it.\n" + sample.Describe());
        }
    }

    private static string ResolveSlot(Theme theme, string slot)
    {
        var dict = new ResourceDictionary();
        ROROROblox.App.Theming.ThemeService.ApplyTo(dict, theme, edgeAnswer: null);
        var c = ((SolidColorBrush)dict[slot]).Color;
        return $"#{c.R:X2}{c.G:X2}{c.B:X2}";
    }

    private sealed class BloxstrapIsTheHandler : IBloxstrapDetector
    {
        public bool IsBloxstrapHandler() => true;
        public bool IsStrapHandlingLaunches() => true;
    }

    private static IReadOnlyList<Theme> BuiltInThemes()
    {
        var scratch = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(), "rororo-banner-render-" + Guid.NewGuid().ToString("N"));
        var themes = new ThemeStore(scratch).ListAsync().GetAwaiter().GetResult()
            .Where(t => t.IsBuiltIn).ToList();

        try { if (System.IO.Directory.Exists(scratch)) System.IO.Directory.Delete(scratch, recursive: true); }
        catch (System.IO.IOException) { }

        Assert.True(themes.Count >= 4, $"Expected the four built-in themes; got {themes.Count}.");
        return themes;
    }
}
