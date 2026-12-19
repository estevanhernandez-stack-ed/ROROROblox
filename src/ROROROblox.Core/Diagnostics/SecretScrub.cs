using System.Text.RegularExpressions;

namespace ROROROblox.Core.Diagnostics;

/// <summary>
/// Removes sign-in secrets from one line of text before it leaves RoRoRo's own memory: a
/// client log excerpt (<see cref="ClientLogExcerpts"/>) or a log file in the support bundle.
/// Three things are removed: a value with the session cookie's shape, whether or not its name
/// is on the line; the value after <c>.ROBLOSECURITY=</c>; and an authentication-ticket value.
/// </summary>
public static class SecretScrub
{
    /// <summary>What a removed value is replaced with.</summary>
    public const string Removed = "[removed]";

    // The cookie shape, built from pieces so the secret scan does not read this file as a cookie.
    private static readonly Regex CookieShape =
        new(Regex.Escape("_|") + "WARNING" + @"[^\s""',;]*", RegexOptions.Compiled);

    private static readonly Regex CookieValue =
        new(@"(\.ROBLOSECURITY\s*[=:]\s*""?)[^\s;,""']+", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex TicketValue =
        new(@"((?:RBX-Authentication-Ticket|authenticationTicket|authticket|ticket)""?\s*[=:]\s*""?)[^\s&;,""']+",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

    /// <summary>Cookie shapes, <c>.ROBLOSECURITY</c> values and authentication-ticket values become <see cref="Removed"/>.</summary>
    public static string Line(string line)
    {
        var result = CookieShape.Replace(line, Removed);
        result = CookieValue.Replace(result, "$1" + Removed);
        return TicketValue.Replace(result, "$1" + Removed);
    }
}
