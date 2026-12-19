using System.Runtime.CompilerServices;
using ROROROblox.App.Diagnostics;
using ROROROblox.App.ViewModels;
using ROROROblox.Core.Diagnostics;

namespace ROROROblox.Tests;

/// <summary>
/// Points every launch in the test host away from Roblox's real stored-identity file, before any test
/// runs. The path is never created, so a stamp finds no file and skips. A test that wants to see a
/// stamp sets <c>MainViewModel.AppStoragePath</c> to its own file. See <see cref="AppStorageIsolationTests"/>.
/// </summary>
internal static class AppStorageTestIsolation
{
    [ModuleInitializer]
    internal static void Apply()
    {
        AppStorageDefender.PathOverride = Path.Combine(
            Path.GetTempPath(), "rororo-tests-no-roblox-identity", "appStorage.json");

        // The launch record reads the stored sign-in file's metadata; keep that off Roblox's real folder too.
        StoredSignInFile.PathOverride = Path.Combine(
            Path.GetTempPath(), "rororo-tests-no-roblox-identity", "RobloxCookies.dat");

        // ...and the refused-sign-in read, which every attach in every view-model test now schedules.
        MainViewModel.SignInLogDirectory = Path.Combine(
            Path.GetTempPath(), "rororo-tests-no-roblox-identity", "logs");

        // ...and the excerpts of unsampled refusals (1.46), which would otherwise land in the real data folder.
        MainViewModel.ClientLogExcerptFolder = Path.Combine(
            Path.GetTempPath(), "rororo-tests-no-roblox-identity", "client-log-samples");
    }
}
