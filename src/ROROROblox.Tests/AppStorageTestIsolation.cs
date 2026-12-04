using System.Runtime.CompilerServices;
using ROROROblox.App.Diagnostics;

namespace ROROROblox.Tests;

/// <summary>
/// Points every launch in the test host away from Roblox's real stored-identity file, before any test
/// runs. The path is never created, so a stamp finds no file and skips. A test that wants to see a
/// stamp sets <c>MainViewModel.AppStoragePath</c> to its own file. See <see cref="AppStorageIsolationTests"/>.
/// </summary>
internal static class AppStorageTestIsolation
{
    [ModuleInitializer]
    internal static void Apply() =>
        AppStorageDefender.PathOverride = Path.Combine(
            Path.GetTempPath(), "rororo-tests-no-roblox-identity", "appStorage.json");
}
