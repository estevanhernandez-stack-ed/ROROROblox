namespace ROROROblox.Core.Diagnostics;

/// <summary>
/// Force-closes every running RobloxPlayerBeta.exe in one shot — the "stop all instances"
/// teardown (multi-instance lane). Distinct from <see cref="IRobloxProcessTracker.Kill"/>, which
/// closes a single RoRoRo-launched account; this stops ALL running clients, tracked or not.
/// </summary>
public interface IRobloxInstanceStopper
{
    /// <summary>
    /// Force-closes every running RobloxPlayerBeta.exe. Returns the count actually stopped.
    /// Degrade-safe: a single kill failure does not abort the rest, and a probe failure resolves
    /// to 0 rather than throwing.
    /// </summary>
    int StopAll();

    /// <summary>
    /// Force-closes the single RobloxPlayerBeta.exe currently tracked for <paramref name="accountId"/>
    /// (the memory-watchdog Recycle action, Task 8). Reuses the same kill + bounded exit-wait
    /// budget as <see cref="StopAll"/>, scoped to one pid. Returns false (never throws) if the
    /// account has no tracked process — there is nothing to stop, which is not an error.
    /// </summary>
    bool StopAccount(Guid accountId);

    /// <summary>
    /// Force-closes every running RobloxPlayerBeta.exe the running probe reports as windowless —
    /// the LEFTOVER modal's "Clear strays" action. A windowed client is never touched by this
    /// method, no matter what: <see cref="RobloxRunningProbe.ReadHasWindow"/> fails CLOSED, so a
    /// process this call cannot stop is, by construction, one the probe could positively classify
    /// as having a window. Reuses the same kill + bounded exit-wait budget as <see cref="StopAll"/>.
    /// Degrade-safe: a probe failure resolves to 0, and a single kill failure never aborts the rest.
    /// Returns the count actually stopped.
    ///
    /// <para>With a windowed client running it follows the tray-record rule (#309, since 2026-12-06):
    /// a windowless client is ended only when its install's record can be read and does not name it,
    /// so the count can be lower than the number of windowless clients. With nothing else running it
    /// ends every one of them.</para>
    /// </summary>
    int StopWindowless();

    /// <summary>
    /// Force-closes the idle Roblox tray clients and nothing else (#241): a client that Roblox
    /// itself started with <c>--launch-to-tray</c>, which has no window and which RoRoRo is not
    /// tracking. Left alive, it takes the next launch and the account lands in the tray instead
    /// of a game. Selection runs through <see cref="TrayClient.IsIdleTrayClient"/>, which fails
    /// CLOSED: a tracked loading client, a windowed game, a process whose command line could not
    /// be read and a browser-started loader are never touched. <paramref name="isTracked"/> says
    /// whether RoRoRo owns a pid. Same kill + bounded exit-wait budget as <see cref="StopAll"/>.
    /// Degrade-safe: a probe failure resolves to 0. Returns the count actually stopped.
    /// <paramref name="minAge"/> adds an age floor (#222 sweeper): a client younger than it, or one
    /// whose start time is unknown, is left alone. Null (the pre-launch clear) applies no age rule.
    /// </summary>
    int StopIdleTrayClients(Func<int, bool> isTracked, TimeSpan? minAge);

    /// <summary>
    /// The pre-launch clear (#241, revised for #309). Ends the idle tray clients that are safe to end and
    /// returns the plan: which were kept because ending them would leave Roblox's tray record naming a
    /// dead process while another client runs, and which one Roblox will hand this launch to, so the
    /// caller can adopt it instead of losing the game. See <see cref="TrayHandoff"/>. The default (test
    /// fakes) is the old clear with no handoff.
    /// </summary>
    TrayHandoffPlan ClearIdleTrayClientsForLaunch(Func<int, bool> isTracked)
    {
        StopIdleTrayClients(isTracked, null);
        return TrayHandoffPlan.Nothing;
    }
}
