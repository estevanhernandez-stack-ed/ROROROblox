using System.IO;
using System.Text.RegularExpressions;
using ROROROblox.App.About;
using ROROROblox.App.Localization;
using ROROROblox.App.Plugins;
using ROROROblox.Core;
using ROROROblox.SmokeSeed;

namespace ROROROblox.Tests;

/// <summary>
/// The release smoke's seeder (tools/SmokeSeed): a made-up profile written through the app's own
/// stores, and the refusals that keep it out of any folder that is not an empty test folder.
/// </summary>
public class SmokeSeedTests : IDisposable
{
    private readonly string _root;
    private readonly string _target;
    private readonly string _real;
    private static readonly DateTimeOffset Now = new(2026, 12, 11, 15, 0, 0, TimeSpan.Zero);

    public SmokeSeedTests()
    {
        _root = Path.Combine(Path.GetTempPath(), $"ROROROblox-smokeseed-{Guid.NewGuid():N}");
        _target = Path.Combine(_root, "target");
        _real = Path.Combine(_root, "stand-in-for-the-real-folder");
        Directory.CreateDirectory(_target);
        Directory.CreateDirectory(_real);
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch { /* best effort */ }
    }

    [Fact]
    public async Task SeededAccounts_LoadThroughAccountStore_WithFiveRowsAndTheirSetup()
    {
        var result = await SmokeSeeder.SeedAsync(_target, _real, Now);
        Assert.True(result.Ok, result.Message);

        var store = new AccountStore(Path.Combine(_target, SmokeSeeder.AccountsFile));
        var rows = await store.ListAsync();

        Assert.Equal(5, rows.Count);
        Assert.Equal(SmokeSeeder.Accounts.Select(a => a.Name), rows.OrderBy(r => r.SortOrder).Select(r => r.DisplayName));
        Assert.Single(rows, r => r.IsMain);
        Assert.Equal("SmokeMain", rows.Single(r => r.IsMain).DisplayName);
        Assert.All(rows, r => Assert.True(r.RobloxUserId > 9_000_000_000_000, "a seeded user id sits above any id Roblox has assigned"));

        var noted = rows.Single(r => r.DisplayName == "SmokeAltOne");
        Assert.Equal("Made-up note for the smoke run.", noted.Note);
        Assert.Equal("#17d4fa", noted.CaptionColorHex);
        Assert.Equal("Second alt", rows.Single(r => r.DisplayName == "SmokeAltTwo").LocalName);
        Assert.Equal(new[] { "farm", "trade" }, rows.Single(r => r.DisplayName == "SmokeAltThree").Tags);
        Assert.False(rows.Single(r => r.DisplayName == "SmokeAltFour").IsSelected);

        // The cookie that comes back is the made-up word that went in, not something cookie-shaped.
        Assert.Equal("smoke-made-up-cookie-1", await store.RetrieveCookieAsync(rows.Single(r => r.IsMain).Id));
    }

    [Fact]
    public async Task SeededGameAndHistory_LoadThroughTheirStores()
    {
        Assert.True((await SmokeSeeder.SeedAsync(_target, _real, Now)).Ok);

        var games = await new FavoriteGameStore(Path.Combine(_target, SmokeSeeder.FavoritesFile)).ListAsync();
        var game = Assert.Single(games);
        Assert.Equal(SmokeSeeder.GameName, game.Name);
        Assert.Equal(SmokeSeeder.GamePlaceId, game.PlaceId);

        var history = await new SessionHistoryStore(Path.Combine(_target, SmokeSeeder.HistoryFile)).ListAsync();
        Assert.Equal(SmokeSeeder.HistoryRows, history.Count);
        Assert.All(history, s => Assert.NotNull(s.EndedAtUtc));
        Assert.All(history, s => Assert.True(s.LaunchedAtUtc < Now));
        Assert.All(history, s => Assert.Equal(SmokeSeeder.PlayedGameName, s.GameName));
        Assert.All(history, s => Assert.Equal(SmokeSeeder.PlayedPlaceId, s.PlaceId));
    }

    [Fact]
    public void TheSavedGameAndThePlayedGame_ShareNeitherNameNorPlace()
    {
        // The smoke reads names off the main window to prove each file was read back. While the
        // saved game and the history rows carried one name, a run that had lost its saved games
        // still found that name through history and passed (seen 2026-12-11, in a break that was
        // meant to fail). One name per file, and neither inside the other.
        Assert.NotEqual(SmokeSeeder.GamePlaceId, SmokeSeeder.PlayedPlaceId);
        Assert.DoesNotContain(SmokeSeeder.GameName, SmokeSeeder.PlayedGameName, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(SmokeSeeder.PlayedGameName, SmokeSeeder.GameName, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task SeededProfile_HoldsBothFirstRunMarkers_UnderTheAppsOwnNames()
    {
        Assert.True((await SmokeSeeder.SeedAsync(_target, _real, Now)).Ok);

        Assert.True(File.Exists(Path.Combine(_target, SmokeSeeder.WelcomeMarker)));
        Assert.True(File.Exists(Path.Combine(_target, SmokeSeeder.LanguageNoticeMarker)));
        // The seeder references Core only, so it spells these names itself. Pin them to the app's.
        Assert.Equal(SmokeSeeder.WelcomeMarker, Path.GetFileName(WelcomeWindow.SentinelPath));
        Assert.Equal(SmokeSeeder.LanguageNoticeMarker, Path.GetFileName(LanguageNoticeSentinel.SentinelPath));
        Assert.Equal(SmokeSeeder.AccountsFile, Path.GetFileName(AccountStore.DefaultPath()));
        Assert.Equal(SmokeSeeder.FavoritesFile, Path.GetFileName(FavoriteGameStore.DefaultPath()));
        Assert.Equal(SmokeSeeder.HistoryFile, Path.GetFileName(SessionHistoryStore.DefaultPath()));
    }

    [Fact]
    public async Task SeededPlugin_IsInstalled_WithAnAddress_AndTheStoredCheckSaysNewer()
    {
        Assert.True((await SmokeSeeder.SeedAsync(_target, _real, Now)).Ok);

        var consent = new ConsentStore(Path.Combine(_target, SmokeSeeder.ConsentFile));
        var registry = new PluginRegistry(Path.Combine(_target, SmokeSeeder.PluginsFolder), consent);
        var installed = Assert.Single(await registry.ScanAsync());
        Assert.Equal(SmokeSeeder.PluginId, installed.Manifest.Id);
        Assert.Equal(SmokeSeeder.PluginInstalledVersion, installed.Manifest.Version);
        Assert.Equal(SmokeSeeder.PluginInstallSource, installed.Consent.InstallSource);
        Assert.False(installed.Consent.AutostartEnabled);
        Assert.Empty(installed.Consent.GrantedCapabilities);

        // The same join the header button reads: the store, then the installed list.
        using var store = new ROROROblox.Core.Plugins.PluginUpdateStore(Path.Combine(_target, ROROROblox.Core.Plugins.PluginUpdateStore.FileName));
        using var notices = new PluginUpdateNotices(store, () => registry.ScanAsync());
        var notice = Assert.Single(await notices.GetAsync());
        Assert.Equal(SmokeSeeder.PluginId, notice.PluginId);
        Assert.Equal(SmokeSeeder.PluginInstalledVersion, notice.InstalledVersion);
        Assert.Equal(SmokeSeeder.PluginSeenVersion, notice.NewVersion);

        var row = (await store.ReadAsync())[SmokeSeeder.PluginId];
        Assert.Equal(ROROROblox.Core.Plugins.PluginUpdateStore.Newer, row.Outcome);
        Assert.True(Now - row.CheckedAtUtc < TimeSpan.FromMinutes(10), "a recent check, so no scheduled read is due");
    }

    [Fact]
    public async Task SeededPlugin_CannotStart_NoExecutableAndAnEntrypointThatIsNotThere()
    {
        Assert.True((await SmokeSeeder.SeedAsync(_target, _real, Now)).Ok);

        var dir = Path.Combine(_target, SmokeSeeder.PluginsFolder, SmokeSeeder.PluginId);
        var files = Directory.GetFiles(dir, "*", SearchOption.AllDirectories).Select(Path.GetFileName).ToList();
        Assert.Equal(new[] { "manifest.json" }, files);
        var manifest = PluginManifest.Parse(await File.ReadAllTextAsync(Path.Combine(dir, "manifest.json")));
        Assert.Equal(SmokeSeeder.PluginEntrypoint, manifest.Entrypoint);
        Assert.False(File.Exists(Path.Combine(dir, manifest.Entrypoint!)));
        Assert.Equal("off", manifest.AutostartDefault);
        Assert.Empty(manifest.Capabilities);
        Assert.Equal("example.invalid", new Uri(SmokeSeeder.PluginInstallSource).Host);
        Assert.Equal(SmokeSeeder.PluginsFolder, Path.GetFileName(PluginRegistry.DefaultPluginsRoot));
        Assert.Equal(ROROROblox.Core.Plugins.PluginUpdateStore.FileName, Path.GetFileName(ROROROblox.Core.Plugins.PluginUpdateStore.DefaultPath()));
    }

    [Fact]
    public async Task NonEmptyFolder_IsRefused_AndNothingIsWritten()
    {
        var existing = Path.Combine(_target, "someone-elses-file.txt");
        await File.WriteAllTextAsync(existing, "keep me");

        var result = await SmokeSeeder.SeedAsync(_target, _real, Now);

        Assert.False(result.Ok);
        Assert.Contains("is not empty", result.Message);
        Assert.Equal(new[] { existing }, Directory.GetFileSystemEntries(_target));
        Assert.Equal("keep me", await File.ReadAllTextAsync(existing));
    }

    [Fact]
    public async Task TheRealDataFolder_IsRefused_ItselfInsideItAndAroundIt()
    {
        var inside = Path.Combine(_real, "sub");
        Directory.CreateDirectory(inside);

        foreach (var folder in new[] { _real, _real + Path.DirectorySeparatorChar, _real.ToUpperInvariant(), inside, _root })
        {
            var result = await SmokeSeeder.SeedAsync(folder, _real, Now);
            Assert.False(result.Ok, $"'{folder}' was seeded");
            Assert.Contains("real data folder", result.Message);
        }

        Assert.Empty(Directory.GetFileSystemEntries(inside));
        Assert.Equal(new[] { inside }, Directory.GetFileSystemEntries(_real));
        Assert.Empty(Directory.GetFileSystemEntries(_target));
    }

    [Fact]
    public void AFolderWhoseNameOnlyStartsLikeTheRealOne_IsNotTakenForIt()
    {
        var lookalike = _real + "-test";
        Directory.CreateDirectory(lookalike);

        Assert.Null(SmokeSeeder.RefusalFor(lookalike, _real));
    }

    [Theory]
    [InlineData(null, "Give one folder")]
    [InlineData("", "Give one folder")]
    [InlineData("relative\\folder", "not a full path")]
    public void NoFolderOrARelativeOne_IsRefused(string? folder, string expected)
    {
        Assert.Contains(expected, SmokeSeeder.RefusalFor(folder, _real));
    }

    [Fact]
    public async Task AFolderThatDoesNotExist_IsRefused_AndNotCreated()
    {
        var missing = Path.Combine(_root, "typo");

        var result = await SmokeSeeder.SeedAsync(missing, _real, Now);

        Assert.False(result.Ok);
        Assert.Contains("does not exist", result.Message);
        Assert.False(Directory.Exists(missing));
    }

    [Fact]
    public async Task NothingSeeded_LooksLikeASecretOrAPersonsPath()
    {
        Assert.True((await SmokeSeeder.SeedAsync(_target, _real, Now)).Ok);

        // The shapes the commit guard scans for: Roblox's cookie warning prefix, and a user-profile path.
        var cookieShape = new Regex(@"WARNING:-DO-NOT-SHARE-THIS|ROBLOSECURITY", RegexOptions.IgnoreCase);
        var seeded = SmokeSeeder.Accounts.Select(a => a.Cookie)
            .Append(await File.ReadAllTextAsync(Path.Combine(_target, SmokeSeeder.FavoritesFile)))
            .Append(await File.ReadAllTextAsync(Path.Combine(_target, SmokeSeeder.HistoryFile)))
            .ToList();

        Assert.All(seeded, text => Assert.DoesNotMatch(cookieShape, text));
        Assert.All(SmokeSeeder.Accounts, a => Assert.StartsWith("smoke-made-up-cookie-", a.Cookie));
        Assert.All(seeded, text => Assert.DoesNotContain(@":\Users\", text, StringComparison.OrdinalIgnoreCase));
        // Every picture address points at a host that can never resolve.
        var urls = Regex.Matches(string.Join('\n', seeded), @"https?://[^""\s\\]+").Select(m => m.Value).ToList();
        Assert.NotEmpty(urls);
        Assert.All(urls, u => Assert.Equal("smoke.invalid", new Uri(u).Host));
    }

    [Fact]
    public void TheSmokeScript_LooksForTheNamesThisSeederWrites()
    {
        // scripts/smoke-release.ps1 reads the seeded window back by name. It cannot reference this
        // assembly, so it spells the names itself; this holds its list to the seeder's own values.
        var dir = AppContext.BaseDirectory;
        while (dir is not null && !Directory.GetFiles(dir, "ROROROblox.slnx").Any()) dir = Path.GetDirectoryName(dir);
        Assert.False(dir is null, "Could not locate ROROROblox.slnx.");
        var script = File.ReadAllText(Path.Combine(dir!, "scripts", "smoke-release.ps1"));
        var line = Regex.Match(script, @"^\$script:SeededNames = @\((.+)\)\s*$", RegexOptions.Multiline);
        Assert.True(line.Success, "smoke-release.ps1 no longer declares $script:SeededNames on one line");
        var lookedFor = Regex.Matches(line.Groups[1].Value, "'([^']+)'").Select(m => m.Groups[1].Value);

        var shown = SmokeSeeder.Accounts.Select(a => a.LocalName ?? a.Name)
            .Concat(SmokeSeeder.Accounts.Where(a => a.Note is not null).Select(a => a.Note!))
            .Append(SmokeSeeder.GameName)
            .Append(SmokeSeeder.PlayedGameName);

        Assert.Equal(shown.OrderBy(x => x, StringComparer.Ordinal), lookedFor.OrderBy(x => x, StringComparer.Ordinal));
    }

    [Fact]
    public void TheSmokeScript_LooksForTheVersionsTheSeededPluginHas()
    {
        var dir = AppContext.BaseDirectory;
        while (dir is not null && !Directory.GetFiles(dir, "ROROROblox.slnx").Any()) dir = Path.GetDirectoryName(dir);
        Assert.False(dir is null, "Could not locate ROROROblox.slnx.");
        var script = File.ReadAllText(Path.Combine(dir!, "scripts", "smoke-release.ps1"));
        var line = Regex.Match(script, @"^\$script:SeededPluginVersions = @\('([^']+)', '([^']+)'\)\s*$", RegexOptions.Multiline);
        Assert.True(line.Success, "smoke-release.ps1 no longer declares $script:SeededPluginVersions on one line");
        Assert.Equal(SmokeSeeder.PluginInstalledVersion, line.Groups[1].Value);
        Assert.Equal(SmokeSeeder.PluginSeenVersion, line.Groups[2].Value);
    }
}
