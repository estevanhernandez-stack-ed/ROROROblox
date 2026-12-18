namespace ROROROblox.Core.Diagnostics;

/// <summary>What a client's log says happened to it, as one word.</summary>
public enum LandingKind
{
    /// <summary>Nothing on record, or a join since.</summary>
    None,

    /// <summary>Roblox refused a join and no human check was drawn.</summary>
    JoinRefused,

    /// <summary>Roblox refused a join and its human check is on the client's screen.</summary>
    CheckWaiting,

    /// <summary>Roblox disconnected the client and gave a code.</summary>
    Dropped,

    /// <summary>The client lost its connection to the game server.</summary>
    ConnectionLost,
}

/// <summary>One client's state, folded from its log. Value equality: two reads that say the same thing are the same state.</summary>
public sealed record LandingState(LandingKind Kind)
{
    public static readonly LandingState None = new(LandingKind.None);

    /// <summary>When the state began, on the log's own clock.</summary>
    public DateTimeOffset? AtUtc { get; init; }

    /// <summary>On a drop: Roblox's code.</summary>
    public int? Code { get; init; }

    /// <summary>On a drop: the human check was on screen when it came.</summary>
    public bool AfterCheck { get; init; }

    /// <summary>On a refused join or a waiting check: which request was refused.</summary>
    public JoinRequestKind? Request { get; init; }

    /// <summary>On a refused join or a waiting check: the request's number in the log.</summary>
    public int? RequestNumber { get; init; }

    /// <summary>On a refused join or a waiting check: the refusal carried <c>challengedByGcs</c>.</summary>
    public bool Challenged { get; init; }

    /// <summary>
    /// A human check stands between this account and a game: nothing automatic may launch it until it joins.
    /// True for a waiting check, a refused join and a drop that followed a check.
    /// </summary>
    public bool IsCheckPending =>
        Kind is LandingKind.CheckWaiting or LandingKind.JoinRefused || (Kind == LandingKind.Dropped && AfterCheck);
}

/// <summary>
/// Folds a client's signals, in order, into one <see cref="LandingState"/>.
///
/// <list type="bullet">
/// <item>A refused join is <see cref="LandingKind.JoinRefused"/>. One request number is one refusal: Roblox
/// reports the same refused request again, seconds later and once more at shutdown hours later.</item>
/// <item><c>challengeDisplayed</c> within <see cref="CheckPairWindow"/> of a refused join makes it
/// <see cref="LandingKind.CheckWaiting"/>. With no refused join before it, it changes nothing: no case of that
/// is on record, and other kinds of check may use the same page.</item>
/// <item>A refused private-server join (<see cref="JoinRequestKind.PrivateServer"/>) without <c>challengedByGcs</c>
/// changes nothing on its own. It is held as <see cref="UnconfirmedRefusal"/> and becomes
/// <see cref="LandingKind.CheckWaiting"/> only if <c>challengeDisplayed</c> follows within <see cref="CheckPairWindow"/>.
/// One case is on record and its raw line was lost, so a 403 there for another reason (no access to the server,
/// say) must not hold the account.</item>
/// <item>A drop keeps whether a check was waiting when it came.</item>
/// <item>A lost connection does not replace a waiting check or a drop after one: the check is the more
/// particular truth, and both mean the client is not in a game.</item>
/// <item>A join clears everything.</item>
/// </list>
/// </summary>
public sealed class LandingFold
{
    /// <summary>How long after a refused join a drawn check still belongs to it. Measured: 2.2 s (2026-12-09).</summary>
    public static readonly TimeSpan CheckPairWindow = TimeSpan.FromSeconds(60);

    private readonly HashSet<(string Source, int Number)> _refusedRequests = new();

    public LandingState State { get; private set; } = LandingState.None;

    /// <summary>A join line has been folded. A launch that has joined owes nothing to an earlier check.</summary>
    public bool SawJoin { get; private set; }

    /// <summary>The furthest the check page got since the last join, or null.</summary>
    public CheckStage? LastCheckStage { get; private set; }

    /// <summary><c>challengeDisplayed</c> lines that had no refused join to belong to. Written down, shown nowhere.</summary>
    public int UnpairedChecksDisplayed { get; private set; }

    /// <summary>
    /// The latest refused private-server join with no <c>challengedByGcs</c> and no check drawn after it yet, or
    /// null. It is not a state: it waits for a check page, and a join clears it.
    /// </summary>
    public ClientLogSignal? UnconfirmedRefusal { get; private set; }

    /// <summary>
    /// Folds one signal; true when <see cref="State"/> changed. <paramref name="source"/> names the log the
    /// signal came from, because request numbers are per client.
    /// </summary>
    public bool Apply(ClientLogSignal signal, string source = "")
    {
        ArgumentNullException.ThrowIfNull(signal);
        var before = State;

        switch (signal.Kind)
        {
            case ClientLogSignalKind.Joined:
                SawJoin = true;
                LastCheckStage = null;
                UnconfirmedRefusal = null;
                State = LandingState.None;
                break;

            case ClientLogSignalKind.JoinRefused:
                if (signal.RequestNumber is { } number && !_refusedRequests.Add((source, number)))
                {
                    return false;
                }

                if (signal.Request == JoinRequestKind.PrivateServer && !signal.Challenged)
                {
                    UnconfirmedRefusal = signal;
                    break;
                }

                if (State.Kind != LandingKind.CheckWaiting)
                {
                    State = new LandingState(LandingKind.JoinRefused)
                    {
                        AtUtc = signal.AtUtc,
                        Request = signal.Request,
                        RequestNumber = signal.RequestNumber,
                        Challenged = signal.Challenged,
                    };
                }

                break;

            case ClientLogSignalKind.CheckStage:
                if (signal.Stage is { } stage && (LastCheckStage is not { } last || stage > last))
                {
                    LastCheckStage = stage;
                }

                if (signal.Stage != CheckStage.Displayed || State.Kind == LandingKind.CheckWaiting)
                {
                    break;
                }

                if (State.Kind == LandingKind.JoinRefused
                    && State.AtUtc is { } refusedAt
                    && signal.AtUtc - refusedAt <= CheckPairWindow)
                {
                    State = new LandingState(LandingKind.CheckWaiting)
                    {
                        AtUtc = signal.AtUtc,
                        Request = State.Request,
                        RequestNumber = State.RequestNumber,
                        Challenged = State.Challenged,
                    };
                }
                else if (UnconfirmedRefusal is { } unconfirmed
                    && signal.AtUtc >= unconfirmed.AtUtc
                    && signal.AtUtc - unconfirmed.AtUtc <= CheckPairWindow)
                {
                    State = new LandingState(LandingKind.CheckWaiting)
                    {
                        AtUtc = signal.AtUtc,
                        Request = unconfirmed.Request,
                        RequestNumber = unconfirmed.RequestNumber,
                        Challenged = false,
                    };
                }
                else
                {
                    UnpairedChecksDisplayed++;
                }

                UnconfirmedRefusal = null;

                break;

            case ClientLogSignalKind.Dropped:
                State = new LandingState(LandingKind.Dropped)
                {
                    AtUtc = signal.AtUtc,
                    Code = signal.Code,
                    AfterCheck = State.Kind == LandingKind.CheckWaiting || (State.Kind == LandingKind.Dropped && State.AfterCheck),
                };
                break;

            case ClientLogSignalKind.ConnectionLost:
                if (State.Kind != LandingKind.CheckWaiting && !(State.Kind == LandingKind.Dropped && State.AfterCheck))
                {
                    State = new LandingState(LandingKind.ConnectionLost) { AtUtc = signal.AtUtc };
                }

                break;
        }

        return State != before;
    }

    /// <summary>Folds every signal of <paramref name="lines"/> in order and returns the fold. For tests and the replay.</summary>
    public static LandingFold OfLines(IEnumerable<string> lines, string source = "")
    {
        ArgumentNullException.ThrowIfNull(lines);
        var fold = new LandingFold();
        foreach (var line in lines)
        {
            if (ClientLogSignals.Parse(line) is { } signal)
            {
                fold.Apply(signal, source);
            }
        }

        return fold;
    }
}
