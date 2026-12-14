using System.IO;

namespace ROROROblox.App.Plugins;

/// <summary>
/// Disk-scanned + in-memory list of installed plugins. Default plugins root:
/// <c>%LOCALAPPDATA%\ROROROblox\plugins\</c>. Pairs each on-disk manifest with
/// the user's consent record (or an empty default).
/// </summary>
public sealed class PluginRegistry
{
    public static string DefaultPluginsRoot => ROROROblox.Core.AppDataRoot.Combine("plugins");

    private readonly string _pluginsRoot;
    private readonly ConsentStore _consentStore;

    public PluginRegistry(string pluginsRoot, ConsentStore consentStore)
    {
        _pluginsRoot = pluginsRoot ?? throw new ArgumentNullException(nameof(pluginsRoot));
        _consentStore = consentStore ?? throw new ArgumentNullException(nameof(consentStore));
    }

    public async Task<IReadOnlyList<InstalledPlugin>> ScanAsync()
    {
        if (!Directory.Exists(_pluginsRoot))
        {
            return Array.Empty<InstalledPlugin>();
        }

        var consentByPluginId = (await _consentStore.ListAsync().ConfigureAwait(false))
            .ToDictionary(r => r.PluginId, StringComparer.Ordinal);

        var plugins = new List<InstalledPlugin>();
        foreach (var dir in Directory.EnumerateDirectories(_pluginsRoot))
        {
            // The siblings an update works in. Never a plugin of their own.
            if (IsUpdateSibling(dir))
            {
                continue;
            }
            var manifestPath = Path.Combine(dir, "manifest.json");
            if (!File.Exists(manifestPath))
            {
                continue;
            }
            try
            {
                var json = await File.ReadAllTextAsync(manifestPath).ConfigureAwait(false);
                var manifest = PluginManifest.Parse(json);
                var consent = consentByPluginId.TryGetValue(manifest.Id, out var existing)
                    ? existing
                    : new ConsentRecord
                    {
                        PluginId = manifest.Id,
                        GrantedCapabilities = Array.Empty<string>(),
                        AutostartEnabled = false,
                    };
                plugins.Add(new InstalledPlugin
                {
                    Manifest = manifest,
                    InstallDir = dir,
                    Consent = consent,
                });
            }
            catch (PluginManifestException)
            {
                // Skip malformed manifests; surface in logs at the caller.
                continue;
            }
        }
        return plugins;
    }

    private static bool IsUpdateSibling(string dir)
    {
        var name = Path.GetFileName(dir);
        return name.EndsWith(PluginInstaller.IncomingSuffix, StringComparison.OrdinalIgnoreCase)
            || name.EndsWith(PluginInstaller.PreviousSuffix, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Startup clean-up of what an interrupted update left behind: every <c>.incoming</c> folder is
    /// deleted. A <c>.previous</c> folder is deleted too, except when its plugin's own folder is gone:
    /// that is a crash between the two renames, and the old version is renamed back instead of lost.
    /// Returns how many folders it dealt with. Never throws.
    /// </summary>
    public int CleanUpdateLeftovers()
    {
        var handled = 0;
        try
        {
            if (!Directory.Exists(_pluginsRoot)) return 0;
            foreach (var dir in Directory.EnumerateDirectories(_pluginsRoot).ToList())
            {
                if (!IsUpdateSibling(dir)) continue;
                try
                {
                    var isPrevious = dir.EndsWith(PluginInstaller.PreviousSuffix, StringComparison.OrdinalIgnoreCase);
                    if (isPrevious)
                    {
                        var home = dir[..^PluginInstaller.PreviousSuffix.Length];
                        if (!Directory.Exists(home))
                        {
                            Directory.Move(dir, home);
                            handled++;
                            continue;
                        }
                    }
                    Directory.Delete(dir, recursive: true);
                    handled++;
                }
                catch
                {
                    // Locked or unreadable: leave it for the next start.
                }
            }
        }
        catch
        {
            // A broken plugins folder must never break startup.
        }
        return handled;
    }
}
