namespace ROROROblox.App.Plugins;

/// <summary>
/// The one lenient version parse for plugins. Splits on the first '-' and parses the numeric head, so
/// "1.4.3-beta" reads as "1.4.3", and normalises to a fixed 4-part shape so "1.0.0" and "1.0.0.0" for
/// the same release compare equal. An unparseable version is never newer than anything.
/// </summary>
internal static class PluginVersion
{
    internal static bool TryParse(string? input, out Version version)
    {
        version = null!;
        if (string.IsNullOrWhiteSpace(input))
        {
            return false;
        }

        var head = input;
        var dash = head.IndexOf('-');
        if (dash >= 0) head = head[..dash];
        if (!Version.TryParse(head, out var raw))
        {
            return false;
        }

        // Version.TryParse leaves omitted components at -1.
        version = new Version(raw.Major, raw.Minor, Math.Max(raw.Build, 0), Math.Max(raw.Revision, 0));
        return true;
    }

    /// <summary>True only when both versions parse and <paramref name="offered"/> is strictly higher.</summary>
    internal static bool IsNewer(string? offered, string? installed)
        => TryParse(offered, out var o) && TryParse(installed, out var i) && o > i;
}
