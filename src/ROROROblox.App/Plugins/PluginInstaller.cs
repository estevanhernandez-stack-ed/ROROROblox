using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Security.Cryptography;
using Microsoft.Extensions.Logging;

namespace ROROROblox.App.Plugins;

/// <summary>
/// Installs a plugin from a base URL: pulls manifest.json + manifest.sha256 + plugin.zip,
/// SHA-verifies the zip, parses + validates the manifest (including required-capability
/// presence check), stops any running instance of the plugin, then unpacks to
/// <c>%LOCALAPPDATA%\ROROROblox\plugins\&lt;id&gt;\</c>.
/// Installs stay user-initiated: the call originates from the plugin install dialog or the Update
/// click, never from auto-discovery. Store-policy 10.2.2 clean. The one request RoRoRo makes on its
/// own is a re-read of <c>manifest.json</c> from the link a plugin was installed from, about once a
/// day: <c>ROROROblox.Core.Plugins.ManifestProbe</c> does the read and <c>PluginUpdateScheduler</c>
/// decides when. It downloads nothing else and installs nothing. Nothing is downloaded, replaced or
/// stopped until the user answers the consent sheet.
/// </summary>
public sealed class PluginInstaller
{
    /// <summary>
    /// How long the whole of one download may take. HttpClient's own default is 100 seconds for
    /// the entire request, which is what issue #136 hit: a multi-megabyte plugin.zip on a slow
    /// connection cannot finish inside it, and the failure is total rather than slow. Set on the
    /// registered client in <c>App.xaml.cs</c>; named here so the number and the reason live in
    /// the same file as the code that depends on it.
    /// </summary>
    public static readonly TimeSpan DownloadTimeout = TimeSpan.FromMinutes(10);

    internal const string TimedOut =
        "The download did not finish in time. Check your connection and try again. If it keeps failing, "
        + "download the plugin's files yourself and unzip them into the plugins folder — RoRoRo asks for "
        + "consent the first time you launch a plugin it finds there.";

    private readonly HttpClient _http;
    private readonly string _pluginsRoot;
    private readonly Func<string, string, Task> _stopRunningPluginAsync;
    private readonly Version _hostVersion;
    private readonly ILogger<PluginInstaller>? _log;

    /// <param name="stopRunningPluginAsync">
    /// Invoked with (pluginId, installDir) just before the install dir is wiped + re-extracted,
    /// so any process running out of that dir — a tracked instance OR an orphan — releases its
    /// locked DLLs first. No-op when nothing is running there.
    /// </param>
    /// <param name="hostVersion">
    /// The running RoRoRo's assembly version. Compared against <c>manifest.minHostVersion</c>
    /// to refuse installs that need a newer host than the user is on.
    /// </param>
    public PluginInstaller(HttpClient http, string pluginsRoot, Func<string, string, Task> stopRunningPluginAsync, Version hostVersion, ILogger<PluginInstaller>? log = null)
    {
        _http = http ?? throw new ArgumentNullException(nameof(http));
        _pluginsRoot = pluginsRoot ?? throw new ArgumentNullException(nameof(pluginsRoot));
        _stopRunningPluginAsync = stopRunningPluginAsync ?? throw new ArgumentNullException(nameof(stopRunningPluginAsync));
        _hostVersion = hostVersion ?? throw new ArgumentNullException(nameof(hostVersion));
        _log = log;
    }

    /// <summary>
    /// Test seam: the directory rename the swap uses. Production keeps <see cref="Directory.Move(string, string)"/>.
    /// </summary>
    internal Action<string, string> MoveDirectory { get; set; } = Directory.Move;

    /// <summary>Suffix of the sibling folder a new version is unpacked into before it replaces the old one.</summary>
    internal const string IncomingSuffix = ".incoming";

    /// <summary>Suffix the old folder carries for the length of the swap.</summary>
    internal const string PreviousSuffix = ".previous";

    /// <summary>
    /// Refuses anything but https and adds the trailing slash. The address the installer uses is the
    /// address <see cref="ConsentRecord.InstallSource"/> keeps.
    /// </summary>
    public static string NormalizeAddress(string baseUrl)
    {
        // The zip and its expected SHA come from the same origin, so the hash pin is
        // corruption protection, not provenance: transport security is what keeps an
        // on-path attacker from swapping both together. Plugins are EXEs running as the
        // user; refuse anything but https before a single byte is fetched.
        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var parsed)
            || parsed.Scheme != Uri.UriSchemeHttps)
        {
            throw new PluginInstallerException(
                "Plugin install URLs must start with https:// — check the address and try again.");
        }

        return baseUrl.EndsWith("/", StringComparison.Ordinal) ? baseUrl : baseUrl + "/";
    }

    /// <summary>
    /// Reads and parses <c>&lt;address&gt;manifest.json</c> and nothing else. Nothing is downloaded or
    /// written. The host-version check is separate (<see cref="EnsureHostCanRun"/>) so a caller can tell
    /// "newer RoRoRo needed" from "unreachable".
    /// </summary>
    public async Task<PluginManifest> ReadManifestAsync(string baseUrl)
    {
        baseUrl = NormalizeAddress(baseUrl);
        var manifestJson = await GetStringAsync(new Uri(baseUrl + "manifest.json")).ConfigureAwait(false);
        try
        {
            return PluginManifest.Parse(manifestJson);
        }
        catch (PluginManifestException ex)
        {
            throw new PluginInstallerException($"Manifest validation failed: {ex.Message}", ex);
        }
    }

    /// <summary>
    /// Refuses a manifest that needs a newer host than this one. Cheap pre-check before the zip is
    /// downloaded: the user gets a clear "update RoRoRo" message instead of a downstream symptom (the
    /// plugin's gRPC client failing on a method this host does not expose, for instance).
    /// </summary>
    public void EnsureHostCanRun(PluginManifest manifest)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        if (!string.IsNullOrWhiteSpace(manifest.MinHostVersion))
        {
            if (!TryParseHostVersion(manifest.MinHostVersion, out var minVersion))
            {
                throw new PluginInstallerException(
                    $"Plugin manifest minHostVersion '{manifest.MinHostVersion}' is not a valid version.");
            }
            if (_hostVersion < minVersion)
            {
                _log?.LogWarning(
                    "Install refused: {PluginId} v{PluginVersion} requires host {MinHostVersion}, running {HostVersion}.",
                    manifest.Id, manifest.Version, manifest.MinHostVersion, _hostVersion);
                throw new PluginInstallerException(
                    $"This plugin requires RoRoRo {manifest.MinHostVersion} or newer. You're running {_hostVersion}. Update RoRoRo and try again.");
            }
        }
        _log?.LogInformation(
            "Manifest OK: {PluginId} v{PluginVersion} (minHost {MinHostVersion}, host {HostVersion}).",
            manifest.Id, manifest.Version, manifest.MinHostVersion ?? "none", _hostVersion);
    }

    /// <summary>What <see cref="CheckHostVersion"/> found.</summary>
    internal enum HostVersionCheck
    {
        /// <summary>No <c>minHostVersion</c>, or one this host meets.</summary>
        Ok,

        /// <summary><c>minHostVersion</c> is above this host.</summary>
        HostTooOld,

        /// <summary><c>minHostVersion</c> is not a version.</summary>
        Unreadable,
    }

    /// <summary>
    /// The same test as <see cref="EnsureHostCanRun"/>, answered instead of thrown, so a caller can tell
    /// "needs a newer RoRoRo" from "the manifest is wrong". Logs nothing.
    /// </summary>
    internal HostVersionCheck CheckHostVersion(PluginManifest manifest)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        if (string.IsNullOrWhiteSpace(manifest.MinHostVersion))
        {
            return HostVersionCheck.Ok;
        }
        if (!TryParseHostVersion(manifest.MinHostVersion, out var minVersion))
        {
            return HostVersionCheck.Unreadable;
        }
        return _hostVersion < minVersion ? HostVersionCheck.HostTooOld : HostVersionCheck.Ok;
    }

    /// <summary>The folder a plugin with this id installs into (it may not exist).</summary>
    internal string InstallDirFor(string pluginId) => Path.Combine(_pluginsRoot, pluginId);

    public async Task<InstalledPlugin> InstallAsync(string baseUrl, IReadOnlyList<string> requireCapabilities)
    {
        baseUrl = NormalizeAddress(baseUrl);

        // 1. Fetch manifest, parse, sanity-check required capabilities.
        // The address stays out of the log: a pasted address can carry a secret in its query string.
        _log?.LogInformation("Plugin install starting.");
        var manifest = await ReadManifestAsync(baseUrl).ConfigureAwait(false);

        foreach (var required in requireCapabilities)
        {
            if (!manifest.Capabilities.Contains(required))
            {
                throw new PluginInstallerException(
                    $"Plugin manifest does not declare required capability '{required}'.");
            }
        }

        // 1a. Refuse early if the manifest needs a newer host than we are.
        EnsureHostCanRun(manifest);

        return await InstallManifestAsync(baseUrl, manifest).ConfigureAwait(false);
    }

    /// <summary>
    /// Installs a manifest that was already read: downloads and verifies <c>manifest.sha256</c> and
    /// <c>plugin.zip</c>, unpacks into <c>&lt;id&gt;.incoming</c> beside the target (zip-slip and entrypoint
    /// checks), stops what runs out of the plugin's folder, then swaps the new folder in. A failure
    /// before the stop leaves the installed folder untouched and leaves no <c>.incoming</c>. If the
    /// second rename of the swap fails, the first is undone.
    /// </summary>
    public async Task<InstalledPlugin> InstallManifestAsync(string baseUrl, PluginManifest manifest)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        baseUrl = NormalizeAddress(baseUrl);

        // 2. Fetch SHA256, fetch zip, verify.
        var expectedSha = (await GetStringAsync(new Uri(baseUrl + "manifest.sha256")).ConfigureAwait(false))
            .Trim().ToLowerInvariant();
        var zipBytes = await GetByteArrayAsync(new Uri(baseUrl + "plugin.zip")).ConfigureAwait(false);
        var actualSha = Convert.ToHexString(SHA256.HashData(zipBytes)).ToLowerInvariant();
        if (!string.Equals(actualSha, expectedSha, StringComparison.Ordinal))
        {
            _log?.LogError(
                "Install failed: plugin.zip SHA-256 mismatch for {PluginId} (expected {Expected}, got {Actual}).",
                manifest.Id, expectedSha, actualSha);
            throw new PluginInstallerException(
                $"Plugin zip SHA256 mismatch. Expected {expectedSha}, got {actualSha}.");
        }
        _log?.LogInformation(
            "plugin.zip SHA-256 verified for {PluginId} ({Bytes} bytes).", manifest.Id, zipBytes.Length);

        var installDir = Path.Combine(_pluginsRoot, manifest.Id);
        var incomingDir = installDir + IncomingSuffix;
        var previousDir = installDir + PreviousSuffix;

        // 3. Unpack beside the installed folder. Nothing here touches the installed version, so a
        // bad zip costs only the sibling.
        TryDelete(incomingDir);
        Directory.CreateDirectory(incomingDir);
        try
        {
            using var ms = new MemoryStream(zipBytes);
            using var archive = new ZipArchive(ms, ZipArchiveMode.Read);
            var incomingFull = Path.GetFullPath(incomingDir);
            var prefix = incomingFull.EndsWith(Path.DirectorySeparatorChar)
                ? incomingFull
                : incomingFull + Path.DirectorySeparatorChar;
            foreach (var entry in archive.Entries)
            {
                var dest = Path.Combine(incomingDir, entry.FullName);
                var fullDestPath = Path.GetFullPath(dest);
                if (!fullDestPath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    throw new PluginInstallerException("Zip-slip detected — zip contains paths outside install dir.");
                }
                if (string.IsNullOrEmpty(entry.Name))
                {
                    Directory.CreateDirectory(dest);
                    continue;
                }
                Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                entry.ExtractToFile(dest, overwrite: true);
            }

            // 4. If the manifest declares an entrypoint, confirm it actually shipped in the zip.
            // Caught here, not at launch time: better to refuse the install than to leave the
            // user with a broken plugin row that mysteriously won't start.
            if (!string.IsNullOrWhiteSpace(manifest.Entrypoint)
                && !File.Exists(Path.Combine(incomingDir, manifest.Entrypoint)))
            {
                _log?.LogError(
                    "Install failed: declared entrypoint {Entrypoint} missing from unpacked zip for {PluginId}.",
                    manifest.Entrypoint, manifest.Id);
                throw new PluginInstallerException(
                    $"Plugin manifest declares entrypoint '{manifest.Entrypoint}' but that file is not present in the unpacked zip.");
            }
        }
        catch
        {
            TryDelete(incomingDir);
            throw;
        }

        // 5. Stop everything running out of the install dir, then swap. A live plugin process
        // (tracked OR an orphan from a prior RoRoRo session) holds its EXE + DLLs locked, so the
        // rename fails while it runs. The hook finds processes by image path so orphans can't hide.
        // It runs only now, after the new version is unpacked and checked, so a refused update
        // never stops the plugin.
        try
        {
            await _stopRunningPluginAsync(manifest.Id, installDir).ConfigureAwait(false);
            Swap(installDir, incomingDir, previousDir);
        }
        catch
        {
            TryDelete(incomingDir);
            throw;
        }

        _log?.LogInformation(
            "Install complete: {PluginId} v{PluginVersion} -> {InstallDir}.",
            manifest.Id, manifest.Version, installDir);
        return new InstalledPlugin
        {
            Manifest = manifest,
            InstallDir = installDir,
            Consent = new ConsentRecord
            {
                PluginId = manifest.Id,
                GrantedCapabilities = Array.Empty<string>(),
                // autostartDefault=="on" turns ON the initial consent record. Re-installs
                // hit the consent-merge path upstream (PluginsViewModel.InstallAsync) so
                // this only governs first-time installs.
                AutostartEnabled = manifest.AutostartDefault == "on",
                InstallSource = baseUrl,
            },
        };
    }

    /// <summary>
    /// Old folder to <c>.previous</c>, new folder into place, <c>.previous</c> deleted. If the second
    /// rename fails, the old folder is put back before the exception leaves.
    /// </summary>
    private void Swap(string installDir, string incomingDir, string previousDir)
    {
        var hadOld = Directory.Exists(installDir);
        if (hadOld)
        {
            TryDelete(previousDir);
            MoveDirectory(installDir, previousDir);
        }
        try
        {
            MoveDirectory(incomingDir, installDir);
        }
        catch
        {
            if (hadOld)
            {
                // Undo the first rename. If this also fails, the startup sweep restores .previous.
                try { MoveDirectory(previousDir, installDir); } catch { }
            }
            throw;
        }
        if (hadOld)
        {
            TryDelete(previousDir);
        }
    }

    private static void TryDelete(string dir)
    {
        try
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
        catch
        {
            // Best-effort. The startup sweep removes what is left.
        }
    }

    /// <summary>
    /// Parse a manifest's minHostVersion string into a <see cref="Version"/>. Accepts
    /// 4-part numeric (matches the host's own version scheme) plus 2/3-part shorthand.
    /// Tolerates semver-style pre-release tags by splitting on the first <c>-</c> and
    /// parsing the numeric head — `1.4.3-beta` is treated as `1.4.3`.
    /// </summary>
    private static bool TryParseHostVersion(string input, out Version version)
    {
        var head = input;
        var dash = head.IndexOf('-');
        if (dash >= 0) head = head[..dash];
        return Version.TryParse(head, out version!);
    }

    private async Task<string> GetStringAsync(Uri uri)
    {
        try
        {
            using var response = await _http.GetAsync(uri).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                throw new PluginInstallerException($"GET {uri} returned {(int)response.StatusCode}.");
            }
            return await response.Content.ReadAsStringAsync().ConfigureAwait(false);
        }
        catch (TaskCanceledException ex)
        {
            // No token is passed to any of these calls, so a cancellation here is the client's
            // own timeout and nothing else. Issue #136: the raw message names a number and a
            // class name, which told the user nothing they could do.
            throw new PluginInstallerException(TimedOut, ex);
        }
    }

    /// <summary>
    /// The zip, read as a stream rather than buffered by HttpClient. <c>ResponseHeadersRead</c>
    /// returns as soon as the headers land, so a failing URL is known in seconds instead of after
    /// the body, and the bytes are copied under this method's control rather than inside one
    /// opaque call that the request clock has to cover whole (issue #136).
    /// </summary>
    private async Task<byte[]> GetByteArrayAsync(Uri uri)
    {
        try
        {
            using var response = await _http
                .GetAsync(uri, HttpCompletionOption.ResponseHeadersRead)
                .ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                throw new PluginInstallerException($"GET {uri} returned {(int)response.StatusCode}.");
            }

            using var body = await response.Content.ReadAsStreamAsync().ConfigureAwait(false);
            using var buffer = new MemoryStream();
            await body.CopyToAsync(buffer).ConfigureAwait(false);
            return buffer.ToArray();
        }
        catch (TaskCanceledException ex)
        {
            throw new PluginInstallerException(TimedOut, ex);
        }
    }
}

public sealed class PluginInstallerException : Exception
{
    public PluginInstallerException(string message) : base(message) { }
    public PluginInstallerException(string message, Exception inner) : base(message, inner) { }
}
