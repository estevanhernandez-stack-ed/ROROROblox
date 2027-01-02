using System.IO;

namespace ROROROblox.Core.Diagnostics;

/// <summary>
/// Finds <c>RobloxPlayerInstaller.exe</c> in the version folder the <c>roblox-player</c> handler
/// points at.
/// <para>
/// <b>Spike-dependent (2027-01-01).</b> The file is in the current version folder, but no spike has
/// confirmed that starting it with no arguments updates Roblox. If it does not, the file name changes
/// here and the arguments change in <see cref="RobloxUpdater"/>'s one start call.
/// </para>
/// </summary>
public sealed class RobloxInstallerLocator
{
    internal const string InstallerFileName = "RobloxPlayerInstaller.exe";

    private readonly Func<string?> _handlerPlayerPath;

    /// <param name="handlerPlayerPath">
    /// The handler's player binary path. Defaults to the compat checker's handler read.
    /// </param>
    public RobloxInstallerLocator(Func<string?>? handlerPlayerPath = null)
        => _handlerPlayerPath = handlerPlayerPath ?? RobloxCompatChecker.GetHandlerExePath;

    /// <summary>The installer's full path, or <c>null</c> when Roblox is not installed. Never throws.</summary>
    public string? Find()
    {
        try
        {
            var folder = Path.GetDirectoryName(_handlerPlayerPath());
            if (string.IsNullOrEmpty(folder))
            {
                return null;
            }

            var installer = Path.Combine(folder, InstallerFileName);
            return File.Exists(installer) ? installer : null;
        }
        catch
        {
            // Registry or disk trouble reads the same as "nothing to start".
            return null;
        }
    }
}
