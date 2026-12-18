using ROROROblox.Core.Discord;

namespace ROROROblox.Tests.Discord;

public class AlertRouterTests
{
    private static readonly DateTimeOffset Now = new(2026, 8, 3, 3, 14, 0, TimeSpan.Zero);
    private static readonly Guid AccountA = Guid.NewGuid();
    private static readonly Guid AccountB = Guid.NewGuid();

    private static AlertTrigger Trigger(AlertKind kind, Guid id, string name, DateTimeOffset? at = null) =>
        new(kind, id, name, $"real_{name}", "Pet Simulator 99!", 4_000_000_000, at ?? Now);

    private static readonly Dictionary<AlertCooldownKey, DateTimeOffset> NothingSentYet = new();

    [Fact]
    public void Route_TriggerSetToNone_ProducesNothing()
    {
        // Every box unticked. Not the default since 1.46 (see the test below).
        var routed = AlertRouter.Route(
            [Trigger(AlertKind.AccountDroppedOut, AccountA, "A")],
            new DiscordConfig { DroppedOutDestinations = [] }, NothingSentYet, Now);

        Assert.Empty(routed);
    }

    [Fact]
    public void Route_ADropAlertNobodyRouted_GoesToTheDesktop_AndAChosenOneKeepsItsChoice()
    {
        // 2026-12-18: on the owner's PC a check alert and four disconnect alerts went nowhere
        // because drop alerts started with no destination. Never chosen now means the desktop.
        Assert.Equal(AlertDestination.Local, Assert.Single(AlertRouter.Route(
            [Trigger(AlertKind.AccountDroppedOut, AccountA, "A")], new DiscordConfig(), NothingSentYet, Now)).Destination);

        // The owner's own file: written before per-kind lists, singular None, no list.
        Assert.Equal([AlertDestination.Local], new DiscordConfig { DroppedOutDestination = AlertDestination.None }.DestinationsFor(AlertKind.AccountDroppedOut));

        // A pre-list file with a singular choice keeps it; a list keeps it; an empty list is off.
        Assert.Equal([AlertDestination.Mine], new DiscordConfig { DroppedOutDestination = AlertDestination.Mine }.DestinationsFor(AlertKind.AccountDroppedOut));
        Assert.Equal([AlertDestination.Phone], new DiscordConfig { DroppedOutDestinations = [AlertDestination.Phone] }.DestinationsFor(AlertKind.AccountDroppedOut));
        Assert.Empty(new DiscordConfig { DroppedOutDestinations = [] }.DestinationsFor(AlertKind.AccountDroppedOut));

        // Memory warnings stay opt-in (owner's ruling, same day).
        Assert.Empty(new DiscordConfig().DestinationsFor(AlertKind.MemoryWarning));
    }

    [Fact]
    public void WhyNowhere_NamesTheCauseThatHeld()
    {
        var unrouted = new DiscordConfig { DroppedOutDestinations = [] };
        Assert.Equal("AccountDroppedOut: no destination is set for this kind",
            AlertRouter.WhyNowhere([Trigger(AlertKind.AccountDroppedOut, AccountA, "A")], unrouted, NothingSentYet, Now));
        Assert.Equal("MemoryWarning: no destination is set for this kind",
            AlertRouter.WhyNowhere([Trigger(AlertKind.MemoryWarning, AccountA, "A")], new DiscordConfig(), NothingSentYet, Now));

        var muted = new DiscordConfig { MutedAccountIds = [AccountA] };
        Assert.Equal("AccountDroppedOut: the account is muted",
            AlertRouter.WhyNowhere([Trigger(AlertKind.AccountDroppedOut, AccountA, "A")], muted, NothingSentYet, Now));

        var trigger = Trigger(AlertKind.AccountDroppedOut, AccountA, "A");
        var justSent = new Dictionary<AlertCooldownKey, DateTimeOffset> { [AlertCooldownKey.For(trigger)] = Now };
        Assert.Equal($"AccountDroppedOut: inside its {AlertCadence.Default.For(AlertKind.AccountDroppedOut).TotalMinutes}-minute quiet period",
            AlertRouter.WhyNowhere([trigger], new DiscordConfig(), justSent, Now));
        Assert.Empty(AlertRouter.Route([trigger], new DiscordConfig(), justSent, Now));
    }

    [Fact]
    public void Route_SendsEachTriggerToItsOwnConfiguredDestination()
    {
        // The whole point of per-trigger routing: health to me, other things elsewhere.
        var config = new DiscordConfig
        {
            DroppedOutDestination = AlertDestination.Mine,
            MemoryWarningDestination = AlertDestination.Local,
            MineWebhookUrl = "https://discord.com/api/webhooks/1/tok",
        };

        var routed = AlertRouter.Route(
            [Trigger(AlertKind.AccountDroppedOut, AccountA, "A"), Trigger(AlertKind.MemoryWarning, AccountB, "B")],
            config, NothingSentYet, Now);

        Assert.Equal(2, routed.Count);
        Assert.Equal(AlertDestination.Mine, routed.Single(r => r.Kind == AlertKind.AccountDroppedOut).Destination);
        Assert.Equal(AlertDestination.Local, routed.Single(r => r.Kind == AlertKind.MemoryWarning).Destination);
    }

    [Fact]
    public void Route_MutedAccount_ProducesNothingForThatAccountOnly()
    {
        var config = new DiscordConfig
        {
            DroppedOutDestination = AlertDestination.Local,
            MutedAccountIds = [AccountA],
        };

        var routed = AlertRouter.Route(
            [Trigger(AlertKind.AccountDroppedOut, AccountA, "Muted"),
             Trigger(AlertKind.AccountDroppedOut, AccountB, "Loud")],
            config, NothingSentYet, Now);

        var alert = Assert.Single(routed);
        Assert.Equal("Loud", Assert.Single(alert.Triggers).DisplayName);
    }

    [Fact]
    public void Route_ManyAccountsSameKind_CoalescesIntoOneAlert()
    {
        // Eight accounts crossing the memory threshold in one sweep is one message.
        var config = new DiscordConfig { MemoryWarningDestination = AlertDestination.Local };

        var routed = AlertRouter.Route(
            [Trigger(AlertKind.MemoryWarning, AccountA, "A"), Trigger(AlertKind.MemoryWarning, AccountB, "B")],
            config, NothingSentYet, Now);

        Assert.Equal(2, Assert.Single(routed).Triggers.Count);
    }

    [Fact]
    public void Route_AccountAlertedInsideTheCooldown_IsSuppressed()
    {
        // A flapping client must not page someone every thirty seconds.
        var config = new DiscordConfig { DroppedOutDestination = AlertDestination.Local };
        var lastSent = new Dictionary<AlertCooldownKey, DateTimeOffset>
        {
            [AlertCooldownKey.For(Trigger(AlertKind.AccountDroppedOut, AccountA, "A"))] = Now.AddMinutes(-1),
        };

        var routed = AlertRouter.Route(
            [Trigger(AlertKind.AccountDroppedOut, AccountA, "A")], config, lastSent, Now);

        Assert.Empty(routed);
    }

    [Fact]
    public void Route_AccountAlertedBeforeTheCooldownExpired_SendsAgain()
    {
        var config = new DiscordConfig { DroppedOutDestination = AlertDestination.Local };
        var lastSent = new Dictionary<AlertCooldownKey, DateTimeOffset>
        {
            [AlertCooldownKey.For(Trigger(AlertKind.AccountDroppedOut, AccountA, "A"))] = Now - AlertCadence.DefaultQuietPeriod.Add(TimeSpan.FromSeconds(1)),
        };

        var routed = AlertRouter.Route(
            [Trigger(AlertKind.AccountDroppedOut, AccountA, "A")], config, lastSent, Now);

        Assert.Single(routed);
    }

    [Fact]
    public void Route_ARepeatLandingAtExactlyTheCadence_Fires()
    {
        // Measured, 2026-10-04. A crossing at 23:33:03 produced no alert and the next one at
        // 23:34:03 did, and the reason was not the minute — it was that the first landed exactly
        // the cadence after the previous send, to the second, and `>` dropped it. "At most once
        // every five minutes" has to mean the five-minute repeat is the one that speaks, or the
        // interval a user sets is silently the interval plus one tick of whatever samples it.
        var config = new DiscordConfig { DroppedOutDestination = AlertDestination.Local };
        var lastSent = new Dictionary<AlertCooldownKey, DateTimeOffset>
        {
            [AlertCooldownKey.For(Trigger(AlertKind.AccountDroppedOut, AccountA, "A"))] = Now - AlertCadence.DefaultQuietPeriod,
        };

        Assert.Single(AlertRouter.Route(
            [Trigger(AlertKind.AccountDroppedOut, AccountA, "A")], config, lastSent, Now));
    }

    [Fact]
    public void Route_ARepeatOneSecondBeforeTheCadence_IsStillSuppressed()
    {
        // The other side of the same boundary, pinned so the `>=` above cannot be "fixed" into a
        // cadence that is one sample short of what the user asked for.
        var config = new DiscordConfig { DroppedOutDestination = AlertDestination.Local };
        var lastSent = new Dictionary<AlertCooldownKey, DateTimeOffset>
        {
            [AlertCooldownKey.For(Trigger(AlertKind.AccountDroppedOut, AccountA, "A"))] =
                Now - AlertCadence.DefaultQuietPeriod + TimeSpan.FromSeconds(1),
        };

        Assert.Empty(AlertRouter.Route(
            [Trigger(AlertKind.AccountDroppedOut, AccountA, "A")], config, lastSent, Now));
    }

    [Fact]
    public void Route_AMemoryWarningCooldown_DoesNotSilenceADropForTheSameAccount()
    {
        // Measured live, 2026-08-04. A memory warning went out at 00:13:55 and stamped the
        // cooldown for two accounts; a genuine client close at 00:14:21 was swallowed because it
        // landed inside that window, and the user reasonably concluded the close path was broken.
        // The cooldown exists to stop ONE flapping condition paging someone repeatedly — a memory
        // warning silencing a crash is a different thing, and the crash is the more urgent news.
        var config = new DiscordConfig
        {
            DroppedOutDestination = AlertDestination.Local,
            MemoryWarningDestination = AlertDestination.Local,
        };
        var justWarnedAboutMemory = new Dictionary<AlertCooldownKey, DateTimeOffset>
        {
            [AlertCooldownKey.For(Trigger(AlertKind.MemoryWarning, AccountA, "A"))] = Now.AddSeconds(-30),
        };

        var routed = AlertRouter.Route(
            [Trigger(AlertKind.AccountDroppedOut, AccountA, "A")], config, justWarnedAboutMemory, Now);

        Assert.Equal(AlertKind.AccountDroppedOut, Assert.Single(routed).Kind);
    }

    [Fact]
    public void Route_TheSameKindInsideTheCooldown_IsStillSuppressed()
    {
        // The other half: splitting the key by kind must not weaken the guard it was written for.
        // A flapping client still gets one alert per five minutes, not one per flap.
        var config = new DiscordConfig { DroppedOutDestination = AlertDestination.Local };
        var justDropped = new Dictionary<AlertCooldownKey, DateTimeOffset>
        {
            [AlertCooldownKey.For(Trigger(AlertKind.AccountDroppedOut, AccountA, "A"))] = Now.AddSeconds(-30),
        };

        Assert.Empty(AlertRouter.Route(
            [Trigger(AlertKind.AccountDroppedOut, AccountA, "A")], config, justDropped, Now));
    }

    [Fact]
    public void Route_ADropOutInAnotherGame_StillSharesTheAccountsOneDropOutCooldown()
    {
        // Metric breaches key their cooldown per metric id (2026-09-15), and GameName is where a
        // breach carries that id. Every other kind must keep ignoring GameName: a client that flaps
        // between two games is still one flapping client, and still gets one alert per five minutes.
        var config = new DiscordConfig { DroppedOutDestination = AlertDestination.Local };
        var droppedFromPetSim = Trigger(AlertKind.AccountDroppedOut, AccountA, "A");
        var justDropped = new Dictionary<AlertCooldownKey, DateTimeOffset>
        {
            [AlertCooldownKey.For(droppedFromPetSim)] = Now.AddSeconds(-30),
        };

        var droppedFromAnotherGame = droppedFromPetSim with { GameName = "Some Other Experience" };

        Assert.Empty(AlertRouter.Route([droppedFromAnotherGame], config, justDropped, Now));
    }

    [Fact]
    public void Route_MineDestinationWithNoWebhookConfigured_FallsBackToLocal()
    {
        // The silliest failure mode: routed to "my channel", no webhook pasted, alert vanishes.
        // Falling back to the desktop notification means the user still finds out.
        var config = new DiscordConfig { DroppedOutDestination = AlertDestination.Mine, MineWebhookUrl = null };

        var routed = AlertRouter.Route(
            [Trigger(AlertKind.AccountDroppedOut, AccountA, "A")], config, NothingSentYet, Now);

        Assert.Equal(AlertDestination.Local, Assert.Single(routed).Destination);
    }

    [Fact]
    public void Route_ClanDestinationWithNoWebhookConfigured_FallsBackToLocal()
    {
        var config = new DiscordConfig { MemoryWarningDestination = AlertDestination.Clan, ClanWebhookUrl = null };

        var routed = AlertRouter.Route(
            [Trigger(AlertKind.MemoryWarning, AccountA, "A")], config, NothingSentYet, Now);

        Assert.Equal(AlertDestination.Local, Assert.Single(routed).Destination);
    }

    [Fact]
    public void Route_OneKindOffAndTheOtherOn_SuppressesOnlyTheOffOne()
    {
        // Per-trigger routing has to be genuinely independent: a muted-by-None kind must not
        // consume the cooldown slot or swallow the kind that IS configured.
        var config = new DiscordConfig
        {
            DroppedOutDestinations = [],
            MemoryWarningDestination = AlertDestination.Local,
        };

        var routed = AlertRouter.Route(
            [Trigger(AlertKind.AccountDroppedOut, AccountA, "Silent"),
             Trigger(AlertKind.MemoryWarning, AccountB, "Loud")],
            config, NothingSentYet, Now);

        Assert.Equal(AlertKind.MemoryWarning, Assert.Single(routed).Kind);
    }
}
