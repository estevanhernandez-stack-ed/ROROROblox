using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using ROROROblox.App.About;
using ROROROblox.App.Diagnostics;
using ROROROblox.App.Discord;
using ROROROblox.App.History;
using ROROROblox.App.Friends;
using ROROROblox.App.JoinByLink;
using ROROROblox.App.Localization;
using ROROROblox.App.Logging;
using ROROROblox.App.Modals;
using ROROROblox.App.Games;
using ROROROblox.App.SquadLaunch;
using ROROROblox.Core;
using ROROROblox.Core.Diagnostics;
using ROROROblox.Core.Discord;
using ROROROblox.Core.Feeds;
using ROROROblox.App.Notices;

namespace ROROROblox.App.ViewModels;

/// <summary>
/// What a launch does about the one-window state (Multi-Instance not on and a game window open). Required on
/// <c>MainViewModel.LaunchAccountAsync</c>, so a new launch path cannot leave the choice out.
/// </summary>
internal enum OneWindowMode
{
    /// <summary>A person's click: they are told before anything starts.</summary>
    Ask,

    /// <summary>Nobody clicked, or nobody can answer: the launch is not sent.</summary>
    Refuse,

    /// <summary>A batch already asked, or the caller already decided. No check.</summary>
    Checked,
}

/// <summary>
/// Orchestrates the main-window flows: Add Account, Launch As, Remove, Re-authenticate.
/// Coordinates <see cref="ICookieCapture"/> + <see cref="IRobloxApi"/> + <see cref="IAccountStore"/>
/// + <see cref="IRobloxLauncher"/>; surfaces error modals for the four spec §7 buckets.
/// </summary>
internal sealed class MainViewModel : INotifyPropertyChanged
{
    private readonly ICookieCapture _cookieCapture;
    private readonly IRobloxApi _api;
    private readonly IAccountStore _accountStore;
    private readonly IRobloxLauncher _launcher;
    private readonly IRobloxCompatChecker _compatChecker;
    private readonly IAppSettings _settings;
    private readonly IFavoriteGameStore _favorites;
    private readonly IRobloxProcessTracker _processTracker;
    private readonly IPresenceService _presenceService;
    private readonly IDiagnosticsCollector _diagnostics;
    private readonly IPrivateServerStore _privateServerStore;
    private readonly ISessionHistoryStore _sessionHistory;
    private readonly Startup.IStartupRegistration _startupRegistration;
    private readonly Core.Theming.IThemeStore _themeStore;
    private readonly Theming.ThemeService _themeService;
    private readonly Tray.RobloxWindowDecorator _windowDecorator;
    private readonly IBloxstrapDetector _bloxstrapDetector;
    private readonly IRobloxUpdateProbe _updateProbe;
    private readonly Core.Transport.IAccountTransport _accountTransport;
    private readonly IActivityMonitor _activityMonitor;
    private readonly IMemoryWatchdog _memoryWatchdog;
    private readonly IRobloxInstanceStopper _instanceStopper;
    private readonly IRobloxRunningProbe _runningProbe;
    private readonly IShellOpener _shellOpener;
    private readonly AccountRecycler _accountRecycler;

    /// <summary>
    /// Auto-rejoin decisions (spec item 6). Single-threaded by contract: every call happens on the
    /// UI thread. <see cref="RunAutoRejoinAsync"/> runs there off the ticker, and the launch path's
    /// <c>NotifyLaunched</c> marshals through <see cref="_ui"/>.
    /// </summary>
    private readonly AutoRejoinMonitor _autoRejoin = new();

    /// <summary>
    /// The last target each account was launched into, captured in <see cref="LaunchAccountAsync"/>'s
    /// <c>Started</c> case. <see cref="AccountSummary.LastLaunchTarget"/> can't serve: ApplyPresence
    /// clears it on the very not-in-game reading that makes a rejoin due. UI thread only.
    /// </summary>
    private readonly Dictionary<Guid, LaunchTarget> _lastRejoinTargets = [];

    /// <summary>True while a <see cref="RunAutoRejoinAsync"/> pass is running; a pass that finds it set returns at once.</summary>
    private bool _autoRejoinRunning;

    /// <summary>
    /// Flagged accounts whose due rejoin is currently held because the main isn't joinable, so the
    /// "retrying next tick" line is logged when the wait starts, not on every 30 s tick of it. An id
    /// leaves the set when a pass no longer has a rejoin for it, or its rejoin goes ahead. UI thread only.
    /// </summary>
    private readonly HashSet<Guid> _waitingForMainLogged = [];

    /// <summary>Accounts whose "not rejoined: one-window state" line is logged for the current wait.</summary>
    private readonly HashSet<Guid> _waitingForOneWindowLogged = [];

    /// <summary>
    /// Relaunch-pending: accounts whose client auto-rejoin STOPPED but then did not relaunch (the
    /// main left during the exit wait, or the launch returned 0 or threw). The monitor never acts on
    /// a closed client, so without this they would stay closed for good. Each pass retries them
    /// (<see cref="RunPendingRelaunchesAsync"/>). This is its own small budget, separate from the
    /// monitor's per-hour one: <see cref="PendingRelaunchMaxAttempts"/> failed launches, then the
    /// paused alert and the entry is dropped. A flagged account waiting for its main to come back
    /// does not spend attempts, but gives up quietly after <see cref="FlaggedPendingMaxWait"/>.
    /// Cleared by any Started launch of the account, by any launch attempt that isn't auto-rejoin's
    /// own (whatever its outcome, including a flagged-dialog Cancel or a refusal), by turning
    /// auto-rejoin off, by a user stop or recycle (<see cref="ExpectClose"/>), by Stop all
    /// (<see cref="ExpectCloseForAll"/>), and when the row is gone. UI thread only.
    /// </summary>
    private readonly Dictionary<Guid, PendingRelaunch> _relaunchPending = [];

    /// <summary>
    /// One relaunch-pending entry. <paramref name="Target"/> is the unflagged account's rejoin
    /// target as it was worked out before the stop, so the retry still goes to the server presence
    /// last saw (presence has forgotten it by now). Null for a flagged account, which re-decides
    /// against the main on every attempt. <paramref name="Since"/> is when the entry was made (the
    /// pass clock), which the flagged wait expires against.
    /// </summary>
    private readonly record struct PendingRelaunch(int Attempts, LaunchTarget? Target, DateTimeOffset Since);

    /// <summary>How long a flagged relaunch-pending account waits for its main before it is dropped (logged, no alert).</summary>
    internal static readonly TimeSpan FlaggedPendingMaxWait = TimeSpan.FromMinutes(30);

    /// <summary>Failed relaunch attempts allowed for one relaunch-pending account before the paused alert.</summary>
    internal const int PendingRelaunchMaxAttempts = 3;
    private readonly ITrayService _tray;

    /// <summary>
    /// Marshals onto the UI thread (F-100). Was <c>Application.Current?.Dispatcher.Invoke</c> at
    /// every call site, which no-opped for the whole test suite because <c>Application.Current</c>
    /// is null there — so the delegate bodies below had never executed in a test.
    /// </summary>
    private readonly Core.IUiDispatcher _ui;

    /// <summary>Used only to put back what a forced stop destroys (F-109). Null-tolerant.</summary>
    private readonly IGlobalBasicSettingsWriter? _globalBasicSettings;
    private readonly Core.StreamerMode.IStreamerIdentityProvider? _streamerIdentity;
    private readonly DiscordConfigService? _discordConfigService;
    private readonly ILogger<MainViewModel> _log;

    /// <summary>
    /// Discord rich-presence service (Task 9 wires this during startup wiring, only when the user
    /// has Discord presence configured). Null in every install that hasn't opted in — which is the
    /// default and every existing test — so every call site below reaches it through <c>?.</c>.
    /// Roster-changing handlers call <see cref="DiscordPresenceService.Refresh"/> through this
    /// field rather than the service subscribing to anything itself: the service is PULL, not
    /// push, and this VM is the one place that knows every seam the roster actually changes at.
    /// </summary>
    internal DiscordPresenceService? DiscordPresence { get; set; }

    /// <summary>
    /// Test seam over the ctor-injected <see cref="_discordConfigService"/>, so a fixture can supply
    /// one without threading another argument through every construction site. Production always
    /// takes the constructor path.
    /// </summary>
    internal DiscordConfigService? DiscordConfigServiceOverride { get; set; }

    /// <summary>The owner per-account mute writes through — ctor-injected, or a test override.</summary>
    private DiscordConfigService? AlertConfig => _discordConfigService ?? DiscordConfigServiceOverride;

    /// <summary>
    /// Opens (or surfaces) the shell window at a destination (F-013). Set by the composition
    /// root, which is the only place that knows what each page needs — the same growth-absorbing
    /// role the old <c>PreferencesWindowFactory</c> played, generalized to all six former modal
    /// islands.
    /// </summary>
    internal Action<Shell.ShellPage>? ShellPageOpener { get; set; }

    /// <summary>
    /// In-flight session-history rows keyed by account id. Populated when LaunchAccountAsync
    /// succeeds; consumed by OnProcessExited / OnProcessAttachFailed to stamp end / outcome.
    /// In-memory only — restart loses pending end-stamps, but the launched-at row is already
    /// persisted via <see cref="ISessionHistoryStore.AddAsync"/>.
    /// </summary>
    private readonly Dictionary<Guid, Guid> _pendingSessionByAccountId = new();
    // Accounts whose open history row was written with no place (a follow launch); the first in-game
    // presence names the place and patches the row (v1.36 spec 3.7).
    private readonly HashSet<Guid> _sessionsAwaitingPlace = new();
    // v1.36 panel wiring: the facts lane (launch-end trigger), the Library join and the icon cache.
    private readonly AccountFactsService? _factsService;
    private readonly LibraryCatalog? _libraryCatalog;
    private readonly IGameIconCache? _gameIcons;

    /// <summary>
    /// Live appStorage identity defenders keyed by account id (v1.6.0 item 9). Tracked
    /// per-account (not fire-and-forget) so <see cref="OnProcessAttached"/> can find the
    /// right defender and call <see cref="AppStorageDefender.NotifyConsumed"/> once the
    /// client is up. Entries are removed when the defender disposes (cap fallback or
    /// post-attach grace). The defender's own <c>_active</c> takeover still cancels a prior
    /// launch's defender when a newer launch dispatches.
    /// </summary>
    private readonly Dictionary<Guid, AppStorageDefender> _defendersByAccountId = new();

    /// <summary>Roblox's stored-identity file. Settable so a test can point a launch at its own copy.</summary>
    internal string AppStoragePath { get; set; } = AppStorageDefender.DefaultPath;
    private readonly object _defendersLock = new();
    private readonly DispatcherTimer _ticker;
    private readonly UptimeMarkTracker _uptimeMarks = new();

    /// <summary>The one row currently highlighted via <see cref="SetFocusedAccount"/> (Task 8), if any.</summary>
    private Guid? _focusedAccountId;

    private string _statusBanner = string.Empty;
    /// <summary>What the compat check found, or null. The sentence is composed when the Roblox line is. UI thread only.</summary>
    private CompatDrift? _compatDrift;
    private readonly ROROROblox.Core.Compat.ISeenWorkingVersion? _seenWorking;

    /// <summary>
    /// The Roblox version each account's latest client was started on, read at its attach. Taken when that
    /// client joins a game. UI thread only.
    /// </summary>
    private readonly Dictionary<Guid, (int Pid, Version Version)> _versionAtAttach = [];
    private bool _bloxstrapWarningVisible;
    private bool _isBusy;
    private bool _robloxUpdating;
    private int _liveProcessCount;
    private string _idleSummaryText = string.Empty;
    private int _idleWarnThresholdMinutes = 15;

    public MainViewModel(
        ICookieCapture cookieCapture,
        IRobloxApi api,
        IAccountStore accountStore,
        IRobloxLauncher launcher,
        IRobloxCompatChecker compatChecker,
        IAppSettings settings,
        IFavoriteGameStore favorites,
        IRobloxProcessTracker processTracker,
        IPresenceService presenceService,
        IDiagnosticsCollector diagnostics,
        IPrivateServerStore privateServerStore,
        ISessionHistoryStore sessionHistory,
        Startup.IStartupRegistration startupRegistration,
        Core.Theming.IThemeStore themeStore,
        Theming.ThemeService themeService,
        Tray.RobloxWindowDecorator windowDecorator,
        IBloxstrapDetector bloxstrapDetector,
        IRobloxUpdateProbe updateProbe,
        Core.Transport.IAccountTransport accountTransport,
        IActivityMonitor activityMonitor,
        IMemoryWatchdog memoryWatchdog,
        IRobloxInstanceStopper instanceStopper,
        IRobloxRunningProbe runningProbe,
        IShellOpener shellOpener,
        ITrayService tray,
        Core.IUiDispatcher? uiDispatcher = null,
        IGlobalBasicSettingsWriter? globalBasicSettings = null,
        Core.StreamerMode.IStreamerIdentityProvider? streamerIdentity = null,
        DiscordConfigService? discordConfigService = null,
        ILogger<MainViewModel>? log = null,
        AccountFactsService? factsService = null,
        AccountUserIdBackfillService? userIdBackfill = null,
        LibraryCatalog? libraryCatalog = null,
        IGameIconCache? gameIcons = null,
        ITraySwapper? traySwapper = null,
        ROROROblox.Core.Compat.ISeenWorkingVersion? seenWorking = null,
        IRobloxUpdater? robloxUpdater = null,
        Func<bool>? robloxInstalled = null)
    {
        _seenWorking = seenWorking;
        (_factsService, _libraryCatalog, _gameIcons) = (factsService, libraryCatalog, gameIcons);
        TraySwapper = traySwapper;
        _cookieCapture = cookieCapture;
        _api = api;
        _accountStore = accountStore;
        _launcher = launcher;
        _compatChecker = compatChecker;
        _settings = settings;
        _favorites = favorites;
        _processTracker = processTracker;
        _presenceService = presenceService;
        _diagnostics = diagnostics;
        _privateServerStore = privateServerStore;
        _sessionHistory = sessionHistory;
        _startupRegistration = startupRegistration;
        _themeStore = themeStore;
        _themeService = themeService;
        _windowDecorator = windowDecorator;
        _bloxstrapDetector = bloxstrapDetector;
        _updateProbe = updateProbe;
        _accountTransport = accountTransport;
        _activityMonitor = activityMonitor;
        _memoryWatchdog = memoryWatchdog;
        _instanceStopper = instanceStopper;
        _runningProbe = runningProbe;
        InitSignInReset();
        _shellOpener = shellOpener;
        _tray = tray;
        _ui = uiDispatcher ?? new Threading.WpfUiDispatcher();
        _globalBasicSettings = globalBasicSettings;
        _streamerIdentity = streamerIdentity;
        _discordConfigService = discordConfigService;
        _log = log ?? NullLogger<MainViewModel>.Instance;
        ClientLogs = new ClientLogWatch(() => SignInLogDirectory, log: _log,
            excerpts: new ClientLogExcerpts(() => ClientLogExcerptFolder ?? ClientLogExcerpts.DefaultFolder, _log));
        // Raised on the watch's own threads; marshalled like presence. Nothing here is awaited by a launch.
        ClientLogs.Changed += (_, change) => _ui.Invoke(() => ApplyLanding(change));
        // A join on its own changes no state, so it has its own event: the version it ran on works here.
        ClientLogs.Joined += (_, join) => _ui.Invoke(() => RecordSeenWorking(join.AccountId, join.Pid));

        // AccountRecycler (Task 8) is built here, not injected — its LaunchDelegate needs to call
        // back into THIS instance's own launch path (LaunchForRecycleAsync) so a recycle raises
        // AccountLaunched on the plugin bus exactly like any other launch, with no new wiring.
        // Capturing the method group is safe mid-constructor: the delegate isn't INVOKED until
        // later, well after construction finishes.
        _accountRecycler = new AccountRecycler(_instanceStopper, LaunchForRecycleAsync, _memoryWatchdog, _log);
        WaitForClientExitAsync = DefaultWaitForClientExitAsync;

        // F-106 seam defaults — the real dialogs. Assigned here rather than at the property
        // because they capture instance state (stores, the API client, the share-URL resolver).
        DpapiCorruptPrompt = () =>
        {
            var window = new DpapiCorruptWindow(_accountStore.StartFreshAsync);
            Parented(window);
            return window.ShowDialog() == true;
        };
        SquadLaunchPicker = (eligible, running, expired) =>
        {
            var window = Parented(new SquadLaunchWindow(
                _privateServerStore, _api, _settings, url => ResolveShareUrlAsync(url), eligible, running, expired));
            return window.ShowDialog() == true ? window.SelectedTarget : null;
        };
        JoinByLinkPicker = renderName =>
        {
            var window = Parented(new JoinByLinkWindow(_api, url => ResolveShareUrlAsync(url), renderName));
            return window.ShowDialog() == true && window.SelectedTarget is { } target
                ? (target, window.SaveToLibrary)
                : null;
        };
        FriendFollowPicker = (sources, defaultIndex, openedRowId) =>
        {
            var window = Parented(new FriendFollowWindow(
                _api, _accountStore, sources, defaultIndex, openedRowId, _streamerIdentity));
            return window.ShowDialog() == true && window.SelectedTarget is { } target
                ? new FriendFollowPick(target, window.SelectedPresence, window.SelectedFriendName)
                : null;
        };
        RenamePrompt = async target =>
        {
            var owner = Application.Current.MainWindow;
            if (owner is null)
            {
                _log.LogWarning("RenameItemAsync invoked with no MainWindow available.");
                return new RenameResult(RenameResultKind.Cancel, null);
            }

            return await Modals.RenameWindow.ShowAsync(owner, target);
        };

        // Mirror must exist before any off-thread reader (presence loop, plugin host) can
        // resolve this VM — the ctor runs on the UI thread, so wiring it here is race-free.
        _accountsMirror = new ObservableCollectionMirror<AccountSummary>(Accounts);
        // The one-account window (spec 3.8): the batch surfaces appear when a second account does.
        Accounts.CollectionChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(HasMultipleAccounts));
            RecomputeRobloxLine();
        };

        AddAccountCommand = new RelayCommand(AddAccountAsync, () => !IsBusy);
        // A refused account's launch opens the sign-in: the join could only fail (1.42.1).
        LaunchAccountCommand = new RelayCommand(p => p is AccountSummary { SessionRefused: true } refused
            ? ReauthenticateAsync(refused)
            : LaunchAccountAsync(p as AccountSummary, OneWindowMode.Ask));
        RemoveAccountCommand = new RelayCommand(p => RemoveAccountAsync(p as AccountSummary));
        // !IsBusy gate matches AddAccountCommand: the capture window is modeless, so without it
        // a second capture can start while one is open — each capture's user-data-dir sweep
        // would then delete files under the other's LIVE WebView2 profile.
        ReauthenticateCommand = new RelayCommand(p => ReauthenticateAsync(p as AccountSummary), _ => !IsBusy);
        // The Needs-verification badge's action: a home launch, where the client itself presents the
        // challenge. Same path as the row's Launch, so every guard that exists today applies.
        HealthActionCommand = new RelayCommand(p => RunHealthActionAsync(p as AccountSummary),
            p => p is AccountSummary row && HealthActionFor(row.Health) != HealthAction.None && (HealthActionFor(row.Health) != HealthAction.Reauthenticate || !IsBusy));
        OpenRobloxHomeCommand = new RelayCommand(p => p is AccountSummary row
            ? LaunchAccountAsync(row, OneWindowMode.Ask, new LaunchTarget.Home())
            : Task.FromResult(0));
        OpenGamesCommand = new RelayCommand(OpenGames);
        UpdateButtonCommand = new RelayCommand(RunUpdateButton);
        LaunchAllCommand = new RelayCommand(LaunchAllAsync, () => !IsBusy && Accounts.Any(a => a.IsSelected && !a.SessionExpired && !a.SessionLimited && !(a.InGame || a.IsRunning)));
        StopAccountCommand = new RelayCommand(p => _ = StopAccountAsync(p as AccountSummary));
        RecycleAccountCommand = new RelayCommand(p => _ = RecycleAccountAsync(p as AccountSummary));
        OpenDiagnosticsCommand = new RelayCommand(OpenDiagnostics);
        OpenAboutCommand = new RelayCommand(OpenAbout);
        OpenSquadLaunchCommand = new RelayCommand(OpenSquadLaunchAsync, () => !IsBusy && Accounts.Count > 0);
        OpenFriendFollowCommand = new RelayCommand(p => OpenFriendFollowAsync(p as AccountSummary));
        SetMainCommand = new RelayCommand(p => SetMainAsync(p as AccountSummary));
        ToggleCompactCommand = new RelayCommand(ToggleCompact);
        StartMainCommand = new RelayCommand(StartMainAsync, () => !IsBusy && Accounts.FirstOrDefault(a => a.IsMain) is { SessionExpired: false, SessionLimited: false, IsRunning: false, InGame: false });
        OpenHistoryCommand = new RelayCommand(OpenHistory);
        OpenPreferencesCommand = new RelayCommand(OpenPreferences);
        OpenPluginsCommand = new RelayCommand(_ => RequestOpenPlugins?.Invoke(this, EventArgs.Empty));
        OpenKnownIssuesCommand = new RelayCommand(() => OpenShellPage(Shell.ShellPage.KnownRobloxIssues));
        DismissKnownIssueNoticeCommand = new RelayCommand(() => _knownIssuesNotice?.Dismiss());
        OpenRobloxStatusCommand = new RelayCommand(() => _shellOpener.Open(RobloxLinks.StatusPage));
        OpenRobloxReleaseNotesCommand = new RelayCommand(() => _shellOpener.Open(RobloxLinks.ReleaseNotes));
        OpenDiagnosticsFromCrashNoticeCommand = new RelayCommand(() =>
        {
            CrashNoticeText = string.Empty;
            OpenShellPage(Shell.ShellPage.Diagnostics);
        });
        DismissCrashNoticeCommand = new RelayCommand(() => CrashNoticeText = string.Empty);
        RateOnStoreCommand = new RelayCommand(() => AnswerRatingAsk(Core.RatingAnswer.Rated));
        DismissRatingAskCommand = new RelayCommand(() => AnswerRatingAsk(Core.RatingAnswer.NotNow));
        DismissBloxstrapWarningCommand = new RelayCommand(_ => _ = DismissBloxstrapWarningAsync());
        DismissFpsCapWarningCommand = new RelayCommand(_ => _ = DismissFpsCapWarningAsync());

        StopAllCommand = new RelayCommand(StopAllInstances);
        InitRobloxUpdate(robloxUpdater, robloxInstalled);
        OpenLogFolderCommand = new RelayCommand(() => _shellOpener.Open(AppLogging.LogDirectory));
        ShowWelcomeTourCommand = new RelayCommand(() => ShowWelcomeTour());

        // v1.3.x — default-game widget + rename overlay commands.
        SetDefaultGameCommand = new RelayCommand(p => _ = SetDefaultGameAsync(p as FavoriteGame));
        // RenameItemCommand / ResetItemNameCommand take the row's data context (FavoriteGame /
        // AccountSummary / SavedPrivateServer) as CommandParameter — saves writing 6 commands or
        // threading RenameTarget through XAML constructor binding gymnastics.
        RenameItemCommand = new RelayCommand(p => _ = RenameItemAsync(BuildRenameTarget(p)));
        ResetItemNameCommand = new RelayCommand(p => _ = ResetItemNameAsync(BuildRenameTarget(p)));
        RemoveGameCommand = new RelayCommand(p => _ = RemoveGameAsync(p as FavoriteGame));
        ToggleJoinViaFriendCommand = new RelayCommand(p => _ = ToggleJoinViaFriendAsync(p as AccountSummary));
        OfferFollowMarkCommand = new RelayCommand(p => _ = SetFollowMarkAsync(p as AccountSummary));
        ToggleAutoRejoinCommand = new RelayCommand(p => _ = ToggleAutoRejoinAsync(p as AccountSummary));
        ToggleAlertsMutedCommand = new RelayCommand(p =>
        {
            if (p is AccountSummary row) { _ = SetAlertsMutedAsync(row, !row.AlertsMuted); }
        });

        // Streamer mode (v1.10) — the Settings checkbox + reroll controls (Task 10; moved off the
        // main window 2026-08-04, finding F-008). No-ops when
        // _streamerIdentity is null (VM-level test harness, which doesn't pass one).
        RerollAllCommand = new RelayCommand(RerollAllIdentitiesAsync);
        RerollAccountCommand = new RelayCommand(p => RerollAccountAsync(p));

        // Subscribe to favorites' default-changed event so the widget readout updates without a
        // manual re-fetch. Fires after SetDefaultAsync mutates + persists, on real change only.
        _favorites.DefaultChanged += OnFavoritesDefaultChanged;

        _processTracker.ProcessAttached += OnProcessAttached;
        _processTracker.ProcessExited += OnProcessExited;
        _processTracker.ProcessAttachFailed += OnProcessAttachFailed;

        // v1.5.0 presence — server-truth running state for display (the ghost fix). Events may
        // arrive on threadpool threads (the poller runs up to 4 concurrent), so the handlers
        // marshal to the dispatcher just like the process-tracker handlers do.
        _presenceService.AccountPresenceUpdated += OnAccountPresenceUpdated;
        _presenceService.AccountSessionExpired += OnAccountSessionExpired;
        _presenceService.AccountSessionLimited += OnAccountSessionLimited;

        // v1.36 account facts + the backfill's resolved ids. Both raise on a worker thread, so each
        // marshals through _ui like the presence events above; the services guard their own raise.
        if (factsService is not null)
        {
            factsService.AccountFactsUpdated += (_, e) => _ui.Invoke(() => ApplyFacts(e.AccountId, e.Facts));
        }
        if (userIdBackfill is not null)
        {
            userIdBackfill.AccountUserIdResolved += (_, e) => _ui.Invoke(() => ApplyUserIdResolved(e.AccountId, e.UserId));
        }

        // v1.8 idle awareness — coalesced, edge-triggered crossing when accounts newly pass the
        // warn threshold. The monitor itself (Task 5) already runs its own sample timer; this
        // VM only reacts to the crossing event + refreshes the passive row/banner display below.
        // ("toast" here went stale on 2026-10-06, v1.33 item 3: the crossing now raises an
        // AccountIdle trigger and the dispatcher decides whether anything is shown at all.)
        _activityMonitor.WarnThresholdCrossed += OnActivityWarnCrossed;

        // Memory watchdog (v1.11, Task 7) — a coalesced, edge-triggered crossing (cap or
        // projection, latched per account) paints the warned chip immediately instead of waiting
        // for the next 30s tick. Fires off the watchdog's own sample timer thread, so marshal to
        // the dispatcher like every other cross-thread event above. Wrapped in try/catch — this is
        // the FIRST subscriber in the chain (tray + plugin-bus subscribers follow in App.xaml.cs,
        // both already guarded), so an unhandled throw here (e.g. a TaskCanceledException from
        // Dispatcher.Invoke during shutdown) would abort the whole multicast delegate and starve
        // every subscriber behind it of the crossing.
        // The tray is the single funnel every multi-instance transition already goes through, so
        // the footer follows it rather than being notified separately at each of the six call
        // sites (F-018). Never unsubscribed: both objects live for the process, and MainViewModel
        // has no disposal path to hang it off.
        _tray.StatusChanged += OnTrayStatusChanged;

        _memoryWatchdog.PressureCrossed += (_, snap) =>
        {
            try
            {
                _ui.Invoke(() =>
                {
                    ApplyMemory(snap);

                    // Alerts hang off the CROSSING, never off ApplyMemory — the 30s ticker calls
                    // ApplyMemory too, and raising there would re-fire the same warning twice a
                    // minute for as long as pressure held. PressureCrossed is edge-triggered and
                    // latched per account, which is exactly the "this just became true" signal an
                    // alert wants.
                    RaiseAlerts(BuildMemoryAlerts(snap, DateTimeOffset.UtcNow));
                });
            }
            catch (Exception ex)
            {
                _log.LogWarning(ex, "Memory-warning VM apply threw; the row chip may not have refreshed for this crossing.");
            }
        };

        // Streamer mode (v1.10, Task 10) — keep the Settings checkbox (and the tray checkmark,
        // via its own subscription) in sync when the mode flips from either surface. Mirrors
        // AccountSummary.OnIdentityChanged's un-marshaled OnPropertyChanged call: WPF's binding
        // engine auto-dispatches PropertyChanged notifications to the owning thread, so no manual
        // Dispatcher.Invoke is needed here (unlike TrayService's direct MenuItem property write).
        if (_streamerIdentity is not null)
        {
            _streamerIdentity.Changed += OnStreamerIdentityChanged;
        }

        _ = InitializeBloxstrapWarningAsync();

        // Tick every 30 s to keep "5 min ago" / "Running for 12 min" current (this comment said
        // "once a minute" until 2026-08-30; the interval below is the truth).
        _ticker = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
        _ticker.Tick += (_, _) =>
        {
            foreach (var summary in Accounts)
            {
                summary.RefreshRelativeTimes();
            }

            // v1.8 idle awareness — project the latest ActivityMonitor snapshot onto the rows
            // (chip text + amber IdleWarn) and refresh the passive summary strip. Runs on the
            // same 30s cadence as the relative-time refresh above; no separate timer needed.
            ActivitySnapshotApplier.Apply(Accounts, _activityMonitor.GetSnapshot(),
                TimeSpan.FromMinutes(_idleWarnThresholdMinutes));
            IdleSummaryText = IdleSummary.Format(Accounts.Count(a => a.IdleWarn), _idleWarnThresholdMinutes);

            // Memory watchdog (Task 7) — repaint from the latest snapshot on the same 30s cadence
            // as the idle chips above. ApplyMemory (called by RefreshMemoryChips) recomputes
            // MemoryWarning from the snapshot's own condition every call — cap/projection state,
            // not "did PressureCrossed just fire" — so a row that's still over cap/projection
            // stays warned across this passive refresh instead of being wiped back to false
            // (final-branch review CRITICAL 1, 2026-08-01).
            RefreshMemoryChips();

            // Task 8 — PressureCrossed is edge-triggered (fires ON a crossing, stays silent while
            // it holds), so nothing else ever notices when pressure recedes: without this, the tray
            // badge would stay warned until restart even after the user recycles the fat client and
            // memory is fine again. Piggyback the clear-check on this same 30s cadence rather than
            // stand up a second timer. SetMemoryWarning(false) is idempotent when already off
            // (TrayService short-circuits on no state change), so it's safe to call unconditionally
            // every tick — no need to track "was it warned" here too.
            if (MemoryPressureEvaluator.IsClear(_memoryWatchdog.GetSnapshot(), _memoryWatchdog.ProjectionWarnMinutes))
            {
                _tray.SetMemoryWarning(false);
            }

            // Uptime marks (Este, 2026-09-05): one "still up" page per two hours of continuous
            // running time — and, by its absence, the only dead-PC signal a PC-fired alert can
            // give. Rides this same 30s cadence; the tracker owns the boundary math and the
            // reset-on-zero rule. Guid.Empty is the carrier id on purpose: a global mark must
            // not be silenced by any one account's mute.
            var runningNow = Accounts.Count(a => a.IsRunning);
            if (_uptimeMarks.Observe(DateTimeOffset.UtcNow, runningNow) is { } hours)
            {
                var label = $"{hours}h up";
                var detail = runningNow == 1 ? "1 account in" : $"{runningNow} accounts in";
                RaiseAlerts([new AlertTrigger(
                    AlertKind.UptimeMark, Guid.Empty, label, label, detail,
                    PrivateBytes: null, DateTimeOffset.UtcNow)]);
            }

            // Everything above is this view model's own work. PeriodicTick is the same cadence
            // offered outward, for the app's periodic chores that have nothing to refresh here —
            // App's metric-alert opt-in re-read is the first and, at time of writing, only one.
            // Raised last, and guarded, so a subscriber that throws costs its own refresh and not
            // the four above it; the guard is belt-and-braces, subscribers are still expected to
            // own their exceptions.
            try
            {
                PeriodicTick?.Invoke(this, EventArgs.Empty);
            }
            catch (Exception ex)
            {
                _log.LogDebug(ex, "A PeriodicTick subscriber threw; ignoring.");
            }
        };
        _ticker.Start();

        // Live language toggle (localization Phase D step 3): refresh the code-composed shell text
        // when the UI culture changes. Unsubscribed in StopPeriodicRefresh so a leaked VM doesn't
        // keep refreshing after a test ends (same hazard the ticker documents).
        TranslationSource.Instance.CultureChanged += OnUiCultureChanged;

        // Auto-rejoin rides the same 30 s cadence. PeriodicTick is raised from the DispatcherTimer's
        // Tick, so on the UI thread this view model was built on, which the monitor and Accounts
        // both require. No marshal needed.
        PeriodicTick += OnAutoRejoinTick;

        // The idle threshold rides the same cadence: IAppSettings broadcasts nothing, so a hand-edited
        // settings.json reaches ActivityMonitor.WarnThreshold within one tick (the memory numbers
        // have done the same since v1.32.1). The Settings page still pushes its own edits at once.
        PeriodicTick += OnIdleSettingsTick;
    }

    /// <summary>
    /// Stops the 30s periodic refresh started in the constructor. The view model stays usable for
    /// direct property access afterwards — this is deliberately NOT <c>Dispose</c>, because nothing
    /// else is torn down and a method named Dispose would promise that.
    ///
    /// <para><b>Why this exists: a timer with no off switch is a test hazard, and it bit twice.</b>
    /// The ticker outlives whatever built the view model, so it fires on the dispatcher long after a
    /// test finishes, in whatever test happens to be running 30 seconds later. That does not fail
    /// the test that leaked it — on 2026-08-13 it failed a render test in a different class, and
    /// before that it killed the test host outright and aborted the run while the console printed
    /// <c>Failed: 0</c>.</para>
    ///
    /// <para>The tick reads four collaborators. Every one of them was a throwing test double at some
    /// point, and fixing them one at a time is what took two rounds. Stopping the timer is the fix
    /// that does not depend on getting the next double right. <c>MainViewModelTests.Build</c> already
    /// does exactly this for <c>RobloxWindowDecorator</c>'s 1.5s reapply timer, and this is the same
    /// move for the same reason.</para>
    ///
    /// <para>Production never calls this: the app wants the refresh for its whole lifetime, and the
    /// process exiting is what stops it. See F-105.</para>
    /// </summary>
    internal void StopPeriodicRefresh()
    {
        _ticker.Stop();
        TranslationSource.Instance.CultureChanged -= OnUiCultureChanged;
        if (_updateAvailability is not null) { _updateAvailability.Changed -= OnUpdateAvailabilityChanged; }
        if (_pluginUpdateNotices is not null) { _pluginUpdateNotices.Changed -= OnPluginUpdateNoticesChanged; }
        if (_robloxFeeds is not null) { _robloxFeeds.Changed -= OnRobloxFeedsChanged; }

        // The client-log watch keeps tracking and can still be read by hand; only its 30 s loop ends.
        ClientLogs.StopTimedReads();
    }

    /// <summary>
    /// Live language toggle (localization Phase D step 3). The static XAML re-renders via
    /// <c>{loc:Loc}</c> bindings on its own; this refreshes the code-composed shell text. Cached
    /// banner fields are recomputed by re-running their stateless refreshers; the account rows
    /// re-raise their composed getters; then a blanket notify re-pulls every computed display getter
    /// (MultiInstanceSummary, DefaultGameDisplay, CompactToggleLabel, …). Marshalled onto the UI
    /// thread — bound properties written from a worker are the cross-thread exception this app has
    /// already paid for once.
    /// </summary>
    private void OnUiCultureChanged(object? sender, EventArgs e) => _ui.Invoke(() =>
    {
        RefreshFpsCapWarning();
        IdleSummaryText = IdleSummary.Format(Accounts.Count(a => a.IdleWarn), _idleWarnThresholdMinutes);
        if (_isContested) { ContestedBannerText = MultiInstanceCopy.ContestedBanner; }
        RecomputeRobloxLine();
        RefreshMemoryChips();
        foreach (var a in Accounts) { a.NotifyCultureChanged(); }
        OnPropertyChanged(string.Empty); // all bindings — re-pull every computed getter
    });

    public ObservableCollection<AccountSummary> Accounts { get; } = [];

    /// <summary>
    /// More than one saved account. The batch surfaces (Launch multiple, Squad Launch, the row's selection
    /// dot with its In batches / Skipped label, and the follow-marked clause of a batch banner) have nothing
    /// to do with one account, so they bind to this and stay out of a one-account user's first screen
    /// (spec 2026-11-01 section 3.8). They still exist and work the moment a second account is added.
    /// </summary>
    public bool HasMultipleAccounts => Accounts.Count > 1;

    private readonly ObservableCollectionMirror<AccountSummary> _accountsMirror;

    /// <summary>
    /// Lock-free point-in-time copy of <see cref="Accounts"/> for OFF-UI-THREAD readers —
    /// the presence poll loop, plugin gRPC adapters, and process-tracker event bridges.
    /// <see cref="Accounts"/> itself is UI-thread-owned; enumerating it from a threadpool
    /// thread races a concurrent Add/Remove into "Collection was modified" (the fault that
    /// silently killed the presence loop — 2026-06-12 review).
    /// </summary>
    public IReadOnlyList<AccountSummary> AccountsSnapshot => _accountsMirror.Snapshot;

    /// <summary>
    /// Project the live rows into the shape Discord presence consumes. Internal so the projection
    /// — especially the streamer-mode rule — is unit-testable without a Discord pipe.
    /// <para>
    /// Names come from <see cref="AccountSummary.RenderName"/>, never <c>DisplayName</c>: streamer
    /// mode has to hold on the way OUT of the app, or it is a promise that only covers the window
    /// the user is already looking at.
    /// </para>
    /// <para>
    /// Enumerates <see cref="AccountsSnapshot"/>, not <see cref="Accounts"/> — this method is
    /// called from <c>DiscordPresenceService.Refresh()</c>, which is not guaranteed to run on the
    /// UI thread (Task 9 wires <c>ApplyAsync</c> from a settings dialog and Lachee's IPC
    /// <c>Ready</c> callback runs off its own thread). Enumerating the UI-thread-owned
    /// <see cref="Accounts"/> from there risks the same "Collection was modified" fault the
    /// snapshot mirror exists to prevent.
    /// </para>
    /// </summary>
    /// <para>
    /// FIX 1 (final whole-branch review, 2026-08-03): <c>Server</c> is built via
    /// <see cref="RosterServer.TryFrom"/> from BOTH the account's current presence server AND its
    /// <see cref="AccountSummary.LastLaunchTarget"/> — the record of what the session was actually
    /// launched with (private-server place id, code, and kind included). Passing the raw
    /// <see cref="ServerInstance"/> alone (the pre-fix shape) always produced a public
    /// <c>g|</c> Discord secret, even for a private-server roster: a friend clicking Join landed on
    /// a public target Roblox then bounced server-side, silently defeating the denied-entry warning
    /// this feature exists to show.
    /// </para>
    /// <para>
    /// Corrected in the 2026-08-03 re-review's blocking finding: <see cref="RosterServer.TryFrom"/>
    /// no longer requires presence to agree with <c>LastLaunchTarget</c> about WHICH place the
    /// account is in (Pet Sim 99 teleports between places inside one universe, so that agreement
    /// never held for the audience this feature exists for). The private place id, code, and kind
    /// travel together from <c>LastLaunchTarget</c> itself; presence supplies liveness and
    /// clustering only. The stale-credential risk that place-matching used to (incompletely) guard
    /// against is instead closed by <see cref="ApplyPresence"/> clearing
    /// <see cref="AccountSummary.LastLaunchTarget"/> when the account fully leaves a game (Minor 1).
    /// </para>
    /// <para>
    /// <see cref="RosterSnapshot.IsStreamerModeActive"/> (2026-08-03) reads the SAME provider that
    /// already supplies <see cref="AccountSummary.RenderName"/> (<see cref="_streamerIdentity"/>)
    /// — not a second source of truth. <see cref="PresencePayloadBuilder"/> is pure and must stay
    /// that way, so the anonymizing decision travels in on the snapshot instead of the builder (or
    /// this service) reaching for a streamer-mode singleton itself.
    /// </para>
    internal RosterSnapshot BuildRosterSnapshot() => new(
        AccountsSnapshot.Select(a => new RosterAccount(
            a.Id,
            a.RenderName,
            a.InGame,
            a.CurrentGameName,
            RosterServer.TryFrom(a.CurrentServer, a.LastLaunchTarget),
            a.InGameSinceUtc)).ToList(),
        IsStreamerModeActive: _streamerIdentity?.IsActive ?? false);

    /// <summary>
    /// Sentinel entry the per-row ComboBox treats as "open the Join-by-link modal."
    /// PlaceId == 0 is the marker; <see cref="IsJoinByLinkSentinel"/> is the typed predicate.
    /// MainWindow's ComboBox SelectionChanged handler intercepts this and reverts the row's
    /// SelectedGame after firing <see cref="OpenJoinByLinkAsync"/>.
    /// </summary>
    public static FavoriteGame JoinByLinkSentinel { get; } = new FavoriteGame(
        PlaceId: 0,
        UniverseId: 0,
        Name: "(Paste a link...)",
        ThumbnailUrl: string.Empty,
        IsDefault: false,
        AddedAt: DateTimeOffset.MinValue);

    /// <summary>True if <paramref name="game"/> is the Join-by-link sentinel, NOT a real saved game.</summary>
    public static bool IsJoinByLinkSentinel(FavoriteGame? game) => game is { PlaceId: 0 };

    /// <summary>
    /// Pure mapping from a row's picker selection to the concrete <see cref="LaunchTarget"/> the
    /// launcher dispatches. Extracted from <c>LaunchAccountAsync</c> so the precedence is
    /// unit-testable without standing up the VM. v1.6.0.
    /// </summary>
    /// <remarks>
    /// Precedence:
    /// <list type="number">
    ///   <item>Explicit override (Squad Launch / Friend Follow / Join-by-Link) trumps everything.</item>
    ///   <item>A PS-carrying <see cref="FavoriteGame"/> entry -> <see cref="LaunchTarget.PrivateServer"/>
    ///   (checked BEFORE the plain Place case — a PS entry has PlaceId &gt; 0 too).</item>
    ///   <item>A plain saved game (PlaceId &gt; 0, no PS code) -> <see cref="LaunchTarget.Place"/>.</item>
    ///   <item>Null / the JoinByLink sentinel (PlaceId == 0) -> <see cref="LaunchTarget.DefaultGame"/>,
    ///   which the launcher resolves from favorites + settings.</item>
    /// </list>
    /// </remarks>
    public static LaunchTarget ResolveLaunchTarget(FavoriteGame? selected, LaunchTarget? overrideTarget)
    {
        if (overrideTarget is not null)
        {
            return overrideTarget;
        }

        if (selected is { PlaceId: > 0, IsPrivateServer: true } ps)
        {
            return new LaunchTarget.PrivateServer(
                ps.PlaceId,
                ps.PrivateServerCode!,
                ps.PrivateServerCodeKind ?? PrivateServerCodeKind.LinkCode);
        }

        if (selected is { PlaceId: > 0 } sg)
        {
            return new LaunchTarget.Place(sg.PlaceId);
        }

        return new LaunchTarget.DefaultGame();
    }

    /// <summary>
    /// Pure match predicate for the v1.6.0 tag filter (item 7b). An account is shown when the
    /// (outer-trimmed) filter is a case-insensitive substring of ANY of its <paramref name="tags"/>
    /// OR of its <paramref name="renderName"/>. An empty/whitespace filter matches everything.
    /// Extracted from the per-row <c>IsFilteredOut</c> wiring so the rules are unit-testable
    /// without standing up the VM or WPF.
    /// </summary>
    /// <param name="tags">The account's tags. Null is treated as no tags.</param>
    /// <param name="renderName">The account's display label (LocalName ?? DisplayName).</param>
    /// <param name="filter">Raw filter-box text. Only the outer whitespace is trimmed.</param>
    public static bool AccountMatchesFilter(IEnumerable<string> tags, string renderName, string filter)
    {
        if (string.IsNullOrWhiteSpace(filter))
        {
            return true;
        }
        var needle = filter.Trim();
        if (!string.IsNullOrEmpty(renderName) &&
            renderName.Contains(needle, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }
        if (tags is null)
        {
            return false;
        }
        foreach (var tag in tags)
        {
            if (!string.IsNullOrEmpty(tag) &&
                tag.Contains(needle, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Land-at-home guard for the follow paths (v1.6.0 item 8). A follow may only fire when the
    /// target is in a <em>joinable</em> place — <see cref="UserPresenceType.InGame"/> AND a place id
    /// is actually visible to us. A friend can be InGame yet expose a null/zero
    /// <see cref="UserPresence.PlaceId"/> because their join/visibility privacy hides the server; in
    /// that case <c>RequestFollowUser</c> gets server-rejected and the launcher silently bounces to
    /// the Roblox home page. Every non-joinable shape (privacy-hidden InGame, online-not-in-game,
    /// in Studio, offline, invisible, or no presence at all) is treated uniformly: do NOT launch,
    /// surface a plain message instead.
    /// <para>
    /// Pure so both follow surfaces (the Friends modal and the follow-an-alt path) share the exact
    /// same decision and can't drift apart.
    /// </para>
    /// </summary>
    /// <param name="presence">The target's presence snapshot, or null when none could be read.</param>
    /// <param name="targetName">The target's display name, for the user-facing message.</param>
    public static FollowDecision EvaluateFollow(UserPresence? presence, string targetName)
    {
        var name = string.IsNullOrWhiteSpace(targetName) ? Loc.Get("Shell_Msg_ThatFriend") : targetName;

        // Joinable == InGame AND a real place id we can actually see. PlaceId is populated only when
        // InGame AND the target's privacy lets the requesting cookie's owner see the server; a
        // null/zero place id means "InGame, but no joinable place visible to us."
        if (presence is { PresenceType: UserPresenceType.InGame, PlaceId: > 0 })
        {
            return FollowDecision.Allow();
        }

        return FollowDecision.Block(
            Loc.Format("Shell_Msg_CantFollow", name));
    }

    /// <summary>
    /// Games available for the per-account picker on each row. Synced from the favorites store
    /// at LoadAsync time and again every time the Games dialog closes. Always ends with the
    /// <see cref="JoinByLinkSentinel"/> "(Paste a link...)" entry.
    /// </summary>
    public ObservableCollection<FavoriteGame> AvailableGames { get; } = [];

    public ICommand AddAccountCommand { get; }
    public ICommand LaunchAccountCommand { get; }
    public ICommand RemoveAccountCommand { get; }
    public ICommand ReauthenticateCommand { get; }

    /// <summary>
    /// "Open Roblox for this account": launches the account to the Roblox home screen so the client
    /// itself can present a verification challenge. The health badge's action for Needs verification.
    /// </summary>
    public ICommand OpenRobloxHomeCommand { get; }

    /// <summary>
    /// The health badge's one command: dispatches on the row's <see cref="AccountSummary.Health"/>
    /// so the badge's style never has to swap a Command. Expired and Limited re-authenticate,
    /// NeedsVerification opens Roblox to the home screen, anything else does nothing.
    /// </summary>
    public ICommand HealthActionCommand { get; }

    internal enum HealthAction { None, Reauthenticate, OpenRobloxHome, OpenHumanCheckHelp }

    /// <summary>
    /// The page the Human check badge opens ("How to clear it"): the support page in this repository,
    /// written from the December 2026 measurements. A constant, like every address RoRoRo opens.
    /// </summary>
    internal const string HumanCheckHelpUrl =
        "https://github.com/estevanhernandez-stack-ed/ROROROblox/blob/main/docs/support/roblox-human-check.md";

    internal static HealthAction HealthActionFor(AccountHealth health) => health switch
    {
        AccountHealth.Expired or AccountHealth.Limited => HealthAction.Reauthenticate,
        AccountHealth.NeedsVerification => HealthAction.OpenRobloxHome,
        // Not a launch: the app never launches into a check, and the check is the person's to pass.
        AccountHealth.HumanCheck => HealthAction.OpenHumanCheckHelp,
        _ => HealthAction.None,
    };

    internal Task RunHealthActionAsync(AccountSummary? summary)
    {
        if (summary is null) return Task.CompletedTask;
        return HealthActionFor(summary.Health) switch
        {
            HealthAction.Reauthenticate => ReauthenticateAsync(summary),
            HealthAction.OpenRobloxHome => LaunchAccountAsync(summary, OneWindowMode.Ask, new LaunchTarget.Home()),
            HealthAction.OpenHumanCheckHelp => OpenHumanCheckHelp(),
            _ => Task.CompletedTask,
        };
    }

    private Task OpenHumanCheckHelp()
    {
        _shellOpener.Open(HumanCheckHelpUrl);
        return Task.CompletedTask;
    }

    /// <summary>
    /// The row's offer under a human check: "Launch this account by following from now on" (Roadmap
    /// Now 1, item 8). Sets the v1.36 follow mark and nothing else; the follow badge that appears is
    /// the way to unset it, as it is today. Nothing in RoRoRo sets the mark without this click or the
    /// existing toggle. The click also spends the offer: it is not made again in this run of checks,
    /// whatever the person does with the mark afterwards.
    /// </summary>
    public ICommand OfferFollowMarkCommand { get; }

    internal Task SetFollowMarkAsync(AccountSummary? summary)
    {
        if (summary is null)
        {
            return Task.CompletedTask;
        }
        summary.SpendFollowOffer();
        return summary.JoinViaFriend ? Task.CompletedTask : ToggleJoinViaFriendAsync(summary);
    }
    public ICommand OpenGamesCommand { get; }
    public ICommand LaunchAllCommand { get; }
    public ICommand StopAccountCommand { get; }
    /// <summary>
    /// One-click remedy for the tray memory warning (Task 8) — stop the account's client and
    /// relaunch it into the SAME <see cref="LaunchTarget"/>, via <see cref="AccountRecycler"/>.
    /// </summary>
    public ICommand RecycleAccountCommand { get; }
    public ICommand OpenDiagnosticsCommand { get; }
    public ICommand OpenAboutCommand { get; }
    public ICommand OpenSquadLaunchCommand { get; }
    public ICommand OpenFriendFollowCommand { get; }
    public ICommand SetMainCommand { get; }
    public ICommand ToggleCompactCommand { get; }
    public ICommand StartMainCommand { get; }
    public ICommand OpenHistoryCommand { get; }
    public ICommand OpenPreferencesCommand { get; }
    public ICommand OpenPluginsCommand { get; }

    public ICommand OpenKnownIssuesCommand { get; }

    public ICommand DismissKnownIssueNoticeCommand { get; }

    /// <summary>The outage notice's link. The address is a constant; nothing remote contributes to it.</summary>
    public ICommand OpenRobloxStatusCommand { get; }

    /// <summary>The update notice's link, shown for a newer client only.</summary>
    public ICommand OpenRobloxReleaseNotesCommand { get; }

    /// <summary>The crash notice's action: opens Diagnostics, where Save support bundle lives.</summary>
    public ICommand OpenDiagnosticsFromCrashNoticeCommand { get; }

    /// <summary>Dismisses the crash notice for this session.</summary>
    public ICommand DismissCrashNoticeCommand { get; }

    /// <summary>Opens the Store's review page and ends the rating ask. See <see cref="RatingAsk"/>.</summary>
    public ICommand RateOnStoreCommand { get; }

    /// <summary>"Not now" on the rating ask. It never shows again.</summary>
    public ICommand DismissRatingAskCommand { get; }
    public ICommand DismissBloxstrapWarningCommand { get; }
    public ICommand DismissFpsCapWarningCommand { get; }

    /// <summary>
    /// How the stop-all confirm is asked. Defaults to the real dialog; tests replace it, because a
    /// view-model that constructs a Window cannot be unit tested without an STA thread.
    /// </summary>
    internal Func<int, bool> StopAllConfirm { get; set; } = Modals.StopAllConfirmWindow.Confirm;

    /// <summary>How the tour is shown. Same reasoning as <see cref="StopAllConfirm"/>.</summary>
    internal Action ShowWelcomeTour { get; set; } = () => About.WelcomeWindow.ShowTour();

    // ---------- F-106: the remaining dialogs, behind seams ----------
    // The StopAllConfirm pattern applied to every window this VM still constructs: each property
    // holds the real dialog by default, tests replace it, and the flow AROUND the dialog — which
    // is where the logic lives — becomes assertable without an STA thread. The three pickers and
    // the rename prompt capture instance state, so their defaults are assigned at the end of the
    // ctor; the interruptions are static and initialize inline.

    /// <summary>Squad Launch picker: (eligible, running, expired) → the picked target, null on cancel.</summary>
    internal Func<int, int, int, LaunchTarget?> SquadLaunchPicker { get; set; }

    /// <summary>Join-by-link picker: the row's render name → (target, save to library), null on cancel.</summary>
    internal Func<string, (LaunchTarget Target, bool SaveToLibrary)?> JoinByLinkPicker { get; set; }

    /// <summary>Friend-follow picker: (sources, default index, opened row id) → the pick, null on cancel.</summary>
    internal Func<IReadOnlyList<FriendSource>, int, Guid, FriendFollowPick?> FriendFollowPicker { get; set; }

    /// <summary>The rename prompt. The default resolves the owner window and answers Cancel when none exists.</summary>
    internal Func<RenameTarget, Task<RenameResult>> RenamePrompt { get; set; }

    /// <summary>
    /// The flagged-launch question: a <c>JoinViaFriend</c> account can't follow the main, so follow
    /// someone else, clear the flag and join directly, or cancel. Runs on the UI thread; every UI
    /// caller of <see cref="LaunchAccountAsync"/> already is.
    /// </summary>
    internal Func<FlaggedLaunchAsk, FlaggedLaunchChoice> FlaggedLaunchPrompt { get; set; } = Modals.FlaggedLaunchWindow.Ask;

    /// <summary>Who holds the singleton name when RoRoRo does not. Read at the moment of a launch.</summary>
    internal Func<NameHolder> NameHolderProbe { get; set; } = () => NameHolder.None;

    /// <summary>
    /// The launch warning: asked before a person's launch when only one Roblox window can open. Runs on the UI
    /// thread, like <see cref="FlaggedLaunchPrompt"/>.
    /// </summary>
    internal Func<OneWindowAsk, OneWindowRecovery, OneWindowOutcome> OneWindowPrompt { get; set; } = Modals.OneWindowLaunchWindow.Ask;

    /// <summary>Takes the multi-instance lock back, closing Roblox first when asked to. App wires it; until it
    /// does, the recovery fails.</summary>
    internal Func<bool, Task<bool>>? RecoverMultiInstance { get; set; }

    /// <summary>Turns Multi-Instance back on and says whether the lock was taken. App wires it.</summary>
    internal Func<Task<bool>>? TurnMultiInstanceOn { get; set; }

    /// <summary>The warning's buttons, over the seams above as they stand when a button is pressed.</summary>
    private OneWindowRecovery OneWindowRecoveries() => new(
        CloseRobloxAndRecover: () => RecoverMultiInstance?.Invoke(true) ?? Task.FromResult(false),
        Retry: () => RecoverMultiInstance?.Invoke(false) ?? Task.FromResult(false),
        TurnOn: () => TurnMultiInstanceOn?.Invoke() ?? Task.FromResult(false),
        HolderNow: () => NameHolderProbe());

    /// <summary>The WebView2-missing interruption.</summary>
    internal Action WebView2NotInstalledPrompt { get; set; } = static () =>
    {
        var window = new WebView2NotInstalledWindow();
        Parented(window);
        window.ShowDialog();
    };

    /// <summary>The Roblox-missing interruption.</summary>
    internal Action RobloxNotInstalledPrompt { get; set; } = static () =>
    {
        var window = new RobloxNotInstalledWindow(ROROROblox.Core.RobloxInstallLocator.HasStoreEdition());
        Parented(window);
        window.ShowDialog();
    };

    /// <summary>
    /// The corrupt-store question: true = the vault was set aside and the list starts empty, false = quit
    /// to restore a backup. The default dialog does the setting aside itself (through the store) and only
    /// returns true once it worked, so a failure stays on screen instead of reaching this method.
    /// </summary>
    internal Func<bool> DpapiCorruptPrompt { get; set; }

    /// <summary>How "quit so the user can restore a backup" happens. A seam because the recovery
    /// logic around it is exactly what wants testing, and <c>Application.Current</c> is null there.</summary>
    internal Action QuitApplication { get; set; } = static () => Application.Current.Shutdown(0);

    /// <summary>Test hook: fires immediately after <see cref="ExpectCloseForAll"/> inside stop-all.</summary>
    internal Action? ExpectCloseForAllObserved { get; set; }

    public ICommand StopAllCommand { get; }
    public ICommand OpenLogFolderCommand { get; }
    public ICommand ShowWelcomeTourCommand { get; }

    public event EventHandler? RequestOpenPlugins;

    // v1.3.x default-game widget + rename overlay.
    public ICommand SetDefaultGameCommand { get; }
    public ICommand RenameItemCommand { get; }
    public ICommand ResetItemNameCommand { get; }
    public ICommand RemoveGameCommand { get; }

    /// <summary>
    /// Flips an account row's <see cref="AccountSummary.JoinViaFriend"/> preference and persists
    /// it — the account row's context-menu checkbox (trust-aware squad launch, v1.9.0). Parameter
    /// is the row's <see cref="AccountSummary"/>. See <see cref="ToggleJoinViaFriendAsync"/>.
    /// </summary>
    public ICommand ToggleJoinViaFriendCommand { get; }

    /// <summary>
    /// Flips an account row's <see cref="AccountSummary.AutoRejoin"/> preference and persists it —
    /// the account row's context-menu checkbox, Part B auto-rejoin. Never available for the main;
    /// the row's context-menu item is hidden for it, and <see cref="ToggleAutoRejoinAsync"/> refuses
    /// to flip it even if called directly. Parameter is the row's <see cref="AccountSummary"/>.
    /// </summary>
    public ICommand ToggleAutoRejoinCommand { get; }

    /// <summary>
    /// Flips an account row's <see cref="AccountSummary.AlertsMuted"/> preference and persists it
    /// through the Discord config — the account row's context-menu checkbox. Parameter is the
    /// row's <see cref="AccountSummary"/>. See <see cref="SetAlertsMutedAsync"/>.
    /// </summary>
    public ICommand ToggleAlertsMutedCommand { get; }

    /// <summary>
    /// True when streamer mode is active — read and written by the Settings checkbox
    /// (<c>PreferencesWindow.StreamerModeToggle</c>; it lived on the main window as a
    /// <c>ui:ToggleSwitch</c> until 2026-08-04, finding F-008). Get reads straight through to <see cref="Core.StreamerMode.IStreamerIdentityProvider.IsActive"/>;
    /// set fire-and-forgets <see cref="Core.StreamerMode.IStreamerIdentityProvider.SetActiveAsync"/> and relies on
    /// <see cref="OnStreamerIdentityChanged"/> to raise the change notification once the provider
    /// confirms the flip (keeps the switch and the tray checkbox as two views of one source of
    /// truth instead of an optimistic local flag that could drift). False (and a no-op set) when
    /// no provider was resolved — the VM-level test harness doesn't pass one.
    /// </summary>
    public bool StreamerModeOn
    {
        get => _streamerIdentity?.IsActive ?? false;
        set
        {
            if (_streamerIdentity is null) return;

            // F-102. Equality guard, added when this became a two-way binding target: the binding
            // echoes the current value back on load and on every change notification, and without
            // this each echo would fire another SetActiveAsync — a write, a disk touch and a
            // Changed event per round trip, feeding itself.
            if (_streamerIdentity.IsActive == value) return;

            _ = _streamerIdentity.SetActiveAsync(value);
        }
    }

    /// <summary>Reroll every streamer-mode fake identity (accounts + lazily-met friends) at once — the "Reroll all identities" button. Task 10.</summary>
    public ICommand RerollAllCommand { get; }

    /// <summary>
    /// Reroll a single account's streamer-mode fake identity — the per-row context-menu "reroll"
    /// affordance. Parameter is the row's <see cref="AccountSummary.Id"/> (a <see cref="Guid"/>),
    /// not the whole row. Task 10.
    /// </summary>
    public ICommand RerollAccountCommand { get; }

    /// <summary>
    /// Saved games for the default-game widget dropdown. Same content as
    /// <see cref="AvailableGames"/> minus the JoinByLink sentinel. Updated alongside
    /// AvailableGames in <see cref="ReloadGamesAsync"/>. Empty when no games are saved —
    /// the widget XAML's empty-state trigger reads this length. v1.3.x.
    /// </summary>
    public ObservableCollection<FavoriteGame> WidgetGames { get; } = [];

    private bool _isDefaultGameDropdownOpen;
    /// <summary>Two-way bound to the widget's ToggleButton/Popup. v1.3.x.</summary>
    public bool IsDefaultGameDropdownOpen
    {
        get => _isDefaultGameDropdownOpen;
        set => SetField(ref _isDefaultGameDropdownOpen, value);
    }

    private FavoriteGame? _currentDefaultGame;
    /// <summary>The currently-default <see cref="FavoriteGame"/>, or null when no game is
    /// marked default (games may still exist -- null is a legitimate "launches open Roblox
    /// home" state, not just the empty-library case). One-way bound on the widget popup
    /// ListBox to highlight the current default. v1.3.x.</summary>
    public FavoriteGame? CurrentDefaultGame
    {
        get => _currentDefaultGame;
        private set
        {
            if (SetField(ref _currentDefaultGame, value))
            {
                OnPropertyChanged(nameof(DefaultGameDisplay));
                OnPropertyChanged(nameof(DefaultGameTooltip));
            }
        }
    }

    /// <summary>
    /// What the widget shows in its toolbar readout. Reads <see cref="FavoriteGame.LocalName"/>
    /// when set, falling back to <see cref="FavoriteGame.Name"/>, then to "Roblox home" when no
    /// game is marked default -- a real state (Task 3), not just an empty-library placeholder.
    /// </summary>
    public string DefaultGameDisplay =>
        _currentDefaultGame?.LocalName ?? _currentDefaultGame?.Name ?? Loc.Get("Shell_RobloxHome");

    /// <summary>
    /// Tooltip for the default-game widget ToggleButton. Coupled to <see cref="CurrentDefaultGame"/>
    /// so it flips in lockstep with <see cref="DefaultGameDisplay"/> -- explains the home-launch
    /// behavior when no default is set, nudging the user toward the Library instead of leaving
    /// the null state unexplained. v1.9 (Task 3).
    /// </summary>
    public string DefaultGameTooltip =>
        _currentDefaultGame is null
            ? Loc.Get("Shell_DefaultGameTooltip_None")
            : Loc.Get("Shell_DefaultGameTooltip_Set");

    private bool _isCompact;
    /// <summary>
    /// True when the main window is in compact (collapsed) mode. Drives the bottom-bar button
    /// label, the column visibility on the row template, and the empty-state surface.
    /// <para>
    /// Setting it persists (v1.18, `prd.md > Story 5.1`). It was a plain in-memory
    /// <c>SetField</c> through v1.17, so the layout the Welcome tour pitches as a second-monitor
    /// workflow was forgotten on every restart. <see cref="RestoreCompactModeAsync"/> is the read
    /// side; <c>MainWindow.OnLoaded</c> calls it.
    /// </para>
    /// </summary>
    public bool IsCompact
    {
        get => _isCompact;
        set
        {
            if (ApplyCompactMode(value))
            {
                // Fire-and-forget, the shape PersistIsSelectedAsync and PersistTagsAsync already
                // use: a settings write does not sit in front of a button click, and a write that
                // fails does not take back the flip the user just made.
                _ = PersistCompactModeAsync(value);
            }
        }
    }

    /// <summary>
    /// The in-memory half of the compact flip: the field plus every property that reads off it.
    /// Split out of the setter so <see cref="RestoreCompactModeAsync"/> can apply a value that came
    /// FROM settings without writing it straight back — a restore routed through the public setter
    /// would turn every launch into a settings write, and on an unwritable file into a logged
    /// failure the user never caused. Returns false when the value was already what it is.
    /// </summary>
    private bool ApplyCompactMode(bool compact)
    {
        if (!SetField(ref _isCompact, compact, nameof(IsCompact)))
        {
            return false;
        }

        OnPropertyChanged(nameof(CompactToggleLabel));
        OnPropertyChanged(nameof(CompactRows));
        OnPropertyChanged(nameof(HasCompactRows));
        OnPropertyChanged(nameof(MainAccount));
        OnPropertyChanged(nameof(CompactEmptyKind));
        RecomputeRobloxLine();
        return true;
    }

    /// <summary>
    /// Soft-failure shape, same as <see cref="PersistTagsAsync"/>: the window is already compact (or
    /// already expanded) by the time this runs, so a failed write costs the user the memory of the
    /// choice across a restart, not the choice itself. Logged rather than surfaced — the status-bar
    /// toggle has no message surface, and item 7 builds the Theme section's warning line, not this
    /// one.
    /// </summary>
    private async Task PersistCompactModeAsync(bool compact)
    {
        try
        {
            await _settings.SetCompactModeAsync(compact);
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Persisting compact mode ({Compact}) failed; it holds for this session only.", compact);
        }
    }

    /// <summary>
    /// Applies the persisted compact-mode preference at startup. Called by <c>MainWindow.OnLoaded</c>
    /// after <see cref="LoadAsync"/>, which is what drives the window geometry: MainWindow listens
    /// for <see cref="IsCompact"/>'s change notification and runs its <c>ApplyCompactState</c> off it.
    /// <para>
    /// A read failure leaves the window expanded rather than throwing. This runs on the load path,
    /// so an unreadable settings.json must cost a preference, not the window.
    /// </para>
    /// </summary>
    public async Task RestoreCompactModeAsync()
    {
        try
        {
            ApplyCompactMode(await _settings.GetCompactModeAsync());
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Reading the persisted compact-mode preference failed; opening expanded.");
        }
    }

    public string CompactToggleLabel => _isCompact ? Loc.Get("Shell_CompactToggle_Expand") : Loc.Get("Shell_CompactToggle_Compact");

    private string _accountFilter = string.Empty;
    /// <summary>
    /// Tag/name filter text bound to the filter box above the account list (v1.6.0, item 7b).
    /// On change, every account's <see cref="AccountSummary.IsFilteredOut"/> is recomputed via
    /// <see cref="AccountMatchesFilter"/> — the row container's Visibility binds to that flag, so
    /// the underlying <see cref="Accounts"/> collection and its order are NEVER touched (this is
    /// what keeps drag-to-reorder index math intact, vs a CollectionViewSource filter). While a
    /// filter is active (<see cref="IsFilterActive"/>) the drag handlers no-op, so filtering and
    /// reordering can't fight each other.
    /// </summary>
    public string AccountFilter
    {
        get => _accountFilter;
        set
        {
            if (SetField(ref _accountFilter, value))
            {
                OnPropertyChanged(nameof(IsFilterActive));
                ApplyFilter();
            }
        }
    }

    /// <summary>
    /// True when a non-empty filter is in effect. The drag-reorder handlers read this to disable
    /// reordering while filtered (clearing the filter restores it). v1.6.0.
    /// </summary>
    public bool IsFilterActive => !string.IsNullOrWhiteSpace(_accountFilter);

    /// <summary>
    /// Recompute <see cref="AccountSummary.IsFilteredOut"/> for every account against the current
    /// <see cref="AccountFilter"/>. Empty/whitespace filter clears the flag on all rows. Called on
    /// every filter change and after the account list (re)loads. v1.6.0.
    /// </summary>
    private void ApplyFilter()
    {
        foreach (var summary in Accounts)
        {
            summary.IsFilteredOut = !AccountMatchesFilter(summary.Tags, summary.RenderName, _accountFilter);
        }
    }

    /// <summary>Account designated as the user's main, if any. Used by the compact-mode CTA + tray hooks.</summary>
    public AccountSummary? MainAccount => Accounts.FirstOrDefault(a => a.IsMain);

    /// <summary>Subset of accounts shown in compact mode — only ones currently running or launching.</summary>
    public IEnumerable<AccountSummary> CompactRows =>
        Accounts.Where(a => a.IsRunning || a.IsLaunching);

    public bool HasCompactRows => CompactRows.Any();

    /// <summary>
    /// Empty-state for compact mode. Three discrete states keep the empty area from looking broken:
    ///   <c>StartMain</c> — main is set, idle: show "Start [Username]" CTA.
    ///   <c>NoMainPicked</c> — accounts exist but none is main: show "Pick a main →" hint.
    ///   <c>NoAccounts</c> — no accounts saved at all: show "+ Add your first account" CTA.
    /// </summary>
    public CompactEmptyState CompactEmptyKind
    {
        get
        {
            if (Accounts.Count == 0) return CompactEmptyState.NoAccounts;
            return MainAccount is null ? CompactEmptyState.NoMainPicked : CompactEmptyState.StartMain;
        }
    }

    /// <summary>How many tracked Roblox client processes are currently alive.</summary>
    public int LiveProcessCount
    {
        get => _liveProcessCount;
        private set
        {
            if (SetField(ref _liveProcessCount, value))
            {
                OnPropertyChanged(nameof(LiveProcessSummary));
            }
        }
    }

    /// <summary>
    /// Footer text — e.g. "6 Roblox clients running · 16.2 GB" (F-080). The total is what a
    /// multi-client user needs in order to decide whether another alt fits, and until now it lived
    /// nowhere in the app.
    /// </summary>
    public string LiveProcessSummary =>
        MemoryChipFormatter.FormatFooter(_liveProcessCount, _aggregateClientBytes, _belowReserve);

    /// <summary>Sum of every readable client's private bytes, from the watchdog's latest sample.</summary>
    private long _aggregateClientBytes;

    /// <summary>Machine is already past the reserve — see MemoryPressureSnapshot.BelowReserve.</summary>
    private bool _belowReserve;

    public string StatusBanner
    {
        get => _statusBanner;
        set => SetField(ref _statusBanner, value);
    }

    /// <summary>
    /// Passive idle-summary strip text — e.g. "2 accounts idle &gt; 15m". Empty when nothing is
    /// past the warn threshold (the strip collapses on empty, mirroring StatusBanner). Refreshed
    /// on the same 30s ticker cadence that drives the row relative-time refresh. v1.8.
    /// </summary>
    public string IdleSummaryText
    {
        get => _idleSummaryText;
        private set => SetField(ref _idleSummaryText, value);
    }

    /// <summary>
    /// True when Bloxstrap is the registered <c>roblox-player</c> handler AND the user has
    /// not yet dismissed the warning. The MainWindow XAML binds a yellow banner to this.
    /// Resolves to false silently when registry access is denied — no scary error to the user.
    /// </summary>
    public bool BloxstrapWarningVisible
    {
        get => _bloxstrapWarningVisible;
        private set => SetField(ref _bloxstrapWarningVisible, value);
    }

    public bool IsBusy
    {
        get => _isBusy;
        set => SetField(ref _isBusy, value);
    }

    /// <summary>
    /// True while a batch is holding for a pending Roblox update to land on the first client
    /// (v1.7.0 install-deferral pre-warm). The seam item 5 binds the "Roblox is updating — hold on"
    /// UX to; this item only sets/clears the flag (and a plain status line) around the pre-warm
    /// wait. False on the no-update / strap paths — those never enter the wait. Spec
    /// §"Components > 4. Updating-UX".
    /// </summary>
    public bool RobloxUpdating
    {
        get => _robloxUpdating;
        private set
        {
            if (SetField(ref _robloxUpdating, value))
            {
                RecomputeRobloxLine();
            }
        }
    }

    private bool _alwaysShowRecycle;

    /// <summary>
    /// True when Recycle should ride every running row rather than appearing only under a latched
    /// memory warning (opt-in, Preferences). Bound by both row templates; see
    /// <see cref="IAppSettings.GetAlwaysShowRecycleAsync"/> for why the option exists.
    /// </summary>
    public bool AlwaysShowRecycle
    {
        get => _alwaysShowRecycle;
        set => SetField(ref _alwaysShowRecycle, value);
    }

    private readonly TaskCompletionSource _accountsLoaded = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>
    /// True once <see cref="LoadAsync"/> has read the saved accounts for the first time (#243). The
    /// plugin pipe binds before the main window loads, so a plugin can call in while
    /// <see cref="AccountsSnapshot"/> is still empty for that reason alone; the field report had an
    /// agent told "Known accounts: (none)" a minute before all three came back. Set on the corrupt-
    /// store path too: that roster is genuinely empty, and waiting would not change the answer.
    /// </summary>
    public bool AccountsLoaded => _accountsLoaded.Task.IsCompleted;

    /// <summary>Completes when <see cref="AccountsLoaded"/> becomes true.</summary>
    public Task WhenAccountsLoaded => _accountsLoaded.Task;

    /// <summary>
    /// The whole startup load <c>MainWindow.OnLoaded</c> runs (rows, compact mode, saved placement), as one
    /// call that never throws. <c>OnLoaded</c> is an <c>async void</c> handler, so an exception out of it
    /// would reach the dispatcher and end the app on every start; this is where the handler's await ends
    /// instead, and it is what a test can drive. Returns the saved window placement, or null.
    /// </summary>
    internal async Task<Core.WindowPlacement?> RunStartupLoadAsync()
    {
        try
        {
            await LoadAsync();

            // v1.18 — compact mode is sticky. Restored after LoadAsync so the rows the compact
            // strip renders already exist, and before the welcome dialog, which blocks.
            await RestoreCompactModeAsync();

            // F-060. After the compact restore, which also moves the geometry.
            return await LoadWindowPlacementAsync();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _log.LogError(ex, "Startup load failed ({ExceptionType}); the window opens as it is.", ex.GetType().Name);
            return null;
        }
    }

    /// <summary>Loads accounts + games from disk. Called once at MainWindow load.</summary>
    public async Task LoadAsync()
    {
        try
        {
            // A load that works takes the failure notice down; a failed one puts it back below.
            AccountsLoadFailedText = string.Empty;
            var accounts = await _accountStore.ListAsync();
            ShowAccountRows(accounts);
            await PrimeLastPlayedAsync();
        }
        catch (AccountStoreCorruptException)
        {
            ShowDpapiCorruptModal();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Last line of defence: a store that fails in a way nobody planned (a wrong-shape file that
            // slipped past its guard) must not stop the window loading. The list stays as it is, and
            // nothing here can write it back: the account store is the only writer and every write it
            // makes starts with its own fresh read, which fails the same way and aborts before any save
            // (and AccountStore only overwrites its backup after a read it judged good). The view
            // model holds no copy of the vault to persist.
            _log.LogError(ex, "Loading the saved accounts failed ({ExceptionType}); the list stays empty for this session and the vault file is untouched.", ex.GetType().Name);
            // To the user an empty list reads as "every account is gone", so say what happened.
            AccountsLoadFailedText = Loc.Get("Shell_Msg_AccountsNotRead");
        }
        finally
        {
            // After the rows are in, so a plugin released by this never reads a half-filled list.
            _accountsLoaded.TrySetResult();
        }

        // Re-apply any active filter against the freshly-loaded rows so a reload (e.g. after the
        // Games dialog closes) doesn't surface filtered-out rows. No-op when the filter is empty.
        ApplyFilter();

        // Read the dismissed FPS-cap signature here (not the ctor's fire-and-forget pattern used
        // by InitializeBloxstrapWarningAsync) so it is guaranteed to land before the very first
        // RefreshFpsCapWarning() call below -- LoadAsync is genuinely awaited by MainWindow before
        // first paint, so this can't race the way a fire-and-forget ctor read could.
        // Each read below is a preference or a list that costs a feature, not the window, when it fails.
        try
        {
            _dismissedFpsCapSignature = await _settings.GetDismissedFpsCapWarningSignatureAsync();
            RefreshFpsCapWarning();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _log.LogWarning(ex, "Reading the dismissed FPS-cap warning failed ({ExceptionType}); continuing with defaults.", ex.GetType().Name);
        }

        // Same reasoning as the read above — awaited before first paint, so the rows never flash
        // the wrong Recycle visibility. Preferences writes both the setting and this flag.
        try
        {
            AlwaysShowRecycle = await _settings.GetAlwaysShowRecycleAsync();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _log.LogWarning(ex, "Reading the always-show-Recycle preference failed ({ExceptionType}); continuing with defaults.", ex.GetType().Name);
        }

        try
        {
            await ReloadGamesAsync();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _log.LogWarning(ex, "Loading the saved games failed ({ExceptionType}); the game list stays as it was.", ex.GetType().Name);
        }
        OnPropertyChanged(nameof(MainAccount));
        OnPropertyChanged(nameof(CompactEmptyKind));
        OnPropertyChanged(nameof(CompactRows));
        OnPropertyChanged(nameof(HasCompactRows));
        RelayCommand.RaiseCanExecuteChanged();

        // v1.5.0 — start the presence poll loop now that Accounts is populated, so the first
        // tick has targets. Start() is idempotent (no-op if already running), so the repeated
        // LoadAsync calls on Games-dialog close don't spin up a second loop. Accounts that get
        // their RobloxUserId backfilled after this point reach the poll snapshot only because the
        // backfill raises AccountUserIdResolved and ApplyUserIdResolved sets the live row's id (the
        // provider re-reads AccountsSnapshot every tick, but the backfill itself writes the store
        // only; the old "enter the poll snapshot automatically" was wrong until v1.36).
        try
        {
            _presenceService.Start();
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Starting the presence poll failed ({ExceptionType}); presence stays off until the next load.", ex.GetType().Name);
        }
    }

    private readonly SemaphoreSlim _reloadGamesGate = new(1, 1);

    /// <summary>
    /// Reload <see cref="AvailableGames"/> from the favorites store and re-sync each account's
    /// <see cref="AccountSummary.SelectedGame"/> -- preserve current selection if still present,
    /// else fall back to the favorites default. Called on initial load + after the Games dialog
    /// closes (since the user may have added / removed / set-default'd a game). Serialized: the
    /// DefaultChanged handler fires a fire-and-forget reload that must not race an explicit one --
    /// two concurrent AvailableGames/WidgetGames rebuilds corrupt the collection (NRE mid-rebuild),
    /// which bites off-thread in unit tests where there is no UI dispatcher to serialize them.
    /// </summary>
    public async Task ReloadGamesAsync()
    {
        await _reloadGamesGate.WaitAsync();
        try
        {
            await ReloadGamesCoreAsync();
        }
        finally
        {
            _reloadGamesGate.Release();
        }
    }

    private async Task ReloadGamesCoreAsync()
    {
        var games = await _favorites.ListAsync();
        var privateServers = await _privateServerStore.ListAsync();
        AvailableGames.Clear();
        WidgetGames.Clear();
        foreach (var game in games)
        {
            AvailableGames.Add(game);
            WidgetGames.Add(game); // widget dropdown excludes the sentinel entirely
        }
        // Saved private servers join the per-account dropdown as FavoriteGame-shaped entries
        // carrying the PS code/kind + stable PS Id (v1.6.0). They render with the server's
        // RenderName so renames show, plus a "(private server)" suffix drawn by the row picker's item template. NOT
        // added to WidgetGames — the default-game widget is for games, not one-off PS launches
        // (same exclusion the JoinByLink sentinel gets).
        foreach (var server in privateServers)
        {
            AvailableGames.Add(ToFavoriteEntry(server));
        }
        // Sentinel entry users click to open the Join-by-link modal. Lives at the bottom of the
        // dropdown so accidental clicks are unlikely. NOT added to WidgetGames — the widget is for
        // setting the default game, not for one-off launches.
        AvailableGames.Add(JoinByLinkSentinel);

        // Default is the game explicitly marked default — no silent first-game fallback.
        // Null is a real state: no default -> Launch As opens Roblox home.
        var defaultGame = AvailableGames.FirstOrDefault(g => g.IsDefault && !IsJoinByLinkSentinel(g) && !g.IsPrivateServer);
        foreach (var account in Accounts)
        {
            account.SelectedGame = FindMatchingEntry(account.SelectedGame) ?? defaultGame;
        }

        // Keep the widget readout in lockstep with what the store thinks. INPC fires for
        // DefaultGameDisplay are coupled via CurrentDefaultGame's setter.
        CurrentDefaultGame = defaultGame;
    }

    /// <summary>
    /// Project a <see cref="SavedPrivateServer"/> into the <see cref="FavoriteGame"/> shape the
    /// per-account dropdown consumes. Carries the PS code/kind (for launch) + the stable PS Id
    /// (for re-sync matching and in-dropdown rename routing). v1.6.0.
    /// </summary>
    private static FavoriteGame ToFavoriteEntry(SavedPrivateServer server) => new(
        PlaceId: server.PlaceId,
        UniverseId: 0,
        Name: server.Name,
        ThumbnailUrl: server.ThumbnailUrl,
        IsDefault: false,
        AddedAt: server.AddedAt,
        LocalName: server.LocalName,
        PrivateServerCode: server.Code,
        PrivateServerCodeKind: server.CodeKind,
        PrivateServerId: server.Id);

    /// <summary>
    /// Re-sync a row's prior selection to the freshly-rebuilt <see cref="AvailableGames"/> list.
    /// PS entries match by stable PS Id (a PS can share a placeId with a favorite game OR with
    /// another PS, so placeId alone collides); game entries match by placeId. The sentinel never
    /// re-syncs. Returns null when the prior selection is gone, so the caller falls back to the
    /// default game. v1.6.0.
    /// </summary>
    private FavoriteGame? FindMatchingEntry(FavoriteGame? prior)
    {
        if (prior is null || IsJoinByLinkSentinel(prior))
        {
            return null;
        }

        if (prior.IsPrivateServer)
        {
            return AvailableGames.FirstOrDefault(g => g.IsPrivateServer && g.PrivateServerId == prior.PrivateServerId);
        }

        return AvailableGames.FirstOrDefault(g =>
            !IsJoinByLinkSentinel(g) && !g.IsPrivateServer && g.PlaceId == prior.PlaceId);
    }

    /// <summary>
    /// Translate any of Roblox's three private-server URL forms — share URL with privateServerLinkCode,
    /// already-resolved launcher URL with accessCode, or the newer <c>roblox.com/share?code=X&amp;type=Server</c>
    /// share token — into a concrete <see cref="LaunchTarget"/>. The first two are pure-string parses
    /// via <see cref="LaunchTarget.FromUrl"/>; the share-token form requires an authenticated API call
    /// against Roblox's resolve-link endpoint, so this method needs an account cookie. We pick any
    /// non-expired account for the resolution call — Roblox's API doesn't care which user asks; it
    /// just needs a valid session. The resulting linkCode goes through normal launch as
    /// <see cref="PrivateServerCodeKind.LinkCode"/>. Returns null if every form fails or no account
    /// is available to resolve a share token.
    /// </summary>
    public async Task<LaunchTarget?> ResolveShareUrlAsync(string url, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return null;
        }

        // First: the cheap sync paths (existing share-link form + already-resolved launcher form).
        var direct = LaunchTarget.FromUrl(url);
        if (direct is not null)
        {
            return direct;
        }

        // Second: the newer roblox.com/share?code=X&type=Y form. Needs a Roblox API call to
        // resolve the opaque code into a real (placeId, linkCode) pair.
        if (!LaunchTarget.TryParseShareLink(url, out var code, out var linkType))
        {
            return null;
        }
        if (!string.Equals(linkType, "Server", StringComparison.OrdinalIgnoreCase))
        {
            // Non-server share tokens (Game / Profile / etc.) aren't useful for launching as a
            // private server — bail rather than silently launch into something else.
            return null;
        }

        var resolverAccount = Accounts.FirstOrDefault(a => !a.SessionExpired);
        if (resolverAccount is null)
        {
            _log.LogInformation("No non-expired account available to resolve share token; skipping.");
            return null;
        }

        string cookie;
        try
        {
            cookie = await _accountStore.RetrieveCookieAsync(resolverAccount.Id).ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            _log.LogDebug(ex, "RetrieveCookieAsync failed during share-link resolution.");
            return null;
        }

        try
        {
            var resolution = await _api.ResolveShareLinkAsync(cookie, code, "Server").ConfigureAwait(true);
            if (resolution is null || resolution.PlaceId <= 0 || string.IsNullOrEmpty(resolution.LinkCode))
            {
                _log.LogInformation("Roblox share-link resolve returned no usable server data for code {Code}.", code);
                return null;
            }
            return new LaunchTarget.PrivateServer(resolution.PlaceId, resolution.LinkCode, PrivateServerCodeKind.LinkCode);
        }
        catch (CookieExpiredException)
        {
            // The resolver's cookie expired between our last validation and now. Mark it.
            resolverAccount.SessionExpired = true;
            return null;
        }
        catch (Exception ex)
        {
            _log.LogDebug(ex, "ResolveShareLinkAsync threw for code {Code}.", code);
            return null;
        }
    }

    /// <summary>
    /// Fires the remote compat fetch + version-drift check and puts what it found on the Roblox line.
    /// Best-effort; a failure says nothing. Called by App.OnStartup after the main window is loaded.
    /// </summary>
    public async Task LoadCompatBannerAsync()
    {
        CompatDrift? found = null;
        try
        {
            var result = await _compatChecker.CheckAsync();
            found = result is { HasDrift: true, Drift: { } drift } ? drift : null;
        }
        catch (Exception ex)
        {
            _log.LogDebug(ex, "Compat check failed; saying nothing.");
        }

        _ui.Invoke(() =>
        {
            // A client may have joined on this version while the feed was being read.
            _compatDrift = found is not null && IsSeenWorking(found) ? null : found;
            RecomputeRobloxLine();
        });
    }

    /// <summary>The Roblox version a launch would run now; tests supply their own.</summary>
    internal Func<Version?> RobloxVersionRead { get; set; } = ROROROblox.Core.KnownIssues.RunningRobloxVersion.Read;

    private bool IsSeenWorking(CompatDrift drift) =>
        drift.Direction == CompatDriftDirection.UpdatedTo
        && _seenWorking?.Read() is { } seen
        && ROROROblox.Core.KnownIssues.RobloxVersion.TryParseInstalled(drift.InstalledVersion, out var installed)
        && installed <= seen;

    /// <summary>
    /// This client joined a game: the version it was started on works on this PC. Recorded once a client,
    /// and the drift sentence goes when the record covers it. UI thread only.
    /// </summary>
    private void RecordSeenWorking(Guid accountId, int pid)
    {
        if (_seenWorking is null || !_versionAtAttach.TryGetValue(accountId, out var attached) || attached.Pid != pid) return;
        _versionAtAttach.Remove(accountId);

        // The strap started that client, on a version it manages: it says nothing about Roblox's install.
        if (StrapHandlesLaunches()) return;

        _seenWorking.Record(attached.Version);
        if (_compatDrift is { } drift && IsSeenWorking(drift))
        {
            _compatDrift = null;
            RecomputeRobloxLine();
        }
    }

    /// <summary>Bloxstrap or Fishstrap owns the handler, asked now. Unreadable reads as no strap.</summary>
    private bool StrapHandlesLaunches()
    {
        try
        {
            return _bloxstrapDetector.IsStrapHandlingLaunches();
        }
        catch (Exception ex)
        {
            _log.LogDebug(ex, "The strap check threw; treating it as no strap.");
            return false;
        }
    }

    /// <summary>
    /// Background pass that validates every saved cookie against Roblox's authenticated-user
    /// endpoint. Marks expired sessions yellow proactively so the user doesn't discover them
    /// only when Launch As fails. Runs sequentially with a 350 ms gap between requests so we
    /// don't hammer auth on startup. Skips accounts already running (their cookie just worked).
    /// </summary>
    public async Task ValidateSessionsAsync(CancellationToken ct = default)
    {
        var snapshot = Accounts.ToList();
        if (snapshot.Count == 0)
        {
            return;
        }
        _log.LogInformation("Validating {Count} stored sessions in background.", snapshot.Count);

        foreach (var summary in snapshot)
        {
            if (ct.IsCancellationRequested) return;
            if (summary.IsRunning) continue;

            string cookie;
            try
            {
                cookie = await _accountStore.RetrieveCookieAsync(summary.Id).ConfigureAwait(true);
            }
            catch (AccountStoreCorruptException)
            {
                // Don't show the modal here — first launch attempt will surface it cleanly.
                _log.LogWarning("AccountStore corrupt during session validation; aborting pass.");
                return;
            }
            catch (Exception ex)
            {
                _log.LogDebug(ex, "RetrieveCookieAsync failed for {AccountId}; skipping.", summary.Id);
                continue;
            }

            try
            {
                var profile = await _api.GetUserProfileAsync(cookie).ConfigureAwait(true);
                summary.SessionExpired = false;
                summary.RobloxUserId = profile.UserId; // cache for the Friends modal
                // Cycle 5: persist so a restart doesn't lose the resolved userId.
                // Soft-fail — persist failure must not bubble to the validation flow.
                try
                {
                    await _accountStore.UpdateRobloxUserIdAsync(summary.Id, profile.UserId).ConfigureAwait(true);
                }
                catch (Exception persistEx)
                {
                    _log.LogDebug(persistEx, "Couldn't persist RobloxUserId for {AccountId} (validation pass); will retry on next resolution.", summary.Id);
                }
            }
            catch (CookieExpiredException)
            {
                _log.LogInformation("Session for {AccountId} ({Name}) is expired.", summary.Id, summary.DisplayName);
                summary.SessionExpired = true;
            }
            catch (Exception ex)
            {
                // Network failure / 5xx — leave the session badge alone. Don't false-alarm yellow
                // on a flaky DNS lookup.
                _log.LogDebug(ex, "Validation transient failure for {AccountId}; leaving state.", summary.Id);
            }

            try
            {
                await Task.Delay(TimeSpan.FromMilliseconds(350), ct).ConfigureAwait(true);
            }
            catch (TaskCanceledException)
            {
                return;
            }
        }

        var expired = snapshot.Count(s => s.SessionExpired);
        if (expired > 0)
        {
            StatusBanner = Loc.Plural("Shell_Msg_SessionsExpired", expired);
        }
    }

    // Internal for MainViewModelTests, the same way ReauthenticateAsync is: the RelayCommand
    // wrapper discards the Task.
    internal async Task AddAccountAsync()
    {
        IsBusy = true;
        try
        {
            var captured = await _cookieCapture.CaptureAsync();
            switch (captured)
            {
                case CookieCaptureResult.Success success:
                    await CompleteAddAsync(success);
                    break;
                case CookieCaptureResult.Cancelled:
                    return;
                case CookieCaptureResult.Failed { Kind: CookieCaptureFailureKind.WebView2RuntimeMissing or CookieCaptureFailureKind.WebView2InitFailed }:
                    ShowWebView2NotInstalledModal();
                    break;
                case CookieCaptureResult.Failed failed:
                    StatusBanner = CoreMessageCatalog.For(failed);
                    break;
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task CompleteAddAsync(CookieCaptureResult.Success captured)
    {
        // 2026-11-10: the same Roblox account, added again. A second row would sign the first one
        // out on launch, and a one-account user would read that as multi-instance not working. The
        // person did just sign in as that account, so the login refreshes the row they already
        // have (exactly what Re-authenticate does) and the banner says how to get a second client.
        // Only a known user id can match: a row saved before ids were recorded is never guessed at
        // by name, because a wrong match hands one account's session to another row.
        var alreadySaved = Accounts.FirstOrDefault(a => a.RobloxUserId == captured.UserId);
        if (alreadySaved is not null)
        {
            await _accountStore.UpdateCookieAsync(alreadySaved.Id, captured.Cookie);
            alreadySaved.SessionExpired = false;
            alreadySaved.StatusText = Loc.Get("Shell_Status_Reauthenticated");
            _log.LogInformation(
                "Add account captured {AccountId}, which is already saved; refreshed its sign-in instead of adding a second row.",
                alreadySaved.Id);
            StatusBanner = Loc.Format("Shell_Msg_AlreadySaved", alreadySaved.RenderName);
            return;
        }

        string avatarUrl = string.Empty;
        try
        {
            avatarUrl = await _api.GetAvatarHeadshotUrlAsync(captured.UserId);
        }
        catch (Exception ex)
        {
            // Avatar fetch is best-effort — the row still works without an image.
            _log.LogDebug(ex, "Avatar fetch failed for new account {UserId}.", captured.UserId);
        }

        var account = await _accountStore.AddAsync(captured.Username, avatarUrl, captured.Cookie);
        var summary = new AccountSummary(account) { RobloxUserId = captured.UserId };
        // Cycle 5: persist the userId from cookie capture so the next session has it without
        // any API call. AddAsync doesn't take a userId parameter; this is a follow-up write.
        // Soft-fail — persist failure must not bubble to the add flow's success banner.
        try
        {
            await _accountStore.UpdateRobloxUserIdAsync(account.Id, captured.UserId).ConfigureAwait(true);
        }
        catch (Exception persistEx)
        {
            _log.LogDebug(persistEx, "Couldn't persist RobloxUserId for newly-added {AccountId}; will retry on next resolution.", account.Id);
        }
        WireAccountSummary(summary);
        Accounts.Insert(0, summary);
        if (Accounts.Count == 1 && summary.Panel is { } firstPanel) firstPanel.IsExpanded = true; // a one-account install opens on its panel
        RefreshFpsCapWarning();
        _log.LogInformation("Added account {AccountId} ({Username}, userId {UserId}, isMain={IsMain})",
            account.Id, captured.Username, captured.UserId, account.IsMain);
        // Streamer-mode-aware: summary is already wired to the identity provider above, so
        // RenderName returns the fake per-account name while active — same masking as every
        // other visible surface (spec streamer-mode leak fix). The WebView login itself already
        // showed the real Roblox account, but this StatusBanner is a RORORO-owned surface and
        // must not re-print the real name once masking is live.
        StatusBanner = account.IsMain
            ? Loc.Format("Shell_Msg_AddedMain", summary.RenderName)
            : Loc.Format("Shell_Msg_Added", summary.RenderName);
        OnPropertyChanged(nameof(MainAccount));
        OnPropertyChanged(nameof(CompactEmptyKind));
        RelayCommand.RaiseCanExecuteChanged();
    }

    /// <summary>
    /// Plugin-host seam: launch a specific account into a resolved target. A plugin can't answer
    /// the flagged-launch dialog, so this always runs in <see cref="FlaggedLaunchMode.Refuse"/> —
    /// a flagged account either follows the main (or the caller's already-resolved follow target)
    /// or the launch is refused outright. <see cref="FlaggedLaunchPrompt"/> is never reached from
    /// this path.
    /// </summary>
    internal Task LaunchAccountForPluginAsync(AccountSummary summary, LaunchTarget target)
        => LaunchAccountAsync(summary, OneWindowMode.Refuse, overrideTarget: target, flaggedMode: FlaggedLaunchMode.Refuse);

    /// <summary>Plugin-host seam: read-only access to the saved private-server store.</summary>
    internal IPrivateServerStore PrivateServerStoreForPlugin => _privateServerStore;

    /// <summary>
    /// Plugin-host seam: the same <see cref="Core.IUiDispatcher"/> this view model marshals its own
    /// UI mutations through (<c>_ui</c>). <see cref="Core.IUiDispatcher.Invoke"/> blocks the calling
    /// thread until the marshaled action has actually run — unlike a raw
    /// <c>Application.Current?.Dispatcher.InvokeAsync(...)</c>, which queues and returns immediately.
    /// A plugin-launch adapter that needs a launch to have STARTED (so <c>IsLaunching</c> is already
    /// true) before its own RPC returns must dispatch through here, not through
    /// <see cref="Application.Current"/> directly. See <c>MainViewModelLaunchInvokerAdapter</c>.
    /// </summary>
    internal Core.IUiDispatcher UiDispatcher => _ui;

    /// <summary>
    /// A Discord join request landed — either the in-client Join button or the
    /// <c>roblox-rororo:</c> OS protocol handler; <paramref name="origin"/> says which.
    /// <paramref name="confirm"/> is injected so the decision is testable without showing a window.
    /// <para>
    /// <b>Fix round 2 — confirm is gated on ORIGIN, not just destination.</b> A private-server
    /// target always confirms, regardless of origin: Roblox checks permission server-side, so
    /// someone not on that server's list gets bounced, and saying so up front beats a mystery
    /// failure. Separately, ANY <see cref="JoinOrigin.UriHandler"/> join confirms even for a public
    /// server — the reason is origin, not destination risk. A <see cref="JoinOrigin.DiscordClient"/>
    /// join can only fire after the user turned Join on and a friend received a secret RoRoRo
    /// deliberately published; a <c>roblox-rororo:</c> URI can be triggered by any local process,
    /// <c>.url</c> file, or browser navigation, and nothing in it proves Discord sent it. The two
    /// prompts are deliberately different copy (see the two branches below) — never collapsed into
    /// one message, and never shown twice when both conditions hold (a private-server target from
    /// the URI handler still shows exactly one prompt: the private-server one, since it already
    /// carries the stronger "may be denied entry" warning).
    /// </para>
    /// <para>
    /// The row is picked BEFORE the confirm decision (a change from the pre-round-2 shape) because
    /// the URI-origin prompt has to name the account that's about to launch — see the confirm
    /// message below. It uses <see cref="AccountSummary.RenderName"/>, never <c>DisplayName</c>:
    /// streamer mode has to hold outbound, and a modal is outbound. One side effect: if there is
    /// nothing to launch with at all, this now returns the "nothing to join with" outcome without
    /// ever showing a confirm dialog, instead of showing one first and only then discovering there
    /// was nowhere to launch — a behavior improvement, not a regression any existing test depended on.
    /// </para>
    /// <para>
    /// <b>Must be called on the UI thread</b> — it reads the UI-bound <see cref="Accounts"/>
    /// collection, sets <see cref="StatusBanner"/>, and reaches <see cref="LaunchAccountAsync"/>,
    /// none of which tolerate a foreign thread. The two inbound paths differ on whether that's
    /// already true by the time they raise:
    /// <list type="bullet">
    ///   <item><c>App.JoinRequested</c> (the <c>roblox-rororo:</c> URI relay + cold start,
    ///   <see cref="JoinOrigin.UriHandler"/>) is safe as-is — <c>SingleInstanceGuard</c> raises its
    ///   relay inside <c>mainWindow.Dispatcher.Invoke</c>, and the cold-start path runs from
    ///   <c>OnStartup</c>, itself on the UI thread. No extra dispatch needed at the call site.</item>
    ///   <item><see cref="DiscordPresenceService.JoinRequested"/> (the in-client Join button,
    ///   <see cref="JoinOrigin.DiscordClient"/>) is NOT marshaled anywhere in its chain — Lachee's
    ///   <c>OnJoin</c> fires on its own background RPC thread, <c>LacheeDiscordRpcClientAdapter.SafeInvoke</c>
    ///   only try/catches, and <c>DiscordPresenceService.OnJoinRequested</c> forwards synchronously
    ///   on that same thread. Whoever subscribes this path MUST marshal onto the UI thread (e.g.
    ///   <c>Application.Current.Dispatcher.Invoke</c>) before calling this method — this is the
    ///   steady-state Join path (RoRoRo already running, Discord connected), so skipping the
    ///   dispatch here is not a rare-edge risk, it's the common crash.</item>
    /// </list>
    /// </para>
    /// </summary>
    internal async Task<bool> HandleDiscordJoinAsync(LaunchTarget target, JoinOrigin origin, Func<string, bool> confirm)
    {
        ArgumentNullException.ThrowIfNull(target);

        // Idle-first, then any non-expired account — but never a row mid-launch (IsLaunching),
        // so an inbound join can't double-launch a row that's already in flight. When nothing is
        // idle, the fallback CAN land on an already-running account: Roblox enforces one session
        // per account server-side, so this takes over (kicks) that account's live session rather
        // than silently failing. Accepted tradeoff — the plan chose "join always finds a seat"
        // over "join can be a no-op" — but it must not be a SILENT takeover, hence the distinct
        // banner below.
        var row = Accounts.FirstOrDefault(a => !a.SessionExpired && !a.IsRunning && !a.IsLaunching)
                  ?? Accounts.FirstOrDefault(a => !a.SessionExpired && !a.IsLaunching);
        if (row is null)
        {
            StatusBanner = Loc.Get("Shell_Msg_NothingToJoin");
            return false;
        }

        var isPrivateServer = target is LaunchTarget.PrivateServer;
        if (isPrivateServer || origin == JoinOrigin.UriHandler)
        {
            // FIX 8 (final whole-branch review, 2026-08-03): row.IsRunning is already known here —
            // the row is chosen above, before this decision. When it's true, the join is about to
            // kick that account's live session; the confirm prompt says so up front rather than the
            // user only learning it from the StatusBanner AFTER already agreeing to something else.
            // The banner below still fires post-confirm — this is additive, not a replacement.
            var takeoverClause = row.IsRunning
                ? Loc.Format("Shell_Msg_TakeoverClause", row.RenderName)
                : string.Empty;
            var message = isPrivateServer
                ? Loc.Format("Shell_Msg_JoinPrivateConfirm", takeoverClause)
                : Loc.Format("Shell_Msg_JoinUriConfirm", row.RenderName, takeoverClause);
            if (!confirm(message))
            {
                return false;
            }
        }

        var takingOverRunningAccount = row.IsRunning;
        if (takingOverRunningAccount)
        {
            StatusBanner = Loc.Format("Shell_Msg_JoiningViaTakeover", row.RenderName);
        }

        await LaunchAccountAsync(row, OneWindowMode.Ask, overrideTarget: target).ConfigureAwait(true);
        return true;
    }

    /// <summary>The account is no longer waiting on the one-window state: its row stops saying it was not
    /// launched. A row that says something newer keeps it.</summary>
    private void LeaveOneWindowWait(Guid accountId)
    {
        if (_waitingForOneWindowLogged.Remove(accountId)
            && Accounts.FirstOrDefault(a => a.Id == accountId) is { } row
            && row.StatusText == Loc.Get("OneWindow_RowHeld"))
        {
            row.StatusText = string.Empty;
        }
    }

    private void LogOneWindowRefusal(Guid accountId, OneWindowReason reason)
        => _log.LogInformation("Launch for {AccountId} not sent: one-window state ({Reason}); automatic launches are refused.",
            accountId, reason);

    /// <summary>
    /// The one-window rule on this moment's inputs: the tray's state, who holds the singleton name, and how
    /// many Roblox clients have a window (<paramref name="excludePid"/> left out when it is not 0). Every
    /// launch path reads them here. Synchronous: a process listing, no network and no await.
    /// </summary>
    internal OneWindowVerdict CheckOneWindow(LaunchOrigin origin, int excludePid = 0)
    {
        int windowed;
        try
        {
            windowed = _runningProbe.GetRunningPlayers()
                .Count(p => p.HasWindow && (excludePid == 0 || p.Pid != excludePid));
        }
        catch (Exception ex)
        {
            // A launch that would have worked is never refused on a count that could not be taken.
            _log.LogDebug(ex, "Counting open Roblox windows for the one-window check failed; counting none.");
            windowed = 0;
        }

        // Before the tray's first status the state is unknown, not Off: plugins start before it is painted,
        // with the lock possibly held, and an unknown state refuses nothing.
        return _trayStatusKnown
            ? OneWindowRule.Decide(_multiInstanceState, NameHolderProbe(), windowed, origin)
            : new OneWindowVerdict.Go();
    }

    /// <summary>The one-window question for one account: a person's launch, and a Recycle before its stop.</summary>
    private OneWindowOutcome AskForOneAccount(AccountSummary summary, OneWindowReason reason)
    {
        var answer = OneWindowPrompt(new OneWindowAsk(reason, [summary.RenderName], 1), OneWindowRecoveries());
        _log.LogInformation("One-window warning for {AccountId} ({Reason}): {Answer}", summary.Id, reason, answer);
        return answer;
    }

    /// <summary>The pid of this account's own client, 0 when none is tracked. A path that stops it before it
    /// relaunches leaves it out of the one-window count.</summary>
    private int OwnClientPid(Guid accountId)
        => _processTracker.Attached.TryGetValue(accountId, out var own) ? own.Pid : 0;

    /// <summary>
    /// Returns the launcher pid (<c>RobloxPlayerLauncher.exe</c>, from <see cref="LaunchResult.Started"/>)
    /// on success, 0 otherwise. Fire-and-forget from every OTHER caller's POV — the real player
    /// pid arrives later via <see cref="IRobloxProcessTracker.ProcessAttached"/> — but Task 8's
    /// <see cref="AccountRecycler"/> needs a definitive success/failure signal synchronously to
    /// decide whether it's safe to reset the memory-watchdog baseline, so this reports it directly
    /// rather than making the caller reverse-engineer success from mutated <see cref="AccountSummary"/>
    /// state.
    /// </summary>
    private async Task<int> LaunchAccountAsync(AccountSummary? summary, OneWindowMode oneWindow,
        LaunchTarget? overrideTarget = null, FlaggedLaunchMode flaggedMode = FlaggedLaunchMode.Ask,
        bool fromAutoRejoin = false, bool fromSignInReset = false, Action? onOneWindowRefused = null)
    {
        if (summary is null)
        {
            return 0;
        }

        if (!fromSignInReset && _signInState == SignInLineState.Resetting)
        {
            // Roblox's saved sign-in is being reset: every client is being ended and the file moved. A launch now
            // would be ended with them, or sign in against the old file. The reset's own relaunch is exempt.
            _log.LogInformation("Launch for {AccountId} not sent: Roblox's sign-in is being reset.", summary.Id);
            summary.StatusText = Loc.Get("RobloxLine_SignInResetting");
            return 0;
        }

        if (summary.SessionRefused)
        {
            // Roblox refused this account, RoRoRo waited, and it was refused again. A ticket request now
            // is one more refusal against the account, and the row already says to sign in again.
            _log.LogInformation("Launch for {AccountId} not sent: Roblox is refusing the account; it needs a fresh sign-in.", summary.Id);
            return 0;
        }

        if (!fromAutoRejoin)
        {
            // Somebody else is launching this row (the user, a batch, a plugin). Whatever comes of
            // it (started, failed, cancelled at the flagged dialog, refused), a relaunch auto-rejoin
            // still owes is superseded. Marshalled: plugin and recycle launches arrive off the UI
            // thread, and the pending set is UI-thread only.
            var launchingId = summary.Id;
            _ui.Invoke(() => _relaunchPending.Remove(launchingId));
        }

        // The one-window state (Multi-Instance not on, a game window open): this launch would go to the window
        // already there. Decided here, so a refusal leaves no "Launching" text, defender, stamp or handoff gate.
        if (oneWindow == OneWindowMode.Refuse
            && CheckOneWindow(LaunchOrigin.Automatic) is OneWindowVerdict.Refuse refused)
        {
            LogOneWindowRefusal(summary.Id, refused.Reason);
            summary.StatusText = Loc.Get("OneWindow_RowHeld");
            // A relaunch auto-rejoin owed is dropped, not held: nothing refused is retried on its own.
            var refusedId = summary.Id;
            _ui.Invoke(() => _relaunchPending.Remove(refusedId));
            onOneWindowRefused?.Invoke();
            return 0;
        }

        // A person's launch is told first. Recovered and Launch anyway go on; Cancel starts nothing.
        if (oneWindow == OneWindowMode.Ask && CheckOneWindow(LaunchOrigin.Person) is OneWindowVerdict.Ask asked)
        {
            if (AskForOneAccount(summary, asked.Reason) == OneWindowOutcome.Cancel)
            {
                summary.StatusText = string.Empty;
                return 0;
            }
        }

        summary.IsLaunching = true;
        summary.StatusText = Loc.Get("Shell_Status_Launching");
        OnPropertyChanged(nameof(CompactRows));
        OnPropertyChanged(nameof(HasCompactRows));
        // #309: the notice describes the last launch. A new attempt clears it; if Roblox's handoff is
        // still stale, this launch dies the same way within seconds and sets it again.
        _ui.Invoke(() =>
        {
            SetStaleHandoff(false);
            SetHandoffRefused(false);
        });
        // 1.42.2: set when this launch is on its way into a tray client; a launch that then never
        // starts must give the handoff gate back (EndHandoff in the finally below).
        var handoffArmed = false;
        var launchStarted = false;
        _log.LogInformation("Launching account {AccountId} ({DisplayName}) target={Target}",
            summary.Id, summary.DisplayName, overrideTarget?.GetType().Name ?? "from-row");
        try
        {
            LaunchTarget target = ResolveLaunchTarget(summary.SelectedGame, overrideTarget);

            // Spec rule 1: a JoinViaFriend account never joins directly on its own. Decided BEFORE
            // the cookie read and the appStorage defender below, so a cancelled or refused launch
            // leaves nothing behind (a defender armed for a launch that never happens would keep
            // stamping this account's identity for up to two minutes).
            var decision = DecideFlaggedLaunch(summary, target);
            switch (decision.Outcome)
            {
                case FlaggedLaunchOutcome.Direct:
                    break;
                case FlaggedLaunchOutcome.Follow:
                    target = decision.Target;
                    break;
                default:
                    if (flaggedMode == FlaggedLaunchMode.Refuse)
                    {
                        _log.LogInformation("Flagged-launch decision for {AccountId}: {Outcome}, refused", summary.Id, decision.Outcome);
                        summary.StatusText = string.Empty;
                        return 0;
                    }
                    var choice = FlaggedLaunchPrompt(new FlaggedLaunchAsk(
                        [summary.RenderName], MainAccount?.RenderName, JoinableFollowTargets(summary.Id)));
                    _log.LogInformation("Flagged-launch decision for {AccountId}: {Outcome}, chose {Choice}",
                        summary.Id, decision.Outcome, choice.GetType().Name);
                    switch (choice)
                    {
                        case FlaggedLaunchChoice.FollowAccount f:
                            target = new LaunchTarget.FollowFriend(f.UserId);
                            break;
                        case FlaggedLaunchChoice.JoinDirectly:
                            await ToggleJoinViaFriendAsync(summary); // clears the flag, persists, reverts on failure
                            if (summary.JoinViaFriend)
                            {
                                summary.StatusText = string.Empty;
                                return 0; // the save failed (StatusBanner says so); don't join directly
                            }
                            break;
                        default:
                            summary.StatusText = string.Empty;
                            return 0;
                    }
                    break;
            }
            _log.LogInformation("Flagged-launch decision for {AccountId}: {Outcome}, target={TargetKind}",
                summary.Id, decision.Outcome, target.GetType().Name);

            string cookie;
            try
            {
                cookie = await _accountStore.RetrieveCookieAsync(summary.Id);
            }
            catch (AccountStoreCorruptException)
            {
                ShowDpapiCorruptModal();
                return 0;
            }

            _log.LogInformation("Launch dispatch: id={Id} name={Name} robloxUserId={RobloxUserId} cookieFp={CookieFp}",
                summary.Id, summary.DisplayName, summary.RobloxUserId, CookieFp(cookie));
            RecordSignInDispatch(summary.Id, target);

            // Stamp identity into appStorage.json + defend it until the launched client
            // CONSUMES it (OnProcessAttached → NotifyConsumed → ~10s grace) rather than a
            // fixed window. The ~120s max cap is the install-delay upper bound: a Roblox
            // install box popping mid-launch can postpone the real RPB's first read of
            // appStorage.json well past the old 12s window, expiring the defense before
            // the identity is consumed → wrong account + captcha (v1.6.0 item 9).
            if (summary.RobloxUserId is { } userId)
            {
                var defender = new AppStorageDefender(
                    summary.DisplayName, summary.DisplayName, userId,
                    _log,
                    maxCap: TimeSpan.FromSeconds(120),
                    postAttachGrace: TimeSpan.FromSeconds(10),
                    appStoragePath: AppStoragePath);
                var accountId = summary.Id;
                lock (_defendersLock)
                {
                    _defendersByAccountId[accountId] = defender;
                }
                _ = defender.Completion.ContinueWith(
                    _ =>
                    {
                        lock (_defendersLock)
                        {
                            // Only remove if it's still the same defender — a newer launch
                            // for the same account may have replaced it (and the older one's
                            // Completion fires when its takeover cancels it).
                            if (_defendersByAccountId.TryGetValue(accountId, out var current)
                                && ReferenceEquals(current, defender))
                            {
                                _defendersByAccountId.Remove(accountId);
                            }
                        }
                        return defender.DisposeAsync().AsTask();
                    },
                    TaskScheduler.Default);
            }
            else
            {
                _log.LogWarning(
                    "Skipping appStorage defender for {Account} — RobloxUserId is null",
                    summary.DisplayName);
            }

            // Ensure a stable per-account browserTrackerId (v1.8.1 trust hygiene — followups
            // 2026-06-30 §6): a real client keeps one btid per account, so a fresh random one
            // per launch reads as a brand-new, unfamiliar client every time. Generate once,
            // persist, reuse for the account's lifetime. Soft-fail: a persist failure still
            // launches with the generated value (next launch just regenerates).
            if (summary.BrowserTrackerId is null)
            {
                var generated = Random.Shared.NextInt64(1_000_000_000_000, 9_999_999_999_999);
                try
                {
                    await _accountStore.UpdateBrowserTrackerIdAsync(summary.Id, generated);
                }
                catch (Exception ex)
                {
                    _log.LogDebug(ex, "BrowserTrackerId persist failed for {AccountId}; using unpersisted value this launch.", summary.Id);
                }
                summary.BrowserTrackerId = generated;
            }

            // #241, live 2026-10-26: a closing game window makes Roblox spawn a windowless
            // `--launch-to-tray` child (seamless takeover spawns one too), and an idle tray client
            // takes the NEXT roblox-player launch: the game runs in that process and our tracked
            // launcher exits after ~4 s. #309, live 2026-11-30: ending that tray client while another
            // Roblox client runs leaves Roblox's tray record naming a dead process, and every later
            // launch crashes until every client is closed. So the clear now ends only what is safe
            // (TrayHandoff), and when Roblox will hand this launch to a tray client it says which one,
            // and the launch is adopted from it when the launcher exits (AdoptHandoffAsync). Here
            // because this is the one site every launch path crosses (UI, plugin, Squad, auto-rejoin,
            // Recycle). Pids are snapshotted on the UI thread; the scan and kill run on the pool.
            // Never blocks the launch.
            // One handoff at a time (1.42.2). A launch that Roblox hands to a tray client is not settled
            // until that client shows the game, and a second launch in that window would be handed to the
            // same client (live 2026-10-26: one game, one lost launch) or would swap it away mid-load.
            // So a launch waits here for the one before it. The wait is bounded and the gate always
            // comes back (EndHandoff, or the lease's own lifetime).
            var gateHeld = await _handoffGate.WaitAsync(HandoffGateWait);
            var gateHandedOver = false;
            try
            {
                var trackedPids = _processTracker.Attached.Values.Select(p => p.Pid).ToHashSet();
                var plan = await Task.Run(() => _instanceStopper.ClearIdleTrayClientsForLaunch(trackedPids.Contains));
                if (plan.HandoffPid is { } handoffPid)
                {
                    // A tray client shows the name Roblox's stored identity held when it started, and that
                    // is the last name any client wrote, not the account whose game left it. So no launch
                    // runs in a tray client that started before its own stamp: the tray client is replaced
                    // with one that starts after the stamp (TraySwapper, 1.42.2), and the launch goes into
                    // that. Ending the old one outright would make every later launch crash (#309); the
                    // swap moves Roblox's record first. On any doubt the launch is held, before a ticket
                    // is asked for, as in 1.42.1.
                    //
                    // Until 2026-12-06 the account whose game left the tray client skipped the swap
                    // (1.42.1's owner rule). Seen live that night at 23:31 and 23:35: that account's
                    // relaunch showed Roblox's human check under another account's name, and the stamp
                    // line read "was" that other account both times. Whose game left it is now only logged.
                    var leftBy = TrayOwner.Resolve(plan.HandoffParentPid, plan.HandoffStartedAt, _clientExits);
                    var oldTrayPid = handoffPid;

                    // Another launch already on its way into this tray client keeps it.
                    var inUseBy = HandoffInFlightFor(handoffPid, summary.Id);
                    var freshPid = inUseBy is null
                        ? await TrySwapTrayClientAsync(summary, handoffPid, trackedPids.Contains)
                        : null;
                    if (freshPid is not { } fresh)
                    {
                        _pendingHandoffs.TryRemove(summary.Id, out _);
                        // The notice names an account only when that account's launch is in the tray
                        // client right now. Whose game left it does not say whose name it carries.
                        var leftByText = leftBy?.ToString() ?? "an account RoRoRo cannot name";
                        if (inUseBy is null)
                        {
                            _log.LogWarning(
                                "Launch for {AccountId} held: Roblox would hand it to tray client pid {Pid} (parent pid {Parent}, left by the game of {LeftBy}), which started before this launch's stamp and could not be replaced.",
                                summary.Id, handoffPid, plan.HandoffParentPid, leftByText);
                        }
                        else
                        {
                            _log.LogWarning(
                                "Launch for {AccountId} held: Roblox would hand it to tray client pid {Pid} (parent pid {Parent}, left by the game of {LeftBy}), and the launch for {InUseBy} is already on its way into it.",
                                summary.Id, handoffPid, plan.HandoffParentPid, leftByText, inUseBy);
                        }

                        summary.StatusText = string.Empty;
                        _ui.Invoke(() => SetHandoffRefused(true, inUseBy));
                        return 0;
                    }

                    handoffPid = fresh;

                    var armedAt = DateTimeOffset.UtcNow;
                    _pendingHandoffs[summary.Id] = (handoffPid, armedAt);
                    _handoffsInFlight[summary.Id] = (handoffPid, armedAt);
                    handoffArmed = true;
                    if (gateHeld)
                    {
                        var lease = new HandoffLease(_handoffGate);
                        if (_handoffLeases.TryRemove(summary.Id, out var earlierLease))
                        {
                            earlierLease.Release();
                        }

                        _handoffLeases[summary.Id] = lease;
                        gateHandedOver = true;
                        _ = Task.Delay(PendingHandoffLifetime).ContinueWith(_ => lease.Release(), TaskScheduler.Default);
                    }

                    _log.LogInformation(
                        "Launch for {AccountId} goes to Roblox tray client pid {Pid}, started fresh for this launch in place of pid {Old} (left by the game of {LeftBy}); adopting it when the launcher hands off (#309).",
                        summary.Id, handoffPid, oldTrayPid,
                        leftBy is { } leftById
                            ? (leftById == summary.Id ? "this account" : leftById.ToString())
                            : "an account RoRoRo cannot name");
                }
                else
                {
                    _pendingHandoffs.TryRemove(summary.Id, out _);
                }

                // The launch still goes ahead: the record is read, not trusted enough to refuse a launch.
                // If Roblox's log then confirms the crash, the notice names these clients (#309).
                if (plan.Stale is { } stale)
                {
                    _staleRecordHolders[summary.Id] = (stale.Holders, DateTimeOffset.UtcNow);
                    _log.LogWarning(
                        "Launch for {AccountId} runs from an install whose Roblox tray record is stale; it will likely crash at start until pid(s) {Holders} close (#309).",
                        summary.Id, string.Join(", ", stale.Holders));
                }
                else
                {
                    _staleRecordHolders.TryRemove(summary.Id, out _);
                }
            }
            catch (Exception ex)
            {
                _log.LogDebug(ex, "Idle tray client clear failed before launch; launching anyway.");
            }
            finally
            {
                if (gateHeld && !gateHandedOver)
                {
                    _handoffGate.Release();
                }
            }

            var result = await _launcher.LaunchAsync(cookie, target, fpsCap: summary.FpsCap, browserTrackerId: summary.BrowserTrackerId);
            launchStarted = result is LaunchResult.Started;
            switch (result)
            {
                case LaunchResult.Started started:
                    // The client is already running, so a failed "last launched" stamp must not turn
                    // into a failed launch (and skip the tracker below): log it and carry on.
                    try
                    {
                        await _accountStore.TouchLastLaunchedAsync(summary.Id);
                    }
                    catch (Exception touchEx)
                    {
                        _log.LogWarning(touchEx, "Couldn't stamp last-launched for {AccountId}; the launch itself went through.", summary.Id);
                    }
                    summary.StampLaunched(DateTimeOffset.UtcNow);
                    summary.SessionExpired = false;
                    summary.SessionNeedsVerification = false; // a launch that starts proves the challenge is behind us
                    summary.SessionRefused = false;           // and that Roblox takes this sign-in again
                    summary.StatusText = string.Empty;
                    summary.LastClosedAtUtc = null;
                    // Task 8: remembered so a later Recycle relaunches into the SAME target
                    // rather than re-resolving from the row's (possibly since-changed) picker.
                    summary.LastLaunchTarget = target;
                    // Auto-rejoin: remember the target where ApplyPresence can't clear it, and give
                    // the fresh client its own first-join grace. Marshalled because recycle and
                    // plugin launches can reach this line off the UI thread, and the monitor is
                    // UI-thread-only by contract.
                    var launchedTarget = target;
                    _ui.Invoke(() =>
                    {
                        _lastRejoinTargets[summary.Id] = launchedTarget;
                        _relaunchPending.Remove(summary.Id); // any launch that starts settles a pending relaunch
                        _autoRejoin.NotifyLaunched(summary.Id, DateTimeOffset.UtcNow);
                    });
                    _log.LogInformation("Launcher pid {Pid} for {AccountId}; tracking RobloxPlayerBeta", started.Pid, summary.Id);
                    await RecordSessionStartAsync(summary, target, started.LaunchedAtUtc);
                    // Fire-and-forget: tracker watches for the player process. UI updates flow back
                    // through ProcessAttached / ProcessAttachFailed events.
                    _ = _processTracker.TrackLaunchAsync(summary.Id, started.LaunchedAtUtc);
                    return started.Pid;
                case LaunchResult.CookieExpired:
                    _log.LogInformation("Cookie expired for account {AccountId}", summary.Id);
                    summary.SessionExpired = true;
                    summary.StatusText = string.Empty;
                    return 0;
                case LaunchResult.Limited:
                    _log.LogInformation("Account {AccountId} is rate-limited by Roblox (403)", summary.Id);
                    summary.SessionLimited = true;
                    summary.PresenceState = UserPresenceType.Offline;  // drop the stale "In game" dot
                    summary.CurrentGameName = null;
                    summary.InGameSinceUtc = null;
                    summary.StatusText = string.Empty;                 // copy comes from SecondaryStatusText
                    return 0;
                case LaunchResult.NeedsVerification needs:
                    // The one place SessionNeedsVerification is ever set true (spec §1.2).
                    _log.LogInformation("Account {AccountId} needs verification (403, challenge {Challenge})", summary.Id, needs.ChallengeType);
                    summary.SessionNeedsVerification = true;
                    summary.PresenceState = UserPresenceType.Offline;
                    summary.CurrentGameName = null;
                    summary.InGameSinceUtc = null;
                    summary.StatusText = string.Empty;
                    return 0;
                case LaunchResult.Failed { Kind: LaunchFailureKind.RobloxNotInstalled }:
                    _log.LogWarning("Roblox not installed at launch time for account {AccountId}", summary.Id);
                    summary.StatusText = Loc.Get("Shell_Status_RobloxNotInstalled");
                    ShowRobloxNotInstalledModal();
                    return 0;
                case LaunchResult.Failed failed:
                    _log.LogWarning("Launch failed for account {AccountId}: {Kind} {Detail}", summary.Id, failed.Kind, failed.Detail);
                    summary.StatusText = CoreMessageCatalog.For(failed);
                    if (failed.Kind is LaunchFailureKind.NoConnection or LaunchFailureKind.TimedOut or LaunchFailureKind.RobloxUnavailable)
                    {
                        // Roblox may be down: allow one status read ahead of the schedule. A flag only, never awaited.
                        _robloxFeeds?.RequestEarlyStatusRead();
                    }

                    return 0;
                default:
                    return 0;
            }
        }
        catch (Exception ex)
        {
            // Every caller of this method ends here, and two of them (the follow chip and the
            // pasted-link modal) run from async void handlers where an escaping exception ends the
            // app (App.xaml.cs leaves DispatcherUnhandledException unhandled on purpose). The Launch
            // button's RelayCommand swallowed the same exception with no log and left the row on
            // "Launching...". Same row status a failed auth-ticket launch already uses; 0 = not started.
            _log.LogWarning(ex, "Launch failed for account {AccountId} before the client started.", summary.Id);
            // The row gets the exception's TYPE, never its message (the v1.38 rule): a store failure's
            // message carries a file path with the Windows user name in it, and a row is on screen
            // for anyone watching a stream. The whole exception is in the log line above.
            summary.StatusText = CoreMessageCatalog.For(new LaunchResult.Failed(LaunchFailureKind.AuthTicketFailed, ex.GetType().Name));
            return 0;
        }
        finally
        {
            if (handoffArmed && !launchStarted)
            {
                EndHandoff(summary.Id);
            }

            summary.IsLaunching = false;
            OnPropertyChanged(nameof(CompactRows));
            OnPropertyChanged(nameof(HasCompactRows));
        }
    }

    /// <summary>
    /// Project a saved row's presence fields into the <see cref="UserPresence"/> shape
    /// <see cref="EvaluateFollow"/> and <see cref="FlaggedLaunchRule"/> read. Shared by
    /// <see cref="DecideFlaggedLaunch"/>, <see cref="JoinableFollowTargets"/>, and the plugin-host
    /// adapter's follow-user-id lookup, so the same account row always yields the same presence.
    /// </summary>
    internal static UserPresence ProjectPresence(AccountSummary account)
        => new(account.RobloxUserId ?? 0, account.PresenceState, account.CurrentPlaceId, account.CurrentServer?.JobId, null);

    /// <summary>
    /// Apply <see cref="FlaggedLaunchRule"/> to one row against the main's current presence.
    /// Reads <see cref="AccountsSnapshot"/>, so it is safe off the UI thread. The main's presence
    /// is projected from its saved row exactly as <see cref="FollowAltAsync"/> projects a target's.
    /// </summary>
    internal FlaggedLaunchDecision DecideFlaggedLaunch(AccountSummary summary, LaunchTarget resolved)
    {
        var main = AccountsSnapshot.FirstOrDefault(a => a.IsMain);
        var mainPresence = main is null ? null : ProjectPresence(main);
        return FlaggedLaunchRule.Decide(summary.JoinViaFriend, summary.IsMain, resolved, main?.RobloxUserId, mainPresence,
            main?.LastLaunchTarget);
    }

    /// <summary>
    /// The saved accounts a flagged account could follow instead of the main: every row but
    /// <paramref name="excludingAccountId"/> with a known user id whose presence passes
    /// <see cref="EvaluateFollow"/>. A flagged row not in a game is skipped by the same test.
    /// Reads <see cref="AccountsSnapshot"/>, so it is safe off the UI thread.
    /// </summary>
    internal IReadOnlyList<(string Name, long UserId)> JoinableFollowTargets(Guid excludingAccountId)
        => AccountsSnapshot
            .Where(a => a.Id != excludingAccountId && a.RobloxUserId is > 0)
            .Where(a => EvaluateFollow(ProjectPresence(a), a.RenderName).CanFollow)
            .Select(a => (a.RenderName, a.RobloxUserId!.Value))
            .ToList();

    /// <summary>
    /// <see cref="AccountRecycler.LaunchDelegate"/> implementation — runs the SAME launch path
    /// every other caller uses (<see cref="LaunchAccountAsync"/>, via the plugin-host seam), so a
    /// recycle raises <c>AccountLaunched</c> on the plugin bus exactly like a normal launch. Returns
    /// 0 (never throws) if the account id no longer resolves to a row — the account may have been
    /// removed between the warning firing and the user clicking Recycle.
    /// </summary>
    private Task<int> LaunchForRecycleAsync(Guid accountId, LaunchTarget target, CancellationToken ct)
    {
        // AccountsSnapshot: safe off the UI thread too, matching every other id->summary lookup
        // in this file's plugin-adjacent seams (MainViewModelLaunchInvokerAdapter et al.).
        var summary = AccountsSnapshot.FirstOrDefault(a => a.Id == accountId);
        // Checked: RecycleAccountAsync asked before it stopped anything, so the relaunch does not ask again.
        return summary is null ? Task.FromResult(0) : LaunchAccountAsync(summary, OneWindowMode.Checked, overrideTarget: target);
    }

    /// <summary>
    /// The Library's Play / Play as seam: launches the account with this id into <paramref name="target"/>
    /// through the one launch path. Reads <see cref="AccountsSnapshot"/>, so it is safe off the UI thread;
    /// an id that no longer resolves to a row (the account was removed) is a quiet no-op.
    /// </summary>
    internal Task LaunchAccountByIdAsync(Guid accountId, LaunchTarget target)
        => AccountsSnapshot.FirstOrDefault(a => a.Id == accountId) is { } row
            ? LaunchAccountAsync(row, OneWindowMode.Ask, overrideTarget: target)
            : Task.CompletedTask;

    /// <summary>
    /// One-click remedy for the tray memory warning (Task 8): stop the account's client and
    /// relaunch into the SAME <see cref="LaunchTarget"/> it was running, via <see cref="AccountRecycler"/>.
    /// Process exit is the only guaranteed reclaim of Roblox's leaked memory on Windows — this is
    /// the actual fix the warning points at, not a workaround. Falls back to
    /// <see cref="ResolveLaunchTarget"/>'s normal resolution when the account has no recorded
    /// <see cref="AccountSummary.LastLaunchTarget"/> yet (e.g. never finished a tracked launch
    /// this session). Internal (not private) so tests can await the sequence directly, mirroring
    /// <see cref="LaunchAccountForPluginAsync"/>.
    /// </summary>
    internal async Task<bool> RecycleAccountAsync(AccountSummary? summary)
    {
        if (summary is null) return false;

        // The one-window question comes before anything is stopped or changed: a stop that cannot be followed by
        // a relaunch only closes the person's window. The account's own client does not count, since the stop
        // takes it. Cancel leaves everything running.
        if (CheckOneWindow(LaunchOrigin.Person, excludePid: OwnClientPid(summary.Id)) is OneWindowVerdict.Ask asked
            && AskForOneAccount(summary, asked.Reason) == OneWindowOutcome.Cancel)
        {
            return false;
        }

        var resolved = summary.LastLaunchTarget ?? ResolveLaunchTarget(summary.SelectedGame, overrideTarget: null);

        // v1.14: "same game" was never the promise the Recycle button makes — the user is mid-run
        // with a squad, and Roblox matchmakes a plain Place anywhere with room. If presence knows
        // which server this account is in, go back to THAT one. The rule (and the matched-pair
        // invariant that makes it correct) lives in ServerInstanceTargeting.
        var target = ServerInstanceTargeting.Upgrade(resolved, summary.CurrentServer);
        if (!ReferenceEquals(target, resolved))
        {
            _log.LogInformation(
                "Recycle: {From} -> {To} for account {AccountId} (presence server {PlaceId}/{JobId}).",
                resolved.GetType().Name, target.GetType().Name, summary.Id,
                summary.CurrentServer?.PlaceId, summary.CurrentServer?.JobId ?? "(none)");
        }

        // Spec rule 1, decided BEFORE the recycler stops the client: the relaunch would otherwise
        // open the flagged-launch question with the client already gone, and Cancel there would
        // leave a running account stopped. Ask first; Cancel stops nothing.
        var decision = DecideFlaggedLaunch(summary, target);
        switch (decision.Outcome)
        {
            case FlaggedLaunchOutcome.Direct:
                break;
            case FlaggedLaunchOutcome.Follow:
                target = decision.Target;
                break;
            default:
                var choice = FlaggedLaunchPrompt(new FlaggedLaunchAsk(
                    [summary.RenderName], MainAccount?.RenderName, JoinableFollowTargets(summary.Id)));
                _log.LogInformation("Recycle: flagged-launch decision for {AccountId}: {Outcome}, chose {Choice} (before the stop)",
                    summary.Id, decision.Outcome, choice.GetType().Name);
                switch (choice)
                {
                    case FlaggedLaunchChoice.FollowAccount f:
                        target = new LaunchTarget.FollowFriend(f.UserId);
                        break;
                    case FlaggedLaunchChoice.JoinDirectly:
                        await ToggleJoinViaFriendAsync(summary).ConfigureAwait(true); // clears + persists, reverts on failure
                        if (summary.JoinViaFriend)
                        {
                            return false; // the save failed (StatusBanner says so); nothing stopped
                        }
                        break;
                    default:
                        return false; // Cancel: the client keeps running
                }
                break;
        }

        // Spec log table: pre-recycle private bytes + the target being restored, never a cookie.
        // AccountMemory is a struct, so a plain FirstOrDefault() can't return null on a miss —
        // project through a nullable Select first so "no reading yet" stays distinguishable from
        // a genuine (impossible-in-practice) 0-byte reading.
        long? preRecycleBytes = _memoryWatchdog.GetSnapshot().Accounts
            .Where(a => a.AccountId == summary.Id && a.ReadOk)
            .Select(a => (long?)a.PrivateBytes)
            .FirstOrDefault();
        _log.LogInformation(
            "Recycle requested for account {AccountId} ({DisplayName}): pre-recycle private bytes={PreBytes}, target={Target}",
            summary.Id, summary.DisplayName, preRecycleBytes, target.GetType().Name);

        // Recycle stops the client before relaunching it. Without this the memory alert's own
        // "Recycle suggested" advice produces a dropped-out alert the moment it's followed.
        ExpectClose(summary.Id);

        var ok = await _accountRecycler.RecycleAsync(summary.Id, target).ConfigureAwait(true);
        if (!ok)
        {
            StatusBanner = $"Couldn't recycle {summary.RenderName} — relaunch failed.";
            return false;
        }

        // The recycle page (Este, 2026-09-05): a recycle is exactly the away-from-PC event — the
        // user clicked-and-walked, or a plugin drove it — and the completion notice carries the
        // RAM it clawed back (the same pre-recycle reading the log line above records). Both
        // names travel, same contract as the dropped-out trigger.
        RaiseAlerts([new AlertTrigger(
            AlertKind.Recycled, summary.Id, summary.RenderName, summary.DisplayName,
            GameName: null, preRecycleBytes, DateTimeOffset.UtcNow)]);

        // Started != landed. When we asked for one specific server, check with presence and say so
        // if Roblox put the account somewhere else. Fire-and-forget: the answer is up to four
        // minutes away (ServerLandingGate.MaxWait; it was 90 s until the 2026-08-02 measurement
        // showed a full server queues rather than rejects) and nothing downstream waits on it.
        // The launch timestamp is taken HERE, after the relaunch fired, so the row's pre-recycle
        // reading can't be mistaken for a confirmation.
        if (target is LaunchTarget.GameJob job)
        {
            PendingServerVerification = VerifyRecycleLandingAsync(
                summary, new ServerInstance(job.PlaceId, job.JobId), DateTimeOffset.UtcNow);
        }

        return true;
    }

    /// <summary>
    /// Tunables for post-launch landing verification (v1.14). Defaults come from
    /// <see cref="ServerLandingGate"/>; tests shorten them so a verdict lands without real waiting.
    /// </summary>
    internal TimeSpan ServerVerificationPollInterval { get; set; } = ServerLandingGate.PollInterval;

    /// <inheritdoc cref="ServerVerificationPollInterval"/>
    internal TimeSpan ServerVerificationMaxWait { get; set; } = ServerLandingGate.MaxWait;

    /// <summary>
    /// How long a squad waits for its first account to report which server it landed in before
    /// giving up and sending the rest into the game instead. Same physical wait as
    /// <see cref="AnchorGate.MaxWait"/>.
    /// </summary>
    internal TimeSpan SquadServerResolveMaxWait { get; set; } = AnchorGate.MaxWait;

    /// <summary>
    /// How long a batch holds its <see cref="AccountSummary.JoinViaFriend"/> accounts waiting for a
    /// joinable anchor before asking what to do with them. Defaults to <see cref="AnchorGate.MaxWait"/>;
    /// tests shorten it.
    /// </summary>
    internal TimeSpan AnchorWait { get; set; } = AnchorGate.MaxWait;

    /// <summary>
    /// The in-flight landing verification for the most recent server-targeted recycle, or null when
    /// the last relaunch made no server-specific claim to check.
    /// </summary>
    internal Task? PendingServerVerification { get; private set; }

    /// <summary>
    /// Watch presence until it can say whether <paramref name="summary"/> got into
    /// <paramref name="requested"/>, then narrate a miss. Success is silent — the user asked to go
    /// back to their server and they did.
    /// </summary>
    private async Task VerifyRecycleLandingAsync(
        AccountSummary summary, ServerInstance requested, DateTimeOffset launchedAtUtc)
    {
        var outcome = await AwaitServerLandingAsync(summary, requested, launchedAtUtc).ConfigureAwait(true);
        _log.LogInformation(
            "Recycle landing for {AccountId}: {Outcome} (requested {PlaceId}/{JobId}, observed {ObservedJobId}).",
            summary.Id, outcome, requested.PlaceId, requested.JobId, summary.CurrentServer?.JobId ?? "(none)");

        if (outcome is ServerLandingOutcome.LandedElsewhere or ServerLandingOutcome.NeverLanded)
        {
            StatusBanner = ServerLandingReport.ComposeRecycleMiss(summary.RenderName, outcome);
        }
    }

    /// <summary>
    /// Poll presence for one account until <see cref="ServerLandingGate"/> reaches a verdict or the
    /// window closes. Nudges the poller directly rather than waiting out the 25 s background tick;
    /// a refresh failure is not a verdict, so it degrades to that background tick instead of ending
    /// the wait. Bounded by <see cref="ServerVerificationMaxWait"/> — never hangs.
    /// </summary>
    private async Task<ServerLandingOutcome> AwaitServerLandingAsync(
        AccountSummary summary, ServerInstance requested, DateTimeOffset launchedAtUtc)
    {
        var deadline = DateTime.UtcNow + ServerVerificationMaxWait;
        while (true)
        {
            var outcome = ServerLandingGate.Evaluate(
                requested,
                summary.CurrentServer,
                summary.InGame,
                summary.PresenceUpdatedAtUtc,
                launchedAtUtc,
                ServerLandingGate.WaitExpired(DateTime.UtcNow, deadline));

            if (outcome != ServerLandingOutcome.Pending)
            {
                return outcome;
            }

            try
            {
                await _presenceService.RequestImmediateRefreshAsync(summary.Id).ConfigureAwait(true);
            }
            catch (Exception ex)
            {
                _log.LogDebug(ex, "Landing-verification presence refresh failed for {AccountId}; falling back to the background poll.", summary.Id);
            }

            await Task.Delay(ServerVerificationPollInterval).ConfigureAwait(true);
        }
    }

    /// <summary>
    /// Highlights one row — Task 8's tray memory-warning balloon click
    /// (<see cref="ITrayService.RequestFocusAccount"/>) wired from <c>App.xaml.cs</c>. Clears the
    /// previous highlight first so at most one row is ever flagged at a time. A no-op (previous
    /// highlight still clears) if the id no longer resolves to a saved row.
    /// </summary>
    internal void SetFocusedAccount(Guid accountId)
    {
        if (_focusedAccountId is { } previousId)
        {
            var previousRow = Accounts.FirstOrDefault(a => a.Id == previousId);
            if (previousRow is not null)
            {
                previousRow.IsFocused = false;
            }
        }

        _focusedAccountId = accountId;
        var row = Accounts.FirstOrDefault(a => a.Id == accountId);
        if (row is not null)
        {
            row.IsFocused = true;
        }
    }

    /// <summary>
    /// Launch every non-expired, non-running account in sequence with the
    /// <see cref="InterLaunchThrottle"/> gap (5s as of v1.4.2.0). The gap gives
    /// the tracker time to claim each <c>RobloxPlayerBeta.exe</c> by start time before the next
    /// launch fires (otherwise FIFO matching gets murky).
    /// </summary>
    private Task LaunchAllAsync() => LaunchAllCoreAsync(askHeadroom: true);

    /// <summary>
    /// Test seam: <see cref="LaunchAllAsync"/> without the F-082 headroom modal. The modal call
    /// reads <c>Application.Current.MainWindow</c>, which throws off the WPF thread whenever the
    /// suite's real <c>App</c> exists, so a test can't reach the batch body through the command.
    /// Everything after the modal (eligibility, dispatch, the flagged release) is the same code.
    /// </summary>
    internal Task LaunchAllForTestAsync() => LaunchAllCoreAsync(askHeadroom: false);

    private async Task LaunchAllCoreAsync(bool askHeadroom)
    {
        if (IsBusy) return;
        IsBusy = true;
        try
        {
            // Pre-snapshot presence refresh (closes the 67ms race): a just-closed client resolves
            // to not-in-game before we read eligibility, so it's correctly counted as launchable
            // rather than "already running." AccountPresenceUpdated is marshaled to this (UI) thread
            // and we await on it, so after this returns each AccountSummary's state is fresh and we
            // compute eligibility below. A presence failure must never block a launch — log + proceed
            // with current state. (v1.5.0 spec §"Components > 3".)
            await RefreshPresenceBeforeLaunchAsync();

            var summaries = Accounts.ToList();
            var result = LaunchEligibility.Compute(summaries.Select(ToLaunchCandidate));
            var targets = MatchEligible(summaries, result.Eligible);
            _log.LogInformation("LaunchMultiple: {Count} eligible, {Running} running, {Expired} expired, {Deselected} deselected",
                targets.Count, result.Breakdown.Running, result.Breakdown.Expired, result.Breakdown.Deselected);

            // Before the headroom warning, so that one counts what will really start.
            if (AskBeforeBatch(targets) is not { } batch)
            {
                return;
            }
            (targets, var cut) = batch;

            // F-082, the preventive half. Batch launch is where oversubscription actually happens —
            // ten accounts want about 26.5 GB at the measured footprint, and a 16 GB machine has
            // roughly 12.9 GB usable. Until now RoRoRo started all ten and said nothing.
            //
            // Advisory: the user can go ahead. Deliberately NOT on the single-launch path, where the
            // same dialog would interrupt one-at-a-time play on a machine already near its limit.
            // That is nagging, and a nagged warning gets ignored by the time it finally matters.
            if (askHeadroom
                && cut is null // one account is the single-launch case, which is never asked
                && targets.Count > 0
                && !Modals.LaunchHeadroomWindow.ShouldProceed(
                    _memoryWatchdog.GetSnapshot(), _memoryWatchdog.ReserveBytes, targets.Count,
                    Application.Current?.MainWindow, _memoryWatchdog.ExpectedClientMb))
            {
                _log.LogInformation("LaunchMultiple: cancelled at the headroom warning ({Count} targets)", targets.Count);
                return;
            }
            foreach (var t in targets)
            {
                _log.LogInformation("LaunchMultiple target: id={Id} name={Name} robloxUserId={RobloxUserId}",
                    t.Id, t.DisplayName, t.RobloxUserId);
            }

            if (targets.Count == 0)
            {
                StatusBanner = result.ZeroEligibleBanner;
                return;
            }

            StatusBanner = Loc.Plural("Shell_Msg_LaunchingSelected", targets.Count);
            Func<AccountSummary, int, int, string> launchingBanner =
                (summary, n, total) => Loc.Format("Shell_Msg_LaunchingProgress", summary.RenderName, n, total);

            // Join-via-friend rows are held back: the direct rows go first exactly as before, then
            // the flagged rows follow a landed anchor (the main first), or the user is asked once.
            var plan = SquadLaunchPlan.Build(targets);
            // A person clicked: a batch of more than one account may be offered the update first.
            var askUpdate = targets.Count > 1;
            if (!await DispatchBatchAsync(plan.Direct, overrideTarget: null, launchingBanner, askUpdate: askUpdate))
            {
                return;
            }

            string? leftStoppedBanner = null;
            if (plan.Flagged.Count > 0)
            {
                // The main is the ONLY anchor here (spec rules 1-2), whether it's in this batch or
                // already in a game. An unflagged alt landing first is not a reason to follow it;
                // no main, or a main that never becomes joinable, means one ask. A main that sits
                // this batch out and isn't running or launching can't land in the next AnchorWait
                // either, so it isn't waited on: the ask comes at once.
                var main = MainAccount;
                var mainCanLand = main is not null
                    && (plan.Direct.Contains(main) || main.IsRunning || main.IsLaunching || main.InGame);
                (_, leftStoppedBanner, var held) = await ReleaseFlaggedAfterAnchorAsync(
                    mainCanLand ? [main!] : [],
                    plan.Flagged,
                    CancellationToken.None,
                    waitingBanner: mainCanLand ? Loc.Format("Shell_Msg_WaitingForLanding", main!.RenderName) : null,
                    followsDirectBatch: plan.Direct.Count > 0,
                    joinDirectly: async cleared => plan.Direct.Count == 0
                        ? await DispatchBatchAsync(cleared, overrideTarget: null, launchingBanner, askUpdate: askUpdate)
                        : await ReleaseBatchAsync(cleared, overrideTarget: null, launchingBanner, startIndex: 0, followsEarlierLaunch: true));
                if (held)
                {
                    return;
                }
            }
            StatusBanner = leftStoppedBanner ?? cut?.BannerIfLaunched() ?? result.PartialBanner(targets.Count, Loc.Get("Shell_Launch_VerbMultiple"), plan.FollowMarkedCount, suppressFollowClause: !HasMultipleAccounts);
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>
    /// The one-window question for a whole batch, asked once after its rows are chosen and before the first
    /// launch; the launches then pass <see cref="OneWindowMode.Checked"/>. Returns the rows to launch and, when
    /// Launch anyway cut the batch to its first account, what to say afterwards. Null on Cancel.
    /// </summary>
    private (List<AccountSummary> Targets, CutBatch? Cut)? AskBeforeBatch(List<AccountSummary> targets)
    {
        if (targets.Count == 0 || CheckOneWindow(LaunchOrigin.Person) is not OneWindowVerdict.Ask asked)
        {
            return (targets, null);
        }

        var names = targets.Select(t => t.RenderName).ToList();
        var answer = OneWindowPrompt(new OneWindowAsk(asked.Reason, names, targets.Count), OneWindowRecoveries());
        _log.LogInformation("One-window warning for a batch of {Count} ({Reason}): {Answer}", targets.Count, asked.Reason, answer);
        if (answer == OneWindowOutcome.Cancel)
        {
            return null;
        }

        if (answer == OneWindowOutcome.Recovered || targets.Count == 1)
        {
            return (targets, null);
        }

        // Each further launch would land in the same window. The one kept is the first the batch would have
        // launched: a join-via-friend row waits for somebody else, so a direct row goes ahead of it.
        var direct = SquadLaunchPlan.Build(targets).Direct;
        var first = direct.Count > 0 ? direct[0] : targets[0];
        return ([first], new CutBatch(first, first.LastLaunchedAt, Loc.Format("OneWindow_BatchCut", first.RenderName, targets.Count - 1)));
    }

    /// <summary>A batch Launch anyway cut to one account. The banner says it was launched, so it is used only
    /// once that row's last-launched stamp has moved; a failed launch keeps what the batch shows anyway.</summary>
    private sealed record CutBatch(AccountSummary Kept, DateTimeOffset? LastLaunchedBefore, string Banner)
    {
        public string? BannerIfLaunched() => Kept.LastLaunchedAt != LastLaunchedBefore ? Banner : null;
    }

    /// <summary>
    /// Project an <see cref="AccountSummary"/> into the pure <see cref="LaunchCandidate"/> the
    /// eligibility computation consumes. The v1.5.0 augment rule lives in
    /// <see cref="LaunchEligibility"/>, not here — this is a flat field map only.
    /// </summary>
    private static LaunchCandidate ToLaunchCandidate(AccountSummary a) => new(
        a.IsSelected, a.SessionExpired, a.SessionLimited, a.InGame, a.IsRunning, a.IsLaunching, a.DisplayName,
        CheckPending: a.CheckPending);

    /// <summary>
    /// Re-resolve the <see cref="AccountSummary"/> rows for the eligible candidates the helper
    /// returned. The helper works on value snapshots; we match back by index against the same
    /// ordered list it was computed from so we launch the live summaries (not stale copies).
    /// </summary>
    private static List<AccountSummary> MatchEligible(
        IReadOnlyList<AccountSummary> ordered,
        IReadOnlyList<LaunchCandidate> eligible)
    {
        // Recompute the eligibility predicate against the live rows in the same order — cheaper and
        // less error-prone than threading identity through the value structs, and the predicate is
        // the single source of truth in LaunchEligibility.IsBusy.
        return ordered
            .Where(a => a.IsSelected && !a.SessionExpired && !a.SessionLimited
                        && !LaunchEligibility.IsBusy(ToLaunchCandidate(a)) && !a.CheckPending && !a.IsLaunching)
            .ToList();
    }

    /// <summary>
    /// One-shot presence refresh run before a batch launch computes eligibility. Wrapped so a
    /// presence failure (network/5xx/timeout) never blocks the launch — we log and proceed with the
    /// current (held-last) state. v1.5.0 spec §"Components > 3".
    /// </summary>
    private async Task RefreshPresenceBeforeLaunchAsync()
    {
        try
        {
            await _presenceService.PollOnceAsync();
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Pre-launch presence refresh failed; proceeding with last-known state.");
        }
    }

    /// <summary>
    /// Inter-launch throttle between batch clients — gives the tracker time to FIFO-claim each
    /// <c>RobloxPlayerBeta.exe</c> by start time AND widens the appStorage contested window
    /// (v1.4.2.0). Shared by Launch-multiple + Private-server batches.
    /// </summary>
    internal TimeSpan InterLaunchThrottle { get; set; } = TimeSpan.FromMilliseconds(5000);

    /// <summary>
    /// Poll cadence for the v1.7.0 pre-warm wait — checks the installer-gone + first-attached
    /// signals roughly twice a second, bounded by <see cref="PreWarmGate.MaxWait"/>.
    /// </summary>
    private static readonly TimeSpan PreWarmPollInterval = TimeSpan.FromMilliseconds(500);

    /// <summary>
    /// Dispatch a batch of eligible accounts through the throttled launch loop, with the v1.7.0
    /// install-deferral pre-warm gate wrapped AROUND it (spec §"Components > 2/3" + "Data flow").
    /// <para>
    /// Gate (pure <see cref="PreWarmGate.Decide"/>): a strap is the handler → it self-updates, so
    /// launch the whole batch at normal speed; else no update pending → launch the whole batch at
    /// normal speed (the common path, unchanged); else (update pending) → launch the FIRST account,
    /// wait until the installer is gone AND #1 attached (bounded by <see cref="PreWarmGate.MaxWait"/>),
    /// then release the rest through the same loop. The update lands once, up front, on #1; the rest
    /// find a matching version and never trigger the installer.
    /// </para>
    /// Eligibility / skip-reason banners are computed by the callers BEFORE this — pre-warm wraps the
    /// batch, it doesn't replace eligibility.
    /// </summary>
    /// <param name="resolveTailTarget">
    /// v1.14 server-instance targeting: when set, #1 is dispatched on its own and this decides what
    /// the REST launch into, given where #1 actually ended up. That is the only way to put a squad
    /// in one public server — the server does not exist as an address until somebody is in it.
    /// Returning null keeps <paramref name="overrideTarget"/> for the tail.
    /// </param>
    /// <param name="askUpdate">
    /// True only for a batch of more than one account that a person clicked for: with Roblox behind, they
    /// are asked whether to update first. Nothing automatic sets it.
    /// </param>
    /// <returns>False when the batch was stopped short: that question left it unlaunched, or a Roblox install
    /// met mid-batch outlasted <see cref="MidBatchInstallCap"/>. The banner says which; the caller stops there.</returns>
    internal async Task<bool> DispatchBatchAsync(
        IReadOnlyList<AccountSummary> targets,
        LaunchTarget? overrideTarget,
        Func<AccountSummary, int, int, string> launchingBanner,
        bool waitForLanding = false,
        Func<AccountSummary, DateTimeOffset, Task<LaunchTarget?>>? resolveTailTarget = null,
        bool askUpdate = false)
    {
        if (targets.Count == 0)
        {
            return true;
        }

        var gate = await DecidePreWarmAsync().ConfigureAwait(true);

        // The offer reads what the gate just read: nothing is fetched for it.
        if (askUpdate
            && _robloxUpdateFlow is not null
            && gate.Update is { Kind: RobloxUpdateKind.Pending, Direction: RobloxUpdateDirection.Newer })
        {
            var answer = UpdateBeforeBatchPrompt();
            _log.LogInformation("Roblox update offered before a batch: {Answer}", answer);
            if (answer == Update.UpdateBeforeBatchChoice.Cancel)
            {
                StatusBanner = string.Empty;
                return false;
            }

            if (answer == Update.UpdateBeforeBatchChoice.UpdateFirst)
            {
                if (await RunRobloxUpdateAsync().ConfigureAwait(true)
                    is not (RobloxUpdateResult.Updated or RobloxUpdateResult.AlreadyCurrent))
                {
                    StatusBanner = Loc.Get("Shell_RobloxUpdate_Held");
                    return false;
                }

                // Read again after the update. Asked once: whatever this says, the batch goes on.
                gate = await DecidePreWarmAsync().ConfigureAwait(true);
            }
        }

        var decision = gate.Decision;

        // Single-account batches can't benefit from serializing the update (there is no "rest"),
        // so they always go down the normal path — the lone launch IS the pre-warm. A tail-target
        // resolver forces the same split for a different reason: the tail's address is unknown
        // until #1 lands.
        if ((decision == PreWarmDecision.PreWarmThenRelease || resolveTailTarget is not null) && targets.Count > 1)
        {
            // --- Pre-warm: launch #1, hold the rest until the update clears. ---
            var first = targets[0];
            StatusBanner = launchingBanner(first, 1, targets.Count);
            // Stamped BEFORE the launch so the tail resolver can tell a presence reading about the
            // client we just started from one left over from before it.
            var firstLaunchedAtUtc = DateTimeOffset.UtcNow;
            // A batch never opens a per-row flagged dialog; the batch asks once itself.
            await LaunchAccountAsync(first, OneWindowMode.Checked, overrideTarget, FlaggedLaunchMode.Refuse).ConfigureAwait(true);

            if (decision == PreWarmDecision.PreWarmThenRelease)
            {
                await WaitForPreWarmAsync(first).ConfigureAwait(true);
            }

            if (resolveTailTarget is not null)
            {
                // Waiting for #1 to be IN the game subsumes the pre-warm wait (installer gone +
                // attached is strictly earlier), so an update-pending batch is still serialized.
                overrideTarget = await resolveTailTarget(first, firstLaunchedAtUtc).ConfigureAwait(true) ?? overrideTarget;
            }

            if (waitForLanding)
            {
                // Careful mode: #1's install-pending pre-warm only waited for attach, not for it
                // to land in-game — without this wait #2 could release into the same mid-join
                // window careful mode exists to avoid.
                var firstLanded = await WaitForLandingAsync(first).ConfigureAwait(true);
                if (!firstLanded)
                {
                    StatusBanner = $"{first.RenderName} didn't land within {(int)AnchorGate.MaxWait.TotalSeconds}s — continuing.";
                }
            }

            // Release the REST through the existing throttled loop. #1 is already up.
            return await ReleaseBatchAsync(targets, overrideTarget, launchingBanner, startIndex: 1, waitForLanding).ConfigureAwait(true);
        }

        // --- Normal path: strap-handled OR no update pending OR a single-account batch. ---
        return await ReleaseBatchAsync(targets, overrideTarget, launchingBanner, startIndex: 0, waitForLanding).ConfigureAwait(true);
    }

    /// <summary>
    /// What the gate decided, and the update reading it decided from (Unknown when a strap or version churn
    /// answered without one).
    /// </summary>
    internal sealed record GateReading(PreWarmDecision Decision, RobloxUpdateState Update)
    {
        public static implicit operator GateReading(PreWarmDecision decision) => new(decision, RobloxUpdateState.Unknown);
    }

    /// <summary>
    /// Run the pure <see cref="PreWarmGate.Decide"/> gate against the two live probes. Both probe
    /// reads are degrade-safe by contract (a strap-detect or CDN failure returns the "don't block"
    /// answer), and we additionally swallow here so a probe surprise never stalls a batch — on any
    /// throw we fall back to <see cref="PreWarmDecision.LaunchAllNow"/> (today's behavior).
    /// </summary>
    internal async Task<GateReading> DecidePreWarmAsync()
    {
        try
        {
            // Strap-handling short-circuits the (more expensive) network update check.
            var strapHandling = _bloxstrapDetector.IsStrapHandlingLaunches();
            if (strapHandling)
            {
                return PreWarmGate.Decide(strapHandling: true, updatePending: false, updateChurn: false);
            }

            // Churn is a local read, so take it first — when versions are already thrashing we hold
            // regardless, and the CDN round-trip has nothing left to decide (F-104).
            var updateChurn = _updateProbe.IsUpdateChurnActive();
            if (updateChurn)
            {
                return PreWarmGate.Decide(strapHandling: false, updatePending: false, updateChurn: true);
            }

            // The gate asks for itself, with the probe's own timeout. The coordinator is told what the
            // gate saw (a plain call, not awaited), never asked.
            var state = await _updateProbe.GetUpdateStateAsync().ConfigureAwait(true);
            _robloxFeeds?.ReportUpdateState(state);
            return new GateReading(
                PreWarmGate.Decide(strapHandling: false, state.Kind == RobloxUpdateKind.Pending, updateChurn: false),
                state);
        }
        catch (Exception ex)
        {
            _log.LogDebug(ex, "Pre-warm decision probe threw; defaulting to launch-all-now.");
            return PreWarmDecision.LaunchAllNow;
        }
    }

    /// <summary>
    /// Block (cooperatively, polling on the UI thread) until the v1.7.0 pre-warm wait completes:
    /// <c>RobloxPlayerInstaller.exe</c> gone AND the first account attached (its
    /// <c>summary.IsRunning</c> flipped true via <see cref="OnProcessAttached"/>). Bounded by
    /// <see cref="PreWarmGate.MaxWait"/> — on the cap we proceed best-effort and release the rest
    /// anyway (never hang the batch forever). Sets/clears <see cref="RobloxUpdating"/> as the seam
    /// item 5 binds the "Roblox is updating — hold on" UX to.
    /// </summary>
    private async Task WaitForPreWarmAsync(AccountSummary first)
    {
        var deadline = DateTime.UtcNow + PreWarmGate.MaxWait;
        // RobloxUpdating drives the branded "Roblox is updating" banner (MainWindow.xaml, item 5) —
        // it owns the user-facing message now, so we no longer set the plain StatusBanner line here
        // (that would double the same words). The status row returns to the launch-progress banner
        // once ReleaseBatchAsync releases the rest of the batch.
        RobloxUpdating = true;
        _log.LogInformation("Pre-warm: holding the batch on {Account} until the Roblox update clears.", first.DisplayName);
        try
        {
            while (true)
            {
                // installerRunning is degrade-safe-to-false; firstAttached is the UI-thread summary
                // flag set by OnProcessAttached. Both feed the pure wait-complete predicate.
                var installerRunning = _updateProbe.IsInstallerRunning();
                if (PreWarmGate.PreWarmWaitComplete(installerRunning, first.IsRunning))
                {
                    _log.LogInformation("Pre-warm complete: installer gone + {Account} attached. Releasing the rest.", first.DisplayName);
                    return;
                }

                if (DateTime.UtcNow >= deadline)
                {
                    _log.LogWarning(
                        "Pre-warm wait hit the {Cap}s cap (installerRunning={Installer}, firstAttached={Attached}); releasing the rest best-effort.",
                        (int)PreWarmGate.MaxWait.TotalSeconds, installerRunning, first.IsRunning);
                    return;
                }

                await Task.Delay(PreWarmPollInterval).ConfigureAwait(true);
            }
        }
        finally
        {
            RobloxUpdating = false;
        }
    }

    /// <summary>
    /// Careful-mode / anchor wait: poll the summary's presence-fed InGame flag until it lands or
    /// the AnchorGate deadline passes. Presence is the existing 25s pipeline — no new Roblox
    /// calls. Timeout falls through (never strands the batch); the caller narrates the fallback.
    /// </summary>
    private async Task<bool> WaitForLandingAsync(AccountSummary summary)
    {
        var deadline = DateTime.UtcNow + AnchorGate.MaxWait;
        while (true)
        {
            if (AnchorGate.WaitComplete(summary.InGame))
            {
                return true;
            }
            if (AnchorGate.WaitExpired(DateTime.UtcNow, deadline))
            {
                _log.LogWarning("Landing wait for {Account} hit the {Cap}s cap; continuing.",
                    summary.DisplayName, (int)AnchorGate.MaxWait.TotalSeconds);
                return false;
            }
            await Task.Delay(PreWarmPollInterval).ConfigureAwait(true);
        }
    }

    /// <summary>
    /// The throttled launch loop, factored out of Launch-multiple / Private-server so the pre-warm
    /// path can release the tail of the batch through the SAME loop (with the SAME 5s throttle and
    /// "(n of total)" banner) after #1 is up. <paramref name="startIndex"/> skips the already-warmed
    /// first account; the throttle is applied between every dispatched client. <paramref
    /// name="waitForLanding"/> (careful mode, v1.9.0) serializes each join behind an
    /// <see cref="AnchorGate"/>-bounded wait for that account's presence-fed InGame flag before
    /// moving on — a trust-aware throttle beyond the fixed 5s inter-launch gap.
    /// <paramref name="flaggedMode"/> is <see cref="FlaggedLaunchMode.Refuse"/> for every batch: a
    /// flagged row that can't follow is skipped rather than prompting per row, because the batch
    /// itself asks once (<see cref="ReleaseFlaggedAfterAnchorAsync"/>).
    /// <para>
    /// Before every launch but the batch's first, a running Roblox installer holds the rest
    /// (<see cref="WaitOutMidBatchInstallAsync"/>). <paramref name="followsEarlierLaunch"/> says this list
    /// is a later part of a batch that has already launched somebody, so its own first row is checked too.
    /// </para>
    /// </summary>
    /// <returns>False when the install outlasted the cap and the rows not yet launched were left alone.</returns>
    private async Task<bool> ReleaseBatchAsync(
        IReadOnlyList<AccountSummary> targets,
        LaunchTarget? overrideTarget,
        Func<AccountSummary, int, int, string> launchingBanner,
        int startIndex,
        bool waitForLanding = false,
        FlaggedLaunchMode flaggedMode = FlaggedLaunchMode.Refuse,
        bool followsEarlierLaunch = false)
    {
        for (var idx = startIndex; idx < targets.Count; idx++)
        {
            if ((idx > 0 || followsEarlierLaunch) && !await WaitOutMidBatchInstallAsync(targets.Count - idx).ConfigureAwait(true))
            {
                return false;
            }

            var summary = targets[idx];
            StatusBanner = launchingBanner(summary, idx + 1, targets.Count);
            await LaunchAccountAsync(summary, OneWindowMode.Checked, overrideTarget, flaggedMode).ConfigureAwait(true);
            if (waitForLanding)
            {
                // careful mode: serialize joins
                var landed = await WaitForLandingAsync(summary).ConfigureAwait(true);
                if (!landed)
                {
                    StatusBanner = $"{summary.RenderName} didn't land within {(int)AnchorGate.MaxWait.TotalSeconds}s — continuing.";
                }
            }
            if (idx < targets.Count - 1)
            {
                await Task.Delay(InterLaunchThrottle).ConfigureAwait(true);
            }
        }

        return true;
    }

    internal static readonly TimeSpan MidBatchInstallPoll = TimeSpan.FromSeconds(2);
    internal static readonly TimeSpan MidBatchInstallCap = TimeSpan.FromMinutes(5);

    /// <summary>The wait between two looks at the installer mid-batch; tests do not sleep.</summary>
    internal Func<TimeSpan, Task> MidBatchInstallDelay { get; set; } = d => Task.Delay(d);

    /// <summary>
    /// A batch that meets a Roblox update anyway (update-action spec section 10): while the installer runs,
    /// the accounts not launched yet wait, and go on by themselves when it is gone. The look is a local
    /// process scan, never a feed. Under a strap nothing is looked at: the strap owns updates. With no
    /// installer running this returns at once.
    /// </summary>
    /// <returns>False when the installer outlasted <see cref="MidBatchInstallCap"/>; the banner says the batch is held.</returns>
    private async Task<bool> WaitOutMidBatchInstallAsync(int remaining)
    {
        if (!IsRobloxInstallingMidBatch())
        {
            return true;
        }

        _log.LogInformation("Roblox is installing mid-batch; holding {Remaining} account(s).", remaining);
        StatusBanner = Loc.Get("Shell_RobloxUpdate_InstallingMidBatch");
        for (var waited = TimeSpan.Zero; waited < MidBatchInstallCap; waited += MidBatchInstallPoll)
        {
            await MidBatchInstallDelay(MidBatchInstallPoll).ConfigureAwait(true);
            if (!IsRobloxInstallingMidBatch())
            {
                _log.LogInformation("The mid-batch install is over; launching the rest.");
                return true;
            }
        }

        _log.LogWarning("The mid-batch install outlasted the {Cap}s cap; {Remaining} account(s) not launched.",
            (int)MidBatchInstallCap.TotalSeconds, remaining);
        StatusBanner = Loc.Get("Shell_RobloxUpdate_HeldMidBatch");
        return false;
    }

    private bool IsRobloxInstallingMidBatch()
    {
        try
        {
            return !_bloxstrapDetector.IsStrapHandlingLaunches() && _updateProbe.IsInstallerRunning();
        }
        catch (Exception ex)
        {
            // Same answer as every other probe surprise on the launch path: do not hold.
            _log.LogDebug(ex, "Looking for a running Roblox installer mid-batch failed.");
            return false;
        }
    }

    /// <summary>
    /// The shared back half of Squad Launch and Launch multiple for
    /// <see cref="AccountSummary.JoinViaFriend"/> accounts: wait up to <see cref="AnchorWait"/> for an
    /// anchor (<see cref="AnchorGate.PickAnchor"/>), then release every flagged row following it.
    /// With no anchor the user is asked ONCE for the whole group; the flagged accounts never join
    /// directly on their own (spec rule 1), and no per-row dialog opens.
    /// </summary>
    /// <param name="anchors">Who the flagged rows may follow, in preference order. Squad Launch
    /// passes its direct batch (the anchor has to be in the squad's server). Launch multiple passes
    /// the main ONLY: a flagged account follows the main, never whichever alt happened to land
    /// first (spec rules 1-2). Empty means nobody can anchor, so the ask comes straight away.</param>
    /// <param name="waitingBanner">Shown during the wait; defaults to the squad wording.</param>
    /// <param name="joinDirectly">The caller's direct path, taken only after the user chose
    /// "join directly" and the flags were cleared. Gets only the rows whose flag actually cleared.
    /// False from it means the batch was stopped short.</param>
    /// <param name="followsDirectBatch">A direct batch already launched, so the first flagged row is not
    /// the batch's first launch (<see cref="ReleaseBatchAsync"/>).</param>
    /// <returns>The flagged rows released, the banner to finish on when some were left
    /// stopped (null when none were), and whether the batch was stopped short.</returns>
    private async Task<(IReadOnlyList<AccountSummary> Released, string? LeftStoppedBanner, bool Held)> ReleaseFlaggedAfterAnchorAsync(
        IReadOnlyList<AccountSummary> anchors,
        IReadOnlyList<AccountSummary> flagged,
        CancellationToken ct,
        string? waitingBanner = null,
        bool careful = false,
        bool followsDirectBatch = false,
        Func<IReadOnlyList<AccountSummary>, Task<bool>>? joinDirectly = null)
    {
        // The user launched these rows as part of a batch. Some may never reach LaunchAccountAsync
        // (the ask below can be cancelled), so settle any relaunch auto-rejoin still owes them here.
        foreach (var row in flagged)
        {
            _relaunchPending.Remove(row.Id);
        }

        // A row waiting to follow can't anchor. SquadLaunchPlan already keeps the main in Direct,
        // so this is a guard, not a path.
        IReadOnlyList<AccountSummary> candidates = anchors.Where(a => !flagged.Contains(a)).ToList();

        var anchor = AnchorGate.PickAnchor(candidates);
        if (anchor is null && candidates.Count > 0)
        {
            StatusBanner = waitingBanner ?? Loc.Get("Shell_Msg_WaitingSquadMember");
            var deadline = DateTime.UtcNow + AnchorWait;
            var poll = PreWarmPollInterval < AnchorWait ? PreWarmPollInterval : AnchorWait;
            while (anchor is null && !ct.IsCancellationRequested && !AnchorGate.WaitExpired(DateTime.UtcNow, deadline))
            {
                await Task.Delay(poll).ConfigureAwait(true);
                anchor = AnchorGate.PickAnchor(candidates);
            }
        }

        if (anchor is { RobloxUserId: { } anchorUserId })
        {
            _log.LogInformation("Join-via-friend: {Count} account(s) following anchor {Anchor} (userId {UserId}).",
                flagged.Count, anchor.DisplayName, anchorUserId);
            var completed = await ReleaseBatchAsync(
                flagged,
                overrideTarget: new LaunchTarget.FollowFriend(anchorUserId),
                launchingBanner: (summary, n, total) => Loc.Format("Shell_Msg_JoiningViaAnchorProgress", summary.RenderName, anchor.RenderName, n, total),
                startIndex: 0,
                waitForLanding: careful,
                flaggedMode: FlaggedLaunchMode.Refuse,
                followsEarlierLaunch: followsDirectBatch).ConfigureAwait(true);
            return (flagged, null, !completed);
        }

        // No anchor: one ask for the whole group, never one per row and never a silent direct join.
        var names = flagged.Select(r => r.RenderName).ToList();
        var ask = new FlaggedLaunchAsk(names, MainAccount?.RenderName, JoinableFollowTargets(Guid.Empty));
        var choice = FlaggedLaunchPrompt(ask);
        _log.LogInformation("Join-via-friend: no anchor within {Cap}s ({Candidates} candidate(s)); asked once for {Count} flagged account(s), chose {Choice}.",
            (int)AnchorWait.TotalSeconds, candidates.Count, flagged.Count, choice.GetType().Name);

        switch (choice)
        {
            case FlaggedLaunchChoice.FollowAccount f:
            {
                var completed = await ReleaseBatchAsync(
                    flagged,
                    overrideTarget: new LaunchTarget.FollowFriend(f.UserId),
                    // The followed name is read per banner: the ask's copy predates any streamer-mode switch.
                    launchingBanner: (summary, n, total) => Loc.Format("Shell_Msg_JoiningViaAnchorProgress", summary.RenderName,
                        AccountsSnapshot.FirstOrDefault(a => a.RobloxUserId == f.UserId)?.RenderName
                            ?? f.UserId.ToString(System.Globalization.CultureInfo.InvariantCulture), n, total),
                    startIndex: 0,
                    waitForLanding: careful,
                    flaggedMode: FlaggedLaunchMode.Refuse,
                    followsEarlierLaunch: followsDirectBatch).ConfigureAwait(true);
                return (flagged, null, !completed);
            }
            case FlaggedLaunchChoice.JoinDirectly:
            {
                foreach (var row in flagged)
                {
                    if (row.JoinViaFriend)
                    {
                        await ToggleJoinViaFriendAsync(row).ConfigureAwait(true); // clears + persists, reverts on failure
                    }
                }
                var cleared = flagged.Where(r => !r.JoinViaFriend).ToList();
                var stillFlagged = flagged.Where(r => r.JoinViaFriend).Select(r => r.RenderName).ToList();
                var completed = true;
                if (cleared.Count > 0 && joinDirectly is not null)
                {
                    StatusBanner = candidates.Count == 0
                        ? Loc.Get("Shell_Msg_NoAnchorAccounts")
                        : Loc.Get("Shell_Msg_NoSquadLanded");
                    completed = await joinDirectly(cleared).ConfigureAwait(true);
                }
                // A row whose flag didn't save is still flagged, so it must not join directly.
                return (cleared, stillFlagged.Count == 0
                    ? null
                    : Loc.Format("Shell_Msg_FlaggedLeftStopped", string.Join(", ", stillFlagged)), !completed);
            }
            default:
                return ([], Loc.Format("Shell_Msg_FlaggedLeftStopped", string.Join(", ", names)), false);
        }
    }

    /// <summary>
    /// Open the Squad Launch modal. After the modal closes, if the user picked a target,
    /// dispatch every eligible account into it via <see cref="SquadLaunchAsync"/>.
    /// </summary>
    internal async Task OpenSquadLaunchAsync()
    {
        // Eligibility for the Private server modal counts SELECTED accounts only. Deselected
        // rows are surfaced in the modal's status line so the user knows why the count is low. The
        // "running" count uses the v1.5.0 augment rule (InGame || IsRunning) so an in-game alt with
        // a lost pid is correctly surfaced as skipped, matching SquadLaunchAsync's eligibility.
        var breakdown = LaunchEligibility.Compute(Accounts.Select(ToLaunchCandidate));
        var eligible = breakdown.Eligible.Count;
        var running = breakdown.Breakdown.Running;
        var expired = breakdown.Breakdown.Expired;

        if (SquadLaunchPicker(eligible, running, expired) is { } target)
        {
            await SquadLaunchAsync(target);
        }
    }

    /// <summary>
    /// Mass-launch every eligible account into the same private server, throttled
    /// <see cref="InterLaunchThrottle"/> (5s) apart so
    /// the process tracker can FIFO-claim each <c>RobloxPlayerBeta.exe</c> by start time. The
    /// override target trumps each row's per-account SelectedGame.
    /// <para>
    /// v1.9.0 trust-aware squad launch: <see cref="SquadLaunchPlan.Build"/> splits the eligible batch
    /// into <c>Direct</c> (dispatched straight into <paramref name="target"/>, unchanged from pre-v1.9)
    /// and <c>Flagged</c> (<see cref="AccountSummary.JoinViaFriend"/> accounts, which instead follow a
    /// landed direct-batch anchor via <see cref="LaunchTarget.FollowFriend"/> — spec §"Trust-aware squad
    /// launch"). Zero flagged accounts collapses to exactly the pre-v1.9 single dispatch. Careful mode
    /// (<see cref="IAppSettings.GetCarefulSquadLaunchAsync"/>) threads <c>waitForLanding</c> through
    /// every dispatch path so joins serialize on presence instead of firing on the fixed throttle alone.
    /// </para>
    /// <para>
    /// v1.14 server-instance targeting: <paramref name="target"/> may now be a PUBLIC place, which
    /// was structurally impossible before (this parameter was typed <c>PrivateServer</c>). A public
    /// server has no address until someone is standing in it, so #1 goes in as a plain
    /// <see cref="LaunchTarget.Place"/>, presence reports which server it got, and the rest are
    /// dispatched at THAT server via <see cref="LaunchTarget.GameJob"/>. If #1's server can't be
    /// read in time the rest still launch into the game — a scattered squad beats no squad.
    /// </para>
    /// </summary>
    internal async Task SquadLaunchAsync(LaunchTarget target)
    {
        if (IsBusy) return;
        IsBusy = true;
        try
        {
            // Same pre-snapshot presence refresh as LaunchAllAsync — closes the just-closed-client
            // race before computing eligibility. Failures never block the launch.
            await RefreshPresenceBeforeLaunchAsync();

            var summaries = Accounts.ToList();
            var result = LaunchEligibility.Compute(summaries.Select(ToLaunchCandidate));
            var targets = MatchEligible(summaries, result.Eligible);
            // Once for both phases below: the direct rows and the join-via-friend rows are one batch.
            if (AskBeforeBatch(targets) is not { } batch)
            {
                return;
            }
            (targets, var cut) = batch;
            var careful = await _settings.GetCarefulSquadLaunchAsync();
            var plan = SquadLaunchPlan.Build(targets);
            _log.LogInformation(
                "Squad launch: target={Target}, {Count} eligible ({Direct} direct, {Flagged} join-via-friend), careful={Careful}, {Running} running, {Expired} expired, {Deselected} deselected",
                target.GetType().Name, targets.Count, plan.Direct.Count, plan.Flagged.Count, careful,
                result.Breakdown.Running, result.Breakdown.Expired, result.Breakdown.Deselected);
            if (targets.Count == 0)
            {
                StatusBanner = result.ZeroEligibleBanner;
                return;
            }

            // A public place needs #1 to land before the rest have an address to aim at. A private
            // server already IS one address, so it keeps the pre-v1.14 single-shot dispatch.
            ServerInstance? squadServer = null;
            Func<AccountSummary, DateTimeOffset, Task<LaunchTarget?>>? resolveTailTarget = target is LaunchTarget.Place
                ? async (first, launchedAtUtc) =>
                {
                    StatusBanner = Loc.Format("Shell_Msg_WaitingForLanding", first.RenderName);
                    squadServer = await WaitForServerInstanceAsync(first, launchedAtUtc).ConfigureAwait(true);
                    if (squadServer is null)
                    {
                        StatusBanner = Loc.Format("Shell_Msg_CouldntReadServer", first.RenderName);
                        return null;
                    }
                    return ServerInstanceTargeting.Upgrade(target, squadServer);
                }
            : null;

            // A person clicked: a batch of more than one account may be offered the update first.
            var askUpdate = targets.Count > 1;

            // Phase 1 — direct batch (byte-identical to today when nothing is flagged + careful off).
            if (plan.Direct.Count > 0
                && !await DispatchBatchAsync(
                    plan.Direct,
                    overrideTarget: target,
                    launchingBanner: (summary, n, total) => Loc.Format("Shell_Msg_JoiningServerProgress", summary.RenderName, n, total),
                    waitForLanding: careful,
                    resolveTailTarget: resolveTailTarget,
                    askUpdate: askUpdate))
            {
                return;
            }

            // Phases 2 and 3: flagged accounts wait for a landed direct-batch anchor and follow it.
            // No anchor means one ask for the whole group; they never join directly on their own.
            IReadOnlyList<AccountSummary> releasedFlagged = [];
            string? leftStoppedBanner = null;
            if (plan.Flagged.Count > 0)
            {
                (releasedFlagged, leftStoppedBanner, var held) = await ReleaseFlaggedAfterAnchorAsync(
                    plan.Direct,
                    plan.Flagged,
                    CancellationToken.None,
                    careful: careful,
                    followsDirectBatch: plan.Direct.Count > 0,
                    joinDirectly: async cleared =>
                    {
                        if (plan.Direct.Count == 0)
                        {
                            // No Phase 1 ran, so the pre-warm gate never fired for this squad. Route
                            // through DispatchBatchAsync so an install-pending update still serializes
                            // #1, and #1 defines the server the rest aim at.
                            return await DispatchBatchAsync(
                                cleared,
                                overrideTarget: target,
                                launchingBanner: (summary, n, total) => Loc.Format("Shell_Msg_JoiningServerFallbackProgress", summary.RenderName, n, total),
                                waitForLanding: careful,
                                resolveTailTarget: resolveTailTarget,
                                askUpdate: askUpdate);
                        }
                        else
                        {
                            // Phase 1 already ran the pre-warm decision. A squad server read during
                            // phase 1 still applies: aim these at the server the direct batch is in.
                            return await ReleaseBatchAsync(
                                cleared,
                                overrideTarget: ServerInstanceTargeting.Upgrade(target, squadServer),
                                launchingBanner: (summary, n, total) => Loc.Format("Shell_Msg_JoiningServerFallbackProgress", summary.RenderName, n, total),
                                startIndex: 0,
                                waitForLanding: careful,
                                followsEarlierLaunch: true);
                        }
                    });
                if (held)
                {
                    return;
                }
            }

            StatusBanner = leftStoppedBanner ?? cut?.BannerIfLaunched() ?? result.PartialBanner(targets.Count, Loc.Get("Shell_Launch_VerbSquad"), plan.FollowMarkedCount, suppressFollowClause: !HasMultipleAccounts);

            // Everyone was aimed at one specific server — check with presence who actually made it.
            // Fire-and-forget: the verdict is up to four minutes out (ServerLandingGate.MaxWait,
            // raised from 90 s after the 2026-08-02 squad queued instead of being rejected) and the
            // batch is done either way.
            if (squadServer is not null)
            {
                var dispatched = plan.Direct.Concat(releasedFlagged).ToList();
                PendingServerVerification = VerifySquadLandingsAsync(dispatched, squadServer, DateTimeOffset.UtcNow);
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>
    /// Wait for one account to be IN a game and report WHICH server, so the rest of a squad can be
    /// aimed at it. Bounded by <see cref="AnchorGate.MaxWait"/> — the same physical wait the anchor
    /// gate measures, plus the job id. Null on timeout, on privacy withholding the job id, or if the
    /// account never lands; every caller falls back to launching into the game.
    /// </summary>
    private async Task<ServerInstance?> WaitForServerInstanceAsync(AccountSummary summary, DateTimeOffset launchedAtUtc)
    {
        var deadline = DateTime.UtcNow + SquadServerResolveMaxWait;
        while (true)
        {
            // Freshness matters here for the same reason it does in ServerLandingGate: only a
            // reading taken after the launch describes the client we just started.
            if (summary.PresenceUpdatedAtUtc is { } at && at > launchedAtUtc
                && summary.InGame && summary.CurrentServer is { } server)
            {
                _log.LogInformation("Squad server resolved from {Account}: place={PlaceId} job={JobId}.",
                    summary.DisplayName, server.PlaceId, server.JobId);
                return server;
            }

            if (ServerLandingGate.WaitExpired(DateTime.UtcNow, deadline))
            {
                _log.LogWarning(
                    "No server id from {Account} within {Cap}s (inGame={InGame}); the rest of the squad joins the game instead.",
                    summary.DisplayName, (int)AnchorGate.MaxWait.TotalSeconds, summary.InGame);
                return null;
            }

            try
            {
                await _presenceService.RequestImmediateRefreshAsync(summary.Id).ConfigureAwait(true);
            }
            catch (Exception ex)
            {
                _log.LogDebug(ex, "Squad server-resolve presence refresh failed for {AccountId}; falling back to the background poll.", summary.Id);
            }

            await Task.Delay(ServerVerificationPollInterval).ConfigureAwait(true);
        }
    }

    /// <summary>
    /// Check each squad member against the server they were aimed at and name the ones who missed.
    /// "We're all together" is the entire point of Squad Launch, so a partial miss is worth saying
    /// out loud; a clean sweep says nothing.
    /// </summary>
    private async Task VerifySquadLandingsAsync(
        IReadOnlyList<AccountSummary> dispatched, ServerInstance requested, DateTimeOffset launchedAtUtc)
    {
        var outcomes = await Task.WhenAll(dispatched.Select(async summary =>
            (summary, outcome: await AwaitServerLandingAsync(summary, requested, launchedAtUtc).ConfigureAwait(true))))
            .ConfigureAwait(true);

        // Split by outcome, not by "missed": one group should recycle and the other must not.
        // A queued account is one spot away from where it wants to be; recycling throws that away.
        var elsewhere = outcomes
            .Where(o => o.outcome is ServerLandingOutcome.LandedElsewhere)
            .Select(o => o.summary.RenderName)
            .ToList();
        var notInYet = outcomes
            .Where(o => o.outcome is ServerLandingOutcome.NeverLanded)
            .Select(o => o.summary.RenderName)
            .ToList();

        _log.LogInformation(
            "Squad landing check for server {JobId}: {Elsewhere} elsewhere, {NotInYet} not in yet, of {Total}.",
            requested.JobId, elsewhere.Count, notInYet.Count, dispatched.Count);

        if (ServerLandingReport.ComposeSquadMiss(elsewhere, notInYet, dispatched.Count) is { } banner)
        {
            StatusBanner = banner;
        }
    }

    /// <summary>
    /// Open the per-row "Join by link" paste modal. Triggered when the user picks the
    /// <see cref="JoinByLinkSentinel"/> entry in their game dropdown. The modal parses the
    /// pasted URL via <see cref="LaunchTarget.FromUrl"/> and, if valid, fires a one-shot launch
    /// for this account into that target. Doesn't persist anywhere — it's the "play once into
    /// what someone DM'd me" path.
    /// </summary>
    public async Task OpenJoinByLinkAsync(AccountSummary? summary)
    {
        if (summary is null) return;

        if (JoinByLinkPicker(summary.RenderName) is { } pick)
        {
            var (target, saveToLibrary) = pick;
            await JoinByLinkSave.ApplyAsync(_api, _favorites, _privateServerStore, target, saveToLibrary, _log);
            if (saveToLibrary && target is LaunchTarget.Place)
            {
                // ApplyAsync already swallowed any save failure; reload is best-effort.
                // PrivateServer saves don't need this — the Library sheet lists from the
                // store directly on next open.
                await ReloadGamesAsync();
            }
            await LaunchAccountAsync(summary, OneWindowMode.Ask, overrideTarget: target);
        }
    }

    /// <summary>
    /// Resolve the MAIN account as a friends-list source for a picker opened on <paramref name="openedRow"/>.
    /// Returns null when there's no main, the main IS the opened row, or the main's RobloxUserId can't be
    /// resolved (missing/corrupt cookie, expired session, or profile-fetch failure) — every one of which
    /// collapses the picker to single-source. Resolves + persists the main's userId on demand (soft-fail),
    /// mirroring the opened-row resolution in <see cref="OpenFriendFollowAsync"/>.
    /// </summary>
    internal async Task<FriendSource?> TryResolveMainFriendSourceAsync(AccountSummary openedRow)
    {
        var main = MainAccount;
        if (main is null || main.Id == openedRow.Id)
        {
            return null;
        }

        long userId = main.RobloxUserId ?? 0;
        if (userId <= 0)
        {
            try
            {
                var cookie = await _accountStore.RetrieveCookieAsync(main.Id);
                var profile = await _api.GetUserProfileAsync(cookie);
                userId = profile.UserId;
                main.RobloxUserId = userId;
                try
                {
                    await _accountStore.UpdateRobloxUserIdAsync(main.Id, userId);
                }
                catch (Exception persistEx)
                {
                    _log.LogDebug(persistEx, "Couldn't persist main RobloxUserId {AccountId} (Friends modal).", main.Id);
                }
            }
            catch (Exception ex)
            {
                // Any failure (missing/corrupt cookie, expired session, fetch) collapses to single-source —
                // the user can still browse the opened account's own friends.
                _log.LogDebug(ex, "Couldn't resolve main's userId for Friends modal {AccountId}; single-source fallback.", main.Id);
                return null;
            }
        }

        return new FriendSource(main.Id, userId, main.DisplayName, IsMain: true);
    }

    /// <summary>
    /// Open the Friends modal for one account. Resolves the Roblox userId on first open
    /// (cached on <see cref="AccountSummary"/> for subsequent opens). After the modal closes,
    /// if the user picked a friend to follow, fire the launch with that target.
    /// </summary>
    internal async Task OpenFriendFollowAsync(AccountSummary? summary)
    {
        if (summary is null) return;

        string cookie;
        try
        {
            cookie = await _accountStore.RetrieveCookieAsync(summary.Id);
        }
        catch (AccountStoreCorruptException)
        {
            ShowDpapiCorruptModal();
            return;
        }
        catch (Exception ex)
        {
            _log.LogDebug(ex, "RetrieveCookieAsync failed for friends modal {AccountId}", summary.Id);
            StatusBanner = Loc.Get("Shell_Msg_CouldntReadSession");
            return;
        }

        // Resolve userId if we don't already have it cached.
        long userId = summary.RobloxUserId ?? 0;
        if (userId <= 0)
        {
            try
            {
                var profile = await _api.GetUserProfileAsync(cookie);
                userId = profile.UserId;
                summary.RobloxUserId = userId;
                // Cycle 5: persist so the next session can skip this resolve.
                // Soft-fail — persist failure must not bubble to the friends-modal flow.
                try
                {
                    await _accountStore.UpdateRobloxUserIdAsync(summary.Id, userId);
                }
                catch (Exception persistEx)
                {
                    _log.LogDebug(persistEx, "Couldn't persist RobloxUserId for {AccountId} (Friends modal); will retry on next resolution.", summary.Id);
                }
            }
            catch (CookieExpiredException)
            {
                summary.SessionExpired = true;
                StatusBanner = Loc.Format("Shell_Msg_SessionExpiredReauth", summary.RenderName);
                return;
            }
            catch (Exception ex)
            {
                _log.LogDebug(ex, "Couldn't resolve userId for friends modal {AccountId}", summary.Id);
                StatusBanner = Loc.Get("Shell_Msg_CouldntReachFriends");
                return;
            }
        }

        // Build the picker's friend sources: the opened row is always a source (and always the
        // launcher); the main is added as the default source when present and distinct, so main's
        // friends show first (alts usually have empty lists). The window retrieves each source's
        // cookie fresh per refresh — never holds plaintext for its lifetime.
        var rowSource = new FriendSource(summary.Id, userId, summary.DisplayName, summary.IsMain);
        var mainSource = await TryResolveMainFriendSourceAsync(summary);
        var (sources, defaultIndex) = FriendSourcePlan.Build(rowSource, mainSource);

        if (FriendFollowPicker(sources, defaultIndex, summary.Id) is { } pick)
        {
            // Re-run the same land-at-home guard FollowAltAsync uses, against the friend's presence
            // snapshot carried out of the modal. The modal already gates the button on this, but we
            // re-check here so the launch decision is owned by one shared rule (EvaluateFollow) and
            // a privacy-hidden / stale-presence target gets a clear message instead of a silent
            // bounce to the Roblox home page.
            var decision = EvaluateFollow(pick.Presence, pick.FriendName ?? Loc.Get("Shell_Msg_ThatFriend"));
            if (!decision.CanFollow)
            {
                StatusBanner = decision.BlockedMessage!; // non-null whenever CanFollow is false (see FollowDecision.Block)
                return;
            }
            await LaunchAccountAsync(summary, OneWindowMode.Ask, overrideTarget: pick.Target);
        }
    }

    /// <summary>
    /// Send the tracked Roblox window for this account a graceful close (CloseMainWindow).
    /// Falls back to Kill if a second click arrives while still tracking.
    /// </summary>
    /// <summary>
    /// Stops a client, and actually checks whether it stopped (F-111, F-109).
    /// </summary>
    /// <remarks>
    /// <para>
    /// THE OLD SHAPE WAS <c>if (!RequestClose(id)) Kill(id);</c>, and it was inert. RequestClose
    /// returned <c>Process.CloseMainWindow()</c>, which says whether the message was POSTED, not
    /// whether the window closed — so it returned true, the escalation never ran, and the first
    /// press of Stop did nothing at all. Measured 2026-08-20 against a live in-game client: still
    /// running, still titled, thirty seconds after the click. The second press worked only because
    /// CloseMainWindow happened to return false by then, which is why this looked like a
    /// two-click button rather than a broken one.
    /// </para>
    /// <para>
    /// Now: ask the way clicking the X asks, then WAIT and re-check, then force. The wait is ten
    /// seconds because an in-game Roblox answers a close by raising its own confirm dialog — drawn
    /// inside the game surface, invisible to this process — and a person has to click it. Only that
    /// clean exit persists Roblox's own settings, which is why forcing immediately is opt-in
    /// rather than the default.
    /// </para>
    /// </remarks>
    internal async Task StopAccountAsync(AccountSummary? summary)
    {
        if (summary is null || !_processTracker.IsTracking(summary.Id))
        {
            return;
        }

        var pid = summary.RunningPid;
        _log.LogInformation("StopAccount {AccountId} (pid {Pid})", summary.Id, pid);
        ExpectClose(summary.Id);

        var auto = false;
        try { auto = await _settings.GetAutoForceStopAsync().ConfigureAwait(true); }
        catch (Exception ex) { _log.LogDebug(ex, "Auto-force-stop read failed; using the default wait."); }

        Core.Diagnostics.ClientWindowState? snapshot = null;

        try
        {
            var outcome = await Core.Diagnostics.ClientStopSequence.RunAsync(
                hasExited: () => !_processTracker.IsTracking(summary.Id),
                askToClose: () => _processTracker.RequestClose(summary.Id),
                forceKill: () =>
                {
                    // Read the window BEFORE killing — a dead process has none. This is the only
                    // chance to keep what Roblox will never get to save.
                    if (pid is int p) snapshot = Core.Diagnostics.ClientWindowState.Read(p);
                    _processTracker.Kill(summary.Id);
                },
                onSecondsRemaining: secs => _ui.Invoke(() =>
                    summary.StoppingSecondsRemaining = secs > 0 ? secs : null),
                delay: (d, ct) => Task.Delay(d, ct),
                grace: auto ? TimeSpan.Zero : Core.Diagnostics.ClientStopSequence.DefaultGrace)
                .ConfigureAwait(true);

            _log.LogInformation("StopAccount {AccountId} finished: {Outcome}.", summary.Id, outcome);

            if (outcome == Core.Diagnostics.ClientStopOutcome.Forced
                && snapshot is { IsUsable: true } s
                && _globalBasicSettings is not null)
            {
                try
                {
                    await _globalBasicSettings
                        .WriteWindowStateAsync(s.Fullscreen, s.X, s.Y, s.Width, s.Height)
                        .ConfigureAwait(true);
                    _log.LogInformation(
                        "Put back the window state our force-close destroyed: fullscreen={Full}, {W}x{H} at ({X},{Y}).",
                        s.Fullscreen, s.Width, s.Height, s.X, s.Y);
                }
                catch (Exception ex)
                {
                    // Best-effort. Failing to restore a window size must never surface as a failed
                    // Stop — the client is already gone, which is what the user asked for.
                    _log.LogWarning(ex, "Could not write back the window state after a forced stop.");
                }
            }
        }
        finally
        {
            _ui.Invoke(() => summary.StoppingSecondsRemaining = null);
        }
    }

    /// <summary>
    /// Persist a new in-flight session row at launch time. Failures are non-fatal — history is
    /// comfort, not load-bearing — so any throw here just logs at debug.
    /// </summary>
    private async Task RecordSessionStartAsync(AccountSummary summary, LaunchTarget target, DateTimeOffset launchedAtUtc)
    {
        try
        {
            // Resolve a human-readable game name if we can. PrivateServer + Place know their
            // PlaceId; DefaultGame doesn't (the launcher resolves it internally), so fall back
            // to the row's SelectedGame name. FollowFriend has no place at all — null game name.
            string? gameName = null;
            long? placeId = null;
            var isPrivate = false;
            var isFollow = false;
            Guid? privateServerId = null;
            switch (target)
            {
                case LaunchTarget.PrivateServer ps:
                    placeId = ps.PlaceId;
                    isPrivate = true;
                    privateServerId = (await _privateServerStore.ListAsync())
                        .FirstOrDefault(sv => sv.PlaceId == ps.PlaceId && sv.Code == ps.Code)?.Id;
                    // Prefer the row's PS entry name (RenderName picks up the rename); fall back
                    // to a generic label if the row selection isn't a PS entry (override path).
                    gameName = summary.SelectedGame?.IsPrivateServer == true
                        ? summary.SelectedGame.RenderName
                        : summary.SelectedGame?.RenderName ?? $"Place {ps.PlaceId} (private server)";
                    break;
                case LaunchTarget.Place p:
                    placeId = p.PlaceId;
                    gameName = summary.SelectedGame?.RenderName ?? $"Place {p.PlaceId}";
                    break;
                case LaunchTarget.DefaultGame:
                    gameName = summary.SelectedGame?.Name;
                    placeId = summary.SelectedGame?.PlaceId;
                    break;
                case LaunchTarget.FollowFriend:
                    // No name: the row is marked a follow and the History page words it in the
                    // language being shown (SessionGameLabel). Until 2026-12-06 this wrote the
                    // label itself, so the row stayed in the language of the day it was written
                    // and the stats store could take the label for a game's name.
                    isFollow = true;
                    break;
            }

            var session = new LaunchSession(
                Id: Guid.NewGuid(),
                AccountId: summary.Id,
                AccountDisplayName: summary.RealRenderName,
                AccountAvatarUrl: summary.AvatarUrl,
                GameName: gameName,
                PlaceId: placeId,
                IsPrivateServer: isPrivate,
                LaunchedAtUtc: launchedAtUtc,
                EndedAtUtc: null,
                OutcomeHint: null,
                PrivateServerId: privateServerId,
                IsFollow: isFollow);

            _pendingSessionByAccountId[summary.Id] = session.Id;
            _latestSessionByAccountId[summary.Id] = session.Id;
            await _sessionHistory.AddAsync(session);
            if (placeId is null) _sessionsAwaitingPlace.Add(summary.Id); else _sessionsAwaitingPlace.Remove(summary.Id);
        }
        catch (Exception ex)
        {
            _log.LogDebug(ex, "Recording session start threw for account {AccountId}; continuing.", summary.Id);
        }
    }

    /// <summary>
    /// Stamps the history row's end. Called from exactly the places that stamp the row's
    /// <c>LastClosedAtUtc</c> under the v1.5 both-signals rule (process gone AND presence not
    /// in-game, or process gone for an account presence can never see), so History and the stats
    /// rollup measure the same session the row does. Until 2026-08-30 this fired unconditionally on
    /// <see cref="OnProcessExited"/>, sixteen days older than the both-signals rule and never
    /// revisited: a bootstrapper-respawned client ended its row at the old pid's death.
    /// </summary>
    private async Task RecordSessionEndAsync(Guid accountId, DateTimeOffset endedAtUtc, string? outcomeHint)
    {
        if (!_pendingSessionByAccountId.TryGetValue(accountId, out var sessionId))
        {
            return;
        }
        _pendingSessionByAccountId.Remove(accountId);
        try
        {
            await _sessionHistory.MarkEndedAsync(sessionId, endedAtUtc, outcomeHint);
        }
        catch (Exception ex)
        {
            _log.LogDebug(ex, "Stamping session end threw for account {AccountId}; continuing.", accountId);
        }
        // v1.36: the row is stamped, so the panel's Recent and last played are current, and Robux
        // is the thing a session most likely changed (facts trigger 2, still gated by MinRefreshAge).
        _factsService?.Enqueue(accountId);
        var panel = AccountsSnapshot.FirstOrDefault(a => a.Id == accountId)?.Panel;
        if (panel is not null) await panel.RefreshAsync();
    }

    /// <summary>One local history read at load: every row's last played, with no collections, facts or icons (disk only).</summary>
    private async Task PrimeLastPlayedAsync()
    {
        try
        {
            var history = await _sessionHistory.ListAsync();
            _ui.Invoke(() => { foreach (var a in Accounts) a.Panel?.PrimeLastPlayed(history); });
        }
        catch (Exception ex) { _log.LogDebug(ex, "Priming last played threw; rows fill in on first refresh."); }
    }

    /// <summary>Startup, after the id backfill: panels that resolved open at load ask for their icons now (network lane).</summary>
    public void RequestIconsForOpenPanels()
        => _ui.Invoke(() => { foreach (var a in Accounts) if (a.Panel is { IsExpanded: true } p) _ = p.RefreshAsync(); });

    private async Task PersistPanelExpandedAsync(Guid accountId, bool open)
    {
        try { await _accountStore.SetPanelExpandedAsync(accountId, open); }
        catch (Exception ex) { _log.LogDebug(ex, "Persisting panel state threw for account {AccountId}; continuing.", accountId); }
    }

    /// <summary>
    /// Records how a launch turned out when it never ran: the row keeps a null end (no duration,
    /// nothing folds into uptime) and shows the hint. Retires the pending session so a later exit
    /// event for the account cannot stamp an end on a session that never started.
    /// </summary>
    private async Task RecordSessionOutcomeAsync(Guid accountId, string outcomeHint)
    {
        if (!_pendingSessionByAccountId.TryGetValue(accountId, out var sessionId))
        {
            return;
        }
        _pendingSessionByAccountId.Remove(accountId);
        try
        {
            await _sessionHistory.MarkOutcomeAsync(sessionId, outcomeHint);
        }
        catch (Exception ex)
        {
            _log.LogDebug(ex, "Recording session outcome threw for account {AccountId}; continuing.", accountId);
        }
    }

    private void OnProcessAttached(object? sender, RobloxProcessEventArgs e)
    {
        ScheduleSignInCheckAfterAttach(e);

        // The client's own log is followed from here (Roadmap Now 1). A plain call that returns at once:
        // the watch reads on its own loop, and no launch waits on it.
        ClientLogs.OnAttached(e.AccountId, AccountsSnapshot.FirstOrDefault(a => a.Id == e.AccountId)?.RobloxUserId, e.Pid, e.OccurredAtUtc);

        // The launched client is up and can now read the stamped identity for captcha
        // branding. Tell its defender to wind down after the post-attach grace (v1.6.0
        // item 9). Normal path: attach in ~1-2s → defends ~12s total (attach + grace),
        // same protective behavior as the old fixed window, just measured from attach.
        AppStorageDefender? defender;
        lock (_defendersLock)
        {
            _defendersByAccountId.TryGetValue(e.AccountId, out defender);
        }
        defender?.NotifyConsumed();

        // A launch attached: one good day toward the rating ask. Recorded and nothing more, so
        // the ask can never appear in the middle of a launch (it shows at the next startup).
        _ratingAsk?.RecordSuccessfulLaunch();

        _ui.Invoke(() =>
        {
            // A new client is a new session for the log's alerts: what was said, or was waiting to be
            // said, about the client before it is over.
            _logAlertSent.Remove(e.AccountId);
            _logDropAwaitingPresence.Remove(e.AccountId);

            var summary = Accounts.FirstOrDefault(a => a.Id == e.AccountId);
            if (summary is null) return;
            summary.IsRunning = true;
            summary.RunningPid = e.Pid;
            summary.RunningSinceUtc = e.OccurredAtUtc;
            summary.StatusText = string.Empty;
            // Read now, not at the join: Roblox can update while this client is still open.
            _versionAtAttach.Remove(e.AccountId);
            if (_seenWorking is not null && RobloxVersionRead() is { } version)
            {
                _versionAtAttach[e.AccountId] = (e.Pid, version);
            }
            LiveProcessCount = _processTracker.Attached.Count;
            OnPropertyChanged(nameof(CompactRows));
            OnPropertyChanged(nameof(HasCompactRows));
            RelayCommand.RaiseCanExecuteChanged();
            DiscordPresence?.Refresh();
        });
    }

    private void OnProcessExited(object? sender, RobloxProcessEventArgs e)
    {
        // Keyed by account. A superseded exit is the OLDER client of an account that was launched
        // again while it was running; the row now describes the newer client (RunningPid, RunningSinceUtc,
        // IsRunning), and clearing it would show a live client as not running. Nothing is stamped
        // closed, no session ends, no presence refresh is needed: the account never stopped.
        // The log watch is told first: it keys by pid, and ignores the exit of a client the account replaced.
        ClientLogs.OnExited(e.AccountId, e.Pid);
        if (e.Superseded) return;

        _ui.Invoke(() =>
        {
            var summary = Accounts.FirstOrDefault(a => a.Id == e.AccountId);
            if (summary is null) return;

            // Read before the clear below: an exit event for a row that was not running (a stale or
            // duplicate delivery) is not a drop-out.
            var wasRunning = summary.IsRunning;

            // The pid is genuinely gone — always clear process state.
            summary.IsRunning = false;
            summary.RunningPid = null;
            summary.RunningSinceUtc = null;

            // v1.5.0 anti-ghost rule: do NOT unconditionally stamp LastClosedAtUtc. A row is
            // "Closed" only when BOTH presence and process tracking agree it's gone. The Roblox
            // anti-multilaunch bootstrapper kills the pid we attached to and respawns the real
            // client under a new pid we never claimed — if we stamped "Closed" here while
            // presence still reports in-game, the live client reads "Closed" (the ghost).
            if (summary.InGame)
            {
                // Process gone but presence still in-game (the ghost case). Don't stamp Closed.
                // Fire a fast-confirm re-poll: if the window is truly gone the next presence
                // event will stamp the close via OnAccountPresenceUpdated; if it's still up the
                // row keeps showing "In <game>". The history end-stamp is deferred with it (see
                // ApplyPresence): the respawned client is the same session, still running.
                _ = _presenceService.RequestImmediateRefreshAsync(e.AccountId);
            }
            else if (summary.RobloxUserId is > 0)
            {
                // Presence-capable account, currently not in-game — both signals agree it's
                // closed, so stamp it now. Still fast-confirm to keep presence current.
                summary.LastClosedAtUtc = e.OccurredAtUtc;
                _ = RecordSessionEndAsync(e.AccountId, e.OccurredAtUtc, outcomeHint: null);
                _ = _presenceService.RequestImmediateRefreshAsync(e.AccountId);
            }
            else
            {
                // No RobloxUserId — presence can never run for this account, so process tracking
                // is the only signal. Keep the pre-v1.5.0 behavior: stamp the close immediately.
                summary.LastClosedAtUtc = e.OccurredAtUtc;
                _ = RecordSessionEndAsync(e.AccountId, e.OccurredAtUtc, outcomeHint: null);
            }

            // The dropped-out alert for an account presence can no longer see. A session-expired (401)
            // or rate-limited (403) account is out of the poll and its presence fields were cleared, so
            // ApplyPresence never confirms its close and, before 2026-11-17, nobody was told. The
            // process exit is the only signal left, so it raises here, through the same RaiseAlerts
            // and the same user-asked-for-it suppression. Not-expired accounts stay with presence.
            //
            // No respawn deferral: the bootstrapper's kill-and-respawn happens in the seconds after a
            // launch, and the tracker has no re-attach for it at all (TrackLaunchAsync returns at the
            // first attach; the respawned pid is never claimed). An account that went expired was
            // launched long before, since launching needs a live cookie, and a second launch of a
            // running account is already filtered as Superseded above.
            if (wasRunning && (summary.SessionExpired || summary.SessionLimited))
            {
                RaiseDropOutForUnpolledAccount(summary, e.OccurredAtUtc);
            }

            LiveProcessCount = _processTracker.Attached.Count;
            OnPropertyChanged(nameof(CompactRows));
            OnPropertyChanged(nameof(HasCompactRows));
            RelayCommand.RaiseCanExecuteChanged();
            DiscordPresence?.Refresh();
        });

        RecordClientExit(e);
        CheckForStaleHandoff(e);
        CheckSignInAtShortExit(e);
        CheckForTrayHandoff(e);

        // The history end-stamp rides the same both-signals rule as LastClosedAtUtc above (fired
        // fire-and-forget from inside the branches that stamp the close). Until 2026-08-30 it was
        // stamped here unconditionally, so a bootstrapper-respawned client ended its history row
        // and its uptime at the OLD pid's death while the row correctly stayed "In <game>".
    }

    /// <summary>
    /// Presence poll landed for one account (v1.5.0). Authoritative for <em>display</em>:
    /// in-game state + game name. Events arrive on threadpool threads (the poller runs up to 4
    /// concurrent), so marshal to the dispatcher before touching the UI-bound summary. Spec
    /// §"Components > 2" + "Data flow."
    /// </summary>
    private void OnAccountPresenceUpdated(object? sender, AccountPresenceEventArgs e)
        => _ui.Invoke(() => ApplyPresence(e));

    /// <summary>
    /// UI-thread body of the facts handler (internal for tests). Keyed by id: a row is only ever
    /// touched by the facts fetched with ITS cookie, so facts for account A cannot land on row B.
    /// </summary>
    internal void ApplyFacts(Guid accountId, AccountFacts facts)
    {
        var summary = Accounts.FirstOrDefault(a => a.Id == accountId);
        if (summary is not null)
        {
            summary.Facts = facts;
        }
    }

    /// <summary>
    /// UI-thread body of the backfill handler (internal for tests): the live row learns its
    /// resolved Roblox user id, so presence starts polling it this session instead of after a restart.
    /// </summary>
    internal void ApplyUserIdResolved(Guid accountId, long userId)
    {
        var summary = Accounts.FirstOrDefault(a => a.Id == accountId);
        if (summary is not null)
        {
            summary.RobloxUserId = userId;
        }
    }

    /// <summary>
    /// UI-thread body of the presence handler (internal for tests — <see cref="OnAccountPresenceUpdated"/>
    /// marshals to it, same seam shape as <see cref="ApplySessionExpired"/>).
    /// </summary>
    internal void ApplyPresence(AccountPresenceEventArgs e)
    {
        {
            var summary = Accounts.FirstOrDefault(a => a.Id == e.AccountId);
            if (summary is null) return;
            // A presence poll landing means Roblox is answering this cookie again — clear Limited.
            summary.SessionLimited = false;
            summary.SessionRefused = false;
            summary.SessionNeedsVerification = false; // same reasoning: Roblox is answering this cookie again
            summary.PresenceUpdatedAtUtc = e.OccurredAtUtc;

            if (e.PresenceType == UserPresenceType.InGame)
            {
                // Stamp the in-game-since time on the transition into a game OR on a game switch
                // (place id changed), so the "· {age}" tail resets when they hop games.
                if (!summary.InGame || e.PlaceId != summary.CurrentPlaceId)
                {
                    summary.InGameSinceUtc = e.OccurredAtUtc;
                }
                summary.CurrentPlaceId = e.PlaceId;
                summary.CurrentGameName = e.GameName;
                summary.PresenceState = e.PresenceType;
                if (e.PlaceId is { } landed && _pendingSessionByAccountId.TryGetValue(summary.Id, out var openRow)
                    && _sessionsAwaitingPlace.Remove(summary.Id))
                {
                    _ = _sessionHistory.UpdateGameAsync(openRow, e.GameName, landed, privateServerId: null);
                }
                // WHICH server, not just which game (v1.14). Null when privacy or timing withheld
                // the job id — Recycle then behaves exactly as it did before this feature.
                summary.CurrentServer = e.Server;
                // Presence is the join signal for a client whose log names nothing. Only for a client
                // RoRoRo is running, not stopped at a check, and a reading taken since it attached:
                // presence also reports games played on a phone.
                if (summary is { IsRunning: true, CheckPending: false, RunningPid: { } pid }
                    && e.OccurredAtUtc >= summary.RunningSinceUtc)
                {
                    RecordSeenWorking(summary.Id, pid);
                }
            }
            else
            {
                // Capture combined active state, and whether this row was actually InGame, BEFORE
                // mutating presence so we can tell whether this poll is the moment the row went
                // fully inactive. The game name goes with it: the dropped-out alert wants to say
                // WHICH game the account fell out of, and the lines below have already blanked it
                // by the time that alert is built.
                var wasActive = summary.InGame || summary.IsRunning;
                var wasInGame = summary.InGame;
                var lastGameName = summary.CurrentGameName;

                summary.PresenceState = e.PresenceType;
                summary.CurrentGameName = null;
                summary.CurrentPlaceId = null;
                summary.CurrentServer = null;
                summary.InGameSinceUtc = null;
                // MINOR 1 (re-review, 2026-08-03; corrected 2026-09-29 — I5): an account cannot
                // join a genuinely different server — public or private — without first fully
                // leaving whatever it was in, so the InGame -> not-InGame TRANSITION is the
                // deterministic point to drop a private-server LastLaunchTarget, not merely
                // "presence says not-in-game right now". A launching client reads not-in-game (or
                // Offline) on every poll before its first InGame reading ever lands — PresenceService
                // polls every 25s, and a real Roblox launch routinely takes longer than that to
                // finish loading — so clearing unconditionally here wiped the just-recorded proof
                // before the launched client had a chance to report InGame at all, which made a
                // flagged alt given the SAME private-server link get refused (MainNotInThatServer)
                // instead of following. Gating on wasInGame keeps the stale-credential guard for an
                // actual leave: without it, a stale private code from an earlier launch would keep
                // attaching itself to a later PUBLIC server of the same place (place matching alone
                // can't catch this, and the blocking-finding fix above deliberately stopped
                // requiring presence to agree on place at all). A within-session universe teleport
                // never passes through this branch — CurrentServer just gets a fresh (place, job)
                // while PresenceState stays InGame the whole time — so a genuinely continuous
                // private-server session's credential survives exactly as intended.
                if (wasInGame)
                {
                    summary.LastLaunchTarget = null;
                }

                // A drop Roblox's client log reported, with the window still open (Roadmap Now 1).
                // The log line stands in for "the process is gone", which the rule below waits for and
                // which never came on 2026-12-09: the window sat disconnected for three hours.
                if (summary.IsRunning && _logDropAwaitingPresence.TryGetValue(summary.Id, out var loggedDrop))
                {
                    RaiseLandingAlert(summary, loggedDrop, lastGameName);
                }

                // Presence-confirmed close: the row was active, presence now says not-in-game,
                // and the process is also gone — both signals agree, so stamp the close. This is
                // the close-stamp the deferred OnProcessExited handed off to presence (the ghost
                // case resolving once the respawned client truly closes).
                if (wasActive && !summary.IsRunning)
                {
                    summary.LastClosedAtUtc = e.OccurredAtUtc;
                    // Same rule, same moment, for History and the stats rollup: this is where the
                    // ghost case's deferred end-stamp lands (a no-op when no launch of ours is
                    // pending, e.g. a client that was only ever re-attached).
                    _ = RecordSessionEndAsync(summary.Id, e.OccurredAtUtc, outcomeHint: null);

                    // The dropped-out alert rides the SAME both-signals-agree rule, deliberately.
                    // The ghost case (process killed by the anti-multilaunch bootstrapper, client
                    // respawned under a new pid) is a false alarm we already know how to suppress —
                    // paging someone at 3am for it would burn the feature's credibility on the
                    // first night. RenderName, never DisplayName: streamer mode holds outbound.
                    //
                    // A close the user ASKED for is the other false alarm — see _expectedCloses.
                    if (WasCloseExpected(summary.Id, e.OccurredAtUtc))
                    {
                        _expectedCloses.Remove(summary.Id);
                        _log.LogDebug("Suppressed a dropped-out alert for {AccountId}: the close was user-initiated.", summary.Id);
                    }
                    else if (LogAlreadySpokeForThisSession(summary.Id))
                    {
                        // One alert a session from the log; the close that follows is the same news.
                    }
                    else
                    {
                        // Both names travel: RenderName is what every destination shows by
                        // default, DisplayName is used only by the clan channel. See AlertTrigger.
                        RaiseAlerts([new AlertTrigger(
                            AlertKind.AccountDroppedOut, summary.Id, summary.RenderName,
                            summary.DisplayName, lastGameName, PrivateBytes: null, e.OccurredAtUtc,
                            Reason: TakeAwaitedDropReason(summary.Id))]);
                    }
                }
            }

            // Mirror the OnProcessAttached/Exited refresh shape so command-enablement (LaunchAll
            // CanExecute keys off InGame || IsRunning) and the compact view stay in sync.
            // LiveProcessCount is process-only, so it isn't touched here.
            OnPropertyChanged(nameof(CompactRows));
            OnPropertyChanged(nameof(HasCompactRows));
            RelayCommand.RaiseCanExecuteChanged();
            DiscordPresence?.Refresh();
        }
    }

    /// <summary>
    /// Presence poll returned 401 for one account (v1.5.0) — the cookie died between launches.
    /// Flip the row to the yellow "Session expired" badge. Marshalled to the dispatcher because
    /// the poller raises this off a threadpool thread. Spec §"Error handling" (401 from presence).
    ///
    /// Re-flag race guard (2026-07-03): the decision is made HERE, on the UI thread, where both
    /// this flip and reauth's tag-clear (<see cref="ReauthenticateAsync"/> sets SessionExpired =
    /// false as its last act) run — so whichever the dispatcher processes last wins consistently.
    /// If the account's live cookie generation is past the one this poll captured at start, a
    /// reauth replaced the cookie mid-poll and this 401 is stale — drop it rather than clobber a
    /// session the user just refreshed. reauth's UpdateCookieAsync bumps the generation before its
    /// tag-clear, so a suppressed flip can never resurrect the expired badge.
    /// </summary>
    private void OnAccountSessionExpired(object? sender, AccountSessionExpiredEventArgs e)
        => _ui.Invoke(() => ApplySessionExpired(e.AccountId, e.PolledCookieGeneration));

    /// <summary>
    /// UI-thread body of the 401 handler (internal for tests — <see cref="OnAccountSessionExpired"/>
    /// marshals to it). Runs the re-flag-race guard then flips the row. Must run on the UI thread so
    /// the generation read + flip are serialized against reauth's cookie-update + tag-clear.
    /// </summary>
    internal void ApplySessionExpired(Guid accountId, int polledCookieGeneration)
    {
        var summary = Accounts.FirstOrDefault(a => a.Id == accountId);
        if (summary is null) return;

        var currentGeneration = _accountStore.GetCookieGeneration(accountId);
        if (currentGeneration != polledCookieGeneration)
        {
            _log.LogDebug(
                "Presence 401 for {AccountId} dropped — cookie was re-authed since the poll started (gen {Polled} -> {Current}).",
                accountId, polledCookieGeneration, currentGeneration);
            return;
        }

        RememberGameForAlert(summary);
        summary.SessionExpired = true;
        // An expired account leaves the presence poll, so whatever presence last said would freeze
        // ("In <game>" forever, and OnProcessExited's InGame branch would wait for a confirming poll
        // that never comes). Clear it the way ApplySessionLimited does. Only presence fields move:
        // IsRunning/RunningPid stay (the client is still up), and nothing is stamped closed and no
        // session end is recorded here. The process exit does both, through its not-in-game branch.
        summary.PresenceState = UserPresenceType.Offline;
        summary.CurrentGameName = null;
        summary.InGameSinceUtc = null;
        RelayCommand.RaiseCanExecuteChanged();
        DiscordPresence?.Refresh();
    }

    private void OnAccountSessionLimited(object? sender, Guid accountId)
        => _ui.Invoke(() => ApplySessionLimited(accountId));

    /// <summary>
    /// UI-thread body of the session-limited handler (internal for tests — <see cref="OnAccountSessionLimited"/>
    /// marshals to it, same seam shape as <see cref="ApplyPresence"/>/<see cref="ApplySessionExpired"/> —
    /// <c>Application.Current</c> is null off a real WPF host, so a test calling the raw event
    /// handler would silently no-op instead of exercising this body).
    /// </summary>
    internal void ApplySessionLimited(Guid accountId)
    {
        var summary = Accounts.FirstOrDefault(a => a.Id == accountId);
        if (summary is null) return;
        RememberGameForAlert(summary);
        summary.SessionLimited = true;
        summary.PresenceState = UserPresenceType.Offline;  // clear the frozen "In game"
        summary.CurrentGameName = null;
        summary.InGameSinceUtc = null;
        RelayCommand.RaiseCanExecuteChanged();
        DiscordPresence?.Refresh();
    }

    /// <summary>
    /// Coalesced, edge-triggered idle-warn crossing from <see cref="IActivityMonitor"/> (v1.8).
    /// Marshalled to the UI thread because the monitor's sample timer raises this off its own
    /// timer thread, mirroring <see cref="OnAccountSessionLimited"/>.
    /// </summary>
    private void OnActivityWarnCrossed(object? sender, IReadOnlyList<Guid> crossed)
        => _ui.Invoke(() => ApplyActivityWarnCrossed(crossed));

    /// <summary>
    /// UI-thread body of the idle-crossing handler (internal for tests — same seam shape as
    /// <see cref="ApplySessionLimited"/> and <see cref="ApplyPresence"/>, for the same reason:
    /// off a real WPF host a test calling the raw event handler would exercise this body anyway,
    /// but naming it makes the trigger shape assertable without a fake monitor).
    /// <para>
    /// v1.33 item 3. Until now this called <c>IdleAlertPresenter.Notify</c>, which took the COUNT
    /// of crossed accounts, checked one <c>MuteIdleAlerts</c> flag, and went straight to the tray —
    /// the third of three code paths that could put something on a user's screen, and the only one
    /// that knew nothing about destinations, the per-account mute or the quiet period. It now
    /// raises an <see cref="AlertKind.AccountIdle"/> trigger per account and routes like every
    /// other kind.
    /// </para>
    /// <para>
    /// THE GAME NAME IS LOOKED UP, not carried: <see cref="IActivityMonitor.WarnThresholdCrossed"/>
    /// hands over account ids and nothing else. Without the lookup every idle alert takes
    /// <c>WebhookPayload</c>'s no-game arm, and the one fact that makes the alert actionable —
    /// which game the account is about to be kicked out of — never reaches the screen.
    /// </para>
    /// <para>
    /// IDLE MEANS IN-GAME IDLE. A crossing for an account that presence does not report as
    /// <see cref="UserPresenceType.InGame"/> is dropped. Este's ruling 2026-10-07, correcting what
    /// item 1 shipped: the alert's whole value is that Roblox is about to kick the account out of a
    /// game it is earning in, and an account on the website, in Studio, or offline has nothing to
    /// be kicked out of. <see cref="UserPresenceType.Invisible"/> (the privacy filter) is dropped
    /// for the same reason read the other way — we cannot see that it is in a game, so we do not
    /// claim it is. The consequence, named rather than hidden: a user whose presence privacy keeps
    /// RoRoRo from reading their accounts gets no idle alerts at all, and nothing on screen says
    /// why.
    /// </para>
    /// <para>
    /// The gate is here and NOT in <see cref="IActivityMonitor"/>: <c>WarnLatched</c> answers "has
    /// this account newly gone quiet", which is true and useful regardless of presence and feeds
    /// more than alerts. This method is where "may we speak about it" is already decided.
    /// </para>
    /// <para>
    /// A crossing for an account with no row is dropped, <see cref="BuildMemoryAlerts"/>'s
    /// precedent: there is no name to say and no game to name, and "An account went idle" is worse
    /// than silence. Both names travel, the same contract every other kind follows —
    /// <c>RenderName</c> is what every destination shows, <c>DisplayName</c> is the real one and
    /// only the clan channel may use it (see <see cref="AlertTrigger"/>).
    /// </para>
    /// </summary>
    internal void ApplyActivityWarnCrossed(IReadOnlyList<Guid> crossed)
    {
        if (crossed is null || crossed.Count == 0) return;

        var nowUtc = DateTimeOffset.UtcNow;

        RaiseAlerts(crossed
            .Select(id => Accounts.FirstOrDefault(a => a.Id == id))
            .Where(row => row is not null)
            .Where(row => row!.InGame)
            .Select(row => new AlertTrigger(
                AlertKind.AccountIdle, row!.Id, row.RenderName, row.DisplayName,
                row.CurrentGameName, PrivateBytes: null, nowUtc))
            .ToList());
    }

    /// <summary>
    /// Passive 30s repaint of every row's memory chip from the watchdog's last completed sample.
    /// Task 7.
    /// </summary>
    private void RefreshMemoryChips() => ApplyMemory(_memoryWatchdog.GetSnapshot());

    /// <summary>
    /// Projects a <see cref="MemoryPressureSnapshot"/> onto the visible rows via
    /// <see cref="MemoryChipFormatter.Format"/>. <c>MemoryWarning</c> (and therefore the chip's
    /// "▲" and the Recycle button's visibility, see <c>MainWindow.xaml</c>'s
    /// <c>MemoryWarning</c> DataTrigger) is CONDITION-derived from this snapshot every time this
    /// runs — never edge-derived from "did a crossing just fire." <see cref="IMemoryWatchdog.PressureCrossed"/>
    /// is edge-triggered (fires once per latch), but the passive 30s ticker
    /// (<see cref="RefreshMemoryChips"/>) calls this same method with <c>warned</c> nowhere in
    /// sight — if MemoryWarning depended on which caller invoked this, the ticker's very next tick
    /// would silently erase a warning (and the Recycle button with it) while the underlying
    /// pressure condition still holds. Fixed 2026-08-01 (final-branch review CRITICAL 1) — the
    /// prior "warned: true only from PressureCrossed, warned: false from the ticker" shape did
    /// exactly that.
    /// <para>
    /// <c>account.OverCap</c> scopes the cap axis to the account that is actually over cap
    /// (deliberately per-row, unlike the old unconditional <c>warned: true</c> which painted every
    /// row the moment ANY one account crossed). The projection axis is machine-wide by design —
    /// <see cref="MemoryPressureSnapshot.MinutesToCeiling"/> describes the whole machine's runway,
    /// not any one client's — so every readable row shares that half of the verdict.
    /// </para>
    /// A row with no matching account in the snapshot (not yet launched, or launched after the
    /// last sample) is left untouched. Task 7.
    /// </summary>
    /// <summary>
    /// Fires when something alert-worthy happened. The composition root wires this to
    /// <c>AlertDispatcher.DispatchAsync</c>.
    /// <para>
    /// An event rather than an injected dispatcher, deliberately: this constructor already takes
    /// twenty-odd dependencies, and every one added means touching every construction site in the
    /// test suite. Routing, muting, cooldown, and delivery all live in the dispatcher — the view
    /// model's whole job here is to notice, name the account, and say when.
    /// </para>
    /// </summary>
    /// <summary>
    /// The streamer-identity provider this view model was built with, for tests that need to flip
    /// streamer mode the way the tray and plugins do — through the provider, not through
    /// <see cref="StreamerModeOn"/>'s setter. Null when no provider was resolved.
    /// </summary>
    internal Core.StreamerMode.IStreamerIdentityProvider? StreamerIdentityForTests => _streamerIdentity;

    internal event EventHandler<IReadOnlyList<AlertTrigger>>? AlertsRaised;

    /// <summary>
    /// The 30s ticker this view model already runs, offered to the rest of the app. Raised last on
    /// every tick, on the UI thread, with no payload — subscribers are expected to go and read
    /// whatever they care about.
    ///
    /// <para>Exists so a periodic chore elsewhere in the app does not stand up a second timer. The
    /// idle chips, the memory repaint, the pressure-clear check and the uptime mark all already
    /// ride this one cadence for that reason; this event extends the same bargain outside the view
    /// model. Its first subscriber is <c>App</c>'s metric-alert opt-in re-read, which needs a
    /// periodic pull because <c>IAppSettings</c> broadcasts no change event.</para>
    ///
    /// <para>Stopped by <see cref="StopPeriodicRefresh"/> along with everything else on the
    /// ticker, so a leaked view model does not keep firing this into a finished test.</para>
    /// </summary>
    internal event EventHandler? PeriodicTick;

    /// <summary>
    /// Seam: wait for the account's client to exit after auto-rejoin stopped it. The default polls
    /// <see cref="AccountSummary.IsRunning"/> every 500 ms for up to 15 s and returns either way;
    /// <see cref="RunAutoRejoinAsync"/> re-reads <c>IsRunning</c> afterwards and never launches a
    /// second client beside one that didn't exit. Tests replace it so nothing really waits.
    /// </summary>
    internal Func<Guid, Task> WaitForClientExitAsync { get; set; }

    private async Task DefaultWaitForClientExitAsync(Guid accountId)
    {
        var deadline = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(15);
        while (DateTimeOffset.UtcNow < deadline)
        {
            var row = Accounts.FirstOrDefault(a => a.Id == accountId);
            if (row is null || !row.IsRunning)
            {
                return;
            }
            await Task.Delay(500).ConfigureAwait(true);
        }
    }

    /// <summary>
    /// PeriodicTick subscriber. async void on purpose, with a catch-all: a throw anywhere in the
    /// pass, synchronous or after an await, is logged here and never reaches the ticker.
    /// </summary>
    private async void OnAutoRejoinTick(object? sender, EventArgs e)
    {
        try
        {
            await RunAutoRejoinAsync(DateTimeOffset.UtcNow).ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Auto-rejoin pass threw; the next tick tries again.");
        }
    }

    /// <summary>
    /// One auto-rejoin pass (spec item 6): offer every row to <see cref="AutoRejoinMonitor"/>, alert
    /// on a pause, and stop-and-relaunch each account it says is due. UI thread only. Never opens
    /// the flagged-launch prompt and never touches a client's window. A pass that starts while an
    /// earlier one is still waiting on a client to exit returns immediately.
    /// </summary>
    internal async Task RunAutoRejoinAsync(DateTimeOffset now)
    {
        if (_autoRejoinRunning)
        {
            return;
        }
        if (IsBusy)
        {
            // A batch (Launch multiple, Squad Launch) is running: its launches, stops and anchor
            // waits own the rows right now. Skip the whole pass, pending relaunches and the monitor
            // tick alike. The monitor isn't ticked, so nothing is spent; the next pass decides.
            return;
        }
        _autoRejoinRunning = true;
        try
        {
            // While Roblox's installer runs, nothing is rejoined. The monitor is still ticked, with every
            // row held as a check-pending one is, so the update is not counted as time out of a game and
            // its end releases no burst of rejoins.
            var updating = IsUpdatingRoblox;
            if (updating && !_rejoinHeldForUpdateLogged)
            {
                _rejoinHeldForUpdateLogged = true;
                _log.LogInformation("Auto-rejoin held: Roblox is updating.");
            }

            await RunPendingRelaunchesAsync(now).ConfigureAwait(true);

            // Every row, every tick: the monitor reads an absent id as a removed account.
            // PresenceKnown: a row with no user id is never polled, and a rate-limited or expired
            // session's presence is stale (ApplySessionLimited sets Offline). Either way InGame
            // says nothing, and the monitor holds instead of reading it as a drop.
            var candidates = Accounts
                .Select(r => new AutoRejoinCandidate(
                    r.Id, r.AutoRejoin, r.IsMain, r.IsRunning, r.InGame, r.CurrentServer,
                    StopInProgress: WasCloseExpected(r.Id, now),
                    PresenceKnown: IsPresenceKnown(r),
                    CheckPending: r.CheckPending || updating))
                .ToList();
            var actions = _autoRejoin.Tick(now, candidates);

            // A flagged account's "main not joinable" wait ends when it is no longer due (back in
            // game, closed, turned off, gone). The next wait logs its own line.
            _waitingForMainLogged.RemoveWhere(id =>
                !actions.Any(a => a is AutoRejoinAction.Rejoin && a.AccountId == id));
            foreach (var id in _waitingForOneWindowLogged
                .Where(id => !actions.Any(a => a is AutoRejoinAction.Rejoin && a.AccountId == id))
                .ToList())
            {
                LeaveOneWindowWait(id);
            }

            // Each action is handled on its own: a throw from one (a toast, a stop, a launch) is
            // logged and the loop moves on, so a later Rejoin in the same batch still reaches
            // NotifyLaunched or NotifyRejoinSkipped instead of sitting InFlight for the session.
            foreach (var action in actions)
            {
                try
                {
                    switch (action)
                    {
                        case AutoRejoinAction.Pause pause:
                            await PauseAutoRejoinAsync(pause.AccountId, AutoRejoinPauseReason.RepeatedDrops).ConfigureAwait(true);
                            break;
                        case AutoRejoinAction.Rejoin rejoin:
                            await RejoinAsync(rejoin, now).ConfigureAwait(true);
                            break;
                    }
                }
                catch (Exception ex)
                {
                    _log.LogWarning(ex, "Auto-rejoin {AccountId}: handling {Action} threw; carrying on with the rest of the tick.",
                        action.AccountId, action.GetType().Name);
                    if (action is AutoRejoinAction.Rejoin)
                    {
                        // Only a throw from BEFORE the stop reaches here (RejoinAsync settles its own
                        // post-stop failures), so nothing was stopped: refund. No-op if not in flight.
                        _autoRejoin.NotifyRejoinSkipped(action.AccountId);
                    }
                }
            }
        }
        finally
        {
            _autoRejoinRunning = false;
        }
    }

    /// <summary>
    /// True when this row's presence is actually read (a Roblox user id to poll with, and a session
    /// that isn't rate-limited or expired). Auto-rejoin only trusts "not in game" when this holds.
    /// </summary>
    internal static bool IsPresenceKnown(AccountSummary row)
        => row.RobloxUserId is > 0 && !row.SessionLimited && !row.SessionExpired;

    /// <summary>
    /// Retry every relaunch-pending account (see <see cref="_relaunchPending"/>). Runs at the start
    /// of each pass. An entry is dropped when its row is gone, is the main, has auto-rejoin off, or
    /// is running again (something else brought the client back). A row mid-launch is left alone.
    /// </summary>
    private async Task RunPendingRelaunchesAsync(DateTimeOffset now)
    {
        if (_relaunchPending.Count == 0)
        {
            return;
        }

        foreach (var id in _relaunchPending.Keys.ToList())
        {
            if (IsUpdatingRoblox)
            {
                return; // owed relaunches wait out the update: nothing dropped, no attempt spent
            }
            if (!_relaunchPending.TryGetValue(id, out var pending))
            {
                continue; // cleared by an earlier launch in this same loop
            }
            var row = Accounts.FirstOrDefault(a => a.Id == id);
            if (row is null || row.IsMain || !row.AutoRejoin || row.IsRunning)
            {
                _relaunchPending.Remove(id);
                continue;
            }
            if (row.IsLaunching)
            {
                continue;
            }
            if (row.CheckPending)
            {
                // Auto-rejoin stopped this client and owes it a relaunch, and Roblox's client log now
                // says a human check stands in the way. The relaunch is not made, and the person is told.
                _log.LogWarning("Auto-rejoin {AccountId}: a human check is waiting; the pending relaunch is dropped.", id);
                await PauseAutoRejoinAsync(id, AutoRejoinPauseReason.HumanCheck).ConfigureAwait(true);
                continue;
            }
            if (row.JoinViaFriend && now - pending.Since >= FlaggedPendingMaxWait)
            {
                // The main has been away too long; stop waiting for it. Quietly: the account was
                // already stopped and nothing failed, so there is nothing to alert about.
                _relaunchPending.Remove(id);
                _log.LogInformation("Auto-rejoin {AccountId}: relaunch pending waited {Minutes} min for the main; dropped.",
                    id, (int)FlaggedPendingMaxWait.TotalMinutes);
                continue;
            }

            try
            {
                LaunchTarget target;
                if (row.JoinViaFriend)
                {
                    if (DecideFlaggedFollow(row) is not { } follow)
                    {
                        continue; // waiting for the main costs no attempt
                    }
                    target = follow;
                }
                else
                {
                    target = pending.Target
                        ?? ServerInstanceTargeting.Upgrade(
                            _lastRejoinTargets.GetValueOrDefault(id) ?? ResolveLaunchTarget(row.SelectedGame, null),
                            null);
                }

                _log.LogInformation("Auto-rejoin {AccountId}: relaunch pending, attempt {Attempt} -> {TargetKind}",
                    id, pending.Attempts + 1, target.GetType().Name);
                var pid = 0;
                try
                {
                    pid = await LaunchAccountAsync(row, OneWindowMode.Refuse, target, FlaggedLaunchMode.Refuse, fromAutoRejoin: true).ConfigureAwait(true);
                }
                catch (Exception ex)
                {
                    _log.LogWarning(ex, "Auto-rejoin {AccountId}: pending relaunch threw.", id);
                }
                if (pid != 0)
                {
                    _relaunchPending.Remove(id); // the Started case already did; belt and braces
                    continue;
                }
                if (!_relaunchPending.ContainsKey(id))
                {
                    continue; // cleared while the launch was in flight (toggle off, user stop)
                }

                var attempts = pending.Attempts + 1;
                if (attempts >= PendingRelaunchMaxAttempts)
                {
                    _relaunchPending.Remove(id);
                    _log.LogWarning("Auto-rejoin {AccountId}: relaunch failed {Attempts} times; giving up until it is turned back on.", id, attempts);
                    // Really paused, not just alerted: a later manual launch that drops out is not
                    // auto-rejoined until the user turns it back on (ToggleAutoRejoinAsync -> Resume).
                    await PauseAutoRejoinAsync(id, AutoRejoinPauseReason.RelaunchFailed).ConfigureAwait(true);
                }
                else
                {
                    _relaunchPending[id] = pending with { Attempts = attempts };
                }
            }
            catch (Exception ex)
            {
                // One bad entry (a throwing toast, say) never stops the rest of the pass.
                _log.LogWarning(ex, "Auto-rejoin {AccountId}: pending relaunch handling threw.", id);
            }
        }
    }

    private void MarkRelaunchPending(Guid accountId, LaunchTarget? unflaggedTarget, DateTimeOffset now)
    {
        if (!_relaunchPending.ContainsKey(accountId))
        {
            _relaunchPending[accountId] = new PendingRelaunch(0, unflaggedTarget, now);
        }
        _log.LogInformation("Auto-rejoin {AccountId}: client stopped but not relaunched; relaunch pending.", accountId);
    }

    /// <summary>
    /// Pause auto-rejoin for one account, for either reason, so the pause is visible and durable:
    /// the monitor is paused, the row's <see cref="AccountSummary.AutoRejoin"/> goes off (the menu
    /// shows it off, and the alert's "paused" is literally true), the setting is persisted (a
    /// restart can't silently unpause it), and the alert is raised. Turning it back on
    /// (<see cref="ToggleAutoRejoinAsync"/> -> Resume) is the way out. A persist failure is logged
    /// and changes nothing else: the monitor stays paused.
    /// </summary>
    private async Task PauseAutoRejoinAsync(Guid accountId, AutoRejoinPauseReason reason)
    {
        _autoRejoin.Pause(accountId);
        _relaunchPending.Remove(accountId);
        var row = Accounts.FirstOrDefault(a => a.Id == accountId);
        if (row is not null && row.AutoRejoin)
        {
            row.AutoRejoin = false;
            try
            {
                await _accountStore.SetAutoRejoinAsync(accountId, false).ConfigureAwait(true);
            }
            catch (Exception ex)
            {
                _log.LogWarning(ex, "Auto-rejoin {AccountId}: paused, but saving it as off failed; it stays paused for this session.", accountId);
            }
        }
        RaiseAutoRejoinPaused(accountId, reason);
    }

    /// <summary>
    /// Task 10: routes through the same <see cref="AlertKind"/> pipeline as every other alert
    /// (mute, cooldown, fan-out) rather than a direct tray toast. <paramref name="reason"/> tells
    /// <see cref="WebhookPayload"/> which of the two sentences to say — the monitor's own Pause
    /// action (4th drop in an hour) reads differently from giving up on a pending relaunch, even
    /// though both end the account's auto-rejoin the same way.
    /// </summary>
    private void RaiseAutoRejoinPaused(Guid accountId, AutoRejoinPauseReason reason)
    {
        var row = Accounts.FirstOrDefault(a => a.Id == accountId);
        _log.LogInformation("Auto-rejoin {AccountId}: paused; resumes when it is turned back on.", accountId);
        RaiseAlerts([new AlertTrigger(
            AlertKind.AutoRejoinPaused, accountId, row?.RenderName ?? string.Empty,
            row?.DisplayName ?? string.Empty, row?.CurrentGameName, null, DateTimeOffset.UtcNow,
            PauseReason: reason,
            // Which check-pending state it was, so the sentence does not call a refused join a check.
            Reason: reason == AutoRejoinPauseReason.HumanCheck && row is not null
                ? new DropReason(row.Landing.Kind, row.Landing.Code, row.Landing.AfterCheck)
                : null)]);
    }

    private async Task RejoinAsync(AutoRejoinAction.Rejoin action, DateTimeOffset now)
    {
        var id = action.AccountId;
        var row = Accounts.FirstOrDefault(a => a.Id == id);
        if (row is null || IsUpdatingRoblox)
        {
            // The update can start between the tick's decision and this account's turn: nothing is stopped.
            _autoRejoin.NotifyRejoinSkipped(id);
            return;
        }

        // A flagged account never uses a stored target: its last one is usually FollowFriend(main),
        // which FlaggedLaunchRule passes as Direct, so the pre-check could never refuse it and a
        // dropped alt would be stopped and relaunched into a follow that fails. It only needs the
        // main joinable, so it always decides against the default game and follows on Follow.
        // An unflagged account targets exactly as Recycle does: its last target (or the row's
        // resolved one), upgraded to the server presence last saw it in.
        LaunchTarget target;
        if (row.JoinViaFriend)
        {
            if (DecideFlaggedFollow(row) is not { } follow)
            {
                // Before anything is stopped: the client stays, no budget is spent, next tick retries.
                // Logged when the wait starts only; the tick repeats every 30 s while it lasts.
                if (_waitingForMainLogged.Add(id))
                {
                    _log.LogInformation("Auto-rejoin {AccountId}: main not joinable, retrying next tick.", id);
                }
                _autoRejoin.NotifyRejoinSkipped(id);
                return;
            }
            _waitingForMainLogged.Remove(id);
            target = follow;
        }
        else
        {
            // A failed join never reached a server, so there's no server to go back to: upgrade
            // with null, which degrades a remembered GameJob (possibly the dead one that just
            // failed) to its Place instead of aiming at it again.
            target = ServerInstanceTargeting.Upgrade(
                _lastRejoinTargets.GetValueOrDefault(id) ?? ResolveLaunchTarget(row.SelectedGame, null),
                action.FailedJoin ? null : action.LastServer);
        }

        var reason = action.FailedJoin ? "failed join" : "dropped out";
        var unflaggedTarget = row.JoinViaFriend ? null : target;

        // The one-window state is checked before anything is stopped: a stop that cannot be followed by a
        // relaunch only closes the person's window. The account's own client does not count, since the stop
        // takes it. Nothing is stopped or spent, so the next tick decides again from fresh state; the
        // Refuse-mode launch below still covers a window that opens while the client exits.
        if (CheckOneWindow(LaunchOrigin.Automatic, excludePid: OwnClientPid(id)) is OneWindowVerdict.Refuse refused)
        {
            if (_waitingForOneWindowLogged.Add(id))
            {
                LogOneWindowRefusal(id, refused.Reason);
            }
            row.StatusText = Loc.Get("OneWindow_RowHeld");
            _autoRejoin.NotifyRejoinSkipped(id);
            return;
        }
        LeaveOneWindowWait(id);

        ExpectClose(id);
        var ownCloseRequest = _closeRequests.GetValueOrDefault(id);
        _instanceStopper.StopAccount(id);

        // From here on the client has been stopped, so this cycle COUNTS against the hourly budget:
        // every way out clears in-flight (ClearInFlight) and none refunds (NotifyRejoinSkipped is
        // only for a rejoin that stopped nothing). Without that, a relaunch that lands later via
        // relaunch-pending would let drop, stop and relaunch repeat without limit inside the hour.
        try
        {
            await WaitForClientExitAsync(id).ConfigureAwait(true);

            // The world can move during the wait. Each of these ends the cycle: no launch, and no
            // relaunch-pending (nothing is owed to a row that is gone, is now the main, or is
            // already being launched by someone else).
            if (!Accounts.Contains(row) || row.IsMain || row.IsLaunching)
            {
                _log.LogInformation("Auto-rejoin {AccountId}: during the exit wait the row was {What}; not relaunching.", id,
                    !Accounts.Contains(row) ? "removed" : row.IsMain ? "made the main" : "launched by someone else");
                _autoRejoin.ClearInFlight(id);
                return;
            }

            if (row.IsRunning)
            {
                // Never launch a second client beside one that didn't exit. The stop was issued, so
                // it counts; the next due tick decides again from fresh state.
                _log.LogWarning("Auto-rejoin {AccountId}: {Reason}, but the client didn't exit after the stop; retrying next tick.", id, reason);
                _autoRejoin.ClearInFlight(id);
                return;
            }

            // The user may have acted during the wait. A Stop (or Stop all, or Recycle) of their own
            // is a newer close request than ours; turning auto-rejoin off is just as clear. Either
            // way: no launch and no relaunch-pending.
            if (_closeRequests.GetValueOrDefault(id) != ownCloseRequest || !row.AutoRejoin)
            {
                _log.LogInformation("Auto-rejoin {AccountId}: the user stopped it or turned auto-rejoin off during the exit wait; not relaunching.", id);
                _autoRejoin.ClearInFlight(id);
                return;
            }

            if (row.CheckPending)
            {
                // The exit's last read of the client's log can be the one that names the check (a
                // refused join the follower had not reached when the tick decided). The client is
                // already stopped; it is not relaunched into a check, and the pause says so.
                _log.LogWarning("Auto-rejoin {AccountId}: {Reason}, and a human check is waiting; not relaunching.", id, reason);
                await PauseAutoRejoinAsync(id, AutoRejoinPauseReason.HumanCheck).ConfigureAwait(true);
                return;
            }

            if (IsUpdatingRoblox)
            {
                // An update started while the client exited. The client is stopped, so the relaunch is owed.
                _log.LogInformation("Auto-rejoin {AccountId}: Roblox started updating while the client exited.", id);
                _autoRejoin.ClearInFlight(id);
                MarkRelaunchPending(id, unflaggedTarget, now);
                return;
            }

            if (row.JoinViaFriend)
            {
                // The main can leave its game during the up-to-15 s wait. Decide again.
                if (DecideFlaggedFollow(row) is not { } follow)
                {
                    // The client is already stopped; relaunch-pending brings it back once the main is.
                    _log.LogInformation("Auto-rejoin {AccountId}: main stopped being joinable while the client exited.", id);
                    _autoRejoin.ClearInFlight(id);
                    MarkRelaunchPending(id, null, now);
                    return;
                }
                target = follow;
            }

            _log.LogInformation("Auto-rejoin {AccountId}: {Reason} -> {TargetKind}", id, reason, target.GetType().Name);
            var oneWindowRefused = false;
            var pid = await LaunchAccountAsync(row, OneWindowMode.Refuse, target, FlaggedLaunchMode.Refuse, fromAutoRejoin: true,
                onOneWindowRefused: () => oneWindowRefused = true).ConfigureAwait(true);
            if (pid == 0)
            {
                _log.LogInformation("Auto-rejoin {AccountId}: the relaunch didn't start.", id);
                _autoRejoin.ClearInFlight(id);
                if (!oneWindowRefused)
                {
                    MarkRelaunchPending(id, unflaggedTarget, now);
                }
            }
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Auto-rejoin {AccountId}: failed after the stop.", id);
            _autoRejoin.ClearInFlight(id); // no-op once the launch has landed
            if (!row.IsRunning && row.AutoRejoin && _closeRequests.GetValueOrDefault(id) == ownCloseRequest)
            {
                MarkRelaunchPending(id, unflaggedTarget, now);
            }
        }
    }

    /// <summary>
    /// A flagged row's rejoin target: follow the main, decided against the default game. Null for
    /// any other outcome (the main isn't joinable), which auto-rejoin treats as "don't launch".
    /// </summary>
    private LaunchTarget? DecideFlaggedFollow(AccountSummary row)
    {
        var decision = DecideFlaggedLaunch(row, new LaunchTarget.DefaultGame());
        return decision.Outcome == FlaggedLaunchOutcome.Follow ? decision.Target : null;
    }

    /// <summary>
    /// Accounts the user just closed on purpose, and when. A dropped-out alert exists to report a
    /// client dying when nobody asked — a crash, a kick, a session dropping while the user is out.
    /// Clicking Stop and then being told the thing you clicked Stop on stopped is noise.
    /// <para>
    /// The sharpest case is self-inflicted: the memory alert's own text says "Recycle suggested,"
    /// and Recycle stops the client — so without this, following the advice in one alert
    /// immediately produces another.
    /// </para>
    /// </summary>
    private readonly Dictionary<Guid, DateTimeOffset> _expectedCloses = [];

    /// <summary>
    /// How long a deliberate close stays "expected." Long enough to cover the stop plus the
    /// presence poll that confirms it; short enough that a client dying for real a minute after
    /// you touched it still reports.
    /// </summary>
    internal static readonly TimeSpan ExpectedCloseWindow = TimeSpan.FromSeconds(60);

    /// <summary>Mark a close as user-initiated so it does not raise a dropped-out alert.</summary>
    /// <summary>Persists the main window's placement (F-060). Never throws — a failed write must not stop a close.</summary>
    internal async Task SaveWindowPlacementAsync(Core.WindowPlacement placement)
    {
        try { await _settings.SetMainWindowPlacementAsync(placement).ConfigureAwait(false); }
        catch (Exception ex) { _log.LogDebug(ex, "Saving window placement failed; the next launch uses the default."); }
    }

    /// <summary>Reads the saved placement, or null if there is none or it cannot be read (F-060).</summary>
    internal async Task<Core.WindowPlacement?> LoadWindowPlacementAsync()
    {
        try { return await _settings.GetMainWindowPlacementAsync().ConfigureAwait(true); }
        catch (Exception ex) { _log.LogDebug(ex, "Reading window placement failed; using the default."); return null; }
    }

    /// <summary>
    /// How many times a close has been requested for each account (every <see cref="ExpectClose"/>
    /// and <see cref="ExpectCloseForAll"/>). Auto-rejoin reads it before and after its exit wait:
    /// a change means someone else asked for a stop in between. A counter rather than the
    /// <see cref="_expectedCloses"/> stamp, because presence confirmation removes that stamp.
    /// </summary>
    private readonly Dictionary<Guid, long> _closeRequests = [];

    internal void ExpectClose(Guid accountId)
    {
        _expectedCloses[accountId] = DateTimeOffset.UtcNow;
        _closeRequests[accountId] = _closeRequests.GetValueOrDefault(accountId) + 1;
        // A stop the user (or Recycle) asked for supersedes a relaunch auto-rejoin still owes.
        // Auto-rejoin's own stop calls this too, before it could ever mark the account pending.
        _relaunchPending.Remove(accountId);
    }

    /// <summary>Mark every running account's close as expected. Stop all really does close them all at
    /// once. App shutdown does not (the clients stay up; the summary claimed otherwise until 2026-11-16),
    /// but a Windows shutdown ends them alongside RoRoRo, and those exits must not alert either.
    /// Stop all also means "leave them stopped": every relaunch auto-rejoin still owes is dropped.</summary>
    internal void ExpectCloseForAll()
    {
        foreach (var row in AccountsSnapshot)
        {
            _expectedCloses[row.Id] = DateTimeOffset.UtcNow;
            _closeRequests[row.Id] = _closeRequests.GetValueOrDefault(row.Id) + 1;
        }
        _relaunchPending.Clear();
    }

    /// <summary>
    /// True once the app is on its way out (Quit, or WPF's OnExit). Exits arrive in a burst then, and
    /// none of them is a drop-out. A seam so a test can set it; production reads
    /// <c>App.IsShuttingDown</c>.
    /// </summary>
    internal Func<bool> IsShuttingDown { get; set; } = static () => global::ROROROblox.App.App.IsShuttingDown;

    /// <summary>
    /// The game an account was in when its session expired or was limited, kept only for the
    /// dropped-out alert. The row's own CurrentGameName is cleared at that moment (a frozen
    /// "In game" row was the v1.39 bug), so the alert text would otherwise lose it. Consumed at exit.
    /// </summary>
    private readonly Dictionary<Guid, string?> _gameAtLostPresence = [];

    private void RememberGameForAlert(AccountSummary summary) => _gameAtLostPresence[summary.Id] = summary.CurrentGameName;

    private void RaiseDropOutForUnpolledAccount(AccountSummary summary, DateTimeOffset occurredAtUtc)
    {
        _gameAtLostPresence.Remove(summary.Id, out var lastGameName);

        if (IsShuttingDown())
        {
            _log.LogDebug("Suppressed a dropped-out alert for {AccountId}: the app is shutting down.", summary.Id);
            return;
        }
        if (WasCloseExpected(summary.Id, occurredAtUtc))
        {
            _expectedCloses.Remove(summary.Id);
            _log.LogDebug("Suppressed a dropped-out alert for {AccountId}: the close was user-initiated.", summary.Id);
            return;
        }
        if (LogAlreadySpokeForThisSession(summary.Id)) return;
        RaiseAlerts([new AlertTrigger(
            AlertKind.AccountDroppedOut, summary.Id, summary.RenderName,
            summary.DisplayName, lastGameName, PrivateBytes: null, occurredAtUtc,
            Reason: TakeAwaitedDropReason(summary.Id))]);
    }

    // ---- Roadmap Now 1: the dropped-out alert, raised from Roblox's client log -------------------

    /// <summary>
    /// Accounts whose current client has already had an alert raised from its log. One alert a session
    /// from this path, and the close alert that would follow for that session is not sent. Cleared when
    /// the account joins a game (it landed; whatever happens next is new), when the close alert it stood
    /// in for is swallowed, and when the account's next client attaches. UI thread only.
    /// </summary>
    private readonly HashSet<Guid> _logAlertSent = [];

    /// <summary>
    /// A disconnect or lost connection the log reported while presence still read "in a game". It is
    /// held until presence reads out of a game, then raised with its reason. UI thread only.
    /// </summary>
    private readonly Dictionary<Guid, LandingState> _logDropAwaitingPresence = [];

    /// <summary>
    /// UI-thread body of the client-log handler (internal for tests, like <see cref="ApplyPresence"/>).
    /// <para>
    /// A human check on screen raises the alert on the log alone: presence cannot see a check, and a
    /// client stopped at one can read as in a game for hours. A disconnect or a lost connection waits
    /// for presence to agree, because a client can reconnect; an account presence cannot see (no user
    /// id, expired, limited) has nothing to wait for and raises at once. A refused join with no check
    /// drawn raises nothing: the row says it, and the alert waits for the check. An event that was
    /// already old when it was read raises nothing.
    /// </para>
    /// </summary>
    internal void ApplyLanding(LandingChange change)
    {
        var state = change.State;

        // The row carries the state for everything that reads it in memory: the status line, the
        // badge, and the holds (auto-rejoin, Launch All, a plugin's launch). Before the returns below,
        // because a stale event raises nothing and still changes what is shown and held.
        if (Accounts.FirstOrDefault(a => a.Id == change.AccountId) is { } landed)
        {
            landed.Landing = state;
        }
        _ = RecordLandingAsync(change);

        if (state.Kind == LandingKind.None)
        {
            // Joined: it landed, so the session's one alert is spent on nothing. A client that closed
            // keeps both marks: the close alert reads them, and the next attach clears them.
            if (!change.ClientClosed)
            {
                _logAlertSent.Remove(change.AccountId);
                _logDropAwaitingPresence.Remove(change.AccountId);
            }
            return;
        }

        if (change.Stale || IsShuttingDown()) return;

        var summary = Accounts.FirstOrDefault(a => a.Id == change.AccountId);
        if (summary is null) return;

        switch (state.Kind)
        {
            case LandingKind.CheckWaiting:
                RaiseLandingAlert(summary, state, summary.CurrentGameName);
                break;

            case LandingKind.Dropped or LandingKind.ConnectionLost:
                var presenceCanConfirm = summary.RobloxUserId is > 0 && !summary.SessionExpired && !summary.SessionLimited;
                var presenceAlreadyAgrees = !summary.InGame
                    && summary.PresenceUpdatedAtUtc is { } read && state.AtUtc is { } at && read >= at;
                if (!presenceCanConfirm || presenceAlreadyAgrees)
                {
                    RaiseLandingAlert(summary, state, summary.CurrentGameName);
                }
                else
                {
                    _logDropAwaitingPresence[summary.Id] = state;
                }
                break;
        }
    }

    /// <summary>
    /// The History row of each account's latest launch. Not retired when the session ends, unlike
    /// <see cref="_pendingSessionByAccountId"/>: the exit's last read of the client's log can be the one
    /// that names what happened, and it arrives after the end is stamped. UI thread only.
    /// </summary>
    private readonly Dictionary<Guid, Guid> _latestSessionByAccountId = [];

    /// <summary>
    /// Keeps what the log said on the session's History row. A state is written when it is read. A join
    /// clears it: the session landed after all, and whatever ends it later is new. A state that only went
    /// away because the client closed is left: that is how the session ended.
    /// </summary>
    private async Task RecordLandingAsync(LandingChange change)
    {
        if (change.State.Kind == LandingKind.None && change.ClientClosed) return;
        if (!_latestSessionByAccountId.TryGetValue(change.AccountId, out var sessionId)) return;
        var (reason, code) = SessionLanding.From(change.State);
        try
        {
            await _sessionHistory.MarkLandingAsync(sessionId, reason, code);
        }
        catch (Exception ex)
        {
            _log.LogDebug(ex, "Keeping the client log's reason on the session row threw for account {AccountId}; continuing.", change.AccountId);
        }
    }

    private void RaiseLandingAlert(AccountSummary summary, LandingState state, string? gameName)
    {
        _logDropAwaitingPresence.Remove(summary.Id);
        if (IsShuttingDown()) return;
        if (WasCloseExpected(summary.Id, DateTimeOffset.UtcNow)) return;
        if (DropReason.From(state, windowOpen: summary.IsRunning) is not { } reason) return;
        if (!_logAlertSent.Add(summary.Id)) return;

        RaiseAlerts([new AlertTrigger(
            AlertKind.AccountDroppedOut, summary.Id, summary.RenderName,
            summary.DisplayName, gameName, PrivateBytes: null, state.AtUtc ?? DateTimeOffset.UtcNow,
            Reason: reason)]);
    }

    /// <summary>True, once, when this session's alert already went out from the log.</summary>
    private bool LogAlreadySpokeForThisSession(Guid accountId)
    {
        if (!_logAlertSent.Remove(accountId)) return false;
        _logDropAwaitingPresence.Remove(accountId);
        _log.LogDebug("Suppressed a dropped-out alert for {AccountId}: the client log already raised this session's alert.", accountId);
        return true;
    }

    /// <summary>The reason of a logged drop that presence never got to confirm before the client closed, if there is one.</summary>
    private DropReason? TakeAwaitedDropReason(Guid accountId) =>
        _logDropAwaitingPresence.Remove(accountId, out var state) ? DropReason.From(state, windowOpen: false) : null;

    private bool WasCloseExpected(Guid accountId, DateTimeOffset atUtc) =>
        _expectedCloses.TryGetValue(accountId, out var asked) && atUtc - asked <= ExpectedCloseWindow;

    /// <summary>
    /// F-001. Moved from App.xaml.cs so the Tools menu and the tray share one implementation.
    /// <para>
    /// ORDERING IS LOAD-BEARING: <see cref="ExpectCloseForAll"/> runs BEFORE
    /// <c>StopAll()</c>. Every one of these closes was asked for, so none of them is a drop-out —
    /// reversed, stopping eight clients raises eight false alerts, and a warning that cries wolf
    /// gets ignored by the time it matters.
    /// </para>
    /// </summary>
    private void StopAllInstances()
    {
        try
        {
            var running = _runningProbe.GetRunningPlayerPids().Count;
            if (running == 0)
            {
                _log.LogInformation("Stop-all requested: no Roblox instances running.");
                return;
            }

            if (!StopAllConfirm(running))
            {
                return;
            }

            ExpectCloseForAll();
            ExpectCloseForAllObserved?.Invoke();
            var stopped = _instanceStopper.StopAll();
            _log.LogInformation("Stop-all: stopped {Stopped} of {Running} instance(s).", stopped, running);
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Stop-all failed.");
        }
    }

    /// <summary>
    /// Mute or unmute Discord alerts for one account, persisting through the config owner.
    /// <para>
    /// The mutation edits only <see cref="DiscordConfig.MutedAccountIds"/> and the owner serializes
    /// it against every other writer — getting this wrong used to silently wipe the user's webhook
    /// URL or presence toggle, which is why the whole-record preservation is pinned by a test. The
    /// owner also publishes the change to <see cref="Discord.AlertDispatcher"/>'s per-dispatch read
    /// immediately; the old cache-based design left a context-menu mute invisible to alert routing
    /// until a Preferences close or a restart.
    /// </para>
    /// </summary>
    internal async Task SetAlertsMutedAsync(AccountSummary summary, bool muted)
    {
        ArgumentNullException.ThrowIfNull(summary);
        summary.AlertsMuted = muted;

        if (AlertConfig is not { } service) return;

        try
        {
            await service.MutateAsync(config =>
            {
                var ids = config.MutedAccountIds.ToHashSet();
                if (muted) { ids.Add(summary.Id); } else { ids.Remove(summary.Id); }
                return config with { MutedAccountIds = [.. ids] };
            }).ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Couldn't persist the alert mute for this account; it holds for this session only.");
        }
    }

    /// <summary>
    /// Guarded raise. An alert is a passenger — same contract as presence. A throwing subscriber
    /// must never propagate back into <see cref="ApplyPresence"/> or the watchdog's crossing
    /// handler, because both of those sit on paths that keep the roster honest.
    /// </summary>
    private void RaiseAlerts(IReadOnlyList<AlertTrigger> triggers)
    {
        if (triggers.Count == 0) return;

        try
        {
            AlertsRaised?.Invoke(this, triggers);
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Alert subscriber threw; the alert was dropped.");
        }
    }

    /// <summary>
    /// Projects a memory crossing onto the accounts worth naming in an alert.
    /// <para>
    /// Accounts genuinely over their own cap are the answer when there are any. When the crossing
    /// is projection-only — the machine is heading for the ceiling but no single client is over
    /// cap — the watchdog still names the client worth recycling
    /// (<see cref="MemoryPressureSnapshot.TargetAccountId"/>), and the alert says which one rather
    /// than going quiet on a crossing that genuinely fired.
    /// </para>
    /// <para>
    /// <c>ReadOk == false</c> is excluded everywhere: it means UNKNOWN, not zero. Alerting on a
    /// reading we could not take is a wrong number stated confidently, which is the exact failure
    /// the watchdog exists to prevent.
    /// </para>
    /// </summary>
    internal IReadOnlyList<AlertTrigger> BuildMemoryAlerts(MemoryPressureSnapshot snapshot, DateTimeOffset nowUtc)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        var readable = snapshot.Accounts.Where(a => a.ReadOk).ToList();
        var named = readable.Where(a => a.OverCap).ToList();

        if (named.Count == 0 && snapshot.TargetAccountId is { } target)
        {
            named = readable.Where(a => a.AccountId == target).ToList();
        }

        return named
            .Select(a => new
            {
                Memory = a,
                Row = Accounts.FirstOrDefault(r => r.Id == a.AccountId),
            })
            .Where(x => x.Row is not null)
            .Select(x => new AlertTrigger(
                AlertKind.MemoryWarning, x.Memory.AccountId, x.Row!.RenderName,
                x.Row.DisplayName, x.Row.CurrentGameName, x.Memory.PrivateBytes, nowUtc))
            .ToList();
    }

    internal void ApplyMemory(MemoryPressureSnapshot snapshot)
    {
        // snapshot.Accounts is guaranteed non-null (even pre-first-sample) by
        // MemoryWatchdog.GetSnapshot()'s seeded field default — no null-guard needed here.
        var projectionWarned = snapshot.HasProjection
            && snapshot.MinutesToCeiling < _memoryWatchdog.ProjectionWarnMinutes;

        // F-080. Both feed the footer, so raise its change notification when either moves. This
        // runs on the 30s ticker as well as on a crossing, which is what keeps the total live
        // rather than only updating when something goes wrong.
        if (_aggregateClientBytes != snapshot.AggregateClientBytes || _belowReserve != snapshot.BelowReserve)
        {
            _aggregateClientBytes = snapshot.AggregateClientBytes;
            _belowReserve = snapshot.BelowReserve;
            OnPropertyChanged(nameof(LiveProcessSummary));
        }

        foreach (var account in snapshot.Accounts)
        {
            var row = Accounts.FirstOrDefault(r => r.Id == account.AccountId);
            if (row is null) continue;

            var warned = account.ReadOk && (account.OverCap || projectionWarned);

            row.MemoryText = MemoryChipFormatter.Format(account, warned, snapshot.HasProjection, snapshot.MinutesToCeiling);
            row.MemoryWarning = warned;
        }
    }

    /// <summary>
    /// Loads the cached idle-warn threshold and pushes it into
    /// <see cref="IActivityMonitor.WarnThreshold"/>. Called once by the composition root after the
    /// VM is built, and again whenever the Preferences dialog saves a change so the monitor and the
    /// idle summary pick up the new value without a restart. v1.8.
    /// <para>
    /// It read <c>MuteIdleAlerts</c> too until 2026-10-06. v1.33 item 3 made that setting a
    /// one-time migration to <c>DiscordConfig.IdleDestinations</c> (<c>IdleMuteMigration</c>), so
    /// whether an idle alert speaks is <c>AlertRouter</c>'s answer now and this view model has no
    /// reason to cache it.
    /// </para>
    /// </summary>
    public async Task InitializeIdleSettingsAsync(IAppSettings settings)
    {
        _idleWarnThresholdMinutes = await settings.GetIdleWarnThresholdMinutesAsync().ConfigureAwait(false);
        _activityMonitor.WarnThreshold = TimeSpan.FromMinutes(_idleWarnThresholdMinutes);
    }

    /// <summary>
    /// PeriodicTick subscriber: re-reads the idle threshold so a settings.json edit lands within
    /// 30 s. async void with a catch-all for the same reason as <see cref="OnAutoRejoinTick"/>; a
    /// failed read keeps the threshold already in force.
    /// </summary>
    private async void OnIdleSettingsTick(object? sender, EventArgs e) => await RefreshIdleSettingsAsync().ConfigureAwait(true);

    internal async Task RefreshIdleSettingsAsync()
    {
        try
        {
            await InitializeIdleSettingsAsync(_settings).ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            _log.LogDebug(ex, "Idle threshold re-read failed; keeping the current threshold.");
        }
    }

    private void OnProcessAttachFailed(object? sender, RobloxProcessEventArgs e)
    {
        // IMPORTANT (v1.6.0 item 9): do NOT dispose the appStorage defender here. During a
        // long Roblox install the RPB spawns AFTER the 30s tracker attach timeout, so this
        // fires while the install is still in progress — disposing now would re-expose the
        // wrong-account bug (defense expires before the real client reads the identity). Let
        // the ~120s max cap bound the defender instead. The defender stays in
        // _defendersByAccountId until its Completion ContinueWith removes it at the cap.
        _log.LogInformation(
            "Process attach failed for account {AccountId}; leaving appStorage defender to its max cap (install may still be in progress).",
            e.AccountId);

        // v1.7.0 item 5: if a Roblox installer is running, the client hasn't attached because Roblox
        // is mid-update — not a real failure. Branch the row copy on that signal so the slow-install
        // case this cycle targets reads as an intended hold, not a scary AV/never-connected error.
        // IsInstallerRunning() is synchronous and never throws — call it directly.
        var installerRunning = _updateProbe.IsInstallerRunning();
        _ui.Invoke(() =>
        {
            var summary = Accounts.FirstOrDefault(a => a.Id == e.AccountId);
            if (summary is null) return;
            // The launcher fired but no player process appeared. Most common: Roblox version drift,
            // place removed, antivirus quarantine — UNLESS an install is in progress, in which case
            // the install is the reason. PreWarmGate.AttachFailedMessage owns the branch (tested).
            summary.StatusText = PreWarmGate.AttachFailedMessage(installerRunning);
        });
        // Stamp the session row with an outcome hint and NO end timestamp — the launch never
        // actually ran, so it has no duration and must not reach the uptime rollup. Useful when
        // scrolling history later: "this one never connected." (Until 2026-08-30 this went through
        // MarkEndedAsync with the failure time as the end, which this comment already claimed it
        // did not do; every never-connected launch added a 30-120 s phantom session to v1.23 stats.)
        _ = RecordSessionOutcomeAsync(e.AccountId, "Never connected");
    }

    private async Task RemoveAccountAsync(AccountSummary? summary)
    {
        if (summary is null)
        {
            return;
        }

        var confirm = MessageBox.Show(
            Loc.Format("Shell_Msg_RemoveConfirm", summary.RenderName),
            Loc.Get("Shell_Msg_RemoveAccountTitle"),
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        if (confirm != MessageBoxResult.Yes)
        {
            return;
        }

        var wasMain = summary.IsMain;
        // Captured BEFORE DetachIdentityProvider — RenderName falls back to the real name once
        // the row's identity subscription is torn down (no provider attached = no masking), so
        // reading it after Detach would silently re-leak the real name in the "Removed ..." banner
        // below even though this line looks identical to every other RenderName call site.
        var removedName = summary.RenderName;
        await _accountStore.RemoveAsync(summary.Id);
        // Unhook the streamer-identity subscription before dropping the row — see the matching
        // comment in LoadAsync for why this row would otherwise leak.
        summary.DetachIdentityProvider();
        Accounts.Remove(summary);
        // If the removed row was the only in-game account, no further presence/process event will
        // ever fire for it — without this, the last-pushed Discord payload would stay stale
        // indefinitely instead of dropping the account or clearing presence entirely.
        DiscordPresence?.Refresh();
        RefreshFpsCapWarning();

        // Store auto-promotes a new main when the previous one was just removed; mirror that
        // promotion onto the in-memory AccountSummary list so the MAIN pill flips immediately.
        if (wasMain && Accounts.Count > 0)
        {
            var promoted = await _accountStore.ListAsync();
            var promotedId = promoted.FirstOrDefault(a => a.IsMain)?.Id;
            foreach (var a in Accounts)
            {
                a.IsMain = promotedId.HasValue && a.Id == promotedId.Value;
            }
            OnPropertyChanged(nameof(MainAccount));
        }

        OnPropertyChanged(nameof(CompactEmptyKind));
        OnPropertyChanged(nameof(CompactRows));
        OnPropertyChanged(nameof(HasCompactRows));
        RelayCommand.RaiseCanExecuteChanged();
        StatusBanner = Loc.Format("Shell_Msg_Removed", removedName);
    }

    // Internal for MainViewModelTests (same pattern as LaunchAccountForPluginAsync) — the
    // RelayCommand wrapper discards the Task, so tests drive the branches directly.
    internal async Task ReauthenticateAsync(AccountSummary? summary)
    {
        if (summary is null)
        {
            return;
        }

        IsBusy = true;
        try
        {
            var captured = await _cookieCapture.CaptureAsync();
            switch (captured)
            {
                case CookieCaptureResult.Cancelled:
                    // Pre-fix this returned silently and the user was left guessing why the tag
                    // stayed — the 2FA reauth bug's visible half (followups 2026-06-30 §1).
                    // Copy stays state-neutral: the Re-authenticate button also shows on
                    // SessionLimited rows, where "still expired" would be the wrong diagnosis.
                    StatusBanner = Loc.Format("Shell_Msg_ReauthCancelled", summary.RenderName);
                    return;
                case CookieCaptureResult.Failed { Kind: CookieCaptureFailureKind.WebView2RuntimeMissing or CookieCaptureFailureKind.WebView2InitFailed }:
                    ShowWebView2NotInstalledModal();
                    return;
                case CookieCaptureResult.Failed failed:
                    StatusBanner = Loc.Format("Shell_Msg_ReauthIncomplete", CoreMessageCatalog.For(failed));
                    return;
            }

            var success = (CookieCaptureResult.Success)captured;

            // Identity guard: the capture window is a fresh profile — nothing stops the user
            // logging into a different account. Overwriting this row's cookie with another
            // account's session would silently corrupt the row, so refuse and say why.
            if (summary.RobloxUserId is long knownUserId && knownUserId != success.UserId)
            {
                // The other account may have no row, so it is masked by user id like a friend.
                var otherName = _streamerIdentity?.ForFriend(success.UserId, success.Username, string.Empty).Name ?? success.Username;
                StatusBanner = Loc.Format("Shell_Msg_ReauthDifferentAccount", otherName, summary.RenderName);
                return;
            }

            // Refresh avatar URL while we're at it (display name might have changed too — but we
            // keep the original DisplayName so the row identity is stable).
            try
            {
                _ = await _api.GetAvatarHeadshotUrlAsync(success.UserId);
            }
            catch (Exception ex)
            {
                _log.LogDebug(ex, "Avatar refresh failed during reauth for {AccountId}.", summary.Id);
            }

            await _accountStore.UpdateCookieAsync(summary.Id, success.Cookie);

            // Opportunistic RobloxUserId persist for pre-backfill rows (mirrors the other
            // opportunistic call sites) — soft-fail, the reauth itself already succeeded.
            if (summary.RobloxUserId is null)
            {
                try
                {
                    await _accountStore.UpdateRobloxUserIdAsync(summary.Id, success.UserId);
                    summary.RobloxUserId = success.UserId;
                }
                catch (Exception ex)
                {
                    _log.LogDebug(ex, "RobloxUserId persist failed during reauth for {AccountId}.", summary.Id);
                }
            }

            _log.LogInformation("Re-authenticated account {AccountId}", summary.Id);
            summary.SessionExpired = false;
            summary.SessionRefused = false; // a new sign-in; the refusals were against the old one
            summary.StatusText = Loc.Get("Shell_Status_Reauthenticated");
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>
    /// Flip an account row's join-via-friend preference (route batch launches through a friend
    /// follow instead of a direct join — trust-aware squad launch, v1.9.0) and persist it.
    /// Optimistic: the row flips immediately so the context-menu checkbox reflects the click
    /// without waiting on disk; on persist failure the flip is reverted and the failure surfaces
    /// via <see cref="StatusBanner"/> rather than leaving the UI silently out of sync with disk.
    /// </summary>
    internal async Task ToggleJoinViaFriendAsync(AccountSummary? summary)
    {
        if (summary is null)
        {
            return;
        }

        var next = !summary.JoinViaFriend;
        summary.JoinViaFriend = next;
        try
        {
            await _accountStore.SetJoinViaFriendAsync(summary.Id, next);
        }
        catch (Exception ex)
        {
            summary.JoinViaFriend = !next; // revert on persist failure
            StatusBanner = Loc.Format("Shell_Msg_CouldntSaveJoinViaFriend", ex.Message);
        }
    }

    /// <summary>
    /// Flip an account row's auto-rejoin preference (Part B — an opted-in alt whose client drops
    /// out of the game gets stopped and relaunched) and persist it. Refuses and does nothing for
    /// the main: the main is never rejoined automatically, and this method is the one place that
    /// rule can't slip past a UI slip-up (context menu hidden, but this holds even if something
    /// else calls it directly). Optimistic like <see cref="ToggleJoinViaFriendAsync"/>: the row
    /// flips immediately, and on persist failure the flip is reverted and the failure surfaces via
    /// <see cref="StatusBanner"/> rather than leaving the UI silently out of sync with disk.
    /// Tasks 6-7 read <see cref="AccountSummary.AutoRejoin"/>; task 7 calls
    /// <c>_autoRejoin.Resume(id)</c> here when the flip turns it on.
    /// </summary>
    internal async Task ToggleAutoRejoinAsync(AccountSummary? summary)
    {
        if (summary is null || summary.IsMain)
        {
            return;
        }

        var next = !summary.AutoRejoin;
        if (next && summary.RobloxUserId is not > 0)
        {
            // No user id means presence is never polled for this row, so auto-rejoin could never
            // tell in game from out of it. The menu hides the item for such rows; this holds even
            // if something calls it directly. Turning it OFF stays allowed.
            _log.LogInformation("Auto-rejoin for {AccountId} not turned on: no Roblox user id, so presence can't be read.", summary.Id);
            return;
        }
        summary.AutoRejoin = next;
        try
        {
            await _accountStore.SetAutoRejoinAsync(summary.Id, next);
            if (next)
            {
                // Turning it back on is how a paused account resumes: fresh budget, no pause.
                _autoRejoin.Resume(summary.Id);
            }
            else
            {
                // Off means off: a relaunch still pending from before must not fire later.
                _relaunchPending.Remove(summary.Id);
            }
        }
        catch (Exception ex)
        {
            summary.AutoRejoin = !next; // revert on persist failure
            StatusBanner = Loc.Format("Shell_Msg_CouldntSaveAutoRejoin", ex.Message);
        }
    }

    /// <summary>
    /// Parents a dialog to the main window when the main window can actually be seen, and centres
    /// it on screen when it cannot (F-084).
    /// <para>
    /// Every site used to say <c>Owner = Application.Current.MainWindow</c> flat. RoRoRo is
    /// tray-resident, so that window is often hidden, and a dialog owned by a hidden window
    /// inherits an invisible z-order and hands activation back to nothing when dismissed. The rule
    /// was already written down correctly in <c>StopAllConfirmWindow.xaml</c> and applied nowhere.
    /// </para>
    /// <para>
    /// Setting <see cref="Window.WindowStartupLocation"/> is not optional here: twenty-one windows
    /// declare <c>CenterOwner</c>, and with no owner WPF degrades that to <c>Manual</c> — the
    /// top-left corner — not to the screen centre. Dropping the owner alone would trade an
    /// invisible parent for a dialog in the corner of the display.
    /// </para>
    /// </summary>
    private static TWindow Parented<TWindow>(TWindow dialog) where TWindow : Window
    {
        var owner = Application.Current?.MainWindow;
        var placement = AppLifecycle.DialogOwnershipDecision.Decide(
            ownerExists: owner is not null,
            ownerIsVisible: owner?.IsVisible == true);

        if (placement == AppLifecycle.DialogPlacement.OwnedByMainWindow)
        {
            dialog.Owner = owner;
        }
        else
        {
            dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }

        return dialog;
    }

    /// <summary>
    /// Opens the saved-games + private-servers window. Named for what it opens: until 2026-08-04
    /// this was <c>OpenSettings</c> opening <c>Settings.SettingsWindow</c> titled "Library" behind
    /// a button labelled "Games" — one destination with three names, and a class called
    /// SettingsWindow that was never settings (audit finding F-006). Settings is
    /// <see cref="OpenPreferencesCommand"/>.
    /// </summary>
    private void OpenGames() => OpenShellPage(Shell.ShellPage.Games);

    private void OpenDiagnostics() => OpenShellPage(Shell.ShellPage.Diagnostics);

    private void OpenAbout() => OpenShellPage(Shell.ShellPage.About);

    /// <summary>
    /// Route to a destination in the non-modal shell (F-013). The six former modal openers all
    /// come through here. The old post-close refreshes these openers carried (Games and History
    /// reloading the library after <c>ShowDialog</c> returned) have no close moment any more;
    /// the composition root wires the two library-writing pages back to
    /// <see cref="ReloadGamesAsync"/> instead, so the refresh now happens when the data changes
    /// rather than when a window closes.
    /// </summary>
    private void OpenShellPage(Shell.ShellPage page)
    {
        // Same fixture contract PreferencesWindowFactory carried (Fix round 1, Finding 4): null
        // means a test constructed this VM directly and is exercising an Open*Command without
        // supplying an opener — a fixture bug to surface, not a case to paper over.
        if (ShellPageOpener is null)
        {
            throw new InvalidOperationException(
                "Opening a shell destination requires ShellPageOpener. The composition root sets " +
                "it in production; a test exercising an Open*Command must supply one.");
        }

        ShellPageOpener(page);
    }

    /// <summary>
    /// Attach every reactive-persist subscription a row needs. Called at both row-creation sites
    /// (initial load + Add Account) so a freshly-added account persists tag edits just like a loaded
    /// one. Tags are seeded in the AccountSummary constructor BEFORE this subscribe, so wiring
    /// CollectionChanged here never fires a redundant persist for the rows loaded from disk.
    /// Also attaches the streamer-identity singleton (v1.10) so the row's
    /// <see cref="AccountSummary.RenderName"/>/<see cref="AccountSummary.AvatarDisplaySource"/>
    /// flip to fake values while the mode is active — no-op when the provider wasn't resolved
    /// (e.g. the VM-level test harness, which doesn't pass one).
    /// </summary>
    private void WireAccountSummary(AccountSummary summary)
    {
        var panel = new AccountPanelViewModel(summary, _sessionHistory.ListAsync,
            () => _libraryCatalog is null ? Task.FromResult<IReadOnlyList<LibraryEntry>>([]) : _libraryCatalog.ListAsync(),
            target => LaunchAccountAsync(summary, OneWindowMode.Ask, target),
            () => { _factsService?.Enqueue(summary.Id); return Task.CompletedTask; },
            _gameIcons, _favorites, _ui,
            // The Favourites / Private servers headers' "See all" link opens the Library page, the same call
            // as the header's Library button.
            openLibrary: OpenGames,
            pulseReadsOpen: () => PulseReadsOpen);
        // A row added after startup picks up the pulse and the window's visibility as they stand now.
        panel.SetPulse(_gamePulse);
        panel.SetMainWindowVisible(_mainWindowVisible);
        panel.UserToggled += (_, open) => _ = PersistPanelExpandedAsync(summary.Id, open);
        summary.AttachPanel(panel);
        summary.PropertyChanged += OnAccountSummaryPropertyChanged;
        summary.Tags.CollectionChanged += (_, _) => OnAccountTagsChanged(summary);
        if (_streamerIdentity is not null)
        {
            summary.AttachIdentityProvider(_streamerIdentity);
        }
    }

    /// <summary>
    /// The streamer-identity provider flipped active/inactive or reassigned identities — refresh
    /// <see cref="StreamerModeOn"/> so the Settings checkbox stays in sync whether the flip came
    /// from this window, the tray checkbox, or a plugin. Task 10.
    /// <para>
    /// Also refreshes Discord presence (2026-08-03): flipping streamer mode changes what
    /// <see cref="BuildRosterSnapshot"/> hands <see cref="PresencePayloadBuilder"/> — masked names,
    /// and now the anonymized roster count/party — so a push already sitting in Discord goes stale
    /// the instant the mode flips, not on the next unrelated roster event. Predicted by an earlier
    /// review note ("do this in the same commit that puts identity-derived data on the wire") —
    /// this is that commit. Safe to call even when <see cref="DiscordPresence"/> is null (presence
    /// never configured) via the null-conditional, same as every other roster-changing call site.
    /// </para>
    /// </summary>
    private void OnStreamerIdentityChanged(object? sender, EventArgs e)
    {
        OnPropertyChanged(nameof(StreamerModeOn));
        // #359: text already on screen was composed with the names of the old mode. Marshalled because
        // the provider raises Changed off the UI thread. The status banner is a finished string (it may
        // name a friend or a removed account), so it is cleared; the Roblox line keeps ids and is redrawn.
        _ui.Invoke(() =>
        {
            if (_streamerIdentity?.IsActive == true)
            {
                StatusBanner = string.Empty;
            }

            RecomputeRobloxLine();
        });
        DiscordPresence?.Refresh();
    }

    /// <summary>
    /// The named accounts' rows' <see cref="AccountSummary.RenderName"/>s, joined, read when the text is
    /// drawn and never stored, so a streamer-mode switch masks them. Empty when any id has no row.
    /// </summary>
    private string RenderNames(IReadOnlyList<Guid> accountIds)
    {
        var accounts = AccountsSnapshot;
        var names = accountIds.Select(id => accounts.FirstOrDefault(a => a.Id == id)?.RenderName).ToList();
        return names.Contains(null) ? string.Empty : string.Join(", ", names);
    }

    /// <summary>"Reroll all identities" button body — reassigns every streamer-mode fake identity at once. Task 10.</summary>
    private Task RerollAllIdentitiesAsync()
        => _streamerIdentity?.RerollAllAsync() ?? Task.CompletedTask;

    /// <summary>
    /// Per-row context-menu "reroll" body. <paramref name="parameter"/> is the row's account id
    /// (a boxed <see cref="Guid"/>, per <see cref="RerollAccountCommand"/>'s CommandParameter
    /// binding) — NOT the <see cref="AccountSummary"/> itself, so a stale/removed row can't be
    /// rerolled through a dangling reference. Task 10.
    /// </summary>
    private Task RerollAccountAsync(object? parameter)
        => _streamerIdentity is not null && parameter is Guid accountId
            ? _streamerIdentity.RerollAsync(Core.StreamerMode.StreamerIdentityProvider.AccountKey(accountId))
            : Task.CompletedTask;

    /// <summary>
    /// A row's tag collection changed (add/remove) — persist the whole normalized list. Mirrors the
    /// <see cref="PersistIsSelectedAsync"/> soft-failure shape: fire-and-forget, a write failure
    /// doesn't block the chip showing/hiding; the next edit reconverges.
    /// </summary>
    private void OnAccountTagsChanged(AccountSummary summary)
    {
        // Re-evaluate this row against the active filter — a tag added/removed while a filter is
        // applied should immediately reflect in the row's visibility (v1.6.0, item 7b). No-op
        // visually when no filter is set (the predicate returns "matches" for an empty filter).
        if (IsFilterActive)
        {
            summary.IsFilteredOut = !AccountMatchesFilter(summary.Tags, summary.RenderName, _accountFilter);
        }
        _ = PersistTagsAsync(summary.Id, summary.Tags.ToList());
    }

    private async Task PersistTagsAsync(Guid accountId, IReadOnlyList<string> tags)
    {
        try
        {
            await _accountStore.SetTagsAsync(accountId, tags);
        }
        catch (Exception ex)
        {
            _log.LogDebug(ex, "Persisting {Count} tags for {AccountId} failed.", tags.Count, accountId);
        }
    }

    /// <summary>
    /// Persist account-level toggles whenever they flip. Today: <see cref="AccountSummary.IsSelected"/>
    /// (the per-row dot for batch launches). Fire-and-forget — a write failure doesn't block the
    /// UI flip; the next click reconverges. Other AccountSummary properties (running state,
    /// status text, etc.) are intentionally session-only.
    /// </summary>
    private void OnAccountSummaryPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (sender is not AccountSummary summary) return;
        if (e.PropertyName == nameof(AccountSummary.IsSelected))
        {
            _ = PersistIsSelectedAsync(summary.Id, summary.IsSelected);
        }
        else if (e.PropertyName == nameof(AccountSummary.CaptionColorHex))
        {
            _ = PersistCaptionColorAsync(summary.Id, summary.CaptionColorHex);
        }
        else if (e.PropertyName == nameof(AccountSummary.Note))
        {
            _ = PersistNoteAsync(summary.Id, summary.Note);
        }
    }

    /// <summary>The panel's NoteBox committed (LostFocus or Enter): persist the normalized note. A write failure is logged and the next edit reconverges.</summary>
    private async Task PersistNoteAsync(Guid accountId, string? note)
    {
        try
        {
            await _accountStore.UpdateNoteAsync(accountId, note);
        }
        catch (Exception ex)
        {
            _log.LogDebug(ex, "Persisting the note for {AccountId} failed.", accountId);
        }
    }

    private async Task PersistIsSelectedAsync(Guid accountId, bool isSelected)
    {
        try
        {
            await _accountStore.SetSelectedAsync(accountId, isSelected);
        }
        catch (Exception ex)
        {
            _log.LogDebug(ex, "Persisting IsSelected={Selected} for {AccountId} failed.", isSelected, accountId);
        }
    }

    private async Task PersistCaptionColorAsync(Guid accountId, string? hex)
    {
        try
        {
            await _accountStore.SetCaptionColorAsync(accountId, hex);
        }
        catch (Exception ex)
        {
            _log.LogDebug(ex, "Persisting caption color {Hex} for {AccountId} failed.", hex, accountId);
        }
    }

    /// <summary>
    /// Persist a per-account FPS cap. Called by the row template's ComboBox SelectionChanged
    /// handler. Catches and swallows store exceptions — a failed FPS write should never
    /// prevent the row from re-rendering with the new selection.
    /// </summary>
    public async Task OnFpsCapChangedAsync(AccountSummary row, int? newValue)
    {
        if (row is null) return;
        row.FpsCap = newValue;
        RefreshFpsCapWarning();
        try
        {
            await _accountStore.SetFpsCapAsync(row.Id, newValue);
        }
        catch (Exception ex)
        {
            // Swallow — the in-memory row already reflects the new value, and a future restart
            // will surface store problems via the standard load path.
            _log.LogWarning(ex, "Failed to persist FPS cap for {Id}", row.Id);
        }
    }

    private async Task DismissBloxstrapWarningAsync()
    {
        BloxstrapWarningVisible = false;
        await _settings.SetBloxstrapWarningDismissedAsync(true);
    }

    private async Task InitializeBloxstrapWarningAsync()
    {
        var dismissed = await _settings.GetBloxstrapWarningDismissedAsync();
        BloxstrapWarningVisible = !dismissed && _bloxstrapDetector.IsBloxstrapHandler();
    }

    /// <summary>
    /// Launch <paramref name="source"/> into <paramref name="target"/>'s current Roblox server
    /// via <see cref="LaunchTarget.FollowFriend"/>. Guarded by the shared
    /// <see cref="EvaluateFollow"/> rule (same as the Friends-modal path): when the target isn't in
    /// a joinable game we block with a clear message instead of firing a launch that silently lands
    /// at the Roblox home page. Only a real joinable place launches.
    /// </summary>
    public async Task FollowAltAsync(AccountSummary? source, AccountSummary? target)
    {
        if (source is null || target is null) return;
        if (ReferenceEquals(source, target)) return;
        if (source.SessionExpired)
        {
            StatusBanner = Loc.Format("Shell_Msg_SourceExpired", source.RenderName);
            return;
        }
        if (target.RobloxUserId is not long targetUserId || targetUserId <= 0)
        {
            // RobloxUserId is cached lazily (validation pass + cookie capture). If it's never
            // landed, we don't have a userId to route to. Surface the gap rather than fail
            // silently inside the launcher.
            StatusBanner = Loc.Format("Shell_Msg_CouldntFollowNoUserId", target.RenderName);
            return;
        }
        // Share the SAME land-at-home guard as the Friends-modal path so the two follow surfaces
        // can't drift. The saved-account row carries the v1.5.0 presence (PresenceState +
        // CurrentPlaceId); project it into a UserPresence and let EvaluateFollow be the single rule.
        // A target not in a joinable game is blocked here instead of firing a launch that bounces
        // source to the Roblox home page.
        var targetPresence = new UserPresence(
            targetUserId, target.PresenceState, target.CurrentPlaceId, GameJobId: null, LastLocation: null);
        var decision = EvaluateFollow(targetPresence, target.RenderName);
        if (!decision.CanFollow)
        {
            StatusBanner = decision.BlockedMessage!; // non-null whenever CanFollow is false (see FollowDecision.Block)
            return;
        }
        StatusBanner = Loc.Format("Shell_Msg_FollowingFromSource", target.RenderName, source.RenderName);
        var follow = new LaunchTarget.FollowFriend(targetUserId);
        await LaunchAccountAsync(source, OneWindowMode.Ask, overrideTarget: follow);
    }

    /// <summary>
    /// Push the current AccountSummary's caption color to any running Roblox window for that
    /// account RIGHT NOW (instead of waiting up to 1.5s for the decorator's poll). Called by
    /// the row's color picker after Apply / Reset so the visual feedback is instant.
    /// </summary>
    public void RefreshDecoratorForAccount(Guid accountId)
    {
        try
        {
            _windowDecorator.RefreshAccount(accountId);
        }
        catch (Exception ex)
        {
            _log.LogDebug(ex, "Decorator refresh for {AccountId} threw; will land on next tick.", accountId);
        }
    }

    /// <summary>
    /// Move <paramref name="source"/> to the position currently held by <paramref name="target"/>,
    /// shifting <paramref name="target"/> + everything below down one slot. Used by the row's
    /// drag handler. Persists the new order via <see cref="IAccountStore.UpdateSortOrderAsync"/>;
    /// silently no-ops if either argument is null or the same row.
    /// </summary>
    public async Task MoveAccountAsync(AccountSummary? source, AccountSummary? target)
    {
        if (source is null || target is null || ReferenceEquals(source, target))
        {
            return;
        }
        var srcIdx = Accounts.IndexOf(source);
        var dstIdx = Accounts.IndexOf(target);
        if (srcIdx < 0 || dstIdx < 0 || srcIdx == dstIdx)
        {
            return;
        }
        Accounts.Move(srcIdx, dstIdx);

        try
        {
            await _accountStore.UpdateSortOrderAsync(Accounts.Select(a => a.Id).ToList());
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Persisting reordered accounts failed; in-memory order kept.");
        }
    }

    private void OpenHistory() => OpenShellPage(Shell.ShellPage.History);

    private void OpenPreferences() => OpenShellPage(Shell.ShellPage.Settings);

    /// <summary>
    /// Set the given account as the user's main. Persists via <see cref="IAccountStore.SetMainAsync"/>;
    /// flips the in-memory IsMain flag on every account in lockstep so the row's MAIN pill updates
    /// without a re-list. Click the current main again to unset (toggle behavior).
    /// </summary>
    private async Task SetMainAsync(AccountSummary? summary)
    {
        if (summary is null) return;
        var newMainId = summary.IsMain ? Guid.Empty : summary.Id;
        try
        {
            await _accountStore.SetMainAsync(newMainId);
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "SetMain failed for {AccountId}", summary.Id);
            StatusBanner = Loc.Get("Shell_Msg_CouldntSetMain");
            return;
        }

        foreach (var a in Accounts)
        {
            a.IsMain = a.Id == newMainId;
        }
        OnPropertyChanged(nameof(MainAccount));
        OnPropertyChanged(nameof(CompactEmptyKind));
        StatusBanner = newMainId == Guid.Empty
            ? Loc.Get("Shell_Msg_MainCleared")
            : Loc.Format("Shell_Msg_IsNowMain", summary.RenderName);
        RelayCommand.RaiseCanExecuteChanged();
    }

    private void ToggleCompact() => IsCompact = !IsCompact;

    /// <summary>
    /// Compact-mode CTA: launch the main account into its current per-row game pick. Falls back
    /// to the launcher's default-place resolution if the row hasn't picked a game yet. Mirrors
    /// LaunchAccountAsync so the same tracker / cookie-expired / not-installed paths apply.
    /// </summary>
    private async Task StartMainAsync()
    {
        var main = MainAccount;
        if (main is null) return;
        await LaunchAccountAsync(main, OneWindowMode.Ask);
    }

    /// <summary>
    /// The launch-main-on-startup setting's launch. Nobody clicked, so it is refused in the one-window state;
    /// the Start button and the tray's double-click go through <see cref="StartMainCommand"/> and are asked.
    /// </summary>
    internal async Task StartMainOnStartupAsync()
    {
        if (IsUpdatingRoblox)
        {
            await WaitForRobloxUpdateToEndAsync("the startup launch").ConfigureAwait(true);

            // The startup guards were read before the wait: read again what can have moved during it.
            if (MainAccount is not { IsRunning: false, IsLaunching: false, SessionExpired: false }
                || OpenGameWindows().Any(g => g.AccountId is null))
            {
                _log.LogInformation("Startup launch not sent: the main account or the open games changed during the update.");
                return;
            }
        }

        var main = MainAccount;
        if (main is null) return;
        await LaunchAccountAsync(main, OneWindowMode.Refuse);
    }

    private void ShowWebView2NotInstalledModal() => WebView2NotInstalledPrompt();

    private void ShowRobloxNotInstalledModal() => RobloxNotInstalledPrompt();

    /// <summary>Replaces the rows with these accounts, in display order. UI thread.</summary>
    private void ShowAccountRows(IReadOnlyList<Account> accounts)
    {
        // Detach the streamer-identity subscription before discarding the old rows — the
        // provider is a long-lived app singleton, so a row left subscribed to its Changed
        // event would stay rooted forever (one leaked AccountSummary per reload).
        foreach (var stale in Accounts)
        {
            stale.DetachIdentityProvider();
        }
        Accounts.Clear();
        // Manual SortOrder wins when set; among rows that share a SortOrder (typical: every
        // account at 0 because the user has never reordered), fall back to most-recently-
        // launched first so freshly-touched accounts surface naturally.
        var ordered = accounts
            .OrderBy(a => a.SortOrder)
            .ThenByDescending(a => a.LastLaunchedAt ?? a.CreatedAt);
        foreach (var account in ordered)
        {
            var summary = new AccountSummary(account);
            WireAccountSummary(summary);
            Accounts.Add(summary);
        }
        // Open state: the persisted choice, else the main's panel, else (no main) the first row's.
        var firstRow = Accounts.Any(a => a.IsMain) ? null : Accounts.FirstOrDefault();
        foreach (var row in Accounts) row.Panel?.ResolveExpanded(row.IsMain || ReferenceEquals(row, firstRow));
    }

    /// <summary>
    /// The re-read <see cref="ShowDpapiCorruptModal"/> started after Start fresh, or a completed task
    /// when none has run. A failed re-read is logged and leaves the list empty, so awaiting this does
    /// not throw for a store error. A test awaits this instead of starting a second re-read.
    /// </summary>
    internal Task StartFreshReload { get; private set; } = Task.CompletedTask;

    /// <summary>
    /// After Start fresh, show what the store holds rather than assume it is empty. The corrupt dialog
    /// also appears for a vault that was only locked for a moment; the store then finds it readable,
    /// sets nothing aside (<c>StartFreshResult.StoreWasReadable</c>), and every saved account is still
    /// there. An empty list and "Started fresh" over a vault that is fine would read as total loss.
    /// Private on purpose: <see cref="ShowDpapiCorruptModal"/> is the only caller, and a test waits
    /// for that run through <see cref="StartFreshReload"/>. Two tests used to call this a second time
    /// themselves; with no UI thread in the test host the two runs wrote the row list from two pool
    /// threads at once, which failed CI on main twice (2026-11-17 and 2026-11-18) with two rows, or
    /// one row and a null.
    /// </summary>
    private async Task ShowWhatTheStoreHoldsAsync()
    {
        try
        {
            var accounts = await _accountStore.ListAsync();
            if (accounts.Count == 0)
            {
                return; // a real fresh start: the list is already empty and the banner is right
            }
            ShowAccountRows(accounts);
            RefreshFpsCapWarning();
            StatusBanner = string.Empty;
            await PrimeLastPlayedAsync();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _log.LogDebug(ex, "Could not re-read the saved accounts after Start fresh ({ExceptionType}); the list stays empty.", ex.GetType().Name);
        }
    }

    /// <summary>
    /// Corrupt-store recovery, assertable since F-106: the dialog is <see cref="DpapiCorruptPrompt"/>,
    /// the quit is <see cref="QuitApplication"/>, and this method owns everything between them.
    /// </summary>
    internal void ShowDpapiCorruptModal()
    {
        var startFresh = DpapiCorruptPrompt();
        if (startFresh)
        {
            // The dialog has already had the store set the vault files aside (IAccountStore.StartFreshAsync),
            // so the store reads as empty and the next add writes a new file. The list stays empty.
            foreach (var stale in Accounts)
            {
                stale.DetachIdentityProvider();
            }
            Accounts.Clear();
            RefreshFpsCapWarning();
            StatusBanner = Loc.Get("Shell_Msg_StartedFresh");
            // Usually a no-op (the store is empty now). When the vault turned out to be readable, this
            // puts the accounts back on screen and takes the banner down. Not awaited: the caller moves on.
            StartFreshReload = ShowWhatTheStoreHoldsAsync();
        }
        else
        {
            // User chose Quit — let the app exit so they can restore from a backup.
            QuitApplication();
        }
    }

    // ---------- v1.3.x — default-game widget + rename overlay handlers ----------

    /// <summary>
    /// Build a <see cref="RenameTarget"/> from a row's data context. Pattern-matches on the
    /// known entity types so XAML can pass <c>CommandParameter="{Binding}"</c> directly.
    /// Returns null on unrecognized types (no-op at command boundary).
    /// </summary>
    private static RenameTarget? BuildRenameTarget(object? source) => source switch
    {
        // PS-carrying dropdown entries (v1.6.0) route to the PrivateServer rename path by stable
        // PS Id — checked BEFORE the plain game case since a PS entry has PlaceId > 0 too.
        FavoriteGame { IsPrivateServer: true, PrivateServerId: { } psId } psEntry =>
            new RenameTarget(RenameTargetKind.PrivateServer, psId, psEntry.Name, psEntry.LocalName),
        FavoriteGame game when game.PlaceId > 0 =>
            new RenameTarget(RenameTargetKind.Game, game.PlaceId, game.Name, game.LocalName),
        // RenameTarget.OriginalName is shown verbatim in RenameWindow's "ROBLOX NAME — ..." reference
        // line — a visible surface the review's explicit list didn't name, but the same masking rule
        // applies: RenderName (streamer-mode-aware) instead of the raw DisplayName.
        AccountSummary account =>
            new RenameTarget(RenameTargetKind.Account, account.Id, account.RenderName, account.LocalName),
        SavedPrivateServer server =>
            new RenameTarget(RenameTargetKind.PrivateServer, server.Id, server.Name, server.LocalName),
        _ => null,
    };

    private void OnFavoritesDefaultChanged(object? sender, EventArgs e)
    {
        // The store has already mutated + persisted; refresh our cached "current default" so the
        // widget readout flips, and re-sync each account's SelectedGame to keep row pickers in
        // lockstep. DefaultChanged fires on the store's lock thread — off the UI thread when
        // Clear/Set/RemoveAsync was awaited with ConfigureAwait(false) — but ReloadGamesAsync
        // mutates the UI-bound AvailableGames/WidgetGames collections. A cross-thread mutation
        // throws ("CollectionView does not support changes from a thread different from the
        // Dispatcher thread") and leaves the row pickers half-rendered (the dropdown-ghost bug),
        // so marshal onto the UI thread the same way every other store-event handler here does.
        //
        // This handler used to spell the marshal out by hand — null-or-CheckAccess, then call
        // directly. It was the only site in the file that got it right, and F-100's fix promoted
        // exactly that rule into WpfUiDispatcher. Keeping the hand-rolled copy would leave two
        // implementations of one decision free to drift, which this repo has already paid for
        // twice in its contrast scanners.
        _ui.Invoke(() => _ = ReloadGamesAsync());
    }

    private async Task RemoveGameAsync(FavoriteGame? game)
    {
        if (game is null || IsJoinByLinkSentinel(game))
        {
            return;
        }

        try
        {
            await _favorites.RemoveAsync(game.PlaceId);
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "RemoveAsync failed for placeId {PlaceId}.", game.PlaceId);
            StatusBanner = Loc.Get("Shell_Msg_CouldntRemoveGame");
            return;
        }

        await ReloadGamesAsync();
    }

    private async Task SetDefaultGameAsync(FavoriteGame? game)
    {
        if (game is null || IsJoinByLinkSentinel(game))
        {
            return;
        }

        // Close the popup first — gives instant visual feedback even if the SetDefaultAsync
        // call takes a tick. The DefaultChanged event will trigger ReloadGamesAsync which
        // refreshes CurrentDefaultGame + DefaultGameDisplay anyway.
        IsDefaultGameDropdownOpen = false;

        try
        {
            await _favorites.SetDefaultAsync(game.PlaceId);
        }
        catch (KeyNotFoundException ex)
        {
            // Race: game removed from another surface between the user opening the popup and
            // clicking. Surface a quiet status banner; in-memory list will reconcile on next reload.
            _log.LogDebug(ex, "SetDefaultAsync: game {PlaceId} no longer exists.", game.PlaceId);
            StatusBanner = Loc.Get("Shell_Msg_GameNotSaved");
            await ReloadGamesAsync();
        }
    }

    internal async Task RenameItemAsync(RenameTarget? target)
    {
        if (target is null)
        {
            return;
        }

        var result = await RenamePrompt(target);
        if (result.Kind == RenameResultKind.Cancel)
        {
            return;
        }

        try
        {
            await RenameDispatch.ApplyAsync(_favorites, _privateServerStore, _accountStore, target, result.NewName);
        }
        catch (KeyNotFoundException ex)
        {
            // Race: the entity was removed from another surface between context-menu open and Save.
            _log.LogDebug(ex, "Rename target {Kind} {Id} no longer exists.", target.Kind, target.Id);
            StatusBanner = Loc.Format("Shell_Msg_ItemNotSaved", target.Kind.ToString().ToLowerInvariant());
        }
        catch (System.IO.IOException ex)
        {
            _log.LogWarning(ex, "Atomic write failed during rename of {Kind} {Id}.", target.Kind, target.Id);
            StatusBanner = Loc.Get("Shell_Msg_CouldntSaveNameChange");
            return;
        }

        await OnRenameAppliedAsync(target, result.NewName);
    }

    private async Task ResetItemNameAsync(RenameTarget? target)
    {
        if (target is null)
        {
            return;
        }

        try
        {
            await RenameDispatch.ApplyAsync(_favorites, _privateServerStore, _accountStore, target, newLocalName: null);
        }
        catch (KeyNotFoundException ex)
        {
            _log.LogDebug(ex, "Reset target {Kind} {Id} no longer exists.", target.Kind, target.Id);
            StatusBanner = Loc.Format("Shell_Msg_ItemNotSaved", target.Kind.ToString().ToLowerInvariant());
            return;
        }
        catch (System.IO.IOException ex)
        {
            _log.LogWarning(ex, "Atomic write failed during reset of {Kind} {Id}.", target.Kind, target.Id);
            StatusBanner = Loc.Get("Shell_Msg_CouldntSaveNameChange");
            return;
        }

        await OnRenameAppliedAsync(target, null);
    }

    /// <summary>
    /// After a successful rename or reset, refresh whatever surfaces could now be stale.
    /// Account renames: update the matching <see cref="AccountSummary"/>'s LocalName so the
    /// row's RenderName flips immediately. Game renames: full ReloadGamesAsync so AvailableGames
    /// + WidgetGames + per-row SelectedGame all see the new instance with new LocalName.
    /// PrivateServer renames: full ReloadGamesAsync (v1.6.0) — saved PS entries now live in the
    /// per-account dropdown, so the rebuilt list picks up the new RenderName; Squad Launch sheet
    /// also re-lists from the store on its next open.
    /// </summary>
    private async Task OnRenameAppliedAsync(RenameTarget target, string? newLocalName)
    {
        switch (target.Kind)
        {
            case RenameTargetKind.Game:
                await ReloadGamesAsync();
                break;
            case RenameTargetKind.Account:
                var accountId = (Guid)target.Id;
                var summary = Accounts.FirstOrDefault(a => a.Id == accountId);
                if (summary is not null)
                {
                    summary.LocalName = newLocalName;
                }
                break;
            case RenameTargetKind.PrivateServer:
                // Saved private servers now appear in the per-account dropdown (v1.6.0), so a
                // rename has to rebuild AvailableGames for the new RenderName to show. Squad Launch
                // sheet still re-lists from the store on its own open.
                await ReloadGamesAsync();
                break;
        }
    }

    private string _accountsLoadFailedText = string.Empty;

    /// <summary>
    /// Non-empty only after the account store failed in a way nobody planned: the saved accounts could not
    /// be read this time and the file was not changed. Empty on a normal empty list and on a first run, and
    /// cleared by a later load that works. The strip collapses on empty, like the rows beside it.
    /// </summary>
    public string AccountsLoadFailedText
    {
        get => _accountsLoadFailedText;
        private set
        {
            if (SetField(ref _accountsLoadFailedText, value))
            {
                OnPropertyChanged(nameof(AccountsLoadFailed));
            }
        }
    }

    /// <summary>True while <see cref="AccountsLoadFailedText"/> is showing. An empty list in this state is not a first run.</summary>
    public bool AccountsLoadFailed => _accountsLoadFailedText.Length > 0;

    private string _contestedBannerText = string.Empty;

    /// <summary>Runtime banner text — non-empty only when Roblox holds the multi-instance lock
    /// and RoRoRo doesn't. The Roblox line reads it; the window no longer binds it.</summary>
    public string ContestedBannerText
    {
        get => _contestedBannerText;
        private set => SetField(ref _contestedBannerText, value);
    }

    private bool _isContested;

    public void SetContested(bool contested)
    {
        _isContested = contested;
        ContestedBannerText = contested ? MultiInstanceCopy.ContestedBanner : string.Empty;
        RecomputeRobloxLine();
    }

    private ROROROblox.App.KnownIssues.KnownIssuesNoticeModel? _knownIssuesNotice;

    /// <summary>
    /// Known Roblox issues' notice and menu count (spec 2026-09-23). Set by the composition root, like
    /// <see cref="ShellPageOpener"/>; null in tests that do not exercise it.
    /// </summary>
    internal ROROROblox.App.KnownIssues.KnownIssuesNoticeModel? KnownIssuesNotice
    {
        get => _knownIssuesNotice;
        set
        {
            if (ReferenceEquals(_knownIssuesNotice, value))
            {
                return;
            }

            if (_knownIssuesNotice is not null)
            {
                _knownIssuesNotice.PropertyChanged -= OnKnownIssuesNoticeChanged;
            }

            _knownIssuesNotice = value;
            if (_knownIssuesNotice is not null)
            {
                _knownIssuesNotice.PropertyChanged += OnKnownIssuesNoticeChanged;
            }

            OnKnownIssuesNoticeChanged(this, new PropertyChangedEventArgs(string.Empty));
        }
    }

    /// <summary>The known-issues notice's words; empty when there is nothing to show. The Roblox line reads it.</summary>
    public string KnownIssueNoticeText => _knownIssuesNotice?.NoticeText ?? string.Empty;

    public string KnownIssuesMenuHeader => _knownIssuesNotice?.MenuHeader ?? Loc.Get("MainWindow_KnownRobloxIssues");

    private void OnKnownIssuesNoticeChanged(object? sender, PropertyChangedEventArgs e)
    {
        OnPropertyChanged(nameof(KnownIssueNoticeText));
        OnPropertyChanged(nameof(KnownIssuesMenuHeader));
        RecomputeRobloxLine();
    }

    // === The Roblox line (v1.41) ===
    //
    // One resolver picks the one Roblox sentence from the contested warning, Roblox's status, the known
    // issues, the drift banner and the update check. The window draws RobloxLine in the row 3 strip,
    // kept current on every input that moves it.

    private RobloxUpdateState _robloxUpdateState = RobloxUpdateState.Unknown;
    private RobloxStatusReading _robloxStatus = RobloxStatusReading.None;

    /// <summary>The line the window draws: the top notice, and the rest behind "+N more".</summary>
    public RobloxLineViewModel RobloxLine { get; } = new();

    /// <summary>
    /// The feeds' two readings, from any thread. Whoever owns the feeds pushes here on every change, and
    /// pushes <see cref="RobloxStatusReading.None"/> when the switch turns the status off.
    /// </summary>
    internal void SetRobloxFeedReadings(RobloxUpdateState update, RobloxStatusReading status)
    {
        ArgumentNullException.ThrowIfNull(update);
        ArgumentNullException.ThrowIfNull(status);
        _ui.Invoke(() =>
        {
            _robloxUpdateState = update;
            _robloxStatus = status;
            RecomputeRobloxLine();
            RefreshUpdateRobloxState();
        });
    }

    private Feeds.RobloxFeeds? _robloxFeeds;

    /// <summary>
    /// Set once by the App at startup; null in tests that do not exercise it. The window's visibility is
    /// pushed to it (<see cref="SetMainWindowVisible"/>), and its first-shown instant arms the daily check.
    /// Nothing in a launch path touches it.
    /// </summary>
    internal ROROROblox.App.Plugins.PluginUpdateScheduler? PluginUpdates { get; set; }

    private ROROROblox.Core.Library.IGamePulseService? _gamePulse;
    private bool _mainWindowVisible;
    private DateTimeOffset? _pulseGate;
    private volatile bool _robloxFeedsEnabled;

    /// <summary>
    /// True while the switch is on and the pulse's startup gate has passed. The only caller that asks the
    /// icon cache for a universe id on an entry that already has an icon reads this. Fails closed: false
    /// until startup has pushed the setting, and until the window has been shown and settled.
    /// </summary>
    internal bool PulseReadsOpen
        => _robloxFeedsEnabled && _robloxFeeds?.ReadsAllowedFrom is { } from && DateTimeOffset.UtcNow >= from;

    /// <summary>
    /// Set once by the App at startup, like <see cref="UpdateAvailability"/>; null in tests that do not
    /// exercise it. The coordinator raises Changed on any thread, so the handler pushes through
    /// <see cref="SetRobloxFeedReadings"/>, which marshals. Nothing in a launch path awaits it.
    /// </summary>
    internal Feeds.RobloxFeeds? RobloxFeeds
    {
        get => _robloxFeeds;
        set
        {
            if (ReferenceEquals(_robloxFeeds, value))
            {
                return;
            }

            if (_robloxFeeds is not null)
            {
                _robloxFeeds.Changed -= OnRobloxFeedsChanged;
            }

            _robloxFeeds = value;
            if (_robloxFeeds is not null)
            {
                _robloxFeeds.Changed += OnRobloxFeedsChanged;
                if (_mainWindowVisible)
                {
                    _robloxFeeds.SetWindowVisible(true);
                }

                SetRobloxFeedReadings(_robloxFeeds.Update, _robloxFeeds.Status);
            }

            SyncPulseGate();
        }
    }

    /// <summary>Set once by the App at startup. Its read gate follows <see cref="RobloxFeeds"/>' first-visible instant.</summary>
    internal ROROROblox.Core.Library.IGamePulseService? GamePulse
    {
        get => _gamePulse;
        set
        {
            _gamePulse = value;
            _pulseGate = null;
            SyncPulseGate();
            foreach (var account in AccountsSnapshot) account.Panel?.SetPulse(value);
        }
    }

    /// <summary>
    /// The off switch for the new reads. Turns the status lane and the game pulse off or on together. Off
    /// clears the status reading and every pulse at once and raises both change events; on restarts the
    /// status settle and lets the pulse ask at its next pass. The update check is not behind it.
    /// </summary>
    internal void SetRobloxFeedsEnabled(bool enabled)
    {
        _robloxFeedsEnabled = enabled;
        _robloxFeeds?.SetStatusEnabled(enabled);
        _gamePulse?.SetEnabled(enabled);
        if (!enabled)
        {
            // The coordinator raises Changed on the way off; pushing None here as well keeps the line
            // right when no coordinator is attached.
            SetRobloxFeedReadings(_robloxFeeds?.Update ?? _robloxUpdateState, RobloxStatusReading.None);
        }
    }

    private void OnRobloxFeedsChanged(object? sender, EventArgs e)
    {
        if (sender is Feeds.RobloxFeeds feeds)
        {
            SetRobloxFeedReadings(feeds.Update, feeds.Status);
        }
    }

    /// <summary>
    /// The main window is shown and not minimised. Pushed from the window on every visibility or state
    /// change; the coordinator needs it to stay quiet in the tray, and it opens the pulse's startup gate.
    /// </summary>
    internal void SetMainWindowVisible(bool visible)
    {
        _mainWindowVisible = visible;
        _robloxFeeds?.SetWindowVisible(visible);
        PluginUpdates?.NoteWindowVisible(visible);
        SyncPulseGate();
        foreach (var account in AccountsSnapshot) account.Panel?.SetMainWindowVisible(visible);
    }

    private void SyncPulseGate()
    {
        if (_gamePulse is null || _robloxFeeds?.ReadsAllowedFrom is not { } from || _pulseGate == from)
        {
            return;
        }

        _pulseGate = from;
        _gamePulse.AllowReadsFrom(from);
    }

    // === #309: adopting a launch Roblox handed to its tray client ===
    //
    // The launch path records which tray client Roblox will give the launch to. When that launch's
    // launcher exits cleanly within seconds, the game is starting in the tray client: once it has a
    // window, the tray client becomes the account's tracked client (the tracker raises ProcessAttached,
    // so the row, the decorator's title and plugins all follow). Only the exact pid Roblox's record
    // named is ever adopted, so another account's client can never be claimed.

    private readonly System.Collections.Concurrent.ConcurrentDictionary<Guid, (int Pid, DateTimeOffset At)> _pendingHandoffs = new();

    /// <summary>A pending handoff older than this is stale: the launch never reached the tray client.</summary>
    private static readonly TimeSpan PendingHandoffLifetime = TimeSpan.FromSeconds(90);

    /// <summary>
    /// Whether a pid has its game window: true, false, or null when the process is gone. Test seam;
    /// production asks the process for its main window.
    /// </summary>
    internal Func<int, bool?> TrayClientWindowState { get; set; } = pid =>
    {
        try
        {
            using var process = System.Diagnostics.Process.GetProcessById(pid);
            if (process.HasExited) return null;
            process.Refresh();
            return process.MainWindowHandle != IntPtr.Zero;
        }
        catch (ArgumentException)
        {
            return null;
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    };

    /// <summary>Delay between window checks. Test seam.</summary>
    internal Func<TimeSpan, Task> HandoffPollDelay { get; set; } = d => Task.Delay(d);

    /// <summary>The last adoption watch, for tests to await. Null until a handoff exit arrives.</summary>
    internal Task? TrayHandoffTask { get; private set; }

    internal bool HasPendingHandoff(Guid accountId) => _pendingHandoffs.ContainsKey(accountId);

    private void CheckForTrayHandoff(RobloxProcessEventArgs e)
    {
        if (e.Superseded || !_pendingHandoffs.TryRemove(e.AccountId, out var pending))
        {
            return;
        }

        if (DateTimeOffset.UtcNow - pending.At > PendingHandoffLifetime
            || !TrayHandoff.IsHandoffExit(e.ExitCode, e.Uptime))
        {
            EndHandoff(e.AccountId); // the launcher did not hand off: nothing is on its way to a tray client
            return;
        }

        TrayHandoffTask = AdoptHandoffAsync(e.AccountId, pending.Pid);
    }

    private async Task AdoptHandoffAsync(Guid accountId, int trayPid)
    {
        var deadline = DateTimeOffset.UtcNow + TrayHandoff.AdoptWindow;
        try
        {
            while (true)
            {
                var state = TrayClientWindowState(trayPid);
                if (state is null)
                {
                    _log.LogInformation("Tray handoff for {AccountId}: tray client pid {Pid} exited before it showed a game; nothing to adopt.", accountId, trayPid);
                    return;
                }

                if (state == true)
                {
                    var adopted = _processTracker.AttachExisting(accountId, trayPid);
                    _log.LogInformation(
                        "Tray handoff for {AccountId}: {Outcome} Roblox tray client pid {Pid}, which now runs the game (#309).",
                        accountId, adopted ? "adopted" : "could not adopt", trayPid);
                    return;
                }

                if (DateTimeOffset.UtcNow >= deadline)
                {
                    _log.LogInformation("Tray handoff for {AccountId}: tray client pid {Pid} showed no game window within {Seconds} s; not adopted.",
                        accountId, trayPid, (int)TrayHandoff.AdoptWindow.TotalSeconds);
                    return;
                }

                await HandoffPollDelay(TimeSpan.FromMilliseconds(500)).ConfigureAwait(false);
            }
        }
        catch (Exception ex)
        {
            _log.LogDebug(ex, "Tray handoff adoption for {AccountId} threw; leaving the client as it is.", accountId);
        }
        finally
        {
            EndHandoff(accountId);
        }
    }

    // === 1.42.1: whose game left a tray client ===
    //
    // Every tracked client's exit is remembered so a tray client's parent pid can be matched to an
    // account (TrayOwner). Since 2026-12-06 that answer only goes in the log: it does not say whose name
    // the tray client carries, so no launch is allowed or held on it and the Roblox line does not use it.

    private const int ClientExitsKept = 128;

    private readonly System.Collections.Concurrent.ConcurrentQueue<ClientExit> _clientExits = new();

    /// <summary>Any thread (the tracker raises exits on the pool).</summary>
    private void RecordClientExit(RobloxProcessEventArgs e)
    {
        if (e.Pid <= 0)
        {
            return;
        }

        _clientExits.Enqueue(new ClientExit(e.Pid, e.AccountId, e.OccurredAtUtc));
        while (_clientExits.Count > ClientExitsKept && _clientExits.TryDequeue(out _))
        {
        }
    }

    // === 1.42.2: replace the tray client instead of holding the launch ===

    /// <summary>
    /// Replaces a tray client the launching account may not use. Set from the constructor in the app;
    /// null in tests that do not exercise it, which keeps the 1.42.1 hold.
    /// </summary>
    internal ITraySwapper? TraySwapper { get; set; }

    /// <summary>How long a launch waits for another launch's handoff before going on without it.</summary>
    internal TimeSpan HandoffGateWait { get; set; } = TimeSpan.FromSeconds(60);

    /// <summary>One launch at a time may be on its way into a tray client.</summary>
    private readonly SemaphoreSlim _handoffGate = new(1, 1);

    /// <summary>The gate, held on behalf of one launch's handoff. Releasing twice is harmless.</summary>
    private sealed class HandoffLease(SemaphoreSlim gate)
    {
        private int _released;

        public void Release()
        {
            if (Interlocked.Exchange(ref _released, 1) == 0)
            {
                gate.Release();
            }
        }
    }

    private readonly System.Collections.Concurrent.ConcurrentDictionary<Guid, HandoffLease> _handoffLeases = new();

    /// <summary>
    /// Launches on their way into a tray client, by account: armed when the launch is pointed at the
    /// tray client, cleared by <see cref="EndHandoff"/>. Unlike <see cref="_pendingHandoffs"/> it lasts
    /// through the adoption, so a second launch cannot take the tray client a game is loading in.
    /// </summary>
    private readonly System.Collections.Concurrent.ConcurrentDictionary<Guid, (int Pid, DateTimeOffset At)> _handoffsInFlight = new();

    /// <summary>The handoff for this account is over, whichever way it went. Any thread; safe to call twice.</summary>
    private void EndHandoff(Guid accountId)
    {
        _handoffsInFlight.TryRemove(accountId, out _);
        if (_handoffLeases.TryRemove(accountId, out var lease))
        {
            lease.Release();
        }
    }

    /// <summary>The other account whose launch is on its way into <paramref name="trayPid"/>, if any.</summary>
    private Guid? HandoffInFlightFor(int trayPid, Guid launching)
    {
        var now = DateTimeOffset.UtcNow;
        foreach (var (accountId, handoff) in _handoffsInFlight)
        {
            if (accountId != launching && handoff.Pid == trayPid && now - handoff.At <= PendingHandoffLifetime)
            {
                return accountId;
            }
        }

        return null;
    }

    /// <summary>
    /// Replaces the tray client Roblox would hand this launch to with one that starts now, after the
    /// launch's identity stamp. Returns the fresh client's pid once the pre-launch clear agrees it is
    /// the handoff target; null on any doubt, and the caller holds the launch.
    /// </summary>
    private async Task<int?> TrySwapTrayClientAsync(AccountSummary summary, int oldTrayPid, Func<int, bool> isTracked)
    {
        // No user id means no stamp was written for this launch, so there is no name to start under.
        if (TraySwapper is not { } swapper || summary.RobloxUserId is null)
        {
            return null;
        }

        try
        {
            var identityPath = AppStoragePath;
            var result = await swapper.SwapAsync(
                oldTrayPid, summary.DisplayName, () => AppStorageDefender.ReadUsername(identityPath));
            if (result.Outcome != TraySwapOutcome.Swapped || result.FreshPid is not { } fresh)
            {
                _log.LogWarning(
                    "Tray swap for {AccountId} did not complete ({Outcome}); tray client pid {Old} stays, fresh pid {Fresh}.",
                    summary.Id, result.Outcome, oldTrayPid, result.FreshPid?.ToString() ?? "none");
                return null;
            }

            // Roblox's record names the fresh client now, so the ordinary clear ends the old one (a tray
            // client the record does not name) and must report the fresh one as the handoff target.
            var after = await Task.Run(() => _instanceStopper.ClearIdleTrayClientsForLaunch(isTracked));
            if (after.HandoffPid != fresh)
            {
                _log.LogWarning(
                    "Tray swap for {AccountId}: after the swap the handoff target is {Target}, not fresh pid {Fresh}; holding.",
                    summary.Id, after.HandoffPid?.ToString() ?? "none", fresh);
                return null;
            }

            _log.LogInformation(
                "Tray swap for {AccountId}: Roblox's record names fresh tray client pid {Fresh}, started after this launch's stamp; pid {Old} is no longer the target.",
                summary.Id, fresh, oldTrayPid);
            return fresh;
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Tray swap for {AccountId} threw; holding the launch.", summary.Id);
            return null;
        }
    }

    private bool _handoffRefused;
    private Guid? _handoffRefusedOwnerId;

    internal bool HandoffRefusedShowing => _handoffRefused;

    internal string HandoffRefusedOwner => _handoffRefusedOwnerId is { } id ? RenderNames([id]) : string.Empty;

    /// <summary>UI thread.</summary>
    private void SetHandoffRefused(bool showing, Guid? ownerId = null)
    {
        ownerId = showing ? ownerId : null;
        if (_handoffRefused == showing && _handoffRefusedOwnerId == ownerId)
        {
            return;
        }

        _handoffRefused = showing;
        _handoffRefusedOwnerId = ownerId;
        RecomputeRobloxLine();
    }

    // === 1.42.1: refused again after a wait means sign in again ===

    private AccountBackoff? _accountBackoff;

    /// <summary>
    /// Set once by the App at startup, like <see cref="KnownIssuesNotice"/>; null in tests that do not
    /// exercise it. The backoff raises Refused on any thread, so the row change goes through <c>_ui</c>.
    /// </summary>
    internal AccountBackoff? AccountBackoff
    {
        get => _accountBackoff;
        set
        {
            if (ReferenceEquals(_accountBackoff, value))
            {
                return;
            }

            if (_accountBackoff is not null)
            {
                _accountBackoff.Refused -= OnAccountRefused;
            }

            _accountBackoff = value;
            if (_accountBackoff is not null)
            {
                _accountBackoff.Refused += OnAccountRefused;
            }
        }
    }

    private void OnAccountRefused(Guid accountId, int refusals)
    {
        if (refusals < Core.AccountBackoff.RefusedAfterWaiting)
        {
            return;
        }

        _ui.Invoke(() => ApplySessionRefused(accountId));
    }

    /// <summary>UI-thread body (internal for tests, the same seam shape as <see cref="ApplySessionLimited"/>).</summary>
    internal void ApplySessionRefused(Guid accountId)
    {
        var summary = Accounts.FirstOrDefault(a => a.Id == accountId);
        if (summary is null || summary.SessionExpired)
        {
            return;
        }

        if (!summary.SessionLimited)
        {
            ApplySessionLimited(accountId); // refused is Limited with the cure known: same colour, same gates
        }

        summary.SessionRefused = true;
        RelayCommand.RaiseCanExecuteChanged();
    }

    // === #309: Roblox's stale tray handoff ===
    //
    // A client that dies about three seconds after start with 0xC0000409, and whose own log names
    // Roblox's SingleInstanceGuard, was handed to a tray instance that no longer exists. Only closing
    // every Roblox client clears it (see StaleTrayHandoff), so the line says that instead of the row
    // quietly going from launching to closed.

    private bool _staleHandoff;

    /// <summary>Who holds the stale record, by account id, when every holder is one of ours; else empty.</summary>
    private IReadOnlyList<Guid> _staleHandoffHolderIds = [];

    /// <summary>The clients holding a stale record when this account's launch was planned (#309, update day).</summary>
    private readonly System.Collections.Concurrent.ConcurrentDictionary<Guid, (IReadOnlyList<int> Holders, DateTimeOffset At)> _staleRecordHolders = new();

    /// <summary>Holders recorded longer ago than this describe an older launch.</summary>
    private static readonly TimeSpan StaleHoldersLifetime = TimeSpan.FromMinutes(2);

    internal string StaleHandoffNames => RenderNames(_staleHandoffHolderIds);

    /// <summary>
    /// The accounts of the clients holding the stale record, when every holder is a client
    /// RoRoRo tracks; empty otherwise (the line then says to close every Roblox window). Off the UI thread:
    /// reads the tracker only.
    /// </summary>
    private IReadOnlyList<Guid> StaleHolderIds(Guid accountId)
    {
        if (!_staleRecordHolders.TryRemove(accountId, out var entry)
            || DateTimeOffset.UtcNow - entry.At > StaleHoldersLifetime
            || entry.Holders.Count == 0)
        {
            return [];
        }

        var byPid = _processTracker.Attached.ToDictionary(kv => kv.Value.Pid, kv => kv.Key);
        var ids = new List<Guid>(entry.Holders.Count);
        foreach (var pid in entry.Holders)
        {
            if (!byPid.TryGetValue(pid, out var holderId))
            {
                return [];
            }

            ids.Add(holderId);
        }

        return ids;
    }

    /// <summary>
    /// Reads the crashed client's log. Test seam; production reads Roblox's log folder. Runs off the UI
    /// thread, and only for an exit that already looks like the start-up fast-fail.
    /// </summary>
    internal Func<RobloxProcessEventArgs, bool> StaleHandoffLogCheck { get; set; } =
        e => StaleTrayHandoff.AnyLogShowsStaleHandoff(StaleTrayHandoff.DefaultLogDirectory, e.OccurredAtUtc, e.Uptime ?? TimeSpan.Zero);

    /// <summary>The last log check, for tests to await. Null until a candidate exit arrives.</summary>
    internal Task? StaleHandoffCheckTask { get; private set; }

    internal bool StaleHandoffShowing => _staleHandoff;

    private void CheckForStaleHandoff(RobloxProcessEventArgs e)
    {
        if (e.Superseded || !StaleTrayHandoff.IsCandidateExit(e.ExitCode, e.Uptime))
        {
            return;
        }

        var check = StaleHandoffLogCheck;
        StaleHandoffCheckTask = Task.Run(() =>
        {
            bool matched;
            try
            {
                matched = check(e);
            }
            catch (Exception ex)
            {
                _log.LogDebug(ex, "Stale-handoff log check threw; treating it as no match.");
                return;
            }

            if (!matched)
            {
                return;
            }

            var holders = StaleHolderIds(e.AccountId);
            _log.LogWarning(
                "Roblox client pid {Pid} for account {AccountId} died at start on Roblox's stale tray handoff (SingleInstanceGuard, #309). {Cure}",
                e.Pid, e.AccountId,
                RenderNames(holders).Length > 0 ? "Closing the clients that hold the stale record clears it." : "Closing every Roblox client clears it.");
            _ui.Invoke(() => SetStaleHandoff(true, holders));
        });
    }

    /// <summary>UI thread.</summary>
    private void SetStaleHandoff(bool showing, IReadOnlyList<Guid>? holderIds = null)
    {
        holderIds = showing ? holderIds ?? [] : [];
        if (_staleHandoff == showing && _staleHandoffHolderIds.SequenceEqual(holderIds))
        {
            return;
        }

        _staleHandoff = showing;
        _staleHandoffHolderIds = holderIds;
        RecomputeRobloxLine();
    }

    // === Roblox's refused sign-in (1.43.1) ===
    //
    // A launched client whose own log shows a 403 on the ticket redeem was refused by Roblox, on this PC,
    // with the account's cookie fine (see RefusedSignIn). Nothing here is on a launch path: a dispatch only
    // writes down when it happened, what it was launching and the stored sign-in file's metadata; the log is
    // read from the attach and exit handlers, off the UI thread, once per launch.
    //
    // The reset (item 2) is one click on the Roblox line: end every client, set Roblox's saved sign-in aside,
    // launch the refused account again through the ordinary path, and let the same check read that launch.

    /// <summary>When a launch was dispatched, what it was launching, and whether its log has been read; replaced by the account's next launch.</summary>
    private sealed class SignInRecord(DateTimeOffset dispatchedAt, LaunchTarget? target = null, bool afterReset = false)
    {
        public DateTimeOffset DispatchedAt { get; } = dispatchedAt;

        /// <summary>What the launch was joining, so a reset can launch the same thing again.</summary>
        public LaunchTarget? Target { get; } = target;

        /// <summary>This is the launch the reset made, so its check decides how the reset went.</summary>
        public bool AfterReset { get; } = afterReset;

        private int _checked;

        /// <summary>True for the first caller only: each launch is read once.</summary>
        public bool TryClaim() => Interlocked.Exchange(ref _checked, 1) == 0;
    }

    private readonly System.Collections.Concurrent.ConcurrentDictionary<Guid, SignInRecord> _signInLaunches = new();

    private int _signInStateRaw;

    private SignInLineState _signInState
    {
        get => (SignInLineState)Volatile.Read(ref _signInStateRaw);
        set => Volatile.Write(ref _signInStateRaw, (int)value);
    }

    // What the refused launch was (UI thread, set when the refusal is recognised).
    private Guid _signInRefusedAccount;
    private int _signInRefusedPid;
    private LaunchTarget? _signInRefusedTarget;

    /// <summary>Windowed Roblox clients the reset button would close, as the label last showed (UI thread).</summary>
    private int _signInOpenGames;

    /// <summary>The account the reset is launching again; its dispatch consumes this and marks its record.</summary>
    private Guid? _signInResetRelaunchAccount;

    /// <summary>A reset has been clicked and has not finished its own work (UI thread): a second click does nothing.</summary>
    private bool _signInResetBusy;

    /// <summary>A reset's relaunch was refused again: no reset is offered or run until a launch passes sign-in or the app restarts.</summary>
    private bool _signInResetLatched;

    private int _signInResetGeneration;

    /// <summary>
    /// The reset that leaves games open has set the file aside since the last launch that passed sign-in (UI thread).
    /// It is tried once per refusal run; after it, a reset closes every Roblox window and the button says so.
    /// Cleared only where <see cref="_signInResetLatched"/> is cleared.
    /// </summary>
    private bool _signInGentleSpent;

    /// <summary>The reset whose relaunch is being read left the other clients running (UI thread): a refusal after it offers the close-all reset instead of latching.</summary>
    private bool _signInLastResetWasGentle;

    /// <summary>
    /// An automatic reset has started since the last launch that passed sign-in (UI thread). Set where an automatic reset
    /// starts, cleared only where <see cref="_signInResetLatched"/> is cleared. One automatic reset per refusal run.
    /// </summary>
    private bool _signInAutoResetRan;

    /// <summary>The reset the line last reported (or is running) was automatic, so its sentence says why and no opt-in is offered (UI thread).</summary>
    private bool _signInResetWasAutomatic;

    /// <summary>The clicked reset worked with the automatic setting off: the Info sentence carries "Do this automatically next time" (UI thread).</summary>
    private bool _signInOptInOffered;

    /// <summary>
    /// The refusal's balloon has been shown since the last launch that passed sign-in (UI thread). One refusal run is
    /// one balloon: a second refused launch in the same run changes nothing the user has not already been told.
    /// </summary>
    private bool _signInToastShown;

    /// <summary>
    /// RoRoRo's main window is the window in front (UI thread; pushed by <c>MainWindow</c> on Activated and
    /// Deactivated). False until the window says otherwise, which is the direction that shows the balloon.
    /// </summary>
    private bool _mainWindowActive;

    /// <summary>Wait after an attach before the one log read; the refusal is logged within about half a second of a client's start.</summary>
    internal static readonly TimeSpan SignInCheckDelayAfterAttach = TimeSpan.FromSeconds(10);

    /// <summary>A client that quit sooner than this is read at exit when its attach check has not run.</summary>
    internal static readonly TimeSpan SignInShortExit = TimeSpan.FromSeconds(60);

    /// <summary>Slack before the dispatch when matching a log file's creation time.</summary>
    internal static readonly TimeSpan SignInLogSlack = TimeSpan.FromSeconds(5);

    /// <summary>How long the reset waits for its relaunch to be read before it gives the line back.</summary>
    internal static readonly TimeSpan SignInResetRelaunchWait = TimeSpan.FromSeconds(120);

    /// <summary>Waits before the post-attach read. Test seam: tests return a completed task so nothing sleeps.</summary>
    internal Func<TimeSpan, Task> SignInCheckDelay { get; set; } = Task.Delay;

    /// <summary>Waits for the reset's relaunch to attach and be read. Test seam, like <see cref="SignInCheckDelay"/>.</summary>
    internal Func<TimeSpan, Task> SignInResetRelaunchDelay { get; set; } = Task.Delay;

    /// <summary>
    /// Reads Roblox's logs created in [from, to] for the refusal; returns whether it was found and the body
    /// size on the matched line. Test seam; production reads Roblox's log folder. Off the UI thread.
    /// </summary>
    internal Func<DateTimeOffset, DateTimeOffset, (bool Refused, int? BodySize)> RefusedSignInLogCheck { get; set; } =
        (from, to) => (RefusedSignIn.FindRefusedBodySize(SignInLogDirectory, from, to, out var size), size);

    /// <summary>Roblox's client log folder for the sign-in read. The test host points it at an empty folder so no test reads the real one.</summary>
    internal static string SignInLogDirectory { get; set; } = StaleTrayHandoff.DefaultLogDirectory;

    /// <summary>
    /// Where client log excerpts go (1.46). Null means <see cref="ClientLogExcerpts.DefaultFolder"/>, in the
    /// RoRoRo data folder. Tests point it at a temp folder (AppStorageTestIsolation), so no test writes the
    /// real data folder.
    /// </summary>
    internal static string? ClientLogExcerptFolder { get; set; }

    /// <summary>
    /// Follows each tracked client's own Roblox log past the 64 KB the sign-in read stops at, binds it to its
    /// account and keeps one state per account in memory: a join refused behind Roblox's human check, the
    /// check on screen, a drop with Roblox's code (Roadmap Now 1; spec
    /// <c>docs/superpowers/specs/2026-12-10-say-why-not-landed-design.md</c>). It is told about attaches and
    /// exits from <see cref="OnProcessAttached"/> and <see cref="OnProcessExited"/> and reads on its own loop,
    /// from the same folder seam as the sign-in read, so the test host never reads the real one. A launch may
    /// read its state from memory; it never waits on a read (<c>NoFeedInLaunchPathFenceTests</c>). Nothing
    /// shows the state yet: the row, the alert and the hold are later items of that spec.
    /// </summary>
    internal ClientLogWatch ClientLogs { get; private set; } = null!;

    /// <summary>
    /// The reset itself: ends every Roblox client, sets the saved sign-in aside. Test seam; production runs
    /// <see cref="RobloxSignInReset"/> on this view model's stopper and probe. Off the UI thread.
    /// </summary>
    internal Func<Task<SignInResetResult>> SignInResetRun { get; set; } = null!;

    /// <summary>
    /// The reset that leaves games open: account, the refused client's pid, and whether that pid is still the
    /// account's tracked client. Tests replace it. The default is <see cref="RobloxSignInReset.ResetLeavingOtherClientsAsync"/>.
    /// </summary>
    internal Func<Guid, int, bool, Task<SignInResetResult>> SignInGentleResetRun { get; set; } = null!;

    /// <summary>The reset that leaves games open has been used since the last launch that passed sign-in.</summary>
    internal bool SignInGentleSpent => _signInGentleSpent;

    /// <summary>The last sign-in check, for tests to await. Null until an attach or short exit schedules one.</summary>
    internal Task? SignInCheckTask { get; private set; }

    /// <summary>The last recount of open games for the reset button, for tests to await.</summary>
    internal Task? SignInOpenGamesTask { get; private set; }

    /// <summary>The reset button's command: one click, one reset, one launch. See <see cref="ResetSignInAsync"/>.</summary>
    public ICommand ResetSignInCommand { get; private set; } = null!;

    /// <summary>Something about the refused sign-in is on the line (the reset's own Info sentence is not a refusal).</summary>
    internal bool SignInRefusedShowing => _signInState is not (SignInLineState.None or SignInLineState.Reset);

    internal SignInLineState SignInState => _signInState;

    /// <summary>The reset has been latched off by a second refusal.</summary>
    internal bool SignInResetLatched => _signInResetLatched;

    /// <summary>Windowed Roblox clients the button's label currently counts.</summary>
    internal int SignInOpenGames => _signInOpenGames;

    private void InitSignInReset()
    {
        SignInResetRun = () => new RobloxSignInReset(_instanceStopper, _runningProbe, log: _log).ResetAsync();
        SignInGentleResetRun = (accountId, pid, endTracked) =>
            new RobloxSignInReset(_instanceStopper, _runningProbe, log: _log).ResetLeavingOtherClientsAsync(accountId, pid, endTracked);
        ResetSignInCommand = new RelayCommand(ResetSignInAsync);
        EnableAutoResetSignInCommand = new RelayCommand(EnableAutoResetSignInAsync);
    }

    /// <summary>The Info sentence's button: turns the automatic reset on and removes itself. See <see cref="EnableAutoResetSignInAsync"/>.</summary>
    public ICommand EnableAutoResetSignInCommand { get; private set; } = null!;

    /// <summary>The last automatic reset, for tests to await. Null until one is started.</summary>
    internal Task? SignInAutoResetTask { get; private set; }

    /// <summary>Reads the automatic-reset setting. Off the UI thread; an unreadable setting is off.</summary>
    private bool ReadAutoResetSignInSetting()
    {
        try
        {
            return _settings.GetAutoResetRobloxSignInAsync().GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            _log.LogDebug(ex, "Reading the automatic sign-in reset setting failed; treating it as off.");
            return false;
        }
    }

    /// <summary>
    /// "Do this automatically next time": writes the setting through <see cref="IAppSettings"/> and takes the button off the
    /// line. The sentence stays until the next launch dispatch. A failed write leaves the button. UI thread.
    /// </summary>
    internal async Task EnableAutoResetSignInAsync()
    {
        if (!_signInOptInOffered)
        {
            return;
        }

        try
        {
            await _settings.SetAutoResetRobloxSignInAsync(true).ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Saving the automatic sign-in reset setting failed; the button stays.");
            return;
        }

        _log.LogInformation("The automatic Roblox sign-in reset was turned on from the line's button.");
        _signInOptInOffered = false;
        RecomputeRobloxLine();
    }

    /// <summary>Called at dispatch: notes the time and the target, logs the stored file's metadata, and clears what the last launch left. Cannot throw, never awaits.</summary>
    private void RecordSignInDispatch(Guid accountId, LaunchTarget target)
    {
        var afterReset = _signInResetRelaunchAccount == accountId;
        if (afterReset)
        {
            _signInResetRelaunchAccount = null;
        }

        _signInLaunches[accountId] = new SignInRecord(DateTimeOffset.UtcNow, target, afterReset);
        var facts = StoredSignInFile.ReadFacts(StoredSignInFile.DefaultPath);
        _log.LogInformation(
            "Stored sign-in file at launch dispatch: id={Id} exists={Exists} length={Length} lastWriteUtc={LastWriteUtc:O}",
            accountId, facts.Exists, facts.Length, facts.LastWriteUtc);

        // The reset's own sentence and the two "nothing was reset" sentences describe the last attempt; a new
        // launch ends them. A refusal that stands is read again by this launch's check.
        if (_signInState is SignInLineState.Reset or SignInLineState.ClientsStillRunning or SignInLineState.FileBusy)
        {
            _ui.Invoke(() =>
            {
                if (_signInState is SignInLineState.Reset or SignInLineState.ClientsStillRunning or SignInLineState.FileBusy)
                {
                    ApplySignInState(SignInLineState.None);
                }
            });
        }
    }

    private void ScheduleSignInCheckAfterAttach(RobloxProcessEventArgs e)
    {
        var record = _signInLaunches.GetOrAdd(e.AccountId, _ => new SignInRecord(e.OccurredAtUtc - TimeSpan.FromSeconds(30)));
        var delay = SignInCheckDelay;
        SignInCheckTask = Task.Run(async () =>
        {
            try
            {
                await delay(SignInCheckDelayAfterAttach).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _log.LogDebug(ex, "Sign-in check delay threw; skipping the check.");
                return;
            }

            RunSignInCheck(e, record, clearWhenNone: true);
        });

        ScheduleSignInOpenGamesRefresh();
    }

    private void CheckSignInAtShortExit(RobloxProcessEventArgs e)
    {
        ScheduleSignInOpenGamesRefresh();

        if (e.Superseded || e.Uptime is not { } up || up < TimeSpan.Zero || up >= SignInShortExit)
        {
            return;
        }

        if (!_signInLaunches.TryGetValue(e.AccountId, out var record))
        {
            return;
        }

        SignInCheckTask = Task.Run(() => RunSignInCheck(e, record, clearWhenNone: false));
    }

    private void RunSignInCheck(RobloxProcessEventArgs e, SignInRecord record, bool clearWhenNone)
    {
        if (!record.TryClaim())
        {
            return;
        }

        bool refused;
        int? bodySize;
        try
        {
            (refused, bodySize) = RefusedSignInLogCheck(record.DispatchedAt - SignInLogSlack, DateTimeOffset.UtcNow);
        }
        catch (Exception ex)
        {
            _log.LogDebug(ex, "Sign-in log check threw; treating it as no match.");
            if (record.AfterReset)
            {
                _ui.Invoke(() => EndSignInResetWithoutAnAnswer(e.AccountId, "the check threw"));
            }

            return;
        }

        if (!refused)
        {
            if (record.AfterReset)
            {
                // The launch the reset made: signed in (attach check) or gone with no refusal in its log (exit check).
                var autoResetOn = clearWhenNone && ReadAutoResetSignInSetting();
                _ui.Invoke(() =>
                {
                    if (clearWhenNone)
                    {
                        _signInResetLatched = false;
                        _signInAutoResetRan = false;
                        _signInGentleSpent = false;
                        _signInLastResetWasGentle = false;
                        _signInToastShown = false;
                        _signInOptInOffered = !_signInResetWasAutomatic && !autoResetOn;
                        _log.LogInformation("Sign-in reset worked: the relaunch of {AccountId} passed sign-in.", e.AccountId);
                        ApplySignInState(SignInLineState.Reset, e.AccountId);
                    }
                    else
                    {
                        EndSignInResetWithoutAnAnswer(e.AccountId, "the client quit before it could be read as signed in");
                    }
                });
            }
            else if (clearWhenNone)
            {
                // A launch passed sign-in: the refusal is over, and a reset may be offered again.
                _ui.Invoke(() =>
                {
                    _signInResetLatched = false;
                    _signInAutoResetRan = false;
                    _signInGentleSpent = false;
                    _signInLastResetWasGentle = false;
                    _signInToastShown = false;
                    ApplySignInState(SignInLineState.None, accountId: e.AccountId);
                });
            }

            return;
        }

        var facts = StoredSignInFile.ReadFacts(StoredSignInFile.DefaultPath);
        _log.LogWarning(
            "Roblox refused the sign-in for account {AccountId} (pid {Pid}): the client's log shows a 403 on the ticket redeem, body {BodySize} bytes. Stored sign-in file: exists={Exists} length={Length} lastWriteUtc={LastWriteUtc:O}.",
            e.AccountId, e.Pid, bodySize?.ToString() ?? "unknown", facts.Exists, facts.Length, facts.LastWriteUtc);

        // What the button will count: windowed clients, not the refused launch's own (it may sit behind Roblox's dialog).
        var openGames = CountOpenGames(e.Pid);
        var automaticOk = !record.AfterReset && openGames == 0 && ReadAutoResetSignInSetting();
        _ui.Invoke(() =>
        {
            _signInRefusedAccount = e.AccountId;
            _signInRefusedPid = e.Pid;
            _signInRefusedTarget = record.Target;
            _signInOpenGames = openGames;
            if (record.AfterReset && _signInLastResetWasGentle)
            {
                // The reset that left the games open did not clear it. Not the end: the reset that closes every
                // Roblox window is still untried, so the button stays and now names what it will close.
                _signInLastResetWasGentle = false;
                _log.LogWarning(
                    "Sign-in reset with the other clients left running did not clear Roblox's refusal for {AccountId}; {Windows} Roblox window(s) open. The reset that closes them is offered.",
                    e.AccountId, openGames);
                ApplySignInState(SignInLineState.Refused, accountId: e.AccountId);
            }
            else if (record.AfterReset)
            {
                // The reset did not clear it: no more resets until a launch passes or the app restarts.
                _signInResetLatched = true;
                _log.LogWarning("Sign-in reset did not clear Roblox's refusal for {AccountId}; no further reset is offered.", e.AccountId);
                ApplySignInState(SignInLineState.StillRefused, accountId: e.AccountId);
            }
            else
            {
                ApplySignInState(_signInResetLatched ? SignInLineState.StillRefused : SignInLineState.Refused, accountId: e.AccountId);

                // The setting is on, no game window is open (counted just now from the process list), nothing has been
                // reset since the last launch that passed sign-in: run what the button runs, without the click.
                if (automaticOk && !_signInResetLatched && !_signInResetBusy && !_signInAutoResetRan
                    && _signInState == SignInLineState.Refused)
                {
                    _log.LogInformation(
                        "Sign-in reset will run automatically for {AccountId}: the setting is on and no Roblox game window is open.", e.AccountId);
                    SignInAutoResetTask = ResetSignInCoreAsync(automatic: true);
                }
                else if (_signInState == SignInLineState.Refused && !_signInResetBusy)
                {
                    // The line is asking for a click, and the window it is in is usually behind Roblox's own
                    // "Error Code: 403" box. Say where the fix is, once.
                    ShowSignInRefusedToastOnce(e.AccountId);
                }
            }
        });
    }

    /// <summary>
    /// UI thread. The one balloon for a refused sign-in the line is asking the user to act on: it says what the
    /// line says and names the button, and a click on it brings the main window forward on the refused account's
    /// row. Not shown while RoRoRo's main window is the window in front (the line is already in view), and not
    /// shown twice in one refusal run.
    /// <para>
    /// It does NOT go through <c>AlertDispatcher</c>, on purpose and with a cost. It is the answer to a launch
    /// made seconds ago, not news about an account nobody is watching, so it has no destinations to route to and
    /// its cadence is this method's own once-per-run flag. The cost: the per-account mute and the destination
    /// ticks do not reach it. The sound does follow the alert sound setting, because the balloon's show path
    /// plays it. <c>SignInToastTests.ShowToastHasExactlyThreeCallers</c> holds the count, so a
    /// fourth caller has to answer the same question here.
    /// </para>
    /// </summary>
    private void ShowSignInRefusedToastOnce(Guid accountId)
    {
        if (_signInToastShown || _mainWindowActive)
        {
            return;
        }

        _signInToastShown = true;
        try
        {
            _tray.ShowToast(
                Loc.Get("SignInToast_Title"),
                Loc.Format("SignInToast_Body", Loc.Get("RobloxLine_SignInResetAction")),
                accountId);
            _log.LogInformation("Sign-in refusal: the balloon that points at the reset button was shown for {AccountId}.", accountId);
        }
        catch (Exception ex)
        {
            _log.LogDebug(ex, "The sign-in refusal balloon could not be shown; the line still says it.");
        }
    }

    /// <summary>UI thread. Pushed by <c>MainWindow</c>: whether RoRoRo's main window is the window in front.</summary>
    internal void SetMainWindowActive(bool active) => _mainWindowActive = active;

    /// <summary>UI thread. The reset's relaunch ended with no refusal on record and no sign-in seen: give the line back.</summary>
    private void EndSignInResetWithoutAnAnswer(Guid accountId, string why)
    {
        if (_signInState != SignInLineState.Resetting)
        {
            return;
        }

        _log.LogWarning("Sign-in reset: no answer for the relaunch of {AccountId} ({Why}); clearing the notice.", accountId, why);
        ApplySignInState(SignInLineState.None);
    }

    /// <summary>
    /// Windowed Roblox clients now running, excluding <paramref name="excludePid"/> (the refused launch's own
    /// client, which may still be alive behind Roblox's error dialog). From the process list, never presence:
    /// a game a phone is in is not a window here. Windowless clients are tray clients and are not counted.
    /// Off the UI thread; a probe failure counts as none.
    /// </summary>
    private int CountOpenGames(int excludePid)
    {
        try
        {
            return _runningProbe.GetRunningPlayers().Count(p => p.HasWindow && p.Pid != excludePid);
        }
        catch (Exception ex)
        {
            _log.LogDebug(ex, "Counting open Roblox windows for the sign-in reset failed; counting none.");
            return 0;
        }
    }

    /// <summary>Recounts the open games when the button is showing, so its label follows every attach and exit.</summary>
    private void ScheduleSignInOpenGamesRefresh()
    {
        if (_signInState is not (SignInLineState.Refused or SignInLineState.ClientsStillRunning or SignInLineState.FileBusy))
        {
            return;
        }

        var excludePid = _signInRefusedPid;
        SignInOpenGamesTask = Task.Run(() =>
        {
            var count = CountOpenGames(excludePid);
            _ui.Invoke(() =>
            {
                if (count != _signInOpenGames && _signInState is SignInLineState.Refused or SignInLineState.ClientsStillRunning or SignInLineState.FileBusy)
                {
                    _signInOpenGames = count;
                    RecomputeRobloxLine();
                }
            });
        });
    }

    /// <summary>
    /// UI thread. Moves the sign-in notice to <paramref name="state"/>: the notice and the refused account's row
    /// text move together. <paramref name="accountId"/> is the account whose launch the state is about.
    /// </summary>
    private void ApplySignInState(SignInLineState state, Guid? accountId = null)
    {
        var rowText = Loc.Get("Shell_Status_SignInRefused");
        if (state != SignInLineState.Resetting)
        {
            // A launch refused while the reset ran said so on its row; the reset is over.
            var resettingText = Loc.Get("RobloxLine_SignInResetting");
            foreach (var row in Accounts.Where(a => a.StatusText == resettingText))
            {
                row.StatusText = string.Empty;
            }
        }

        var refusedRow = Accounts.FirstOrDefault(a => a.Id == (accountId ?? _signInRefusedAccount));
        switch (state)
        {
            case SignInLineState.Refused:
            case SignInLineState.StillRefused:
            case SignInLineState.ClientsStillRunning:
            case SignInLineState.FileBusy:
                if (refusedRow is not null && state is SignInLineState.Refused or SignInLineState.StillRefused)
                {
                    refusedRow.StatusText = rowText;
                }

                break;
            case SignInLineState.None:
            case SignInLineState.Reset:
                foreach (var row in Accounts.Where(a => a.Id == _signInRefusedAccount || a.Id == accountId))
                {
                    if (row.StatusText == rowText)
                    {
                        row.StatusText = string.Empty;
                    }
                }

                break;
        }

        if (state != SignInLineState.Reset)
        {
            _signInOptInOffered = false;
        }

        _signInNamedAccount = accountId;
        _signInState = state;
        RecomputeRobloxLine();
    }

    /// <summary>The account the line's sentence names, by id (see <see cref="RenderNames"/>).</summary>
    private Guid? _signInNamedAccount;

    /// <summary>
    /// The reset button (1.43.1). One click: ends every Roblox client, sets Roblox's saved sign-in aside, launches the
    /// refused account again with the target it had, and lets the sign-in check read that launch. The button names its
    /// cost ("Close 3 Roblox windows and reset"), so the click is the consent and nothing asks again, unless more
    /// windows are open than the label showed: then nothing is closed and the label is refreshed. One at a time;
    /// after a reset whose relaunch was refused again, nothing runs until a launch passes sign-in or the app restarts.
    /// UI thread.
    /// </summary>
    internal Task ResetSignInAsync() => ResetSignInCoreAsync(automatic: false);

    /// <summary>
    /// The one reset, clicked or automatic. A click is guarded by the label's count of windows (more now than shown stops
    /// it); the automatic run is guarded by there being none at all when it starts, so a game that opened since the
    /// refusal was recognised stops it and leaves the notice with its button.
    /// </summary>
    private async Task ResetSignInCoreAsync(bool automatic)
    {
        if (automatic && IsUpdatingRoblox)
        {
            // Waited out before anything is closed or renamed, so the notice keeps its button and a person's
            // own launches are not refused as "resetting" for the length of the update.
            await WaitForRobloxUpdateToEndAsync("the automatic sign-in reset").ConfigureAwait(true);
            if (_signInAutoResetRan)
            {
                return;
            }
        }

        if (_signInResetBusy || _signInResetLatched
            || _signInState is not (SignInLineState.Refused or SignInLineState.ClientsStillRunning or SignInLineState.FileBusy))
        {
            return;
        }

        _signInResetBusy = true;
        try
        {
            var accountId = _signInRefusedAccount;
            var target = _signInRefusedTarget;
            var excludePid = _signInRefusedPid;

            // The consent was the label's count. More windows now means the user did not agree to those.
            var now = await Task.Run(() => CountOpenGames(excludePid)).ConfigureAwait(true);
            if (automatic && now > 0)
            {
                _log.LogInformation("Automatic sign-in reset not run: {Now} Roblox window(s) opened since the refusal was recognised. The button stays.", now);
                _signInOpenGames = now;
                RecomputeRobloxLine();
                return;
            }

            // With a game open and the gentle reset untried, a click ends the refused client only: nothing the label
            // would have had to count. Otherwise the click closes every Roblox window, and the label's count is the consent.
            var gentle = !automatic && !_signInGentleSpent && now > 0;
            if (!automatic && !gentle && now > _signInOpenGames)
            {
                _log.LogInformation("Sign-in reset not run: {Now} Roblox window(s) are open, the button said {Shown}. Label refreshed.", now, _signInOpenGames);
                _signInOpenGames = now;
                RecomputeRobloxLine();
                return;
            }

            var generation = ++_signInResetGeneration;
            _signInResetWasAutomatic = automatic;
            _signInOptInOffered = false;
            if (automatic)
            {
                _signInAutoResetRan = true;
            }

            if (gentle)
            {
                _log.LogInformation(
                    "Sign-in reset started for {AccountId}; only the refused client closes, {Windows} Roblox window(s) stay open. Automatic: False.",
                    accountId, now);
            }
            else
            {
                _log.LogInformation("Sign-in reset started for {AccountId}; {Windows} Roblox window(s) will close. Automatic: {Automatic}.", accountId, now, automatic);
            }

            _signInLastResetWasGentle = false;
            ApplySignInState(SignInLineState.Resetting);

            SignInResetResult result;
            try
            {
                if (gentle)
                {
                    // One client is ended, the refused account's own: only that exit is expected.
                    ExpectClose(accountId);
                    var endTracked = _processTracker.Attached.TryGetValue(accountId, out var tracked) && tracked.Pid == excludePid;
                    var gentleRun = SignInGentleResetRun;
                    result = await Task.Run(() => gentleRun(accountId, excludePid, endTracked)).ConfigureAwait(true);
                    if (result is SignInResetResult.Reset or SignInResetResult.ResetFileAbsent)
                    {
                        // The file was set aside with games open: that try is used, whatever the relaunch shows.
                        _signInGentleSpent = true;
                        _signInLastResetWasGentle = true;
                    }
                }
                else
                {
                    // Stop all really does close them all at once: none of these exits is a drop-out to alert on.
                    ExpectCloseForAll();
                    ExpectCloseForAllObserved?.Invoke();
                    var run = SignInResetRun;
                    result = await Task.Run(() => run()).ConfigureAwait(true);
                }
            }
            catch (Exception ex)
            {
                _log.LogWarning(ex, "Sign-in reset threw; nothing was reset.");
                result = SignInResetResult.RenameFailed;
            }

            switch (result)
            {
                case SignInResetResult.ClientsStillRunning:
                    ApplySignInState(SignInLineState.ClientsStillRunning);
                    _signInOpenGames = await Task.Run(() => CountOpenGames(excludePid)).ConfigureAwait(true);
                    RecomputeRobloxLine();
                    return;
                case SignInResetResult.RenameFailed:
                    ApplySignInState(SignInLineState.FileBusy);
                    _signInOpenGames = await Task.Run(() => CountOpenGames(excludePid)).ConfigureAwait(true);
                    RecomputeRobloxLine();
                    return;
            }

            var row = AccountsSnapshot.FirstOrDefault(a => a.Id == accountId);
            if (row is null || target is null)
            {
                _log.LogWarning("Sign-in reset: the refused account {AccountId} is gone or its launch target is unknown; nothing to launch again.", accountId);
                ApplySignInState(SignInLineState.None);
                return;
            }

            if (automatic && IsUpdatingRoblox)
            {
                // An update that started while the file was being set aside: the relaunch is nobody's click.
                await WaitForRobloxUpdateToEndAsync("the sign-in reset's relaunch").ConfigureAwait(true);
            }

            // The relaunch goes through the one launch path: stamp, fresh tray client, everything. Its dispatch
            // marks its record, and the ordinary post-attach check decides how the reset went.
            _signInResetRelaunchAccount = accountId;
            int launched;
            try
            {
                // The automatic reset has nobody to ask; a clicked one does.
                launched = await LaunchAccountAsync(row, automatic ? OneWindowMode.Refuse : OneWindowMode.Ask, target,
                    fromSignInReset: true).ConfigureAwait(true);
            }
            catch (Exception ex)
            {
                _log.LogWarning(ex, "Sign-in reset: the launch after the reset threw.");
                launched = 0;
            }

            if (launched == 0)
            {
                _signInResetRelaunchAccount = null;
                _log.LogWarning("Sign-in reset: the launch of {AccountId} after the reset did not start; clearing the notice.", accountId);
                ApplySignInState(SignInLineState.None);
                return;
            }

            // A relaunch that never attaches would leave "Resetting" up for good.
            var wait = SignInResetRelaunchDelay;
            _ = Task.Run(async () =>
            {
                try { await wait(SignInResetRelaunchWait).ConfigureAwait(false); }
                catch (Exception ex) { _log.LogDebug(ex, "Sign-in reset relaunch wait threw."); return; }

                _ui.Invoke(() =>
                {
                    if (_signInResetGeneration == generation && _signInState == SignInLineState.Resetting)
                    {
                        _log.LogWarning("Sign-in reset: the relaunch of {AccountId} was not read within {Seconds} s; clearing the notice.", accountId, (int)SignInResetRelaunchWait.TotalSeconds);
                        ApplySignInState(SignInLineState.None);
                    }
                });
            });
        }
        finally
        {
            _signInResetBusy = false;
        }
    }

    /// <summary>UI thread. Runs on every input of the line: contested, known issues, hold banner, accounts, compact, feeds, culture.</summary>
    private void RecomputeRobloxLine()
    {
        var signInName = _signInNamedAccount is { } named ? RenderNames([named]) : string.Empty;
        RobloxLine.Apply(RobloxNoticeResolver.Resolve(new RobloxLineInputs(
            ContestedText: _contestedBannerText,
            Status: _robloxStatus,
            KnownIssueText: _knownIssuesNotice?.NoticeText ?? string.Empty,
            // Asked at each draw: under a strap the strap manages Roblox's versions, so nothing is said.
            DriftText: _compatDrift is { } drift && !StrapHandlesLaunches() ? CoreMessageCatalog.For(drift) : string.Empty,
            Update: _robloxUpdateState,
            HoldBannerShowing: _robloxUpdating,
            HasMultipleAccounts: HasMultipleAccounts,
            Compact: _isCompact,
            StaleHandoff: _staleHandoff,
            StaleHandoffNames: StaleHandoffNames,
            SignIn: _signInState == SignInLineState.Reset && signInName.Length == 0 ? SignInLineState.None : _signInState,
            SignInAccountName: signInName,
            SignInResetAutomatic: _signInResetWasAutomatic,
            SignInOfferAutomatic: _signInOptInOffered,
            SignInOpenGames: _signInOpenGames,
            SignInGentleSpent: _signInGentleSpent,
            HandoffRefused: _handoffRefused,
            HandoffRefusedOwner: HandoffRefusedOwner)));
    }

    // === Update Roblox, on a click (2027-01-01) ===

    private Update.RobloxUpdateFlow? _robloxUpdateFlow;
    private Func<bool> _robloxInstalled = () => false;

    /// <summary>The Update Roblox control: the Roblox line, the Tools menu and the tray all run this.</summary>
    public ICommand UpdateRobloxCommand { get; private set; } = null!;

    /// <summary>The games-are-open question; tests replace it.</summary>
    internal Func<Update.UpdateRobloxAsk, Update.UpdateRobloxChoice> UpdateRobloxPrompt { get; set; }
        = Modals.UpdateRobloxChoiceWindow.Ask;

    /// <summary>The update-before-a-batch question; tests replace it.</summary>
    internal Func<Update.UpdateBeforeBatchChoice> UpdateBeforeBatchPrompt { get; set; }
        = Modals.UpdateBeforeBatchWindow.Ask;

    /// <summary>Null when no updater was injected (tests that do not exercise it).</summary>
    internal Update.RobloxUpdateFlow? RobloxUpdateFlow => _robloxUpdateFlow;

    /// <summary>True while Roblox's installer is being run and watched.</summary>
    public bool IsUpdatingRoblox => _robloxUpdateFlow?.IsUpdating == true;

    // Launches nobody clicked wait out an update (spec section 9). A person's click is not held.

    internal static readonly TimeSpan RobloxUpdateHoldPoll = TimeSpan.FromSeconds(1);

    /// <summary>Past the updater's own 5-minute cap, so only a stuck flag is ever given up on.</summary>
    internal static readonly TimeSpan RobloxUpdateHoldCap = TimeSpan.FromMinutes(6);

    private bool _rejoinHeldForUpdateLogged;

    /// <summary>The wait between two looks at <see cref="IsUpdatingRoblox"/>; tests do not sleep.</summary>
    internal Func<TimeSpan, Task> RobloxUpdateHoldDelay { get; set; } = d => Task.Delay(d);

    /// <summary>Poll until the update is over, or the cap: then the caller proceeds as it would have.</summary>
    private async Task WaitForRobloxUpdateToEndAsync(string what)
    {
        _log.LogInformation("Holding {What}: Roblox is updating.", what);
        for (var waited = TimeSpan.Zero; IsUpdatingRoblox && waited < RobloxUpdateHoldCap; waited += RobloxUpdateHoldPoll)
        {
            await RobloxUpdateHoldDelay(RobloxUpdateHoldPoll).ConfigureAwait(true);
        }

        _log.LogInformation("Released {What}: {Why}.", what, IsUpdatingRoblox ? "the wait for the update ran out" : "the update is over");
    }

    /// <summary>The words on the control: it reads as in progress from the click until the run is over.</summary>
    public string UpdateRobloxLabel => _robloxUpdateFlow?.IsRunning == true
        ? Loc.Get("Shell_RobloxUpdate_Progress")
        : Loc.Get("Shell_RobloxUpdate_MenuItem");

    /// <summary>Why the control is disabled, or null.</summary>
    public string? UpdateRobloxTooltip => UpdateRobloxUnavailable() switch
    {
        RobloxUpdateResult.StrapManaged => Loc.Get("Shell_RobloxUpdate_Tooltip_Strap"),
        RobloxUpdateResult.NotInstalled => Loc.Get("Shell_RobloxUpdate_Tooltip_NotInstalled"),
        _ => null,
    };

    internal bool CanUpdateRoblox
        => _robloxUpdateFlow is { IsRunning: false } && UpdateRobloxUnavailable() is null;

    private void InitRobloxUpdate(IRobloxUpdater? updater, Func<bool>? installed)
    {
        _robloxInstalled = installed ?? (() => new RobloxInstallerLocator().Find() is not null);
        if (updater is not null)
        {
            _robloxUpdateFlow = new Update.RobloxUpdateFlow(updater, new Update.RobloxUpdateHost(
                Unavailable: UpdateRobloxUnavailable,
                OpenGames: OpenGameWindows,
                RunningPids: () => _runningProbe.GetRunningPlayerPids(),
                StopAccount: id => StopAccountAsync(Accounts.FirstOrDefault(a => a.Id == id)),
                Ask: ask => UpdateRobloxPrompt(ask),
                Target: () => _robloxUpdateState is { Kind: RobloxUpdateKind.Pending, Direction: RobloxUpdateDirection.Newer } held
                    ? held.Latest
                    : null,
                InstalledVersion: () => RobloxVersionRead(),
                Say: text => _ui.Invoke(() => StatusBanner = text),
                Finished: OnRobloxUpdated,
                Changed: OnRobloxUpdateFlowChanged), _log);
        }

        UpdateRobloxCommand = new RelayCommand(RunRobloxUpdateAsync, () => CanUpdateRoblox);
    }

    /// <summary>Run the update as the control does. Null when nothing was started.</summary>
    internal Task<RobloxUpdateResult?> RunRobloxUpdateAsync()
        => _robloxUpdateFlow?.RunAsync() ?? Task.FromResult<RobloxUpdateResult?>(null);

    private RobloxUpdateResult? UpdateRobloxUnavailable()
    {
        if (_robloxUpdateFlow is null)
        {
            return null;
        }

        try
        {
            if (_bloxstrapDetector.IsStrapHandlingLaunches())
            {
                return RobloxUpdateResult.StrapManaged;
            }

            return _robloxInstalled() ? null : RobloxUpdateResult.NotInstalled;
        }
        catch (Exception ex)
        {
            // Unreadable is not "cannot": the updater asks both again and says what it found.
            _log.LogDebug(ex, "Reading whether Roblox can be updated here failed.");
            return null;
        }
    }

    /// <summary>The windowed Roblox clients, each named when RoRoRo launched it. Never the tray client.</summary>
    private IReadOnlyList<Update.OpenGame> OpenGameWindows()
    {
        var tracked = _processTracker.Attached.ToDictionary(p => p.Value.Pid, p => p.Key);
        return _runningProbe.GetRunningPlayers()
            .Where(p => p.HasWindow)
            .Select(p => tracked.TryGetValue(p.Pid, out var id) && Accounts.FirstOrDefault(a => a.Id == id) is { } row
                ? new Update.OpenGame(p.Pid, id, row.RenderName)
                : new Update.OpenGame(p.Pid, null, string.Empty))
            .ToList();
    }

    /// <summary>The held feed reading is older than the update: compare it again, from disk only.</summary>
    private void OnRobloxUpdated()
    {
        if (_robloxUpdateState.Latest is not { } latest)
        {
            return;
        }

        try
        {
            _robloxUpdateState = _updateProbe.CompareInstalledTo(latest);
            RecomputeRobloxLine();
        }
        catch (Exception ex)
        {
            _log.LogDebug(ex, "Comparing the installed Roblox after the update failed.");
        }
    }

    private void OnRobloxUpdateFlowChanged() => _ui.Invoke(() =>
    {
        if (!IsUpdatingRoblox)
        {
            _rejoinHeldForUpdateLogged = false; // the next update logs its own hold
        }

        OnPropertyChanged(nameof(IsUpdatingRoblox));
        RefreshUpdateRobloxState();
        RelayCommand.RaiseCanExecuteChanged();
    });

    /// <summary>Re-read the control's words; also called when the Tools menu opens (a strap can arrive any time).</summary>
    internal void RefreshUpdateRobloxState()
    {
        OnPropertyChanged(nameof(UpdateRobloxLabel));
        OnPropertyChanged(nameof(UpdateRobloxTooltip));
    }

    // === The header's update button (2026-11-17) ===
    //
    // A Store install left running holds its update back, and a direct-download install stages one
    // that only lands on close; nothing in the window said either. UpdateAvailability knows which
    // case this is. This is only the face: visibility, words, and what the click does.

    private Updates.UpdateAvailability? _updateAvailability;

    /// <summary>
    /// Set once by the App at startup, like <see cref="KnownIssuesNotice"/>; null in tests that do not
    /// exercise it (no update, no button). The service raises Changed on any thread, so the notify
    /// goes through <c>_ui</c>.
    /// </summary>
    internal Updates.UpdateAvailability? UpdateAvailability
    {
        get => _updateAvailability;
        set
        {
            if (ReferenceEquals(_updateAvailability, value))
            {
                return;
            }

            if (_updateAvailability is not null)
            {
                _updateAvailability.Changed -= OnUpdateAvailabilityChanged;
            }

            _updateAvailability = value;
            if (_updateAvailability is not null)
            {
                _updateAvailability.Changed += OnUpdateAvailabilityChanged;
            }

            RaiseUpdateButtonChanged();
        }
    }

    private Updates.UpdateStatus UpdateStatus => _updateAvailability?.Current ?? Updates.UpdateStatus.None;

    public bool UpdateButtonVisible => UpdateStatus.Kind != Updates.UpdateKind.None;

    public string UpdateButtonLabel => UpdateStatus.Kind == Updates.UpdateKind.Staged
        ? Loc.Get("MainWindow_UpdateQuitToUpdate")
        : Loc.Get("MainWindow_UpdateAvailable");

    /// <summary>Says what the click does: opens the Store page, or quits so the staged update installs.</summary>
    public string UpdateButtonTooltip => UpdateStatus switch
    {
        { Kind: Updates.UpdateKind.Store } => Loc.Get("MainWindow_UpdateStoreTooltip"),
        { Kind: Updates.UpdateKind.Staged, Version: { Length: > 0 } version } => Loc.Format("MainWindow_UpdateStagedTooltip", version),
        { Kind: Updates.UpdateKind.Staged } => Loc.Get("MainWindow_UpdateStagedTooltipNoVersion"),
        _ => string.Empty,
    };

    public ICommand UpdateButtonCommand { get; }

    private void RunUpdateButton()
    {
        switch (UpdateStatus.Kind)
        {
            case Updates.UpdateKind.Store:
                // Opens the Store's page for RoRoRo. It does not install in place: a running packaged
                // desktop app's behaviour under an in-place install is not something we have measured.
                _shellOpener.Open(Updates.UpdateAvailability.StoreListingUri);
                break;
            case Updates.UpdateKind.Staged:
                // The normal quit (the tray's Quit): the staged package applies when the process exits.
                // No restart, on purpose; the person chose to quit.
                QuitApplication();
                break;
        }
    }

    private void OnUpdateAvailabilityChanged(object? sender, EventArgs e) => _ui.Invoke(RaiseUpdateButtonChanged);

    private void RaiseUpdateButtonChanged()
    {
        OnPropertyChanged(nameof(UpdateButtonVisible));
        OnPropertyChanged(nameof(UpdateButtonLabel));
        OnPropertyChanged(nameof(UpdateButtonTooltip));
    }

    // === The header's plugin-update button (1.45) ===
    //
    // A plugin's newer version is learned by the scheduler's daily read and kept in plugin-updates.json. This is
    // only the face of that file: shown while at least one installed plugin's stored outcome is "newer", worded
    // for one or several, and a click opens the Plugins window. No balloon and no alert, on purpose. Built like
    // the update button above: the service raises Changed on any thread, the view model marshals through _ui.

    private ROROROblox.App.Plugins.IPluginUpdateNotices? _pluginUpdateNotices;
    private IReadOnlyList<ROROROblox.App.Plugins.PluginUpdateNotice> _pluginUpdateList = [];

    /// <summary>
    /// Set once by the App at startup; null in tests that do not exercise it (no notices, no button). Setting it
    /// reads the current notices once, off the UI thread; nothing in a launch path awaits it.
    /// </summary>
    internal ROROROblox.App.Plugins.IPluginUpdateNotices? PluginUpdateNotices
    {
        get => _pluginUpdateNotices;
        set
        {
            if (ReferenceEquals(_pluginUpdateNotices, value))
            {
                return;
            }

            if (_pluginUpdateNotices is not null)
            {
                _pluginUpdateNotices.Changed -= OnPluginUpdateNoticesChanged;
            }

            _pluginUpdateNotices = value;
            if (_pluginUpdateNotices is not null)
            {
                _pluginUpdateNotices.Changed += OnPluginUpdateNoticesChanged;
            }

            _ = RefreshPluginUpdateNoticesAsync();
        }
    }

    /// <summary>
    /// How RoRoRo learns of a plugin's newer version. The shipped constant by default; a test (or the click-only
    /// fallback) sets it. In <see cref="ROROROblox.App.Plugins.PluginUpdateCheckMode.OnRequest"/> the header
    /// button never shows, even with a <c>newer</c> row stored (design section 7).
    /// </summary>
    internal ROROROblox.App.Plugins.PluginUpdateCheckMode PluginUpdateMode { get; set; } = ROROROblox.App.Plugins.PluginUpdateCheck.Mode;

    public bool PluginUpdateButtonVisible =>
        ROROROblox.App.Plugins.PluginUpdateCheck.ShowsHeaderButton(PluginUpdateMode) && _pluginUpdateList.Count > 0;

    public string PluginUpdateButtonLabel => Loc.Plural("MainWindow_PluginUpdate", _pluginUpdateList.Count);

    /// <summary>One line per plugin: "RoRoRo Ur Task 0.13.1 is out. You have 0.13.0."</summary>
    public string PluginUpdateButtonTooltip => string.Join(
        "\n",
        _pluginUpdateList.Select(n => Loc.Format("MainWindow_PluginUpdateTooltipLine", n.Name, n.NewVersion, n.InstalledVersion)));

    private void OnPluginUpdateNoticesChanged(object? sender, EventArgs e) => _ = RefreshPluginUpdateNoticesAsync();

    /// <summary>Reads the notices and pushes them to the button. A failed read keeps what the button showed.</summary>
    internal async Task RefreshPluginUpdateNoticesAsync()
    {
        var source = _pluginUpdateNotices;
        if (source is null)
        {
            return;
        }

        IReadOnlyList<ROROROblox.App.Plugins.PluginUpdateNotice> list;
        try
        {
            list = await source.GetAsync().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _log?.LogDebug(ex, "The plugin update notices could not be read.");
            return;
        }

        _ui.Invoke(() =>
        {
            _pluginUpdateList = list;
            OnPropertyChanged(nameof(PluginUpdateButtonVisible));
            OnPropertyChanged(nameof(PluginUpdateButtonLabel));
            OnPropertyChanged(nameof(PluginUpdateButtonTooltip));
        });
    }

    // === The one-time rating ask (2026-11-10) ===
    //
    // 6,501 installs and 20 ratings, and nothing in the app had ever invited one. The rule is in
    // Core.RatingAsk (a Store install, three separate days with an attached launch, asked once).
    // The part that lives here is WHEN it may appear: only when the ask is handed over at startup,
    // never when a launch attaches. A launch that makes the third day records it and says
    // nothing; the line is there the next time RoRoRo starts.

    private Core.RatingAsk? _ratingAsk;
    private string _ratingAskText = string.Empty;

    /// <summary>Set once by the App at startup, the same way <see cref="KnownIssuesNotice"/> is.</summary>
    public Core.RatingAsk? RatingAsk
    {
        get => _ratingAsk;
        set
        {
            _ratingAsk = value;
            RefreshStartupNotices();
        }
    }

    // === The crash notice (2026-11-10) ===
    //
    // last-exit.json has recorded how the previous session ended since v1.35, and the next start
    // only logged it: a crash was a window that vanished and then nothing. With no telemetry, a
    // support bundle the person chooses to send is the only way a crash reaches us, so a start
    // that follows a recorded crash says so and points at Diagnostics. Only a recorded crash
    // counts. "unknown" is a session nobody got to end (End Task, a Store update, a power cut),
    // and calling that a crash would put this in front of everyone after every Store update.

    private Core.Diagnostics.LastExit? _previousExit;
    private bool _crashedLastTime;
    private string _crashNoticeText = string.Empty;

    /// <summary>How the previous session ended. Set once by the App at startup.</summary>
    public Core.Diagnostics.LastExit? PreviousExit
    {
        get => _previousExit;
        set
        {
            _previousExit = value;
            _crashedLastTime = value?.Reason == Core.Diagnostics.LastExitRecorder.Crash;
            CrashNoticeText = _crashedLastTime ? Loc.Get("MainWindow_CrashNotice") : string.Empty;
            RefreshStartupNotices();
        }
    }

    /// <summary>The crash row's text; empty collapses the row, like the other rows of the strip.</summary>
    public string CrashNoticeText
    {
        get => _crashNoticeText;
        private set
        {
            if (_crashNoticeText == value) return;
            _crashNoticeText = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// The two notices a start can open with. A start that reports a crash does not also ask for a
    /// rating, whichever order the App hands them over in, and dismissing the crash notice does not
    /// bring the ask back in the same session. The ask is not answered, so a later start shows it.
    /// </summary>
    private void RefreshStartupNotices()
    {
        RatingAskText = !_crashedLastTime && _ratingAsk?.ShouldAsk == true
            ? Loc.Get("MainWindow_RatingAsk")
            : string.Empty;
    }

    /// <summary>The rating row's text; empty collapses the row, like the other rows of the strip.</summary>
    public string RatingAskText
    {
        get => _ratingAskText;
        private set
        {
            if (_ratingAskText == value) return;
            _ratingAskText = value;
            OnPropertyChanged();
        }
    }

    private void AnswerRatingAsk(Core.RatingAnswer answer)
    {
        if (answer == Core.RatingAnswer.Rated)
        {
            _shellOpener.Open(Core.RatingAsk.StoreReviewUri);
        }

        _ratingAsk?.MarkAnswered(answer);
        RatingAskText = string.Empty;
    }

    private MultiInstanceState _multiInstanceState = MultiInstanceState.Off;

    /// <summary>False until the tray has reported once; until then <see cref="_multiInstanceState"/> is a placeholder.</summary>
    private bool _trayStatusKnown;

    /// <summary>
    /// The multi-instance readout in the main window's footer (F-018).
    /// <para>
    /// The product's core switch lived only in the tray's right-click menu, which Windows hides
    /// behind an overflow chevron on a default install — so the one thing RoRoRo exists to do had
    /// no indicator on the window the user actually looks at. This is state only: the switch itself
    /// stays in the tray, and <see cref="MultiInstanceTooltip"/> is what says so.
    /// </para>
    /// <para>
    /// Distinct from <see cref="ContestedBannerText"/>, which is about a specific failure — Roblox
    /// holding the lock first. This reports the ordinary state, including when nothing is wrong.
    /// </para>
    /// </summary>
    public string MultiInstanceSummary => MultiInstanceStatusLine.StatusBar(_multiInstanceState);

    /// <inheritdoc cref="MultiInstanceStatusLine.StatusBarTooltip"/>
    public string MultiInstanceTooltip => MultiInstanceStatusLine.StatusBarTooltip(_multiInstanceState);

    /// <summary>Drives the footer line's emphasis only — see <see cref="MultiInstanceStatusLine.IsHealthy"/>.</summary>
    public bool MultiInstanceIsHealthy => MultiInstanceStatusLine.IsHealthy(_multiInstanceState);

    /// <summary>
    /// True only for <see cref="MultiInstanceState.Error"/> — the footer renders that one at full
    /// strength and SemiBold.
    /// <para>
    /// Weight, not colour. A third foreground here would be a fifth status-colour site for
    /// <c>ThemedStatusColourTests</c> to govern, and invariant 1 puts identity in structure
    /// anyway: ON is white and regular, ERROR is white and heavier, OFF is muted. Three states,
    /// two existing brushes, no new token for a user theme to have to supply.
    /// </para>
    /// </summary>
    public bool MultiInstanceNeedsAttention => _multiInstanceState == MultiInstanceState.Error;

    /// <summary>
    /// Follows <see cref="ITrayService.StatusChanged"/>. Marshalled because at least one caller
    /// raises it off the UI thread (the MutexLost watcher), and a bound property written from a
    /// worker thread is the cross-thread exception this app has already paid for once.
    /// </summary>
    private void OnTrayStatusChanged(object? sender, MultiInstanceState state) => _ui.Invoke(() =>
    {
        _multiInstanceState = state;
        _trayStatusKnown = true;
        OnPropertyChanged(nameof(MultiInstanceSummary));
        OnPropertyChanged(nameof(MultiInstanceTooltip));
        OnPropertyChanged(nameof(MultiInstanceIsHealthy));
        OnPropertyChanged(nameof(MultiInstanceNeedsAttention));
    });

    private string _fpsCapWarningText = string.Empty;

    /// <summary>
    /// Non-empty when the accounts on screen do not all share one FPS cap — see
    /// <see cref="MultiInstanceCopy.FpsCapMismatchBanner"/>. Display only; it does not gate
    /// launching. The user chose this trade, so do not make them re-confirm it -- UNLESS the set
    /// of distinct caps changes to something they haven't acknowledged yet; see
    /// <see cref="_dismissedFpsCapSignature"/>.
    /// </summary>
    public string FpsCapWarningText
    {
        get => _fpsCapWarningText;
        private set => SetField(ref _fpsCapWarningText, value);
    }

    /// <summary>
    /// The signature (see <see cref="ComputeFpsCapSignature"/>) of the distinct FPS-cap set that
    /// was in effect the last time the user dismissed <see cref="FpsCapWarningText"/>, or
    /// <c>null</c> if nothing has been dismissed yet. Loaded once in <see cref="LoadAsync"/> (not
    /// the ctor's fire-and-forget pattern -- see the comment there) and updated in
    /// <see cref="DismissFpsCapWarningAsync"/>. This is intentionally a single value, not a set of
    /// every signature ever dismissed: only the MOST RECENT acknowledgement counts, matching the
    /// spec's "one signature" persistence shape.
    /// </summary>
    private string? _dismissedFpsCapSignature;

    /// <summary>
    /// Pure, order-independent, dedup canonicalization of a set of per-account FPS caps into a
    /// stable string signature -- e.g. two accounts capped at 45 and one uncapped always produces
    /// <c>"none,45"</c> regardless of row order or how many rows share a value. <c>null</c> (no
    /// cap set) is represented as the literal <c>"none"</c> token, distinct from any numeric
    /// value, because an uncapped account still contends over the shared settings file with a
    /// capped one -- "unset" is its own contending value, not an absence of one. Extracted as a
    /// static pure function (mirrors <see cref="ResolveLaunchTarget"/> / <see cref="AccountMatchesFilter"/>)
    /// so the canonicalization rule is unit-testable without a live VM.
    /// </summary>
    internal static string ComputeFpsCapSignature(IEnumerable<int?> caps)
    {
        var distinct = caps.Distinct().ToList();
        var parts = new List<string>(distinct.Count);
        if (distinct.Contains(null))
        {
            parts.Add("none");
        }
        parts.AddRange(distinct
            .Where(c => c.HasValue)
            .Select(c => c!.Value)
            .OrderBy(v => v)
            .Select(v => v.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        return string.Join(",", parts);
    }

    /// <summary>
    /// Recompute the mismatch warning. "Unset" counts as its own distinct value: a capped account
    /// and an uncapped one still contend over the same shared file. The banner shows only when
    /// there IS a mismatch AND the current cap-set signature differs from the last one the user
    /// dismissed -- so acknowledging today's mismatch doesn't silence a genuinely different one
    /// that shows up later.
    /// </summary>
    internal void RefreshFpsCapWarning()
    {
        var caps = Accounts.Select(a => a.FpsCap).ToList();
        if (caps.Distinct().Count() <= 1)
        {
            FpsCapWarningText = string.Empty;
            return;
        }

        var signature = ComputeFpsCapSignature(caps);
        FpsCapWarningText = signature == _dismissedFpsCapSignature
            ? string.Empty
            : MultiInstanceCopy.FpsCapMismatchBanner;
    }

    /// <summary>
    /// Dismiss handler for <see cref="DismissFpsCapWarningCommand"/> -- mirrors
    /// <see cref="DismissBloxstrapWarningAsync"/>'s shape. Records the CURRENT cap-set signature
    /// (not a boolean) so a later change to a genuinely different set re-surfaces the banner, and
    /// a later return to this exact set stays quiet.
    /// </summary>
    private async Task DismissFpsCapWarningAsync()
    {
        var signature = ComputeFpsCapSignature(Accounts.Select(a => a.FpsCap));
        _dismissedFpsCapSignature = signature;
        RefreshFpsCapWarning();
        await _settings.SetDismissedFpsCapWarningSignatureAsync(signature);
    }

    public event Action? RequestCloseRobloxForMe;
    public event Action? RequestRetryMutex;

    public ICommand CloseRobloxForMeCommand => _closeRobloxForMeCommand ??=
        new RelayCommand(_ => RequestCloseRobloxForMe?.Invoke());
    private RelayCommand? _closeRobloxForMeCommand;

    public ICommand RetryMutexCommand => _retryMutexCommand ??=
        new RelayCommand(_ => RequestRetryMutex?.Invoke());
    private RelayCommand? _retryMutexCommand;

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    private bool SetField<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }
        field = value;
        OnPropertyChanged(name);
        return true;
    }

    private static string CookieFp(string? cookie)
    {
        if (string.IsNullOrEmpty(cookie)) return "<empty>";
        var bytes = System.Text.Encoding.UTF8.GetBytes(cookie);
        var hash = System.Security.Cryptography.SHA256.HashData(bytes);
        return Convert.ToHexString(hash, 0, 4);
    }
}

/// <summary>
/// Result of <see cref="MainViewModel.EvaluateFollow"/>: whether a follow may launch, and the
/// plain user-facing message to surface when it may not. <see cref="BlockedMessage"/> is non-null
/// exactly when <see cref="CanFollow"/> is false.
/// </summary>
public sealed record FollowDecision(bool CanFollow, string? BlockedMessage)
{
    public static FollowDecision Allow() => new(true, null);

    public static FollowDecision Block(string message) => new(false, message);
}
