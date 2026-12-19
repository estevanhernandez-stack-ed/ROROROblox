using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using ROROROblox.App.Plugins;
using ROROROblox.Core;
using ROROROblox.Core.StreamerMode;

namespace ROROROblox.Tests;

/// <summary>
/// One bad row costs that row, not the file. Item 3 made a wrong-shape store file read as empty, which
/// kept the app starting but meant the next save wrote that empty list over every good row: one bad
/// favorite lost every favorite. Each non-vault store now keeps the good rows, drops the bad ones, warns
/// once with the file name and the dropped count, and the next save writes the good rows back and nothing
/// else. A missing or null container still reads as empty (the table in <c>StoreWrongShapeTests</c>).
/// Temp folders only, fake values only.
/// </summary>
public sealed class StoreSalvageTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"rororo-salvage-{Guid.NewGuid():N}");

    public StoreSalvageTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch (IOException) { }
    }

    private string P(string name) => Path.Combine(_dir, name);

    private static byte[] Protect(string json) =>
        ProtectedData.Protect(Encoding.UTF8.GetBytes(json), optionalEntropy: null, DataProtectionScope.CurrentUser);

    private static string Warning(CapturingLogger<FavoriteGameStore> log) => Assert.Single(log.Snapshot(), IsShapeWarning);

    // The shape warning, not the line saying the damaged file was set aside before a save (StoreAsideTests).
    private static bool IsShapeWarning(string line) =>
        line.StartsWith("[Warning]", StringComparison.Ordinal) && !line.Contains("set aside as", StringComparison.Ordinal);

    private const string Guid1 = "00000000-0000-0000-0000-000000000001";
    private const string Guid2 = "00000000-0000-0000-0000-000000000002";

    // ---- plugin-updates.json ----

    private const string GoodUpdateRow = """{"checkedAtUtc":"2026-12-13T08:00:00+00:00","seenVersion":"0.13.1","outcome":"newer"}""";

    [Theory]
    [InlineData("null")]
    [InlineData("42")]
    [InlineData("[1]")]
    [InlineData("""{"checkedAtUtc":"not a date","seenVersion":"1","outcome":"newer"}""")]
    [InlineData("""{"checkedAtUtc":"2026-12-13T08:00:00+00:00","outcome":7}""")]
    [InlineData("""{"checkedAtUtc":"2026-12-13T08:00:00+00:00","outcome":"surprise"}""")]
    [InlineData("""{"seenVersion":"1","outcome":"newer"}""")]
    public async Task PluginUpdates_OneBadRow_KeepsTheGoodRow_AndWarnsOnceWithTheFileName(string badRow)
    {
        File.WriteAllText(P("pu.json"), $$$"""{"version":1,"plugins":{"good.one":{{{GoodUpdateRow}}},"bad.one":{{{badRow}}}}}""");
        var log = new CapturingLogger<ROROROblox.Core.Plugins.PluginUpdateStore>();
        using var store = new ROROROblox.Core.Plugins.PluginUpdateStore(P("pu.json"), log);

        var rows = await store.ReadAsync();
        await store.ReadAsync();

        var kept = Assert.Single(rows);
        Assert.Equal("good.one", kept.Key);
        Assert.Equal("0.13.1", kept.Value.SeenVersion);
        Assert.Equal("newer", kept.Value.Outcome);
        var warning = Assert.Single(log.Snapshot(), IsShapeWarning);
        Assert.Contains("pu.json", warning);
        Assert.Contains("1 ", warning);
        Assert.DoesNotContain(_dir, warning);
    }

    [Fact]
    public async Task PluginUpdates_TheNextSaveWritesOnlyGoodRows_AndNoAddress()
    {
        File.WriteAllText(P("pu.json"), $$$"""{"version":1,"plugins":{"good.one":{{{GoodUpdateRow}}},"bad.one":null}}""");
        using var store = new ROROROblox.Core.Plugins.PluginUpdateStore(P("pu.json"));

        await store.SaveRowAsync("other.one", new ROROROblox.Core.Plugins.PluginUpdateRow
        {
            CheckedAtUtc = new DateTimeOffset(2026, 12, 13, 9, 0, 0, TimeSpan.Zero),
            Outcome = "current",
            SeenVersion = "1.0.0",
        });

        using var doc = JsonDocument.Parse(File.ReadAllText(P("pu.json")));
        var plugins = doc.RootElement.GetProperty("plugins").EnumerateObject().Select(p => p.Name).Order().ToList();
        Assert.Equal(["good.one", "other.one"], plugins);
        Assert.DoesNotContain("http", File.ReadAllText(P("pu.json")), StringComparison.OrdinalIgnoreCase);
    }

    // ---- favorites ----

    private const string GoodFavorite = """{"placeId":10,"universeId":1,"name":"Good","thumbnailUrl":"","isDefault":false,"addedAt":"2026-01-01T00:00:00+00:00"}""";

    [Theory]
    [InlineData("null")]
    [InlineData("""{"placeId":5}""")] // a row with no name
    // A row that is not an object, or one with a field of the wrong type, used to throw out of the
    // whole-file read, and the catch returned an empty list with no log line (found 2026-12-11 by a
    // staged break in the release smoke: one junk row emptied Saved games).
    [InlineData("42")]
    [InlineData("\"text\"")]
    [InlineData("[1]")]
    [InlineData("true")]
    [InlineData("""{"placeId":"not a number","universeId":1,"name":"Bad","thumbnailUrl":"","isDefault":false,"addedAt":"2026-01-01T00:00:00+00:00"}""")]
    [InlineData("""{"placeId":6,"universeId":1,"name":"Bad","thumbnailUrl":"","isDefault":"yes","addedAt":"2026-01-01T00:00:00+00:00"}""")]
    [InlineData("""{"placeId":6,"universeId":1,"name":"Bad","thumbnailUrl":"","isDefault":false,"addedAt":"not a date"}""")]
    public async Task Favorites_OneBadRow_KeepsTheGoodRow_AndTheNextSaveWritesOnlyGoodRows(string badRow)
    {
        File.WriteAllText(P("f.json"), $$"""{"version":1,"favorites":[{{GoodFavorite}},{{badRow}}]}""");
        var log = new CapturingLogger<FavoriteGameStore>();
        using var store = new FavoriteGameStore(P("f.json"), log);

        var list = await store.ListAsync();
        Assert.Equal("Good", Assert.Single(list).Name);

        await store.AddAsync(20, 2, "Second", "t");

        using var doc = JsonDocument.Parse(File.ReadAllText(P("f.json")));
        var rows = doc.RootElement.GetProperty("favorites").EnumerateArray().ToList();
        Assert.Equal(["Good", "Second"], rows.Select(r => r.GetProperty("name").GetString()));
        var warning = Warning(log);
        Assert.Contains("f.json", warning);
        Assert.Contains("1 ", warning);
        Assert.DoesNotContain(_dir, warning);
    }

    [Fact]
    public async Task Favorites_SeveralBadRows_WarnOnceWithTheCount()
    {
        File.WriteAllText(P("f.json"), $$"""{"version":1,"favorites":[null,{{GoodFavorite}},{"placeId":5},null]}""");
        var log = new CapturingLogger<FavoriteGameStore>();
        using var store = new FavoriteGameStore(P("f.json"), log);

        await store.ListAsync();
        await store.ListAsync();
        await store.GetDefaultAsync();

        Assert.Contains("3 ", Warning(log));
    }

    [Theory]
    [InlineData("""{"version":1}""")]
    [InlineData("""{"version":1,"favorites":null}""")]
    [InlineData("null")]
    public async Task Favorites_MissingOrNullContainer_StillReadsAsEmpty(string shape)
    {
        File.WriteAllText(P("f.json"), shape);
        using var store = new FavoriteGameStore(P("f.json"));
        Assert.Empty(await store.ListAsync());
    }

    [Theory]
    [InlineData("""{"version":1,"favorites":42}""")]
    [InlineData("""{"version":1,"favorites":{"0":{"placeId":10,"name":"Good"}}}""")]
    [InlineData("[]")]
    [InlineData("42")]
    public async Task Favorites_AListThatIsNotAList_ReadsAsEmpty_AndSaysSoOnce(string shape)
    {
        File.WriteAllText(P("f.json"), shape);
        var log = new CapturingLogger<FavoriteGameStore>();
        using var store = new FavoriteGameStore(P("f.json"), log);

        Assert.Empty(await store.ListAsync());
        Assert.Empty(await store.ListAsync());

        Assert.Contains("f.json", Warning(log));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("""{"version":1,"favorites":[{"placeId":10,"name":"Good"}""")] // cut short
    public async Task Favorites_AFileThatIsNotJson_ReadsAsEmpty_AndSaysSoOnce(string content)
    {
        // It read as empty before too, and said nothing: the next save then replaced the file and the
        // log had no line to explain where the saved games went.
        File.WriteAllText(P("f.json"), content);
        var log = new CapturingLogger<FavoriteGameStore>();
        using var store = new FavoriteGameStore(P("f.json"), log);

        Assert.Empty(await store.ListAsync());
        Assert.Empty(await store.ListAsync());

        var warning = Warning(log);
        Assert.Contains("f.json", warning);
        Assert.DoesNotContain(_dir, warning);
        Assert.DoesNotContain("Good", warning);
    }

    [Fact]
    public async Task Favorites_AByteOrderMark_IsNotDamage()
    {
        // What Windows PowerShell's Set-Content -Encoding UTF8 and Notepad's "UTF-8 with BOM" write.
        var bytes = new byte[] { 0xEF, 0xBB, 0xBF }.Concat(Encoding.UTF8.GetBytes($$"""{"version":1,"favorites":[{{GoodFavorite}}]}""")).ToArray();
        File.WriteAllBytes(P("f.json"), bytes);
        var log = new CapturingLogger<FavoriteGameStore>();
        using var store = new FavoriteGameStore(P("f.json"), log);

        Assert.Equal("Good", Assert.Single(await store.ListAsync()).Name);
        Assert.Empty(log.Snapshot());
    }

    [Theory]
    [InlineData("\"one\"")]
    [InlineData("null")]
    [InlineData("1.5")]
    public async Task Favorites_AVersionOfTheWrongType_DoesNotCostTheRows(string version)
    {
        File.WriteAllText(P("f.json"), $$"""{"version":{{version}},"favorites":[{{GoodFavorite}}]}""");
        using var store = new FavoriteGameStore(P("f.json"));

        Assert.Equal("Good", Assert.Single(await store.ListAsync()).Name);
    }

    [Fact]
    public async Task Favorites_AVersionALaterBuildWrote_IsWrittenBack()
    {
        File.WriteAllText(P("f.json"), $$"""{"version":2,"favorites":[{{GoodFavorite}}]}""");
        using var store = new FavoriteGameStore(P("f.json"));

        await store.AddAsync(20, 2, "Second", "t");

        using var doc = JsonDocument.Parse(File.ReadAllText(P("f.json")));
        Assert.Equal(2, doc.RootElement.GetProperty("version").GetInt32());
        Assert.Equal(2, doc.RootElement.GetProperty("favorites").GetArrayLength());
    }

    [Fact]
    public async Task Favorites_EveryFieldOfAGoodRow_SurvivesTheRowByRowRead()
    {
        // The read went from one typed pass over the file to one typed pass per row. A full row,
        // optional fields included, must come back exactly as a save wrote it.
        using (var writer = new FavoriteGameStore(P("f.json")))
        {
            await writer.AddAsync(10, 1, "Plain", "https://example.invalid/a.png");
            await writer.AddAsync(20, 2, "Renamed", "https://example.invalid/b.png");
            await writer.UpdateLocalNameAsync(20, "My name for it");
            await writer.SetDefaultAsync(20);
        }
        var before = File.ReadAllText(P("f.json"));
        var log = new CapturingLogger<FavoriteGameStore>();
        using var store = new FavoriteGameStore(P("f.json"), log);

        var list = await store.ListAsync();
        Assert.Equal([10L, 20L], list.Select(f => f.PlaceId));
        Assert.Equal("My name for it", list[1].LocalName);
        Assert.True(list[1].IsDefault);
        await store.UpdateLocalNameAsync(10, "x");
        await store.UpdateLocalNameAsync(10, null);

        Assert.Equal(before, File.ReadAllText(P("f.json")));
        Assert.Empty(log.Snapshot());
    }

    // ---- private servers ----

    private static string GoodServer(string guid, string code) =>
        $$"""{"id":"{{guid}}","placeId":5,"code":"{{code}}","codeKind":0,"name":"Srv","placeName":"P","thumbnailUrl":"","addedAt":"2026-01-01T00:00:00+00:00"}""";

    [Fact]
    public async Task PrivateServers_NullRowAndUnreconstructableRow_AreDropped_AndTheGoodRowsSurviveASave()
    {
        File.WriteAllText(P("ps.json"),
            $$"""{"version":1,"servers":[{{GoodServer(Guid1, "code-a")}},null,{"placeId":5},{{GoodServer(Guid2, "code-b")}}]}""");
        var log = new CapturingLogger<PrivateServerStore>();
        using var store = new PrivateServerStore(P("ps.json"), log);

        Assert.Equal(["code-a", "code-b"], (await store.ListAsync()).Select(s => s.Code));

        await store.AddAsync(7, "code-c", PrivateServerCodeKind.LinkCode, "n", "p", "t");

        using var doc = JsonDocument.Parse(File.ReadAllText(P("ps.json")));
        Assert.Equal(3, doc.RootElement.GetProperty("servers").GetArrayLength());
        var warning = Assert.Single(log.Snapshot(), IsShapeWarning);
        Assert.Contains("ps.json", warning);
        Assert.Contains("2 ", warning);
    }

    [Theory]
    [InlineData("42")]
    [InlineData("\"text\"")]
    [InlineData("[1]")]
    [InlineData("""{"id":"not a guid","placeId":5,"code":"code-x","codeKind":0,"name":"Srv"}""")]
    [InlineData("""{"id":"00000000-0000-0000-0000-000000000009","placeId":"five","code":"code-x","codeKind":0}""")]
    public async Task PrivateServers_ARowOfTheWrongType_CostsThatRow_NotTheFile(string badRow)
    {
        File.WriteAllText(P("ps.json"),
            $$"""{"version":1,"servers":[{{GoodServer(Guid1, "code-a")}},{{badRow}},{{GoodServer(Guid2, "code-b")}}]}""");
        var log = new CapturingLogger<PrivateServerStore>();
        using var store = new PrivateServerStore(P("ps.json"), log);

        Assert.Equal(["code-a", "code-b"], (await store.ListAsync()).Select(s => s.Code));

        await store.AddAsync(7, "code-c", PrivateServerCodeKind.LinkCode, "n", "p", "t");

        using var doc = JsonDocument.Parse(File.ReadAllText(P("ps.json")));
        Assert.Equal(3, doc.RootElement.GetProperty("servers").GetArrayLength());
        var warning = Assert.Single(log.Snapshot(), IsShapeWarning);
        Assert.Contains("ps.json", warning);
        Assert.Contains("1 ", warning);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("""{"version":1,"servers":42}""")]
    public async Task PrivateServers_AFileWithNoReadableList_ReadsAsEmpty_AndSaysSoOnce(string content)
    {
        File.WriteAllText(P("ps.json"), content);
        var log = new CapturingLogger<PrivateServerStore>();
        using var store = new PrivateServerStore(P("ps.json"), log);

        Assert.Empty(await store.ListAsync());
        Assert.Empty(await store.ListAsync());

        Assert.Contains("ps.json", Assert.Single(log.Snapshot(), IsShapeWarning));
    }

    // ---- session history ----

    private static string Session(string id, string name) =>
        $$"""{"id":"{{id}}","accountId":"{{Guid1}}","accountDisplayName":"{{name}}","isPrivateServer":false,"launchedAtUtc":"2026-01-01T00:00:00+00:00"}""";

    [Fact]
    public async Task SessionHistory_OneBadSession_KeepsTheRest_AndASaveWritesOnlyGoodRows()
    {
        File.WriteAllText(P("h.json"),
            $$"""{"version":1,"sessions":[{{Session(Guid1, "One")}},null,{"id":"{{Guid2}}"},{{Session(Guid2, "Two")}}]}""");
        var log = new CapturingLogger<SessionHistoryStore>();
        using var store = new SessionHistoryStore(P("h.json"), log);

        var sessions = await store.ListAsync();
        Assert.Equal(2, sessions.Count);

        await store.AddAsync(new LaunchSession(Guid.NewGuid(), Guid.NewGuid(), "Three", null, null, null, false, DateTimeOffset.UtcNow, null, null));

        using var doc = JsonDocument.Parse(File.ReadAllText(P("h.json")));
        var rows = doc.RootElement.GetProperty("sessions").EnumerateArray().ToList();
        Assert.Equal(3, rows.Count);
        Assert.All(rows, r => Assert.Equal(JsonValueKind.Object, r.ValueKind));
        var warning = Assert.Single(log.Snapshot(), IsShapeWarning);
        Assert.Contains("h.json", warning);
        Assert.Contains("2 ", warning);
    }

    [Theory]
    [InlineData("42")]
    [InlineData("\"text\"")]
    [InlineData("[1]")]
    [InlineData("""{"id":"not a guid","accountId":"00000000-0000-0000-0000-000000000001","accountDisplayName":"Bad","isPrivateServer":false,"launchedAtUtc":"2026-01-01T00:00:00+00:00"}""")]
    [InlineData("""{"id":"00000000-0000-0000-0000-000000000009","accountId":"00000000-0000-0000-0000-000000000001","accountDisplayName":"Bad","isPrivateServer":false,"launchedAtUtc":"not a date"}""")]
    public async Task SessionHistory_ARowOfTheWrongType_CostsThatRow_NotTheHistory(string badRow)
    {
        File.WriteAllText(P("h.json"),
            $$"""{"version":1,"sessions":[{{Session(Guid1, "One")}},{{badRow}},{{Session(Guid2, "Two")}}]}""");
        var log = new CapturingLogger<SessionHistoryStore>();
        using var store = new SessionHistoryStore(P("h.json"), log);

        Assert.Equal(["One", "Two"], (await store.ListAsync()).Select(s => s.AccountDisplayName).OrderBy(n => n));

        await store.AddAsync(new LaunchSession(Guid.NewGuid(), Guid.NewGuid(), "Three", null, null, null, false, DateTimeOffset.UtcNow, null, null));

        using var doc = JsonDocument.Parse(File.ReadAllText(P("h.json")));
        Assert.Equal(3, doc.RootElement.GetProperty("sessions").GetArrayLength());
        var warning = Assert.Single(log.Snapshot(), IsShapeWarning);
        Assert.Contains("h.json", warning);
        Assert.Contains("1 ", warning);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("""{"version":1,"sessions":42}""")]
    public async Task SessionHistory_AFileWithNoReadableList_ReadsAsEmpty_AndSaysSoOnce(string content)
    {
        File.WriteAllText(P("h.json"), content);
        var log = new CapturingLogger<SessionHistoryStore>();
        using var store = new SessionHistoryStore(P("h.json"), log);

        Assert.Empty(await store.ListAsync());
        Assert.Empty(await store.ListAsync());

        Assert.Contains("h.json", Assert.Single(log.Snapshot(), IsShapeWarning));
    }

    [Fact]
    public async Task SessionHistory_ARowWhoseReasonThisBuildDoesNotKnow_IsKeptWhole_AndSurvivesASave()
    {
        // A word a later build wrote (or someone typed) is not damage: the row is good, the History
        // page says nothing for it, and saving does not strip it.
        var known = Session(Guid1, "One")[..^1] + ""","landingReason":"disconnected-after-check","landingCode":278}""";
        var unknown = Session(Guid2, "Two")[..^1] + ""","landingReason":"from-a-later-build","landingCode":9}""";
        File.WriteAllText(P("h.json"), $$"""{"version":1,"sessions":[{{known}},{{unknown}}]}""");
        var log = new CapturingLogger<SessionHistoryStore>();
        using var store = new SessionHistoryStore(P("h.json"), log);

        var sessions = await store.ListAsync();
        Assert.Equal(2, sessions.Count);
        Assert.Equal(("disconnected-after-check", 278), (sessions[0].LandingReason, sessions[0].LandingCode));
        Assert.Equal(("from-a-later-build", 9), (sessions[1].LandingReason, sessions[1].LandingCode));
        Assert.Null(ROROROblox.Core.Diagnostics.SessionLanding.ToState(sessions[1].LandingReason, sessions[1].LandingCode));

        await store.AddAsync(new LaunchSession(Guid.NewGuid(), Guid.NewGuid(), "Three", null, null, null, false, DateTimeOffset.UtcNow, null, null));

        using var reopened = new SessionHistoryStore(P("h.json"));
        Assert.Contains(await reopened.ListAsync(), s => s.LandingReason == "from-a-later-build" && s.LandingCode == 9);
        Assert.DoesNotContain(log.Snapshot(), IsShapeWarning);
    }

    // ---- session stats: salvage at each level ----

    [Fact]
    public async Task SessionStats_ABadAccountAndABadGame_AreDropped_AndEveryOtherLevelSurvives()
    {
        File.WriteAllText(P("st.json"), $$$"""
            {"accounts":{"{{{Guid1}}}":{"launches":4},"{{{Guid2}}}":null},
             "games":{"1":{"launches":2},"2":null},
             "days":{"2026-01-01":{"launches":1}},
             "months":{"2025-12":{"launches":9,"daysPlayed":3}},
             "peakConcurrentAlts":6}
            """);
        var log = new CapturingLogger<SessionStatsStore>();
        using var store = new SessionStatsStore(P("st.json"), log);

        var stats = await store.ReadAsync();

        Assert.Equal(4, Assert.Single(stats.Accounts).Value.Launches);
        Assert.Equal(2, Assert.Single(stats.Games).Value.Launches);
        Assert.Single(stats.Days);
        Assert.Single(stats.Months);
        Assert.Equal(6, stats.PeakConcurrentAlts);

        await store.ApplyAsync(new StatsEvent.ConcurrencyObserved(7));

        using var doc = JsonDocument.Parse(File.ReadAllText(P("st.json")));
        Assert.Equal(1, doc.RootElement.GetProperty("accounts").EnumerateObject().Count());
        Assert.Equal(1, doc.RootElement.GetProperty("games").EnumerateObject().Count());
        Assert.Equal(7, doc.RootElement.GetProperty("peakConcurrentAlts").GetInt32());
        var warning = Assert.Single(log.Snapshot(), IsShapeWarning);
        Assert.Contains("st.json", warning);
        Assert.Contains("2 ", warning);
    }

    [Fact]
    public async Task SessionStats_ANullSection_IsEmpty_AndTheOtherSectionsAreKept()
    {
        File.WriteAllText(P("st.json"), """{"accounts":null,"months":{"2025-12":{"launches":9,"daysPlayed":3}}}""");
        using var store = new SessionStatsStore(P("st.json"));

        var stats = await store.ReadAsync();

        Assert.Empty(stats.Accounts);
        Assert.Equal(9, Assert.Single(stats.Months).Value.Launches);
    }

    // An entry present but holding a value of the wrong type threw out of the one typed read of the whole
    // file, and the catch returned an empty rollup with no log line: the next session end wrote that empty
    // rollup over every total (found 2026-12-12, store-damage-aside item 2).
    [Theory]
    [InlineData("accounts", $$$"""{"{{{Guid2}}}":{"launches":"four"}}""")]
    [InlineData("accounts", """{"not-a-guid":{"launches":1}}""")]
    [InlineData("accounts", $$$"""{"{{{Guid2}}}":42}""")]
    [InlineData("games", """{"2":{"launches":1,"lastPlayedUtc":"not a date"}}""")]
    [InlineData("games", """{"two":{"launches":1}}""")]
    [InlineData("days", """{"2026-01-02":{"uptimeTicks":"long"}}""")]
    [InlineData("months", """{"2025-11":{"daysPlayed":true}}""")]
    public async Task SessionStats_AWrongTypedEntry_CostsThatEntry_AndTheNextSaveKeepsTheRest(string section, string badSection)
    {
        // Every section holds one good entry; the section under test also holds the bad one.
        var sections = new Dictionary<string, string>
        {
            ["accounts"] = $$$"""{"{{{Guid1}}}":{"launches":4}}""",
            ["games"] = """{"1":{"launches":2}}""",
            ["days"] = """{"2026-01-01":{"launches":1}}""",
            ["months"] = """{"2025-12":{"launches":9,"daysPlayed":3}}""",
        };
        sections[section] = sections[section][..^1] + "," + badSection[1..];
        File.WriteAllText(P("st.json"), "{" + string.Join(",", sections.Select(kv => $"\"{kv.Key}\":{kv.Value}")) + ""","peakConcurrentAlts":6,"backfilled":true}""");
        var log = new CapturingLogger<SessionStatsStore>();
        using var store = new SessionStatsStore(P("st.json"), log);

        var stats = await store.ReadAsync();

        Assert.Equal(4, Assert.Single(stats.Accounts).Value.Launches);
        Assert.Equal(2, Assert.Single(stats.Games).Value.Launches);
        Assert.Single(stats.Days);
        Assert.Single(stats.Months);
        Assert.Equal(6, stats.PeakConcurrentAlts);
        var warning = Assert.Single(log.Snapshot(), IsShapeWarning);
        Assert.Contains("st.json", warning);
        Assert.Contains("1 ", warning);
        Assert.DoesNotContain(_dir, warning);

        await store.ApplyAsync(new StatsEvent.ConcurrencyObserved(7));

        using var reopened = new SessionStatsStore(P("st.json"));
        var after = await reopened.ReadAsync();
        Assert.Equal(4, Assert.Single(after.Accounts).Value.Launches);
        Assert.Single(after.Games);
        Assert.Single(after.Days);
        Assert.Single(after.Months);
        Assert.Equal(7, after.PeakConcurrentAlts);
        Assert.True(after.Backfilled);
    }

    [Fact]
    public async Task SessionStats_ASectionThatIsNotAnObject_IsEmpty_AndTheOtherSectionsAreKept()
    {
        File.WriteAllText(P("st.json"), """{"days":42,"months":{"2025-12":{"launches":9,"daysPlayed":3}},"peakConcurrentAlts":5}""");
        var log = new CapturingLogger<SessionStatsStore>();
        using var store = new SessionStatsStore(P("st.json"), log);

        var stats = await store.ReadAsync();

        Assert.Empty(stats.Days);
        Assert.Equal(9, Assert.Single(stats.Months).Value.Launches);
        Assert.Equal(5, stats.PeakConcurrentAlts);
        Assert.Single(log.Snapshot(), l => IsShapeWarning(l) && l.Contains("st.json"));
    }

    [Fact]
    public async Task SessionStats_AWrongTypedRecord_CostsTheRecords_NotTheSections_AndDoesNotReopenTheBackfill()
    {
        // The backfill replays the surviving history into the rollup when its latch is off. A rollup that
        // kept its totals but lost the latch with the records would count those sessions twice.
        File.WriteAllText(P("st.json"), $$$"""
            {"accounts":{"{{{Guid1}}}":{"launches":4}},
             "months":{"2025-12":{"launches":9,"daysPlayed":3}},
             "peakConcurrentAlts":"six","backfilled":true}
            """);
        var log = new CapturingLogger<SessionStatsStore>();
        using var store = new SessionStatsStore(P("st.json"), log);

        var stats = await store.ReadAsync();

        Assert.Equal(4, Assert.Single(stats.Accounts).Value.Launches);
        Assert.Single(stats.Months);
        Assert.Equal(0, stats.PeakConcurrentAlts);
        Assert.True(stats.Backfilled);
        Assert.Single(log.Snapshot(), l => IsShapeWarning(l) && l.Contains("st.json"));
    }

    [Fact]
    public async Task SessionStats_AWrongTypedRecord_InAFileWithNoRows_LeavesTheBackfillToRun()
    {
        File.WriteAllText(P("st.json"), """{"peakConcurrentAlts":"six","backfilled":true}""");
        using var store = new SessionStatsStore(P("st.json"));

        Assert.False((await store.ReadAsync()).Backfilled);
    }

    [Fact]
    public async Task SessionStats_NotJson_ReadsAsEmpty_AndSaysSoOnce()
    {
        File.WriteAllText(P("session-stats.json"), """{"accounts":{"00000000-0000-0000-0000-0000""");
        var log = new CapturingLogger<SessionStatsStore>();
        using var store = new SessionStatsStore(P("session-stats.json"), log);

        Assert.Empty((await store.ReadAsync()).Accounts);
        await store.ReadAsync();

        var warning = Assert.Single(log.Snapshot(), IsShapeWarning);
        Assert.Contains("session-stats.json", warning);
        Assert.Contains("could not be read as JSON", warning);
        Assert.DoesNotContain(_dir, warning);
    }

    [Fact]
    public async Task SessionStats_AByteOrderMark_IsNotDamage()
    {
        File.WriteAllText(P("st.json"), $$$$"""{"accounts":{"{{{{Guid1}}}}":{"launches":4}}}""", new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        var log = new CapturingLogger<SessionStatsStore>();
        using var store = new SessionStatsStore(P("st.json"), log);

        Assert.Equal(4, Assert.Single((await store.ReadAsync()).Accounts).Value.Launches);
        Assert.Empty(log.Snapshot());
    }

    // ---- streamer identities ----

    [Fact]
    public async Task Streamer_ABadEntry_IsDropped_AndTheGoodEntriesSurviveASave()
    {
        File.WriteAllText(P("s.dat"), """{"a":{"FakeName":"Alpha","FakeAvatarId":"1"},"b":null,"c":{},"d":{"FakeName":"Delta","FakeAvatarId":"4"}}""");
        var log = new CapturingLogger<FileStreamerIdentityStore>();
        var store = new FileStreamerIdentityStore(P("s.dat"), log);

        var all = await store.LoadAllAsync();
        Assert.Equal(["a", "d"], all.Keys.OrderBy(k => k));

        await store.SaveAsync("e", new StreamerIdentity("Echo", "5"));

        using var doc = JsonDocument.Parse(File.ReadAllText(P("s.dat")));
        Assert.Equal(["a", "d", "e"], doc.RootElement.EnumerateObject().Select(p => p.Name).OrderBy(n => n));
        var warning = Assert.Single(log.Snapshot(), IsShapeWarning);
        Assert.Contains("s.dat", warning);
        Assert.Contains("2 ", warning);
    }

    // An entry with a field of the wrong type threw out of the one typed read; both callers caught it and
    // returned an empty map, silently, so the next friend to get an invented name was the only one left in
    // the file, and every other friend got a new name on the next stream (2026-12-12, item 3).
    [Theory]
    [InlineData("""{"FakeName":"Bravo","FakeAvatarId":5}""")]
    [InlineData("""{"FakeName":["Bravo"],"FakeAvatarId":"2"}""")]
    [InlineData("42")]
    [InlineData("\"Bravo\"")]
    public async Task Streamer_AWrongTypedEntry_CostsThatEntry_AndTheNextSaveKeepsTheRest(string bad)
    {
        File.WriteAllText(P("s.dat"), $$$"""{"a":{"FakeName":"Alpha","FakeAvatarId":"1"},"b":{{{bad}}},"c":{"FakeName":"Charlie","FakeAvatarId":"3"}}""");
        var log = new CapturingLogger<FileStreamerIdentityStore>();
        var store = new FileStreamerIdentityStore(P("s.dat"), log);

        Assert.Equal(["a", "c"], (await store.LoadAllAsync()).Keys.OrderBy(k => k));

        await store.SaveAsync("e", new StreamerIdentity("Echo", "5"));

        var after = await new FileStreamerIdentityStore(P("s.dat")).LoadAllAsync();
        Assert.Equal(["a", "c", "e"], after.Keys.OrderBy(k => k));
        Assert.Equal("Alpha", after["a"].FakeName);
        var warning = Assert.Single(log.Snapshot(), IsShapeWarning);
        Assert.Contains("s.dat", warning);
        Assert.Contains("1 ", warning);
        Assert.DoesNotContain(_dir, warning);
    }

    [Fact]
    public async Task Streamer_NotJson_ReadsAsEmpty_AndSaysSoOnce()
    {
        File.WriteAllText(P("streamer-identities.dat"), """{"a":{"FakeName":"Al""");
        var log = new CapturingLogger<FileStreamerIdentityStore>();
        var store = new FileStreamerIdentityStore(P("streamer-identities.dat"), log);

        Assert.Empty(await store.LoadAllAsync());
        Assert.Empty(await store.LoadAllAsync());

        var warning = Assert.Single(log.Snapshot(), IsShapeWarning);
        Assert.Contains("streamer-identities.dat", warning);
        Assert.Contains("could not be read as JSON", warning);
        Assert.DoesNotContain(_dir, warning);
    }

    [Fact]
    public async Task Streamer_AByteOrderMark_IsNotDamage()
    {
        File.WriteAllText(P("s.dat"), """{"a":{"FakeName":"Alpha","FakeAvatarId":"1"}}""", new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        var log = new CapturingLogger<FileStreamerIdentityStore>();

        Assert.Single(await new FileStreamerIdentityStore(P("s.dat"), log).LoadAllAsync());
        Assert.Empty(log.Snapshot());
    }

    [Fact]
    public async Task Streamer_ASaveLeavesNoTempFile_AndAStaleOneDoesNotStopIt()
    {
        // A save cut short by a crash used to leave half a file in place, which then read as empty and was
        // replaced by the next save with one entry. The save now goes through <file>.tmp and a rename.
        File.WriteAllText(P("s.dat.tmp"), "half a file from a save that was cut short");
        var store = new FileStreamerIdentityStore(P("s.dat"));

        await store.SaveAsync("a", new StreamerIdentity("Alpha", "1"));
        await store.SaveAsync("b", new StreamerIdentity("Bravo", "2"));

        Assert.False(File.Exists(P("s.dat.tmp")));
        Assert.Equal(["a", "b"], (await store.LoadAllAsync()).Keys.OrderBy(k => k));
    }

    [Fact]
    public void Streamer_SaveWritesATempFileAndRenamesIt_NeverTheFileInPlace()
    {
        var source = File.ReadAllText(Path.Combine(XamlStyleScanner.FindRepoRoot(), "src", "ROROROblox.Core", "StreamerMode", "FileStreamerIdentityStore.cs"));

        Assert.DoesNotContain("WriteAllTextAsync(_path", source, StringComparison.Ordinal);
        Assert.Contains("AtomicFile.MoveAsync(", source, StringComparison.Ordinal); // the rename, retried (1.46)
    }

    // ---- game icon cache ----

    [Fact]
    public void GameIcons_ANullRow_CostsThatIcon_AndTheRestOfTheCacheIsKept()
    {
        File.WriteAllText(P("icons.json"), """{"version":1,"games":{"1":{"name":"One","universeId":9,"iconUrl":"u","fetchedAtUtc":"2026-01-01T00:00:00+00:00"},"2":null}}""");
        var log = new CapturingLogger<GameIconCache>();
        var cache = new GameIconCache(new NoApi(), P("icons.json"), log: log);

        Assert.Equal("One", cache.TryGet(1)?.Name);
        Assert.Null(cache.TryGet(2));
        var warning = Assert.Single(log.Snapshot(), IsShapeWarning);
        Assert.Contains("icons.json", warning);
        Assert.Contains("1 ", warning);
    }

    [Fact]
    public async Task GameIcons_AResolveAfterASalvagedLoad_WritesTheGoodRowsBack()
    {
        File.WriteAllText(P("icons.json"), """{"version":1,"games":{"1":{"name":"One","universeId":9,"iconUrl":"u","fetchedAtUtc":"2026-01-01T00:00:00+00:00"},"2":null}}""");
        var cache = new GameIconCache(new ResolvingApi(), P("icons.json"));
        Assert.NotNull(cache.TryGet(1));

        await cache.ResolveAsync(3);

        using var doc = JsonDocument.Parse(File.ReadAllText(P("icons.json")));
        Assert.Equal(["1", "3"], doc.RootElement.GetProperty("games").EnumerateObject().Select(p => p.Name).OrderBy(n => n));
    }

    // An entry with a field of the wrong type, a key that is not a place id, or a byte order mark threw out
    // of the one typed read, and the whole cache started empty with a line at Debug only (2026-12-12, item 4).
    [Theory]
    [InlineData("\"2\"", """{"name":"Two","universeId":"nine","iconUrl":"u","fetchedAtUtc":"2026-01-01T00:00:00+00:00"}""")]
    [InlineData("\"2\"", """{"name":"Two","universeId":9,"iconUrl":"u","fetchedAtUtc":"yesterday"}""")]
    [InlineData("\"two\"", """{"name":"Two","universeId":9,"iconUrl":"u","fetchedAtUtc":"2026-01-01T00:00:00+00:00"}""")]
    [InlineData("\"2\"", "42")]
    public async Task GameIcons_AWrongTypedEntry_CostsThatIcon_AndTheNextResolveKeepsTheRest(string key, string bad)
    {
        File.WriteAllText(P("icons.json"), $$$"""{"version":1,"games":{"1":{"name":"One","universeId":9,"iconUrl":"u","fetchedAtUtc":"2026-01-01T00:00:00+00:00"},{{{key}}}:{{{bad}}}}}""");
        var log = new CapturingLogger<GameIconCache>();
        var cache = new GameIconCache(new ResolvingApi(), P("icons.json"), log: log);

        Assert.Equal("One", cache.TryGet(1)?.Name);
        Assert.Null(cache.TryGet(2));
        var warning = Assert.Single(log.Snapshot(), IsShapeWarning);
        Assert.Contains("icons.json", warning);
        Assert.Contains("1 ", warning);
        Assert.DoesNotContain(_dir, warning);

        await cache.ResolveAsync(3);

        using var doc = JsonDocument.Parse(File.ReadAllText(P("icons.json")));
        Assert.Equal(["1", "3"], doc.RootElement.GetProperty("games").EnumerateObject().Select(p => p.Name).OrderBy(n => n));
    }

    [Fact]
    public void GameIcons_AByteOrderMark_IsNotDamage()
    {
        File.WriteAllText(P("icons.json"), """{"version":1,"games":{"1":{"name":"One","universeId":9,"iconUrl":"u","fetchedAtUtc":"2026-01-01T00:00:00+00:00"}}}""", new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        var log = new CapturingLogger<GameIconCache>();

        Assert.Equal("One", new GameIconCache(new NoApi(), P("icons.json"), log: log).TryGet(1)?.Name);
        Assert.Empty(log.Snapshot());
    }

    [Fact]
    public void GameIcons_NotJson_IsAnEmptyCache_AndSaysSoOnceAtWarning()
    {
        File.WriteAllText(P("game-icons.json"), """{"version":1,"games":{"1":{"na""");
        var log = new CapturingLogger<GameIconCache>();
        var cache = new GameIconCache(new NoApi(), P("game-icons.json"), log: log);

        Assert.Null(cache.TryGet(1));
        Assert.Null(cache.TryGet(2));

        var warning = Assert.Single(log.Snapshot(), IsShapeWarning);
        Assert.Contains("game-icons.json", warning);
        Assert.Contains("could not be read as JSON", warning);
        Assert.DoesNotContain(_dir, warning);
    }

    // ---- settings ----

    // One typed read of the whole file: one setting of the wrong type threw, the catch returned every
    // default with no log line, and the next change wrote the defaults over every setting (found
    // 2026-12-12; the owner's word to build it the same morning).
    private const string GoodSettings = "\"version\":1,\"compactMode\":true,\"idleWarnThresholdMinutes\":12,\"uiLanguage\":\"de\",\"launchWindowed\":false";

    [Theory]
    [InlineData("""{"mainWindowLeft":"left"}""")]
    [InlineData("""{"memoryCapMb":[1]}""")]
    [InlineData("""{"edgeRemediationAnswers":{"brand":null}}""")]
    [InlineData("""{"streamerMode":"yes"}""")]
    [InlineData("""{"alertCadenceMinutes":5.5}""")]
    public async Task Settings_OneWrongTypedSetting_CostsThatSetting_AndTheNextChangeKeepsTheRest(string bad)
    {
        File.WriteAllText(P("settings.json"), "{" + GoodSettings + "," + bad[1..]);
        var log = new CapturingLogger<AppSettings>();
        using var settings = new AppSettings(P("settings.json"), log);

        Assert.True(await settings.GetCompactModeAsync());
        Assert.Equal(12, await settings.GetIdleWarnThresholdMinutesAsync());
        Assert.Equal("de", await settings.GetUiLanguageAsync());
        Assert.False(await settings.GetLaunchWindowedAsync());
        Assert.Equal("de", AppSettings.ReadUiLanguageFast(P("settings.json")));
        var warning = Assert.Single(log.Snapshot(), IsShapeWarning);
        Assert.Contains("settings.json", warning);
        Assert.Contains("1 ", warning);
        Assert.DoesNotContain(_dir, warning);

        await settings.SetCompactModeAsync(false);

        using var reopened = new AppSettings(P("settings.json"));
        Assert.False(await reopened.GetCompactModeAsync());
        Assert.Equal(12, await reopened.GetIdleWarnThresholdMinutesAsync());
        Assert.Equal("de", await reopened.GetUiLanguageAsync());
        Assert.False(await reopened.GetLaunchWindowedAsync());
        // The bad value is not written back: its setting is the default now.
        using var badDoc = JsonDocument.Parse(bad);
        var badField = badDoc.RootElement.EnumerateObject().Single();
        using var saved = JsonDocument.Parse(File.ReadAllText(P("settings.json")));
        Assert.False(saved.RootElement.TryGetProperty(badField.Name, out var written) && written.GetRawText() == badField.Value.GetRawText());
    }

    [Fact]
    public async Task Settings_AByteOrderMark_IsNotDamage()
    {
        File.WriteAllText(P("settings.json"), "{" + GoodSettings + "}", new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        var log = new CapturingLogger<AppSettings>();
        using var settings = new AppSettings(P("settings.json"), log);

        Assert.True(await settings.GetCompactModeAsync());
        Assert.Equal("de", AppSettings.ReadUiLanguageFast(P("settings.json")));
        Assert.Empty(log.Snapshot());
    }

    [Fact]
    public async Task Settings_NotJson_ReadsAsDefaults_AndSaysSoOnce()
    {
        File.WriteAllText(P("settings.json"), """{"version":1,"compactMode":tr""");
        var log = new CapturingLogger<AppSettings>();
        using var settings = new AppSettings(P("settings.json"), log);

        Assert.False(await settings.GetCompactModeAsync());
        Assert.True(await settings.GetLaunchWindowedAsync());
        Assert.Null(AppSettings.ReadUiLanguageFast(P("settings.json")));

        var warning = Assert.Single(log.Snapshot(), IsShapeWarning);
        Assert.Contains("settings.json", warning);
        Assert.Contains("could not be read as JSON", warning);
        Assert.DoesNotContain(_dir, warning);
    }

    [Fact]
    public async Task Settings_AHealthyFile_SaysNothing()
    {
        File.WriteAllText(P("settings.json"), "{" + GoodSettings + "}");
        var log = new CapturingLogger<AppSettings>();
        using var settings = new AppSettings(P("settings.json"), log);

        Assert.True(await settings.GetCompactModeAsync());
        await settings.SetCompactModeAsync(false);
        Assert.False(await settings.GetCompactModeAsync());
        Assert.Empty(log.Snapshot());
    }

    // ---- consent ----

    [Fact]
    public async Task Consent_OneBadRecord_CostsThatPluginsConsent_AndTheOthersSurvive()
    {
        // A dropped record means that plugin asks for consent again, the safe direction.
        File.WriteAllBytes(P("consent.dat"), Protect("""
            [{"PluginId":"keep.me","GrantedCapabilities":["a"]},
             null,
             {"PluginId":null,"GrantedCapabilities":[]},
             {"PluginId":"no.caps","GrantedCapabilities":null},
             {"PluginId":"twice","GrantedCapabilities":["a"]},{"PluginId":"twice","GrantedCapabilities":["b"]},
             {"PluginId":"keep.too","GrantedCapabilities":[]}]
            """));
        var log = new CapturingLogger<ConsentStore>();
        var store = new ConsentStore(P("consent.dat"), log);

        var records = await store.ListAsync();
        Assert.Equal(["keep.me", "keep.too"], records.Select(r => r.PluginId).OrderBy(i => i));

        await store.GrantAsync("new.one", ["c"]);

        var after = await store.ListAsync();
        Assert.Equal(["keep.me", "keep.too", "new.one"], after.Select(r => r.PluginId).OrderBy(i => i));
        var warning = Assert.Single(log.Snapshot(), IsShapeWarning);
        Assert.Contains("consent.dat", warning);
        Assert.Contains("5 ", warning); // null, no id, no capability list, and both rows of the repeated id
    }

    // A record with a field of the wrong type threw out of the one typed read; the catch returned no
    // records, so every plugin asked again (safe), and the next grant wrote a file holding that one plugin,
    // so every other plugin's record and autostart switch was gone for good. The owner's ruling
    // (2026-12-12, option 1): read record by record, one bad record costs that plugin's consent.
    [Theory]
    [InlineData("""{"PluginId":"bad.one","GrantedCapabilities":"a"}""")]
    [InlineData("""{"PluginId":"bad.one","GrantedCapabilities":["a"],"AutostartEnabled":"yes"}""")]
    [InlineData("""{"PluginId":7,"GrantedCapabilities":["a"]}""")]
    [InlineData("42")]
    [InlineData("\"bad.one\"")]
    public async Task Consent_AWrongTypedRecord_CostsThatPlugin_AndTheNextGrantKeepsTheOthers(string bad)
    {
        File.WriteAllBytes(P("consent.dat"), Protect($$$"""
            [{"PluginId":"keep.me","GrantedCapabilities":["a"],"AutostartEnabled":true},
             {{{bad}}},
             {"PluginId":"keep.too","GrantedCapabilities":[]}]
            """));
        var log = new CapturingLogger<ConsentStore>();
        var store = new ConsentStore(P("consent.dat"), log);

        var records = await store.ListAsync();
        Assert.Equal(["keep.me", "keep.too"], records.Select(r => r.PluginId).OrderBy(i => i));
        Assert.True(records.Single(r => r.PluginId == "keep.me").AutostartEnabled);

        await store.GrantAsync("new.one", ["c"]);

        var after = await new ConsentStore(P("consent.dat")).ListAsync();
        Assert.Equal(["keep.me", "keep.too", "new.one"], after.Select(r => r.PluginId).OrderBy(i => i));
        Assert.True(after.Single(r => r.PluginId == "keep.me").AutostartEnabled);
        var warning = Assert.Single(log.Snapshot(), IsShapeWarning);
        Assert.Contains("consent.dat", warning);
        Assert.Contains("1 ", warning);
        Assert.DoesNotContain(_dir, warning);
    }

    [Fact]
    public async Task Consent_AnUnreadableRecordThatNamesAPlugin_MakesThatPluginAskAgain_EvenBesideAGoodOne()
    {
        // Two records for one plugin cannot both be believed; one that cannot be read is no better.
        File.WriteAllBytes(P("consent.dat"), Protect("""
            [{"PluginId":"twice","GrantedCapabilities":["a"]},
             {"PluginId":"twice","GrantedCapabilities":"everything"},
             {"PluginId":"keep.me","GrantedCapabilities":["a"]}]
            """));
        var store = new ConsentStore(P("consent.dat"));

        Assert.Equal(["keep.me"], (await store.ListAsync()).Select(r => r.PluginId));
    }

    [Fact]
    public async Task Consent_NotJsonInsideTheEnvelope_IsEmpty_AndSaysSoOnce()
    {
        File.WriteAllBytes(P("consent.dat"), Protect("""[{"PluginId":"keep.me","Gran"""));
        var log = new CapturingLogger<ConsentStore>();
        var store = new ConsentStore(P("consent.dat"), log);

        Assert.Empty(await store.ListAsync());
        Assert.Empty(await store.ListAsync());

        var warning = Assert.Single(log.Snapshot(), IsShapeWarning);
        Assert.Contains("consent.dat", warning);
        Assert.DoesNotContain(_dir, warning);
    }

    [Fact]
    public async Task Consent_AnEnvelopeThatDoesNotDecrypt_IsEmpty_AndSaysSoOnce()
    {
        File.WriteAllBytes(P("consent.dat"), Encoding.UTF8.GetBytes("not a DPAPI envelope"));
        var log = new CapturingLogger<ConsentStore>();
        var store = new ConsentStore(P("consent.dat"), log);

        Assert.Empty(await store.ListAsync());

        var warning = Assert.Single(log.Snapshot(), IsShapeWarning);
        Assert.Contains("consent.dat", warning);
        Assert.DoesNotContain(_dir, warning);
    }

    [Fact]
    public async Task Consent_ASaveLeavesNoTempFile_AndIsNeverWrittenInPlace()
    {
        var store = new ConsentStore(P("consent.dat"));
        await store.GrantAsync("a", ["x"]);
        await store.GrantAsync("b", ["y"]);

        Assert.False(File.Exists(P("consent.dat.tmp")));
        Assert.Equal(["a", "b"], (await store.ListAsync()).Select(r => r.PluginId).OrderBy(i => i));

        var source = File.ReadAllText(Path.Combine(XamlStyleScanner.FindRepoRoot(), "src", "ROROROblox.App", "Plugins", "ConsentStore.cs"));
        Assert.DoesNotContain("WriteAllBytesAsync(_filePath", source, StringComparison.Ordinal);
        Assert.Contains("AtomicFile.MoveAsync(", source, StringComparison.Ordinal); // the rename, retried (1.46)
    }

    private sealed class NoApi : IRobloxApi
    {
        public Task<GameMetadata?> GetGameMetadataByPlaceIdAsync(long placeId) => throw new NotSupportedException();
        public Task<AuthTicket> GetAuthTicketAsync(string cookie) => throw new NotSupportedException();
        public Task<UserProfile> GetUserProfileAsync(string cookie) => throw new NotSupportedException();
        public Task<string> GetAvatarHeadshotUrlAsync(long userId) => throw new NotSupportedException();
        public Task<IReadOnlyList<GameSearchResult>> SearchGamesAsync(string query) => throw new NotSupportedException();
        public Task<IReadOnlyList<Friend>> GetFriendsAsync(string cookie, long userId) => throw new NotSupportedException();
        public Task<IReadOnlyList<UserPresence>> GetPresenceAsync(string cookie, IEnumerable<long> userIds) => throw new NotSupportedException();
        public Task<ShareLinkResolution?> ResolveShareLinkAsync(string cookie, string code, string linkType) => throw new NotSupportedException();
    }

    private sealed class ResolvingApi : IRobloxApi
    {
        public Task<GameMetadata?> GetGameMetadataByPlaceIdAsync(long placeId) =>
            Task.FromResult<GameMetadata?>(new GameMetadata(placeId, 77, "Three", "https://example.invalid/icon.png"));
        public Task<AuthTicket> GetAuthTicketAsync(string cookie) => throw new NotSupportedException();
        public Task<UserProfile> GetUserProfileAsync(string cookie) => throw new NotSupportedException();
        public Task<string> GetAvatarHeadshotUrlAsync(long userId) => throw new NotSupportedException();
        public Task<IReadOnlyList<GameSearchResult>> SearchGamesAsync(string query) => throw new NotSupportedException();
        public Task<IReadOnlyList<Friend>> GetFriendsAsync(string cookie, long userId) => throw new NotSupportedException();
        public Task<IReadOnlyList<UserPresence>> GetPresenceAsync(string cookie, IEnumerable<long> userIds) => throw new NotSupportedException();
        public Task<ShareLinkResolution?> ResolveShareLinkAsync(string cookie, string code, string linkType) => throw new NotSupportedException();
    }
}
