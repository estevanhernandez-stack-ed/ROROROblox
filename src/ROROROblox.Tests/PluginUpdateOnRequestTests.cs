using System.IO;
using System.Net.Http;
using Microsoft.Extensions.Time.Testing;
using ROROROblox.App.Distribution;
using ROROROblox.App.Plugins;
using ROROROblox.App.Plugins.Adapters;
using ROROROblox.Core.Plugins;

namespace ROROROblox.Tests;

/// <summary>
/// The click-only fallback (1.45 item 8, design section 7): under <see cref="PluginUpdateCheckMode.OnRequest"/> the
/// Plugins window has a "Check for updates" button that reads each installed plugin that has an address once, the
/// header button and the Settings switch are gone, and nothing automatic reads. The shipped constant stays
/// Scheduled, so under it the new button is not there. The scheduler's own triggers are in
/// <see cref="PluginUpdateSchedulerTests"/>; the header button's mode gate is in <see cref="PluginUpdateNoticeTests"/>.
/// This file holds the Plugins window half and the Settings and XAML wiring.
/// </summary>
public sealed class PluginUpdateOnRequestTests : IDisposable
{
    private const string PluginId = "626labs.fake";
    private const string Source = "https://example.test/fake/";
    private const string ManifestJson =
        """{"schemaVersion":1,"id":"626labs.fake","name":"Fake Plugin","version":"0.1.0","contractVersion":"1.0","publisher":"626 Labs","description":"x","capabilities":[]}""";

    private readonly string _tempRoot = Path.Combine(Path.GetTempPath(), $"ROROROblox-onrequest-{Guid.NewGuid():N}");
    private readonly ConsentStore _consentStore;
    private readonly PluginRegistry _registry;
    private readonly InstalledPluginsLookupAdapter _adapter;
    private readonly PluginInstaller _installer;
    private readonly PluginUpdateStore _store;
    private readonly List<IDisposable> _disposables = [];

    public PluginUpdateOnRequestTests()
    {
        var pluginsRoot = Path.Combine(_tempRoot, "plugins");
        Directory.CreateDirectory(Path.Combine(pluginsRoot, PluginId));
        File.WriteAllText(Path.Combine(pluginsRoot, PluginId, "manifest.json"), ManifestJson);
        _consentStore = new ConsentStore(Path.Combine(_tempRoot, "consent.dat"));
        _registry = new PluginRegistry(pluginsRoot, _consentStore);
        _adapter = new InstalledPluginsLookupAdapter(_registry);
        _installer = new PluginInstaller(new HttpClient(), pluginsRoot, (_, _) => Task.CompletedTask, new Version(1, 8, 0, 0));
        _store = new PluginUpdateStore(Path.Combine(_tempRoot, "plugin-updates.json"));
    }

    public void Dispose()
    {
        foreach (var d in _disposables) d.Dispose();
        _store.Dispose();
        if (Directory.Exists(_tempRoot)) Directory.Delete(_tempRoot, recursive: true);
    }

    private sealed class CountingReader : IPluginUpdateReader
    {
        public int Reads;

        public Task<PluginUpdateResult> CheckAsync(string pluginId, string installedVersion, string address, CancellationToken ct = default)
        {
            Interlocked.Increment(ref Reads);
            return Task.FromResult(new PluginUpdateResult(PluginUpdateOutcome.Newer, "0.2.0"));
        }
    }

    private sealed class FakeDistributionMode(bool isPackaged) : IDistributionMode
    {
        public bool IsPackaged => isPackaged;
    }

    private async Task<(PluginsViewModel Vm, CountingReader Reader)> PageAsync(PluginUpdateCheckMode mode)
    {
        await _consentStore.GrantAsync(PluginId, Array.Empty<string>(), Source);
        _adapter.Refresh();
        var reader = new CountingReader();
        var scheduler = new PluginUpdateScheduler(
            reader,
            _store,
            async _ => (await _registry.ScanAsync())
                .Where(p => !string.IsNullOrWhiteSpace(p.Consent.InstallSource))
                .Select(p => new PluginUpdateTarget(p.Manifest.Id, p.Manifest.Version, p.Consent.InstallSource!))
                .ToList(),
            () => Task.FromResult(true),
            new FakeTimeProvider(new DateTimeOffset(2026, 12, 13, 9, 0, 0, TimeSpan.Zero)),
            mode);
        _disposables.Add(scheduler);
        var vm = new PluginsViewModel(_registry, _adapter, _consentStore, _installer,
            new PluginProcessSupervisor(new NoStarter()),
            _ => Task.FromResult<IReadOnlyList<string>?>(Array.Empty<string>()),
            new FakeDistributionMode(isPackaged: true),
            new PluginCatalogClient(_ => Task.FromResult("[]")),
            new Version(1, 8, 0, 0),
            null,
            null,
            _store,
            scheduler.RunNowAsync,
            mode)
        {
            DispatcherSource = () => null,
        };
        _disposables.Add(vm);
        await vm.LoadAsync();
        return (vm, reader);
    }

    private sealed class NoStarter : IPluginProcessStarter
    {
        public event Action<PluginProcessExit>? ProcessExited { add { } remove { } }
        public int Start(string pluginId, string exePath, PluginLaunchReason reason) => 1;
        public void Kill(int pid) { }
        public IReadOnlyList<int> FindRunningUnder(string dirPath) => Array.Empty<int>();
    }

    [Fact]
    public async Task TheCheckButton_IsThereUnderOnRequest_AndNotUnderScheduled()
    {
        var (onRequest, _) = await PageAsync(PluginUpdateCheckMode.OnRequest);
        Assert.True(onRequest.CheckForUpdatesVisible);

        var (scheduled, _) = await PageAsync(PluginUpdateCheckMode.Scheduled);
        Assert.False(scheduled.CheckForUpdatesVisible);
    }

    [Fact]
    public async Task OpeningTheWindow_ReadsNothing_AndTheButtonReadsOncePerPlugin_ThenTheRowOffersTheUpdate()
    {
        var (vm, reader) = await PageAsync(PluginUpdateCheckMode.OnRequest);
        Assert.Equal(0, reader.Reads); // LoadAsync is what opening the window runs
        Assert.False(vm.Plugins.Single().UpdateAvailable);

        await vm.CheckForUpdatesAsync();

        Assert.Equal(1, reader.Reads);
        var row = vm.Plugins.Single();
        Assert.True(row.UpdateAvailable);
        Assert.Contains("0.2.0", row.UpdateLabel);
        Assert.False(vm.IsBusy);
    }

    [Fact]
    public async Task UnderScheduled_TheCommandDoesNothing()
    {
        var (vm, reader) = await PageAsync(PluginUpdateCheckMode.Scheduled);

        await vm.CheckForUpdatesAsync();

        Assert.Equal(0, reader.Reads);
    }

    [Fact]
    public async Task APassThatThrows_LeavesTheWindowUsable()
    {
        await _consentStore.GrantAsync(PluginId, Array.Empty<string>(), Source);
        _adapter.Refresh();
        var vm = new PluginsViewModel(_registry, _adapter, _consentStore, _installer,
            new PluginProcessSupervisor(new NoStarter()),
            _ => Task.FromResult<IReadOnlyList<string>?>(Array.Empty<string>()),
            new FakeDistributionMode(isPackaged: true),
            new PluginCatalogClient(_ => Task.FromResult("[]")),
            new Version(1, 8, 0, 0),
            null, null, _store,
            () => throw new InvalidOperationException("simulated"),
            PluginUpdateCheckMode.OnRequest)
        {
            DispatcherSource = () => null,
        };
        _disposables.Add(vm);
        await vm.LoadAsync();

        await vm.CheckForUpdatesAsync();

        Assert.False(vm.IsBusy);
        Assert.Single(vm.Plugins);
    }

    // --- XAML and code-behind wiring: the surfaces the mode gates, read from the source tree ---

    private static string Source_(params string[] parts)
    {
        var root = XamlStyleScanner.FindRepoRoot() ?? throw new InvalidOperationException("repo root not found");
        return File.ReadAllText(Path.Combine([root, "src", "ROROROblox.App", .. parts]));
    }

    [Fact]
    public void TheSettingsSwitchAndItsDescription_SitInOnePanel_ThatTheModeHides()
    {
        var xaml = Source_("Preferences", "SettingsPage.xaml");
        var start = xaml.IndexOf("x:Name=\"CheckPluginUpdatesPanel\"", StringComparison.Ordinal);
        Assert.True(start >= 0, "the panel that holds the switch has a name");
        var toggle = xaml.IndexOf("x:Name=\"CheckPluginUpdatesToggle\"", start, StringComparison.Ordinal);
        var description = xaml.IndexOf("SettingsPage_CheckPluginUpdates_Description", start, StringComparison.Ordinal);
        var panelEnd = xaml.IndexOf("</StackPanel>", start, StringComparison.Ordinal);
        Assert.InRange(toggle, start, panelEnd);
        Assert.InRange(description, start, panelEnd);

        var code = Source_("Preferences", "SettingsPage.xaml.cs");
        Assert.Contains("CheckPluginUpdatesPanel.Visibility = ROROROblox.App.Plugins.PluginUpdateCheck.ShowsSetting(_mainViewModel.PluginUpdateMode)", code, StringComparison.Ordinal);
    }

    [Fact]
    public void TheCheckButton_IsNamed_BoundToTheModeAndTheCommand_AndTheLabelIsATranslatedKey()
    {
        var xaml = Source_("Plugins", "PluginsPage.xaml");
        Assert.Contains("AutomationProperties.AutomationId=\"PluginsCheckForUpdates\"", xaml, StringComparison.Ordinal);
        Assert.Contains("Content=\"{loc:Loc PluginsPage_CheckForUpdates}\"", xaml, StringComparison.Ordinal);
        Assert.Contains("Visibility=\"{Binding CheckForUpdatesVisible, Converter={StaticResource BoolToVisibilityConverter}}\"", xaml, StringComparison.Ordinal);
        Assert.Contains("Command=\"{Binding CheckForUpdatesCommand}\"", xaml, StringComparison.Ordinal);
    }

    [Fact]
    public void TheAppHandsThePluginsWindowTheSchedulersRunNow_AndTheShippedMode()
    {
        var app = Source_("App.xaml.cs");
        Assert.Contains("updateScheduler.RunNowAsync,", app, StringComparison.Ordinal);
        // Not the last argument any more: the requested-install sheet follows it (RequestInstall).
        Assert.Contains("ROROROblox.App.Plugins.PluginUpdateCheck.Mode,", app, StringComparison.Ordinal);
    }
}
