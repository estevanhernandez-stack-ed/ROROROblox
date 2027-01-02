using ROROROblox.Core.Compat;

namespace ROROROblox.Tests;

/// <summary><see cref="SeenWorkingVersion"/> on a temp file: record only higher, and a bad file is none.</summary>
public sealed class SeenWorkingVersionTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "rororo-seen-" + Guid.NewGuid().ToString("N"));

    private string FilePath => Path.Combine(_folder, "roblox-seen-working.txt");

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Fact]
    public void NoFile_ReadsNone() =>
        Assert.Null(new SeenWorkingVersion(FilePath).Read());

    [Fact]
    public void Record_CreatesTheFolderAndFile_AndReadsBack()
    {
        new SeenWorkingVersion(FilePath).Record(Version.Parse("0.751.0.7511608"));

        Assert.Equal(Version.Parse("0.751.0.7511608"), new SeenWorkingVersion(FilePath).Read());
        Assert.Equal("0.751.0.7511608", File.ReadAllText(FilePath));
    }

    [Fact]
    public void Record_WritesOnlyWhenHigher()
    {
        var store = new SeenWorkingVersion(FilePath);
        store.Record(Version.Parse("0.751.0.5"));
        var written = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(FilePath, written);

        store.Record(Version.Parse("0.750.0.9"));
        store.Record(Version.Parse("0.751.0.5"));

        Assert.Equal(written, File.GetLastWriteTimeUtc(FilePath));
        Assert.Equal(Version.Parse("0.751.0.5"), store.Read());

        store.Record(Version.Parse("0.752.0.1"));

        Assert.Equal(Version.Parse("0.752.0.1"), store.Read());
    }

    [Theory]
    [InlineData("")]
    [InlineData("garbage")]
    [InlineData("751")]
    public void AFileThatDoesNotParse_ReadsNone_AndIsReplacedByTheNextRecord(string content)
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(FilePath, content);
        var store = new SeenWorkingVersion(FilePath);

        Assert.Null(store.Read());

        store.Record(Version.Parse("0.1.0.0"));

        Assert.Equal(Version.Parse("0.1.0.0"), store.Read());
    }
}
