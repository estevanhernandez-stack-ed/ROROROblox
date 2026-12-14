using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ROROROblox.Core;
using ROROROblox.Core.Plugins;

namespace ROROROblox.SmokeSeed;

/// <summary>What a seeding attempt did. <see cref="Ok"/> false means nothing was written.</summary>
public sealed record SeedResult(bool Ok, string Message);

/// <summary>
/// Fills an empty folder with a lived-in RoRoRo profile made of nothing real, for the release smoke
/// (docs/cart-runs/2026-12-11-release-smoke-gate, item 2). Every file is written through the app's
/// own stores, so a change to a store's format reaches the seeded profile without anyone remembering
/// to update a fixture.
/// <para>
/// Nothing here is a real account. The names are made up, the cookies are the words below and would
/// be refused by Roblox, and the user and place ids sit above 9,000,000,000,000, far past any id
/// Roblox has assigned. A profile seeded here is meant to run with the network cut: with it on, the
/// app would send these made-up cookies to Roblox and be refused.
/// </para>
/// </summary>
public static class SmokeSeeder
{
    /// <summary>The marker the Welcome window leaves once shown. Pinned to the app's own name by SmokeSeedTests.</summary>
    public const string WelcomeMarker = ".welcome-shown";

    /// <summary>The marker the language notice leaves once shown. Pinned the same way.</summary>
    public const string LanguageNoticeMarker = ".language-notice-shown";

    public const string AccountsFile = "accounts.dat";
    public const string FavoritesFile = "favorites.json";
    public const string HistoryFile = "session-history.json";

    public const string ConsentFile = "consent.dat";
    public const string PluginsFolder = "plugins";

    /// <summary>
    /// The made-up installed plugin (1.45 plugin update notices): its id, the version on disk, the newer
    /// version the stored check has seen, and an address that can never resolve. It has no executable and
    /// its manifest names an entrypoint file that is never written, so nothing can start it; autostart is
    /// off and it holds no capability. The seeded profile runs behind the smoke's network cut, so the
    /// address is never read.
    /// </summary>
    public const string PluginId = "smoke.fake-plugin";
    public const string PluginName = "Smoke Fake Plugin";
    public const string PluginInstalledVersion = "0.1.0";
    public const string PluginSeenVersion = "0.2.0";
    public const string PluginEntrypoint = "smoke-fake-plugin-never-written.exe";
    public const string PluginInstallSource = "https://example.invalid/smoke-plugin/";

    /// <summary>The made-up accounts, in row order. The first is the main.</summary>
    public static readonly IReadOnlyList<SeedAccount> Accounts =
    [
        new("SmokeMain", 9_000_000_000_001, "smoke-made-up-cookie-1"),
        new("SmokeAltOne", 9_000_000_000_002, "smoke-made-up-cookie-2", Note: "Made-up note for the smoke run.", CaptionColorHex: "#17d4fa"),
        new("SmokeAltTwo", 9_000_000_000_003, "smoke-made-up-cookie-3", LocalName: "Second alt", Tags: ["farm"]),
        new("SmokeAltThree", 9_000_000_000_004, "smoke-made-up-cookie-4", Tags: ["farm", "trade"]),
        new("SmokeAltFour", 9_000_000_000_005, "smoke-made-up-cookie-5", Selected: false),
    ];

    public const long GamePlaceId = 9_000_000_000_101;
    public const long GameUniverseId = 9_000_000_000_201;
    public const string GameName = "Smoke Saved Game";

    /// <summary>
    /// The game the history rows name. A different game from the saved one, with its own place id,
    /// so each name on the window can only have come from its own file. They shared a name until
    /// 2026-12-11, and a run whose saved games had been lost still found "the saved game" in history.
    /// </summary>
    public const long PlayedPlaceId = 9_000_000_000_102;
    public const string PlayedGameName = "Smoke Played Game";

    /// <summary>How many session-history rows a seeded profile holds.</summary>
    public const int HistoryRows = 3;

    /// <summary>
    /// Why <paramref name="folder"/> may not be seeded, or null when it may. Pure apart from reading
    /// the folder's existence and contents. <paramref name="realDataFolder"/> is RoRoRo's real data
    /// folder; the target may not be it, sit inside it, or contain it.
    /// </summary>
    public static string? RefusalFor(string? folder, string realDataFolder)
    {
        if (string.IsNullOrWhiteSpace(folder))
        {
            return "Give one folder to seed.";
        }
        if (!Path.IsPathFullyQualified(folder))
        {
            return $"'{folder}' is not a full path. Give the folder as a full path so there is no doubt which one is written.";
        }

        var target = Normalize(folder);
        var real = Normalize(realDataFolder);
        if (IsSameOrInside(target, real) || IsSameOrInside(real, target))
        {
            return $"'{folder}' is RoRoRo's real data folder, or sits inside it, or holds it. The seeder never writes there.";
        }
        if (!Directory.Exists(target))
        {
            return $"'{folder}' does not exist. Create the empty folder first; the seeder does not create one from a path that may be a typo.";
        }
        if (Directory.EnumerateFileSystemEntries(target).Any())
        {
            return $"'{folder}' is not empty. The seeder only fills an empty folder, so it can never overwrite a profile.";
        }
        return null;
    }

    /// <summary>Seeds <paramref name="folder"/> or refuses. A refusal writes nothing.</summary>
    public static async Task<SeedResult> SeedAsync(string? folder, string realDataFolder, DateTimeOffset now)
    {
        var refusal = RefusalFor(folder, realDataFolder);
        if (refusal is not null)
        {
            return new SeedResult(false, refusal);
        }
        var target = Normalize(folder!);

        var accounts = new AccountStore(Path.Combine(target, AccountsFile));
        var ids = new List<Guid>();
        foreach (var seed in Accounts)
        {
            var added = await accounts.AddAsync(seed.Name, AvatarUrl(seed.UserId), seed.Cookie).ConfigureAwait(false);
            ids.Add(added.Id);
            await accounts.UpdateRobloxUserIdAsync(added.Id, seed.UserId).ConfigureAwait(false);
            if (seed.Note is not null) await accounts.UpdateNoteAsync(added.Id, seed.Note).ConfigureAwait(false);
            if (seed.CaptionColorHex is not null) await accounts.SetCaptionColorAsync(added.Id, seed.CaptionColorHex).ConfigureAwait(false);
            if (seed.LocalName is not null) await accounts.UpdateLocalNameAsync(added.Id, seed.LocalName).ConfigureAwait(false);
            if (seed.Tags is not null) await accounts.SetTagsAsync(added.Id, seed.Tags).ConfigureAwait(false);
            if (!seed.Selected) await accounts.SetSelectedAsync(added.Id, false).ConfigureAwait(false);
        }
        // The first add is promoted to main by the store; say it anyway so the seed does not lean on that.
        await accounts.SetMainAsync(ids[0]).ConfigureAwait(false);

        var favorites = new FavoriteGameStore(Path.Combine(target, FavoritesFile));
        await favorites.AddAsync(GamePlaceId, GameUniverseId, GameName, "https://smoke.invalid/game.png").ConfigureAwait(false);

        var history = new SessionHistoryStore(Path.Combine(target, HistoryFile));
        for (var i = 0; i < HistoryRows; i++)
        {
            var seed = Accounts[i];
            var launched = now.AddHours(-(i + 1) * 5);
            await history.AddAsync(new LaunchSession(
                Id: Guid.NewGuid(),
                AccountId: ids[i],
                AccountDisplayName: seed.Name,
                AccountAvatarUrl: AvatarUrl(seed.UserId),
                GameName: PlayedGameName,
                PlaceId: PlayedPlaceId,
                IsPrivateServer: false,
                LaunchedAtUtc: launched,
                EndedAtUtc: launched.AddMinutes(40 + i * 15),
                OutcomeHint: null)).ConfigureAwait(false);
        }

        await SeedPluginAsync(target, now).ConfigureAwait(false);

        var stamp = now.UtcDateTime.ToString("O", System.Globalization.CultureInfo.InvariantCulture);
        await File.WriteAllTextAsync(Path.Combine(target, WelcomeMarker), stamp).ConfigureAwait(false);
        await File.WriteAllTextAsync(Path.Combine(target, LanguageNoticeMarker), stamp).ConfigureAwait(false);

        return new SeedResult(true, $"Seeded {Accounts.Count} made-up accounts, 1 saved game, {HistoryRows} history rows and 1 made-up plugin with a newer version into {target}.");
    }

    private static async Task SeedPluginAsync(string target, DateTimeOffset now)
    {
        // The manifest. No executable is written beside it, and the entrypoint it names does not exist.
        var dir = Path.Combine(target, PluginsFolder, PluginId);
        Directory.CreateDirectory(dir);
        var manifest = JsonSerializer.Serialize(new
        {
            schemaVersion = 1,
            id = PluginId,
            name = PluginName,
            version = PluginInstalledVersion,
            contractVersion = "1.0",
            publisher = "Smoke",
            description = "A made-up plugin for the release smoke. It cannot start.",
            capabilities = Array.Empty<string>(),
            autostartDefault = "off",
            entrypoint = PluginEntrypoint,
        });
        await File.WriteAllTextAsync(Path.Combine(dir, "manifest.json"), manifest).ConfigureAwait(false);

        // The consent record, in the DPAPI envelope ConsentStore reads (the seeder cannot reference the app,
        // so it spells the record itself; SmokeSeedTests reads it back through ConsentStore).
        var record = new[]
        {
            new
            {
                PluginId,
                GrantedCapabilities = Array.Empty<string>(),
                AutostartEnabled = false,
                InstallSource = PluginInstallSource,
            },
        };
        var json = JsonSerializer.SerializeToUtf8Bytes(record);
        var sealedBytes = ProtectedData.Protect(json, optionalEntropy: null, DataProtectionScope.CurrentUser);
        await File.WriteAllBytesAsync(Path.Combine(target, ConsentFile), sealedBytes).ConfigureAwait(false);

        // The stored check: a newer version seen a moment ago, so the scheduler's 23-hour skip leaves it be.
        using var updates = new PluginUpdateStore(Path.Combine(target, PluginUpdateStore.FileName));
        await updates.SaveRowAsync(PluginId, new PluginUpdateRow
        {
            CheckedAtUtc = now.AddMinutes(-1),
            SeenVersion = PluginSeenVersion,
            Outcome = PluginUpdateStore.Newer,
        }).ConfigureAwait(false);
    }

    /// <summary>A host that can never resolve (RFC 2606), so a seeded picture never reaches anyone's server.</summary>
    private static string AvatarUrl(long userId) => $"https://smoke.invalid/avatar-{userId}.png";

    private static string Normalize(string path) =>
        Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));

    private static bool IsSameOrInside(string candidate, string container) =>
        string.Equals(candidate, container, StringComparison.OrdinalIgnoreCase)
        || candidate.StartsWith(container + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
}

/// <summary>One made-up account and the per-row setup it is seeded with.</summary>
public sealed record SeedAccount(
    string Name,
    long UserId,
    string Cookie,
    string? Note = null,
    string? CaptionColorHex = null,
    string? LocalName = null,
    IReadOnlyList<string>? Tags = null,
    bool Selected = true);
