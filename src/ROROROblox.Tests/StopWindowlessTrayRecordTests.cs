using ROROROblox.Core.Diagnostics;

namespace ROROROblox.Tests;

/// <summary>
/// The startup clean-up follows the tray-record rule (#309).
///
/// <para>Seen 2026-12-06 on the Store build: a Store update landed with four games open, Windows
/// restarted RoRoRo, the unattended start cleared "the headless strays" through
/// <see cref="RobloxInstanceStopper.StopWindowless"/>, and the one stray was the tray client Roblox's
/// record named. Thirty seconds later the sweeper warned that every launch would crash until the four
/// games closed. The leftover dialog's "Clear strays" button calls the same method.</para>
///
/// <para>The rule these tests hold: with another client running, a windowless client is ended only
/// when RoRoRo can read that its install's record does not name it. With nothing else running,
/// everything windowless goes, as before, and no record is read.</para>
/// </summary>
public class StopWindowlessTrayRecordTests
{
    private const string TrayCmd = "\"C:/Roblox/RobloxPlayerBeta.exe\" --launch-to-tray";
    private const string GameCmd = "\"C:/Roblox/RobloxPlayerBeta.exe\" roblox-player:1+launchmode:play";

    private const string InstallA = "C:/Roblox/Versions/version-aaaa/RobloxPlayerBeta.exe";
    private const string InstallB = "C:/Roblox/Versions/version-bbbb/RobloxPlayerBeta.exe";

    private sealed class Probe(params RobloxProcessInfo[] players) : IRobloxRunningProbe
    {
        public IReadOnlyList<int> GetRunningPlayerPids() => players.Select(p => p.Pid).ToArray();
        public IReadOnlyList<RobloxProcessInfo> GetRunningPlayers() => players;
    }

    private static string Tray(string install) => $"\"{install}\" --launch-to-tray";
    private static string Game(string install) => $"\"{install}\" roblox-player:1+launchmode:play";

    [Fact]
    public void TheTrayClientTheRecordNames_IsKept_WhileAGameRuns()
    {
        // 2026-12-06, exactly: one windowless client, the record names it, games are up.
        var killed = new List<int>();
        var stopper = new RobloxInstanceStopper(
            new Probe(
                new RobloxProcessInfo(101, false, TrayCmd),
                new RobloxProcessInfo(404, true, GameCmd),
                new RobloxProcessInfo(405, true, GameCmd)),
            killByPid: killed.Add, waitForExitByPid: (_, _) => true, readTrayRecord: _ => TrayRecord.Named(101));

        var count = stopper.StopWindowless();

        Assert.Equal(0, count);
        Assert.Empty(killed);
    }

    [Fact]
    public void AStrayTheRecordDoesNotName_IsStillEnded_WhileAGameRuns()
    {
        var killed = new List<int>();
        var stopper = new RobloxInstanceStopper(
            new Probe(
                new RobloxProcessInfo(101, false, TrayCmd),   // recorded
                new RobloxProcessInfo(102, false, TrayCmd),   // not recorded
                new RobloxProcessInfo(404, true, GameCmd)),
            killByPid: killed.Add, waitForExitByPid: (_, _) => true, readTrayRecord: _ => TrayRecord.Named(101));

        var count = stopper.StopWindowless();

        Assert.Equal(1, count);
        Assert.Equal(new[] { 102 }, killed);
    }

    [Fact]
    public void WithNothingElseRunning_EveryWindowlessClientGoes_AndNoRecordIsRead()
    {
        // The section dies with its last holder, so the recorded one is safe to end. This is the
        // ordinary start after a normal session (F-110) and must stay as it was.
        var killed = new List<int>();
        var reads = 0;
        var stopper = new RobloxInstanceStopper(
            new Probe(
                new RobloxProcessInfo(101, false, TrayCmd),
                new RobloxProcessInfo(102, false, null)),
            killByPid: killed.Add, waitForExitByPid: (_, _) => true,
            readTrayRecord: _ => { reads++; return TrayRecord.Named(101); });

        var count = stopper.StopWindowless();

        Assert.Equal(2, count);
        Assert.Equal(new[] { 101, 102 }, killed);
        Assert.Equal(0, reads);
    }

    [Fact]
    public void AnUnreadableRecord_KeepsEveryWindowlessClient_WhileAGameRuns()
    {
        // A stray left behind costs memory. A wrong kill costs every launch.
        var killed = new List<int>();
        var stopper = new RobloxInstanceStopper(
            new Probe(
                new RobloxProcessInfo(101, false, TrayCmd),
                new RobloxProcessInfo(102, false, TrayCmd),
                new RobloxProcessInfo(404, true, GameCmd)),
            killByPid: killed.Add, waitForExitByPid: (_, _) => true, readTrayRecord: _ => TrayRecord.Unreadable);

        Assert.Equal(0, stopper.StopWindowless());
        Assert.Empty(killed);
    }

    [Fact]
    public void ARecordReadThatThrows_ReadsAsUnreadable()
    {
        var killed = new List<int>();
        var stopper = new RobloxInstanceStopper(
            new Probe(
                new RobloxProcessInfo(101, false, TrayCmd),
                new RobloxProcessInfo(404, true, GameCmd)),
            killByPid: killed.Add, waitForExitByPid: (_, _) => true,
            readTrayRecord: _ => throw new InvalidOperationException("section read failed"));

        Assert.Equal(0, stopper.StopWindowless());
        Assert.Empty(killed);
    }

    [Fact]
    public void NoRecordAtAll_EndsEveryWindowlessClient_WhileAGameRuns()
    {
        var killed = new List<int>();
        var stopper = new RobloxInstanceStopper(
            new Probe(
                new RobloxProcessInfo(101, false, TrayCmd),
                new RobloxProcessInfo(404, true, GameCmd)),
            killByPid: killed.Add, waitForExitByPid: (_, _) => true, readTrayRecord: _ => TrayRecord.Absent);

        Assert.Equal(1, stopper.StopWindowless());
        Assert.Equal(new[] { 101 }, killed);
    }

    [Fact]
    public void EachInstallIsJudgedAgainstItsOwnRecord()
    {
        // Mid-update two installs run side by side, each with its own record. Install A has a game
        // and a recorded tray client: kept. Install B has only windowless clients: nothing else holds
        // its record, so both go, including the one B's record names.
        var killed = new List<int>();
        var stopper = new RobloxInstanceStopper(
            new Probe(
                new RobloxProcessInfo(101, false, Tray(InstallA)),
                new RobloxProcessInfo(404, true, Game(InstallA)),
                new RobloxProcessInfo(201, false, Tray(InstallB)),
                new RobloxProcessInfo(202, false, Tray(InstallB))),
            killByPid: killed.Add, waitForExitByPid: (_, _) => true,
            readInstallRecord: install => install == InstallA ? TrayRecord.Named(101) : TrayRecord.Named(201),
            readLaunchInstall: () => InstallA);

        Assert.Equal(2, stopper.StopWindowless());
        Assert.Equal(new[] { 201, 202 }, killed);
    }

    [Fact]
    public void AWindowlessClientWhoseInstallCannotBeRead_IsKept_WhileAGameRuns()
    {
        // No command line, so no way to tell which record could name it.
        var killed = new List<int>();
        var stopper = new RobloxInstanceStopper(
            new Probe(
                new RobloxProcessInfo(101, false, null),
                new RobloxProcessInfo(102, false, Tray(InstallA)),
                new RobloxProcessInfo(404, true, Game(InstallA))),
            killByPid: killed.Add, waitForExitByPid: (_, _) => true,
            readInstallRecord: _ => TrayRecord.Absent,
            readLaunchInstall: () => InstallA);

        Assert.Equal(1, stopper.StopWindowless());
        Assert.Equal(new[] { 102 }, killed);
    }

    [Fact]
    public void AGameWhoseInstallCannotBeRead_CountsAsAHolderOfEveryRecord()
    {
        // Install B has no game of its own, but a game of unknown install may hold B's record.
        var killed = new List<int>();
        var stopper = new RobloxInstanceStopper(
            new Probe(
                new RobloxProcessInfo(201, false, Tray(InstallB)),
                new RobloxProcessInfo(404, true, null)),
            killByPid: killed.Add, waitForExitByPid: (_, _) => true,
            readInstallRecord: _ => TrayRecord.Named(201),
            readLaunchInstall: () => InstallB);

        Assert.Equal(0, stopper.StopWindowless());
        Assert.Empty(killed);
    }

    [Fact]
    public void TheLogNamesWhatWasKept_WhatWasEnded_AndWhatTheRecordSaid()
    {
        // On 2026-12-06 the log said "signalled 1/1" and never named the pid.
        var log = new CapturingLogger<RobloxInstanceStopper>();
        var stopper = new RobloxInstanceStopper(
            new Probe(
                new RobloxProcessInfo(101, false, TrayCmd),
                new RobloxProcessInfo(102, false, TrayCmd),
                new RobloxProcessInfo(404, true, GameCmd)),
            killByPid: _ => { }, log: log, waitForExitByPid: (_, _) => true, readTrayRecord: _ => TrayRecord.Named(101));

        stopper.StopWindowless();

        var lines = log.Snapshot();
        Assert.Contains(lines, l => l.Contains("StopWindowless: Roblox tray record names pid 101; 3 Roblox client(s) running"));
        Assert.Contains(lines, l => l.Contains("StopWindowless: kept windowless client pid(s) 101") && l.Contains("#309"));
        Assert.Contains(lines, l => l.Contains("StopWindowless: ending windowless client pid 102"));
    }

    [Fact]
    public void TheCleanUp_LeavesTheSweepersStaleNoticeAlone()
    {
        // The sweeper owns "stale" and "no longer stale". A start-up clean-up that reported its own
        // view would announce a recovery nobody measured.
        var log = new CapturingLogger<RobloxInstanceStopper>();
        var players = new[]
        {
            new RobloxProcessInfo(102, false, TrayCmd),   // gives the clean-up something to judge
            new RobloxProcessInfo(404, true, GameCmd),
        };
        var stopper = new RobloxInstanceStopper(
            new Probe(players), killByPid: _ => { }, log: log, waitForExitByPid: (_, _) => true,
            readTrayRecord: _ => TrayRecord.Named(999));

        stopper.StopIdleTrayClients(_ => false, null);   // the record names a pid that is not running
        Assert.Contains(log.Snapshot(), l => l.Contains("names pid 999, which is not running"));

        stopper.StopWindowless();

        Assert.DoesNotContain(log.Snapshot(), l => l.Contains("no longer stale"));
    }
}
