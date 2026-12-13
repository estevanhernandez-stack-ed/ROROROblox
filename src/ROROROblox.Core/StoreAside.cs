using System.IO;
using Microsoft.Extensions.Logging;

namespace ROROROblox.Core;

/// <summary>
/// The length and last-write time of a store file as it was read: enough to tell, at the next save, that
/// the file on disk is still the one whose read left something behind.
/// </summary>
public readonly record struct FileStamp(long Length, DateTime LastWriteUtc)
{
    /// <summary>The file's stamp now, or null when it cannot be read (gone, or no access).</summary>
    public static FileStamp? Of(string path)
    {
        try
        {
            var info = new FileInfo(path);
            return info.Exists ? new FileStamp(info.Length, info.LastWriteTimeUtc) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}

/// <summary>
/// Sets a store file aside before a save replaces it, when the last read of it could not use all of it
/// (the owner's ruling, 2026-12-12; spec <c>docs/cart-runs/2026-12-12-store-damage-aside/aside-spec.md</c>).
/// Every non-vault store reads a damaged file as far as it can and saves over it on the next write; without
/// this, whatever the read left behind was gone at that save. The file becomes
/// <c>&lt;file&gt;.corrupt-&lt;yyyyMMdd-HHmmss&gt;</c> in UTC, the stamp <c>AccountStore</c> uses for the vault, and RoRoRo
/// never reads or deletes it. The aside sits beside the store's own file, so its path comes from
/// <see cref="AppDataRoot"/> through the store and adds no new data-folder site.
/// </summary>
public static class StoreAside
{
    /// <summary>
    /// Moves <paramref name="path"/> aside when it is still the file stamped <paramref name="seen"/>. Returns
    /// the aside's file name, or null when nothing was set aside (the file is gone, or was replaced since the
    /// read). A file that cannot be moved (held open elsewhere) is copied instead; one that cannot be copied
    /// either throws <see cref="IOException"/>, so the caller's save does not go ahead and nothing is lost.
    /// Logs once per call at Warning with file names only, never a path or content.
    /// </summary>
    public static string? SetAside(string path, FileStamp seen, ILogger? log, DateTimeOffset? now = null)
    {
        if (FileStamp.Of(path) != seen)
        {
            return null; // gone, or someone replaced it since the read: theirs, not ours to move
        }

        var stamp = (now ?? DateTimeOffset.UtcNow).UtcDateTime.ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture);
        var aside = $"{path}.corrupt-{stamp}";
        for (var n = 2; File.Exists(aside); n++)
        {
            aside = $"{path}.corrupt-{stamp}-{n}";
        }

        try
        {
            File.Move(path, aside);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            try
            {
                File.Copy(path, aside);
            }
            catch (Exception copyEx) when (copyEx is IOException or UnauthorizedAccessException)
            {
                log?.LogWarning("{File} could not be read in full and could not be set aside; it was not saved over.", Path.GetFileName(path));
                throw new IOException($"{Path.GetFileName(path)} could not be set aside before saving.", copyEx);
            }
        }

        log?.LogWarning("{File} could not be read in full; it was set aside as {Aside} before saving.", Path.GetFileName(path), Path.GetFileName(aside));
        return Path.GetFileName(aside);
    }
}

/// <summary>
/// What one store instance knows about its file's damage between a read and the next save: the stamp of a
/// read that left something behind, and whether this run has already set the file aside (once per file per
/// run: after the save the file is whole, so a second aside would need new damage).
/// </summary>
public sealed class StoreDamage
{
    private readonly object _gate = new();
    private FileStamp? _seen;
    private bool _setAside;

    /// <summary>A read of <paramref name="path"/> could not use all of it.</summary>
    public void Note(string path)
    {
        var stamp = FileStamp.Of(path);
        lock (_gate)
        {
            if (!_setAside) _seen = stamp;
        }
    }

    /// <summary>Call first in a save. Sets the file aside when a read left something behind; see <see cref="StoreAside.SetAside"/>.</summary>
    public void BeforeSave(string path, ILogger? log)
    {
        FileStamp seen;
        lock (_gate)
        {
            if (_setAside || _seen is not { } s) return;
            seen = s;
        }
        var aside = StoreAside.SetAside(path, seen, log);
        lock (_gate)
        {
            _seen = null;
            _setAside |= aside is not null;
        }
    }
}
