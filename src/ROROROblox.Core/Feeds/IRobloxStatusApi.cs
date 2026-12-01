namespace ROROROblox.Core.Feeds;

/// <summary>The snapshot is set only when <see cref="Outcome"/> is <see cref="FeedOutcome.Ok"/>.</summary>
/// <param name="RetryAfter">The server's <c>Retry-After</c> on a refused or failed answer, as a delay; null when absent.</param>
public sealed record RobloxStatusRead(FeedOutcome Outcome, RobloxStatusSnapshot? Snapshot, TimeSpan? RetryAfter = null);

public interface IRobloxStatusApi
{
    /// <summary>One public GET of Roblox's status answer. Never throws.</summary>
    Task<RobloxStatusRead> ReadAsync(CancellationToken ct = default);
}
