using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace ROROROblox.Core.Diagnostics;

/// <summary>How a reset of Roblox's saved sign-in ended (1.43.1).</summary>
public enum SignInResetResult
{
    /// <summary>The stored sign-in file was set aside and Roblox will write a new one at its next sign-in.</summary>
    Reset,

    /// <summary>Every client is gone and there was no stored sign-in file to set aside; Roblox writes one at its next sign-in.</summary>
    ResetFileAbsent,

    /// <summary>A Roblox client was still running after the wait. Nothing was renamed.</summary>
    ClientsStillRunning,

    /// <summary>The file could not be renamed (another program holds it open without delete sharing, or the folder refused). Nothing was reset.</summary>
    RenameFailed,
}

/// <summary>
/// Ends every Roblox client, then sets Roblox's stored sign-in aside by renaming it
/// (<c>RobloxCookies.dat</c> to <c>RobloxCookies.dat.rororo-aside</c>, replacing an older aside RoRoRo made).
/// The file is Roblox's credential store: it is never opened, read, copied or written here, only renamed, which
/// is why a client that still holds it open with delete sharing does not stop the rename. One aside is kept,
/// not a pile. Never throws. Log lines carry times and counts, never the file's contents.
/// </summary>
public sealed class RobloxSignInReset
{
    /// <summary>The suffix of the set-aside copy.</summary>
    public const string AsideSuffix = ".rororo-aside";

    /// <summary>How long every client gets to finish dying after <see cref="IRobloxInstanceStopper.StopAll"/>.</summary>
    public static readonly TimeSpan ExitWait = TimeSpan.FromSeconds(15);

    /// <summary>Gap between looks at the process list during the wait.</summary>
    public static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(500);

    private readonly IRobloxInstanceStopper _stopper;
    private readonly IRobloxRunningProbe _probe;
    private readonly Func<string> _path;
    private readonly Func<TimeSpan, Task> _delay;
    private readonly ILogger _log;

    /// <param name="path">The stored sign-in file. Null: <see cref="StoredSignInFile.DefaultPath"/>, read on every use.</param>
    /// <param name="delay">The wait between looks. Tests pass a completed task so nothing sleeps.</param>
    public RobloxSignInReset(
        IRobloxInstanceStopper stopper,
        IRobloxRunningProbe probe,
        Func<string>? path = null,
        Func<TimeSpan, Task>? delay = null,
        ILogger? log = null)
    {
        _stopper = stopper ?? throw new ArgumentNullException(nameof(stopper));
        _probe = probe ?? throw new ArgumentNullException(nameof(probe));
        _path = path ?? (() => StoredSignInFile.DefaultPath);
        _delay = delay ?? (t => Task.Delay(t));
        _log = log ?? NullLogger.Instance;
    }

    /// <summary>Runs the whole reset. Blocks on process teardown, so call it off the UI thread.</summary>
    public async Task<SignInResetResult> ResetAsync()
    {
        try
        {
            var started = DateTimeOffset.UtcNow;
            int stopped;
            try
            {
                stopped = _stopper.StopAll();
            }
            catch (Exception ex)
            {
                _log.LogWarning(ex, "Sign-in reset: ending the Roblox clients threw; checking what is left.");
                stopped = 0;
            }

            _log.LogInformation("Sign-in reset: ended {Stopped} Roblox client(s) at {At:O}.", stopped, DateTimeOffset.UtcNow);

            var remaining = await WaitForClientsToExitAsync().ConfigureAwait(false);
            if (remaining != 0)
            {
                _log.LogWarning(
                    "Sign-in reset: {Remaining} Roblox client(s) still running after {Waited} s; nothing was renamed.",
                    remaining < 0 ? "an unknown number of" : remaining.ToString(), (int)ExitWait.TotalSeconds);
                return SignInResetResult.ClientsStillRunning;
            }

            var result = SetAside(_path());
            _log.LogInformation("Sign-in reset: {Result} after {Elapsed} ms.", result, (int)(DateTimeOffset.UtcNow - started).TotalMilliseconds);
            return result;
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Sign-in reset failed unexpectedly; nothing was reset.");
            return SignInResetResult.RenameFailed;
        }
    }

    /// <summary>
    /// The reset that leaves the user's games open (1.43.1, the owner's ruling of 2026-12-09): ends only the refused
    /// launch's own client, waits for that one pid to leave the process list, and sets the file aside. No other
    /// client is touched: not a game window, and not a tray client, which must never be ended while a game is open
    /// (#309). <see cref="IRobloxInstanceStopper.StopAll"/> is never called here. Measured once by hand on 2026-12-09
    /// with one game open: the next launch signed in and the game never closed.
    /// </summary>
    /// <param name="accountId">The refused account, whose tracked client is the one to end.</param>
    /// <param name="refusedPid">That client's pid: the only process this waits on.</param>
    /// <param name="endTrackedClient">False when the account's tracked client is not <paramref name="refusedPid"/>
    /// (it already went, or another client attached since): then nothing is ended and only the wait and the rename run.</param>
    public async Task<SignInResetResult> ResetLeavingOtherClientsAsync(Guid accountId, int refusedPid, bool endTrackedClient)
    {
        try
        {
            var started = DateTimeOffset.UtcNow;
            if (endTrackedClient)
            {
                try
                {
                    _stopper.StopAccount(accountId);
                }
                catch (Exception ex)
                {
                    _log.LogWarning(ex, "Sign-in reset: ending the refused client threw; checking whether it is gone.");
                }
            }

            _log.LogInformation(
                "Sign-in reset: only the refused client (pid {Pid}) is ended; every other Roblox client is left running. Asked to end it: {Asked}.",
                refusedPid, endTrackedClient);

            if (!await WaitForPidToExitAsync(refusedPid).ConfigureAwait(false))
            {
                _log.LogWarning(
                    "Sign-in reset: the refused client (pid {Pid}) was still running after {Waited} s; nothing was renamed.",
                    refusedPid, (int)ExitWait.TotalSeconds);
                return SignInResetResult.ClientsStillRunning;
            }

            var result = SetAside(_path());
            _log.LogInformation("Sign-in reset: {Result} after {Elapsed} ms, other clients left running.", result, (int)(DateTimeOffset.UtcNow - started).TotalMilliseconds);
            return result;
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Sign-in reset failed unexpectedly; nothing was reset.");
            return SignInResetResult.RenameFailed;
        }
    }

    /// <returns>True once <paramref name="pid"/> is not in the process list; false after the wait, or when the list cannot be read (fails closed).</returns>
    private async Task<bool> WaitForPidToExitAsync(int pid)
    {
        var waited = TimeSpan.Zero;
        while (true)
        {
            bool? running;
            try
            {
                running = _probe.GetRunningPlayerPids().Contains(pid);
            }
            catch (Exception ex)
            {
                _log.LogDebug(ex, "Sign-in reset: the process list could not be read.");
                running = null;
            }

            if (running == false)
            {
                return true;
            }

            if (waited >= ExitWait)
            {
                return false;
            }

            await _delay(PollInterval).ConfigureAwait(false);
            waited += PollInterval;
        }
    }

    /// <returns>0 when none is left; the count while some are; -1 when the process list cannot be read (fails closed).</returns>
    private async Task<int> WaitForClientsToExitAsync()
    {
        var waited = TimeSpan.Zero;
        while (true)
        {
            int running;
            try
            {
                running = _probe.GetRunningPlayerPids().Count;
            }
            catch (Exception ex)
            {
                _log.LogDebug(ex, "Sign-in reset: the process list could not be read.");
                running = -1;
            }

            if (running == 0)
            {
                return 0;
            }

            if (waited >= ExitWait)
            {
                return running;
            }

            await _delay(PollInterval).ConfigureAwait(false);
            waited += PollInterval;
        }
    }

    /// <summary>A rename only: <c>File.Move</c> with overwrite. Never opens the file.</summary>
    private SignInResetResult SetAside(string path)
    {
        var aside = path + AsideSuffix;
        try
        {
            if (!File.Exists(path))
            {
                _log.LogInformation("Sign-in reset: the stored sign-in file was not there; nothing to set aside.");
                return SignInResetResult.ResetFileAbsent;
            }

            File.Move(path, aside, overwrite: true);
            _log.LogInformation("Sign-in reset: the stored sign-in file was renamed to {Aside}.", Path.GetFileName(aside));
            return SignInResetResult.Reset;
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            // It went between the look and the rename: the outcome asked for.
            return SignInResetResult.ResetFileAbsent;
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Sign-in reset: the stored sign-in file could not be renamed.");
            return SignInResetResult.RenameFailed;
        }
    }
}
