using System.IO;
using ROROROblox.App.ViewModels;
using ROROROblox.Core.Diagnostics;

namespace ROROROblox.Tests;

/// <summary>
/// The excerpt of an unsampled join refusal (1.46; the owner's ruling, 2026-12-18): the refused line
/// and 20 lines either side, scrubbed, at most 10 files, none older than 30 days, local only. Every
/// file here is a temp file; nothing reads Roblox's real log folder or writes RoRoRo's data folder.
/// </summary>
public sealed class ClientLogExcerptsTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 18, 12, 0, 0, TimeSpan.Zero);

    // A fake cookie, built from pieces so the secret scan does not read this file as holding one.
    private static readonly string FakeCookie = "_|" + "WARNING:-DO-NOT-SHARE-THIS.--fake-test-value-0000";

    private readonly string _root = Path.Combine(Path.GetTempPath(), "rororo-excerpts-" + Guid.NewGuid().ToString("N"));
    private string Logs => Path.Combine(_root, "logs");
    private string Out => Path.Combine(_root, "client-log-samples");

    public ClientLogExcerptsTests()
    {
        Directory.CreateDirectory(Logs);
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    private ClientLogExcerpts Store() => new(() => Out, now: () => Now);

    private string WriteLog(string name, IEnumerable<string> lines)
    {
        var path = Path.Combine(Logs, name);
        File.WriteAllText(path, string.Join("\r\n", lines) + "\r\n");
        return path;
    }

    private static IEnumerable<string> Numbered(int count) =>
        Enumerable.Range(1, count).Select(i => $"line {i} of no interest");

    [Fact]
    public void TheExcerpt_IsTheRefusedLine_AndTwentyLinesEitherSide_NamedByFileNameOnly()
    {
        var lines = Numbered(100).ToList();
        lines[49] = "line 50 REFUSED";
        var log = WriteLog("0.700.0.7000000_20261218T120000Z_Player_ab12c_last.log", lines);

        Store().Keep(new ClientLogExcerptRequest(log, "line 50 REFUSED", "join-game-instance", Now));

        var file = Assert.Single(Directory.GetFiles(Out));
        Assert.Equal("20261218-120000-join-game-instance.txt", Path.GetFileName(file));
        var text = File.ReadAllText(file);
        Assert.Contains("Log file: 0.700.0.7000000_20261218T120000Z_Player_ab12c_last.log", text);
        Assert.DoesNotContain(Logs, text, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Lines 30 to 70; the refused line is line 50.", text);
        Assert.Contains("line 30 of no interest", text);
        Assert.Contains("line 70 of no interest", text);
        Assert.DoesNotContain("line 29 of no interest", text);
        Assert.DoesNotContain("line 71 of no interest", text);
    }

    [Fact]
    public void NearTheEdgesOfTheLog_TheWindowIsCutShort()
    {
        var log = WriteLog("edge.log", ["REFUSED", .. Numbered(3)]);

        Store().Keep(new ClientLogExcerptRequest(log, "REFUSED", "join-game-instance", Now));

        Assert.Contains("Lines 1 to 5; the refused line is line 1.", File.ReadAllText(Assert.Single(Directory.GetFiles(Out))));
    }

    [Fact]
    public void CookieAndTicketValues_AreRemoved_AndNothingElseChanges()
    {
        var refused = "status:403 url:{ \"https://gamejoin.roblox.com/v1/join-game-instance\" }";
        var log = WriteLog("scrub.log",
        [
            $"Cookie: .ROBLOSECURITY={FakeCookie}; other=1",
            $"bare {FakeCookie} here",
            "RBX-Authentication-Ticket: FAKE-TICKET-0001",
            "launch?authenticationTicket=FAKE-TICKET-0002&placeId=8737899170",
            refused,
            "userid:1000000001 placeid:8737899170 jobid:00000000-0000-4000-8000-000000000001",
        ]);

        Store().Keep(new ClientLogExcerptRequest(log, refused, "join-game-instance", Now));

        var text = File.ReadAllText(Assert.Single(Directory.GetFiles(Out)));
        Assert.DoesNotContain("fake-test-value", text);
        Assert.DoesNotContain("FAKE-TICKET", text);
        Assert.Contains(".ROBLOSECURITY=[removed]; other=1", text);
        Assert.Contains("bare [removed] here", text);
        Assert.Contains("RBX-Authentication-Ticket: [removed]", text);
        Assert.Contains("authenticationTicket=[removed]&placeId=8737899170", text);
        Assert.Contains(refused, text);
        Assert.Contains("userid:1000000001 placeid:8737899170 jobid:00000000-0000-4000-8000-000000000001", text);
    }

    [Fact]
    public void ALineNotFound_OrAMissingLog_KeepsNothing_AndNeverThrows()
    {
        var log = WriteLog("other.log", Numbered(5));

        Store().Keep(new ClientLogExcerptRequest(log, "a line that is not there", "join-game-instance", Now));
        Store().Keep(new ClientLogExcerptRequest(Path.Combine(Logs, "gone.log"), "x", "join-game-instance", Now));

        Assert.False(Directory.Exists(Out) && Directory.GetFiles(Out).Length > 0);
    }

    [Fact]
    public void TheFolder_KeepsTenAtMost_AndNothingOlderThanThirtyDays()
    {
        Directory.CreateDirectory(Out);
        var old = Path.Combine(Out, "20261101-000000-join-game-instance.txt");
        File.WriteAllText(old, "old");
        File.SetLastWriteTimeUtc(old, Now.UtcDateTime.AddDays(-31));
        for (var i = 0; i < 12; i++)
        {
            var f = Path.Combine(Out, $"2026121{i % 10}-0000{i:00}-x.txt");
            File.WriteAllText(f, "x");
            File.SetLastWriteTimeUtc(f, Now.UtcDateTime.AddHours(-i - 1));
        }
        var log = WriteLog("new.log", ["REFUSED"]);

        Store().Keep(new ClientLogExcerptRequest(log, "REFUSED", "join-game-instance", Now));

        var left = Directory.GetFiles(Out, "*.txt");
        Assert.Equal(ClientLogExcerpts.MaxFiles, left.Length);
        Assert.False(File.Exists(old));
        Assert.Contains(left, f => Path.GetFileName(f) == "20261218-120000-join-game-instance.txt");
    }

    [Fact]
    public void TheRobloxLog_IsLeftExactlyAsItWas()
    {
        var log = WriteLog("untouched.log", ["a", "REFUSED", "b"]);
        var before = File.ReadAllBytes(log);
        var written = File.GetLastWriteTimeUtc(log);

        Store().Keep(new ClientLogExcerptRequest(log, "REFUSED", "join-game-instance", Now));

        Assert.Equal(before, File.ReadAllBytes(log));
        Assert.Equal(written, File.GetLastWriteTimeUtc(log));
    }

    [Fact]
    public void TheAppsWatch_IsHandedAnExcerptStore()
    {
        var root = XamlStyleScanner.FindRepoRoot();
        Assert.False(root is null, "Could not locate the repo root from the test bin directory.");
        var code = File.ReadAllText(Path.Combine(root!, "src", "ROROROblox.App", "ViewModels", "MainViewModel.cs"));

        Assert.Contains("excerpts: new ClientLogExcerpts(() => ClientLogExcerptFolder ?? ClientLogExcerpts.DefaultFolder", code, StringComparison.Ordinal);
    }

    [Fact]
    public void TheDefaultFolder_IsInTheRoRoRoDataFolder_AndTestsWriteATempFolder()
    {
        Assert.Equal(ROROROblox.Core.AppDataRoot.Combine("client-log-samples"), ClientLogExcerpts.DefaultFolder);
        Assert.NotNull(MainViewModel.ClientLogExcerptFolder);
        Assert.StartsWith(Path.GetTempPath(), MainViewModel.ClientLogExcerptFolder!, StringComparison.OrdinalIgnoreCase);
    }
}
