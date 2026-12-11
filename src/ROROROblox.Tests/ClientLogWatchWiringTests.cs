using ROROROblox.App.ViewModels;
using ROROROblox.Core;
using ROROROblox.Core.Diagnostics;

namespace ROROROblox.Tests;

/// <summary>
/// The view model owns the client-log watch and feeds it from the two process handlers. Its folder is the
/// sign-in read's seam, which the test host points away from Roblox's real one before any test runs.
/// </summary>
public class ClientLogWatchWiringTests
{
    private sealed class InlineUi : IUiDispatcher
    {
        public void Invoke(Action action) => action();
    }

    private static void Cleanup(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch (IOException) { }
    }

    [Fact]
    public async Task AnAttach_IsTracked_AndItsExit_IsNot()
    {
        var (vm, store, tracker, path) = MainViewModelTests.Build(uiDispatcher: new InlineUi());
        try
        {
            vm.SignInCheckDelay = _ => Task.CompletedTask;
            var alt = new AccountSummary(await store.AddAsync("Alt", "", "c")) { RobloxUserId = 2 };
            vm.Accounts.Add(alt);

            Assert.False(vm.ClientLogs.IsTracking(alt.Id));

            tracker.RaiseAttached(new RobloxProcessEventArgs(alt.Id, 4242));
            Assert.True(vm.ClientLogs.IsTracking(alt.Id));

            // The builder stopped the view model's timers at construction: tracked, and no loop left behind.
            Assert.False(vm.ClientLogs.LoopRunning);

            tracker.RaiseExited(new RobloxProcessEventArgs(alt.Id, 4242) { ExitCode = 0, Uptime = TimeSpan.FromMinutes(5) });
            Assert.False(vm.ClientLogs.IsTracking(alt.Id));
            await vm.ClientLogs.LastExitRead!.WaitAsync(TimeSpan.FromSeconds(10));

            // Nothing was in the test host's folder, so nothing is said about the account.
            Assert.Equal(LandingState.None, vm.ClientLogs.StateFor(alt.Id));
            Assert.False(vm.ClientLogs.IsCheckPending(alt.Id));
        }
        finally { vm.StopPeriodicRefresh(); Cleanup(path); }
    }

    [Fact]
    public async Task TheExitOfAClientTheAccountReplaced_LeavesTheNewerOneTracked()
    {
        var (vm, store, tracker, path) = MainViewModelTests.Build(uiDispatcher: new InlineUi());
        try
        {
            vm.SignInCheckDelay = _ => Task.CompletedTask;
            var alt = new AccountSummary(await store.AddAsync("Alt", "", "c")) { RobloxUserId = 2 };
            vm.Accounts.Add(alt);

            tracker.RaiseAttached(new RobloxProcessEventArgs(alt.Id, 100));
            tracker.RaiseAttached(new RobloxProcessEventArgs(alt.Id, 101));
            tracker.RaiseExited(new RobloxProcessEventArgs(alt.Id, 100) { Superseded = true, ExitCode = 0, Uptime = TimeSpan.FromMinutes(1) });

            Assert.True(vm.ClientLogs.IsTracking(alt.Id));
        }
        finally { vm.StopPeriodicRefresh(); Cleanup(path); }
    }

    [Fact]
    public void StoppingTheViewModelsTimers_StopsTheReadLoop_AndNotTheWatch()
    {
        // StopPeriodicRefresh is what every view-model test calls so no timer outlives it. It must end the
        // watch's loop and must not dispose the watch, or no view-model test could read a client log.
        var root = XamlStyleScanner.FindRepoRoot();
        Assert.NotNull(root);
        var code = File.ReadAllText(Path.Combine(root!, "src", "ROROROblox.App", "ViewModels", "MainViewModel.cs"));
        var start = code.IndexOf("internal void StopPeriodicRefresh()", StringComparison.Ordinal);
        Assert.True(start > 0, "StopPeriodicRefresh is gone; this test is blind.");
        var body = code[start..code.IndexOf("\n    }", start, StringComparison.Ordinal)];

        Assert.Contains("ClientLogs.StopTimedReads();", body, StringComparison.Ordinal);
        Assert.DoesNotContain("ClientLogs.Dispose", code, StringComparison.Ordinal);
    }

    [Fact]
    public void TheTestHost_NeverPointsTheWatchAtRobloxsRealLogFolder()
    {
        // AppStorageTestIsolation moved the seam before any test ran; the watch reads the seam on every pass.
        Assert.NotEqual(
            Path.GetFullPath(StaleTrayHandoff.DefaultLogDirectory),
            Path.GetFullPath(MainViewModel.SignInLogDirectory),
            StringComparer.OrdinalIgnoreCase);
        Assert.StartsWith(Path.GetFullPath(Path.GetTempPath()), Path.GetFullPath(MainViewModel.SignInLogDirectory), StringComparison.OrdinalIgnoreCase);

        // And no test in the suite reads the real folder through the watch's own types by name.
        var root = XamlStyleScanner.FindRepoRoot();
        Assert.NotNull(root);
        var tests = Path.Combine(root!, "src", "ROROROblox.Tests");
        var naming = Directory.EnumerateFiles(tests, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .Where(f => File.ReadAllText(f).Contains("StaleTrayHandoff.DefaultLogDirectory", StringComparison.Ordinal))
            .Select(Path.GetFileName)
            .OrderBy(n => n, StringComparer.Ordinal)
            .ToArray();

        // The files that name the real folder do it to assert against it, never to read it.
        Assert.Equal(new[] { "ClientLogWatchWiringTests.cs" }, naming);
    }
}
