namespace ROROROblox.Core.Diagnostics;

/// <summary>
/// Tracks <c>RobloxPlayerBeta.exe</c> client processes spawned by Launch As, so the UI can show
/// a live "Running"/"Closed" badge per account. The launcher PID returned by
/// <see cref="LaunchResult.Started"/> is the short-lived <c>RobloxPlayerLauncher.exe</c>; the
/// tracker is what surfaces the actual long-running game window's lifetime.
/// </summary>
public interface IRobloxProcessTracker
{
    /// <summary>
    /// Begin watching for the <c>RobloxPlayerBeta.exe</c> spawned by a launch initiated at
    /// <paramref name="launchedAtUtc"/>. Polls until a new (unclaimed) player process appears,
    /// then attaches and fires <see cref="ProcessAttached"/>. Times out after 30 seconds, in
    /// which case <see cref="ProcessAttachFailed"/> fires (silent launch failure — wrong
    /// Roblox version, place gone, antivirus, etc.).
    /// <para><b>Install-aware deadline (v1.7.0).</b> If <c>RobloxPlayerInstaller.exe</c> is running
    /// when the 30s base deadline elapses, the wait extends (up to a ~120s cap, in lockstep with the
    /// v1.6.0 appStorage defender's identity hold) so an update-delayed client still attaches instead
    /// of registering a false attach-failure. With no installer running, the 30s behavior is
    /// unchanged.</para>
    /// </summary>
    Task TrackLaunchAsync(Guid accountId, DateTimeOffset launchedAtUtc, CancellationToken ct = default);

    /// <summary>
    /// Attach to an ALREADY-running <c>RobloxPlayerBeta.exe</c> by pid. Used at app startup
    /// to re-establish tracking for windows the user launched in a prior ROROROblox session
    /// (or manually outside the app), so they don't lose state across an app restart and so
    /// auto-launch knows the account is already playing. Returns true if the attach succeeded
    /// (process exists, isn't already claimed, and is the player binary).
    /// </summary>
    bool AttachExisting(Guid accountId, int pid);

    /// <summary>Snapshot of currently-attached PIDs by account id.</summary>
    IReadOnlyDictionary<Guid, TrackedProcess> Attached { get; }

    /// <summary>True if we're currently watching a player process for this account.</summary>
    bool IsTracking(Guid accountId);

    /// <summary>
    /// Send the tracked window a graceful close (CloseMainWindow). Returns false if no process
    /// is tracked for the account or the close call fails.
    /// </summary>
    bool RequestClose(Guid accountId);

    /// <summary>
    /// Hard-kill the tracked process. Use only as a fallback after <see cref="RequestClose"/>.
    /// </summary>
    bool Kill(Guid accountId);

    /// <summary>Fired when a player process is successfully attached after a launch.</summary>
    event EventHandler<RobloxProcessEventArgs>? ProcessAttached;

    /// <summary>Fired when no player process appears within the attach timeout.</summary>
    event EventHandler<RobloxProcessEventArgs>? ProcessAttachFailed;

    /// <summary>Fired when an attached player process exits (user closed the window, crash, etc.).</summary>
    event EventHandler<RobloxProcessEventArgs>? ProcessExited;
}

/// <summary>
/// Snapshot of one currently-attached Roblox process.
/// </summary>
public sealed record TrackedProcess(int Pid, DateTimeOffset AttachedAtUtc);

/// <summary>
/// Event payload for tracker lifecycle events. <paramref name="Pid"/> is 0 on attach-failed.
/// </summary>
public sealed record RobloxProcessEventArgs(Guid AccountId, int Pid)
{
    public DateTimeOffset OccurredAtUtc { get; init; } = DateTimeOffset.UtcNow;

    /// <summary>
    /// True only on a <see cref="IRobloxProcessTracker.ProcessExited"/> raised for a process that a
    /// later attach for the same account had already replaced (the account was launched again while
    /// its first client was still up). The pid is gone, but the ACCOUNT is not: it still has a live,
    /// tracked client. A subscriber keyed by account ("this account stopped running") must ignore a
    /// superseded exit; a subscriber keyed by pid ("this process is gone") still handles it. False
    /// for every other exit, including the exit of the newer process.
    /// </summary>
    public bool Superseded { get; init; }

    /// <summary>On an exit: the process's exit code, or null when it could not be read. Null on attach events.</summary>
    public int? ExitCode { get; init; }

    /// <summary>On an exit: how long the process ran, or null when it could not be read. Null on attach events.</summary>
    public TimeSpan? Uptime { get; init; }
}
