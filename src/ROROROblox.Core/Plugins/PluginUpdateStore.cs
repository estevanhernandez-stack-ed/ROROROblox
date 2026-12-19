using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;

namespace ROROROblox.Core.Plugins;

/// <summary>What the last check of one installed plugin learned. No address: that stays in <c>consent.dat</c>.</summary>
public sealed class PluginUpdateRow
{
    /// <summary>When the check ran, UTC. A row without a real time is not a row.</summary>
    public DateTimeOffset CheckedAtUtc { get; set; }

    /// <summary>The newest version the address has named, when a manifest for this plugin was read.</summary>
    public string? SeenVersion { get; set; }

    /// <summary>One of <see cref="PluginUpdateStore.Outcomes"/>.</summary>
    public string? Outcome { get; set; }

    /// <summary>
    /// The RoRoRo version the newer manifest asks for, kept only for a <c>needs-newer-rororo</c> row so the
    /// Plugins window can say which version unlocks the update. Additive (1.45): an older file has none.
    /// </summary>
    public string? MinHostVersion { get; set; }
}

/// <summary>
/// <c>plugin-updates.json</c>: per plugin id, when it was last checked, the newest version seen and what
/// the check came to (design section 2). Plain JSON; the install address is never in it. A missing or
/// unreadable file means "never checked", and the next check writes it again. Read row by row through
/// <see cref="StoreShape"/>: a bad row costs that row, a bad file costs the file, and either is said once
/// at Warning with the file name only. A read that left something behind sets the file aside before the next
/// save replaces it (<see cref="StoreAside"/>).
/// </summary>
public sealed class PluginUpdateStore : IDisposable
{
    public const string FileName = "plugin-updates.json";

    public const string Current = "current";
    public const string Newer = "newer";
    public const string NeedsNewerRororo = "needs-newer-rororo";
    public const string Unreachable = "unreachable";
    public const string NotThisPlugin = "not-this-plugin";
    public const string Unreadable = "unreadable";

    /// <summary>The six outcomes a row may name, as written to the file.</summary>
    public static readonly IReadOnlyList<string> Outcomes =
        [Current, Newer, NeedsNewerRororo, Unreachable, NotThisPlugin, Unreadable];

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

    /// <summary>
    /// Raised after a row was written or removed (never when nothing changed), on the thread that wrote it
    /// and after the store's lock is released. A handler may read the store; it must not block the writer.
    /// </summary>
    public event EventHandler? Changed;

    public PluginUpdateStore() : this(DefaultPath()) { }

    public PluginUpdateStore(string filePath, ILogger<PluginUpdateStore>? log = null)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            throw new ArgumentException("File path must not be empty.", nameof(filePath));
        }
        _filePath = filePath;
        _shape = new WrongShapeWarning(log);
    }

    public static string DefaultPath() => AppDataRoot.Combine(FileName);

    /// <summary>Every usable row, by plugin id. Empty when the file is missing, unreadable or holds no rows.</summary>
    public async Task<IReadOnlyDictionary<string, PluginUpdateRow>> ReadAsync()
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            return await LoadAsync().ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Writes the row for <paramref name="pluginId"/>, keeping every other usable row.</summary>
    public async Task SaveRowAsync(string pluginId, PluginUpdateRow row)
    {
        if (string.IsNullOrWhiteSpace(pluginId))
        {
            throw new ArgumentException("Plugin id must not be empty.", nameof(pluginId));
        }
        ArgumentNullException.ThrowIfNull(row);

        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            var rows = new Dictionary<string, PluginUpdateRow>(await LoadAsync().ConfigureAwait(false), StringComparer.Ordinal)
            {
                [pluginId] = row,
            };
            await SaveAsync(rows).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
        RaiseChanged();
    }

    /// <summary>Drops the row for <paramref name="pluginId"/> (an uninstall, or a notice answered). No write when there is none.</summary>
    public async Task RemoveRowAsync(string pluginId)
    {
        var removed = false;
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            var rows = new Dictionary<string, PluginUpdateRow>(await LoadAsync().ConfigureAwait(false), StringComparer.Ordinal);
            if (rows.Remove(pluginId))
            {
                await SaveAsync(rows).ConfigureAwait(false);
                removed = true;
            }
        }
        finally
        {
            _gate.Release();
        }
        if (removed)
        {
            RaiseChanged();
        }
    }

    private void RaiseChanged()
    {
        try { Changed?.Invoke(this, EventArgs.Empty); }
        catch (Exception) { /* a listener's failure never costs a write that already landed */ }
    }

    private static bool IsUsable(PluginUpdateRow row) =>
        row.CheckedAtUtc != default
        && row.Outcome is not null
        && Outcomes.Contains(row.Outcome, StringComparer.Ordinal);

    private async Task<IReadOnlyDictionary<string, PluginUpdateRow>> LoadAsync()
    {
        var empty = new Dictionary<string, PluginUpdateRow>(StringComparer.Ordinal);
        byte[] bytes;
        try
        {
            if (!File.Exists(_filePath))
            {
                return empty; // never checked
            }
            bytes = await File.ReadAllBytesAsync(_filePath).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return empty; // unreadable: never checked
        }

        if (bytes.Length == 0)
        {
            return empty;
        }

        var doc = StoreShape.TryParseDocument(bytes);
        if (doc is null)
        {
            _shape.ReportUnreadable(_filePath, "never checked");
            return empty;
        }

        using (doc)
        {
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("plugins", out var plugins)
                || plugins.ValueKind != JsonValueKind.Object)
            {
                _shape.Report(_filePath, "never checked");
                return empty;
            }

            var dropped = 0;
            var read = StoreShape.ReadMapEntries<string, PluginUpdateRow>(plugins, StoreShape.StringKey, JsonOptions, ref dropped);
            var kept = StoreShape.GoodEntries(read, out var refused, IsUsable);
            _shape.ReportDropped(_filePath, dropped + refused);
            return new Dictionary<string, PluginUpdateRow>(kept, StringComparer.Ordinal);
        }
    }

    private async Task SaveAsync(Dictionary<string, PluginUpdateRow> rows)
    {
        // A read that left something behind sets the file aside first (2026-12-12).
        _shape.BeforeSave(_filePath);

        var directory = Path.GetDirectoryName(_filePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var bytes = JsonSerializer.SerializeToUtf8Bytes(new Blob { Plugins = rows }, JsonOptions);
        var tempPath = _filePath + ".tmp";
        await File.WriteAllBytesAsync(tempPath, bytes).ConfigureAwait(false);
        await AtomicFile.MoveAsync(tempPath, _filePath).ConfigureAwait(false);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }
        _disposed = true;
        _gate.Dispose();
    }

    private sealed class Blob
    {
        public int Version { get; set; } = 1;
        public Dictionary<string, PluginUpdateRow> Plugins { get; set; } = new(StringComparer.Ordinal);
    }
}
