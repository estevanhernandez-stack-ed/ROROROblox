using System.IO;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using ROROROblox.Core.Discord;

namespace ROROROblox.Tests;

/// <summary>
/// The balloon for a refused sign-in (1.43.1): what its two strings must hold in all nine languages, and who
/// is allowed to put a balloon on the screen at all.
/// <para>
/// THE STRINGS. The balloon is drawn by <c>AlertBalloon</c>, which cuts a title past 63 characters and a body past
/// 255 with a visible ellipsis. A German title cut mid-word is a bug no English reader would see, so the lengths
/// are checked per language, with the button's own label filled into the body the way the app fills it. The
/// balloon also promises to say what the Roblox line says: its title is the line's first sentence and its body
/// opens with the line's second, word for word, so a translator who improves one and not the other is caught here.
/// </para>
/// <para>
/// THE CALLERS. v1.33 item 3 made <c>AlertDispatcher</c> the one producer of an alert on the screen, because it is
/// the only place that knows the destinations, the per-account mute and the quiet period. Two callers of
/// <c>ShowToast</c> sit outside it on purpose: the one-time language notice at startup, and this balloon, which
/// answers a launch made seconds ago and keeps its own once-per-refusal cadence. The count is held at three so
/// that a fourth has to be a decision and not a convenience.
/// </para>
/// </summary>
public class SignInToastTests
{
    private const string Title = "SignInToast_Title";
    private const string Body = "SignInToast_Body";
    private const string Line = "RobloxLine_SignInRefused";
    private const string Button = "RobloxLine_SignInResetAction";

    private static string PropertiesDir()
    {
        var root = XamlStyleScanner.FindRepoRoot();
        Assert.NotNull(root);
        return Path.Combine(root!, "src", "ROROROblox.App", "Properties");
    }

    private static Dictionary<string, string> Values(string path) =>
        XDocument.Load(path).Root!
            .Elements("data")
            .Where(d => d.Attribute("name") is not null)
            .ToDictionary(d => (string)d.Attribute("name")!, d => (string?)d.Element("value") ?? string.Empty, StringComparer.Ordinal);

    /// <summary>Every catalog: the neutral one as "en", then one per <c>Strings.&lt;culture&gt;.resx</c>.</summary>
    public static TheoryData<string> Catalogs()
    {
        var data = new TheoryData<string> { "en" };
        foreach (var path in Directory.EnumerateFiles(PropertiesDir(), "Strings.*.resx").OrderBy(p => p, StringComparer.Ordinal))
        {
            data.Add(Path.GetFileNameWithoutExtension(path)["Strings.".Length..]);
        }

        return data;
    }

    internal static Dictionary<string, string> Catalog(string culture) =>
        Values(Path.Combine(PropertiesDir(), culture == "en" ? "Strings.resx" : $"Strings.{culture}.resx"));

    [Fact]
    public void TheCatalogWalkSeesAllNineLanguages()
    {
        // The theories below pass on an empty walk. Eight cultures plus English is what ships.
        Assert.Equal(9, Catalogs().Count);
    }

    [Theory]
    [MemberData(nameof(Catalogs))]
    public void TheBalloonFitsItsFrame_WithTheButtonsLabelFilledIn(string culture)
    {
        var c = Catalog(culture);
        var title = c[Title];
        var body = string.Format(c[Body], c[Button]);

        Assert.True(title.Length <= PayloadLimits.Toast.Title,
            $"{culture}: the balloon title is {title.Length} characters; the balloon cuts it at {PayloadLimits.Toast.Title}. \"{title}\"");
        Assert.True(body.Length <= PayloadLimits.Toast.Body,
            $"{culture}: the balloon body is {body.Length} characters with the button's label filled in; the balloon cuts it at {PayloadLimits.Toast.Body}.");
    }

    [Theory]
    [MemberData(nameof(Catalogs))]
    public void TheBodyNamesTheButtonExactlyOnce_AndTheTitleNamesNoPlaceholder(string culture)
    {
        var c = Catalog(culture);

        Assert.Single(Regex.Matches(c[Body], @"\{0\}"));
        Assert.DoesNotMatch(@"\{\d+\}", c[Title]);
        Assert.False(string.IsNullOrWhiteSpace(c[Button]), $"{culture}: the button the balloon names has no label.");
    }

    [Theory]
    [MemberData(nameof(Catalogs))]
    public void TheBalloonSaysWhatTheLineSays(string culture)
    {
        var c = Catalog(culture);
        var line = c[Line];
        var title = c[Title];

        // The line is two sentences: what happened, and what has fixed it before.
        Assert.True(line.StartsWith(title + ". ", StringComparison.Ordinal),
            $"{culture}: the balloon's title is not the Roblox line's first sentence.\n  line:  {line}\n  title: {title}");
        var second = line[(title.Length + 2)..];
        Assert.True(c[Body].StartsWith(second + " ", StringComparison.Ordinal),
            $"{culture}: the balloon's body does not open with the Roblox line's second sentence.\n  line: {second}\n  body: {c[Body]}");
    }

    [Fact]
    public void ShowToastHasExactlyThreeCallers()
    {
        var root = XamlStyleScanner.FindRepoRoot();
        var appDir = XamlStyleScanner.AppSourceDirectory();
        Assert.NotNull(root);
        Assert.NotNull(appDir);

        var call = new Regex(@"\.\s*ShowToast\s*\(", RegexOptions.Compiled);
        var callers = new List<string>();
        var files = 0;
        foreach (var path in Directory.EnumerateFiles(appDir!, "*.cs", SearchOption.AllDirectories))
        {
            if (path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")) continue;
            if (path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")) continue;
            files++;

            var relative = Path.GetRelativePath(root!, path).Replace('\\', '/');
            var code = SettingsReachabilityTests.WithoutComments(relative, File.ReadAllLines(path));
            callers.AddRange(Enumerable.Repeat(relative, code.Count(l => call.IsMatch(l))));
        }

        Assert.True(files >= 60, $"The App walk found only {files} .cs files; the walk is broken, not the app.");
        Assert.True(call.IsMatch("_tray.ShowToast("), "The call pattern no longer matches an invocation through an object.");

        callers.Sort(StringComparer.Ordinal);
        var expected = new[]
        {
            "src/ROROROblox.App/App.xaml.cs",                    // the one-time language notice
            "src/ROROROblox.App/Discord/AlertDispatcher.cs",     // every alert: destinations, mute, quiet period
            "src/ROROROblox.App/ViewModels/MainViewModel.cs",    // the refused sign-in's balloon, once per refusal
        };
        Assert.Equal(expected, callers.ToArray());
    }
}
