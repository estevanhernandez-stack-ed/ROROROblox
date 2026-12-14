using System.IO;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Logging;
using ROROROblox.App.Plugins;
using ROROROblox.Core;
using ROROROblox.Core.StreamerMode;

namespace ROROROblox.Tests;

/// <summary>
/// A store file whose read left something behind is set aside as <c>&lt;file&gt;.corrupt-&lt;time&gt;</c> before the
/// next save replaces it (the owner's ruling, 2026-12-12; spec in
/// <c>docs/cart-runs/2026-12-12-store-damage-aside/aside-spec.md</c>). Until then the save wrote over it and
/// whatever the read could not use was gone. Temp folders only, fake values only.
/// </summary>
public sealed class StoreAsideTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"rororo-aside-{Guid.NewGuid():N}");

    public StoreAsideTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch (IOException) { }
    }

    private string P(string name) => Path.Combine(_dir, name);

    private static byte[] Protect(string json) =>
        ProtectedData.Protect(Encoding.UTF8.GetBytes(json), optionalEntropy: null, DataProtectionScope.CurrentUser);

    private string[] Asides(string file) => Directory.GetFiles(_dir, file + ".corrupt-*");

    /// <summary>The stores in the spec's "yes" rows, each with a save a person's action makes.</summary>
    public static IEnumerable<object[]> Stores() =>
    [
        ["favorites.json"], ["private-servers.json"], ["session-history.json"], ["session-stats.json"],
        ["streamer-identities.dat"], ["settings.json"], ["consent.dat"], ["plugin-updates.json"],
    ];

    private async Task<IReadOnlyList<string>> SaveOnce(string file)
    {
        var path = P(file);
        switch (file)
        {
            case "favorites.json":
            {
                var log = new CapturingLogger<FavoriteGameStore>();
                using var s = new FavoriteGameStore(path, log);
                await s.AddAsync(1, 1, "n", "t");
                Assert.NotEmpty(await new FavoriteGameStore(path).ListAsync());
                return log.Snapshot();
            }
            case "private-servers.json":
            {
                var log = new CapturingLogger<PrivateServerStore>();
                using var s = new PrivateServerStore(path, log);
                await s.AddAsync(1, "code", PrivateServerCodeKind.LinkCode, "n", "p", "t");
                Assert.NotEmpty(await new PrivateServerStore(path).ListAsync());
                return log.Snapshot();
            }
            case "session-history.json":
            {
                var log = new CapturingLogger<SessionHistoryStore>();
                using var s = new SessionHistoryStore(path, log);
                await s.AddAsync(new LaunchSession(Guid.NewGuid(), Guid.NewGuid(), "Alt", null, null, null, false, DateTimeOffset.UtcNow, null, null));
                Assert.NotEmpty(await new SessionHistoryStore(path).ListAsync());
                return log.Snapshot();
            }
            case "session-stats.json":
            {
                var log = new CapturingLogger<SessionStatsStore>();
                using var s = new SessionStatsStore(path, log);
                await s.ApplyAsync(new StatsEvent.ConcurrencyObserved(3));
                Assert.Equal(3, (await new SessionStatsStore(path).ReadAsync()).PeakConcurrentAlts);
                return log.Snapshot();
            }
            case "streamer-identities.dat":
            {
                var log = new CapturingLogger<FileStreamerIdentityStore>();
                await new FileStreamerIdentityStore(path, log).SaveAsync("k", new StreamerIdentity("Fake", "1"));
                Assert.NotEmpty(await new FileStreamerIdentityStore(path).LoadAllAsync());
                return log.Snapshot();
            }
            case "settings.json":
            {
                var log = new CapturingLogger<AppSettings>();
                using var s = new AppSettings(path, log);
                await s.SetCompactModeAsync(true);
                using var reopened = new AppSettings(path);
                Assert.True(await reopened.GetCompactModeAsync());
                return log.Snapshot();
            }
            case "consent.dat":
            {
                var log = new CapturingLogger<ConsentStore>();
                await new ConsentStore(path, log).GrantAsync("p", ["a"]);
                Assert.NotEmpty(await new ConsentStore(path).ListAsync());
                return log.Snapshot();
            }
            case "plugin-updates.json":
            {
                var log = new CapturingLogger<ROROROblox.Core.Plugins.PluginUpdateStore>();
                using var s = new ROROROblox.Core.Plugins.PluginUpdateStore(path, log);
                await s.SaveRowAsync("a.b", new ROROROblox.Core.Plugins.PluginUpdateRow
                {
                    CheckedAtUtc = DateTimeOffset.UtcNow,
                    Outcome = ROROROblox.Core.Plugins.PluginUpdateStore.Current,
                });
                Assert.NotEmpty(await new ROROROblox.Core.Plugins.PluginUpdateStore(path).ReadAsync());
                return log.Snapshot();
            }
            default:
                throw new InvalidOperationException(file);
        }
    }

    private void WriteNotJson(string file)
    {
        const string text = """{"cut short by a crash""";
        if (file == "consent.dat") File.WriteAllBytes(P(file), Protect(text));
        else File.WriteAllText(P(file), text);
    }

    [Theory]
    [MemberData(nameof(Stores))]
    public async Task AFileThatIsNotJson_IsSetAsideWithItsBytes_BeforeTheSaveReplacesIt(string file)
    {
        WriteNotJson(file);
        var original = File.ReadAllBytes(P(file));

        var log = await SaveOnce(file);

        var aside = Assert.Single(Asides(file));
        Assert.Equal(original, File.ReadAllBytes(aside));
        Assert.Matches(@"\.corrupt-\d{8}-\d{6}$", aside);
        var line = Assert.Single(log, l => l.Contains("set aside as", StringComparison.Ordinal));
        Assert.StartsWith("[Warning]", line, StringComparison.Ordinal);
        Assert.Contains(Path.GetFileName(aside), line);
        Assert.DoesNotContain(_dir, line);
    }

    [Theory]
    [MemberData(nameof(Stores))]
    public async Task AHealthyFile_IsNeverSetAside(string file)
    {
        await SaveOnce(file);
        await SaveOnce(file);

        Assert.Empty(Asides(file));
    }

    [Fact]
    public async Task ADroppedRow_SetsTheFileAside_TooSoTheRowCanBeRecoveredByHand()
    {
        const string good = """{"placeId":10,"universeId":1,"name":"Good","thumbnailUrl":"","isDefault":false,"addedAt":"2026-01-01T00:00:00+00:00"}""";
        File.WriteAllText(P("favorites.json"), $$"""{"version":1,"favorites":[{{good}},{"placeId":"eleven","name":"Lost"}]}""");
        var original = File.ReadAllBytes(P("favorites.json"));
        using var store = new FavoriteGameStore(P("favorites.json"));

        await store.AddAsync(12, 1, "New", "t");

        Assert.Equal(original, File.ReadAllBytes(Assert.Single(Asides("favorites.json"))));
        Assert.Equal(["Good", "New"], (await store.ListAsync()).Select(f => f.Name).OrderBy(n => n));
    }

    [Fact]
    public async Task ARunThatOnlyReads_SetsNothingAside()
    {
        WriteNotJson("favorites.json");
        using var store = new FavoriteGameStore(P("favorites.json"));

        await store.ListAsync();
        await store.ListAsync();

        Assert.Empty(Asides("favorites.json"));
        Assert.True(File.Exists(P("favorites.json")));
    }

    [Fact]
    public async Task ASecondSaveInTheSameRun_SetsNothingElseAside()
    {
        WriteNotJson("favorites.json");
        using var store = new FavoriteGameStore(P("favorites.json"));

        await store.AddAsync(1, 1, "a", "t");
        await store.AddAsync(2, 1, "b", "t");
        await store.AddAsync(3, 1, "c", "t");

        Assert.Single(Asides("favorites.json"));
        Assert.Equal(3, (await store.ListAsync()).Count);
    }

    [Fact]
    public async Task AFileReplacedBetweenTheReadAndTheSave_IsNotSetAside()
    {
        WriteNotJson("favorites.json");
        using var store = new FavoriteGameStore(P("favorites.json"));
        await store.ListAsync();

        // Someone put a whole file back by hand. It is theirs: not moved, and its rows kept.
        const string good = """{"placeId":10,"universeId":1,"name":"Restored","thumbnailUrl":"","isDefault":false,"addedAt":"2026-01-01T00:00:00+00:00"}""";
        File.WriteAllText(P("favorites.json"), $$"""{"version":1,"favorites":[{{good}}]}""");

        await store.AddAsync(12, 1, "New", "t");

        Assert.Empty(Asides("favorites.json"));
        Assert.Equal(["New", "Restored"], (await store.ListAsync()).Select(f => f.Name).OrderBy(n => n));
    }

    [Fact]
    public async Task AFileHeldOpenElsewhere_IsCopiedAside_AndNeverSavedOver()
    {
        WriteNotJson("favorites.json");
        var original = File.ReadAllBytes(P("favorites.json"));
        using var store = new FavoriteGameStore(P("favorites.json"));

        using (new FileStream(P("favorites.json"), FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            // The save that would replace it fails the way a save to a locked file always has.
            var refused = await Record.ExceptionAsync(() => store.AddAsync(1, 1, "n", "t"));
            Assert.True(refused is IOException or UnauthorizedAccessException, $"{refused?.GetType().Name}");
        }

        Assert.Equal(original, File.ReadAllBytes(P("favorites.json")));
        Assert.Equal(original, File.ReadAllBytes(Assert.Single(Asides("favorites.json"))));
    }

    [Fact]
    public async Task TheIconCache_IsACache_AndIsNeverSetAside()
    {
        File.WriteAllText(P("game-icons.json"), """{"cut short""");
        var cache = new GameIconCache(new ResolvingApi(), P("game-icons.json"));

        await cache.ResolveAsync(3);

        Assert.Empty(Asides("game-icons.json"));
        Assert.NotNull(cache.TryGet(3));
    }

    [Fact]
    public void TwoAsidesInOneSecond_DoNotOverwriteEachOther()
    {
        var at = new DateTimeOffset(2026, 12, 12, 6, 30, 0, TimeSpan.Zero);
        File.WriteAllText(P("f.json"), "first");
        Assert.Equal("f.json.corrupt-20261212-063000", StoreAside.SetAside(P("f.json"), FileStamp.Of(P("f.json"))!.Value, null, at));
        File.WriteAllText(P("f.json"), "second");
        Assert.Equal("f.json.corrupt-20261212-063000-2", StoreAside.SetAside(P("f.json"), FileStamp.Of(P("f.json"))!.Value, null, at));

        Assert.Equal("first", File.ReadAllText(P("f.json.corrupt-20261212-063000")));
        Assert.Equal("second", File.ReadAllText(P("f.json.corrupt-20261212-063000-2")));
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
