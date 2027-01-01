using System;
using System.Text.RegularExpressions;
using ROROROblox.App.About;
using ROROROblox.App.Distribution;
using Xunit;

namespace ROROROblox.Tests;

/// <summary>
/// The About page's "Send feedback" link opens the 626labs.dev form with RoRoRo and the running
/// version filled in. The hub fixes the link contract, <c>/feedback/?app=&lt;id&gt;&amp;v=&lt;version&gt;</c>,
/// because shipped apps carry it; a wrong id or a version the form refuses fails quietly there
/// (the form drops a bad value), so these tests hold the shape here.
/// </summary>
public class FeedbackUrlTests
{
    // The form's own version rule (626labs-hub assets/feedback.js, 2026-12-31). A version it refuses
    // is ignored, and the post arrives with no version.
    private static readonly Regex FormVersionRule = new("^[0-9A-Za-z][0-9A-Za-z .+_()-]{0,39}$");

    [Fact]
    public void For_AVersion_NamesRoRoRoAndTheVersion()
    {
        Assert.Equal("https://626labs.dev/feedback/?app=rororo&v=1.48.0", FeedbackUrl.For("1.48.0"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(AppVersion.Unknown)]
    public void For_NoKnownVersion_LeavesTheVersionOut(string? version)
    {
        Assert.Equal("https://626labs.dev/feedback/?app=rororo", FeedbackUrl.For(version));
    }

    [Fact]
    public void For_EscapesTheVersion()
    {
        Assert.Equal("https://626labs.dev/feedback/?app=rororo&v=1.48.0%20beta%261",
            FeedbackUrl.For("1.48.0 beta&1"));
    }

    [Fact]
    public void TheRunningVersion_PassesTheFormsVersionRule()
    {
        var version = AppVersion.FromAssembly();
        Assert.NotEqual(AppVersion.Unknown, version);
        Assert.Matches(FormVersionRule, version);

        var url = new Uri(FeedbackUrl.For(version));
        Assert.Equal("https", url.Scheme);
        Assert.Equal("626labs.dev", url.Host);
        Assert.Equal("/feedback/", url.AbsolutePath);
        Assert.Equal($"?app=rororo&v={version}", url.Query);
    }
}
