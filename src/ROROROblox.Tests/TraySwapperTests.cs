using ROROROblox.Core.Diagnostics;

namespace ROROROblox.Tests;

/// <summary>
/// Replacing Roblox's tray client with one that starts after the launch's identity stamp (1.42.2).
/// Pids and timings are the ones measured live on 2026-12-03: old tray client 55848, fresh 61520,
/// Roblox's record named the fresh one 3.7 s after it started.
/// </summary>
public class TraySwapperTests
{
    private const string Exe = @"C:\Fake\Roblox\Versions\version-fake\RobloxPlayerBeta.exe";
    private const int OldTray = 55848;
    private const int FreshTray = 61520;

    private sealed class Rig
    {
        public Func<int, string?> ExeOf = _ => Exe;
        public Func<string, int?> Start = _ => FreshTray;
        public Queue<TrayRecord> Records = new();
        public TrayRecord LastRecord = TrayRecord.Named(OldTray);
        public Queue<string?> StoredNames = new();
        public string? LastStoredName = "PapasFake";
        public List<string> Started = [];
        public List<TimeSpan> Delays = [];
        public int RecordReads;

        public TraySwapper Build() => new(
            exeOf: pid => ExeOf(pid),
            start: exe => { Started.Add(exe); return Start(exe); },
            readRecord: _ => { RecordReads++; return Records.Count > 0 ? Records.Dequeue() : LastRecord; },
            delay: d => { Delays.Add(d); return Task.CompletedTask; });

        public string? ReadStoredName() => StoredNames.Count > 0 ? StoredNames.Dequeue() : LastStoredName;
    }

    [Fact]
    public async Task AFreshTrayClient_ThatRobloxsRecordNames_IsTheSwap()
    {
        var rig = new Rig();
        rig.Records.Enqueue(TrayRecord.Named(OldTray));
        rig.Records.Enqueue(TrayRecord.Named(OldTray));
        rig.LastRecord = TrayRecord.Named(FreshTray);

        var result = await rig.Build().SwapAsync(OldTray, "PapasFake", rig.ReadStoredName);

        Assert.Equal(TraySwapOutcome.Swapped, result.Outcome);
        Assert.Equal(FreshTray, result.FreshPid);
        Assert.Equal([Exe], rig.Started);
    }

    [Fact]
    public async Task AStoredNameThatIsNotTheLaunchingAccount_StartsNothing()
    {
        // The fresh client reads the stored name when it starts. Started under another name it would
        // carry that name, which is the bug the swap exists to remove.
        var rig = new Rig { LastStoredName = "SomeoneElseFake" };

        var result = await rig.Build().SwapAsync(OldTray, "PapasFake", rig.ReadStoredName);

        Assert.Equal(TraySwapOutcome.StoredNameMismatch, result.Outcome);
        Assert.Null(result.FreshPid);
        Assert.Empty(rig.Started);
    }

    [Fact]
    public async Task AStoredNameThatSettlesAMomentLater_StillSwaps()
    {
        // A running game can overwrite the file; the launch's defender stamps it back within moments.
        var rig = new Rig { LastRecord = TrayRecord.Named(FreshTray) };
        rig.StoredNames.Enqueue("SomeoneElseFake");
        rig.StoredNames.Enqueue("SomeoneElseFake");

        var result = await rig.Build().SwapAsync(OldTray, "PapasFake", rig.ReadStoredName);

        Assert.Equal(TraySwapOutcome.Swapped, result.Outcome);
    }

    [Fact]
    public async Task AnUnreadableStoredName_StartsNothing()
    {
        var rig = new Rig { LastStoredName = null };

        var result = await rig.Build().SwapAsync(OldTray, "PapasFake", rig.ReadStoredName);

        Assert.Equal(TraySwapOutcome.StoredNameMismatch, result.Outcome);
        Assert.Empty(rig.Started);
    }

    [Fact]
    public async Task AnInstallThatCannotBeRead_StartsNothing()
    {
        var rig = new Rig { ExeOf = _ => null };

        var result = await rig.Build().SwapAsync(OldTray, "PapasFake", rig.ReadStoredName);

        Assert.Equal(TraySwapOutcome.InstallUnreadable, result.Outcome);
        Assert.Empty(rig.Started);
    }

    [Fact]
    public async Task AFreshClientThatDoesNotStart_IsNotASwap()
    {
        var rig = new Rig { Start = _ => null };

        var result = await rig.Build().SwapAsync(OldTray, "PapasFake", rig.ReadStoredName);

        Assert.Equal(TraySwapOutcome.StartFailed, result.Outcome);
        Assert.Equal(0, rig.RecordReads);
    }

    [Fact]
    public async Task AStartThatThrows_IsNotASwap()
    {
        var rig = new Rig { Start = _ => throw new System.ComponentModel.Win32Exception(5) };

        var result = await rig.Build().SwapAsync(OldTray, "PapasFake", rig.ReadStoredName);

        Assert.Equal(TraySwapOutcome.StartFailed, result.Outcome);
    }

    [Fact]
    public async Task ARecordThatNeverNamesTheFreshClient_GivesUpAfterTheWait()
    {
        var rig = new Rig { LastRecord = TrayRecord.Named(OldTray) };

        var result = await rig.Build().SwapAsync(OldTray, "PapasFake", rig.ReadStoredName);

        Assert.Equal(TraySwapOutcome.RecordNotTaken, result.Outcome);
        Assert.Equal(FreshTray, result.FreshPid); // started, so the caller can say which one was left behind
        var waited = TimeSpan.FromTicks(rig.Delays.Sum(d => d.Ticks));
        Assert.InRange(waited, TraySwapper.RecordWait, TraySwapper.RecordWait + TimeSpan.FromSeconds(3));
    }

    [Fact]
    public async Task ARecordWhoseWindowIsGone_IsNotTakenYet()
    {
        // The guard sends its message to the recorded window. A pid without a live window is the #309 crash.
        var rig = new Rig { LastRecord = TrayRecord.Named(FreshTray, windowGone: true) };

        var result = await rig.Build().SwapAsync(OldTray, "PapasFake", rig.ReadStoredName);

        Assert.Equal(TraySwapOutcome.RecordNotTaken, result.Outcome);
    }

    [Fact]
    public async Task AnUnreadableRecord_IsNotTaken()
    {
        var rig = new Rig { LastRecord = TrayRecord.Unreadable };

        var result = await rig.Build().SwapAsync(OldTray, "PapasFake", rig.ReadStoredName);

        Assert.Equal(TraySwapOutcome.RecordNotTaken, result.Outcome);
    }
}
