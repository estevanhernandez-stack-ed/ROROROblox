namespace ROROROblox.Core.Diagnostics;

/// <summary>How a tray swap ended.</summary>
public enum TraySwapOutcome
{
    /// <summary>Roblox's record names the fresh tray client. The launch may go ahead into it.</summary>
    Swapped,
    /// <summary>The old tray client's install path could not be read, so nothing was started.</summary>
    InstallUnreadable,
    /// <summary>Roblox's stored name is not the launching account's, so nothing was started.</summary>
    StoredNameMismatch,
    /// <summary>The fresh tray client did not start.</summary>
    StartFailed,
    /// <summary>The fresh tray client started, and Roblox's record did not name it within <see cref="TraySwapper.RecordWait"/>.</summary>
    RecordNotTaken,
}

/// <param name="Outcome">How it ended.</param>
/// <param name="FreshPid">The tray client that was started, when one was; else null.</param>
public readonly record struct TraySwapResult(TraySwapOutcome Outcome, int? FreshPid = null);

/// <summary>Replaces the tray client Roblox would hand the next launch to. See <see cref="TraySwapper"/>.</summary>
public interface ITraySwapper
{
    /// <summary>
    /// Starts a fresh tray client from the same install as <paramref name="trayPid"/> and waits for
    /// Roblox's record to name it. Never ends a process and never throws: every doubt is an outcome
    /// other than <see cref="TraySwapOutcome.Swapped"/>.
    /// </summary>
    /// <param name="trayPid">The tray client Roblox's record names now.</param>
    /// <param name="storedName">The name the launch stamped into Roblox's stored identity.</param>
    /// <param name="readStoredName">Reads the stored name as it is now; null when unreadable.</param>
    Task<TraySwapResult> SwapAsync(int trayPid, string storedName, Func<string?> readStoredName, CancellationToken ct = default);
}

/// <summary>
/// Gives a launch a tray client that started after the launch's identity stamp (1.42.2).
///
/// <para>Why: Roblox hands a launch to its idle tray client, and that client shows the name it read
/// from Roblox's stored identity when it started. Started before the launch's stamp, it carries an
/// earlier account's name into the launching account's window (1.42.1 held such launches). A tray
/// client cannot simply be ended: the one Roblox's record names must stay while another client runs
/// (#309). But it can be replaced. Measured live 2026-12-03 with four games running: a tray client
/// started with <c>--launch-to-tray</c> took the record 5 s after a hand start and 3.7 s after a start
/// from the launch path, the record's window stayed live, the old one was then ended as a client the
/// record no longer names, and the launch joined as the launching account. Roblox does the same swap
/// to itself on a timer (<c>appRestartTimer</c> in its log).</para>
///
/// <para>This class only starts and waits. Ending the old tray client stays with
/// <see cref="TrayHandoff"/>'s rule, which the caller runs afterwards.</para>
/// </summary>
public sealed class TraySwapper : ITraySwapper
{
    /// <summary>How long Roblox's record gets to name the fresh client. Measured: 3.7 s and 5 s.</summary>
    public static readonly TimeSpan RecordWait = TimeSpan.FromSeconds(20);

    /// <summary>How often the record is read while waiting.</summary>
    public static readonly TimeSpan RecordPoll = TimeSpan.FromMilliseconds(400);

    /// <summary>How long the stored name gets to become the launching account's before giving up.</summary>
    public static readonly TimeSpan StoredNameWait = TimeSpan.FromSeconds(2);

    /// <summary>How often the stored name is read while waiting.</summary>
    public static readonly TimeSpan StoredNamePoll = TimeSpan.FromMilliseconds(250);

    private const string TrayArgument = "--launch-to-tray";

    private readonly Func<int, string?> _exeOf;
    private readonly Func<string, int?> _start;
    private readonly Func<string, TrayRecord> _readRecord;
    private readonly Func<TimeSpan, Task> _delay;

    /// <summary>Every seam defaults to the real thing; tests replace them.</summary>
    public TraySwapper(
        Func<int, string?>? exeOf = null,
        Func<string, int?>? start = null,
        Func<string, TrayRecord>? readRecord = null,
        Func<TimeSpan, Task>? delay = null)
    {
        _exeOf = exeOf ?? (pid => TrayHandoff.ExePathFromCommandLine(ProcessCommandLine.TryRead(pid))?.Trim());
        _start = start ?? StartTrayClient;
        _readRecord = readRecord ?? TrayHandoff.ReadInstallRecord;
        _delay = delay ?? (d => Task.Delay(d));
    }

    public async Task<TraySwapResult> SwapAsync(int trayPid, string storedName, Func<string?> readStoredName, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(readStoredName);

        string? exe;
        try { exe = _exeOf(trayPid); }
        catch { exe = null; }
        if (string.IsNullOrEmpty(exe))
        {
            return new TraySwapResult(TraySwapOutcome.InstallUnreadable);
        }

        // The fresh client reads the stored name as it starts, so the name has to be right first.
        if (!await StoredNameIsAsync(storedName, readStoredName, ct).ConfigureAwait(false))
        {
            return new TraySwapResult(TraySwapOutcome.StoredNameMismatch);
        }

        int? fresh;
        try { fresh = _start(exe); }
        catch { fresh = null; }
        if (fresh is not { } freshPid)
        {
            return new TraySwapResult(TraySwapOutcome.StartFailed);
        }

        for (var waited = TimeSpan.Zero; waited < RecordWait; waited += RecordPoll)
        {
            await _delay(RecordPoll).ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();

            TrayRecord record;
            try { record = _readRecord(exe); }
            catch { record = TrayRecord.Unreadable; }
            if (record.Kind == TrayRecordKind.Named && record.Pid == freshPid && !record.WindowGone)
            {
                return new TraySwapResult(TraySwapOutcome.Swapped, freshPid);
            }
        }

        return new TraySwapResult(TraySwapOutcome.RecordNotTaken, freshPid);
    }

    private async Task<bool> StoredNameIsAsync(string storedName, Func<string?> readStoredName, CancellationToken ct)
    {
        for (var waited = TimeSpan.Zero; ; waited += StoredNamePoll)
        {
            string? current;
            try { current = readStoredName(); }
            catch { current = null; }
            if (string.Equals(current, storedName, StringComparison.Ordinal))
            {
                return true;
            }

            if (waited >= StoredNameWait)
            {
                return false;
            }

            await _delay(StoredNamePoll).ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();
        }
    }

    private static int? StartTrayClient(string exe)
    {
        var info = new System.Diagnostics.ProcessStartInfo
        {
            FileName = exe,
            Arguments = TrayArgument,
            UseShellExecute = false,
            WorkingDirectory = Path.GetDirectoryName(exe) ?? string.Empty,
        };
        using var process = System.Diagnostics.Process.Start(info);
        return process?.Id;
    }
}
