using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using ROROROblox.Core;

namespace ROROROblox.App.Plugins;

/// <summary>
/// Takes a plugin's install request from the gRPC thread to the Plugins window. It does three things and
/// nothing else: it lets one request through at a time (from any plugin), it opens the Plugins window and
/// starts the install on the UI thread, and it names the asking plugin for the consent sheet.
/// <para>
/// The install itself is <see cref="PluginsViewModel.InstallRequestedAsync"/>, which is the pasted-link
/// install with three differences: an installed id is refused, the sheet names the asker, and every
/// capability arrives unticked. This class holds the one-at-a-time gate, so the gate covers the whole wait
/// for the person, not only the download.
/// </para>
/// </summary>
internal sealed class PluginInstallRequestCoordinator : IPluginInstallRequests
{
    private readonly IInstalledPluginsLookup _registry;
    private readonly IUiDispatcher _ui;
    private readonly Func<IPluginInstallSurface?> _openSurface;
    private readonly ILogger<PluginInstallRequestCoordinator> _log;
    private int _open;

    /// <param name="registry">Names the asking plugin (its manifest name; its id when it is not found).</param>
    /// <param name="ui">Runs the start of the install on the UI thread.</param>
    /// <param name="openSurface">
    /// Brings the Plugins window forward and returns what drives the install, or null when it could not
    /// open. Called on the UI thread.
    /// </param>
    public PluginInstallRequestCoordinator(
        IInstalledPluginsLookup registry,
        IUiDispatcher ui,
        Func<IPluginInstallSurface?> openSurface,
        ILogger<PluginInstallRequestCoordinator>? log = null)
    {
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _ui = ui ?? throw new ArgumentNullException(nameof(ui));
        _openSurface = openSurface ?? throw new ArgumentNullException(nameof(openSurface));
        _log = log ?? NullLogger<PluginInstallRequestCoordinator>.Instance;
    }

    /// <summary>True while a request is open: from the call until the person answers or the install fails.</summary>
    internal bool IsOpen => Volatile.Read(ref _open) == 1;

    public async Task<PluginInstallResult> RequestInstallAsync(string requestingPluginId, string url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return PluginInstallResult.Failed(PluginInstallDetails.NoAddress);
        }

        // One request at a time, from any plugin. Taken before the window opens and kept until the
        // person has answered, so a second plugin cannot stack a second sheet behind the first.
        if (Interlocked.CompareExchange(ref _open, 1, 0) != 0)
        {
            _log.LogInformation("Plugin install request from {PluginId} refused: another request is open.", requestingPluginId);
            return PluginInstallResult.Failed(PluginInstallDetails.AnotherInstallWaiting);
        }

        try
        {
            var name = _registry.FindById(requestingPluginId)?.Manifest.Name;
            if (string.IsNullOrWhiteSpace(name))
            {
                name = requestingPluginId;
            }

            // The address stays out of every log line: a pasted address can carry a secret in its query string.
            _log.LogInformation("Plugin install requested by {PluginId}.", requestingPluginId);

            // The blocking Invoke runs the delegate on the UI thread, so the install's first await captures
            // the dispatcher's context and every later step (banner, rows, sheet) stays on the UI thread.
            Task<PluginInstallResult>? pending = null;
            _ui.Invoke(() =>
            {
                var surface = _openSurface();
                pending = surface?.InstallRequestedAsync(name, url);
            });

            if (pending is null)
            {
                return PluginInstallResult.Failed(PluginInstallDetails.NoWindow);
            }

            var result = await pending.ConfigureAwait(false);
            _log.LogInformation("Plugin install request from {PluginId} answered: {Outcome}.", requestingPluginId, result.Outcome);
            return result;
        }
        catch (Exception ex)
        {
            // Type only: an exception message can quote the address.
            _log.LogWarning("Plugin install request from {PluginId} failed: {ExceptionType}.", requestingPluginId, ex.GetType().Name);
            return PluginInstallResult.Failed(PluginInstallDetails.InstallFailed);
        }
        finally
        {
            Volatile.Write(ref _open, 0);
        }
    }
}
