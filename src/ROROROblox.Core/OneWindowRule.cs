namespace ROROROblox.Core;

/// <summary>Who started a launch: a click, which can be asked, or RoRoRo on its own, which cannot.</summary>
public enum LaunchOrigin
{
    Person,
    Automatic,
}

/// <summary>Why only one Roblox window can open.</summary>
public enum OneWindowReason
{
    /// <summary>Roblox holds the singleton name itself.</summary>
    RobloxHoldsLock,

    /// <summary>Multi-instance is off and nobody holds the name: the user released it.</summary>
    TurnedOff,

    /// <summary>The lock was held and its handle was lost.</summary>
    LockLost,
}

/// <summary>What a launch does in the current state.</summary>
public abstract record OneWindowVerdict
{
    private OneWindowVerdict()
    {
    }

    /// <summary>Launch as usual.</summary>
    public sealed record Go : OneWindowVerdict;

    /// <summary>A person's launch: tell them why before anything starts.</summary>
    public sealed record Ask(OneWindowReason Reason) : OneWindowVerdict;

    /// <summary>An automatic launch: do not start it.</summary>
    public sealed record Refuse(OneWindowReason Reason) : OneWindowVerdict;
}

/// <summary>
/// Decides whether a launch goes ahead, asks, or is refused when only one Roblox window can open.
/// Pure and unit-tested. The load-bearing invariant: a launch that would have worked (no game window
/// open, the lock held, or a compatible tool holding the name) is never asked about or refused.
/// </summary>
public static class OneWindowRule
{
    /// <param name="state">The multi-instance state the tray shows.</param>
    /// <param name="holder">Who holds the singleton name when RoRoRo does not.</param>
    /// <param name="windowedClients">Roblox clients that have a window. A tray client has none.</param>
    /// <param name="origin">Whether a person or RoRoRo started the launch.</param>
    public static OneWindowVerdict Decide(
        MultiInstanceState state, NameHolder holder, int windowedClients, LaunchOrigin origin)
    {
        // Order matters: each line assumes the ones above it did not apply.
        if (windowedClients <= 0
            || state == MultiInstanceState.On
            || (state == MultiInstanceState.Off && holder == NameHolder.CompatibleTool))
        {
            return new OneWindowVerdict.Go();
        }

        var reason = state == MultiInstanceState.Error ? OneWindowReason.LockLost
            : holder == NameHolder.Roblox ? OneWindowReason.RobloxHoldsLock
            : OneWindowReason.TurnedOff;

        return origin == LaunchOrigin.Person
            ? new OneWindowVerdict.Ask(reason)
            : new OneWindowVerdict.Refuse(reason);
    }
}
