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
public readonly record struct TrayRecord(TrayRecordKind Kind, int Pid = 0)
{
    public static TrayRecord Absent { get; } = new(TrayRecordKind.Absent);

    public static TrayRecord Unreadable { get; } = new(TrayRecordKind.Unreadable);

    public static TrayRecord Named(int pid) => new(TrayRecordKind.Named, pid);
}

/// <summary>What to do with idle tray clients before a launch or on a sweep.</summary>
/// <param name="Stop">Idle tray clients that are safe to end.</param>
/// <param name="Kept">Idle tray clients deliberately left alive because ending them would poison Roblox's record.</param>
/// <param name="HandoffPid">The tray client Roblox will hand the next launch to, when RoRoRo can tell for certain; else null.</param>
public sealed record TrayHandoffPlan(IReadOnlyList<int> Stop, IReadOnlyList<int> Kept, int? HandoffPid)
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
    /// Pure. <paramref name="players"/> is every running RobloxPlayerBeta; <paramref name="minAge"/> is the
    /// sweeper's age floor (null for the pre-launch clear).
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

        var idle = players.Where(p => TrayClient.IsIdleTrayClient(p, isTracked, minAge, now)).Select(p => p.Pid).ToList();
        var idleSet = idle.ToHashSet();
        var othersRemain = players.Any(p => !idleSet.Contains(p.Pid));

        // The handoff target ignores the age floor: a one-second-old tray client takes a launch too.
        int? handoff = null;
        if (othersRemain && record.Kind == TrayRecordKind.Named && record.Pid > 0)
        {
            var recorded = players.FirstOrDefault(p => p.Pid == record.Pid);
            if (recorded.Pid == record.Pid && TrayClient.IsIdleTrayClient(recorded, isTracked))
            {
                handoff = record.Pid;
            }
        }

        if (idle.Count == 0)
        {
            return new TrayHandoffPlan([], [], handoff);
        }

        if (!othersRemain)
        {
            // Nothing else holds the section: ending them all takes the record with them.
            return new TrayHandoffPlan(idle, [], null);
        }

        switch (record.Kind)
        {
            case TrayRecordKind.Absent:
                return new TrayHandoffPlan(idle, [], null);
            case TrayRecordKind.Named:
                var stop = idle.Where(pid => pid != record.Pid).ToList();
                var kept = idle.Where(pid => pid == record.Pid).ToList();
                return new TrayHandoffPlan(stop, kept, handoff);
            default:
                return new TrayHandoffPlan([], idle, null);
        }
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

    /// <summary>
    /// Reads the record for the install the running clients come from. Read-only. One install path among
    /// the players is required; two different installs (mid-update) read as unreadable.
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
                return TrayRecord.Named(Marshal.ReadInt32(view, RecordPidOffset));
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
