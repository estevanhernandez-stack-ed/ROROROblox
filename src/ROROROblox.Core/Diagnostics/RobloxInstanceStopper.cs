using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace ROROROblox.Core.Diagnostics;

/// <summary>
/// Default <see cref="IRobloxInstanceStopper"/> — enumerates running RobloxPlayerBeta.exe via
/// <see cref="IRobloxRunningProbe"/> and force-closes each by PID. The kill is an injected seam so
/// tests drive the loop without real processes. Degrade-safe throughout: a probe failure stops
/// nothing (returns 0) and a single kill failure never aborts the remaining teardown.
/// </summary>
public sealed class RobloxInstanceStopper : IRobloxInstanceStopper
{
    /// <summary>
    /// Total budget for the post-kill exit wait, shared across all killed processes. Typical
    /// RobloxPlayerBeta teardown after Kill() is well under a second; the budget only binds
    /// when a process wedges on exit.
    /// </summary>
    private const int ExitWaitBudgetMs = 3000;

    private readonly IRobloxRunningProbe _probe;
    private readonly IRobloxProcessTracker? _tracker;
    private readonly Action<int> _killByPid;
    private readonly Func<int, TimeSpan, bool> _waitForExitByPid;
    private readonly int _exitWaitBudgetMs;
    private readonly ILogger<RobloxInstanceStopper> _log;
    private readonly Func<IReadOnlyList<RobloxProcessInfo>, TrayRecord>? _readTrayRecord;
    private readonly Func<string, TrayRecord> _readInstallRecord;
    private readonly Func<string?> _readLaunchInstall;
    private readonly object _staleGate = new();
    private string? _lastStaleKey;

    public RobloxInstanceStopper(
        IRobloxRunningProbe probe,
        IRobloxProcessTracker? tracker = null,
        Action<int>? killByPid = null,
        ILogger<RobloxInstanceStopper>? log = null,
        Func<int, TimeSpan, bool>? waitForExitByPid = null,
        int? exitWaitBudgetMs = null,
        Func<IReadOnlyList<RobloxProcessInfo>, TrayRecord>? readTrayRecord = null,
        Func<string, TrayRecord>? readInstallRecord = null,
        Func<string?>? readLaunchInstall = null)
    {
        _probe = probe ?? throw new ArgumentNullException(nameof(probe));
        // Optional: StopAll (the probe-driven "kill everything" lane) never needed a pid->account
        // map. StopAccount (Task 8's Recycle) does, so it resolves through this DI-registered
        // singleton when present; a caller that never invokes StopAccount (e.g. the existing
        // fake-seam StopAll tests) doesn't need to supply one.
        _tracker = tracker;
        _killByPid = killByPid ?? KillByPid;
        _waitForExitByPid = waitForExitByPid ?? WaitForExitByPid;
        _exitWaitBudgetMs = exitWaitBudgetMs ?? ExitWaitBudgetMs;
        _log = log ?? NullLogger<RobloxInstanceStopper>.Instance;
        // readTrayRecord is the single-record seam (one record for every client); without it each
        // install's record is read on its own and the handler says which install the launch uses.
        _readTrayRecord = readTrayRecord;
        _readInstallRecord = readInstallRecord ?? TrayHandoff.ReadInstallRecord;
        _readLaunchInstall = readLaunchInstall ?? TrayHandoff.ReadLaunchInstall;
    }

    public int StopAll()
    {
        IReadOnlyList<int> pids;
        try
        {
            pids = _probe.GetRunningPlayerPids();
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "StopAll: running-process scan failed; stopped nothing.");
            return 0;
        }

        return KillAndWaitAll(pids, "StopAll");
    }

    public int StopWindowless()
    {
        IReadOnlyList<RobloxProcessInfo> players;
        try
        {
            players = _probe.GetRunningPlayers();
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "StopWindowless: running-process scan failed; stopped nothing.");
            return 0;
        }

        // The safety-critical filter lives in TrayHandoff.PlanWindowlessClear and is unchanged:
        // RobloxRunningProbe.ReadHasWindow fails CLOSED (a process it could not classify comes back
        // HasWindow == true), so only an explicit HasWindow == false is ever a candidate. That is the
        // entire justification for the LEFTOVER modal's "Clear strays" button skipping a confirmation.
        //
        // What the plan adds (2026-12-06, #309): with a windowed client running, a windowless client is
        // ended only when its install's record can be read and does not name it. This method used to
        // end every windowless client, and on a restart by Windows with four games open the one it
        // ended was the tray client Roblox's record named.
        TrayHandoffPlan plan;
        string described;
        if (_readTrayRecord is not null)
        {
            TrayRecord? read = null;
            plan = TrayHandoff.PlanWindowlessClear(players, () =>
            {
                TrayRecord record;
                try { record = _readTrayRecord(players); }
                catch { record = TrayRecord.Unreadable; }
                read = record;
                return record;
            });
            described = read is { } r ? Describe(r, null) : "not read";
        }
        else
        {
            var records = new Dictionary<string, TrayRecord>(StringComparer.OrdinalIgnoreCase);
            plan = TrayHandoff.PlanWindowlessClear(players, install =>
            {
                TrayRecord record;
                try { record = _readInstallRecord(install); }
                catch { record = TrayRecord.Unreadable; }
                records[install] = record;
                return record;
            });
            described = records.Count == 0
                ? "not read"
                : string.Join("; ", records.Select(kv => $"{InstallName(kv.Key)} {Describe(kv.Value, players)}"));
        }

        return Execute(plan, described, players, "StopWindowless", windowlessClear: true);
    }

    public int StopIdleTrayClients(Func<int, bool> isTracked, TimeSpan? minAge)
    {
        ArgumentNullException.ThrowIfNull(isTracked);

        IReadOnlyList<RobloxProcessInfo> players;
        try
        {
            players = _probe.GetRunningPlayers();
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "StopIdleTrayClients: running-process scan failed; stopped nothing.");
            return 0;
        }

        var (plan, record) = Plan(players, isTracked, minAge);
        return Execute(plan, record, players, "StopIdleTrayClients");
    }

    public TrayHandoffPlan ClearIdleTrayClientsForLaunch(Func<int, bool> isTracked)
    {
        ArgumentNullException.ThrowIfNull(isTracked);

        IReadOnlyList<RobloxProcessInfo> players;
        try
        {
            players = _probe.GetRunningPlayers();
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "ClearIdleTrayClientsForLaunch: running-process scan failed; stopped nothing.");
            return TrayHandoffPlan.Nothing;
        }

        var (plan, record) = Plan(players, isTracked, minAge: null);
        Execute(plan, record, players, "ClearIdleTrayClientsForLaunch");
        return plan;
    }

    /// <summary>
    /// The safety-critical filter lives in TrayClient.IsIdleTrayClient and fails closed (an unreadable
    /// command line, a window, or a tracked pid keep the process alive); TrayHandoff then keeps the one
    /// tray client Roblox's record names while anything else runs (#309).
    /// </summary>
    private (TrayHandoffPlan Plan, string Records) Plan(IReadOnlyList<RobloxProcessInfo> players, Func<int, bool> isTracked, TimeSpan? minAge)
    {
        var now = DateTimeOffset.UtcNow;
        if (_readTrayRecord is not null)
        {
            TrayRecord record;
            try { record = _readTrayRecord(players); }
            catch { record = TrayRecord.Unreadable; }
            return (TrayHandoff.Plan(players, isTracked, minAge, now, record), Describe(record, null));
        }

        // Each install once per plan: the planner and the log line read the same answers.
        var records = new Dictionary<string, TrayRecord>(StringComparer.OrdinalIgnoreCase);
        TrayRecord RecordFor(string install)
        {
            if (!records.TryGetValue(install, out var r))
            {
                try { r = _readInstallRecord(install); }
                catch { r = TrayRecord.Unreadable; }
                records[install] = r;
            }

            return r;
        }

        string? launchInstall;
        try { launchInstall = _readLaunchInstall(); }
        catch { launchInstall = null; }

        var plan = TrayHandoff.Plan(players, isTracked, minAge, now, RecordFor, launchInstall);
        var described = records.Count == 0
            ? "absent"
            : string.Join("; ", records.Select(kv => $"{InstallName(kv.Key)} {Describe(kv.Value, players)}"));
        return (plan, described);
    }

    /// <summary>The version folder an install runs from (<c>version-2c6f…</c>), never the user's path.</summary>
    private static string InstallName(string exePath)
    {
        try
        {
            return Path.GetFileName(Path.GetDirectoryName(exePath)) is { Length: > 0 } folder ? folder : "install";
        }
        catch
        {
            return "install";
        }
    }

    private static string Describe(TrayRecord record, IReadOnlyList<RobloxProcessInfo>? players)
    {
        if (record.Kind != TrayRecordKind.Named)
        {
            return record.Kind.ToString().ToLowerInvariant();
        }

        var text = $"names pid {record.Pid}";
        if (players is not null && record.Pid > 0 && players.All(p => p.Pid != record.Pid))
        {
            text += " (not running)";
        }
        else if (record.WindowGone)
        {
            text += " (window gone)";
        }

        return text;
    }

    /// <summary>
    /// A stale record on the next launch's install is logged once when it appears and once when it
    /// clears; the sweeper plans every 30 s, so an unchanged state stays quiet.
    /// </summary>
    private void ReportStale(StaleTrayRecord? stale)
    {
        var key = stale is null ? null : $"{stale.Install}|{stale.RecordedPid}|{stale.WindowGone}|{string.Join(",", stale.Holders)}";
        lock (_staleGate)
        {
            if (key == _lastStaleKey)
            {
                return;
            }

            var had = _lastStaleKey is not null;
            _lastStaleKey = key;
            if (stale is null)
            {
                if (had)
                {
                    _log.LogInformation("Roblox's tray record for the next launch is no longer stale (#309).");
                }

                return;
            }
        }

        _log.LogWarning(
            "Roblox's tray record for {Install} names pid {Pid}, {Why}. Every launch from that install will crash at start until its client(s) pid {Holders} close (#309).",
            InstallName(stale.Install), stale.RecordedPid,
            stale.WindowGone ? "whose tray window is gone" : "which is not running",
            string.Join(", ", stale.Holders));
    }

    /// <param name="windowlessClear">The startup clean-up: its candidates are every windowless client,
    /// not only idle tray clients, and it never touches the stale notice. That notice belongs to the
    /// plans that judge the next launch's install; a clean-up reporting "no stale record" would
    /// announce a recovery nobody measured.</param>
    private int Execute(TrayHandoffPlan plan, string records, IReadOnlyList<RobloxProcessInfo> players, string label, bool windowlessClear = false)
    {
        var now = DateTimeOffset.UtcNow;
        if (!windowlessClear)
        {
            ReportStale(plan.Stale);
        }
        if (plan.Stop.Count > 0 || plan.Kept.Count > 0 || plan.HandoffPid is not null)
        {
            // What the decision was read from, so a log shows why a tray client was kept or ended (#309).
            _log.LogInformation(
                "{Label}: Roblox tray record {Record}; {Players} Roblox client(s) running.",
                label, records, players.Count);
        }

        if (plan.Kept.Count > 0 && windowlessClear)
        {
            _log.LogInformation(
                "{Label}: kept windowless client pid(s) {Pids}: another Roblox client is running, and RoRoRo could not read that Roblox's tray record names something else. Ending the one it names would make every later launch crash (#309).",
                label, string.Join(", ", plan.Kept));
        }
        else if (plan.Kept.Count > 0)
        {
            _log.LogInformation(
                "{Label}: kept idle tray client pid(s) {Pids}: another Roblox client is running, and ending the one Roblox's tray record names would make every later launch crash (#309).",
                label, string.Join(", ", plan.Kept));
        }

        if (plan.Stop.Count == 0)
        {
            return 0;
        }

        // One line per kill on every path, pid and age only (never account identity). The pre-launch
        // path used to log nothing per pid, which hid the #309 trigger for a day.
        foreach (var pid in plan.Stop)
        {
            var started = players.FirstOrDefault(p => p.Pid == pid).StartedAt;
            _log.LogInformation(
                "{Label}: ending {What} pid {Pid}, age {Age}.",
                label, windowlessClear ? "windowless client" : "idle tray client", pid,
                started is { } s ? $"{(int)(now - s).TotalSeconds} s" : "unknown");
        }

        // KillAndWaitAll logs the signalled count at Information under this label.
        return KillAndWaitAll(plan.Stop, label);
    }

    /// <summary>
    /// Shared kill-and-wait teardown for <see cref="StopAll"/> and <see cref="StopWindowless"/>:
    /// best-effort kill of every pid (one failure doesn't abort the rest), then a bounded wait
    /// for exit across all of them sharing a single deadline. <paramref name="label"/> only
    /// affects the log lines so each caller's Information/Warning output stays attributable.
    /// </summary>
    private int KillAndWaitAll(IReadOnlyList<int> pids, string label)
    {
        var killed = 0;
        foreach (var pid in pids)
        {
            try
            {
                _killByPid(pid);
                killed++;
            }
            catch (Exception ex)
            {
                // Degrade-safe: a single kill failure must not abort the teardown of the
                // remaining clients. Crucially this is NOT the same as "don't wait for it" —
                // the most common throw is ERROR_ACCESS_DENIED on a process that is ALREADY
                // terminating (Kill()'s already-exited short-circuit only fires once the exit
                // status is set, which happens after teardown begins). That pid is dying, still
                // holds the singleton mutex object, and MUST be waited on below — so the wait
                // set is every probed pid, not just the cleanly-killed ones.
                _log.LogWarning(ex, "{Label}: kill failed for pid {Pid}; continuing (will still wait for exit).", label, pid);
            }
        }

        // Kill() returns at signal time, not teardown time — and the Roblox singleton mutex
        // object survives until the dying process's handle table is torn down. Callers
        // (BLOCKED modal's Close-for-me, LEFTOVER clean-up, tray Stop-all) re-acquire the
        // mutex immediately after StopAll returns, so wait (bounded) for the actual exits;
        // without this the immediate re-acquire races the teardown and reports "Roblox still
        // running" for clients that are already dead — they just haven't finished dying
        // (user report 2026-07-03). Wait on EVERY probed pid: WaitForExitByPid returns true
        // instantly for an already-gone pid, so the only cost of over-waiting is the bounded
        // budget spent on a genuinely stuck (unkillable-but-live) process, which then reports
        // truthfully rather than racing the caller's re-acquire.
        if (pids.Count > 0)
        {
            var deadline = Environment.TickCount64 + _exitWaitBudgetMs;
            var stillExiting = 0;
            foreach (var pid in pids)
            {
                var remaining = TimeSpan.FromMilliseconds(Math.Max(0, deadline - Environment.TickCount64));
                if (!_waitForExitByPid(pid, remaining))
                {
                    stillExiting++;
                }
            }
            if (stillExiting > 0)
            {
                _log.LogWarning(
                    "{Label}: {Count} process(es) had not finished exiting within the {Budget} ms wait budget.",
                    label, stillExiting, _exitWaitBudgetMs);
            }
            _log.LogInformation("{Label}: signalled {Stopped}/{Total} Roblox instance(s); all probed pids waited for exit.", label, killed, pids.Count);
        }
        return killed;
    }

    public bool StopAccount(Guid accountId)
    {
        if (_tracker is null)
        {
            _log.LogWarning("StopAccount: no process tracker wired; cannot resolve a pid for account {AccountId}.", accountId);
            return false;
        }

        if (!_tracker.Attached.TryGetValue(accountId, out var tracked))
        {
            _log.LogInformation("StopAccount: account {AccountId} has no tracked process; nothing to stop.", accountId);
            return false;
        }

        var pid = tracked.Pid;
        try
        {
            _killByPid(pid);
        }
        catch (Exception ex)
        {
            // Same race StopAll degrades: ERROR_ACCESS_DENIED on a process already mid-teardown
            // is expected, not fatal — it still holds the mutex object until it finishes dying,
            // so the wait below runs regardless of whether the kill call itself succeeded.
            _log.LogWarning(ex, "StopAccount: kill failed for account {AccountId} pid {Pid}; still waiting for exit.", accountId, pid);
        }

        if (!_waitForExitByPid(pid, TimeSpan.FromMilliseconds(_exitWaitBudgetMs)))
        {
            _log.LogWarning(
                "StopAccount: account {AccountId} pid {Pid} had not finished exiting within the {Budget} ms wait budget.",
                accountId, pid, _exitWaitBudgetMs);
        }

        _log.LogInformation("StopAccount: signalled account {AccountId} pid {Pid}.", accountId, pid);
        return true;
    }

    private static void KillByPid(int pid)
    {
        using var process = Process.GetProcessById(pid);
        process.Kill(entireProcessTree: false);
    }

    private static bool WaitForExitByPid(int pid, TimeSpan timeout)
    {
        // Re-resolves by pid rather than holding the Process handle from kill time. Pid reuse
        // in the sub-millisecond gap between the kill loop and this wait is negligible (Windows
        // does not recycle pids that aggressively) and the worst case is bounded — a rebind to
        // an unrelated live process burns at most the remaining budget and reports truthfully,
        // never corrupts. Holding handles would need the kill/wait seam to carry Process
        // objects, which the injected-seam test design deliberately avoids.
        try
        {
            using var process = Process.GetProcessById(pid);
            return process.WaitForExit((int)Math.Max(0, timeout.TotalMilliseconds));
        }
        catch (ArgumentException)
        {
            return true; // no such process — already fully gone, which is the outcome we want
        }
        catch (InvalidOperationException)
        {
            return true; // exited between GetProcessById and WaitForExit
        }
    }
}
