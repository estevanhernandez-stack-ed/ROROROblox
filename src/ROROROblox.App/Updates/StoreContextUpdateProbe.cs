using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Windows.Services.Store;

namespace ROROROblox.App.Updates;

/// <summary>
/// The real <see cref="IStoreUpdateProbe"/>: asks <c>StoreContext.GetAppAndOptionalStorePackageUpdatesAsync</c>.
/// Reached only on a packaged install (<see cref="UpdateAvailability"/> never calls a probe otherwise).
/// <para>
/// Every failure reads as "none" and is logged once at Debug: no package identity on a sideloaded build
/// (<c>InvalidOperationException</c>), no network, the Store service off, a COM error
/// (<c>COMException</c>, <c>UnauthorizedAccessException</c>) are all expected somewhere in the field and none
/// is worth a Warning. No <c>Request...</c> method is called: those show Store UI and need a window handle;
/// the update check needs neither.
/// </para>
/// <para>
/// The WinRT call is a constructor seam so the catch-and-log shape is testable. The call itself cannot be
/// exercised without a Store-installed build and was not verified live when this was written.
/// </para>
/// <para>
/// Every answered check is logged (board row 5, 2026-11-30): Information when an update is waiting, with the
/// offered package versions and this install's version, Debug when none is. Through 1.41 only failures were
/// logged, so nothing could say whether the six-hourly check ever saw a published update. Versions only.
/// </para>
/// </summary>
internal sealed class StoreContextUpdateProbe : IStoreUpdateProbe
{
    private readonly Func<CancellationToken, Task<IReadOnlyList<string>>> _offeredVersions;
    private readonly string _runningVersion;
    private readonly ILogger _log;
    private bool _loggedFailure;

    public StoreContextUpdateProbe(string runningVersion, ILogger<StoreContextUpdateProbe>? log = null)
        : this(OfferedVersionsFromStore, log, runningVersion)
    {
    }

    /// <param name="offeredVersions">The package version of each update the Store offers; empty when none.</param>
    internal StoreContextUpdateProbe(
        Func<CancellationToken, Task<IReadOnlyList<string>>> offeredVersions,
        ILogger? log = null,
        string? runningVersion = null)
    {
        _offeredVersions = offeredVersions ?? throw new ArgumentNullException(nameof(offeredVersions));
        _runningVersion = string.IsNullOrWhiteSpace(runningVersion) ? "unknown" : runningVersion;
        _log = log ?? NullLogger.Instance;
    }

    public async Task<bool> IsUpdateWaitingAsync(CancellationToken cancellationToken)
    {
        try
        {
            var offered = await _offeredVersions(cancellationToken).ConfigureAwait(false) ?? [];
            if (offered.Count > 0)
            {
                _log.LogInformation(
                    "Store update check: {Count} update(s) waiting ({Versions}); this install is {Running}.",
                    offered.Count, string.Join(", ", offered), _runningVersion);
                return true;
            }

            _log.LogDebug("Store update check: no update waiting; this install is {Running}.", _runningVersion);
            return false;
        }
        catch (Exception ex)
        {
            if (!_loggedFailure)
            {
                _loggedFailure = true;
                _log.LogDebug(ex, "The Store update query failed ({ExceptionType}); reading it as no update.", ex.GetType().Name);
            }

            return false;
        }
    }

    private static async Task<IReadOnlyList<string>> OfferedVersionsFromStore(CancellationToken cancellationToken)
    {
        var updates = await StoreContext.GetDefault()
            .GetAppAndOptionalStorePackageUpdatesAsync()
            .AsTask(cancellationToken)
            .ConfigureAwait(false);
        var versions = new List<string>(updates.Count);
        foreach (var update in updates)
        {
            versions.Add(VersionOf(update));
        }

        return versions;
    }

    /// <summary>"Major.Minor.Build.Revision" of the offered package, or "unknown" when the Store left it out.</summary>
    private static string VersionOf(StorePackageUpdate update)
    {
        try
        {
            var v = update.Package.Id.Version;
            return $"{v.Major}.{v.Minor}.{v.Build}.{v.Revision}";
        }
        catch (Exception)
        {
            return "unknown";
        }
    }
}
