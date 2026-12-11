using System.Text;

namespace ROROROblox.Core.Diagnostics;

/// <summary>
/// Follows one Roblox client log from where the last read stopped, and returns the complete lines written
/// since. The 1.43.1 sign-in read stops at the first 64 KB of a log; a human check or a drop is written
/// hours in (session A, 2026-12-09: at line 1,862 of a 520 KB log).
///
/// <para>Read-only on Roblox's file. It is opened for each read with
/// <c>FileShare.ReadWrite | FileShare.Delete</c>, so the client can keep writing and Roblox can rotate the
/// log away while a read is in progress, and it is closed before the read returns. Nothing here writes,
/// renames, copies or deletes. A missing, locked or unreadable file is no lines, never an exception.</para>
///
/// <para>Not thread-safe: one follower belongs to one reader.</para>
/// </summary>
public sealed class ClientLogFollower
{
    /// <summary>The most one read takes. A log that is behind catches up over several reads.</summary>
    public const int MaxBytesPerRead = 256 * 1024;

    /// <summary>A line longer than this is dropped, not kept in memory. The longest measured marker line is under 500 bytes.</summary>
    internal const int MaxLineBytes = 512 * 1024;

    private const int TailProbeBytes = 8 * 1024;

    private readonly int _maxBytesPerRead;
    private byte[] _carry = Array.Empty<byte>();
    private bool _discardToNewline;

    public ClientLogFollower(string path)
        : this(path, MaxBytesPerRead)
    {
    }

    /// <summary>Test seam for the cap, so the fence test can show what a 64 KB reader misses.</summary>
    internal ClientLogFollower(string path, int maxBytesPerRead)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxBytesPerRead, 1);
        Path = path;
        _maxBytesPerRead = maxBytesPerRead;
    }

    public string Path { get; }

    /// <summary>Bytes of the file already consumed.</summary>
    public long Offset { get; private set; }

    /// <summary>True when the last read stopped at its cap with more of the file left to read.</summary>
    public bool Behind { get; private set; }

    /// <summary>
    /// The complete lines written since the last call, at most <see cref="MaxBytesPerRead"/> of file a call.
    /// An unfinished last line is held and returned whole once its end arrives. A file shorter than the
    /// offset (truncated or replaced) starts again from zero.
    /// </summary>
    public IReadOnlyList<string> ReadNew()
    {
        byte[] chunk;
        try
        {
            using var stream = OpenShared(Path);
            var length = stream.Length;
            if (length < Offset)
            {
                Offset = 0;
                _carry = Array.Empty<byte>();
                _discardToNewline = false;
            }

            var want = (int)Math.Min(length - Offset, _maxBytesPerRead);
            if (want <= 0)
            {
                Behind = false;
                return Array.Empty<string>();
            }

            stream.Seek(Offset, SeekOrigin.Begin);
            chunk = new byte[want];
            var read = 0;
            while (read < want)
            {
                var n = stream.Read(chunk, read, want - read);
                if (n == 0) break;
                read += n;
            }

            if (read < want)
            {
                Array.Resize(ref chunk, read);
            }

            Offset += read;
            Behind = Offset < length;
        }
        catch (FileNotFoundException)
        {
            Forget();
            return Array.Empty<string>();
        }
        catch (DirectoryNotFoundException)
        {
            Forget();
            return Array.Empty<string>();
        }
        catch (Exception)
        {
            // Locked, denied or failing: nothing this time, and the offset stands for the next read.
            return Array.Empty<string>();
        }

        return SplitLines(chunk);
    }

    /// <summary>
    /// The timestamp of the last complete line of a log, read from its tail, or false. A game client writes
    /// a line at least every 120.1 s (the longest gap in the seven game-client logs that ran over ten
    /// minutes, 2026-12-08 to 12-10), so this says whether a log is still being written without trusting
    /// the folder's last-write time, which Windows can update late for a file another process holds open.
    /// </summary>
    public static bool TryReadLastLineTime(string path, out DateTimeOffset atUtc)
    {
        atUtc = default;
        try
        {
            using var stream = OpenShared(path);
            var take = (int)Math.Min(stream.Length, TailProbeBytes);
            if (take <= 0)
            {
                return false;
            }

            stream.Seek(-take, SeekOrigin.End);
            var buffer = new byte[take];
            var read = 0;
            while (read < take)
            {
                var n = stream.Read(buffer, read, take - read);
                if (n == 0) break;
                read += n;
            }

            var lines = Encoding.UTF8.GetString(buffer, 0, read).Split('\n');
            for (var i = lines.Length - 1; i >= 0; i--)
            {
                if (ClientLogSignals.TryParseTime(lines[i], out atUtc))
                {
                    return true;
                }
            }
        }
        catch
        {
            // Unreadable is "cannot tell", which the caller treats as not live.
        }

        return false;
    }

    /// <summary>The one way this class opens Roblox's file: read access, and every other handle may write to it and delete it.</summary>
    internal static FileStream OpenShared(string path) =>
        new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);

    private void Forget()
    {
        Offset = 0;
        Behind = false;
        _carry = Array.Empty<byte>();
        _discardToNewline = false;
    }

    private IReadOnlyList<string> SplitLines(byte[] chunk)
    {
        var start = 0;
        if (_discardToNewline)
        {
            var end = Array.IndexOf(chunk, (byte)'\n');
            if (end < 0)
            {
                return Array.Empty<string>();
            }

            _discardToNewline = false;
            start = end + 1;
        }

        var lastNewline = Array.LastIndexOf(chunk, (byte)'\n');
        if (lastNewline < start)
        {
            // No line ended in this read: hold what there is, unless it is no line a client log writes.
            Hold(chunk, start);
            return Array.Empty<string>();
        }

        // Bytes, not characters, so a multi-byte character cut by the read boundary stays whole.
        var whole = new byte[_carry.Length + (lastNewline - start)];
        _carry.CopyTo(whole, 0);
        Array.Copy(chunk, start, whole, _carry.Length, lastNewline - start);
        _carry = Array.Empty<byte>();
        Hold(chunk, lastNewline + 1);

        var lines = Encoding.UTF8.GetString(whole).Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            lines[i] = lines[i].TrimEnd('\r');
        }

        return lines;
    }

    private void Hold(byte[] chunk, int from)
    {
        var add = chunk.Length - from;
        if (add <= 0)
        {
            return;
        }

        if (_carry.Length + add > MaxLineBytes)
        {
            _carry = Array.Empty<byte>();
            _discardToNewline = true;
            return;
        }

        var held = new byte[_carry.Length + add];
        _carry.CopyTo(held, 0);
        Array.Copy(chunk, from, held, _carry.Length, add);
        _carry = held;
    }
}
