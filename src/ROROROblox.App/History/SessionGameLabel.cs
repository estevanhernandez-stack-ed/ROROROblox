using System.Globalization;
using System.Resources;
using ROROROblox.App.Localization;
using ROROROblox.Core;

namespace ROROROblox.App.History;

/// <summary>
/// The game a history row shows, where "a follow launch that has not named its game yet" is worded
/// in the language being shown rather than stored as text.
/// <para>
/// WHAT WAS THERE. From v1.36 a follow launch wrote <c>Loc.Get("Shell_History_FollowingAFriend")</c>
/// into the row's <see cref="LaunchSession.GameName"/>. That is UI text written to disk: it stays in
/// the language active at launch for as long as the row lives. Seen 2026-12-06 on the live Turkish
/// History frame, where every older follow row still read "Following a friend". The same text also
/// travelled on to the stats store as a game name whenever presence gave a place without a name.
/// </para>
/// <para>
/// NOW. The launch writes no name and sets <see cref="LaunchSession.IsFollow"/>. This type words it
/// at display time, so a live language switch followed by a reload re-words it too.
/// </para>
/// <para>
/// ROWS ALREADY ON DISK carry the text and no flag. They are recognised by exact match against the
/// label in every language that ships: the nine catalogs, read once. No translation of this key has
/// changed since it was added (checked against git history 2026-12-06); a translation that is
/// reworded later needs its old wording added to <see cref="StoredLabels"/>, or rows written under
/// the old wording fall back to showing that old text. The cost of the match: a real game named
/// exactly "Following a friend" (or its translation) would be shown translated.
/// </para>
/// <para>
/// A build older than the flag that rewrites the file drops it (unknown JSON members are not kept),
/// so a row written by this build and then rewritten by an older one reads "(unknown game)" there
/// and here. Only a downgrade does that.
/// </para>
/// </summary>
public static class SessionGameLabel
{
    private const string FollowKey = "Shell_History_FollowingAFriend";

    private static readonly Lazy<HashSet<string>> StoredLabels = new(ReadStoredLabels);

    /// <summary>
    /// The name to show for <paramref name="row"/>'s game: null when the row has none (the caller
    /// supplies its own "(unknown game)"), the follow label in the current language for a follow
    /// row that has not learned its game, otherwise the stored name.
    /// </summary>
    public static string? For(LaunchSession row)
    {
        ArgumentNullException.ThrowIfNull(row);

        if (string.IsNullOrWhiteSpace(row.GameName))
        {
            return row.IsFollow ? Loc.Get(FollowKey) : null;
        }

        return StoredLabels.Value.Contains(row.GameName) ? Loc.Get(FollowKey) : row.GameName;
    }

    private static HashSet<string> ReadStoredLabels()
    {
        // Its own ResourceManager and an explicit culture per read: this must not depend on, or
        // disturb, the culture the UI happens to be showing.
        var catalog = new ResourceManager("ROROROblox.App.Properties.Strings", typeof(SessionGameLabel).Assembly);
        var labels = new HashSet<string>(StringComparer.Ordinal);
        foreach (var candidate in UiCulture.Candidates)
        {
            try
            {
                var culture = candidate.CultureName.Length == 0
                    ? CultureInfo.InvariantCulture
                    : CultureInfo.GetCultureInfo(candidate.CultureName);
                if (catalog.GetString(FollowKey, culture) is { Length: > 0 } label)
                {
                    labels.Add(label);
                }
            }
            catch (Exception ex) when (ex is CultureNotFoundException or MissingManifestResourceException)
            {
                // A catalog that is not there contributes nothing; the others still match.
            }
        }

        return labels;
    }
}
