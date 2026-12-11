namespace ROROROblox.Core.Diagnostics;

/// <summary>
/// The words a History row keeps for what Roblox's client log said happened to a session (Roadmap
/// Now 1). Data, not prose: the History page words it in the language being shown, and a word this
/// build does not know (a file from a later build, or an edited one) reads as nothing.
/// </summary>
public static class SessionLanding
{
    /// <summary>Roblox's human check was on the client's screen.</summary>
    public const string CheckWaiting = "human-check";

    /// <summary>Roblox refused a join and no check was drawn.</summary>
    public const string JoinRefused = "join-refused";

    /// <summary>Roblox disconnected the client with a code.</summary>
    public const string Dropped = "disconnected";

    /// <summary>Roblox disconnected the client with a code after a human check went unanswered.</summary>
    public const string DroppedAfterCheck = "disconnected-after-check";

    /// <summary>The client lost its connection to the game server.</summary>
    public const string ConnectionLost = "connection-lost";

    /// <summary>The word and code to keep for a state. Both null when there is nothing to keep.</summary>
    public static (string? Reason, int? Code) From(LandingState state) => state.Kind switch
    {
        LandingKind.CheckWaiting => (CheckWaiting, null),
        LandingKind.JoinRefused => (JoinRefused, null),
        LandingKind.Dropped => (state.AfterCheck ? DroppedAfterCheck : Dropped, state.Code),
        LandingKind.ConnectionLost => (ConnectionLost, null),
        _ => (null, null),
    };

    /// <summary>The state a kept word stands for, or null for no word or one this build does not know.</summary>
    public static LandingState? ToState(string? reason, int? code) => reason switch
    {
        CheckWaiting => new LandingState(LandingKind.CheckWaiting),
        JoinRefused => new LandingState(LandingKind.JoinRefused),
        Dropped => new LandingState(LandingKind.Dropped) { Code = code },
        DroppedAfterCheck => new LandingState(LandingKind.Dropped) { Code = code, AfterCheck = true },
        ConnectionLost => new LandingState(LandingKind.ConnectionLost),
        _ => null,
    };
}
