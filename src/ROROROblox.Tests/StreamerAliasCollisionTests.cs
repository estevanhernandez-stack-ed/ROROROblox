using ROROROblox.Core;
using ROROROblox.Core.StreamerMode;

namespace ROROROblox.Tests;

/// <summary>
/// Issue #358: accounts showed the same alias. Every friend the Follow window masks is saved and counts
/// as a name in use, so a long friends list uses up the whole name pool. The pool then repeats a name
/// from a cursor that restarts at zero on each launch.
/// </summary>
public sealed class StreamerAliasCollisionTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "rororo-alias-" + Guid.NewGuid().ToString("N"));

    // Stands in for the StreamerName fields of accounts.dat.
    private readonly Dictionary<Guid, StreamerIdentity> _accounts = new();

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }

    // One launch of RoRoRo: new pools and a new provider, seeded from what is on disk.
    private async Task<StreamerIdentityProvider> LaunchAsync()
    {
        var settings = new AppSettings(Path.Combine(_dir, "settings.json"));
        await settings.SetStreamerModeAsync(true);
        var provider = new StreamerIdentityProvider(
            new StreamerNamePool(),
            new StreamerAvatarPool(),
            new FileStreamerIdentityStore(Path.Combine(_dir, "streamer-identities.dat")),
            settings,
            (id, identity) => { _accounts[id] = identity; return Task.CompletedTask; });
        await provider.InitializeAsync(_accounts.Select(a => (a.Key, a.Value)).ToList());
        return provider;
    }

    // What opening the Follow window does for a friends list at least as long as the name pool.
    private async Task FillPoolWithFriendsAsync()
    {
        var pool = new StreamerNamePool();
        var friends = new FileStreamerIdentityStore(Path.Combine(_dir, "streamer-identities.dat"));
        var taken = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < pool.Count; i++)
        {
            var name = pool.Next(taken);
            taken.Add(name);
            await friends.SaveAsync(StreamerIdentityProvider.FriendKey(1000 + i), new StreamerIdentity(name, "noodle"));
        }
    }

    [Fact]
    public async Task AccountsAddedOnDifferentLaunches_AfterFriendsFillThePool_GetDifferentAliases()
    {
        await FillPoolWithFriendsAsync();

        var ids = new[] { Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid() };
        foreach (var id in ids)
        {
            (await LaunchAsync()).ForAccount(id, "FakeAlt", "");
        }

        var last = await LaunchAsync();
        var shown = ids.Select(id => last.ForAccount(id, "FakeAlt", "").Name).ToArray();

        Assert.Equal(shown.Length, shown.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public async Task RerollOfOneAccountOnEachLaunch_AfterFriendsFillThePool_GivesDifferentAliases()
    {
        await FillPoolWithFriendsAsync();

        var ids = new[] { Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid() };
        foreach (var id in ids)
        {
            await (await LaunchAsync()).RerollAsync(StreamerIdentityProvider.AccountKey(id));
        }

        Assert.Equal(3, _accounts.Values.Select(v => v.FakeName).Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public async Task NewAccount_NeverTakesANameASeededAccountHolds_WhenThePoolIsUsedUp()
    {
        await FillPoolWithFriendsAsync();
        var held = new StreamerNamePool().Next(new HashSet<string>());
        var existing = Guid.NewGuid();
        _accounts[existing] = new StreamerIdentity(held, "noodle");

        var provider = await LaunchAsync();

        Assert.NotEqual(held, provider.ForAccount(Guid.NewGuid(), "FakeAlt", "").Name);
        Assert.Equal(held, provider.ForAccount(existing, "FakeAlt", "").Name);
    }

    [Fact]
    public async Task RerollAll_AfterFriendsFillThePool_LeavesEveryAccountAndFriendOnItsOwnAlias()
    {
        await FillPoolWithFriendsAsync();
        var provider = await LaunchAsync();
        var ids = Enumerable.Range(0, 9).Select(_ => Guid.NewGuid()).ToArray();
        foreach (var id in ids) provider.ForAccount(id, "FakeAlt", "");

        await provider.RerollAllAsync();

        var names = ids.Select(id => provider.ForAccount(id, "FakeAlt", "").Name)
            .Concat(Enumerable.Range(0, new StreamerNamePool().Count)
                .Select(i => provider.ForFriend(1000 + i, "FakeFriend", "").Name))
            .ToArray();
        Assert.Equal(names.Length, names.Distinct(StringComparer.Ordinal).Count());
    }
}
