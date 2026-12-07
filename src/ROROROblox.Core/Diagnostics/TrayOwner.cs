namespace ROROROblox.Core.Diagnostics;

/// <summary>A tracked Roblox client's exit: which pid, whose account, and when RoRoRo saw it.</summary>
public readonly record struct ClientExit(int Pid, Guid AccountId, DateTimeOffset ExitedAt);

/// <summary>
/// Whose game left a Roblox tray client behind (1.42.1). <b>Log detail only since 2026-12-06:</b> it
/// does not say whose name the tray client carries, and no launch is allowed or held on it.
///
/// <para>History: seen live 2026-12-03, PapasbbBri's game closed at 08:43:30 and left tray client 3336;
/// ItsJustEstePapa's launch at 08:49:03 was handed to it, and the window RoRoRo titled ItsJustEstePapa
/// showed Roblox's human check under PapasbbBri. 1.42.1 read that as "a tray client carries its
/// parent's name" and let only that account use it. That was one case, not the rule. On 2026-12-06
/// ELeonDog's game left tray client 18948 and ELeonDog's own relaunch into it showed the check under
/// ItsJustEstePapa, an account launched three seconds after ELeonDog. A tray client carries the name
/// Roblox's stored identity held when it started, which is the last name any client wrote. Every
/// handed-off launch now gets a tray client started after its own stamp (<see cref="TraySwapper"/>).
/// Whether either case was a wrong sign-in is not established; see <c>docs/decisions.md</c>.</para>
///
/// <para>How: the tray client is a child of the game that closed, started just before that game exits
/// (measured: about 0 to 2 s before RoRoRo sees the exit). Its parent pid, matched to a tracked exit at
/// that moment, names the account. The time match is what makes a recycled pid harmless.</para>
///
/// <para>No parent pid, no start time, or no exit that fits is "unknown" (null). A parent that is still
/// running is unknown too: its exit arrives within a second or two.</para>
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
}
