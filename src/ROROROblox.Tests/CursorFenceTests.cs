using System.IO;
using System.Text.RegularExpressions;

namespace ROROROblox.Tests;

/// <summary>
/// v1.36 item 11 (spec 7.2, the fence half of #260): the cursor stays visible. The 2026-11-01 sweep found no
/// hidden or custom cursor anywhere in the app, so the reporter's missing cursor is environmental until the
/// evidence says otherwise. This keeps the sweep's finding true: no <c>None</c>, no override, no Win32 cursor
/// call, no custom cursor file, and every cursor the app does set is one of the stock ones the sweep found.
/// A style <c>Setter</c> sets the cursor without a <c>Cursor="..."</c> attribute, so setters are read
/// separately, from whole files, because one can span lines. <c>ForceCursor</c> is refused outright.
/// <para>
/// Scans <c>src/ROROROblox.App</c> XAML and C# as text. <c>CursorSitesFloor</c> is the vacuity floor: a
/// regex that silently stopped matching would otherwise pass on zero sites.
/// </para>
/// </summary>
public class CursorFenceTests
{
    /// <summary>22 sites on 2026-11-03 (spec counted 18 at 2026-11-01; the Library page and panel added more).</summary>
    private const int CursorSitesFloor = 15;

    private static readonly string[] Allowed = ["Hand", "SizeAll", "Arrow"];

    private static readonly (Regex Pattern, string Why)[] Forbidden =
    [
        (new Regex(@"Cursors\.None\b"), "hides the cursor"),
        (new Regex(@"Cursor\s*=\s*""None"""), "hides the cursor"),
        (new Regex(@"\bOverrideCursor\b"), "overrides every cursor in the app"),
        (new Regex(@"\bForceCursor(Property)?\b"), "forces one cursor over every child element"),
        (new Regex(@"\bShowCursor\s*\("), "Win32 cursor visibility call"),
        (new Regex(@"\bSetCursor\s*\("), "Win32 cursor call"),
        (new Regex(@"\.cur"""), "custom cursor file"),
        (new Regex(@"\.ani"""), "custom animated cursor file"),
    ];

    private static readonly Regex XamlSite = new(@"\bCursor\s*=\s*""(?<v>[^""]*)""");
    private static readonly Regex CodeSite = new(@"\bCursors\.(?<v>[A-Za-z]+)");
    private static readonly Regex NullSite = new(@"\bCursor\s*=\s*null\b");

    /// <summary>A whole Setter start tag; quoted attribute values may hold <c>&gt;</c>.</summary>
    private static readonly Regex SetterTag = new(@"<Setter\b(?:[^>""']|""[^""]*""|'[^']*')*>");

    /// <summary><c>Cursor</c>, or an owner-qualified form such as <c>FrameworkElement.Cursor</c>.</summary>
    private static readonly Regex SetterTargetsCursor = new(@"\bProperty\s*=\s*""(?:[\w:]+\.)?Cursor""");

    private static readonly Regex SetterValue = new(@"\bValue\s*=\s*""(?<v>[^""]*)""");

    /// <summary>A setter whose value is a child element has nothing to read, so it is not allowed.</summary>
    private const string ElementValue = "(value given as a child element)";

    private static IEnumerable<string> CursorSetterValues(string xaml) =>
        SetterTag.Matches(xaml)
            .Where(tag => SetterTargetsCursor.IsMatch(tag.Value))
            .Select(tag => SetterValue.Match(tag.Value) is { Success: true } value
                ? value.Groups["v"].Value
                : ElementValue);

    private static bool IsAllowedSetterValue(string value) =>
        value == "{x:Null}" || Allowed.Contains(value, StringComparer.Ordinal);

    private static bool IsForbidden(string line) => Forbidden.Any(f => f.Pattern.IsMatch(line));

    private static string AppRoot()
    {
        var dir = AppContext.BaseDirectory;
        while (dir is not null && !Directory.GetFiles(dir, "ROROROblox.slnx").Any())
        {
            dir = Path.GetDirectoryName(dir);
        }

        Assert.NotNull(dir);
        return Path.Combine(dir!, "src", "ROROROblox.App");
    }

    private static IEnumerable<(string Label, string Line)> SourceLines()
    {
        var root = AppRoot();
        var files = Directory.EnumerateFiles(root, "*.*", SearchOption.AllDirectories)
            .Where(f => f.EndsWith(".xaml", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
            .Where(f =>
            {
                var rel = Path.GetRelativePath(root, f);
                return !rel.StartsWith("bin" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
                    && !rel.StartsWith("obj" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
            });

        foreach (var file in files)
        {
            var rel = Path.GetRelativePath(root, file);
            var n = 0;
            foreach (var line in File.ReadLines(file))
            {
                n++;
                yield return ($"{rel}:{n}", line);
            }
        }
    }

    [Fact]
    public void NoSourceHidesOverridesOrReplacesTheCursor()
    {
        var offenders = new List<string>();
        foreach (var (label, line) in SourceLines())
        {
            foreach (var (pattern, why) in Forbidden)
            {
                if (pattern.IsMatch(line)) offenders.Add($"{label} ({why}): {line.Trim()}");
            }
        }

        Assert.True(offenders.Count == 0, "Cursor fence (#260):\n" + string.Join("\n", offenders));
    }

    [Fact]
    public void EveryCursorTheAppSetsIsAStockOne_AndTheScanStillSeesThem()
    {
        var offenders = new List<string>();
        var sites = 0;
        foreach (var (label, line) in SourceLines())
        {
            foreach (Match m in XamlSite.Matches(line).Concat(CodeSite.Matches(line)))
            {
                sites++;
                var value = m.Groups["v"].Value;
                if (!Allowed.Contains(value, StringComparer.Ordinal)) offenders.Add($"{label}: {value}");
            }

            sites += NullSite.Matches(line).Count;
        }

        Assert.True(offenders.Count == 0,
            $"Only {string.Join(", ", Allowed)} or null may be set as a cursor (#260):\n" + string.Join("\n", offenders));
        Assert.True(sites >= CursorSitesFloor,
            $"The scan saw {sites} cursor sites, under the floor of {CursorSitesFloor}; the patterns have probably stopped matching.");
    }

    [Fact]
    public void EveryCursorAStyleSetterSetsIsAStockOne_AndTheScanStillSeesThem()
    {
        var root = AppRoot();
        var offenders = new List<string>();
        var filesWithSetters = new List<string>();
        foreach (var file in SourceLines().Select(l => l.Label[..l.Label.LastIndexOf(':')]).Distinct()
            .Where(rel => rel.EndsWith(".xaml", StringComparison.OrdinalIgnoreCase)))
        {
            foreach (var value in CursorSetterValues(File.ReadAllText(Path.Combine(root, file))))
            {
                filesWithSetters.Add(file);
                if (!IsAllowedSetterValue(value)) offenders.Add($"{file}: {value}");
            }
        }

        Assert.True(offenders.Count == 0,
            $"A style setter may set the cursor only to {string.Join(", ", Allowed)} or {{x:Null}} (#260):\n"
            + string.Join("\n", offenders));

        // Vacuity floor: setters that exist today. A matcher that stopped matching finds neither.
        Assert.Contains("App.xaml", filesWithSetters);
        Assert.Contains(Path.Combine("Games", "GamesPage.xaml"), filesWithSetters);
    }

    [Theory]
    [InlineData(@"<Setter Property=""Cursor"" Value=""None"" />", "None")]
    [InlineData(@"<Setter Property=""FrameworkElement.Cursor"" Value=""None""/>", "None")]
    [InlineData(@"<Setter Value=""IBeam"" TargetName=""Root"" Property=""Cursor"" />", "IBeam")]
    [InlineData("<Setter Property=\"Cursor\"\n        Value=\"Wait\" />", "Wait")]
    [InlineData(@"<Setter Property=""Cursor""><Setter.Value><Cursor>None</Cursor></Setter.Value></Setter>", ElementValue)]
    public void Control_TheSetterScanCatchesAPlantedCursor(string planted, string expected)
    {
        var value = Assert.Single(CursorSetterValues(planted));

        Assert.Equal(expected, value);
        Assert.False(IsAllowedSetterValue(value));
    }

    [Theory]
    [InlineData(@"<Setter Property=""Cursor"" Value=""Hand"" />")]
    [InlineData(@"<Setter Property=""FrameworkElement.Cursor"" Value=""SizeAll"" />")]
    [InlineData(@"<Setter Property=""Cursor"" Value=""Arrow"" />")]
    [InlineData(@"<Setter Property=""Cursor"" Value=""{x:Null}"" />")]
    public void Control_TheSetterScanLetsAStockCursorThrough(string planted)
    {
        Assert.True(IsAllowedSetterValue(Assert.Single(CursorSetterValues(planted))));
    }

    [Theory]
    [InlineData(@"<Grid ForceCursor=""True"">")]
    [InlineData(@"<Setter Property=""ForceCursor"" Value=""True"" />")]
    [InlineData(@"<Setter Property=""FrameworkElement.ForceCursor"" Value=""True"" />")]
    [InlineData("element.ForceCursor = true;")]
    [InlineData("element.SetValue(FrameworkElement.ForceCursorProperty, true);")]
    [InlineData("Mouse.OverrideCursor = Cursors.Wait;")]
    [InlineData("Surface.Cursor = Cursors.None;")]
    public void Control_TheForbiddenScanCatchesAPlantedLine(string planted)
    {
        Assert.True(IsForbidden(planted), planted);
    }
}
