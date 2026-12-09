namespace ROROROblox.Core.Diagnostics;

/// <summary>
/// Roblox's stored sign-in, <c>%LOCALAPPDATA%\Roblox\LocalStorage\RobloxCookies.dat</c>, seen through file
/// METADATA only. RoRoRo never opens, reads or copies it: it is Roblox's credential store. The facts exist
/// so a log line can show which launch last wrote it before a refusal began.
/// </summary>
public static class StoredSignInFile
{
    /// <summary>What the file system says about the file. A missing or unreadable file is <c>Exists: false</c>.</summary>
    public sealed record Facts(bool Exists, long Length, DateTimeOffset? LastWriteUtc)
    {
        public static Facts Missing { get; } = new(false, 0, null);

        /// <summary>One log-ready phrase; never contains the file's contents.</summary>
        public override string ToString() =>
            Exists ? $"exists, {Length} bytes, last written {LastWriteUtc:O}" : "missing";
    }

    /// <summary>Set by the test host so no test reads Roblox's real folder. Null in production.</summary>
    internal static string? PathOverride { get; set; }

    /// <summary>A Roblox-folder site, so it does not go through <c>AppDataRoot</c>.</summary>
    public static string DefaultPath => PathOverride ?? Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Roblox", "LocalStorage", "RobloxCookies.dat");

    /// <summary>Reads size and last-write time from the directory entry. Never opens the file; never throws.</summary>
    public static Facts ReadFacts(string path)
    {
        try
        {
            var info = new FileInfo(path);
            return info.Exists
                ? new Facts(true, info.Length, new DateTimeOffset(info.LastWriteTimeUtc, TimeSpan.Zero))
                : Facts.Missing;
        }
        catch
        {
            return Facts.Missing;
        }
    }
}
