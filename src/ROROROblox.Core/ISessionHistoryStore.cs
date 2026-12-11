namespace ROROROblox.Core;

/// <summary>
/// Persisted log of recent launches across all accounts. Bounded — only the most recent 100
/// rows are kept on disk; older entries fall off as new ones come in. Plaintext (no secrets,
/// just public-ish metadata: account display name, game name, timestamps).
/// </summary>
public interface ISessionHistoryStore
{
    Task<IReadOnlyList<LaunchSession>> ListAsync();

    /// <summary>Append a new in-flight session (no end timestamp yet).</summary>
    Task AddAsync(LaunchSession session);

    /// <summary>
    /// Mark a session ended. Looks up by id; no-op if the row's been pruned. Call this only when the
    /// session actually ran and is now over: it is the one path that gives a row a duration, and the
    /// stats rollup folds every ended row into uptime.
    /// </summary>
    Task MarkEndedAsync(Guid sessionId, DateTimeOffset endedAtUtc, string? outcomeHint = null);

    /// <summary>
    /// Record how a launch turned out WITHOUT stamping an end: the row keeps a null
    /// <see cref="LaunchSession.EndedAtUtc"/> (so no duration, and nothing reaches the stats rollup)
    /// and shows <paramref name="outcomeHint"/> instead. For launches whose client never attached
    /// ("Never connected"). Until 2026-08-30 that case went through <see cref="MarkEndedAsync"/> with
    /// the failure time as the end, which handed a 30-120 s phantom session to the v1.23 uptime
    /// numbers. No-op if the row's been pruned.
    /// </summary>
    Task MarkOutcomeAsync(Guid sessionId, string outcomeHint);

    /// <summary>
    /// Patch the game of one row (v1.36): a follow launch is written with no place, and presence
    /// fills it in when the account first lands. Changes <see cref="LaunchSession.GameName"/>,
    /// <see cref="LaunchSession.PlaceId"/> and <see cref="LaunchSession.PrivateServerId"/> on the row
    /// with this id and nothing else. A null <paramref name="gameName"/> keeps the row's name.
    /// No-op if the row's been pruned.
    /// </summary>
    Task UpdateGameAsync(Guid id, string? gameName, long? placeId, Guid? privateServerId);

    /// <summary>
    /// Keep what Roblox's client log said happened to one session (Roadmap Now 1): sets
    /// <see cref="LaunchSession.LandingReason"/> and <see cref="LaunchSession.LandingCode"/> on the row
    /// with this id and nothing else. Both null clears them, which is what a join after a cleared check
    /// does. The end stamp and the outcome hint are untouched, so nothing reaches the stats rollup.
    /// No-op if the row's been pruned.
    /// </summary>
    Task MarkLandingAsync(Guid sessionId, string? reason, int? code);

    /// <summary>Drop everything. UI surfaces this behind a confirmation dialog.</summary>
    Task ClearAsync();
}
