using System.Text;
using ROROROblox.Core.Diagnostics;

namespace ROROROblox.Tests;

/// <summary>
/// The reader that follows a client log from where it left off. Cap it at the first 64 KB, as the sign-in
/// reader is, and <see cref="AMarkerWrittenAt300KB_IsReturnedOnTheSecondRead"/> fails: that is the read
/// session A needed and did not get.
/// </summary>
public class ClientLogFollowerTests : IDisposable
{
    private const string Marker = "2026-12-09T23:55:49.468Z,4843.468750,c7a0,6,Info [DFLog::NetworkClient] Client:Disconnect setting replicator disconnect reason to 278";

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "rororo-follower-" + Guid.NewGuid().ToString("N"));

    public ClientLogFollowerTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    private string PathOf(string name = "0.1_20261209T223506Z_Player_ABCDE_last.log") => Path.Combine(_dir, name);

    private static void Append(string path, string text)
    {
        using var stream = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
        var bytes = Encoding.UTF8.GetBytes(text);
        stream.Write(bytes, 0, bytes.Length);
    }

    private static string Filler(int bytes)
    {
        const string line = "2026-12-09T22:35:06.236Z,0.236961,e8e4,6 [FLog::Output] nothing to see on this line of the log at all\n";
        var builder = new StringBuilder(bytes + line.Length);
        while (builder.Length < bytes)
        {
            builder.Append(line);
        }

        return builder.ToString();
    }

    [Fact]
    public void AMarkerWrittenAt300KB_IsReturnedOnTheSecondRead()
    {
        var path = PathOf();
        var filler = Filler(300 * 1024);
        Append(path, filler + Marker + "\n");
        var follower = new ClientLogFollower(path);

        var first = follower.ReadNew();

        Assert.DoesNotContain(Marker, first);
        Assert.True(follower.Behind);
        Assert.Equal(ClientLogFollower.MaxBytesPerRead, follower.Offset);

        var second = follower.ReadNew();

        Assert.Contains(Marker, second);
        Assert.False(follower.Behind);
        Assert.Equal(new FileInfo(path).Length, follower.Offset);
        Assert.Equal(278, ClientLogSignals.Parse(second.Single(l => l == Marker))!.Code);

        // Every line came through exactly once, whole, across the boundary between the two reads.
        Assert.Equal(filler.Count(c => c == '\n') + 1, first.Count + second.Count);
        Assert.All(first.Concat(second), l => Assert.True(l == Marker || l.EndsWith("of the log at all", StringComparison.Ordinal)));
    }

    [Fact]
    public void OneRead_TakesNoMoreThanItsCap()
    {
        var path = PathOf();
        Append(path, Filler(900 * 1024));
        var follower = new ClientLogFollower(path);

        follower.ReadNew();

        Assert.Equal(256 * 1024, ClientLogFollower.MaxBytesPerRead);
        Assert.Equal(ClientLogFollower.MaxBytesPerRead, follower.Offset);
    }

    [Fact]
    public void NothingNew_IsNoLines()
    {
        var path = PathOf();
        Append(path, "one\ntwo\n");
        var follower = new ClientLogFollower(path);

        Assert.Equal(new[] { "one", "two" }, follower.ReadNew());
        Assert.Empty(follower.ReadNew());

        Append(path, "three\n");
        Assert.Equal(new[] { "three" }, follower.ReadNew());
    }

    [Fact]
    public void AHalfWrittenLastLine_IsHeldUntilItsEndArrives()
    {
        var path = PathOf();
        var half = Marker.Length / 2;
        Append(path, "whole line\n" + Marker[..half]);
        var follower = new ClientLogFollower(path);

        Assert.Equal(new[] { "whole line" }, follower.ReadNew());
        Assert.Empty(follower.ReadNew());

        Append(path, Marker[half..]);
        Assert.Empty(follower.ReadNew());

        Append(path, "\r\n");
        Assert.Equal(new[] { Marker }, follower.ReadNew());
    }

    [Fact]
    public void ACharacterCutByTheReadBoundary_StaysWhole()
    {
        var path = PathOf();
        Append(path, "a\u00e9\u2713b\ncd\n");
        var follower = new ClientLogFollower(path, maxBytesPerRead: 2);

        var lines = new List<string>();
        for (var i = 0; i < 20; i++)
        {
            lines.AddRange(follower.ReadNew());
        }

        Assert.Equal(new[] { "a\u00e9\u2713b", "cd" }, lines);
    }

    [Fact]
    public void WindowsLineEndings_AreTrimmed()
    {
        var path = PathOf();
        Append(path, "one\r\ntwo\r\n");

        Assert.Equal(new[] { "one", "two" }, new ClientLogFollower(path).ReadNew());
    }

    [Fact]
    public void AMissingFile_IsNoLines_AndIsReadOnceItExists()
    {
        var path = PathOf();
        var follower = new ClientLogFollower(path);

        Assert.Empty(follower.ReadNew());

        Append(path, "here\n");
        Assert.Equal(new[] { "here" }, follower.ReadNew());
    }

    [Fact]
    public void AMissingFolder_IsNoLines()
        => Assert.Empty(new ClientLogFollower(Path.Combine(_dir, "no-such-folder", "x_Player_y.log")).ReadNew());

    [Fact]
    public void AFileAnotherHandleHoldsExclusively_IsNoLines_AndIsReadOnceItIsFree()
    {
        var path = PathOf();
        Append(path, "one\n");
        var follower = new ClientLogFollower(path);

        using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            Assert.Empty(follower.ReadNew());
        }

        Assert.Equal(new[] { "one" }, follower.ReadNew());
    }

    [Fact]
    public void ATruncatedFile_StartsAgainFromZero()
    {
        var path = PathOf();
        Append(path, "one\ntwo\nthree\n");
        var follower = new ClientLogFollower(path);
        Assert.Equal(3, follower.ReadNew().Count);

        File.WriteAllText(path, string.Empty);
        Assert.Empty(follower.ReadNew());
        Assert.Equal(0, follower.Offset);

        Append(path, "new\n");
        Assert.Equal(new[] { "new" }, follower.ReadNew());
    }

    [Fact]
    public void AFileDeletedBetweenReads_IsNoLines()
    {
        var path = PathOf();
        Append(path, "one\n");
        var follower = new ClientLogFollower(path);
        Assert.Single(follower.ReadNew());

        File.Delete(path);

        Assert.Empty(follower.ReadNew());
        Assert.Equal(0, follower.Offset);
    }

    [Fact]
    public void WhileTheFileIsOpenForReading_AnotherHandleCanAppendToItAndDeleteIt()
    {
        var path = PathOf();
        Append(path, "one\n");

        using (var held = ClientLogFollower.OpenShared(path))
        {
            Assert.True(held.CanRead);
            Assert.False(held.CanWrite);

            // The client keeps writing through its own handle...
            File.AppendAllText(path, "two\n");

            // ...and Roblox can rotate the log away while the read is open.
            File.Delete(path);
        }

        Assert.False(File.Exists(path));
    }

    [Fact]
    public void ALineFarLongerThanAnyLogLine_IsDropped_AndTheNextLineIsRead()
    {
        var path = PathOf();
        Append(path, new string('x', 1200 * 1024) + "\nnext\n");
        var follower = new ClientLogFollower(path);

        var lines = new List<string>();
        for (var i = 0; i < 8; i++)
        {
            lines.AddRange(follower.ReadNew());
        }

        Assert.Equal(new[] { "next" }, lines);
    }

    [Fact]
    public void TheLastLinesTime_IsReadFromTheTail()
    {
        var path = PathOf();
        Append(path, Filler(40 * 1024) + Marker + "\nno timestamp on the very last line\n");

        Assert.True(ClientLogFollower.TryReadLastLineTime(path, out var at));
        Assert.Equal(new DateTimeOffset(2026, 12, 9, 23, 55, 49, 468, TimeSpan.Zero), at);
    }

    [Fact]
    public void TheLastLinesTime_OfAMissingEmptyOrLockedFile_IsNotKnown()
    {
        Assert.False(ClientLogFollower.TryReadLastLineTime(PathOf("missing_Player_x.log"), out _));

        var empty = PathOf("empty_Player_x.log");
        File.WriteAllText(empty, string.Empty);
        Assert.False(ClientLogFollower.TryReadLastLineTime(empty, out _));

        var locked = PathOf("locked_Player_x.log");
        Append(locked, Marker + "\n");
        using (new FileStream(locked, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            Assert.False(ClientLogFollower.TryReadLastLineTime(locked, out _));
        }
    }

    [Fact]
    public void TheFollower_NeverOpensTheFileForWriting()
    {
        // A source fence: "read-only on Roblox's folder" is a property of the calls that are not there.
        var root = XamlStyleScanner.FindRepoRoot();
        Assert.NotNull(root);
        foreach (var file in new[] { "ClientLogFollower.cs", "ClientLogWatch.cs", "ClientLogSignals.cs", "LandingFold.cs" })
        {
            var path = Path.Combine(root!, "src", "ROROROblox.Core", "Diagnostics", file);
            Assert.True(File.Exists(path), $"{path} is gone; this fence is blind.");
            var code = string.Join('\n', SettingsReachabilityTests.WithoutComments(path, File.ReadAllLines(path)));

            foreach (var forbidden in new[]
            {
                "FileAccess.Write", "FileAccess.ReadWrite", "FileMode.Create", "FileMode.Append", "FileMode.Truncate", "FileMode.OpenOrCreate",
                "File.Write", "File.Append", "File.Delete", "File.Move", "File.Copy", "File.Replace", "File.Create", "File.Set",
                "Directory.Delete", "Directory.Move", "Directory.Create", "StreamWriter", ".MoveTo(", ".Delete(",
            })
            {
                Assert.False(code.Contains(forbidden, StringComparison.Ordinal), $"{file} names {forbidden}; the client-log reader only reads.");
            }
        }

        // Positive control: the one open there is, is the shared read.
        var follower = File.ReadAllText(Path.Combine(root!, "src", "ROROROblox.Core", "Diagnostics", "ClientLogFollower.cs"));
        Assert.Contains("FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete", follower, StringComparison.Ordinal);
    }
}
