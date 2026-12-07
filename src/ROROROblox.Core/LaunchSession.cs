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
    bool IsFollow = false)
{
    /// <summary>
    /// Convenience: how long the session ran. Null if the session is still in flight or never
    /// attached.
    /// </summary>
    public TimeSpan? Duration =>
        EndedAtUtc.HasValue ? EndedAtUtc.Value - LaunchedAtUtc : null;
}
