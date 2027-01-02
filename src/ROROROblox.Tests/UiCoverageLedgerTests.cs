using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Xunit;

namespace ROROROblox.Tests;

/// <summary>
/// Holds <c>docs/ui-coverage.json</c> to the tree. The release smoke walks the surfaces that have a
/// route (<c>docs/ui-routes.json</c>), and "it walked every surface" is only worth saying when
/// something keeps the list of surfaces honest. On 2026-12-11 the route file reached 5 of the app's
/// 23 windows and nothing said which 18 were missing or why.
/// <para>
/// The ledger names every window and every shell page with one of five statuses. This fence fails
/// when a window or page exists in the tree and not in the ledger (a new modal cannot join the app
/// without someone deciding how the smoke sees it), when a row says "routed" and its route is
/// missing or skipped, and when a row says it has no route while the route file has one for it.
/// </para>
/// <para>
/// <b>What it does not check:</b> that a route works. Like <see cref="UiRoutesSchemaTests"/>, this
/// reads files; only <c>scripts/smoke-release.ps1</c> against a running build opens a surface.
/// </para>
/// </summary>
public class UiCoverageLedgerTests
{
    private static readonly string[] KnownStatuses =
        { "routed", "needs-control-change", "needs-staged-state", "needs-roblox", "denied" };

    private sealed record Row(string Name, string Status, IReadOnlyList<string> Routes, string Why);

    private static JsonElement Load(string file)
    {
        var root = XamlStyleScanner.FindRepoRoot();
        Assert.NotNull(root);
        var path = Path.Combine(root!, "docs", file);
        Assert.True(File.Exists(path), $"missing: {path}");
        return JsonDocument.Parse(File.ReadAllText(path)).RootElement.Clone();
    }

    private static List<Row> Rows(string section) =>
        Load("ui-coverage.json").GetProperty(section).EnumerateArray()
            .Select(e => new Row(
                e.GetProperty("name").GetString()!,
                e.GetProperty("status").GetString()!,
                e.TryGetProperty("routes", out var r) ? r.EnumerateArray().Select(x => x.GetString()!).ToList() : new List<string>(),
                e.TryGetProperty("why", out var w) ? w.GetString() ?? "" : ""))
            .ToList();

    /// <summary>Route id -> the AutomationId its capture names, for routes the walk really runs.</summary>
    private static Dictionary<string, string> WalkedRoutes() =>
        Load("ui-routes.json").GetProperty("surfaces").EnumerateArray()
            .Where(s => !s.TryGetProperty("skip", out _))
            .ToDictionary(
                s => s.GetProperty("id").GetString()!,
                s => s.GetProperty("capture").TryGetProperty("aid", out var aid) ? aid.GetString() ?? "" : "",
                StringComparer.Ordinal);

    /// <summary>
    /// Every XAML file in the app whose root element is a window. Read from the root element, not
    /// the file name: <c>ConsentSheet.xaml</c> is a window and is not called one.
    /// </summary>
    private static List<string> WindowsInTheTree()
    {
        var rootElement = new Regex(@"\A(?:﻿)?\s*(?:<\?xml[^>]*\?>\s*)?(?:<!--.*?-->\s*)*<(?:\w+:)?(\w+)", RegexOptions.Singleline);
        return XamlStyleScanner.EnumerateAppXamlFiles()
            .Where(f =>
            {
                var m = rootElement.Match(File.ReadAllText(f.FullPath));
                return m.Success && m.Groups[1].Value.EndsWith("Window", StringComparison.Ordinal);
            })
            .Select(f => Path.GetFileNameWithoutExtension(f.FullPath))
            .OrderBy(n => n, StringComparer.Ordinal)
            .ToList();
    }

    private static List<string> PagesInTheTree()
    {
        var dir = XamlStyleScanner.AppSourceDirectory();
        Assert.NotNull(dir);
        var text = File.ReadAllText(Path.Combine(dir!, "Shell", "ShellPage.cs"));
        var body = Regex.Match(text, @"enum\s+ShellPage\s*\{(?<body>[^}]*)\}", RegexOptions.Singleline);
        Assert.True(body.Success, "could not read the ShellPage enum");
        return Regex.Matches(body.Groups["body"].Value, @"^\s*(\w+)\s*,?\s*$", RegexOptions.Multiline)
            .Select(m => m.Groups[1].Value)
            .ToList();
    }

    [Fact]
    public void EveryWindowInTheTreeHasARow_AndEveryRowHasAWindow()
    {
        var tree = WindowsInTheTree();
        var ledger = Rows("windows").Select(r => r.Name).OrderBy(n => n, StringComparer.Ordinal).ToList();

        // Vacuity floor: a scan that found nothing would agree with an empty ledger.
        Assert.True(tree.Count >= 23, $"the scan found {tree.Count} windows; there were 23 on 2026-12-11");
        Assert.Equal(ledger.Count, ledger.Distinct(StringComparer.Ordinal).Count());

        var missing = tree.Except(ledger, StringComparer.Ordinal).ToList();
        var stale = ledger.Except(tree, StringComparer.Ordinal).ToList();
        Assert.True(missing.Count == 0,
            "a window is in the app and not in docs/ui-coverage.json. Add a row and say how the smoke sees it: " + string.Join(", ", missing));
        Assert.True(stale.Count == 0,
            "docs/ui-coverage.json has a row for a window that is not in the app: " + string.Join(", ", stale));
    }

    [Fact]
    public void EveryShellPageHasARow_AndEveryRowHasAPage()
    {
        var tree = PagesInTheTree();
        var ledger = Rows("pages").Select(r => r.Name).ToList();

        Assert.True(tree.Count >= 7, $"the ShellPage enum read as {tree.Count} members; there were 7 on 2026-12-11");
        Assert.Equal(ledger.Count, ledger.Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(tree.OrderBy(n => n, StringComparer.Ordinal), ledger.OrderBy(n => n, StringComparer.Ordinal));
    }

    [Fact]
    public void EveryRowHasAKnownStatus_AndSaysWhyWhenItHasNoRoute()
    {
        foreach (var row in Rows("windows").Concat(Rows("pages")))
        {
            Assert.True(KnownStatuses.Contains(row.Status), $"{row.Name}: unknown status '{row.Status}'");
            if (row.Status == "routed")
            {
                Assert.True(row.Routes.Count > 0, $"{row.Name} is marked routed and names no route");
            }
            else
            {
                Assert.True(row.Routes.Count == 0, $"{row.Name} is marked {row.Status} and still names routes");
                Assert.True(row.Why.Trim().Length >= 20, $"{row.Name} has no route and does not say why");
            }
        }
    }

    [Fact]
    public void ARoutedRowNamesRoutesTheWalkReallyRuns()
    {
        var walked = WalkedRoutes();

        foreach (var row in Rows("windows").Where(r => r.Status == "routed"))
        {
            foreach (var id in row.Routes)
            {
                Assert.True(walked.ContainsKey(id), $"{row.Name} names route {id}, which is missing from docs/ui-routes.json or skipped there");
            }
            // A window is routed when a route's capture is that window, by its AutomationId.
            Assert.True(row.Routes.Any(id => walked[id] == row.Name),
                $"{row.Name} is marked routed, and none of its routes captures a window with that AutomationId");
        }

        foreach (var row in Rows("pages").Where(r => r.Status == "routed"))
        {
            foreach (var id in row.Routes)
            {
                Assert.True(walked.ContainsKey(id), $"page {row.Name} names route {id}, which is missing from docs/ui-routes.json or skipped there");
                Assert.True(walked[id] == "ShellWindow", $"page {row.Name} names route {id}, which does not capture the shell window");
            }
        }
    }

    [Fact]
    public void ARowWithNoRouteReallyHasNone()
    {
        // The other direction: someone adds a route for a window and leaves its row saying there
        // is none. The row is then wrong in the comfortable direction, and the count below lies.
        var captured = WalkedRoutes().Values.ToHashSet(StringComparer.Ordinal);
        foreach (var row in Rows("windows").Where(r => r.Status != "routed"))
        {
            Assert.False(captured.Contains(row.Name),
                $"{row.Name} is marked {row.Status}, and docs/ui-routes.json has a route that captures it. Flip the row.");
        }
    }

    [Fact]
    public void EveryWalkedRouteBelongsToARow()
    {
        var claimed = Rows("windows").Concat(Rows("pages")).SelectMany(r => r.Routes).ToHashSet(StringComparer.Ordinal);
        var unclaimed = WalkedRoutes().Keys.Where(id => !claimed.Contains(id)).ToList();
        Assert.True(unclaimed.Count == 0,
            "docs/ui-routes.json walks a route no row in docs/ui-coverage.json names: " + string.Join(", ", unclaimed));
    }

    [Fact]
    public void TheCountIsRecordedWithItsDirection()
    {
        // 5 windows and 6 pages before 2026-12-11; 6 and 7 after (Import accounts, Known Roblox
        // issues). These move up when a route is added and never down without a line here saying
        // which surface lost its route and why. 25 windows on 2027-01-01: Update Roblox's games-open window;
        // 26 the same day: the offer in front of a batch.
        Assert.Equal(6, Rows("windows").Count(r => r.Status == "routed"));
        Assert.Equal(7, Rows("pages").Count(r => r.Status == "routed"));
        Assert.Equal(26, Rows("windows").Count);
    }
}
