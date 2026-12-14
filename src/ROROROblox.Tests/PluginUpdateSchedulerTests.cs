using System.IO;
using Microsoft.Extensions.Time.Testing;
using ROROROblox.App.Plugins;
using ROROROblox.Core.Plugins;

namespace ROROROblox.Tests;

/// <summary>
/// When the installed plugins' manifests are read (item 6 of the plugin update notices, design section 3).
/// A fake clock and a stub reader: no request is ever made, and no timer runs on real time. The switch is
/// asserted on every trigger, because "off means off" is a property of each trigger, not of the class.
/// </summary>
public sealed class PluginUpdateSchedulerTests : IDisposable
{
    private const string SecretAddress = "https://example.test/fake/?token=fake-secret-value";

    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"rororo-pu-sched-{Guid.NewGuid():N}");
    private readonly List<PluginUpdateScheduler> _made = [];
    private readonly List<PluginUpdateStore> _stores = [];

    public PluginUpdateSchedulerTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        foreach (var s in _made) s.Dispose();
        foreach (var s in _stores) s.Dispose();
        try { Directory.Delete(_dir, recursive: true); } catch (IOException) { }
    }

    private sealed class StubReader : IPluginUpdateReader
    {
        private readonly FakeTimeProvider _clock;
        private int _running;

        public StubReader(FakeTimeProvider clock) => _clock = clock;

        public List<(string Id, DateTimeOffset At)> Reads { get; } = [];

        public int MaxConcurrent { get; private set; }

        public Func<string, PluginUpdateResult> Answer { get; set; } = _ => new PluginUpdateResult(PluginUpdateOutcome.Current, "1.0.0");

        public async Task<PluginUpdateResult> CheckAsync(string pluginId, string installedVersion, string address, CancellationToken ct = default)
        {
            var now = Interlocked.Increment(ref _running);
            MaxConcurrent = Math.Max(MaxConcurrent, now);
            lock (Reads) { Reads.Add((pluginId, _clock.GetUtcNow())); }
            await Task.Yield();
            Interlocked.Decrement(ref _running);
            return Answer(pluginId);
        }
    }

    private sealed class Rig
    {
        public FakeTimeProvider Clock { get; } = new(new DateTimeOffset(2026, 12, 13, 9, 0, 0, TimeSpan.Zero));

        public StubReader Reader { get; }

        public PluginUpdateStore Store { get; }

        public PluginUpdateScheduler Scheduler { get; }

        public bool Enabled = true;

        public List<PluginUpdateTarget> Targets { get; } =
        [
            new("a.one", "1.0.0", SecretAddress),
            new("b.two", "2.0.0", SecretAddress),
        ];

        public Rig(PluginUpdateSchedulerTests owner, PluginUpdateCheckMode mode = PluginUpdateCheckMode.Scheduled, string? file = null)
        {
            Reader = new StubReader(Clock);
            Store = new PluginUpdateStore(Path.Combine(owner._dir, file ?? "plugin-updates.json"));
            Scheduler = new PluginUpdateScheduler(
                Reader,
                Store,
                _ => Task.FromResult<IReadOnlyList<PluginUpdateTarget>>(Targets.ToList()),
                () => Task.FromResult(Enabled),
                Clock,
                mode);
            owner._made.Add(Scheduler);
            owner._stores.Add(Store);
        }

        public int ReadCount { get { lock (Reader.Reads) { return Reader.Reads.Count; } } }

        /// <summary>Advances the clock a second at a time until the pass in flight is done (the gap between plugins is fake time).</summary>
        public async Task DrainAsync(Task? pass = null)
        {
            for (var i = 0; i < 600; i++)
            {
                var current = pass ?? Scheduler.CurrentPass;
                if (current.IsCompleted)
                {
                    await current;
                    return;
                }
                Clock.Advance(TimeSpan.FromSeconds(1));
                await Task.Delay(1);
            }
            throw new TimeoutException("the pass never finished");
        }

        /// <summary>Moves the clock by <paramref name="span"/>, a second at a time, letting every pass that starts finish.</summary>
        public async Task AdvanceAsync(TimeSpan span)
        {
            var step = TimeSpan.FromSeconds(1);
            var coarse = TimeSpan.FromMinutes(1);
            while (span > TimeSpan.Zero)
            {
                var use = Scheduler.CurrentPass.IsCompleted && span >= coarse ? coarse : (span < step ? span : step);
                Clock.Advance(use);
                span -= use;
                if (!Scheduler.CurrentPass.IsCompleted)
                {
                    await Task.Delay(1);
                }
            }
            await DrainAsync();
        }
    }

    [Fact]
    public async Task NothingIsRead_BeforeTheWindowIsFirstShown_HoweverLongRoRoRoRuns()
    {
        var rig = new Rig(this);

        rig.Scheduler.NoteWindowVisible(false); // hidden is not shown
        await rig.AdvanceAsync(TimeSpan.FromHours(30));

        Assert.False(rig.Scheduler.TimerArmed);
        Assert.Equal(0, rig.ReadCount);
    }

    [Fact]
    public async Task OneReadPerPlugin_AtSixtySecondsAfterTheWindowIsShown_AndNothingBefore()
    {
        var rig = new Rig(this);

        rig.Scheduler.NoteWindowVisible(true);
        Assert.True(rig.Scheduler.TimerArmed);
        await rig.AdvanceAsync(TimeSpan.FromSeconds(59));
        Assert.Equal(0, rig.ReadCount);

        rig.Clock.Advance(TimeSpan.FromSeconds(1));
        await rig.DrainAsync();

        Assert.Equal(["a.one", "b.two"], rig.Reader.Reads.Select(r => r.Id));
    }

    [Fact]
    public async Task APluginCheckedInsideTheLast23Hours_IsSkippedByTheTimer_AndReadAgainAtTheNextTickAfterThat()
    {
        var rig = new Rig(this);
        rig.Scheduler.NoteWindowVisible(true);
        await rig.AdvanceAsync(TimeSpan.FromSeconds(60));
        Assert.Equal(2, rig.ReadCount); // the first pass, at 60 s

        // The Plugins window opens 30 minutes before the next tick: it reads everything (the last check is old
        // enough), which puts both rows inside the timer's 23-hour skip window.
        await rig.AdvanceAsync(TimeSpan.FromHours(24) - TimeSpan.FromMinutes(30));
        var opened = rig.Scheduler.NotePluginsWindowOpened();
        await rig.DrainAsync(opened);
        Assert.Equal(4, rig.ReadCount);

        await rig.AdvanceAsync(TimeSpan.FromMinutes(31)); // the 24 h tick falls here
        Assert.Equal(4, rig.ReadCount);

        await rig.AdvanceAsync(TimeSpan.FromHours(24)); // the tick after it is a full day past the last read
        Assert.Equal(6, rig.ReadCount);
    }

    [Fact]
    public async Task WithTheSettingOff_EveryTriggerReadsNothing_AndNoTimerIsArmed()
    {
        var rig = new Rig(this) { Enabled = false };

        // The window is shown: nothing is armed.
        rig.Scheduler.NoteWindowVisible(true);
        await Task.Delay(20);
        Assert.False(rig.Scheduler.TimerArmed);

        // Two days pass: no tick exists to read.
        await rig.AdvanceAsync(TimeSpan.FromHours(48));
        Assert.Equal(0, rig.ReadCount);

        // The Plugins window opens, with nothing ever checked: it asks nothing.
        await rig.DrainAsync(rig.Scheduler.NotePluginsWindowOpened());
        Assert.Equal(0, rig.ReadCount);

        // The switch is turned on in Settings while it is still off in the file: still nothing armed.
        rig.Scheduler.NoteSettingChanged(true);
        await Task.Delay(20);
        Assert.False(rig.Scheduler.TimerArmed);
        Assert.Equal(0, rig.ReadCount);
    }

    [Fact]
    public async Task TurningTheSettingOff_TakesTheTimerDownAtOnce_AndATickThatSlipsThroughReadsNothing()
    {
        var rig = new Rig(this);
        rig.Scheduler.NoteWindowVisible(true);
        Assert.True(rig.Scheduler.TimerArmed);

        rig.Enabled = false;
        rig.Scheduler.NoteSettingChanged(false);
        Assert.False(rig.Scheduler.TimerArmed);

        await rig.AdvanceAsync(TimeSpan.FromHours(30));
        Assert.Equal(0, rig.ReadCount);

        // A tick already in flight when the switch went off finds it off at the tick, not only at arming.
        var armedAgain = new Rig(this, file: "second.json");
        armedAgain.Scheduler.NoteWindowVisible(true);
        armedAgain.Enabled = false; // no NoteSettingChanged: the timer is still armed
        await armedAgain.AdvanceAsync(TimeSpan.FromHours(2));
        Assert.Equal(0, armedAgain.ReadCount);
    }

    [Fact]
    public async Task TurningTheSettingOn_ArmsTheTimerOnlyOnceTheWindowHasBeenShown()
    {
        var rig = new Rig(this) { Enabled = false };

        rig.Enabled = true;
        rig.Scheduler.NoteSettingChanged(true); // window never shown
        await Task.Delay(20);
        Assert.False(rig.Scheduler.TimerArmed);

        rig.Scheduler.NoteWindowVisible(true);
        await Task.Delay(20);
        Assert.True(rig.Scheduler.TimerArmed);
    }

    [Fact]
    public async Task OpeningThePluginsWindow_ReadsWhenTheLastCheckIsOlderThanTenMinutes_AndNotBefore()
    {
        var rig = new Rig(this);

        await rig.DrainAsync(rig.Scheduler.NotePluginsWindowOpened()); // never checked
        Assert.Equal(2, rig.ReadCount);

        rig.Clock.Advance(TimeSpan.FromMinutes(9));
        await rig.DrainAsync(rig.Scheduler.NotePluginsWindowOpened());
        Assert.Equal(2, rig.ReadCount);

        rig.Clock.Advance(TimeSpan.FromMinutes(2)); // 11 minutes since the last check
        await rig.DrainAsync(rig.Scheduler.NotePluginsWindowOpened());
        Assert.Equal(4, rig.ReadCount);
    }

    [Fact]
    public async Task OnePluginAtATime_AtLeastASecondApart()
    {
        var rig = new Rig(this);
        rig.Targets.Add(new PluginUpdateTarget("c.three", "3.0.0", SecretAddress));

        await rig.DrainAsync(rig.Scheduler.NotePluginsWindowOpened());

        Assert.Equal(3, rig.ReadCount);
        Assert.Equal(1, rig.Reader.MaxConcurrent);
        var times = rig.Reader.Reads.Select(r => r.At).ToList();
        Assert.True(times[1] - times[0] >= TimeSpan.FromSeconds(1));
        Assert.True(times[2] - times[1] >= TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task OnlyPluginsWithAStoredAddress_AreRead()
    {
        var rig = new Rig(this);
        rig.Targets.Add(new PluginUpdateTarget("no.address", "1.0.0", ""));

        await rig.DrainAsync(rig.Scheduler.NotePluginsWindowOpened());

        Assert.Equal(["a.one", "b.two"], rig.Reader.Reads.Select(r => r.Id));
    }

    [Fact]
    public async Task AFailedRead_NeverClearsANewerAlreadyEarned_ButAnAnswerDoes()
    {
        var rig = new Rig(this);
        rig.Reader.Answer = _ => new PluginUpdateResult(PluginUpdateOutcome.Newer, "1.5.0");
        await rig.DrainAsync(rig.Scheduler.NotePluginsWindowOpened());

        foreach (var failure in new[] { PluginUpdateOutcome.Unreachable, PluginUpdateOutcome.Unreadable, PluginUpdateOutcome.NotThisPlugin })
        {
            var before = (await rig.Store.ReadAsync())["a.one"].CheckedAtUtc;
            rig.Reader.Answer = _ => new PluginUpdateResult(failure, null);
            rig.Clock.Advance(TimeSpan.FromMinutes(11));
            await rig.DrainAsync(rig.Scheduler.NotePluginsWindowOpened());

            var rows = await rig.Store.ReadAsync();
            Assert.Equal("newer", rows["a.one"].Outcome);
            Assert.Equal("1.5.0", rows["a.one"].SeenVersion);
            Assert.True(rows["a.one"].CheckedAtUtc >= before + TimeSpan.FromMinutes(11)); // the failed check is still a check
        }

        rig.Reader.Answer = _ => new PluginUpdateResult(PluginUpdateOutcome.Current, "1.0.0");
        rig.Clock.Advance(TimeSpan.FromMinutes(11));
        await rig.DrainAsync(rig.Scheduler.NotePluginsWindowOpened());

        Assert.Equal("current", (await rig.Store.ReadAsync())["a.one"].Outcome);
    }

    [Fact]
    public async Task AFailedRead_NeverClearsANeedsNewerRororoAlreadyEarned_AndKeepsTheVersionItNamed()
    {
        var rig = new Rig(this);
        rig.Reader.Answer = _ => new PluginUpdateResult(PluginUpdateOutcome.NeedsNewerRororo, "2.0.0", "1.46.0.0");
        await rig.DrainAsync(rig.Scheduler.NotePluginsWindowOpened());
        Assert.Equal("1.46.0.0", (await rig.Store.ReadAsync())["a.one"].MinHostVersion);

        foreach (var failure in new[] { PluginUpdateOutcome.Unreachable, PluginUpdateOutcome.Unreadable, PluginUpdateOutcome.NotThisPlugin })
        {
            rig.Reader.Answer = _ => new PluginUpdateResult(failure, null);
            rig.Clock.Advance(TimeSpan.FromMinutes(11));
            await rig.DrainAsync(rig.Scheduler.NotePluginsWindowOpened());

            var row = (await rig.Store.ReadAsync())["a.one"];
            Assert.Equal("needs-newer-rororo", row.Outcome);
            Assert.Equal("2.0.0", row.SeenVersion);
            Assert.Equal("1.46.0.0", row.MinHostVersion);
        }

        // An answer replaces it, and the host version goes with the outcome that needed it.
        rig.Reader.Answer = _ => new PluginUpdateResult(PluginUpdateOutcome.Newer, "2.0.0");
        rig.Clock.Advance(TimeSpan.FromMinutes(11));
        await rig.DrainAsync(rig.Scheduler.NotePluginsWindowOpened());
        var after = (await rig.Store.ReadAsync())["a.one"];
        Assert.Equal("newer", after.Outcome);
        Assert.Null(after.MinHostVersion);
    }

    [Fact]
    public async Task AFailureWithNothingEarned_IsWrittenAsTheFailure()
    {
        var rig = new Rig(this);
        rig.Reader.Answer = _ => new PluginUpdateResult(PluginUpdateOutcome.Unreachable, null);

        await rig.DrainAsync(rig.Scheduler.NotePluginsWindowOpened());

        var rows = await rig.Store.ReadAsync();
        Assert.Equal("unreachable", rows["a.one"].Outcome);
        Assert.Null(rows["a.one"].SeenVersion);
    }

    [Fact]
    public async Task AReaderThatThrows_IsAnUnreachableRow_AndTheOtherPluginsAreStillRead()
    {
        var rig = new Rig(this);
        rig.Reader.Answer = id => id == "a.one" ? throw new InvalidOperationException("boom") : new PluginUpdateResult(PluginUpdateOutcome.Current, "2.0.0");

        await rig.DrainAsync(rig.Scheduler.NotePluginsWindowOpened());

        var rows = await rig.Store.ReadAsync();
        Assert.Equal("unreachable", rows["a.one"].Outcome);
        Assert.Equal("current", rows["b.two"].Outcome);
    }

    [Fact]
    public async Task TheFileHoldsNoAddress()
    {
        var rig = new Rig(this);
        await rig.DrainAsync(rig.Scheduler.NotePluginsWindowOpened());

        var text = File.ReadAllText(Path.Combine(_dir, "plugin-updates.json"));
        Assert.DoesNotContain("example.test", text, StringComparison.Ordinal);
        Assert.DoesNotContain("fake-secret-value", text, StringComparison.Ordinal);
        Assert.DoesNotContain("http", text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task InAnyModeButScheduled_NothingIsArmed_AndTheWindowAsksNothing()
    {
        var rig = new Rig(this, PluginUpdateCheckMode.OnRequest);

        rig.Scheduler.NoteWindowVisible(true);
        rig.Scheduler.NoteSettingChanged(true);
        await Task.Delay(20);
        Assert.False(rig.Scheduler.TimerArmed);

        await rig.AdvanceAsync(TimeSpan.FromHours(48));
        await rig.DrainAsync(rig.Scheduler.NotePluginsWindowOpened());

        Assert.Equal(0, rig.ReadCount);
    }

    [Fact]
    public async Task OnRequest_NoAutomaticTriggerReads_AndTheButtonReadsOncePerPlugin()
    {
        var rig = new Rig(this, PluginUpdateCheckMode.OnRequest);

        // Every automatic trigger: the window shown, the switch turned on, 48 h of timer ticks, the Plugins window opened.
        rig.Scheduler.NoteWindowVisible(true);
        rig.Scheduler.NoteSettingChanged(true);
        await rig.AdvanceAsync(TimeSpan.FromHours(48));
        await rig.DrainAsync(rig.Scheduler.NotePluginsWindowOpened());
        Assert.False(rig.Scheduler.TimerArmed);
        Assert.Equal(0, rig.ReadCount);

        // The button: one read per plugin that has an address, one at a time.
        rig.Targets.Add(new PluginUpdateTarget("no.address", "1.0.0", ""));
        await rig.DrainAsync(rig.Scheduler.RunNowAsync());

        Assert.Equal(["a.one", "b.two"], rig.Reader.Reads.Select(r => r.Id));
        Assert.Equal(1, rig.Reader.MaxConcurrent);
        var rows = await rig.Store.ReadAsync();
        Assert.Equal(2, rows.Count);
        Assert.Contains("a.one", rows.Keys);
        Assert.Contains("b.two", rows.Keys);
    }

    [Fact]
    public async Task RunNow_IgnoresTheTwentyThreeHourSkip_AndTheTenMinuteWindowRule_AndDoesNotConsultTheSwitch()
    {
        var rig = new Rig(this, PluginUpdateCheckMode.OnRequest) { Enabled = false };

        await rig.DrainAsync(rig.Scheduler.RunNowAsync());
        Assert.Equal(2, rig.ReadCount);

        rig.Clock.Advance(TimeSpan.FromSeconds(30)); // inside every skip window
        await rig.DrainAsync(rig.Scheduler.RunNowAsync());
        Assert.Equal(4, rig.ReadCount);
    }

    [Fact]
    public async Task RunNow_IsAPassAlone_ItStartsNoTimer_AndAFailedReadStillKeepsANewerAlreadyEarned()
    {
        var rig = new Rig(this, PluginUpdateCheckMode.OnRequest);
        rig.Reader.Answer = _ => new PluginUpdateResult(PluginUpdateOutcome.Newer, "1.5.0");
        await rig.DrainAsync(rig.Scheduler.RunNowAsync());
        Assert.False(rig.Scheduler.TimerArmed);

        rig.Reader.Answer = _ => new PluginUpdateResult(PluginUpdateOutcome.Unreachable, null);
        await rig.DrainAsync(rig.Scheduler.RunNowAsync());

        Assert.Equal("newer", (await rig.Store.ReadAsync())["a.one"].Outcome);
    }

    [Fact]
    public void WhichSurfacesEachModeShows()
    {
        Assert.True(PluginUpdateCheck.ShowsHeaderButton(PluginUpdateCheckMode.Scheduled));
        Assert.True(PluginUpdateCheck.ShowsSetting(PluginUpdateCheckMode.Scheduled));
        Assert.False(PluginUpdateCheck.ShowsCheckButton(PluginUpdateCheckMode.Scheduled));

        Assert.False(PluginUpdateCheck.ShowsHeaderButton(PluginUpdateCheckMode.OnRequest));
        Assert.False(PluginUpdateCheck.ShowsSetting(PluginUpdateCheckMode.OnRequest));
        Assert.True(PluginUpdateCheck.ShowsCheckButton(PluginUpdateCheckMode.OnRequest));
    }

    [Fact]
    public void TheShippedMode_IsScheduled()
        => Assert.Equal(PluginUpdateCheckMode.Scheduled, PluginUpdateCheck.Mode);

    [Fact]
    public void EveryOutcome_HasAWireNameTheStoreAccepts()
    {
        foreach (var outcome in Enum.GetValues<PluginUpdateOutcome>())
        {
            Assert.Contains(PluginUpdateOutcomeNames.ToWire(outcome), PluginUpdateStore.Outcomes);
        }
    }
}
