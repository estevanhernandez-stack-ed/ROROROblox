using ROROROblox.App.Diagnostics;
using ROROROblox.Core.Diagnostics;

namespace ROROROblox.Tests;

/// <summary>
/// The support bundle's log redactor (dashboard task 23fsyys8f, the v1.36 blast-radius audit's L1).
/// Until 2026-12-18 it fired only on a line that named the cookie, so a bare cookie value logged
/// without its name went into the bundle as written. Fake values only, built from pieces so the
/// secret scan stays quiet.
/// </summary>
public class SupportBundleRedactionTests
{
    private static readonly string FakeCookie =
        "_|" + "WARNING:-DO-NOT-SHARE-THIS.--fake-test-value-0123456789abcdef";

    [Fact]
    public void ABareCookieValue_WithoutItsName_IsRemoved()
    {
        var line = $"2026-12-18 22:40:01 [INF] header value was {FakeCookie} for the request";

        var redacted = DiagnosticsPage.RedactSecrets(line);

        Assert.DoesNotContain("WARNING", redacted);
        Assert.DoesNotContain("fake-test-value", redacted);
        Assert.Contains("header value was " + SecretScrub.Removed + " for the request", redacted);
    }

    [Fact]
    public void ACookieShapeInsideQuotesOrJson_IsRemoved()
    {
        var line = "{\"value\":\"" + FakeCookie + "\",\"next\":1}";

        var redacted = DiagnosticsPage.RedactSecrets(line);

        Assert.DoesNotContain("fake-test-value", redacted);
        Assert.Contains("\"next\":1", redacted);
    }

    [Fact]
    public void ALineThatNamesTheCookie_StillLosesEverythingAfterTheName()
    {
        var line = "Cookie: .ROBLOSECURITY=" + FakeCookie + "; other=1";

        var redacted = DiagnosticsPage.RedactSecrets(line);

        Assert.Equal("Cookie: .ROBLOSECURITY=[REDACTED]", redacted);
    }

    [Fact]
    public void ATicketValue_IsRemoved()
    {
        var line = "launch uri ...+launchtime:1+authticket:FAKE-TICKET-abc123+browsertrackerid:9";

        var redacted = DiagnosticsPage.RedactSecrets(line);

        Assert.DoesNotContain("FAKE-TICKET-abc123", redacted);
        Assert.Contains("authticket:" + SecretScrub.Removed, redacted);
    }

    [Fact]
    public void AnOrdinaryLine_PassesThroughUnchanged()
    {
        const string line = "2026-12-18 22:40:01 [INF] Launched account 3 of 4; Warning count 0.";

        Assert.Equal(line, DiagnosticsPage.RedactSecrets(line));
    }

    [Fact]
    public void TheExcerptScrub_AndTheBundle_UseTheSameRule()
    {
        var line = "value " + FakeCookie + " end";

        Assert.Equal(SecretScrub.Line(line), ClientLogExcerpts.Scrub(line));
        Assert.Equal(SecretScrub.Line(line), DiagnosticsPage.RedactSecrets(line));
    }
}
