using System.IO;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using ROROROblox.App.ViewModels;
using ROROROblox.Core;
using ROROROblox.Core.Diagnostics;

namespace ROROROblox.Tests;

/// <summary>
/// The view model falls back to the 1.42.1 hold when it has no swapper, so a registration that went
/// missing would pass every launch test while the shipped app held every such launch. Read from the
/// real <c>App.ConfigureServices</c> graph.
/// </summary>
public class TraySwapWiringTests
{
    [Fact]
    public void TheRealGraph_RegistersTheSwapper_AndTheViewModelTakesItFromItsConstructor()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"ROROROblox-trayswap-wiring-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            var services = new ServiceCollection();
            global::ROROROblox.App.App.ConfigureServices(services, NullLoggerFactory.Instance);
            using var store = new AccountStore(Path.Combine(dir, "accounts.dat"));
            services.AddSingleton<IAccountStore>(store);
            using var provider = services.BuildServiceProvider();

            Assert.IsType<TraySwapper>(provider.GetService<ITraySwapper>());

            // MainViewModel is registered by type, so the container fills this parameter from the line above.
            var registration = Assert.Single(services, d => d.ServiceType == typeof(MainViewModel));
            Assert.Equal(typeof(MainViewModel), registration.ImplementationType);
            var ctor = Assert.Single(typeof(MainViewModel).GetConstructors());
            Assert.Contains(ctor.GetParameters(), p => p.ParameterType == typeof(ITraySwapper));
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { }
        }
    }
}
