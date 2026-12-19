using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using ROROROblox.App.Distribution;
using ROROROblox.App.Localization;
using ROROROblox.App.Plugins;
using ROROROblox.App.Plugins.Adapters;
using ROROROblox.Core.Plugins;

namespace ROROROblox.Tests;

/// <summary>
/// An update asks first and replaces second (design section 5): the new version's consent sheet shows
/// before anything is downloaded, and any failure before the swap leaves the installed folder as it
/// was. Everything here runs on a stub HTTP handler and a temp folder.
/// </summary>
public class PluginUpdateTests : IDisposable
{
    private const string PluginId = "626labs.fake";
    private const string Source = "https://example.test/fake/?token=fake-secret-value";
    private const string Launched = "host.events.account-launched";
    private const string Activity = "host.queries.account-activity";
    private const string Accounts = "host.queries.accounts";
    private const string Notify = "system.notifications";

    private readonly string _tempRoot;
    private readonly string _pluginsRoot;
    private readonly string _installDir;
    private readonly ConsentStore _consentStore;
    private readonly PluginRegistry _registry;
    private readonly InstalledPluginsLookupAdapter _adapter;
    private readonly StubHttpHandler _http = new();
    private readonly FakeStarter _starter = new();
    private readonly PluginProcessSupervisor _supervisor;
    private readonly List<string> _stops = [];
    private readonly PluginInstaller _installer;
    private readonly CapturingLogger<PluginsViewModel> _vmLog = new();
    private readonly CapturingLogger<PluginInstaller> _installerLog = new();

    public PluginUpdateTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"ROROROblox-update-{Guid.NewGuid():N}");
        _pluginsRoot = Path.Combine(_tempRoot, "plugins");
        _installDir = Path.Combine(_pluginsRoot, PluginId);
        Directory.CreateDirectory(_installDir);
        File.WriteAllText(Path.Combine(_installDir, "manifest.json"), ManifestJson("0.1.0", Launched, Activity, Notify));
        File.WriteAllText(Path.Combine(_installDir, "payload.txt"), "old payload");
        Directory.CreateDirectory(Path.Combine(_installDir, "sub"));
        File.WriteAllText(Path.Combine(_installDir, "sub", "deep.txt"), "old deep");

        _consentStore = new ConsentStore(Path.Combine(_tempRoot, "consent.dat"));
        _registry = new PluginRegistry(_pluginsRoot, _consentStore);
        _adapter = new InstalledPluginsLookupAdapter(_registry);
        _supervisor = new PluginProcessSupervisor(_starter);
        _installer = new PluginInstaller(new HttpClient(_http), _pluginsRoot,
            (id, _) => { _stops.Add(id); return Task.CompletedTask; }, new Version(1, 8, 0, 0), _installerLog);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot)) Directory.Delete(_tempRoot, recursive: true);
    }

    private static string ManifestJson(string version, params string[] capabilities)
        => "{\"schemaVersion\":1,\"id\":\"" + PluginId + "\",\"name\":\"Fake Plugin\",\"version\":\"" + version
           + "\",\"contractVersion\":\"1.0\",\"publisher\":\"626 Labs\",\"description\":\"x\",\"capabilities\":["
           + string.Join(",", capabilities.Select(c => "\"" + c + "\"")) + "]}";

    private static byte[] Zip(string manifestJson, params (string Name, string Body)[] extra)
    {
        using var ms = new MemoryStream();
        using (var archive = new System.IO.Compression.ZipArchive(ms, System.IO.Compression.ZipArchiveMode.Create, leaveOpen: true))
        {
            var entry = archive.CreateEntry("manifest.json");
            using (var w = new StreamWriter(entry.Open(), Encoding.UTF8)) w.Write(manifestJson);
            foreach (var (name, body) in extra)
            {
                var e = archive.CreateEntry(name);
                using var w = new StreamWriter(e.Open(), Encoding.UTF8);
                w.Write(body);
            }
        }
        return ms.ToArray();
    }

    private static string Sha(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

    private void Respond(string text) => _http.EnqueueResponse(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(text) });
    private void Respond(byte[] bytes) => _http.EnqueueResponse(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) });

    /// <summary>Queues manifest, hash and zip for the new version. <paramref name="sha"/> overrides the true hash.</summary>
    private void QueueNewVersion(string version, byte[]? zip = null, string? sha = null, params string[] capabilities)
    {
        var json = ManifestJson(version, capabilities.Length > 0 ? capabilities : [Launched, Activity, Accounts, Notify]);
        zip ??= Zip(json, ("payload.txt", "new payload"));
        Respond(json);
        Respond(sha ?? Sha(zip));
        Respond(zip);
    }

    /// <summary>Folder content as path to content hash, so "byte for byte" is an assertion and not a feeling.</summary>
    private static SortedDictionary<string, string> Snapshot(string dir)
        => new(Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories)
            .ToDictionary(f => Path.GetRelativePath(dir, f), f => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(f)))));

    private async Task<(PluginsViewModel Vm, PluginRow Row)> BuildAsync(
        Func<PluginManifest, ConsentPrefill, Task<IReadOnlyList<string>?>> sheet, bool running = true)
    {
        await _consentStore.GrantAsync(PluginId, [Launched, Activity], Source);
        _adapter.Refresh();
        var vm = new PluginsViewModel(_registry, _adapter, _consentStore, _installer, _supervisor,
            _ => throw new InvalidOperationException("the plain sheet must not be used for an update"),
            new FakeDistributionMode(),
            new PluginCatalogClient(_ => Task.FromResult("[]")),
            new Version(1, 8, 0, 0),
            _vmLog,
            sheet);
        // Exit updates run inline, as on the UI thread in production. Without this, a test run after
        // another test has built a WPF App queues them to a dispatcher that never runs, and a banner
        // assertion passes or fails by suite order (GoodUpdate did, 2026-12-13).
        vm.DispatcherSource = () => null;
        await vm.LoadAsync();
        var row = vm.Plugins.Single();
        if (running) _supervisor.Start(row.Plugin, PluginLaunchReason.Manual);
        return (vm, row);
    }

    private void AssertUntouched(SortedDictionary<string, string> before)
    {
        Assert.Equal(before, Snapshot(_installDir));
        Assert.False(Directory.Exists(_installDir + ".incoming"));
        Assert.False(Directory.Exists(_installDir + ".previous"));
    }

    [Fact]
    public async Task Cancelled_Sheet_LeavesOldFolderAndPluginRunning()
    {
        var (vm, row) = await BuildAsync((_, _) => Task.FromResult<IReadOnlyList<string>?>(null));
        using var vmGuard = vm;
        var before = Snapshot(_installDir);
        QueueNewVersion("0.2.0");

        await vm.UpdatePluginAsync(row);

        Assert.Single(_http.Requests); // the manifest, and nothing downloaded
        Assert.Empty(_stops);
        AssertUntouched(before);
        Assert.Single(_starter.Started);
        Assert.Contains(PluginId, _supervisor.RunningPids.Keys);
        Assert.Equal("0.1.0", Assert.Single(await _registry.ScanAsync()).Manifest.Version);
    }

    [Theory]
    [InlineData("0.0.9")]     // older than the installed 0.1.0
    [InlineData("0.1.0")]     // same
    [InlineData("banana")]    // does not parse: never newer (was "any difference", before 1.45)
    public async Task NotNewerOfferedVersion_ShowsNoSheet_AndDownloadsNothing(string offered)
    {
        var sheetShown = false;
        var (vm, row) = await BuildAsync((_, _) => { sheetShown = true; return Task.FromResult<IReadOnlyList<string>?>(null); });
        using var vmGuard = vm;
        var before = Snapshot(_installDir);
        QueueNewVersion(offered);

        await vm.UpdatePluginAsync(row);

        Assert.False(sheetShown);
        Assert.Single(_http.Requests); // the manifest, and nothing downloaded
        Assert.Empty(_stops);
        AssertUntouched(before);
    }

    [Fact]
    public async Task HashMismatch_LeavesOldFolderAndPluginRunning()
    {
        var (vm, row) = await BuildAsync((m, _) => Task.FromResult<IReadOnlyList<string>?>(m.Capabilities.ToList()));
        using var vmGuard = vm;
        var before = Snapshot(_installDir);
        QueueNewVersion("0.2.0", sha: new string('0', 64));

        await vm.UpdatePluginAsync(row);

        Assert.Empty(_stops);
        AssertUntouched(before);
        Assert.Single(_starter.Started);
        Assert.Contains(PluginId, _supervisor.RunningPids.Keys);
        Assert.StartsWith("Update failed", vm.StatusBanner);
    }

    [Fact]
    public async Task UnreadableZip_LeavesOldFolderPluginRunningAndNoIncoming()
    {
        var (vm, row) = await BuildAsync((m, _) => Task.FromResult<IReadOnlyList<string>?>(m.Capabilities.ToList()));
        using var vmGuard = vm;
        var before = Snapshot(_installDir);
        var junk = Encoding.UTF8.GetBytes("this is not a zip file at all");
        QueueNewVersion("0.2.0", zip: junk); // hash matches, so only the unpack can refuse it

        await vm.UpdatePluginAsync(row);

        Assert.Empty(_stops);
        AssertUntouched(before);
        Assert.Single(_starter.Started);
        Assert.StartsWith("Update failed", vm.StatusBanner);
    }

    [Fact]
    public async Task ZipSlip_LeavesOldFolderAndNoIncoming()
    {
        var (vm, row) = await BuildAsync((m, _) => Task.FromResult<IReadOnlyList<string>?>(m.Capabilities.ToList()));
        using var vmGuard = vm;
        var before = Snapshot(_installDir);
        var json = ManifestJson("0.2.0", Launched);
        QueueNewVersion("0.2.0", zip: Zip(json, ("../escaped.txt", "x")), capabilities: [Launched]);

        await vm.UpdatePluginAsync(row);

        Assert.Empty(_stops);
        AssertUntouched(before);
        Assert.False(File.Exists(Path.Combine(_pluginsRoot, "escaped.txt")));
    }

    [Fact]
    public async Task GoodUpdate_PutsNewVersionInPlace_KeepsAddress_AndStartsWithReasonUpdate()
    {
        IReadOnlyList<string>? shown = null;
        var (vm, row) = await BuildAsync((m, _) =>
        {
            // The person unticks one of the old grants and leaves the new capability off.
            shown = [Launched, Notify];
            return Task.FromResult<IReadOnlyList<string>?>(shown);
        });
        using var vmGuard = vm;
        QueueNewVersion("0.2.0");

        await vm.UpdatePluginAsync(row);

        var scanned = Assert.Single(await _registry.ScanAsync());
        Assert.Equal("0.2.0", scanned.Manifest.Version);
        Assert.Equal("new payload", File.ReadAllText(Path.Combine(_installDir, "payload.txt")));
        Assert.False(File.Exists(Path.Combine(_installDir, "sub", "deep.txt"))); // the folder is the new one, not a merge
        Assert.False(Directory.Exists(_installDir + ".incoming"));
        Assert.False(Directory.Exists(_installDir + ".previous"));
        Assert.Equal(new[] { PluginId }, _stops);

        var record = (await _consentStore.ListAsync()).Single(r => r.PluginId == PluginId);
        Assert.Equal(shown, record.GrantedCapabilities);
        Assert.Equal(PluginInstaller.NormalizeAddress(Source), record.InstallSource);

        Assert.Equal(2, _starter.Started.Count);
        Assert.Equal(PluginLaunchReason.Update, _starter.StartReasons.Last());
        Assert.StartsWith("Fake Plugin updated", vm.StatusBanner);
    }

    [Fact]
    public async Task GoodUpdate_OfAPluginThatWasNotRunning_DoesNotStartIt()
    {
        var (vm, row) = await BuildAsync((m, _) => Task.FromResult<IReadOnlyList<string>?>(m.Capabilities.ToList()), running: false);
        using var vmGuard = vm;
        QueueNewVersion("0.2.0");

        await vm.UpdatePluginAsync(row);

        Assert.Equal("0.2.0", Assert.Single(await _registry.ScanAsync()).Manifest.Version);
        Assert.Empty(_starter.Started);
    }

    [Fact]
    public async Task Sheet_ArrivesWithOldGrantsTicked_AndNewCapabilitiesUnticked()
    {
        ConsentPrefill? seen = null;
        PluginManifest? shownManifest = null;
        var (vm, row) = await BuildAsync((m, p) =>
        {
            shownManifest = m;
            seen = p;
            return Task.FromResult<IReadOnlyList<string>?>(null);
        });
        using var vmGuard = vm;
        QueueNewVersion("0.2.0");

        await vm.UpdatePluginAsync(row);

        Assert.Equal("0.2.0", shownManifest!.Version);
        var rows = shownManifest.Capabilities.Select(c => new ConsentSheet.CapabilityRow(c, seen)).ToDictionary(r => r.Id);

        // Granted to the installed version: ticked, not marked.
        Assert.True(rows[Launched].IsGranted);
        Assert.True(rows[Activity].IsGranted);
        Assert.False(rows[Launched].IsNew);
        // Declared before but never granted: stays off, and is not "new".
        Assert.False(rows[Notify].IsGranted);
        Assert.False(rows[Notify].IsNew);
        // Added by this version: unticked and marked, even though host.* rows tick by default on a fresh install.
        Assert.False(rows[Accounts].IsGranted);
        Assert.True(rows[Accounts].IsNew);
    }

    [Fact]
    public void FreshInstallSheet_KeepsItsDefaults()
    {
        var host = new ConsentSheet.CapabilityRow(Launched);
        var system = new ConsentSheet.CapabilityRow(Notify);

        Assert.True(host.IsGranted);
        Assert.False(system.IsGranted);
        Assert.False(host.IsNew);
        Assert.False(system.IsNew);
    }

    [Fact]
    public async Task FailedSecondRename_RestoresTheOldFolder()
    {
        _installer.MoveDirectory = (from, to) =>
        {
            if (from.EndsWith(".incoming", StringComparison.Ordinal)) throw new IOException("simulated: cannot move the new folder in");
            Directory.Move(from, to);
        };
        var (vm, row) = await BuildAsync((m, _) => Task.FromResult<IReadOnlyList<string>?>(m.Capabilities.ToList()));
        using var vmGuard = vm;
        var before = Snapshot(_installDir);
        QueueNewVersion("0.2.0");

        await vm.UpdatePluginAsync(row);

        AssertUntouched(before);
        Assert.Equal("0.1.0", Assert.Single(await _registry.ScanAsync()).Manifest.Version);
        var record = (await _consentStore.ListAsync()).Single(r => r.PluginId == PluginId);
        Assert.Equal(new[] { Launched, Activity }, record.GrantedCapabilities); // consent was not rewritten
        Assert.StartsWith("Update failed", vm.StatusBanner);
    }

    [Fact]
    public async Task FailedSwap_AfterTheStop_StartsTheOldVersionAgain()
    {
        // The stop hook really ends the plugin here, as the production hook does.
        var installer = new PluginInstaller(new HttpClient(_http), _pluginsRoot,
            (id, _) => { _stops.Add(id); _starter.Kill(_supervisor.RunningPids[id]); return Task.CompletedTask; },
            new Version(1, 8, 0, 0), _installerLog)
        {
            MoveDirectory = (from, to) =>
            {
                if (from.EndsWith(".incoming", StringComparison.Ordinal)) throw new IOException("simulated");
                Directory.Move(from, to);
            },
        };
        await _consentStore.GrantAsync(PluginId, [Launched, Activity], Source);
        _adapter.Refresh();
        using var vm = new PluginsViewModel(_registry, _adapter, _consentStore, installer, _supervisor,
            _ => throw new InvalidOperationException(), new FakeDistributionMode(),
            new PluginCatalogClient(_ => Task.FromResult("[]")), new Version(1, 8, 0, 0), _vmLog,
            (m, _) => Task.FromResult<IReadOnlyList<string>?>(m.Capabilities.ToList()))
        {
            DispatcherSource = () => null,
        };
        await vm.LoadAsync();
        var row = vm.Plugins.Single();
        _supervisor.Start(row.Plugin, PluginLaunchReason.Manual);
        QueueNewVersion("0.2.0");

        await vm.UpdatePluginAsync(row);

        Assert.Equal("0.1.0", Assert.Single(await _registry.ScanAsync()).Manifest.Version);
        Assert.Contains(PluginId, _supervisor.RunningPids.Keys);
        Assert.Equal(PluginLaunchReason.Restart, _starter.StartReasons.Last());
    }

    [Fact]
    public async Task NoNewerVersion_SaysSo_AndShowsNoSheet()
    {
        var shown = 0;
        var (vm, row) = await BuildAsync((_, _) => { shown++; return Task.FromResult<IReadOnlyList<string>?>(null); });
        using var vmGuard = vm;
        QueueNewVersion("0.1.0");

        await vm.UpdatePluginAsync(row);

        Assert.Equal(0, shown);
        Assert.Single(_http.Requests);
        Assert.Contains("up to date", vm.StatusBanner);
    }

    [Fact]
    public async Task NoAddressInAnyLogLine()
    {
        var (vm, row) = await BuildAsync((m, _) => Task.FromResult<IReadOnlyList<string>?>(m.Capabilities.ToList()));
        using var vmGuard = vm;
        QueueNewVersion("0.2.0");
        await vm.UpdatePluginAsync(row);
        QueueNewVersion("0.3.0", sha: new string('0', 64));
        await vm.UpdatePluginAsync(vm.Plugins.Single());

        foreach (var line in _vmLog.Snapshot().Concat(_installerLog.Snapshot()))
        {
            Assert.DoesNotContain("example.test", line, StringComparison.Ordinal);
            Assert.DoesNotContain("fake-secret-value", line, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task ReadManifestAsync_ReadsTheManifestAndNothingElse()
    {
        Respond(ManifestJson("0.4.0", Launched));

        var manifest = await _installer.ReadManifestAsync("https://example.test/fake");

        Assert.Equal("0.4.0", manifest.Version);
        var request = Assert.Single(_http.Requests);
        Assert.EndsWith("/fake/manifest.json", request.RequestUri!.AbsolutePath);
        Assert.Empty(_stops);
    }

    [Fact]
    public async Task Registry_IgnoresUpdateSiblings_AndStartupCleanRemovesThem()
    {
        var incoming = _installDir + ".incoming";
        Directory.CreateDirectory(incoming);
        File.WriteAllText(Path.Combine(incoming, "manifest.json"), ManifestJson("9.9.9", Launched));
        var stray = Path.Combine(_pluginsRoot, "other.previous");
        Directory.CreateDirectory(stray);
        File.WriteAllText(Path.Combine(stray, "manifest.json"), ManifestJson("9.9.9", Launched));

        var scanned = await _registry.ScanAsync();
        Assert.Equal("0.1.0", Assert.Single(scanned).Manifest.Version);

        Assert.Equal(2, _registry.CleanUpdateLeftovers());
        Assert.False(Directory.Exists(incoming));
        Assert.False(Directory.Exists(stray));
        Assert.True(Directory.Exists(_installDir));
    }

    [Fact]
    public void StartupClean_PutsBackAPreviousFolderWhoseHomeIsGone()
    {
        // A crash between the two renames leaves the old version only as .previous.
        var previous = _installDir + ".previous";
        Directory.Move(_installDir, previous);

        Assert.Equal(1, _registry.CleanUpdateLeftovers());

        Assert.True(File.Exists(Path.Combine(_installDir, "payload.txt")));
        Assert.False(Directory.Exists(previous));
    }

    [Fact]
    public async Task FreshInstall_ThatFailsToUnpack_LeavesAWorkingPluginInPlace()
    {
        var before = Snapshot(_installDir);
        var junk = Encoding.UTF8.GetBytes("not a zip");
        Respond(ManifestJson("0.2.0", Launched));
        Respond(Sha(junk));
        Respond(junk);

        await Assert.ThrowsAnyAsync<Exception>(() => _installer.InstallAsync("https://example.test/fake/", []));

        AssertUntouched(before);
        Assert.Empty(_stops);
    }

    // === 1.45 item 7: the stored check feeds the row on both builds; banners scrub addresses; rows clear ===

    private const string FakeQuerySecret = "https://example.invalid/p/?token=FAKE-SECRET-123";

    /// <summary>A pasted link a 1.46 install accepts: no ? or # part. The fake secret sits in the path.</summary>
    private const string PastedSource = "https://example.test/fake-secret-value/";

    private const string FakePathSecret = "https://example.invalid/FAKE-SECRET-123/";

    private PluginUpdateStore NewUpdateStore() => new(Path.Combine(_tempRoot, "plugin-updates.json"));

    private static PluginUpdateRow Row(string outcome, string? seen, string? minHost = null) =>
        new() { CheckedAtUtc = DateTimeOffset.UtcNow, Outcome = outcome, SeenVersion = seen, MinHostVersion = minHost };

    private PluginsViewModel NewVm(PluginUpdateStore store, bool packaged = false) =>
        new(_registry, _adapter, _consentStore, _installer, _supervisor,
            m => Task.FromResult<IReadOnlyList<string>?>(m.Capabilities.ToList()),
            new FakeDistributionMode(packaged),
            new PluginCatalogClient(_ => Task.FromResult("[]")),
            new Version(1, 8, 0, 0),
            _vmLog,
            (m, _) => Task.FromResult<IReadOnlyList<string>?>(m.Capabilities.ToList()),
            store)
        {
            DispatcherSource = () => null,
        };

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ANewerStoredCheck_ShowsTheUpdateLabelAndButton_OnPackagedAndUnpackagedAlike(bool packaged)
    {
        await _consentStore.GrantAsync(PluginId, [Launched, Activity], Source);
        _adapter.Refresh();
        using var store = NewUpdateStore();
        await store.SaveRowAsync(PluginId, Row(PluginUpdateStore.Newer, "0.2.0"));
        using var vm = NewVm(store, packaged);

        await vm.LoadAsync();

        var row = vm.Plugins.Single();
        Assert.Equal(!packaged, vm.MarketplaceEnabled);
        Assert.True(row.UpdateAvailable);
        Assert.Equal("Update available (0.1.0 \u2192 0.2.0)", row.UpdateLabel);
        Assert.Equal(string.Empty, row.NoticeLine);
    }

    [Fact]
    public async Task ACurrentOrStaleStoredCheck_ShowsNoUpdate()
    {
        await _consentStore.GrantAsync(PluginId, [Launched, Activity], Source);
        _adapter.Refresh();
        using var store = NewUpdateStore();
        using var vm = NewVm(store, packaged: true);

        await store.SaveRowAsync(PluginId, Row(PluginUpdateStore.Current, "0.1.0"));
        await vm.LoadAsync();
        Assert.False(vm.Plugins.Single().UpdateAvailable);

        // A "newer" that names a version no newer than the one on disk is stale, and is not shown.
        await store.SaveRowAsync(PluginId, Row(PluginUpdateStore.Newer, "0.1.0"));
        await vm.LoadAsync();
        Assert.False(vm.Plugins.Single().UpdateAvailable);
    }

    [Fact]
    public async Task APluginWithNoStoredAddress_SaysSo_AndOffersNoUpdateButton()
    {
        await _consentStore.GrantAsync(PluginId, [Launched, Activity]); // no address kept
        _adapter.Refresh();
        using var store = NewUpdateStore();
        await store.SaveRowAsync(PluginId, Row(PluginUpdateStore.Newer, "0.2.0")); // even a stray row cannot offer one
        using var vm = NewVm(store, packaged: true);

        await vm.LoadAsync();

        var row = vm.Plugins.Single();
        Assert.Equal("No update address yet. Install it once more from its link and RoRoRo will tell you about updates.", row.NoticeLine);
        Assert.False(row.UpdateAvailable);
    }

    [Fact]
    public async Task ANeedsNewerRororoCheck_NamesTheVersionItNeeds_AndOffersNoUpdateButton()
    {
        await _consentStore.GrantAsync(PluginId, [Launched, Activity], Source);
        _adapter.Refresh();
        using var store = NewUpdateStore();
        await store.SaveRowAsync(PluginId, Row(PluginUpdateStore.NeedsNewerRororo, "0.3.0", "1.46"));
        using var vm = NewVm(store, packaged: true);

        await vm.LoadAsync();

        var row = vm.Plugins.Single();
        Assert.Equal("0.3.0 is out and needs RoRoRo 1.46 or newer.", row.NoticeLine);
        Assert.False(row.UpdateAvailable);
    }

    [Fact]
    public async Task AFailedUpdate_ShowsNoAddressInTheBanner()
    {
        await _consentStore.GrantAsync(PluginId, [Launched, Activity], FakeQuerySecret);
        _adapter.Refresh();
        using var store = NewUpdateStore();
        using var vm = NewVm(store);
        await vm.LoadAsync();
        _http.EnqueueResponse(new HttpResponseMessage(HttpStatusCode.InternalServerError));

        await vm.UpdatePluginAsync(vm.Plugins.Single());

        Assert.StartsWith("Update failed", vm.StatusBanner);
        Assert.Contains("<url>", vm.StatusBanner);
        Assert.DoesNotContain("example.invalid", vm.StatusBanner, StringComparison.Ordinal);
        Assert.DoesNotContain("FAKE-SECRET-123", vm.StatusBanner, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AFailedInstall_ShowsNoAddressInTheBanner()
    {
        using var store = NewUpdateStore();
        using var vm = NewVm(store);
        vm.InstallUrlInput = FakePathSecret;
        _http.EnqueueResponse(new HttpResponseMessage(HttpStatusCode.InternalServerError));

        await vm.InstallAsync();

        Assert.StartsWith("Install failed", vm.StatusBanner);
        Assert.Contains("<url>", vm.StatusBanner);
        Assert.DoesNotContain("example.invalid", vm.StatusBanner, StringComparison.Ordinal);
        Assert.DoesNotContain("FAKE-SECRET-123", vm.StatusBanner, StringComparison.Ordinal);
    }

    [Fact]
    public void AnAddressInAnyOtherPluginBanner_IsScrubbedToo()
    {
        var withAddress = SafeMessageOf(new InvalidOperationException("GET " + FakeQuerySecret + " returned 500."));
        Assert.Equal("GET <url> returned 500.", withAddress);
    }

    private static string SafeMessageOf(Exception ex) => PluginsViewModel.SafeMessage(ex);

    [Fact]
    public async Task ASuccessfulUpdate_ClearsTheStoredCheck_AndLeavesOtherPluginsRowsAlone()
    {
        await _consentStore.GrantAsync(PluginId, [Launched, Activity], Source);
        _adapter.Refresh();
        using var store = NewUpdateStore();
        await store.SaveRowAsync(PluginId, Row(PluginUpdateStore.Newer, "0.2.0"));
        await store.SaveRowAsync("626labs.other", Row(PluginUpdateStore.Newer, "9.0.0"));
        using var vm = NewVm(store);
        await vm.LoadAsync();
        QueueNewVersion("0.2.0");

        await vm.UpdatePluginAsync(vm.Plugins.Single());

        Assert.StartsWith("Fake Plugin updated", vm.StatusBanner);
        var rows = await store.ReadAsync();
        Assert.False(rows.ContainsKey(PluginId));
        Assert.True(rows.ContainsKey("626labs.other"));
        Assert.False(vm.Plugins.Single().UpdateAvailable);
    }

    [Fact]
    public async Task ASuccessfulInstall_ClearsTheStoredCheck()
    {
        using var store = NewUpdateStore();
        await store.SaveRowAsync(PluginId, Row(PluginUpdateStore.Newer, "0.2.0"));
        using var vm = NewVm(store);
        vm.InstallUrlInput = PastedSource;
        QueueNewVersion("0.2.0");

        await vm.InstallAsync();

        Assert.DoesNotContain("failed", vm.StatusBanner ?? "", StringComparison.OrdinalIgnoreCase);
        Assert.False((await store.ReadAsync()).ContainsKey(PluginId));
    }

    // --- The pasted-link install asks first, downloads second (1.46) ---

    private PluginsViewModel NewInstallVm(Func<PluginManifest, Task<IReadOnlyList<string>?>> sheet) =>
        new(_registry, _adapter, _consentStore, _installer, _supervisor,
            sheet,
            new FakeDistributionMode(),
            new PluginCatalogClient(_ => Task.FromResult("[]")),
            new Version(1, 8, 0, 0),
            _vmLog)
        {
            DispatcherSource = () => null,
        };

    [Fact]
    public async Task APastedLinkInstall_ShowsTheSheetAfterTheManifestOnly_AndACancelDownloadsNothing()
    {
        // Seen 2026-12-15: the sheet for a 63 MB plugin took a long time to appear, because the whole
        // plugin.zip came down first, and a cancel then deleted the folder it had unpacked.
        var before = Snapshot(_installDir);
        var requestsAtSheet = -1;
        using var vm = NewInstallVm(_ => { requestsAtSheet = _http.Requests.Count; return Task.FromResult<IReadOnlyList<string>?>(null); });
        QueueNewVersion("0.2.0");
        vm.InstallUrlInput = PastedSource;

        await vm.InstallAsync();

        Assert.Equal(1, requestsAtSheet);
        var only = Assert.Single(_http.Requests);
        Assert.EndsWith("manifest.json", only.RequestUri!.OriginalString, StringComparison.Ordinal);
        Assert.Equal(Loc.Get("Plugin_InstallCancelled"), vm.StatusBanner);
        AssertUntouched(before);
        Assert.Empty(await _consentStore.ListAsync());
    }

    [Fact]
    public async Task APastedLinkInstall_ThatNeedsANewerRoRoRo_IsRefusedBeforeTheSheet()
    {
        var sheetShown = false;
        using var vm = NewInstallVm(_ => { sheetShown = true; return Task.FromResult<IReadOnlyList<string>?>([Launched]); });
        Respond(ManifestJson("0.2.0", Launched).Replace("\"capabilities\"", "\"minHostVersion\":\"99.0.0.0\",\"capabilities\"", StringComparison.Ordinal));
        vm.InstallUrlInput = PastedSource;

        await vm.InstallAsync();

        Assert.False(sheetShown);
        Assert.Single(_http.Requests);
        Assert.StartsWith("Install failed", vm.StatusBanner);
        Assert.Contains("99.0.0.0", vm.StatusBanner, StringComparison.Ordinal);
    }

    [Fact]
    public async Task APastedLinkInstall_DownloadsAfterTheClick_AndRecordsTheGrant()
    {
        var requestsAtSheet = -1;
        using var vm = NewInstallVm(m => { requestsAtSheet = _http.Requests.Count; return Task.FromResult<IReadOnlyList<string>?>(m.Capabilities.ToList()); });
        QueueNewVersion("0.2.0");
        vm.InstallUrlInput = PastedSource;

        await vm.InstallAsync();

        Assert.Equal(1, requestsAtSheet);
        Assert.Equal(3, _http.Requests.Count);
        Assert.Equal("new payload", File.ReadAllText(Path.Combine(_installDir, "payload.txt")));
        var record = Assert.Single(await _consentStore.ListAsync());
        Assert.Equal(PluginId, record.PluginId);
        Assert.Equal(string.Empty, vm.InstallUrlInput);
    }

    [Theory]
    [InlineData("https://example.test/fake/?token=fake-secret-value")]
    [InlineData("https://example.test/fake/#fake-secret-value")]
    [InlineData("https://example.test/fake?x=1#y")]
    [InlineData("example.test/fake/?token=fake-secret-value")]
    public async Task APastedLinkWithAQueryOrAFragment_IsRefusedBeforeAnyFetch_AndNeverLogged(string pasted)
    {
        // The owner's ruling, 2026-12-14: refuse at paste. The installer adds manifest.json to the end of the
        // link, so ?token=x became ?token=x/manifest.json, and a # part was never sent at all.
        var before = Snapshot(_installDir);
        var sheetShown = false;
        using var vm = NewInstallVm(_ => { sheetShown = true; return Task.FromResult<IReadOnlyList<string>?>(null); });
        QueueNewVersion("0.2.0");
        vm.InstallUrlInput = pasted;

        await vm.InstallAsync();

        Assert.Empty(_http.Requests);
        Assert.False(sheetShown);
        Assert.Equal(Loc.Get("Plugin_InstallAddressHasQuery"), vm.StatusBanner);
        Assert.Equal(pasted, vm.InstallUrlInput); // kept, so the person can edit it
        AssertUntouched(before);
        Assert.Empty(await _consentStore.ListAsync());
        foreach (var line in _vmLog.Snapshot().Concat(_installerLog.Snapshot()))
        {
            Assert.DoesNotContain("example.test", line, StringComparison.Ordinal);
            Assert.DoesNotContain("fake-secret-value", line, StringComparison.Ordinal);
        }
    }

    [Theory]
    [InlineData("https://example.test/fake/", false)]
    [InlineData("https://github.com/o/r/releases/latest/download/", false)]
    [InlineData("https://example.test/fake/?", true)]
    [InlineData("https://example.test/fake/#", true)]
    public void HasQueryOrFragment_ReadsTheText(string address, bool expected)
        => Assert.Equal(expected, PluginsViewModel.HasQueryOrFragment(address));

    [Fact]
    public async Task ARemove_DropsTheStoredCheck()
    {
        await _consentStore.GrantAsync(PluginId, [Launched, Activity], Source);
        _adapter.Refresh();
        using var store = NewUpdateStore();
        await store.SaveRowAsync(PluginId, Row(PluginUpdateStore.Newer, "0.2.0"));
        using var vm = NewVm(store);
        await vm.LoadAsync();

        await vm.RevokeAsync(vm.Plugins.Single());

        Assert.False((await store.ReadAsync()).ContainsKey(PluginId));
    }

    private sealed class FakeStarter : IPluginProcessStarter
    {
        private int _nextPid = 4242;
        public List<(string PluginId, string ExePath)> Started { get; } = [];
        public List<PluginLaunchReason> StartReasons { get; } = [];
        public event Action<PluginProcessExit>? ProcessExited;

        public int Start(string pluginId, string exePath, PluginLaunchReason reason)
        {
            Started.Add((pluginId, exePath));
            StartReasons.Add(reason);
            return _nextPid++;
        }

        public void Kill(int pid) => ProcessExited?.Invoke(new PluginProcessExit(pid, 1, TimeSpan.FromMinutes(5)));

        public IReadOnlyList<int> FindRunningUnder(string dirPath) => [];
    }

    private sealed class FakeDistributionMode(bool isPackaged = false) : IDistributionMode
    {
        public bool IsPackaged => isPackaged;
    }
}
