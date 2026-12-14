using System.IO;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using ROROROblox.Core.Plugins;

namespace ROROROblox.App.Plugins;

/// <summary>
/// How RoRoRo learns that an installed plugin has a newer version (design section 7). One constant, so the
/// fallback to click-only is a constant and a resubmission, not a second design.
/// </summary>
public enum PluginUpdateCheckMode
{
    /// <summary>A timer, and a read when the Plugins window opens. Everything in design section 3.</summary>
    Scheduled,

    /// <summary>No timer and no automatic read; a button in the Plugins window runs one pass (<see cref="PluginUpdateScheduler.RunNowAsync"/>).</summary>
    OnRequest,
}

public static class PluginUpdateCheck
{
    /// <summary>The shipped mode. The scheduler is handed this by default and arms nothing in any other mode.</summary>
    public const PluginUpdateCheckMode Mode = PluginUpdateCheckMode.Scheduled;

    /// <summary>The main window's "Plugin update" header button: only when RoRoRo looks on its own.</summary>
    public static bool ShowsHeaderButton(PluginUpdateCheckMode mode) => mode == PluginUpdateCheckMode.Scheduled;

    /// <summary>The Settings switch and its description: nothing to switch off when nothing runs on its own.</summary>
    public static bool ShowsSetting(PluginUpdateCheckMode mode) => mode == PluginUpdateCheckMode.Scheduled;

    /// <summary>The Plugins window's "Check for updates" button: the only trigger in the click-only mode.</summary>
    public static bool ShowsCheckButton(PluginUpdateCheckMode mode) => mode == PluginUpdateCheckMode.OnRequest;
}

/// <summary>The wire names <c>plugin-updates.json</c> uses for <see cref="PluginUpdateOutcome"/>.</summary>
public static class PluginUpdateOutcomeNames
{
    public static string ToWire(PluginUpdateOutcome outcome) => outcome switch
    {
        PluginUpdateOutcome.Current => PluginUpdateStore.Current,
        PluginUpdateOutcome.Newer => PluginUpdateStore.Newer,
        PluginUpdateOutcome.NeedsNewerRororo => PluginUpdateStore.NeedsNewerRororo,
        PluginUpdateOutcome.Unreachable => PluginUpdateStore.Unreachable,
        PluginUpdateOutcome.NotThisPlugin => PluginUpdateStore.NotThisPlugin,
        PluginUpdateOutcome.Unreadable => PluginUpdateStore.Unreadable,
        _ => PluginUpdateStore.Unreadable,
    };
}

/// <summary>One installed plugin that has an address to read: its id, the version on disk, the stored address.</summary>
public sealed record PluginUpdateTarget(string PluginId, string InstalledVersion, string Address);

/// <summary>
/// Decides when the installed plugins' manifests are re-read, and writes what each read learned to
/// <c>plugin-updates.json</c>. Singleton. It is the only caller of the update reader, so "no read before the
/// window is shown, none in a launch path, none when the switch is off" is one class (design section 3).
/// <para>
/// First read 60 s after the main window is first shown, then every 24 h while RoRoRo runs (tray included),
/// on a <see cref="TimeProvider"/> timer. Also when the Plugins window opens, if the last check is older
/// than 10 minutes. One plugin at a time, a second apart. The timer skips a plugin checked inside the last
/// 23 h. Only plugins with a stored address are read. A failure never clears a <c>newer</c> already earned.
/// </para>
/// <para>
/// <c>CheckPluginUpdates</c> is read at every trigger, so a switch turned off takes hold at once: no timer
/// is armed while it is off, a tick that finds it off reads nothing, and opening the Plugins window asks
/// nothing. In any mode but <see cref="PluginUpdateCheckMode.Scheduled"/> nothing is armed either.
/// Nothing here is awaited by startup or by a launch; every public method returns at once or is
/// fire-and-forget from its caller, and none throws.
/// </para>
/// </summary>
public sealed class PluginUpdateScheduler : IDisposable
{
    public static readonly TimeSpan FirstReadDelay = TimeSpan.FromSeconds(60);
    public static readonly TimeSpan Interval = TimeSpan.FromHours(24);
    public static readonly TimeSpan SkipWindow = TimeSpan.FromHours(23);
    public static readonly TimeSpan WindowOpenStaleAfter = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan GapBetweenPlugins = TimeSpan.FromSeconds(1);

    private readonly IPluginUpdateReader _reader;
    private readonly PluginUpdateStore _store;
    private readonly Func<CancellationToken, Task<IReadOnlyList<PluginUpdateTarget>>> _targets;
    private readonly Func<Task<bool>> _enabled;
    private readonly TimeProvider _time;
    private readonly PluginUpdateCheckMode _mode;
    private readonly ILogger _log;
    private readonly object _gate = new();
    private readonly CancellationTokenSource _stopping = new();
    private readonly SemaphoreSlim _pass = new(1, 1);

    private ITimer? _timer;
    private bool _shown;
    private bool _disposed;
    private Task _current = Task.CompletedTask;

    public PluginUpdateScheduler(
        IPluginUpdateReader reader,
        PluginUpdateStore store,
        Func<CancellationToken, Task<IReadOnlyList<PluginUpdateTarget>>> targets,
        Func<Task<bool>> enabled,
        TimeProvider? time = null,
        PluginUpdateCheckMode mode = PluginUpdateCheck.Mode,
        ILogger<PluginUpdateScheduler>? log = null)
    {
        _reader = reader ?? throw new ArgumentNullException(nameof(reader));
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _targets = targets ?? throw new ArgumentNullException(nameof(targets));
        _enabled = enabled ?? throw new ArgumentNullException(nameof(enabled));
        _time = time ?? TimeProvider.System;
        _mode = mode;
        _log = (ILogger?)log ?? NullLogger.Instance;
    }

    /// <summary>The pass in flight, or a finished task. For tests; nothing in the app awaits it.</summary>
    internal Task CurrentPass
    {
        get { lock (_gate) { return _current; } }
    }

    /// <summary>True while the daily timer exists.</summary>
    internal bool TimerArmed
    {
        get { lock (_gate) { return _timer is not null; } }
    }

    /// <summary>
    /// The main window became visible or hidden. The first time it is visible, the timer is armed (when the
    /// switch is on and the mode is Scheduled); before that, nothing is. Safe from any thread; returns at once.
    /// </summary>
    public void NoteWindowVisible(bool visible)
    {
        if (!visible)
        {
            return;
        }

        lock (_gate)
        {
            if (_disposed || _shown)
            {
                return;
            }
            _shown = true;
        }

        _ = ArmIfAllowedAsync();
    }

    /// <summary>
    /// The Settings switch changed. On arms the timer when the window has been shown, off takes it down at
    /// once. Returns at once.
    /// </summary>
    public void NoteSettingChanged(bool enabled)
    {
        if (enabled)
        {
            _ = ArmIfAllowedAsync();
        }
        else
        {
            Disarm();
        }
    }

    /// <summary>
    /// The Plugins window opened. Reads every plugin that has an address when the switch is on and the last
    /// check is older than 10 minutes. Returns the pass so a caller or test may await it; the app does not.
    /// </summary>
    public Task NotePluginsWindowOpened()
    {
        if (_mode != PluginUpdateCheckMode.Scheduled)
        {
            return Task.CompletedTask;
        }

        return Start(RunWindowOpenAsync);
    }

    /// <summary>
    /// The "Check for updates" button (click-only mode, design section 7). Runs one pass now over every installed
    /// plugin that has an address, one at a time, regardless of mode and of the 23-hour skip. It does not read
    /// <c>CheckPluginUpdates</c>: in the mode that has this button the switch is not shown, so there is nothing to
    /// consult. A pass already running makes this a no-op. Returns the pass; it never throws.
    /// </summary>
    public Task RunNowAsync() => Start(RunNowBodyAsync);

    private async Task RunNowBodyAsync(CancellationToken ct)
    {
        try
        {
            await RunPassAsync(skipFresh: false, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            _log.LogDebug(ex, "Plugin update pass (on request) threw; nothing changed.");
        }
    }

    private Task Start(Func<CancellationToken, Task> body)
    {
        Task started;
        lock (_gate)
        {
            if (_disposed)
            {
                return Task.CompletedTask;
            }
            started = Task.Run(() => body(_stopping.Token));
            _current = started;
        }
        return started;
    }

    private async Task ArmIfAllowedAsync()
    {
        try
        {
            if (_mode != PluginUpdateCheckMode.Scheduled || !await _enabled().ConfigureAwait(false))
            {
                return;
            }

            lock (_gate)
            {
                if (_disposed || !_shown || _timer is not null)
                {
                    return;
                }
                _timer = _time.CreateTimer(_ => OnTick(), state: null, dueTime: FirstReadDelay, period: Interval);
            }
        }
        catch (Exception ex)
        {
            _log.LogDebug(ex, "Plugin update schedule could not be armed; no check this session.");
        }
    }

    private void Disarm()
    {
        ITimer? timer;
        lock (_gate)
        {
            timer = _timer;
            _timer = null;
        }
        timer?.Dispose();
    }

    private void OnTick() => Start(RunTimerAsync);

    private async Task RunTimerAsync(CancellationToken ct)
    {
        try
        {
            // The switch is read at the tick too: turned off since the timer was armed means no read.
            if (!await _enabled().ConfigureAwait(false))
            {
                return;
            }
            await RunPassAsync(skipFresh: true, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            _log.LogDebug(ex, "Plugin update pass threw; trying again on the next tick.");
        }
    }

    private async Task RunWindowOpenAsync(CancellationToken ct)
    {
        try
        {
            if (!await _enabled().ConfigureAwait(false))
            {
                return;
            }

            var rows = await _store.ReadAsync().ConfigureAwait(false);
            if (rows.Count > 0)
            {
                var last = rows.Values.Max(r => r.CheckedAtUtc);
                if (_time.GetUtcNow() - last < WindowOpenStaleAfter)
                {
                    return;
                }
            }
            await RunPassAsync(skipFresh: false, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            _log.LogDebug(ex, "Plugin update pass threw; nothing changed.");
        }
    }

    /// <summary>One pass, single flight: a pass already running makes this one a no-op.</summary>
    private async Task RunPassAsync(bool skipFresh, CancellationToken ct)
    {
        if (!await _pass.WaitAsync(0, ct).ConfigureAwait(false))
        {
            return;
        }

        try
        {
            var targets = await _targets(ct).ConfigureAwait(false);
            var first = true;
            foreach (var target in targets)
            {
                if (string.IsNullOrWhiteSpace(target.Address))
                {
                    continue;
                }

                var rows = await _store.ReadAsync().ConfigureAwait(false);
                rows.TryGetValue(target.PluginId, out var prior);
                if (skipFresh && prior is not null && _time.GetUtcNow() - prior.CheckedAtUtc < SkipWindow)
                {
                    continue;
                }

                if (!first)
                {
                    await Task.Delay(GapBetweenPlugins, _time, ct).ConfigureAwait(false);
                }
                first = false;

                await CheckOneAsync(target, prior, ct).ConfigureAwait(false);
            }
        }
        finally
        {
            _pass.Release();
        }
    }

    private async Task CheckOneAsync(PluginUpdateTarget target, PluginUpdateRow? prior, CancellationToken ct)
    {
        PluginUpdateResult result;
        try
        {
            result = await _reader.CheckAsync(target.PluginId, target.InstalledVersion, target.Address, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            result = new PluginUpdateResult(PluginUpdateOutcome.Unreachable, null);
        }

        try
        {
            await _store.SaveRowAsync(target.PluginId, Merge(prior, result, _time.GetUtcNow())).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _log.LogDebug("Plugin update result for {PluginId} could not be saved ({Reason}).", target.PluginId, ex.GetType().Name);
        }
    }

    /// <summary>
    /// What the stored row becomes. A failed read (unreachable, unreadable, the wrong plugin) says nothing
    /// about the version, so a <c>newer</c> or <c>needs-newer-rororo</c> already earned stays, with the new
    /// check time; anything else replaces the row.
    /// </summary>
    internal static PluginUpdateRow Merge(PluginUpdateRow? prior, PluginUpdateResult result, DateTimeOffset now)
    {
        var failed = result.Outcome is PluginUpdateOutcome.Unreachable
            or PluginUpdateOutcome.Unreadable
            or PluginUpdateOutcome.NotThisPlugin;
        if (failed && prior is { Outcome: PluginUpdateStore.Newer or PluginUpdateStore.NeedsNewerRororo })
        {
            return new PluginUpdateRow
            {
                CheckedAtUtc = now,
                SeenVersion = prior.SeenVersion,
                Outcome = prior.Outcome,
                MinHostVersion = prior.MinHostVersion,
            };
        }

        return new PluginUpdateRow
        {
            CheckedAtUtc = now,
            SeenVersion = result.SeenVersion,
            Outcome = PluginUpdateOutcomeNames.ToWire(result.Outcome),
            MinHostVersion = result.Outcome == PluginUpdateOutcome.NeedsNewerRororo ? result.MinHostVersion : null,
        };
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }
            _disposed = true;
        }
        Disarm();
        _stopping.Cancel();
    }
}
