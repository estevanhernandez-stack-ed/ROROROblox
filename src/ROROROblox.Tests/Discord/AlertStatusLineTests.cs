using ROROROblox.App.Discord;
using ROROROblox.Core.Discord;

namespace ROROROblox.Tests.Discord;

/// <summary>
/// These assert a promise, not a wording: in every state where nothing will actually reach the
/// user's phone, the line says so. The desktop notification is a floor that stops an alert being
/// dropped — it is not the feature, because someone sitting at the PC can already see that a
/// client died.
/// </summary>
public class AlertStatusLineTests
{
    private const string Webhook = "https://discord.com/api/webhooks/1/tok";

    [Fact]
    public void Compose_NothingRouted_SaysSoPlainly()
    {
        // Every drop box unticked: since 1.46 that is the only way a bare config routes nothing.
        var line = AlertStatusLine.Compose(new DiscordConfig { DroppedOutDestinations = [] });

        Assert.Contains("No alerts yet", line.Text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Compose_FreshConfig_SaysDesktopOnly_BecauseDropAlertsDefaultToTheDesktop_ExactText()
    {
        // Changed 2026-12-18 (owner's ruling): a drop alert, and the human-check alert that rides it,
        // goes to the desktop when no destination was ever chosen, so a fresh install is no longer
        // "No alerts yet". It says what it does. The auto-rejoin gate below still holds for a
        // config that unticked drops (Compose_FreshConfig_AutoRejoinNeverUsed_...).
        var fresh = AlertStatusLine.Compose(new DiscordConfig(), autoRejoinInUse: false);

        Assert.Equal("Desktop only. You'll see these at the PC, but nothing will reach your phone.", fresh.Text);
        Assert.False(fresh.IsFailure);
    }

    [Fact]
    public void Compose_DropsUnticked_AutoRejoinNeverUsed_SaysNoAlertsYet_ExactText()
    {
        // Controller correction (2026-09-29, round 2): AutoRejoinPausedDestinations ships as
        // [Local] so the pause toast is on the moment someone turns auto-rejoin on for anything
        // (round 1's fix), but folding that in UNCONDITIONALLY made this exact sentence — the one
        // every fresh install sees — say "Desktop only" for users who never touch auto-rejoin at
        // all. Gated on autoRejoinInUse instead, the same shape the metric flag already uses.
        // Exact text pinned: this is the line every user reads before configuring anything.
        var line = AlertStatusLine.Compose(new DiscordConfig { DroppedOutDestinations = [] }, autoRejoinInUse: false);

        Assert.Equal("No alerts yet. Pick what you want to hear about above.", line.Text);
        Assert.False(line.IsFailure);
    }

    [Fact]
    public void Compose_FreshConfig_AutoRejoinInUse_SaysDesktopOnly_ExactText()
    {
        // The other side of the gate: once at least one saved account has auto-rejoin on, the
        // shipped-on toast destination counts, and a bare fresh config reads as "Desktop only" —
        // exactly what the temporary toast Task 10 replaced always did, unconditionally.
        var line = AlertStatusLine.Compose(new DiscordConfig(), autoRejoinInUse: true);

        Assert.Equal("Desktop only. You'll see these at the PC, but nothing will reach your phone.", line.Text);
        Assert.False(line.IsFailure);
    }

    [Fact]
    public void Compose_DesktopOnly_AdmitsNothingReachesThePhone()
    {
        // The state most likely to be mistaken for "set up and working."
        var line = AlertStatusLine.Compose(new DiscordConfig
        {
            DroppedOutDestination = AlertDestination.Local,
        });

        Assert.Contains("phone", line.Text, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("nothing", line.Text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Compose_RoutedToAChannelWithNoWebhook_SaysItWontHelpAwayFromThePC()
    {
        var line = AlertStatusLine.Compose(new DiscordConfig
        {
            DroppedOutDestination = AlertDestination.Mine,
            MineWebhookUrl = null,
        });

        Assert.Contains("haven't pasted a webhook", line.Text, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("away from it", line.Text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Compose_ADeletedWebhook_IsTheLoudestThingTheLineSays()
    {
        // A 404'd webhook has NO other discovery path. Discord never tells the user they deleted
        // it, alerts fall back to desktop, and every control still reads "My channel" — so the
        // setup looks correct while nothing arrives. If this line is polite about it, the user
        // finds out the next time something goes wrong while they are out, which is the exact
        // moment the feature existed to cover.
        var line = AlertStatusLine.Compose(
            new DiscordConfig { DroppedOutDestination = AlertDestination.Mine, MineWebhookUrl = Webhook },
            mineWebhookRejected: true);

        Assert.Contains("deleted", line.Text, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("nothing is reaching your phone", line.Text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Compose_ADeletedWebhookForARouteNobodyUses_IsNotReported()
    {
        // The clan webhook died but nothing routes there any more. Shouting about it would train
        // the user to ignore this line, which costs us the case above.
        var line = AlertStatusLine.Compose(
            new DiscordConfig
            {
                DroppedOutDestination = AlertDestination.Mine,
                MineWebhookUrl = Webhook,
                ClanWebhookUrl = Webhook,
            },
            clanWebhookRejected: true);

        Assert.DoesNotContain("deleted", line.Text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Compose_Working_NamesTheChannelItPostsTo()
    {
        // So a clan webhook pasted into the personal slot is visible BEFORE the first alert lands
        // in the wrong channel.
        var line = AlertStatusLine.Compose(
            new DiscordConfig { DroppedOutDestination = AlertDestination.Mine, MineWebhookUrl = Webhook },
            mineChannelName: "rororo-alerts");

        Assert.Equal("Sending to #rororo-alerts.", line.Text);
    }

    [Fact]
    public void Compose_WorkingButTheChannelIsUnknown_StillReadsAsWorking()
    {
        // The probe is best-effort — offline, or Discord slow. Not knowing the channel name is
        // not the same as not being configured, and must not be reported as a problem.
        var line = AlertStatusLine.Compose(
            new DiscordConfig { DroppedOutDestination = AlertDestination.Mine, MineWebhookUrl = Webhook });

        Assert.Contains("Sending", line.Text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("nothing", line.Text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Compose_BothWebhooksInUse_NamesBothChannels()
    {
        // With two destinations live, naming only the personal one is a true sentence that hides
        // half of where things go — and the half it hides is the clan channel, the one with an
        // audience. Someone checking this line before a long session is checking exactly that.
        var line = AlertStatusLine.Compose(
            new DiscordConfig
            {
                DroppedOutDestination = AlertDestination.Mine,
                MemoryWarningDestination = AlertDestination.Clan,
                MineWebhookUrl = Webhook,
                ClanWebhookUrl = Webhook,
            },
            mineChannelName: "rororo-alerts",
            clanChannelName: "clan-general");

        Assert.Contains("#rororo-alerts", line.Text, StringComparison.Ordinal);
        Assert.Contains("#clan-general", line.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void Compose_ClanRoutedWithNoClanWebhook_WarnsEvenWhenThePersonalOneWorks()
    {
        // The trap two webhooks introduce: the personal side is set up and visibly working, so the
        // line reads healthy while everything aimed at the clan quietly lands on this desktop.
        var line = AlertStatusLine.Compose(new DiscordConfig
        {
            DroppedOutDestination = AlertDestination.Mine,
            MemoryWarningDestination = AlertDestination.Clan,
            MineWebhookUrl = Webhook,
            ClanWebhookUrl = null,
        });

        Assert.Contains("haven't pasted a webhook", line.Text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Compose_OneTriggerToTheChannelAndOneToDesktop_ReportsTheChannel()
    {
        // Mixed routing still reaches the phone for the trigger that matters, so this is not the
        // "desktop only" warning case.
        var line = AlertStatusLine.Compose(new DiscordConfig
        {
            DroppedOutDestination = AlertDestination.Mine,
            MemoryWarningDestination = AlertDestination.Local,
            MineWebhookUrl = Webhook,
        });

        Assert.Contains("Sending", line.Text, StringComparison.OrdinalIgnoreCase);
    }

    // ---- F-094: severity travels with the sentence ----

    [Fact]
    public void EveryArmThatReportsAFailureSaysSo()
    {
        // The whole of F-094. Each of these is a state where the user believes alerts are routed to
        // Discord and they are not arriving; each used to render in CyanBrush, the colour a success
        // gets. The sentence said one thing and the styling said another.
        var deletedMine = AlertStatusLine.Compose(
            new DiscordConfig { DroppedOutDestination = AlertDestination.Mine, MineWebhookUrl = "https://discord.com/api/webhooks/x" },
            mineWebhookRejected: true);
        var deletedClan = AlertStatusLine.Compose(
            new DiscordConfig { DroppedOutDestination = AlertDestination.Clan, ClanWebhookUrl = "https://discord.com/api/webhooks/x" },
            clanWebhookRejected: true);
        var neverPasted = AlertStatusLine.Compose(
            new DiscordConfig { DroppedOutDestination = AlertDestination.Mine });

        Assert.True(deletedMine.IsFailure, deletedMine.Text);
        Assert.True(deletedClan.IsFailure, deletedClan.Text);
        Assert.True(neverPasted.IsFailure, neverPasted.Text);
    }

    [Fact]
    public void ReportingAChoiceIsNotReportingAFailure()
    {
        // "Desktop only" and "no alerts yet" are exactly what the dropdowns say. Painting those as
        // failures would be the same defect pointed the other way — and a line that cries wolf is
        // how the deleted-webhook case above ends up ignored.
        var nothing = AlertStatusLine.Compose(new DiscordConfig());
        var desktop = AlertStatusLine.Compose(new DiscordConfig { DroppedOutDestination = AlertDestination.Local });
        var sending = AlertStatusLine.Compose(
            new DiscordConfig { DroppedOutDestination = AlertDestination.Mine, MineWebhookUrl = "https://discord.com/api/webhooks/x" },
            mineChannelName: "rororo-alerts");

        Assert.False(nothing.IsFailure, nothing.Text);
        Assert.False(desktop.IsFailure, desktop.Text);
        Assert.False(sending.IsFailure, sending.Text);
    }

    [Fact]
    public void TheComposerCarriesNoPresentationGlyph()
    {
        // The triangle belongs to the view, for the reason MainWindow.xaml already records about the
        // compat banner. A composer that bakes in a glyph cannot be reused by anything that renders
        // differently, and the glyph then shows up in logs and test output as noise.
        var failure = AlertStatusLine.Compose(
            new DiscordConfig { DroppedOutDestination = AlertDestination.Mine, MineWebhookUrl = "https://discord.com/api/webhooks/x" },
            mineWebhookRejected: true);

        Assert.DoesNotContain("▲", failure.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void AFreshInstall_StillSaysNoAlertsYet_EvenThoughMetricBreachDefaultsToDesktop()
    {
        // The regression the plan-2 exclusion existed to prevent. MetricBreachDestinations ships
        // as [Local] so a breach has somewhere to go; that is a default, not a user choice, and
        // this sentence reports back what the user chose. AutoRejoinPausedDestinations picked up
        // the same shipped-on default for the same reason (controller correction, 2026-09-29) —
        // gated on autoRejoinInUse, same as this test's config needs no opt-out: the gate defaults
        // closed, so a call that (like every real fresh-install read) doesn't pass it stays excluded.
        var line = AlertStatusLine.Compose(new DiscordConfig { DroppedOutDestinations = [] });

        Assert.Contains("No alerts yet", line.Text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void WithMetricAlertsOff_TheMetricDestinationIsNotCounted()
    {
        var config = new DiscordConfig { DroppedOutDestinations = [], MetricBreachDestinations = [AlertDestination.Local] };
        var line = AlertStatusLine.Compose(config, metricAlertsEnabled: false);

        Assert.Contains("No alerts yet", line.Text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void WithMetricAlertsOn_TheMetricDestinationIsCounted()
    {
        // The under-reporting this task fixes: before it, a user who configured ONLY a metric
        // destination was told nothing was configured.
        var config = new DiscordConfig { MetricBreachDestinations = [AlertDestination.Local] };

        var line = AlertStatusLine.Compose(config, metricAlertsEnabled: true);

        Assert.DoesNotContain("No alerts yet", line.Text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void TheGateDefaultsOff_SoExistingCallersAreUnaffected()
    {
        // The parameter is trailing and optional on purpose. Every pre-existing call site passes
        // nothing and must behave exactly as it did.
        var config = new DiscordConfig { MetricBreachDestinations = [AlertDestination.Phone] };
        var lineWithoutGate = AlertStatusLine.Compose(config);
        var lineWithGateFalse = AlertStatusLine.Compose(config, metricAlertsEnabled: false);

        Assert.Equal(lineWithoutGate, lineWithGateFalse);
    }
}
