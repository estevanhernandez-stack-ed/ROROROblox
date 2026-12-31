using System.IO;
using System.Net.Http;
using ROROROblox.App.Distribution;
using ROROROblox.App.Plugins;
using ROROROblox.App.Plugins.Adapters;

namespace ROROROblox.Tests;

public class PluginsViewModelMarketplaceTests : IDisposable
{
    private const string PluginId = "626labs.fake";
    private const string ManifestJson =
        """{"schemaVersion":1,"id":"626labs.fake","name":"Fake Plugin","version":"0.1.0","contractVersion":"1.0","publisher":"626 Labs","description":"x","capabilities":["host.events.account-launched"]}""";

    private readonly string _tempRoot;
    private readonly string _pluginsRoot;
    private readonly ConsentStore _consentStore;
    private readonly PluginRegistry _registry;
    private readonly InstalledPluginsLookupAdapter _adapter;
    private readonly PluginInstaller _installer;
    private readonly PluginProcessSupervisor _supervisor;

    public PluginsViewModelMarketplaceTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"ROROROblox-mktplace-{Guid.NewGuid():N}");
        _pluginsRoot = Path.Combine(_tempRoot, "plugins");
        var pluginDir = Path.Combine(_pluginsRoot, PluginId);
        Directory.CreateDirectory(pluginDir);
        File.WriteAllText(Path.Combine(pluginDir, "manifest.json"), ManifestJson);

        _consentStore = new ConsentStore(Path.Combine(_tempRoot, "consent.dat"));
        _registry = new PluginRegistry(_pluginsRoot, _consentStore);
        _adapter = new InstalledPluginsLookupAdapter(_registry);
        _installer = new PluginInstaller(new HttpClient(), _pluginsRoot, (_, _) => Task.CompletedTask, new Version(1, 8, 0, 0));
        _supervisor = new PluginProcessSupervisor(new FakeStarter());
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot)) Directory.Delete(_tempRoot, recursive: true);
    }

    private const string CatalogWithNewerFake =
        """
        [{"id":"626labs.fake","name":"Fake Plugin","description":"d","publisher":"626 Labs","latestVersion":"0.2.0","installUrl":"https://github.com/x/fake/releases/latest/download/"},
        {"id":"626labs.other","name":"Other","description":"d","publisher":"626 Labs","latestVersion":"1.0.0","installUrl":"https://github.com/x/other/releases/latest/download/"}]
        """;

    private PluginsViewModel BuildVm(bool isPackaged) => new(
        _registry, _adapter, _consentStore, _installer, _supervisor,
        _ => Task.FromResult<IReadOnlyList<string>?>(Array.Empty<string>()),
        new FakeDistributionMode(isPackaged),
        new PluginCatalogClient(_ => Task.FromResult(CatalogWithNewerFake)),
        new Version(1, 8, 0, 0));

    [Fact]
    public async Task Unpackaged_CatalogDrivesAvailableAndUpdateBadge()
    {
        var vm = BuildVm(isPackaged: false);

        await vm.LoadAsync();

        Assert.True(vm.MarketplaceEnabled);
        // The installed fake has a newer catalog version → update badge.
        var installedRow = Assert.Single(vm.Plugins);
        Assert.True(installedRow.UpdateAvailable);
        Assert.Contains("0.2.0", installedRow.UpdateLabel);
        // The other catalog entry is not installed → Available.
        var avail = Assert.Single(vm.Available);
        Assert.Equal("626labs.other", avail.Id);
    }

    [Fact]
    public async Task Packaged_NoCatalogFetch_NoAvailable_NoBadges()
    {
        var vm = BuildVm(isPackaged: true);

        await vm.LoadAsync();

        Assert.False(vm.MarketplaceEnabled);
        Assert.Empty(vm.Available);
        Assert.False(Assert.Single(vm.Plugins).UpdateAvailable); // no update state applied when packaged
    }

    [Theory]
    [InlineData(true, true)]   // Store build: no in-app marketplace, so the web link shows
    [InlineData(false, false)] // direct download: Available is in the app, no link needed
    public void WebMarketplaceLink_ShowsOnlyWhereTheInAppMarketplaceIsOff(bool isPackaged, bool expected)
    {
        var vm = BuildVm(isPackaged);

        Assert.Equal(expected, vm.ShowWebMarketplaceLink);
        Assert.NotEqual(vm.MarketplaceEnabled, vm.ShowWebMarketplaceLink);
    }

    // The empty message drew across the Available rows on an unpackaged build with nothing
    // installed (a centred overlay keyed on Plugins.Count alone, from 6ce93c53 to 2026-12-31).
    private void RemoveInstalledFake() => Directory.Delete(Path.Combine(_pluginsRoot, PluginId), recursive: true);

    [Fact]
    public async Task Unpackaged_NothingInstalled_CatalogRows_EmptyMessageIsALineNotTheFullMessage()
    {
        RemoveInstalledFake();
        var vm = BuildVm(isPackaged: false);

        await vm.LoadAsync();

        Assert.Empty(vm.Plugins);
        Assert.Equal(2, vm.Available.Count);
        Assert.True(vm.ShowEmptyListLine);
        Assert.False(vm.ShowEmptyListMessage);
    }

    [Fact]
    public async Task Packaged_NothingInstalled_ShowsTheFullMessage()
    {
        RemoveInstalledFake();
        var vm = BuildVm(isPackaged: true);

        await vm.LoadAsync();

        Assert.True(vm.ShowEmptyListMessage);
        Assert.False(vm.ShowEmptyListLine);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SomethingInstalled_ShowsNeitherEmptyMessage(bool isPackaged)
    {
        var vm = BuildVm(isPackaged);

        await vm.LoadAsync();

        Assert.NotEmpty(vm.Plugins);
        Assert.False(vm.ShowEmptyListMessage);
        Assert.False(vm.ShowEmptyListLine);
    }

    [Fact]
    public async Task CatalogRowsArriving_RaiseBothEmptyFlags()
    {
        RemoveInstalledFake();
        var vm = BuildVm(isPackaged: false);
        var raised = new List<string?>();
        vm.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

        await vm.LoadAsync();

        Assert.Contains(nameof(PluginsViewModel.ShowEmptyListMessage), raised);
        Assert.Contains(nameof(PluginsViewModel.ShowEmptyListLine), raised);
    }

    [Fact]
    public void PluginsPage_EmptyMessagesBindToTheFlags_NotToPluginsCountAlone()
    {
        var xaml = File.ReadAllText(Path.Combine(RepoRoot(), "src", "ROROROblox.App", "Plugins", "PluginsPage.xaml"));

        Assert.Contains("Visibility=\"{Binding ShowEmptyListMessage, Converter={StaticResource BoolToVisibilityConverter}}\"", xaml, StringComparison.Ordinal);
        Assert.Contains("Visibility=\"{Binding ShowEmptyListLine, Converter={StaticResource BoolToVisibilityConverter}}\"", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("{Binding Plugins.Count", xaml, StringComparison.Ordinal);
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "ROROROblox.slnx"))) dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("ROROROblox.slnx not found above the test output");
    }

    [Fact]
    public void WebMarketplaceUrl_IsTheHttpsPageTheReadmeLinks()
    {
        Assert.Equal("https://626labs.dev/rororo-plugins.html", PluginsViewModel.WebMarketplaceUrl);
    }

    private sealed class FakeDistributionMode(bool packaged) : IDistributionMode
    {
        public bool IsPackaged => packaged;
    }

    private sealed class FakeStarter : IPluginProcessStarter
    {
        public List<(string PluginId, string ExePath)> Started { get; } = new();
        public event Action<PluginProcessExit>? ProcessExited;
        /// <summary>Launch reasons in call order (v1.33 item 8).</summary>
        public List<PluginLaunchReason> StartReasons { get; } = [];
        public int Start(string pluginId, string exePath, PluginLaunchReason reason)
        { Started.Add((pluginId, exePath)); StartReasons.Add(reason); return 1; }
        public void Kill(int pid) => ProcessExited?.Invoke(new PluginProcessExit(pid, 1, TimeSpan.FromMinutes(5)));
        public IReadOnlyList<int> FindRunningUnder(string dirPath) => Array.Empty<int>();
    }
}
