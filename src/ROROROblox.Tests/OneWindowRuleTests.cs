using ROROROblox.Core;
using Xunit;

namespace ROROROblox.Tests;

/// <summary>
/// The one-window decision table, row by row and crossed with both origins. Expectations are written
/// out, never computed, so a change to the rule cannot change what the test asks of it. See
/// docs/cart-runs/2026-12-25-launch-warning/spec.md.
/// </summary>
public class OneWindowRuleTests
{
    public static TheoryData<MultiInstanceState, NameHolder> EveryStateAndHolder()
    {
        var data = new TheoryData<MultiInstanceState, NameHolder>();
        foreach (var state in Enum.GetValues<MultiInstanceState>())
        {
            foreach (var holder in Enum.GetValues<NameHolder>())
            {
                data.Add(state, holder);
            }
        }

        return data;
    }

    // Row 1. A count of 0 is also what a box with only a windowless tray client passes: the caller
    // counts clients that have a window, so the tray client never reaches the rule.
    [Theory]
    [MemberData(nameof(EveryStateAndHolder))]
    public void NoGameWindow_Go_InEveryStateAndHolder(MultiInstanceState state, NameHolder holder)
    {
        foreach (var origin in Enum.GetValues<LaunchOrigin>())
        {
            foreach (var windowedClients in new[] { 0, -1 })
            {
                Assert.Equal(
                    new OneWindowVerdict.Go(),
                    OneWindowRule.Decide(state, holder, windowedClients, origin));
            }
        }
    }

    // Row 2.
    [Theory]
    [InlineData(NameHolder.None, LaunchOrigin.Person)]
    [InlineData(NameHolder.None, LaunchOrigin.Automatic)]
    [InlineData(NameHolder.CompatibleTool, LaunchOrigin.Person)]
    [InlineData(NameHolder.CompatibleTool, LaunchOrigin.Automatic)]
    [InlineData(NameHolder.Roblox, LaunchOrigin.Person)]
    [InlineData(NameHolder.Roblox, LaunchOrigin.Automatic)]
    public void On_Go(NameHolder holder, LaunchOrigin origin)
    {
        Assert.Equal(
            new OneWindowVerdict.Go(),
            OneWindowRule.Decide(MultiInstanceState.On, holder, 1, origin));
    }

    // Row 3: the shared lock. Multi-instance works, so nothing may be asked or refused.
    [Theory]
    [InlineData(LaunchOrigin.Person)]
    [InlineData(LaunchOrigin.Automatic)]
    public void Off_CompatibleToolHoldsTheName_Go(LaunchOrigin origin)
    {
        Assert.Equal(
            new OneWindowVerdict.Go(),
            OneWindowRule.Decide(MultiInstanceState.Off, NameHolder.CompatibleTool, 2, origin));
    }

    // Rows 4 to 6, a person's launch.
    [Theory]
    [InlineData(MultiInstanceState.Error, NameHolder.None, OneWindowReason.LockLost)]
    [InlineData(MultiInstanceState.Error, NameHolder.CompatibleTool, OneWindowReason.LockLost)]
    [InlineData(MultiInstanceState.Error, NameHolder.Roblox, OneWindowReason.LockLost)]
    [InlineData(MultiInstanceState.Off, NameHolder.Roblox, OneWindowReason.RobloxHoldsLock)]
    [InlineData(MultiInstanceState.Off, NameHolder.None, OneWindowReason.TurnedOff)]
    public void NotOn_WindowOpen_Person_Asks(MultiInstanceState state, NameHolder holder, OneWindowReason reason)
    {
        Assert.Equal(
            new OneWindowVerdict.Ask(reason),
            OneWindowRule.Decide(state, holder, 1, LaunchOrigin.Person));
    }

    // Rows 4 to 6, an automatic launch.
    [Theory]
    [InlineData(MultiInstanceState.Error, NameHolder.None, OneWindowReason.LockLost)]
    [InlineData(MultiInstanceState.Error, NameHolder.CompatibleTool, OneWindowReason.LockLost)]
    [InlineData(MultiInstanceState.Error, NameHolder.Roblox, OneWindowReason.LockLost)]
    [InlineData(MultiInstanceState.Off, NameHolder.Roblox, OneWindowReason.RobloxHoldsLock)]
    [InlineData(MultiInstanceState.Off, NameHolder.None, OneWindowReason.TurnedOff)]
    public void NotOn_WindowOpen_Automatic_Refuses(MultiInstanceState state, NameHolder holder, OneWindowReason reason)
    {
        Assert.Equal(
            new OneWindowVerdict.Refuse(reason),
            OneWindowRule.Decide(state, holder, 1, LaunchOrigin.Automatic));
    }
}
