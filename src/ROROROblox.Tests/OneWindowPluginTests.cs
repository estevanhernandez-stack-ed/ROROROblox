using System.IO;
using ROROROblox.App.Plugins;
using ROROROblox.App.Plugins.Adapters;
using ROROROblox.App.ViewModels;
using ROROROblox.Core;
using ROROROblox.Core.Diagnostics;

namespace ROROROblox.Tests;

/// <summary>
/// A plugin's launch in the one-window state (Multi-Instance not on, a game window open) is refused with
/// <c>multi-instance-off</c> before any client starts, on both adapter sites: the default launch and the
/// launch to a target. Outside the state it launches as before. Every refusal fixture holds a game window
/// open, and each has a twin outside the state.
/// </summary>
public class OneWindowPluginTests
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);

    private sealed class InlineUi : IUiDispatcher
    {
        public void Invoke(Action action) => action();
    }

    private static Task<(bool ok, string? failureReason, int processId, string? reasonCode)> PluginLaunchAsync(
        MainViewModel vm, AccountSummary row, string route)
    {
        var adapter = new MainViewModelLaunchInvokerAdapter(vm);
        return route switch
        {
            "default" => adapter.RequestLaunchAsync(row.Id.ToString()),
            "follow" => adapter.RequestLaunchTargetAsync(row.Id.ToString(), null, followUserId: 987654),
            _ => adapter.RequestLaunchTargetAsync(row.Id.ToString(), null, null,
                new PluginGameInstance(8737899170, "0a1b2c3d-0000-4000-8000-000000000001")),
        };
    }

    private sealed record Rig(MainViewModel Vm, AccountSummary Alt, MainViewModelTests.RecordingSuccessLauncher Launcher, string Path)
        : IDisposable
    {
        public void Dispose()
        {
            Vm.StopPeriodicRefresh();
            try { if (File.Exists(Path)) File.Delete(Path); } catch (IOException) { }
        }
    }

    private static async Task<Rig> BuildAsync(MultiInstanceState state, NameHolder holder, params bool[] clientsHaveWindows)
    {
        var launcher = new MainViewModelTests.RecordingSuccessLauncher();
        var tray = new SignInResetViewModelTests.RecordingTray();
        var probe = new SignInResetViewModelTests.ListProbe();
        var (vm, store, _, path) = MainViewModelTests.Build(launcher, tray: tray, uiDispatcher: new InlineUi(), runningProbe: probe);
        var alt = new AccountSummary(await store.AddAsync("Alt", "", "c")) { RobloxUserId = 2 };
        vm.Accounts.Add(alt);
        tray.RaiseStatus(state);
        vm.NameHolderProbe = () => holder;
        probe.Players.AddRange(clientsHaveWindows.Select((window, i) => new RobloxProcessInfo(700 + i, window)));
        return new Rig(vm, alt, launcher, path);
    }

    public static TheoryData<string, MultiInstanceState, NameHolder> InTheState()
    {
        var data = new TheoryData<string, MultiInstanceState, NameHolder>();
        foreach (var route in new[] { "default", "follow", "server" })
        {
            data.Add(route, MultiInstanceState.Off, NameHolder.Roblox);
            data.Add(route, MultiInstanceState.Off, NameHolder.None);
            data.Add(route, MultiInstanceState.Error, NameHolder.None);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(InTheState))]
    public async Task APluginsLaunch_InTheOneWindowState_IsRefusedWithTheCode_AndStartsNoClient(
        string route, MultiInstanceState state, NameHolder holder)
    {
        using var rig = await BuildAsync(state, holder, true);

        var (ok, reason, pid, code) = await PluginLaunchAsync(rig.Vm, rig.Alt, route).WaitAsync(Limit);

        Assert.False(ok);
        Assert.Equal(0, pid);
        Assert.Equal("multi-instance-off", code);
        Assert.Equal(PluginLaunchReasonCodes.MultiInstanceOff, code);
        Assert.Contains("Only one Roblox window can open right now", reason);
        Assert.Empty(rig.Launcher.Launches);
        Assert.False(rig.Alt.IsLaunching);
    }

    public static TheoryData<string, MultiInstanceState, NameHolder, bool[]> OutsideTheState()
    {
        var data = new TheoryData<string, MultiInstanceState, NameHolder, bool[]>();
        foreach (var route in new[] { "default", "follow", "server" })
        {
            data.Add(route, MultiInstanceState.On, NameHolder.None, [true]);
            data.Add(route, MultiInstanceState.Off, NameHolder.CompatibleTool, [true]);
            data.Add(route, MultiInstanceState.Off, NameHolder.Roblox, []);
            data.Add(route, MultiInstanceState.Off, NameHolder.Roblox, [false]); // a tray client: no window to hand to
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(OutsideTheState))]
    public async Task APluginsLaunch_OutsideTheOneWindowState_Starts(
        string route, MultiInstanceState state, NameHolder holder, bool[] clientsHaveWindows)
    {
        using var rig = await BuildAsync(state, holder, clientsHaveWindows);

        var (ok, reason, _, code) = await PluginLaunchAsync(rig.Vm, rig.Alt, route).WaitAsync(Limit);
        await FlaggedLaunchTests.UntilSettledAsync(rig.Alt);

        Assert.True(ok);
        Assert.Null(reason);
        Assert.Null(code);
        Assert.Single(rig.Launcher.Launches);
    }

    /// <summary>Both apply: the account's own reason is the one given, since it outlasts the lock coming back.</summary>
    [Theory]
    [InlineData("default")]
    [InlineData("follow")]
    public async Task ACheckPendingAccount_InTheOneWindowState_IsToldOfTheCheck(string route)
    {
        using var rig = await BuildAsync(MultiInstanceState.Off, NameHolder.Roblox, true);
        rig.Vm.ApplyLanding(new LandingChange(rig.Alt.Id, new LandingState(LandingKind.JoinRefused), Stale: true));

        var (ok, _, _, code) = await PluginLaunchAsync(rig.Vm, rig.Alt, route).WaitAsync(Limit);

        Assert.False(ok);
        Assert.Equal(PluginLaunchReasonCodes.HumanCheckPending, code);
        Assert.Empty(rig.Launcher.Launches);
    }
}
