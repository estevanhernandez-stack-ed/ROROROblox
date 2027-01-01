using System;

namespace ROROROblox.App.About;

/// <summary>
/// The About page's "Send feedback" address: the 626labs.dev feedback form, filled in for RoRoRo
/// and the running version. The form's link contract (626labs-hub, 2026-12-31) is
/// <c>/feedback/?app=&lt;id&gt;&amp;type=&lt;feedback|bug|feature&gt;&amp;v=&lt;version&gt;</c>, every part
/// optional, and the hub keeps it fixed because shipped apps carry it. No <c>type</c> is sent: the
/// person picks one on the page. The form sends no account, name or cookie, and neither does this.
/// </summary>
internal static class FeedbackUrl
{
    internal const string BaseUrl = "https://626labs.dev/feedback/";
    internal const string AppId = "rororo";

    /// <summary>
    /// The address for <paramref name="version"/>. An unknown version (<c>0.0.0</c>, empty) is
    /// left out rather than sent, so the form does not show a version nobody runs.
    /// </summary>
    internal static string For(string? version)
    {
        var url = $"{BaseUrl}?app={AppId}";
        var v = version?.Trim();
        if (!string.IsNullOrEmpty(v) && v != Distribution.AppVersion.Unknown)
        {
            url += "&v=" + Uri.EscapeDataString(v);
        }

        return url;
    }
}
