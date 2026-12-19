using System.Globalization;
using Grpc.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using ROROROblox.App.Plugins;
using ROROROblox.App.Plugins.Adapters;
using ROROROblox.PluginContract;

namespace ROROROblox.Tests;

/// <summary>
/// Contract 0.16.0 (1.46, for Ur Plug): RoRoRo's UI language (ungated, a read and a state stream) and
/// the installed-plugins list (id and version only, behind host.queries.installed-plugins, the owner's
/// ruling 2026-12-18).
/// </summary>
public sealed class PluginLanguageAndInstalledListTests
{
    // ---- helpers ------------------------------------------------------------------------------

    private static InstalledPlugin Plugin(string id, string version, params string[] caps) => new()
    {
        Manifest = new PluginManifest
        {
            SchemaVersion = 1,
            Id = id,
            Name = "Name of " + id,
            Version = version,
            ContractVersion = "1.0",
            Publisher = "626",
            Description = "x",
            Capabilities = caps,
        },
        InstallDir = @"C:\fake\plugins\" + id,
        Consent = new ConsentRecord { PluginId = id, GrantedCapabilities = caps, AutostartEnabled = false },
    };

    private sealed class Registry(params InstalledPlugin[] plugins) : IInstalledPluginsLookup
    {
        public InstalledPlugin? FindById(string id) => plugins.FirstOrDefault(p => p.Manifest.Id == id);
        public IReadOnlyList<InstalledPlugin> All() => plugins.OrderBy(p => p.Manifest.Id, StringComparer.Ordinal).ToList();
    }

    private sealed class FakeLanguage(string current) : IUiLanguageSource
    {
        public string Current { get; private set; } = current;
        public event Action<string>? Changed;
        public int Subscribers => Changed?.GetInvocationList().Length ?? 0;

        public void Switch(string culture)
        {
            Current = culture;
            Changed?.Invoke(culture);
        }
    }

    private sealed class Writer<T> : IServerStreamWriter<T>
    {
        private readonly List<T> _written = [];
        public WriteOptions? WriteOptions { get; set; }
        public IReadOnlyList<T> Written { get { lock (_written) return _written.ToList(); } }

        public Task WriteAsync(T message)
        {
            lock (_written) _written.Add(message);
            return Task.CompletedTask;
        }

        public async Task WaitForAsync(int count)
        {
            var deadline = DateTime.UtcNow.AddSeconds(5);
            while (Written.Count < count && DateTime.UtcNow < deadline) await Task.Delay(10);
            Assert.True(Written.Count >= count, $"Expected {count} writes, saw {Written.Count}.");
        }
    }

    private static PluginHostService Host(IInstalledPluginsLookup registry, IUiLanguageSource? language = null) =>
        new(registry, "1.46.0", "1.0",
            Unused<IPluginHostStateProvider>(),
            Unused<IRunningAccountsProvider>(),
            new InProcessPluginEventBus(),
            Unused<IPluginLaunchInvoker>(),
            new PluginUITranslator(Unused<IPluginUIHost>()),
            Unused<IActivitySnapshotProvider>(),
            Unused<IAccountActivityMarker>(),
            Unused<IPluginAccountStopper>(),
            uiLanguage: language);

    /// <summary>A dependency these handlers never touch: the wiring test's do-nothing proxy.</summary>
    private static T Unused<T>() where T : class =>
        System.Reflection.DispatchProxy.Create<T, PluginInstallRequestWiringTests.DoNothingProxy>();

    // ---- the UI language ----------------------------------------------------------------------

    [Fact]
    public async Task GetUiLanguage_AnswersTheSourcesLanguage()
    {
        var host = Host(new Registry(), new FakeLanguage("pt-BR"));

        var answer = await host.GetUiLanguage(new Empty(), FakeServerCallContext.Create());

        Assert.Equal("pt-BR", answer.Culture);
    }

    [Fact]
    public async Task GetUiLanguage_WithNoSource_FailsCleanly_AndNeverClaimsEnglish()
    {
        var host = Host(new Registry());

        var ex = await Assert.ThrowsAsync<RpcException>(() => host.GetUiLanguage(new Empty(), FakeServerCallContext.Create()));

        Assert.Equal(StatusCode.FailedPrecondition, ex.StatusCode);
    }

    [Fact]
    public async Task TheLanguageStream_SendsTheCurrentLanguageFirst_ThenEachSwitch_AndLetsGoOnDisconnect()
    {
        var language = new FakeLanguage("en");
        var host = Host(new Registry(), language);
        var writer = new Writer<UiLanguage>();
        using var cts = new CancellationTokenSource();

        var stream = host.SubscribeUiLanguageChanged(new SubscriptionRequest(), writer, FakeServerCallContext.Create("SubscribeUiLanguageChanged", cts.Token));
        await writer.WaitForAsync(1);
        language.Switch("de");
        await writer.WaitForAsync(2);
        language.Switch("tr");
        await writer.WaitForAsync(3);
        cts.Cancel();
        await stream;

        Assert.Equal(["en", "de", "tr"], writer.Written.Select(w => w.Culture));
        Assert.Equal(0, language.Subscribers);
    }

    [Fact]
    public async Task TheLanguageStream_WithNoSource_EndsAtOnce()
    {
        var host = Host(new Registry());
        var writer = new Writer<UiLanguage>();

        await host.SubscribeUiLanguageChanged(new SubscriptionRequest(), writer, FakeServerCallContext.Create())
            .WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Empty(writer.Written);
    }

    [Theory]
    [InlineData("", "en")]
    [InlineData("fr", "fr")]
    [InlineData("pt-BR", "pt-BR")]
    [InlineData("tr", "tr")]
    public void TheFeed_NamesTheCulture_AndTheNeutralCultureIsEnglish(string culture, string expected) =>
        Assert.Equal(expected, UiLanguageFeed.NameOf(CultureInfo.GetCultureInfo(culture)));

    [Fact]
    public void TheFeed_ReadsTheSourceOnEveryCall_AndRaisesTheNewName()
    {
        var culture = CultureInfo.GetCultureInfo("en");
        EventHandler? raise = null;
        var feed = new UiLanguageFeed(() => culture, h => raise += h);
        var seen = new List<string>();
        feed.Changed += seen.Add;

        Assert.Equal("en", feed.Current);
        culture = CultureInfo.GetCultureInfo("ru");
        raise!(null, EventArgs.Empty);

        Assert.Equal("ru", feed.Current);
        Assert.Equal(["ru"], seen);
    }

    // ---- the installed-plugins list -----------------------------------------------------------

    [Fact]
    public async Task GetInstalledPlugins_AnswersIdAndVersion_OfEveryPlugin_InIdOrder()
    {
        var host = Host(new Registry(
            Plugin("dev.626labs.urplug", "0.3.0", PluginCapability.HostQueriesInstalledPlugins),
            Plugin("dev.626labs.urafk", "1.2.0"),
            Plugin("dev.626labs.urscore", "0.5.8")));

        var list = await host.GetInstalledPlugins(new Empty(), FakeServerCallContext.Create());

        Assert.Equal(
            ["dev.626labs.urafk 1.2.0", "dev.626labs.urplug 0.3.0", "dev.626labs.urscore 0.5.8"],
            list.Plugins.Select(p => $"{p.PluginId} {p.Version}"));
    }

    [Fact]
    public void TheListCarriesTwoFields_AndNothingElse()
    {
        // The ruling: id and version only. A new field on the message is a new thing a plugin learns
        // about the person's other plugins, and needs its own decision.
        Assert.Equal(
            ["plugin_id", "version"],
            InstalledPluginInfo.Descriptor.Fields.InFieldNumberOrder().Select(f => f.Name));
    }

    [Fact]
    public async Task NoPluginsInstalled_IsAnEmptyList()
    {
        var list = await Host(new Registry()).GetInstalledPlugins(new Empty(), FakeServerCallContext.Create());

        Assert.Empty(list.Plugins);
    }

    // ---- gates, the sheet line and the wiring -------------------------------------------------

    [Fact]
    public void TheListIsGated_ByItsOwnCapability_AndTheLanguageIsNot()
    {
        Assert.True(RpcMethodCapabilityMap.TryGetRequired("GetInstalledPlugins", out var listCap));
        Assert.Equal("host.queries.installed-plugins", listCap);
        Assert.True(RpcMethodCapabilityMap.TryGetRequired("GetUiLanguage", out var get));
        Assert.Null(get);
        Assert.True(RpcMethodCapabilityMap.TryGetRequired("SubscribeUiLanguageChanged", out var sub));
        Assert.Null(sub);
    }

    [Fact]
    public void TheCapability_IsKnown_HostEnforced_AndHasItsOwnSheetLine()
    {
        const string cap = PluginCapability.HostQueriesInstalledPlugins;

        Assert.True(PluginCapability.IsKnown(cap));
        Assert.True(PluginCapability.IsHostEnforced(cap));
        Assert.Equal(
            ROROROblox.App.Localization.Loc.Get("Plugin_Cap_InstalledPlugins"),
            PluginCapability.Display(cap));
        Assert.NotEqual(PluginCapability.Display(PluginCapability.HostCommandsRequestInstall), PluginCapability.Display(cap));
    }

    [Fact]
    public void ProductionDi_RegistersTheLanguageFeed_AndTheHostIsHandedIt()
    {
        var services = new ServiceCollection();
        global::ROROROblox.App.App.ConfigureServices(services, NullLoggerFactory.Instance);

        var feed = Assert.Single(services, d => d.ServiceType == typeof(IUiLanguageSource));
        Assert.Equal(ServiceLifetime.Singleton, feed.Lifetime);
        using (var provider = services.BuildServiceProvider())
        {
            Assert.IsType<UiLanguageFeed>(provider.GetRequiredService<IUiLanguageSource>());
        }

        var host = Assert.Single(services, d => d.ServiceType == typeof(PluginHostService));
        var language = new FakeLanguage("fr");
        var built = (PluginHostService)host.ImplementationFactory!(new StubProvider(language));
        Assert.Same(language, built.UiLanguageForTests);
    }

    /// <summary>Hands the host factory the fake language source and a do-nothing proxy for everything else.</summary>
    private sealed class StubProvider(IUiLanguageSource language) : IServiceProvider
    {
        private readonly Dictionary<Type, object> _made = [];

        public object? GetService(Type serviceType)
        {
            if (serviceType == typeof(IUiLanguageSource)) return language;
            if (serviceType == typeof(ROROROblox.Core.Diagnostics.LastExitRecorder))
                return new ROROROblox.Core.Diagnostics.LastExitRecorder(Path.Combine(Path.GetTempPath(), "rororo-wiring-stub"));
            if (_made.TryGetValue(serviceType, out var existing)) return existing;

            var made = serviceType == typeof(PluginUITranslator)
                ? new PluginUITranslator((IPluginUIHost)Proxy(typeof(IPluginUIHost)))
                : Proxy(serviceType);
            _made[serviceType] = made;
            return made;
        }

        private static readonly System.Reflection.MethodInfo CreateProxy = typeof(System.Reflection.DispatchProxy)
            .GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
            .Single(m => m.Name == nameof(System.Reflection.DispatchProxy.Create)
                && m.IsGenericMethodDefinition
                && m.GetGenericArguments().Length == 2
                && m.GetParameters().Length == 0);

        private static object Proxy(Type contract) =>
            CreateProxy.MakeGenericMethod(contract, typeof(PluginInstallRequestWiringTests.DoNothingProxy)).Invoke(null, null)!;
    }
}
