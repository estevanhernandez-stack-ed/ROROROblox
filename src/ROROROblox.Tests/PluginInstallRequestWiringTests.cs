using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using ROROROblox.App.Plugins;
using Xunit;

namespace ROROROblox.Tests;

/// <summary>
/// The price of an optional constructor parameter, paid again: <see cref="PluginHostService"/> takes its
/// <see cref="IPluginInstallRequests"/> as optional (30 construction sites, 29 of which do not care), so the
/// one place that matters is the production registration. A host with no provider answers every
/// <c>RequestInstall</c> with <c>failed</c>, which looks like a refused install from the plugin's side while
/// the feature is simply off.
/// </summary>
public class PluginInstallRequestWiringTests
{
    private static ServiceCollection RealRegistrations()
    {
        var services = new ServiceCollection();
        global::ROROROblox.App.App.ConfigureServices(services, NullLoggerFactory.Instance);
        return services;
    }

    [Fact]
    public void ProductionDi_RegistersTheCoordinator_AsASingleton()
    {
        var services = RealRegistrations();
        var descriptor = Assert.Single(services, d => d.ServiceType == typeof(IPluginInstallRequests));
        Assert.Equal(ServiceLifetime.Singleton, descriptor.Lifetime);
    }

    [Fact]
    public void PluginHostService_TakesTheProvider_KeptOptionalOnPurpose()
    {
        var ctor = typeof(PluginHostService).GetConstructors().Single();
        var parameter = ctor.GetParameters().SingleOrDefault(p => p.ParameterType == typeof(IPluginInstallRequests));

        Assert.NotNull(parameter);
        Assert.True(parameter!.IsOptional, "kept optional on purpose, see the field's doc comment.");
    }

    [Fact]
    public void TheHostServiceFactory_ActuallyPassesTheProvider()
    {
        // The registration existing and the factory USING it are different facts. Same method as
        // MetricReportWiringTests: run the real factory and read the provider back.
        var services = RealRegistrations();
        var descriptor = Assert.Single(services, d => d.ServiceType == typeof(PluginHostService));
        Assert.NotNull(descriptor.ImplementationFactory);

        var provider = new NoopRequests();
        var host = (PluginHostService)descriptor.ImplementationFactory!(new MetricStubProvider(provider));

        Assert.Same(provider, host.InstallRequestsForTests);
    }

    private sealed class NoopRequests : IPluginInstallRequests
    {
        public Task<PluginInstallResult> RequestInstallAsync(string requestingPluginId, string url)
            => Task.FromResult(PluginInstallResult.Installed());
    }

    private sealed class MetricStubProvider(IPluginInstallRequests requests) : IServiceProvider
    {
        private readonly Dictionary<Type, object> _made = [];

        public object? GetService(Type serviceType)
        {
            if (serviceType == typeof(IPluginInstallRequests)) return requests;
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
            CreateProxy.MakeGenericMethod(contract, typeof(DoNothingProxy)).Invoke(null, null)!;
    }

    public class DoNothingProxy : System.Reflection.DispatchProxy
    {
        protected override object? Invoke(System.Reflection.MethodInfo? targetMethod, object?[]? args) => null;
    }
}
