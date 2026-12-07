using System.Runtime.InteropServices;

namespace ROROROblox.Core.Diagnostics;

/// <summary>What Roblox's tray record says, read without changing it.</summary>
public enum TrayRecordKind
{
    /// <summary>No record exists: no Roblox client holds the section, so no handoff can happen.</summary>
    Absent,
    /// <summary>A record exists and names <see cref="TrayRecord.Pid"/> (0 when it names no process).</summary>
    Named,
    /// <summary>A record may exist but could not be read. Callers must fail closed.</summary>
    Unreadable,
}

/// <param name="Pid">The tray pid on <see cref="TrayRecordKind.Named"/>; 0 otherwise.</param>
/// <param name="WindowGone">The record's window handle (offset 0) is set and no longer a window. The guard
/// sends its message to that window, so a dead one crashes the next launch even if the pid lives.</param>
public readonly record struct TrayRecord(TrayRecordKind Kind, int Pid = 0, bool WindowGone = false)
{
    public static TrayRecord Absent { get; } = new(TrayRecordKind.Absent);

    public static TrayRecord Unreadable { get; } = new(TrayRecordKind.Unreadable);

    public static TrayRecord Named(int pid, bool windowGone = false) => new(TrayRecordKind.Named, pid, windowGone);
}

/// <summary>
/// The record of the install the next launch runs from names a tray client that is gone (or whose window
/// is), so that launch will crash at Roblox's single-instance guard until every client of that install
/// closes (#309, live 2026-11-30: a Roblox update ended the old install's tray client by itself).
/// </summary>
/// <param name="Install">The install's <c>RobloxPlayerBeta.exe</c> path.</param>
/// <param name="RecordedPid">The pid the record names.</param>
/// <param name="WindowGone">True when the pid may live but the recorded window does not.</param>
/// <param name="Holders">Every running client of that install: closing all of them clears the record.</param>
public sealed record StaleTrayRecord(string Install, int RecordedPid, bool WindowGone, IReadOnlyList<int> Holders);

/// <summary>What to do with idle tray clients before a launch or on a sweep.</summary>
/// <param name="Stop">Idle tray clients that are safe to end.</param>
/// <param name="Kept">Idle tray clients deliberately left alive because ending them would poison Roblox's record.</param>
/// <param name="HandoffPid">The tray client Roblox will hand the next launch to, when RoRoRo can tell for certain; else null.</param>
/// <param name="Stale">The next launch's install has a stale record, when RoRoRo can tell which install that is; else null.</param>
/// <param name="HandoffParentPid">The process that started the handoff tray client (the game that left it), when readable; else null.</param>
/// <param name="HandoffStartedAt">When the handoff tray client started, when readable; else null. With the parent pid it names the account whose game left it (<see cref="TrayOwner"/>, log detail only).</param>
public sealed record TrayHandoffPlan(
    IReadOnlyList<int> Stop,
    IReadOnlyList<int> Kept,
    int? HandoffPid,
    StaleTrayRecord? Stale = null,
    int? HandoffParentPid = null,
    DateTimeOffset? HandoffStartedAt = null)
{
    public static TrayHandoffPlan Nothing { get; } = new([], [], null);
}

/// <summary>
/// Issue #309, the trigger fix. When a game window closes, Roblox starts a windowless
/// <c>--launch-to-tray</c> client and records it in a named section that every running client holds
/// open (<c>Local\&lt;exe path, separators as _&gt;.shm</c>; the tray pid is the int32 at offset 8). The
/// next launch is handed to that client ("WebPlay NoReload with Tray only").
///
/// <para>Ending the recorded tray client while another Roblox client is still running leaves the record
/// naming a dead process, and every later launch fast-fails until every client is closed. Ending it when
/// nothing else is running is safe: the section dies with its last holder. Ending a tray client the
/// record does NOT name is safe either way. So the plan is: stop what is safe, keep the recorded one while
/// anything else runs, and report it as the handoff target so the launch can be adopted instead of lost
/// (#241's own suggested fix).</para>
///
/// <para>Measured 2026-11-30: a gentle <c>WM_CLOSE</c> to the tray window destroys the window and leaves
/// the process and the record, so there is no clean way to end it early; the record is only ever read
/// here. An unreadable record while other clients run keeps every idle tray client: a missed sweep costs
/// memory, a wrong kill costs every launch.</para>
///
/// <para>The record is per install (the section name is the exe path), and during a Roblox update clients
/// of two installs run side by side (measured 2026-11-30: 0.748 and 0.749, each with its own record). So
/// the plan groups clients by install and judges each group against its own record. A client whose
/// install cannot be read counts as a holder of every install's record, which only ever keeps more.
/// The handoff and the stale check look at the install the next launch runs from: the one the
/// <c>roblox-player</c> handler names, or the only install running when the handler names none.</para>
/// </summary>
public static class TrayHandoff
{
    /// <summary>A launcher handed off cleanly exits with 0 within seconds (measured about 4 to 5 s).</summary>
    public static readonly TimeSpan MaxHandoffExitUptime = TimeSpan.FromSeconds(15);

    /// <summary>The handed-off tray client gets its game window within this long of the launcher's exit.</summary>
    public static readonly TimeSpan AdoptWindow = TimeSpan.FromSeconds(30);

    /// <summary>Byte offset of the tray pid in the record (int32). Measured on 0.748.0.7481526.</summary>
    public const int RecordPidOffset = 8;

    public static bool IsHandoffExit(int? exitCode, TimeSpan? uptime) =>
        exitCode == 0 && uptime is { } up && up >= TimeSpan.Zero && up <= MaxHandoffExitUptime;

    /// <summary>
    /// Pure, one record for every client: the shape before installs were told apart. Kept for callers
    /// that read a single record; equivalent to the per-install plan when every client shares one install.
    /// </summary>
    public static TrayHandoffPlan Plan(
        IReadOnlyList<RobloxProcessInfo> players,
        Func<int, bool> isTracked,
        TimeSpan? minAge,
        DateTimeOffset now,
        TrayRecord record)
    {
        ArgumentNullException.ThrowIfNull(players);
        ArgumentNullException.ThrowIfNull(isTracked);
        return PlanCore(players, isTracked, minAge, now, _ => SingleInstall, _ => record, SingleInstall);
    }

    /// <summary>
    /// Pure. <paramref name="players"/> is every running RobloxPlayerBeta; <paramref name="minAge"/> is the
    /// sweeper's age floor (null for the pre-launch clear). <paramref name="recordFor"/> reads one install's
    /// record by exe path (a throw reads as unreadable). <paramref name="launchInstall"/> is the exe path the
    /// <c>roblox-player</c> handler names, or null when it could not be read.
    /// </summary>
    public static TrayHandoffPlan Plan(
        IReadOnlyList<RobloxProcessInfo> players,
        Func<int, bool> isTracked,
        TimeSpan? minAge,
        DateTimeOffset now,
        Func<string, TrayRecord> recordFor,
        string? launchInstall)
    {
        ArgumentNullException.ThrowIfNull(players);
        ArgumentNullException.ThrowIfNull(isTracked);
        ArgumentNullException.ThrowIfNull(recordFor);
        return PlanCore(players, isTracked, minAge, now, p => InstallOf(p), recordFor, launchInstall);
    }

    private const string SingleInstall = "*";

    /// <summary>A client's install: its exe path, or null when the command line is unreadable.</summary>
    public static string? InstallOf(RobloxProcessInfo player) => ExePathFromCommandLine(player.CommandLine)?.Trim();

    /// <summary>
    /// Which running install the next launch goes to: the handler's install when it is running; else the
    /// only running install when the handler names no RobloxPlayerBeta (unread, or a strap such as
    /// Bloxstrap owns it). A handler naming an install with no running client means a fresh record: null.
    /// </summary>
    public static string? TargetInstall(IReadOnlyCollection<string> runningInstalls, string? launchInstall)
    {
        if (launchInstall is not null)
        {
            var match = runningInstalls.FirstOrDefault(i => string.Equals(i, launchInstall, StringComparison.OrdinalIgnoreCase));
            if (match is not null) return match;
            if (string.Equals(Path.GetFileName(launchInstall), "RobloxPlayerBeta.exe", StringComparison.OrdinalIgnoreCase)) return null;
        }

        return runningInstalls.Count == 1 ? runningInstalls.First() : null;
    }

    private static TrayHandoffPlan PlanCore(
        IReadOnlyList<RobloxProcessInfo> players,
        Func<int, bool> isTracked,
        TimeSpan? minAge,
        DateTimeOffset now,
        Func<RobloxProcessInfo, string?> installOf,
        Func<string, TrayRecord> recordFor,
        string? launchInstall)
    {
        var byInstall = new Dictionary<string, List<RobloxProcessInfo>>(StringComparer.OrdinalIgnoreCase);
        var unknownInstall = false;
        foreach (var p in players)
        {
            if (installOf(p) is not { } install)
            {
                unknownInstall = true;
                continue;
            }

            if (!byInstall.TryGetValue(install, out var group))
            {
                byInstall[install] = group = [];
            }

            group.Add(p);
        }

        var stop = new List<int>();
        var kept = new List<int>();
        var target = TargetInstall(byInstall.Keys, launchInstall);
        int? handoff = null;
        int? handoffParent = null;
        DateTimeOffset? handoffStarted = null;
        StaleTrayRecord? stale = null;

        foreach (var (install, group) in byInstall)
        {
            TrayRecord record;
            try { record = recordFor(install); }
            catch { record = TrayRecord.Unreadable; }

            var idle = group.Where(p => TrayClient.IsIdleTrayClient(p, isTracked, minAge, now)).Select(p => p.Pid).ToList();
            var idleSet = idle.ToHashSet();
            // A client of unknown install may hold this record too, so it always counts as another holder.
            var othersRemain = unknownInstall || group.Any(p => !idleSet.Contains(p.Pid));
            var isTarget = string.Equals(install, target, StringComparison.OrdinalIgnoreCase);

            if (isTarget && record.Kind == TrayRecordKind.Named && record.Pid > 0)
            {
                var recorded = group.FirstOrDefault(p => p.Pid == record.Pid);
                var recordedRuns = recorded.Pid == record.Pid;
                if (!recordedRuns || record.WindowGone)
                {
                    stale = new StaleTrayRecord(install, record.Pid, recordedRuns && record.WindowGone,
                        group.Select(p => p.Pid).OrderBy(pid => pid).ToList());
                }
                else if (othersRemain && TrayClient.IsIdleTrayClient(recorded, isTracked))
                {
                    // The handoff target ignores the age floor: a one-second-old tray client takes a launch too.
                    handoff = record.Pid;
                    handoffParent = recorded.ParentPid;
                    handoffStarted = recorded.StartedAt;
                }
            }

            if (idle.Count == 0)
            {
                continue;
            }

            if (!othersRemain)
            {
                // Nothing else holds the section: ending them all takes the record with them.
                stop.AddRange(idle);
                if (handoff is { } h && idleSet.Contains(h)) handoff = null;
                continue;
            }

            switch (record.Kind)
            {
                case TrayRecordKind.Absent:
                    stop.AddRange(idle);
                    break;
                case TrayRecordKind.Named:
                    stop.AddRange(idle.Where(pid => pid != record.Pid));
                    kept.AddRange(idle.Where(pid => pid == record.Pid));
                    break;
                default:
                    kept.AddRange(idle);
                    break;
            }
        }

        return handoff is null
            ? new TrayHandoffPlan(stop, kept, null, stale)
            : new TrayHandoffPlan(stop, kept, handoff, stale, handoffParent, handoffStarted);
    }

    /// <summary>
    /// Pure, one record for every client. The startup clean-up's plan
    /// (<see cref="RobloxInstanceStopper.StopWindowless"/>); see the per-install overload.
    /// </summary>
    public static TrayHandoffPlan PlanWindowlessClear(IReadOnlyList<RobloxProcessInfo> players, Func<TrayRecord> record)
    {
        ArgumentNullException.ThrowIfNull(players);
        ArgumentNullException.ThrowIfNull(record);
        return PlanWindowlessCore(players, _ => SingleInstall, _ => record());
    }

    /// <summary>
    /// Pure. Which windowless clients the startup clean-up may end. It ends more than
    /// <see cref="Plan(IReadOnlyList{RobloxProcessInfo}, Func{int, bool}, TimeSpan?, DateTimeOffset, Func{string, TrayRecord}, string?)"/>
    /// does (any windowless client, not only an idle tray client), so with another client running it
    /// ends one only when its install's record can be read and does not name it.
    ///
    /// <para>Seen 2026-12-06: a Store update restarted RoRoRo with four games open, the clean-up ended
    /// the one windowless client, and it was the client the record named. Every launch was then set to
    /// crash until the games closed (#309).</para>
    ///
    /// <para>With no windowed client at all, every windowless client goes and no record is read: the
    /// section dies with its last holder. That is the ordinary start after a normal session.</para>
    /// </summary>
    public static TrayHandoffPlan PlanWindowlessClear(IReadOnlyList<RobloxProcessInfo> players, Func<string, TrayRecord> recordFor)
    {
        ArgumentNullException.ThrowIfNull(players);
        ArgumentNullException.ThrowIfNull(recordFor);
        return PlanWindowlessCore(players, p => InstallOf(p), recordFor);
    }

    private static TrayHandoffPlan PlanWindowlessCore(
        IReadOnlyList<RobloxProcessInfo> players,
        Func<RobloxProcessInfo, string?> installOf,
        Func<string, TrayRecord> recordFor)
    {
        // The safety-critical filter, unchanged: only an explicit HasWindow == false is ever a candidate.
        var windowless = players.Where(p => !p.HasWindow).ToList();
        if (windowless.Count == 0)
        {
            return TrayHandoffPlan.Nothing;
        }

        if (windowless.Count == players.Count)
        {
            return new TrayHandoffPlan(windowless.Select(p => p.Pid).ToList(), [], null);
        }

        // From here a windowed client is running. A client of unknown install may hold any record, and
        // a windowless one of unknown install is kept below, so either kind counts as another holder.
        var unknownInstall = players.Any(p => installOf(p) is null);
        var installsWithAWindow = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in players)
        {
            if (p.HasWindow && installOf(p) is { } install)
            {
                installsWithAWindow.Add(install);
            }
        }

        var records = new Dictionary<string, TrayRecord>(StringComparer.OrdinalIgnoreCase);
        var stop = new List<int>();
        var kept = new List<int>();
        foreach (var p in windowless)
        {
            if (installOf(p) is not { } install)
            {
                // No command line: no way to tell which record could name it.
                kept.Add(p.Pid);
                continue;
            }

            if (!unknownInstall && !installsWithAWindow.Contains(install))
            {
                // Every holder of this install's record is windowless and readable, so all of them go.
                stop.Add(p.Pid);
                continue;
            }

            if (!records.TryGetValue(install, out var record))
            {
                try { record = recordFor(install); }
                catch { record = TrayRecord.Unreadable; }
                records[install] = record;
            }

            switch (record.Kind)
            {
                case TrayRecordKind.Absent:
                    stop.Add(p.Pid);
                    break;
                case TrayRecordKind.Named when record.Pid != p.Pid:
                    stop.Add(p.Pid);
                    break;
                default:
                    kept.Add(p.Pid);
                    break;
            }
        }

        return new TrayHandoffPlan(stop, kept, null);
    }

    /// <summary>The executable path from a RobloxPlayerBeta command line (quoted or bare first token).</summary>
    public static string? ExePathFromCommandLine(string? commandLine)
    {
        if (string.IsNullOrWhiteSpace(commandLine)) return null;
        var s = commandLine.TrimStart();
        if (s[0] == '"')
        {
            var end = s.IndexOf('"', 1);
            return end > 1 ? s[1..end] : null;
        }

        var space = s.IndexOf(' ');
        return space < 0 ? s : s[..space];
    }

    /// <summary>The record's section name for one Roblox install: <c>Local\</c> plus the exe path with every <c>\</c> and <c>/</c> as <c>_</c>, plus <c>.shm</c>.</summary>
    public static string SectionName(string exePath) =>
        "Local\\" + exePath.Replace('\\', '_').Replace('/', '_') + ".shm";

    /// <summary>One install's record, read-only. Never throws: a failure is unreadable.</summary>
    public static TrayRecord ReadInstallRecord(string exePath)
    {
        try
        {
            return ReadSection(SectionName(exePath));
        }
        catch
        {
            return TrayRecord.Unreadable;
        }
    }

    private const string HandlerCommandSubKey = @"Software\Classes\roblox-player\shell\open\command";

    /// <summary>
    /// The exe the <c>roblox-player</c> handler runs: the per-user registration first, then the merged
    /// view. Read-only; null when unreadable. During an update Roblox's installer re-points it, in either
    /// direction (measured 2026-11-30: 0.749 at 18:22, back to 0.748 at 20:03).
    /// </summary>
    public static string? ReadLaunchInstall()
    {
        try
        {
            using var user = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(HandlerCommandSubKey);
            if (ExePathFromCommandLine(user?.GetValue(null) as string) is { } fromUser) return fromUser.Trim();
            using var merged = Microsoft.Win32.Registry.ClassesRoot.OpenSubKey(@"roblox-player\shell\open\command");
            return ExePathFromCommandLine(merged?.GetValue(null) as string)?.Trim();
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Reads the record for the install the running clients come from. Read-only. One install path among
    /// the players is required; two different installs (mid-update) read as unreadable. The single-record
    /// read; the stopper reads each install with <see cref="ReadInstallRecord"/>.
    /// </summary>
    public static TrayRecord ReadRecord(IReadOnlyList<RobloxProcessInfo> players)
    {
        try
        {
            var paths = players
                .Select(p => ExePathFromCommandLine(p.CommandLine))
                .Where(p => p is not null)
                .Select(p => p!)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (paths.Count == 0) return players.Count == 0 ? TrayRecord.Absent : TrayRecord.Unreadable;
            if (paths.Count > 1) return TrayRecord.Unreadable;
            return ReadSection(SectionName(paths[0]));
        }
        catch
        {
            return TrayRecord.Unreadable;
        }
    }

    private const uint FileMapRead = 0x0004;
    private const int ErrorFileNotFound = 2;

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr OpenFileMapping(uint access, bool inherit, string name);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr MapViewOfFile(IntPtr mapping, uint access, uint offsetHigh, uint offsetLow, UIntPtr bytes);

    [DllImport("kernel32.dll")]
    private static extern bool UnmapViewOfFile(IntPtr view);

    [DllImport("kernel32.dll")]
    private static extern bool CloseHandle(IntPtr handle);

    [DllImport("user32.dll")]
    private static extern bool IsWindow(IntPtr window);

    /// <summary>Byte offset of the tray window handle in the record (int32). Measured on 0.748 and 0.749.</summary>
    public const int RecordWindowOffset = 0;

    private static TrayRecord ReadSection(string name)
    {
        var mapping = OpenFileMapping(FileMapRead, false, name);
        if (mapping == IntPtr.Zero)
        {
            return Marshal.GetLastWin32Error() == ErrorFileNotFound ? TrayRecord.Absent : TrayRecord.Unreadable;
        }

        try
        {
            var view = MapViewOfFile(mapping, FileMapRead, 0, 0, new UIntPtr((uint)(RecordPidOffset + 4)));
            if (view == IntPtr.Zero) return TrayRecord.Unreadable;
            try
            {
                var window = Marshal.ReadInt32(view, RecordWindowOffset);
                var windowGone = window != 0 && !IsWindow(new IntPtr(window));
                return TrayRecord.Named(Marshal.ReadInt32(view, RecordPidOffset), windowGone);
            }
            finally
            {
                UnmapViewOfFile(view);
            }
        }
        finally
        {
            CloseHandle(mapping);
        }
    }
}
