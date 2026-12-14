using System.Net.Http;
using System.Net.Http.Headers;
using Microsoft.Extensions.DependencyInjection;
using ROROROblox.Core;

namespace ROROROblox.App;

/// <summary>
/// Registration of the two cookie-carrying typed clients, lifted out of <c>App.ConfigureServices</c>
/// so a test can build the exact registration the app uses and read each client's primary handler
/// (<c>TypedHttpClientRegistrationTests</c>). Nothing else about the registration changed.
/// <para>
/// <c>UseCookies = false</c> is load-bearing for BOTH clients and is written out twice on purpose:
/// the rule is easier to see duplicated than hidden behind a shared handler factory. Both attach
/// <c>.ROBLOSECURITY</c> per request as a header. With the default cookie container enabled the
/// first request's account cookie lands in the container and every later request, for every other
/// account, rides it: every alt launches as, or fetches facts for, the first user.
/// </para>
/// </summary>
internal static class RobloxHttpClients
{
    /// <summary>Named client for the plugin update check; the test reads its handler by this name.</summary>
    internal const string PluginUpdateCheckClientName = "PluginUpdateCheck";

    internal static IServiceCollection AddRobloxHttpClients(this IServiceCollection services)
    {
        // RobloxApi over a managed HttpClient (factory handles lifetime + DNS rotation).
        // UseCookies=false is load-bearing: RobloxApi sets the .ROBLOSECURITY cookie manually
        // per-request via request.Headers.Add("Cookie", ...). With the default cookie container
        // enabled, the first auth-ticket request leaks its account's cookie into the container
        // and every subsequent Launch As routes through that same account — every alt opens as
        // the first user. This is the actual root cause of the multi-instance bug v1.2 saw.
        services.AddHttpClient<IRobloxApi, RobloxApi>(client =>
        {
            client.DefaultRequestHeaders.UserAgent.Clear();
            var version = Distribution.AppVersion.Display(new Distribution.Win32DistributionMode());
            client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("RORORO", version));
        })
        // AllowAutoRedirect = false (2026-11-02): every cookie-carrying call here goes to a fixed
        // roblox.com API endpoint and share links resolve by an API POST, so nothing relies on a
        // redirect, and a followed 3xx would re-send the Cookie header to wherever it points. A moved
        // endpoint now fails visibly through the existing non-success paths instead.
        .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
        {
            UseCookies = false,
            AllowAutoRedirect = false,
        });

        // Account facts (Robux, friends online, membership): its own typed client, its own handler,
        // the same load-bearing UseCookies line as above, plus AllowAutoRedirect = false: this client
        // only ever expects a direct answer, and a redirect would re-send the Cookie header to
        // wherever the 3xx points. A 3xx surfaces as AccountFactsRequestException(3xx) -> LastError.
        // RobloxApi's handler matches it since 2026-11-02.
        // Deliberately NOT a shared factory.
        services.AddHttpClient<IAccountFactsApi, AccountFactsApi>(client =>
        {
            client.DefaultRequestHeaders.UserAgent.Clear();
            var version = Distribution.AppVersion.Display(new Distribution.Win32DistributionMode());
            client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("RORORO", version));
        })
        .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
        {
            UseCookies = false,
            AllowAutoRedirect = false,
        });

        // Roblox's public status answer (api.status.io): anonymous, so no cookie container and no
        // redirects. Nothing here ever carries an account; a followed 3xx would only hide a moved page.
        services.AddHttpClient<ROROROblox.Core.Feeds.IRobloxStatusApi, ROROROblox.Core.Feeds.RobloxStatusApi>(client =>
        {
            client.DefaultRequestHeaders.UserAgent.Clear();
            var version = Distribution.AppVersion.Display(new Distribution.Win32DistributionMode());
            client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("RORORO", version));
        })
        .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
        {
            UseCookies = false,
            AllowAutoRedirect = false,
        });

        // Game pulse (games.roblox.com/v1/games): one anonymous batched read per screenful. No account and
        // no cookie ride it, so the same handler as the status client: no cookie container, no redirects.
        services.AddHttpClient<ROROROblox.Core.Library.IGamePulseApi, ROROROblox.Core.Library.GamePulseApi>(client =>
        {
            client.DefaultRequestHeaders.UserAgent.Clear();
            var version = Distribution.AppVersion.Display(new Distribution.Win32DistributionMode());
            client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("RORORO", version));
        })
        .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
        {
            UseCookies = false,
            AllowAutoRedirect = false,
        });

        // The plugin update check (design section 3): one GET of manifest.json from an address the user
        // pasted when they installed the plugin. An exception to the anonymous-feed rule, on purpose:
        // redirects ARE followed (at most 5), because the address is the user's own choice and GitHub's
        // latest/download link is a redirect by design. ManifestProbe refuses an answer whose final
        // address is not https. No cookie container, so a host's Set-Cookie is never kept or replayed.
        services.AddHttpClient(PluginUpdateCheckClientName, client =>
        {
            client.DefaultRequestHeaders.UserAgent.Clear();
            var version = Distribution.AppVersion.Display(new Distribution.Win32DistributionMode());
            client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("RORORO", version));
            client.Timeout = TimeSpan.FromSeconds(15);
        })
        .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
        {
            UseCookies = false,
            AllowAutoRedirect = true,
            MaxAutomaticRedirections = 5,
        });

        return services;
    }
}
