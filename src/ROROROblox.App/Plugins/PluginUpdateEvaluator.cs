using System.Text;
using Microsoft.Extensions.Logging;
using ROROROblox.Core.Plugins;

namespace ROROROblox.App.Plugins;

/// <summary>What one check of an installed plugin's address came to (design section 3).</summary>
public enum PluginUpdateOutcome
{
    Current,
    Newer,
    NeedsNewerRororo,
    Unreachable,
    NotThisPlugin,
    Unreadable,
}

/// <summary>The seam the scheduler reads through, so a test supplies a stub and no request is ever made.</summary>
public interface IPluginUpdateReader
{
    Task<PluginUpdateResult> CheckAsync(string pluginId, string installedVersion, string address, CancellationToken ct = default);
}

/// <param name="Outcome">One of the six outcomes.</param>
/// <param name="SeenVersion">The version the address named, when the manifest was read and was this plugin.</param>
/// <param name="MinHostVersion">The RoRoRo version the newer manifest asks for; set only with <see cref="PluginUpdateOutcome.NeedsNewerRororo"/>.</param>
public sealed record PluginUpdateResult(PluginUpdateOutcome Outcome, string? SeenVersion, string? MinHostVersion = null);

/// <summary>
/// Reads an installed plugin's manifest from its stored address and names what it found. Core fetches
/// the capped bytes (<see cref="ManifestProbe"/>); the parse and every comparison live here. A failure
/// is logged at Debug with the plugin id and the outcome, never the address.
/// </summary>
public sealed class PluginUpdateEvaluator : IPluginUpdateReader
{
    private readonly ManifestProbe _probe;
    private readonly Version _hostVersion;
    private readonly ILogger<PluginUpdateEvaluator>? _log;

    public PluginUpdateEvaluator(ManifestProbe probe, Version hostVersion, ILogger<PluginUpdateEvaluator>? log = null)
    {
        _probe = probe ?? throw new ArgumentNullException(nameof(probe));
        _hostVersion = hostVersion ?? throw new ArgumentNullException(nameof(hostVersion));
        _log = log;
    }

    public async Task<PluginUpdateResult> CheckAsync(
        string pluginId, string installedVersion, string address, CancellationToken ct = default)
    {
        var result = await EvaluateAsync(pluginId, installedVersion, address, ct).ConfigureAwait(false);
        if (result.Outcome is PluginUpdateOutcome.Unreachable or PluginUpdateOutcome.Unreadable or PluginUpdateOutcome.NotThisPlugin)
        {
            _log?.LogDebug("Plugin update check: {PluginId} came to {Outcome}.", pluginId, result.Outcome);
        }
        return result;
    }

    private async Task<PluginUpdateResult> EvaluateAsync(string pluginId, string installedVersion, string address, CancellationToken ct)
    {
        string normalized;
        try
        {
            normalized = PluginInstaller.NormalizeAddress(address);
        }
        catch (PluginInstallerException)
        {
            return new PluginUpdateResult(PluginUpdateOutcome.Unreachable, null); // a stored address that is not https
        }

        var read = await _probe.ReadAsync(normalized, ct).ConfigureAwait(false);
        switch (read.Outcome)
        {
            case ManifestProbeOutcome.Unreachable:
                return new PluginUpdateResult(PluginUpdateOutcome.Unreachable, null);
            case ManifestProbeOutcome.Unreadable:
                return new PluginUpdateResult(PluginUpdateOutcome.Unreadable, null);
        }

        PluginManifest manifest;
        try
        {
            manifest = PluginManifest.Parse(Encoding.UTF8.GetString(read.Bytes!));
        }
        catch (PluginManifestException)
        {
            return new PluginUpdateResult(PluginUpdateOutcome.Unreadable, null);
        }

        if (!string.Equals(manifest.Id, pluginId, StringComparison.Ordinal))
        {
            return new PluginUpdateResult(PluginUpdateOutcome.NotThisPlugin, null);
        }

        if (!PluginVersion.TryParse(manifest.Version, out _))
        {
            return new PluginUpdateResult(PluginUpdateOutcome.Unreadable, null);
        }

        if (!PluginVersion.IsNewer(manifest.Version, installedVersion))
        {
            return new PluginUpdateResult(PluginUpdateOutcome.Current, manifest.Version);
        }

        if (!string.IsNullOrWhiteSpace(manifest.MinHostVersion))
        {
            // The installer refuses an unparseable minHostVersion, so an update could never land.
            if (!PluginVersion.TryParse(manifest.MinHostVersion, out var min))
            {
                return new PluginUpdateResult(PluginUpdateOutcome.Unreadable, null);
            }
            if (_hostVersion < min)
            {
                return new PluginUpdateResult(PluginUpdateOutcome.NeedsNewerRororo, manifest.Version, manifest.MinHostVersion);
            }
        }

        return new PluginUpdateResult(PluginUpdateOutcome.Newer, manifest.Version);
    }
}
