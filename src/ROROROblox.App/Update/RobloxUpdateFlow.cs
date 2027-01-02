using Microsoft.Extensions.Logging;
using ROROROblox.App.Localization;
using ROROROblox.Core;
using ROROROblox.Core.Diagnostics;

namespace ROROROblox.App.Update;

/// <summary>The answer to the update offer in front of a batch. Closing the window is Cancel.</summary>
internal enum UpdateBeforeBatchChoice
{
    Cancel,
    UpdateFirst,
    LaunchAnyway,
}

/// <summary>The answer to an <see cref="UpdateRobloxAsk"/>. A closed window is <see cref="Cancel"/>.</summary>
internal enum UpdateRobloxChoice
{
    Cancel,
    CloseThem,
    KeepThem,
    TryAgain,
}

/// <summary>
/// What the games-are-open window is asked. <paramref name="AccountNames"/> are the names RoRoRo shows for
/// the open games it launched; <paramref name="OtherGameOpen"/> says a game it did not launch is open too.
/// <paramref name="NotClosed"/> is the second shape: those games did not close, and the choice is Try again
/// or Cancel.
/// </summary>
internal sealed record UpdateRobloxAsk(IReadOnlyList<string> AccountNames, bool OtherGameOpen, bool NotClosed);

/// <summary>One open game window. <paramref name="AccountId"/> is null for a game RoRoRo did not launch.</summary>
internal readonly record struct OpenGame(int Pid, Guid? AccountId, string Name);

/// <summary>What the flow needs from the view model. Every member is called on the UI thread.</summary>
/// <param name="Unavailable">Why Roblox cannot be updated here, or null when it can.</param>
/// <param name="OpenGames">Windowed Roblox clients only. The windowless tray client is never in it.</param>
/// <param name="RunningPids">Every Roblox process, windowed or not.</param>
/// <param name="StopAccount">The ordinary per-account Stop.</param>
/// <param name="Ask">The themed window.</param>
/// <param name="Target">The newer version RoRoRo holds, or null.</param>
/// <param name="InstalledVersion">The version a launch would run now.</param>
/// <param name="Say">The status banner.</param>
/// <param name="Finished">Runs after an update that reached a current install.</param>
/// <param name="Changed"><see cref="RobloxUpdateFlow.IsRunning"/> or <see cref="RobloxUpdateFlow.IsUpdating"/> moved.</param>
internal sealed record RobloxUpdateHost(
    Func<RobloxUpdateResult?> Unavailable,
    Func<IReadOnlyList<OpenGame>> OpenGames,
    Func<IReadOnlyCollection<int>> RunningPids,
    Func<Guid, Task> StopAccount,
    Func<UpdateRobloxAsk, UpdateRobloxChoice> Ask,
    Func<Version?> Target,
    Func<Version?> InstalledVersion,
    Action<string> Say,
    Action Finished,
    Action Changed);

/// <summary>
/// The click on Update Roblox: ask about open games, close them through the ordinary Stop when told to,
/// run Roblox's installer through <see cref="IRobloxUpdater"/> and say how it ended. It is the only
/// concurrency guard the updater has.
/// <para>
/// It ends a client only through <see cref="RobloxUpdateHost.StopAccount"/>, and only a windowed one: never
/// Stop all, and never a tray client (#309).
/// </para>
/// </summary>
internal sealed class RobloxUpdateFlow
{
    internal static readonly TimeSpan ExitWait = TimeSpan.FromSeconds(20);
    internal static readonly TimeSpan ExitPoll = TimeSpan.FromMilliseconds(500);

    private readonly IRobloxUpdater _updater;
    private readonly RobloxUpdateHost _host;
    private readonly ILogger _log;

    public RobloxUpdateFlow(IRobloxUpdater updater, RobloxUpdateHost host, ILogger log)
    {
        _updater = updater;
        _host = host;
        _log = log;
    }

    /// <summary>The wait between two looks at the closing games; tests do not sleep.</summary>
    internal Func<TimeSpan, Task> Delay { get; set; } = d => Task.Delay(d);

    /// <summary>True from the click until the run is over, the window and the closing included.</summary>
    public bool IsRunning { get; private set; }

    /// <summary>True while Roblox's installer is being run and watched. Automatic launches hold on it.</summary>
    public bool IsUpdating { get; private set; }

    /// <returns>How the update ended; null when nothing was started (cancelled, already running, or a
    /// game that did not close).</returns>
    public async Task<RobloxUpdateResult?> RunAsync()
    {
        if (IsRunning)
        {
            return null;
        }

        IsRunning = true;
        _host.Changed();
        try
        {
            if (_host.Unavailable() is { } why)
            {
                _host.Say(Sentence(why, null));
                return why;
            }

            if (!await ClearTheWayAsync().ConfigureAwait(true))
            {
                return null;
            }

            var target = _host.Target();
            IsUpdating = true;
            _host.Changed();
            _host.Say(Loc.Get("Shell_RobloxUpdate_Progress"));

            var result = await _updater
                .UpdateAsync(target, new Progress(_host.Say), CancellationToken.None)
                .ConfigureAwait(true);
            _log.LogInformation("Update Roblox ended: {Result}.", result);
            _host.Say(Sentence(result, target));
            if (result is RobloxUpdateResult.Updated or RobloxUpdateResult.AlreadyCurrent)
            {
                _host.Finished();
            }

            return result;
        }
        catch (OperationCanceledException)
        {
            return null;
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Update Roblox failed.");
            _host.Say(Loc.Get("Shell_RobloxUpdate_DidNotFinish"));
            return RobloxUpdateResult.DidNotFinish;
        }
        finally
        {
            IsUpdating = false;
            IsRunning = false;
            _host.Changed();
        }
    }

    /// <summary>The open games are closed or deliberately kept. False: the update does not start.</summary>
    private async Task<bool> ClearTheWayAsync()
    {
        var games = _host.OpenGames();
        if (games.Count == 0)
        {
            return true;
        }

        var choice = _host.Ask(AskFor(games, notClosed: false));
        if (choice == UpdateRobloxChoice.KeepThem)
        {
            return true;
        }

        if (choice != UpdateRobloxChoice.CloseThem)
        {
            return false;
        }

        while (true)
        {
            var left = await CloseAsync().ConfigureAwait(true);
            if (left.Count == 0)
            {
                return true;
            }

            var ask = AskFor(left, notClosed: true);
            _log.LogInformation("Update Roblox not started: {Count} game window(s) still open.", left.Count);
            _host.Say(Loc.Format("Shell_RobloxUpdate_Choice_NotClosed", Describe(ask)));
            if (_host.Ask(ask) != UpdateRobloxChoice.TryAgain)
            {
                return false;
            }
        }
    }

    /// <summary>Stop every open game RoRoRo launched and wait for those processes to exit.</summary>
    /// <returns>What is still open: a client that would not exit, or a game RoRoRo did not launch, which
    /// it has no way to close on its own.</returns>
    private async Task<IReadOnlyList<OpenGame>> CloseAsync()
    {
        var ours = _host.OpenGames().Where(g => g.AccountId is not null).ToList();
        await Task.WhenAll(ours.Select(g => _host.StopAccount(g.AccountId!.Value))).ConfigureAwait(true);

        var waited = TimeSpan.Zero;
        while (ours.Count > 0 && waited < ExitWait && _host.RunningPids() is var running && ours.Any(g => running.Contains(g.Pid)))
        {
            await Delay(ExitPoll).ConfigureAwait(true);
            waited += ExitPoll;
        }

        // A client that was ours keeps its name, even if tracking let go of it before its process did.
        var alive = _host.RunningPids();
        var windows = _host.OpenGames()
            .Select(w => ours.Where(g => g.Pid == w.Pid).Cast<OpenGame?>().FirstOrDefault() ?? w)
            .ToList();
        return [.. windows, .. ours.Where(g => alive.Contains(g.Pid) && windows.All(w => w.Pid != g.Pid))];
    }

    private static UpdateRobloxAsk AskFor(IReadOnlyList<OpenGame> games, bool notClosed) => new(
        games.Where(g => g.AccountId is not null).Select(g => g.Name).Distinct().ToList(),
        games.Any(g => g.AccountId is null),
        notClosed);

    /// <summary>The games in one phrase: the accounts, and the one RoRoRo did not launch.</summary>
    internal static string Describe(UpdateRobloxAsk ask)
    {
        var names = ask.OtherGameOpen
            ? ask.AccountNames.Append(Loc.Format("Shell_RobloxUpdate_Choice_OtherGameName", Branding.ProductName))
            : ask.AccountNames;
        return string.Join(", ", names);
    }

    private string Sentence(RobloxUpdateResult result, Version? target) => result switch
    {
        RobloxUpdateResult.Updated => (_host.InstalledVersion() ?? target) is { } v
            ? Loc.Format("Shell_RobloxUpdate_Updated", $"{v.Major}.{v.Minor}")
            : Loc.Get("Shell_RobloxUpdate_AlreadyCurrent"),
        RobloxUpdateResult.AlreadyCurrent => Loc.Get("Shell_RobloxUpdate_AlreadyCurrent"),
        RobloxUpdateResult.TookTooLong => Loc.Get("Shell_RobloxUpdate_TookTooLong"),
        RobloxUpdateResult.NotInstalled => Loc.Get("Shell_RobloxUpdate_Tooltip_NotInstalled"),
        RobloxUpdateResult.StrapManaged => Loc.Get("Shell_RobloxUpdate_Tooltip_Strap"),
        _ => Loc.Get("Shell_RobloxUpdate_DidNotFinish"),
    };

    /// <summary>
    /// Synchronous on purpose: <see cref="System.Progress{T}"/> posts, and a posted "installing" could land
    /// after the result sentence. The host marshals.
    /// </summary>
    private sealed class Progress(Action<string> say) : IProgress<string>
    {
        // One sentence for every key: the user needs to know it is still going, not which step it is on.
        public void Report(string value) => say(Loc.Get("Shell_RobloxUpdate_Progress"));
    }
}
