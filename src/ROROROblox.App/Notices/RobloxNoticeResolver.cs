using ROROROblox.App.Localization;
using ROROROblox.Core.Diagnostics;
using ROROROblox.Core.Feeds;

namespace ROROROblox.App.Notices;

/// <summary>Declaration order is the precedence: the first notice that is true is drawn, the rest wait behind "more".</summary>
internal enum RobloxNoticeKind { StaleHandoff, SignInRefused, HandoffRefused, Contested, Outage, KnownIssue, Update, Drift }

/// <summary>
/// Where Roblox's refused sign-in stands on the Roblox line (1.43.1). Every state but <see cref="None"/> draws as
/// <see cref="RobloxNoticeKind.SignInRefused"/>; <see cref="Reset"/> is Info and the rest are warnings. The reset button
/// shows for <see cref="Refused"/>, <see cref="ClientsStillRunning"/> and <see cref="FileBusy"/> only.
/// </summary>
internal enum SignInLineState
{
    None,
    /// <summary>Roblox answered 403 to the last launched client's sign-in.</summary>
    Refused,
    /// <summary>The reset is running (clients ending, file set aside, the account launching again).</summary>
    Resetting,
    /// <summary>The reset worked and the relaunch signed in. Info.</summary>
    Reset,
    /// <summary>The relaunch after a reset was refused again. No button, no further reset until a launch passes or the app restarts.</summary>
    StillRefused,
    /// <summary>A Roblox client was still running after the wait; nothing was reset.</summary>
    ClientsStillRunning,
    /// <summary>The saved sign-in file could not be renamed; nothing was reset.</summary>
    FileBusy,
}

/// <summary>A stale handoff, contested and an outage are warnings; a known issue, an update (ruled A1, 2026-11-26) and drift (2027-01-01) are plain statements.</summary>
public enum RobloxNoticeTone { Warning, Info }

/// <param name="ContestedText">Empty when the name is not contested.</param>
/// <param name="KnownIssueText">Empty when there is nothing to show or it was dismissed. Not blanked by a higher notice.</param>
/// <param name="DriftText">Roblox's version is outside what the compat feed names and no client here has joined a game on it. Empty otherwise.</param>
/// <param name="HoldBannerShowing"><c>MainViewModel.RobloxUpdating</c>: the hold banner already says the update is being installed.</param>
/// <param name="StaleHandoff">The last launch died at start on Roblox's stale tray handoff (#309); cleared by the next launch or when no client is left.</param>
/// <param name="StaleHandoffNames">The accounts whose clients hold the stale record, joined; empty when RoRoRo cannot name every one.</param>
/// <param name="SignIn">Roblox answered 403 to the last launched client's sign-in (the redeem of its ticket), on this PC and not about one account (1.43.1), and what became of the reset since; None is cleared by a launch whose log shows no refusal.</param>
/// <param name="SignInAccountName">The display name the <see cref="SignInLineState.Reset"/> sentence names.</param>
/// <param name="SignInResetAutomatic">The reset the <see cref="SignInLineState.Reset"/> sentence reports ran without a click, so the sentence says why.</param>
/// <param name="SignInOfferAutomatic">The <see cref="SignInLineState.Reset"/> sentence carries "Do this automatically next time" (a clicked reset worked and the setting is off).</param>
/// <param name="SignInOpenGames">How many Roblox windows are open besides the refused launch's own (windowed clients). The button names them only when its click will close them: see <paramref name="SignInGentleSpent"/>.</param>
/// <param name="SignInGentleSpent">The reset that leaves games open has run since the last launch that passed sign-in, and the refusal came back. The next reset closes every Roblox window, so the sentence says so and the button counts them.</param>
/// <param name="HandoffRefused">RoRoRo held the last launch because Roblox would have run it in a tray client that started before the launch's own identity stamp, and it could not be replaced (1.42.1, 1.42.2); cleared by the next launch.</param>
/// <param name="HandoffRefusedOwner">The account whose launch is already on its way into that tray client; empty otherwise. Until 2026-12-06 it also named the account whose game left the tray client, which does not say whose name it carries.</param>
internal sealed record RobloxLineInputs(
    string ContestedText,
    RobloxStatusReading Status,
    string KnownIssueText,
    string DriftText,
    RobloxUpdateState Update,
    bool HoldBannerShowing,
    bool HasMultipleAccounts,
    bool Compact,
    bool StaleHandoff = false,
    string StaleHandoffNames = "",
    SignInLineState SignIn = SignInLineState.None,
    bool HandoffRefused = false,
    string HandoffRefusedOwner = "",
    string SignInAccountName = "",
    int SignInOpenGames = 0,
    bool SignInResetAutomatic = false,
    bool SignInOfferAutomatic = false,
    bool SignInGentleSpent = false);

/// <param name="WithLink">The notice carries a link out: the status page for an outage, the release notes for a newer update.</param>
/// <param name="WithOptIn">The notice carries "Do this automatically next time" (1.43.1); <paramref name="OptInLabel"/> is its words.</param>
/// <param name="WithReset">The notice carries the reset button (1.43.1); <paramref name="ResetLabel"/> is its live words.</param>
/// <param name="WithAction">The notice carries the Update Roblox button (2027-01-01): an update notice with a newer Roblox out.</param>
internal sealed record RobloxNotice(RobloxNoticeKind Kind, string Text, RobloxNoticeTone Tone, bool WithLink, bool WithReset = false, string ResetLabel = "", bool WithOptIn = false, string OptInLabel = "", bool WithAction = false);

internal sealed record RobloxLineState(RobloxNotice? Top, IReadOnlyList<RobloxNotice> More)
{
    public static RobloxLineState Empty { get; } = new(null, []);
}

/// <summary>
/// Picks the one Roblox sentence the window draws. Pure apart from the string catalog: inputs in, state out.
/// Remote data chooses a sentence and never supplies one, so every word here comes from the catalog.
/// </summary>
internal static class RobloxNoticeResolver
{
    public static RobloxLineState Resolve(RobloxLineInputs inputs)
    {
        ArgumentNullException.ThrowIfNull(inputs);

        var notices = new List<RobloxNotice>(7);

        if (inputs.StaleHandoff)
        {
            // First: until every client is closed, no launch can work, so nothing below it matters as much.
            // Named when the record says exactly whose clients hold it (an update leaves the old install's
            // clients holding a dead record); otherwise the only cure known is closing every client.
            var text = inputs.StaleHandoffNames.Length > 0
                ? Loc.Format("RobloxLine_StaleHandoff_Named", inputs.StaleHandoffNames)
                : Loc.Get("RobloxLine_StaleHandoff");
            notices.Add(new(RobloxNoticeKind.StaleHandoff, text, RobloxNoticeTone.Warning, WithLink: false));
        }

        if (inputs.SignIn != SignInLineState.None)
        {
            // Second: every launch is refused until the stored sign-in is reset, whatever else is true.
            notices.Add(SignInNotice(inputs));
        }

        if (inputs.HandoffRefused)
        {
            // RoRoRo did not launch. Named when the tray client's owner is known: launching that account
            // uses the tray client up, which is the cure that keeps every other window open.
            var text = inputs.HandoffRefusedOwner.Length > 0
                ? Loc.Format("RobloxLine_HandoffRefused_Named", inputs.HandoffRefusedOwner)
                : Loc.Get("RobloxLine_HandoffRefused");
            notices.Add(new(RobloxNoticeKind.HandoffRefused, text, RobloxNoticeTone.Warning, WithLink: false));
        }

        if (inputs.ContestedText.Length > 0)
        {
            notices.Add(new(RobloxNoticeKind.Contested, inputs.ContestedText, RobloxNoticeTone.Warning, WithLink: false));
        }

        if (inputs.Status.Worst is { } worst)
        {
            notices.Add(new(RobloxNoticeKind.Outage, StatusText(inputs.Status, worst), RobloxNoticeTone.Warning, WithLink: true));
        }

        if (inputs.KnownIssueText.Length > 0)
        {
            notices.Add(new(RobloxNoticeKind.KnownIssue, inputs.KnownIssueText, RobloxNoticeTone.Info, WithLink: false));
        }

        if (inputs.Update.Kind == RobloxUpdateKind.Pending && !inputs.HoldBannerShowing)
        {
            // Compact has the least room, and the batch clause is the long half of the sentence.
            var key = inputs.HasMultipleAccounts && !inputs.Compact ? "RobloxLine_Update_Many" : "RobloxLine_Update_One";
            notices.Add(new(
                RobloxNoticeKind.Update,
                Loc.Get(key),
                RobloxNoticeTone.Info,
                WithLink: inputs.Update.Direction == RobloxUpdateDirection.Newer,
                WithAction: inputs.Update.Direction == RobloxUpdateDirection.Newer));
        }

        if (inputs.DriftText.Length > 0)
        {
            notices.Add(new(RobloxNoticeKind.Drift, inputs.DriftText, RobloxNoticeTone.Info, WithLink: false));
        }

        return notices.Count == 0
            ? RobloxLineState.Empty
            : new RobloxLineState(notices[0], notices.Skip(1).ToList());
    }

    private static RobloxNotice SignInNotice(RobloxLineInputs inputs)
    {
        var (text, tone) = inputs.SignIn switch
        {
            SignInLineState.Resetting => (Loc.Get("RobloxLine_SignInResetting"), RobloxNoticeTone.Warning),
            SignInLineState.Reset => (Loc.Format(inputs.SignInResetAutomatic ? "RobloxLine_SignInResetAuto" : "RobloxLine_SignInReset", inputs.SignInAccountName), RobloxNoticeTone.Info),
            SignInLineState.StillRefused => (Loc.Get("RobloxLine_SignInStillRefused"), RobloxNoticeTone.Warning),
            SignInLineState.ClientsStillRunning => (Loc.Get("RobloxLine_SignInClientsStillRunning"), RobloxNoticeTone.Warning),
            SignInLineState.FileBusy => (Loc.Get("RobloxLine_SignInFileBusy"), RobloxNoticeTone.Warning),
            _ => (Loc.Get(inputs.SignInGentleSpent ? "RobloxLine_SignInStillRefusedGamesOpen" : "RobloxLine_SignInRefused"), RobloxNoticeTone.Warning),
        };

        // The button names its cost (the click is the consent), so its words carry the live count of windows it closes.
        // Until the reset that leaves games open has been tried, a click closes none of them, and the words say nothing of closing.
        var withReset = inputs.SignIn is SignInLineState.Refused or SignInLineState.ClientsStillRunning or SignInLineState.FileBusy;
        var label = !withReset
            ? string.Empty
            : inputs.SignInGentleSpent && inputs.SignInOpenGames > 0
                ? Loc.Plural("RobloxLine_SignInResetAction_Close", inputs.SignInOpenGames)
                : Loc.Get("RobloxLine_SignInResetAction");
        var withOptIn = inputs.SignIn == SignInLineState.Reset && inputs.SignInOfferAutomatic && !inputs.SignInResetAutomatic;
        return new(RobloxNoticeKind.SignInRefused, text, tone, WithLink: false, WithReset: withReset, ResetLabel: label,
            WithOptIn: withOptIn, OptInLabel: withOptIn ? Loc.Get("RobloxLine_SignInOptIn") : string.Empty);
    }

    private static string StatusText(RobloxStatusReading status, RobloxStatusRow worst)
    {
        var row = Loc.Get(RowKey(worst));
        var named = status.OtherRows > 0 ? WithOthers(row, status.OtherRows) : row;
        return Loc.Format(SentenceKey(status.Level), named);
    }

    /// <summary>"{0} and {1} more": the row, then the count, which also picks the plural form.</summary>
    private static string WithOthers(string row, int others)
    {
        var culture = TranslationSource.Instance.CurrentCulture;
        var template = Loc.Get($"RobloxLine_Status_AndMore_{Plurals.Category(culture, others)}");
        return string.Format(culture, template, row, others);
    }

    private static string SentenceKey(RobloxStatusLevel level) => level switch
    {
        RobloxStatusLevel.Outage => "RobloxLine_Status_Outage",
        RobloxStatusLevel.SecurityEvent => "RobloxLine_Status_Security",
        RobloxStatusLevel.PartialOutage => "RobloxLine_Status_Partial",
        RobloxStatusLevel.Degraded => "RobloxLine_Status_Degraded",
        RobloxStatusLevel.Maintenance => "RobloxLine_Status_Maintenance",
        _ => "RobloxLine_Status_Problem",
    };

    private static string RowKey(RobloxStatusRow row) => row switch
    {
        RobloxStatusRow.Website => "RobloxLine_Row_Website",
        RobloxStatusRow.Games => "RobloxLine_Row_Games",
        RobloxStatusRow.Avatar => "RobloxLine_Row_Avatar",
        RobloxStatusRow.GameJoin => "RobloxLine_Row_GameJoin",
        _ => throw new ArgumentOutOfRangeException(nameof(row), row, null),
    };
}
