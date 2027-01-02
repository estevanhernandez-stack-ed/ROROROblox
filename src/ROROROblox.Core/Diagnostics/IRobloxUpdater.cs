namespace ROROROblox.Core.Diagnostics;

/// <summary>How one run of <see cref="IRobloxUpdater.UpdateAsync"/> ended.</summary>
public enum RobloxUpdateResult
{
    /// <summary>The installed version reached the target, or rose.</summary>
    Updated,

    /// <summary>The installer ran and there was nothing to install.</summary>
    AlreadyCurrent,

    /// <summary>The installer exited, or could not be started, without reaching the target.</summary>
    DidNotFinish,

    /// <summary>The time cap passed. The installer is left running.</summary>
    TookTooLong,

    /// <summary>No installer was found: Roblox is not installed.</summary>
    NotInstalled,

    /// <summary>Bloxstrap or Fishstrap owns the launch handler and manages versions.</summary>
    StrapManaged,
}

/// <summary>
/// The state keys <see cref="IRobloxUpdater.UpdateAsync"/> reports as progress. Keys, not prose: the
/// App turns them into words.
/// </summary>
public static class RobloxUpdateProgress
{
    /// <summary>RoRoRo is starting Roblox's installer.</summary>
    public const string Starting = "starting";

    /// <summary>An installer was already running; no second one is started.</summary>
    public const string WaitingOnRunning = "waiting-on-running";

    /// <summary>The installer is running and the version has not landed yet.</summary>
    public const string Installing = "installing";

    /// <summary>The installer exited short of the target; the latest version is being read once more.</summary>
    public const string Confirming = "confirming";
}

/// <summary>Updates Roblox by running Roblox's own installer, on the user's click.</summary>
public interface IRobloxUpdater
{
    /// <summary>
    /// Start (or join) Roblox's installer and wait for the result, up to five minutes.
    /// </summary>
    /// <param name="target">
    /// The latest version RoRoRo holds, or <c>null</c> with no reading: then the installer's exit ends
    /// the wait and the version before and after decide.
    /// </param>
    /// <param name="progress">Receives <see cref="RobloxUpdateProgress"/> keys.</param>
    /// <param name="ct">Stops the waiting. It never stops the installer.</param>
    Task<RobloxUpdateResult> UpdateAsync(Version? target, IProgress<string>? progress, CancellationToken ct);
}
