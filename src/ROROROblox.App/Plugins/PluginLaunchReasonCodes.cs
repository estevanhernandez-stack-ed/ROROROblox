namespace ROROROblox.App.Plugins;

/// <summary>
/// Machine-readable refusal codes carried on <c>LaunchResult.reason_code</c>. A plugin can't answer
/// the flagged-launch dialog (nobody to ask), so a refused launch tells it WHY via a stable string
/// instead of forcing it to parse <c>failure_reason</c> prose.
/// </summary>
public static class PluginLaunchReasonCodes
{
    /// <summary>
    /// The account is <c>JoinViaFriend</c>-flagged and the follow target it would join through
    /// isn't currently joinable (main not in a game, main not in that server, or a saved
    /// follow-user-id target that isn't in a joinable game).
    /// </summary>
    public const string FollowTargetNotJoinable = "follow-target-not-joinable";

    /// <summary>
    /// RoRoRo is still loading saved accounts at startup and did not finish within the wait (#243).
    /// Retryable: the account is probably there, the list just is not read yet. Also carried as the
    /// prefix of <c>GetAccounts</c>' <c>Unavailable</c> status message, which has no reason field.
    /// </summary>
    public const string AccountsLoading = "accounts-loading";

    /// <summary>
    /// The launch target was malformed and was refused before any launch: a <c>GameInstance</c>
    /// with a place id that is not positive, or a job id that is empty or not a GUID (Roblox
    /// server-list ids are GUIDs, and the value lands in a URL). A half pair is never degraded to
    /// "any server": that is silent matchmaking, which #247 forbids.
    /// </summary>
    public const string InvalidTarget = "invalid-target";

    /// <summary>
    /// Roblox's client log says a human check stands between this account and a game (Roadmap Now 1):
    /// a refused join, a check on screen, or a disconnect after one went unanswered. A plugin's launch
    /// would land on the same check, so it is refused before any client starts. Not retryable by the
    /// plugin: the state clears when a person launches the account from RoRoRo and it joins a game.
    /// </summary>
    public const string HumanCheckPending = "human-check-pending";

    /// <summary>
    /// The one-window state: Multi-Instance is not on (Roblox holds the lock, the lock was lost, or it was
    /// turned off) and a game window is open, so a new client would go to the window already there. A
    /// plugin's launch is refused before any client starts. Retryable: the state clears when the lock is
    /// back, or when no game window is open.
    /// </summary>
    public const string MultiInstanceOff = "multi-instance-off";

    /// <summary>
    /// Roblox's installer is running, started by Update Roblox. A plugin's launch is refused before any
    /// client starts. Retryable: the state clears when the update ends.
    /// </summary>
    public const string RobloxUpdating = "roblox-updating";
}
