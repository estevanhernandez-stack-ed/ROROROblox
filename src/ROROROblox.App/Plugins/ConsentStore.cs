using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using ROROROblox.Core;

namespace ROROROblox.App.Plugins;

/// <summary>
/// DPAPI-encrypted (per-user, per-machine) store of plugin consent records.
/// Mirrors the AccountStore pattern: a JSON list, encrypted with
/// <c>ProtectedData.Protect(..., DataProtectionScope.CurrentUser)</c>.
/// On tamper / decryption failure, returns an empty list (so a stray file
/// can't crash plugin discovery).
/// </summary>
public sealed class ConsentStore
{
    private readonly string _filePath;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = false,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };

    private readonly ILogger<ConsentStore>? _log;
    private int _shapeReported;
    private readonly ROROROblox.Core.StoreDamage _damage = new();

    public ConsentStore(string filePath, ILogger<ConsentStore>? log = null)
    {
        _filePath = filePath ?? throw new ArgumentNullException(nameof(filePath));
        _log = log;
    }

    public async Task<IReadOnlyList<ConsentRecord>> ListAsync()
    {
        var records = await LoadAsync().ConfigureAwait(false);
        return records.Values.ToList();
    }

    /// <summary>
    /// Writes the plugin's consent record. <paramref name="installSource"/> is the install address the
    /// installer used; null keeps the one already stored (a grant that is not an install never forgets it).
    /// </summary>
    public async Task GrantAsync(string pluginId, IEnumerable<string> capabilities, string? installSource = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pluginId);
        var records = await LoadAsync().ConfigureAwait(false);
        records[pluginId] = new ConsentRecord
        {
            PluginId = pluginId,
            GrantedCapabilities = capabilities.Distinct().ToList(),
            AutostartEnabled = records.TryGetValue(pluginId, out var existing) && existing.AutostartEnabled,
            InstallSource = installSource ?? existing?.InstallSource,
        };
        await SaveAsync(records).ConfigureAwait(false);
    }

    public async Task RevokeAsync(string pluginId)
    {
        var records = await LoadAsync().ConfigureAwait(false);
        records.Remove(pluginId);
        await SaveAsync(records).ConfigureAwait(false);
    }

    public async Task SetAutostartAsync(string pluginId, bool enabled)
    {
        var records = await LoadAsync().ConfigureAwait(false);
        if (!records.TryGetValue(pluginId, out var existing))
        {
            throw new InvalidOperationException($"No consent record for plugin {pluginId}.");
        }
        records[pluginId] = existing with { AutostartEnabled = enabled };
        await SaveAsync(records).ConfigureAwait(false);
    }

    private async Task<Dictionary<string, ConsentRecord>> LoadAsync()
    {
        if (!File.Exists(_filePath))
        {
            return new Dictionary<string, ConsentRecord>();
        }

        byte[] decrypted;
        try
        {
            var encrypted = await File.ReadAllBytesAsync(_filePath).ConfigureAwait(false);
            decrypted = ProtectedData.Unprotect(encrypted, optionalEntropy: null, DataProtectionScope.CurrentUser);
        }
        catch (CryptographicException)
        {
            // Tampered, cut short, or another user's envelope. Every plugin asks again.
            Warn("{File} could not be decrypted; every plugin will ask for consent again.");
            return new Dictionary<string, ConsentRecord>();
        }

        // Record by record (the owner's ruling, 2026-12-12). One typed read of the whole list threw on a
        // record with a field of the wrong type, the catch returned nothing, and the next grant wrote a file
        // holding only that plugin, so every other plugin's record was gone for good.
        // RoRoRo writes these bytes itself, inside the envelope, so there is no byte order mark to strip.
        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(decrypted);
        }
        catch (JsonException)
        {
            Warn("{File} could not be read as JSON; every plugin will ask for consent again.");
            return new Dictionary<string, ConsentRecord>();
        }
        using var _ = doc;
        if (doc.RootElement.ValueKind != JsonValueKind.Array)
        {
            Warn("{File} parsed but has the wrong shape; every plugin will ask for consent again.");
            return new Dictionary<string, ConsentRecord>();
        }

        // One bad record (unreadable, null, no plugin id, no capability list, or an id that appears twice)
        // costs that plugin's record and nothing else. A dropped record means that plugin asks for consent
        // again: the safe direction, since consent is never granted by a record going missing.
        var kept = new Dictionary<string, ConsentRecord>(StringComparer.Ordinal);
        var dropped = 0;
        var doubtful = new HashSet<string>(StringComparer.Ordinal);
        foreach (var element in doc.RootElement.EnumerateArray())
        {
            ConsentRecord? record = null;
            if (element.ValueKind == JsonValueKind.Object)
            {
                try
                {
                    record = element.Deserialize<ConsentRecord>(JsonOptions);
                }
                catch (JsonException)
                {
                    // A field of the wrong type, or a required one missing. If the record still names a
                    // plugin, that plugin's other record is no longer believed either.
                    if (NamedPlugin(element) is { } named) doubtful.Add(named);
                }
            }

            if (record is null || record.PluginId is null || record.GrantedCapabilities is null)
            {
                dropped++;
            }
            else if (!kept.TryAdd(record.PluginId, record))
            {
                doubtful.Add(record.PluginId);
                dropped++;
            }
        }
        // Two records for one plugin cannot both be believed, and neither is a grant the user can be shown
        // to have made, so that plugin asks again. A record that names it and cannot be read counts as one.
        foreach (var id in doubtful)
        {
            if (kept.Remove(id)) dropped++;
        }
        if (dropped > 0) _damage.Note(_filePath);
        if (dropped > 0 && Interlocked.Exchange(ref _shapeReported, 1) == 0)
        {
            _log?.LogWarning("{File} had {Dropped} unusable row(s); they were dropped and the rest kept.", Path.GetFileName(_filePath), dropped);
        }
        return kept;
    }

    private static string? NamedPlugin(JsonElement record)
    {
        foreach (var property in record.EnumerateObject())
        {
            if (string.Equals(property.Name, nameof(ConsentRecord.PluginId), StringComparison.OrdinalIgnoreCase)
                && property.Value.ValueKind == JsonValueKind.String)
            {
                return property.Value.GetString();
            }
        }
        return null;
    }

    /// <summary>Once per store instance, the file name only: loads run on every consent check.</summary>
    private void Warn(string message)
    {
        _damage.Note(_filePath); // every Warn is a read that left the whole file behind
        if (Interlocked.Exchange(ref _shapeReported, 1) == 0)
        {
#pragma warning disable CA2254 // the three templates are constants in this file
            _log?.LogWarning(message, Path.GetFileName(_filePath));
#pragma warning restore CA2254
        }
    }

    private async Task SaveAsync(Dictionary<string, ConsentRecord> records)
    {
        // A read that left something behind sets the file aside first, still encrypted (the owner's ruling,
        // 2026-12-12): a record dropped here can be recovered by hand from the aside.
        _damage.BeforeSave(_filePath, _log);

        var json = JsonSerializer.SerializeToUtf8Bytes(records.Values.ToList(), JsonOptions);
        var encrypted = ProtectedData.Protect(json, optionalEntropy: null, DataProtectionScope.CurrentUser);
        Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);
        // Through a temp file and a rename: written in place, a save cut short left an envelope that does
        // not decrypt, and every plugin's record with it.
        var tempPath = _filePath + ".tmp";
        await File.WriteAllBytesAsync(tempPath, encrypted).ConfigureAwait(false);
        await AtomicFile.MoveAsync(tempPath, _filePath).ConfigureAwait(false);
    }
}

public sealed record ConsentRecord
{
    public required string PluginId { get; init; }
    public required IReadOnlyList<string> GrantedCapabilities { get; init; }
    public bool AutostartEnabled { get; init; }

    /// <summary>
    /// The install address exactly as the installer used it (trailing slash added). Null for a plugin
    /// installed before this field existed or dropped in by hand: that is "no update address", not damage.
    /// Lives only inside the DPAPI envelope, because a pasted address can carry a secret in its query
    /// string. Never logged.
    /// </summary>
    public string? InstallSource { get; init; }
}
