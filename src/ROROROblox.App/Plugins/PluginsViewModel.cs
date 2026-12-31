using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using ROROROblox.App.Distribution;
using ROROROblox.App.Localization;
using ROROROblox.App.Plugins.Adapters;
using ROROROblox.App.ViewModels;
using ROROROblox.Core.Plugins;

namespace ROROROblox.App.Plugins;

/// <summary>
/// Backs <see cref="PluginsWindow"/>. Owns the observable list of installed plugins and
/// the install / autostart-toggle / revoke / restart commands. Keeps the UI thread off
/// disk + DPAPI by funnelling every mutation through async methods that reload from
/// <see cref="PluginRegistry.ScanAsync"/> when they're done.
///
/// The consent sheet itself is a separate window (commit 2). The VM accepts a callback
/// so the install flow can hand off a manifest and wait for a granted-capabilities list
/// (or null on cancel) without depending on the WPF window class directly — keeps the VM
/// testable and the install flow re-usable from the future "install from clipboard URL"
/// shortcut.
/// </summary>
internal sealed class PluginsViewModel : INotifyPropertyChanged, IDisposable, IPluginInstallSurface
{
    private readonly PluginRegistry _registry;
    private readonly InstalledPluginsLookupAdapter _registryAdapter;
    private readonly ConsentStore _consentStore;
    private readonly PluginInstaller _installer;
    private readonly PluginProcessSupervisor _supervisor;
    private readonly Func<PluginManifest, Task<IReadOnlyList<string>?>> _showConsentSheet;
    private readonly Func<PluginManifest, ConsentPrefill, Task<IReadOnlyList<string>?>>? _showUpdateConsentSheet;
    private readonly Func<PluginManifest, string, Task<IReadOnlyList<string>?>>? _showRequestedConsentSheet;
    private readonly ILogger<PluginsViewModel> _log;
    private readonly IDistributionMode _distributionMode;
    private readonly PluginCatalogClient _catalogClient;
    private readonly Version _hostVersion;
    private readonly PluginUpdateStore? _updateStore;
    private readonly Func<Task>? _checkNow;
    private readonly PluginUpdateCheckMode _updateMode;

    private string _installUrlInput = string.Empty;
    private string? _statusBanner;
    private string? _bannerPluginId; // tracks which plugin the banner refers to (commit 3)
    private bool _isBusy;
    private bool _disposed;

    public PluginsViewModel(
        PluginRegistry registry,
        InstalledPluginsLookupAdapter registryAdapter,
        ConsentStore consentStore,
        PluginInstaller installer,
        PluginProcessSupervisor supervisor,
        Func<PluginManifest, Task<IReadOnlyList<string>?>> showConsentSheet,
        IDistributionMode distributionMode,
        PluginCatalogClient catalogClient,
        Version hostVersion,
        ILogger<PluginsViewModel>? log = null,
        Func<PluginManifest, ConsentPrefill, Task<IReadOnlyList<string>?>>? showUpdateConsentSheet = null,
        PluginUpdateStore? updateStore = null,
        Func<Task>? checkNow = null,
        PluginUpdateCheckMode updateMode = PluginUpdateCheck.Mode,
        Func<PluginManifest, string, Task<IReadOnlyList<string>?>>? showRequestedConsentSheet = null)
    {
        _showUpdateConsentSheet = showUpdateConsentSheet;
        _showRequestedConsentSheet = showRequestedConsentSheet;
        _updateStore = updateStore;
        _checkNow = checkNow;
        _updateMode = updateMode;
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _registryAdapter = registryAdapter ?? throw new ArgumentNullException(nameof(registryAdapter));
        _consentStore = consentStore ?? throw new ArgumentNullException(nameof(consentStore));
        _installer = installer ?? throw new ArgumentNullException(nameof(installer));
        _supervisor = supervisor ?? throw new ArgumentNullException(nameof(supervisor));
        _showConsentSheet = showConsentSheet ?? throw new ArgumentNullException(nameof(showConsentSheet));
        _distributionMode = distributionMode ?? throw new ArgumentNullException(nameof(distributionMode));
        _catalogClient = catalogClient ?? throw new ArgumentNullException(nameof(catalogClient));
        _hostVersion = hostVersion ?? throw new ArgumentNullException(nameof(hostVersion));
        _log = log ?? NullLogger<PluginsViewModel>.Instance;
        UpdatePluginCommand = new RelayCommand(p => UpdatePluginAsync(p as PluginRow), _ => !IsBusy);
        InstallFromCatalogCommand = new RelayCommand(p => InstallFromCatalogAsync(p as AvailablePluginRow), _ => !IsBusy);
        CheckForUpdatesCommand = new RelayCommand(_ => CheckForUpdatesAsync(), _ => !IsBusy);

        InstallFromUrlCommand = new RelayCommand(InstallAsync, () => !IsBusy && !string.IsNullOrWhiteSpace(InstallUrlInput));
        ToggleAutostartCommand = new RelayCommand(p => ToggleAutostartAsync(p as PluginRow));
        RevokeCommand = new RelayCommand(p => RevokeAsync(p as PluginRow));
        RestartCommand = new RelayCommand(_ => RestartFromBannerAsync());
        LaunchPluginCommand = new RelayCommand(p => LaunchPluginAsync(p as PluginRow));

        // Subscribe to supervisor exit events (commit 3 wires the banner update). Detached
        // in Dispose so the window's Closed handler can unhook us cleanly.
        _supervisor.PluginExited += OnPluginExited;

        // The two empty-state flags read both lists, so either list changing can flip them.
        Plugins.CollectionChanged += OnListsChanged;
        Available.CollectionChanged += OnListsChanged;
    }

    public ObservableCollection<PluginRow> Plugins { get; } = new();

    /// <summary>Not-installed catalog plugins. Always empty in a packaged (Store/sideload) build.</summary>
    public ObservableCollection<AvailablePluginRow> Available { get; } = new();

    /// <summary>
    /// The marketplace (catalog fetch, Available section, update badges) is active ONLY when
    /// unpackaged. In a packaged MSIX build this is false and the window stays the paste-URL-only
    /// surface that policy 10.2.2 was certified against. See the design doc §2.
    /// </summary>
    public bool MarketplaceEnabled => !_distributionMode.IsPackaged;

    /// <summary>
    /// The web marketplace: the same catalog as the in-app Available section, on 626labs.dev.
    /// The packaged build links to it instead of fetching the catalog itself. A link the user
    /// clicks opens a page in their browser; nothing is read from a server inside RoRoRo, so the
    /// 10.2.2 line above holds. Installing still goes through Install from URL and the consent sheet.
    /// </summary>
    public const string WebMarketplaceUrl = "https://626labs.dev/rororo-plugins.html";

    /// <summary>The web marketplace link shows only where the in-app marketplace does not.</summary>
    public bool ShowWebMarketplaceLink => !MarketplaceEnabled;

    /// <summary>
    /// "No plugins installed" as a message across the whole list area: nothing installed and no
    /// catalog rows either (every packaged build, and an unpackaged one whose catalog did not load).
    /// Until 2026-12-31 the message showed whenever nothing was installed, and it was a centred
    /// overlay, so on an unpackaged build it drew across the Available rows beneath it.
    /// </summary>
    public bool ShowEmptyListMessage => Plugins.Count == 0 && Available.Count == 0;

    /// <summary>
    /// The same message as a line in the list, above Available: nothing installed, but catalog rows
    /// fill the list area. Never true at the same time as <see cref="ShowEmptyListMessage"/>.
    /// </summary>
    public bool ShowEmptyListLine => Plugins.Count == 0 && Available.Count > 0;

    private void OnListsChanged(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
    {
        Raise(nameof(ShowEmptyListMessage));
        Raise(nameof(ShowEmptyListLine));
    }

    public ICommand UpdatePluginCommand { get; }
    public ICommand InstallFromCatalogCommand { get; }

    /// <summary>
    /// The "Check for updates" button (click-only mode, design section 7): shown only when the update check
    /// is <see cref="PluginUpdateCheckMode.OnRequest"/>. In the shipped mode the scheduler looks on its own
    /// and this button does not exist.
    /// </summary>
    public bool CheckForUpdatesVisible => PluginUpdateCheck.ShowsCheckButton(_updateMode);

    public ICommand CheckForUpdatesCommand { get; }

    /// <summary>Runs one pass over the installed plugins that have an address, then reloads the rows from the store.</summary>
    internal async Task CheckForUpdatesAsync()
    {
        if (!CheckForUpdatesVisible || _checkNow is null)
        {
            return;
        }

        IsBusy = true;
        StatusBanner = null;
        try
        {
            await _checkNow().ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            _log.LogDebug(ex, "The plugin update check on request did not finish.");
        }
        finally
        {
            IsBusy = false;
        }

        try
        {
            await LoadAsync().ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            _log.LogDebug(ex, "The plugin list could not be reloaded after the update check.");
        }
    }

    public string InstallUrlInput
    {
        get => _installUrlInput;
        set { if (_installUrlInput != value) { _installUrlInput = value; Raise(); RelayCommand.RaiseCanExecuteChanged(); } }
    }

    private string? _duplicateWarning;

    public string? StatusBanner
    {
        get => _statusBanner;
        set { if (_statusBanner != value) { _statusBanner = value; Raise(); } }
    }

    /// <summary>
    /// Standing description of a plugins root with duplicate folders, or null when there are none
    /// (F-099). Separate from <see cref="StatusBanner"/> on purpose: that one is the outcome of the
    /// last install or update and is cleared by the next action, whereas this describes what is on
    /// disk right now and must survive until a scan says otherwise.
    /// </summary>
    public string? DuplicateWarning
    {
        get => _duplicateWarning;
        private set { if (_duplicateWarning != value) { _duplicateWarning = value; Raise(); } }
    }

    public bool IsBusy
    {
        get => _isBusy;
        set { if (_isBusy != value) { _isBusy = value; Raise(); RelayCommand.RaiseCanExecuteChanged(); } }
    }

    /// <summary>
    /// True when the banner is referencing a plugin that exited and offers a Restart action.
    /// XAML uses this to swap the banner cosmetic from "info" (cyan strip) to "actionable"
    /// (clickable + magenta accent).
    /// </summary>
    public bool BannerIsRestartable
    {
        get => _bannerPluginId is not null;
    }

    public ICommand InstallFromUrlCommand { get; }
    public ICommand ToggleAutostartCommand { get; }
    public ICommand RevokeCommand { get; }
    public ICommand RestartCommand { get; }

    /// <summary>Per-row Launch — spawns the plugin EXE on demand without an install or
    /// RoRoRo restart. Belt-and-suspenders with install-time autostart for the case where
    /// autostart is intentionally off but the user wants to run the plugin now.</summary>
    public ICommand LaunchPluginCommand { get; }

    public async Task LoadAsync()
    {
        var scanned = await _registry.ScanAsync().ConfigureAwait(true);

        // F-099. ScanAsync returns one entry per FOLDER, so two folders declaring one id used to
        // produce two identical rows here — same name, same version, both offering Launch, Revoke
        // and Restart, with nothing saying which copy the host had actually loaded. Acting on the
        // wrong one operated on a folder the host had already discarded. The host's keep-the-first
        // rule now applies here too, from the same code, and the copies it drops are named in a
        // banner instead of only in a log file nobody opens.
        var (installed, duplicates) = PluginDuplicates.Resolve(scanned);
        DuplicateWarning = duplicates.Count > 0 ? PluginDuplicates.Describe(duplicates) : null;

        var running = _supervisor.RunningPids;

        // Fetch the catalog ONLY when unpackaged — the packaged build must never read a curated list
        // from a server (policy 10.2.2). MarketplacePlan then joins installed + catalog + host version.
        IReadOnlyList<PluginCatalogEntry> catalog = [];
        if (MarketplaceEnabled)
        {
            using var catalogTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(8));
            catalog = await _catalogClient.FetchAsync(catalogTimeout.Token).ConfigureAwait(true);
        }
        var view = MarketplacePlan.Build(installed, catalog, _hostVersion);

        // What the daily check learned (plugin-updates.json), on every build: the update state no longer waits
        // on the marketplace, so a Store install sees it too.
        IReadOnlyDictionary<string, PluginUpdateRow> checks = new Dictionary<string, PluginUpdateRow>();
        if (_updateStore is not null)
        {
            try { checks = await _updateStore.ReadAsync().ConfigureAwait(true); }
            catch (Exception ex) { _log.LogDebug(ex, "The stored plugin update checks could not be read."); }
        }

        Plugins.Clear();
        foreach (var iv in view.Installed)
        {
            var id = iv.Plugin.Manifest.Id;
            var row = new PluginRow(iv.Plugin, isRunning: running.ContainsKey(id));
            var hasAddress = !string.IsNullOrWhiteSpace(iv.Plugin.Consent.InstallSource);
            checks.TryGetValue(id, out var check);
            var installedVersion = iv.Plugin.Manifest.Version;

            if (hasAddress && check is { Outcome: PluginUpdateStore.Newer, SeenVersion: { Length: > 0 } seen }
                && IsNewer(seen, installedVersion))
            {
                // The Update button reads the address from the consent record, not from this call.
                row.SetUpdateAvailable(Loc.Format("Plugin_UpdateAvailable", installedVersion, seen), null);
            }
            else if (iv.Update is PluginUpdateState.UpdateAvailable upd)
            {
                row.SetUpdateAvailable(Loc.Format("Plugin_UpdateAvailable", upd.FromVersion, upd.ToVersion), iv.UpdateInstallUrl);
            }
            else if (hasAddress && check is { Outcome: PluginUpdateStore.NeedsNewerRororo, SeenVersion: { Length: > 0 } needSeen, MinHostVersion: { Length: > 0 } needHost }
                && IsNewer(needSeen, installedVersion))
            {
                row.SetNotice(Loc.Format("Plugin_NeedsNewerRororo", needSeen, needHost));
            }
            else if (!hasAddress)
            {
                row.SetNotice(Loc.Get("Plugin_NoUpdateAddress"));
            }
            Plugins.Add(row);
        }

        Available.Clear();
        foreach (var av in view.Available)
        {
            Available.Add(new AvailablePluginRow(av));
        }
    }

    internal async Task InstallAsync()
    {
        if (string.IsNullOrWhiteSpace(InstallUrlInput)) return;
        IsBusy = true;
        StatusBanner = null;
        InstalledPlugin? installed = null;
        try
        {
            // Asks first, downloads second (1.46): the order the update path and a plugin's install request
            // already use. Until 1.46 this downloaded and unpacked the whole plugin.zip (63 MB for a
            // self-contained plugin, seen 2026-12-15) before the sheet, and a cancel then deleted the folder.
            // 1. The manifest only, then the host version, so "needs a newer RoRoRo" comes before the sheet.
            var address = InstallUrlInput.Trim();

            // A link with a ? or # part is refused before anything is fetched (1.46; owner's ruling 2026-12-14).
            // The installer adds manifest.json and plugin.zip to the end of the link, so ?token=x became
            // ?token=x/manifest.json and a # part was never sent at all. The address stays out of the log.
            if (HasQueryOrFragment(address))
            {
                _log.LogInformation("Plugin install refused: the pasted link has a query string or a fragment; nothing fetched.");
                StatusBanner = Loc.Get("Plugin_InstallAddressHasQuery");
                return;
            }

            _log.LogInformation("Plugin install starting.");
            var manifest = await _installer.ReadManifestAsync(address).ConfigureAwait(true);
            _installer.EnsureHostCanRun(manifest);

            // 2. The sheet. Null is a cancel: nothing past the manifest was fetched, nothing is on disk.
            var granted = await _showConsentSheet(manifest).ConfigureAwait(true);
            if (granted is null)
            {
                _log.LogInformation(
                    "Plugin consent: sheet cancelled for {PluginId} v{Version} during install — nothing downloaded.",
                    manifest.Id, manifest.Version);
                StatusBanner = Loc.Get("Plugin_InstallCancelled");
                return;
            }

            // 3. Only after the click: manifest.sha256, plugin.zip, verify, unpack, swap.
            installed = await _installer.InstallManifestAsync(address, manifest).ConfigureAwait(true);

            await CompleteInstallAsync(installed, granted).ConfigureAwait(true);

            InstallUrlInput = string.Empty;
        }
        catch (Exception ex)
        {
            // Best-effort cleanup: if we got past unpack but exploded after, the dir is on disk
            // and nothing in the consent store points to it — clean it so re-install works.
            if (installed is not null)
            {
                TryDeleteInstallDir(installed.InstallDir);
            }
            // Log the exception type + a URL-REDACTED message. The installer builds some
            // messages by interpolating the pasted URL ("GET {uri} returned {status}"), and a
            // signed/SAS URL carries a secret in its query string — so scrub http(s) URLs before
            // logging. That keeps the actual diagnostic reason (SHA256 mismatch, minHostVersion,
            // HTTP status, extraction / access-denied, missing entrypoint) in the support log
            // while the secret stays out. Previously only the type was logged, which named the
            // failure class but never the cause — a failed install was effectively undiagnosable
            // from the log, which is exactly the hole a real user fell into.
            var safeReason = SafeMessage(ex);
            _log.LogWarning("Plugin install failed: {ExceptionType}: {Reason}; install dir rolled back if present.",
                ex.GetType().Name, safeReason);
            StatusBanner = Loc.Format("Plugin_InstallFailed", safeReason);
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>
    /// The steps after a person has granted a fresh install: write the consent record (with the address the
    /// install used), clear any stored update check, refresh, and start the plugin. Shared by the pasted-link
    /// install and the install a plugin asked for.
    /// </summary>
    private async Task CompleteInstallAsync(InstalledPlugin installed, IReadOnlyList<string> granted)
    {
        _log.LogInformation(
            "Plugin consent: granted {GrantedCount}/{DeclaredCount} capabilities to {PluginId} v{Version} at install: [{Granted}].",
            granted.Count, installed.Manifest.Capabilities.Count, installed.Manifest.Id,
            installed.Manifest.Version, string.Join(", ", granted));
        await _consentStore.GrantAsync(installed.Manifest.Id, granted, installed.Consent.InstallSource).ConfigureAwait(true);
        await ClearUpdateRowAsync(installed.Manifest.Id).ConfigureAwait(true);
        _registryAdapter.Refresh();
        await LoadAsync().ConfigureAwait(true);

        // Start the plugin process now — no RoRoRo restart needed. The per-row
        // Autostart toggle only governs whether it ALSO launches on future RoRoRo
        // starts. A start failure here is non-fatal: the plugin is installed, and
        // the user can still toggle autostart and restart RoRoRo. InstalledPlugin
        // .ExecutablePath is a computed property (InstallDir + id + ".exe"), so the
        // installer's return value is sufficient — no rescan needed.
        try
        {
            // LoadAsync above already rebuilt Plugins; StartRow marks the matching row running
            // so the Launch button disables immediately, and reports whether it still is.
            var newRow = Plugins.FirstOrDefault(p => p.Plugin.Manifest.Id == installed.Manifest.Id);
            if (StartRow(newRow, installed, PluginLaunchReason.Install))
            {
                StatusBanner = Loc.Format("Plugin_InstalledRunning", installed.Manifest.Name);
            }
        }
        catch (Exception startEx)
        {
            _log.LogWarning(startEx, "Plugin {PluginId} installed but post-install start failed.", installed.Manifest.Id);
            StatusBanner = Loc.Format("Plugin_InstalledStartFailed", installed.Manifest.Name, SafeMessage(startEx));
        }
    }

    /// <summary>
    /// The install a plugin asked for (<c>RequestInstall</c>, design section 13): the pasted-link install with
    /// four differences. An installed id answers <c>already-installed</c> and nothing changes (an update goes
    /// through <see cref="UpdatePluginAsync"/>); a manifest that needs a newer RoRoRo answers
    /// <c>needs-newer-rororo</c> before the zip is downloaded; the consent sheet names the asking plugin,
    /// every capability on it arrives unticked, and it shows before anything past the manifest is fetched
    /// (the update path's order, the owner's ruling 2026-12-14), so a decline leaves nothing on disk. The address becomes the plugin's <c>InstallSource</c>,
    /// and it is in no log line and no answer: the answer's detail is a constant.
    /// </summary>
    public async Task<PluginInstallResult> InstallRequestedAsync(string requestedBy, string url)
    {
        if (_showRequestedConsentSheet is null)
        {
            // Without the sheet there is no install: this path never installs on its own say-so.
            return PluginInstallResult.Failed(PluginInstallDetails.NotWired);
        }
        if (IsBusy)
        {
            return PluginInstallResult.Failed(PluginInstallDetails.WindowBusy);
        }

        string address;
        try
        {
            address = PluginInstaller.NormalizeAddress((url ?? string.Empty).Trim());
        }
        catch (PluginInstallerException)
        {
            return PluginInstallResult.Failed(PluginInstallDetails.NotHttps);
        }

        IsBusy = true;
        StatusBanner = null;
        InstalledPlugin? installed = null;
        try
        {
            // 1. The manifest only. Nothing is downloaded beyond it until the id and the host version are checked.
            PluginManifest manifest;
            try
            {
                manifest = await _installer.ReadManifestAsync(address).ConfigureAwait(true);
            }
            catch (Exception ex)
            {
                var reason = RequestSafeReason(ex);
                _log.LogWarning("Plugin install request: the manifest could not be read: {ExceptionType}: {Reason}.",
                    ex.GetType().Name, reason);
                StatusBanner = Loc.Format("Plugin_InstallFailed", reason);
                return PluginInstallResult.Failed(PluginInstallDetails.ManifestUnreadable);
            }

            // 2. An installed id is never installed again by this route. Checked on disk as well as in the
            // registry: a folder the registry cannot read is still a folder this install would swap over.
            var installDir = _installer.InstallDirFor(manifest.Id);
            var known = (await _registry.ScanAsync().ConfigureAwait(true)).Any(p => p.Manifest.Id == manifest.Id);
            if (known || Directory.Exists(installDir) || Plugins.Any(p => p.Plugin.Manifest.Id == manifest.Id))
            {
                _log.LogInformation("Plugin install request: {PluginId} is already installed; nothing changed.", manifest.Id);
                return new PluginInstallResult(PluginInstallOutcomes.AlreadyInstalled, PluginInstallDetails.AlreadyInstalled);
            }

            // 3. A manifest that needs a newer RoRoRo is refused before the zip is fetched.
            switch (_installer.CheckHostVersion(manifest))
            {
                case PluginInstaller.HostVersionCheck.HostTooOld:
                    _log.LogInformation("Plugin install request: {PluginId} v{Version} needs a newer RoRoRo ({MinHost}).",
                        manifest.Id, manifest.Version, manifest.MinHostVersion);
                    StatusBanner = Loc.Format("Plugin_InstallFailed",
                        $"This plugin requires RoRoRo {manifest.MinHostVersion} or newer.");
                    return new PluginInstallResult(PluginInstallOutcomes.NeedsNewerRoRoRo, PluginInstallDetails.NeedsNewerRoRoRo);
                case PluginInstaller.HostVersionCheck.Unreadable:
                    return PluginInstallResult.Failed(PluginInstallDetails.ManifestInvalid);
            }

            // 4. The sheet, before any download (the owner's ruling, 2026-12-14: the update path's order).
            // It names the asker and ticks nothing. Null is a decline: nothing past the manifest was fetched,
            // and nothing is on disk.
            var granted = await _showRequestedConsentSheet(manifest, requestedBy).ConfigureAwait(true);
            if (granted is null)
            {
                _log.LogInformation(
                    "Plugin consent: sheet declined for {PluginId} v{Version} (asked for by {RequestedBy}) — nothing downloaded.",
                    manifest.Id, manifest.Version, requestedBy);
                StatusBanner = Loc.Get("Plugin_InstallCancelled");
                return new PluginInstallResult(PluginInstallOutcomes.Declined, string.Empty);
            }

            // 5. Only after the click: download, SHA-256, unpack, the same steps a pasted link takes.
            installed = await _installer.InstallManifestAsync(address, manifest).ConfigureAwait(true);

            await CompleteInstallAsync(installed, granted).ConfigureAwait(true);
            return PluginInstallResult.Installed();
        }
        catch (Exception ex)
        {
            if (installed is not null)
            {
                TryDeleteInstallDir(installed.InstallDir);
            }
            var safeReason = RequestSafeReason(ex);
            _log.LogWarning("Plugin install request failed: {ExceptionType}: {Reason}; install dir rolled back if present.",
                ex.GetType().Name, safeReason);
            StatusBanner = Loc.Format("Plugin_InstallFailed", safeReason);
            return PluginInstallResult.Failed(PluginInstallDetails.InstallFailed);
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>
    /// What a failed requested install may say in a log line or a banner. The installer's own messages are
    /// written for the user and scrubbed of addresses; any other exception (an HTTP failure names the host,
    /// which is part of the address) shows its type only.
    /// </summary>
    private static string RequestSafeReason(Exception ex)
        => ex is PluginInstallerException ? SafeMessage(ex) : ex.GetType().Name;

    Task<PluginInstallResult> IPluginInstallSurface.InstallRequestedAsync(string requestedBy, string url)
        => InstallRequestedAsync(requestedBy, url);

    /// <summary>
    /// An update asks first and replaces second (design section 5). The new version's consent sheet
    /// shows before anything is downloaded or touched; Cancel ends there with the installed version
    /// untouched and still running. Any failure before the swap leaves the installed folder as it was.
    /// </summary>
    internal async Task UpdatePluginAsync(PluginRow? row)
    {
        if (row is null) return;
        var pluginId = row.Plugin.Manifest.Id;
        var record = (await _consentStore.ListAsync().ConfigureAwait(true))
            .FirstOrDefault(r => r.PluginId == pluginId);
        // The address the install used. A plugin installed before the address was kept has none; the
        // catalog's address (the row the user clicked) stands in until the next update stores it.
        var address = record?.InstallSource ?? row.UpdateInstallUrl;
        if (string.IsNullOrWhiteSpace(address)) return;

        var wasRunning = _supervisor.RunningPids.ContainsKey(pluginId);
        IsBusy = true;
        StatusBanner = null;
        try
        {
            // 1. Read the manifest at the stored address. Nothing else is fetched yet.
            address = PluginInstaller.NormalizeAddress(address);
            var manifest = await _installer.ReadManifestAsync(address).ConfigureAwait(true);
            if (!string.Equals(manifest.Id, pluginId, StringComparison.Ordinal))
            {
                throw new PluginInstallerException(
                    "The address now names a different plugin, so nothing was changed.");
            }
            _installer.EnsureHostCanRun(manifest);
            if (!IsNewer(manifest.Version, row.Plugin.Manifest.Version))
            {
                _log.LogInformation(
                    "Plugin update: {PluginId} v{Installed} is current; the address offers v{Offered}.",
                    pluginId, row.Plugin.Manifest.Version, manifest.Version);
                StatusBanner = Loc.Format("Plugin_UpToDate", row.Name);
                return;
            }

            // 2. Consent for the new manifest, before any download. What the installed version was
            // granted arrives ticked; what the new version adds arrives unticked and marked.
            var prefill = new ConsentPrefill(
                row.Plugin.Manifest.Capabilities.ToHashSet(StringComparer.Ordinal),
                (record?.GrantedCapabilities ?? row.Plugin.Consent.GrantedCapabilities).ToHashSet(StringComparer.Ordinal));
            var granted = _showUpdateConsentSheet is not null
                ? await _showUpdateConsentSheet(manifest, prefill).ConfigureAwait(true)
                : await _showConsentSheet(manifest).ConfigureAwait(true);
            if (granted is null)
            {
                _log.LogInformation(
                    "Plugin consent: sheet cancelled for {PluginId} v{Version} during update; installed v{Installed} untouched.",
                    pluginId, manifest.Version, row.Plugin.Manifest.Version);
                StatusBanner = Loc.Format("Plugin_UpdateCancelled", row.Name);
                return;
            }

            // 3-5. Download and verify, unpack beside, stop and swap.
            var updated = await _installer.InstallManifestAsync(address, manifest).ConfigureAwait(true);

            // 6. Consent holds the grant from step 2, and the address is kept.
            _log.LogInformation(
                "Plugin consent: granted {GrantedCount}/{DeclaredCount} capabilities to {PluginId} v{Version} at update: [{Granted}].",
                granted.Count, updated.Manifest.Capabilities.Count, pluginId, updated.Manifest.Version,
                string.Join(", ", granted));
            await _consentStore.GrantAsync(pluginId, granted, updated.Consent.InstallSource).ConfigureAwait(true);
            await ClearUpdateRowAsync(pluginId).ConfigureAwait(true);
            _log.LogInformation("Plugin {PluginId} updated to v{Version}.", pluginId, updated.Manifest.Version);
            _registryAdapter.Refresh();
            await LoadAsync().ConfigureAwait(true);

            // 7. Start it again, only if it was running before.
            var stillUp = true;
            if (wasRunning)
            {
                var newRow = Plugins.FirstOrDefault(p => p.Plugin.Manifest.Id == pluginId);
                stillUp = StartRow(newRow, updated, PluginLaunchReason.Update);
            }
            if (stillUp)
            {
                StatusBanner = Loc.Format("Plugin_Updated", updated.Manifest.Name, updated.Manifest.Version);
            }
        }
        catch (Exception ex)
        {
            // The installed version is still in place (a failed swap puts it back). If the stop hook
            // ended it before the failure, start it again.
            try
            {
                if (wasRunning && !_supervisor.RunningPids.ContainsKey(pluginId))
                {
                    var oldRow = Plugins.FirstOrDefault(p => p.Plugin.Manifest.Id == pluginId) ?? row;
                    StartRow(oldRow, oldRow.Plugin, PluginLaunchReason.Restart);
                }
            }
            catch (Exception restartEx)
            {
                _log.LogWarning(restartEx, "Plugin {PluginId} could not be started again after a failed update.", pluginId);
            }
            var safeReason = SafeMessage(ex);
            _log.LogWarning("Plugin update failed: {ExceptionType}: {Reason}; installed version kept.",
                ex.GetType().Name, safeReason);
            StatusBanner = Loc.Format("Plugin_UpdateFailed", safeReason);
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>
    /// An exception's message with every http(s) address replaced by <c>&lt;url&gt;</c>. The installer builds some
    /// messages from the pasted or stored address, which can carry a secret in its query string; a banner shows
    /// what the log line shows, and the log line has always been scrubbed this way.
    /// </summary>
    internal static string SafeMessage(Exception ex) =>
        System.Text.RegularExpressions.Regex.Replace(ex.Message, @"https?://\S+", "<url>");

    /// <summary>Drops the plugin's stored check after an install, update or remove. Never fails the action.</summary>
    private async Task ClearUpdateRowAsync(string pluginId)
    {
        if (_updateStore is null) return;
        try
        {
            await _updateStore.RemoveRowAsync(pluginId).ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            _log.LogDebug(ex, "The stored update check for {PluginId} could not be cleared.", pluginId);
        }
    }

    // An unparseable version is never newer (PluginVersion), so a garbled address cannot offer an update.
    private static bool IsNewer(string offered, string installed) => PluginVersion.IsNewer(offered, installed);

    private async Task InstallFromCatalogAsync(AvailablePluginRow? row)
    {
        if (row is null) return;
        // Reuse the exact URL-install path (consent sheet included) — the catalog just pre-fills the URL.
        InstallUrlInput = row.InstallUrl;
        await InstallAsync().ConfigureAwait(true);
    }

    internal async Task ToggleAutostartAsync(PluginRow? row)
    {
        if (row is null) return;
        try
        {
            var nextEnabled = !row.AutostartEnabled;
            await _consentStore.SetAutostartAsync(row.Plugin.Manifest.Id, nextEnabled).ConfigureAwait(true);
            _registryAdapter.Refresh();
            await LoadAsync().ConfigureAwait(true);
            _log.LogInformation("Plugin {PluginId}: autostart {State}.", row.Plugin.Manifest.Id, nextEnabled ? "enabled" : "disabled");
            StatusBanner = nextEnabled
                ? Loc.Format("Plugin_AutostartEnabled", row.Name)
                : Loc.Format("Plugin_AutostartDisabled", row.Name);
        }
        catch (Exception ex)
        {
            StatusBanner = Loc.Format("Plugin_AutostartToggleFailed", SafeMessage(ex));
        }
    }

    internal async Task LaunchPluginAsync(PluginRow? row)
    {
        if (row is null) return;
        if (row.IsRunning) return;                    // belt-and-suspenders — XAML disables the
                                                      // button on IsRunning, but a stale binding
                                                      // shouldn't ever hand us a double-launch.
        try
        {
            // A plugin with no consent record never met the consent sheet — the sheet
            // otherwise only runs inside the install-from-URL flow, so a dev-dropped
            // plugin (files copied into the plugins root by hand) would launch with
            // zero grants and every gated call would bounce. Show the sheet here on
            // first Launch instead. An EXISTING record — even one with zero grants —
            // is a deliberate user decision and never re-prompts.
            var pluginId = row.Plugin.Manifest.Id;
            var hasRecord = (await _consentStore.ListAsync().ConfigureAwait(true))
                .Any(r => r.PluginId == pluginId);
            if (!hasRecord)
            {
                var granted = await _showConsentSheet(row.Plugin.Manifest).ConfigureAwait(true);
                if (granted is null)
                {
                    _log.LogInformation(
                        "Plugin consent: sheet cancelled for {PluginId} on first Launch — not started, nothing persisted.",
                        pluginId);
                    StatusBanner = Loc.Format("Plugin_NotStartedConsentCancelled", row.Name);
                    return;
                }
                _log.LogInformation(
                    "Plugin consent: granted {GrantedCount}/{DeclaredCount} capabilities to {PluginId} on first Launch: [{Granted}].",
                    granted.Count, row.Plugin.Manifest.Capabilities.Count, pluginId, string.Join(", ", granted));
                await _consentStore.GrantAsync(pluginId, granted).ConfigureAwait(true);
                _registryAdapter.Refresh();
                await LoadAsync().ConfigureAwait(true);
                // LoadAsync rebuilt Plugins — re-find the row so IsRunning lands on the
                // instance the XAML list is actually bound to now.
                row = Plugins.FirstOrDefault(p => p.Plugin.Manifest.Id == pluginId) ?? row;
            }

            StatusBanner = Loc.Format("Plugin_Launching", row.Name);
            if (StartRow(row, row.Plugin, PluginLaunchReason.Manual))
            {
                StatusBanner = Loc.Format("Plugin_Running", row.Name);
            }
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Plugin {PluginId} launch-from-row failed.", row.Plugin.Manifest.Id);
            StatusBanner = Loc.Format("Plugin_LaunchFailed", SafeMessage(ex));
        }
    }

    internal async Task RevokeAsync(PluginRow? row)
    {
        if (row is null) return;
        try
        {
            // Stop the plugin FIRST so its DLL handles release before we delete the install
            // dir — a running plugin holds its own EXE + dependent DLLs open, and without this
            // TryDeleteInstallDir silently fails, leaving the plugin "removed" but still on
            // disk + in memory. StopByInstallDirAsync also catches orphans (a process that
            // outlived the RoRoRo session that started it) — plain Stop only kills what this
            // session's PID map tracks, so an orphan would slip through.
            await _supervisor.StopByInstallDirAsync(row.Plugin.Manifest.Id, row.Plugin.InstallDir)
                .ConfigureAwait(true);

            await _consentStore.RevokeAsync(row.Plugin.Manifest.Id).ConfigureAwait(true);
            await ClearUpdateRowAsync(row.Plugin.Manifest.Id).ConfigureAwait(true);
            TryDeleteInstallDir(row.Plugin.InstallDir);
            _registryAdapter.Refresh();
            await LoadAsync().ConfigureAwait(true);
            _log.LogInformation("Plugin consent: revoked + removed {PluginId} (consent record deleted, install dir cleaned).", row.Plugin.Manifest.Id);
            StatusBanner = Loc.Format("Plugin_Removed", row.Name);
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Plugin {PluginId} remove failed.", row.Plugin.Manifest.Id);
            StatusBanner = Loc.Format("Plugin_RemoveFailed", SafeMessage(ex));
        }
    }


    private Task RestartFromBannerAsync()
    {
        if (_bannerPluginId is null) return Task.CompletedTask;
        var match = Plugins.FirstOrDefault(p => p.Plugin.Manifest.Id == _bannerPluginId);
        if (match is null)
        {
            // The plugin was uninstalled between exit + click; clear banner gracefully.
            StatusBanner = null;
            _bannerPluginId = null;
            Raise(nameof(BannerIsRestartable));
            return Task.CompletedTask;
        }
        try
        {
            // Clear the banner's claim BEFORE restarting: a plugin that dies at once reports its exit
            // inside Restart, and clearing afterwards would wipe the banner that exit just set.
            _bannerPluginId = null;
            Raise(nameof(BannerIsRestartable));
            var stillUp = StartRow(match, match.Plugin, PluginLaunchReason.Restart, restart: true);
            _log.LogInformation("Plugin {PluginId}: restarted from exit banner.", match.Plugin.Manifest.Id);
            if (stillUp)
            {
                StatusBanner = Loc.Format("Plugin_Restarted", match.Name);
            }
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Plugin {PluginId} restart-from-banner failed.", _bannerPluginId);
            StatusBanner = Loc.Format("Plugin_RestartFailed", SafeMessage(ex));
        }
        return Task.CompletedTask;
    }

    /// <summary>
    /// Start (or restart) a plugin with the row marked running FIRST, and report whether it still is
    /// once the call returns. Since #242 a plugin that dies before its start completes reports its
    /// exit inside the supervisor call, on this thread. Marking the row afterwards turned that dead
    /// plugin back into a running one, and the caller's success banner painted over the exit banner.
    /// </summary>
    private bool StartRow(PluginRow? row, InstalledPlugin plugin, PluginLaunchReason reason, bool restart = false)
    {
        if (row is not null)
        {
            row.IsRunning = true;
            row.HealthLine = string.Empty;
        }
        if (restart) _supervisor.Restart(plugin, reason);
        else _supervisor.Start(plugin, reason);
        return row?.IsRunning ?? true;
    }

    /// <summary>
    /// Where exit updates are marshalled. Test seam only: under the full suite other tests construct a
    /// real App, so <c>Application.Current</c> can belong to another STA thread and an update queued
    /// there never runs (the same trap <c>MainViewModelLaunchInvokerAdapter</c> documents). Tests set
    /// it to return null, which runs the update inline, as it does on the UI thread in production.
    /// </summary>
    internal Func<System.Windows.Threading.Dispatcher?> DispatcherSource { get; set; } = () => Application.Current?.Dispatcher;

    /// <summary>Exits inside the startup window, per plugin, for the "keeps failing" rule.</summary>
    private readonly Dictionary<string, List<DateTime>> _startupFailures = new(StringComparer.Ordinal);

    /// <summary>
    /// This many startup failures inside <see cref="StartupFailureWindow"/> and the banner stops
    /// offering Restart. The field log had the Restart button pressed 13 times in two seconds, each
    /// relaunch dying at once; a button that cannot help should not be the only thing on offer.
    /// </summary>
    internal const int StartupFailureLimit = 3;
    internal static readonly TimeSpan StartupFailureWindow = TimeSpan.FromMinutes(1);

    private void OnPluginExited(string pluginId, PluginProcessExit exit)
    {
        // Supervisor fires from a Process.Exited handler, which lands on a worker thread.
        // Marshal to the WPF dispatcher before mutating observable state — otherwise INPC
        // raises on a non-UI thread and the binding system throws.
        var dispatcher = DispatcherSource();
        Action update = () =>
        {
            var match = Plugins.FirstOrDefault(p => p.Plugin.Manifest.Id == pluginId);
            var displayName = match?.Name ?? pluginId;
            var kind = exit.Kind;
            // Flip the row's IsRunning so the Launch button comes back enabled. Safe when
            // match is null (uninstalled mid-exit) — null-skip the row state mutation.
            if (match is not null)
            {
                match.IsRunning = false;
                match.HealthLine = HealthLineFor(exit);
            }

            var failuresInWindow = 0;
            if (kind is PluginExitKind.CouldNotStart or PluginExitKind.CrashedWhileStarting)
            {
                var now = DateTime.UtcNow;
                if (!_startupFailures.TryGetValue(pluginId, out var times))
                {
                    _startupFailures[pluginId] = times = new List<DateTime>();
                }
                times.RemoveAll(t => now - t > StartupFailureWindow);
                times.Add(now);
                failuresInWindow = times.Count;
            }

            if (kind == PluginExitKind.CouldNotStart)
            {
                _bannerPluginId = null;
                StatusBanner = Loc.Format("Plugin_CouldNotStartBanner", displayName);
            }
            else if (failuresInWindow >= StartupFailureLimit)
            {
                _bannerPluginId = null;
                StatusBanner = Loc.Format("Plugin_KeepsFailingBanner", displayName);
            }
            else if (kind == PluginExitKind.ClosedAtStartup)
            {
                // Exit 0 right after starting is a second copy handing off, not a crash. It is not
                // counted, and Restart would repeat the same exit, so the banner offers none.
                _bannerPluginId = null;
                StatusBanner = Loc.Format("Plugin_ClosedAtStartupBanner", displayName);
            }
            else
            {
                _bannerPluginId = pluginId;
                StatusBanner = Loc.Format("Plugin_StoppedClickRestart", displayName);
            }
            Raise(nameof(BannerIsRestartable));
        };
        if (dispatcher is null || dispatcher.CheckAccess())
        {
            update();
        }
        else
        {
            dispatcher.BeginInvoke(DispatcherPriority.Normal, update);
        }
    }

    /// <summary>The row's one-line account of its last exit, in the words a user can act on.</summary>
    internal static string HealthLineFor(PluginProcessExit exit) => exit.Kind switch
    {
        PluginExitKind.CouldNotStart => Loc.Format("Plugin_Health_CouldNotStart", exit.CodeHex),
        PluginExitKind.CrashedWhileStarting => Loc.Format("Plugin_Health_CrashedWhileStarting", exit.CodeHex),
        PluginExitKind.ClosedAtStartup => Loc.Get("Plugin_Health_ClosedAtStartup"),
        PluginExitKind.Crashed => Loc.Format("Plugin_Health_Crashed", exit.CodeHex),
        _ => Loc.Get("Plugin_Health_Stopped"),
    };

    /// <summary>
    /// True when a pasted install link carries a query string or a fragment. Checked on the text, so it
    /// holds for a link that does not parse too (that one fails the https check next).
    /// </summary>
    internal static bool HasQueryOrFragment(string address) => address.IndexOfAny(['?', '#']) >= 0;

    private static void TryDeleteInstallDir(string dir)
    {
        try
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
        catch
        {
            // Best-effort. A locked file (plugin process still running) leaves the dir until
            // next reboot — Windows reuse handles it.
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _supervisor.PluginExited -= OnPluginExited;
        Plugins.CollectionChanged -= OnListsChanged;
        Available.CollectionChanged -= OnListsChanged;
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    private void Raise([CallerMemberName] string? n = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));
}

/// <summary>
/// Per-row VM. Wraps <see cref="InstalledPlugin"/> so XAML can bind to friendly property
/// names. Most mutations route through the parent VM's commands; the parent rebuilds the
/// observable list after each mutation, so most fields don't need INPC. <see cref="IsRunning"/>
/// is the exception — it flips on every Start / process-exit pair WITHOUT a list rebuild,
/// so the row implements INPC to drive the Launch button's IsEnabled binding live.
/// </summary>
internal sealed class PluginRow : INotifyPropertyChanged
{
    private bool _isRunning;

    public PluginRow(InstalledPlugin p, bool isRunning = false)
    {
        Plugin = p ?? throw new ArgumentNullException(nameof(p));
        _isRunning = isRunning;
    }

    public InstalledPlugin Plugin { get; }

    public string Name => Plugin.Manifest.Name;
    public string Version => Plugin.Manifest.Version;
    public string Publisher => Plugin.Manifest.Publisher;
    public string Description => Plugin.Manifest.Description;
    public int CapabilityCount => Plugin.Manifest.Capabilities.Count;
    public bool AutostartEnabled => Plugin.Consent.AutostartEnabled;

    /// <summary>True when the supervisor reports an active process for this plugin id.
    /// Bound by XAML to invert into the Launch button's IsEnabled.</summary>
    public bool IsRunning
    {
        get => _isRunning;
        internal set
        {
            if (_isRunning == value) return;
            _isRunning = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsRunning)));
        }
    }

    private string _healthLine = string.Empty;
    /// <summary>
    /// Why the plugin last stopped, or empty (#242). Set from the exit's code and uptime, cleared when
    /// the plugin is started again. The only place a plugin that never reached its own code can say
    /// anything, since it leaves no log of its own.
    /// </summary>
    public string HealthLine
    {
        get => _healthLine;
        internal set
        {
            if (_healthLine == value) return;
            _healthLine = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(HealthLine)));
        }
    }

    /// <summary>"3 capabilities" / "1 capability" — the row chip label.</summary>
    public string CapabilitySummary => Loc.Plural("Plugin_CapabilityChip", CapabilityCount);

    private bool _updateAvailable;
    /// <summary>True when the catalog lists a newer version than the installed one. Drives the
    /// update badge + Update button in the window.</summary>
    public bool UpdateAvailable
    {
        get => _updateAvailable;
        private set { if (_updateAvailable != value) { _updateAvailable = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(UpdateAvailable))); } }
    }

    /// <summary>"Update available (0.1.0 → 0.2.0)" — the badge text. Empty when up to date.</summary>
    public string UpdateLabel { get; private set; } = string.Empty;

    /// <summary>The catalog installUrl to update from. Null when no update is available.</summary>
    public string? UpdateInstallUrl { get; private set; }

    /// <summary>
    /// A line under the row that says why there is no Update button: no stored address, or a newer version that
    /// needs a newer RoRoRo. Empty otherwise.
    /// </summary>
    public string NoticeLine { get; private set; } = string.Empty;

    internal void SetNotice(string line) => NoticeLine = line;

    internal void SetUpdateAvailable(string label, string? installUrl)
    {
        UpdateLabel = label;
        UpdateInstallUrl = installUrl;
        UpdateAvailable = true;
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}

/// <summary>
/// A catalog plugin the user does NOT have installed — the Available section's row. Wraps
/// <see cref="AvailablePluginView"/> so XAML binds friendly names.
/// </summary>
internal sealed class AvailablePluginRow
{
    private readonly AvailablePluginView _view;

    public AvailablePluginRow(AvailablePluginView view) => _view = view ?? throw new ArgumentNullException(nameof(view));

    public string Id => _view.Entry.Id;
    public string Name => _view.Entry.Name;
    public string Publisher => _view.Entry.Publisher;
    public string Description => _view.Entry.Description;
    public string Version => _view.Entry.LatestVersion;
    public string InstallUrl => _view.Entry.InstallUrl;
    public bool Installable => _view.Installable;

    /// <summary>"Install" when installable, else the reason it isn't.</summary>
    public string ActionLabel => Installable ? Loc.Get("Plugin_Install") : Loc.Format("Plugin_NeedsHost", _view.Entry.MinHostVersion);
}
