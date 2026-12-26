using ROROROblox.Core;

namespace ROROROblox.App.ViewModels;

/// <summary>
/// What the launch warning is asked: why only one Roblox window can open, and which accounts the click asked
/// for. <paramref name="RequestedCount"/> above 1 marks a batch.
/// </summary>
internal sealed record OneWindowAsk(OneWindowReason Reason, IReadOnlyList<string> AccountNames, int RequestedCount);

/// <summary>
/// What the warning's buttons can do while it is open. Each recovery answers whether the lock came back.
/// <paramref name="HolderNow"/> lets the warning see that Roblox took the name before Turn it on could.
/// </summary>
internal sealed record OneWindowRecovery(
    Func<Task<bool>> CloseRobloxAndRecover,
    Func<Task<bool>> Retry,
    Func<Task<bool>> TurnOn,
    Func<NameHolder> HolderNow);

/// <summary>The answer to a <see cref="OneWindowAsk"/>. A closed warning is <see cref="Cancel"/>.</summary>
internal enum OneWindowOutcome
{
    /// <summary>The lock is back: launch as usual.</summary>
    Recovered,

    /// <summary>Launch into the window that is already open.</summary>
    LaunchAnyway,

    /// <summary>Launch nothing.</summary>
    Cancel,
}
