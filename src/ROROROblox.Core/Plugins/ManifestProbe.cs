using ROROROblox.Core.Feeds;

namespace ROROROblox.Core.Plugins;

/// <summary>What one read of a plugin's <c>manifest.json</c> came to. Core never parses the body.</summary>
public enum ManifestProbeOutcome
{
    /// <summary>A body was read within the cap; <see cref="ManifestProbeResult.Bytes"/> holds it.</summary>
    Read,

    /// <summary>No network, a non-success status, a timeout, or an answer that ended off https.</summary>
    Unreachable,

    /// <summary>The body was longer than the cap.</summary>
    Unreadable,
}

public sealed record ManifestProbeResult(ManifestProbeOutcome Outcome, byte[]? Bytes)
{
    public static ManifestProbeResult Unreachable { get; } = new(ManifestProbeOutcome.Unreachable, null);

    public static ManifestProbeResult Unreadable { get; } = new(ManifestProbeOutcome.Unreadable, null);
}

/// <summary>
/// The one request RoRoRo makes on its own about a plugin it already installed: a GET of
/// <c>&lt;address&gt;manifest.json</c> and nothing else (never <c>manifest.sha256</c>, never
/// <c>plugin.zip</c>). The address is the one the user pasted, so it can carry a secret in its query
/// string: nothing here logs it, and nothing here returns it. The body is read through the capped feed
/// reader, 64 KB at most. An answer whose final address is not https is refused, because the client
/// follows redirects (the address is the user's own choice, and a GitHub <c>latest/download</c> link is a
/// redirect by design). Any failure is <see cref="ManifestProbeOutcome.Unreachable"/>.
/// </summary>
public sealed class ManifestProbe
{
    public const int MaxBodyBytes = 64 * 1024;
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(15);

    private readonly HttpClient _http;
    private readonly TimeSpan _timeout;

    public ManifestProbe(HttpClient http, TimeSpan? timeout = null)
    {
        _http = http ?? throw new ArgumentNullException(nameof(http));
        _timeout = timeout ?? DefaultTimeout;
    }

    /// <param name="address">The install address with its trailing slash, as stored.</param>
    public async Task<ManifestProbeResult> ReadAsync(string address, CancellationToken ct = default)
    {
        if (!Uri.TryCreate(address + "manifest.json", UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps)
        {
            return ManifestProbeResult.Unreachable;
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(_timeout);
        try
        {
            using var response = await _http
                .GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, timeout.Token)
                .ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return ManifestProbeResult.Unreachable;
            }

            var final = response.RequestMessage?.RequestUri;
            if (final is null || final.Scheme != Uri.UriSchemeHttps)
            {
                return ManifestProbeResult.Unreachable;
            }

            var bytes = await FeedBody.ReadLimitedAsync(response, MaxBodyBytes, timeout.Token).ConfigureAwait(false);
            return bytes is null ? ManifestProbeResult.Unreadable : new ManifestProbeResult(ManifestProbeOutcome.Read, bytes);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return ManifestProbeResult.Unreachable; // our own timeout
        }
        catch (HttpRequestException)
        {
            return ManifestProbeResult.Unreachable;
        }
        catch (IOException)
        {
            return ManifestProbeResult.Unreachable;
        }
    }
}
