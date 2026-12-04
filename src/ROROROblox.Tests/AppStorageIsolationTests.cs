using System.Text.Json.Nodes;
using ROROROblox.App.Diagnostics;
using ROROROblox.App.ViewModels;
using ROROROblox.Core;

namespace ROROROblox.Tests;

/// <summary>
/// The test host must never write to Roblox's real stored-identity file.
///
/// <para>Why: a launch through <see cref="MainViewModel"/> stamps the launching account into Roblox's
/// <c>appStorage.json</c>. Until 2026-12-03 the path was fixed, so every launch test with a user id
/// wrote its fixture name into the real file on the machine running the suite. RoRoRo's own log on
/// the development PC shows it: "identity stamped: … (was Alt …)" on 2026-11-26 and 2026-11-30, and
/// "was AltFollower" on 2026-11-28. A Roblox client that starts at that moment loads the fixture
/// name. CI has no Roblox, so the stamp was skipped there and nothing failed.</para>
/// </summary>
public class AppStorageIsolationTests
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);

    [Fact]
    public void TheTestHost_DoesNotPointAtRobloxsRealStoredIdentityFile()
    {
        var path = AppStorageDefender.DefaultPath;

        Assert.False(
            string.Equals(path, AppStorageDefender.RealPath, StringComparison.OrdinalIgnoreCase),
            "The test host resolves Roblox's real appStorage.json. A launch test would write a fixture name into it.");
        Assert.False(File.Exists(path), $"The test default '{path}' exists, so launch tests would stamp it and race each other.");
    }

    [Fact]
    public void TheRealPath_IsRobloxsStoredIdentityFile()
    {
        // The production value, which the override above replaces only inside the test host.
        Assert.EndsWith(Path.Combine("Roblox", "LocalStorage", "appStorage.json"), AppStorageDefender.RealPath, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ALaunch_StampsTheViewModelsOwnStoredIdentityPath()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"rororo-appstorage-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        var file = Path.Combine(dir, "appStorage.json");
        File.WriteAllText(file, """{"Username":"SentinelFake","DisplayName":"SentinelFake","UserId":"1"}""");
        var (vm, store, _, accountsPath) = MainViewModelTests.Build(new MainViewModelTests.RecordingSuccessLauncher());
        try
        {
            vm.AppStoragePath = file;
            var alt = new AccountSummary(await store.AddAsync("AltFake", "", "c")) { RobloxUserId = 2 };
            vm.Accounts.Add(alt);

            await vm.LaunchAccountForPluginAsync(alt, new LaunchTarget.Place(5)).WaitAsync(Limit);

            Assert.Equal("AltFake", JsonNode.Parse(File.ReadAllText(file))?["Username"]?.ToString());
        }
        finally
        {
            vm.StopPeriodicRefresh();
            try { if (File.Exists(accountsPath)) File.Delete(accountsPath); } catch (IOException) { }
            try { Directory.Delete(dir, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }
}
