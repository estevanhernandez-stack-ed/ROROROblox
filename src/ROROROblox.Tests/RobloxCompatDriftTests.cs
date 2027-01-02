using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using ROROROblox.Core;
using ROROROblox.Core.Compat;

namespace ROROROblox.Tests;

/// <summary>
/// The drift half of <see cref="RobloxCompatChecker.CheckAsync"/>: which installed version it reads, that
/// Roblox's comma spelling parses, and that a version seen working on this PC is not drift. The version
/// reads and the seen-working store are fakes; the feed is signed with an in-test key.
/// </summary>
public class RobloxCompatDriftTests
{
    private const string Ceiling = "0.729.24.7290838";

    private sealed class FakeSeenWorking(Version? stored = null) : ISeenWorkingVersion
    {
        public Version? Read() => stored;

        public void Record(Version version) => throw new InvalidOperationException("CheckAsync only reads.");
    }

    private static async Task<CompatCheckResult> Check(
        string? handler,
        string? installed,
        Version? seen = null,
        string min = "0.700.0.0",
        string max = Ceiling)
    {
        using var signer = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var config = JsonSerializer.SerializeToUtf8Bytes(new
        {
            knownGoodVersionMin = min,
            knownGoodVersionMax = max,
            mutexName = MutexHolder.DefaultMutexName,
            generatedAt = "2027-01-01T00:00:00Z",
        });
        var stub = new StubHttpHandler();
        stub.EnqueueResponse(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(config) });
        stub.EnqueueResponse(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent(signer.SignData(config, HashAlgorithmName.SHA256, RobloxCompatSignature.Format)),
        });

        var checker = new RobloxCompatChecker(
            new HttpClient(stub),
            () => null,
            _ => { },
            pinnedPublicKey: signer.ExportSubjectPublicKeyInfo(),
            handlerVersion: () => handler,
            installedVersion: () => installed,
            seenWorking: new FakeSeenWorking(seen));

        return await checker.CheckAsync();
    }

    [Theory]
    [InlineData("0, 751, 0, 7511608")]
    [InlineData("0.751.0.7511608")]
    public async Task BothSpellings_AboveTheCeiling_AreTheSameDrift(string spelling)
    {
        var result = await Check(spelling, installed: null);

        Assert.True(result.HasDrift);
        Assert.Equal(new CompatDrift(CompatDriftDirection.UpdatedTo, "0.751.0.7511608", Ceiling), result.Drift);
    }

    [Theory]
    [InlineData("0, 729, 0, 7290000")]
    [InlineData("0.729.0.7290000")]
    public async Task BothSpellings_InsideTheRange_AreNoDrift(string spelling) =>
        Assert.False((await Check(spelling, installed: null)).HasDrift);

    [Fact]
    public async Task FeedBoundsInTheCommaSpelling_CompareTheSame()
    {
        var result = await Check("0.751.0.7511608", null, min: "0, 700, 0, 0", max: "0, 751, 0, 7511608");

        Assert.False(result.HasDrift);
    }

    [Fact]
    public async Task BelowTheFloor_IsDowngradedTo()
    {
        var result = await Check("0, 650, 0, 1", installed: null);

        Assert.Equal(CompatDriftDirection.DowngradedTo, result.Drift?.Direction);
    }

    [Fact]
    public async Task TheHandlerVersionWins_OverTheFolderVersion()
    {
        var result = await Check(handler: "0, 729, 0, 1", installed: "0, 751, 0, 7511608");

        Assert.False(result.HasDrift);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("not a version")]
    public async Task TheFolderVersionAnswers_WhenTheHandlerCannot(string? handler)
    {
        var result = await Check(handler, installed: "0, 751, 0, 7511608");

        Assert.Equal("0.751.0.7511608", result.Drift?.InstalledVersion);
    }

    [Fact]
    public async Task NeitherReadParses_IsNoDrift() =>
        Assert.False((await Check(null, null)).HasDrift);

    [Theory]
    [InlineData("0.751.0.7511608")]
    [InlineData("0.752.0.1")]
    public async Task AboveTheCeiling_ButSeenWorking_IsNoDrift(string seen) =>
        Assert.False((await Check("0, 751, 0, 7511608", null, Version.Parse(seen))).HasDrift);

    [Fact]
    public async Task NewerThanSeenWorking_IsStillDrift() =>
        Assert.True((await Check("0, 752, 0, 1", null, Version.Parse("0.751.0.7511608"))).HasDrift);

    [Fact]
    public async Task SeenWorking_DoesNotHideADowngrade() =>
        Assert.True((await Check("0, 650, 0, 1", null, Version.Parse("0.751.0.7511608"))).HasDrift);
}
