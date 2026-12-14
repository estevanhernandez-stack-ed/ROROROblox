using ROROROblox.Core.Plugins;

namespace ROROROblox.App.Plugins;

/// <summary>One installed plugin whose stored check says a newer version is out.</summary>
internal sealed record PluginUpdateNotice(string PluginId, string Name, string InstalledVersion, string NewVersion);

/// <summary>What the main window's "Plugin update" button reads: the plugins with a newer version, and a signal when that changes.</summary>
internal interface IPluginUpdateNotices
{
    /// <summary>Raised on any thread when the stored checks changed (a scheduler pass, an install, an update, a remove).</summary>
    event EventHandler? Changed;

    /// <summary>Installed plugins whose stored outcome is <c>newer</c>, by name. Reads the store and the installed list; no network.</summary>
    Task<IReadOnlyList<PluginUpdateNotice>> GetAsync();
}

/// <summary>
/// Joins <c>plugin-updates.json</c> to the installed plugins (1.45). A row for a plugin that is gone, or one whose
/// version on disk has caught up with the version seen, is not a notice. The change signal is the store's own
/// <see cref="PluginUpdateStore.Changed"/>, so the one writer path (scheduler, install, update, remove) is the
/// only thing the button needs to hear.
/// </summary>
internal sealed class PluginUpdateNotices : IPluginUpdateNotices, IDisposable
{
    private readonly PluginUpdateStore _store;
    private readonly Func<Task<IReadOnlyList<InstalledPlugin>>> _installed;

    public PluginUpdateNotices(PluginUpdateStore store, Func<Task<IReadOnlyList<InstalledPlugin>>> installed)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _installed = installed ?? throw new ArgumentNullException(nameof(installed));
        _store.Changed += OnStoreChanged;
    }

    public event EventHandler? Changed;

    public async Task<IReadOnlyList<PluginUpdateNotice>> GetAsync()
    {
        var rows = await _store.ReadAsync().ConfigureAwait(false);
        if (!rows.Values.Any(r => r.Outcome == PluginUpdateStore.Newer))
        {
            return [];
        }

        var installed = await _installed().ConfigureAwait(false);
        var notices = new List<PluginUpdateNotice>();
        foreach (var plugin in installed)
        {
            if (rows.TryGetValue(plugin.Manifest.Id, out var row)
                && row.Outcome == PluginUpdateStore.Newer
                && !string.IsNullOrWhiteSpace(row.SeenVersion)
                && PluginVersion.IsNewer(row.SeenVersion, plugin.Manifest.Version))
            {
                notices.Add(new PluginUpdateNotice(
                    plugin.Manifest.Id, plugin.Manifest.Name, plugin.Manifest.Version, row.SeenVersion));
            }
        }
        return notices.OrderBy(n => n.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    private void OnStoreChanged(object? sender, EventArgs e) => Changed?.Invoke(this, EventArgs.Empty);

    public void Dispose() => _store.Changed -= OnStoreChanged;
}
