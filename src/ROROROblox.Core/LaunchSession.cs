namespace ROROROblox.Core;

/// <summary>
/// One launch event — a row in the session history. Created when an account begins launching;
/// stamped with <see cref="EndedAtUtc"/> when the tracker reports the player process exited.
/// "What did Pokey play yesterday" answered without scraping logs.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="GameName"/> is whatever the row's selected game (or resolved private server)
/// said it was at launch time — captured at-launch so the history is a stable record even if
/// the game's name changes later in Roblox or the user removes the favorite.
/// </para>
/// <para>
/// <see cref="EndedAtUtc"/> stays null until <see cref="IRobloxProcessTracker"/> sees the
/// process exit. Sessions whose process never attaches (Roblox version drift, AV, etc.) get a
/// null end and a status hint via <see cref="OutcomeHint"/>.
/// </para>
/// <para>
/// <see cref="PrivateServerId"/> (v1.36) names the saved private server a launch came from, so a
/// private-server Recent entry can say which server rather than guess from the place. Rows written
/// before the field read null.
/// </para>
/// <para>
/// <see cref="IsFollow"/> (2026-12-06) marks a launch that followed a friend. Such a row is written
/// with no <see cref="GameName"/>, and the History page supplies "Following a friend" in the language
/// being shown; presence fills in the game once the account lands. Before the field the launch wrote
/// that label into <see cref="GameName"/> as text, in whatever language was active, so rows already
/// on disk read false here and carry the text. The App's <c>SessionGameLabel</c> recognises both.
/// </para>
/// <para>
/// <see cref="LandingReason"/> and <see cref="LandingCode"/> (Roadmap Now 1, 2026-12-11) keep what
/// Roblox's own client log said happened to the session: a human check, a refused join, a disconnect
/// with its code, a lost connection. A word from <c>SessionLanding</c>, never a line of Roblox's log
/// and never prose; the History page words it. It is its own field because <see cref="OutcomeHint"/>
/// means "this launch never ran": the stats backfill treats a row with a hint and no end as one that
/// never ran, and a session stopped at a check did run. Rows written before the field read null.
/// </para>
/// </remarks>
public sealed record LaunchSession(
    Guid Id,
    Guid AccountId,
    string AccountDisplayName,
    string? AccountAvatarUrl,
    string? GameName,
    long? PlaceId,
    bool IsPrivateServer,
    DateTimeOffset LaunchedAtUtc,
    DateTimeOffset? EndedAtUtc,
    string? OutcomeHint,
    Guid? PrivateServerId = null,
    bool IsFollow = false,
    string? LandingReason = null,
    int? LandingCode = null)
{
    /// <summary>
    /// Convenience: how long the session ran. Null if the session is still in flight or never
    /// attached.
    /// </summary>
    public TimeSpan? Duration =>
        EndedAtUtc.HasValue ? EndedAtUtc.Value - LaunchedAtUtc : null;
}
