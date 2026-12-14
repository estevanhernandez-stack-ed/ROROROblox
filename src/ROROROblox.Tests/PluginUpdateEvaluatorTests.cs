using System.Net;
using System.Net.Http;
using System.Text;
using Microsoft.Extensions.Logging;
using ROROROblox.App.Plugins;
using ROROROblox.Core.Plugins;

namespace ROROROblox.Tests;

/// <summary>
/// The manifest probe (Core) and the evaluator (App) on a stub handler: one test for each of the six
/// outcomes and each way a read goes wrong. No real address is ever contacted.
/// </summary>
public class PluginUpdateEvaluatorTests
{
    private const string Id = "626labs.fake";
    private const string Address = "https://example.test/fake/?token=fake-secret-value";

    private sealed class Handler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond) : HttpMessageHandler
    {
        public List<Uri> Requested { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Requested.Add(request.RequestUri!);
            return respond(request, ct);
        }
    }

    private static string Json(string id = Id, string version = "0.2.0", string? minHost = null)
        => "{\"schemaVersion\":1,\"id\":\"" + id + "\",\"name\":\"Fake\",\"version\":\"" + version
           + "\",\"contractVersion\":\"1.0\",\"publisher\":\"626 Labs\",\"description\":\"x\",\"capabilities\":[\"system.notifications\"]"
           + (minHost is null ? "" : ",\"minHostVersion\":\"" + minHost + "\"") + "}";

    private static HttpResponseMessage Ok(string body, string? finalUri = null) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(body, Encoding.UTF8),
        RequestMessage = new HttpRequestMessage(HttpMethod.Get, finalUri ?? "https://example.test/fake/manifest.json"),
    };

    private static (PluginUpdateEvaluator Eval, Handler Handler, CapturingLogger<PluginUpdateEvaluator> Log) Build(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond,
        TimeSpan? timeout = null, Version? host = null)
    {
        var handler = new Handler(respond);
        var log = new CapturingLogger<PluginUpdateEvaluator>();
        var eval = new PluginUpdateEvaluator(
            new ManifestProbe(new HttpClient(handler), timeout), host ?? new Version(1, 45, 0, 0), log);
        return (eval, handler, log);
    }

    private static Task<HttpResponseMessage> Reply(HttpResponseMessage r) => Task.FromResult(r);

    [Fact]
    public async Task NewerVersion_IsNewer_AndOnlyManifestJsonIsAsked()
    {
        var (eval, handler, _) = Build((_, _) => Reply(Ok(Json(version: "0.2.0"))));

        var result = await eval.CheckAsync(Id, "0.1.0", "https://example.test/fake");

        Assert.Equal(PluginUpdateOutcome.Newer, result.Outcome);
        Assert.Equal("0.2.0", result.SeenVersion);
        Assert.Equal("https://example.test/fake/manifest.json", Assert.Single(handler.Requested).ToString());
    }

    [Theory]
    [InlineData("0.1.0")]
    [InlineData("0.1.0.0")]
    [InlineData("0.0.9")]
    public async Task SameOrOlderVersion_IsCurrent(string offered)
    {
        var (eval, _, _) = Build((_, _) => Reply(Ok(Json(version: offered))));

        Assert.Equal(PluginUpdateOutcome.Current, (await eval.CheckAsync(Id, "0.1.0", Address)).Outcome);
    }

    [Fact]
    public async Task DifferentId_IsNotThisPlugin()
    {
        var (eval, _, log) = Build((_, _) => Reply(Ok(Json(id: "someone.else"))));

        Assert.Equal(PluginUpdateOutcome.NotThisPlugin, (await eval.CheckAsync(Id, "0.1.0", Address)).Outcome);
        Assert.DoesNotContain(log.Snapshot(), l => l.Contains("fake-secret-value"));
    }

    [Theory]
    [InlineData("this is not json")]
    [InlineData("{\"id\":")]
    [InlineData("")]
    public async Task UnparseableBody_IsUnreadable(string body)
    {
        var (eval, _, _) = Build((_, _) => Reply(Ok(body)));

        Assert.Equal(PluginUpdateOutcome.Unreadable, (await eval.CheckAsync(Id, "0.1.0", Address)).Outcome);
    }

    [Fact]
    public async Task BodyOverTheCap_IsUnreadable()
    {
        var big = Json() + new string(' ', ManifestProbe.MaxBodyBytes);
        var (eval, _, _) = Build((_, _) => Reply(Ok(big)));

        Assert.Equal(PluginUpdateOutcome.Unreadable, (await eval.CheckAsync(Id, "0.1.0", Address)).Outcome);
    }

    [Fact]
    public async Task BodyOverTheCap_WithNoDeclaredLength_IsUnreadable()
    {
        var big = Encoding.UTF8.GetBytes(Json() + new string(' ', ManifestProbe.MaxBodyBytes));
        var (eval, _, _) = Build((_, _) =>
        {
            var content = new StreamContent(new MemoryStream(big));
            return Reply(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = content,
                RequestMessage = new HttpRequestMessage(HttpMethod.Get, "https://example.test/fake/manifest.json"),
            });
        });

        Assert.Equal(PluginUpdateOutcome.Unreadable, (await eval.CheckAsync(Id, "0.1.0", Address)).Outcome);
    }

    [Fact]
    public async Task NotFound_IsUnreachable_AndLogsIdAndOutcomeNeverTheAddress()
    {
        var (eval, _, log) = Build((_, _) => Reply(new HttpResponseMessage(HttpStatusCode.NotFound)));

        Assert.Equal(PluginUpdateOutcome.Unreachable, (await eval.CheckAsync(Id, "0.1.0", Address)).Outcome);

        var line = Assert.Single(log.Snapshot());
        Assert.StartsWith("[Debug]", line);
        Assert.Contains(Id, line);
        Assert.Contains("Unreachable", line);
        Assert.DoesNotContain("example.test", line);
        Assert.DoesNotContain("fake-secret-value", line);
    }

    [Fact]
    public async Task NoNetwork_IsUnreachable()
    {
        var (eval, _, _) = Build((_, _) => throw new HttpRequestException("no route"));

        Assert.Equal(PluginUpdateOutcome.Unreachable, (await eval.CheckAsync(Id, "0.1.0", Address)).Outcome);
    }

    [Fact]
    public async Task Timeout_IsUnreachable()
    {
        var (eval, _, _) = Build(async (_, ct) =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            return new HttpResponseMessage(HttpStatusCode.OK);
        }, timeout: TimeSpan.FromMilliseconds(50));

        Assert.Equal(PluginUpdateOutcome.Unreachable, (await eval.CheckAsync(Id, "0.1.0", Address)).Outcome);
    }

    [Fact]
    public async Task RedirectThatEndsOnHttp_IsUnreachable()
    {
        var (eval, _, _) = Build((_, _) => Reply(Ok(Json(), finalUri: "http://example.test/fake/manifest.json")));

        Assert.Equal(PluginUpdateOutcome.Unreachable, (await eval.CheckAsync(Id, "0.1.0", Address)).Outcome);
    }

    [Fact]
    public async Task AnHttpAddress_IsUnreachable_AndNothingIsAsked()
    {
        var (eval, handler, _) = Build((_, _) => Reply(Ok(Json())));

        Assert.Equal(PluginUpdateOutcome.Unreachable, (await eval.CheckAsync(Id, "0.1.0", "http://example.test/fake/")).Outcome);
        Assert.Empty(handler.Requested);
    }

    [Fact]
    public async Task MinHostVersionAboveTheHost_NeedsNewerRororo()
    {
        var (eval, _, _) = Build((_, _) => Reply(Ok(Json(version: "0.2.0", minHost: "1.46.0.0"))), host: new Version(1, 45, 0, 0));

        var result = await eval.CheckAsync(Id, "0.1.0", Address);

        Assert.Equal(PluginUpdateOutcome.NeedsNewerRororo, result.Outcome);
        Assert.Equal("0.2.0", result.SeenVersion);
    }

    [Fact]
    public async Task MinHostVersionAtOrBelowTheHost_IsNewer()
    {
        var (eval, _, _) = Build((_, _) => Reply(Ok(Json(version: "0.2.0", minHost: "1.45.0.0"))), host: new Version(1, 45, 0, 0));

        Assert.Equal(PluginUpdateOutcome.Newer, (await eval.CheckAsync(Id, "0.1.0", Address)).Outcome);
    }

    [Fact]
    public async Task UnparseableOfferedVersion_IsNeverNewer()
    {
        var (eval, _, _) = Build((_, _) => Reply(Ok(Json(version: "banana"))));

        var outcome = (await eval.CheckAsync(Id, "0.1.0", Address)).Outcome;

        Assert.NotEqual(PluginUpdateOutcome.Newer, outcome);
    }

    [Theory]
    [InlineData("0.2.0", "0.1.0", true)]
    [InlineData("1.0.0", "1.0.0.0", false)]
    [InlineData("0.1.0-beta", "0.1.0", false)]
    [InlineData("0.2.0-beta", "0.1.0", true)]
    [InlineData("banana", "0.1.0", false)]
    [InlineData("0.2.0", "banana", false)]
    [InlineData("", "0.1.0", false)]
    public void SharedVersionHelper_IsNewer(string offered, string installed, bool expected)
        => Assert.Equal(expected, PluginVersion.IsNewer(offered, installed));
}
