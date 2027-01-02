using System.ComponentModel;
using Microsoft.Extensions.Logging;
using ROROROblox.Core.KnownIssues;

namespace ROROROblox.Core.Diagnostics;

/// <summary>
/// Default <see cref="IRobloxUpdater"/>. It starts Roblox's installer and then only watches: the
/// handler's version on disk, and whether an installer process is still there. It downloads nothing,
/// ends no process, and never touches <c>appStorage.json</c>, <c>RobloxCookies.dat</c>, a client or the
/// tray client. Log lines carry versions and pids only, never a path (every path here is under the
/// user's folder).
/// </summary>
public sealed class RobloxUpdater : IRobloxUpdater
{
    internal static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(2);
    internal static readonly TimeSpan TimeCap = TimeSpan.FromMinutes(5);

    private readonly IBloxstrapDetector _straps;
    private readonly Func<IRobloxUpdateProbe> _probe;
    private readonly IProcessStarter _processStarter;
    private readonly RobloxInstallerLocator _locator;
    private readonly TimeProvider _clock;
    private readonly ILogger<RobloxUpdater> _log;
    private readonly Func<string?> _handlerVersion;

    /// <param name="straps">Says whether a strap owns the launch handler.</param>
    /// <param name="probe">A factory, because the probe is a typed HttpClient and this is a singleton.</param>
    /// <param name="processStarter">The one way this class starts anything.</param>
    /// <param name="locator">Finds the installer.</param>
    /// <param name="clock">The poll delay and the time cap run on this.</param>
    /// <param name="log">One line a step.</param>
    /// <param name="handlerVersion">Defaults to the compat checker's handler version read.</param>
    public RobloxUpdater(
        IBloxstrapDetector straps,
        Func<IRobloxUpdateProbe> probe,
        IProcessStarter processStarter,
        RobloxInstallerLocator locator,
        TimeProvider clock,
        ILogger<RobloxUpdater> log,
        Func<string?>? handlerVersion = null)
    {
        _straps = straps ?? throw new ArgumentNullException(nameof(straps));
        _probe = probe ?? throw new ArgumentNullException(nameof(probe));
        _processStarter = processStarter ?? throw new ArgumentNullException(nameof(processStarter));
        _locator = locator ?? throw new ArgumentNullException(nameof(locator));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _log = log ?? throw new ArgumentNullException(nameof(log));
        _handlerVersion = handlerVersion ?? RobloxCompatChecker.GetHandlerRobloxVersion;
    }

    public async Task<RobloxUpdateResult> UpdateAsync(Version? target, IProgress<string>? progress, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        if (_straps.IsStrapHandlingLaunches())
        {
            _log.LogInformation("Roblox update not started: a strap owns the launch handler.");
            return RobloxUpdateResult.StrapManaged;
        }

        var before = ReadVersion();

        // Asked before the installer is looked for: mid-install the handler's folder can be
        // incomplete, and that is not "Roblox is not installed".
        if (_probe().IsInstallerRunning())
        {
            _log.LogInformation(
                "Roblox installer already running; waiting on it (installed {Before}, target {Target}).",
                before, target);
            progress?.Report(RobloxUpdateProgress.WaitingOnRunning);
        }
        else
        {
            var installer = _locator.Find();
            if (installer is null)
            {
                _log.LogInformation("Roblox update not started: no installer found.");
                return RobloxUpdateResult.NotInstalled;
            }

            progress?.Report(RobloxUpdateProgress.Starting);
            try
            {
                // No arguments. Spike-dependent: see RobloxInstallerLocator.
                var pid = _processStarter.StartViaShell(installer);
                _log.LogInformation(
                    "Roblox installer started, pid {Pid} (installed {Before}, target {Target}).",
                    pid, before, target);
            }
            catch (Win32Exception ex)
            {
                // Not the message: it names the installer's path.
                _log.LogWarning("Roblox installer did not start (Win32 error {Error}).", ex.NativeErrorCode);
                return RobloxUpdateResult.DidNotFinish;
            }
        }

        progress?.Report(RobloxUpdateProgress.Installing);
        return await WaitAsync(target, before, progress, ct).ConfigureAwait(false);
    }

    private async Task<RobloxUpdateResult> WaitAsync(
        Version? target, Version? before, IProgress<string>? progress, CancellationToken ct)
    {
        // A held reading the install already meets says nothing about this run: "at or above the
        // target" would answer Updated at the first poll. Such a run ends like one with no target.
        var parity = target is not null && (before is null || before < target) ? target : null;
        var started = _clock.GetTimestamp();

        while (true)
        {
            await Task.Delay(PollInterval, _clock, ct).ConfigureAwait(false);

            // Running first, version second: an installer that finishes between the two reads still
            // has its result seen.
            var running = _probe().IsInstallerRunning();
            var installed = ReadVersion();

            if (parity is not null && installed is not null && installed >= parity)
            {
                _log.LogInformation("Roblox update landed: installed {Installed}, target {Target}.", installed, parity);
                return RobloxUpdateResult.Updated;
            }

            if (!running)
            {
                _log.LogInformation("Roblox installer exited: installed {Installed}, before {Before}.", installed, before);
                return parity is null
                    ? await CompareAfterExitAsync(before, installed, progress, ct).ConfigureAwait(false)
                    : await ConfirmAsync(progress, ct).ConfigureAwait(false);
            }

            if (_clock.GetElapsedTime(started) >= TimeCap)
            {
                _log.LogWarning(
                    "Roblox update passed {Minutes} minutes: installed {Installed}. The installer is left running.",
                    TimeCap.TotalMinutes, installed);
                return RobloxUpdateResult.TookTooLong;
            }
        }
    }

    /// <summary>
    /// No target to reach: the versions before and after decide. A version that did not rise is only
    /// "already current" if Roblox's latest agrees: an installer that failed offline leaves the same
    /// trace, so the latest is asked once, and a newer one means the run did not finish. An install
    /// ahead of the latest (a rollback on Roblox's side) is not behind, and an unreadable latest
    /// leaves the comparison as it was.
    /// </summary>
    private async Task<RobloxUpdateResult> CompareAfterExitAsync(
        Version? before, Version? after, IProgress<string>? progress, CancellationToken ct)
    {
        var result = after is null ? RobloxUpdateResult.DidNotFinish
            : before is null || after > before ? RobloxUpdateResult.Updated
            : RobloxUpdateResult.AlreadyCurrent;

        if (result == RobloxUpdateResult.AlreadyCurrent)
        {
            progress?.Report(RobloxUpdateProgress.Confirming);
            var state = await _probe().GetUpdateStateAsync(ct).ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();
            if (state.Kind == RobloxUpdateKind.Pending && state.Direction != RobloxUpdateDirection.Older)
            {
                result = RobloxUpdateResult.DidNotFinish;
            }
        }

        _log.LogInformation("Roblox update result {Result}: before {Before}, after {After}.", result, before, after);
        return result;
    }

    /// <summary>
    /// The installer exited short of the target. Roblox's latest can differ from the held reading by
    /// now, so ask once more before calling it unfinished.
    /// </summary>
    private async Task<RobloxUpdateResult> ConfirmAsync(IProgress<string>? progress, CancellationToken ct)
    {
        progress?.Report(RobloxUpdateProgress.Confirming);
        var state = await _probe().GetUpdateStateAsync(ct).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();

        var result = state.Kind == RobloxUpdateKind.Current
            ? RobloxUpdateResult.Updated
            : RobloxUpdateResult.DidNotFinish;
        _log.LogInformation("Roblox update result {Result}: latest now {Latest}.", result, state.Latest);
        return result;
    }

    private Version? ReadVersion()
    {
        try
        {
            return RobloxVersion.TryParseInstalled(_handlerVersion(), out var version) ? version : null;
        }
        catch (Exception ex)
        {
            // Mid-install the binary comes and goes. Unknown, and the next poll asks again.
            _log.LogDebug("Handler version read failed ({Type}).", ex.GetType().Name);
            return null;
        }
    }
}
