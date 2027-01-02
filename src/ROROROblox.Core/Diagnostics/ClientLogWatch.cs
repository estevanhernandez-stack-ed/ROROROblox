using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace ROROROblox.Core.Diagnostics;

/// <summary>How a client log came to belong to an account.</summary>
public enum ClientLogBindRule
{
    None,

    /// <summary>The log's join line names the account's own user id.</summary>
    JoinLine,

    /// <summary>The log was created around a launch that had no other account's launch near it.</summary>
    Time,

    /// <summary>In a burst of launches, the one log left for the one launch left.</summary>
    Elimination,
}

/// <summary>An account's state changed. <see cref="Stale"/>: the event was already old when it was read, so it changes what is shown and raises nothing.</summary>
/// <remarks>
/// <see cref="ClientClosed"/> tells the two ways a state goes back to nothing apart: the account joined a
/// game (false), or its client exited and what the log said of that client is no longer true of anything
/// (true). A subscriber that treats both as "it landed" would forget, at the exit, that it had spoken.
/// </remarks>
public sealed record LandingChange(Guid AccountId, LandingState State, bool Stale, bool ClientClosed = false);

/// <summary>An account's client has exited and its log has had its last read. <see cref="FinalState"/> is what the log said at the end.</summary>
public sealed record LandingEnded(Guid AccountId, int Pid, LandingState FinalState);

/// <summary>An account's client joined a game, by its own log's join line. Once a client.</summary>
public sealed record ClientJoined(Guid AccountId, int Pid);

/// <summary>
/// Finds each tracked Roblox client's log, binds it to its account, reads it on a timer and publishes one
/// <see cref="LandingState"/> per account, in memory.
///
/// <para><b>Whose log is it.</b> A client log names its own account on one line only, the join timing line
/// (9 of 9 logs with a join, 2026-12-08 to 12-10). It never names its pid, and other lines carry other
/// accounts' ids: one refused client's log named two other saved accounts and not its own. So a log is
/// bound, in order: by its join line; by time, when it was created from <see cref="WindowBefore"/> before
/// to <see cref="WindowAfter"/> after an attach and no other account attached within
/// <see cref="NeighbourGap"/> of its creation; by elimination, when a burst of launches made one log each
/// and all but one are bound by their join lines. A log whose join line names another account is never
/// bound, whatever its time. An unbound log's signals are written to RoRoRo's log with no account and
/// published nowhere.</para>
///
/// <para><b>What it does to Roblox's folder:</b> lists it and reads from it. Nothing else.</para>
///
/// <para><b>Launches.</b> Nothing here is awaited by a launch. <see cref="OnAttached"/> and
/// <see cref="OnExited"/> return at once; <see cref="StateFor"/> and <see cref="IsCheckPending"/> read
/// memory and never touch a file. The reads run on a loop that exists only while a tracked client is
/// alive (<see cref="ReadInterval"/>), and once more when a client exits.</para>
///
/// <para><b>Not covered.</b> A client Roblox respawns under a pid the tracker never claimed is not followed
/// after the first pid exits. A launch handed to a tray client whose log was created outside the window is
/// bound only once it joins, so a join refused there is written down unbound.</para>
/// </summary>
public sealed class ClientLogWatch : IDisposable
{
    /// <summary>One read of every followed log this often while a tracked client is alive.</summary>
    public static readonly TimeSpan ReadInterval = TimeSpan.FromSeconds(30);

    /// <summary>A launch's own log is created from this long before its attach (measured: 2.3 s before at most).</summary>
    public static readonly TimeSpan WindowBefore = TimeSpan.FromSeconds(4);

    /// <summary>...to this long after it (measured: 8.0 s after at most).</summary>
    public static readonly TimeSpan WindowAfter = TimeSpan.FromSeconds(10);

    /// <summary>Another account's attach this close to a log's creation means time alone cannot say whose it is.</summary>
    public static readonly TimeSpan NeighbourGap = TimeSpan.FromSeconds(5);

    /// <summary>No time or elimination binding before this long after the attach: the window has to close and the neighbours have to be known.</summary>
    public static readonly TimeSpan SettleAfterAttach = WindowAfter + NeighbourGap;

    /// <summary>An event older than this when it is read is marked stale.</summary>
    public static readonly TimeSpan StaleAfter = TimeSpan.FromMinutes(2);

    /// <summary>
    /// A log whose last line is newer than this is being written. Of the seven game-client logs that ran
    /// over ten minutes (2026-12-08 to 12-10), five never went 20.2 s without a line and two went 120.1 s,
    /// so two minutes is a tenth of a second too short and five leaves room. A tray client's log goes
    /// quiet for up to three hours; it is followed only once something is written to it again.
    /// </summary>
    public static readonly TimeSpan LiveWithin = TimeSpan.FromMinutes(5);

    private static readonly TimeSpan HistoryKept = TimeSpan.FromMinutes(10);

    /// <summary>How long after an unsampled refusal its excerpt waits for the lines after it (1.46).</summary>
    public static readonly TimeSpan ExcerptDelay = TimeSpan.FromSeconds(60);
    private const int RetiredCap = 512;

    private readonly Func<string> _logDirectory;
    private readonly IClock _clock;
    private readonly Func<TimeSpan, CancellationToken, Task> _delay;
    private readonly ILogger _log;
    private readonly CancellationTokenSource _stop = new();

    // _gate guards the launch table and the loop flag; the two handlers hold it for a few instructions.
    // _pollLock serialises reads; file work happens under it and never under _gate.
    private readonly object _gate = new();
    private readonly object _pollLock = new();
    private readonly Dictionary<Guid, Launch> _launches = new();
    private readonly List<Launch> _history = new();
    private readonly List<Launch> _owedFinalRead = new();
    private readonly Dictionary<string, LogTrack> _tracks = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _retired = new(StringComparer.OrdinalIgnoreCase);
    private readonly IClientLogExcerpts? _excerpts;
    private readonly List<ClientLogExcerptRequest> _pendingExcerpts = new();
    private readonly ConcurrentDictionary<Guid, LandingState> _published = new();
    private bool _probeOlderLogs;
    private bool _loopRunning;
    private bool _timedReadsStopped;
    private bool _disposed;

    public ClientLogWatch(
        Func<string> logDirectory,
        IClock? clock = null,
        Func<TimeSpan, CancellationToken, Task>? delay = null,
        ILogger? log = null,
        IClientLogExcerpts? excerpts = null)
    {
        _logDirectory = logDirectory ?? throw new ArgumentNullException(nameof(logDirectory));
        _clock = clock ?? new SystemClock();
        _delay = delay ?? Task.Delay;
        _log = log ?? NullLogger.Instance;
        _excerpts = excerpts;
    }

    /// <summary>An account's state changed. Raised on a worker thread, never on the caller of a handler.</summary>
    public event EventHandler<LandingChange>? Changed;

    /// <summary>A client exited and its log has been read to where it stood. Raised on a worker thread.</summary>
    public event EventHandler<LandingEnded>? Ended;

    /// <summary>
    /// A followed client's log showed a join. <see cref="Changed"/> cannot say it: a join with nothing wrong
    /// before it changes no state. Raised on a worker thread.
    /// </summary>
    public event EventHandler<ClientJoined>? Joined;

    /// <summary>The account's state as last read. Memory only.</summary>
    public LandingState StateFor(Guid accountId) =>
        _published.TryGetValue(accountId, out var state) ? state : LandingState.None;

    /// <summary>
    /// A human check stands between this account and a game. Stays true after its client closes, until a
    /// client of that account joins a game on this PC or RoRoRo restarts. Memory only.
    /// </summary>
    public bool IsCheckPending(Guid accountId) => StateFor(accountId).IsCheckPending;

    /// <summary>A live client of this account is being followed.</summary>
    public bool IsTracking(Guid accountId)
    {
        lock (_gate)
        {
            return _launches.TryGetValue(accountId, out var launch) && launch.Alive;
        }
    }

    /// <summary>The read loop is alive. It is only while a tracked client is.</summary>
    internal bool LoopRunning
    {
        get { lock (_gate) { return _loopRunning; } }
    }

    /// <summary>The read an exit scheduled, for tests to await.</summary>
    internal Task? LastExitRead { get; private set; }

    /// <summary>
    /// A client attached for this account. <paramref name="robloxUserId"/> is the account's own id when
    /// RoRoRo knows it; without it the join line cannot bind. Returns at once.
    /// </summary>
    public void OnAttached(Guid accountId, long? robloxUserId, int pid, DateTimeOffset attachedAtUtc)
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            if (_launches.TryGetValue(accountId, out var earlier))
            {
                // The older client's log is let go at the next read. If its exit is still owed a last
                // read, that read still happens; it reports the end and publishes nothing.
                earlier.Replaced = true;
                earlier.Alive = false;
            }

            // A check that was pending when the last client closed is still pending for this one, until it joins.
            var carried = _published.TryGetValue(accountId, out var last) && last.IsCheckPending ? last : null;
            var launch = new Launch(accountId, robloxUserId is > 0 ? robloxUserId : null, pid, attachedAtUtc, carried);
            _launches[accountId] = launch;
            _history.Add(launch);
            _probeOlderLogs = true;

            if (_loopRunning || _timedReadsStopped)
            {
                return;
            }

            _loopRunning = true;
        }

        _ = Task.Run(LoopAsync);
    }

    /// <summary>
    /// Ends the read loop and starts no other. Attaches and exits are still tracked, an exit still gets
    /// its one read, and <see cref="Poll"/> still works: a test host that must not leave a timer behind
    /// stops the loop and reads when it chooses. Production never calls this.
    /// </summary>
    public void StopTimedReads()
    {
        lock (_gate)
        {
            _timedReadsStopped = true;
        }

        try { _stop.Cancel(); }
        catch (ObjectDisposedException) { }
    }

    /// <summary>The account's client exited. One more read is scheduled; returns at once. The exit of an older client the account has since replaced is ignored.</summary>
    public void OnExited(Guid accountId, int pid)
    {
        lock (_gate)
        {
            if (_disposed
                || !_launches.TryGetValue(accountId, out var launch)
                || launch.Pid != pid
                || !launch.Alive)
            {
                return;
            }

            launch.Alive = false;
            _owedFinalRead.Add(launch);
        }

        LastExitRead = Task.Run(Poll);
    }

    /// <summary>
    /// One pass: find new logs, read what each followed log has written, bind, fold, publish. Called by
    /// the loop and by an exit; tests call it directly. Never throws.
    /// </summary>
    internal void Poll()
    {
        var changes = new List<LandingChange>();
        var ended = new List<LandingEnded>();
        var joined = new List<ClientJoined>();
        var excerpts = new List<ClientLogExcerptRequest>();

        try
        {
            lock (_pollLock)
            {
                PollLocked(changes, ended, joined);
                TakeDueExcerpts(_clock.UtcNow, excerpts);
            }
        }
        catch (Exception ex)
        {
            _log.LogDebug(ex, "Client log read threw; nothing is changed by it.");
        }

        // Outside the locks: a keep re-reads one log file. Keep never throws.
        foreach (var request in excerpts)
        {
            _excerpts?.Keep(request);
        }

        foreach (var join in joined)
        {
            Raise(Joined, join);
        }

        foreach (var change in changes)
        {
            Raise(Changed, change);
        }

        foreach (var end in ended)
        {
            Raise(Ended, end);
        }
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

        try { _stop.Cancel(); }
        catch (ObjectDisposedException) { }
    }

    private async Task LoopAsync()
    {
        // The loop that ends by finding no client clears the flag itself, under the lock an attach takes.
        // Clearing it again on the way out could clear the flag of a loop a later attach has started.
        var cleared = false;
        try
        {
            while (true)
            {
                await _delay(ReadInterval, _stop.Token).ConfigureAwait(false);
                if (_stop.IsCancellationRequested)
                {
                    return;
                }

                Poll();

                lock (_gate)
                {
                    if (!_launches.Values.Any(l => l.Alive))
                    {
                        _loopRunning = false;
                        cleared = true;
                        return;
                    }
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            _log.LogDebug(ex, "Client log read loop ended on an exception.");
        }
        finally
        {
            if (!cleared)
            {
                lock (_gate)
                {
                    _loopRunning = false;
                }
            }
        }
    }

    private void PollLocked(List<LandingChange> changes, List<LandingEnded> ended, List<ClientJoined> joined)
    {
        var now = _clock.UtcNow;
        List<Launch> active;
        List<Launch> closing;
        List<Launch> history;
        bool probeOlder;

        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _history.RemoveAll(l => !l.Alive && now - l.AttachedAtUtc > HistoryKept);
            history = _history.ToList();
            closing = _owedFinalRead.ToList();
            _owedFinalRead.Clear();
            active = _launches.Values.Where(l => l.Alive).Concat(closing).Distinct().ToList();
            probeOlder = _probeOlderLogs;
            _probeOlderLogs = false;
        }

        if (active.Count == 0)
        {
            _tracks.Clear();
            return;
        }

        Discover(active, now, probeOlder);
        ReadAll();
        Bind(active, history, now);

        foreach (var launch in active)
        {
            launch.LastState = Fold(launch);
            if (!launch.JoinReported && _tracks.Values.Any(t => t.Owner == launch && t.Own.SawJoin))
            {
                launch.JoinReported = true;
                joined.Add(new ClientJoined(launch.AccountId, launch.Pid));
            }

            if (!launch.Replaced)
            {
                SetPublished(launch.AccountId, launch.LastState, now, changes);
            }
        }

        foreach (var launch in closing)
        {
            Close(launch, changes, ended);
        }

        Prune(now);
    }

    private void Discover(List<Launch> active, DateTimeOffset now, bool probeOlder)
    {
        string directory;
        try
        {
            directory = _logDirectory();
            if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory))
            {
                return;
            }
        }
        catch
        {
            return;
        }

        IEnumerable<string> paths;
        try
        {
            paths = Directory.EnumerateFiles(directory, "*_Player_*.log").ToList();
        }
        catch
        {
            return;
        }

        foreach (var path in paths)
        {
            // Each client also writes a crash-handler log beside its own, under the same stamp.
            if (Path.GetFileName(path).Contains("CrashHandler", StringComparison.OrdinalIgnoreCase)
                || _tracks.ContainsKey(path)
                || _retired.Contains(path))
            {
                continue;
            }

            DateTimeOffset created;
            try
            {
                created = new DateTimeOffset(File.GetCreationTimeUtc(path), TimeSpan.Zero);
            }
            catch
            {
                continue;
            }

            var inAWindow = active.Any(l => InWindow(created, l));
            if (!inAWindow)
            {
                // An older log is followed only when it is still being written: a client that was running
                // before RoRoRo started, or a tray client a launch was handed to. Looked for once per attach.
                if (!probeOlder
                    || !ClientLogFollower.TryReadLastLineTime(path, out var lastLine)
                    || now - lastLine > LiveWithin)
                {
                    continue;
                }
            }

            _tracks[path] = new LogTrack(path, created);
        }
    }

    private void ReadAll()
    {
        foreach (var track in _tracks.Values)
        {
            var lines = track.Follower.ReadNew();
            if (lines.Count == 0)
            {
                continue;
            }

            foreach (var line in lines)
            {
                var signal = ClientLogSignals.Parse(line);
                if (signal is null)
                {
                    if (ClientLogSignals.UnsampledRefusedJoinPath(line) is { } path && track.UnsampledPaths.Add(path))
                    {
                        _log.LogInformation(
                            "A Roblox client log shows a 403 on a join request RoRoRo has no sample of: {Path}. Nothing is shown for it.",
                            path);
                        NoteExcerpt(track, line, path);
                    }

                    continue;
                }

                if (signal is { Kind: ClientLogSignalKind.JoinRefused, Request: JoinRequestKind.PrivateServer, Challenged: false }
                    && track.UnsampledPaths.Add("join-private-game"))
                {
                    _log.LogInformation(
                        "A Roblox client log shows a 403 on a private-server join without Roblox's challenge mark. It counts as a human check only if a check page is drawn within {Seconds} s.",
                        (int)LandingFold.CheckPairWindow.TotalSeconds);
                    NoteExcerpt(track, line, "join-private-game");
                }

                track.Signals.Add(signal);
                track.Own.Apply(signal, track.Path);
                if (signal.Kind == ClientLogSignalKind.Joined && signal.UserId is { } userId)
                {
                    track.Named.Add(userId);
                }
            }

            for (var i = lines.Count - 1; i >= 0; i--)
            {
                if (ClientLogSignals.TryParseTime(lines[i], out var at))
                {
                    track.LastLineUtc = at;
                    break;
                }
            }
        }
    }

    /// <summary>Notes an unsampled refusal for an excerpt (1.46; the owner's ruling, 2026-12-18).</summary>
    private void NoteExcerpt(LogTrack track, string line, string shape)
    {
        if (_excerpts is not null)
        {
            _pendingExcerpts.Add(new ClientLogExcerptRequest(track.Path, line, shape, _clock.UtcNow));
        }
    }

    /// <summary>
    /// Hands over each noted excerpt once <see cref="ExcerptDelay"/> has passed, or as soon as its log is
    /// no longer followed: a closed client's log is complete, and the loop stops when no client is left.
    /// </summary>
    private void TakeDueExcerpts(DateTimeOffset now, List<ClientLogExcerptRequest> due)
    {
        for (var i = _pendingExcerpts.Count - 1; i >= 0; i--)
        {
            var request = _pendingExcerpts[i];
            if (now - request.DetectedAtUtc >= ExcerptDelay || !_tracks.ContainsKey(request.LogPath))
            {
                due.Insert(0, request);
                _pendingExcerpts.RemoveAt(i);
            }
        }
    }

    private void Bind(List<Launch> active, List<Launch> history, DateTimeOffset now)
    {
        // A bound log that turns out to name another account was never this account's.
        foreach (var track in _tracks.Values)
        {
            if (track.Owner is { UserId: { } own } owner && track.Named.Any(id => id != own))
            {
                _log.LogWarning(
                    "A client log bound to account {AccountId} by {Rule} names another account on its join line; it is unbound and shows nothing.",
                    owner.AccountId, track.Rule);
                track.Owner = null;
                track.Rule = ClientLogBindRule.None;
                track.NeverBind = true;
            }
        }

        // 1. The join line.
        foreach (var track in _tracks.Values)
        {
            if (track.Owner is not null || track.NeverBind || track.Named.Count != 1)
            {
                continue;
            }

            // The log must have been written since this client attached: a log from an earlier client of
            // the same account, closed minutes ago, names the account too and says nothing about this one.
            var named = track.Named.First();
            if (active.FirstOrDefault(l => l.UserId == named) is { } launch
                && track.LastLineUtc is { } lastLine
                && lastLine >= launch.AttachedAtUtc - WindowBefore)
            {
                BindTo(track, launch, ClientLogBindRule.JoinLine);
            }
        }

        // 2. Time, for a launch with no other account's launch near the log.
        foreach (var launch in active)
        {
            if (now < launch.AttachedAtUtc + SettleAfterAttach)
            {
                continue;
            }

            foreach (var track in _tracks.Values)
            {
                if (track.Owner is not null || track.NeverBind || track.Named.Count != 0 || !InWindow(track.CreatedUtc, launch))
                {
                    continue;
                }

                var crowded = history.Any(other =>
                    other.AccountId != launch.AccountId
                    && (other.AttachedAtUtc - track.CreatedUtc).Duration() <= NeighbourGap);
                if (!crowded)
                {
                    BindTo(track, launch, ClientLogBindRule.Time);
                }
            }
        }

        // 3. Elimination, in a burst where each launch made one log.
        var ordered = history.Where(l => !l.Replaced && !l.Closed).OrderBy(l => l.AttachedAtUtc).ToList();
        var start = 0;
        while (start < ordered.Count)
        {
            var end = start;
            while (end + 1 < ordered.Count
                && ordered[end + 1].AttachedAtUtc - ordered[end].AttachedAtUtc <= WindowBefore + WindowAfter)
            {
                end++;
            }

            if (end > start)
            {
                BindByElimination(ordered.GetRange(start, end - start + 1), history, now);
            }

            start = end + 1;
        }
    }

    private void BindByElimination(List<Launch> burst, List<Launch> history, DateTimeOffset now)
    {
        var first = burst[0].AttachedAtUtc;
        var last = burst[^1].AttachedAtUtc;
        if (now < last + SettleAfterAttach)
        {
            return;
        }

        // A launch that has since closed or been replaced took its log with it; the count no longer holds.
        var from = first - WindowBefore;
        var to = last + WindowAfter;
        if (history.Any(l => (l.Replaced || l.Closed) && l.AttachedAtUtc >= from - WindowAfter && l.AttachedAtUtc <= to + WindowBefore))
        {
            return;
        }

        var logs = _tracks.Values.Where(t => t.CreatedUtc >= from && t.CreatedUtc <= to).ToList();
        if (logs.Count != burst.Count)
        {
            return;
        }

        var unbound = logs.Where(t => t.Owner is null && !t.NeverBind && t.Named.Count == 0).ToList();
        var byJoin = logs.Where(t => t.Rule == ClientLogBindRule.JoinLine && t.Owner is not null && burst.Contains(t.Owner)).ToList();
        if (unbound.Count != 1 || byJoin.Count != burst.Count - 1 || byJoin.Select(t => t.Owner).Distinct().Count() != byJoin.Count)
        {
            return;
        }

        var left = burst.Where(l => byJoin.All(t => t.Owner != l)).ToList();
        if (left.Count == 1 && InWindow(unbound[0].CreatedUtc, left[0]))
        {
            BindTo(unbound[0], left[0], ClientLogBindRule.Elimination);
        }
    }

    private void BindTo(LogTrack track, Launch launch, ClientLogBindRule rule)
    {
        track.Owner = launch;
        track.Rule = rule;
        _log.LogInformation(
            "Client log bound to account {AccountId} by {Rule} (log created {CreatedUtc:O}, client attached {AttachedUtc:O}).",
            launch.AccountId, rule, track.CreatedUtc, launch.AttachedAtUtc);
    }

    private LandingState Fold(Launch launch)
    {
        var fold = new LandingFold();
        var signals = _tracks.Values
            .Where(t => t.Owner == launch)
            .SelectMany(t => t.Signals.Select((signal, index) => (signal, t.Path, index)))
            .OrderBy(x => x.signal.AtUtc)
            .ThenBy(x => x.Path, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.index);
        foreach (var (signal, path, _) in signals)
        {
            fold.Apply(signal, path);
        }

        if (fold.UnpairedChecksDisplayed > launch.UnpairedChecksLogged)
        {
            launch.UnpairedChecksLogged = fold.UnpairedChecksDisplayed;
            _log.LogInformation(
                "The client of account {AccountId} drew a check page with no refused join before it. No case of that is on record; nothing is shown for it.",
                launch.AccountId);
        }

        return fold.State.Kind != LandingKind.None
            ? fold.State
            : fold.SawJoin ? LandingState.None : launch.Carried ?? LandingState.None;
    }

    private void Close(Launch launch, List<LandingChange> changes, List<LandingEnded> ended)
    {
        launch.Closed = true;
        var final = launch.LastState;
        ended.Add(new LandingEnded(launch.AccountId, launch.Pid, final));

        lock (_gate)
        {
            if (_launches.TryGetValue(launch.AccountId, out var current) && ReferenceEquals(current, launch))
            {
                _launches.Remove(launch.AccountId);
            }
            else
            {
                // The account attached again while this read ran: the newer client owns what is published.
                return;
            }
        }

        // With the client gone, only a pending check is still true of the account.
        if (!final.IsCheckPending && final.Kind != LandingKind.None)
        {
            _published.TryRemove(launch.AccountId, out _);
            changes.Add(new LandingChange(launch.AccountId, LandingState.None, Stale: false, ClientClosed: true));
        }
    }

    private void SetPublished(Guid accountId, LandingState state, DateTimeOffset now, List<LandingChange> changes)
    {
        var before = StateFor(accountId);
        if (state == before)
        {
            return;
        }

        if (state.Kind == LandingKind.None)
        {
            _published.TryRemove(accountId, out _);
            _log.LogInformation("Account {AccountId} joined a game; what its client log said before ({Before}) is cleared.", accountId, before.Kind);
            changes.Add(new LandingChange(accountId, state, Stale: false));
            return;
        }

        _published[accountId] = state;
        var stale = state.AtUtc is { } at && now - at > StaleAfter;
        _log.LogWarning(
            "Account {AccountId}: Roblox's client log says {State} at {AtUtc:O} (request {Request} #{RequestNumber}, code {Code}, after a check {AfterCheck}, already old when read {Stale}).",
            accountId, state.Kind, state.AtUtc, state.Request, state.RequestNumber, state.Code, state.AfterCheck, stale);
        changes.Add(new LandingChange(accountId, state, stale));
    }

    private void Prune(DateTimeOffset now)
    {
        List<string>? drop = null;
        foreach (var track in _tracks.Values)
        {
            var ownerGone = track.Owner is { } owner && (owner.Closed || owner.Replaced);
            var quiet = track.Owner is null
                && !track.Follower.Behind
                && now - (track.LastLineUtc ?? track.CreatedUtc) > LiveWithin;

            if (track.Owner is null && track.Own.State.Kind != LandingKind.None && track.Own.State.Kind != track.UnboundKindLogged)
            {
                track.UnboundKindLogged = track.Own.State.Kind;
                _log.LogInformation(
                    "A Roblox client log no account is bound to says {State} at {AtUtc:O} (log created {CreatedUtc:O}). Nothing is shown for it.",
                    track.Own.State.Kind, track.Own.State.AtUtc, track.CreatedUtc);
            }

            if (ownerGone || quiet)
            {
                (drop ??= new List<string>()).Add(track.Path);
            }
        }

        if (drop is null)
        {
            return;
        }

        foreach (var path in drop)
        {
            _tracks.Remove(path);
            _retired.Add(path);
        }

        if (_retired.Count > RetiredCap)
        {
            _retired.RemoveWhere(path => !File.Exists(path));
        }
    }

    private static bool InWindow(DateTimeOffset createdUtc, Launch launch) =>
        createdUtc >= launch.AttachedAtUtc - WindowBefore && createdUtc <= launch.AttachedAtUtc + WindowAfter;

    private void Raise<T>(EventHandler<T>? handler, T args)
    {
        try
        {
            handler?.Invoke(this, args);
        }
        catch (Exception ex)
        {
            _log.LogDebug(ex, "A client log subscriber threw; the read goes on.");
        }
    }

    private sealed class Launch(Guid accountId, long? userId, int pid, DateTimeOffset attachedAtUtc, LandingState? carried)
    {
        public Guid AccountId { get; } = accountId;
        public long? UserId { get; } = userId;
        public int Pid { get; } = pid;
        public DateTimeOffset AttachedAtUtc { get; } = attachedAtUtc;
        public LandingState? Carried { get; } = carried;

        // Written under _gate.
        public bool Alive { get; set; } = true;
        public bool Replaced { get; set; }

        // Written under _pollLock.
        public bool Closed { get; set; }
        public bool JoinReported { get; set; }
        public LandingState LastState { get; set; } = LandingState.None;
        public int UnpairedChecksLogged { get; set; }
    }

    private sealed class LogTrack(string path, DateTimeOffset createdUtc)
    {
        public string Path { get; } = path;
        public DateTimeOffset CreatedUtc { get; } = createdUtc;
        public ClientLogFollower Follower { get; } = new(path);
        public List<ClientLogSignal> Signals { get; } = new();
        public LandingFold Own { get; } = new();
        public HashSet<long> Named { get; } = new();
        public HashSet<string> UnsampledPaths { get; } = new(StringComparer.Ordinal);
        public Launch? Owner { get; set; }
        public ClientLogBindRule Rule { get; set; }
        public bool NeverBind { get; set; }
        public DateTimeOffset? LastLineUtc { get; set; }
        public LandingKind UnboundKindLogged { get; set; }
    }
}
