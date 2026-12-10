namespace ROROROblox.Core.Diagnostics;

/// <summary>
/// Recognises Roblox's refused sign-in: the launched client asks <c>auth.roblox.com</c> to redeem its
/// authentication ticket and is answered 403, so its own log says so a fraction of a second into its life,
/// and the client shows "Error Code: 403" and quits (measured 2026-12-07 and 2026-12-09, five refused
/// launches). A launch that signs in logs no redeem line at all.
///
/// <para>The match is one line holding both the redeem URL and <c>status:403</c>. The body size is never
/// matched on: it is 53 bytes in every measured case, and it is parsed only for the record. Other 403s in a
/// client log are not this (<c>user-channel</c>, <c>platform-chat-api</c>, and Roblox's human check on
/// <c>join-game</c> and <c>play-with-user</c>). Anything unreadable is "not this".</para>
/// </summary>
public static class RefusedSignIn
{
    /// <summary>The measured refused log is 11 to 16 KB whole; the cap only bounds a pathological file.</summary>
    public const int MaxLogBytes = 64 * 1024;

    private const string RedeemPath = "authentication-ticket/redeem";
    private const string Refusal = "status:403";
    private const string BodySizeKey = "bodySize:";

    /// <summary>True when a single line of the log holds both the redeem URL and a 403 status.</summary>
    public static bool LogShowsRefusedRedeem(string? logText) => FindRefusedLine(logText) is not null;

    /// <summary>The body size Roblox logged on the refused line, or null when there is no such line or no size.</summary>
    public static int? RefusedBodySize(string? logText)
    {
        var line = FindRefusedLine(logText);
        if (line is null)
        {
            return null;
        }

        var at = line.IndexOf(BodySizeKey, StringComparison.Ordinal);
        if (at < 0)
        {
            return null;
        }

        var start = at + BodySizeKey.Length;
        var end = start;
        while (end < line.Length && char.IsAsciiDigit(line[end]))
        {
            end++;
        }

        return end > start && int.TryParse(line.AsSpan(start, end - start), out var size) ? size : null;
    }

    /// <summary>
    /// True when a Player log created in [<paramref name="fromUtc"/>, <paramref name="toUtc"/>] shows the
    /// refusal. Files are read shared and capped. Never throws: a missing folder, a locked file or a bad
    /// read is false.
    /// </summary>
    public static bool AnyLogShowsRefusedRedeem(string logDirectory, DateTimeOffset fromUtc, DateTimeOffset toUtc) =>
        FindRefusedBodySize(logDirectory, fromUtc, toUtc, out _);

    /// <summary>As <see cref="AnyLogShowsRefusedRedeem"/>, and the body size of the refused line when it carried one.</summary>
    public static bool FindRefusedBodySize(string logDirectory, DateTimeOffset fromUtc, DateTimeOffset toUtc, out int? bodySize)
    {
        bodySize = null;
        try
        {
            if (!Directory.Exists(logDirectory))
            {
                return false;
            }

            var from = fromUtc.UtcDateTime;
            var to = toUtc.UtcDateTime;
            foreach (var path in Directory.EnumerateFiles(logDirectory, "*_Player_*.log"))
            {
                DateTime created;
                try { created = File.GetCreationTimeUtc(path); }
                catch { continue; }
                if (created < from || created > to)
                {
                    continue;
                }

                var text = ReadCapped(path);
                if (LogShowsRefusedRedeem(text))
                {
                    bodySize = RefusedBodySize(text);
                    return true;
                }
            }
        }
        catch
        {
            // Fail closed: an enumeration failure is "not this".
        }

        return false;
    }

    private static string? FindRefusedLine(string? logText)
    {
        if (string.IsNullOrEmpty(logText))
        {
            return null;
        }

        foreach (var line in logText.Split('\n'))
        {
            if (line.Contains(RedeemPath, StringComparison.Ordinal) && line.Contains(Refusal, StringComparison.Ordinal))
            {
                return line;
            }
        }

        return null;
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
