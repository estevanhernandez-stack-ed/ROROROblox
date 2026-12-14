using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using ROROROblox.App.Distribution;
using ROROROblox.App.Plugins;
using ROROROblox.App.Plugins.Adapters;
using ROROROblox.Core;
using ROROROblox.Core.Plugins;

namespace ROROROblox.Tests;

/// <summary>
/// <c>RequestInstall</c> (design 2026-12-11-plugin-update-notices, section 13): a plugin hands the host one
/// link, and the host runs the pasted-link install behind its own consent sheet. These tests drive the real
/// <see cref="PluginsViewModel"/>, the real <see cref="PluginInstaller"/> and the real
/// <see cref="PluginInstallRequestCoordinator"/> over a stub HTTP handler and a temp folder. The address
/// carries a fake secret in its query string so a leak into a log line or an answer fails a test.
/// </summary>
public class PluginInstallRequestTests : IDisposable
{
    private const string NewId = "626labs.newcomer";
    private const string AskerId = "626labs.library";
    private const string Secret = "fake-secret-value";
    private const string Url = "https://example.test/newcomer/?token=" + Secret;
    private const string HostCap = "host.queries.accounts";
    private const string SystemCap = "system.prevent-sleep";

    private readonly string _tempRoot;
    private readonly string _pluginsRoot;
    private readonly ConsentStore _consentStore;
    private readonly PluginRegistry _registry;
    private readonly InstalledPluginsLookupAdapter _adapter;
    private readonly StubHttpHandler _http = new();
    private readonly FakeStarter _starter = new();
    private readonly PluginProcessSupervisor _supervisor;
    private readonly PluginInstaller _installer;
    private readonly CapturingLogger<PluginsViewModel> _vmLog = new();
    private readonly CapturingLogger<PluginInstaller> _installerLog = new();
    private readonly CapturingLogger<PluginInstallRequestCoordinator> _coordinatorLog = new();
    private readonly List<(PluginManifest Manifest, string RequestedBy)> _sheets = [];

    public PluginInstallRequestTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"ROROROblox-request-install-{Guid.NewGuid():N}");
        _pluginsRoot = Path.Combine(_tempRoot, "plugins");
        Directory.CreateDirectory(_pluginsRoot);
        _consentStore = new ConsentStore(Path.Combine(_tempRoot, "consent.dat"));
        _registry = new PluginRegistry(_pluginsRoot, _consentStore);
        _adapter = new InstalledPluginsLookupAdapter(_registry);
        _supervisor = new PluginProcessSupervisor(_starter);
        _installer = new PluginInstaller(new HttpClient(_http), _pluginsRoot,
            (_, _) => Task.CompletedTask, new Version(1, 8, 0, 0), _installerLog);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot)) Directory.Delete(_tempRoot, recursive: true);
    }

    // ---------------------------------------------------------------- fixtures

    private static string ManifestJson(string id, string version, string? minHost = null, params string[] capabilities)
        => "{\"schemaVersion\":1,\"id\":\"" + id + "\",\"name\":\"Newcomer\",\"version\":\"" + version
           + "\",\"contractVersion\":\"1.0\",\"publisher\":\"626 Labs\",\"description\":\"x\","
           + (minHost is null ? "" : "\"minHostVersion\":\"" + minHost + "\",")
           + "\"capabilities\":[" + string.Join(",", capabilities.Select(c => "\"" + c + "\"")) + "]}";

    private static byte[] Zip(string manifestJson)
    {
        using var ms = new MemoryStream();
        using (var archive = new System.IO.Compression.ZipArchive(ms, System.IO.Compression.ZipArchiveMode.Create, leaveOpen: true))
        {
            var entry = archive.CreateEntry("manifest.json");
            using var w = new StreamWriter(entry.Open(), Encoding.UTF8);
            w.Write(manifestJson);
        }
        return ms.ToArray();
    }

    private static string Sha(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

    private void Respond(string text) => _http.EnqueueResponse(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(text) });
    private void Respond(byte[] bytes) => _http.EnqueueResponse(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) });

    /// <summary>Queues manifest, hash and zip, in the order the install asks for them.</summary>
    private void QueueInstall(string id = NewId, string? minHost = null)
    {
        var json = ManifestJson(id, "1.0.0", minHost, HostCap, SystemCap);
        var zip = Zip(json);
        Respond(json);
        Respond(Sha(zip));
        Respond(zip);
    }

    private PluginsViewModel NewVm(Func<PluginManifest, string, Task<IReadOnlyList<string>?>>? sheet)
        => new(_registry, _adapter, _consentStore, _installer, _supervisor,
            _ => throw new InvalidOperationException("the plain sheet must not be used for a requested install"),
            new FakeDistributionMode(),
            new PluginCatalogClient(_ => Task.FromResult("[]")),
            new Version(1, 8, 0, 0),
            _vmLog,
            showRequestedConsentSheet: sheet)
        {
            DispatcherSource = () => null,
        };

    private Task<IReadOnlyList<string>?> Sheet(PluginManifest m, string by, IReadOnlyList<string>? answer)
    {
        _sheets.Add((m, by));
        return Task.FromResult(answer);
    }

    private PluginInstallRequestCoordinator NewCoordinator(IPluginInstallSurface surface)
        => new(new InstalledPluginsLookupAdapter(_registry), new InlineDispatcher(), () => surface, _coordinatorLog);

    private static void AssertNoSecret(IEnumerable<string> lines)
    {
        foreach (var line in lines)
        {
            Assert.DoesNotContain(Secret, line);
            Assert.DoesNotContain("example.test", line);
        }
    }

    private IEnumerable<string> AllLogLines()
        => _vmLog.Snapshot().Concat(_installerLog.Snapshot()).Concat(_coordinatorLog.Snapshot());

    // ---------------------------------------------------------------- the five answers

    [Fact]
    public async Task GrantedSheet_Answers_Installed_AndStoresTheRequestAddress()
    {
        QueueInstall();
        using var vm = NewVm((m, by) => Sheet(m, by, [HostCap]));

        var result = await vm.InstallRequestedAsync("RoRoRo Library", Url);

        Assert.Equal(PluginInstallOutcomes.Installed, result.Outcome);
        Assert.Equal(string.Empty, result.Detail);
        Assert.True(Directory.Exists(Path.Combine(_pluginsRoot, NewId)));
        var record = Assert.Single(await _consentStore.ListAsync());
        Assert.Equal(NewId, record.PluginId);
        Assert.Equal(PluginInstaller.NormalizeAddress(Url), record.InstallSource);
        Assert.Equal([HostCap], record.GrantedCapabilities);
        Assert.Contains(_starter.Started, s => s.PluginId == NewId);
        AssertNoSecret(AllLogLines());
    }

    [Fact]
    public async Task DeclinedSheet_Answers_Declined_AndLeavesNothingOnDisk()
    {
        QueueInstall();
        using var vm = NewVm((m, by) => Sheet(m, by, null));

        var result = await vm.InstallRequestedAsync("RoRoRo Library", Url);

        Assert.Equal(PluginInstallOutcomes.Declined, result.Outcome);
        Assert.Equal(string.Empty, result.Detail);
        // The manifest and nothing else: a decline downloads no hash and no zip (the owner's ruling, 2026-12-14).
        Assert.Single(_http.Requests);
        // No plugin folder, no .incoming, no .previous: the plugins folder is exactly as it started.
        Assert.Empty(Directory.GetFileSystemEntries(_pluginsRoot));
        Assert.Empty(await _consentStore.ListAsync());
        Assert.Empty(_starter.Started);
        AssertNoSecret(AllLogLines());
    }

    [Fact]
    public async Task InstalledId_Answers_AlreadyInstalled_AndChangesNothing_AndFetchesOnlyTheManifest()
    {
        var dir = Path.Combine(_pluginsRoot, NewId);
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "manifest.json"), ManifestJson(NewId, "0.1.0", null, HostCap));
        File.WriteAllText(Path.Combine(dir, "payload.txt"), "old payload");
        await _consentStore.GrantAsync(NewId, [HostCap], "https://elsewhere.test/old/");
        _adapter.Refresh();
        var before = Snapshot(dir);
        Respond(ManifestJson(NewId, "2.0.0", null, HostCap, SystemCap));
        using var vm = NewVm((m, by) => Sheet(m, by, [HostCap, SystemCap]));

        var result = await vm.InstallRequestedAsync("RoRoRo Library", Url);

        Assert.Equal(PluginInstallOutcomes.AlreadyInstalled, result.Outcome);
        Assert.Equal(before, Snapshot(dir));
        Assert.False(Directory.Exists(dir + ".incoming"));
        Assert.Empty(_sheets);
        // The manifest and nothing else: no hash, no zip.
        Assert.Single(_http.Requests);
        var record = Assert.Single(await _consentStore.ListAsync());
        Assert.Equal("https://elsewhere.test/old/", record.InstallSource);
        AssertNoSecret(AllLogLines());
        AssertNoSecret([result.Detail]);
    }

    [Fact]
    public async Task ManifestNeedingANewerHost_Answers_NeedsNewerRoRoRo_AfterOnlyTheManifest()
    {
        Respond(ManifestJson(NewId, "1.0.0", "9.0.0.0", HostCap));
        using var vm = NewVm((m, by) => Sheet(m, by, [HostCap]));

        var result = await vm.InstallRequestedAsync("RoRoRo Library", Url);

        Assert.Equal(PluginInstallOutcomes.NeedsNewerRoRoRo, result.Outcome);
        Assert.Single(_http.Requests);
        Assert.Empty(Directory.GetFileSystemEntries(_pluginsRoot));
        Assert.Empty(_sheets);
        Assert.Empty(await _consentStore.ListAsync());
        AssertNoSecret(AllLogLines());
        AssertNoSecret([result.Detail]);
    }

    [Fact]
    public async Task AFailedDownload_Answers_Failed_WithAConstantDetail_AndNoAddressAnywhere()
    {
        Respond(ManifestJson(NewId, "1.0.0", null, HostCap));
        Respond("0000");                       // manifest.sha256
        _http.EnqueueResponse(new HttpResponseMessage(HttpStatusCode.NotFound)); // plugin.zip
        using var vm = NewVm((m, by) => Sheet(m, by, [HostCap]));

        var result = await vm.InstallRequestedAsync("RoRoRo Library", Url);

        Assert.Equal(PluginInstallOutcomes.Failed, result.Outcome);
        Assert.Equal(PluginInstallDetails.InstallFailed, result.Detail);
        Assert.Empty(Directory.GetFileSystemEntries(_pluginsRoot));
        // The sheet came first and was granted; the download after it failed, so no grant is stored.
        Assert.Single(_sheets);
        Assert.Empty(await _consentStore.ListAsync());
        Assert.Empty(_starter.Started);
        AssertNoSecret(AllLogLines());
        AssertNoSecret([result.Detail, vm.StatusBanner ?? string.Empty]);
    }

    [Fact]
    public async Task TheSheet_ShowsBeforeAnythingPastTheManifestIsFetched()
    {
        QueueInstall();
        var requestsWhenTheSheetShowed = -1;
        var entriesWhenTheSheetShowed = -1;
        using var vm = NewVm((m, by) =>
        {
            requestsWhenTheSheetShowed = _http.Requests.Count;
            entriesWhenTheSheetShowed = Directory.GetFileSystemEntries(_pluginsRoot).Length;
            return Sheet(m, by, [HostCap]);
        });

        var result = await vm.InstallRequestedAsync("RoRoRo Library", Url);

        Assert.Equal(PluginInstallOutcomes.Installed, result.Outcome);
        Assert.Equal(1, requestsWhenTheSheetShowed);  // manifest.json only
        Assert.Equal(0, entriesWhenTheSheetShowed);   // nothing on disk yet
        Assert.Equal(3, _http.Requests.Count);        // then the hash and the zip
    }

    [Fact]
    public async Task AnUnreadableManifest_Answers_Failed_WithAConstantDetail()
    {
        _http.EnqueueResponse(new HttpResponseMessage(HttpStatusCode.NotFound));
        using var vm = NewVm((m, by) => Sheet(m, by, [HostCap]));

        var result = await vm.InstallRequestedAsync("RoRoRo Library", Url);

        Assert.Equal(PluginInstallOutcomes.Failed, result.Outcome);
        Assert.Equal(PluginInstallDetails.ManifestUnreadable, result.Detail);
        AssertNoSecret(AllLogLines());
        AssertNoSecret([result.Detail, vm.StatusBanner ?? string.Empty]);
    }

    [Fact]
    public async Task AnAddressThatIsNotHttps_Answers_Failed_BeforeAnyRequest()
    {
        using var vm = NewVm((m, by) => Sheet(m, by, [HostCap]));

        var result = await vm.InstallRequestedAsync("RoRoRo Library", "http://example.test/newcomer/?token=" + Secret);

        Assert.Equal(PluginInstallOutcomes.Failed, result.Outcome);
        Assert.Equal(PluginInstallDetails.NotHttps, result.Detail);
        Assert.Empty(_http.Requests);
        AssertNoSecret([result.Detail]);
    }

    [Fact]
    public async Task WithoutARequestSheet_NothingIsFetchedOrInstalled()
    {
        QueueInstall();
        using var vm = NewVm(sheet: null);

        var result = await vm.InstallRequestedAsync("RoRoRo Library", Url);

        Assert.Equal(PluginInstallOutcomes.Failed, result.Outcome);
        Assert.Empty(_http.Requests);
        Assert.Empty(Directory.GetFileSystemEntries(_pluginsRoot));
    }

    // ---------------------------------------------------------------- the sheet

    [Fact]
    public async Task TheSheet_IsHandedTheManifest_AndTheNameOfThePluginThatAsked()
    {
        QueueInstall();
        using var vm = NewVm((m, by) => Sheet(m, by, null));

        await vm.InstallRequestedAsync("RoRoRo Library", Url);

        var shown = Assert.Single(_sheets);
        Assert.Equal("RoRoRo Library", shown.RequestedBy);
        Assert.Equal(NewId, shown.Manifest.Id);
    }

    [Fact]
    public void OnTheRequestPath_EveryCapabilityArrivesUnticked_WhileAFreshPastedInstallPreTicksHostOnes()
    {
        // The fresh-install default: host.* pre-ticked, system.* not.
        var freshHost = new ConsentSheet.CapabilityRow(HostCap);
        var freshSystem = new ConsentSheet.CapabilityRow(SystemCap);
        Assert.True(freshHost.IsGranted);
        Assert.False(freshSystem.IsGranted);

        // The request path: nothing is pre-ticked, host.* included.
        var requestedHost = new ConsentSheet.CapabilityRow(HostCap, prefill: null, requested: true);
        var requestedSystem = new ConsentSheet.CapabilityRow(SystemCap, prefill: null, requested: true);
        Assert.False(requestedHost.IsGranted);
        Assert.False(requestedSystem.IsGranted);
        Assert.False(requestedHost.IsNew);
        // Host-enforced is a fact about the capability, not about the tick.
        Assert.True(requestedHost.IsHostEnforced);
    }

    // ---------------------------------------------------------------- the coordinator

    [Fact]
    public async Task ASecondRequest_WhileOneIsOpen_Answers_Failed_AnotherInstallWaiting_FromAnyPlugin()
    {
        QueueInstall();
        var sheetOpen = new TaskCompletionSource<IReadOnlyList<string>?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var sheetShown = new TaskCompletionSource();
        using var vm = NewVm((m, by) => { sheetShown.TrySetResult(); return sheetOpen.Task; });
        var coordinator = NewCoordinator(vm);

        var first = coordinator.RequestInstallAsync(AskerId, Url);
        await sheetShown.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.True(coordinator.IsOpen);
        var requestsWhileOpen = _http.Requests.Count;

        var second = await coordinator.RequestInstallAsync("626labs.someone-else", "https://example.test/other/");

        Assert.Equal(PluginInstallOutcomes.Failed, second.Outcome);
        Assert.Equal(PluginInstallDetails.AnotherInstallWaiting, second.Detail);
        Assert.Equal(requestsWhileOpen, _http.Requests.Count);     // the second request fetched nothing
        Assert.False(first.IsCompleted);                           // and the first still waits for the person

        sheetOpen.SetResult([HostCap]);
        var firstResult = await first.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(PluginInstallOutcomes.Installed, firstResult.Outcome);
        Assert.False(coordinator.IsOpen);
        AssertNoSecret(AllLogLines());
    }

    [Fact]
    public async Task TheGate_ReopensAfterTheAnswer()
    {
        var calls = 0;
        var surface = new StubSurface((by, url) =>
        {
            calls++;
            return Task.FromResult(PluginInstallResult.Installed());
        });
        var coordinator = NewCoordinator(surface);

        await coordinator.RequestInstallAsync(AskerId, Url);
        var second = await coordinator.RequestInstallAsync(AskerId, Url);

        Assert.Equal(PluginInstallOutcomes.Installed, second.Outcome);
        Assert.Equal(2, calls);
    }

    [Fact]
    public async Task TheCoordinator_NamesTheAskerFromItsManifest_AndPassesTheAddressOn()
    {
        var dir = Path.Combine(_pluginsRoot, AskerId);
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "manifest.json"), ManifestJson(AskerId, "1.0.0", null, "host.commands.request-install").Replace("Newcomer", "RoRoRo Library"));
        await _consentStore.GrantAsync(AskerId, ["host.commands.request-install"]);
        _adapter.Refresh();
        string? seenBy = null;
        string? seenUrl = null;
        var coordinator = new PluginInstallRequestCoordinator(_adapter, new InlineDispatcher(),
            () => new StubSurface((by, url) => { seenBy = by; seenUrl = url; return Task.FromResult(PluginInstallResult.Installed()); }),
            _coordinatorLog);

        await coordinator.RequestInstallAsync(AskerId, Url);

        Assert.Equal("RoRoRo Library", seenBy);
        Assert.Equal(Url, seenUrl);
        AssertNoSecret(_coordinatorLog.Snapshot());
    }

    [Fact]
    public async Task TheCoordinator_Answers_Failed_WhenThePluginsWindowDoesNotOpen()
    {
        var coordinator = new PluginInstallRequestCoordinator(_adapter, new InlineDispatcher(), () => null, _coordinatorLog);

        var result = await coordinator.RequestInstallAsync(AskerId, Url);

        Assert.Equal(PluginInstallOutcomes.Failed, result.Outcome);
        Assert.Equal(PluginInstallDetails.NoWindow, result.Detail);
        Assert.False(coordinator.IsOpen);
    }

    [Fact]
    public async Task TheCoordinator_KeepsTheAddressOutOfTheLog_WhenTheSurfaceThrows()
    {
        var coordinator = NewCoordinator(new StubSurface((_, url) => throw new InvalidOperationException("GET " + url + " exploded")));

        var result = await coordinator.RequestInstallAsync(AskerId, Url);

        Assert.Equal(PluginInstallOutcomes.Failed, result.Outcome);
        Assert.Equal(PluginInstallDetails.InstallFailed, result.Detail);
        AssertNoSecret(_coordinatorLog.Snapshot());
        Assert.False(coordinator.IsOpen);
    }

    [Fact]
    public async Task AnEmptyAddress_Answers_Failed_WithoutTakingTheGate()
    {
        var coordinator = NewCoordinator(new StubSurface((_, _) => Task.FromResult(PluginInstallResult.Installed())));

        var result = await coordinator.RequestInstallAsync(AskerId, "  ");

        Assert.Equal(PluginInstallDetails.NoAddress, result.Detail);
        Assert.False(coordinator.IsOpen);
    }

    // ---------------------------------------------------------------- helpers

    private static SortedDictionary<string, string> Snapshot(string dir)
        => new(Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories)
            .ToDictionary(f => Path.GetRelativePath(dir, f), f => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(f)))));

    private sealed class InlineDispatcher : IUiDispatcher
    {
        public void Invoke(Action action) => action();
    }

    private sealed class StubSurface(Func<string, string, Task<PluginInstallResult>> run) : IPluginInstallSurface
    {
        public Task<PluginInstallResult> InstallRequestedAsync(string requestedBy, string url) => run(requestedBy, url);
    }

    private sealed class FakeStarter : IPluginProcessStarter
    {
        private int _nextPid = 4242;
        public List<(string PluginId, string ExePath)> Started { get; } = [];
        public event Action<PluginProcessExit>? ProcessExited;

        public int Start(string pluginId, string exePath, PluginLaunchReason reason)
        {
            Started.Add((pluginId, exePath));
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
