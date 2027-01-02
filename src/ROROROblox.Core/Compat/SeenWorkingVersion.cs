using System.IO;
using ROROROblox.Core.KnownIssues;

namespace ROROROblox.Core.Compat;

/// <summary>
/// The newest Roblox version this PC has seen work: a client launched here joined a game on it.
/// </summary>
public interface ISeenWorkingVersion
{
    /// <summary>The recorded version, or <c>null</c> when nothing usable is recorded.</summary>
    Version? Read();

    /// <summary>Records <paramref name="version"/> when it is higher than the recorded one.</summary>
    void Record(Version version);
}

/// <summary>
/// <see cref="ISeenWorkingVersion"/> over one line of text, <c>roblox-seen-working.txt</c> in the data
/// folder. It is cache-like: a file that does not parse reads as none and is not set aside, and a save
/// that fails is dropped. Either costs one sentence showing again.
/// </summary>
public sealed class SeenWorkingVersion : ISeenWorkingVersion
{
    private const string FileName = "roblox-seen-working.txt";

    private readonly string? _path;
    private readonly object _gate = new();

    public SeenWorkingVersion(string? path = null) => _path = path;

    public static string DefaultPath() => AppDataRoot.Combine(FileName);

    private string FilePath => _path ?? DefaultPath();

    public Version? Read()
    {
        lock (_gate)
        {
            return ReadUnlocked();
        }
    }

    public void Record(Version version)
    {
        ArgumentNullException.ThrowIfNull(version);

        lock (_gate)
        {
            if (ReadUnlocked() is { } stored && version <= stored)
            {
                return;
            }

            try
            {
                var path = FilePath;
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                var temp = path + ".tmp";
                File.WriteAllText(temp, version.ToString());
                AtomicFile.Move(temp, path);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Dropped: the next join records it again.
            }
        }
    }

    private Version? ReadUnlocked()
    {
        try
        {
            var path = FilePath;
            return File.Exists(path) && RobloxVersion.TryParseInstalled(File.ReadAllText(path).Trim(), out var version)
                ? version
                : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
