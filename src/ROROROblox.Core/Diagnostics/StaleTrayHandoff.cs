namespace ROROROblox.Core.Diagnostics;

/// <summary>
/// Recognises issue #309: a new Roblox client that dies at start because Roblox's single-instance
/// guard hands the launch to a tray instance that no longer exists.
///
/// <para>Roblox records its tray instance in a named section shared by every running client
/// (<c>Local\&lt;exe path&gt;.shm</c>: a window handle, the tray pid, and the warm-start value its log
/// prints) and the handoff window in <c>Local\RBXMAINWND-…</c>. Any live client keeps both open, so a
/// tray process that died without cleaning up (measured: one ended by the idle sweeper, 2026-11-29)
/// leaves a record every later client trusts. The new client logs "WebPlay NoReload with Tray only",
/// sends <c>RobloxWebPlayLaunch</c> to a dead window, gets error 1400 and fast-fails
/// (<c>0xC0000409</c>) about three seconds after it started. Closing every Roblox client destroys the
/// sections, which is the only known cure.</para>
///
/// <para>Writing into those sections was tried on 2026-11-30 and does not repair a poisoned session
/// (a second layer of state remains), so RoRoRo only recognises the crash and tells the user. The
/// match is two-part and fails closed: the exit must look like a start-up fast-fail, and the client's
/// own log must name the guard. Anything unreadable is "not this".</para>
/// </summary>
public static class StaleTrayHandoff
{
    /// <summary><c>STATUS_STACK_BUFFER_OVERRUN</c>, the fast-fail code the guard's unhandled exception ends in.</summary>
    public const int FastFailExitCode = unchecked((int)0xC0000409);

    /// <summary>Measured crashes ended 3.0 to 4.5 s after start; ten seconds leaves room on a slow disk.</summary>
    public static readonly TimeSpan MaxUptime = TimeSpan.FromSeconds(10);

    /// <summary>Slack either side of the process's life when matching a log file's creation time.</summary>
    public static readonly TimeSpan LogTimeSlack = TimeSpan.FromSeconds(5);

    /// <summary>The crash logs are about 1.5 KB; the cap only bounds a pathological file.</summary>
    public const int MaxLogBytes = 64 * 1024;

    /// <summary>The exit half: the start-up fast-fail. An unknown code or uptime is not a match.</summary>
    public static bool IsCandidateExit(int? exitCode, TimeSpan? uptime) =>
        exitCode == FastFailExitCode && uptime is { } up && up >= TimeSpan.Zero && up <= MaxUptime;

    /// <summary>The log half: Roblox's own crash line names the single-instance guard.</summary>
    public static bool LogShowsStaleHandoff(string? logText) =>
        !string.IsNullOrEmpty(logText)
        && logText.Contains("RBXCRASH", StringComparison.Ordinal)
        && logText.Contains("SingleInstanceGuard.cpp", StringComparison.Ordinal);

    /// <summary>Roblox's client log folder. A Roblox-folder site, so it does not go through <c>AppDataRoot</c>.</summary>
    public static string DefaultLogDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Roblox", "logs");

    /// <summary>
    /// True when a Player log created during the process's life shows the guard crash. The window is
    /// [exit - uptime - slack, exit + slack] on the file's creation time; files are read shared and capped.
    /// Never throws: a missing folder, a locked file or a bad read is false.
    /// </summary>
    public static bool AnyLogShowsStaleHandoff(string logDirectory, DateTimeOffset exitedAtUtc, TimeSpan uptime)
    {
        try
        {
            if (!Directory.Exists(logDirectory))
            {
                return false;
            }

            var from = exitedAtUtc.UtcDateTime - uptime - LogTimeSlack;
            var to = exitedAtUtc.UtcDateTime + LogTimeSlack;
            foreach (var path in Directory.EnumerateFiles(logDirectory, "*_Player_*.log"))
            {
                DateTime created;
                try { created = File.GetCreationTimeUtc(path); }
                catch { continue; }
                if (created < from || created > to)
                {
                    continue;
                }

                if (LogShowsStaleHandoff(ReadCapped(path)))
                {
                    return true;
                }
            }
        }
        catch
        {
            // Fail closed: an enumeration failure is "not this crash".
        }
        return false;
    }

    private static string? ReadCapped(string path)
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var length = (int)Math.Min(stream.Length, MaxLogBytes);
            var buffer = new byte[length];
            var read = 0;
            while (read < length)
            {
                var n = stream.Read(buffer, read, length - read);
                if (n == 0) break;
                read += n;
            }
            return System.Text.Encoding.UTF8.GetString(buffer, 0, read);
        }
        catch
        {
            return null;
        }
    }
}
