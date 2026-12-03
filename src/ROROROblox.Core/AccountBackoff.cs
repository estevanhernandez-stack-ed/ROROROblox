using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace ROROROblox.Core;

/// <summary>
/// Per-account pause shared by the two lanes that read Roblox with a saved cookie while nothing is
/// running: presence (every 25 s) and account facts (every 10 min). When Roblox refuses an account
/// (401 or 403), both lanes stop asking for it, then ask once at 5 min, 10, 20, 40 and every 60 min
/// after that. The first answer clears the pause; so does a re-login (the cookie generation moves).
/// <para>
/// Why it exists (2026-12-01): on 2026-11-30 and 12-01 Roblox challenged two alts while they sat
/// idle. Presence kept polling them every 25 s regardless: 1,149 refusals on one account in eight
/// hours, 415 in a row on the other, and facts kept asking a dead cookie every 10 min all day. That
/// is the pattern a risk system should never see from us. The polling was not proven to cause the
/// flags; it is the part RoRoRo controls.
/// </para>
/// <para>
/// A user's own action (a launch, a launch ending, opening the account's panel) still gets one
/// check, at most once a minute per account, so a challenge passed in game clears the row in
/// seconds rather than at the next hourly try. This class decides nothing about the row's
/// expired / limited state; those stay with presence and the view model.
/// </para>
/// </summary>
public sealed class AccountBackoff
{
    public static readonly TimeSpan FirstPause = TimeSpan.FromMinutes(5);
    public static readonly TimeSpan MaxPause = TimeSpan.FromHours(1);
    public static readonly TimeSpan UserCheckFloor = TimeSpan.FromMinutes(1);

    private readonly TimeProvider _time;
    private readonly ILogger<AccountBackoff> _log;
    private readonly ConcurrentDictionary<Guid, Entry> _entries = new();
    private readonly object _gate = new();

    /// <summary>
    /// How many refusals in a row, on one sign-in, mean waiting did not help (1.42.1). The second one
    /// can only arrive after the first pause ran out, so it is a refused retry. Seen 2026-12-03: two
    /// accounts stayed refused for hours and came back only after a fresh sign-in.
    /// </summary>
    public const int RefusedAfterWaiting = 2;

    /// <summary>
    /// Raised after every recorded refusal with the account and its count of refusals in a row on the
    /// current sign-in. Any thread; a subscriber that throws is swallowed. The row reads it to say
    /// "sign in again" once the count reaches <see cref="RefusedAfterWaiting"/>.
    /// </summary>
    public event Action<Guid, int>? Refused;

    private void RaiseRefused(Guid accountId, int refusals)
    {
        try { Refused?.Invoke(accountId, refusals); }
        catch (Exception ex) { _log.LogDebug(ex, "An AccountBackoff.Refused subscriber threw."); }
    }

    public AccountBackoff(TimeProvider? time = null, ILogger<AccountBackoff>? log = null)
    {
        _time = time ?? TimeProvider.System;
        _log = log ?? NullLogger<AccountBackoff>.Instance;
    }

    /// <summary>The pause after <paramref name="refusals"/> refusals: 5, 10, 20, 40, then 60 min.</summary>
    public static TimeSpan PauseFor(int refusals)
    {
        if (refusals <= 1)
        {
            return FirstPause;
        }
        var minutes = FirstPause.TotalMinutes * Math.Pow(2, Math.Min(refusals - 1, 10));
        return minutes >= MaxPause.TotalMinutes ? MaxPause : TimeSpan.FromMinutes(minutes);
    }

    /// <summary>True when the account is paused (for diagnostics and tests).</summary>
    public bool IsPaused(Guid accountId, int cookieGeneration)
    {
        lock (_gate)
        {
            return Current(accountId, cookieGeneration) is { } e && _time.GetUtcNow() < e.NextTryUtc;
        }
    }

    /// <summary>
    /// Ask before a request. Returns true when the request may go: the account is not paused; or its
    /// pause has run out (this call claims the single retry, so the other lane waits for its result);
    /// or <paramref name="userInitiated"/> and no user check went out for it in the last minute.
    /// </summary>
    public bool TryBegin(Guid accountId, int cookieGeneration, bool userInitiated = false)
    {
        lock (_gate)
        {
            if (Current(accountId, cookieGeneration) is not { } e)
            {
                return true;
            }
            var now = _time.GetUtcNow();
            if (now >= e.NextTryUtc)
            {
                // Claim the retry: push the next one out by the same pause until this one answers.
                _entries[accountId] = e with { NextTryUtc = now + PauseFor(e.Refusals) };
                return true;
            }
            if (userInitiated && (e.LastUserCheckUtc is not { } last || now - last >= UserCheckFloor))
            {
                _entries[accountId] = e with { LastUserCheckUtc = now };
                return true;
            }
            return false;
        }
    }

    /// <summary>Roblox refused the account (401 or 403). Starts or lengthens its pause.</summary>
    public void RecordRefusal(Guid accountId, int cookieGeneration, int status, string source)
    {
        TimeSpan pause;
        bool first;
        int refusalCount;
        lock (_gate)
        {
            var now = _time.GetUtcNow();
            var e = Current(accountId, cookieGeneration);
            var refusals = (e?.Refusals ?? 0) + 1;
            refusalCount = refusals;
            pause = PauseFor(refusals);
            first = e is null;
            _entries[accountId] = new Entry(cookieGeneration, refusals, now + pause, e?.LastUserCheckUtc);
        }
        RaiseRefused(accountId, refusalCount);
        if (first)
        {
            _log.LogInformation(
                "Roblox refused {Source} for account {AccountId} ({Status}); RoRoRo pauses its checks on that account, next try in {Minutes} min.",
                source, accountId, status, (int)pause.TotalMinutes);
        }
        else
        {
            _log.LogDebug(
                "Roblox refused {Source} for account {AccountId} again ({Status}); next try in {Minutes} min.",
                source, accountId, status, (int)pause.TotalMinutes);
        }
    }

    /// <summary>Roblox answered the account. Clears its pause.</summary>
    public void RecordSuccess(Guid accountId)
    {
        bool cleared;
        lock (_gate)
        {
            cleared = _entries.TryRemove(accountId, out _);
        }
        if (cleared)
        {
            _log.LogInformation("Roblox is answering account {AccountId} again; RoRoRo's checks on it resume.", accountId);
        }
    }

    // The account's entry, or null when it has none or a re-login has replaced the cookie it was
    // recorded against (the stale entry is dropped).
    private Entry? Current(Guid accountId, int cookieGeneration)
    {
        if (!_entries.TryGetValue(accountId, out var e))
        {
            return null;
        }
        if (e.CookieGeneration != cookieGeneration)
        {
            _entries.TryRemove(accountId, out _);
            return null;
        }
        return e;
    }

    private sealed record Entry(int CookieGeneration, int Refusals, DateTimeOffset NextTryUtc, DateTimeOffset? LastUserCheckUtc);
}
