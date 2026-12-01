using Microsoft.Extensions.Time.Testing;
using ROROROblox.Core;

namespace ROROROblox.Tests;

/// <summary>
/// <see cref="AccountBackoff"/>: the per-account pause presence and the facts lane share after
/// Roblox refuses an account (2026-12-01, the two alts challenged while idle).
/// </summary>
public class AccountBackoffTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(1, 5)]
    [InlineData(2, 10)]
    [InlineData(3, 20)]
    [InlineData(4, 40)]
    [InlineData(5, 60)]
    [InlineData(6, 60)]
    [InlineData(50, 60)]
    public void ThePause_Doubles_FromFiveMinutes_ToAnHourCap(int refusals, int minutes)
        => Assert.Equal(TimeSpan.FromMinutes(minutes), AccountBackoff.PauseFor(refusals));

    [Fact]
    public void AnAccountNeverRefused_IsNeverPaused()
    {
        var backoff = new AccountBackoff(new FakeTimeProvider(T0));
        var id = Guid.NewGuid();

        Assert.False(backoff.IsPaused(id, 0));
        Assert.True(backoff.TryBegin(id, 0));
        Assert.True(backoff.TryBegin(id, 0));
    }

    [Fact]
    public void ARefusal_PausesUntilItRunsOut_ThenAllowsExactlyOneRetry()
    {
        var clock = new FakeTimeProvider(T0);
        var backoff = new AccountBackoff(clock);
        var id = Guid.NewGuid();

        backoff.RecordRefusal(id, 0, 403, "presence");
        Assert.True(backoff.IsPaused(id, 0));
        Assert.False(backoff.TryBegin(id, 0));

        clock.Advance(TimeSpan.FromMinutes(4) + TimeSpan.FromSeconds(59));
        Assert.False(backoff.TryBegin(id, 0));

        clock.Advance(TimeSpan.FromSeconds(1));
        Assert.True(backoff.TryBegin(id, 0));   // the retry is claimed...
        Assert.False(backoff.TryBegin(id, 0));  // ...so the other lane waits for its answer
    }

    [Fact]
    public void ARetryRefusedAgain_Lengthens_TheNextPause()
    {
        var clock = new FakeTimeProvider(T0);
        var backoff = new AccountBackoff(clock);
        var id = Guid.NewGuid();

        backoff.RecordRefusal(id, 0, 403, "presence");
        clock.Advance(TimeSpan.FromMinutes(5));
        Assert.True(backoff.TryBegin(id, 0));
        backoff.RecordRefusal(id, 0, 403, "presence");

        clock.Advance(TimeSpan.FromMinutes(9));
        Assert.False(backoff.TryBegin(id, 0));
        clock.Advance(TimeSpan.FromMinutes(1));
        Assert.True(backoff.TryBegin(id, 0));
    }

    [Fact]
    public void ASuccess_ClearsThePause()
    {
        var backoff = new AccountBackoff(new FakeTimeProvider(T0));
        var id = Guid.NewGuid();
        backoff.RecordRefusal(id, 0, 401, "the account facts check");

        backoff.RecordSuccess(id);

        Assert.False(backoff.IsPaused(id, 0));
        Assert.True(backoff.TryBegin(id, 0));
    }

    [Fact]
    public void AReLogin_ClearsThePause_BecauseTheCookieGenerationMoved()
    {
        var backoff = new AccountBackoff(new FakeTimeProvider(T0));
        var id = Guid.NewGuid();
        backoff.RecordRefusal(id, 3, 403, "presence");

        Assert.True(backoff.IsPaused(id, 3));
        Assert.False(backoff.IsPaused(id, 4));
        Assert.True(backoff.TryBegin(id, 4));
        Assert.False(backoff.IsPaused(id, 3)); // the stale entry is gone, not just hidden
    }

    [Fact]
    public void AUserCheck_GoesThroughAPause_AtMostOnceAMinute()
    {
        var clock = new FakeTimeProvider(T0);
        var backoff = new AccountBackoff(clock);
        var id = Guid.NewGuid();
        backoff.RecordRefusal(id, 0, 403, "presence");

        Assert.True(backoff.TryBegin(id, 0, userInitiated: true));
        Assert.False(backoff.TryBegin(id, 0, userInitiated: true));
        Assert.False(backoff.TryBegin(id, 0)); // a timer poll still waits out the pause

        clock.Advance(TimeSpan.FromMinutes(1));
        Assert.True(backoff.TryBegin(id, 0, userInitiated: true));
    }

    [Fact]
    public void Accounts_ArePausedIndependently()
    {
        var backoff = new AccountBackoff(new FakeTimeProvider(T0));
        var flagged = Guid.NewGuid();
        var healthy = Guid.NewGuid();

        backoff.RecordRefusal(flagged, 0, 403, "presence");

        Assert.False(backoff.TryBegin(flagged, 0));
        Assert.True(backoff.TryBegin(healthy, 0));
    }
}
