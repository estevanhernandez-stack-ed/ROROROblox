# RoRoRo architecture

One page: where things live, what talks to what, and how the two core ideas flow at runtime. Line numbers are left out on purpose; grep the named symbol. Per-feature status is in [features.md](features.md); why things are the way they are is in [decisions.md](decisions.md); the operating rules are in [CLAUDE.md](../CLAUDE.md).

## Projects (`ROROROblox.slnx`)

| Project | Role | Worth knowing |
|---|---|---|
| `src/ROROROblox.App` | The WPF process: composition root, `MainWindow` + `MainViewModel`, tray, modals, Shell pages, plugin host, Discord. | Entry is a hand-written `Program.Main` (`<StartupObject>`), not the XAML-generated one. `MainViewModel` is 5,687 lines (was 5,497 at v1.35; this file said "~4,300", which was already wrong) and owns all mutable UI state; `MainWindow.xaml` is 2,585 (was 2,129 at v1.35). New view-model logic goes in its own class (`AccountPanelViewModel`, `LibraryViewModel`), not here. |
| `src/ROROROblox.Core` | Everything testable without WPF: interfaces, records, Win32 primitives, JSON/DPAPI stores, `Diagnostics/`. | Targets `net10.0-windows` too (CsWin32 `CreateMutex`, DPAPI). No UI types. Specs that said "App/…" for pure logic were built here on purpose so they stay testable without WPF (the unit suite references App too, but Core has no UI dependencies). |
| `src/ROROROblox.PluginContract` | The gRPC `.proto` and generated C#, shipped to nuget.org as `ROROROblox.PluginContract`. | `netstandard2.1`; versioned independently (0.9.0 at HEAD). The wire `contract_version` stays `"1.0"`; additive RPCs only. |
| `src/ROROROblox.Tests` | xUnit unit suite plus three instrument families (see below). | 3,440 tests discovered at HEAD (`--list-tests`, 2026-11-05; this file said 1,899). Reads the repo checkout from disk; finds it by walking up to `ROROROblox.slnx`. |
| `src/ROROROblox.PluginTestHarness` | Real Kestrel + named-pipe gRPC integration tests. | 25 tests, one permanently `[Skip]`ped. References the App project directly. |
| `tools/CompatSigner` | Signs `roblox-compat.json` in CI. | References Core so signer and verifier share one signature format. |

## Runtime map

```mermaid
flowchart LR
  subgraph App["src/ROROROblox.App"]
    P["Program.Main<br/>Velopack hook, portable AUMID"] --> S["App.OnStartup<br/>ordered, async void"]
    S --> DI["App.ConfigureServices<br/>single composition root"]
    S --> MW["MainWindow / MainViewModel"]
    MW --> Shell["ShellWindow<br/>Library · Settings · History · Diagnostics · Plugins · About"]
    MW --> Modals["Modals/ (interruptions)"]
    S --> Tray["Tray/ TrayService · RobloxWindowDecorator · OrphanedClientSweeper"]
    S --> PH["Plugins/ PluginHostStartupService<br/>Kestrel gRPC on \\\\.\\pipe\\rororo-plugin-host"]
    S --> Disc["Discord/ presence · Join · alerts"]
    S --> RF["Feeds/ RobloxFeeds<br/>30 s timer, window visible only"]
    MW --> Line["Notices/ RobloxNoticeResolver<br/>row 3 strip"]
    RF --> Line
  end
  subgraph Core["src/ROROROblox.Core"]
    MH["MutexHolder"]
    RL["RobloxLauncher + RobloxApi"]
    AS["AccountStore (DPAPI)"]
    Diag["Diagnostics/: RobloxProcessTracker · PresenceService · MemoryWatchdog · ActivityMonitor · StartupGate · ClientStopSequence"]
    Facts["AccountFactsService + AccountFactsApi<br/>(one paced worker)"]
    Lib["Library/: LibraryCatalog · GameIconCache"]
    CC["RobloxCompatChecker + signature verify"]
    Stores["JSON stores: settings · favorites · private-servers · session-history · session-stats · themes"]
    FeedsCore["Feeds/: RobloxStatusApi + evaluator<br/>Diagnostics/RobloxUpdateProbe<br/>Library/: GamePulseApi + GamePulseService"]
  end
  PH -- "Plugins/Adapters (AccountsSnapshot only)" --> MW
  PH -- "x-plugin-id header + RpcMethodCapabilityMap" --> Plugin[("plugin EXE<br/>separate process, job object")]
  MW --> RL --> Roblox[("roblox-player: URI<br/>auth.roblox.com")]
  MW --> Diag
  MW --> Facts
  MW --> Lib
  Facts --> AS
  MW --> AS
  S --> MH
  CC -- "releases/latest/download" --> GH[("GitHub Releases<br/>roblox-compat.json + .sig<br/>plugins-catalog.json")]
  Disc --> DiscordApp[("Discord local pipe · webhooks")]
  RF --> FeedsCore
  MW --> FeedsCore
  FeedsCore -- "anonymous GETs" --> Feeds[("api.status.io · games.roblox.com<br/>clientsettingscdn.roblox.com")]
```

## Startup order (`App.OnStartup`)

The order is load-bearing. `OnStartup` is `async void` by design so continuations stay on the UI thread for dispatcher-affine work.

1. `Program.Main`: `VelopackApp.Build().SetArgs(args).Run()` first, then the portable-install AppUserModelID override, then WPF.
2. Render-harness suppression check (`App.SuppressStartupForRenderHarness`; only the test harness sets it).
3. Serilog to `%LOCALAPPDATA%\ROROROblox\logs\rororoblox-<date>.log`; global exception nets; the dark-title-bar class handler (`Theming/WindowTheming`).
4. `AppLifecycle/SingleInstanceGuard`: mutex `Local\ROROROblox-app-singleton` plus a named pipe. A second instance writes `SHOW` or `JOIN:<uri>` down the pipe and exits.
5. `Discord:ApplicationId` read from `appsettings.json` beside the exe with a raw `JsonDocument` parse (there is no `IConfiguration` anywhere). When the id is non-empty, unpackaged builds register the `roblox-rororo:` scheme in HKCU; packaged builds skip the write — the manifest's `uap10:Protocol` entries own both schemes there (v1.24). The committed file ships the real id.
6. `ConfigureServices` builds the provider. Everything is a lazy singleton; WPF-affine singletons (`ITrayService`) go through `UiBoundFactory` so they construct on the dispatcher whoever resolves them first.
7. Theme applied synchronously (`ThemeService.ApplyAtStartup`, a deliberate `GetResult()`; the async form deadlocked).
8. The singleton **name** is resolved (`RobloxCompatChecker.ResolveMutexNameAsync`: signed remote config → `last-known-mutex.txt` → hardcoded default) and written into `Startup/ResolvedMutexName` **before** anything resolves `IMutexHolder`. Resolving it earlier freezes the hardcoded name for the session.
9. `IMutexHolder.TryAcquire` → `StartupGate.Evaluate` → Clean, SharedLock, Blocked, or Leftover.
10. The plugin-host pipe binds here, before any gate modal can block, so an agent can reach the host while a dialog waits.
11. Gate branch: Blocked → `SeamlessTakeover` of windowless tray clients, else `RobloxAlreadyRunningWindow` (with Start anyway); Leftover → windowless strays cleared silently (`LeftoverStartupDecision`), a windowed one asks (`LeftoverProcessesWindow`); SharedLock → proceed without the handle, no banner (from 1.47 the contested watcher banners only when Roblox holds the name).
12. The `Wire*` / `Initialize*` run: tray table (`Tray/TrayWiring`), window decorator + orphan sweeper, `IdleTrayClientSweeper` (#222; its own 30 s `PeriodicTimer`, so it starts here, after the startup gate, and never before it), plugin event bus, activity monitor, memory watchdog, contested watcher, plugin autostart (only now, after the gate), idle settings, streamer mode, Discord presence, alerts, `WireRobloxFeeds` (v1.41: hands the view model the feeds coordinator and the pulse service and routes the tracker's `ProcessAttached` to the coordinator; it starts nothing, and a failure only costs the Roblox line and the pulse). The passenger steps (decorator, event bus, activity monitor, watchdog, idle, streamer, Discord, alerts, feeds) are each try/catch-and-continue so a passenger feature never blocks a launch; the tray table, VM events, and mutex-lost hooks are not wrapped.
13. `tray.Show()`, pipe listener start, `mainWindow.Show()`.
14. Fire-and-forget: session-stats backfill, cold-start Discord join, the theme edge-remediation question, then `RunStartupChecksAsync` (first the feeds switch is read and `RobloxFeeds.Start()` creates the coordinator's timer and reads nothing (v1.41; first since 2026-11-27, so the switch reaches the pulse before the sweep can stall, and an unreadable switch turns the pulse off), then the WebView2 profile sweep, the Store update check's start, Velopack update probe, compat-drift banner, re-attach scan of running Roblox windows by title, 5 s-delayed RobloxUserId backfill, then `AccountFactsService.StartTimer()` (v1.36; armed only after the backfill returns, first tick a full minute later), guarded launch-main-on-startup).

**The plugin update check (v1.45)** is not a numbered step. `WirePluginUpdates` hands `PluginUpdateScheduler` to `MainViewModel`, which tells it when the main window is first shown (`NoteWindowVisible`); only then does its timer arm, and only with `CheckPluginUpdates` on. Its first read comes 60 s later, then every 24 h while RoRoRo runs, tray included. Startup never awaits it and no launch path touches it (`NoFeedInLaunchPathFenceTests` scans it); a failure to wire costs the update notices and never startup. It reads `manifest.json` through `Core/Plugins/ManifestProbe` and writes `plugin-updates.json` through `AppDataRoot`.

**The `PluginUpdateCheck` named client** (`App/RobloxHttpClients.cs`): User-Agent `RORORO/<version>`, `UseCookies=false`, 15 s timeout, and redirects followed (at most 5), the one exception to the anonymous-feed handler rule, because the address is the user's own and GitHub's `latest/download` is a redirect by design. `ManifestProbe` refuses a final address that is not `https` and caps the body at 64 KB. `TypedHttpClientRegistrationTests.PluginUpdateCheck_PrimaryHandler_HasUseCookiesFalseAndFollowsHttpsOnly` holds it.

`OnExit` reverses it: plugin processes → plugin host (2 s bound on the thread pool) → pollers and sweepers → Discord presence → single-instance guard → container `DisposeAsync` (2 s bound) → log flush.

## The two core ideas

**Multi-instance is a name race, not a lock.** Roblox creates a kernel *Event* named `Local\ROBLOX_singletonEvent`. RoRoRo creates a *Mutex* under that name first (`Core/MutexHolder.cs`, raw `CreateMutex` via CsWin32), so Roblox's create fails and it never installs single-instance enforcement. `ERROR_INVALID_HANDLE` on our create means Roblox already owns the name (multi-instance genuinely off → Blocked). `ERROR_ALREADY_EXISTS` means another RoRoRo or compatible tool owns it as a Mutex and multi-instance already works (→ SharedLock, never a modal). The name comes from `roblox-compat.json`; `Diagnostics/MutexContestedWatcher` banners runtime contention; a 5 s watchdog inside `MutexHolder` detects a lost handle.

**Launch-as-account.** `MainViewModel.LaunchAccountAsync` → `Core/RobloxLauncher.LaunchAsync`: cookie from `AccountStore` → identity stamped into Roblox's `appStorage.json` (`App/Diagnostics/AppStorageDefender`) → `LaunchTarget` chosen in the VM (a pasted share link was resolved via `apis.roblox.com/sharelinks` when it was parsed) → FPS cap written to `ClientAppSettings.json` and `GlobalBasicSettings_<N>.xml` and settled by `FpsCapSettler` → `DefaultGame` resolved to the default favourite → two POSTs to `auth.roblox.com/v1/authentication-ticket` (CSRF dance in `RobloxApi`, HttpClient registered with `UseCookies=false`, User-Agent `RORORO/<version>`) → `roblox-player:1+launchmode:play+gameinfo:<ticket>+launchtime:…+placelauncherurl:<PlaceLauncher.ashx…>+browsertrackerid:…` handed to ShellExecute (`launchmode:app` with no `placelauncherurl` for Home) → `Diagnostics/RobloxProcessTracker` claims the new `RobloxPlayerBeta` pid by start time → `Tray/RobloxWindowDecorator` titles the window `Roblox - {name}`, which is the only re-attach key the scanner and orphan sweeper have.

Row state is "presence-as-truth": `PresenceService` polls each account's own presence every 25 s; a row is Closed only when presence and process tracking agree.

## Account facts, the account panel and the Library (v1.36)

**The facts lane** (`Core/AccountFactsApi.cs`, `Core/AccountFactsService.cs`, `Core/AccountFacts.cs`). Robux (`economy.roblox.com`), friends online (`friends.roblox.com`) and the Plus badge (`premiumfeatures.roblox.com`) for one account at a time. `AccountFactsApi` is its own typed client with one ctor and `UseCookies=false`, a 15 s request timeout, and logs endpoint name and status only. `AccountFactsService` has a single worker on a bounded queue, paced by `BackfillPacing` (2.5 s ± 0.5 s between requests). The plaintext cookie lives in a local for one refresh and appears in no log, exception or event. Three triggers and no others: a panel expand and a launch end (both skip facts younger than `MinRefreshAge`, 60 s), and a slow timer (`TimerTick` 60 s, one account per tick, only facts older than `TimerRefreshAge`, 10 minutes). **Nothing runs at startup**: constructing the service and loading eight accounts make zero requests, because v1.1.2.0's startup validation of every account tripped Roblox's anti-fraud; the timer is armed in `RunStartupChecksAsync` after the user-id backfill finishes (`RequestCount` exists so a test can assert zero). A 401/403 on Robux or friends lands in `AccountFacts.LastError` and nothing else; the lane has no reference to presence or the view model, so presence stays the only authority on health. A membership failure only ever costs the badge. The same worker also resolves place lookups for `GameIconCache`, under the same pacing.

**The Library join** (`Core/Library/LibraryCatalog.cs`, `Core/Library/GameIconCache.cs`, `App/Games/LibraryViewModel.cs`, `App/Games/LibraryPaste.cs`). `LibraryCatalog.ListAsync` joins favourites, saved private servers and Recent (places in the stats rollup that are not saved). It is a read: it never triggers a network lookup. A caller that puts an entry on screen asks `IGameIconCache.Request`, the only thing that fetches, and the miss rides the facts worker. Icons persist in `game-icons.json`. `LibraryViewModel` backs the Library page (`GamesPage`, shell page enum `Games`, labelled Library in the UI) and every account panel; it filters locally as you type, and its one box takes a search term, a game URL or place id, or a private-server link. `LibraryPaste` classifies the box's text (search, place, private server, or a link it refuses to act on) before anything is added or launched.

**The account panel** (`App/ViewModels/AccountPanelViewModel.cs`, hosted by the row in `MainWindow.xaml`). Expands under a row; shows the account's facts, a note box, and the account's entries from the shared Library (each a `PanelEntry` with this account's last played and total time) with a Launch button per entry; Play as itself is on the Library page (`Games/AccountPickerFlyout`). It is a separate class tested without WPF so `MainViewModel` does not grow. `AccountHealth` (`App/ViewModels/AccountHealth.cs`) is the row's ladder: Expired, NeedsVerification, Limited, FollowMarked, Ok, first match wins. Under streamer mode Robux, membership, friends online and the note are masked; the facts age and last played are not.

**Diagnostics identity** (`Core/Diagnostics/IInstallIdentity.cs`, `App/Distribution/InstallIdentity.cs`). Core consumes `IInstallIdentity` (version as About shows it, plus `InstallChannel`: Store, Sideload, DirectDownload, Dev); the App implements it from the package signature and Velopack, so `DiagnosticsCollector` reports the running binary instead of the assembly (#52).

**Idle tray clients** (`App/Tray/IdleTrayClientSweeper.cs`, #222). Every 30 s it calls `StopIdleTrayClients` with the tracker's attached set and a 2 minute age floor; the pre-launch clear is unchanged and passes no floor. An unknown start time is never swept.

**Activity credit** (`Core/Diagnostics/ActivityMonitor.cs`, #221). `Sample()` pushes the foreground pid into a 32-slot ring every 100 ms (3.2 s of history) and credits an input to the window that was foreground at the input's own tick, not at sample time.

## Roblox at a glance: feeds, status line and game pulse (v1.41)

Built on `cycle/v1.41-roblox-feeds`, not released. Spec: `docs/cycles/2026-11-26-roblox-feeds/spec.md`. Three anonymous reads, one sentence drawn from them, nothing persisted but one boolean. No read sits in a launch path: no launch method awaits the coordinator, the status client or the pulse service.

**The coordinator** (`App/Feeds/RobloxFeeds.cs`, `App/Feeds/FeedSchedule.cs`). A singleton with its own 30 s `TimeProvider` timer (`FeedOptions.Tick`), not `MainViewModel`'s periodic tick, so a fake clock can drive it. `Start()` is called once from `RunStartupChecksAsync` after the switch is read, and reads nothing. `FeedSchedule.Decide` is a pure function over a `FeedClock` and decides which of two lanes may ask:

- Nothing is due until the main window is visible (shown and not minimised, pushed from `MainWindow`'s `IsVisibleChanged` and `StateChanged` through `MainViewModel.SetMainWindowVisible`) and 30 s have passed since the first time it was (`SettleAfterShown`). The window becoming visible runs a pass at once.
- Update lane: every 30 min since the last attempt, never while a Bloxstrap or Fishstrap handles launches (`IBloxstrapDetector`); a pass that sees a strap sets the state to Unknown.
- Status lane: only while the switch is on; first read after the settle, then every 10 min; every 60 min after a 403 or 429; one early read is honoured when a launch failed for a connection reason and 60 s have passed since the last attempt. Switching on restarts the settle for this lane alone (`FeedClock.StatusEnabledAt`).
- A clock that moves backwards counts as the interval passed, so one wall-clock correction cannot silence a lane. Each lane is single flight (`SemaphoreSlim`) and re-asks `Decide` under the lock before it sends.

Failures: a failed update read sets the state to Unknown and the notice goes away. A failed status read changes nothing; once the last good answer is 30 min old (`StatusTrust`) the reading becomes None, checked on every tick including while hidden. Each lane logs one Debug line with an outcome enum and no payload. `Changed` may fire on any thread and never throws into the timer; `MainViewModel.SetRobloxFeedReadings` marshals through `IUiDispatcher`.

Five inputs reach it from outside the timer: `SetWindowVisible` (above), `SetStatusEnabled` (the switch), `NoteClientAttached` (from `IRobloxProcessTracker.ProcessAttached`, wired in `WireRobloxFeeds`), `RequestEarlyStatusRead` (from `LaunchAccountAsync` on `NoConnection`, `TimedOut` or `RobloxUnavailable`; it sets a flag and nothing more), and `ReportUpdateState` (from `DecidePreWarmAsync`, so the coordinator holds what the batch gate saw).

**The two anonymous clients.** Both are typed clients registered in `App/RobloxHttpClients.cs` with `SocketsHttpHandler { UseCookies = false, AllowAutoRedirect = false }` and the `RORORO/<version>` User-Agent; each has one public ctor taking `ILogger<T>` and sits behind a `Func<>` factory so every attempt resolves a fresh one. No cookie and no account ride either.

| Client | Request | What the code does with the answer |
|---|---|---|
| `Core/Feeds/RobloxStatusApi.cs` | `GET https://api.status.io/1.0/status/59db90dbcdeb2f04dadcf16d` (Roblox's page on Status.io, a third party) | 15 s timeout. 403 and 429 are `Refused`, any other non-success `HttpError`. Body capped at 512 KB: `Content-Length` is checked, then the stream is counted, and over the cap is `Shape`. The DTOs have no text property except ids and one int, `status_code`; a cell is kept only with two 24-hex ids and a code, and a body with no `result.status` array is `Shape`. The log line is the outcome and the HTTP code. |
| `Core/Library/GamePulseApi.cs` | `GET https://games.roblox.com/v1/games?universeIds=<up to 50, comma list>` (more than 50 throws `ArgumentException`) | 15 s timeout, same `Refused` and `HttpError` mapping. Body capped at 1 MB through the same streamed reader as status (`Core/Feeds/FeedBody.cs`, since 2026-11-27; a live five-game answer is about 7 KB), and over the cap is `Shape`. Reads `id`, `playing`, `updated` only. A body with no `data` array is `Shape`. An item must carry an asked id and a count; a count outside 0 to 100,000,000 drops that game, a date before 2006 or more than a day ahead reads as no date. |

Both return a `FeedOutcome` (`Ok`, `Refused`, `HttpError`, `Timeout`, `Network`, `Shape`) and never throw on the network. `Core/Feeds/RobloxStatusEvaluator.cs` turns a snapshot into a `RobloxStatusReading` (worst row, its level, count of other affected rows) against a table of five (group id, row id) pairs in `RobloxStatusWatch` that map to four rows: Website, Games, Avatar, GameJoin. Status.io codes 100 to 600 map to levels, any other code is Unrecognised, and a watched pair missing from the answer is unknown and logged once per run at Warning with the row's own name.

The update read is not one of these clients. `RobloxUpdateProbe` is registered in `App.xaml.cs` (`AddHttpClient<IRobloxUpdateProbe, RobloxUpdateProbe>`) with the User-Agent and, since 2026-11-27, the same anonymous handler (`UseCookies = false`, `AllowAutoRedirect = false`; a 3xx falls into its non-success path, no update). It has an 8 s timeout, reads only the `version` field and has no size cap.

**The update check** (`Core/Diagnostics/RobloxUpdateProbe.cs`, `Core/KnownIssues/RobloxVersion.cs`). Through v1.40 the probe compared strings, and the installed file version reads `0, 748, 0, 7481526` where the endpoint answers `0.748.0.7481526`, so a current client read as an update and the batch gate held it. Now `GetUpdateStateAsync` reads the handler's version and the newest install's version (two local reads), asks the endpoint once, and runs all three through `RobloxVersion.TryParseInstalled` (spaces dropped, commas to dots, `Version.TryParse`). Both locals blank returns Unknown with no request. An unreadable string is Unknown and never a difference. Every readable side equal is Current; any side that differs is Pending, with the direction taken from the handler's read when it differs, else the install's (local older is `Newer`, local newer is `Older`). `CompareInstalledTo(Version)` repeats the comparison against an answer already held, local reads only. While the state is Pending the coordinator calls it on every tick and on `NoteClientAttached`, whether or not the window is visible, so the notice clears when the install finishes without another request; in any other state an attach does nothing. `DecidePreWarmAsync` keeps its order (strap, churn, version) and reports what it saw to the coordinator. `RobloxCompatChecker` and its drift banner are untouched, and the resolver's drift input is always empty (`MainViewModel.RecomputeRobloxLine`).

**The game pulse** (`Core/Library/GamePulseService.cs`, `Games/PulseText.cs`). In memory only; nothing is written to disk. Surfaces declare interest with `SetInterest(owner, universeIds)`: `LibraryViewModel` for the tiles and rows on screen (empty while the window is minimised, cleared on `Detach`), and each `AccountPanelViewModel` for its entries while it is expanded and the main window is visible. Interest is the union across owners. A change of interest is acted on after 250 ms; a game is not asked about again within 5 min of its last attempt, good or failed; a 60 s timer re-asks what is on screen and old enough, and stops when no owner has interest; ids go out as consecutive requests of at most 50; a refusal holds every read for 5 min. A count reads as absent once it is 15 min old while the date stays, and a game missing from a good answer has no line. Nothing is asked until `AllowReadsFrom`: `MainViewModel.SyncPulseGate` sets it to the coordinator's `ReadsAllowedFrom` (first visible plus 30 s), and it fails closed if never set. That gate follows the window, not `RobloxFeeds.Start()`. `LibraryEntry.UniverseId` carries the game; an entry that has an icon but no universe id asks the icon cache for its place, only while `MainViewModel.PulseReadsOpen` is true (switch on and gate passed). One reading is shared, so the Library and every panel show the same numbers. `PulseText` words it: `Count` ("81,827 playing"; empty for a private server), `Updated` ("updated 2 days ago", or "updated Mar 2023" past eleven months), `Joined` (both, either, or empty).

**The Roblox line** (`App/Notices/RobloxNoticeResolver.cs`, `App/Notices/RobloxLineViewModel.cs`). `RobloxNoticeResolver.Resolve` is pure: inputs in, state out. Precedence is the enum order, Contested, Outage, KnownIssue, Drift, Update; the first true one is `Top` and the rest are `More`, behind a "+N more" toggle. The Update notice is dropped while `RobloxUpdating` (the batch hold banner) shows, and carries the release-notes link only when the direction is `Newer`. Every sentence comes from the string catalog; remote data only chooses which one. `RobloxNoticeViewModel` exposes the booleans that pick the declared buttons, and the two links are constants in `Core/Feeds/RobloxLinks.cs`. `MainViewModel.RecomputeRobloxLine` runs on the UI thread on every input (contested text, known-issue text, the hold banner, account count, compact mode, feed readings, culture) and `MainWindow.xaml` draws the result in the row 3 strip. The known-issues notice is no longer suppressed under a contested name; the resolver counts it in "more".

**Three flows, as built.**

1. An update lands while the window is open. The 30 s tick passes the schedule (visible, past the settle, 30 min since the last attempt), the coordinator resolves a probe and reads. `Pending, Newer` raises `Changed`, the view model marshals, and the resolver puts the Update notice on top if nothing outranks it. The person launches one account, Roblox installs, the client attaches, `NoteClientAttached` re-compares the two local versions to the answer already held, the state becomes Current and the line clears. If they press Launch all first, `DecidePreWarmAsync` makes its own read, hands the state to `ReportUpdateState`, and the hold banner takes the notice's place until the hold ends.
2. A launch fails to connect. `LaunchAccountAsync` shows the v1.38 sentence and calls `RequestEarlyStatusRead`, which only sets a flag. On a later tick, when the window is visible, past the settle and 60 s since the last status attempt, the status lane reads, the evaluator picks the worst watched row, and the line names it with a link to `status.roblox.com`. It clears on the first read where every watched pair is 100, or 30 min after the last good read if reads stop working.
3. The Library opens. Each tile or row that comes on screen joins `LibraryViewModel`'s set; after 250 ms and past the gate, one request carries the set's universe ids. The answer fills the readings and raises `Changed`; each item re-raises its pulse text. A panel whose games are already read asks for nothing. Closing the window to the tray empties interest and stops the 60 s timer.

**The switch.** `settings:RobloxFeedsEnabled` (`SettingsBlob`, default true, so a v1.40 file reads on). `MainViewModel.SetRobloxFeedsEnabled` is called once at startup and from the Settings checkbox (`SettingsPage.OnRobloxFeedsEnabledToggle`), and turns the status lane and the pulse service off or on together. Off clears the status reading and every pulse at once, raises both change events, and `PulseReadsOpen` goes false; the pulse keeps recording interest but asks nothing. On restarts the status settle and lets the pulse ask at its next pass. The update lane is not behind it, because the update notice and the batch gate predate the switch.

## Data on disk (`%LOCALAPPDATA%\ROROROblox\`)

One folder for every install type — verified live 2026-08-30: the Store build writes here too (Windows does not virtualize the app's file writes), so an uninstall leaves the folder, and vault, behind.

| File | Owner | Protection |
|---|---|---|
| `accounts.dat` | `Core/AccountStore` | DPAPI CurrentUser, whole blob; holds the cookies, and from v1.36 the cached account facts (`Facts`), the account note (200 chars) and the panel's open state. Account export carries the note; the facts cache and the open state never leave the machine |
| `game-icons.json` *(v1.36)* | `Core/Library/GameIconCache` | plaintext, non-secret, safe to delete: place id to name, universe id, icon URL and fetched-at; tmp+Move write, a missing or corrupt file reads as empty |
| `consent.dat` | `App/Plugins/ConsentStore` | DPAPI |
| `discord.dat` | `Core/Discord/DiscordConfigStore` | DPAPI (webhook URLs are bearer credentials) |
| `notify.dat` *(v1.25)* | `Core/Notify/PhoneNotifyConfigStore` | DPAPI (Pushover keys and the ntfy topic are bearer credentials) |
| `streamer-identities.dat` | `Core/StreamerMode/FileStreamerIdentityStore` | **plaintext** despite the suffix; never a secret store |
| `settings.json`, `favorites.json`, `private-servers.json`, `session-history.json`, `session-stats.json` | one sealed store class each in Core | plaintext JSON, `Version: 1` stamped (nothing branches on it yet; `PrivateServerStore` migrates legacy rows by field shape) |
| `themes\*.json` | `Core/Theming/ThemeStore` | plaintext, snake_case keys |
| `plugins\<id>\` | `App/Plugins/PluginRegistry` | plain files |
| `logs\`, `webview2-data\<guid>\`, `last-update-check.txt`, `last-known-mutex.txt`, `.welcome-shown` | `AppLogging`, `Core/WebView2UserDataDirectory` (used by `CookieCapture`), `UpdateChecker`, `RobloxCompatChecker`, `WelcomeWindow` | plaintext |

The JSON stores and `accounts.dat` are `SemaphoreSlim`-gated load-modify-save with a tmp-file + `File.Move` atomic write. `themes\*.json` is tmp+Move without a gate; `streamer-identities.dat` is gated but writes in place; `discord.dat` and `consent.dat` write directly; `notify.dat` writes tmp+Move (its ntfy topic is the one credential a torn file cannot get back by re-pasting).

Roblox-side files the app writes: `%LOCALAPPDATA%\Roblox\GlobalBasicSettings_<N>.xml` (`FramerateCap`, the lever that actually wins), `ClientAppSettings.json` under the newest active version folder of each install kind, standalone and UWP (`DFIntTaskSchedulerTargetFps`), and `LocalStorage\appStorage.json` (identity stamp).

## Plugin boundary

Plugins are separate EXEs because Store policy 10.2.2 forbids downloadable code in the Store binary. They dial one shared named pipe, identify themselves with an `x-plugin-id` request header, and every RPC is checked by `Plugins/CapabilityInterceptor` against `RpcMethodCapabilityMap` (exhaustive and fail-closed; an RPC without a map entry stops the host from binding) and the plugin's DPAPI consent record. Host events flow `App → InProcessPluginEventBus → bounded channel → server-streaming RPC`. `Plugins/Adapters/` bridge the service to `MainViewModel` (always through `AccountsSnapshot`, never the `ObservableCollection`), `IMutexHolder`, the process tracker, and `ThemeService`; `Plugins/ActivitySnapshotProvider` bridges `ActivityMonitor`. An RPC missing from the map makes the bind task fault; that is logged at Debug and plugins are silently off for the session (the code comments that say it "crashes" are stale). Plugin processes live in an unnamed kill-on-close job object (`PluginJobObject`, the only unsafe code in the app). The in-app marketplace reads `plugins-catalog.json` from the latest GitHub release and is enabled only when `Distribution/Win32DistributionMode.IsPackaged` is false. The MCP connector (`rororo-ur-mcp`) is a plugin in a sibling repo; this repo only added the `GetAccounts` RPC for it.

## Test instruments

- **Fences** scan `src/ROROROblox.App/**` XAML and C# as text: `ButtonRankFenceTests` (a button may not paint itself), `ThemedStatusColourTests`, `AccessibleNamingFenceTests`, `TypeLadderFenceTests`, `WindowChromeFenceTests`, `WindowSizingFenceTests`, `KeyboardVocabularyTests`, `BrandNameFenceTests`, `InteractiveEdgeBindingTests`, `XamlStyleIntegrityTests`, and from v1.36 `CursorFenceTests` (#260), `ListingSheetParityFenceTests` (the seven Store sheets agree, #232) and `MutatesUiCultureFenceTests` (a class that sets the UI culture must join the `MutatesUiCulture` collection). They carry vacuity floors and ratchet ceilings.
- **Gates** measure: `ContrastPairGateTests` (token arithmetic through the real `ThemeService.ApplyTo`, and it parses the findings register markdown for its exemptions) and `Rendering/*` (real WPF rendered offscreen, including v1.36's `LabelWrapMeasurementTests` and `ShellRailLabelTests`, which measure label wrap and clipping in all seven languages, and `MarketingFrameTests`, which renders the Store carousel frames from fake accounts; `Sta.cs` gives a fresh STA thread per control render, `WindowRenderHost` owns the assembly's one real `App` for whole windows).
- **Wiring** tests call the real `App.ConfigureServices`: `ThemeFeedWiringTests`, `SavedAccountsWiringTests`, `SessionStatsWiringTests`, and one in `RobloxLauncherTests`. `TypedHttpClientRegistrationTests` mirrors the `AddHttpClient<I,T>` registrations by hand to guard the single-ctor rule.
- No mocking library. Doubles are private nested fakes that throw on unused members.

## Build and ship

`ROROROblox.slnx` → `.github/workflows/ci.yml` (a `guards` job runs the secret scan and local-path guard over the full tree, then the full solution builds and tests on `windows-latest` and natively on `windows-11-arm`) → tag `vX.Y.Z.0` → `release.yml` (tests, `vpk pack`, a **draft** GitHub Release via `vpk upload github --merge`, then `tools/CompatSigner` signs `roblox-compat.json` and `gh release upload` attaches the json, `.sig`, and `docs/store/plugins-catalog.json`). The Store MSIX is built locally: `scripts/finalize-store-build.ps1` patches the csproj `<Version>` and `Package.appxmanifest` together and calls `scripts/build-msix.ps1 -Store`, once for x64 and once for arm64. The sideload MSIX signs the same package with the gitignored `dev-cert.pfx`. `compat.yml` (manual) re-signs and re-attaches `roblox-compat.json` to the current latest release without a tag. Runbook: `docs/store/release-playbook.md`.
