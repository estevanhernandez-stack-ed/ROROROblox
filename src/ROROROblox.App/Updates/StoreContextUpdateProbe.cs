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
/// number of updates and this install's version, Debug when none is. Through 1.41 only failures were
/// logged, so nothing could say whether the six-hourly check ever saw a published update.
/// </para>
/// <para>
/// The line names no offered version (1.46). <c>StorePackageUpdate.Package</c> is the package installed now,
/// the one the update applies to, so its version is this install's: on 2026-12-14 the 1.43 build logged
/// "1 update(s) waiting (1.43.0.0)" while 1.44 waited. The API gives no field with the new version, so the
/// seam returns a count and nothing else.
/// </para>
/// </summary>
internal sealed class StoreContextUpdateProbe : IStoreUpdateProbe
{
    private readonly Func<CancellationToken, Task<int>> _waitingCount;
    private readonly string _runningVersion;
    private readonly ILogger _log;
    private bool _loggedFailure;

    public StoreContextUpdateProbe(string runningVersion, ILogger<StoreContextUpdateProbe>? log = null)
        : this(WaitingCountFromStore, log, runningVersion)
    {
    }

    /// <param name="waitingCount">How many updates the Store offers for this app; 0 when none.</param>
    internal StoreContextUpdateProbe(
        Func<CancellationToken, Task<int>> waitingCount,
        ILogger? log = null,
        string? runningVersion = null)
    {
        _waitingCount = waitingCount ?? throw new ArgumentNullException(nameof(waitingCount));
        _runningVersion = string.IsNullOrWhiteSpace(runningVersion) ? "unknown" : runningVersion;
        _log = log ?? NullLogger.Instance;
    }

    public async Task<bool> IsUpdateWaitingAsync(CancellationToken cancellationToken)
    {
        try
        {
            var count = await _waitingCount(cancellationToken).ConfigureAwait(false);
            if (count > 0)
            {
                _log.LogInformation(
                    "Store update check: {Count} update(s) waiting; this install is {Running}.",
                    count, _runningVersion);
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

    private static async Task<int> WaitingCountFromStore(CancellationToken cancellationToken)
    {
        var updates = await StoreContext.GetDefault()
            .GetAppAndOptionalStorePackageUpdatesAsync()
            .AsTask(cancellationToken)
            .ConfigureAwait(false);
        return updates.Count;
    }
}
