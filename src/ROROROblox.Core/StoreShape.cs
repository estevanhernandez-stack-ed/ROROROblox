using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace ROROROblox.Core;

/// <summary>
/// Shared idiom for JSON store files that parse but have the wrong shape (for example
/// <c>{"version":1}</c>, which leaves a null list). System.Text.Json accepts those without a
/// <see cref="System.Text.Json.JsonException"/>, so each store checks the parsed blob and sends a wrong
/// shape down the same path it already uses for an unparseable file, instead of letting a null reach a
/// consumer and crash every start.
/// </summary>
internal static class StoreShape
{
    /// <summary>True when the list exists and holds no null element.</summary>
    public static bool ListOk<T>(IEnumerable<T>? items) where T : class
        => items is not null && items.All(i => i is not null);

    /// <summary>True when the map exists and holds no null value.</summary>
    public static bool MapOk<TKey, TValue>(IDictionary<TKey, TValue>? map) where TKey : notnull where TValue : class
        => map is not null && map.Values.All(v => v is not null);

    /// <summary>
    /// The rows that are usable, in order. A null row, or one <paramref name="isUsable"/> refuses, is dropped
    /// and counted: one bad row costs that row, not the file. A missing list is "no rows to keep" and
    /// returns empty with a zero count; the caller decides whether a missing container deserves a warning.
    /// </summary>
    public static List<T> GoodRows<T>(IEnumerable<T?>? items, out int dropped, Func<T, bool>? isUsable = null) where T : class
    {
        var kept = new List<T>();
        dropped = 0;
        if (items is null) return kept;
        foreach (var item in items)
        {
            if (item is null || (isUsable is not null && !isUsable(item))) { dropped++; }
            else { kept.Add(item); }
        }
        return kept;
    }

    /// <summary>
    /// Reads a store file of the form <c>{"version":1,"&lt;listProperty&gt;":[ rows ]}</c> one row at a time.
    /// A typed read of the whole file throws on the first row that is not an object, or that holds a
    /// field of the wrong type, and the caller's catch then loses every row; found 2026-12-11, when one
    /// junk row in <c>favorites.json</c> emptied Saved games with no log line and the next save would
    /// have written that empty list back. Here such a row is dropped and counted and the rest are kept.
    /// A null row is dropped and counted too. A leading UTF-8 byte order mark is not damage.
    /// </summary>
    public static ListFileRead<T> ReadListFile<T>(byte[] bytes, string listProperty, JsonSerializerOptions options) where T : class
    {
        var doc = TryParseDocument(bytes);
        if (doc is null)
        {
            return new ListFileRead<T>(ListFileState.Unreadable, [], 0, null);
        }

        using (doc)
        {
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty(listProperty, out var list)
                || list.ValueKind != JsonValueKind.Array)
            {
                return new ListFileRead<T>(ListFileState.NoList, [], 0, null);
            }

            int? version = root.TryGetProperty("version", out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var n)
                ? n
                : null;

            var rows = new List<T>(list.GetArrayLength());
            var dropped = 0;
            foreach (var element in list.EnumerateArray())
            {
                T? row = null;
                if (element.ValueKind == JsonValueKind.Object)
                {
                    try
                    {
                        row = element.Deserialize<T>(options);
                    }
                    catch (JsonException)
                    {
                        // A field of the wrong type: this row's loss, nobody else's.
                    }
                }

                if (row is null) { dropped++; }
                else { rows.Add(row); }
            }

            return new ListFileRead<T>(ListFileState.Rows, rows, dropped, version);
        }
    }

    /// <summary>Reads a map key written as a JSON property name; false when the text is not a key of that type.</summary>
    public delegate bool KeyParser<TKey>(string text, out TKey key);

    /// <summary>A <see cref="Guid"/> key, as System.Text.Json writes one.</summary>
    public static bool GuidKey(string text, out Guid key) => Guid.TryParse(text, out key);

    /// <summary>A whole-number key, as System.Text.Json writes one: digits, invariant culture.</summary>
    public static bool LongKey(string text, out long key) =>
        long.TryParse(text, System.Globalization.NumberStyles.AllowLeadingSign, System.Globalization.CultureInfo.InvariantCulture, out key);

    /// <summary>A string key: every property name is one.</summary>
    public static bool StringKey(string text, out string key)
    {
        key = text;
        return true;
    }

    /// <summary>
    /// Reads a JSON object as a map one entry at a time. A typed read of the whole map throws on the first
    /// entry whose value has a field of the wrong type, or whose key is not a key of that type, and the
    /// caller's catch then loses every entry; found 2026-12-12 in the session stats, the streamer identities
    /// and the icon cache, after the list stores were fixed the day before. Here such an entry is dropped and
    /// added to <paramref name="dropped"/>, and so is a null value or one that is not an object. A repeated
    /// key keeps its last value, as a typed read does.
    /// </summary>
    public static Dictionary<TKey, TValue> ReadMapEntries<TKey, TValue>(
        JsonElement map, KeyParser<TKey> parseKey, JsonSerializerOptions? options, ref int dropped)
        where TKey : notnull where TValue : class
    {
        var kept = new Dictionary<TKey, TValue>();
        foreach (var entry in map.EnumerateObject())
        {
            TValue? value = null;
            if (entry.Value.ValueKind == JsonValueKind.Object && parseKey(entry.Name, out var key))
            {
                try
                {
                    value = entry.Value.Deserialize<TValue>(options);
                }
                catch (JsonException)
                {
                    // A field of the wrong type: this entry's loss, nobody else's.
                }

                if (value is not null)
                {
                    kept[key] = value;
                    continue;
                }
            }
            dropped++;
        }
        return kept;
    }

    /// <summary>
    /// Parses store bytes as a document, without the leading UTF-8 byte order mark that Windows PowerShell's
    /// <c>Set-Content -Encoding UTF8</c> writes. Null when the bytes are not JSON.
    /// </summary>
    public static JsonDocument? TryParseDocument(byte[] bytes)
    {
        ReadOnlyMemory<byte> json = bytes;
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
        {
            json = json[3..];
        }
        try
        {
            return JsonDocument.Parse(json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>The map counterpart of <see cref="GoodRows"/>: entries whose value is null or refused are dropped and counted.</summary>
    public static Dictionary<TKey, TValue> GoodEntries<TKey, TValue>(IDictionary<TKey, TValue?>? map, out int dropped, Func<TValue, bool>? isUsable = null)
        where TKey : notnull where TValue : class
    {
        var kept = new Dictionary<TKey, TValue>();
        dropped = 0;
        if (map is null) return kept;
        foreach (var (key, value) in map)
        {
            if (value is null || (isUsable is not null && !isUsable(value))) { dropped++; }
            else { kept[key] = value; }
        }
        return kept;
    }
}

/// <summary>What <see cref="StoreShape.ReadListFile"/> found.</summary>
internal enum ListFileState
{
    /// <summary>Not JSON at all (cut short, or something else entirely).</summary>
    Unreadable,

    /// <summary>JSON, with no list under the expected name: a missing or null list, a list that is not an array, or a root that is not an object.</summary>
    NoList,

    /// <summary>The list was there. <see cref="ListFileRead{T}.Rows"/> holds every row that could be read.</summary>
    Rows,
}

/// <summary>
/// The rows of a list file, how many could not be read, and the file's <c>version</c> when it holds a
/// whole number (a version of another type is not a reason to lose the rows).
/// </summary>
internal readonly record struct ListFileRead<T>(ListFileState State, List<T> Rows, int Dropped, int? Version);

/// <summary>
/// Logs a wrong-shape file once per store instance, at Warning, with the file name only (never a path
/// under the user's profile, never content): loads run on every read, so a persisting file must not
/// flood the log.
/// </summary>
internal sealed class WrongShapeWarning
{
    private readonly ILogger? _log;
    private readonly StoreDamage _damage = new();
    private int _reported;

    public WrongShapeWarning(ILogger? log) => _log = log;

    /// <summary>
    /// Call first in the store's save (2026-12-12). Every report below means the read left something behind;
    /// the file is set aside before the save replaces it (<see cref="StoreAside"/>). The log latch above does
    /// not apply: each damaged read is noted, only the line is said once.
    /// </summary>
    public void BeforeSave(string path) => _damage.BeforeSave(path, _log);

    public void Report(string path, string treatedAs)
    {
        _damage.Note(path);
        if (Interlocked.Exchange(ref _reported, 1) == 0)
        {
            _log?.LogWarning("{File} parsed but has the wrong shape; treating it as {TreatedAs}.", Path.GetFileName(path), treatedAs);
        }
    }

    /// <summary>
    /// A file that is not JSON. Same latch and the same rule as <see cref="Report"/>: the file name, never
    /// the path, never the content. It read as empty before this existed, and said nothing.
    /// </summary>
    public void ReportUnreadable(string path, string treatedAs)
    {
        _damage.Note(path);
        if (Interlocked.Exchange(ref _reported, 1) == 0)
        {
            _log?.LogWarning("{File} could not be read as JSON; treating it as {TreatedAs}.", Path.GetFileName(path), treatedAs);
        }
    }

    /// <summary>
    /// A file whose container was fine but whose rows were not: the bad rows were dropped, the rest kept.
    /// Same once-per-instance latch as <see cref="Report"/>, because the file keeps those rows until the next
    /// save rewrites it without them and every read in between would say it again.
    /// </summary>
    public void ReportDropped(string path, int dropped)
    {
        if (dropped > 0) _damage.Note(path);
        if (dropped > 0 && Interlocked.Exchange(ref _reported, 1) == 0)
        {
            _log?.LogWarning("{File} had {Dropped} unusable row(s); they were dropped and the rest kept.", Path.GetFileName(path), dropped);
        }
    }
}
