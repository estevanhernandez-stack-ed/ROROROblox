namespace ROROROblox.App.Feeds;

/// <summary>
/// Every interval the coordinator keeps, as values, so a test can build its own.
/// <para>
/// The status lane is gentle on Status.io (board row 1, option B, ruled 2026-11-30): a 15-minute interval,
/// a per-read jitter of up to <see cref="StatusIntervalJitter"/> so the fleet's reads never line up, an
/// early read jittered by up to <see cref="StatusEarlyReadJitter"/> so a fleet-wide launch failure does not
/// become a burst, and a server's <c>Retry-After</c> held as a floor (<see cref="FeedClock.StatusNotBefore"/>).
/// The trust window is three intervals' worth, so one missed read never blanks a good answer.
/// </para>
/// </summary>
internal sealed record FeedOptions(
    TimeSpan Tick,
    TimeSpan SettleAfterShown,
    TimeSpan UpdateInterval,
    TimeSpan StatusInterval,
    TimeSpan StatusRefusedInterval,
    TimeSpan StatusEarlyReadSpacing,
    TimeSpan StatusTrust,
    TimeSpan StatusIntervalJitter = default,
    TimeSpan StatusEarlyReadJitter = default)
{
    /// <summary>The longest <c>Retry-After</c> honoured; a longer one is cut to this.</summary>
    public static readonly TimeSpan MaxRetryAfter = TimeSpan.FromHours(6);

    public static FeedOptions Default { get; } = new(
        Tick: TimeSpan.FromSeconds(30),
        SettleAfterShown: TimeSpan.FromSeconds(30),
        UpdateInterval: TimeSpan.FromMinutes(30),
        StatusInterval: TimeSpan.FromMinutes(15),
        StatusRefusedInterval: TimeSpan.FromMinutes(60),
        StatusEarlyReadSpacing: TimeSpan.FromSeconds(60),
        StatusTrust: TimeSpan.FromMinutes(45),
        StatusIntervalJitter: TimeSpan.FromMinutes(5),
        StatusEarlyReadJitter: TimeSpan.FromSeconds(60));
}

/// <summary>
/// Everything <see cref="FeedSchedule.Decide"/> needs, as plain values. <c>StatusEnabledAt</c> is when
/// the status switch last came on (null: it never has been switched, so the window's own settle governs);
/// turning it back on restarts the settle for the status lane only, as if the window had just been shown.
/// <c>StatusJitter</c> is this read's draw in [0, 1), scaling both status jitters; <c>StatusNotBefore</c> is
/// the end of a server's <c>Retry-After</c>, before which no status read happens, early or not.
/// </summary>
internal sealed record FeedClock(
    DateTimeOffset? FirstVisibleAt,
    bool Visible,
    bool StrapHandlesLaunches,
    bool StatusEnabled,
    DateTimeOffset? UpdateLastAttempt,
    DateTimeOffset? StatusLastAttempt,
    bool StatusLastRefused,
    bool StatusEarlyReadRequested,
    DateTimeOffset? StatusEnabledAt = null,
    double StatusJitter = 0,
    DateTimeOffset? StatusNotBefore = null);

[Flags]
internal enum FeedDue
{
    None = 0,
    Update = 1,
    Status = 2,
}

/// <summary>When each lane may ask. A pure function: no timer, no clock, no state.</summary>
internal static class FeedSchedule
{
    public static FeedDue Decide(DateTimeOffset now, FeedClock clock, FeedOptions o)
    {
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(o);

        if (!clock.Visible || clock.FirstVisibleAt is not { } shown || !Passed(now, shown, o.SettleAfterShown))
        {
            return FeedDue.None;
        }

        var due = FeedDue.None;

        if (!clock.StrapHandlesLaunches
            && (clock.UpdateLastAttempt is not { } update || Passed(now, update, o.UpdateInterval)))
        {
            due |= FeedDue.Update;
        }

        if (clock.StatusEnabled
            && (clock.StatusEnabledAt is not { } enabled || Passed(now, enabled, o.SettleAfterShown))
            && StatusIsDue(now, clock, o))
        {
            due |= FeedDue.Status;
        }

        return due;
    }

    private static bool StatusIsDue(DateTimeOffset now, FeedClock clock, FeedOptions o)
    {
        if (clock.StatusNotBefore is { } notBefore && now < notBefore)
        {
            return false;
        }

        if (clock.StatusLastAttempt is not { } last)
        {
            return true;
        }

        var jitter = Math.Clamp(clock.StatusJitter, 0, 1);
        var interval = (clock.StatusLastRefused ? o.StatusRefusedInterval : o.StatusInterval) + o.StatusIntervalJitter * jitter;
        if (Passed(now, last, interval))
        {
            return true;
        }

        return clock.StatusEarlyReadRequested && now - last >= o.StatusEarlyReadSpacing + o.StatusEarlyReadJitter * jitter;
    }

    /// <summary>
    /// True once <paramref name="span"/> has gone by since <paramref name="since"/>. A clock that moved
    /// backwards also counts as passed, so one wall-clock correction cannot silence a lane for hours.
    /// </summary>
    private static bool Passed(DateTimeOffset now, DateTimeOffset since, TimeSpan span)
        => now < since || now - since >= span;
}
