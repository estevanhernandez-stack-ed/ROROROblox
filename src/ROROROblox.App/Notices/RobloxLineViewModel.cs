using System.ComponentModel;
using ROROROblox.App.Localization;

namespace ROROROblox.App.Notices;

/// <summary>
/// One notice as the window's template reads it: its words, its tone and the booleans that pick which
/// declared buttons show. Buttons are declared in the template with fixed ranks, so the notice only says
/// which of them belong to it. The top notice also carries the "+N more" toggle, one more declared slot in the
/// same template: that is what lets the toggle follow the notice's buttons onto the row under the sentence in
/// compact mode.
/// </summary>
public sealed class RobloxNoticeViewModel
{
    internal RobloxNoticeViewModel(RobloxNotice notice, bool showMoreToggle = false)
    {
        Text = notice.Text;
        Tone = notice.Tone;
        ShowContestedActions = notice.Kind == RobloxNoticeKind.Contested;
        ShowKnownIssueActions = notice.Kind == RobloxNoticeKind.KnownIssue;
        ShowStatusLink = notice.Kind == RobloxNoticeKind.Outage && notice.WithLink;
        ShowWhatChanged = notice.Kind == RobloxNoticeKind.Update && notice.WithLink;
        ShowUpdateRoblox = notice.WithAction;
        ShowResetSignIn = notice.WithReset;
        ResetSignInLabel = notice.ResetLabel;
        ShowOptInSignIn = notice.WithOptIn;
        OptInSignInLabel = notice.OptInLabel;
        ShowMoreToggle = showMoreToggle;
    }

    public string Text { get; }

    public RobloxNoticeTone Tone { get; }

    public bool ShowContestedActions { get; }

    public bool ShowKnownIssueActions { get; }

    public bool ShowStatusLink { get; }

    public bool ShowWhatChanged { get; }

    /// <summary>The Update Roblox button belongs to this notice.</summary>
    public bool ShowUpdateRoblox { get; }

    /// <summary>The reset button for Roblox's refused sign-in (1.43.1) belongs to this notice.</summary>
    public bool ShowResetSignIn { get; }

    /// <summary>The button's words, with the live count of Roblox windows the click closes.</summary>
    public string ResetSignInLabel { get; }

    /// <summary>"Do this automatically next time" belongs to this notice: a clicked reset worked and the automatic setting is off.</summary>
    public bool ShowOptInSignIn { get; }

    /// <summary>The opt-in button's words.</summary>
    public string OptInSignInLabel { get; }

    /// <summary>The "+N more" toggle belongs to this notice: it is the top one and something waits behind it.</summary>
    public bool ShowMoreToggle { get; }

    /// <summary>Something is drawn beside or, in compact mode, under the sentence.</summary>
    public bool HasActions => ShowContestedActions || ShowKnownIssueActions || ShowStatusLink || ShowWhatChanged || ShowUpdateRoblox || ShowResetSignIn || ShowOptInSignIn || ShowMoreToggle;
}

/// <summary>
/// The Roblox line: the top notice, the rest behind "+N more", and whether the rest is open. UI thread only.
/// </summary>
public sealed class RobloxLineViewModel : INotifyPropertyChanged
{
    private bool _isExpanded;

    public event PropertyChangedEventHandler? PropertyChanged;

    public RobloxNoticeViewModel? Top { get; private set; }

    public IReadOnlyList<RobloxNoticeViewModel> More { get; private set; } = [];

    public bool HasNotice => Top is not null;

    public int MoreCount => More.Count;

    /// <summary>"+2 more". Empty when there is nothing behind the top notice.</summary>
    public string MoreLabel => MoreCount == 0 ? string.Empty : Loc.Format("RobloxLine_More", MoreCount);

    /// <summary>What a screen reader says for the toggle: "2 more Roblox notices".</summary>
    public string MoreSpokenName => MoreCount == 0 ? string.Empty : Loc.Plural("RobloxLine_More_Name", MoreCount);

    /// <summary>The inline list is open. Falls back to closed when nothing is behind the top notice.</summary>
    public bool IsExpanded
    {
        get => _isExpanded;
        set
        {
            if (_isExpanded == value)
            {
                return;
            }

            _isExpanded = value;
            Raise(nameof(IsExpanded));
        }
    }

    internal void Apply(RobloxLineState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        Top = state.Top is null ? null : new RobloxNoticeViewModel(state.Top, showMoreToggle: state.More.Count > 0);
        More = state.More.Select(n => new RobloxNoticeViewModel(n)).ToList();
        if (More.Count == 0)
        {
            IsExpanded = false;
        }

        Raise(string.Empty);
    }

    private void Raise(string property) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
}
