using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;

namespace ROROROblox.Core;

/// <summary>
/// JSON-file-backed rollup. Same shape pattern as <see cref="SessionHistoryStore"/> /
/// <see cref="FavoriteGameStore"/> — semaphore-gated, corrupt file falls back to empty.
///
/// <para>Unlike the history store this one is never capped by row count, because it holds sums
/// rather than rows. The one collection that would grow forever is the per-day bucket, and that
/// folds into months past <see cref="RawDayLimit"/> (§2.2) — otherwise this file would recreate
/// the exact objection the design raised against simply raising the history cap: a growing
/// read-modify-write on every session end.</para>
/// </summary>
public sealed class SessionStatsStore : ISessionStatsStore, IDisposable
{
    /// <summary>
    /// How many raw day buckets survive before folding into months. Four hundred covers thirteen
    /// months, which is what "this year" and any year-over-year comparison need.
    /// </summary>
    public const int RawDayLimit = 400;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private readonly string _filePath;
    private readonly SemaphoreSlim _gate = new(initialCount: 1, maxCount: 1);
    private readonly WrongShapeWarning _shape;
    private bool _disposed;

    public SessionStatsStore() : this(DefaultPath()) { }

    public SessionStatsStore(string filePath, ILogger<SessionStatsStore>? log = null)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            throw new ArgumentException("File path must not be empty.", nameof(filePath));
        }
        _filePath = filePath;
        _shape = new WrongShapeWarning(log);
    }

    public static string DefaultPath()
    {
        return AppDataRoot.Combine("session-stats.json");
    }

    public async Task<SessionStats> ReadAsync()
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            return (await LoadAsync().ConfigureAwait(false)).ToStats();
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task ApplyAsync(StatsEvent statsEvent)
    {
        ArgumentNullException.ThrowIfNull(statsEvent);

        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            var blob = await LoadAsync().ConfigureAwait(false);
            Apply(blob, statsEvent);
            Fold(blob);
            await SaveAsync(blob).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task ClearAsync()
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            await SaveAsync(new Blob()).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    // =====================================================================
    // Folding one event in.
    // =====================================================================

    private static void Apply(Blob b, StatsEvent e)
    {
        switch (e)
        {
            case StatsEvent.LaunchRecorded l:
            {
                var acc = b.Accounts.TryGetValue(l.AccountId, out var a) ? a : new AccountRow();
                acc.Launches++;
                acc.LastSeenUtc = l.AtUtc;
                b.Accounts[l.AccountId] = acc;

                if (l.PlaceId is { } place)
                {
                    var g = b.Games.TryGetValue(place, out var gv) ? gv : new GameRow();
                    g.Launches++;
                    if (!string.IsNullOrWhiteSpace(l.GameName)) g.LastKnownName = l.GameName;
                    if (g.LastPlayedUtc is not { } seen || l.AtUtc > seen) g.LastPlayedUtc = l.AtUtc;
                    b.Games[place] = g;
                }

                var key = DayKey.For(l.AtUtc);
                var day = b.Days.TryGetValue(key, out var dv) ? dv : new DayRow();
                day.Launches++;
                b.Days[key] = day;

                AdvanceStreak(b, key);
                break;
            }

            case StatsEvent.SessionEnded s:
            {
                // Clamp BEFORE touching any total. A clock change mid-session must not be able to
                // subtract from a lifetime number (§5).
                var d = s.EndedUtc - s.StartedUtc;
                if (d < TimeSpan.Zero) d = TimeSpan.Zero;

                var acc = b.Accounts.TryGetValue(s.AccountId, out var a) ? a : new AccountRow();
                acc.UptimeTicks += d.Ticks;
                acc.LastSeenUtc = s.EndedUtc;
                b.Accounts[s.AccountId] = acc;

                if (s.PlaceId is { } place)
                {
                    var g = b.Games.TryGetValue(place, out var gv) ? gv : new GameRow();
                    g.UptimeTicks += d.Ticks;
                    b.Games[place] = g;
                }

                var key = DayKey.For(s.StartedUtc);
                var day = b.Days.TryGetValue(key, out var dv) ? dv : new DayRow();
                day.UptimeTicks += d.Ticks;
                b.Days[key] = day;

                if (d.Ticks > b.LongestTicks)
                {
                    b.LongestTicks = d.Ticks;
                    b.LongestAccountId = s.AccountId;
                    b.LongestPlaceId = s.PlaceId;
                    b.LongestWhenUtc = s.StartedUtc;
                }
                break;
            }

            case StatsEvent.GamePlaceResolved r:
            {
                var g = b.Games.TryGetValue(r.PlaceId, out var gv) ? gv : new GameRow();
                g.Launches++;
                if (!string.IsNullOrWhiteSpace(r.GameName)) g.LastKnownName = r.GameName;
                if (g.LastPlayedUtc is not { } seen || r.AtUtc > seen) g.LastPlayedUtc = r.AtUtc;
                b.Games[r.PlaceId] = g;
                break;
            }

            case StatsEvent.GameLastPlayedFilled f:
                if (b.Games.TryGetValue(f.PlaceId, out var filled) && filled.LastPlayedUtc is null)
                {
                    filled.LastPlayedUtc = f.AtUtc;
                }
                break;

            case StatsEvent.ConcurrencyObserved c:
                // Only ever upward. A detach must not lower the record.
                if (c.Count > b.PeakConcurrentAlts) b.PeakConcurrentAlts = c.Count;
                break;

            case StatsEvent.SessionMissingEnd:
                b.SessionsMissingAnEnd++;
                break;

            case StatsEvent.BackfillCompleted:
                b.Backfilled = true;
                break;

            case StatsEvent.AccountLanded landed:
            {
                // Marks the day for THIS alt's chain only. Deliberately does not touch Launches,
                // the day buckets, or the global streak: global answers "did you play today",
                // this answers "did this alt land today", and cross-firing would quietly merge
                // two definitions that the user experiences as different questions.
                var acc = b.Accounts.TryGetValue(landed.AccountId, out var a) ? a : new AccountRow();
                var (streak, longest, last) = AdvanceChain(
                    acc.StreakDays, acc.LongestStreakDays, acc.LastLandedDay, DayKey.For(landed.AtUtc));
                acc.StreakDays = streak;
                acc.LongestStreakDays = longest;
                acc.LastLandedDay = last;
                b.Accounts[landed.AccountId] = acc;
                break;
            }
        }
    }

    /// <summary>
    /// Streaks are maintained here and never derived from <see cref="Blob.Days"/>, because days
    /// fold into months and a streak spanning that boundary would be unrecoverable (§2.2).
    /// Consecutiveness goes through <see cref="DayKey.IsNextDay"/> — never elapsed hours.
    /// </summary>
    private static void AdvanceStreak(Blob b, string dayKey)
    {
        if (b.LastPlayedDay == dayKey) return;   // same day again — not a new day
        var (streak, longest, last) = AdvanceChain(
            b.CurrentStreakDays, b.LongestStreakDays, b.LastPlayedDay, dayKey);
        if (streak == 1) b.CurrentStreakStartDay = dayKey;
        b.CurrentStreakDays = streak;
        b.LongestStreakDays = longest;
        b.LastPlayedDay = last;
    }

    /// <summary>
    /// One algorithm for every chain — the global played-today streak and each alt's landing
    /// streak advance through here, so a consecutiveness fix cannot land on one and miss the
    /// other (the F-121 shape, pre-empted). Consecutiveness is DayKey's calendar question,
    /// never elapsed hours.
    /// </summary>
    private static (int Streak, int Longest, string LastDay) AdvanceChain(
        int streak, int longest, string? lastDay, string dayKey)
    {
        if (lastDay == dayKey) return (streak, longest, dayKey);
        var next = lastDay is not null && DayKey.IsNextDay(lastDay, dayKey) ? streak + 1 : 1;
        return (next, Math.Max(next, longest), dayKey);
    }

    /// <summary>
    /// Collapse the oldest day buckets into months once past <see cref="RawDayLimit"/>. Moves
    /// detail, never totals — accounts, games, records, and the streak are deliberately untouched.
    /// </summary>
    private static void Fold(Blob b)
    {
        if (b.Days.Count <= RawDayLimit) return;

        // Ordinal sort is safe because day keys are zero-padded ISO (pinned by a model test).
        var oldest = b.Days.Keys.OrderBy(k => k, StringComparer.Ordinal)
                                .Take(b.Days.Count - RawDayLimit)
                                .ToList();

        foreach (var key in oldest)
        {
            var day = b.Days[key];
            var monthKey = DayKey.MonthOf(key);
            var m = b.Months.TryGetValue(monthKey, out var mv) ? mv : new MonthRow();
            m.Launches += day.Launches;
            m.UptimeTicks += day.UptimeTicks;
            m.DaysPlayed++;
            b.Months[monthKey] = m;
            b.Days.Remove(key);
        }
    }

    // =====================================================================
    // Persistence. Corrupt file falls back to empty, same as the history store.
    // =====================================================================

    private async Task<Blob> LoadAsync()
    {
        string json;
        try
        {
            if (!File.Exists(_filePath)) return new Blob();
            // ReadAllText takes a leading byte order mark off, so a BOM is not damage here.
            json = await File.ReadAllTextAsync(_filePath).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Stats are the least important thing this app does — a bad file must never block a
            // launch, so start fresh rather than throwing (§5).
            return new Blob();
        }
        if (string.IsNullOrWhiteSpace(json)) return new Blob();

        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(json);
        }
        catch (JsonException)
        {
            // Not JSON. Empty, as before, and now said once where it used to be silent.
            _shape.ReportUnreadable(_filePath, "empty");
            return new Blob();
        }
        using (doc)
        {
            return Salvage(doc.RootElement);
        }
    }

    private static readonly string[] SectionNames = ["accounts", "games", "days", "months"];

    /// <summary>
    /// Reads the rollup one entry at a time (2026-12-12). It was one typed read of the whole file, so one
    /// entry with a field of the wrong type threw, the catch returned an empty rollup with no log line, and
    /// the next session end wrote that empty rollup over every total. Now an unusable entry costs that entry,
    /// a section that is null or not an object costs that section, and a record of the wrong type costs the
    /// records (peak, longest, streaks), never the sections.
    /// </summary>
    private Blob Salvage(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            // The literal null, a list, a number: nothing to keep.
            _shape.Report(_filePath, "empty");
            return new Blob();
        }

        // The records and latches, read together without the four sections.
        var rest = new System.Text.Json.Nodes.JsonObject();
        foreach (var property in root.EnumerateObject())
        {
            if (!SectionNames.Contains(property.Name, StringComparer.Ordinal))
            {
                rest[property.Name] = System.Text.Json.Nodes.JsonNode.Parse(property.Value.GetRawText());
            }
        }
        Blob blob;
        var recordsLost = false;
        try
        {
            blob = rest.Deserialize<Blob>(JsonOptions) ?? new Blob();
        }
        catch (JsonException)
        {
            blob = new Blob();
            recordsLost = true;
        }

        var dropped = 0;
        var sectionLost = false;
        Dictionary<TK, TV> Section<TK, TV>(string name, StoreShape.KeyParser<TK> key) where TK : notnull where TV : class
        {
            if (!root.TryGetProperty(name, out var section))
            {
                return new Dictionary<TK, TV>(); // never written: nothing lost
            }
            if (section.ValueKind != JsonValueKind.Object)
            {
                sectionLost = true; // null, or not a map at all
                return new Dictionary<TK, TV>();
            }
            return StoreShape.ReadMapEntries<TK, TV>(section, key, JsonOptions, ref dropped);
        }
        blob.Accounts = Section<Guid, AccountRow>("accounts", StoreShape.GuidKey);
        blob.Games = Section<long, GameRow>("games", StoreShape.LongKey);
        blob.Days = Section<string, DayRow>("days", StoreShape.StringKey);
        blob.Months = Section<string, MonthRow>("months", StoreShape.StringKey);

        if (recordsLost && blob.Accounts.Count + blob.Games.Count + blob.Days.Count + blob.Months.Count > 0)
        {
            // The latch went with the records. Left off, the next start would replay the surviving history
            // on top of totals that already hold it, and count those sessions twice.
            blob.Backfilled = true;
        }

        if (sectionLost || recordsLost)
        {
            _shape.Report(_filePath, "empty in the part that could not be read, keeping the rest");
        }
        else
        {
            _shape.ReportDropped(_filePath, dropped);
        }
        return blob;
    }

    private async Task SaveAsync(Blob blob)
    {
        // A read that left something behind sets the file aside first (2026-12-12).
        _shape.BeforeSave(_filePath);

        var dir = Path.GetDirectoryName(_filePath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

        var tmp = _filePath + ".tmp";
        await File.WriteAllTextAsync(tmp, JsonSerializer.Serialize(blob, JsonOptions)).ConfigureAwait(false);
        await AtomicFile.MoveAsync(tmp, _filePath).ConfigureAwait(false);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _gate.Dispose();
    }

    // =====================================================================
    // On-disk shape. Mutable and tick-based so folding is cheap; the public
    // read model (SessionStats) is the immutable projection of this.
    // =====================================================================

    private sealed class Blob
    {
        public int Version { get; set; } = 1;
        public Dictionary<Guid, AccountRow> Accounts { get; set; } = new();
        public Dictionary<long, GameRow> Games { get; set; } = new();
        public Dictionary<string, DayRow> Days { get; set; } = new();
        public Dictionary<string, MonthRow> Months { get; set; } = new();
        public int PeakConcurrentAlts { get; set; }
        public long LongestTicks { get; set; }
        public Guid? LongestAccountId { get; set; }
        public long? LongestPlaceId { get; set; }
        public DateTimeOffset? LongestWhenUtc { get; set; }
        public int CurrentStreakDays { get; set; }
        public int LongestStreakDays { get; set; }
        public string? CurrentStreakStartDay { get; set; }
        public string? LastPlayedDay { get; set; }
        public int SessionsMissingAnEnd { get; set; }
        public bool Backfilled { get; set; }

        public SessionStats ToStats() => new(
            Accounts.ToDictionary(
                kv => kv.Key,
                kv => new AccountStat(kv.Value.Launches, TimeSpan.FromTicks(kv.Value.UptimeTicks), kv.Value.LastSeenUtc, kv.Value.StreakDays, kv.Value.LongestStreakDays)),
            Games.ToDictionary(
                kv => kv.Key,
                kv => new GameStat(kv.Value.LastKnownName, kv.Value.Launches, TimeSpan.FromTicks(kv.Value.UptimeTicks), kv.Value.LastPlayedUtc)),
            Days.ToDictionary(
                kv => kv.Key,
                kv => new DayStat(kv.Value.Launches, TimeSpan.FromTicks(kv.Value.UptimeTicks))),
            Months.ToDictionary(
                kv => kv.Key,
                kv => new MonthStat(kv.Value.Launches, TimeSpan.FromTicks(kv.Value.UptimeTicks), kv.Value.DaysPlayed)),
            PeakConcurrentAlts,
            LongestTicks > 0 && LongestAccountId is { } lid
                ? new LongestSession(TimeSpan.FromTicks(LongestTicks), lid, LongestPlaceId, LongestWhenUtc ?? default)
                : null,
            new StreakRecord(CurrentStreakDays, LongestStreakDays, CurrentStreakStartDay, LastPlayedDay),
            SessionsMissingAnEnd,
            Backfilled);
    }

    private sealed class AccountRow
    {
        public int Launches { get; set; }
        public long UptimeTicks { get; set; }
        public DateTimeOffset? LastSeenUtc { get; set; }
        public int StreakDays { get; set; }
        public int LongestStreakDays { get; set; }
        public string? LastLandedDay { get; set; }
    }

    private sealed class GameRow
    {
        public string? LastKnownName { get; set; }
        public int Launches { get; set; }
        public long UptimeTicks { get; set; }
        public DateTimeOffset? LastPlayedUtc { get; set; }
    }

    private sealed class DayRow
    {
        public int Launches { get; set; }
        public long UptimeTicks { get; set; }
    }

    private sealed class MonthRow
    {
        public int Launches { get; set; }
        public long UptimeTicks { get; set; }
        public int DaysPlayed { get; set; }
    }
}
