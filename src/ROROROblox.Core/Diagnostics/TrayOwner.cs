namespace ROROROblox.Core.Diagnostics;

/// <summary>A tracked Roblox client's exit: which pid, whose account, and when RoRoRo saw it.</summary>
public readonly record struct ClientExit(int Pid, Guid AccountId, DateTimeOffset ExitedAt);

/// <summary>
/// Whose sign-in a Roblox tray client carries (1.42.1).
///
/// <para>Why: a tray client keeps the session of the game that left it behind, and a launch Roblox hands
/// to it runs as that account whatever ticket the launch carried. Seen live 2026-12-03: PapasbbBri's game
/// closed at 08:43:30 and left tray client 3336; ItsJustEstePapa's launch at 08:49:03 was handed to it;
/// the tray client's own log shows the ticket redeemed and Roblox answering with PapasbbBri's user id,
/// and the window RoRoRo titled ItsJustEstePapa showed PapasbbBri's challenge. A fresh launch of the
/// same account 75 minutes later came back with the right id. So a handoff may only be adopted by the
/// account that owns the tray client.</para>
///
/// <para>How: the tray client is a child of the game that closed, started just before that game exits
/// (measured: about 0 to 2 s before RoRoRo sees the exit). Its parent pid, matched to a tracked exit at
/// that moment, names the account. The time match is what makes a recycled pid harmless.</para>
///
/// <para><b>Fails closed.</b> No parent pid, no start time, or no exit that fits is "unknown", and an
/// unknown owner is never adopted. A parent that is still running is unknown too: its exit arrives
/// within a second or two, and the next attempt resolves.</para>
/// </summary>
public static class TrayOwner
{
    /// <summary>The tray client starts at most this long before RoRoRo sees its parent exit.</summary>
    public static readonly TimeSpan StartsBeforeExit = TimeSpan.FromSeconds(30);

    /// <summary>Slack for a start time read a moment after the exit was stamped.</summary>
    public static readonly TimeSpan StartsAfterExit = TimeSpan.FromSeconds(5);

    /// <summary>The account whose game left this tray client behind, or null when RoRoRo cannot tell.</summary>
    public static Guid? Resolve(int? parentPid, DateTimeOffset? trayStartedAt, IEnumerable<ClientExit> exits)
    {
        ArgumentNullException.ThrowIfNull(exits);
        if (parentPid is not { } parent || trayStartedAt is not { } started)
        {
            return null;
        }

        Guid? owner = null;
        var best = TimeSpan.MaxValue;
        foreach (var exit in exits)
        {
            if (exit.Pid != parent
                || started < exit.ExitedAt - StartsBeforeExit
                || started > exit.ExitedAt + StartsAfterExit)
            {
                continue;
            }

            var distance = (exit.ExitedAt - started).Duration();
            if (distance < best)
            {
                best = distance;
                owner = exit.AccountId;
            }
        }

        return owner;
    }

    /// <summary>True only when the tray client is known to carry <paramref name="launching"/>'s own sign-in.</summary>
    public static bool MayAdopt(Guid launching, Guid? owner) => owner is { } o && o == launching;
}
