using System.Globalization;
using System.Text.RegularExpressions;

namespace ROROROblox.Core.Diagnostics;

/// <summary>What one line of Roblox's client log says, for the lines RoRoRo has a known answer for.</summary>
public enum ClientLogSignalKind
{
    /// <summary>Roblox answered a join request 403.</summary>
    JoinRefused,

    /// <summary>The human-check page reported a stage (loaded, parsed, initialized, displayed).</summary>
    CheckStage,

    /// <summary>The client joined a game server; the line carries the signed-in user id.</summary>
    Joined,

    /// <summary>Roblox disconnected the client and gave a code.</summary>
    Dropped,

    /// <summary>The client lost its connection to the game server.</summary>
    ConnectionLost,
}

/// <summary>Which join request Roblox refused.</summary>
public enum JoinRequestKind
{
    /// <summary><c>/v1/join-game</c>: a launch into a place, or a teleport inside a session.</summary>
    JoinGame,

    /// <summary><c>/v1/play-with-user</c>: a Follow.</summary>
    PlayWithUser,

    /// <summary>
    /// <c>/v1/join-private-game</c>: a launch into a private server. One case on record (2026-12-15, read from
    /// RoRoRo's own log; the client log was gone), so <see cref="LandingFold"/> counts it only when it carries
    /// <c>challengedByGcs</c> or a check page is drawn after it.
    /// </summary>
    PrivateServer,
}

/// <summary>How far the human-check page got. Only <see cref="Displayed"/> means the check was drawn.</summary>
public enum CheckStage
{
    PageLoaded,
    Parsed,
    Initialized,
    Displayed,
}

/// <summary>One recognised line. <see cref="AtUtc"/> is the line's own timestamp, never the time it was read.</summary>
public sealed record ClientLogSignal(ClientLogSignalKind Kind, DateTimeOffset AtUtc)
{
    /// <summary>On a refused join: which request.</summary>
    public JoinRequestKind? Request { get; init; }

    /// <summary>On a refused join: the <c>HttpResponse(#N</c> number. Roblox reports one refused request more than once under it.</summary>
    public int? RequestNumber { get; init; }

    /// <summary>On a refused join: the line carried <c>challengedByGcs</c>. Recorded, never required.</summary>
    public bool Challenged { get; init; }

    /// <summary>On a check stage: which one.</summary>
    public CheckStage? Stage { get; init; }

    /// <summary>On a join: the <c>userid:</c> on the join timing line, the only line that names the client's own account.</summary>
    public long? UserId { get; init; }

    /// <summary>On a drop: Roblox's code, as written. No meaning is attached to it here.</summary>
    public int? Code { get; init; }
}

/// <summary>
/// Turns one line of Roblox's client log into a signal, or nothing. Static and pure.
///
/// <para>Every row here held against launches with a known outcome on 2026-12-08 to 12-10 (client 0.750);
/// the table, the false friends and the limits are in
/// <c>docs/cart-runs/2026-12-10-say-why-not-landed/known-answers.md</c>. A line that looks like an answer and
/// is not produces nothing: a bare <c>Client:Disconnect</c> (every teleport writes it),
/// <c>Sending disconnect with reason</c>, the session-history letters, a 4xx on any other path (403s on
/// <c>user-channel</c>, <c>platform-chat-api</c>, <c>stream-notifications</c> and the rest are ordinary), and
/// the refused sign-in, which <see cref="RefusedSignIn"/> owns.</para>
///
/// <para>The match is on the host, the path and the status number. Never on spacing, the reason phrase or
/// the body size: refused joins are written <c>status:403  bodySize</c> and other 403s
/// <c>status:403 Forbidden</c>, and that difference is not a rule.</para>
/// </summary>
public static partial class ClientLogSignals
{
    private const string HttpError = "HttpTraceError";
    private const string StatusKey = "status:";
    private const string JoinHost = "://gamejoin.roblox.com/v1/";
    private const string JoinGamePath = "join-game";
    private const string PlayWithUserPath = "play-with-user";
    private const string PrivateServerPath = "join-private-game";
    private const string ChallengedMark = "challengedByGcs";
    private const string RequestKey = "HttpResponse(#";
    private const string FeatureKey = "\"feature\"";
    private const string JoinTiming = "Report game_join_loadtime";
    private const string UserIdKey = "userid:";
    private const string DropKey = "Client:Disconnect setting replicator disconnect reason to";
    private const string DisconnectedKey = "Client has been disconnected with reason:";
    private const string LostConnection = "Lost connection";

    [GeneratedRegex("\"feature\"\\s*:\\s*\"challenge(PageLoaded|Parsed|Initialized|Displayed)\"", RegexOptions.CultureInvariant)]
    private static partial Regex CheckFeature();

    /// <summary>The signal on this line, or null. Never throws. A line with no readable timestamp is nothing.</summary>
    public static ClientLogSignal? Parse(string? line)
    {
        if (string.IsNullOrEmpty(line))
        {
            return null;
        }

        // Cheap tests first: almost every line of a client log is none of these.
        if (line.Contains(HttpError, StringComparison.Ordinal))
        {
            return ParseRefusedJoin(line);
        }

        if (line.Contains(FeatureKey, StringComparison.Ordinal))
        {
            return ParseCheckStage(line);
        }

        if (line.Contains(JoinTiming, StringComparison.Ordinal))
        {
            return TryParseTime(line, out var at)
                ? new ClientLogSignal(ClientLogSignalKind.Joined, at) { UserId = NumberAfter(line, UserIdKey) }
                : null;
        }

        var drop = line.IndexOf(DropKey, StringComparison.Ordinal);
        if (drop >= 0)
        {
            var code = NumberAt(line, drop + DropKey.Length);
            return code is >= 0 and <= int.MaxValue && TryParseTime(line, out var at)
                ? new ClientLogSignal(ClientLogSignalKind.Dropped, at) { Code = (int)code.Value }
                : null;
        }

        // Only the one reason text on record. Another reason after the same words (a kick, say) has no
        // sample, and "lost the connection" would be a wrong thing to tell someone about it.
        var lost = line.IndexOf(DisconnectedKey, StringComparison.Ordinal);
        if (lost >= 0 && line.IndexOf(LostConnection, lost, StringComparison.Ordinal) >= 0)
        {
            return TryParseTime(line, out var at) ? new ClientLogSignal(ClientLogSignalKind.ConnectionLost, at) : null;
        }

        return null;
    }

    /// <summary>
    /// The path of a 403 on a <c>gamejoin</c> request RoRoRo has no sample of (a server-instance join, say),
    /// or null. Not a signal: the caller writes it down so the next real one
    /// can be read against a known outcome.
    /// </summary>
    public static string? UnsampledRefusedJoinPath(string? line)
    {
        if (string.IsNullOrEmpty(line) || !line.Contains(HttpError, StringComparison.Ordinal) || StatusOf(line) != 403)
        {
            return null;
        }

        var path = JoinPath(line);
        return path is null or JoinGamePath or PlayWithUserPath or PrivateServerPath ? null : path;
    }

    /// <summary>The line's own timestamp: the text before its first comma, read as UTC.</summary>
    public static bool TryParseTime(string? line, out DateTimeOffset atUtc)
    {
        atUtc = default;
        if (string.IsNullOrEmpty(line))
        {
            return false;
        }

        var comma = line.IndexOf(',');
        if (comma is < 19 or > 40)
        {
            return false;
        }

        return DateTimeOffset.TryParse(
            line.AsSpan(0, comma),
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
            out atUtc);
    }

    private static ClientLogSignal? ParseRefusedJoin(string line)
    {
        if (StatusOf(line) != 403)
        {
            return null;
        }

        JoinRequestKind request;
        switch (JoinPath(line))
        {
            case JoinGamePath: request = JoinRequestKind.JoinGame; break;
            case PlayWithUserPath: request = JoinRequestKind.PlayWithUser; break;
            case PrivateServerPath: request = JoinRequestKind.PrivateServer; break;
            default: return null;
        }

        if (!TryParseTime(line, out var at))
        {
            return null;
        }

        var number = NumberAfter(line, RequestKey);
        return new ClientLogSignal(ClientLogSignalKind.JoinRefused, at)
        {
            Request = request,
            RequestNumber = number is >= 0 and <= int.MaxValue ? (int)number.Value : null,
            Challenged = line.Contains(ChallengedMark, StringComparison.Ordinal),
        };
    }

    private static ClientLogSignal? ParseCheckStage(string line)
    {
        var match = CheckFeature().Match(line);
        if (!match.Success || !TryParseTime(line, out var at))
        {
            return null;
        }

        var stage = match.Groups[1].Value switch
        {
            "PageLoaded" => CheckStage.PageLoaded,
            "Parsed" => CheckStage.Parsed,
            "Initialized" => CheckStage.Initialized,
            _ => CheckStage.Displayed,
        };
        return new ClientLogSignal(ClientLogSignalKind.CheckStage, at) { Stage = stage };
    }

    /// <summary>The status number after <c>status:</c>, whatever follows it.</summary>
    private static int? StatusOf(string line)
    {
        var number = NumberAfter(line, StatusKey);
        return number is >= 100 and <= 599 ? (int)number.Value : null;
    }

    /// <summary>The path segment after <c>gamejoin.roblox.com/v1/</c>, whole: <c>join-game-instance</c> is not <c>join-game</c>.</summary>
    private static string? JoinPath(string line)
    {
        var at = line.IndexOf(JoinHost, StringComparison.Ordinal);
        if (at < 0)
        {
            return null;
        }

        var start = at + JoinHost.Length;
        var end = start;
        while (end < line.Length && (char.IsAsciiLetterOrDigit(line[end]) || line[end] is '-' or '_' or '/'))
        {
            end++;
        }

        return end > start ? line[start..end].TrimEnd('/') : null;
    }

    private static long? NumberAfter(string line, string key)
    {
        var at = line.IndexOf(key, StringComparison.Ordinal);
        return at < 0 ? null : NumberAt(line, at + key.Length);
    }

    private static long? NumberAt(string line, int start)
    {
        while (start < line.Length && line[start] == ' ')
        {
            start++;
        }

        var end = start;
        while (end < line.Length && char.IsAsciiDigit(line[end]))
        {
            end++;
        }

        return end > start && end - start <= 18 && long.TryParse(line.AsSpan(start, end - start), NumberStyles.None, CultureInfo.InvariantCulture, out var value)
            ? value
            : null;
    }
}
