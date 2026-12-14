using System.IO;
using ROROROblox.App.Localization;
using ROROROblox.App.Plugins;
using ROROROblox.Core;
using ROROROblox.Core.Plugins;

namespace ROROROblox.Tests;

/// <summary>
/// The main window's "Plugin update" button (1.45 item 7): shown while an installed plugin's stored check says
/// newer, worded for one or several, refreshed when the store changes. The face is the view model; the join of
/// the store to the installed plugins is <see cref="PluginUpdateNotices"/>. No request is made anywhere here.
/// </summary>
[Collection("MutatesUiCulture")]
public sealed class PluginUpdateNoticeTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"rororo-pu-notice-{Guid.NewGuid():N}");
    private readonly List<string> _accountStores = [];
    private readonly List<IDisposable> _disposables = [];

    public PluginUpdateNoticeTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        foreach (var d in _disposables) d.Dispose();
        foreach (var path in _accountStores.Where(File.Exists)) File.Delete(path);
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }

    private sealed class InlineUi : IUiDispatcher
    {
        public void Invoke(Action action) => action();
    }

    private sealed class FakeNotices : IPluginUpdateNotices
    {
        public List<PluginUpdateNotice> Current { get; } = [];
        public event EventHandler? Changed;
        public Task<IReadOnlyList<PluginUpdateNotice>> GetAsync() => Task.FromResult<IReadOnlyList<PluginUpdateNotice>>(Current.ToList());
        public void Raise() => Changed?.Invoke(this, EventArgs.Empty);
    }

    private static PluginUpdateNotice Notice(string id, string name, string installed, string seen) => new(id, name, installed, seen);

    private App.ViewModels.MainViewModel NewVm()
    {
        var (vm, _, _, path) = MainViewModelTests.Build(uiDispatcher: new InlineUi());
        _accountStores.Add(path);
        _disposables.Add(new Stopper(vm));
        return vm;
    }

    private sealed class Stopper(App.ViewModels.MainViewModel vm) : IDisposable
    {
        public void Dispose() => vm.StopPeriodicRefresh();
    }

    [Fact]
    public async Task WithNoNotices_TheButtonIsNotThere()
    {
        var vm = NewVm();
        Assert.False(vm.PluginUpdateButtonVisible);

        vm.PluginUpdateNotices = new FakeNotices();
        await vm.RefreshPluginUpdateNoticesAsync();

        Assert.False(vm.PluginUpdateButtonVisible);
        Assert.Equal(string.Empty, vm.PluginUpdateButtonTooltip);
    }

    [Fact]
    public async Task WithOneNotice_TheButtonShowsAndSaysPluginUpdate_AndTheTooltipNamesIt()
    {
        var notices = new FakeNotices();
        notices.Current.Add(Notice("626labs.ur-task", "RoRoRo Ur Task", "0.13.0", "0.13.1"));
        var vm = NewVm();

        vm.PluginUpdateNotices = notices;
        await vm.RefreshPluginUpdateNoticesAsync();

        Assert.True(vm.PluginUpdateButtonVisible);
        Assert.Equal("Plugin update", vm.PluginUpdateButtonLabel);
        Assert.Equal("RoRoRo Ur Task 0.13.1 is out. You have 0.13.0.", vm.PluginUpdateButtonTooltip);
    }

    [Fact]
    public async Task WithThreeNotices_TheLabelCountsThem_AndTheTooltipHasOneLineEach()
    {
        var notices = new FakeNotices();
        notices.Current.Add(Notice("a", "Alpha", "1.0.0", "1.1.0"));
        notices.Current.Add(Notice("b", "Beta", "2.0.0", "2.0.1"));
        notices.Current.Add(Notice("c", "Gamma", "0.1.0", "0.2.0"));
        var vm = NewVm();

        vm.PluginUpdateNotices = notices;
        await vm.RefreshPluginUpdateNoticesAsync();

        Assert.Equal("3 plugin updates", vm.PluginUpdateButtonLabel);
        var lines = vm.PluginUpdateButtonTooltip.Split('\n');
        Assert.Equal(3, lines.Length);
        Assert.Equal("Beta 2.0.1 is out. You have 2.0.0.", lines[1]);
    }

    [Fact]
    public async Task WhenTheStoreChanges_TheButtonFollows_AndRaisesItsProperties()
    {
        var notices = new FakeNotices();
        var vm = NewVm();
        vm.PluginUpdateNotices = notices;
        await vm.RefreshPluginUpdateNoticesAsync();
        var raised = new List<string>();
        vm.PropertyChanged += (_, e) => raised.Add(e.PropertyName ?? "");

        notices.Current.Add(Notice("a", "Alpha", "1.0.0", "1.1.0"));
        notices.Raise();
        await vm.RefreshPluginUpdateNoticesAsync(); // the raise started one; this one is awaited

        Assert.True(vm.PluginUpdateButtonVisible);
        Assert.Contains(nameof(vm.PluginUpdateButtonVisible), raised);
        Assert.Contains(nameof(vm.PluginUpdateButtonLabel), raised);

        notices.Current.Clear();
        notices.Raise();
        await vm.RefreshPluginUpdateNoticesAsync();
        Assert.False(vm.PluginUpdateButtonVisible);
    }

    [Fact]
    public async Task UnderOnRequest_TheHeaderButtonStaysHidden_EvenWithANewerRowStored()
    {
        var notices = new FakeNotices();
        notices.Current.Add(Notice("a", "Alpha", "1.0.0", "1.1.0"));
        var vm = NewVm();
        vm.PluginUpdateMode = PluginUpdateCheckMode.OnRequest;

        vm.PluginUpdateNotices = notices;
        await vm.RefreshPluginUpdateNoticesAsync();

        Assert.False(vm.PluginUpdateButtonVisible);

        vm.PluginUpdateMode = PluginUpdateCheckMode.Scheduled; // the same stored row shows under the shipped mode
        Assert.True(vm.PluginUpdateButtonVisible);
    }

    [Fact]
    public void TheButtonsClickOpensThePluginsWindow()
    {
        var vm = NewVm();
        var opened = 0;
        vm.RequestOpenPlugins += (_, _) => opened++;

        vm.OpenPluginsCommand.Execute(null);

        Assert.Equal(1, opened);
    }

    // --- the join of the store to the installed plugins ---

    private InstalledPlugin Plugin(string id, string name, string version) => new()
    {
        Manifest = PluginManifest.Parse(
            "{\"schemaVersion\":1,\"id\":\"" + id + "\",\"name\":\"" + name + "\",\"version\":\"" + version
            + "\",\"contractVersion\":\"1.0\",\"publisher\":\"x\",\"description\":\"x\",\"capabilities\":[]}"),
        InstallDir = Path.Combine(_dir, id),
        Consent = new ConsentRecord { PluginId = id, GrantedCapabilities = [], InstallSource = "https://example.test/" + id + "/" },
    };

    private static PluginUpdateRow Row(string outcome, string? seen) =>
        new() { CheckedAtUtc = DateTimeOffset.UtcNow, Outcome = outcome, SeenVersion = seen };

    [Fact]
    public async Task OnlyInstalledPluginsWithANewerOutcomeAndAVersionAheadOfDisk_AreNotices()
    {
        using var store = new PluginUpdateStore(Path.Combine(_dir, "plugin-updates.json"));
        await store.SaveRowAsync("t.a", Row(PluginUpdateStore.Newer, "1.1.0"));
        await store.SaveRowAsync("t.b", Row(PluginUpdateStore.NeedsNewerRororo, "2.0.0")); // not a notice: no Update to offer
        await store.SaveRowAsync("t.c", Row(PluginUpdateStore.Newer, "0.1.0")); // stale: disk caught up
        await store.SaveRowAsync("gone", Row(PluginUpdateStore.Newer, "9.0.0")); // not installed any more
        await store.SaveRowAsync("t.d", Row(PluginUpdateStore.Current, "1.0.0"));
        IReadOnlyList<InstalledPlugin> installed =
            [Plugin("t.a", "Alpha", "1.0.0"), Plugin("t.b", "Beta", "1.0.0"), Plugin("t.c", "Gamma", "0.1.0"), Plugin("t.d", "Delta", "1.0.0")];
        using var notices = new PluginUpdateNotices(store, () => Task.FromResult(installed));

        var list = await notices.GetAsync();

        var only = Assert.Single(list);
        Assert.Equal(new PluginUpdateNotice("t.a", "Alpha", "1.0.0", "1.1.0"), only);
    }

    [Fact]
    public async Task AStoreWriteOrRemove_RaisesChanged_ButARemoveOfNothingDoesNot()
    {
        using var store = new PluginUpdateStore(Path.Combine(_dir, "plugin-updates.json"));
        using var notices = new PluginUpdateNotices(store, () => Task.FromResult<IReadOnlyList<InstalledPlugin>>([]));
        var raised = 0;
        notices.Changed += (_, _) => raised++;

        await store.SaveRowAsync("t.a", Row(PluginUpdateStore.Newer, "1.1.0"));
        Assert.Equal(1, raised);
        await store.RemoveRowAsync("nothing-here");
        Assert.Equal(1, raised);
        await store.RemoveRowAsync("t.a");
        Assert.Equal(2, raised);
    }

    [Fact]
    public async Task TheWholeChain_AStoreWriteMakesTheButtonAppear_AndARemoveMakesItGo()
    {
        using var store = new PluginUpdateStore(Path.Combine(_dir, "plugin-updates.json"));
        IReadOnlyList<InstalledPlugin> installed = [Plugin("t.a", "Alpha", "1.0.0")];
        using var notices = new PluginUpdateNotices(store, () => Task.FromResult(installed));
        var vm = NewVm();
        vm.PluginUpdateNotices = notices;
        await vm.RefreshPluginUpdateNoticesAsync();
        Assert.False(vm.PluginUpdateButtonVisible);

        await store.SaveRowAsync("t.a", Row(PluginUpdateStore.Newer, "1.1.0"));
        await vm.RefreshPluginUpdateNoticesAsync();
        Assert.True(vm.PluginUpdateButtonVisible);

        await store.RemoveRowAsync("t.a");
        await vm.RefreshPluginUpdateNoticesAsync();
        Assert.False(vm.PluginUpdateButtonVisible);
    }
}
