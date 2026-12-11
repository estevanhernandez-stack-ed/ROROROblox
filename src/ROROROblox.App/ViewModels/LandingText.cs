using System.Globalization;
using ROROROblox.App.Localization;
using ROROROblox.Core.Diagnostics;

namespace ROROROblox.App.ViewModels;

/// <summary>
/// The row's words for what Roblox's client log said happened to an account's client (Roadmap Now 1).
/// One table, read by the row's status line, the facts line under it and the History page.
/// <para>
/// The status line is a short label and the facts line is the whole account, because the status line
/// cannot be relied on to be read. The mock guessed it had 290 px at the 900 px the window is designed
/// for. Measured on 2026-12-11 (<c>LandingRowRenderTests</c>): a running row alone has 170 px, and
/// with more than one saved account, which is every real install, the "In batches" toggle shares that
/// line and leaves about 55 px. Every status but "Ready" is cut there and read from its tooltip. So
/// the facts line, which has the row's width and wraps, says it whole for every state: what happened,
/// where a human check clears, and that the window is still open (the mock's pick B, taken further).
/// </para>
/// <para>
/// No code is given a meaning the logs have not shown: a code prints as Roblox's own number. What
/// tells a disconnect after a human check from any other is the badge and the sentence beside it.
/// </para>
/// </summary>
internal static class LandingText
{
    /// <summary>What happened, for the status line. Null when the log has nothing to say.</summary>
    public static string? StatusLine(LandingState state) => state.Kind switch
    {
        LandingKind.CheckWaiting => Loc.Get("Shell_Status_CheckWaiting"),
        LandingKind.JoinRefused => Loc.Get("Shell_Status_JoinRefused"),
        LandingKind.Dropped => Loc.Format("Shell_Status_Dropped", Code(state)),
        LandingKind.ConnectionLost => Loc.Get("Shell_Status_ConnectionLost"),
        _ => null,
    };

    /// <summary>
    /// The whole account, for the facts line: whole sentences, each its own string, joined by a space.
    /// A check on screen says where it clears (the badge beside it names the check). A disconnect says
    /// so with Roblox's code, that a human check went unanswered when one did, and that the window is
    /// still open while it is. Nothing is said about a refused join's window: no log on record shows
    /// what it does. Null when the log has nothing to say.
    /// </summary>
    public static string? Detail(LandingState state, bool windowOpen)
    {
        var sentences = new List<string>(3);
        switch (state.Kind)
        {
            case LandingKind.CheckWaiting:
                sentences.Add(Loc.Get("Shell_Landing_ClearOnPhone"));
                break;
            case LandingKind.JoinRefused:
                sentences.Add(Loc.Get("Shell_Landing_JoinRefused"));
                break;
            case LandingKind.Dropped:
                sentences.Add(Loc.Format("Shell_Landing_Dropped", Code(state)));
                if (state.AfterCheck) sentences.Add(Loc.Get("Shell_Landing_CheckUnanswered"));
                if (windowOpen) sentences.Add(Loc.Get("Shell_Status_WindowStillOpen"));
                break;
            case LandingKind.ConnectionLost:
                sentences.Add(Loc.Get("Shell_Landing_ConnectionLost"));
                if (windowOpen) sentences.Add(Loc.Get("Shell_Status_WindowStillOpen"));
                break;
            default:
                return null;
        }
        return string.Join(" ", sentences);
    }

    /// <summary>
    /// The History row's words for a session's kept reason: the status line, and for a disconnect after
    /// a human check the sentence that says so, since a History row has no badge to say it. Never the
    /// window: the session is a record. Null for no reason, or for a word this build does not know.
    /// </summary>
    public static string? ForHistory(string? reason, int? code)
    {
        if (SessionLanding.ToState(reason, code) is not { } state)
        {
            return null;
        }
        var line = StatusLine(state);
        return state is { Kind: LandingKind.Dropped, AfterCheck: true }
            ? line + "  ·  " + Loc.Get("Shell_Landing_CheckUnanswered")
            : line;
    }

    private static string Code(LandingState state) =>
        state.Code is { } code ? code.ToString(CultureInfo.InvariantCulture) : "?";
}
