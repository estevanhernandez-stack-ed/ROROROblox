using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace ROROROblox.Core.StreamerMode;

/// <summary>
/// Persists friend fake-identities to a JSON file. NOT a secret store — never put a cookie here.
/// Account identities live on the DPAPI-backed Account record instead (see AccountStore).
/// </summary>
public sealed class FileStreamerIdentityStore : IStreamerIdentityStore
{
    private readonly string _path;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public FileStreamerIdentityStore() : this(DefaultPath()) { }

    private readonly WrongShapeWarning _shape;

    public FileStreamerIdentityStore(string path, ILogger<FileStreamerIdentityStore>? log = null)
    {
        _path = path;
        _shape = new WrongShapeWarning(log);
    }

    public static string DefaultPath() => AppDataRoot.Combine("streamer-identities.dat");

    public async Task<IReadOnlyDictionary<string, StreamerIdentity>> LoadAllAsync()
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (!File.Exists(_path)) return new Dictionary<string, StreamerIdentity>();
            var json = await File.ReadAllTextAsync(_path).ConfigureAwait(false);
            return ParseOrEmpty(json);
        }
        catch
        {
            return new Dictionary<string, StreamerIdentity>(); // corrupt file must not brick startup
        }
        finally { _gate.Release(); }
    }

    // One entry at a time (2026-12-12). It was one typed read of the whole map, so an entry with a field of
    // the wrong type threw, and both callers caught it and returned an empty map: the next save then wrote
    // one entry over every friend's invented name. Now an entry that is not an object, holds a field of the
    // wrong type, or (a struct row reads {} as null names) is missing a name, is dropped and counted, and
    // the good entries are kept. A root that is not a map is a wrong shape and reads as empty; a file that
    // is not JSON reads as empty too, and says so once. ReadAllText takes a byte order mark off.
    private Dictionary<string, StreamerIdentity> ParseOrEmpty(string json)
    {
        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(json);
        }
        catch (JsonException)
        {
            _shape.ReportUnreadable(_path, "empty");
            return new Dictionary<string, StreamerIdentity>();
        }
        using (doc)
        {
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                _shape.Report(_path, "empty");
                return new Dictionary<string, StreamerIdentity>();
            }
            var kept = new Dictionary<string, StreamerIdentity>();
            var dropped = 0;
            foreach (var entry in root.EnumerateObject())
            {
                StreamerIdentity? value = null;
                if (entry.Value.ValueKind == JsonValueKind.Object)
                {
                    try
                    {
                        value = entry.Value.Deserialize<StreamerIdentity>();
                    }
                    catch (JsonException)
                    {
                        // A field of the wrong type: this friend's name, nobody else's.
                    }
                }
                if (value is { FakeName: not null, FakeAvatarId: not null } identity) { kept[entry.Name] = identity; }
                else { dropped++; }
            }
            _shape.ReportDropped(_path, dropped);
            return kept;
        }
    }

    public async Task SaveAsync(string key, StreamerIdentity identity)
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            var map = await ReadExistingOrEmptyAsync().ConfigureAwait(false);
            map[key] = identity;
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            // Through a temp file and a rename, as every other plain store saves: written in place, a save
            // cut short left half a file, which read as empty, which the next save replaced with one entry.
            // A read that left something behind sets the file aside first (2026-12-12).
            _shape.BeforeSave(_path);
            var tempPath = _path + ".tmp";
            await File.WriteAllTextAsync(tempPath, JsonSerializer.Serialize(map)).ConfigureAwait(false);
            await AtomicFile.MoveAsync(tempPath, _path).ConfigureAwait(false);
        }
        finally { _gate.Release(); }
    }

    /// <summary>
    /// Read-merge base for <see cref="SaveAsync"/>. Symmetric with <see cref="LoadAllAsync"/>:
    /// a missing, corrupt, or partial file degrades to a fresh empty map so a garbage
    /// streamer-identities.dat gets overwritten cleanly instead of throwing forever.
    /// Caller holds the gate.
    /// </summary>
    private async Task<Dictionary<string, StreamerIdentity>> ReadExistingOrEmptyAsync()
    {
        if (!File.Exists(_path)) return new Dictionary<string, StreamerIdentity>();
        try
        {
            var json = await File.ReadAllTextAsync(_path).ConfigureAwait(false);
            return ParseOrEmpty(json);
        }
        catch
        {
            return new Dictionary<string, StreamerIdentity>(); // corrupt/partial file → start fresh
        }
    }
}
