using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace ROROROblox.Core.Diagnostics;

/// <summary>What <see cref="ClientLogWatch"/> noted when it saw a refusal it has no sample of.</summary>
/// <param name="LogPath">The Roblox client log the line is in.</param>
/// <param name="RefusedLine">The refused line, exactly as read.</param>
/// <param name="Shape">The join path, e.g. "join-game-instance"; used in the file name.</param>
/// <param name="DetectedAtUtc">When the watch read the line.</param>
public sealed record ClientLogExcerptRequest(string LogPath, string RefusedLine, string Shape, DateTimeOffset DetectedAtUtc);

/// <summary>Keeps a short excerpt of a Roblox client log (1.46). See <see cref="ClientLogExcerpts"/>.</summary>
public interface IClientLogExcerpts
{
    /// <summary>Cuts, scrubs and writes the excerpt. Never throws; a failure keeps nothing.</summary>
    void Keep(ClientLogExcerptRequest request);
}

/// <summary>
/// The excerpt of an unsampled join refusal, kept before Roblox deletes its log (about three days).
/// The owner's ruling, 2026-12-18: the refused line and <see cref="LinesEachSide"/> lines either side,
/// cookie and ticket shapes scrubbed, at most <see cref="MaxFiles"/> files, none older than
/// <see cref="KeptFor"/>, local only. Design: <c>docs/superpowers/specs/2026-12-18-client-log-excerpts-design.md</c>.
/// <para>
/// The Roblox log is opened read-only, shared for read, write and delete, as the follower opens it, and
/// is never changed. The excerpt names it by file name only: its full path holds the Windows user name.
/// </para>
/// </summary>
public sealed class ClientLogExcerpts : IClientLogExcerpts
{
    public const int LinesEachSide = 20;
    public const int MaxFiles = 10;
    public static readonly TimeSpan KeptFor = TimeSpan.FromDays(30);

    /// <summary>Where excerpts go, read on every use (the AppDataRoot rule).</summary>
    public static string DefaultFolder => AppDataRoot.Combine("client-log-samples");

    private const string Removed = "[removed]";

    // The cookie shape, built from pieces so the secret scan does not read this file as a cookie.
    private static readonly Regex CookieShape =
        new(Regex.Escape("_|") + "WARNING" + @"[^\s""',;]*", RegexOptions.Compiled);

    private static readonly Regex CookieValue =
        new(@"(\.ROBLOSECURITY\s*[=:]\s*""?)[^\s;,""']+", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex TicketValue =
        new(@"((?:RBX-Authentication-Ticket|authenticationTicket|authticket|ticket)""?\s*[=:]\s*""?)[^\s&;,""']+",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private readonly Func<string> _folder;
    private readonly Func<DateTimeOffset> _now;
    private readonly ILogger _log;

    public ClientLogExcerpts(Func<string>? folder = null, ILogger? log = null, Func<DateTimeOffset>? now = null)
    {
        _folder = folder ?? (() => DefaultFolder);
        _now = now ?? (() => DateTimeOffset.UtcNow);
        _log = log ?? NullLogger.Instance;
    }

    public void Keep(ClientLogExcerptRequest request)
    {
        try
        {
            var lines = ReadShared(request.LogPath);
            var at = Array.LastIndexOf(lines, request.RefusedLine);
            if (at < 0)
            {
                _log.LogDebug("The refused line was not found again in its Roblox client log; no excerpt kept.");
                return;
            }

            var from = Math.Max(0, at - LinesEachSide);
            var to = Math.Min(lines.Length - 1, at + LinesEachSide);
            var text = new StringBuilder()
                .AppendLine("RoRoRo client log excerpt. Kept on this PC only; nothing sends it anywhere.")
                .AppendLine($"Shape: {request.Shape}")
                .AppendLine($"Log file: {Path.GetFileName(request.LogPath)}")
                .AppendLine($"Read at: {request.DetectedAtUtc:O}")
                .AppendLine($"Lines {from + 1} to {to + 1}; the refused line is line {at + 1}. Cookie and ticket values are {Removed}.")
                .AppendLine();
            for (var i = from; i <= to; i++)
            {
                text.AppendLine(Scrub(lines[i]));
            }

            var folder = _folder();
            Directory.CreateDirectory(folder);
            var name = $"{request.DetectedAtUtc.UtcDateTime:yyyyMMdd-HHmmss}-{SafeName(request.Shape)}.txt";
            var path = Path.Combine(folder, name);
            var temp = path + ".tmp";
            File.WriteAllText(temp, text.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            AtomicFile.Move(temp, path);
            Prune(folder, _now());
            _log.LogInformation("Kept an excerpt of a Roblox client log for {Shape}: {File}.", request.Shape, name);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            _log.LogDebug(ex, "No client log excerpt kept ({ExceptionType}).", ex.GetType().Name);
        }
    }

    /// <summary>Cookie shapes, <c>.ROBLOSECURITY</c> values and authentication-ticket values become [removed].</summary>
    internal static string Scrub(string line)
    {
        var result = CookieShape.Replace(line, Removed);
        result = CookieValue.Replace(result, "$1" + Removed);
        return TicketValue.Replace(result, "$1" + Removed);
    }

    /// <summary>Deletes excerpts older than <see cref="KeptFor"/>, then the oldest past <see cref="MaxFiles"/>.</summary>
    internal static void Prune(string folder, DateTimeOffset now)
    {
        var files = new DirectoryInfo(folder).GetFiles("*.txt")
            .OrderByDescending(f => f.LastWriteTimeUtc)
            .ToList();
        for (var i = 0; i < files.Count; i++)
        {
            if (i >= MaxFiles || now.UtcDateTime - files[i].LastWriteTimeUtc > KeptFor)
            {
                try { files[i].Delete(); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
        }
    }

    private static string[] ReadShared(string path)
    {
        // Split the way ClientLogFollower splits, so the refused line's text matches exactly.
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        var lines = Encoding.UTF8.GetString(buffer.ToArray()).Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            lines[i] = lines[i].TrimEnd('\r');
        }

        return lines;
    }

    private static string SafeName(string shape)
    {
        var clean = Regex.Replace(shape ?? "", "[^A-Za-z0-9-]+", "-").Trim('-');
        return clean.Length == 0 ? "unknown" : clean.Length > 40 ? clean[..40] : clean;
    }
}
