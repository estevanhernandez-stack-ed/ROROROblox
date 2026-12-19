using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using ROROROblox.Core;

namespace ROROROblox.Tests;

/// <summary>
/// <see cref="AtomicFile"/>: a save's last step, retried while something holds the destination (1.46, ported
/// from Ur OCR). The held destination is a real one: a stream opened with no sharing, which is what makes
/// <c>File.Move(..., overwrite: true)</c> fail on Windows the way Defender did.
/// </summary>
public sealed class AtomicFileTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "rororo-atomicfile-" + Guid.NewGuid().ToString("N"));

    public AtomicFileTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    private (string Temp, string Path) Pair()
    {
        var path = Path.Combine(_dir, "store.json");
        var temp = path + ".tmp";
        File.WriteAllText(path, "old");
        File.WriteAllText(temp, "new");
        return (temp, path);
    }

    /// <summary>Holds <paramref name="path"/> open with no sharing for <paramref name="ms"/>, then lets go.</summary>
    private static Task HoldFor(string path, int ms, TaskCompletionSource held) => Task.Run(async () =>
    {
        using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            held.SetResult();
            await Task.Delay(ms);
        }
    });

    [Fact]
    public async Task Move_WaitsOutABriefHold_AndLandsTheNewFile()
    {
        var (temp, path) = Pair();
        var held = new TaskCompletionSource();
        var holder = HoldFor(path, 150, held);
        await held.Task;

        AtomicFile.Move(temp, path);

        await holder;
        Assert.Equal("new", File.ReadAllText(path));
        Assert.False(File.Exists(temp));
    }

    [Fact]
    public async Task MoveAsync_WaitsOutABriefHold_AndLandsTheNewFile()
    {
        var (temp, path) = Pair();
        var held = new TaskCompletionSource();
        var holder = HoldFor(path, 150, held);
        await held.Task;

        await AtomicFile.MoveAsync(temp, path);

        await holder;
        Assert.Equal("new", File.ReadAllText(path));
        Assert.False(File.Exists(temp));
    }

    [Fact]
    public async Task AHoldThatOutlastsEveryTry_Throws_AndLeavesBothFilesAsTheyWere()
    {
        var (temp, path) = Pair();
        var held = new TaskCompletionSource();
        var holder = HoldFor(path, 4000, held);
        await held.Task;

        var clock = Stopwatch.StartNew();
        var ex = await Record.ExceptionAsync(() => AtomicFile.MoveAsync(temp, path));
        clock.Stop();

        Assert.True(AtomicFile.IsTransient(ex!), $"Expected the hold's own exception, got {ex?.GetType().Name}.");
        Assert.InRange(clock.Elapsed, TimeSpan.FromMilliseconds(1200), TimeSpan.FromMilliseconds(3900));
        await holder;
        Assert.Equal("old", File.ReadAllText(path));
        Assert.Equal("new", File.ReadAllText(temp));
    }

    [Fact]
    public void AMissingTempFile_IsNotRetried()
    {
        var path = Path.Combine(_dir, "store.json");
        var clock = Stopwatch.StartNew();

        Assert.Throws<FileNotFoundException>(() => AtomicFile.Move(path + ".tmp", path));

        Assert.True(clock.ElapsedMilliseconds < 500, $"Took {clock.ElapsedMilliseconds} ms; a missing file was retried.");
    }

    [Fact]
    public void TheWaits_Double_From10To640Ms_AboutOnePointThreeSecondsInAll()
    {
        var waits = Enumerable.Range(1, AtomicFile.Attempts - 1).Select(a => (int)AtomicFile.DelayAfter(a).TotalMilliseconds).ToArray();

        Assert.Equal([10, 20, 40, 80, 160, 320, 640], waits);
        Assert.Equal(1270, waits.Sum());
    }

    [Theory]
    [InlineData(typeof(UnauthorizedAccessException), true)]
    [InlineData(typeof(IOException), true)]
    [InlineData(typeof(FileNotFoundException), false)]
    [InlineData(typeof(DirectoryNotFoundException), false)]
    [InlineData(typeof(InvalidOperationException), false)]
    public void OnlyAHeldOrRefusedDestination_IsRetried(Type type, bool expected) =>
        Assert.Equal(expected, AtomicFile.IsTransient((Exception)Activator.CreateInstance(type)!));
}

/// <summary>
/// No save moves its temp file over the real one by hand: a bare <c>File.Move(..., overwrite: true)</c> fails
/// the first time Defender holds the file. The allow-list names each exception and why.
/// </summary>
public sealed class AtomicFileFenceTests
{
    private static readonly Regex BareOverwritingMove = new(@"File\.Move\([^;]*overwrite:\s*true", RegexOptions.Compiled);

    private static readonly IReadOnlyDictionary<string, int> Allowed = new Dictionary<string, int>
    {
        // The helper itself: Move and MoveAsync.
        ["src/ROROROblox.Core/AtomicFile.cs"] = 2,
        // The vault: File.Replace with a backup, and its own heal path. Reviewed on its own, not in this port.
        ["src/ROROROblox.Core/AccountStore.cs"] = 4,
        // Roblox's saved sign-in file, renamed aside under its own hard rule; never a RoRoRo save.
        ["src/ROROROblox.Core/Diagnostics/RobloxSignInReset.cs"] = 1,
        // Roblox's appStorage.json: the defender has its own retry loop.
        ["src/ROROROblox.App/Diagnostics/AppStorageDefender.cs"] = 1,
    };

    [Fact]
    public void EveryOverwritingMove_GoesThroughAtomicFile_OrIsOnTheList()
    {
        var root = XamlStyleScanner.FindRepoRoot();
        Assert.False(root is null, "Could not locate the repo root from the test bin directory.");

        var found = new Dictionary<string, int>();
        foreach (var project in new[] { "ROROROblox.App", "ROROROblox.Core" })
        {
            var projectDir = Path.Combine(root!, "src", project);
            foreach (var file in Directory.EnumerateFiles(projectDir, "*.cs", SearchOption.AllDirectories))
            {
                var underProject = Path.GetRelativePath(projectDir, file).Replace('\\', '/');
                if (underProject.StartsWith("obj/", StringComparison.Ordinal) || underProject.StartsWith("bin/", StringComparison.Ordinal))
                {
                    continue;
                }

                var relative = $"src/{project}/{underProject}";
                var count = AppDataRootFenceTests.CountInCode(relative, File.ReadAllLines(file), BareOverwritingMove);
                if (count > 0)
                {
                    found[relative] = count;
                }
            }
        }

        // Exact on both sides: a new bare move fails, and so does an allowed one that moved or went away
        // without its row (the list is a ratchet, not a floor).
        Assert.Equal(
            Allowed.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => $"{p.Key}={p.Value}"),
            found.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => $"{p.Key}={p.Value}"));
    }
}
