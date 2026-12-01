using System.IO;
using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using ROROROblox.Core;
using ROROROblox.Core.Diagnostics;

namespace ROROROblox.Tests;

/// <summary>
/// The point of <see cref="AccountBackoff"/> is that one refusal pauses BOTH lanes. Each service
/// falls back to a private instance when none is passed, so a registration that forgot the
/// argument would still pass every service test while presence and facts paused independently.
/// Read from the real <c>App.ConfigureServices</c> graph, with a temp account store standing in
/// for the real <c>accounts.dat</c>.
/// </summary>
public class AccountBackoffWiringTests
{
    [Fact]
    public void PresenceAndTheFactsLane_ShareTheOneRegisteredBackoff()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"ROROROblox-backoff-wiring-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            var services = new ServiceCollection();
            global::ROROROblox.App.App.ConfigureServices(services, NullLoggerFactory.Instance);
            using var store = new AccountStore(Path.Combine(dir, "accounts.dat"));
            services.AddSingleton<IAccountStore>(store);
            using var provider = services.BuildServiceProvider();

            var registered = provider.GetRequiredService<AccountBackoff>();
            var presence = (PresenceService)provider.GetRequiredService<IPresenceService>();
            var facts = provider.GetRequiredService<AccountFactsService>();

            Assert.Same(registered, BackoffOf(presence));
            Assert.Same(registered, BackoffOf(facts));
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { }
        }
    }

    private static AccountBackoff BackoffOf(object service)
    {
        var field = service.GetType().GetField("_backoff", BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException($"{service.GetType().Name} has no _backoff field.");
        return (AccountBackoff)field.GetValue(service)!;
    }
}
