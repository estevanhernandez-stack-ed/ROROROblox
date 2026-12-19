using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;

namespace ROROROblox.Core;

/// <summary>
/// JSON-file-backed implementation of <see cref="IFavoriteGameStore"/>. Plaintext (these are
/// preferences, not secrets). Atomic write via tmp-file + rename; thread-safe via
/// <see cref="SemaphoreSlim"/>. Same shape pattern as <see cref="AppSettings"/>.
/// </summary>
public sealed class FavoriteGameStore : IFavoriteGameStore, IDisposable
{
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

    /// <inheritdoc />
    public event EventHandler? DefaultChanged;

    public FavoriteGameStore() : this(DefaultPath()) { }

    public FavoriteGameStore(string filePath, ILogger<FavoriteGameStore>? log = null)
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
        return AppDataRoot.Combine("favorites.json");
    }

    public async Task<IReadOnlyList<FavoriteGame>> ListAsync()
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            var blob = await LoadAsync().ConfigureAwait(false);
            return blob.Favorites.ToList();
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<FavoriteGame?> GetDefaultAsync()
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            var blob = await LoadAsync().ConfigureAwait(false);
            return blob.Favorites.FirstOrDefault(f => f.IsDefault);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<FavoriteGame> AddAsync(long placeId, long universeId, string name, string thumbnailUrl)
    {
        if (placeId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(placeId), "placeId must be positive.");
        }
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Name must not be empty.", nameof(name));
        }

        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            var blob = await LoadAsync().ConfigureAwait(false);

            // Replace if already exists, preserving IsDefault flag.
            var existingIndex = blob.Favorites.FindIndex(f => f.PlaceId == placeId);
            var isDefault = blob.Favorites.Count == 0
                || (existingIndex >= 0 && blob.Favorites[existingIndex].IsDefault);

            // LocalName survives re-add (spec §8) — preserve the existing local nickname
            // when the user's add path runs against an already-saved placeId.
            var preservedLocalName = existingIndex >= 0 ? blob.Favorites[existingIndex].LocalName : null;

            var updated = new FavoriteGame(
                PlaceId: placeId,
                UniverseId: universeId,
                Name: name,
                ThumbnailUrl: thumbnailUrl ?? string.Empty,
                IsDefault: isDefault,
                AddedAt: existingIndex >= 0 ? blob.Favorites[existingIndex].AddedAt : DateTimeOffset.UtcNow,
                LocalName: preservedLocalName);

            if (existingIndex >= 0)
            {
                blob.Favorites[existingIndex] = updated;
            }
            else
            {
                blob.Favorites.Add(updated);
            }

            await SaveAsync(blob).ConfigureAwait(false);
            return updated;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task RemoveAsync(long placeId)
    {
        bool removedDefault = false;
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            var blob = await LoadAsync().ConfigureAwait(false);
            var index = blob.Favorites.FindIndex(f => f.PlaceId == placeId);
            if (index < 0)
            {
                return;
            }

            removedDefault = blob.Favorites[index].IsDefault;
            blob.Favorites.RemoveAt(index);

            await SaveAsync(blob).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }

        if (removedDefault)
        {
            // Zero-default is the intended post-state (no auto-promotion — spec §3); the event
            // just tells subscribers the default changed.
            DefaultChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public async Task SetDefaultAsync(long placeId)
    {
        bool changed = false;
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            var blob = await LoadAsync().ConfigureAwait(false);
            if (!blob.Favorites.Any(f => f.PlaceId == placeId))
            {
                throw new KeyNotFoundException($"Favorite with placeId {placeId} not found.");
            }

            // No-op short-circuit: if the requested default is already the default, skip the
            // write AND skip the event fire. Lets subscribers treat each event as a real change.
            var alreadyDefault = blob.Favorites.Any(f => f.PlaceId == placeId && f.IsDefault);
            if (alreadyDefault)
            {
                return;
            }

            for (var i = 0; i < blob.Favorites.Count; i++)
            {
                blob.Favorites[i] = blob.Favorites[i] with { IsDefault = blob.Favorites[i].PlaceId == placeId };
            }

            await SaveAsync(blob).ConfigureAwait(false);
            changed = true;
        }
        finally
        {
            _gate.Release();
        }

        if (changed)
        {
            // Fire outside the gate so subscribers can re-enter the store without deadlocking.
            DefaultChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public async Task ClearDefaultAsync()
    {
        bool changed = false;
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            var blob = await LoadAsync().ConfigureAwait(false);
            if (!blob.Favorites.Any(f => f.IsDefault))
            {
                return; // zero-default already -> no write, no event
            }

            for (var i = 0; i < blob.Favorites.Count; i++)
            {
                blob.Favorites[i] = blob.Favorites[i] with { IsDefault = false };
            }

            await SaveAsync(blob).ConfigureAwait(false);
            changed = true;
        }
        finally
        {
            _gate.Release();
        }

        if (changed)
        {
            DefaultChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public async Task UpdateLocalNameAsync(long placeId, string? localName)
    {
        // Trim + collapse empty/whitespace to null. Effective reset on empty input.
        var normalized = string.IsNullOrWhiteSpace(localName) ? null : localName.Trim();

        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            var blob = await LoadAsync().ConfigureAwait(false);
            var index = blob.Favorites.FindIndex(f => f.PlaceId == placeId);
            if (index < 0)
            {
                throw new KeyNotFoundException($"Favorite with placeId {placeId} not found.");
            }
            if (string.Equals(blob.Favorites[index].LocalName, normalized, StringComparison.Ordinal))
            {
                return; // no-op write avoidance
            }
            blob.Favorites[index] = blob.Favorites[index] with { LocalName = normalized };
            await SaveAsync(blob).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<FavoritesBlob> LoadAsync()
    {
        if (!File.Exists(_filePath))
        {
            return new FavoritesBlob(Version: 1, Favorites: []);
        }

        byte[] bytes;
        try
        {
            bytes = await File.ReadAllBytesAsync(_filePath).ConfigureAwait(false);
        }
        catch (IOException)
        {
            return new FavoritesBlob(Version: 1, Favorites: []);
        }

        if (bytes.Length == 0)
        {
            return new FavoritesBlob(Version: 1, Favorites: []);
        }

        // Row by row, not one typed pass over the file: a row that is not an object, or one with a
        // field of the wrong type, used to throw here and take every saved game with it (2026-12-11).
        var read = StoreShape.ReadListFile<FavoriteGame>(bytes, "favorites", JsonOptions);
        switch (read.State)
        {
            case ListFileState.Unreadable:
                // Not JSON. Empty rather than fail; the user can re-add. Said once, where it used to be silent.
                _shape.ReportUnreadable(_filePath, "empty");
                return new FavoritesBlob(Version: 1, Favorites: []);
            case ListFileState.NoList:
                // The literal null, a missing list, or a list that is not a list: no rows to keep.
                _shape.Report(_filePath, "empty");
                return new FavoritesBlob(Version: 1, Favorites: []);
        }

        // One bad row (unreadable, null, or no name) costs that row, not the file.
        var good = StoreShape.GoodRows(read.Rows, out var refused, f => f.Name is not null);
        _shape.ReportDropped(_filePath, read.Dropped + refused);
        return new FavoritesBlob(Version: read.Version ?? 1, Favorites: good);
    }

    private async Task SaveAsync(FavoritesBlob blob)
    {
        // A read that left something behind sets the file aside first (2026-12-12).
        _shape.BeforeSave(_filePath);

        var directory = Path.GetDirectoryName(_filePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var bytes = JsonSerializer.SerializeToUtf8Bytes(blob, JsonOptions);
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

    private sealed record FavoritesBlob(int Version, List<FavoriteGame> Favorites);
}
