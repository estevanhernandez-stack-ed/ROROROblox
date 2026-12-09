using ROROROblox.Core.Diagnostics;

namespace ROROROblox.Tests;

/// <summary>The stored sign-in file is seen through its directory entry only: never opened, never read.</summary>
public class StoredSignInFileTests
{
    [Fact]
    public void AMissingFile_IsNotThere_AndDoesNotThrow()
    {
        var facts = StoredSignInFile.ReadFacts(Path.Combine(Path.GetTempPath(), $"rororo-no-such-{Guid.NewGuid():N}", "RobloxCookies.dat"));

        Assert.False(facts.Exists);
        Assert.Equal(0, facts.Length);
        Assert.Null(facts.LastWriteUtc);
    }

    [Fact]
    public void ATempFile_ReportsItsLengthAndLastWrite()
    {
        var path = Path.Combine(Path.GetTempPath(), $"rororo-signin-{Guid.NewGuid():N}.dat");
        try
        {
            File.WriteAllBytes(path, new byte[1234]);
            var stamp = new DateTime(2026, 12, 9, 7, 27, 0, DateTimeKind.Utc);
            File.SetLastWriteTimeUtc(path, stamp);

            var facts = StoredSignInFile.ReadFacts(path);

            Assert.True(facts.Exists);
            Assert.Equal(1234, facts.Length);
            Assert.Equal(new DateTimeOffset(stamp, TimeSpan.Zero), facts.LastWriteUtc);
        }
        finally { try { File.Delete(path); } catch (IOException) { } }
    }

    [Fact]
    public void AFileAnotherHandleHoldsWithNoSharing_StillReports_BecauseNothingIsOpened()
    {
        var path = Path.Combine(Path.GetTempPath(), $"rororo-signin-{Guid.NewGuid():N}.dat");
        try
        {
            File.WriteAllBytes(path, new byte[77]);
            using var hold = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

            // Proof the hold bites: an open would throw.
            Assert.Throws<IOException>(() => File.OpenRead(path).Dispose());

            var facts = StoredSignInFile.ReadFacts(path);

            Assert.True(facts.Exists);
            Assert.Equal(77, facts.Length);
        }
        finally { try { File.Delete(path); } catch (IOException) { } }
    }

    [Fact]
    public void ABadPath_DoesNotThrow()
    {
        Assert.False(StoredSignInFile.ReadFacts(string.Empty).Exists);
        Assert.False(StoredSignInFile.ReadFacts("\0bad").Exists);
    }

    [Fact]
    public void TheTestHostNeverPointsAtRobloxsRealFolder()
    {
        var real = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Roblox", "LocalStorage", "RobloxCookies.dat");

        Assert.False(string.Equals(real, StoredSignInFile.DefaultPath, StringComparison.OrdinalIgnoreCase));
    }
}
