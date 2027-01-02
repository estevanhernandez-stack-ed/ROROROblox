# RoRoRo decisions log

Append-only. Reconstructed on 2026-08-30 from the code, the spec banners under `docs/superpowers/specs/`, and git history; each entry names its evidence so it can be re-checked. Newest at the bottom. The 626 Labs dashboard (`mcp__626Labs__manage_decisions`) remains the primary log for significant decisions; this file is the in-repo mirror a reader can grep. When adding an entry, keep the four fields and cite a commit, spec, or path.

Format:

```
### YYYY-MM-DD — <decision in one line>
**Context:** why the question came up.
**Consequences:** what it constrains or costs today.
**Evidence:** commit / spec / path.
```

---

### 2026-05-03 — WPF + WPF-UI over WinUI 3 for v1
**Context:** Tray residence and Win32 interop needed to be battle-tested; the whole product is a Win32 kernel-object trick.
**Consequences:** Core targets `net10.0-windows`; WPF-affine singletons need dispatcher care (see 2026-08-23); WinUI 3 is "a v2 conversation".
**Evidence:** canonical spec §3 (`docs/superpowers/specs/2026-05-03-rororoblox-design.md`); commit `511c4d7`.

### 2026-05-03 — Clean reimplementation of MultiBloxy's technique, not a fork
**Context:** Provenance is load-bearing for the Store narrative and licensing.
**Consequences:** `MultiBloxy.exe` and `PROVENANCE.txt` are immutable reference files.
**Evidence:** `PROVENANCE.txt`; README "Provenance".

### 2026-05-03 — `ROROROblox.slnx` is the canonical solution; the legacy `.sln` is gitignored
**Context:** Qodo IDE regenerates a legacy `ROROROblox.sln` beside the `.slnx`, missing later projects.
**Consequences:** Every command names the `.slnx`; bare `dotnet build` errors MSB1011 while both exist.
**Evidence:** `511c4d7` (slnx added), `6f2545f` 2026-05-04 (gitignore rule).

### 2026-05-03 — Roblox contract facts caught by the auth-ticket spike
**Context:** The spike found a 415 on the auth-ticket POST without `Content-Type: application/json` on an empty body, and that a `roblox-player:` URI with no `placelauncherurl` opens the client not logged in.
**Consequences:** Both are regression-tested; Home launches later had to use `launchmode:app` to legitimately omit `placelauncherurl` (2026-07-09).
**Evidence:** `process-notes.md` spike section; canonical spec §11; `Tests/RobloxApiTests.cs`.

### 2026-05-03 — Manual smoke on a clean VM instead of end-to-end automation against roblox.com
**Context:** Bot accounts get flagged; flaky CI eats trust.
**Consequences:** Live verification lives in `docs/smoke-*.md` and `docs/superpowers/smoke/`; no test touches the network.
**Evidence:** canonical spec §11; `Tests/StubHttpHandler.cs`.

### 2026-05-04 — Raw Win32 `CreateMutex` via CsWin32, not `System.Threading.Mutex`
**Context:** Explicit handle lifetime plus a watchdog for an externally invalidated handle.
**Consequences:** Core is Windows-only; error-code mapping (6 vs 183) became possible, which enabled the 2026-07-10 outcome split.
**Evidence:** `Core/MutexHolder.cs` header; commit `cd08e60`.

### 2026-05-04 — Whole-blob DPAPI (CurrentUser) for `accounts.dat`; favorites and private servers stay plaintext
**Context:** v1.1 simplicity over per-cookie envelopes; bookmarks are not account access.
**Consequences:** Every vault write is a full decrypt/encrypt cycle; a copied `accounts.dat` is unreadable elsewhere by design; cross-machine transport needed its own passphrase bundle (2026-05-21). Per-cookie encryption never shipped.
**Evidence:** `Core/AccountStore.cs` header; commit `0976b5c`; canonical spec §11.

### 2026-05-04 — Launch through the `roblox-player:` protocol handler via ShellExecute; documented endpoints only
**Context:** Same path Bloxstrap and earlier managers use; respects whatever handler the user has.
**Consequences:** `LaunchResult.Started.Pid` is the short-lived launcher, so `RobloxProcessTracker` matches the real client by start time; strap detection is needed.
**Evidence:** `Core/ProcessStarter.cs`, `Core/RobloxLauncher.cs`, `Core/BloxstrapDetector.cs`.

### 2026-05-04 — No MVVM framework; hand-rolled `INotifyPropertyChanged` and `RelayCommand`
**Context:** Dependency-lean product with an auth-cookie threat model.
**Consequences:** Manual `OnPropertyChanged` fan-out; `RelayCommand.Execute` is `async void` and swallows exceptions, reporting through `OnExceptionSwallowed`.
**Evidence:** `App/ViewModels/RelayCommand.cs`; commit `d2b5062`.

### 2026-05-04 — Closed result unions at the orchestration boundary, typed exceptions at the Roblox boundary
**Context:** Launch had three user-distinct outcomes the row renders differently (`Limited` made it four on 2026-06-30).
**Consequences:** `LaunchResult` (later also `CookieCaptureResult`, `StartupGateResult`, `LaunchTarget`, `StatsEvent`) is an abstract record with sealed nested cases; `RenameResult` and `ImportMergeResult` are flat sealed records; `CookieExpiredException` (401) and `SessionLimitedException` (403) are converted by `RobloxLauncher`.
**Evidence:** `Core/LaunchResult.cs`; commit `cf5cd49`.

### 2026-05-04 — Serilog file sink behind `ILogger<T>`; Microsoft/System namespaces capped at Warning (2026-07-03)
**Context:** HttpClientFactory at Debug wrote ~90% of a 15 MB day.
**Consequences:** All code takes `ILogger<T>`; the version stamp only appears because it is in the output template.
**Evidence:** `App/Logging/AppLogging.cs`; commits `82462d2`, `659e2b2`.

### 2026-05-04 — Velopack update check at startup with a 24 h debounce; download/apply deferred
**Context:** Build-plan item 10; item 11 was to wire download + apply through the tray menu.
**Consequences:** At HEAD the app still only logs "Update available". Whether Velopack's `Update.exe` closes the loop out of process is unverified (2026-08-30).
**Evidence:** `App/Updates/UpdateChecker.cs`; commit `65b9fdc`.

### 2026-05-04 — Store assets come from the 626labs-design skill; the MSIX build refuses placeholders
**Context:** SnipSnap retro: a broken-looking tile is disqualifying even if the app works.
**Consequences:** `build-msix.ps1` logo gate; `-AllowPlaceholders` is an explicit opt-in to a bad Store moment. The shipped mark is script-rendered (`generate-store-assets.ps1`) as the final brand art, not a stub.
**Evidence:** commit `523fe65`; `scripts/build-msix.ps1`.

### 2026-05-04 — Sanduhr-style JSON theme store with a fixed ten-slot contract
**Context:** User themes without a UI flow; dropping a file is the install gesture.
**Consequences:** Ten slots is an invariant; every later colour (interactive edge, on-magenta) is derived, never an eleventh slot.
**Evidence:** `Core/Theming/Theme.cs`; commit `6d45685`.

### 2026-05-06 — Custom `Program.Main` so `VelopackApp.Build().Run()` runs before WPF
**Context:** Velopack install/uninstall/restart hooks must fire first.
**Consequences:** `<StartupObject>` in the csproj; the portable AUMID override later hung off the same Main.
**Evidence:** `App/Program.cs`; commit `faf2782`.

### 2026-05-06 — Velopack `Setup.exe` on GitHub Releases as the clan-direct channel; a tag push yields a draft
**Context:** Store latency; EU clan members; a botched build must not go live silently.
**Consequences:** `release.yml` drafts; running the local script for the same tag duplicates the draft.
**Evidence:** commit `4563e3c`; `.github/workflows/release.yml`.

### 2026-05-06 — Product renamed ROROROblox → RORORO for Store policy 10.1.1.1; User-Agent token became `RORORO/<version>`
**Context:** Partner Center rejection.
**Consequences:** Repo, assembly, data folder and log names keep `ROROROblox`; Velopack `packId RORORO` and `PublisherDisplayName "626Labs LLC"` (no space) are frozen identities. The v1.15 naming pass (2026-08-04, `32374c4`) made the human-facing name `RoRoRo`. The UA token was ruled the intended contract on 2026-08-30.
**Evidence:** commits `b880a53`, `eb579ed`, `ad61890`; `App/App.xaml.cs` typed-client registrations; `docs/store/rename-plan.md`.

### 2026-05-06 — Versions are always `X.Y.Z.0`, csproj and appxmanifest in lockstep
**Context:** Partner Center rejected 1.1.0.1 (non-zero revision), and again 1.3.2.1 on 2026-05-08.
**Consequences:** `finalize-store-build.ps1` hard-fails on a non-`.0` version and patches both files together; resubmissions bump the third component.
**Evidence:** commits `65fea06`, `62f5452`, `c321553`.

### 2026-05-07 — `FramerateCap` in `GlobalBasicSettings_<N>.xml` is the FPS lever, written alongside the FFlag
**Context:** Smoke showed the in-game frame-rate setting beats `DFIntTaskSchedulerTargetFps` for default-config users.
**Consequences:** Two files written per launch; this shared file is what later needed the settle logic (2026-08-02).
**Evidence:** `Core/IGlobalBasicSettingsWriter.cs` banner; commit `f8a8db9`.

### 2026-05-08 — `UseCookies=false` on the `IRobloxApi` HttpClient
**Context:** Every Launch As opened the same account: the default cookie container cached the first `.ROBLOSECURITY`. The 2026-05-08 "already running" gate had diagnosed the wrong cause.
**Consequences:** Every `IRobloxApi` call sets its own `Cookie` header; the spec's premise is recorded as wrong in its banner.
**Evidence:** commit `d2526b8`; `docs/superpowers/specs/2026-05-08-roblox-already-running-detect-design.md` banner.

### 2026-05-08 — MSIX and `Setup.exe` ship self-contained
**Context:** Framework-dependent builds failed on machines without the .NET 10 Desktop Runtime.
**Consequences:** ~90 MB packages; `PublishSingleFile=false` on the Velopack side so it can delta.
**Evidence:** commit `5739214`; `scripts/build-msix.ps1` (`--self-contained true`); `scripts/build-velopack-release.ps1` (`PublishSingleFile=false`).

### 2026-05-08 — Testable orchestration lives in Core even when a spec says App
**Context:** The unit suite references Core; `StartupGate`, `AccountUserIdBackfillService`, `RenameTarget` were specced for App.
**Consequences:** Expect the same placement drift on any pure-logic spec.
**Evidence:** banners on the 2026-05-07 and 2026-05-08 specs.

### 2026-05-09 — Plugins are out-of-process EXEs over named-pipe gRPC; never in-process code
**Context:** Store policy 10.2.2 forbids dynamic code that changes described functionality; the clan wanted macro/AFK features.
**Consequences:** Kestrel + `Microsoft.AspNetCore.App` inside a WPF app; a versioned contract NuGet; the macro wall (the Store binary never synthesizes input; consented plugins may).
**Evidence:** `docs/superpowers/specs/2026-05-09-rororo-plugin-system-design.md` locked decisions; `docs/store/reviewer-letter-1.4.0.0.md`.

### 2026-05-09 — Per-capture GUID WebView2 user-data directories
**Context:** `msedgewebview2` children pinned files in the shared dir, the wipe failed silently, and the second Add Account re-captured the first account's cookie.
**Consequences:** Siblings swept after allocation; the "v1.2 per-account profile" promise was effectively satisfied differently.
**Evidence:** commit `981068a`; `Core/WebView2UserDataDirectory.cs`.

### 2026-05-10 — Plugin identity on the wire is the `x-plugin-id` header; the harness must cover the production shape
**Context:** v1.4's production accessor returned null, so every gated RPC failed; the integration harness hid it by hardcoding an accessor.
**Consequences:** `*_ProductionAccessor_*` harness tests exist; most other harness tests still hardcode the accessor. Identity is spoofable by any same-user process.
**Evidence:** commit `652c43a`; `App/Plugins/CapabilityInterceptor.cs`.

### 2026-05-10 — Integration tests run a real Kestrel + named pipe, in their own project
**Context:** The v1.4 gate needed proof of the real proto, serializer and interceptor pipeline.
**Consequences:** Per-test pipe names; CI must run the whole solution, not unit-only.
**Evidence:** commits `ada5383`, `c05cb2b`; `Harness/EndToEndContractTests.cs`.

### 2026-05-13 — Stamp and defend the account identity in Roblox's `appStorage.json` per launch
**Context:** The chronic captcha cross-branding bug was RoRoRo-side: sibling client writes overwrote the identity.
**Consequences:** One active defender at a time; multilaunch during a Roblox install is a known limitation the install-deferral work addresses.
**Evidence:** commits `8072ee9` (2026-05-13), `6d25f65` (2026-05-21, the install-resilient follow-up); `App/Diagnostics/AppStorageDefender.cs`.

### 2026-05-14 — The sideload dev cert's subject is the Partner Center CN; the keys are still never the same
**Context:** signtool fails 0x8007000b when the manifest Publisher and the signing cert subject differ; the old flow patched the manifest per build.
**Consequences:** No manifest swap for sideload builds (the stale `Package.appxmanifest` comment that says otherwise now causes the error).
**Evidence:** commit `995e79f`; `scripts/generate-dev-cert.ps1`; `docs/store/release-playbook.md`.

### 2026-05-14 — Publish `ROROROblox.PluginContract` to nuget.org; OIDC Trusted Publishing from 2026-07-03
**Context:** Sibling plugin repos needed a consumable package; no stored API key.
**Consequences:** Manual `workflow_dispatch`; versions are immutable; 0.2.0 and 0.5.0–0.7.0 were never pushed.
**Evidence:** commits `b76ad15`, `a9c5e39`, `357c57f`; `.github/workflows/publish-nuget.yml`.

### 2026-05-20 — Presence augments process tracking; a row is Closed only when both agree
**Context:** Clan reports of ghost "Closed" rows: the anti-multilaunch bootstrapper kills the attached pid and respawns the client.
**Consequences:** Presence is authoritative for display, process tracking for actions; a 25 s per-account poll is disclosed in `docs/PRIVACY.md`.
**Evidence:** `docs/superpowers/specs/2026-05-20-rororo-presence-account-ux-design.md`.

### 2026-05-21 — Account transport is a passphrase bundle (PBKDF2-SHA256 600k + AES-256-GCM), no recovery key
**Context:** The clan wanted to move accounts between PCs; the vault is machine-bound by design.
**Consequences:** The only sanctioned path by which cookies leave the machine; wrong passphrase and tamper are indistinguishable on purpose.
**Evidence:** `docs/superpowers/specs/2026-05-21-rororo-account-transport-and-bundle-design.md`; `Core/Transport/AccountTransportService.cs`.

### 2026-05-21 — Install deferral without taking over Roblox's bootstrapper
**Context:** A mid-update multilaunch misrouted identities; Bloxstrap solves it by owning the handler, which violates the no-takeover posture.
**Consequences:** `RobloxUpdateProbe` + `PreWarmGate`; the tracker's attach window stretches to 120 s while the installer runs.
**Evidence:** `docs/superpowers/specs/2026-05-21-rororo-install-deferral-design.md`.

### 2026-05-28 — The singleton name is remote-config data, resolved before acquire; the wire key stays `mutexName`
**Context:** Spec §7.1 and CLAUDE.md had claimed the name was config-driven since v1.1; it was a hardcoded const through v1.6.
**Consequences:** `ResolvedMutexName` seam and a startup-ordering constraint; the spec's `singletonMutexName` rename and "expose the name to plugins" did not ship, and neither is bannered.
**Evidence:** commit `b2119c3`; `docs/superpowers/specs/2026-05-28-remote-config-mutex-name-design.md`; `roblox-compat.json`.

### 2026-05-28 — CI gates on the full solution; typed-client single-constructor guard test
**Context:** A typed-client ctor ambiguity, a non-compiling harness, and a DI break all reached a branch while unit-only CI stayed green.
**Consequences:** "Unit-green is not landable"; test seams on typed clients must be optional parameters, never a second ctor.
**Evidence:** commits `f9017fa`, `580ca6e`; `.github/workflows/ci.yml` header.

### 2026-06-12 — Off-thread readers get an immutable snapshot (`ObservableCollectionMirror`)
**Context:** "Collection was modified" silently killed the v1.5 presence loop.
**Consequences:** Presence, plugin handlers and tracker bridges read `AccountsSnapshot`; a new off-thread reader of `Accounts` is a regression.
**Evidence:** commit `c18bec1`; `Core/ObservableCollectionMirror.cs`.

### 2026-06-30 — A 403 with a valid CSRF token is "Limited", distinct from expired; one rotation retry, never auto-retry
**Context:** Bot-challenge soft locks were being read as expired cookies; a frozen "In game" dot masked it.
**Consequences:** `LaunchResult.Limited`, a magenta row state that auto-heals; re-auth does not clear it.
**Evidence:** commits `a27c387`, `6b02a3d`; `docs/superpowers/specs/2026-06-29-rororo-limited-session-handling-design.md`.

### 2026-07-01 — Activity awareness: core observes only; acting lives in a plugin
**Context:** Batch-launched accounts idle out together and reconnect together; a low-level input hook would read keystrokes system-wide.
**Consequences:** `GetForegroundWindow` + `GetLastInputInfo` correlation; plugin-directed input needs `MarkAccountActive` (2026-07-09).
**Evidence:** `docs/superpowers/specs/2026-07-01-rororo-activity-awareness-design.md`.

### 2026-07-02 — Acquire-first startup gate after Roblox 0.727 became tray-resident
**Context:** A check-then-acquire gate can lose the name between check and acquire.
**Consequences:** `StartupGate.Evaluate` takes the acquire outcome; the model was corrected again on 2026-07-10.
**Evidence:** commits `e4731d5`, `817e8b9`; `docs/superpowers/specs/2026-07-02-rororo-tray-residence-gate-design.md` banner.

### 2026-07-03 — Stable per-account browserTrackerId; in-memory cookie-generation counter
**Context:** A fresh tracker id per launch looked like a new client each time; a presence poll started before a re-auth re-flagged the refreshed session.
**Consequences:** The id lives in the vault but not in exports; the generation is captured before the presence call and compared on the UI thread.
**Evidence:** commits `c28740b`, `ab97f37`.

### 2026-07-04 — The marketplace is gated on a runtime package-identity probe, never a build flag
**Context:** The v1.4 reviewer letter promised the Store binary never reads a curated list from a server.
**Consequences:** `Win32DistributionMode.IsPackaged`; Store users use the web marketplace; the catalog rides every release.
**Evidence:** commit `73761de`; `App/Distribution/IDistributionMode.cs`.

### 2026-07-04 — The MCP connector is a consent-gated plugin in its own repo, not a server inside RoRoRo
**Context:** Automation via Claude is the same posture the plugin system was built for.
**Consequences:** This repo added `GetAccounts` behind `host.queries.accounts` (contract 0.9.0, 2026-08-21/22).
**Evidence:** `docs/superpowers/specs/2026-07-04-mcp-connector-design.md`; commits `64e0c65`, `a39600e`.

### 2026-07-06 — Store OS floor dropped to Windows 10 22H2 (`MinVersion 10.0.19045`)
**Context:** Win10 best-effort support; docs had wrongly said Windows 11 only.
**Consequences:** `docs/index.md` still says Windows 11.
**Evidence:** commit `5410335`; `App/Package.appxmanifest`.

### 2026-07-09 — No default game launches to Roblox home; `DefaultPlaceUrl` becomes vestigial and is deleted 2026-08-21
**Context:** The default game was secretly a requirement, which made Clear default a lie.
**Consequences:** `LaunchTarget.Home` via `launchmode:app`, a new Roblox-protocol dependency; F-093 deleted the setting and the string overload.
**Evidence:** commit `9c6e800` (PR #58); `c66ffc8`; `Core/RobloxLauncher.cs`.

### 2026-07-09 — Trust-aware squad launch: manual `JoinViaFriend` flag, three-phase dispatch, careful mode
**Context:** One account got a CAPTCHA titled with the next account's name; Roblox cross-binds concurrent joins from one device.
**Consequences:** Depends on Roblox's observed gate hierarchy (friend-follow > private-server > public join).
**Evidence:** `docs/superpowers/specs/2026-07-09-trust-aware-squad-launch-design.md`.

### 2026-07-09 — Plugin activity crediting is an explicit `MarkAccountActive` RPC behind its own capability
**Context:** Ur AFK's focus-tap-restore completes between monitor ticks, so the wrong account was credited.
**Consequences:** The competing `ReportAccountActivity` design (same day) was not built; neither spec is bannered.
**Evidence:** `docs/superpowers/specs/2026-07-09-activity-crediting-fix-design.md`; commits `2a97798`, `d17dd2d`.

### 2026-07-10 — The singleton is a name race between Roblox's Event and our Mutex; a peer Mutex holder never blocks
**Context:** Measured against a tray-resident client: the Roblox case never reached `ERROR_ALREADY_EXISTS`; the contested probe used `OpenMutex` only and never fired; Retry needed two presses.
**Consequences:** `MutexAcquireOutcome`, `StartupGateResult.SharedLock`, bounded-poll retry, seamless takeover of windowless tray clients, `IsHeldElsewhere` probing both object types. The canonical spec's body is wrong about the mechanism; only its banner is true.
**Evidence:** commits `b626ae4`, `2faa6c2`; `docs/superpowers/specs/2026-07-10-singleton-name-race-design.md`.

### 2026-07-10 — Streamer mode is persistent costumes, not redaction
**Context:** Blur reads as "something to hide"; promo video and live streams expose the whole roster.
**Consequences:** Every render surface routes names and avatars through `IStreamerIdentityProvider`; `RealRenderName` is what persists.
**Evidence:** `docs/superpowers/specs/2026-07-10-streamer-mode-design.md`; commits `08ec93c`, `4f84905`.

### 2026-07-10 — The capability map is exhaustive and fails closed; agent-ops `StopAccounts` never reaches untracked processes
**Context:** `UpdateUI`/`RemoveUI` shipped ungated because `null` meant both "ungated" and "unknown".
**Consequences:** `AssertExhaustive` before bind; unknown methods are `PermissionDenied`; pids never cross the contract.
**Evidence:** commit `789c5fa`; `App/Plugins/RpcMethodCapabilityMap.cs`.

### 2026-07-11 — arm64 Store MSIX flavor and a native `windows-11-arm` CI lane
**Context:** Partner Center advisory; no Arm dev box exists.
**Consequences:** Every submission uploads two packages; the arm64 lane is the project's only Arm testing.
**Evidence:** commit `94fce55` (PR #66); `.github/workflows/ci.yml`.

### 2026-08-01 — Memory watchdog samples private bytes, warns on three surfaces, never recycles automatically
**Context:** Clients leak ~300 MB/hour idle; working-set trimming blinds that metric on minimized windows.
**Consequences:** Recycle is a user click; the 2026-08-08 headroom scope inverted the cap axis (min, not max) after the cap could never fire on ≥16 GB; the learned footprint (2026-08-21) feeds only the launch advisor and is not persisted.
**Evidence:** `docs/superpowers/specs/2026-08-01-memory-watchdog-design.md` banner; `2026-08-08-rororo-memory-headroom-scope.md`; `Core/Diagnostics/MemoryDefaults.cs`.

### 2026-08-02 — The FPS-cap launch gate was superseded the same day by a settle-across-a-quiet-window design
**Context:** Measurement showed the competing writer is the previous client re-persisting its own cap for ~9 s; our write survived 170 ms.
**Consequences:** `FpsCapSettler` with a proof-of-read gate; the spec's 18 s worst case became `SettleTimeout = 20 s` in code (`a293d6d`), then 45 s (`2325a05`); the 2026-08-01 spec carries a SUPERSEDED banner.
**Evidence:** commits `0052df4`, `b42f9ac`, `2325a05`; both specs' banners.

### 2026-08-02 — Server-instance targeting keeps `(placeId, jobId)` as one record from one presence reading
**Context:** Recycle and Squad Launch matchmade into new servers; mixing the launch place with presence's job id fails because games teleport within a universe.
**Consequences:** A landing miss is a status banner; a full server queues (up to 4 min), never silently matchmakes.
**Evidence:** commit `5818ea8`; `docs/superpowers/specs/2026-08-02-server-instance-targeting-design.md` banner.

### 2026-08-03 — `roblox-compat.json` is detached-signed with ECDSA P-256; verify raw bytes before deserializing
**Context:** The feed can rename the singleton; an unsigned feed on a public URL is a tampering surface.
**Consequences:** Private key exists only as a CI secret; public key pinned in the binary (rotation is a release); missing or bad signature means "no update", never a fallback to unverified content.
**Evidence:** commit `cafa2f9` (PR #77); `Core/RobloxCompatSignature.cs`; `release.yml`.

### 2026-08-03 — Discord ships as two independent off-by-default halves; join confirm keyed on origin; the real application id is committed
**Context:** Supersedes the unmerged May design; a `roblox-rororo:` URI can be fired by any local process; the id travels in every presence payload and is not a secret.
**Consequences:** `discord.dat` is DPAPI; alerts are independent of the app id; the URI scheme registers on every install; the 15 s throttle and webhook retry were not built.
**Evidence:** `docs/superpowers/specs/2026-08-03-discord-presence-alerts-design.md` banner; commits `8c75544`, `59c04fe`.

### 2026-08-04 — Alert cooldown is keyed by (account, kind); the clan webhook gets real names; `WebhookPayload` is a two-string type
**Context:** A memory warning swallowed a genuine drop for the same accounts; a clan channel with masked names is unusable; a webhook post is a broadcast that must never carry a server link.
**Consequences:** A reflection test fails the build if a link-capable field is added.
**Evidence:** `Core/Discord/AlertRouter.cs`, `Core/Discord/WebhookPayload.cs`; commit `4f4ad77` (PR #82).

### 2026-08-04 — A VibeGlow audit produces the findings register; rulings by the user override rows
**Context:** Settings in one place, honest main-window buttons, titles that read like an app.
**Consequences:** Waves 1–21+ from v1.16 through v1.23; a PR that closes a row flips it in the same PR; the two shipped emoji stay and "Multi-Instance" keeps its name (ruled 2026-08-21).
**Evidence:** `docs/superpowers/research/2026-08-04-rororo-settings-ui-audit-findings.md`.

### 2026-08-05 — One component vocabulary in `ControlStyles.xaml`; the interactive edge is derived, not an eleventh slot
**Context:** 63 hand-copied attribute sets drifted; secondary buttons measured 1.14–1.26:1 in every built-in; existing user themes must not be silently repainted.
**Consequences:** Ranks own colour, call sites own layout; user-theme authors are asked once (`EdgeRemediationWindow`).
**Evidence:** `docs/superpowers/specs/2026-08-05-rororo-wave-5-component-vocabulary-scope.md`; commits `bf1fdef`, `deb8d23`.

### 2026-08-09 — Two-phase contrast gate (token arithmetic, then pixels), proven failable
**Context:** Every finding's ratio was unverified arithmetic; nothing in the repo rendered XAML.
**Consequences:** `ContrastPairGateTests` reads the findings register for exemptions; `Sta.cs` is a hand-rolled STA runner (2026-08-10) rather than `Xunit.StaFact`.
**Evidence:** `docs/superpowers/specs/2026-08-09-rororo-rendered-contrast-gate-design.md`; commits `1fcf74d`, `73627db`.

### 2026-08-09 — Tray event subscription becomes a testable table
**Context:** A transposed subscription (Stop all wired to Quit) compiled cleanly and could not be tested.
**Consequences:** `TrayWiring.Connect` + `TrayHandlers`; `TrayWiringTests`.
**Evidence:** commit `f9b6a91`.

### 2026-08-10 — Flatline ships as a real fourth built-in; Cart authors the design directly in `docs/spec.md`, creating an archive obligation
**Context:** Three register rows quoted flatline ratios nothing could reproduce; the v1.17 spec was nearly lost when `docs/spec.md` was overwritten.
**Consequences:** `FlatlineLabGateTests` preserves the adversarial fixture separately; archived specs carry `docs/`-relative links. The Cart loop was retired on 2026-08-30.
**Evidence:** commits `43d224c`, `51f9682`; archive banners on the v1.17–v1.21 specs.

### 2026-08-11 — RoRoRo owns the button `ControlTemplate`; hover and pressed are translucent sheens
**Context:** Every button flashed Aero blue on hover in every theme since v1.1; `Style.Triggers` cannot reach `TargetName=border` setters.
**Consequences:** WPF-UI Button improvements never reach the ranks; `ButtonStateGateTests` forbids literal brushes and Opacity in state setters.
**Evidence:** `docs/superpowers/specs/2026-08-11-rororo-button-vocabulary-design.md`; commit `0f34395`.

### 2026-08-11 — The host pushes its resolved palette to plugins, ungated; discovery is `minHostVersion`
**Context:** Ur Task mirrored built-in palettes by hand and read RoRoRo's settings and themes folder.
**Consequences:** `GetTheme`/`SubscribeThemeChanged`, contract 0.8.0; the wire `contract_version` stays `"1.0"`.
**Evidence:** `docs/superpowers/specs/2026-08-11-rororo-plugin-theme-feed-design.md`; commits `3247232`, `dfb9a0a`.

### 2026-08-12 — Plugin processes are bound to the host by a kill-on-close job object plus a startup sweep
**Context:** Six orphaned `ur-task.exe` processes (~950 MB) with RoRoRo closed; shutdown hooks do not run on a crash.
**Consequences:** `AllowUnsafeBlocks` is on for the whole App project and used only in `PluginJobObject.cs`; the job is unnamed so concurrent RoRoRo instances do not kill each other's plugins.
**Evidence:** commit `410e392`; `App/Plugins/Adapters/PluginJobObject.cs`.

### 2026-08-12 — MSIX packages are named `RORORO-<Flavor>-<arch>-<version>.msix`
**Context:** `dist/` accumulated unversioned packages that looked current and were not.
**Consequences:** `install-local-msix.ps1` was not updated and is stale.
**Evidence:** commit `f15eae7`; `scripts/build-msix.ps1`.

### 2026-08-12 — v1.21.0.0 tagged (published 2026-08-13); v1.18, v1.19, v1.20 were never tagged
**Context:** The Store was parked until the settings backbone was remediated.
**Consequences:** Store users jumped six releases at once; v1.17 had gone out as a pre-release that the updater filters, so the direct channel sat on v1.16 through four releases.
**Evidence:** `docs/feature-ledger.md` header; `git tag`.

### 2026-08-20 — UI marshalling goes through an `IUiDispatcher` seam that runs inline without an Application
**Context:** `Application.Current?.Dispatcher.Invoke` was a silent no-op across the whole suite, so five handler bodies had never executed under test.
**Consequences:** Tests inject a recording dispatcher; `TrayService` still uses the old pattern.
**Evidence:** commit `732e254`; `Core/IUiDispatcher.cs`.

### 2026-08-20 — Windowless leftover Roblox processes are cleared silently; Stop uses `SC_CLOSE` and asks twice before forcing
**Context:** A clean stop always spawns a headless `RobloxPlayerBeta` ~2 s later, so the leftover dialog fired on the ordinary path; `CloseMainWindow` reports "posted", not "closed", so the first Stop click was inert.
**Consequences:** `LeftoverStartupDecision`; `ClientStopSequence`; `autoForceStop` trades Roblox's own settings persistence for immediacy.
**Evidence:** commits `e366b7b`, `75fb205`, `4fb9055`; `docs/superpowers/specs/2026-08-20-wave-8-stop-scope.md`.

### 2026-08-20 — Adopt a self-restarted client only as an unambiguous succession; log the rest
**Context:** A Roblox self-update leaves a bare-titled replacement no row can Stop; re-titling a client the user launched by hand would be a wrong label that gets believed.
**Consequences:** `ClientSuccession` refuses many-to-one; the sweeper runs every 5 s.
**Evidence:** commits `e127d5c`, `cbf227c`; `docs/superpowers/specs/2026-08-14-wave-7-lifetime-scope.md`.

### 2026-08-21 — F-105 root cause: the render harness ran real app startup inside the test host; whole-window gates return to CI
**Context:** "The URI prefix is not recognized" was the single-instance guard calling `Shutdown(0)` inside the tests; nine gates had been skipped on CI since 2026-08-12 for a wedge that was the same defect.
**Consequences:** `App.SuppressStartupForRenderHarness`; `WindowRenderAvailability.SkipReason` (in `Tests/Rendering/WindowRenderFactAttribute.cs`) is always null; `CONTRIBUTING.md`'s skip paragraph went stale (corrected 2026-08-30).
**Evidence:** commits `7dbe997`, `57a7660`, `0416f19`.

### 2026-08-21 — Six modal islands become pages in one `ShellWindow`, after `DiscordConfigService` becomes the single config owner
**Context:** Modality was what made three cached `DiscordConfig` copies safe; the app had zero input bindings.
**Consequences:** `App.OpenShellPage` is the single door; pages implement `IDisposable`; `KeyboardVocabulary` (F-112) ships alongside.
**Evidence:** `docs/superpowers/specs/2026-08-21-rororo-f013-shell-design.md`; commits `ffd9a64`, `50a63a0`.

### 2026-08-21 — The interactive edge is derived against every surface a control lands on; F-050 closes by deriving `OnMagentaBrush`
**Context:** An edge tuned to Navy measured 2.28–2.82:1 on cards; neither White nor Navy reads on magenta in every theme.
**Consequences:** `ContrastPairGateTests.Exemptions` became empty for the first time.
**Evidence:** commit `a38db96`; `App/Theming/ThemeService.cs`.

### 2026-08-22 — Session stats are a durable rollup fed by a decorator over the history store, keyed by ids
**Context:** `session-history.json` held exactly 100 rows spanning 19.9 days; a second call site beside the history write would recreate the F-121 drift shape.
**Consequences:** `session-stats.json`; backfill once (peak concurrency cannot be recovered); the 2026-07-09 presence-driven uptime spec is superseded.
**Evidence:** `docs/superpowers/specs/2026-08-22-rororo-session-stats-design.md`; PR #146.

### 2026-08-23 — WPF-affine DI singletons are constructed through `UiBoundFactory`; history persists `RealRenderName`
**Context:** A threadpool continuation resolved `AlertDispatcher → ITrayService` first and startup died on a cross-thread Freezable (F-122); the history writer was the third site to drift on the rename rule (F-123).
**Consequences:** New UI-owning singletons use the factory; masking is applied at render, keyed on account id.
**Evidence:** commit `0e10bd1` (PR #147); `App/UiBoundFactory.cs`.

### 2026-08-23 — v1.23.0.0 certified and live on the Microsoft Store the day it was submitted
**Context:** Zero-disclosure-change reviewer letter.
**Consequences:** Store and direct channels are both on 1.23; `README.md` "last updated at v1.15" was stale (corrected 2026-08-30).
**Evidence:** `docs/store/submission-packet-1.23.0.0.md`; maintainer confirmation 2026-08-30.

### 2026-08-30 — Onboarding-docs rulings (this file's seed session)
**Context:** A repo-wide discovery pass surfaced contradictions between the docs and the tree.
**Consequences:** The User-Agent contract is `RORORO/<version>`. The macro wall is worded "the Store binary never synthesizes input; consented out-of-process plugins may". The account-groups spec is abandoned; FluentWindow-for-modals, the plugin UI host, and the Discord throttle/retry are parked. The Cart per-cycle files (`docs/scope.md`, `prd.md`, `spec.md`, `checklist.md`, `reflection.md`) are retired as historical snapshots. The Feature Ledger moved to `docs/feature-ledger.md`; `docs/features.md` is now the registry. Auto-update delivery, packaged-build HKCU writes, compat-feed pushes between tags, and the history end-stamp rule remain open questions (see CLAUDE.md).
**Evidence:** this session; `CLAUDE.md`, `docs/features.md`, `docs/architecture.md`.

### 2026-08-30 — Direct-download installs are confirmed check-only; docs stop promising auto-update
**Context:** README, `release.yml` and the playbook promised "auto-update within 24h". Velopack's API docs (`Velopack.xml` in the NuGet cache) say `CheckForUpdatesAsync` only returns an `UpdateInfo`; applying needs `DownloadUpdatesAsync` then `ApplyUpdatesAndRestart`, and `SetAutoApplyOnStartup` only applies already-downloaded packages. Nothing in `src` downloads.
**Consequences:** Direct-download users stay on the version they installed until they run a newer `Setup.exe`; the Discord post must say so. Wiring download + apply (build-plan item 11, open since 2026-05-04) is the top product follow-up.
**Evidence:** `App/Updates/UpdateChecker.cs`; `~/.nuget/packages/velopack/0.0.1298/lib/*/Velopack.xml`; `README.md`, `docs/store/release-playbook.md`, `docs/PRIVACY.md` corrected today.

### 2026-08-30 — The plugin pipe's per-user ACL is verified, not assumed
**Context:** Docs asserted the pipe was ACL'd to the current user; no code sets a `PipeSecurity`.
**Consequences:** Verified on the live `rororo-plugin-host` pipe: owner = current user, one ACE `Allow FullControl` to that user, nothing inherited. The guarantee is Kestrel's `CurrentUserOnly` default, so a framework default change would widen it silently; a test that connects and reads the DACL would close that.
**Evidence:** `PipesAclExtensions.GetAccessControl` over a `NamedPipeClientStream` on 2026-08-30; `App/Plugins/PluginHostStartupService.cs`.

### 2026-08-30 — A compat-only workflow gives the signed feed a no-binary push path
**Context:** The only signed upload was `release.yml` on a tag push, so "a config update within hours" meant a release cycle; the key exists only as a CI secret.
**Consequences:** `.github/workflows/compat.yml` (`workflow_dispatch`, Windows runner because `CompatSigner` references Core) validates the four keys, signs with `ROBLOXCOMPAT_SIGNING_KEY`, and `gh release upload --clobber`s to the current latest release. Exercised the same day: the first dispatch (run 33330524023) no-op re-signed v1.23.0.0's assets, and a client-style download of the new pair verified against the pinned key via `RobloxCompatSignature.Verify` — the acceptance the local suite can only test for rejection. Clients apply on next start (today's startup logs already show `source="RemoteConfig"`, a verified fetch).
**Evidence:** `.github/workflows/compat.yml`; `tools/CompatSigner/Program.cs`.

### 2026-08-30 — Packaged builds: registry writes are virtualized (Join/run-on-login inert), file writes are not (one shared data folder)
**Context:** Run-on-login and the `roblox-rororo:` scheme write HKCU at runtime; the manifest declares only `runFullTrust`.
**Consequences:** Verified live the same day. The Store 1.23 build, launched alone, registered its URI schemes — and the real `HKCU\Software\Classes` entries still pointed at the dev build afterward: packaged registry writes land in the package's virtual hive, invisible to Explorer and Discord, so Join-by-URI and run-on-login are inert on Store/sideload installs (fixes: `uap:Protocol` and `StartupTask` declarations; not scheduled). File writes are NOT virtualized: the same run wrote its startup banner, `last-known-mutex.txt` and `last-update-check.txt` into the real `%LOCALAPPDATA%\ROROROblox`, so every install type shares one data folder and a Store uninstall leaves the vault behind — `docs/PRIVACY.md`'s contrary claims corrected.
**Evidence:** live run of `626LabsLLC.RoRoRoBlox` 1.23.0.0 with the dev build closed, plus registry and package-folder inspection, 2026-08-30.

### 2026-08-30 — Stale in-code comments corrected in one sweep; a corrected comment names the date it went stale
**Context:** The onboarding pass found ~25 comments describing retired behaviour (theme brushes "mutated", Tools "is a Menu", sideload CN swap, memory settings "file-only", F-105-era harness headers, "empty" appsettings, capability map "crashes the app", tray "placeholder" icons, per-plugin pipes, and others).
**Consequences:** Comment-only edits across App, Core, Tests, scripts and docs; the full suite was re-run because the fence tests read source text. The convention going forward: when a comment is corrected, say what it used to claim and when it stopped being true, so the next reader can date it.
**Evidence:** the 2026-08-30 commit touching those files; `CLAUDE.md` "Open questions and known stale spots".

### 2026-08-30 — The history end-stamp joins the both-signals rule; never-attached launches leave uptime (F-125)
**Context:** `RecordSessionEndAsync` fired unconditionally on `ProcessExited` since `009866a` (2026-05-04), sixteen days before the v1.5 rule that a row is Closed only when presence and process tracking agree, and was never revisited; the attach-failed path stamped an end with the failure time beside a comment claiming it did not. Both fed the v1.23 stats page: a bootstrapper-respawned client's uptime ended at the old pid's death, and every "Never connected" launch added a 30-120 s phantom session. No test had ever driven the path (the VM's history fake threw and the fire-and-forget call swallowed it).
**Consequences:** The end-stamp now fires from exactly the branches that stamp `LastClosedAtUtc`; `ISessionHistoryStore` gained `MarkOutcomeAsync` (hint, null end, nothing folds into stats) for launches that never ran; the backfill no longer counts hinted end-less rows as missing ends. Rows written before the fix keep their old stamps. Register row F-125 filed and closed in the same change.
**Evidence:** `Core/ISessionHistoryStore.cs`, `Core/SessionHistoryStore.cs`, `Core/StatsRecordingSessionHistoryStore.cs`, `Core/SessionStatsBackfill.cs`, `App/ViewModels/MainViewModel.cs`; `Tests/SessionHistoryEndStampTests.cs` (7 tests); full suite 1906 + 24 green after.
### 2026-08-30 — Packaged activation goes through the platform's extension points; the registry-virtualization opt-out is rejected
**Context:** The same-day finding above left Join-by-URI and run-on-login inert on packaged installs and said "not scheduled"; it was scheduled that afternoon as the v1.24.0.0 headline.
**Consequences:** The manifest gains `uap10:Protocol` entries for `roblox-rororo` and `discord-<appid>` (`Parameters="%1"`, so the URI arrives as the exact argv shape the unpackaged registry command produces — `JoinUriParser` stays the single inbound path) and a `desktop:StartupTask` (`TaskId RoRoRo`, disabled by default). `PackagedStartupRegistration` drives it over `Windows.ApplicationModel.StartupTask`, which forced the App/Tests/PluginTestHarness TFMs from `net10.0-windows` to `net10.0-windows10.0.19041.0`. `IDistributionMode` moved into DI and now picks the startup implementation and gates the HKCU scheme writes; Lachee's `RegisterUriScheme` still runs everywhere because its internal flag gates `Subscribe(Join)`. `DisabledByUser` surfaces as a dialog naming Settings > Apps > Startup — Windows owns that state and `RequestEnableAsync` cannot flip it. Rejected: `desktop6:RegistryWriteVirtualization` (requires the restricted `unvirtualizedResources` capability, documented for Microsoft-partner games only — and would have left commands pointing at versioned `WindowsApps` paths that die on every Store update) and manifest `Enabled="true"` (forces the product default from off to on).
**Evidence:** `docs/superpowers/specs/2026-08-30-packaged-activation-design.md`; `App/Package.appxmanifest`; `App/Startup/PackagedStartupRegistration.cs`; `Tests/PackagedActivationTests.cs` (manifest fence pins the task id and both scheme names to the constants and `appsettings.json`); suite 1918 + 24 green; the packed sideload MSIX's `AppxManifest.xml` carries all three extensions.
### 2026-08-30 — Packaged-activation live smoke: PASS, via Developer-Mode loose registration
**Context:** Spec §4's live test needed the signed sideload installed, but the machine trusts only the pre-2026-05-14 dev cert and importing the current one needs an elevation the session could not perform.
**Consequences:** The signed MSIX's payload was registered loose (`Add-AppxPackage -Register`) — same `PackageFullName`, manifest ingestion, virtualization, and activation routing, so the mechanisms under test are identical; the signed-install flow itself is still owed a pass on a cert-trusting box. All seven legs passed, with the classic HKCU scheme keys deleted during the URI legs so resolution was manifest-only. One instrument finding worth keeping: WPF's `TogglePattern.Toggle()` flips a CheckBox without raising `Click`, so a scripted smoke of a `Click`-wired control must send real input (a focused space-press) or the handler under test never runs. Teardown verified: Store install restored via winget, dev build relaunched and re-registered its schemes, vault untouched.
**Evidence:** `docs/store/smoke-2026-08-30-packaged-activation.md`; the 2026-08-30 log window 15:45–15:55 in `%LOCALAPPDATA%\ROROROblox\logs\rororoblox-20260830.log`.
### 2026-08-30 — F-098's verification pass ran with the v1.24.0.0 submission and found the capture harness dead since the shell fold
**Context:** F-098's standing ruling parked its last two items — auditing `capture-ui.ps1` (a walk, not a read) and the packaging scripts (assert about MSIX contents) — until a Store submission run existed to attach them to. The v1.24.0.0 train is that run.
**Consequences:** The packaging scripts audit clean: every assertion is input-side (identity shape, `.0` version gate, logo size-floor, tool presence) and their headers claim exactly that; packed-output truth is delegated to makeappx, so it was checked by hand against all three v1.24.0.0 artifacts and was correct. The capture walk found two real defects: the script silently required pwsh 7 (now `#Requires -Version 7.0`), and every cross-window UIA lookup — the theme flow, the `ThemePicker`, every shell-page capture target — had been deterministically broken since the F-013 shell fold made the destinations pages of an unowned second window, while `ui-routes.json`'s note asserted the flows survived. Nobody had driven the harness between the fold and this walk, which is F-098's whole thesis. Fixed with `Search-AppScopes` (scope-rooted search first, then every top-level window of the process, the exactly-one contract enforced across the aggregate); the full recapture then ran green and seven Store screenshots were refreshed, replacing v1.21-era frames that showed pre-fold separate windows. F-098 flips to clean; the register reads 118 clean · 0 open for the first time.
**Evidence:** `scripts/capture-ui.ps1` (the two dated corrections); `docs/ui-routes.json` `_note_f013` addendum; `docs/store/screenshots-checklist.md` "Recaptured 2026-08-30"; the F-098 row's verification-pass append.
### 2026-09-04 — v1.24.0.0 certified within minutes; the manifest-delta letter shape is validated practice
**Context:** The first manifest delta since v1.4.0.0 (two `uap10:Protocol` declarations + a `desktop:StartupTask`) is the highest-scrutiny diff a Store reviewer sees, and the reviewer letter led with it — each element explained before the reviewer's tool could find it, with what's unchanged (capabilities, endpoints, telemetry, OS floor) stated precisely.
**Consequences:** Certification passed within minutes of submission (Este's report). The letter shape for any future manifest change is now validated: lead with the diff, pre-explain every element, state the unchanged surfaces, and never claim more than the code does — the pre-submission adversarial verify caught and fixed an "always confirms" overclaim, which is the discipline that keeps this shape trustworthy. v1.24's packaged-activation fixes are live for Store users.
**Evidence:** Este, 2026-09-04; `docs/store/reviewer-letter-1.24.0.0.md`; dashboard decision `mFefIE2qW1s006EziOzX`.
### 2026-09-04 — Phone alerts ship in core on Pushover + ntfy; the Discord webhook stays its own separate piece
**Context:** Este's ruling on the mobile-notifications cycle: do not build phone alerts on the Discord webhook — clan members already tie a notification app to their Roblox setups, and a plugin-shaped integration was on the table. A five-report research workflow ran the same day; Este then identified the incumbent app as Pushover.
**Consequences:** Core feature, not a plugin — the plugin shape either rides the raw process-exit stream (bypassing presence confirmation and expected-close suppression: false 3 a.m. pages by construction) or needs a new RPC plus a second product the Store edition cannot even install. `AlertDestination.Phone` joins the existing router, so mute/cooldown/streamer-masking/desktop-fallback come free; the ruling is read as constraining the webhook TRANSPORT, not the routing machinery (Este, same day). Pushover is the headline path (per-user application registration — no shared 626 Labs token ships in the binary), ntfy the free option (crypto-random topic as the bearer credential; honest Android-first copy). Credentials live in a DPAPI `notify.dat`, deliberately not in `discord.dat` and not in `SettingsBlob`. Known gap, deliberately unscoped: every PC-fired sender is silent on a bluescreen; only a server-side presence watcher survives a dead machine. Same-day review round (eight finder angles) fixed, pre-PR: the Pushover 1024-char 400 falsely latching "bad credentials" on mass drops (body now capped), the ntfy topic regen painting the old topic, the unhideable first-generated topic, the provider switch not clearing the rejection latch, panels painting before persist, the phone config load being skippable at startup with no self-heal, a silent credential-field fallthrough, and a non-atomic write on the one credential that cannot be re-pasted. Accepted rollback hazard: an older binary reading destination value 4 from `discord.dat` drops those alerts silently — release notes carry the warning.
**Evidence:** `docs/superpowers/specs/2026-09-04-phone-alerts-design.md`; research workflow `wf_ca8b39c5-c0d`; dashboard decisions `n7yEdizU6cHyztFmqj1E` (design) and `mFefIE2qW1s006EziOzX` (v1.24 certification, same date); the feat/phone-alerts branch.
### 2026-09-05 — Alert routing fans out: destination sets with the singular fields as rollback mirror
**Context:** The phone-alert live smoke passed on both providers, and Este's first real use hit the model's wall in minutes: a dropdown forces one destination per alert kind, and "desktop AND phone AND the clan channel" is a legitimate answer.
**Consequences:** `DiscordConfig` gains `DroppedOutDestinations`/`MemoryWarningDestinations` lists; `DestinationsFor(kind)` migrates a pre-fanout blob's singular field on read (no store rewrite), and Settings keeps writing the singular fields as the set's first entry — the rollback mirror, so an older binary reading only them routes somewhere instead of silently dropping (the destination-4 hazard from the phone spec, softened). The router emits one `RoutedAlert` per destination with per-destination unconfigured-fallback and order-preserving dedupe (two fallbacks page the desktop once); the dispatcher and its cooldown stamping are untouched. Settings replaces the two pickers with checkbox rows (nothing ticked = off; Checked/Unchecked wiring per the F-102 TogglePattern lesson). Same round, from the same smoke feedback: the webhook Send-test buttons moved above the phone section they were visually leaking into; the ntfy copy leads with "get the app" as step 1; and the Pushover panel hands out the 128×128 RoRoRo mark (embedded from `docs/store/graphics/pushover-icon-128.png`) for the application form's icon slot. Ruled out in the same conversation: baking a shared Pushover application token into the binary — extractable from a Store-shipped binary and a public repo, pools the free 10k/month quota across the clan, one revocation kills everyone, and it contradicts Pushover's own redistribution guidance. The out-of-band clan-pinned token stays the documented fallback if per-user registration friction bites.
**Evidence:** `Core/Discord/DiscordConfig.cs` (`DestinationsFor`), `Core/Discord/AlertRouter.cs`, `App/Preferences/SettingsPage.xaml(.cs)`, `Tests/Discord/AlertFanoutTests.cs`; Este's smoke reports 2026-09-05; suite 1965 + 24 green.
### 2026-09-05 — Fullscreen is corrected on the way IN; plus the smoke-round polish (flash, ghost defaults)
**Context:** Este: "Roblox opened in full screen again … check that before we open." F-109 already restores window state after RoRoRo force-closes a client — but a clean-exit alt+enter save and a plain crash both leave `Fullscreen=true` where F-109 never runs.
**Consequences:** `GlobalBasicSettingsWriter` gains optional windowed enforcement (a `Func<Task<bool>>` reading the new `LaunchWindowed` setting, default ON): every pre-launch write — cap or capless — sets `<bool name="Fullscreen">false</bool>`, and it rides the FpsCapSettler retries, so it wins the same ~9s exit-rewrite race the cap does. The launcher's capless path now offers the writer one null write as the enforcement decision point (test contract updated: "no cap values", not "no calls"). Settings › Startup gains the "Keep Roblox windowed" toggle; unticking restores the old behavior exactly. Same round: the Settings-open bright flash was the global dark-title hook firing on Loaded — one frame after the white chrome painted; the shell now calls `ApplyDarkTitleBar` from its ctor (SourceInitialized timing, dark from frame one). And the two blank-means-auto memory boxes ghost their computed defaults ("3859 — picked for this PC") from the same `MemoryDefaults` derivation the sentence above them quotes — one derivation, two places it shows.
**Evidence:** `Core/GlobalBasicSettingsWriter.cs`, `Core/RobloxLauncher.cs`, `App/Shell/ShellWindow.xaml.cs`, `App/Preferences/SettingsPage.xaml(.cs)`; `GlobalBasicSettingsWriterTests` (4 new enforcement tests); suite 1969 + 24 green. Same day: the phone-alert smoke completed end to end (real drop → real page).
### 2026-09-05 — Two more alert kinds: recycle completions and uptime marks; "eyes-on" events deliberately skipped
**Context:** Asked which new alert kinds to ship, Este picked by a product rule worth keeping: page the events that happen while nobody's looking (a recycle completing, the long haul still holding), skip the ones the user has eyes on anyway (mutex breaks, failed landings, and squad arrivals all manifest at launch time, at the PC).
**Consequences:** `AlertKind.Recycled` fires on any completed recycle — row button, plugin, or future auto path — carrying the pre-recycle RAM reading the log line already computed. `AlertKind.UptimeMark` pages "4h up — 6 accounts in" every two hours of CONTINUOUS running time via the pure `UptimeMarkTracker` on the existing 30-second ticker: anchored when the running count leaves zero, reset when it returns, one catch-up mark after a sleep (never a burst), `Guid.Empty` as the carrier id so no single account's mute can silence a global mark. Its documented second job: a mark that doesn't arrive is the only dead-PC signal a PC-fired alert system can give — the honest answer to the bluescreen gap the phone spec records as unscoped. Both kinds are list-only in `DiscordConfig` (they postdate the singular fields; older binaries ignore unknown fields and kinds alike, so no rollback mirror is needed). Settings gains two checkbox rows and the hint now teaches the missing-mark trick.
**Evidence:** `Core/Discord/UptimeMarkTracker.cs` (+5-case table test), `Core/Discord/AlertTrigger.cs`, `WebhookPayload.cs`, `App/ViewModels/MainViewModel.cs` (tick + recycle sites); suite 1977 + 24 green.
### 2026-09-05 — v1.25.0.0 certified same-day: the disclosure-first letter survives a network-behaviour expansion
**Context:** v1.25 was the release that could not say "network behaviour is unchanged" — phone alerts add two optional outbound services (api.pushover.net, ntfy.sh or a user-set server). The reviewer letter retired that boilerplate for good and led with the phone-push disclosure instead (the discord-disclosure mold: off by default, user-owned credentials DPAPI-stored, title+text only, policy pre-updated at the same URL), stating explicitly that the manifest is untouched from certified v1.24.
**Consequences:** Certified and publishing the same day as submission — the second consecutive same-day certification, and the first carrying a network delta. The pattern holds even when the disclosure surface grows: say what changed first, show the policy already says it, and certification treats it as routine. The same submission carried the first full three-surface listing audit (Este's standing rule, minted this train, now playbook Phase 2 + Phase 7 step 5): three feature entries added (17/20), phone alerts into the short description, and the long description's privacy paragraph corrected to name both push services — it had claimed nothing leaves the machine except Roblox calls and the user's webhook, an accuracy gap caught hours before submission on an app with a 10.1.1.1 rejection in its history.
**Evidence:** `docs/store/reviewer-letter-1.25.0.0.md`, `docs/store/submission-packet-1.25.0.0.md`, `docs/store/listing-copy.md`, `docs/store/release-playbook.md`; Este's report 2026-09-05 ("certified and publishing now"); dashboard NArp6KDT20Srz5LbE1zg.
### 2026-09-05 — The Core string boundary: keys and data out of Core, prose in one App catalog
**Context:** Localization Phase B (Este: "localization could be big in RoRoRo"; cross-app ruling the same day). Core composed English sentences a viewer reads — `LaunchResult.Failed($"Failed to obtain auth ticket: …")` — and Core is pure, so every such sentence was a wall the Phase C translation sweep could never pass. A source survey replaced the ~113-literal estimate with six real rows, and found the sharper defect: `MainViewModel` branched on message TEXT (`Contains("WebV2…")` picked the WebView2 modal; `Contains("Roblox does not appear to be installed")` picked the row badge), so a copy edit could silently break control flow.
**Consequences:** Core results carry an enum `Kind` plus diagnostic `Detail`; every sentence lives in `App/Localization/CoreMessageCatalog.cs`, preserved byte-for-byte — the single file Phase C converts to resources. `LaunchResult`/`CookieCaptureResult` gained kind enums; both verdicts lost their `Message` halves (and the validators the `fieldNoun` they never needed — the caller passes it to the catalog as data); the F-038 history prose moved whole, defect story attached; the two `Contains` branches became Kind matches. `CoreStringBoundaryFenceTests` bans `string Message` members in Core at the source level, landed at zero. Deliberately excluded and recorded in the spec: `WebhookPayload` composition (one point feeds Discord channel + tray toast + phone envelope — splitting per destination is Phase C item one), logs, and exception messages (diagnostics by policy). Same day, the Phase A loop closed both ends: the tool-builder brief (`docs/store/translation-verification-prompt.md`, rubric embedded) and `scripts/apply-translation-verdicts.py` (quote→fix into the right block, refusals over guesses, caps re-checked, export regenerated — round-trip proven on a synthetic verdicts file).
**Evidence:** PR #157 (merged, x64 first-run green; arm64 was the FpsCapSettler/AppStorageDefender wall-clock family, green on rerun); spec `docs/superpowers/specs/2026-09-05-core-string-boundary-design.md`; suite 1978 unit; dashboard a6A1uLjJXnSXFOqSXKjN.
### 2026-09-06 — RoRoRo becomes localizable: the Core boundary paid off, the UI is resource-driven
**Context:** Localization Phase C. With Core's viewer prose already behind a key+data boundary (Phase B) and the listing languages verified and approved (Phase A), the last piece was the UI itself — 480 hardcoded XAML strings across 29 files.
**Consequences:** The `wpf-resx` adapter (built in Vibe-Lingual, its own two-PR arc + a dogfood-driven whitelist fix and a filed tokenizer issue) swept the app to `{x:Static loc:Strings.Key}` references over `Properties/Strings.resx`. The make-or-break unknown — WPF `x:Static` needs a PUBLIC strongly-typed accessor, and VS's `PublicResXFileCodeGenerator` never runs under `dotnet build`/CI — was solved by hand-owning the accessor: `scripts/gen-strings-accessor.py` emits `Properties/Strings.cs` from the resx keys, proven with a one-string probe before the full sweep. The predicted fence cascade (18 failures across 7 copy-asserting fences that read XAML literals now living in the resx) was absorbed with a single shared resolver, `ResxCatalog` (`{x:Static}` → display text), that each fence resolves through; `ResxAccessorParityFenceTests` guards resx⇄accessor drift; `AccessibleNamingFenceTests` learned that an `x:Static` string names a control while a `{Binding}` does not. The manifest stays `en-us` — the app is localizABLE, not localizED — because a picker offering languages the app can't render is the same lie as an early manifest declaration. Deliberately left English (documented): 3 mixed-inline SquadLaunch URL-template fragments, all-caps status chips, glyphs, keyboard gestures, `roblox.com`.
**Evidence:** PR #158 (merged 2026-09-06, green x64+arm64 first run; suite 1978 pass, lone red the documented AppStorageDefender flake); Vibe-Lingual PRs #1/#2/#3 + issue #4; dashboard 1YosD7u4NzfLTDVXfw4o; plan `docs/store/localization-plan.md`.
### 2026-09-07 — The Core string layer carries no prose: `CoreMessageCatalog` resx-backed, all 7 raw-prose composers migrated
**Context:** Localization Phase D, the Core-refactor half (plan items 1 & 2). Phase B put Core's *result-type* prose behind a key+data boundary and `CoreStringBoundaryFenceTests` banned `string Message` in Core — but the fence only catches that one name, and seven composers evaded it by emitting finished English under other shapes (`Banner`, `Text`, `Line`, a bare `string` return). Those seven, plus `CoreMessageCatalog` itself still returning literal English, were the last Core prose the translation sweep could never reach. A v1.26 localized smoke had already shown the cost: the app was about half localized, because the catalog was not the whole UI.
**Consequences:** Done as eight small PRs, one composer per PR after the catalog. **Part A (#164):** `CoreMessageCatalog` resolves every Kind through a `CoreMsg_*` resx key via `Loc` (history count via `Loc.Plural`), so the App's sentence layer is now translatable and the hand-written `Strings.cs` accessor is retired for runtime key lookup. **Part B (#165–#171):** each composer stopped emitting prose. Two patterns emerged by whether Core still consumed the composer: where a Core result fed it, Core now carries DATA and the App composes — `RobloxCompatChecker` returns `CompatDrift` (direction enum + versions, #165); `DiagnosticsCollector`'s snapshot became `string?` versions + `bool MultiInstanceHeld`, with the System-health panel localizing and the support bundle staying English by policy (#167); `AccountTransportException` (#168) and `InvalidThemeException` (#169) carry a Kind (+ Detail) and dropped their caller-message ctors so prose can't return, the App rendering the sentence — the transport one strengthening its no-oracle-leak invariant in the process. Where NO Core type consumed the composer, it MOVED WHOLE into the App, resx-backed: `SessionHistoryRowName` (#166), `MultiInstanceStatusLine` (#170, "Multi-Instance" kept verbatim as a product noun), and `AlertStatusLine` (#171, nine sentence keys + localized channel fragments joined by a localized connector; `#channel`/provider names pass through as data). All new keys are English-only in the neutral resx (satellites fall back) until the step-4 translation pass. Deliberately English by policy, reconfirmed here: the diagnostics support-bundle body, external notification payloads, and product nouns. **CI-health cost worth recording:** the wall-clock flake family (`AppStorageDefenderTests`, `FpsCapSettlerTests`) failed one arch on roughly half these PRs — pre-existing, arch-asymmetric, timing-sensitive, always green on rerun and standalone — and a dedicated fix (injected clock or a serial `DisableParallelization` collection) is the right follow-up. **Still open in Phase D:** item 3 (the ~430 App-side composed strings + the `x:Static`→`{loc:Loc}` codemod + VM `CultureChanged` wiring for the live toggle), item 4 (9 XAML misses), item 5 (translate all new keys ×6), then guards and v1.27.
**Evidence:** PRs #164 (Part A) and #165–#171 (Part B, one composer each), all merged to main 2026-09-07, each green after at most one rerun of the documented flake; full unit suite 2031 pass at each step; `CoreStringBoundaryFenceTests` still at zero; plan `docs/store/localization-plan.md` (Core-refactor-DONE section).
### 2026-09-07 — The App speaks entirely through resources: Phase D step 3 done, the UI is fully localizABLE
**Context:** Localization Phase D, the App-side half (plan items 3 & 4). Core carried no prose after Part B, but the App still composed ~430 English strings in view-models, Settings summaries, code-behind `$"…{ex.Message}"` patterns, formatters, and a handful of XAML literals the Phase C sweep missed. A v1.26 localized smoke had shown the app about half-localized. Este chose to plan step 3 first (spec + batch-1 plan written), picked the live-toggle model ("Option 1": long-lived surfaces subscribe `CultureChanged`, on-demand pages read culture at construction, momentary strings get resx-only), and set the cadence to autonomous-with-milestone-reports for the remaining batches.
**Consequences:** Done as **15 small PRs (#172–#189)**, one coherent surface each, every one build-/unit-/CI-green (x64+arm64) before squash-merge. **~457 new neutral-resx keys** (`CoreMsg_*`/`Shell_*`/`Plugin_*`/`Diag_*`/`Tray_*`/`Discord_*`/`Badge_*`/…), English-only until step 4. `Loc.Plural` was extended to carry extra format args ({0}=count, {1..}=extra). The live toggle is real: `MainViewModel` and `ShellWindow` subscribe `TranslationSource.CultureChanged` (unsubscribe on teardown) and re-narrate in place — the shell because its Settings page holds the language selector. The category treatment held across every surface: displayed-on-long-lived → resx + `CultureChanged`; on-demand window/page → resx at construction; momentary catch/event-time → resx template at the moment; plural → `Loc.Plural`. Dictionaries that render on-demand (plugin capability descriptions, the caption-colour palette) hold resx KEYS resolved at call time, never English baked at static-init (that would freeze the culture). Item 4 (batch 15) cleared the last XAML literals — MAIN/DEFAULT/PRIVATE/AVAILABLE badges (DEFAULT/PRIVATE reuse existing Squad/History keys) and the SquadLaunch link help (mixed-`<Run>` paragraph collapsed to one translatable sentence, URLs verbatim). Two guards close it: the pre-existing `LocKeyParityFenceTests` (every `{loc:Loc Key}` resolves) and the new `NoRawXamlProseFenceTests` (no raw-English Text/Header/Content/ToolTip/Title/PlaceholderText attribute or inline text node, carving out markup extensions, decoded glyphs/punctuation, and URLs/domains). `BrandNameFenceTests`' display-sink vacuity floor dropped 20→5 in the same commit as the reduction it measures. **Scope calls recorded:** installer-thrown `PluginInstallerException` messages stay English (they surface only via the localized `{ex.Message}` wrapper and flow into support logs — same treatment every `ex.Message` gets; a Kind-based refactor is the deferred proper fix); the Discord Rich Presence payload stays English (external payload); `SettingsPage` live-refresh is deferred (its summaries flip on next populate, not mid-toggle — a small follow-up subscribes it to `CultureChanged`). **CI-health:** the wall-clock flake family (`FpsCapSettlerTests`, `AppStorageDefenderTests`) forced a rerun on a few PRs and one x64 job cancelled once (infrastructure, arm64 green on identical code); always green on rerun. **Still open in Phase D:** step 4 (translate the ~457 keys ×6 via the catalog pipeline + verifier + `PRODUCT_NOUNS` guard) and the deferred Settings wiring, then re-cut v1.27 (version bump, MSIX ×2 arch, GitHub release) and the Partner Center submission (the held v1.26 work, re-versioned).
**Evidence:** PRs #172–#189, all merged to main 2026-09-07; full unit suite 2040 pass (2038 + 2 guard tests) at the close; new `src/ROROROblox.Tests/NoRawXamlProseFenceTests.cs`; extended `App/Localization/Loc.cs` (`Plural` args); spec `docs/superpowers/specs/2026-09-07-l10n-phase-d-step3-app-strings-design.md`; plan `docs/store/localization-plan.md` (App-side-extraction-DONE section).
### 2026-09-07 — RoRoRo is fully localizED: the 6 satellites carry the whole catalog (Phase D step 5/translation)
**Context:** Localization Phase D, the translation step. With the App speaking entirely through resources (step 3) the neutral catalog stood at 1015 keys, but the six satellites (fr/de/ru/pt-BR/pl/es) still held only the 483 wave-1 static-XAML keys — so 532 Phase D keys (the Core-boundary keys + the step-3 App-extraction keys) rendered English in every non-English culture. This was the last thing between the held v1.26 and a complete v1.27. Este chose to run the translation as multi-agent orchestration.
**Consequences:** A 12-agent translation workflow (one translator + one adversarial reviewer per language) produced the 532×6 ≈ 3,200 strings, then each verifier reviewed for product-noun leakage, format-token preservation, CLDR plural grammar, and brand voice — making real grammatical fixes rather than rubber-stamping: distinct ru/pl genitive plural forms (клиент/клиента/клиентов; uprawnienie/uprawnienia/uprawnień, not English-mirror stubs), a French gender-safe placeholder apposition (a `{0}` that can be masculine *jeton* or feminine *clé*), the pt-BR decimal separator (2,6 GB, matching the `{0:F1}`-rendered numbers). Each verifier wrote a per-language catalog to scratch; a deterministic merge folded the 532 new keys into the source-of-truth `ui-<culture>.json` (validated exact-set/no-overlap/no-empty first), and the existing pipeline finished the job: `lint-translations.py` confirmed all six clean (1015 keys, product nouns English, format-token multisets preserved), `gen-culture-resx.py` regenerated the satellites (it refuses an incomplete catalog), and `export-ui-translations.py` rebuilt the verifier dataset. The app is now localizED, not merely localizABLE — the goal the whole arc (Phases A–D) was pointed at, and the reason v1.26 was held. **Verification honesty:** this pass leaned on the in-workflow adversarial reviewers plus the deterministic lint, NOT the external translation-verifier MCP, which times out at full-app scale (its own open issue #13, recorded since the Phase C pilot); the verifier stays available for an incremental spot-review, and any string is correctable post-hoc by editing `ui-<culture>.json` and re-running the cycle. **Still open (release territory, Este-gated):** an optional verifier spot-review; the small deferred `SettingsPage` live-refresh wiring; then re-cut v1.27 (version bump via `finalize-store-build.ps1`, ci.yml green on main, Store MSIX x64+arm64, GitHub release, the three-surface listing audit) and the held-since-v1.26 Partner Center submission — the submission click is Este's.
**Evidence:** PR #191 (merged 2026-09-07; x64 green first run, arm64 the known `AppStorageDefenderTests` wall-clock flake, green on rerun — translations are arch-independent so x64 confirmed correctness); full unit suite 2040 pass incl. the per-language `UiCultureTests` theory; workflow `wf_02327030-7df`; dashboard `tK3v4PnC1hB8XNiFVlTP`; pipeline `scripts/translate-cycle.py` + `lint-translations.py` + `gen-culture-resx.py`.
### 2026-09-08 — The Store Listing Console becomes the standard pre-submission tool for every 626 Labs Store app
**Context:** v1.27's Partner Center submission was 10 listing rows x 16 fields across 7 languages, and Este cannot proofread most of it by eye ("It's like I am staring at a different language"). The failure mode was never writing the copy — it was transcribing it correctly while switching between an editor and a browser in Polish. `scripts/build-listing-console.py` generates one self-contained page holding every field for every listing, in the order the Partner Center form actually asks for them. Este's ruling after using it through the live v1.27 submission: it is the tool for every MS Store release, and the port list is 626Labs Mod Manager, SnapSnip, RtClickToPng, and RBX15.
**Consequences:** Reordering the page to mirror the real form surfaced four defects that had gone unnoticed in the hand-maintained sheets: **Product name was missing entirely** (a required field — it holds the per-language reserved names); **Short description was capped at 200** when the form recommends 270, and sits under Supplemental fields rather than at the top; **Copyright and Trademark were two blocks** when Partner Center has one combined field; and **keywords fell back to English on all six translated listings** — the costliest, because keywords are the SEARCH field, so English there does not read oddly, it makes the listing unfindable by anyone typing their own language. Keywords are now per-language and chosen for what people actually type (`launcher` and `multibox` stay English everywhere; Russian gets Cyrillic `роблокс`). Screenshot captions were translated in the same pass, and caption 01 was reworded off "its own Stop button" because that label is localized now (pl `Zatrzymaj`, de `Stoppen`) — captions describe actions, never quote UI labels. Two additions came from operating it live: **screenshot thumbnails** (ten filenames all look alike; one glance at the frame does not) and the **reviewer letter pinned at the bottom**, so each release carries its own Notes for certification. Three properties are load-bearing and must survive any port: the file is **pure ASCII** with every non-ASCII character escaped, because a misdecoded document puts mojibake in the DOM and the copy buttons would paste mojibake into the Store; paths are **repo-relative**, because the pre-commit local-path guard correctly rejected the absolute ones that would have leaked a username into a public repo; and thumbnails are **base64 data URIs**, because the published artifact's CSP blocks images from every origin. It generalizes cheaply because it is a generator, not a document — porting is a config change (`LISTINGS`, `PRODUCT_NAMES`, `SLOTS`, image filenames, reviewer-letter path), not a rewrite. **Also corrected this pass:** `localization-plan.md`'s "screenshots may carry over from the default language (the UI is English regardless — honest either way)" was written before the app was localized and its justification has inverted; captions and keywords are translated as of v1.27, the screenshot IMAGES still carry over English, and that is now a flagged v1.28 item rather than an honest default.
**Evidence:** commits `d4e859d` (form order), `afabf61` (captions + keywords), plus the thumbnails/reviewer-letter pass; `scripts/build-listing-console.py`; `docs/store/listing-console.html`; dashboard `l13i1O1o6aJRPSfXC0xQ` (logged against 626 Labs — Portfolio Hub, `qNCk86nujUfrHEbRU2jy`). RtClickToPng is not yet in the project registry and needs an entry before it can be tracked.
### 2026-09-09 — External metric alerts: the binary is a generic metric watcher and names no vendor
**Context:** The Pet Sim 99 clan monitors battle contribution rates by hand and posts in Discord when a member drops off. Este: "during clan battles they could set their ppm or pph to a certain level and it would alert them if they were below for xx amount of time." The failure being caught is NOT disconnection — presence-as-truth and the drop-out alert already cover that. Asked what the clan actually finds when it pings someone, Este listed: "macro drifted away from zone, wrong loadout, hasn't upgraded, hasn't hatched stronger pets... Sometimes disconnected, but we have that covered." That is an account genuinely in the game and genuinely earning too slowly, which no existing signal sees. Two candidate sources were tested against reality before designing. **On-screen OCR was rejected**, despite Ur OCR already reading the screen and diamonds being permanently in the HUD: Este — battles "have their own scores... typically not in the same area that you score points in," so the only always-visible number decouples from the metric precisely when it matters. A proxy that fails under the conditions being measured is worse than no detector. **The PS99 public API was live-verified end to end** on 2026-09-09: `/api/activeClanBattle` gives the live `configName`, and the legacy `/api/clan/{name}` returns `Battles.<configName>.PointContributions[]` as 75 `{UserID, Points}` entries for a clan at rank ~1200 of 169,161 — which settles the sampling question, because the `/v1/clans/*` aggregates sample the top 25/100 and the legacy lookup does not. Two facts from that verification shaped the design and are recorded because they are the two ways an implementer loses an afternoon: **the vendor's own published response shape is stale** (`legacy/README.md` documents a `Contribution.Battle[]` key the live response does not have at all, so anyone coding from the example gets an empty array and concludes the clan has no data), and **the value is cumulative, not a rate** — points-so-far-this-battle, so points-per-minute is a derivative the client computes from two samples, which is what forces local history into the design. Freshness was the thing most likely to kill the feature and did not: clan endpoints carry a 3-minute server cache and do NOT share the 48/day per-player refresh quota. **Their TERMS.md is the constraint that shaped the architecture rather than just the paperwork:** the API is "for non-commercial and personal use only," and RoRoRo is free but is distributed on the Microsoft Store by 626 Labs LLC.
**Consequences:** **The shipped binary contains no endpoint, no field path and no vendor name.** A plugin the user installs fetches and extracts; a signed manifest describes the shape; core keeps history and decides. The binary is a generic metric watcher and the person calling anyone's API is a clan member on their own machine for personal use. Este's framing, and the design's: "we can accept any shape... it's not always points per minute; the points aren't always the same." **The test to apply to any future change: does the shipped binary or the 626-hosted manifest name Big Games? If yes, the separation is a fig leaf.** Three consequences follow. **(1) Thresholding lives in core, not the plugin.** The plugin reports `(subjectId, metricId, value, observedAt)`; `MetricAlertCoordinator` RETURNS triggers rather than sending them, and `AlertDispatcher` routes them through the existing `AlertRouter`. That is the only reason mute, per-(account, kind) cooldown, coalescing and fallback-to-Local apply to `AlertKind.MetricBreach` for free. A plugin that could page directly would bypass all four, and "a bad night becomes forty notifications" is the one outcome this feature must not produce. `MetricRoutingTests` was written expecting zero production change and got it, so the inheritance is proven rather than asserted. **(2) Three rule kinds, not one.** `Rate` (derivative below a floor), `Level` (crosses a threshold in a stated direction), `Event` (the value changed) — because "points per minute" is too narrow for a scoring shape that varies per battle. **(3) Unknown is never zero.** An unmeasurable rate returns `null`, never `0`. Zero is the alert condition, so conflating them pages every user at startup and after every counter reset; three places in core defend it and three tests pin it. That last invariant is also what the whole-branch review caught coming back at the DISPLAY layer: the observed value was being poured through `AlertTrigger.PrivateBytes`, a `long?`, so a Level rule on a 0.0-1.0 ratio rendered "at 0" for 0.79 and for nothing at all alike. `AlertTrigger` gained a trailing optional `double? MetricValue` — trailing and optional means the four older kinds and all seven existing construction sites compile untouched. The same review caught a second defect per-task review structurally could not see: two rules may legitimately share a metric id (that is why three kinds exist), and when both breached, one account produced two triggers, which `AlertRouter` grouped by kind and `WebhookPayload` rendered as "2 accounts" with the same alt listed twice at two different values — in the clan channel, the one destination that deliberately uses REAL names. Fixed in the coordinator, never the router, whose per-batch behaviour is shared with four shipped kinds. **Deliberately out of scope, recorded rather than hidden:** alerting the clan leader about everyone (Este's "both, but def A") cannot be done from a player's own machine — it needs a server-side watcher and its own privacy reckoning, and it shares the dead-PC gap the phone-alerts spec already records as unscoped. **Carried into plan 2 as binding, in the spec's §6:** the opt-in setting currently HAS NO READER — the feature is off today because `MetricBreachDestinations` is empty, not because the toggle says so, and plan 2 must enforce it at the RPC ingress or the toggle is decorative.
**Evidence:** spec `docs/superpowers/specs/2026-09-09-external-metric-alerts-design.md` (§0 records every live-verified fact, including the stale vendor docs); plan `docs/superpowers/plans/2026-09-09-metric-alerts-core.md`; PR #207 (plan 1 of 3, 12 commits, full solution 2092 unit + 24 harness pass, 1 harness skip by design); `Core/Metrics/` (`MetricObservation`, `MetricHistory`, `MetricRule`, `MetricEvaluator`, `MetricAlertCoordinator`). Plans 2 (plugin RPC) and 3 (signed manifest + reference plugin) are not yet written.

**Corrected 2026-09-11:** Plan 2 wired the setting enforcement (reject observations while off at the RPC ingress), and the destination list now defaults to the local desktop toast. The binary no longer ships off-by-default because of an empty destination list; it ships off because an opt-in setting defaults false, a rules file must exist, and a plugin must hold the capability the user granted.

**Corrected 2026-09-11 (feat/metric-alerts-close-out):** Plan 3 — the signed manifest and reference plugin — is dropped outright, not merely "not yet written." Two findings killed it: §1.5's signing rationale ("names URLs the plugin will call") contradicts §1.6 ("the endpoint URL … entered by the user in plugin settings"), and the plugin/core split already left the manifest's four payloads with nothing to do. `LocalFileMetricRuleSource` is the permanent rule source. See the decision entry below and the 2026-09-11 banner at the top of the spec.
### 2026-09-11 — The signed metric-alerts manifest is dropped; the local rules file is the permanent source
**Context:** Este's call, closing out the metric-alerts feature (`docs/superpowers/plans/2026-09-11-metric-alerts-close-out.md`). Two findings killed plan 3's signed, 626-hosted manifest before it was ever built. **First**, the spec contradicts itself in the two clauses that justify it: §1.5 says the manifest "names URLs the plugin will call" and that this is precisely why it must be signed; §1.6 says the endpoint URL is entered by the user in plugin settings. If the user supplies the URL, the manifest names none, and §1.5's signing rationale does not hold. **Second**, the manifest's job dissolved once the plugin-fetches/core-decides split (§1.2) landed: its four payloads — a discovery request, a fetch template, an extract path, and rule parameters — split three ways straight to the plugin, which the user builds and updates freely, and one way to a duplicate of the local rules file that already ships.
**Consequences:** No signed manifest and no reference plugin, ever, for this feature. `LocalFileMetricRuleSource` (`%LOCALAPPDATA%\ROROROblox\metric-rules.json`) is the permanent rule source, unsigned by design — a rule names a metric id, a kind, a threshold and a window, never a URL, so there is nothing here that signing would protect (the §2 "unsigned manifest, rejected" reasoning turns out to be exactly why this file's own lack of a signature is correct). Dropping the manifest is the strongest form of the §1.6 separation, not a retreat from it: 626 Labs now hosts nothing about any game at all, rather than a file that describes one. The honest cost, accepted: a field-path change now means every user updates their own plugin, instead of one re-signed manifest reaching everyone — acceptable because the plugin is the user's own and was never distributed by 626 Labs. Eight sites across `src/` and `docs/` that promised the manifest was coming were corrected to say it is not: four code comments (`App.xaml.cs`, `MetricReportSinkAdapter.cs`, `IMetricRuleSource.cs`, `DiscordConfig.cs`), the spec (banner-corrected at the top plus §1.3 and §1.5, per the standing rule not to rewrite it, with §2's rejected-unsigned-manifest entry left in place and banner-confirmed), `docs/features.md`'s metric-alerts row, and `docs/superpowers/smoke-metric-alerts.md` (the manifest-rotation and bad-signature rows removed outright — they described something that would never exist; the no-vendor-name row kept and reworded to point at `NoVendorNameFenceTests`, which fences the vendor's company name and its API acronym, deliberately **not** the game's name, which the app has surfaced elsewhere since long before this feature existed).
**Evidence:** `docs/superpowers/plans/2026-09-11-metric-alerts-close-out.md` ("The decision this plan records"); `docs/superpowers/specs/2026-09-09-external-metric-alerts-design.md` (2026-09-11 banner + §1.3/§1.5/§2 corrections); `src/ROROROblox.Tests/NoVendorNameFenceTests.cs`; the 2026-09-09 metric-alerts entry above, corrected the same day.

### 2026-09-12 — Ur Score is the reporter, and a report policy is the only thing that may cross into RoRoRo
**Context:** v1.28 shipped metric alerts with nothing reporting a number, which was the 2026-09-09 design's deliberate consequence: the binary holds no endpoint, no field path and no vendor name, so a plugin has to supply the value. Building that plugin raised the question the split had deferred — a plugin that reads a third-party API holds clan standings, member lists, usernames and raw response bodies, and a plugin process can call any host RPC its consent grants. Este: "I only want what we want to pass through to the app to be able to pass." Named the **report policy**.
**Consequences:** Ur Score (`github.com/estevanhernandez-stack-ed/Ur-Score`, private, PR #1, 127 tests) reaches RoRoRo through exactly one call, and a single gate stands in front of it. `src/Core/ReportPolicy.cs` applies three checks to every outbound report — the metric id is one of the ids the policy knows, the subject is in a set of allowed subjects **copied at construction** so a later mutation of the caller's list cannot widen it, and the value is a finite number. A test fence then scans `src/` for three needles: `ReportMetricAsync`, `typeof(IHostClient)` and `GetMethod(`, with exemptions listed as exact path-relative strings rather than patterns, so a second path to the host cannot be opened without editing the fence in the same commit. The vendor is named in exactly one file (`src/Source/ClanClient.cs`), which is also the only file holding a URL; the clan id sits in config so the endpoint stays compiled in and the target does not. **Off by default**, and the app-side feature is called *Score Watch* rather than the vendor's or the game's vocabulary. Every rejection names the keys that were actually present, because the shapes these APIs return are not stable and "no match" without the shape is unactionable. The honest cost, accepted: the policy cannot stop a plugin reporting a *wrong* number, only a number about something it was not allowed to report — value correctness is the plugin author's, and the thresholds are the user's.
**Evidence:** `Ur-Score` PR #1 (48 commits); `src/Core/ReportPolicy.cs`; `tests/ReportPolicyTests.cs` (the three-needle fence); `src/Source/ClanClient.cs` (the only vendor reference); the 2026-09-09 metric-alerts entry above and its 2026-09-11 correction, which is what made a reporter necessary. Still outstanding before it is installable: an icon, a catalog entry, and a published RoRoRo 1.28 so `minHostVersion` refers to something real.

### 2026-09-15 — Metric alerts are worded from the rule that fired, and one plugin read is one alert
**Context:** The first live run with a real reporter (2026-09-15, RoRoRo 1.28 Store, a temporary Level rule "Diamonds above 0" on `ps99.diamonds`) sent 24 notifications for one Ur Score read: 8 accounts x Local, Mine and Phone, each titled `CElCPapa — ps99.diamonds` over the line `• CElCPapa — ps99.diamonds at 2974993`. Two causes. `AlertTrigger` never carried which rule fired, so `WebhookPayload` could print only the metric id and a bare number. And a plugin reports one `ReportMetric` per account while `AlertRouter` groups only the triggers that arrive in one call, so every account became its own alert. Spec `docs/superpowers/specs/2026-09-15-metric-alert-wording-design.md`, approved by Este the same day. Before dispatch, the controller added three rulings (C1-C3) that each knowingly deviate from that spec; all three are approved and are recorded as a banner at the spec's top rather than a rewrite of its body.
**Consequences:** A rule row takes an optional `label` (normalised to one trimmed line of at most 40 characters). The trigger carries the `MetricRule` itself (`AlertTrigger.Rule`, trailing and optional like `MetricValue`), and `WebhookPayload` words the alert from it: Rate "stopped climbing" with the measured rate, window and floor; Level "fell below" or "went above" the threshold with the current value; Event "changed". Numbers use invariant-culture thousands separators, because the sentence around them is English. A new Core `MetricBreachBatcher`, owned by `MetricReportSinkAdapter`, holds breaches for 5 seconds from the first and raises one group per (metric id, rule) as one `AlertsRaised`. Routing and dispatch logic are unchanged apart from the C1 cooldown key (the router's check and the dispatcher's stamp both build it with `AlertCooldownKey.For`) and the per-destination length envelope under C2, and the App wiring changes only in exit order (below), so one group becomes one alert per destination, and mute and desktop fallback apply exactly as before. **C1, built:** a metric breach's cooldown is keyed by account and metric id, not account and kind — `AlertCooldownKey.For(trigger)` (`Core/Discord/AlertRouter.cs`), read by the router's filter and stamped by the dispatcher after every send — so two different stats breaching for one account in the same read both alert; every other alert kind keeps the per-(account, kind) cooldown. **C2, built:** a grouped alert's account lines are capped to one 992-character body shared by every alert kind (not only metric groups, because a large drop-out group overflows Discord the same way), which keeps a Discord message at or under 1,247 of its 2,000-character limit and an ntfy body at or under 3,727 of its 4,096-byte limit; Pushover titles are separately capped at 250 characters, because a rule without a label puts an unbounded plugin-supplied metric id there and an over-limit 400 would latch the phone off for the session. Over the cap, the body ends with "and N more." The desktop toast gets its own, tighter envelope (found by the final whole-branch review the same day): the tray balloon holds 63 title and 255 text characters (Hardcodet.NotifyIcon.Wpf 2.0.1's `NotifyIconData`, read by reflection) and the shell cuts anything longer mid-line with no marker, so `PayloadLimits.For(AlertDestination.Local)` (`Core/Discord/PayloadLimits.cs`) builds the Local payload at 63/255 with the same "and N more" — the owner's 8-account Rate group names 3 accounts on the desktop and says 5 more — while Mine, Clan and Phone keep 250/992. The payload is built once per routed destination, so a desktop fallback for an unconfigured webhook gets the toast's envelope too. Every title cut, at either envelope, keeps the wording's verb and threshold whole ("went above 1,000,000") and shortens the label, then the name, with an ellipsis; only when the verb and threshold alone would take more than half the title is the title's front kept instead. **C3, built:** every webhook POST — one send site, `DiscordWebhookSender`, so all five alert kinds — now sends `allowed_mentions` with an empty `parse` array, so a label, metric id or account name containing `@everyone`, `@here` or a role mention can never ping the shared clan channel. The four other alert kinds never pass through the batcher. Pending groups are dropped, not flushed, on exit: `App.OnExit` disposes the metric sink right after the plugin host stops and before the rest of teardown (a source fence, `MetricSinkExitOrderFenceTests`, pins the order), so nothing new arrives and nothing pending sends mid-teardown; a group whose window had already closed is already dispatching and is not recalled. The honest costs, accepted: every metric alert lands up to 5 seconds later; a reporter that spreads one read over more than 5 seconds gets two alerts for it; the shared 992-character remote body makes Discord and ntfy show "and N more" earlier than their own limits would otherwise force — at about 28 dropped-out accounts, or about 16 Rate lines, whichever kind of alert it is; the desktop toast names far fewer (about 3 Rate lines), and Windows' own rendering of the balloon as a toast may clip further than its 63/255, which no automated test can see, so a by-eye look at a 4-account-plus Rate toast belongs in the owner's live run; two groups for the same metric but different rules can both alert one account if they close within milliseconds of each other, because the dispatcher stamps the cooldown after sending rather than before; and `WebhookCatcherTests.AcceptLoop_ABadRequestThatFailsMidRead_CostsOnlyThatOneRequest` failed once under full-suite load during this cycle and passed 5/5 alone — a pre-existing load flake, not caused by this change, left for the backlog.
**Evidence:** plan `docs/superpowers/plans/2026-09-15-metric-alert-wording.md` (Controller rulings C1-C3); spec `docs/superpowers/specs/2026-09-15-metric-alert-wording-design.md` (2026-09-15 banner); `Core/Metrics/MetricBreachBatcher.cs` and `Tests/Metrics/MetricBreachBatcherTests.cs`; `Core/Discord/AlertRouter.cs` (`AlertCooldownKey`) and `Tests/Metrics/MetricRoutingTests.cs`; `Core/Discord/WebhookPayload.cs` (`BodyLimit`, `TitleLimit`) and `Tests/Discord/WebhookPayloadTests.cs` (`TheLiveTestCase_ReadsAsASentenceWithSeparators`); `Core/Discord/PayloadLimits.cs` and `WebhookPayloadTests.ForTheToast_TheOwnersEightAccountRateGroup_NamesWhatFits_AndSaysHowManyMore`, `AlertDispatcherTests.DispatchAsync_AnEightAccountGroup_ToastsWhatFitsTheBalloon_AndPostsEveryName`; `App/Discord/DiscordWebhookSender.cs` (`allowed_mentions`) and its test; `Tests/Metrics/MetricReportSinkAdapterTests.cs` (`EightAccountsInOneRead_AreOneAlertOfEight`, `MetricSinkExitOrderFenceTests`); smoke row "Breaches from several accounts in one read become one alert" (`several-accounts-one-alert`); commits `dc44992`, `477554e`, `b245ef8`, `9318c4b`, `ae33ec7`, `649f1f5`, `a02fa24`, `ab0b35e`; the PR that merges `feat/metric-alert-wording`. Full-suite unit tests went from 2,258 (before Task 1) to 2,298 (after Task 4): +40 across the four code tasks (Task 1 +5, Task 2 +19, Task 3 +15, Task 4 +1), not the plan's estimated +30 — the difference is the C1-C3 tests, which the estimate predated. The final-review fixes (the toast envelope and the exit order) added 13 more, for 2,311. Harness stayed at 27 passed, 1 skipped by design, throughout.

### 2026-09-20 — A metric alert fires on the crossing, never on the state; and an install that could never finish
**Context:** Two multi-agent panel reviews of Ur Score, run before its new clan-and-field metrics were handed to a 40-person clan: a five-dimension adversarial defect review, then five veteran-player personas asked what they would want. Four of the five players picked the same defect independently, arriving from five different problems. `MetricEvaluator.EvaluateLevel` read `Latest()` and compared it to the threshold; `EvaluateRate` did the same over its window. Neither asked whether the condition was ALREADY true, so a condition that stayed true was a fresh breach on every observation, with `AlertRouter`'s five-minute cooldown the only brake — at the clan recipe's 180-second interval, a notification roughly every six minutes, for hours, on every phone the rule was set on. Separately, GitHub issue #136 ("Timeout request when attempting plugin install", v1.21): `PluginInstaller` used the registered `HttpClient` with no `Timeout` set, inheriting the 100-second default, and `GetAsync`'s default completion option buffers the whole body — so a multi-megabyte `plugin.zip` on a slow line could never install, at any point, however many retries.
**Consequences:** Level and Rate now require a CROSSING: true now, and not true one sample ago, via a new `MetricHistory.Previous`; a rate's previous state is the same window ending at that sample's time. `Event` already worked this way by construction. The cooldown is untouched and deliberately so — it is rate limiting, which is a different question from whether something still true is news, and conflating the two is what hid this for four releases (the test that asserted the old behaviour argued exactly that conflation in its own comment, and is now reversed and says why). A series with one sample has no previous state and stays quiet, which is also the restart behaviour since the coordinator's history is in memory: a condition that was already true is not re-announced at startup, chosen over paging everyone whose condition is still true on every launch. The MetricSmoke tool needed the same change, since its rows were single reports of `BreachingLevel` written against the old evaluator and would have reported false failures: `ScenarioContext.ReportAsync` sends a non-breaching baseline once per (subject, metric) and only for metrics whose canonical rule is a Level, leaving the Rate rows' sample sequences untouched because those sequences ARE their assertion. `PluginInstaller` gains a named `DownloadTimeout` of ten minutes, streams the zip with `ResponseHeadersRead`, and turns a timeout into a sentence that says what to do instead — including unzipping into the plugins folder by hand, which works, because a plugin found there acquires consent on first launch (2026-07-03). And a metric reported with the `Guid.Empty` subject — the documented global carrier, which every one of Ur Score's six clan numbers uses — rendered as `" — Clan points went above 9,000,000,000"` over a body of `"•  — now 9,040,000,000"`, because `ResolveAlertNames` answers an unmatched id with two empty strings and the empty noun was pasted in front of an em dash; with no noun the label IS the subject and the dash goes. Every trigger in `WebhookPayloadTests` had been built with a real name, so the suite was green straight through it. **Correction to the 2026-09-15 entry above:** that entry left `WebhookCatcherTests.AcceptLoop_ABadRequestThatFailsMidRead_CostsOnlyThatOneRequest` on the backlog as a load flake. It is fixed here, and the diagnosis is sharper — the test waited a flat 200 ms for the server to record a mid-read fault, which is a guess about a machine rather than a fact about the server. Adding five unrelated tests to the assembly was enough extra load to make it lose that race deterministically in a full run while still passing alone. It now waits for the fault itself. **Deliberately not included:** the recovery edge (an all-clear when a condition crosses back) — a new notification type with its own wording and routing, not a correctness fix, and bundling it would hide this change inside a feature. **One panel claim was checked and rejected rather than actioned:** that Ur Score's threshold default of 100 "cannot fire, ever". It applies only to Rate rules, where a 100-a-minute floor is a legitimate stall detector; the real improvement there is showing the current number beside the box, which is a feature, not a one-line fix.
**Evidence:** PR #216 (`fix/metric-alerts-fire-on-the-crossing`) and PR #215 (`fix/plugin-install-timeout-and-accountless-alerts`), both green on x64 and arm64. `Core/Metrics/MetricEvaluator.cs`, `Core/Metrics/MetricHistory.cs` (`Previous`), `Core/Discord/WebhookPayload.cs` (`MetricTitle`, `MetricLine`), `App/Plugins/PluginInstaller.cs` (`DownloadTimeout`, `TimedOut`), `App/App.xaml.cs`, `tools/MetricSmoke/Scenarios.cs` (`SmokeRules.QuietLevel`, `ScenarioContext.BaselineIfLevelAsync`). Eight tests changed meaning and each was rewritten to state the new contract rather than patched to pass: `MetricEvaluatorTests` (plus new `Level_StayingBreached_IsAnnouncedOnce` and `Rate_StayingUnderTheFloor_IsAnnouncedOnce`), `MetricAlertCoordinatorTests.AConditionThatStaysTrue_IsOneTrigger_NotOnePerObservation` (reversed from `TheCoordinatorDoesNotDeduplicate_TheRouterDoes`), `MetricReportSinkAdapterTests` x3, `ScenarioTableTests.TheValuesTheScenariosCallBreachingDoBreach`. 2,314 unit + 27 harness pass, three consecutive full runs. Ur Score 0.5.3 ships the other half: `MetricRule.Label` is plugin-supplied and becomes the alert's title head, so a clan number's label now starts with the clan's name ("K0i2 clan points") while the metric id stays shared — which is what lets a leader name one id and have forty people each see their own clan on their own phone.

### 2026-09-23 — Known Roblox issues ship as a signed feed, matched to the version a launch will run

**Context:** Twice a clan member blamed RoRoRo for a Roblox fault: first a memory leak, which is how the memory watchdog and Recycle came to exist, then on 2026-09-22 a window that froze on drag until the Windows key was pressed, traced into Roblox's own render call on 0.739. Both answers existed and had nowhere to live in the app. Spec `docs/superpowers/specs/2026-09-23-known-roblox-issues-design.md`, approved by Este section by section the same day.
**Consequences:** A separate `known-issues.json`, not entries folded into `roblox-compat.json` (a wording fix must never risk the file that carries the mutex name) and not an unsigned Pages file (anyone who could change it could show the whole clan a fake "fix"). It is validated by the app's own parser inside `tools/CompatSigner`, so CI cannot sign a file the app would refuse; signed with the compat key (one product, one trust surface); attached to every release by `release.yml`, with a guard test, because the app reads only the release marked Latest — the gap that left the plugin catalog at Ur Score 0.3.5 for months. Entries are matched against `GetHandlerRobloxVersion` (what a launch will run), falling back to the installed read, which F-104 measured as a coin flip during a launch batch; the version gates only the notice and the count, never the page. Three corrections were made while planning, recorded in the spec: the version source; Roblox's `FileVersion` is `0, 740, 0, 7400927`, which `Version.TryParse` rejects, so this feature normalises it; and the main window's notice area is a stack of rows, so the known-issues row yields to the contested warning rather than to an empty slot. `KnownIssueFeatureRoute` is `public` only because a test passes it as a parameter of a public `[Theory]` method (C# CS0051); it is not an API meant for use outside the app. **Found and deliberately left:** `RobloxCompatChecker.CheckAsync` passes that same raw comma string to `Version.TryParse`, so its version-drift banner can never fire. Fixing the parse would show a drift banner to every 0.740 user the day it shipped, because `knownGoodVersionMax` is still 0.729.24 — it needs its own decision.
**Evidence:** plan `docs/superpowers/plans/2026-09-23-known-roblox-issues.md`; `Core/KnownIssues/`, `App/KnownIssues/`; `KnownIssuesPublishingFenceTests`; `KnownIssuesFeedTests.ChangingOneByteOfTheSavedCopyGetsItIgnored`, checked by breaking the verification and watching it fail; the render PNGs in all four built-in themes; a live run is pending with the owner.

### 2026-09-29 — A flagged account follows the main on every launch, and auto-rejoin lives in the host and runs on presence

**Context:** One alt lands on Roblox's "Verifying you're not a bot" page whenever it joins directly, and was flagged `JoinViaFriend`, but only Squad Launch read the flag. Every other launch path joined it directly. Separately, alts that were idle-kicked overnight sat on the Disconnected dialog with their windows open while a keep-alive plugin reported them active. The first draft (2026-09-27) put captcha recovery in Ur OCR as a text trigger on the verification page. Este approved the host-side, presence-based design instead on 2026-09-29. Spec `docs/superpowers/specs/2026-09-27-join-via-friend-everywhere-design.md`.
**Consequences:** `FlaggedLaunchRule` decides direct, follow or refuse at the one place every launch path meets (`LaunchAccountAsync`), before the cookie read, so a refusal arms nothing. The UI asks, plugins refuse with a new additive `LaunchResult.reason_code` (contract stays "1.0", package 0.11.0), and batches ask once. Auto-rejoin needs no screen read: a client that is still running and whose own presence has not been `InGame` for 3 minutes is stopped and relaunched. That one signal covers an idle kick, a failed join and a captcha, and nothing ever reads, clicks or answers the verification page. Measured live: presence read Offline 18 s after an idle kick. **The honest cost, measured the same day:** a captcha *during* play keeps presence `InGame` until Roblox idle-kicks the account behind it, up to 20 minutes after its last real input, so recovery from a mid-session captcha is late but automatic. The alternative was a screen read in the host, which was ruled out. Loop guard: 3 rejoins per account per hour. The 4th, or 3 failed relaunches, turns the option off on disk and alerts, so a restart cannot silently undo a pause. Unknown presence (no user id, rate-limited, expired) holds the clock instead of reading as a drop. A user or plugin stop, Stop all, or a batch in progress always wins.
**Evidence:** plan `docs/superpowers/plans/2026-09-29-join-via-friend-and-auto-rejoin.md` (11 tasks, built subagent-driven with per-task review, then a whole-branch review and one fix wave); `Core/FlaggedLaunchRule.cs`, `Core/Diagnostics/AutoRejoinMonitor.cs`; live check 2026-09-29 on the branch build. A flagged alt followed the main from the Launch button. With the main offline the dialog appeared and Cancel launched nothing. A flagged alt that hit the captcha and was idle-kicked was held while the main was also kicked, then rejoined by following on the first tick after the main returned. A plugin `StopAccounts` stayed stopped. The unflagged auto-rejoin was not seen live: Roblox never idle-kicked that alt in 55 minutes. Unit tests 2,454 → 2,600.

### 2026-09-30 — v1.32 shipped through the listing console; the per-language sheets feed it, and its config is re-pointed every release

**Context:** v1.32.0.0 (join via friend on every launch path, auto-rejoin) was built on Nebuchadnezzar and submitted by the API-and-Partner-Center split `store-listing-console` documents: the API wrote the listing text, the owner uploaded the packages and pasted the reviewer letter by hand, nothing opened the Store listing page, and the commit merged the two. Preparing it turned up three things the playbook did not say loudly enough. The console reads each language's What's new from its `listing-copy-<lang>.md` sheet, not from `whats-new-<version>.md` or its `.translations.json`; at `1d6a86d` the six non-English sheets still held the v1.31 block, so `apply` would have put the old update note on six live listings behind a 200. The only signal was a console warning, "what's-new does not open with the version". The console's `apps/rororo-live/config.toml` pins a ref and a version and still said 1.31 (`6a9035e`). And the arm64 Store package needs its own `finalize-store-build.ps1 -Architecture arm64` run.

**Consequences:** The six sheets were stepped to the 1.32 blocks (`64b3f4e`, verbatim from the verified `whats-new-1.32.0.0.md`) before `apply`. The console was re-pointed at `64b3f4e`. Submission `1152921505702006940` went Certification → Published on 2026-09-30 with both 1.32.0.0 packages, and `verify` against the published submission passed all 180 field and caption checks. `release/1.32.0.0` was fast-forwarded into main rather than merged through GitHub's rebase button, so main's SHAs equal the release branch's and the console ref, the tag and main's tip are one commit. `v1.32.0.0` was tagged there after `ci.yml` (which carries the `guards` job `release.yml` skips) went green on main. The standing gap: a wrong What's-new is a warning, not a failure, and the playbook names the console only in Phase 7.

**Evidence:** PR #224; submission `1152921505702006940`; `docs/store/submission-packet-1.32.0.0.md`; `store-listing-console/docs/release-loop.md`; `store-listing-console` commit `4f88d34` (config re-pointed, local, unpushed). Follow-up worth doing: make the version-line warning a hard failure in the console, and name the console in Phase 2 of `docs/store/release-playbook.md`.

### 2026-10-05 — "Watch memory" stops the sampler, not the subscribers, and it means this session

**Context:** Este reported a memory warning arriving with "Watch memory while accounts are running" already unticked, from his second machine. `MemoryWatchdogEnabled` was read exactly once, at `App.WireMemoryWatchdogAsync`, and decided only whether `MemoryWatchdog.Start()` created the 30-second timer. `Stop()` had no production call site anywhere. The Settings handler persisted the value and did nothing else: it never resolved `IMemoryWatchdog`, and the page never said a restart was needed. So unticking the box mid-session changed nothing until the next launch, and ticking it on was equally inert. A second contradiction resolved itself on inspection: this machine's `settings.json` still read `true` because there are two installs and two settings files, not because a write was lost. A clobber was ruled out with evidence first — `AppSettings` has no cache, every read hits disk, every write is load-modify-save under one gate, and the file still held its other customized values.

**Consequences:** A new `MemoryWatchdogGate` in Core owns whether the watchdog samples. Stopping the sampler, not filtering the three `PressureCrossed` subscribers: the plugin gRPC stream is one of them and is not ours to filter on a user's behalf, and "watch memory" off has to mean the watching stops rather than that we quietly keep sampling to feed a badge the user just declined. The gate carries the generation counter `MetricAlertsGateTests` documents for the metric opt-in, because the same two writers exist here — the Settings toggle nudges the moment it saves, and the view model's 30-second tick re-reads the setting so a hand-edited `settings.json` still counts. Without it a tick that read `true` a moment before the untick would restart the watchdog seconds after an explicit opt-out. `MemoryWatchdog.Stop` now also retracts its last snapshot: `MainViewModel`'s ticker keeps evaluating `MemoryPressureEvaluator.IsClear` against `GetSnapshot()` after the sampler halts and is the only thing that ever clears the tray badge and the memory chips, so stopping while below reserve would have pinned a warning on screen for the rest of the session at the exact moment the user said to stop. The reserve, cap and projection numbers ride the same refresh, so editing one is live within a tick instead of at next launch — the same defect class, in the same card. **Deliberately not in this change:** the cadence controls, the section consolidation and the alert sound, which are the other three halves of the same complaint and are a cycle, not a bug fix. Constructor injection into `SettingsPage` rather than another static on `App`: there is one construction site, and the gate is unit-testable in Core precisely because it is an instance.

**Evidence:** branch `fix/memory-watch-live-toggle`; `Core/Diagnostics/MemoryWatchdogGate.cs`, `Core/Diagnostics/MemoryWatchdog.cs` (`Stop`), `App/App.xaml.cs` (`RefreshMemoryWatchdogAsync`), `App/Preferences/SettingsPage.xaml.cs`. Six tests written first and watched fail for the right assertion: `MemoryWatchdogGateTests` (five, including the stale-read race and the no-restart-on-re-apply case) and `MemoryWatchdogSnapshotTests.Stop_RetractsAWarningSnapshotNothingWillRefresh`, whose first assertion proves the fixture really reached a warning state. 2,606 unit + 27 harness pass, 1 harness skip by design. The App wiring itself stays smoke-covered, for the reason `MetricAlertsGateTests` records: the race lives in plain methods, the WPF handler does not. Audit of all four complaints: `docs/investigations/2026-10-05-alerts-section-audit.md`.

### 2026-10-06 — A listing claim is left standing because the behaviour behind it is the thing that is wrong

**Context:** v1.32.1.0's listing audit, the standing rule since v1.25, re-read the short description, the long description, the product features and the hub page against the fresh release notes. One finding: the long description says alerts route "to any mix of desktop notifications, a Discord webhook you create, and your phone" per alert, and for memory warnings that is incomplete. `App.WireMemoryWarningTray` raises a Windows balloon on every memory crossing without consulting the routing grid, the per-account mute, or `AlertRouter`'s five-minute cooldown — measured live on 2026-10-05, where the dispatcher logged "routed nowhere" under the cooldown while the balloon went out anyway. Unticking Desktop for memory warnings therefore does not stop the popup.

**Consequences:** The listing is **not** edited, and the gap is recorded in `submission-packet-1.32.1.0.md` section 2 instead. The claim describes the design and is true of Discord and the phone; what is wrong is one code path that never asked where the alert was supposed to go, and it already has a fix scoped as the first structural task of the v1.33 alerts cycle. Editing the sentence now and editing it back next release would make the listing less accurate on average, not more, and would also encode a defect as though it were a product decision. The release notes name the behaviour plainly under known issues, so a user reading before buying is told. **The trip-wire:** if the alerts cycle slips past the next submission, the sentence gets softened — that is written into the packet so the next person reading it inherits the condition rather than the conclusion. **Worth naming the asymmetry with v1.25**, the case that motivated the standing rule: there the product had genuinely changed (phone alerts) and the privacy paragraph had gone stale, so the claim had to move. The rule is "make the listing and the product agree", not "edit the listing", and which side moves depends on which one is wrong.

**Evidence:** `docs/store/submission-packet-1.32.1.0.md` section 2; `docs/investigations/2026-10-05-alerts-section-audit.md` §6; `docs/smoke-2026-10-05-memory-watch-live-toggle.md` (the 15:21:57 measurement); `docs/cycles/2026-10-05-alerts/scope.md`, where routing the desktop balloon is goal 4. Not logged to the 626 Labs dashboard: its MCP was disconnected for this session, so this entry is the only record until it is mirrored.

### 2026-10-07 — Idle means in-game idle, and three fixtures are why the wrong answer shipped green

**Context:** Item 1 of the v1.33 alerts cycle made `AccountIdle` a first-class alert kind and raised a trigger for every account `ActivityMonitor` reported as newly quiet, whatever that account was doing. The question "should an account that is not in a game be eligible for an idle alert?" was raised during the build, left open, and shipped on the permissive reading. Asked directly, Este ruled: *"an account that isn't in a game should not be getting an idle alert. That's crazy. It needs to be in game idle."* He is right, and the reason is the alert's entire premise — Roblox kicks an idle player out of a game, so the alert is a warning that something being earned is about to stop. An account sitting on the website, open in Studio, or offline has nothing to be kicked out of; an alert about it is noise, and worse, it announces "went idle" about an account the user deliberately parked.

**Consequences:** `ApplyActivityWarnCrossed` now drops any crossing whose row is not `InGame`. The gate is at the trigger and deliberately **not** in `ActivityMonitor`: `WarnLatched` answers "has this account newly gone quiet", which is true and useful regardless of presence and feeds more than alerts, while the view model is already where "may we speak about this" is decided. `UserPresenceType.Invisible` — the presence privacy filter — is dropped for the same rule read the other way: we cannot see that the account is in a game, so we do not claim that it is. **That costs something, and it is named rather than hidden:** a user whose Roblox presence privacy is on gets no idle alerts at all, and nothing on screen says why. It joins the absence-blindness already recorded for metrics; fixing it needs a different signal than presence, and that is a later cycle. The gate is per-account inside a coalesced event rather than a veto on the event, so a mixed roster raises for the players and drops the parked. Two strings that now understated the behaviour were corrected in the same commit — the row reads "An account goes idle in a game", and the hint says only in-game accounts raise the alert while the row chip still appears either way. Both keys were already among the 32 English-only ones, so no translation was made false and 6b inherits them unchanged.

**The part worth carrying forward is why a green suite shipped the wrong behaviour.** Three tests added account rows straight to `vm.Accounts`, where `PresenceState` defaults to `Offline`. Every one of them passed before the gate and failed after it, which means the fixtures could not distinguish an account in a game from an account parked on the website — the invariant was unobservable, so no test could have caught the ruling being wrong either way. This is the same failure the `fixtures_shaped_to_pass` note already records: a shape that happens to satisfy the assertion stands in for the meaning the assertion claims to protect. The fix is a private `InGame(vm, id)` helper driving presence through `ApplyPresence`, the production seam, so the next test to add a row cannot silently re-create a blind fixture; and the five new gate tests carry an in-game anchor, because a gate asserted only by `Assert.Empty` is satisfied by a method that raises nothing ever.

**Evidence:** branch `cycle/v1.33-alerts`; `App/ViewModels/MainViewModel.cs` (`ApplyActivityWarnCrossed`), `App/Properties/Strings.resx` (two keys), `Tests/IdleAlertTriggerTests.cs` (five new tests plus the `InGame` helper and two repaired fixtures), `Tests/MainViewModelMarshalledHandlerTests.cs` (one repaired fixture). Five tests written first and watched fail for the right assertion across `OnlineWebsite`, `InStudio`, `Offline` and `Invisible`, with the in-game anchor passing throughout. 2,774 unit + 27 harness pass, 1 harness skip by design. `RobloxProcessTrackerTests.AttachToProcess_ProcessAlreadyExited` failed once under full-suite load and passed three for three in isolation — a pre-existing flake in a test that races a real process exit, recorded here because it will be seen again, not because this change touched it. Checklist item 1 carries the amendment inline. Not logged to the 626 Labs dashboard: its MCP is disconnected for this session, so this entry is the only record until it is mirrored.

### 2026-10-07 — A parity fence that measured the wrong parity let six languages ship English

**Context:** v1.33 item 6 added 32 neutral `Strings.resx` keys for the consolidated Alerts section and every gate stayed green, so a German, French, Russian, Portuguese, Polish or Spanish install rendered the whole new section in English. `LocKeyParityFenceTests` is *named* for parity and reads like it covers this, but it asserts only that every XAML `{loc:Loc}` reference resolves in the NEUTRAL catalogue. A key present in `Strings.resx` and absent from all six cultures satisfies it completely. The name described the intent, the assertion described something narrower, and nobody re-read the assertion because the name was reassuring. Measured before the fix: neutral 1,107 keys, each culture 1,075, all six missing the identical 32, zero extras.

**Consequences:** All 32 translated into all six cultures, and `CultureKeyParityFenceTests` added — watched failing with exactly 32 in all six first. It asserts BOTH directions: every neutral key present in every culture, and no culture carrying a key the neutral catalogue has dropped. The second direction was zero on the day but is a slower rot, because a stale translation row reads as coverage. Cultures are **discovered from the directory** rather than listed in the test, since a hardcoded list is satisfiable by forgetting to add the seventh language to it — the same shape of hole the fence exists to close; floors on catalogue size and culture count stop a failed parse or a broken glob reading as parity. The deliberately-English allow-list ships EMPTY: a key the UI can show is a key a translator must see, and product nouns are values rather than keys, so the pipeline's `PRODUCT_NOUNS` guard already holds them. Wording was matched to the shipped catalogue rather than freshly invented — each destination line reuses the pattern already in use for drop-out, memory, recycle, auto-rejoin-paused and metric alerts in that language, and the tray hint names the Desktop checkbox by the same word `SettingsPage_Desktop` uses there. `gen-culture-resx.py` refused the first run over four translation rows whose neutral keys item 6 had deleted (the single `MuteIdleAlerts` flag, the old tray-toast hint, two card headers); pruned with each reason recorded, plus a guard that any other orphan row stops the run instead of being carried.

**Evidence:** commit `a6e58d5`; `Tests/CultureKeyParityFenceTests.cs`, `scripts/add-v133-translations.py`, the six `Strings.<culture>.resx`. The German/Polish wrapping criterion was answered by measurement rather than a screenshot sweep (`2cff882`, table at `docs/cycles/2026-10-05-alerts/6b-wrap-measurement.txt`): every language maxes at 2 lines in the 180px column, nothing reaches 3, and the two labels that wrap in *every* language are pre-existing rather than this cycle's. Still open on the item: the translation verifier pass, blocked by a dropped in-session tool registry rather than by the service.

### 2026-10-07 — Rewiring ten toggles for F-102 would have been a bug; the guard is the fix

**Context:** `TogglePattern.Toggle()` raises `Checked`/`Unchecked` and never `Click`, so every `Click`-wired checkbox flipped by UI Automation or a screen reader showed the new state and saved nothing. F-102 fixed the streamer-mode toggle and the tray item in August and stopped there. A sweep found ten more — nine on the Settings page plus `SquadLaunchWindow`'s careful-mode box, which also saves. The measured instance was `MemoryWatchdogEnabledToggle` reporting Off while the watchdog kept sampling. The first single-line grep for them returned **zero** matches while all ten sat in the tree, because attributes here spread over five or six lines.

**Consequences:** All ten converted, and the scope widened past the checklist's "on the Settings page" deliberately, because a fence scoped to one file sends the next instance to a different file — which is literally where the tenth one was. **The rewire alone would have introduced a worse bug than it fixed:** every one of the ten reverts its own checkbox from the stored value when its save throws, which was free while an `IsChecked` assignment raised no handler and re-enters the handler under `Checked`/`Unchecked`. `SetToggle` wraps every programmatic write in a re-entrancy counter — a counter so nesting is safe, and a flag of its own rather than `_suppressClickHandlers`, for the reason `_paintingMetricAlertsToggle` already records: that flag is raised and cleared by other concerns including a dispatcher callback the page does not schedule. It also fixed a latent bug in passing — the old rollbacks held that page-wide flag across an `await`, swallowing any other control's handler that fired in the window. `ToggleWiringFenceTests` is the deliverable, watched failing on all ten, with a multiline tag regex and a 30-control scan floor so an empty scan can never read as a clean bill of health; its second clause catches half-wiring, a `Checked` with no `Unchecked`, which saves on tick and silently keeps the old value on untick. Two framework facts were added where the F-102 ones live: that `Toggle()` raises `Checked`/`Unchecked` exactly once, and that a programmatic write raises `Checked` too. That file pinned only that `Click` is NOT raised — what is broken, never what works — so the fix's own premise was unmeasured.

**Evidence:** commit `08de1ab`; `Tests/ToggleWiringFenceTests.cs`, `Tests/Rendering/TogglePatternReachesTheHandlerTests.cs`, `App/Preferences/SettingsPage.xaml(.cs)`, `App/SquadLaunch/SquadLaunchWindow.xaml(.cs)`. The F-102 row in the findings register carries the generalisation. Verified before converting: none of the ten has a literal `IsChecked` in XAML, so nothing now fires during `InitializeComponent` ahead of its fields, and nothing outside those two files writes their `IsChecked`.

### 2026-10-07 — `RORORO_LAUNCH_REASON` is an env var, five reasons not four, and the required parameter paid for itself

**Context:** A plugin could not tell a boot it chose from one that happened to it. Ur Score wants to skip first-run setup on an update relaunch and stay quiet on an autostart nobody sat down for.

**Consequences:** Every plugin process now receives `RORORO_LAUNCH_REASON`. **An env var and not argv** is the whole compatibility story: every shipped plugin launches with no arguments and parses none, so adding one risks a plugin treating it as an error, while a variable is invisible to a plugin that does not read it — which is what keeps `contractVersion` still, adds no RPC, adds no capability and leaves consent untouched, all three verified against the diff rather than asserted. The checklist named four reasons; the sweep found **five** call sites, and `PluginsViewModel.cs:432` (the crash banner's Restart) got its own `restart` rather than being folded into `manual`, because it is the one case a plugin has a motive to treat differently — coming back from a death, not starting fresh. An enum rather than raw strings, since five sites across two files means a typo is a value the plugin silently never matches; `ToWireValue` is the only place the spelling lives, throws on an unmapped member, and a test asserts every member maps to a distinct non-empty value. The parameter is **required with no default**, because a default would let a new launch path compile while telling every plugin the wrong story — it earned itself immediately, naming seven existing call sites a default would have waved through. `Restart` takes the reason instead of hardcoding one, since `Start` routes through it when the plugin is already running and an update that relaunches a live plugin is still an *update* to that plugin; `StartAutostart` takes no reason at all, so no caller can call a sweep a click.

**Evidence:** commit `209973c`; `App/Plugins/PluginLaunchReason.cs`, `IPluginProcessStarter`, `PluginProcessSupervisor`, `Adapters/DefaultPluginProcessStarter.cs` (new internal `BuildStartInfo` seam). The environment contract is asserted on the `ProcessStartInfo`, because a real child cannot be asked what its environment was — `Start` takes no arguments to pass a probe. The wire strings are spelled out literally in the test rather than read back through `ToWireValue`, which would pass if someone renamed one. **Trap worth its own test:** `ProcessStartInfo` throws on `Start` when `Environment` is populated and `UseShellExecute` is true, and that throw would land on every plugin launch, not only the ones reading the variable. Still open: telling the Ur Score session, which waits on this reaching main.

### 2026-10-07 — Colour emoji in game titles dropped, and the measurement is why it is cheap to drop

**Context:** Este's rider from the v1.32 cycle: use coloured icons where a game's title uses them. Evaluated `Emoji.Wpf` and `iNKORE.UI.WPF.Emojis`, both drop-in `TextBlock` replacements reading the system Segoe UI Emoji.

**Consequences:** **Dropped**, which the item's own criterion 5 pre-authorised. Four findings, any one sufficient. `Emoji.Wpf` 0.3.4 (Nov 2022, 1.11 MB, 469.6K downloads) is **WTFPL** — not OSI-approved, and its transitive dependency is literally named `Stfu`; a 626 Labs LLC Store submission whose manifest reads that way is a brand problem before a legal one. `iNKORE.UI.WPF.Emojis` 0.3.6.4 (Jan 2024, 2.07 MB, 7.3K downloads) is MIT but pulls in `iNKORE.UI.WPF`, an entire third-party WPF control library, to colour emoji — and is plainly a repackage of the same 0.3.x lineage, so the MIT badge covers a fork rather than independently reviewed code. Four existing fences key on the literal element name `TextBlock` (`NoRawXamlProseFenceTests`, `MutedTextFenceTests`, `DismissOrderFenceTests`, `PreferencesCopyTests`), so the swap would make those elements invisible to the prose, muted-text and dismiss-order scans unless every fence learned the new name — a cosmetic change quietly shrinking four safety nets. And it is **not a drop-in where it counts**: on the account row the game title is a `<Run>` inside a composed `TextBlock`, and both libraries replace `TextBlock` and `RichTextBox` but neither offers a `Run`.

**Evidence:** commit `c75b1dd`; probe kept at `docs/cycles/2026-10-05-alerts/9-emoji-render-probe.ps1`. **What refusing costs, measured not assumed:** zero percent saturated pixels across four sample titles, glyphs present (U+1F43E, U+1F383, U+1F36C in Segoe UI Emoji 1.7) with correct metrics. Monochrome line art, not tofu — nobody is failing to read a game name. If it is ever wanted, the clean route is rendering only the emoji runs as `DrawingImage`s off the font's COLR table, which is the hand-rolled colour-glyph renderer this item's criterion rules out: its own cycle, its own fence updates, and a `Run`-level answer. Item 12's "new dependency audited" line is consequently a no-op.

### 2026-10-07 — The About page signs itself, and a clean build would have shipped an invisible mark

**Context:** v1.33 item 10 put two drawn wordmarks on the About page: the 626Labs LLC lockup always visible at the foot, and "Koii 4 eva" revealed by the 6-7 tap egg.

**Consequences:** **The bug worth remembering.** The first implementation published a `Color` beside every theme brush so the XAML could write `<GradientStop Color="{DynamicResource CyanColor}"/>`. It renders **transparent**: a `GradientStop` is a `Freezable`, not a framework element, and a dynamic reference inside one never finds the dictionary. The build was clean, every other test stayed green, and the page would have shipped an invisible easter egg. `ThemeService` now assembles the whole gradient as a frozen `DuoBrush` from the theme's own cyan and magenta, which `Path.Fill` reads as an ordinary dependency-property lookup; the speculative Colour surface was reverted rather than left in unused. **Two places the drafted recipe was wrong, both per the brand rules.** It specified a gradient behind an `OpacityMask`, which is what an *image* asset needs — geometry takes a `Fill`. And it implied a gradient on both marks, but the brand reserves the cyan-to-magenta duo for "dark marquee moments only, one per page" and forbids recolouring the official marks outside their three inks: so the duo went on the egg, the actual marquee moment, and the wordmark stays single-ink filled from the theme's own text brush, which also keeps it legible on a user-authored light theme where a baked `#ffffff` would vanish. All four built-in themes are dark grounds, the ink the Logos README assigns `-dark` to. **Geometry rather than a PNG**, deviating from the avatar pattern the item cited: that pattern suits a 256px circle-cropped character, while these are wordmarks with a 40px floor that must stay crisp at any DPI and WPF draws a `Path` natively — and this box has no rasteriser at all. `FillRule="Nonzero"` is explicit, because WPF defaults to `EvenOdd` while SVG defaults to `Nonzero` and these came from an SVG pen.

**Evidence:** commit `dccdec8`, on top of PR #228 merged to main and rebased under the branch; `App/About/Marks/` (generated `Marks.xaml`, sources kept), `scripts/make-koii-mark.py`, `scripts/extract-626labs-wordmark.py`, `scripts/gen-about-marks-xaml.py`, `Tests/Rendering/AboutMarkGateTests.cs`. Neither mark needs EsteFont Pro in the binary because both are outlines — the wordmark lifted from the design skill's already-outlined official SVG ("use the files, don't retype it"), the Koii mark converted from EsteFont Pro Bold to paths once. **Scope correction:** the checklist said six `AboutPage_Koii4Eva` entries retire; it is seven, because the neutral catalogue counts and `CultureKeyParityFenceTests` now asserts both directions. Also fixed in passing: the new gate first loaded `Marks.xaml` through a `pack://` URI, which only resolves once an `Application` exists, making the clause pass or fail on test ORDER. Still open: nobody has looked at it — the marks are measured, not seen, and the wordmark's clear space plus the egg's 26px height are the judgement calls most likely to want nudging.

### 2026-10-07 — Editing the English long description is a seven-file job, and nothing says so

**Context:** `1c84d28` added the idle alert kind to the Store long description and to the hub page, because idle became a routable kind in v1.33. The six per-language sheets were not touched. The v1.33 Phase 2 listing audit found six listings enumerating the alert kinds **without** idle while the English one listed it.

**Consequences:** All six long descriptions are now at parity, and each one's word for idle is lifted from that culture's shipped `SettingsPage_AnAccountGoesIdle` rather than translated fresh — so the listing names the label that user can actually find on screen, which is also the standing ground for overruling the verifier's rule-3 false positive. Both halves of the English delta were carried: the kind added to the enumeration, and the sentence naming the repeat-interval and alert-sound controls. **This is the third instance of one divergence class and one of them was a safety problem:** v1.27 shipped an account-export warning that said "don't post the file publicly" in English and merely "don't publish the file" in four other languages. The audit rule from v1.25 is what caught this one, and it catches by reading, at release time — which leaves the whole window between the edit and the release as a period where the sheets disagree and nothing reports it.

**Evidence:** commit `6a156ca`; the six `docs/store/listing-copy-<lang>.md` sheets, each with a dated provenance note. **The proof it landed is the console plan, not the edit:** `submit_write.py plan` against published submission `1152921505702059211` shows `description` growing on all ten rows including `de-de`, `fr-ca` and `fr-fr`, the regional duplicates that carry a neutral row's copy set — which is what a six-sheet edit produces and an English-only edit would not. Filed as issue #232 for a structural fence (bullet counts and enumeration lengths across sheets, with a vacuity floor, modelled on `CultureKeyParityFenceTests` discovering cultures from the directory rather than listing them). Not translation quality: the verifier's job, and it runs per release.

### 2026-10-07 — A tag republishes `plugins-catalog.json`, so a stale row is shipped rather than merely stale

**Context:** `release.yml` re-attaches `docs/store/plugins-catalog.json` on every tag push, and the in-app marketplace reads `releases/latest/download/plugins-catalog.json`. The file is bumped by hand. On the v1.33 release check, four of five rows matched their live releases and `626labs.ur-mcp` read `0.1.0` while `rororo-ur-mcp` has been published at `v0.2.0` since 2026-09-28.

**Consequences:** Bumped to `0.2.0` before the tag, verified against the live release rather than the local clone — not a draft, not a pre-release, carrying `manifest.json`, `manifest.sha256` and `plugin.zip`. **It had already shipped wrong twice:** v1.32.0.0 and v1.32.1.0 both tagged after 2026-09-28 and both republished `0.1.0`, so direct-download users were offered no Ur MCP update for ten days. The instructive part is that the check is not absent — v1.32.1's packet records this exact hazard being caught for **Ur Score**, whose 0.7.0 bump was deliberately merged before that tag so the release would not revert the live catalog. The same by-hand pass then missed a different row in the same file. A five-row manual cross-check against five separate repositories, run once per release, passes four and misses one.

**Evidence:** commit `6a156ca`; `docs/store/submission-packet-1.33.0.0.md` section 6 carries the full five-row table against live releases, all five agreeing as of the tag. Filed as issue #231. The data is already one `gh release view --json tagName,isDraft,isPrerelease` per row and the repository is mechanically derivable from each entry's `installUrl`, so the automation is cheap; the open question is placement. The `guards` job fails on main but goes red on the legitimate transient state where a plugin ships before the catalog moves; `release.yml` before `vpk upload` fails only the tag, which is the moment that actually republishes the file. The invariant worth protecting is not "the catalog is current" but "a tag never republishes a row that disagrees with a live release."

### 2026-10-08 — The release notes named the wrong plugin for a sound, and it shipped

**Context:** v1.33 gave the user a host-wide alert sound including Silent. The release notes carried a known issue saying a plugin's own sound is not governed by that choice, and named **Ur Score** as the plugin that makes one. The claim was written during the v1.33 live smoke, after a noise was heard with RoRoRo on Silent and after two earlier wrong sound diagnoses the same night. It reached the published GitHub release body.

**Consequences:** The substance was right and the name was wrong. **Ur Score cannot make a sound:** at v0.7.0 it has no audio code, no audio assets, no audio package reference, and builds with `UseWindowsForms=false`. A sweep of all five catalogued plugins found exactly one audio path — **Ur AFK**, playing `System.Media.SystemSounds.Exclamation` behind its own `SoundOnGrab`, which defaults to `false`. The Windows Exclamation also matches Este's own words from that night, "Windows sound that time." The paragraph now names Ur AFK and the switch that stops it, carries a dated "Corrected 2026-10-08, after publishing" banner rather than being quietly swapped, and the live release body was re-pushed; the clan post draft was corrected the same way, since it had been sending clan members to Ur Score's settings to look for a toggle that does not exist. **Deliberately still not claimed:** that Ur AFK's line is what was heard, which needs `SoundOnGrab` to have been ticked on that machine and was never verified. The correction says Ur AFK is the only plugin that *can*, rather than swapping one confident name for another.

**Evidence:** commit `9221c05`; `docs/store/release-notes-1.33.0.0.md` known-issues section, `docs/store/discord-post-1.33.0.0.md`, and `rororo-ur-afk` `src/App.xaml.cs:87` with its default at `src/Core/UrAfkSettings.cs:30`. **The host cannot fix the underlying issue today:** `plugin_contract.proto` at contract 0.10.0 exposes `GetTheme` and `SubscribeThemeChanged` and nothing comparable for notification or sound preferences, so no plugin can read "the user chose Silent" — checked against the proto, not assumed. Filed as #230 for the host half, with its real cost written out (a contract bump drags an `RpcMethodCapabilityMap` entry, a `PluginCapability`, a `PluginHostService` override, a provider interface through two test construction sites, and probably its own consent question, against one opt-in setting on one plugin defaulting off), and `rororo-ur-afk#22` for the plugin half where one README line is probably the whole fix. Second instance in this repo of promoting an observation to a named cause without checking the named thing was capable of it; the first blamed a Roblox client update off a log boundary. The rule it adds: before naming a component as a cause in anything published, grep it for the capability — cheap, bounded, and independent of reproducing the symptom.

### 2026-10-19 — `GetHostInfo` reports build identity, additively (contract 0.12.0)

**Context:** The host reported the same `version` string for the Store MSIX, a sideload MSIX and a dev build, so an agent on the MCP connector could not tell which binary it was driving; a false green happened on 2026-08-22 because of it.

**Consequences:** `HostInfo` gains `install_flavour = 4` (`store` / `sideload` / `dev`), `process_path = 5` (`Environment.ProcessPath`) and `informational_version = 6` (`AssemblyInformationalVersionAttribute`, which the SDK already stamps with `+<commit>`, so no csproj change). Field numbers 1-3 are untouched; `ROROROblox.PluginContract` goes 0.11.0 to 0.12.0. **No plugin needs to change:** proto3 readers ignore unknown fields, new hosts leave nothing unset, and old plugins never read the new ones. No new RPC, so no `RpcMethodCapabilityMap` entry. **Store vs sideload cannot be told apart by package identity** (both ship the same manifest `Identity`, and `dev-cert.pfx` carries the Store publisher CN), so the discriminator is `Package.Current.SignatureKind`: `Store` means store, anything else packaged means sideload, no package identity means dev. The signature-kind read is logic-tested with the probe injected; it has not been exercised in a live packaged install from this worktree.

**Evidence:** `App/Plugins/HostBuildIdentity.cs`, `HostBuildIdentityTests`, `PluginHostServiceTests.GetHostInfo_ReportsBuildIdentity`. Dashboard task 2aqhlozgi.

### 2026-10-19 — An out-of-set idle threshold reads as the nearest offered value, not the default

**Context:** `GetIdleWarnThresholdMinutesAsync` clamped only `<= 0`. The Settings picker offers 10, 12, 15 and 18, so a hand-edited `1` ran the monitor at one minute while the picker painted 15. Separately the threshold was read at startup and on a Settings edit only, so a settings.json edit waited for a restart, unlike the memory numbers (30 s tick since v1.32.1).

**Consequences:** The offered set lives once in `Core/IdleWarnThresholdOptions.Offered`. The getter and setter normalise to the nearest member (11 ties to 10, the earlier warning); zero and negatives are a bad write and take the default 15. A read never writes back, so a stored 1 stays in the file until the user picks. The picker's XAML tags are pinned to the array by a test. `MainViewModel` re-reads on `PeriodicTick`. `ActivityMonitor` now logs (Information per crossing, Debug per sample) by account id, since labels live in the view model.

**Evidence:** `IdleSettingsTests`, `ActivityMonitorTests`. Tests that used 42 as a "survives a write" sentinel moved to 12, which is in-set and not the default.

### 2026-10-19 — A packaged build shows the package version, not the assembly's

The About page, the log banner and every App-side User-Agent header (eight sites in `App.xaml.cs`, the `RORORO/<version>` and `ROROROblox-PluginInstaller/<version>` forms) read `Assembly.GetName().Version`. An MSIX package version can be bumped in Partner Center without a rebuild, so a packaged install could show a number the Store does not. `Distribution/AppVersion.Display(IDistributionMode)` now reads `Package.Current.Id.Version` when `IsPackaged` and falls back to the assembly on any failure; unpackaged reads the assembly. Format is still `major.minor.build`. A static helper over `IDistributionMode`, not an injectable service: three of the four call sites sit in `ConfigureServices` lambdas or `OnStartup`, before a provider exists. **Left alone on purpose:** the other `GetName().Version` reads (the Core-side version reads (`RobloxApi`, `RobloxUpdateProbe`, `DiagnosticsCollector`) still use the assembly version because Core cannot see the App project; corrected the same day: all eight App-side User-Agent sites were aligned in 245b4b6. The packaged branch cannot run under xUnit (no package identity), so it is covered by the packaged smoke, not the suite.

### 2026-10-19 — Theme share is the store's own JSON, and import goes through the store's loader

Export writes exactly what `ThemeStore.SaveUserThemeAsync` writes for a custom theme (snake_case keys, no id, no built-in flag), named `<theme name>.json`. No wrapper, no version field, no new format: a shared file is already a valid drop-in for the themes folder, the AI prompt's output and Sanduhr's convention, so nothing downstream learns a second shape. Import refuses to run its own parser. `ThemeStore.ParseUserTheme` is now the one place a theme's JSON is read and checked; `SaveUserThemeAsync` and `ThemeShare.ValidateImport` both call it, so a file that imports is a file the picker will list, and the two paths cannot drift. Two refusals sit on top: a built-in id (the picker drops those silently, so import says so instead) and an id already in the folder (no silent overwrite; `ImportInto` takes `overwrite` for a caller that asks, the window does not). Refusals are data (`ThemeImportRefusal`, `InvalidThemeException`), localized in the App, per the Core string boundary. Built-ins are not exportable. Imported themes are applied on success, the same as Save and apply, so the picker selection and the active theme agree.

**Evidence:** `ThemeShareTests` (good, bad JSON, missing field, built-in id, duplicate id, overwrite, round trip).

### 2026-10-19 — A metric alert names only accounts running on this PC

**Context:** The 2026-10-07 alert named "three accounts" that were saved but not running here. Ur Score's allow list is the saved-accounts list, so it reports a number for every saved account, and RoRoRo applied no running filter and the text never said which population it covered (`docs/superpowers/research/2026-10-19-metric-alert-scoping.md`).

**Decision:** An alert names only accounts running on this machine at observation time. It still fires on the metric: a clan-wide threshold can cross while none of this PC's accounts moved (other players drive the total), and a Rate rule can fire on an idle saved alt. When no running account is left to name, the text says "None of your running accounts moved this. It came from other players, or from an alt on another PC." instead of naming saved alts, and a count reads "N accounts running here".

**Consequences:** The filter is on the host, in `MetricReportSinkAdapter.Report`, and it marks rather than drops: every reading still reaches `MetricAlertCoordinator.Observe`, so the rule evaluates on unchanged numbers and a Rate series gets no gap or synthetic zero. Why not a plugin or contract change: the plugin is correct as documented, and an alt that is not running here sends the user to the wrong machine, which is a host-side presentation problem.

**Evidence:** `MetricReportSinkAdapter`, `AlertTrigger.NotRunningHere`, `WebhookPayload`; tests in `MetricReportSinkAdapterTests` and `WebhookPayloadTests`.

### 2026-10-19 — MetricSmoke covers running-only naming with real accounts, picked from the host

**Context:** PR #234's scoping had unit tests and nothing on the live smoke list. The harness's usual subject is a fresh random id, which the host treats as "not running here" by definition, so it cannot play the running half, and it resolves to no name, so the naming assertions would be vacuous.

**Decision:** Two scenarios, `running-only-naming` and `no-running-account-behind-it`, each a `[harness]` row on the smoke list. The pair is chosen at run time from the host: `GetAccounts` for saved accounts (names already streamer-masked), `GetRunningAccounts` (a free read) for which are running, first running plus first stopped. The operator launches one account after the app starts; the rows wait up to three minutes once and skip, saying why, when no usable pair exists. Names are asserted on the Local log title and the personal body (masked names); the clan body carries real names the harness never learns, so it is checked only for wording that must not appear. The log line's account count is not asserted, because it counts marked triggers too. Not chosen: a fixed saved-but-not-running id in config (rots with the profile), and a `--subject`-style flag (a second thing to keep true).

**Consequences:** The rows are `[ ]` and "not yet proven red"; the live run and the two deliberate breakages are Este's, listed in `smoke-harness-verification.md`. The existing streamer-masking row reported against the first saved account, which after #234 may not be running, so its body would name nobody; it now reports against a running account (the `--subject` one if running, else the pair-picker's) and skips with the reason when none is running.

**Evidence:** `tools/MetricSmoke/Scenarios.cs`, `ScenarioTableTests` (row count 22 to 24).

### 2026-10-25 — Plugins launch by the on-disk path, never a virtualized one (#242)

**Context:** A four-day field run on a Store-only install had every plugin exit within a second with `0x80008085`. That code is `CoreHostCurHostFindFailure`: the .NET apphost could not resolve its own location. On a Store-only install the plugins folder exists only in the package's `LocalCache`, and the host started plugins by the virtual `%LOCALAPPDATA%\ROROROblox\plugins` path. Reproduced on Neb through `Invoke-CommandInDesktopPackage` against Store 1.34: started by the virtual path, a plugin inside the package context ran normally and outside it died `0x80008085` after 0.1 s; started by the real LocalCache path it ran from both. The first attempt used `-PreventBreakaway` and did not reproduce, which is how the breakaway variable was found. Why the real host's child was outside the container on the farm machine (no breakaway is declared) is not proven.

**Decision:** Resolve the exe with `GetFinalPathNameByHandle` before `Process.Start` and launch by that path (`OnDiskPath`), logging both paths when they differ. Measured inside the package first: the API returns the LocalCache path there, so no package path is built by hand and an unpackaged install is unchanged. `FindRunningUnder` matches both spellings of the folder, because its callers (orphan sweep, the uninstall/update wait) pass the host's view, and missing a live plugin there deletes its files from under it. Not chosen: computing `Packages\<family>\LocalCache\…` from the package family name (a second copy of MSIX's redirection rules, wrong the day they change), and moving plugins out of AppData (an install migration for every existing user).

**Consequences:** Fixes the launch whatever the trigger turns out to be. Tested with a directory junction, which the API treats the same as a redirected path and CI can build without elevation; both new fixtures fail on the pre-fix code (checked by reverting each change). Still open from the same issue: the plugin health line on the Plugins page.

**Evidence:** `Plugins/Adapters/OnDiskPath.cs`, `DefaultPluginProcessStarter`; `DefaultPluginProcessStarterTests` (#242 section); `docs/investigations/2026-10-25-field-report-triage.md`.

### 2026-10-25 — Account calls wait for the roster; StopAccounts can wait for exit (contract 0.13.0, #243, #244)

**Context:** The field report's two costliest automation failures. "Known accounts: (none)" a minute before all three came back, because the plugin pipe binds before the main window loads and `GetAccounts` read an empty, not-yet-loaded list; the farm acted on it and an account sat offline for an hour. And every hop needing a wait loop, a retry and a duplicate guard, because `StopAccounts` returns when the stop is issued, so the next launch met "Account is already running" (`AccountSummary.IsRunning`).

**Decision:** `MainViewModel` records when `LoadAsync` first finishes (`AccountsLoaded`, also on the corrupt-store path, whose empty roster is the true answer). `GetAccounts`, `RequestLaunch` and `RequestLaunchTarget` wait up to 10 s for it, then refuse: `Unavailable` with an `accounts-loading` message prefix for `GetAccounts`, `reason_code = "accounts-loading"` for the launches. Never an empty list. `HostInfo.accounts_loaded` exposes the state. `StopAccountsRequest.wait_for_exit` + `timeout_ms` (default 30 s, cap 120 s, against the stop sequence's 10 s grace) makes the call return once each stopped account is out of the tracker AND out of the running snapshot, reported in `exited_account_ids` / `still_running_account_ids`. Both conditions, because `IsRunning` clears on the tracker's exit event a hop after the tracker lets go; a tracker-only wait returns in that gap. All additive: wire `contract_version` stays "1.0", NuGet moves 0.12.0 to 0.13.0. Not done: `plugins_ready` (always true from inside a plugin call, so it says nothing), and stop-by-pid, which reverses the deliberate "untracked processes are unreachable" rule and belongs with re-adoption in #245.

**Consequences:** A plugin on 0.12 behaves as before except that during startup its account calls now wait or refuse instead of lying. The author guide's recycle example relaunched straight after an unwaited stop, the field bug in miniature; it now waits. Each new fixture fails with its rule removed (tracker-only wait; no loading gate). NuGet 0.13.0 is a manual publish after merge; ur-mcp #6, #7 need it.

**Evidence:** `PluginHostService` (`AccountsReadyAsync`, `WaitForExitAsync`), `MainViewModel.AccountsLoaded`, `ISavedAccountsProvider`, `plugin_contract.proto`; `PluginHostServiceTests` (#243/#244 sections); `docs/plugins/AUTHOR_GUIDE.md`.

### 2026-10-25 — Plugin health line, and no Restart that cannot help (#242)

**Context:** The field log: every plugin dying with `0x80008085` before reaching its own code, so it wrote no log of its own; the exit banner's Restart pressed 13 times in about two seconds, each relaunch dying at once; and Ur OCR's install reporting a failed start for a plugin whose exit was simply lost. The page could only ever say "stopped, click to restart".

**Decision:** The starter's exit event carries the exit (`PluginProcessExit`: pid, code, uptime) instead of the pid alone, and exits are classified. The .NET host's own failure range (0x80008080 to 0x800080A2) is "could not start" whatever the timing, since relaunching the same files cannot help. Non-zero inside 10 s is "crashed while starting", zero inside 10 s "closed at startup", and outside it "crashed" or "stopped"; an unreadable code counts as a crash, never a stop. Each row shows the outcome in one line with the code in the log's form. The banner offers no Restart for "could not start" or after three startup failures in a minute, and says to send the log. Two lost-exit paths closed with it. The supervisor buffers an exit whose pid it has not mapped yet and matches it when the start returns, accepting only an exit recorded after that start began, because Windows reuses pids. And every start site marks the row running before starting and only shows its success banner if the row still is, since an exit can now land inside the start call itself. Styling: white text, emphasis on a magenta edge rule (the page's own "actionable is magenta" split, carried on the border so contrast holds and it reads under flatline).

**Consequences:** Seven strings in seven languages, verified 42/42 clean. `IPluginProcessStarter.ProcessExited` and `PluginProcessSupervisor.PluginExited` changed shape, so five private test fakes changed with them. The page's exit handler gained a dispatcher seam for tests: under the full suite `Application.Current` can belong to another thread and a queued update never runs, the trap the launch adapter already documents. Each rule's test fails with the rule removed. Not visually checked in a running app.

**Evidence:** `PluginProcessExit`, `PluginProcessSupervisor` (early-exit buffer), `PluginsViewModel` (`StartRow`, `OnPluginExited`, `HealthLineFor`), `PluginsPage.xaml`; `PluginHealthTests`; `docs/store/ui-translations-1.35-plugin-health.json`.

### 2026-10-25 — A composition flip is a warning; every exit leaves a record; RoRoRo restarts itself (#246)

**Context:** A four-day field run on a Store build found RoRoRo gone on the morning of Oct 24. The triage guessed Store servicing for v1.34. The machine's logs said otherwise: two crashes that day, 08:48:58 and 21:42:25, both on v1.33.0 (both relaunches were still 1.33, so no update landed). Both were the same `COMException 0x80263001` ("desktop composition is disabled") from WPF's `WindowChromeWorker._HandleDwmCompositionChanged` calling `DwmExtendFrameIntoClientArea` while DWM was mid-flip. The dispatcher net deliberately left everything unhandled, so a passing display event took down the app and every account it held. What flips composition on that machine (display reset, GPU TDR, RDP, sleep, a VM display change) is not known.

**Decision:** Four parts. (1) The dispatcher net marks exactly one exception handled, at Warning: HResult `0x80263001` with a `WindowChromeWorker` frame (`CompositionFaultFilter`). The HResult alone was not enough; the same code from our own call stays a crash. (2) `last-exit.json` in the data folder says `running` from startup and becomes `clean` (OnExit), `session-ending` (OnSessionEnding, with the reason) or `crash` (the AppDomain handler when terminating; type, HResult and message only). A record still saying `running` reads as `unknown`. Crash outranks session-ending outranks clean, because WPF runs OnExit after both. The next session logs it at startup and `HostInfo` carries it (fields 8 to 10, NuGet 0.14.0, wire version still "1.0"). The dispatcher handler records nothing, so a handled exception can never be written down as a crash. (3) `RegisterApplicationRestart` once after the single-instance guard, `RESTART_NO_REBOOT` only: crash, hang and servicing restart, never after a reboot, because run-on-login is opt-in and a reboot restart would autostart the app behind that setting. WER's 60-second minimum uptime prevents a crash-at-startup loop. (4) Presence logs a line only when an account's type or place changes; the unchanged heartbeat was 97% of the field log (10,372 of 10,594 lines a day), which also made the logs too large to hand to an agent.

**Consequences:** Live smoke on Neb (dev Release build): first run logged `none` and a restart registration HRESULT of 0; a tray quit wrote `clean` at the same millisecond as the exit line and the relaunch read it back; a hard kill left `running`, read as `unknown` and stamped with that session's start, since nothing recorded its end (the log line says "started" for that case). Not proven live: a WER restart after a real crash, and a Store update bringing the app back. Servicing that ends the app without `SessionEnding` will read as `unknown`. Since presence now logs only on change, a quiet log no longer shows that polling is alive. Plugin authors see the new fields once 0.14.0 is published.

**Evidence:** `CompositionFaultFilter`, `Core/Diagnostics/LastExitRecorder.cs`, `ApplicationRestart`, `PresenceService._lastLoggedPresence`, `plugin_contract.proto` (HostInfo 8-10); `CompositionFaultFilterTests`, `LastExitRecorderTests`, `ApplicationRestartFlagsTests`, `PresenceServiceTests`, `PluginHostServiceTests`; `docs/cart-runs/2026-10-25-246-crash-survival/`.

### 2026-10-25 — A plugin can join one named server, and the host never falls back to matchmaking (#247)

**Context:** The field report's farm wanted to pick a server from Roblox's public list (fewest players) and send an account straight into it, instead of hopping blind. The host has targeted specific servers internally since v1.14 (`LaunchTarget.GameJob`, Recycle, Squad), but `LaunchTargetRequest` only carried `share_url` and `follow_user_id`.

**Decision:** `LaunchTargetRequest.target` gains a third oneof member, `GameInstance game_instance = 4` (`place_id`, `game_instance_id`), in the still-unpublished contract 0.14.0; a oneof keeps "exactly one target" true on the wire and an added member is wire-compatible. The plugin lists servers itself (public `games.roblox.com/v1/games/{placeId}/servers/Public`); the host validates the pair through `ServerInstance.TryFrom` plus a GUID check on the job id (it lands in a URL), refuses a half or malformed pair with the new reason code `invalid-target`, and launches `LaunchTarget.GameJob` from that one pair. Deliberately no `ServerInstanceTargeting.Upgrade` on this path: Upgrade reads the launching account's own presence, which is offline because the account must not be running, and with no server it degrades a GameJob to Place, which is silent matchmaking. JoinViaFriend accounts keep the existing rule (`MainNotInThatServer` → `follow-target-not-joinable`). Same RPC and capability, so no new consent grant, but the consent line said "from a link or friend" and now names one specific server, in all seven languages. Not chosen: two loose fields beside the oneof (lets a caller send two targets), and host-side server listing (the issue puts listing in the plugin).

**Consequences:** A full server queues, which can take minutes; the plugin learns where the account landed from `GetRunningAccounts`, because plugin launches get no landing verification (Recycle's `VerifyRecycleLandingAsync` is not on this path). The no-Upgrade rule is pinned by a test that fails with Upgrade inserted (it saw `Place` instead of `GameJob`). Hosts older than 0.14.0 refuse the new target as "no target". Not proven live: needs a plugin built against NuGet 0.14.0. The ru and pl consent strings were reworded by a non-native pass; the translation verifier runs on this delta before the tag.

**Evidence:** `plugin_contract.proto` (`GameInstance`), `MainViewModelLaunchInvokerAdapter` (`ValidateLaunchTargetArgs`, game-instance branch), `PluginLaunchReasonCodes.InvalidTarget`, `PluginGameInstance`; `MainViewModelLaunchInvokerAdapterTests`, `PluginHostServiceTests`; `docs/plugins/AUTHOR_GUIDE.md` ("Join one named server"); `docs/cart-runs/2026-10-25-247-server-targeting/`.

### 2026-10-26 — Every launch ends idle tray clients first; the orphan sweeper refuses to guess (#241, #245, #222)

**Context:** The field report's untracked clients, plain "Roblox" titles and launches that "exited" after a few seconds (#245, #241) were blamed on Roblox's Reconnect. A one-second process watcher (pid, parent, start time, window, redacted command line) lined up against the RoRoRo log on 2026-10-26 found the real mechanism. An idle Roblox tray client (`RobloxPlayerBeta --launch-to-tray`, no window) accepts the next `roblox-player:` launch: RoRoRo's launcher exits clean in about 4 s and the game opens inside the older, untracked tray process (12:18:38-43). Tray clients come from seamless takeover's relaunch AND from Roblox itself: a closing game spawns a `--launch-to-tray` child and exits (12:42:21; this establishes F-110's unverified mechanism). A tray client already hosting a game does not take launches (12:40:12). Two launches handed off seconds apart gave one game, a silently lost second launch and a Roblox fail-fast crash (`0xC0000409`) of the host 90 s later (cause of the crash not proven). `OrphanedClientSweeper` then adopted CElCPapa's game for ELeonDog, because the only tracked exit inside its 2 s grace was ELeonDog's window closing, while the real parent was untracked and the twin tray child was windowless and so excluded from the contest check. Reconnect itself was tested and is clean: same pid, window and title (12:57-12:59).

**Decision:** (A) Right before every launch, in `MainViewModel.LaunchAccountAsync` just before `_launcher.LaunchAsync` (the one path UI, plugin, Recycle, Squad and auto-rejoin launches share), `StopIdleTrayClients` ends idle tray clients, off the UI thread, never blocking the launch. A process qualifies only if it is windowless, untracked AND carries `--launch-to-tray` on its command line, read with `NtQueryInformationProcess(ProcessCommandLineInformation)`; an unreadable command line is never a candidate. Not chosen: "windowless + untracked" alone (kills a browser-started launch while it loads) and an age threshold (misses the one-second-old child a stop-then-relaunch meets). Seamless takeover no longer puts a tray client back, and `RobloxTrayLauncher` is gone. (B) `ClientSuccession.Attribute` adopts nothing when more than one tracked exit is inside its 90 s window, and the sweeper says why once per orphan set: a wrong label is worse than none.

**Consequences:** Live on a dev Release build at 14:10 and 14:13: a closed game's tray child was ended 11-14 ms into the next launch, which ran in its own tracked, named process; two back-to-back launches both landed and were named, and the second clear left the first account's still-loading client alone. While RoRoRo launches, Roblox's own tray icon goes; Roblox brings it back after the next game closes. The reader was checked against a live tray client before wiring (anti-tamper permits the query). Still open: a launch started outside RoRoRo (browser) can be handed to a tray child a recent close left behind, and a single-exit succession would then label it wrongly; excluding `--launch-to-tray` orphans from succession ("B+") waits on observing a real Roblox update restart, because F-103's "update" orphan may itself have been a handoff. The crash-restart leftover-dialog stall (comment on #245) is separate.

**Evidence:** `ProcessCommandLine`, `TrayClient`, `RobloxInstanceStopper.StopIdleTrayClients`, `MainViewModel.LaunchAccountAsync`, `App.TrySeamlessTakeoverAsync`, `ClientSuccession` (`IsAmbiguous`), `OrphanedClientSweeper`; `TrayClientTests`, `RobloxInstanceStopperTests`, `MainViewModelTests` (clear-before-launch order, Recycle), `ClientSuccessionTests` (the 2026-10-26 timeline), `OrphanedClientSweeperTests`; `docs/cart-runs/2026-10-26-241-tray-handoff/`.

### 2026-10-26 — A Windows restart carries on past the leftover dialog (#255)

**Context:** #252 registered RoRoRo for restart after a crash or a Store update. The field log showed where that restart lands: on Oct 24 at 21:51, after the second crash, the gate held the singleton name but saw one windowed Roblox still open, and paused startup on the leftover-process dialog until someone answered at 22:53. With the name held, that dialog is informational and its default (Continue) changes nothing, yet `ShowDialog()` blocks startup and plugin autostart.

**Decision:** `RegisterApplicationRestart` registers the command line `--restarted-by-windows`, which Windows hands back on both crash (WER) and servicing (Restart Manager) restarts. `LeftoverStartupDecision.Decide` takes `restartedByWindows` and returns `ContinueUnattended` for windowed leftovers: clear any headless strays, keep every windowed client running for the startup re-attach scan, log it, no dialog. A hand-started RoRoRo still asks, unchanged. Not chosen: keying on the last-exit record (a person relaunching after a crash is present and can answer), and removing the dialog outright (a person starting RoRoRo with games open still deserves the Clean up option). The BLOCKED modal (Roblox holds the name) is a different gate and still asks.

**Consequences:** Live on Neb at 14:29 with ELeonDog's game open and RoRoRo closed: started with the argument, startup logged "restarted by Windows … continuing without asking" and re-attached pid 33828 by title within a second, no dialog. Started without it at 14:30, the dialog appeared as before. A real WER or servicing restart is still unobserved; the argument path is what those restarts take.

**Evidence:** `ApplicationRestart` (`RestartArgument`, `IsWindowsRestart`), `LeftoverStartupDecision` (`ContinueUnattended`), `App.OnStartup` leftover branch; `LeftoverStartupDecisionTests` (#255 section), `ApplicationRestartFlagsTests`; `docs/cart-runs/2026-10-26-restart-skips-leftover-dialog/`.

### 2026-11-01 — Health states ship on measured signals, and the captcha mark is the follow flag with a face

**Context:** The account-library cycle's PRD (`docs/cycles/2026-11-01-account-library/prd.md`) promises per-account health states on the roster. The scope named three: Expired, Needs 2FA, Captcha-marked. Checking the record at PRD time: task `g5fgibvy7` (captcha-marked accounts, 2026-08-09) reads as unbuilt, but v1.32 shipped the per-account `JoinViaFriend` flag on every launch path with the per-batch ask and the "It's fixed, join directly" clear, so the mark, acknowledge and unmark already exist and only the row's face is missing. The same task's cluster note records that nobody has measured whether a Roblox 403 (today's "Limited by Roblox") is the same condition as the in-client captcha, and no signal for "needs 2FA" has ever been named; `CookieCaptureWindow` words the case but no row state carries it.

**Decision:** (A) The follow-marked health state is the existing `JoinViaFriend` flag given a glyph, a word and an action on the row. No second flag. (B) A health state ships only on a measured signal. The first build task runs the captcha experiment (put one account into the captcha state, record what the ticket and presence endpoints return) and records the result here. "Needs verification" ships if a signal distinct from Expired and from the plain 403 is found; otherwise the row keeps today's two words and the third state is dropped with a note, not shipped on a guess. (C) A 403 never auto-marks an account until (B) proves the equivalence.

**Consequences:** The captcha rider shrinks from a feature to a surface change plus one experiment, and the three tasks circling the same gap (`g5fgibvy7`, `vpk6ay1eu`, the Ur Reset idea) get their shared answer from one measurement instead of three guesses. The risk accepted: the roster may ship with two health words rather than three. The risk refused: a state that fires on the wrong condition and teaches users to distrust the row.

**Evidence:** `docs/features.md` (Join via friend, every path; Limited-session handling), `src/ROROROblox.App/ViewModels/AccountSummary.cs` (`SessionExpired`, `SessionLimited`, the status ladder), dashboard tasks `g5fgibvy7` and `vpk6ay1eu`, `docs/cycles/2026-11-01-account-library/prd.md` > Health states you can act on.

### 2026-11-01 — Account facts: their own typed client, cached in the vault, and membership gated on Roblox Plus

**Context:** The account-library cycle's spec (`docs/cycles/2026-11-01-account-library/spec.md` §2) adds Robux, membership and friends-online to every roster row. `IRobloxApi` has nine private test fakes that stop compiling when the interface grows. Robux is not a secret but is the kind of number a plain JSON file would embarrass someone with. Roblox Plus replaced Premium on 2026-04-30, and the only documented membership endpoint, `premiumfeatures.roblox.com/v1/users/{userId}/validate-membership`, is marked hidden in Roblox's own Swagger with "planned for deprecation on 4/30 (Roblox Plus launch)". The Swagger for economy has only the authenticated-user form, `GET /v1/user/currency`; the per-userId form the community wrappers use does not exist there.

**Decision:** (A) The three facts endpoints live on a new `IAccountFactsApi` typed client with one constructor, registered beside `RobloxApi` with the same `RORORO/<version>` User-Agent and the same `UseCookies=false` primary handler, duplicated on purpose so the rule is visible at both registrations. (B) Cached facts and the private note live inside `accounts.dat` as appended optional fields on `StoredAccount`; nothing new on disk holds a secret. (C) Membership ships only if validate-membership answers for both a Plus cookie and a legacy-Premium cookie when build item 2 measures it; otherwise the fact is dropped with a note here. (D) A facts failure records a short reason and never sets `SessionExpired` or `SessionLimited`; `PresenceService` stays the only authority on health. (E) Facts refresh on panel expand, launch end and a one-per-minute timer picking the single stalest account older than ten minutes, through one worker at the backfill lane's 2.5 s ± 0.5 s pacing, and never as a startup sweep (the v1.1.2 anti-fraud lesson at `App.xaml.cs:899-914`).

**Consequences:** One new fake in one new test file instead of nine edits. `accounts.dat` is rewritten about once a minute at steady state through the existing gated tmp-then-move path. The row may ship without a membership badge. The 2.5 s constant is lifted into `Core/BackfillPacing.cs` so `AccountUserIdBackfillService` and the facts worker read one number.

**Evidence:** Roblox legacy API reference pages for Economy v1, Friends v1 and PremiumFeatures v1 (read 2026-11-01); `src/ROROROblox.Core/RobloxApi.cs` registration at `App.xaml.cs:1110-1119`; the nine `IRobloxApi` fakes listed in spec §2.2; dashboard decision `gwvtm29nokrTY78C0kZh`.

### 2026-11-01 — Health is a ladder with a measured third rung, and the follow mark does not beat presence

**Context:** The PRD (2026-11-01 entry above) ruled that a health state ships only on a measured signal. `RobloxApi` maps 401 to `CookieExpiredException` and 403 to `SessionLimitedException` and reads no headers. Roblox sends `rblx-challenge-id`, `rblx-challenge-type` and `rblx-challenge-metadata` on a 403 that wants a step-up; the type values are community-observed (`twostepverification`, `captcha`, `reauthentication`, `security-questions`, `proofofwork`), not documented. The existing `JoinViaFriend` flag has no face on the row.

**Decision:** `AccountHealth { Ok, FollowMarked, Limited, NeedsVerification, Expired }` on `AccountSummary`. The candidate signal for Needs verification is a 403 on the authentication-ticket POST that carries `rblx-challenge-type`; a 403 without it stays Limited; 401 stays Expired. `SessionLimitedException` gains `ChallengeType` read from the header. Build item 1 records the status, every `rblx-*` header and the body for a captcha-state account, an expired cookie and a limited account before any state is called done; `NeedsVerification` is set only from that signal and is dropped if the limited account shows the same header. Expired, Needs verification and Limited beat presence in the secondary line as Expired does today; Follow-marked is a permanent badge on the name line and takes the secondary line only when the account is not running, so a marked account in a game still says where it is. A 403 never auto-marks an account.

**Consequences:** Two derived brushes, no new theme slot, every state carries a glyph and a word for flatline. The action per state is a command that already exists except "Open Roblox for this account", a home launch. If the measurement finds no distinct header, the row keeps today's two words and the enum member stays unset.

**Evidence:** `src/ROROROblox.App/ViewModels/AccountSummary.cs:742-834` (status ladder); `src/ROROROblox.Core/Diagnostics/PresenceService.cs` (`LimitedFlipThreshold = 3`); community client sources for the header names (roblox-api `challenge.rs`, RoZod); spec §1.

### 2026-11-01 — #221 is a 100 ms foreground ring, not an input hook

**Context:** `ActivityMonitor` polls `GetLastInputInfo` once a second and credits the account whose window is foreground at sample time (`ActivityMonitor.cs:93-111`). Issue #221's reproduction (bring B forward, tap, restore C within a second) credits C. The exact instant of input is available only through a low-level keyboard or mouse hook or a Raw Input sink, both of which give a Store binary a keylogger-shaped capability.

**Decision:** Sample the foreground pid every 100 ms into a 32-entry ring keyed by `GetTickCount`-domain ticks, and on an advanced input tick credit the ring entry at or before `LASTINPUTINFO.dwTime`. No hook. The replay test fails on the old code and passes on the new, with a second row placing the switch-back inside the same 100 ms window so the ring, not just the faster period, is what passes.

**Consequences:** Ten cheap Win32 calls a second. Attribution is exact to within one sample, which is inside a human reaction time. The macro wall holds: core observes, and reads nothing about what was typed.

**Evidence:** `src/ROROROblox.Core/Diagnostics/ActivityMonitor.cs`, `ISystemInputClock.cs`, `Win32SystemInputClock.cs`; GitHub issue #221; spec §7.1.

### 2026-11-01 — Two PRD riders shrank on reading the tree: Play as is a new control, #231 is already shipped

**Context:** The PRD said Play as reuses "the same account picker Squad Launch uses" and that this cycle builds a tag-time catalog drift gate. `SquadLaunchWindow` picks a target; which accounts go is each row's `IsSelected` dot, and no account picker exists anywhere. `scripts/check-plugin-catalog-drift.ps1` landed 2026-10-19 (`86b0670`) and 2026-10-23 (`129e408`), runs as `Check plugin catalog drift` at `release.yml:88-94` between Test and the Velopack build, and ran green on the v1.34.0.0 and v1.35.0.0 tag runs; all five catalog rows already read `626Labs LLC`.

**Decision:** Play as is a new `AccountPickerFlyout` (a `ContextMenu` over `MainViewModel.Accounts`, masked under streamer mode by binding the masked properties), not a reuse. #231 and tasks `eejy3xvcu` and `g5hjernie` close on the v1.35 run's step output quoted into their closing comments; nothing is rebuilt.

**Consequences:** One more new control than the PRD counted, no new window, no modal fence moves. One fewer build item.

**Evidence:** `src/ROROROblox.App/SquadLaunch/SquadLaunchWindow.xaml.cs` (constructor takes counts, returns `SelectedTarget`); `git log -- scripts/check-plugin-catalog-drift.ps1`; `gh run list --workflow=release.yml`; `docs/store/plugins-catalog.json`.

### 2026-11-01 — The v1.36 build plan is Core first, baselines before any XAML, and the live probes are a checkpoint rather than a blocking item

**Context:** The account-library cycle's spec (`docs/cycles/2026-11-01-account-library/spec.md`) named "run the captcha experiment" as build item 1 and gated two row states on live measurements: Needs verification on a `rblx-challenge-type` header seen on a captcha-state account and not on a limited one, and the membership badge on `validate-membership` answering for a Plus cookie. Putting an account into the captcha state and supplying cookies are a person's actions, not a worker's. Separately, spec §6 pins the collapsed row to v1.35's height while §2.1 adds a facts line under the status line; both cannot hold once facts arrive. And three of §6's measures (the v1.35 row height, the v1.35 startup time, the #222 windowless count) cannot be captured after the first XAML change.

**Decision:** (A) Item 1 of `checklist.md` captures the three baselines on `5a8fe61` and changes no feature. (B) Items 3-5 (facts lane, Library join, `AccountPanelViewModel`) land Core-only and tested without WPF before any XAML. (C) The probes are a checkpoint: item 2 builds the vocabulary and a Core-referencing probe tool under `tools/EndpointProbe/` that never prints a cookie and writes redacted reports under `probes/`; C1 (after item 5) is where Este runs it and picks rendered mocks for the row, panel, Library and Play as flyout. The code is shaped so an unmeasured state never sets (`NeedsVerification` has one setter path; the membership badge is absent until the probe answers), so a probe not yet run does not block items 6-9, and the gate is re-checked at C2. (D) The facts line collapses when every fact is null and the note is empty, so an upgraded roster matches v1.35 to the pixel until the first refresh; the populated row's height delta is pinned as a second constant set by the C1 mock. (E) `TypedHttpClientRegistrationTests` gains an assertion that both `RobloxApi` and `AccountFactsApi` register with `UseCookies == false`, closing the "no test guards it" gap CLAUDE.md records, because this cycle adds a second place to get it wrong.

**Consequences:** Sixteen items and three halts (C1 after 5, C2 after 7, C3 after 9), above the usual Cart count and stated as the honest size. An autonomous build can start tonight without Este's hands; the two states that need his measurements ship or drop at C1/C2 on evidence. Assumptions 21-28 in the checklist are his to reverse.

**Evidence:** `docs/cycles/2026-11-01-account-library/checklist.md` (header, items 1-3, C1, assumptions); spec §1.2, §2.2, §6; `docs/cycles/2026-10-05-alerts/checklist.md` (the halt pattern and item 6b, the mid-build catalog sweep this plan schedules as item 13 instead).

### 2026-11-02 — C1 picks: the facts line is A1, the Library is tiles, Play as is two lines

**Context:** The v1.36 build halted at C1 for Este's picks against `docs/cycles/2026-11-01-account-library/mocks/c1-mocks.html`. The plan's assumption 21 said the facts line collapses when every fact is null and the note is empty, "so an upgraded roster matches v1.35 to the pixel until the first refresh". Item 5 primes last played from local history at load, before any network refresh.

**Decision:** 0a keep (the follow mark stays on the name line), 0b cyan (a marked account at rest keeps the cyan dot), A1 (the facts line is its own line under the status line), C1 (square icon tiles), D2 (Play as rows on two lines, status under the name), E keep (a played place with only a saved private server still shows in Recent). B, the panel layout, is still open. Inside A1: last played counts as something to say, so an account with history shows the line from the first paint with last played alone.

**Consequences:** The pixel-identical-to-v1.35 property narrows to accounts with no history and no note; `AccountRowCollapsedRenderTests` pins that case and a second constant for the populated line. The probes have not run, so Needs verification stays unset, the membership badge stays absent, and C2 re-checks both.

**Evidence:** `docs/cycles/2026-11-01-account-library/mocks/README.md` (Picks, 2026-11-02); checklist items 6, 7, 9.

### 2026-11-02 — The panel is B1, and the facts line spans the row instead of the name column

**Context:** Este's first C1 reply named no B option; asked separately, he picked B1 (three columns). Item 6's first build (`3997bde`) put A1's facts line inside the name column, as the mock drew it. The mock's row had a slimmer actions column than the real one (no games box, no rightmost button), so at the declared 900 px the real name column sits at its 160 px minimum: every badge wrapped onto its own line and a populated row measured 174 px against the collapsed 92.

**Decision:** The facts line is a second grid row inside `AccountRowBorder`, spanning the name and actions columns (`6ddfaa0`). Row 0 is `*`, not `Auto`: an `Auto` row 0 measured the collapsed row at 100 px, and the star row reproduces v1.35's implicit single row exactly. The expired rule, grip and avatar span both rows; the name and actions stay in row 0. B1 is the panel layout for item 7.

**Consequences:** A populated row is one line taller (114 px at 96 DPI, 142 at 120) and the collapsed row is still v1.35's 92 / 115. On rows that show the Follow strip or tags, the facts line sits below them rather than directly under the status line; Este sees it at C2 and can overrule. B1's columns get narrow in German at 125%, so item 7 wraps or trims rather than clips. Mocks for later items are built from the real row's actions inventory.

**Evidence:** `docs/cycles/2026-11-01-account-library/mocks/compare/item6-facts-row-*.png`; `AccountRowCollapsedRenderTests` (`PopulatedRowHeight96/120`); `src/ROROROblox.App/MainWindow.xaml` (the row Grid's `RowDefinitions`).

### 2026-11-02 — The Library page: four tiles to a row, Remove asks in a bar, and Core stops wording the private-server suffix

**Context:** Item 9 rebuilt `GamesPage` to the C1 and D2 picks. Four things the plan assumed did not hold in the tree. (1) The plan said the two `MessageBox` removal confirms become "the themed confirm the History page uses": the History page uses a stock `MessageBox` (`SessionHistoryPage.ShowMessage`), so there is no themed confirm to reuse, and a new modal would have moved `ModalDefaultButtonSafetyTests` and `WindowChromeFenceTests`, which the item says must not move. (2) The C1 mock drew six tiles across a 900 px window; the real page is 684 px of content beside the shell's rail, and the German "Spielen als" needs a 144 px tile, so the grid is four across at the shell's default size, three at its minimum. (3) WPF-UI's `VirtualizingWrapPanel` names its axes the other way round from the toolkit it was ported from: `Orientation="Horizontal"` arranges items in columns and scrolls sideways (the first render was a single sideways row); the page wants `Vertical`. (4) `FavoriteGame.DropdownLabel` was English prose in Core, and `NoRawXamlProseFenceTests` does not read `StringFormat` inside a binding, so it was never the guard the plan named.

**Decision:** Remove asks in an in-page bar (Cancel takes focus, Escape cancels, the decision is `LibraryViewModel.RequestRemove` / `ConfirmRemoveAsync`), not in a window and not in a stock dialog. The tile is 144 x 246 with a 128 px icon; the list is one fixed-width right cell so header and rows line up in every language. Orientation is `Vertical`, spacing `BetweenItemsOnly`. `DropdownLabel` is deleted from Core; the row's game picker draws the `Shell_Games_PrivateSuffix` key from an item template. The Play as picker is a hand-themed `ContextMenu` (DividerBrush edge, because `InteractiveEdgeBrush` on a decorative border fails `InteractiveEdgeBindingTests`), lists every account, disables only Expired ones, and leaves Limited and follow-marked accounts pickable. `LibraryPageXamlTests` guards what the prose fence cannot: no `StringFormat`, no `MessageBox` under `Games/`, no trigger setter other than Visibility or IsEnabled.

**Consequences:** Four tiles fully above the fold plus a partial second row at the shell's default size, where the mock promised about 12; if C3 wants more, the lever is the tile width, and the cost is German. A `ContextMenu` cannot be hosted in the render harness's tree, so the flyout is rendered detached through a VisualBrush and the disabled item's tooltip is not in the capture. Item 8's `LibraryView` / `LibraryFilters` allow-list entries are gone; the page names `LibraryViewToggle` and `LibraryFiltersRow`.

**Evidence:** `docs/cycles/2026-11-01-account-library/mocks/compare/item9-*.png`; `LibraryGridRenderTests` (virtualisation at 100 entries, the DEFAULT and PRIVATE words in both layouts); `LibraryFlyoutTests`; `LibraryPageXamlTests`; `MainViewModelTests.PlayAs_*`.

### 2026-11-02 — The Plus badge ships, and RobloxApi stops following redirects

**Context:** C1 gated the membership badge on `validate-membership` answering for a Plus cookie. The live probes (all eight saved accounts, `docs/cycles/2026-11-01-account-library/probes/`) found it answering 200 for every cookie: `true` for one account, `false` for seven. Este confirmed that account is on Roblox Plus and the others are not. Separately, the item 3 cookie audit left `RobloxApi` following redirects because share-link resolution "may rely on" them.

**Decision:** `App.ConfigureServices` constructs `AccountFactsService` with `membershipEnabled: true`; Core keeps the default `false`, so only a measured wiring turns it on. `RobloxApi`'s handler gets `AllowAutoRedirect = false`, matching the facts client: every cookie-carrying call it makes goes to a fixed roblox.com API endpoint, share links resolve by a POST to the resolve-link API rather than a redirect chase, and `www.roblox.com` appears only as a Referer. Needs verification stays unset: no account was in the captcha state, so the 403 comparison it depends on has not been made.

**Consequences:** One more request per account per facts refresh (three instead of two), on a deprecation-marked endpoint; if it stops answering, the badge goes absent and the row's `LastError` says why. A Roblox endpoint moved behind a 3xx now fails visibly through `RobloxApi`'s existing non-success paths instead of silently re-sending `.ROBLOSECURITY` to the new location. `TypedHttpClientRegistrationTests.CookieCarryingClients_PrimaryHandler_DoNotFollowRedirects` covers both clients and was watched failing on `RobloxApi` first.

**Evidence:** `docs/store/smoke-2026-11-01-account-library.md` (Probes, 2026-11-02); `src/ROROROblox.App/App.xaml.cs` (the facts service wiring); `src/ROROROblox.App/RobloxHttpClients.cs`; `src/ROROROblox.Core/RobloxApi.cs` (the endpoint constants).

### 2026-11-02 — A membership failure only ever costs the badge

**Context:** The entry above shipped the badge with the spec's §2.2 failure rule: a non-200 from `validate-membership` blanks membership and sets `LastError`, and a 401, 403, timeout or network error on it throws the whole refresh away. The rule was written while membership was off. With it on, a deprecation-marked endpoint that Roblox removes (a 404 or 410, or a host that stops resolving) would paint "last try failed (404)" on every row right after Robux and friends refreshed fine, or keep every row's Robux and friends stale. That is the case the gate's own comment named as its reason. A 403 from it cannot mean the session is dead either: the same cookie answered the other two calls a moment earlier.

**Decision:** Membership is asked last and can only change the badge. No membership failure sets `LastError` or abandons the refresh. A transient one (timeout, network, any other exception, 408, 429, 5xx) keeps the last known badge; a definitive one (any other status, 401/403/404/410 included, or a 200 body that is not `true`/`false`) drops it to unknown rather than show it wrong. The reason goes to a Debug log line instead of the row. This deviates from the cycle spec's §2.2 ("anything else → null with `LastError` set") and from the Consequences line of the entry above.

**Consequences:** If Roblox removes the endpoint, the badge disappears from every row and nothing else changes. A Plus account whose lookup blips keeps its badge until the next refresh answers. Robux and friends 401/403 handling is unchanged. `AccountFactsServiceTests.AFailedMembershipLookup_NeverCostsRobuxOrFriends_AndOnlyATransientOneKeepsTheBadge` covers 13 failure shapes against a stored "plus" and was watched failing on all 13 first; the two membership rows left the 401/403 theory.

**Evidence:** `src/ROROROblox.Core/AccountFactsService.cs` (`FetchAsync`, `MapMembership`); `src/ROROROblox.Tests/AccountFactsServiceTests.cs`.

### 2026-11-02 — The startup bar is judged without the compat fetch, and v1.36 passes it at +1.1%

**Context:** Spec §6 sets a 10% startup bar: the branch's median from the `ROROROblox starting` banner to the `Startup mutex:` line, against `5a8fe61`, over five alternating cold starts each. The C2 run (`docs/store/smoke-2026-11-01-account-library.md`, Controlled A/B) measured +20.8% that way. Splitting each start at its logged steps put the entire gap in one segment, theme to gate, which is a single awaited network call (`RobloxCompatChecker.ResolveMutexNameAsync`, the `roblox-compat.json` fetch, 2 s bound) that neither build changed. That fetch is bimodal on this connection, about 475 ms or about 800-930 ms, in both builds, and the branch drew the slow mode more often.

**Decision:** Este ruled that the bar is judged on startup minus the compat fetch (banner to theme plus gate to mutex). On that measure the branch median is 1072 ms against 1060 ms, +1.1%, a pass. The fast-fetch starts alone agree (+2.5%). A1 was excluded (it swept two plugin processes the Store RoRoRo left running) and not repeated, so v1.35 is n=4.

**Consequences:** A future startup bar that includes a network call needs either the fetch excluded or many more starts. Five per build cannot outvote a 2:1 bimodal network segment. The facts lane's "never at startup" promise was checked in the same run: zero facts requests before the first 60 s tick on any branch start.

**Evidence:** the smoke doc's Controlled A/B table (per-segment timings for all ten starts); `src/ROROROblox.App/App.xaml.cs` (the startup order around `ResolveMutexNameAsync`); `git diff 5a8fe61 HEAD -- src/ROROROblox.Core/RobloxCompatChecker.cs` (empty).

### 2026-11-02 — C2 rework: coloured facts, the expander before the name, three per column

**Context:** Este's C2 eyes-on pass picked three options from `mocks/c2-rework.html`: F2 (outlined, coloured facts), E1 (the panel expander moves into the name column, before the name, and opens cyan) and P1 (every panel column shows three entries, with the totals and a See all link in the headers). The approved capture is `mocks/c2-brand.png`.

**Decision:** F2: Robux is a Cyan outline with Cyan text, friends online a Cyan outline with a 7 px Cyan dot before white text, Plus a Magenta outline with `HealthLimitedBrush` text in bold (raw Magenta text fails AA on the row in three themes). They are three styles BasedOn `FactBadgeStyle` in `ControlStyles.xaml` (`FactBadgeAccentStyle`, `FactBadgeAccentTextStyle`, `FactBadgePlusStyle`), theme slots only, no literals; the word stays "Plus" in the localized case (the mock drew PLUS). E1: a dedicated `PanelExpanderToggleButtonStyle` with its own template, the shared toggle's rest and hover and press unchanged, and open drawn as a Cyan outline and Cyan glyph with no fill (the shared template's checked state is the grey press sheen). The expander is 20x20 with -1 vertical margins, so it lays out at 18 DIP: the name line is 19 DIP on an ordinary row and 21 with the MAIN pill, a 20 px box with no margin grew the collapsed row from 92 to 93, and the four row-height pins (92, 115, 114, 142) hold unchanged. P1: `RecentCap`, `FavouritesCap` and `PrivateServersCap` are all 3 (spec 3.2 said 8); Favourites and Private servers keep the Library's own order and show the first three; each header reads "FAVOURITES · 6" (hidden when empty) and, only when the total is over three and the panel has an `openLibrary` delegate, a Cyan "See all" button that opens the Library page. Recent carries neither. The link lays out at the heading's 13 DIP with -1 margins (measured: without them the header grew 2 DIP and a heavy panel scrolled).

Mine, not Este's, and open to a veto: the first measurement of the new text pairs on an expired row (`RowExpiredBg`) failed AA. `HealthLimited` measured 3.97 brand, 4.41 midnight, 3.54 magenta-heat and 3.45 flatline, and `Cyan` 3.54 under magenta-heat. So the two text-colouring styles fall back to `WhiteBrush` on an expired row through a `SessionExpired` DataTrigger; the outlines and the bold stay, and White on `RowExpiredBg` is a named pair now. The same shape already exists for the Follow-marked badge (Cyan text, 3.54:1 on an expired row under magenta-heat); it is not touched here.

**Consequences:** Moving the expander out of the actions column took it from 630 to 598 DIP; at the declared 900 px the actions column's right edge overshoots the roster viewport by 14 DIP (46 before), so Remove still clips by 14. The same move costs the name column 28 DIP: the main row's name line wants 142 DIP against the column's 132, so the MAIN pill's right edge is clipped by 10 (an ordinary row fits). The two ways to give that back are raising the name column's `MinWidth` 160 to 170 (Remove then clips 24) or trimming the column's right margin; neither is taken without a ruling. The expander is now first in the tab order after the grip and before the name column's other buttons. The heavy-panel fit case (8 Recent, 6 Favourites, 4 private servers) fits the declared 900x600 with no roster scrollbar at 326 DIP of 326; the light panel measures the same, so the vertical budget has no slack either way. Ratchets moved with it: `AccessibleNamingFenceTests` scanned floor 217 to 219 (the two named See all links; the unnamed ceiling stays 1), the `FactBadgeNamingFenceTests` scan now matches `FactBadge*Style` (floor still 5), and `ButtonStateGateTests` and `RenderedStyleGateTests` each classify the new expander rank.

**Evidence:** `mocks/c2-rework.html` and `mocks/c2-brand.png`; `mocks/compare/c2-*.png`; `src/ROROROblox.App/Controls/ControlStyles.xaml` (the three badge styles, `PanelExpanderToggleTemplate`); `src/ROROROblox.App/MainWindow.xaml` (name line, facts line, panel headers); `src/ROROROblox.App/ViewModels/AccountPanelViewModel.cs`; `MainWindowOneAccountFitsTests` (placement, overshoot, heavy panel); `AccountPanelXamlTests` (open state, expired fallback); `ButtonStateGateTests.ThePanelExpanderOpenState_ClearsBothFloors_UnderEveryTheme`; `ContrastPairGateTests.NamedPairs`.

### 2026-11-02 — Remove never clipped after E1; the MAIN pill did, and the game picker gives it the room

**Context:** The C2 rework entry above reports Remove overshooting the roster by 14 DIP at the declared 900 px (46 before the move), and item 7 reported v1.35 clipping it by 15 and 64. All of those came from one harness helper, `MainWindowOneAccountFitsTests.Measure`, which measured the actions' right edge from the roster `ScrollViewer`'s outer edge. The scroller has `Padding="24,12,24,16"` and `ViewportWidth` excludes that padding, so every figure carried an extra 24 DIP. Measured from the roster's content, Remove has had room since the expander moved (10 DIP spare at a 160 picker). The MAIN pill's clip was real: the main row's name line wants 142 DIP (expander, name, pill) and the name column gave it 132.

**Decision:** The game picker's `MinWidth` goes from 160 to 132 (Este approved the 28 DIP cut to fix both clips; only the pill needed it). The helper now measures from the `ItemsControl`. `AtTheDeclared900px_RemoveAndTheMainPillBothFit` asserts both. It was run at three widths: at 132 it passes (Remove 14 DIP spare, pill 142 of 142 with no games saved, 142 of 143 with games); at 160 it fails on the pill; at 300 it fails on Remove.

**Consequences:** At the minimum window size a long game name in the per-row picker trims about 28 DIP sooner. With no saved games, the empty picker's hint holds it wider than 132, so the pill fits with no DIP to spare in English and may clip in a longer language at 900 px. Two old records carry the inflated figures with a correction beside them: the checklist's item 7 note and the smoke doc's C2 run order. Nothing shipped on them.

**Evidence:** `src/ROROROblox.Tests/Rendering/MainWindowOneAccountFitsTests.cs` (`Measure`, `AtTheDeclared900px_RemoveAndTheMainPillBothFit`); `src/ROROROblox.App/MainWindow.xaml` (the picker grid's comment); `docs/store/smoke-2026-11-01-account-library.md` (C2 eyes-on walk).

### 2026-11-03 — The Plus badge draws our own plus glyph, not Roblox's mark

**Context:** After the C2 walk Este asked whether the Plus membership badge could show Roblox's own Plus icon, the hexagon. That icon is a Roblox mark. The Store listing, the About box and the README all state that RoRoRo is not affiliated with Roblox Corporation and uses the word "Roblox" only to describe compatibility. Shipping their logo in the binary pushes against that statement and risks Store IP review.

**Decision:** Option (a), Este's pick: the badge leads with a plus glyph drawn in-house (an 8 px Path, two strokes) beside the existing word, inside the existing magenta outline. Its stroke binds to the word's foreground, so the expired-row white fallback reaches it. It sits inside the text line, so the facts line keeps its height.

**Consequences:** `AccountPanelXamlTests.ThePlusBadge_LeadsWithOurOwnPlusGlyph_InTheWordsColour_AndAddsNoHeight` pins the order, the colour in both states, and the height. It was watched failing three ways: the glyph missing, a hard-wired magenta stroke, and a 22 px glyph (badge 17 to 24 px). A 14 px glyph does not fail it, since it still fits the line. Revisit if Roblox publishes brand guidance permitting third-party use of the Plus icon.

**Evidence:** `src/ROROROblox.App/MainWindow.xaml` (the Plus badge); `docs/cycles/2026-11-01-account-library/mocks/compare/c2-window-brand-96dpi.png`.

## 2026-11-03: the welcome window grows to 810 px tall (v1.36 item 10)

**Context:** The tour's step rows were a horizontal StackPanel, so detail lines never wrapped and ran off the right edge (visible in the item-10 captures, step 1 included, since v1.35). Fixing that into a two-column Grid made the tour want 804.7 px at 96 DPI against the declared 760, and `WindowContentFitsTests` (which now covers `WelcomeWindow`) failed.

**Decision:** Wrapped details, and `Height` 760 to 810 (Width 600, MinHeight 600 unchanged), rather than trimming the step padding and margins by about 45 px or letting the frame clip. German and Russian still scroll about 43 px in the tips block, which is the ScrollViewer doing its job.

**Consequences:** On a 768 px-high display the window is taller than the work area, as 760 already nearly was. If that matters, trim the rhythm instead of the content.

### 2026-11-03 — The tour stays 760 tall; two shipped tour defects fixed with it

**Context:** Item 10's worker made the tour's step details wrap (they ran off the right edge unwrapped, step 1 included, since v1.35). That made English want 804.7 px, and it raised the window to 810 to pass `WindowContentFitsTests`. The window is centred on its owner and **Got it** is its only exit, at the bottom: on a 1366x768 laptop an 810 px window runs past the work area and can hide it.

**Decision:** The window goes back to 760. Spacing pays for it instead: step padding 12 to 8, the gap between steps 10 to 8, the outer margin 28 to 22, and the gap under the hero 22 to 16. Two defects in the tour that shipped through v1.35 are fixed in the same commit. The title read "Welcome toRoRoRo" in every language, because resx trims the trailing space of "Welcome to"; the gap is now a 9 px left margin on the RoRoRo half, pinned by `WelcomeTourTests.TheTitlesTwoHalves_AreSeparatedByAMargin_NotByATrimmedSpace` (watched failing with the margin removed). The tray tip carried an embedded newline and 24 spaces from its XAML origin, in English and all six catalogs, which rendered as a broken indent; it is one line now in all seven files, and the culture resx are regenerated.

**Consequences:** English fits 760 with no scroll; German and Russian scroll a little inside the tour's ScrollViewer, with Got it always visible. The worker's entry above, which records 810, is superseded by this one.

**Evidence:** `src/ROROROblox.App/About/WelcomeWindow.xaml`; `docs/cycles/2026-11-01-account-library/mocks/compare/item10-tour-*.png`.

### 2026-11-03 — Item 11's riders: input credit at the input's tick, the install channel, two fences

**Context:** Four riders from spec §7.1, §7.2, §7.4 and §7.5.

**Decision:** #221. `ActivityMonitor` samples the foreground every 100 ms into a 32-entry `(tick, pid)` ring and credits the ring entry with the greatest tick at or before `LASTINPUTINFO.dwTime`. It uses no hook, because `WH_KEYBOARD_LL` or Raw Input would be keylogger-shaped on a Store binary. The 2026-09-29 replay credited C on the old code and B on the new; the red is recorded in the commit message. #52. Diagnostics reports `AppVersion.Display` (the About page's string) and an `InstallChannel` (Store, Sideload, Direct download, Dev). `IHostBuildIdentity` is registered by factory, because the type has two public ctors. A composition-root test fails when the identity is not handed to the collector. Two text-scan fences. `CursorFenceTests` found 22 sites against the spec's 18 and has a floor of 15. `ListingSheetParityFenceTests` checks 14 bullets, 20 features and a 200-character short description in all seven sheets. Both fences were mutation-checked.

**Consequences:** `Sample()` runs ten times a second; its Trace line stays Trace. snapshot.txt gains an English, invariant `Channel` line under `App version`.

**Evidence:** `af28ec2`, `b1bef61`'s cherry-pick, `e79b86f`, `b9a1ebe`.

### 2026-11-03 — #222 builds the sweeper rather than closing on numbers

**Context:** The spec's rule was to close #222 if one ten-launch day held windowless strays at or below one. That day never ran. The smoke table holds two point counts, both 0. C2 also saw a windowless client alive 40 minutes after an Open Roblox home launch.

**Decision:** Build spec §7.3's sweeper branch. `Tray/IdleTrayClientSweeper` runs on its own 30 s `PeriodicTimer` and calls `StopIdleTrayClients(isTracked, minAge: 2 min)`. Its tracked set is `IRobloxProcessTracker.Attached`, the same source the pre-launch clear uses; the spec said `AccountsSnapshot`, but the clear never read it. The pre-launch clear passes `minAge: null`, so its rule is unchanged. An unknown start time is never swept.

**Consequences:** The sweeper only touches `--launch-to-tray` clients. If the C2 stray was an ordinary windowless client, the sweeper does not catch it, and the dashboard task for it stays open.

**Evidence:** the sweeper commit; `docs/store/smoke-2026-11-01-account-library.md` (#222 table).

### 2026-11-03 — #230 takes the hint path; the hint already shipped

**Context:** #230 rides only if task `y6u70eghn`'s host fix had merged. It is still in progress.

**Decision:** Use the fallback. The Settings hint `SettingsPage_AlertSoundPluginsHint` ("Silent silences RoRoRo's own alerts only…") already exists (c7564f2), so the remaining work is naming it in the 1.36 release notes (item 15).

**Evidence:** `src/ROROROblox.App/Properties/Strings.resx`.

### 2026-11-03 — Health badges lead the facts line; the name and status trim; Remove stays on the row

**Context:** Item 13's `LabelWrapMeasurementTests` rendered the real row in seven languages at the declared 900 px. The C1 mock put the health badge on the name line, but the mock row had no game pickers and no Remove. On the real row, an expired account's badge pushed the name to zero width in English. The MAIN pill read "HAUP" in German, because the name line was a horizontal StackPanel and the name's ellipsis never engaged. On expired and limited rows, Re-authenticate beside Launch As pushed Remove off the row; that had shipped for expired rows through v1.35. C2 missed all of it because Este has no expired, captcha or limited account.

**Decision (Este's):**
- The health and Follow-marked badges lead the facts line, and a badge row always shows it. The row comes out at the populated height, 114 at 96 DPI.
- Re-authenticate takes Launch As's slot on expired rows. Launch As also collapses on limited rows, where it was only disabled. That part is mine: the option as offered said the game picker would shrink instead, but a 132 DIP picker could not give back the roughly 100 DIP needed.
- The name and status lines are Grids, so their text trims and the full text is in a tooltip.
- The game picker goes 132 to 120 DIP and Re-authenticate's padding 12 to 8. The room came from the picker, not the name column, because the actions column is shared across rows: a narrower name column would trim every French main account's name.

**Consequences:** One expired account no longer widens every row's actions past 900 px. `HealthBadgeRenderTests` now pin badge rows at the populated height, with the badge in the facts line. A mid-row badge was a mock that did not survive real widths, so at the next C-checkpoint the mocks carry the real actions column.

**Evidence:** `9830000`, `b44ce76`, `1986347`; `mocks/compare/item13-*`.

### 2026-11-05 — The v1.36 carousel is harness frames for the account screens, and About and Diagnostics leave it

**Context:** Store frames from the live app have to be captured in streamer mode, and streamer mode masks the new account facts (Robux, Plus, friends online, the note), so a live frame of the headline feature shows a row of masked words. Separately, the live Diagnostics frame read "Channel: Dev build" because the capture ran on a dev build, and the About page added nothing the carousel needed.

**Decision:** Frames 01 to 04 (accounts, account panel, account health, Library) are renders of the real `MainWindow` and Library page over fake accounts, games and numbers, from the opt-in `MarketingFrameTests` (`RORORO_MARKETING_FRAMES=1`), in all seven languages. Frames 06 to 09 stay live captures in streamer mode; 05 and 10 carry over from English. About and Diagnostics are dropped from the carousel. The ten-file set per language is unchanged.

**Consequences:** The harness frames are only as true as the fake data, so nothing in them is fetched and no real name or id appears. A change to the row or panel layout re-renders them by running the test, not by recapturing. The carousel no longer shows Diagnostics, so the #52 channel line is not visible in the listing.

**Evidence:** `fa8d8fe`, `7c69116`, `30c4160`; `docs/store/screenshots/README.md`; `src/ROROROblox.Tests/Rendering/MarketingFrameTests.cs`.

### 2026-11-05 — The v1.36 listing is rewritten launcher first, and the verifier's full re-read found seven defects already shipped

**Context:** The listing had to carry accounts at a glance, health badges and the Library, and the old order no longer fit. Rewriting all seven sheets meant the translation verifier re-read every block, and a full re-read of text that had shipped before is a different test from a delta review.

**Decision:** The English listing is rewritten launcher first: the short description leads with the launcher ("alts when you want them", 184/200), the long description opens with the one-account story and keeps the multi-account paragraph intact, three bullets are new (accounts at a glance, health badges, the Library), features stay 20/20, and captions follow the new carousel order. The six translations follow. The verifier ran three rounds over all six sheets (short, long, features, What's new, copyright, trademark; 36 pairs). Fixed, all defects in sheets that shipped in v1.35 or earlier: pt-BR trademark disclaimer dropped "trademarked" in the long description and the trademark field; ru repeat-frequency sentence ungrammatical; ru memory watchdog feature said "real price" for "real RAM cost"; ru and pl uptime feature lost its "Uptime marks" title; pl "Drops" read as "logouts"; es plugin grants lost "by name". That is seven defects across the six sheets (the pt-BR disclaimer is one defect in two fields; the uptime title is one per sheet). Overruled with reasons: rule 3 on the app's own labels (Play as, Quit, Library), and the verifier's reading of "double-click main launch".

**Consequences:** The pt-BR trademark text is the zero-tolerance one; it now reads "O termo registrado é usado apenas". `ListingSheetParityFenceTests` (#232) now ties the six sheets to the English one so a dropped bullet cannot reach Partner Center unnoticed. The three-surface audit (short, long, features) against the fresh release notes is still the release's gate.

**Evidence:** `docs/store/submission-packet-1.36.0.0.md` section 3; `ab48e6b`, `f50b3f1`, `6c5bf40`, `545a776`.

### 2026-11-05 — PRIVACY.md's contact is support@626labs.dev

**Context:** The policy's contact line was a personal Gmail address, while the Store support contact field carries a 626 Labs address.

**Decision (the owner's):** The policy's contact is `support@626labs.dev`, matching the Store support contact. The same pass made PRIVACY cover the facts lane (new rows for `economy.roblox.com` and `premiumfeatures.roblox.com`, friends-online in the presence row, the Diagnostics-bundle section rewritten to match `BuildSupportBundle`); the three rows measured on 2026-10-11 are untouched.

**Consequences:** Anything leaving the building uses the 626 Labs address, never the personal one. The old address may still sit in older published copies of the policy.

**Evidence:** `2b09768`, `ab48e6b`; `docs/PRIVACY.md`.

### 2026-11-05 — Every test-side XAML parse runs under one process-wide lock, and v1.36.0.0 was re-tagged

**Context:** The first push of `v1.36.0.0` (on `8d2f711`) fired `release.yml`, whose single full-solution test run crashed the test host 131 tests in: `XamlParseException`, "Collection was modified; enumeration operation may not execute", from `App.InitializeComponent` on the render host thread. WPF's BAML reader shares one static schema context (`WpfSharedBamlSchemaContext`) across threads, and its known-type lookup enumerates a list that a first-time lookup on another thread grows. A `Sta` render was parsing at the same moment. `ci.yml` had passed the same commit twice on x64 and arm64, so this was a race, not a defect in a test. The throw landed outside any test's stack, so the whole host died and no release draft was created.

**Decision:** `Rendering/XamlParseGate` holds one lock that `Sta.Run`, `WindowRenderHost`'s `App.InitializeComponent` and `WindowRenderHost.Run` all take (#265). A lock rather than a warm-up, because a warm-up only covers the types it happens to touch. The tag was deleted and re-pushed on `6cfb0ea` once `ci.yml` was green on main; nothing had been built from the first one.

**Consequences:** Renders no longer overlap across xUnit collections; the suite still runs in about 61 s. No render starts a render on another thread, which is the one shape that would deadlock; both helpers' 60 s budgets would name it. Separately, the `dev-cert.cer` at the repo root (2026-08-12, thumbprint `4D745C22…`) does **not** match `dev-cert.pfx`; the pfx matches the `.cer` published with v1.35 (`8232F92D…`), and that published copy is what v1.36 attached. The Phase 4 line in `release-playbook.md` that calls the repo-root `.cer` "the public half" is wrong on this machine.

**Evidence:** release run 42163598808 (failed), 42165854005 (green); `93ccded`; `src/ROROROblox.Tests/Rendering/XamlParseGate.cs`.

### 2026-11-10 — A launch checks for a `roblox-player:` handler first, because `Process.Start` does not throw without one

**Context:** `RobloxLauncher` shell-executes a `roblox-player:` link and mapped only a `Win32Exception` to `RobloxNotInstalled`. Measured on Windows 11: with an unregistered scheme, `Process.Start` with `UseShellExecute` returns no process, throws nothing, and Windows opens `OpenWith.exe` ("You'll need a new app to open this link"). So the Roblox-needed modal was unreachable for the case it was written for. The launch reported Started and the row ended on "Launch never connected". The Microsoft Store edition of Roblox is the common way to get there: its package (read from `ROBLOXCORPORATION.ROBLOX` 2.699.877.0) declares the `roblox` protocol and never `roblox-player`. The 3-star Store review of 2026-11-07 quotes the Windows dialog.

**Decision:** `IRobloxLaunchHandlerProbe` runs before the FPS write and before the auth ticket, so nothing is spent on a launch that cannot start. It has two lookups: `HKEY_CLASSES_ROOT\roblox-player\shell\open\command`, and what the shell resolves through `AssocQueryString`, which also sees a handler registered by a packaged app (checked against `ms-windows-store`, `calculator` and `bingmaps`, none of which appear under HKCR). **It says "missing" only when every lookup ran and said no.** A lookup that throws, a probe that throws, an empty lookup list and an unwired probe all count as "present", because a wrong "missing" would stop a working install from launching. The modal gains one sentence, shown only when the Store edition's package folder is found, in all seven languages.

**Consequences:** A Store-edition user now gets RoRoRo's own modal with a Download Roblox button instead of a Windows dialog that offers the Store. A stale package folder left by an uninstall shows that sentence when it is not quite true; the remedy on the modal is the same either way. Not tested: whether the Store edition can multi-instance once something does launch it, and the fix itself on a PC with no handler (the probe's lookups were checked against real registered and unregistered schemes; the launcher and the modal are covered by tests). The six new translations have not been through the translation verifier, which the release checklist requires before a tag.

**Evidence:** `src/ROROROblox.Core/RobloxLaunchHandlerProbe.cs`; `RobloxLaunchHandlerPreflightTests`, `RobloxLauncherTests` (the "Launch pre-flight" region), `RobloxNeededStoreEditionLineTests`, `RobloxStoreEditionDetectionTests`; `docs/cycles/2026-11-10-growth-and-quality/board.md` item 1.

### 2026-11-10 — Adding an account that is already saved refreshes its sign-in and adds no second row

**Context:** `CompleteAddAsync` never compared the captured Roblox user id with the saved rows. Re-authenticate has refused a different account since v1.6; Add had no mirror of it. A one-account user who added their account a second time got two rows for one account. Launching the second signs the first one out, which reads as multi-instance not working, on the path where a new user is most likely to be.

**Decision:** When the captured user id matches a saved row, the fresh login replaces that row's cookie, clears its expired flag, and the banner reads "{name} is already saved, so its sign-in was refreshed. To run two at once, add a different Roblox account." Refresh rather than refuse, because the person did just sign in as that account and re-adding is what people try when a session has gone bad (#112). Only a known user id can match. A row saved before ids were recorded is never matched by name, because a wrong match would hand one account's session to another row, the corruption the Re-authenticate guard exists to prevent.

**Consequences:** A legacy row with no recorded id can still be duplicated until its id is backfilled (Re-authenticate does that, and its comment names other opportunistic sites that were not traced here), after which the guard covers it. `AddAccountAsync` is internal so the tests can await it, the same way `ReauthenticateAsync` is.

**Evidence:** `MainViewModelTests` (the "Add account: the same Roblox account twice" region); `src/ROROROblox.App/ViewModels/MainViewModel.cs`; board item 3.

### 2026-11-10 — RoRoRo asks for a Store rating once, and only at startup

**Context:** 6,501 Store installs and 20 ratings, two of them 1-star theft allegations. A 5-star reviewer wrote that those reviews made them wonder whether the app was a Trojan. About 360 people use RoRoRo every day and nothing in it had ever invited a rating. The owner approved a rating ask on 2026-11-10.

**Decision:** `Core.RatingAsk` holds the rule: a Microsoft Store install only, after a launch has attached on three separate local days, asked once, never again after either answer. State is `rating-ask.json` in the data folder (up to three dates and the answer); nothing is sent anywhere, and a sideload or direct download never writes the file. The ask is a fifth row in the main window's status strip, the same shape as the known-issues notice: one sentence, **Rate RoRoRo**, **Not now**. Rate opens `ms-windows-store://review/?ProductId=9NMJCS390KWB`. **The view model reads the rule only when the ask is handed over at startup.** A launch that makes the third day records it and shows nothing, so the row is never on screen in the middle of a launch. A separate file rather than a setting, because it is state and not a preference, which also keeps `IAppSettings` and its four test fakes out of it.

**Consequences:** Someone who leaves RoRoRo running for weeks sees the ask at their next start, not on the third day. "Rated" is recorded when the button is pressed; whether a rating was left cannot be known. A corrupt state file starts the count over, so the worst case is one repeated ask. The status strip's collapse condition lists its rows by hand; `EveryRowOfTheStatusStrip_IsNamedInTheConditionThatCollapsesIt` now holds the two lists together, because a row missing from that list is hidden exactly when it is the only one with text. Not built: a permanent Rate link on About.

**Evidence:** `src/ROROROblox.Core/RatingAsk.cs`; `RatingAskTests`, `RatingAskViewModelTests` (both mutation-checked); captures in `docs/cycles/2026-11-10-growth-and-quality/captures/`; board item 2.

### 2026-11-10 — The FPS cap list gains 75, 100 and 180, as presets and not as a typed value

**Context:** The 5-star Store review of 2026-10-31 asked for caps that fit a 75 Hz and a 180 Hz monitor; the dropdown offered neither. `FpsPresets.Values` is the canonical list and the dropdown's items are written by hand in `MainWindow.xaml`, with nothing holding the two together. `FpsPresets` documents a "Custom…" text entry that was never built.

**Decision:** 75, 100 and 180 join the presets. 100 was not asked for; it is the other common refresh rate the list skipped and costs one more item. A typed custom value is not built: it needs an input surface and a way to show a value that is not in the list, and three presets answer the request that was actually made. `FpsCapChoicesTests` now holds the dropdown to `FpsPresets.Values`, in order, and checks each item's label names its own number.

**Consequences:** The dropdown has thirteen caps. Every language writes "N FPS" verbatim, so the six catalogs carry the same three strings. Not checked: the new caps on a live client. They use the same settings-file write as 45, 90 and 165, which are also not values Roblox's own menu offers.

**Evidence:** `src/ROROROblox.Core/FpsPresets.cs`; `FpsCapChoicesTests`; board item 6.

### 2026-11-10 — v1.37.0.0 is submitted, and the product-name test is a separate submission

**Context:** The owner asked for the release the same day the four changes merged, and had approved testing a new English product name (`RoRoRo — Multi-Instance Launcher & Account Manager`) because Store search finds the listing for "rororo" and "roblox launcher" only.

**Decision:** v1.37.0.0 went to certification as submission `1152921505702372154`, with the listing text written through the console and the packages and reviewer letter added by the owner. The name change did not ride on it. A product name is picked on the Store listing page, and the measured rule in `store-listing-console/docs/release-loop.md` is one owner per section: a person editing that page on an API-written submission kills the API's record. The name test is its own hand-made listing submission after 1.37 publishes, English only, which also isolates its effect on search rank.

**Consequences:** The GitHub release is a draft until the Store accepts the build, so the release feed does not announce an update Store users cannot get; the owner can publish earlier. The four Store review replies owed since September were posted the same evening through Partner Center, because the review-response API answered HTTP 500; a Store reply cannot be edited once sent. The reply to issue #112 could not be posted from the session; the owner pasted it the same evening, adding what had worked on his own flagged account (persisting with Roblox's support chat bot).

**Evidence:** `docs/store/submission-packet-1.37.0.0.md` section 8; `release.yml` run 42933722163; tag `v1.37.0.0` on `c80f3cf`.

### 2026-11-10 — A start that follows a recorded crash says so, and only a recorded crash counts

**Context:** `last-exit.json` has recorded how the previous session ended since v1.35 (#246), and the next start only logged it. A crash was a window that vanished and then nothing. The Store reports 219 devices crashing in 30 days and has a stack for 12 of them. With no telemetry, a support bundle someone chooses to send is the only way a crash can reach the developer.

**Decision:** When the previous session's recorded reason is `crash`, the main window's status strip opens with one line asking for a support bundle, with **Open Diagnostics** and **Dismiss**. Diagnostics is where Save support bundle already lives, so nothing about saving was duplicated. **Only `crash` counts.** `unknown` means the session never got to say how it ended (End Task, a Store update, a power cut); treating that as a crash would put the notice in front of everyone after every Store update. The notice never prints the crash detail. A start that shows it does not also show the rating ask, in either hand-over order, and dismissing it does not bring the ask back that session; the ask is not answered, so a later start shows it.

**Consequences:** Native crashes and kills leave `unknown` and get no notice, which is most of what the Store counts as hangs. The notice is per session: it does not persist a dismissal, because the next clean exit replaces the record. The strip now has seven rows; the test that holds its rows to its collapse condition covers the new one.

**Evidence:** `CrashNoticeViewModelTests` (mutation-checked: `unknown` treated as a crash, the rating ask not suppressed, and the row missing from the collapse condition each fail a test); captures in `docs/cycles/2026-11-10-growth-and-quality/captures/`; board item 4.

### 2026-11-10 — The first-run row's clipped Remove is recorded as a ratchet, not fixed

**Context:** Captures made for the crash notice showed Remove cut off in French and German. Measured at the default 900 by 600 with one healthy account and no saved game: 54 DIP hidden in French, 49 in Russian, 48 in German, 19 in Portuguese, 4 in Spanish; English and Polish fit, English with nothing to spare. With a game saved, every language fits. The picker's empty-state hint stretches the picker, and the translated hints are longer.

**Decision:** Not fixed in this change. The fix is a layout ruling on a row whose layout the owner has ruled on before, and the three options trade different things (let the hint trim, shorten five translations, or cap the picker and trim the English hint too). The measurement is pinned as a ratchet in `LabelWrapMeasurementTests`: it fails if any hidden width grows and fails if one shrinks without the table moving. Recommendation on record: let the hint give way before Remove clips.

**Consequences:** A new user in five of the six translated languages still opens the app to a clipped button until the ruling is made. This is not claimed as the cause of the retention gap between markets: Polish fits and retains poorly. A second instrument came out of the same walk, `FormatCultureProbe`, which runs the suite under another regional format; seven display-text assertions fail under it and nothing functional does.

**Evidence:** `docs/investigations/2026-11-10-new-user-walk-other-languages.md`.

### 2026-11-10 — The picker gives way before Remove is cut, inside the measure pass

**Context:** The owner ruled on the first-run row the same evening it was measured: the hint gives way (option 1 of three). A new user's first row was cutting Remove off in five of six translations because the game picker stretched to fit its empty-state hint.

**Decision:** The row's actions are an `ActionsRunPanel`: a horizontal StackPanel in which one marked child, the picker's cell, gets only the width left once everything else in the row has what it needs, down to its own MinWidth and no further. The row's grid is a `RowGrid`, which remembers the width it was given and tells the run to measure again when that changes. **The rule runs inside the measure pass.** A first version set the hint's width from a SizeChanged handler; it worked in one window but needed a second layout pass, and in the render tests, where every earlier window is alive on one thread, that pass had not arrived when the test measured. It was replaced rather than worked around.

**Consequences:** Remove is whole in all seven languages at the default width, with or without a saved game, and the English hint still shows in full. A long game name in the picker now gives way the same way. At the 860 px minimum some languages still cut Remove because their buttons are wider than the row (French by 36 DIP); the hint no longer adds to that. Both classes subclass the WPF type they replace, so every test that finds the row by "a StackPanel in a Grid" still does. The translated hints trim to things like "Ajoutez via la…"; shortening them is now a copy improvement.

**Evidence:** `src/ROROROblox.App/Controls/RowActionsLayout.cs`; `ActionsRunPanelTests`; four tests in `LabelWrapMeasurementTests` (default width in seven languages, minimum width in seven, the English hint in full, narrowing a window that already fit), mutation-checked; `docs/investigations/2026-11-10-new-user-walk-other-languages.md`.

### 2026-11-10 — A failed launch says which thing went wrong, in the person's language

**Context:** Every failure of the auth-ticket request that was not an expired cookie or a limited session came back as one kind, `AuthTicketFailed`, and the row showed "Failed to obtain auth ticket:" followed by the raw exception message. A dropped connection read as a socket error, a timeout as "A task was canceled.", and Roblox rate-limiting as "endpoint returned 429." All of it was English, inside an interface translated into six other languages. Two more strings were written for a developer ("Process.Start failed", "pass an explicit target"), and one named a button that no longer exists ("Games (header button)").

**Decision:** Core names the failure; the App owns the sentence. `LaunchFailureKind` gains `NoConnection`, `TimedOut`, `RateLimited` and `RobloxUnavailable`. `RobloxLauncher.ClassifyTicketFailure` picks one from the exception's **type and status code, never its message**. To carry the code, the ticket exchange now throws `RobloxApiStatusException` (an `InvalidOperationException`, same message as before) for a non-success final status, and for a 429 or 5xx on the first request, which used to surface as "did not return X-CSRF-TOKEN". The four named kinds have a sentence with **no detail**; the raw text still travels in `Detail` and is logged beside the kind. Anything unrecognised stays `AuthTicketFailed` and **keeps** its detail on the row, because an unknown failure is the one a bug report needs the raw text for.

**Consequences:** Four new strings and four reworded ones, in seven languages (1,245 keys per culture). "Launch never connected" is now "Roblox didn't start", which is what the person saw. The no-game sentence points at the Library and no longer says "default game": since Home became the fallback, that guard only fires when a caller hands the launcher nothing to open. A token-less 403 on the first request is unchanged (still a plain `InvalidOperationException`; a test pins it). **Not seen against live Roblox:** no test or session forced a real 429 or outage, so the mapping rests on the status codes, and a rate limit Roblox expresses some other way (a 403, a 200 with an error body) will still land on the generic sentence.

**What would revisit it:** a support bundle showing a common `AuthTicketFailed` detail. That is a kind waiting for its own sentence.

**Evidence:** `PlainLaunchErrorTests` (20 cases) and two end-to-end tests in `RobloxLauncherTests`; mutation-checked (dropping the network case, either status throw, or putting the detail back on a named sentence fails six of them); `src/ROROROblox.Core/RobloxApiStatusException.cs`.

### 2026-11-10 — The empty-state hint is shortened to fit, per language, and a test holds it there

**Context:** After the picker learned to give way, a new user's row kept Remove whole, but the hint inside the empty picker trimmed in five of six translations ("Ajoutez via la…", "In der Bibliothe…"), losing the one word that says where to go. The room is set by each language's own buttons: 107 DIP in Spanish down to 80 in French.

**Decision:** Shorten the copy rather than touch the layout again. The verb goes and the place stays: German "In der Bibliothek", Spanish "En la Biblioteca", Portuguese "Na Biblioteca", Russian "В Библиотеке". French gets the word alone, "Bibliothèque", because nothing longer fits its 80 DIP. English and Polish already fit and are unchanged. `AtTheDefaultWidth_TheHintIsShownInFull_InEverySupportedLanguage` replaces the English-only test, so a longer hint in any language now fails the suite.

**Consequences:** The hint no longer says "add" outside English and Polish. The French hint is a bare noun, the weakest of the five; it matches the header button of the same name. An arrow ("→ Bibliothèque") would have fit and was not used: `LibraryViewModelTests` forbids an arrow in this hint from an earlier ruling. That test also pinned the Russian case form, which moved from "Библиотеку" to "Библиотеке". Below the default width a hint can still trim (German at 860); that is the giving-way rule working. Alternatives that were measured are in the investigation note, with widths, for whoever swaps a wording.

**Evidence:** `docs/investigations/2026-11-10-new-user-walk-other-languages.md` (the table); the re-rendered French capture in `docs/cycles/2026-11-10-growth-and-quality/captures/`.

### 2026-11-11 — v1.37.0.0 certified after 23 hours with an unchanged listing; the keyword set stays as it is

**Context:** Submission `1152921505702372154` sat in Certification for about 23 hours, the longest for this app. In the three weeks before, two other 626 Labs apps had failed 10.1.3 Search Terms on a keyword (a model name on 2026-10-21, a competitor's product title on 2026-11-09), and RoRoRo's set carries bare "roblox" (and "роблокс" in Russian), which is another publisher's product name.

**Decision:** Change nothing. The set was not pulled while certifying (nothing can be edited then) and is not pulled now that it passed.

**Consequences:** Measured against v1.36: the listing changed in one section, What's new; the manifest by its version number alone; the only new outbound target in the code is the Store's own review link for this product. So the wait is unexplained, and the API gives no reason for one. A long certification is not a failing one here: 19 hours on v1.36 and 23 on v1.37 both passed. The API also lagged Partner Center, still reading `Certification` after the owner had seen Certified; the public displaycatalog is the reliable signal that a version is live, and it needs no credentials.

**What would revisit it:** a certification report that names a keyword. The fix is then made in Partner Center on the failed submission (the API returns 409 on one), which keeps both packages, and the change is carried into `docs/store/listing-copy.md` and the six language sheets in the same session.

**Evidence:** `docs/store/submission-packet-1.37.0.0.md` section 8; the catalog read 1.36.0.0 at 18:34:59 CST and 1.37.0.0 at 18:39:59 on 2026-11-11; GitHub release Latest at 2026-11-12 01:01:15 UTC.

### 2026-11-14 — The shortened hints stay, over the translation verifier

**Context:** The v1.38 translation gate (12 changed keys, six languages, 72 pairs) flagged the empty-state hint in French, German, Russian, Portuguese and Spanish: the verb "Add" is gone ("Bibliothèque", "In der Bibliothek"). The flag is accurate. #279 cut the verb on purpose, because the full hints were trimmed mid-phrase on a new user's first row, and a render test now holds each hint to the width its own language's row leaves (French has 80 DIP).

**Decision:** Keep the short hints. The owner ruled on it the day the gate ran. The verifier's suggested fixes are the pre-#279 strings in other words.

**Consequences:** A hint that shows whole and names the place, in place of a fuller one that ends in an ellipsis. The same run's nine other findings were Rule 3 on Library and Diagnostics, overruled as before: the interface is localized and each word matches the app's own label. No string changed for v1.38.

**What would revisit it:** the row gaining room, or the full sentence moving to a tooltip.

**Evidence:** PR #282; `docs/store/submission-packet-1.38.0.0.md` section 7; `AtTheDefaultWidth_TheHintIsShownInFull_InEverySupportedLanguage`.

### 2026-11-14 — The name test holds through the weekend, and v1.38 ships across it

**Context:** The English product name changed on 2026-11-12 as a test. The first read, about 52 hours in, showed no gain and two drops ("roblox launcher" 7 to 17, "multi instance" 14 to 17), with the cause not established: the baseline kept positions and no top-20 lists, and installs had dipped two days before either change. The same day the owner asked for v1.38 to ship.

**Decision:** Wait for the second read on 2026-11-16 before any revert, and ship v1.38 now. The v1.38 submission is cloned from the published one, so it carries the tested name as published.

**Consequences:** One submission can be pending at a time, and a name is only ever picked by hand, so a revert cannot start until v1.38 leaves certification. If the second read says revert, the wait is whatever certification takes; v1.37 took 23 hours.

**What would revisit it:** a second read still at 17, which means revert to the previous reserved name in a listing-only submission; a rank that returns after that would show the title was the cause.

**Evidence:** `docs/cycles/2026-11-10-growth-and-quality/board.md` item 12; `docs/store/submission-packet-1.38.0.0.md` sections 2 and 8.

### 2026-11-16 — The vault keeps a backup, and four rules decide who may overwrite it

**Context:** `accounts.dat` was rewritten whole by temp file plus `File.Move`, with no flush to disk and no backup, and a zero-length file read as "no accounts" without complaint, so the next change made a torn write permanent. Since v1.36 the facts refresh rewrote it about every ten minutes per account. Found by the 2026-11-16 sweep (`docs/cycles/2026-11-16-quality-and-stability/board.md`, item 1). The torn file itself was never observed; the code path was.

**Decision:** Flush the temp file before the swap and keep the previous good file as `accounts.dat.bak`. Four rules. (1) The backup is only ever overwritten by a main file that was just read successfully, so a damaged file can never replace a good backup. (2) A main file that is missing, empty or unreadable falls back to the backup, is repaired from it at once, and logs one warning. (3) An I/O failure reading the main file still throws: a lock says nothing about the contents, and falling back then saving would overwrite a good vault with an older one. (4) Removing an account rewrites the backup, so the removed cookie is in neither file.

**Consequences:** A second file holds cookies, under the same DPAPI envelope; `docs/PRIVACY.md` and the README's stored-files table list it. After a re-login the old cookie stays in the backup for one write (the same account's older session). Deleting `accounts.dat` alone no longer resets anything, because the backup restores it; deleting the folder still does. If the scrub copy and the delete both fail after a removal, only a warning says so.

**What would revisit it:** a report of accounts coming back after a deliberate delete of the one file; or a need to drop the one-write window for an old cookie, which means scrubbing on `UpdateCookieAsync` too.

**Evidence:** `AccountStoreDurabilityTests` (13 tests; five fail with the fallback removed); commit `733be1b`.

### 2026-11-16 — An unchanged facts refresh does not rewrite the vault, at the cost of a stale label

**Context:** `SetFactsAsync` had a no-op check, but it compared whole `AccountFacts` records and the service stamps `FetchedAtUtc` on every successful refresh, so it never skipped.

**Decision:** Compare the four values (`Robux`, `Membership`, `FriendsOnline`, `LastError`) and write the stamp alone only when the stored one is six hours behind. Moving facts into their own file was rejected for this release: it changes the stored-files table and the listing's privacy paragraph.

**Consequences:** After a restart, "Updated N ago" on a row reads the persisted stamp, so it can say up to six hours when the data was fresher, until that account's first refresh lands. Accounts older than ten minutes are still refreshed one per minute, and never at startup: the timer starts after the user-id backfill and its first tick is 60 seconds later. Rotation between accounts is unchanged, because the service picks by its in-memory last-attempt map.

**What would revisit it:** a complaint that the label looks stale after a restart (persist the stamps on a clean exit), or a second reason to move facts out of the vault.

**Evidence:** `SetFacts_SameValuesNewerStampByMinutes_LeavesTheVaultByteIdentical`, `UnchangedFacts_StillRotateBetweenAccounts_OnTheTimer`; commit `0b6affb`.

### 2026-11-16 — Dispatcher shutdown is not an error, and one subscriber cannot take the rest down

**Context:** A Roblox client that exits while RoRoRo is exiting reaches `MainViewModel.OnProcessExited` from the `Process.Exited` pool thread. While `OnExit` holds the UI thread the marshalled call queues; dispatcher shutdown aborts it and `Dispatcher.Invoke` throws `TaskCanceledException` on the pool thread. Nothing caught it, the process died, and the crash record overwrote a clean exit, which v1.38's notice would then report. Two audits reached this independently; a test now reproduces the throw on a real dispatcher.

**Decision:** `WpfUiDispatcher.Invoke` drops a call once shutdown has started and swallows the abort. The abort is told from the action's own cancellation by the dispatcher's state, not the exception type: WPF reports both to a cross-thread caller as `TaskCanceledException`. The process tracker raises its three events one subscriber at a time, catching and logging each.

**Consequences:** The guard lives in `WpfUiDispatcher` only. About a dozen direct `Dispatcher.Invoke` call sites elsewhere (`TrayService`, `App.xaml.cs`, `SingleInstanceGuard`, `ThemeService`, `MainAvatarTrayPainter`) are unguarded and untraced; the tracker's catch now contains the ones it reaches. Quit closes no client, whatever the comment in `App.RequestShutdown` says: `ExpectCloseForAll` only marks closes as expected. So the race needs a client to exit during teardown, and a Windows logoff or shutdown with clients open is the likely trigger.

**What would revisit it:** a `crash` record carrying `TaskCanceledException` from another path, which would mean one of the direct call sites.

**Evidence:** `WpfUiDispatcherTests` (the two shutdown tests fail with the guard removed); commits `d1aaf5d`, `756871b`.

### 2026-11-16 — A relaunched account's older client exits as Superseded

**Context:** An account that is already running can be launched again. The new attach overwrote the account's slot; when the older client exited, the tracker removed the slot by account id and the row cleared `IsRunning` with no pid check, so a live client read as not running.

**Decision:** The tracker removes a slot only when it holds the exiting process, and `RobloxProcessEventArgs.Superseded` marks the older client's exit. Subscribers keyed by account ignore a superseded exit (the row, the activity monitor, the plugin event bus, the orphan sweeper); subscribers keyed by pid handle it as before (the window decorator, the memory watchdog). No plugin-facing message changed shape: a superseded exit is simply not reported.

**Consequences:** The older client stays watched until it exits, and its pid claim is released then. Left as they were and not traced: plugins hear `AccountLaunched` twice for a relaunch with no exit between, and a relaunch may leave the first launch's history row without an end stamp.

**What would revisit it:** a plugin that mis-handles the second `AccountLaunched`, or a History row found without an end after a relaunch.

**Evidence:** `OlderClientExiting_AfterARelaunch_LeavesTheNewClientTracked_AndIsMarkedSuperseded`, `ASupersededExit_LeavesTheLiveClientRunning_AndNothingClosesOrAlerts`; commit `52f5dc7`.

### 2026-11-16 — An expired session clears presence; the dropped alt is still silent

**Context:** A 401 on the presence poll set `SessionExpired` and nothing else. Expired accounts leave the poll, so a row that was in a game stayed frozen there, and when the client exited the in-game branch of `OnProcessExited` waited for a confirming poll that never came.

**Decision:** `ApplySessionExpired` clears presence the way `ApplySessionLimited` already did. Nothing is stamped while the client still runs; the process exit stamps the close and ends the History row once.

**Consequences:** The row and History are now true. The user is still not told when an expired alt drops: the dropped-out alert is raised only from the presence path, and auto-rejoin holds on an expired row because its cookie cannot relaunch. Closing that needs a new alert and was left out of this release.

**What would revisit it:** the first report of an alt that expired and dropped unnoticed.

**Evidence:** `AnInGameAccountWhoseSessionExpires_StopsReadingInGame_ButIsNotClosedWhileTheClientRuns_AndTheExitEndsItOnce`; commit `8db3448`.

### 2026-11-16 — An outside close is the one that arrives through the message queue

**Context:** `MainWindow.OnClosing` cancelled every close and hid to the tray. `taskkill` without `/F`, and by every sign Task Manager's End task, post `WM_CLOSE`: the window hid, the process stayed, and Windows could then kill it and file a hang. The one hang bucket Microsoft names for RoRoRo is `APPLICATION_HANG_ENDTASK_HungThreadIsIdle`.

**Decision:** Identify the outside close positively. A tool in another process posts `WM_CLOSE`, so it comes off the queue; every in-app close ends in a `WM_CLOSE` that is sent (`Window.Close()`, which the WPF-UI title bar's X calls, and `SC_CLOSE` from Alt+F4, the taskbar and the system menu). `ExternalCloseWatcher` notes a queued `WM_CLOSE` for the window through `ComponentDispatcher.ThreadFilterMessage`, and only then does `OnClosing` ask the app to quit, through the tray's own Quit path. The first plan marked user closes by watching for `SC_CLOSE` and was dropped before it was built: any in-app close it missed would have made the X quit the app.

**Consequences:** Anything unclassified hides, so the failure direction is a hidden window. A `WM_CLOSE` posted during a native modal loop (a menu, a move or size drag) is not seen and hides. Measured with a throwaway probe window: `taskkill` without `/F` posts `WM_CLOSE` to a visible and to a hidden window. End task was not measured directly; WinForms reports the same bare message as `CloseReason.TaskManagerClosing`.

**What would revisit it:** End task still leaving the process behind on a real build, which would mean it sends something else; or a shell surface found to post `WM_CLOSE` for a user's own close.

**Evidence:** `ExternalCloseWatcherTests` (19 tests, including a real `ui:TitleBar` and a `ShowDialog` case); commit `d9a8a56`.

### 2026-11-16 — The memory warning needs a Roblox client

**Context:** The watchdog's free-memory axis (F-082) did not check that any client existed. In 30 days of one PC's logs it crossed 547 times, 219 of them with zero clients, and each crossing set the tray's warning badge on an idle app. The default reserve is 8% of RAM, clamped to 1 to 4 GB.

**Decision:** The axis crosses, latches and warns only while the watchdog counts at least one client, and the snapshot's `BelowReserve` carries that gated value, so the crossing, `MemoryPressureEvaluator.IsClear` and the footer marker read one field. With zero clients the latch is released. The footprint learner still receives the raw reading.

**Consequences:** A client launched into an already low-memory machine crosses on its first sample, which is intended. "Client" keeps the watchdog's meaning: every record it tracks, adopted orphans included, an orphan not yet adopted excluded. A crossing with no target account can still fire when every tracked client's memory is unreadable that tick; those clients are running, so the badge is right. Zero-client crossings never reached Discord, a phone or plugins, so nothing changes there.

**What would revisit it:** a user who wants the machine-wide warning with nothing running, which would be a setting, not a default.

**Evidence:** `MemoryWatchdogHeadroomClientGateTests` (two fail with the gate removed); `docs/cycles/2026-11-16-quality-and-stability/board.md`, item 7; commit `d4f0e27`.

### 2026-11-16 — A dev build can keep its data somewhere else

**Context:** Twenty-three sites resolved `%LOCALAPPDATA%\ROROROblox` on their own, so a dev build could only run against the real `accounts.dat`. v1.39 reached the owner's smoke test with no live run behind it for that reason, and the exit fix after it waited on the same gap.

**Decision:** One helper, `AppDataRoot`, decides the folder, and a fence keeps a twenty-fourth site from appearing (the ten sites that resolve Roblox's own folders are allow-listed by file and count). `RORORO_DATA_DIR` moves the folder on a dev build only: `Decide(isPackaged, isVelopackInstalled, rawValue)` is pure, a packaged or Velopack build ignores the variable, and so does any value that is not a fully qualified absolute path, because a relative one depends on the working directory. `Program.Main` configures it straight after Velopack's hooks and before `UiCulture.ApplyFromSettings`, the first reader of `settings.json`; a second configuration with a different outcome throws. Under the override the run says so (a Warning after the starting line, ` [test data]` on both titles) and neither writes nor removes the machine-wide registrations: the `roblox-rororo` scheme, the Discord scheme, the run-on-login value. An environment variable was chosen over a command-line switch (Velopack and join-link activation already own the arguments) and over a setting (it would live in the folder it moves).

**Consequences:** Shipped builds are unchanged, so `docs/PRIVACY.md`, the listing and the reviewer letter do not move. The override is not a second profile: the single-instance guard, the plugin pipe and the singleton name are machine-wide, so one RoRoRo runs at a time, and an account launched from a test profile still writes the real Roblox client's settings. Under it Discord presence connects without a Join button, and the run-on-login toggle keeps an in-memory state that never reads the real value. The title tag is assigned only inside the override check: both titles are live localization bindings, and the first build assigned them on every start, which would have frozen the title's language in every shipped build with a green suite.

**What would revisit it:** a user-facing portable-data mode, which would need the privacy documents to move with it; or a need to run two builds side by side, which means renaming the pipe and the single-instance guard under the override.

**Evidence:** `AppDataRootFenceTests`, `AppDataRootPathPinTests`, `AppDataRootDecisionTests`, `AppDataRootOverrideTests`, `AppDataRootProcessWideTests`, `ProgramDataRootCallOrderTests`, `DataRootMarkerTests`, `DataRootRegistrationGuardTests`; three live runs recorded in `docs/cart-runs/2026-11-16-data-folder-override/report.md` (0 differences across the real folder's 1,679 files and the registry values, from two exe paths); commits `b82c936`, `6550166`, `09673ab`.

### 2026-11-17 — A launch that fails before the client starts stays on the row

**Context:** `LaunchAccountAsync` was try/finally with no catch. The follow chip and the pasted-link modal reach it from `async void` handlers, and `DispatcherUnhandledException` is left unhandled on purpose, so an exception there ended the app. The board had this as plausible (row 8). A test with a store that throws on the cookie read showed the exception escaping both paths.

**Decision:** One catch where the paths converge, not a try in each handler. The failure is logged and the row carries the failed-launch sentence with the exception's **type**, never its message: a store error's message names a path under the user's profile, a row is on screen for anyone watching a stream, and v1.38 already set the rule that a row names a failure by kind. A failed last-launched stamp after the client has started is logged and is not a failed launch.

**Consequences:** The Launch button is fixed too: `RelayCommand` used to swallow the same exception with no log and leave the row on "Launching...". Every caller (recycle, squad, plugins, auto-rejoin) now gets pid 0 instead of an exception. The sentence says it could not sign the account in, which is loose for a disk error.

**What would revisit it:** a second kind of pre-launch failure common enough to deserve its own sentence in seven languages.

**Evidence:** `MainViewModelLaunchFailureContainmentTests` (three fail on the old code); commit `a43ca8a`.

### 2026-11-17 — A store file with the wrong shape is a corrupt file, and the vault is the exception

**Context:** `System.Text.Json` accepts `{"version":1}` and leaves a null list. Favorites, private servers, session history, session stats, the plugin consent store and the plugin catalog then threw on load, and `MainWindow.OnLoaded` awaited the load with no try: a crash on every start until the file was found and deleted (board row 9). Measured on the old code, 39 of 131 table rows failed.

**Decision:** A non-vault store checks its parsed blob (`StoreShape`) and treats a wrong shape as it treats an unparseable file. A file with a usable container keeps its good rows and drops the bad ones, warning once with the count; a file with no container reads as empty. The vault follows a different rule. A decrypted `accounts.dat` that is null, has no list or has a null row is Damaged: it goes to the backup and then to the corrupt path, never to an empty list. The literal `null` used to read as a good empty vault, which the next save would have written over the backup. A row with a missing name, avatar or cookie is repaired to empty strings instead of rejected: rejecting it would put every account in a vault that opens today behind the corrupt dialog, or roll the vault back one save where a backup exists, to guard against one bad row. The window's load is one call that cannot throw.

**Consequences:** A dropped plugin-consent row means that plugin asks again, the safe direction; a repeated consent id drops both rows. A repaired account row reads as signed out. An unplanned account-store failure leaves the list empty for the session with the vault untouched, and the window says so (`Shell_Msg_AccountsNotRead`); the first-run tour does not open over it. A row of the wrong JSON type still makes its file unparseable.

**What would revisit it:** a report of a vault that opened before this and shows the corrupt dialog after it.

**Evidence:** `StoreWrongShapeTests`, `StoreSalvageTests`, `AccountStoreWrongShapeTests`, `MainViewModelStartupLoadTests`, `AccountsLoadFailedNoticeTests`; commits `295082f`, `76205d7`.

### 2026-11-17 — Start fresh looks before it resets

**Context:** The corrupt dialog's Start fresh renamed `accounts.dat` aside and swallowed a failed rename, on the assumption that the next add would overwrite the file. v1.39 made every vault write read first, so with the damaged file still in place the next add threw again and the dialog returned on every start. Measured: with the file held open, list and add threw until the app was restarted with the file free. Also measured: a read that fails on I/O throws the corrupt exception without trying the backup, so the dialog can appear over a healthy vault that a scanner or a sync tool is holding for a moment.

**Decision:** `AccountStore.StartFreshAsync` first runs the store's ordinary load, backup rule included. If that succeeds, nothing is set aside and the window shows the accounts. Only a store that still cannot be read is reset: the backup, then the main file, are renamed to `<name>.corrupt-<time>` beside the vault, never deleted, the backup put back if the main file refuses, and every failure reported. The dialog stays open and names the file it could not move.

**Consequences:** Two set-aside names can now exist in the data folder, `accounts.dat.corrupt-<time>` (the old dialog already made it) and `accounts.dat.bak.corrupt-<time>`; both hold encrypted session cookies and are in `docs/PRIVACY.md`. A lock on the vault at startup still shows the corrupt dialog, whose text blames a Windows restore; it is no longer dangerous, and the wording is still wrong for that case.

**What would revisit it:** making an I/O failure at load a retry instead of the corrupt dialog, which needs new wording in seven languages.

**Evidence:** `AccountStoreStartFreshTests` (real DPAPI, real files, a file held open); `MainViewModelStartupLoadTests.AfterStartFresh_*`; commit `76205d7`.

### 2026-11-17 — An expired account's drop is raised from the process exit

**Context:** The dropped-out alert was raised only where presence and the process agree an account is gone. An account whose session expired (401) or was rate-limited (403) is out of the presence poll, so when its client later exited the close was stamped and nobody was told. This is the half of the 2026-11-16 expiry entry that did not ship in v1.39.

**Decision:** For those accounts the process exit raises `AccountDroppedOut` itself, at once, through the same routing, cadence, text and user-asked-for-it suppression. No respawn deferral: the bootstrapper's kill-and-respawn follows a launch within seconds, launching needs a live cookie, the tracker never re-attaches a respawned pid so there is nothing to wait on, and a relaunch is already filtered as Superseded. The game name is remembered at the moment presence is lost, for the alert only; the row still clears. A Windows shutdown or logoff marks every close as expected (`App.OnSessionEnding` calls `ExpectCloseForAll`), because that stamp lapses after a minute where a shutting-down flag would stay set through a cancelled shutdown.

**Consequences:** No new setting and no new string. An account whose cookie dies within seconds of launch, with a respawn in that window, could alert once. After a cancelled Windows shutdown a real drop inside that minute is silent and any auto-rejoin owed at that moment is dropped.

**What would revisit it:** a false dropped-out alert reported right after launching an account whose cookie was already failing.

**Evidence:** `ExpiredAccountDropOutAlertTests` (four fail with the raise removed); commit `f72ba48`.

### 2026-11-17 — An outside close is a matter for the thread, not the window

**Context:** The 2026-11-16 entry watched the main window for a posted `WM_CLOSE`. At startup that was not enough: a `taskkill` during the leftover-clients dialog read as "continue", and with the first-run tour up one `taskkill` did nothing. A probe measured why: `taskkill` posts to ONE window, an unowned top-level one, never an owned one, a visible one if there is any. Two live runs then showed which one is not the app's to choose. With the tour up the main window was not yet on screen, because the first-run load completes without yielding and the tour opened inside the Loaded event. With the main window shown first, the request went to a toast popup ahead of it in z-order, which closed.

**Decision:** The rule moves from the window to the thread. `ThreadCloseWatcher` hooks `ComponentDispatcher.ThreadFilterMessage` for the UI thread, and any `WM_CLOSE` that comes off the queue is an outside close. Before the main window's quit path is wired it closes the open startup dialog, and a check after each `ShowDialog` and before the main window is built abandons startup; calling `Shutdown` from the callback would let `OnStartup` run on into an application that is shutting down. Afterwards it is the tray's quit path. The first-run tour opens after the main window is on screen.

**Consequences:** The same inference as before (the app's own closes are sent, and `SC_CLOSE` from the taskbar or Alt+F4 turns into a sent `WM_CLOSE` and still hides to the tray), applied to more windows. A tool that posts `WM_CLOSE` to one of RoRoRo's dialogs (AutoHotkey `WinClose`, for one) now quits the app, as it already did for the main window. A close posted during a native modal loop is still not seen, nor one aimed at a window on another thread. A new user sees the main window first, with the tour over it.

**What would revisit it:** a report of RoRoRo quitting when a helper tool closes one of its dialogs; or End task found to send something other than a posted `WM_CLOSE`, which is still unmeasured.

**Evidence:** `ThreadCloseWatcherTests`, `StartupDialogExternalCloseTests`; live, 2026-11-17: one `taskkill` with the tour up had no effect on two earlier builds and exits in 0.39 s and 0.33 s on this one, while the tour's own close carries on to the main window (`docs/cart-runs/2026-11-17-stability-part-two/report.md`); commit `fc0c86e`.

### 2026-11-17 — Dates on screen take the UI culture explicitly

**Context:** `UiCulture.ApplyFromSettings` sets `CurrentUICulture` and the translation source, never `CurrentCulture`. A date formatted with a bare pattern therefore used the Windows regional culture: a French UI on an English-region PC showed "Nov 3". The About page's shortcut list carried English literals and read English in all six translated languages.

**Decision:** `Localization/DisplayDate` formats with the UI culture and is the one way a date or time reaches the screen. The month-day form comes from each culture's `MonthDayPattern` with the month shortened, so order and connecting words follow the language ("3. Nov", "3 de nov") and English output is unchanged. `CurrentCulture` is not set globally: that would also change parsing and anything written to a file. Each shortcut description is a string key resolved when read, and the About page rebinds on a language switch; key names are not translated.

**Consequences:** History's times follow the language's short time, so the six translated languages show 24-hour times. The Diagnostics clock (numeric, 24-hour) and dates in logs and file names are unchanged.

**What would revisit it:** a number format found with the same fault; `N0` and `F1` formats were out of scope.

**Evidence:** `DisplayDateTests`; commit `34d1986`.

### 2026-11-17 — An update button, and the Store is asked directly

**Context:** The in-app update check runs only on the direct-download build: on a packaged build Velopack reports not-installed and the check returns, so a Store user had no in-app sign that an update exists, and the direct-download build downloads and stages silently. A running app holds a Store update back. The owner's own Store install was still 1.38.0.0 a day after 1.39.0.0 published.

**Decision:** A button in the main window's header, at the left of the button group, shown only while an update is waiting. The owner chose three things: a Store install asks the Store API (`StoreContext.GetAppAndOptionalStorePackageUpdatesAsync`) rather than reading a version from the signed feed that would have to be bumped by hand after every Store publish; the header rather than a banner strip or the status bar; and the same release as the stability fixes, because only versions that contain the button can ever show it. Under those: the Store button opens RoRoRo's page in the Microsoft Store and does not install in place, since the URI launch can be tested now and an in-place install cannot; the direct-download build shows the same button once an update is staged, labelled "Quit to update", and the click takes the tray's quit path; the Store is asked after startup and every six hours, because the case that prompted this is an app left running for days.

**Consequences:** One new network call, made by Windows on a Store install, listed in `docs/PRIVACY.md` and owed to the reviewer letter. The Store call cannot be exercised before release: it needs a Store-installed build, and the sideload package cannot be installed beside the Store one. If it fails there is no button, and a failed re-check keeps what was last seen. The direct-download tooltip says to quit and open RoRoRo again and does not say when the update installs: whether Velopack applies a staged update at exit or at the next start is still unmeasured. A direct-download build left running learns of an update only at its next start; re-running the staging call mid-session was left alone for the same reason. The corrupt-vault dialog's Quit now takes `RequestShutdown` too, since the view model has one quit seam.

**What would revisit it:** the first Store release after this one, which is the live test: if the button does not appear for an update that is waiting, the probe is wrong. Once it is proven, installing in place through `RequestDownloadAndInstallStorePackageUpdatesAsync` is the natural next step.

**Evidence:** `UpdateAvailabilityTests`, `StoreContextUpdateProbeTests`, `UpdateButtonViewModelTests`, `UpdateButtonRenderTests` (the header still clears the centre column in seven languages; worst case Spanish, 402 DIP against a 340 maximum); captures in `docs/cart-runs/2026-11-17-update-button/captures/`.

### 2026-11-18 — v1.40.0.0 shipped on both channels; the Store went first and the tag waited

**Context:** v1.40.0.0 (the update button and the second stability pass, PRs #295 and #296) was committed to the Store from the console at 14:43:42 CST on 2026-11-17. As since v1.31, the tag and the GitHub release were held until the Store accepted it, so the direct download never runs ahead of a build certification might reject.

**Decision:** The owner reported the Store publish at 17:03 CST on 2026-11-18 and gave the word ("Push and publish"). Tag `v1.40.0.0` went onto `28c8f9a` at 17:19:49, `release.yml` drafted the release, the sideload MSIX and the saved `dev-cert.cer` (thumbprint `8232F92D…`) were attached, and the release was published as Latest at 17:27:40.

**Consequences:** The update button's Store check is now on Store installs without ever having run on one. Commit to live took between 26 h 22 min and 26 h 26 min: with 19, 23 and about 25 hours on v1.36 to v1.38, v1.39's 36 minutes is the exception, and a release should budget a day for certification. The watcher that would have timed certification died with its session, so the moment it passed is not on record.

**What would revisit it:** the next Store release. A machine still on 1.40 should show **Update available** once that release is live; if it does not, the probe is wrong and the fix ships in the release after.

**Evidence:** `docs/store/submission-packet-1.40.0.0.md` section 8; `release.yml` run 44419788454; the public catalog read 1.39.0.0 at 17:05:43 and 1.40.0.0 at 17:09:44 CST.

### 2026-11-26 — v1.41 scope: Roblox at a glance; the first third-party host called by default

**Context:** The owner asked whether any Roblox feeds could be shown to users. Probing on 2026-11-26 found three worth showing and one that could not be used. The client-version check has been in the app since v1.7 (`RobloxUpdateProbe`) but runs only inside a batch launch. `games.roblox.com/v1/games` is already called on add and returns players-now and last-updated, of which the app keeps only the name. `status.roblox.com` has no feed, but Status.io's public status API answers for Roblox's page id. Game events answer without a login only on a path that is not in Roblox's reference; the documented v3 path returned 403 without a key.

**Decision:** Scope a v1.41 cycle (`docs/cycles/2026-11-26-roblox-feeds/scope.md`) with three goals: the Roblox update notice shown before a launch, Roblox's status shown only when it is not operational, and players-now plus last-updated on saved games. The owner ruled four calls the same day: woven into the header and the Library with no feed page; game events stay cut under the documented-public-endpoints rule; `api.status.io` is accepted; the new reads are on by default.

**Consequences:** `api.status.io` becomes the first host outside Roblox, GitHub and Microsoft that RoRoRo calls without the person opting in. It carries no cookie and no account data, and it needs its own row in `docs/PRIVACY.md` and its own line in the reviewer letter in the release that ships it. The privacy page's client-version wording ("before a batch launch") stops being true once the check runs at idle and is corrected in the same PR. Nothing is built yet.

**What would revisit it:** Roblox documenting a public read for game events; Status.io changing or closing the public status API for Roblox's page; a user objection to a third-party call on by default.

**Evidence:** probes on 2026-11-26 (`clientsettingscdn` returned `0.748.0.7481526`; `api.status.io/1.0/status/59db90dbcdeb2f04dadcf16d` returned 200 Operational; the v3 events path returned 403); `src/ROROROblox.Core/Diagnostics/RobloxUpdateProbe.cs`; `src/ROROROblox.Core/RobloxApi.cs` (`GamesListItem`).

### 2026-11-26 — The update check answers "pending" on a current client; v1.41 fixes it first and leaves the drift banner alone

**Context:** The v1.41 scope's first goal reuses `RobloxUpdateProbe` to show a Roblox update notice before a launch. Writing the requirements, the shipped Release assembly was run against this machine. The installed client reports its version as `0, 748, 0, 7481526` on both the handler read and the newest-install read; Roblox's client-version endpoint answers `0.748.0.7481526`. The probe compares them as text, so `IsUpdatePendingAsync` returned True with the client fully current, the installer not running and no churn. The probe's tests feed the comma form to both sides (`RobloxUpdateProbeTests.cs`, the F-104 cases of 2026-08-12) and pass. `Core/KnownIssues/RobloxVersion.TryParseInstalled` already reads the comma form; neither the probe nor the compat check uses it.

**Decision:** The v1.41 requirements (`docs/cycles/2026-11-26-roblox-feeds/prd.md`) make a truthful version comparison their first epic and gate the update notice on it, with a test fed the two strings from the field that fails on today's code. The drift banner's version read is deliberately not changed by that work: it stays as it is until the owner rules on repair, retire or leave.

**Consequences:** On a machine that reports the comma form, every batch of two or more accounts with no strap has been taking the hold path on a current client: "Roblox is updating" on screen and the rest held until the first client attaches. After the fix a batch on a current client launches at normal speed, which is the one behaviour change the six-alt user gets from this cycle. The drift banner cannot fire today (`Version.TryParse` rejects the comma form, on record since 2026-09-23) and the live feed's ceiling is still `0.729.24.7290838`; sharing one parser with it would show "We've tested up to 0.729.24" to every user on every start and, under the scope's notice order, bury the new update notice.

**What would revisit it:** a search of the clan machines' logs for "Pre-warm: holding the batch" (this machine's thirty logs hold no batch launch, so the false hold is read from the code and the probe run, not seen); Roblox changing either spelling; the owner's ruling on the drift banner; a decision to ship the comparison fix ahead of v1.41.

**Evidence:** probe run of 2026-11-26 against `src/ROROROblox.Core/bin/Release/net10.0-windows/ROROROblox.Core.dll` (installed `[0, 748, 0, 7481526]`, endpoint `[0.748.0.7481526]`, pending True); `src/ROROROblox.Core/Diagnostics/RobloxUpdateProbe.cs` (`DiffersFromLatest`); `src/ROROROblox.Core/RobloxCompatChecker.cs` (`CheckAsync`); `roblox-compat.json` from the v1.40.0.0 release; all eighteen client installs on this machine, back to 0.728 from 2026-07-07, report the comma form.

### 2026-11-26 — v1.41 spec: status rows by id pair with no text kept, one coordinator, one resolver, real fixtures from another page

**Context:** Writing the v1.41 technical spec (`docs/cycles/2026-11-26-roblox-feeds/spec.md`), the open questions the requirements left for it were probed live. Roblox's status page reuses one row under several groups, and a real archived answer from another Status.io page shows the same row id at 400 under one group and 300 under another in one read. An archived answer also has two open incidents with every row at 100. No recorded incident answer for Roblox's own page exists: the Wayback Machine holds two captures, both Operational. The Games endpoint answers 50 universe ids and refuses 51. Roblox's per-version release notes were posted one to three days after the first client build for builds 741 to 748. `IRobloxApi` has 15 private fakes in 13 test files. `IAppSettings` raises no change event and there is no settings export. `MainViewModel.PeriodicTick` cannot be fired from a test. An independent review of the draft then found that an account panel is open at startup (so the pulse needed its own startup gate), that a saved private server may never have had its universe resolved, and that moving the drift banner into the line would rewrite three pinned tests for a banner that cannot fire.

**Decision:**
- A watched status row is a (group id, row id) pair matched by id. The status client's DTOs have no text property, the incident and maintenance arrays are never parsed, and a reflection test pins both. The service picks one of the app's sentences and never supplies one.
- The status fixtures are real, unmodified incident answers from other Status.io pages, recorded from the Wayback Machine, with the evaluator taking its watch table as a parameter. Roblox's live Operational answer proves the id mapping. `scripts/capture-roblox-status.ps1` records the first real Roblox incident when one happens.
- Status.io's terms were read. Nothing forbids reading a public status answer and no rate limit is stated, so the status goal proceeds: one read per ten minutes per install, only while the main window is visible, 60 minutes after a 403 or 429.
- The game pulse gets its own typed client (`IGamePulseApi`, at most 50 ids per request) and an in-memory singleton service driven by on-screen interest sets. Nothing is written to disk. A private server and a Recent entry get their universe id from the icon cache's existing map.
- One coordinator (`RobloxFeeds`) with its own `TimeProvider` timer and a pure schedule function decides every idle read. The batch gate keeps its own probe call and reports what it saw. No launch path awaits a feed, and a source fence pins that.
- One pure resolver decides which Roblox-side sentence is drawn. The drift banner stays in its own row, untouched, with its version read fenced, until the owner rules; only a "repair" ruling moves it into the line. The known-issues notice is no longer suppressed under a contested name; it is counted in the "more" list.
- After a client attaches, the update notice clears from a local re-read of the installed version against the endpoint answer already held. No request is made, so it works while the window is hidden.
- The pulse service asks nothing until thirty seconds after the window is first visible, and nothing at all if that gate was never set.
- "What changed" opens Roblox's release-notes index, never a per-version page.
- The off switch persists in `settings.json` and takes effect because the Settings page pushes the value to the coordinator and the pulse service. The requirement that it export with the settings is void: no such export exists.

**Consequences:** If Roblox rebuilds its status page the ids stop matching and the line goes silent, with one Warning in the log, until a release updates them. Until the drift ruling, "one Roblox line" holds because the drift banner cannot fire, not because the layout forbids two. A private server or Recent entry whose place no saved game shares costs one request through the existing icon lane the first time it is on screen. The process gains one 30-second timer. The first real Roblox incident answer is still unseen. A reader of the update notice gets the release-notes index and one more click.

**What would revisit it:** a real Roblox incident capture that the parser reads wrongly; a 403 or 429 pattern from the status host, or a change to its terms; two releases in a row where the per-version notes page is live before the endpoint reports the version; the owner's ruling on the drift banner (retire deletes one resolver input, repair edits the checker and deletes the fence); a user report of the update notice blinking on a flaky connection.

**Evidence:** `docs/cycles/2026-11-26-roblox-feeds/probes/README.md` and the four recorded answers beside it; `kb.status.io/developers/public-status-api/`, `kb.status.io/developers/status-codes/`, `status.io/tos` (effective 2016-03-10), read 2026-11-26; `games.roblox.com/v1/games?universeIds=` with 50 and 51 ids; `setup.rbxcdn.com/DeployHistory.txt` against the DevForum release-notes feed; `src/ROROROblox.App/Updates/UpdateAvailability.cs` (the timer pattern); `src/ROROROblox.Tests/IdleSettingsTests.cs:107`.

### 2026-11-26 — Owner rulings on the v1.41 spec: the drift banner is left alone, the false-hold fix rides with v1.41, no note to Status.io

**Context:** The v1.41 spec was handed over with five calls. The owner answered three the same day: "1 leave, 2 ride with it, 5 skip."

**Decision:**
- The version-drift banner is left exactly as it is. It cannot fire (`Version.TryParse` rejects the installed client's comma form), the compat feed's ceiling is still `0.729.24.7290838`, and nothing in v1.41 touches the banner, its row, its string or `RobloxCompatChecker`. The source fence that stops a repair by side effect stays.
- The update-check comparison fix ships in v1.41, not ahead of it. It stays its own commit.
- No courtesy note is sent to Status.io about reading Roblox's public status answer.

**Consequences:** Clan machines that report the comma form keep seeing "Roblox is updating" on a current client, and keep holding batches behind the first account, until v1.41 is out. The drift banner stays a dead surface with a stale feed behind it; "one Roblox line" holds because that banner cannot fire, not because the layout forbids two.

**What would revisit it:** the Neb log search showing the false hold on every clan batch (a reason to ship the fix sooner); a Roblox change that makes multi-instance break across versions, which is the case the drift banner was built to warn about; a 403 or 429 pattern from the status host.

**Evidence:** the owner's reply of 2026-11-26; `docs/cycles/2026-11-26-roblox-feeds/spec.md` §7.8 and §22.

### 2026-11-26 — v1.41 build order: mocks first, wired before drawn, and the tag waits for a real Roblox update

**Context:** The v1.41 spec was turned into a build plan (`docs/cycles/2026-11-26-roblox-feeds/checklist.md`): sixteen items, two halts. Sequencing it against the tree changed the spec's own order in three places and dropped one of its baselines.

**Decision:**
- The mock options are rendered as item 2, at the start of the build. They need nothing from the code, and the owner's pick blocks only the XAML (items 11 and 12). A pick not made at the first halt holds those two items and nothing else; the build does not draw to the defaults.
- Everything is wired before anything is drawn. The coordinator, the batch gate's hand-off and the off switch land ahead of the first halt with no pixel changed, so the timing rules and the truthful update check are read from a real log before any XAML exists.
- The off switch lands with its Settings control in one commit, before the line and the pulse are drawn, so `SettingsReachabilityTests` never gains an exemption.
- Strings land with the item that adds them, through one cumulative `scripts/add-v141-translations.py`. The translation item is the verifier run and the wrap measurement. `SetSuppressed` is deleted in the same commit as the line's XAML, not with the resolver.
- The spec's baseline "the request log of a session left in the tray" is dropped. The app's log overrides the `System` category to Warning (`Logging/AppLogging.cs:46`), which drops `HttpClient`'s request lines, so no list of v1.40's calls can be read. The rule is carried by each new lane's own Debug line per read and the fake-clock tests.
- The v1.41 tag waits for one real Roblox client update after the line is built. Three live runs gate it: no false hold on a current client, the notice before a launch and gone after one, and a real held batch. The build under test for the real-account runs is the Release build of merged `main` run without `RORORO_DATA_DIR`.
- A live run during the build waits when a RoRoRo or a Roblox client is running. It never closes one.

**Consequences:** Between the wiring item and the switch item the new reads are on with no switch, on the branch only. If Roblox ships before the line is drawn, the log half of the update-day runs is still taken and the drawn half waits for the next client build, about a week. "Hidden in the tray, RoRoRo makes exactly the calls v1.40 makes" is proved by construction and by the new lanes' own logging, not by comparing two request lists.

**What would revisit it:** the owner ruling in session to ship without one of the three update-day runs; the clan's logs showing the false hold on every batch, which argues for shipping the fix without waiting; a support case that needs a real per-session request log; the translation verifier gaining inline ingest, which would let each item verify its own keys.

**Evidence:** `docs/cycles/2026-11-26-roblox-feeds/checklist.md`; `src/ROROROblox.App/Logging/AppLogging.cs:46`; `docs/cycles/2026-11-01-account-library/checklist.md` (assumption 26, overturned 2026-11-01); `docs/cycles/2026-11-26-roblox-feeds/probes/README.md` (0.748 live since 2026-11-16, still live 2026-11-26). Dashboard decisions `ubKI5UHjN00pvZa2wFv2`, `Z8gBZU846Pmq840Opmd6`, `UWDZKIrQHH0Mejt7SjZ8`, `ZcBycwhp3zhyhgvF35N1`.

### 2026-11-26 — v1.41 build starts from an Opus session with one Sonnet worker per item, and live steps wait for a quiet machine

**Context:** The build began with the cycle docs committed on `docs/roblox-feeds-scope` (`4fae67e`) and `cycle/v1.41-roblox-feeds` cut from that head.

**Decision:** One Sonnet worker per checklist item under a shared brief (`docs/cycles/2026-11-26-roblox-feeds/worker-brief.md`). Items 1 and 2 run in parallel, since item 2 writes only mocks. Checklist assumption 44 (docs and code reach main in one PR) applies as written, because Este did not overrule it.

**Consequences:** A Store RoRoRo v1.40 and a Roblox client were running on Dunder, so every live step (item 1's startup timings, item 8's live read) waits under the never-close-anything gate. Workers record that in the smoke doc instead of ending processes. The build halts at C1 for the A to F picks.

**Evidence:** `docs/cycles/2026-11-26-roblox-feeds/worker-brief.md`; `4fae67e`. Dashboard decision `BufhGedF6ofjzxPAkdyI`.

### 2026-11-26 — v1.41 C1 picks: A1, B1 and C3, with the tile showing the player count only

**Context:** C1 halted the build for the six mock decisions in `mocks/c1-mocks.html`, rendered in four themes plus flatline. Este's answer: "A1, B1, C3, everything else looks good".

**Decision:** A1: a contested notice, an outage and drift take the warning colour; a known issue and an update stay white. B1: the "+N more" toggle is a panel expander. C3: the grid tile shows the player count only, and the updated date goes to the tooltip and the list. D, E and F stand as drawn, and so do two layout notes outside the six: the contested notice at 380 px keeps its actions right of the text, and the list row carries the pulse as a second line under the name.

**Consequences:** C3 departs from the plan default C1 (assumption 28). The tile stays one meta line taller instead of two, 261 px estimated against 276. The 380 px contested layout wraps to about four lines.

**What would revisit it:** the C2 eyes-on finding the 380 px contested layout cramped.

**Evidence:** `docs/cycles/2026-11-26-roblox-feeds/mocks/README.md` (rulings recorded there). Dashboard decision `97zAJjT4buXOFpb1IwLX`.

### 2026-11-26 — v1.41 item 3: the update probe compares parsed versions, and an unreadable side is Unknown

**Context:** Confirmed live on Dunder: the installed file version reads `0, 748, 0, 7481526` while the client-version endpoint answers `0.748.0.7481526`. The v1.40 string compare called that an update, so the batch gate could hold "Roblox is updating" with no update. The red test was seen on the old code (Expected False, Actual True).

**Decision:** `RobloxUpdateProbe` parses both sides through `RobloxVersion.TryParseInstalled` before comparing. It adds `GetUpdateStateAsync` and `CompareInstalledTo`, returning Current, Pending (Newer or Older) or Unknown, and `IsUpdatePendingAsync` reduces to `Kind == Pending`. An unreadable side is Unknown, never a difference. `RobloxCompatChecker` stays untouched, pinned by `RobloxCompatDriftPinTests`.

**Consequences:** After the fix the real probe on this machine answers Current. Item 8 hands the gate's update state to the coordinator. The Neb log search at C1 decides whether the release note says the false hold "was showing" or "could show".

**Evidence:** `666f4e2`; `src/ROROROblox.Core/Diagnostics/RobloxUpdateProbe.cs`, `RobloxUpdateState.cs`; `src/ROROROblox.Tests/RobloxCompatDriftPinTests.cs`. Dashboard decision `8p6J5Lj8YeMbnEnbtz82`.

### 2026-11-26 — v1.41 item 7: the update sentence names "Launch multiple", and holds "the others"

**Context:** The worker found two disagreements between the spec and the tree, and the orchestrator accepted both. The main window's batch button is `MainWindow_LaunchMultiple` = "Launch multiple"; "Launch all" exists only as Squad Launch's button (`Shell_Squad_LaunchAll`). Both go through `DispatchBatchAsync` and the same pre-warm gate. The spec's sentence said "holds your other accounts", which its own forbidden-words acceptance (no "account" in a line sentence) bans.

**Decision:** The sentence reads "Roblox has an update. The next launch installs it, and Launch multiple holds the others until it is done." It names the button on the screen where the notice shows. Seventeen `RobloxLine_*` keys landed in seven languages through `scripts/add-v141-translations.py`, which fails if the button label drifts from the catalog.

**Consequences:** Item 14's verifier review checks the six languages. Item 16 corrects the spec's §7.4 table to match.

**What would revisit it:** Este wanting Squad Launch's label instead (one constant in the script plus the English resx).

**Evidence:** `9ffce5d` (cherry-picked onto the cycle branch); `scripts/add-v141-translations.py`. Dashboard decision `2ib4gvu9NCqCKtag1rsp`.

### 2026-11-26 — v1.41 item 13: PRIVACY names Status.io, and the local translation verifier is unusable

**Context:** Item 13 merged (`57f591f`). `docs/PRIVACY.md` gains an `api.status.io` row: Status.io, a third party, not Roblox, GitHub or Microsoft; nothing about the person is sent; on by default, and the Settings switch turns it off. The listing privacy paragraph gains one sentence in seven sheets, and the reviewer letter and What's new 1.41 are written.

**Decision:** The listing verifier review is deferred to item 14. The false-hold wording says "could show" pending the Neb log search. The audit also found a pre-existing false listing claim ("Roblox-side calls during launch"; presence runs continuously while RoRoRo runs). It is left unedited and listed as an open item in the submission packet.

**Consequences:** The local translation verifier MCP stopped "complete" with 0 of N pairs judged on every call (per-language and bothShapes), and the cloud verifier cannot read an unpushed local file. Item 14 pushes the branch and runs the verifier from the pushed URL, or files the failure on translation-verification. Whether to fix the "during launch" sentence this release is Este's call.

**Evidence:** `57f591f`; `docs/PRIVACY.md`. Dashboard decision `vW6PB0OGye27DjZy0tTL`.

### 2026-11-26 — v1.41 rulings after items 11 and 12: the panel shows the count only, and compact mode wraps the Roblox line

**Context:** Este ruled after items 11 and 12 were built. Measurement overturned two mock-time assumptions: the panel column has 110 to 197 DIP for natural widths of 190 to 390, so the joined line trimmed on every entry in all seven languages; the list name column is 112 DIP against a 195 DIP English line; and at 365 DIP content width the line with buttons and toggle side by side wrapped status sentences to 3 lines in English and 4 to 5 in de, pl, fr, es, pt-BR and ru. The mock's stand-in sentences were shorter, which is why 380 px looked fine at C1.

**Decision:** (1) The account panel shows the pulse as count only ("2 hr ago · 81,827 playing"), the updated date moves to the tooltip, same as C3 for the tile. (2) The Library list row keeps the pulse as a second line spanning the columns under the name, as built. (3) In compact mode (380 px) the Roblox line drops its buttons and the "+N more" toggle to a row under the sentence, reversing the earlier "as drawn, no compact wrap rule".

**Consequences:** A follow-up worker builds the compact wrap rule, deleting the `LineOver2At380` ratchet once every sentence fits two lines, and the count-only panel. Item 11 merged as `ee17196`, item 12 as `34cd4b5` (wrap-test and panel-fixture conflicts resolved by hand), full suite green.

**Evidence:** `ee17196`, `34cd4b5`. Dashboard decision `JHdLZ2MXZiMzuzLSlGy8`.

### 2026-11-26 — v1.41 reaches C2: every sentence fits two lines at 380 px, and the compact button row is right-aligned

**Context:** Items 1 to 13 are built on `cycle/v1.41-roblox-feeds` (`c686db1` compact wrap rule, `d3e9dd4` count-only panel). At 380 px every status and update sentence fits two lines in all seven cultures (up to 5 in de and pl before), and the `LineOver2At380` ratchet is deleted.

**Decision:** The "+N more" toggle moved from the strip into the notice template as the top notice's last slot, so it shares the compact button row. Accepted tradeoff: that row is right-aligned, not left-aligned like v1.40's stacked contested banner, because a star text column cannot left-align buttons in a shared grid without restructuring.

**Consequences:** Open: the panel still trims "Not played by this account · N playing" in en, de, es and pt-BR, and "0 playing" in de; the full text is in the tooltip and the accessible name. The live acceptances (startup A/B, item 8 log read, C2 rows a to e) were blocked: a Store RoRoRo and three Roblox clients were running at 16:37.

**Evidence:** `c686db1`, `d3e9dd4`. Dashboard decision `ZB46vweW4InXWD8rrtqE`.

### 2026-11-27 — v1.41 C2 startup measurement: the feeds cost 4 ms, timed to the Velopack line

**Context:** Item 1 named "the first line after `mainWindow.Show()`", but every line in that spot is asynchronous except `UpdateChecker`'s Velopack line, which ends `RunStartupChecksAsync`'s local chain after the feeds' `Start()`.

**Decision:** Startup is timed from the banner to the "Velopack reports not-installed" line. Five alternating starts per build on fresh `RORORO_DATA_DIR` folders, one warm-up discarded: v1.40 (`4fae67e`) 1304 ms, v1.41 (`6719619`) 1308 ms, so the feeds cost 4 ms (medians). With `HTTPS_PROXY` on a closed port: 2942 vs 2948 ms, both slowed equally by v1.40's own compat fetch.

**Consequences:** The first feed read came 30.07 s after the window (32.1 s under the dead proxy), Debug lines only, nothing drawn. The Library pulse matched Roblox's games API: 60,194 vs 60,134, 15 s apart, date equal.

**What would revisit it:** a later startup line becoming synchronous after Show().

**Evidence:** `docs/store/smoke-2026-11-26-roblox-feeds.md`. Dashboard decision `UerRa0QWUHLiQBTTFOUp`.

### 2026-11-27 — Build a theme dialog: the button row splits in two, the only layout that fits every language

**Context:** A rider (task `kw9psaaah`). A new fit test, `ThemeBuilderButtonRowFitTests`, found the bug worse than reported: the single right-aligned five-button row ran off the left edge in every language at the default 640, English included (8 DIP of "Open themes folder"). At the 540 minimum, French needs 489 DIP for the three utility buttons alone against 484 available. Docking Cancel and Save beside a wrapping group still clipped French by 3 DIP once margins were counted.

**Decision:** Two rows. Open folder, Share and Import go on a left-aligned `WrapPanel`; Cancel and Save and apply sit right-aligned beneath.

**Consequences:** Store screenshot 8 is untouched (the variant B experiment runs to 2027-02-20) and still shows the old row; the ledger notes it. Commit waits for the C2 live run to free `bin\Release` and for the full Release suite.

**What would revisit it:** a translation growing past 484 DIP for a single button.

**Evidence:** `src/ROROROblox.App/Theming/ThemeBuilderWindow.xaml`; `src/ROROROblox.Tests/Rendering/ThemeBuilderButtonRowFitTests.cs`; commit `7d222f4`. Dashboard decision `RuCXMo9jaE52d4Sw7sDb`.

### 2026-11-27 — v1.41 C2 live acceptances pass on Dunder, and the local translation verifier fails again

**Context:** All five of the agent's live acceptances and item 8's live read ran on Dunder, 22:43 to 23:38.

**Decision:** (a) 35 minutes visible: no update notice, status read every 10 min, Ok, client version Current. (b) Live status read Ok, nothing drawn. (c) Pulse 60,194 against Roblox's API 60,134. (d) Startup 1304 vs 1308 ms. (e) Every host refused: feeds silent, same start time as v1.40. Item 8: 12 minutes in the tray added 0 lines; showing the window resumed status at once and update on its 30-minute mark. Zero ERR/FTL across all logs. Item 14: lint 0, 1288 keys in all seven resx, regeneration produced no diff, string rules pass in all seven languages.

**Consequences:** The local verifier judged 0 of 156 pairs twice, so item 14's verdict waits for the cloud verifier after the push. C2 still holds the PR on Este's eyes-on verdict.

**Evidence:** `docs/store/smoke-2026-11-26-roblox-feeds.md`; `docs/cycles/2026-11-26-roblox-feeds/checklist.md`; commits `7d222f4`, `10d62ca`. Dashboard decision `hDncGrQMuqTpU5snVxYh`.

### 2026-11-27 — v1.41 C2 cleared and PR #304 opened; the cloud verifier replaces the local one

**Context:** Este cleared C2: "sheet looks good". The branch was pushed and PR #304 opened. The local verifier had judged 0 pairs twice; the cloud verifier, reading the pushed branch's raw URL one language at a time, judged 156 of 156.

**Decision:** Six rule-3 false positives overruled: all six `RobloxLine_Update_Many` flags assume an English UI, but RoRoRo's UI is localized, so the sentence must quote the button's translated label. One Russian case fix applied: the description had a dative apposition after "на" and now uses the accusative. Gotcha: `PulseSurfacesTests` went red at midnight because `PulseText`'s relative wording reads `AccountSummary`'s clock, not the rig's `FakeTimeProvider`; the rig now pins `ClockOverride`. CI would have caught it on the first day after authoring.

**Consequences:** `ci.yml` must go green on x64 and arm64, including guards. Item 15 waits for Roblox's next client, and item 16 covers the docs, the security pass and the ship. The PR is not merged until Este says so.

**Evidence:** `src/ROROROblox.Tests/Library/PulseSurfacesTests.cs`; `docs/store/translations/ui-ru.json`; `src/ROROROblox.App/Properties/Strings.ru.resx`; commits `da75709`, `7dcae17`. Dashboard decision `hOC2F92sPMJtntUQgnqy`.

### 2026-11-27 — v1.41 security pass: the pulse body capped, the update probe on the anonymous handler

**Context:** Item 16's security pass. The branch history was clean of the cookie prefix, cookie values and user-profile paths. The probes, mocks and fixtures are public or made up. No package is vulnerable and none changed. The blast-radius agent found nothing. The input-validation re-read found two gaps. `GamePulseApi` read its body whole (`ReadAsByteArrayAsync` after `ResponseHeadersRead`). `RobloxUpdateProbe` (v1.7) still used .NET's default handler, with a cookie container and redirects followed.

**Decision:** The pulse body is read through `Core/Feeds/FeedBody`, the streamed reader the status client already had, now shared, capped at 1 MB. A live five-game answer was 7,075 bytes, so a full 50-id batch is about 70 KB. Over the cap is `Shape`. The update probe takes `UseCookies=false` and `AllowAutoRedirect=false` (Este: "match the update probe handler"). The CDN answers 200 directly with no `Set-Cookie`, and a 3xx falls into the probe's existing no-update path.

**Consequences:** `AnonymousClients_PrimaryHandler_HasUseCookiesFalseAndNoRedirects` and the User-Agent theory carry the probe. `OversizedBody_WithNoDeclaredLength_IsShape` fails with the old read put back. The probe's tiny body is still uncapped, bounded only by its 8 s timeout, and is left as is.

**Evidence:** `docs/store/smoke-2026-11-26-roblox-feeds.md` > Item 16; commits `55b2606`, `1a3febb`. Dashboard decision `MJd8jv4pUs2reG98KjZT`.

### 2026-11-27 — The hosted privacy handoff joins the playbook; the Store reads the repo page

**Context:** #300: the 626labs.dev hosted privacy section fell four releases behind because no release step carried changes to it. 1.41 changes `docs/PRIVACY.md` by adding Status.io, the game-activity reads, and the client-version check on a timer.

**Decision:** Phase 2 of the release playbook gains a handoff step, modelled on Sanduhr's: decide from the `PRIVACY.md` diff, write `docs/store/hub-privacy-<version>.md` from the live hosted section, include a `grep -o … | wc -l` deploy check, and file a hub issue. The Store listing's privacy URL is the repo's own GitHub Pages page (`listing-copy.md`; verified live 2026-11-27, rendering `main`), so the hub handoff does not gate a Store submission. The 1.41 handoff is filed as hub issue #327. The item 16 riders: `0h7s65ljx` and `bxranna8z` closed on evidence, `8pm4lzbdv` rewritten with what remains (driver, refuse-while-stale, the two launcher questions), `kw9psaaah` retitled to the screenshot recapture deferred to 2027-02-20.

**Consequences:** #300 closes with the merge of #304. Gotcha: the dashboard needs the full `task-<timestamp>-<suffix>` id. The short suffix returns "not found", which is why `kw9psaaah` looked missing.

**Evidence:** `docs/store/release-playbook.md`; `docs/store/hub-privacy-1.41.0.0.md`; commit `7a55ad3`; 626Labs-LLC.github.io#327. Dashboard decision `bTJRF2w5U59PI1sISYCM`.

### 2026-11-27 — The 1.41 listing: "during launch" dropped, the sheets' What's new synced

**Context:** Before the Store submission. Este was asked whether the new long-description sentence touches what variant B varies: no, because the experiment varies screenshots only, and text lands on both arms. The same privacy paragraph said nothing about you leaves the machine "except the Roblox-side calls during launch", loose since v1.36 and looser in 1.41 (the client-version check runs while the window is open). Packet open item 4 had flagged it.

**Decision:** Este: "fix it". The clause reads "the Roblox-side calls RoRoRo makes for you", which names no timing, in all seven sheets. The cloud verifier, run one language at a time, then found that the six sheets still carried v1.40's What's new: the 1.41 translations had been written only into `whats-new-1.41.0.0.md`, and the console and export read the sheets. All six sheets were synced. German's long description had a memory-watchdog line that read as the client switching off; fixed. Rule-3 flags ("UI names stay English") were overruled where the label matches the shipped resx, and acted on where it did not (Spanish "Ajustes" became "Configuración").

**Consequences:** The playbook's What's new step now says the sheets are the source and the copy happens in the same commit. Left alone: the Spanish UI itself is split (three theme-status strings say "Ajustes" while the page title says "Configuración"), and the Spanish features list says "Ajustes". Neither is part of 1.41.

**Evidence:** commits `9f8f67d`, `44e9769` and the commit after them; `docs/store/submission-packet-1.41.0.0.md` items 3 and 4; `docs/store/release-playbook.md`. Dashboard decisions `9TmxCHKlofEnkE1Kv6kL`, `BmlbSaXP7XR6BBd4xOAC`.

### 2026-11-29 — 1.41 ships without the three update-day runs

**Context:** Checklist item 15 kept the `v1.41.0.0` tag back until three runs were recorded: a batch on a current client (run 1, Este's hands), and the notice and the hold on the day Roblox ships a client (runs 2 and 3). None of the three was recorded. Roblox's endpoint still answered `0.748.0.7481526`. The Store certified submission 1152921505702529761, and the public catalog served 1.41.0.0 for x64 and arm64 between 05:51 and 05:56 CST on 2026-11-29, about 32.4 h after the console commit (from the catalog poll run by session rororoblox-a2).

**Decision:** Este ruled in session: ship without the runs ("Ship without the runs"). The tag goes on the merge commit of #306, which has the same tree as the built packages (`bb70e82` plus the catalog bump and the release notes, both docs). All three runs are listed as known issues in `release-notes-1.41.0.0.md`, along with the status line during a real incident, which also hasn't been seen.

**Consequences:** On the next Roblox client day, runs 2 and 3 are taken against the shipped build and recorded in `docs/store/smoke-2026-11-26-roblox-feeds.md`. Run 1 can be done on any day. `docs/store/plugins-catalog.json` gets Ur Task 0.13.1 in the same PR (v0.13.1 went Latest 2026-11-26; without it the drift check exits 1 and `release.yml` fails the tag). The sideload MSIX was built at 05:54 by rororoblox-a2 from the `bb70e82` tree: 112,583,877 bytes, SHA-256 `258A2E4B2A689117E3E64E1C3575900DBCED13A48569A13EEF9BF7A695502525`, the same dev-cert signer as 1.40.

**What would revisit it:** a run on update day showing the notice stuck, the hold wrong, or the false hold back.

### 2026-11-30 — #309: keep the tray client Roblox's record names, and adopt the launch it takes

**Context:** New launches died about 3 s in (`0xC0000409`, "WebPlay NoReload with Tray only", `RobloxWebPlayLaunch` to a dead window, error 1400) until every client was closed. Roblox records its tray client in a named section every running client holds open (`Local\<exe path, separators as _>.shm`, tray pid at offset 8). When a game window closes, Roblox starts a `--launch-to-tray` client and records it. RoRoRo's pre-launch clear (#241) and idle sweeper (#222) TerminateProcess'd that client, so the record named a dead process for as long as any other client ran. Reproduced cleanly live on 2026-11-30 (close one, launch, crash). Writing into the sections does not repair a poisoned session (a second layer of state remains), and a gentle `WM_CLOSE` to the tray window destroys the window and leaves the process and the record.

**Decision:** Never end the tray client the record names while another Roblox client runs. End only what is safe: tray clients the record does not name, or all of them when nothing else runs (the section dies with its last holder). An unreadable record while others run keeps every tray client. When Roblox will hand a launch to the recorded tray client, the launch path remembers its pid, and when that launch's launcher exits cleanly within 15 s, the tray client is adopted for the account once it shows a game window (#241's own suggested fix). Only that exact pid is ever adopted. The crash is also recognised from the client's log and the Roblox line tells the user to close every client (PR #310).

**Consequences:** Reading Roblox's record relies on an internal layout measured on 0.748.0.7481526; it fails closed (a missed sweep costs memory, a wrong kill costs every launch). While a game runs, the recorded tray client stays alive until a launch consumes it. The launcher's short exit still stamps a brief closed state before the adoption re-attaches.

**What would revisit it:** Roblox changing the record's layout or name (the plan then keeps every tray client), or a live run where the adopted tray client turns out to be the wrong account.

### 2026-11-30 — #309 on update day: judge each Roblox install against its own record, and name the clients that hold a stale one

**Context:** The night of the #309 fix, Roblox shipped 0.749 (installed 18:22) while two 0.748 games ran. The 0.748 tray client (pid 54928) ended between 18:24 and 18:27 without RoRoRo touching it (the RoRoRo log shows it only ever as kept). The 0.748 record stayed open, held by the two 0.748 games, and still named pid 54928. At 20:03:57 Roblox's installer pointed `roblox-player` back at 0.748 (`RobloxPlayerInstaller` log: "Launcher set to … version-2c6fd5e09aaf4cfa"), so the 20:05 launch ran 0.748, read the dead record and crashed at `SingleInstanceGuard.cpp(146)`. A read-only dump showed one record per install: 0.748 named 54928 with a dead window handle, and 0.749 named 70352 with a live one. `TrayHandoff.ReadRecord` treated two installs as unreadable and failed closed: no wrong kill, but no adoption either, so the 20:03 launch ran in 70352 with no row owning it. The notice could only say "close every Roblox window".

**Decision:** Este: "yes build it for 1.42".
- Clients are grouped by the install their command line names, and each group is judged against its own record. A client whose install cannot be read counts as a holder of every record.
- The handoff and the stale check use the install the `roblox-player` handler names: `HKCU\Software\Classes` first, then HKCR. When the handler names no RobloxPlayerBeta (unread, or a strap owns it), the only running install is used.
- A record that names a pid that is not running, or whose window handle (offset 0) is no longer a window, is stale. The plan lists that install's clients as its holders.
- The launch still goes ahead.
- The stopper logs each install's record by version folder, and warns once when a stale record appears and once when it clears.
- When Roblox's log confirms the crash and every holder is a tracked client, the notice names those accounts ("Close the Roblox windows for {0}, then launch again."). Otherwise it keeps the old sentence.

**Consequences:**
- A tray client that is the only client of its install is now ended before a launch, even while another install's game runs. Tonight that would have been 70352: the launch would have started fresh and been tracked directly. That rests on the section being per exe path, which the two-record dump supports, but ending the last holder of one install while another install runs has not been seen live.
- `RobloxLine_StaleHandoff_Named` is a new key in all six cultures; the translation verifier has not judged it yet.
- The single-record `Plan` overload and `ReadRecord` stay for the existing tests and callers.

**What would revisit it:**
- A live update day where a launch from the newly installed version crashes after its lone tray client was ended.
- Roblox moving the window handle out of offset 0, which would make every record read as stale: the plan only names holders and never refuses a launch, so the cost is a wrong sentence.


### 2026-12-01 — When Roblox refuses an account, presence and the facts lane stop asking for it

**Context:**
- On 2026-11-30 and 12-01, Roblox put ItsJustEstePapa and CECPapa into its challenge loop. On join, friends and heartbeat calls it answers 403 "Challenge required to authorize request", and the press-and-hold never passes. This is the same account flag as 2026-09-13.
- Both flags started while the accounts sat idle: presence logged the first 403 at 04:36:28 on 11-30 and at 05:21:03 on 12-01.
- RoRoRo kept asking anyway:
  - Presence polls every account every 25 s with its cookie, about 3,456 calls per account per day and roughly 89% of RoRoRo's cookie traffic. Its snapshot skips only expired rows, so after three 403s flipped the row to Session limited it kept going: 1,149 refusals on one account in eight hours, and 415 in a row on the other.
  - The facts lane (3 GETs every 10 min) never reads Session limited, and a facts 401 is by design not a reason to mark a row expired. So it asked a dead cookie (ItsjustesteAgain) every 10 minutes all day.
- The polling is not proven to have caused the flags: the rate is unchanged since v1.36, and three other alts are fine at it. It is the part RoRoRo controls.

**Decision:**
- One `AccountBackoff` per app, registered once and passed to `PresenceService` and `AccountFactsService`.
- What starts a pause: three 403s in a row from presence (the same bar that flips the row), a presence 401, or a 401 or 403 from the facts lane.
- While an account is paused, both lanes skip it. Then one retry at 5, 10, 20 and 40 min, and every 60 min after that (the 1-hour cap was Este's call).
- What clears it: the first answer, or a re-login (the cookie generation moves).
- A launch, a launch end, or opening the account's panel still gets one check per account per minute, so a challenge passed in game clears the row in seconds.
- A network failure or 5xx pauses nothing.
- The facts timer skips a paused account, or its stalest-first pick would choose it every minute and starve the others.
- One log line at Info when an account pauses and one when it clears; the retries log at Debug.

**Consequences:**
- A flagged account's presence over three hours goes from 432 calls to 8 (`AFlaggedAccount_ThreeHoursOf25SecondPolls_ReachRobloxEightTimes_NotFourHundredThirtyTwo`).
- A row that was Session limited keeps its last state until a retry or the user's own check sees Roblox answer again, which can be up to an hour if nothing is launched.
- Session limited and Session expired themselves are unchanged.
- Each service falls back to a private instance when none is passed. `AccountBackoffWiringTests` reads the real graph to make sure both lanes get the shared one.

**What would revisit it:**
- Accounts still getting flagged at the same rate after this ships. The next lever is polling idle accounts less often, which Este held back for a separate, measured change.
- A clan report of rows that stay limited too long after a challenge is passed.

### 2026-12-03 — A tray client is used only by the account whose game left it (1.42.1)

**Context:**
- 1.42.0 stopped ending the tray client Roblox's record names (#309) and adopted the launch Roblox hands to it. It assumed the tray client takes on whoever launches.
- It does not. At 08:43:30 PapasbbBri's game closed and left tray client 3336. At 08:49:03 ItsJustEstePapa's launch was handed to it. The window was titled ItsJustEstePapa and showed PapasbbBri's press-and-hold check.
- Roblox's own log for that tray client shows the launch's ticket redeemed (`authentication-ticket/redeem`, the same 18-byte answer a fresh launch gets) and then `rbxuid=6069470372`, PapasbbBri. A fresh launch of ItsJustEstePapa at 10:04 came back with `rbxuid=5455395770`, its own.
- Six adoptions are in the logs from 12-01 to 12-03 (the first five on the dev build that carried the 1.42 code). By timing, three or four went to a tray client another account left.
- On 12-02 ItsJustEstePapa's first refusal (presence 403) came at 21:06:05, eight seconds after such an adoption at 21:05:57. One case. The hop is not shown to cause the flag.

**Decision:**
- The tray client's owner is the account whose game left it. `TrayOwner.Resolve` reads the tray client's parent pid and matches it to a tracked client exit between 30 s before and 5 s after the tray client's start (measured gaps: 0.5 s and 1.6 s). The time match makes a recycled pid harmless.
- Only the owner's launch is adopted. Any other launch, and any launch when the owner cannot be named (unreadable parent, unreadable start time, no matching exit), is held before a ticket is asked for.
- The Roblox line says the launch was held and, when it can, as whom Roblox would have opened it: launch that one first, or close every Roblox window.
- The tray client is still never ended while another client runs. That is #309.

**Consequences:**
- A launch can no longer run as another account through this path.
- After one account's game closes while others run, only that account can launch next. Launching it uses the tray client up; closing every Roblox window also clears it. This is a real limit on switching which accounts are running.
- A tray client left by a game RoRoRo did not track holds every launch until every Roblox window closes.
- The notice may not say "account" or "RoRoRo" (the Roblox line's word fence), so it says "as {name}" and "as a different user".

**What would revisit it:**
- A way to make a tray client drop its sign-in, or to end it without leaving the record stale.
- A Roblox change to the tray handoff (the record layout and the handoff itself are measured on 0.748 and 0.749).
- Clan reports that the held launch gets in the way more than expected.

### 2026-12-03 — Refused again after a wait reads "Sign in again", and a launch opens the sign-in (1.42.1)

**Context:**
- On 12-03 two accounts were refused by Roblox (403 on presence and on the facts lane) from before 06:30. Neither ever started a client. Waiting cleared neither in hours.
- The row said "Limited by Roblox — re-capture or wait" and Launch stayed enabled, so each click asked Roblox for a ticket that could only be refused.
- Every account came back the same way: a fresh sign-in in RoRoRo, then the press-and-hold check passed in the Roblox mobile app. On the PC client the check looped.

**Decision:**
- `AccountBackoff` raises `Refused` with the count of refusals in a row on one sign-in. The second can only arrive after the first 5-minute pause, so a count of 2 means a refused retry.
- At 2 the row sets `SessionRefused`: the badge reads "Sign in again" and the status line "Roblox is refusing this account — sign in again". It stays the Limited state for colour, gates and the badge action.
- Clicking Launch on that row opens the sign-in. Every other launch path (launch-all, plugins, Squad, auto-rejoin, Recycle) sends nothing and logs why.
- A fresh sign-in, a presence answer or a launch that starts clears it.
- The way back is written for users in `docs/support/roblox-human-check.md`.

**Consequences:**
- One refusal still reads "Limited by Roblox — re-capture or wait" and still launches: Roblox may answer the ticket.
- A wrongly refused row cannot launch until it is signed in again or Roblox answers a check (the backoff retries, and a panel open checks once a minute).
- "Both lanes refused" was the first wording of this rule. It is not what the code tests: the shared backoff pauses the second lane as soon as the first is refused, so the second lane's own refusal can take an hour to arrive.

**What would revisit it:**
- An account that reads "Sign in again" and then recovers without one.
- Roblox giving the refusal a readable reason.

### 2026-12-03 — Correction: the log line cited for the wrong-account launch is not evidence of sign-in

**Context:**
- The entry above ("A tray client is used only by the account whose game left it") says Roblox's own log proves the 08:49 launch ran as PapasbbBri, from `rbxuid=6069470372` written after the ticket redeem.
- The live pass of the held launch (12:36 to 12:41, dev build) gave ten client logs to compare. Each has a join line, `userid:N`, and an `rbxuid=` value written after the redeem (`cookie Engine => Native set RBXEventTrackerV2`).
- The join line named the launching account in 10 of 10. The `rbxuid=` value named it in 2 and a different account in 8. Example: the client launched for CElCPapa at 07:44:28 joined as 5400534998 (CElCPapa) and wrote `rbxuid=1647274201` (estehernandez).
- So `rbxuid=` is a tracker cookie, not the signed-in user. It proves nothing about the 08:49 launch.
- The 08:49 client never joined a game (it stopped at the check), so its log had no join line. Roblox has since pruned that log.

**What still stands:**
- The owner saw PapasbbBri's name on the press-and-hold check inside the window titled ItsJustEstePapa.
- That launch had been handed to the tray client PapasbbBri's game left (RoRoRo's log, 08:49:03).

**What points the other way, not conclusively:**
- 2026-12-01 19:18:31: ItsJustEstePapa's launch was adopted by the tray client ELeonDog's game left (pid 76984; ELeonDog's game exited 17:43:23). Roblox reported ItsJustEstePapa `OnlineWebsite` at 19:19:22, 51 s later; its last reading before that was `Offline`. A sign-in somewhere else at that minute would also explain it.
- 2026-12-03 08:51:29: Roblox reported ItsJustEstePapa `InGame` after the 08:49 adoption. The account was also being used on a phone that morning, so this shows nothing.

**Two explanations fit the sighting:**
- The client was signed in as the other account. This is what the hotfix was written against.
- The client was signed in as the launching account and the check screen showed a stale stored name. This is the cross-branding the AppStorage defender was built for in v1.4.2; a client already running may not read the per-launch stamp. Not shown.

**Decision:**
- The owner rule stays. A launch handed to another account's tray client went wrong under either explanation, and holding it sends nothing to Roblox.
- The record no longer says the wrong-account sign-in is proven. `CLAUDE.md`, `docs/features.md` and the 1.42.1 release notes are corrected in the same commit.
- The held-launch sentence ("Roblox would have opened it as {0}") and the release note headline still say it. They wait on the test below.

**The test that settles it:**
- On Store 1.42.0, which adopts for any account: stop account A, launch account B, read the join line in the adopted client's log.
- `userid:` of B: no wrong-account sign-in. The wording changes, and the relaunch-first cost may be avoidable.
- `userid:` of A: the wrong-account sign-in is proven, by the right line.

**Also learned in the live pass:**
- RoRoRo's own Stop is a clean close and leaves a tray client (two stops, two tray clients; exit code 0, "ClosedItself"). So "stop one account, start another" is the held case.
- With several tray clients waiting, Roblox's record names the newest. A launch ends the others before it decides to hold.
- A restarted RoRoRo re-attaches running clients by window title, and their later exits count for the owner check.

### 2026-12-03 — Settling test, two runs: an adopted launch joined as the account launched; a challenged one showed the earlier account's name

**Context:**
- The correction above left one question open: does a launch handed to another account's tray client sign in as that other account?
- The owner approved the test, A = ELeonDog (7220114937), B = ItsjustesteAgain (7201794546).

**What was run (Store 1.42.0.0, 14:53 to 14:57):**
- The dev build was closed and the Store build started (pid 65512). It re-attached the seven running games.
- Stop B: its game (pid 63736) closed itself (exit logged 14:54:08) and left tray client 64128, started 14:54:05.
- Stop A: its game (pid 52368) closed itself (exit logged 14:54:20) and left tray client 65872, started 14:54:18.
- 14:54:39 Launch B. RoRoRo ended 64128, kept 65872 (Roblox's record named it) and logged "goes to Roblox tray client pid 65872". Adopted 14:54:45.

**Result of run 1: the adopted client joined as B.**
- Roblox's log for pid 65872 (`0.749.0.7491426_20261203T205421Z_Player_F0619_last.log`): ticket redeemed 14:54:42.267, `Joining game '7d5948d6-230b-4dc3-b034-c2775f77a8eb' place 8737899170` at 14:54:42.918, `userid:7201794546`.
- Roblox's presence for B: `Offline` at 14:54:07, `InGame` at 14:54:58. B had no other client.
- A was then launched again (14:56:04, fresh client pid 58668) and joined the same server as `userid:7220114937`.

**What `rbxuid=` is, now measured:**
- In the adopted client it named A when the client started, still named A just after the redeem (14:54:42.156), and named B only at 14:54:43.709, after the join.
- A's fresh client started with B's value and still wrote B's value after it joined as A.
- So it is one value shared by every client on the PC, and it trails the sign-in. A client that never joins keeps naming an earlier account. That is what the 08:49 log showed, and it is why the value matched in 2 of 10 clients.

**The nine adoptions in RoRoRo's logs (12-01 to 12-03), re-read:**
- Four were the owner's own launch or fit either reading.
- 12-01 19:18:31, ItsJustEstePapa into the client ELeonDog's game left: `OnlineWebsite` at +51 s, closed at +61 s without a game.
- 12-02 21:05:57, ItsJustEstePapa into the client CECPapa's game left: presence refused (403) from +8 s. Its first refusal.
- 12-03 08:49:09, ItsJustEstePapa into the client PapasbbBri's game left: the sighting. Never joined.
- 12-03 10:09:29, PapasbbBri into the client that launch left: joined as PapasbbBri.
- 12-03 14:54:45, the test: joined as B.
- Every case that went wrong was ItsJustEstePapa, the account Roblox was already refusing.

**Run 2, 15:03 to 15:05 (A = CECPapa 4539347773, B = ItsJustEste 5455397450): Roblox challenged the launch.**
- Same steps on the same build. B's game left tray client 44208; A's game (pid 31564) left 3484. B's launch ended 44208 and was adopted by 3484 at 15:04:30.
- Roblox's log for 3484 (`0.749.0.7491426_20261203T210411Z_Player_21CCE_last.log`): ticket redeemed 15:04:27.721, `join-game` answered 403 `challengedByGcs` at 15:04:28.222, the check displayed at 15:04:41. No join line.
- On screen, captured: the window RoRoRo titled "Roblox - ItsJustEste" shows "CECPapa: 13+" above "Hold the button to confirm you're human".
- That is the 08:49 sighting, reproduced.
- Who that client is signed in as: not shown. Its log names neither user id. Roblox's public presence reports both accounts `Offline` while the check is up (two accounts in a game, asked in the same request, read `InGame`).

**Does a handoff bring the check? Not on today's logs:**
- Client logs still in Roblox's folder from today: 9 fresh launches, 1 challenged at launch; 5 adopted launches, 1 challenged at launch. Roblox prunes the folder, so this is what survived.
- Both launch-time challenges were ItsJustEste: 10:20:47 in a fresh client, 15:04 in the adopted one. In this sample the check follows the account.
- ItsJustEstePapa's fresh client was challenged at 12:31, mid-session, on the rejoin after the idle reset.

**What the two runs show:**
- Unchallenged, an adopted launch signs in as the account whose ticket it carries (run 1, two independent lines).
- Challenged, the check comes up under the earlier account's name (run 2 and 08:49). Someone reading it would go and unlock the wrong account.
- Not shown: who a challenged client is signed in as. Passing the check and reading the join line would show it.
- Not shown: that a handoff causes the check, or the flagging. Still one case for the flagging.

**Decision:**
- The record is corrected (`CLAUDE.md`, `docs/features.md`, the 1.42.1 release notes). No code changed.
- The hold merged in PR #318 is known to prevent a check that names the wrong account. It is not known to prevent a wrong sign-in. It costs every user the stop-one-start-another flow.
- After run 1 the recommendation was to take the hold out. That was made on one run and is withdrawn.
- What 1.42.1 ships is the owner's ruling. The two live options: keep the hold and reword it to what is known, or replace it with a line on an adopted launch that says which account Roblox is checking. The second needs the challenged case settled first.

**What would reopen it:** a join line that names the tray client's earlier account.

### 2026-12-03 — The name on the check is the identity the handed-off client already held; the hold stays

**Context:**
- After the two settling runs the owner kept using Store 1.42.0 and saw the names cross again: "it's still trying to cross-sign in as well. We have to fix this."
- 15:31:46 PapasbbBri's game was dropped by Roblox (a run of 403s, then a refused `join-game`) and left a tray client.
- 15:32:35 CECPapa was launched and handed to it. 15:33:53 ItsJustEstePapa was launched and handed to the client that launch left. Both were refused at the join and shown the check.

**What RoRoRo's own log shows:**
- Every launch logs `appStorage.json identity stamped: <launching account> (was <previous identity>)`. The `was` value is what Roblox's clients had stored before the stamp.
- 15:04:24, ItsJustEste launched: `was CECPapa`. The check came up under "CECPapa: 13+" (captured).
- 15:33:53, ItsJustEstePapa launched: `was ItsJustEstePapa`. The check came up under "ItsJustEstePapa: 13+" (captured).
- 08:49, ItsJustEstePapa launched: the check showed PapasbbBri (seen, not captured; no stamp line read).
- After each stamp the defender logged drift back to the `was` name. The already-running client keeps writing the identity it holds.

**The mechanism:**
- Roblox draws the name on its check from the stored identity a client loaded when it started (`Username`, `DisplayName`, `UserId` in `appStorage.json`). This was measured for v1.4.2.
- `AppStorageDefender` stamps the file at every launch, so a client that starts after the stamp reads the right name.
- A launch handed to a tray client lands in a client that started before the stamp. It keeps the earlier name. The stamp cannot reach it.
- That is the v1.4.2 cross-branding bug, back through the #309 handoff. The #309 entry named this as what would revisit it.

**What is and is not shown:**
- Shown: the wrong name on the check, and where the name comes from.
- Shown: unchallenged, a handed-off launch joins as the account launched (run 1).
- Not shown: who a challenged client is signed in as, and whether the wrong name is why the PC check loops.
- Not shown: that a handoff causes the check or the flagging.

**Decision:**
- The hold merged in PR #318 stays, and ships as 1.42.1. Only the account whose game left a tray client may reuse it, so a fresh client always starts after its own stamp and a reused one already holds the right name.
- Its reason is restated everywhere: it prevents a check drawn under another account's name. The earlier reason (a wrong sign-in) is not shown and is no longer claimed.
- My recommendation after run 1 to remove the hold was wrong. It rested on one unchallenged run and ignored the case the hold exists for.
- The held-launch sentence ("Roblox would have opened it as {0}") is kept as verified in six languages. It describes what the user would see. The release notes say exactly what is measured.

**Cost, unchanged:** after one account's game closes while others run, only that account can launch next, or every Roblox window has to close.

**For 1.43, not built:**
- RoRoRo's Stop closes a game gracefully, which is what leaves a tray client. Ending a client the record does not name would leave none, and "stop one, start another" would get a fresh client. Needs a live check that it does not poison the record.
- The stamp line's `was` value is a second way to predict the name a handed-off launch would get.

**What would reopen it:** a join line that names the tray client's earlier account, or a handed-off launch by the owner that comes up under another name.

### 2026-12-03 — Roblox's tray client restarts itself on a timer, and 1.42.1 holds every launch after it

**Context:**
- 21:10, Store 1.42.0 swapped for a 1.42.1 build: a Follow from PapasbbBri was held with no account named ("Roblox would have opened it as a different user").
- No game had closed. Four games were running and the tray client was one nobody's game had left.

**What Roblox's own log shows:**
- `[FLog::Systray] appRestartTimer Fired`, then `Successfully launched new process in systray mode`. The tray client starts its own replacement and exits.
- Two firings read: one 180.12 s after the tray client started, one 14400.05 s after. What sets the interval is not established.

**Why 1.42.1 holds:**
- The replacement's parent is the old tray client, not a game. `TrayOwner.Resolve` matches the parent pid to a tracked game exit, finds none, and names nobody.
- An owner that cannot be named is held, by the 1.42.1 rule. So after a timer restart every launch is held until every Roblox window closes.

**Decision:**
- 1.42.1 ships as it is. The hold is correct on what it knows; the cost is larger than the 1.42.1 entry said ("only that account can launch next" becomes "no account can").
- It goes into the 1.42.1 known issues, and is the reason for 1.42.2 (next two entries).

**What would reopen it:** a way to read which name a timer-restarted tray client loaded. The stamp line's `was` value and the stored file at the restart moment are the two candidates; neither is measured.

### 2026-12-03 — A tray client can be replaced without #309: start a fresh one, wait for Roblox's record to name it

**Context:**
- #309: ending the tray client Roblox's record names, while other clients run, makes every later launch die in about 3 s. That is why 1.42.1 holds instead of ending it.
- The timer restart above is Roblox replacing its own tray client with other clients running, and launches survive it. The question was whether RoRoRo can do the same.

**Measured live, with four or five games running (owner's word for each run):**
- 21:09:47, by hand: `RobloxPlayerBeta.exe --launch-to-tray` from the same install. 21:09:52 Roblox's record (`Local\<exe path>.shm`) named the new pid, with a live window. 5 s.
- 21:33:19, from the launch path (spike build), PapasbbBri: fresh pid 61520 started with the stored name PapasbbBri; the record named it at 21:33:23 (3.7 s); the old one, 55848, was then ended as a tray client the record does not name; the launcher handed off at 21:33:28 and the fresh client was adopted. The join line reads `userid:6069470372`, which is PapasbbBri. No check came up in the PC client. Presence read InGame.
- 21:49:39, CECPapa: fresh 59368, old 60204, record in 3.7 s, adopted 21:49:48.
- Three launches after the first swap each started a client. None showed the #309 crash.

**What is and is not shown:**
- Shown: the record moves to a fresh tray client within seconds, the old one can then be ended, and later launches still start.
- Shown, once: a swapped launch joined as the account launched.
- Not shown: the name on a human check after a swap. None was displayed on a swapped launch. CECPapa's join was refused by Roblox (403 on `play-with-user`, the check page loaded and never drew); ItsJustEstePapa's two launches in the same ten minutes took the other two paths (fresh client, own tray client) and got the same refusal, so the refusal is not tied to the swap.
- Not shown: two launches at once, the packaged build, a Roblox update day.

**Decision:** build it properly (next entry). The spike is thrown away.

**What would reopen it:** a launch after a swap that dies in seconds with `SingleInstanceGuard` in Roblox's log, or a check on a swapped launch drawn under another account's name.

### 2026-12-03 — 1.42.2: replace the tray client instead of holding the launch

**Decision:**
- The owner path is unchanged. The account whose game left a tray client still launches into it.
- For anyone else, and for a tray client with no nameable owner, the launch no longer stops at the hold. `TraySwapper` starts a fresh tray client after this launch's identity stamp, waits up to 20 s for Roblox's record to name it with a live window, and the ordinary pre-launch clear then ends the old one and must report the fresh one as the handoff target. The launch goes into the fresh client and is adopted as before.
- Any doubt falls back to the 1.42.1 hold: the install path unreadable, the stored name not the launching account's after 2 s, the fresh client not starting, the record not taken, the clear naming something else, no user id on the account (so no stamp), or a throw.
- `TraySwapper` only starts and waits. Ending a process stays with `TrayHandoff`'s rule (a tray client the record does not name).
- One handoff at a time. A launch waits up to 60 s for the handoff before it (`_handoffGate`); the gate is given back when the handoff is adopted, when the launcher did not hand off, when the launch never started, or after the pending-handoff lifetime. A launch that gave up waiting still never takes a tray client another launch is on its way into (`_handoffsInFlight`); it is held.

**Why not the alternatives:**
- Always swap, owner included: more process starts for a case with no observed wrong name. Left for later if a wrong name is ever seen on the owner path.
- End the recorded tray client: #309.
- Keep the hold and add a "close everything" button: does not remove the cost, and the timer restart makes the cost routine.

**Cost:** a non-owner launch takes about 4 s longer. A second launch behind a handoff waits for it.

**Tests:** `TraySwapperTests` (10), `TraySwapLaunchTests` (15), `TraySwapWiringTests` (the real graph registers `ITraySwapper` and the view model's ctor takes it). Each guard was watched red first; the stored-name guard was also broken on purpose and seen to fail.

**Owed before a release:** a live run of this build (a non-owner launch, two launches back to back, a swap that fails and falls back), on the owner's word; the same on the packaged build.

**What would reopen it:** either line under the entry above.

### 2026-12-03 — The test suite wrote fixture names into Roblox's real stored-identity file

**Found while writing the 1.42.2 tests:**
- A launch through `MainViewModel` builds an `AppStorageDefender` on its default path. In the test host that default was Roblox's real `appStorage.json`.
- So every launch test stamped its fixture account's name into the file the real clients read. RoRoRo's real log has the trace: `identity stamped: … (was Alt)` eight times on 2026-11-26 and 2026-11-30, `(was AltFollower)` twice on 2026-11-28 and 2026-11-30. Those are fixture names; no saved account has them.

**Decision:**
- `AppStorageDefender.PathOverride`, set by a module initializer in the test assembly (`AppStorageTestIsolation`) to a temp file, before any test runs. `DefaultPath` is the override when set, else the real path.
- `MainViewModel.AppStoragePath` so a launch test can point at its own copy and assert on it.
- `AppStorageIsolationTests` (3): the test host does not point at the real file; the real path is still the real path; a launch stamps the view model's own path.
- The red for the view-model test was only run after the override was green, because running it red would itself have written to the real file.

**What is not established:** whether a suite run changed any reading on 2026-12-03. The `was` values cited in that day's entries are real account names (CECPapa, ItsJustEstePapa), not fixture names, which is against it; the timing of suite runs against those launches was not checked.

**Audit of the other writers, same day:** the fence's list of Roblox-folder sites (`AppDataRootFenceTests.RobloxFolderSites`) has three that write. `AppStorageDefender` is the one fixed here. `ClientAppSettingsWriter` and `GlobalBasicSettingsWriter` reach their real default paths only through the constructors that take no root, which only `App.ConfigureServices` uses; every test builds them on a temp root or passes a fake, and the tests that resolve the real graph never call a write. Every `RobloxInstanceStopper` in the tests has a fake probe. Nothing else found.

### 2026-12-04 — Two days of refused joins: what was measured, the way out, and where it is written for users

**Context:**
- 2026-12-03 evening to 2026-12-04 midday, eight accounts on one PC, RoRoRo on the PR #321 build from 22:55 on 12-03.
- The owner asked that everything learned about avoiding and clearing these locks be recorded, and offered as help to people who are stuck.

**What Roblox did, by account:**
- Challenged at some point: PapasbbBri, CECPapa, ItsJustEstePapa, ItsJustEste. Never challenged: estehernandez, CElCPapa, ItsjustesteAgain, ELeonDog.
- 12-03 21:44 to 23:10: ItsJustEstePapa, CECPapa and ItsJustEste were each refused at the join (403), shown the check, and refused again 1 to 11 s later. The three launches covered a fresh client, the account's own tray client, and a swapped tray client.
- The owner's phone would not pass the check for those three that evening: the hold spun and asked again. PapasbbBri passed on the phone after a "suspicious activity" step, which is a live picture of the person.
- 12-04 07:45 to 08:08: the three passed the phone check on the first try (join a game, hold). 8 to 10 hours after the last refusal. Nothing changed on RoRoRo's side.
- 12-04 08:46 to 09:47, from a clean start after a reboot: seven launches into fresh clients joined, each join line naming the launching account's own user id. PapasbbBri was refused at 09:11 in a brand-new client with no tray client anywhere (403 on `join-private-game`, check up for 63 s, refused again); the owner cleared it on the phone and it was in at 09:26 through its own tray client.
- 12-04 11:08 and 11:09: ItsJustEste and ItsJustEstePapa, in game since 09:45 and 09:44, were challenged inside the running client. The client's own `join-game` request (the game moving the player to another server) got a 403 and the check was displayed. Nobody answered. The game kept asking to teleport (`TeleportInitFailedEvent`, nine times each, "the previous teleport is in processing"). Roblox disconnected both at 11:30 (disconnect reason 278), 21 and 22 minutes after the check came up. RoRoRo launched nothing in that window; presence read Offline from 11:30.
- ELeonDog's client made the same kind of move at 11:40 and it went through, with its own user id on both join lines.

**What this shows:**
- The challenge is between Roblox and the account. It came up on every launch path, on a first launch after a reboot, and inside a session RoRoRo was not touching.
- A launch into a refused account is refused again within about a minute. Five of five.
- Passing the check in the Roblox mobile app clears the account for the PC. When the phone check loops too, it passed after a wait of 8 to 10 hours.
- An account that was cleared can be challenged again the same day.

**What is not shown:**
- Why Roblox picks those four accounts.
- That accounts collide. The owner raised it for the 11:08 pair. Every join line read names the launching account's own user id, and the pair were challenged 88 s apart while doing the same move in the same game. A refused request does not log which account it carried, so this is not ruled out.
- Whether repeated launches lengthen a flag, the shortest wait that works, and whether passing the check on the phone rescues a session already showing it on the PC.

**Decision:**
- `docs/support/roblox-human-check.md` is rewritten around this: stop launching, phone, wait if the phone refuses, then launch. It adds the mid-session case and says plainly what is not known.
- A `known-issues.json` entry (`human-check-loop-2026-12`, with a notice) carries the short version into the app and links to that page. It reaches users through the compat workflow, with no binary release.
- No code change for the lock itself. RoRoRo cannot stop Roblox challenging a join the game makes, and it does not press the check (the macro wall).

**For 1.43, not built: tell the user a check is waiting.**
- The 11:08 checks sat unanswered for 21 minutes and cost both sessions. Roblox's client log has the line when the check is drawn (`challengeDisplayed`), and RoRoRo already reads that log for the stale tray handoff.
- Proposal: watch each tracked client's log for it; mark the row ("Roblox is asking this account to prove it's human") and send the phone alert. Observe only.
- Needs first: whether the line is reliable enough across Roblox versions to alert on, and a known-answer check that it does not fire on other pages.

**What would reopen it:** a join line that names another account's user id, or a challenged launch that passes on the PC.

### 2026-12-05 — The refused accounts: what separates them, what does not, and a rest test

**Context:**
- A day and a half more of reading after the entry above: five accounts' Roblox settings, eight days of RoRoRo's log, the Roblox client logs across Pet Sim's timed reloads, and the auto-rejoin code. Detail and tables: `docs/investigations/2026-12-04-human-check-ledger.md`.

**What was measured:**
- **No Roblox account setting separates the two groups.** Phone, email, ID check, two-step verification, third-party apps and the devices list were read on three refused and two healthy accounts. Every attribute either differs inside the refused group or appears on a healthy account.
- **A refused background read marks exactly the refused accounts.** In eight log days the account facts check came back 403 139 times across 7,732 reads, every one on the four refused accounts, none on the healthy four. The first 403 led each account's first human check by hours (about 6 h and 16 h on the two that could be timed). On 12-04 there was no 403 at all and all four were still challenged on joins, so a clean background read does not mean joins are clean.
- **The refused accounts run on newer saved sign-ins, as a result.** Re-authenticate is offered only on an expired or refused row, and the 403s came first. One healthy account rode out 30 hours of 401s without being signed in again and came back on the same sign-in.
- **A Pet Sim reload reuses the sign-in and asks for a fresh join on each hop,** from the client's own session, with RoRoRo not in the path. Reloads that line up across accounts do not pick who is refused: in three mixed batches on 12-04 the refused account got the check and the healthy one beside it passed.
- **Auto-rejoin never acted on this PC.** By design it would relaunch an account sitting at the check up to three times an hour, then turn itself off.
- **The "Roblox Unknown App" entry in an account's devices list is RoRoRo's saved sign-in** (`RORORO/<version>`), shown without the Trusted badge on refused and healthy accounts alike.

**Corrections to earlier readings in this investigation:**
- "The phone pass clears the account for the PC" (entry above) is too strong. On 12-04 a phone pass bought one PC join and the check came back at the next server move. The support page now says the phone gets the account back in and it may be asked again.
- Sign-in recency was briefly read as a possible cause. The order of events rules that reading out as stated: the refusals came before the re-sign-ins.

**Decision:**
- **The support page takes four additions,** approved by the owner on 12-05: the owner's phone tells (marked as seen, not a rule), a tip to turn off "Rejoin if it drops out" for an account being checked, a line that it is not an account setting, and the softened phone sentence.
- **A rest test runs before any 1.43 spec.** PapasbbBri and ItsJustEste get no join of any kind until 12-06 17:00 at the earliest; ItsJustEstePapa and CECPapa stay in normal use. The arms are not matched (the benched pair was flagged later and less), which the ledger states as a limit. Protocol and the readings written in advance are in the ledger.
- **The per-account settings table stays out of the repository.** Which of a person's accounts has a phone or two-step verification is not for a public repo. The ledger carries the comparison and its conclusion.

**For 1.43, not built:**
- Read the check from the tracked client's log (`challengeDisplayed`) and feed that one signal to the row mark and phone alert, an immediate auto-rejoin pause for that account, and a hold on further launches of it. The gate that exists since 12-01 watches only RoRoRo's background reads, which were clean while joins were being challenged.
- A Rest state for an account, if the rest test supports it.
- Review the refused row's "Sign in again" wording: signing in again clears RoRoRo's refused mark, and nothing measured says it clears the check.

**What would reopen it:** a 403 on the facts check for a healthy account, a setting that does split the groups on the three accounts not read, or a benched account that comes back clean while the in-use pair is still challenged.

### 2026-12-05 — 1.42.2 release materials: what the copy claims, and a correction to how 1.42.1's reviewer steps read

**Context:**
- 1.42.1 went live on both channels on 2026-12-05. 1.42.2 is the tray swap alone (PR #321, the 2026-12-03 design entry above).
- Shipped source against `v1.42.1.0`: four files (`TraySwapper.cs` new, `MainViewModel.cs`, `AppStorageDefender.cs`, `App.xaml.cs`). No string, manifest, proto or NativeMethods change.

**What the copy says, and from what:**
- "About four seconds longer." RoRoRo's log, owner's PC, a dev build of `fix/tray-swap`: six launches got a fresh tray client between 2026-12-03 23:10 and 2026-12-05 09:18, across five accounts. Roblox's record named the fresh client 3.7 to 4.2 s after the launch line, and the launch was adopted 9.4 to 10.3 s after it. An ordinary handoff in the same log is adopted 5.5 to 6.1 s after the launch line.
- All six went through. One owner-path adoption, no held launch and no failed swap in that span. None was staged.
- The first What's new bullet is "Changed", not "Fixed". The hold was 1.42.1's fix and did what it said; the timer restart is the one thing 1.42.1 got wrong in use, and that bullet is "Fixed".
- Said as not seen live: two launches racing for one tray client, a swap that fails, the packaged build, a Roblox update day.

**Correction, found while writing the reviewer's steps:**
- The v1.42.1.0 letter told the reviewer to sign in two accounts, stop both, and launch the first to see the hold. That would not have shown it. `TrayHandoff.PlanCore` reports a handoff target only while some other Roblox client is running (`othersRemain`); with two accounts both stopped, only idle tray clients are left, the pre-launch clear ends them all, and the next launch starts fresh.
- The 2026-12-03 live pass those steps were written from had other games running.
- The v1.42.1.0 letter is left as it shipped. The v1.42.2.0 letter uses three accounts (stop two, leave one running) and says "it opens", because which stopped account's tray client the record names was measured once.

**Decision:**
- Release docs on `docs/release-1.42.2`, stacked on `fix/tray-swap`, so #321 stays the code change.
- The version stamp, the tag and the builds wait for the merge and the owner's word, as in 1.42.1.
- One non-owner launch on the Store build after certification, before the GitHub release is published; the release notes' "measured on a development build" item is rewritten with the result.

**What would reopen it:** a reviewer question about the 1.42.1 steps, or a swapped launch on the packaged build that is held or dies.

### 2026-12-06 — Localization wave 2: Turkish and Indonesian

**Context:**
- Partner Center's installs-by-country export read 2,155 installs in 100 countries on 2026-09-21 and 10,186 in 142 on 2026-12-06. Indonesia went 19 to 193 (10.2x) and Turkey 12 to 119 (9.9x): the two fastest-growing markets of any size, both on an English-only UI. The wave-1 languages lead the share gains (Russia +3.0 points, Brazil +1.7, Poland +1.2), which is a correlation and not a measured cause.
- The owner picked Turkish and Indonesian as the next two on 2026-12-06. September's notes had Vietnamese and Traditional Chinese as the next signals; they are passed over for now, not ruled out.

**Decision:**
- Two new catalogs, `ui-tr.json` and `ui-id.json`, 1,294 keys each, and their generated satellites. Both languages are in `UiCulture.Candidates` and in the manifest, which stays honest because each satellite ships.
- Register is informal (sen, kamu), matching the shipped du and tú. Product nouns stay English, as in wave 1.
- Indonesian gets its own plural rule: `Plurals.Category` returns `other` for every count (CLDR), instead of falling into the English one/other default. Turkish is one/other.
- Translated by two translators per language on halves of the catalog from one glossary, then one adversarial reviewer per language reading the whole catalog. The reviewers changed 172 Turkish and 162 Indonesian strings; 29 and 27 of those were wrong meanings (an Indonesian "main account cleared" that read as "main account deleted", a Turkish "dashboard" that was the word for the Windows clipboard).
- The render-fit tests now run in nine languages. Turkish fit as translated. Indonesian needed three shortenings: the Library's Last played header, the empty-state hint, and Launch As on the row, which is "Luncurkan" (the three strings that name the button were changed with it).

**What was not done, and why:**
- The translation verifier did not review these strings. The local verifier ingested the slice and judged nothing, and a three-string Spanish control also judged nothing, so the cause is the verifier's state and not the language; it was not found. The cloud verifier reads a pushed URL. Run it on a slice once the branch is pushed.
- No native speaker has read either catalog. The reviewers left open: Discord's and Roblox's own menu names in each language, Turkish "Hesapla başlat" for Launch As ("hesapla" also means "calculate"), and several Welcome-tour sentence fragments that should be read on screen.
- Store listing copy is not translated. A new listing language needs screenshots, and listing images are frozen until the variant B experiment ends on 2027-02-20. The English short description says "7 languages" and the features list says six; both change when this ships.
- `MarketingFrameTests` and the capture scripts still name seven languages. They produce listing images.

**Found on the way:**
- Turkish and Indonesian abbreviate March as "Mar", and Indonesian abbreviates November as "Nov": the same letters as English. The existing "not in English" date assertions cannot prove anything for them, so the new month-and-year test probes December ("Ara", "Des").
- `lint-translations.py --selftest` hardcoded one clean word per language and would have failed for any new culture. It now reads the first accepted form from the load-bearing-terms table.
- `LanguageNotice_Body` says "Settings › Appearance" in English and the six wave-1 languages, and the nav item has been "Language and Appearance" since it was renamed. Turkish and Indonesian name the real label. The other seven are left as they are.
- Dotted-I audit of App and Core: no bare `ToUpper()` or `ToLower()`. Two sites uppercase avatar initials with the current culture on purpose. Nothing changed.

**What would reopen it:** a native reader's corrections (edit `ui-<culture>.json`, regenerate), no share movement in Turkey or Indonesia two release cycles after it ships, or a label that clips on screen that the fit tests did not render.

### 2026-12-06 — Wave 2 verified at app scale; Turkish and Indonesian become listing languages

**Context:** The wave 2 entry above shipped to the branch with no verifier pass and the listing untouched. The owner's word the same day: verifier first, then a list for native speakers, then the listing and its screenshots ("Let's do it all").

**Decision:**

- **The cloud translation verifier judged both catalogs whole**: 2,588 pairs at `034cf3d`. Turkish 1,266 approved, 28 flagged. Indonesian 1,261 approved, 33 flagged. Four fixes taken: the Turkish trademark line names endorsed, supported and sponsored; Turkish "Auto-rejoin pauses for an account" had lost "for an account"; Indonesian "Launch multiple finished" was an imperative calque; the Indonesian squad fallback line had lost "fallback".
- **57 flags overruled, each for a stated reason.** 47 are the verifier's rule 3 (UI names stay English), which does not hold for a localized app: a script confirmed every quoted label equals the shipped label in the same catalog. The rest are Welcome-tour fragments judged outside their composed sentence, two Indonesian labels shortened for fit (`MainWindow_LaunchAs`, `MainWindow_AddGamesFromToolsGames`; German drops the same verb), and "Ikut batch", which says what the dot does. Every overruled judgment call is on the native-speaker lists.
- **Native-speaker lists**: `docs/store/translations/native-check-tr.md` and `native-check-id.md`, written for a player, not a developer. Nineteen and twenty-two numbered items.
- **Turkish and Indonesian become Store listing languages with the release that ships them.** `listing-copy-tr.md` and `listing-copy-id.md` are drafted from the English sheet. The seven existing sheets say nine languages; a banner in each says those lines are true only from that release.
- **The language feature entry drops "screens and messages alike" in every language** so nine names fit in 200 characters.
- **Screenshots: six of ten per language now.** Frames 01 to 04 are harness renders; 05 and 10 carry over from English. Frames 06 to 09 are live captures and are owed (`docs/store/screenshots/README.md`). `MarketingFrameTests` gained `RORORO_MARKETING_CULTURES` so adding a language does not rewrite the frames other listings ship.

**How the verifier runs at this size:** ingest the raw GitHub URL of `docs/store/ui-translations.json` at a pushed commit, then call the review one language at a time until it reports done. Each call stops on a budget and skips what is judged (four rounds for Turkish, three for Indonesian). The first call returned a gateway 502 and had still judged 382 pairs; read the status before treating a failed call as a failed run.

**Not known:** whether Partner Center treats a new language's screenshots as a change to the running product page experiment (variant B, to 2027-02-20). Microsoft's page speaks of changing the original listing's logo or screenshots. The owner ruled to make them; the submission is a later step on his word.

**What would reopen it:** a native reader's answers, the experiment page refusing or flagging the new-language set, or a nine-language line reaching the Store before the release that makes it true.

### 2026-12-06 — A follow launch is a flag on its history row, and the streak tile's sub line wraps

**Context:** Both were found on the live Turkish History capture taken for the wave 2 listing frames the same day. Every older follow row read "Following a friend" in English, and the day-streak tile's sub line was cut mid-number ("169h 35m"). The listing frame was replaced by a harness render; these are the two defects under it. The owner's word: "Should we go ahead and fix the two product fixes?"

**Decision:**

- **`LaunchSession` gains `IsFollow` (optional, default false, written to `session-history.json` as `isFollow`).** A follow launch now writes no game name and sets the flag. Since v1.36 it wrote `Loc.Get("Shell_History_FollowingAFriend")` into `GameName`: UI text on disk, fixed in the language of the day it was written.
- **`App/History/SessionGameLabel` words the row at display time.** A follow row with no name reads the label in the current language; a follow row that learned its game from presence reads the game; everything else is unchanged. The History page uses it for the row's detail line and for the name a screen reader hears.
- **Rows already on disk are recognised by their stored text**, matched exactly against the label in each of the nine shipped catalogs. No migration and no rewrite of the file. `git log -G` on the key shows two commits, the one that added it and the wave 2 commit: no translation of it has ever been reworded, so the nine current strings are every value that was ever written.
- **The streak tile's sub line wraps** (`TextWrapping="Wrap"`). The three tiles share a `UniformGrid` row and grow together. Trimming was rejected: the line carries two facts, and an ellipsis hides the second.

**Measured:** with a 169-hour session and a best streak above the current one, the sub line needed 189 to 245 DIP in the nine languages. The tile's inner width is 160 DIP at the narrowest page the shell allows (window 800 wide, less its margins and the rail: measured in the test) and about 200 at the default window size (920; worked out from the same margins, not measured). So before the fix it was cut in all nine languages at the minimum, and at the default in seven: English (197) and Indonesian (189) fit. The live Turkish capture that showed the cut was a default-size window, and Turkish needs 202. Wrapped, it is two lines in every language at the minimum width.

**Side effect, wanted:** the stats store no longer receives the label as a game's name. `StatsRecordingSessionHistoryStore.UpdateGameAsync` passes `gameName ?? row.GameName`, so a follow row whose presence gave a place without a name used to record "Following a friend" as that place's last known name. New rows pass null there. Places already recorded that way are left as they are.

**Costs accepted:**
- A real game named exactly "Following a friend", or one of its eight translations, is shown translated.
- A translation of the key that is reworded later needs its old wording added to `SessionGameLabel`, or rows written under the old wording show that old text.
- A build older than the flag drops it when it rewrites the file, so such a row reads "(unknown game)" from then on. Only a downgrade does that.
- The account panel's "last played" and its Recent entries still read `GameName` directly. They consider only rows with a place or a private server, so a legacy follow row that learned a place but no name can still show the stored label there. Left alone. A new row in the same state has no name, and those readers already fall back to the game's cached name.

**Found on the way:**
- The render harness lays content out at its desired size, measured unconstrained, after it raises `Loaded`. A fit test on a page built from `OnLoaded` therefore sees every container exactly as wide as its text. `HistoryStreakCaptionFitTests` first ran green-shaped for that reason (nine tiles within a pixel of their captions) and now lays the page out at the shell's page width before it measures.
- The History page's code-built text (rows, stats captions) is not re-worded by a live language switch until the page reloads. Not changed here.

**Tests:** `SessionGameLabelTests` (seven), `HistoryFollowRowRenderTests` (the page in Turkish over an old row, a new row and an ordinary game), `HistoryStreakCaptionFitTests` (nine languages at the minimum page width, measured against the tile, with a floor that at least one language needs the second line), two store tests, and the launch test now asserts the flag and a null name. The eight tests that describe changed behaviour were run against the unfixed code first and failed. The two guards that an ordinary name is left alone passed there, as they should, and the two store tests cannot run without the field.

**What would reopen it:** a reworded translation of the follow label, a fourth fact added to the streak line (three lines in a tile is where this layout stops working), or a reader of `GameName` that shows a legacy label somewhere the History page does not.

### 2026-12-06 — The gap inside a formatted duration is a no-break space

**Context:** once the streak tile's sub line wrapped (the entry above), the live Turkish History page broke it inside the number: "169h" ended the first line and "35m" started the second. Whole, but it reads as two facts.

**Decision:** `SessionStatsPresenter.FormatUptime` joins the hours and the minutes with U+00A0. A line breaker treats it as glue, so the duration moves to the next line in one piece. One formatter, so the total-uptime tile and the leaderboard rows get the same string.

**Measured:** with an ordinary space, every one of the nine languages splits the duration across a band of 24 to 25 DIP of tile width, just under the width the whole line needs (English 173 to 196, Indonesian 165 to 189, Turkish 178 to 202, French 221 to 244). The live Turkish frame, at the default window size, sat in its band. At the narrowest page (160 DIP tile) no language is in its band, which is why the first version of the check, run only at that width, could not fail. With the no-break space: zero split widths in all nine, and each line measures the same width as before.

**Costs accepted:** the string now holds a character a plain-text search for "3h 5m" will not match. Nothing parses or compares it.

**Tests:** `HistoryStreakCaptionFitTests` sweeps tile widths from the narrowest to one line and reads which line each half of the duration lands on, with a control that lays the same caption out with an ordinary space and must split in every language, and a check that the copy it reads positions from is the same height as the real caption. `SessionStatsPresenterTests` pins the character. Both failed on the unfixed formatter.

**What would reopen it:** a second place that formats a duration by hand instead of calling `FormatUptime`, or a localized duration format (the "h" and "m" are not translated; that is on the Turkish and Indonesian native-check lists).

**Correction, same day:** a second formatter already exists. `SessionHistoryPage.FormatDuration` writes a history row's right-hand label and its automation name with an ordinary space. It was left alone: that label is a single-line, no-wrap text block, so it has no line break to split across. If the label is ever allowed to wrap, it calls `FormatUptime`.

### 2026-12-06 — 1.42.2 on the Store build: the tray swap checked, and a restart that ends the tray client

**Context:** the 1.42.2 tray swap (`TraySwapper`) had been measured on dev builds only. The release notes held the GitHub release until one non-owner launch ran on the packaged build.

**Measured, Store build 1.42.2.0+929341e, owner's PC, launches asked for through the plugin host:**
- With no game running, a launch ended all four idle tray clients and started fresh (21:50:21). No swap is needed there, and none ran.
- With one game up and a tray client another account's game had left: launch line 21:52:16.239, the recorded tray client kept, Roblox's record naming the fresh client at 21:52:19.975 (3.7 s), the old one ended, adoption at 21:52:25.361 (9.1 s). The window showed the game with no human check. Dev builds: 3.7 to 4.2 s and 9.4 to 10.3 s.
- The next launch (21:53:21) started as an ordinary one and reached the game.

One swap. The direct download has not been run.

**Gotcha found on the way:** the Store update that installed 1.42.2 landed with four games open. Windows restarted RoRoRo, startup took the unattended path added for #255 in v1.35 (`LeftoverDisposition.ContinueUnattended` → `ClearLeftoverStrays` → `RobloxInstanceStopper.StopWindowless`), and that ended the one windowless Roblox client. Thirty seconds later the sweeper logged the #309 stale-record warning: Roblox's record named a pid that was not running, with four clients holding the install. `StopWindowless` ends every windowless client and reads no tray record; the rule "keep the tray client the record names while anything else runs" lives only in the `Plan` / `TrayHandoff` path behind `StopIdleTrayClients` and `ClearIdleTrayClientsForLaunch`. The leftover dialog's "Clear strays" button calls the same method.

**What is not established:** the log does not name the pid `StopWindowless` ended (it was the only windowless client, and the record had named it for two minutes). No launch was tried while the warning stood, so the crash it predicts rests on the 1.42 measurements, not on tonight. "Clear strays" with games open has not been seen live.

**Decision:** not a reason to hold 1.42.2's GitHub release. The Store build already carries the path, and the direct download applies updates at exit. It goes in 1.42.2's known issues, and the fix is the first 1.43 item: with another client running, the startup clean-up keeps the tray client the record names.

**What would reopen it:** a field report of launches crashing after a Store update on a build with the fix, or a second caller of `StopWindowless` that runs while games are up.

### 2026-12-06 — The startup clean-up keeps the tray client Roblox's record names

**Context:** the entry above. `StopWindowless` ended every windowless Roblox client. With games open, one of those can be the tray client Roblox's record names, and ending it sets every later launch to crash until the games close (#309). It is called on a restart by Windows (#255, since v1.35) and by the leftover dialog's "Clear strays".

**Decision:** `StopWindowless` plans through `TrayHandoff.PlanWindowlessClear`. With no windowed client running it ends every windowless client and reads no record, as before. With one running, it ends a windowless client only when its install's record can be read and does not name it:
- record absent: ended.
- record names another pid: ended.
- record names it, or cannot be read: kept.
- no command line, so no install to read a record for: kept.
- its install has no windowed client and no client of unknown install is running: ended without a read, because every holder of that record goes with it.

**Why a second planner and not the sweeper's:** `TrayHandoff.Plan` only ever considers idle tray clients (`--launch-to-tray`, untracked). The clean-up's candidates are wider: anything windowless. Widening the sweeper's filter would have loosened the rule that protects a launch still loading. The two planners share the record types and the per-install reading.

**Costs accepted:** a stray can stay where it used to be cleared (the recorded one, or any windowless client when the record cannot be read). It costs memory until the games close or the sweeper judges it. "Clear strays" can now clear fewer than the dialog counted; its text promises no number.

**The log:** the clean-up now writes what the record said, each pid it ended and each pid it kept. On 2026-12-06 it wrote "signalled 1/1" and the pid had to be inferred. It does not touch the sweeper's stale notice.

**Tests:** `StopWindowlessTrayRecordTests`, 11. Eight failed on the unfixed code, the 2026-12-06 case among them. The stale-notice one passed before the fix, so it was checked the other way: with the guard removed it fails. Two older mixed-set tests in `RobloxInstanceStopperTests` now state that no record exists.

**Not done:** the live run. The bug was seen on a Store update, which a dev build cannot reproduce; the nearest run is a dev build started the way Windows restarts it, with games open and a tray client the record names. Owed before 1.43 ships.

**What would reopen it:** launches crashing after a restart on a build with this in, or a windowless client that is not a tray client turning out to be something a start must clear.

### 2026-12-06 — A tray client does not carry its parent's name; every handed-off launch gets a fresh one

**Context:** 1.42.1 let a launch into an idle Roblox tray client only when the launching account was the one whose game had left it (`TrayOwner`: the tray client's parent pid matched to a tracked exit). 1.42.2 kept that shortcut and gave everyone else a fresh tray client (`TraySwapper`). The shortcut rested on one case, 2026-12-03, where the tray client PapasbbBri's game left showed PapasbbBri's name.

**What was seen, Store build 1.42.2, 2026-12-06 (RoRoRo's log, the owner's screenshot):**
- 23:29:26 ELeonDog launched. 23:29:29 ItsJustEstePapa launched (stamp: ItsJustEstePapa). 23:30:18 ItsjustesteAgain launched (stamp: ItsjustesteAgain, `was ItsJustEstePapa`).
- 23:30:42 ItsJustEstePapa's game closed. 23:30:56 ELeonDog's game closed and left tray client 18948 (parent: ELeonDog's game).
- 23:31:03 ELeonDog launched again. The stamp line read `was ItsJustEstePapa`, though RoRoRo's last stamp was ItsjustesteAgain: a Roblox client had written ItsJustEstePapa back in between. The launch went straight to 18948, "left by this account's own game". 23:31:07 the defender re-stamped a drift from ItsJustEstePapa. The window titled ELeonDog showed Roblox's human check under "ItsJustEstePapa: 13+".
- 23:35:25, after the owner cleared the check on his phone: ELeonDog launched again, into tray client 77720, which 18948 had started. The stamp line again read `was ItsJustEstePapa`, and the defender again re-stamped a drift from it four seconds later. ItsJustEstePapa's own game and tray client had been gone since 23:31.

**Reading, from timing only:** a Roblox client writes the name it loaded back into the stored identity (`appStorage.json`), and a tray client loads whatever the file holds when it starts. That is the last name any client wrote, not the account whose game is its parent. Once wrong, the name carries itself forward: each relaunch of that account into its own tray client inherits it. Where 18948 read its name was not observed in Roblox's own log.

**Not established, and not changed by this:** whether the name on the check says anything about the sign-in. Both launches were dispatched with ELeonDog's own user id; the three 2026-12-03 entries stand.

**Decision:** no launch runs in a tray client that started before its own stamp. The owner shortcut is removed: every launch Roblox would hand to a tray client gets a fresh one through `TraySwapper`, the same path a non-owner has taken since 1.42.2. `TrayOwner.Resolve` stays, as log detail (whose game left the tray client). `TrayOwner.MayAdopt` is deleted.

**The hold stays the fallback and names nobody.** When a tray client cannot be replaced the launch is held, for every account, before a ticket is asked for. The notice used to name the account whose game left the tray client and say to launch it first. That name is not reliable and that cure no longer exists, so the unnamed wording is used ("Close every Roblox window, then launch again"). The named wording remains only for a launch that gave up waiting behind another launch already on its way into the tray client. No string changed, so no translation work.

**Costs accepted:** about four seconds on a relaunch of the same account while other games run, which is what Recycle and auto-rejoin do. With no swapper available the account whose game left the tray client is now held where it used to launch.

**Alternatives set aside:** checking the stored name against the owner when the tray client starts (RoRoRo is not told when it starts, and a client can write the file again afterwards); keeping the shortcut when no other account has launched since (the write-back above shows a running client can change the file with no launch at all).

**Tests:** nine failed on the unfixed code. `TraySwapLaunchTests`: the account's own tray client is replaced and the fresh one adopted; the owner's launch is held on each of the four swap failures; a held launch names no account; a launch that goes ahead clears the notice. `TrayHandoffTests`: with no swapper, another account's launch and the owner's launch are both held and neither names anyone; the adoption tests now run through a swap. `TrayOwnerTests` keeps the naming cases without `MayAdopt`.

**Not done:** the live run. The bug was seen on a live run, so the fix is accepted when the same run passes: several games up, close one, relaunch the same account, and the log reads "started fresh for this launch" with the stamp's name on any check Roblox shows. Owed before the release that carries it.

**What would reopen it:** a check under another account's name on a launch that got a fresh tray client; or the four seconds on Recycle turning out to matter.

### 2026-12-07 — Both 1.43 live runs passed: the fresh tray client for an account's own relaunch, and the restart that keeps the recorded tray client

**Context:** two fixes merged for 1.43 were each first seen as a bug on a live run, so each was owed the same run before the release: the wrong name on Roblox's human check when an account relaunches into the tray client its own game left (PR #335, entry above), and the Windows restart that ended the tray client Roblox's record names (PR #334, two entries above). Run on the owner's PC with real accounts, on his word, on a dev build of main (`532ab1b`, the same tree as the merge `a2a1c88`), driven through the plugin host.

**The wrong-name run, 07:55:59 CST.** `estehernandez` in a game; `PapasbbBri`'s own game had closed at 07:52 and left tray client 25356, which Roblox's record named. `PapasbbBri` relaunched. The stamp line read `was PapasbbBri`. Roblox's record named fresh tray client 32168 3.3 s after the launch line; 25356 was ended only then; the log read "goes to Roblox tray client pid 32168, started fresh for this launch in place of pid 25356 (left by the game of this account)"; adopted at 8.8 s. Roblox's client log: web login response received, `Connection accepted`, `userid:6069470372` (PapasbbBri). A capture of that window showed the game and no human check. On 1.42.2 this launch is adopted straight into 25356.

**The restart run, 07:58:39.** `PapasbbBri` in a game; `estehernandez` had been stopped a minute earlier and left tray client 44532, recorded. RoRoRo was closed with an external close and started 0.1 s later with `--restarted-by-windows`. Log: "Startup: restarted by Windows with 1 windowed client(s) open — continuing without asking", "StopWindowless: Roblox tray record … names pid 44532; 2 Roblox client(s) running", "StopWindowless: kept windowless client pid(s) 44532", "Leftover clean-up: cleared 0 windowless stray Roblox process(es)", and the game re-attached by title. The sweeper's passes at 30 s and 60 s reported the record still naming 44532 and no stale-record warning. `estehernandez` launched at 07:59:53: fresh tray client 45560 named at 3.7 s, adopted at 9.4 s, `userid:1647274201`, window captured in the game. On 1.42.2 the same start ends 44532 and the sweeper predicts a crash on every launch.

**Decision:** both fixes are accepted for 1.43. The release notes say what was and was not run: a staged restart is not a Store update, "Clear strays" with games open is tests only, and the packaged 1.43 build has not run either path.

**Three things the morning taught, none about the fixes:**

- **RoRoRo's presence is not proof a PC client joined.** The first `PapasbbBri` launch drew Roblox's human check; the owner cleared it on his phone and the account then read `InGame` from the phone's session while the PC window was closed. A PC join is confirmed from Roblox's client log (`Connection accepted`, `userid:`) or a capture of the window.
- **The `StopWindowless` kept-client line reads wrong.** It says "RoRoRo could not read that Roblox's tray record names something else" in the case where the record was read and names the kept client. The behaviour is right; the sentence is owed a tidy.
- **After a restart `TrayOwner` cannot name whose game left a tray client** (the exit history is gone), so the launch line read "left by the game of an account RoRoRo cannot name". It is log detail only since PR #335, and the launch was replaced like any other.

**What would reopen it:** a check under another account's name on a launch the log says started fresh; a stale-record warning after a restart with a game open on 1.43.

### 2026-12-07 — Roblox's "Error Code: 403" at sign-in, PC-wide: the stored sign-in file, cleared without a restart

**Context:** the live runs above started blocked. From 07:27 CST every launch on the owner's PC ended in Roblox's own dialog, "Error Code: 403. An error was encountered during authentication. Please try again." Two accounts, one of which had played for seven hours overnight. Roblox's client log showed the same line as on 2026-12-02: `auth.roblox.com/v1/authentication-ticket/redeem` refused with 403 and a 53-byte body. Neither launch reached any handoff code. Stopped at two attempts: each is a refused sign-in on a real account.

**What the logs put in order (CST, 2026-12-07):**

- 02:26:28: connections to Roblox time out for about 35 s. All four running games log "Lost connection to the game server"; RoRoRo's presence polls fail, then read Offline.
- 02:36: RoRoRo's presence check for one account, already flagged by Roblox the evening before, starts returning 403. From 02:37:40 to 06:42 that account's client logs 1,553 refusals (403, 54-byte body) from `assetdelivery.roblox.com`. The other three clients log none.
- 06:42:56: the owner closes the four games. Each tray client Roblox starts then logs 403 (54-byte body) on `clientsettings.roblox.com/v2/user-channel`, the notifications unread count and the realtime-replay config. Tray-client logs from the evening before show none of these.
- 07:27 and 07:31: the two refused launches. So the state was in place 45 minutes before the dev build started.

**The test:** every Roblox process ended, `%LOCALAPPDATA%\Roblox\LocalStorage\RobloxCookies.dat` renamed aside, one launch. It passed sign-in at 07:43 ("Received web login response", no refusal at redeem), Roblox wrote a new file two seconds later, and the three launches after it passed sign-in too. No restart, no reinstall. On 2026-12-02 the cure was renaming the whole `%LOCALAPPDATA%\Roblox` folder and reinstalling, which removes the same file among everything else.

**Reading, inferred and not proven:** Roblox's client keeps its own stored sign-in, and it sends it along with a launch's ticket redeem. When that stored sign-in belongs to a session Roblox is refusing, every account's launch on the PC is refused. Against it: the redeem refusal's body is 53 bytes and the background refusals' are 54, so they may be different refusals; and one cure is one cure. Not established: why the stored sign-in was the flagged account's, why the outage turned a flagged account's session into a refused one, and whether a restart ever cleared this (the owner recalls one doing so).

**Decision:** no code change in 1.43. The release notes carry it as a known issue with the one cure that worked and how many times it was tried. Candidate for a later release: when a launch dies and Roblox's log shows the redeem refused, RoRoRo says what it is and offers to reset Roblox's stored sign-in, instead of leaving the user to a restart or a reinstall.

**Also seen that morning:** two of the four accounts launched after the cure drew Roblox's press-and-hold human check at the join step (`gamejoin.roblox.com/v1/join-game`, 403 with an 82-byte body), each under its own name. Cause not established. Nothing in RoRoRo can pass that check and nothing tried to.

**What would reopen it:** the same dialog on a PC where renaming the file does not clear it; a third occurrence with no flagged account involved.

### 2026-12-08 — 1.43 on the Store: two listing languages created through the API, with screenshots

**Context:** 1.43 adds Turkish and Indonesian to the app, so the Store listing gains two languages. The packet's open item 3 proposed text-only listings for both, to stay clear of the variant B product page experiment (to 2027-02-20). The owner's first word was "text-only for tr and id".

**What stopped that:** Microsoft's own page (read 2026-12-07) says a Store listing is complete only with a description and at least one screenshot, per language, uploaded separately. A text-only listing is not a thing Partner Center accepts. Put to the owner as two options, no tr/id listing or listings with screenshots, he chose the second: "We need to go ahead and do the screenshots. We need to finish it off."

**Decision:**

- **Turkish and Indonesian are full listings, ten screenshots each**, from `docs/store/screenshots/tr/` and `id/`. The ten existing listings' images and the seven trailers are not written at all, so the experiment's material is untouched. Compared after the writes: their `images` arrays and the trailers were identical, as JSON, to the published submission.
- **The whole submission went through the Store API**, from the listing console's master engine: text for twelve listings, the twenty new screenshots and both packages in one ZIP (225,968,451 bytes). No Packages page, no listing page. It is the first RoRoRo release with no hand upload. The console gained three things for it (its PR #62): a row flag that lets `apply` create a listing language, a `[media] listings` limit that names which listings' screenshots are written, and published product names carried on every write.
- **The reviewer letter is not on the submission.** Notes for certification live on a product-level page, Additional Testing Info, which the API reads as 0 characters. The owner asked for it to be posted from Chrome while he was away from the PC; the saved text matched `reviewer-letter-1.43.0.0.paste.txt` by hash after a reload.
- **Committed 2026-12-07 19:24 CST on the owner's word ("commit it"); in certification at 19:29; the public catalog served 1.43.0.0, x64 and arm64, at 21:46:55 CST on 2026-12-08.** About 26 hours 22 minutes. Submission `1152921505702631379`.

**Measured on the published listing:**

- The English product name is still the name-test value. Before the commit the pending submission read the older reserved name, and one screenshot write had been built from that read; the text was re-written in place so the last write carried the published names. After the commit the submission read the name-test value again.
- **A listing with no product name of its own publishes under the package's `DisplayName`.** The Turkish and Indonesian pages are titled "RoRoRo". Polish, Russian and Spanish show longer localized names because those were reserved and set by hand in Partner Center long ago; the API reads their name as null too.
- Both new pages serve their own description and ten screenshots.

**The packaged check and the GitHub release, 2026-12-08:** the owner chose to run the check and named the accounts. On the Store 1.43.0.0 build, with one game open and a tray client another account's game had left (Roblox's record named it), a third account's launch got a fresh tray client: the record named it 3.3 s after the stamp, the log read "started fresh for this launch in place of pid 45364", adoption came at 8.4 s, and Roblox's join line carried that account's own user id with no refused join in its log. One swap. An account's own relaunch was not run on the packaged build (dev build only, 2026-12-07): a staged check does not relaunch the account it just stopped, the rule adopted after 2026-12-06. The release notes' paragraph on which build the fresh client has run was rewritten with those numbers, the owner approved it, and the GitHub release went Latest at 22:33 CST on his word, 46 minutes after the catalog.

**Not decided:** whether Turkish and Indonesian get a longer reserved name. That is a name reservation plus a hand-made follow-up submission, and the English name is under test.

**Not known:** whether the experiment's page counts the two new languages' screenshots as a change. Nothing refused or flagged them.

**What would reopen it:** the experiment page showing the new languages as a change to variant B; a later submission's clone dropping either listing; Microsoft moving Notes for certification back onto the submission.

### 2026-12-09 — The 403 at sign-in, a third time: a restart does not clear it, the rename does again

**Context:** the Store build of 1.43, the morning after it shipped. From 07:13 CST every launch of the owner's main account ended in Roblox's "Error Code: 403" dialog. Read-only evidence was taken before anything was touched.

**What the logs put in order (CST):**

- 12-08 22:39:36: the last sign-in of the evening, ItsJustEstePapa by Follow. Roblox answered `gamejoin.roblox.com/v1/play-with-user` with 403 and an 82-byte body twice (its human check) and the client never joined; it exited at 22:42.
- 12-08 22:42 and 23:08: the last games close. The tray clients Roblox starts after them log no 403.
- 12-09 07:10:15: Windows boots.
- 07:12:44: Roblox's own login-start tray client logs 403 (54 bytes) on `clientsettings.roblox.com/v2/user-channel`. RoRoRo starts at 07:12:54, ten seconds later.
- 07:13:25, 07:13:42, 07:15:50: three launches of estehernandez. Each client logs 403 (53 bytes) on `auth.roblox.com/v1/authentication-ticket/redeem`, 0.39 to 0.53 s into its life. Two quit on their own after 6 s and 16 s; the third sat behind Roblox's dialog.
- In the same minute RoRoRo fetched that account's ticket and read its facts without error. Presence for three other accounts, ItsJustEstePapa among them, returned 403.

**What that settles:** a restart does not clear the state (the owner recalled one doing so on 12-02; this one did not), and RoRoRo's launch does not cause it (Roblox's own client was refused before RoRoRo ran). The account is good; the refusal belongs to the Roblox client on this PC.

**What RoRoRo said:** nothing. It logged three ordinary exits, `exit code 0`.

**The test, a second time (07:27, on the owner's word):** every Roblox process ended (one tray client and its crash handler; no game was running), `RobloxCookies.dat` renamed aside, one launch of estehernandez from RoRoRo. "Received web login response" at 07:27:45.423, joined at 07:27:46.126, no refusal. Roblox wrote a new file at 07:27:47. Two of two, on two days.

**Reading, still not proven:** in two of the three occurrences the last or longest-refused session in a Roblox client was a flagged account's (ELeonDog on 12-07, ItsJustEstePapa here). The state appeared between 23:08 and 07:12 with no client running, so whatever turns the stored sign-in into a refused one happens on Roblox's side.

**Decision:** build the recognition and the reset into RoRoRo as 1.43.1 (the entry below).

**What would reopen it:** a PC where the rename does not clear the refusal; a refused redeem that turns out to be about one account.

### 2026-12-09 — 1.43.1: RoRoRo recognises the refused sign-in and resets Roblox's saved sign-in, on a click or behind an opt-in

**Context:** the entry above. The owner asked for the app to fix the 403 itself, then added a direction he marked "maybe": after the one-click consent, allow the fix without consent, unless accounts are in. Spec `docs/superpowers/specs/2026-12-09-roblox-signin-reset-design.md`, run folder `docs/cart-runs/2026-12-09-roblox-signin-reset/`, branch `spec/1.43.1-signin-reset`. The owner approved the spec as drafted.

**Decision, as built (items 1 to 3 of the run list):**

- **Recognise it from Roblox's own log, never from an exit code.** A refused launch exits 0, or sits behind Roblox's dialog and does not exit at all. `RefusedSignIn` looks for one line holding both `authentication-ticket/redeem` and `status:403` in the `*_Player_*.log` files created in the launch's window (5 s before dispatch to now), read shared, at most 64 KB each. It is read 10 s after the client attaches and again at an exit under 60 s, once per launch. The three refused logs from 12-09 were 11 to 16 KB whole and carried the line 0.39 to 0.53 s in. Other 403s in the same logs (`user-channel` 54 bytes, `join-game` and `play-with-user` 82 bytes, `platform-chat-api` 141 bytes) are not this and do not match.
- **Say it is this PC.** The Roblox line reads "Roblox refused the sign-in on this PC (Error 403). Resetting Roblox's saved sign-in has fixed this." The spec's sentence also said the account is fine. `RobloxNoticeResolverTests` bars the word "account" from every `RobloxLine_*` string, so the sentence dropped it and the fence stayed as it was. The same fence bars "RoRoRo", which reworded the could-not-move sentence.
- **The reset is a rename and nothing else.** `RobloxSignInReset`: end every Roblox client (`StopAll`), wait up to 15 s for the process list to empty (a list that cannot be read counts as not empty), then `File.Move` `RobloxCookies.dat` to `RobloxCookies.dat.rororo-aside` with overwrite. The file is never opened, read, copied or deleted, and one aside is kept, not a pile. A client still running after the wait means nothing is renamed and the line says to close it.
- **The button names its cost.** With game windows open the label is "Close N Roblox windows and reset", counted from the process list. Presence is not used: its InGame can be a phone. If more windows are open at the click than the label showed, the click does nothing and the label is redrawn.
- **No loop.** After a reset the account is launched again and its log read again. Refused again: the line says the reset did not clear it and that reinstalling Roblox has, and every reset, clicked or automatic, is off until a launch passes sign-in.
- **The owner's "maybe" is a setting, off by default.** `AutoResetRobloxSignIn`: with it on, a recognised refusal runs the same reset without the click when no windowed client other than the refused launch's own is running, at most once per run of refusals. The count is taken again when the reset starts. After a clicked reset that worked, the line offers "Do this automatically next time", which turns the setting on; an automatic reset says why it ran and offers nothing. Chosen over "automatic after the first consent" because one click on a button is not a standing permission to end processes later, and a setting can be seen and turned off.
- **Record it.** `StoredSignInFile` reads whether the file exists, its size and its last-write time through `FileInfo`, and each launch logs them. The next occurrence then has the file's history without anyone opening it.
- **No launch waits on any of it.** The check runs after attach and at exit, on a background thread; `NoFeedInLaunchPathFenceTests` gained a sign-in fence with a positive control. `StoredSignInFile.cs` is the twelfth Roblox-folder site on the `AppDataRootFenceTests` allow-list.

**Translations (item 4):** the sixteen new strings were read in all eight languages on the session model and eleven wordings were changed to match each catalog's own terms (Indonesian said "proses masuk" where the catalog says "login"; German and French read as "already fixed" where the English means "has fixed this before"). The translation verifier has not judged them: the local one judges nothing, and the cloud one needs a pushed commit. **Owed before a tag.**

**Not run:**

- The built flow against a real refusal. The rename was done by hand twice (12-07, 12-09). The refused file from 12-09 is kept beside the live one as `RobloxCookies.dat.aside-20261209`; putting it back to stage the refusal is run-list item 6 and waits for the owner's word, two refused sign-ins at most.
- The automatic reset's own path through the UI dispatcher: tests replace the dispatcher.
- Anything on a packaged build (the entry below is a stand-in).
- A second PC.

**Nits carried, not fixed:** the opt-in button shares the reset button's grid cell; the Settings checkbox's failure path shows a stock `MessageBox`, copied from the feeds switch beside it; the setting is read synchronously on the check's background thread.

**What would reopen it:** a refused redeem that is about one account and not the PC (the automatic path would then close background clients for nothing); a PC where the rename does not clear it; Roblox moving or renaming the stored sign-in file; a log where the line falls past 64 KB.

### 2026-12-09 — A rename in Roblox's folder from inside the Store package happens in place (probe, a stand-in)

**Context:** MSIX redirects a packaged app's writes into its own `LocalCache` when the AppData path does not already exist (2026-10-11 entry). The reset renames a file in `%LOCALAPPDATA%\Roblox\LocalStorage`, a folder the Roblox client made. If the Store build's rename landed on a redirected copy, the reset would report success and change nothing.

**Probe:** `Invoke-CommandInDesktopPackage -PackageFamilyName 626LabsLLC.RoRoRoBlox_wz1chhb2h2v4a -AppId ROROROblox -Command cmd.exe -PreventBreakaway`, running one `ren` on a probe file. The probe folder and file were made under `%LOCALAPPDATA%` from an ordinary shell just before, so the path existed outside the package. The file was renamed in place, as listed from the ordinary shell afterwards, and no copy of the folder appeared under the package's `LocalCache`. Nothing under Roblox's or RoRoRo's folders was touched.

**What it is and is not:** `cmd.exe` inside the package's container, not RoRoRo's own process, and a probe file in a folder made minutes earlier, not Roblox's file in Roblox's folder. It agrees with the rule already measured (an existing path is written in place). The Store build's first real reset, after publication, is the measurement; the release notes say so.

**Decision:** no packaged-build code path. `File.Move` on the real path is used in every build.

**What would reopen it:** a Store-build reset that logs `Reset` while `RobloxCookies.dat` keeps its old last-write time (the per-launch file facts would show it).

### 2026-12-09 — A running game does not hold Roblox's saved sign-in file open (measured); the reset still closes every client

**Context:** the owner read the 1.43.1 copy and asked whether the reset has to close the games, or only Roblox's background client. The reset as built ends every Roblox client, because both cures by hand did (2026-12-07, 2026-12-09).

**Measured, 13:40 CST, one real game open for six hours** (pid 34444, started 07:27:43, the launch that followed the morning's cure):

- **Nobody holds `RobloxCookies.dat` open.** The Windows Restart Manager lists zero processes for it. The same call lists the game client as the one holder of its own log file, so the probe does see holders.
- **The game wrote the file once.** Created 07:27:45, last written 07:27:47, four seconds into the client's life, and not since.
- **A refused client writes it too.** The file set aside that morning was last written 07:15:58, inside the window of refused launches (07:12:44 to the cure at 07:27).

**What that shows:** a rename is not blocked by a running game, and a game in play does not put the file back.

**What it does not show:**

- Whether a rename with any client still running clears the refusal. There are no trials: both cures ended everything first.
- Whether a client writes the file when it exits.
- Whether the background client, which loaded its sign-in before the rename, would refuse a launch Roblox hands to it. That is the same shape as the tray handoff rule (a client keeps what it loaded at start), which is the reason to expect the background client has to go even if the games do not.

**State:** 1.43.1 stays as built, ending every client, the one order with trials (two of two). The cost is on the click only: the button counts the windows it will close, and the automatic setting never runs with a game open.

**What would change it:** a staged refusal (run-list item 6) cleared with a game left open, ending only the windowless clients. Then the reset ends the background client first and asks to close games only if the refusal survives.

### 2026-12-09 — The translation verifier on the sign-in reset strings: the English was the ambiguous one

**Context:** sixteen new strings in eight languages (128 pairs). The local verifier judged nothing; the cloud one reads a pushed commit, and the branch was pushed on the owner's word (PR #339).

**First run, at `2d612d4`:** 123 approve, 5 revise. Four of the five were one finding: German, Portuguese, Spanish and Turkish "add 'before'" to "Resetting Roblox's saved sign-in has fixed this." All eight translations say "before" or its like, and they are right: the line shows beside an error that is not fixed, and the sentence is about earlier times. Read without "before", it says the problem is already solved.

**Decision:** the English changed, not the translations. The Roblox line now reads "Roblox refused the sign-in on this PC (Error 403). Resetting Roblox's saved sign-in has fixed this before." (`6f0e3f9`). The earlier entry of this date quotes the line without the last word; this entry is the current wording. The two refused-state captures were rendered again.

**Second run, at `6f0e3f9`:** 126 approve, 2 revise, no flag on that line in any language.

**The finding left open, overruled:** the setting's description says "Roblox window" where the English says "Roblox game window" (flagged for Turkish in the first run, French and German in the second, approved for the rest both times). All eight languages say it that way. The button's own English says "Close 3 Roblox windows and reset", and what the code counts is clients with a window, whether or not each is in a game, so the shorter phrase is the closer one.

**What would reopen it:** a reader in any of the eight languages who takes "no Roblox window is open" to include the background client.

### 2026-12-09 — The staged live run: the built reset works on a real refusal, games need not close, and the button was hidden

**Context:** until this afternoon everything RoRoRo does about the refused sign-in was tested against fixtures, and whether the reset has to close the games had no trials. The owner gave his word for a staged run (run-list item 6): the dev build on his real data, one test account, two refused sign-ins at most, the gentle order first and the button second. Full record with times: `docs/cart-runs/2026-12-09-roblox-signin-reset/live-run.md`.

**Measured:**

- **The refusal can be staged.** Putting the morning's refused file back by rename reproduced the 403 on the ticket redeem (53-byte body) each time, for an account that had just signed in again. The file carries the state.
- **Recognition works.** Both refusals were logged 10 s after attach and the line and button read as designed ("Close 1 Roblox window and reset" with one other game open; "Reset Roblox's sign-in" with none).
- **The button's reset works.** One press: client ended, file renamed to `.rororo-aside` 545 ms after the start, relaunch signed in, "Sign-in reset worked" 10.9 s after the start.
- **Games do not have to close.** By hand: only the refused client ended, the file renamed, one game left open the whole time. The next launch signed in. One trial, and no background client was present for it.

**Found and fixed: the button was drawn under "+1 more".** The notice template defined eight grid columns and put the "more" toggle in a ninth, so WPF placed the toggle in the eighth, the sign-in buttons' cell. With a second notice true (the owner's known-issues notice) the toggle covered the reset button completely. Every harness capture had the sign-in notice alone, so nothing showed it; the run pressed the button through UI Automation, which a person cannot do. The ninth column is now defined, and `TheSignInButtons_AreNotDrawnUnderTheMoreToggle_AtBothWidths` failed on the old layout with the two controls in the identical 198 by 24 rectangle.

**My mistake, and the rule it confirms:** between the two halves I ended Roblox's tray client by hand with a game still open. The tray record then named a dead pid and the next launch died at start (0xC0000409), which is #309, the thing CLAUDE.md says ending the tray client does. It cost a launch and the owner's game (he gave his word to close it). RoRoRo's own clear handled the next tray client correctly a few minutes later.

**Decision for 1.43.1:** the reset stays as built, ending every client. It is the order with the most trials (three of three, one of them through the button), and it cannot leave a stale tray record because nothing is left running.

**Open, the owner's call:** a gentler reset that ends the refused client, renames the file, and asks to close games only if the refusal survives. The evidence for it is one trial. What it must not do is end a tray client by hand while a game stays open. It needs a spec and its own staged run; the refused specimen for that is `RobloxCookies.dat.rororo-aside` on the owner's PC.

**A lead on the cause, not a finding:** RoRoRo's log shows Roblox refusing three saved accounts at the account level from about 23:30 the night before the PC-wide refusal appeared at boot. The 2026-12-07 entry noted a challenged account in two of three sightings.

**What would reopen the decision:** a reset through the button that logs `Reset` and is followed by a refused relaunch; or a second trial of the gentle order that fails.

### 2026-12-09 — The gentle reset is built: the first click leaves the games open

**Context:** the reset as first built ended every Roblox client before it renamed Roblox's saved sign-in file, games included, and the button said how many windows it would close. The owner asked whether it had to. The staged run the same day answered once: by hand, with one game open, ending only the refused client and renaming the file cleared the refusal and the game never closed. The owner ruled that the gentle reset goes into 1.43.1.

**Decision:** two steps, the second only if the first fails.
- With another game window open, the first click ends the refused account's client and nothing else (`RobloxSignInReset.ResetLeavingOtherClientsAsync`, through `StopAccount`), waits for that one pid to leave the process list, renames the file, and launches the account again. The button reads "Reset Roblox's sign-in": it closes nothing of the user's, so it counts nothing.
- If that launch is refused, the line reads "The reset did not clear it with Roblox windows open. Closing every Roblox window and resetting has fixed this before." and the button becomes the close-all reset as first built: label with the live count, refused when more windows are open than it showed, and the latch after it.
- With no game window open, the first click is the close-all reset, unchanged. That is the path the staged run proved through the button, and with no game open it closes nothing of the user's either.
- The automatic setting is unchanged: only with no game window open, the close-all reset, and never after a gentle reset.

**Why not gentle everywhere:** with no game open the two resets differ only in whether Roblox's tray client is ended, and ending it there is safe and proven. The gentle path is confined to the case it exists for.

**Why the gentle reset never ends a tray client:** ending one by hand with a game open left Roblox's tray record naming a dead process, and the next launch died at start (#309, seen in the staged run). The relaunch goes through the ordinary launch path, which replaces a tray client the safe way.

**What is not known:** whether a tray client that loaded the refused sign-in, left running across the rename, puts the refusal back. The by-hand trial had no tray client. If it does, the user sees the second button, not a dead end. One trial is behind the gentle order, and none behind the built gentle path: run-list item 8.

**Tests:** the gentle reset never calls `StopAll` and leaves every other pid listed; no rename while the refused pid is listed; a refused relaunch after it does not latch; the close-all reset after it does. Making the click never gentle and making the gentle reset call `StopAll` failed thirteen tests. Suite 4,616 unit + 27 harness.

**Copy the owner approved that changed for this:** the reviewer letter (section 1's second NEW bullet, section 2's "Ending processes", two lines of section 3), the release notes (four passages, listed in its banner), `docs/PRIVACY.md` (what the click does). One new string in nine languages. The cloud verifier judged it with the other sixteen at `cf3eca1`: 136 pairs, 136 approve, none to revise (the setting-description finding overruled earlier the same day was not raised this time).

**What would reopen it:** the gentle reset failing in item 8's run, or a field report of the second button appearing every time: then the first click should be the close-all reset again, with its count.
### 2026-12-09 — The second sitting: the gentle button and the automatic reset each cleared a real refusal

**What ran:** run-list item 8, 16:01 to 16:36 CST, the dev build at `cf3eca1` on the owner's real data, one test account, two staged refusals (the budget). Record: `docs/cart-runs/2026-12-09-roblox-signin-reset/live-run.md`, second table.

**The gentle reset, through the button.** With one of the owner's games open, Roblox refused the test account (403 on the redeem at 16:02:28.454, 53 bytes). The owner pressed "Reset Roblox's sign-in" at 16:09:17.451. RoRoRo ended only the refused client, renamed the file 525 ms later and launched again; the account joined its place at 16:09:22 and the game that was open never closed.

**The automatic reset.** The owner turned the setting on from the line. With no game open, the next refusal (16:34:55.388) was recognised at 16:35:03.159, the reset started 14 ms later with no click, and the account joined its place at 16:35:07: 14.2 s from the launch.

**A wrong warning, found.** After the gentle reset RoRoRo read Roblox's tray record, found it naming the client it had just ended, and logged that the relaunch "will likely crash at start" (#309). It did not, and the record read clean nine seconds later. A record naming a dead *windowed* client has now not crashed the next launch twice (14:46:13, 16:09:18); the one that did crash a launch (14:48:10) named a dead *tray* client. The warning does not tell them apart. It is log only, because the notice on screen waits for Roblox's log to confirm a crash. Not fixed in 1.43.1.

**What is still tests only:** the second button after a gentle reset that did not clear it, and the latch. Not known: whether a tray client that loaded the refused sign-in, left alive across a gentle reset, brings the refusal back; none was present.

**What would reopen it:** a start crash after a gentle reset in the field. Then the stale-record reading is right about windowed clients after all, and the gentle reset has to wait for the record to clear.

### 2026-12-09 — The refused sign-in gets a balloon, and it does not go through the alert dispatcher

**Why:** after pressing the button in the second sitting the owner asked whether the refusal needs its own notification, "so that the user knows where to look". It does. When this happens Roblox's own "Error Code: 403" box is in front, and the line with the fix is in RoRoRo's window behind it.

**What was built (run-list item 9):** when the line asks for a click and RoRoRo's main window is not the window in front, `MainViewModel.ShowSignInRefusedToastOnce` shows one balloon through `ITrayService.ShowToast`, the drawn balloon alerts already use. Its title is the line's first sentence; its body is the line's second sentence and then "Click here to open RoRoRo, then press" with the button's own label filled in from `RobloxLine_SignInResetAction`. A click brings the main window forward on the refused account's row. One per run of refusals (re-armed by a launch that passes sign-in). None when the automatic reset is about to run, none when a reset's own relaunch is refused (the user just clicked in RoRoRo), none once resets are latched off (there is no button to point at).

**The fork: a direct call, not a new alert kind.** Since v1.33 `AlertDispatcher` has been the one producer of an alert on screen, because it alone knows the destinations, the per-account mute and the quiet period (`OnePathToTheScreenFenceTests`). A new `AlertKind` would have inherited all three. It would also have needed a destinations list in the Discord config, a settings row, payloads for the webhook and phone legs, and with the phone leg a network change to disclose. That is a feature, and 1.43.1 is a point release for one bug. The balloon is also a different thing from an alert: it answers a launch made seconds ago, it is not news about an account nobody is watching. So it calls `ShowToast` directly, as the one-time language notice at startup already does, and keeps its own cadence.

**What that costs, said plainly:** the per-account mute and the destination ticks do not reach it. A user who turned every desktop alert off still gets this balloon, once per refusal. Its sound follows the alert sound setting, because the balloon's show path plays it. A launch made by auto-rejoin or a plugin while nobody is at the PC shows it too; it stays eight seconds and the line stays after it.

**What holds it:** `SignInToastTests.ShowToastHasExactlyThreeCallers` (the dispatcher, the language notice, this), so a fourth direct caller has to be decided. The same file holds the two strings to 63 and 255 characters in nine languages with the label filled in, and holds the balloon's words to the line's own in nine languages. Five breaks were made (shown with the window in front, shown every time, never re-armed, shown with the automatic reset, no account on it); each turned one test red. Suite 4,651 unit + 27 harness.

**Wording:** no new claim. The title and the body's first sentence are the line's approved sentences, word for word, in every language; only "Click here to open RoRoRo, then press ..." is new. Two strings in nine languages, owed a verifier run on the pushed commit.

**Not done:** a live look. Both of the sitting's refused sign-ins were spent before it was built. Not shown either when an automatic reset starts and then stops because a game opened in between.

**What would reopen it:** a request to mute it, or to get it on a phone. Then it becomes an alert kind with a row in Settings, and the direct call goes.

### 2026-12-09 — The verifier on the balloon's two strings: 16 of 16, and the old finding moved to Indonesian

**Context:** the balloon added two strings in eight languages, and a new commit resets every pair, so the cloud verifier judged all nineteen sign-in strings again at `d1c60b3` (152 pairs, three rounds).

**Result:** 151 approve, 1 to revise. `SignInToast_Title` and `SignInToast_Body` are approved in all eight languages. The one flag is on `SettingsPage_AutoResetRobloxSignIn_Description` in Indonesian: "jendela Roblox" where the English says "Roblox game window".

**Decision:** overruled, for the reason in the earlier entry of this date. It is the same finding, and it has now been raised for Turkish (first run), French and German (second), nobody (third) and Indonesian (fourth), on a string that has not changed in any language since before the first run (`1afd200`). All eight languages say "Roblox window", which is what the code counts.

**What it says about the tool:** one unchanged string drew a different verdict in four runs. A single approve on a pair is weaker than it looks, and a flag that moves between languages on identical wording is the verifier's variance, not the translation's.

**What would reopen it:** the same as before, a reader who takes "no Roblox window is open" to include the background client. Making the English say "Roblox window" would end the flag; that is copy the owner approved, so it waits for his word.

### 2026-12-09 — 1.43.1 release prep: what the release word covered, the listing stays, the letter is cut to fit

**Context:** PR #339 merged as `8691536` at 20:47 CST on the owner's word. At 21:05 he said "go ahead with the 1.43.1 release". Open at that moment: his re-read of copy that changed after he approved it (reviewer letter, release notes, `docs/PRIVACY.md`), which he had been told twice gated the release.

**Decisions:**
- **The release word is read as covering** the version stamp, the three builds, the release branch's merge, the tag, and the Store writes that stop short of the commit. Posting the reviewer letter and the commit to certification are asked for by name, as on every release.
- **The changed copy goes as written.** He gave the release word without asking for a change. The banners of the three files say so, and say that it stands unless he says otherwise before the letter is posted and the GitHub release is published.
- **The listing is audited and unchanged.** A reset for a rare failure of the Roblox client is not a listing claim, the 20 feature entries are full, and nothing the long description says is made wrong by it: the reset ends Roblox processes (as Stop and Recycle do) and renames one file in Roblox's data folder (RoRoRo has written Roblox's settings files since v1.2), and neither alters a running process. The submission writes What's new and nothing else on the listings.
- **What's new says what the button does, not that it clears the error.** One PC so far. English quotes Roblox's dialog; the eight translations use the app's own words for the error in that language, because Roblox's translated dialog was not read.
- **The reviewer letter is cut from 6,191 to 5,803 characters.** The Additional Testing Info box takes 6,000 and the letter had outgrown it across three rounds of additions. Seven repeated sentences or clauses came out; no claim changed. That is a change to approved copy made for a hard limit, and it is listed for him in the packet.
- **The hosted privacy page gets a handoff** (`docs/store/hub-privacy-1.43.1.0.md`): two passages. The live section is current through 1.42.

**Measured for the packet:** three packages built from `8691536` plus the stamp; each manifest reads 1.43.1.0, nine languages, `runFullTrust` only. On the stamped tree the letter's section 3 holds: 0 input or native matches, 0 registry, no web address, 23 changed files of which two are the stamp.

**Found while preparing it:** a box limit nobody had checked the letter against since it was 4,640 characters in 1.43. The paste step would have truncated it or refused it.

**What would reopen it:** the owner reading the changed copy or the What's new and wanting a change (the verifier runs again for any language touched); a reviewer question about the reset, which would argue for putting a cut sentence back and cutting elsewhere.

### 2026-12-10 — 1.43.1 shipped: the second all-API submission, a publish click the owner delegated, no compat run

**Context:** 1.43.1.0 was tagged on `6fca49f` (the merge of #340) on 2026-12-09 and `release.yml` drafted the GitHub release. The owner's words that evening and the next: "go ahead with the 1.43.1 release" (21:05 CST, 12-09), "yes to both, go ahead" (23:51, to a question naming the reviewer letter and the commit), "check up" (11:18, 12-10), and "yes to both, go ahead" (18:38, to a question naming the publish click and the GitHub release).

**Decisions:**
- **The listing verifier's ten flags on the What's new are overruled.** All ten are its rule 3 (UI names stay English). Eight quote the tray's Quit label, which equals the shipped `Tray_Quit` string in each language; two ask for "Error Code: 403" in English where the translation uses the app's own words on purpose. No copy changed after the run.
- **The Store submission is written through the API again, text and packages.** Submission `1152921505702661723`: What's new on twelve listings (the only listing fields `plan` showed changing) and both packages in one ZIP. No image on any listing is written, and the published and pending image arrays compared equal before the commit (the variant B experiment runs to 2027-02-20).
- **The reviewer letter and the commit are asked for together and by name,** and both are done on that one answer: the letter posted on the product-level page and checked by hash after a reload, then `verify --media` again, then the commit.
- **`Release` with publish mode `Manual` is reported as "certified, waiting for the click", not as live.** The public catalog still served 1.43.0.0 at that read.
- **The publish click is made by the session, on the owner's word, for the first time.** He had clicked it himself on every release before. It is asked for by name each time; this is not a standing permission.
- **The GitHub release goes Latest as soon as the catalog serves 1.43.1.0, with no check on the Store build in between.** 1.42.2 and 1.43 held for one. Here the only new thing is the reset, and seeing it needs a staged refusal, which is asked for by name and was not asked for.
- **No compat run.** `known-issues.json` and `roblox-compat.json` are identical on `main` and at the tag, so the pair `release.yml` signed is current. The run after 1.42.1 was for a feed that had changed after the tag.
- **`dev-cert.cer` is exported from `dev-cert.pfx`,** not downloaded from an earlier release: 832 bytes, the pfx's thumbprint, no private key.

**Measured:** committed 23:54 CST 12-09; `CommitStarted` about five minutes, then `PreProcessing`, then `Certification`; `Release` when read at 11:18 CST 12-10 (under 11.4 h; not polled overnight). The publish click at about 18:40 CST; the API then read `Certification`; the public catalog first read 1.43.1.0 at 18:48:58 CST; GitHub Latest at 18:49:18 CST, 13 assets, the latest-download links resolving to v1.43.1.0. The pending submission read the older reserved English product name until it reached certification, as on 1.43; the catalog serves the name-test value unchanged.

**Not known:** the real certification time. Whether the reset works on a Store install or on a second PC.

**What would reopen it:** a field report of the reset failing on a Store install; the owner wanting the publish click back as his own, which is one word.

### 2026-12-10 — A forward roadmap: reliability and rehearsal ahead of new surface

**Context:** The owner's portfolio sweep filed "Draft future feature roadmap (cross-pollinated)" on every launched project the evening 1.43.1 shipped. RoRoRo had boards (growth, stability, ready-for-100k), a May competitive matrix and seventeen open tasks, and no single file saying what comes next. [`roadmap.md`](roadmap.md) is that file.

**Decisions:**
- **Now is five items, and none of them is a new surface:** say why an account did not land; be ready for the day Roblox breaks and reachable when it does; plugins that announce their own updates; a rehearsal lane; measure the idle cost. The numbers argue for it: 141 Store installs a day with no help, 10,390 installs holding 487 daily users, about 20 devices a day reporting a crash or hang with no name.
- **The "why did it not land" cluster is scoped on Roblox's client log, not on the API's 403.** Three tasks waited since August on an unproven equivalence. 1.43.1's method (one validated log line) replaces the guess. It never relaunches into a human check.
- **A rehearsal lane is a Now item, not housekeeping.** Every release since 1.41 left a list of things seen only in tests. The pieces exist in sibling projects (a Windows Sandbox kit, scripted UI walks, a testers program), and Dunder runs Windows 11 Pro, so the October note that ruled Sandbox out no longer holds here.
- **Arrange windows and find a server are Next,** the two features that match the listing's own picture and the one gap the competitive matrix and the owner's kid named independently.
- **The owner ratified Now the same evening: "all five, that order."** Nothing was filed before he read the list, because the ranking is his. Four items are new dashboard tasks and the third is the existing plugin-update task, renamed; each is titled "Roadmap Now N".

**Measured:** the Store readout of 2026-12-10 (the table in the roadmap). The retention spread by market is unchanged from 2026-11-10: about 5.9 active user-days per acquisition in Thailand and the Philippines against about 1.0 in Brazil, Poland, the UK and Germany. The readout script had printed one row per market instead of the sum; fixed in the same change.

**Not known:** why those four markets keep so few users. Whether a dev-signed build of a higher version installs over the Store build (the sideload rule was measured on equal versions). Whether a Roblox client runs inside Windows Sandbox. The cross-project sweep's reach was uneven; its limits are written at the foot of the roadmap.

**What would reopen it:** the owner reordering Now; a Roblox change that breaks multi-instance, which puts item 2 first; the listing experiment's result on 2027-02-20.

### 2026-12-11 — Say why an account did not land: read Roblox's client log, hold automatic launches, and what the build changed in the spec

**Context:** Roadmap Now 1, ratified 2026-12-10 ("all five, that order", then "start on roadmap now 1"). On 2026-12-09 an account met Roblox's human check mid-session, nobody was there, Roblox dropped the client 4 min 53 s later with code 278, and the dead window sat for 3 h 9 min while RoRoRo showed nothing: the dropped-out alert needs presence out of game and the process gone, and the process was not gone. Spec: `docs/superpowers/specs/2026-12-10-say-why-not-landed-design.md`; evidence: `docs/cart-runs/2026-12-10-say-why-not-landed/known-answers.md`; run list beside it. The owner ruled on the spec's three open questions the same day, all as recommended, and on 2026-12-11 asked for the release and the Store submission with publishing held. Dashboard decisions `HGgwxfPupSsIBkZDHJql`, `3JFq0yVq0sPjhuLPwEWf`, `5eN3Tv5vPOyqs0nx90WS`, `r4IVGg7L9tS4knYu0UTf`, `0dXnfNZzkenZRbV4O4SL`, `ooJbo4634zy5dayguqhT`, `oeR7niRq7TfaT7FdJlrD`, `tl1SEb3wox1f9p3e6oWY`, `lmjYNqTu9l7fttWp7TK4`, `IW88blqHY0V6CZYh1g7L`.

**Decisions:**
- **Known answers before code.** Only log lines that held against every launch whose outcome is known are built on: the join refused behind the check, the check on screen, the disconnect with Roblox's code. A lost connection has one case and is shown in plain words. Codes 267, 277, 273 and 542, an expired session and a cleared check have no sample and get no meaning: a code prints as its number.
- **A log belongs to the account its join line names.** Roblox's client log never names its pid, and other lines carry other accounts' ids (one refused client's log named two other saved accounts and not its own). Time binds a log only when the launch stood alone (57 of 156 back-to-back attaches over eight days were under 5 s apart); elimination only in a burst of one log each. An unbound log is shown nowhere.
- **The owner's three rulings (2026-12-10):** a person's own click on Launch goes through for a check-pending account, with no "Launch anyway" step; Launch All leaves such an account out and counts it in the banner; the row gets a fifth health badge, "Human check", not a reuse of "Needs verification".
- **The alert rides the existing dropped-out alert.** No new alert kind, setting or destination. It goes out at the check, on the log alone; a disconnect or lost connection waits for presence to agree. One alert a run of checks, and the run ends at a join, not at the client's exit (a drop hours after a cleared check is new).
- **A check-pending client that closes on its own does not pause auto-rejoin.** The spec said it would. Auto-rejoin never relaunches a closed client, so the pause would only switch the person's setting off and send a second alert. It pauses, with a new reason, only where it had stopped the client itself and then declines the relaunch it owes.
- **The status line is a label; the facts line says everything.** The mock assumed 290 px for the status line at 900 px. Measured in the real window: 170 px alone, 51 to 53 px once the batch toggle shares the line. So each state's whole account is on the facts line in sentences that are each their own string, and the status line carries a short label.
- **Built on the mock's four recommended picks (B, O1, G2, C2) without the owner's pick.** He asked for the release before choosing. The picks are the builder's reading; the submission is held unpublished after certification, which is his review.
- **The offer of the follow mark is spent by the click and by nothing else,** and returns at a check that follows a join. No dismiss control.
- **No switch for the read.** It runs only while a client RoRoRo started is running. `docs/PRIVACY.md` says so and says what is kept.

**Measured:** 39 client logs, 2026-12-08 to 12-10, one PC, client 0.750: the built parser and follower replayed over them gave session A dropped with 278 after a check, session B a refused join, session C a lost connection, and nothing for the other 36; 45 joins in 9 logs, each naming one account. Mutation checks by item: 7 of 7 (the watch), 10 tried and 8 caught with 2 redundant guards (the alert), 15 of 15 (the holds), 53 tried with 52 caught and one test added (the row and the offer). Full suite at the last code commit: 4,850 unit and 27 harness passed.

**Not known:** whether any of it holds on a real check, since none has happened with the build running (run list item 11; nothing is staged). What a refused join looks like for any reason other than the check. Whether Roblox keeps these line shapes across client updates.

**What would reopen it:** the first real occurrence disagreeing with the row, the alert or a hold; the owner picking differently on the mock; a Roblox update that changes a line (the row then says nothing, which is the designed failure); a sample for one of the unbuilt codes.

### 2026-12-11 — 1.44 release prep: what the store-flow word covered, the listing stays, five verifier calls overruled

**Context:** The owner's message, 2026-12-11 about 00:08 CST: "once your done with the long run please run the fully autonomous store flow. I am pre approving your drafting messages. We will leave it unpublished if it gets approved in case I need to updatre the privacy page". He had not picked on the row mock and has not read the copy.

**Decisions:**

- **What the word covers.** The stamp, one pull request with the feature and the release documents, its merge, the tag, the packages, and the Store submission through the API up to and including the commit to certification. Not the Publish click, not the GitHub release going Latest, not the clan post. The submission is held at `Release` (publish mode is manual) for him.
- **One pull request, not two.** The feature has not been on `main`; splitting it from its release documents would put a tree on `main` that says 1.43.1 and carries 1.44's behaviour.
- **The listing is audited and not edited.** The long description's "Rejoin if it drops out" line now has an exception (no automatic rejoin while a human check stands). It stays as written: the rejoin it promised never worked into a check, the replacement claim would rest on a hold that has not met a real check, and the What's new says it for this release. A clause is proposed for the release after the first real occurrence. The feature list keeps three badges for the same reason.
- **The What's new says where the app reads from and that it answers nothing.** "RoRoRo reads this from Roblox's own log file on your PC and sends nothing new anywhere. It never presses or types in the Roblox window. The check is yours to pass." A reader who sees "human check" beside a multi-account launcher should not have to wonder.
- **The reviewer letter leads with the read** and names what a search of the diff finds: one `https://` address (a help page, opened in the browser on a click) and `gamejoin.roblox.com` twice, as words matched in a log.
- **Translation verifier, 112 pairs: one fix taken, five overruled.** Taken: the French follow offer, rewritten, because the verifier's own fix ("en le suivant") changed the meaning. Overruled: German "Bot-Prüfung" in four strings (the verifier wants "Mensch-Prüfung", a word-for-word rendering; the Russian term is built the same way as the German and passed), and one Russian banner clause that matches its three siblings.
- **Section 3 of the letter is measured on the stamped tree,** so its file count (32) is the one a reviewer gets from the tag.

**Measured:** against `v1.43.1.0`, shipped source 32 files, +2,636 / -38; in the added lines, zero input or native calls, zero registry, zero process starts or ends, zero file writes; `runFullTrust` alone in all three built packages. Plugin catalog drift check: five entries, all `ok`. Full suite on the stamped tree: 4,850 unit and 27 harness passed.

**Not known:** what the listing verifier says about the What's new (it needs the pushed commit; recorded in the packet when run). Whether the owner changes the privacy page, which is why the submission is held.

**What would reopen it:** the owner reading the copy and wanting a line changed before he publishes (the What's new cannot change on a committed submission, so that is a new submission); a certification question about the log read.

### 2026-12-11 — 1.44 submitted and held: the third all-API submission, a listing verifier overruled on a false premise

**Context:** The owner's store-flow word of 2026-12-11 (entry above). PR #343 was green and `main` at `ecdf2e02` had not moved.

**What happened:** PR #343 merged as `c2b32e8f`; `main`'s CI was read to the end (green); `v1.44.0.0` tagged there; `release.yml` drafted the GitHub release, which stays a draft. Store submission `1152921505702675969` was created, written (twelve `releaseNotes` fields, no image, two packages swapped in a 219 MB ZIP), verified twice and committed through the API. The reviewer letter was saved on the Additional Testing Information page and hash-matched after a reload. In certification by 02:19 CST. Publish mode is manual, so a certified submission waits for the owner.

**Decisions:**

- **The listing verifier's 13 findings are all overruled.** Every one says the tray's Quit label and the word Launch must stay English because the app's interface is English. The interface is localized in all eight languages and the quoted words are the shipped labels. The verifier's rubric for listing text still assumes an English UI; that is an issue for the translation-verification repo, not a copy change here.
- **The French follow offer stays as reworded** after a second, minor revise whose suggested fix means something else.
- **The tag stays lightweight.** Re-pushing it annotated would start `release.yml` again and draft a duplicate.
- **This record is a pull request, not a push to `main`,** and it is not merged without the owner's word: the release did not need it.
- **The hub privacy issue is filed with a hold on it,** because the owner kept the submission unpublished in case the privacy page changes.

**Not known:** how long certification takes this time (recent ones: about 32 h for 1.41, 34 h for 1.42, 26 h for 1.43, under 11.4 h for 1.43.1). Whether a reviewer asks about the log read.

**What would reopen it:** a certification failure (the API cannot fix a failed submission; Partner Center can, or a new submission); the owner changing the What's new, which needs a new submission.

### 2026-12-11 — 1.44 shipped: certified in under five hours, published by the owner, the row approved after the fact

**What happened:** Submission `1152921505702675969` read `Release` with `Manual` at 06:54 CST, under 4.8 h after the commit (not polled in between). The owner looked at the built-row captures and said "mocks look good" (07:07), published it himself, and said "published, go ahead with latest and the ship records" (07:09). The API still read `Release` at 07:10 and the public catalog still served 1.43.1.0 at 07:11; a poll first read 1.44.0.0 at 07:15:52. The GitHub release went Latest at 07:16:07.

**Decisions:**

- **GitHub Latest waited for the catalog, not for the word alone.** His word came about a minute after his click and the Store was not serving 1.44 yet. The rule is the Store live and his word; both were true seven minutes later.
- **The row design is settled by his word after the build,** not before it as the run list asked. Item 4 is ticked with that said.
- **File cards did not reach him.** Two sends of the captures were reported delivered and he saw neither; GitHub links worked. From now on a capture for the owner is given as a link or a full path.
- **No compat run and no Store-build check before Latest:** the signed feed files are unchanged since the tag, and what 1.44 adds cannot be shown without a real check.

**Not known:** whether the row, the alert and the hold do what the spec says at a real human check. Why certification was this fast (1.41 to 1.43 took 26 to 34 h, 1.43.1 under 11.4 h).

**What would reopen it:** the first real occurrence disagreeing with the build; a report from the clan that a row reads wrong.

### 2026-12-11 — A release smoke gate: the built packages are started before the Store commit, and the build moves after the release commit

**Context:** 1.44.0.0 was certified and published on a green suite (4,850 unit, 27 harness) with its built binary never started by anyone; the packet said so. The owner, the same day: "we need to make sure that when we do the fully automated releases that there is fully automated smoke testing. I think we have the tools available to do that, and if we don't, we can build them." He pulled it ahead of Roadmap Now 2 and 3 ("yes, do it next, spec it through Cart"), ruled on six questions, and said "take it". Spec, rulings, measurements: `docs/cart-runs/2026-12-11-release-smoke-gate/`.

**What happened:** Four scripts and a seeder on `spec/release-smoke-gate`. `scripts/smoke-release.ps1` unpacks a built `.msix` and starts the app inside it on a test data folder, in two passes: a first run on an empty profile with the network on, and a profile of five made-up accounts (`tools/SmokeSeed`) with the network cut. `scripts/smoke-gate.ps1` reads the reports and the files in `dist/` and passes only when a passing, complete report names each Store package's SHA-256. `scripts/verify-published.ps1` reads the public catalog, the GitHub release and the feed after a publish. The release playbook has the phase (4b), the gate (Phase 7) and a new build order (Phase 3). Run on the shipped 1.44.0.0 packages after the fact, Store x64 and sideload x64 each passed 24 checks with 2 not run: `docs/store/smoke-2026-12-11-release-1.44.0.0.md`.

**Decisions:**

- **Three answers, and could-not-run is its own.** Exit 0 pass, 1 fail, 2 could not run. Exit 2 is never a pass and never a skip; a release that ends there says, first line, that the built packages were not started.
- **The smoke runs the unpacked payload, not an installed package.** `RORORO_DATA_DIR` is ignored by a packaged build, and the sideload package cannot be installed on this PC beside the Store build. So identity, the protocol handlers and the startup task are not exercised, and every report lists "Installed package" as not run. An isolated lane (Windows Sandbox or a GitHub runner) is the answer to that and waits for two spikes the owner has not yet said go on.
- **A busy PC alerts the owner once and waits** (his ruling 1). The smoke never starts beside a running RoRoRo and never closes one.
- **The seeded pass runs only with the network cut** (ruling 2). The seeded cookies are made-up words, and the app would still send them to Roblox. The cut is a proxy inside the script, given to the child alone, that answers every request 502 and forwards nothing, with a sampler on the child's TCP connections as the proof. Measured first without it: four outside addresses; with it: none, and every host the app asks for was heard.
- **It does not refuse while Roblox clients are up** (ruling 3: "if I start you on the path, I know what's going to happen"). It records each client before and after and fails if a windowed one ended, or a windowless one ended while a game was open.
- **arm64 is printed as NOT STARTED, not hidden and not blocking** (ruling 4), until a lane can start it.
- **No test seam in the product** (ruling 5, to be decided after the spike). A release's new surface that needs a real Roblox event is named as not shown.
- **The gate matches by hash.** A rebuilt package is other bytes and needs its own report. The listing console does not call the gate yet; that refusal is a change in another repo and waits for the owner's word, so until then the rule is on whoever runs the commit.
- **Stamp, commit, then build.** The smoke found both 1.44 binaries stamped `5a07e6b6` where the tag is `c2b32e8f`: the packages were built from the stamped tree before the release commit, and the SDK writes the checked-out commit. The bytes are the tag's tree; the label is 26 files behind. `finalize-store-build.ps1` gained `-StampOnly`, the playbook commits before it builds, and the smoke is run with `-Tag HEAD -RequireTagCommit`, which now also fails on a ref that names nothing.
- **The playbook keeps its phase numbers.** Other files cite them, so the new phase is 4b and a banner at the top gives the order a release runs in.
- **Reports stay in `dist/`, outside the repo.** The packet's Smoke section is the record, with the hashes.

**Measured:** on the shipped 1.44.0.0 Store x64 package, 24 checks in about three minutes: main window in 2.6 s, `source="RemoteConfig"` on the compat feed, 13 of 13 routed surfaces on an empty profile and 14 of 14 on the seeded one, 47 requests to 7 hosts behind the cut with 0 outside connections over 221 samples, and 0 differences in the real data folder (1,679 files), 14 registry values and Roblox's `LocalStorage`. Breaks watched failing: a package with a required DLL removed, the right package asked for as another version, a RoRoRo already running, a proxy the catcher never hears, a row that is not there, another About version, a stamp that is not the required commit; and 16 changes to the smoke's logic, 6 to its stamp rule, 11 to the gate's and 9 to the seeder's, each caught by a self-test or a named unit test.

**Not known:** what a start does beside a live game window (the rule for it has run on made-up process lists only; it needs a day the owner has a game up and says so). Whether a GitHub runner or Windows Sandbox can show the window and drive it. Anything about arm64, an installed package, or the nine languages under the smoke. Whether 1.44's row does what the spec says at a real human check: the smoke cannot show it.

**What would reopen it:** a release whose smoke passes and whose installed build fails on a customer's PC (the unpacked-payload choice); a smoke that cannot run for a reason other than a busy PC; the spikes finding that neither isolated lane can drive the UI.

### 2026-12-11 — The smoke's walk is held to a ledger of every window, and its breaks are a script

**Context:** the release smoke (the entry above) walked "every routed surface" with nothing saying how much of the app that was, and its breaks had been run by hand. Items 4 and 7 of `docs/cart-runs/2026-12-11-release-smoke-gate/list.md`.

**Decided:**

- **`docs/ui-coverage.json` lists all 23 windows and 7 shell pages**, each marked routed, needs a control change, needs a staged state, needs Roblox, or denied, with a reason. `UiCoverageLedgerTests` fails when a window joins the tree without a row, when a routed row has no walked route, and when a row that claims no route has one. A new window now needs a decision about how the smoke sees it. Routed went from 5 windows and 6 pages to 6 and 7 (the Known issues page and Import accounts; two new `AutomationId`s).
- **A surface counts only when nothing else is open after its own close.** UI Automation drives straight through a modal, so `capture-ui.ps1 -Verify` checks the window census before the walk and after every surface, fails the surface by name, and closes what it left. The smoke passes its walk only on exactly the planned surfaces by id and name, not on a count.
- **A route says what it needs** (`"needs": "accounts"`), and the profile decides. Export is left out on an empty profile because it raises a stock message box there, which cannot carry an id.
- **Rename, the caption colour picker and Join by link stay unrouted.** Each opens from a context menu, a mouse handler or a per-row dropdown; an id on existing XAML does not reach them. They are in the ledger as needing a control change, not hidden.
- **`scripts/smoke/breaks.ps1` is the proof the checks can fail.** Eleven breaks, each a flag, a repacked package or a throwaway patched copy of the smoke script; it exits 0 only when the good package passes and every break fails on the check it was aimed at.
- **The seeder's saved game and played game have different names.** They shared one, and that let a check pass with the saved games gone.

**Found by the breaks, not fixed here:** a `favorites.json` with a row that is not an object (`42`) is read as an empty list with no log line (`FavoriteGameStore.LoadAsync` catches `JsonException`); by the code the next add or remove saves that empty list over the file. A `null` row or a nameless row is dropped with a warning; this is the other path, and no favorites test uses a non-object row.

**Measured:** on a package built from this tree, 15 of 15 surfaces on an empty profile and 16 of 16 seeded; eleven of eleven breaks caught and the good package passing with 25 checks; a damaged `accounts.dat` recovered from its backup with a warning on these bytes; thirteen changes to the walk's rules each failing a self-test (one survived first and has its assertion now).

**Not known:** whether the other JSON stores share the non-object-row gap. What the three unrouted dialogs look like on a release, until they get a control the harness can reach.

**What would reopen it:** a window that ships with a ledger row nobody could honestly write; a break that starts passing because the app changed, which means the check under it lost its teeth.

### 2026-12-11 — The release smoke proves the nine languages, and the gate stops letting them be left out

**Context:** the smoke listed "Nine languages" as not run on every report, and 1.44 was published with none of them started. Item 6 of `docs/cart-runs/2026-12-11-release-smoke-gate/list.md`.

**Decided:**

- **Each language is picked through the app's own picker and proved on three controls** against that culture's resx in the tree: the Settings button, the Settings window's title and the Appearance tab. Three ways a string reaches the screen, each with a stable id.
- **A word that is the same as English proves nothing, and that fails the row.** None of the three is, in any of the eight other languages; the self-test and every run assert it on the real resx.
- **The restart reads what the picker saved.** The list asked for a language seeded into `settings.json`. Picking Russian last, closing, and reading the first frame of the next start covers the same startup path and also proves the pick was saved, with nothing written by hand.
- **`smoke-gate.ps1` allows one not-run row now** (an installed package). A report from before this change lists the languages as not run and no longer passes, the two filed for 1.44 included. Right for the next release; 1.44 is published.
- **One copy of the switch** (`scripts/smoke/ui-language.ps1`), used by the smoke and by `sweep-languages.ps1`, whose proof is now that culture's own word, not "anything other than Settings".

**Measured:** 27 of 27 controls and a restart in Russian, on a package built from this tree and on the shipped 1.44.0.0 Store x64 bytes. The Turkish satellite removed from a package: the picker does not offer Turkish, and the row fails on "tr". A wrong expected Polish word: the row fails on "pl". Sixteen changes to the rules each failed a self-test.

**Not known:** anything about the languages on arm64 or an installed package. Whether every string is translated: the check proves the right satellite loaded and three words, no more. The sweep script after its change was not run against the real app; its one call was run on a test instance.

**What would reopen it:** a tenth language (the picker list, the manifest list and the resx set must move together, and the self-test holds the first two to each other); a rename of one of the three probed keys; a release whose language row passes and whose users see English.

### 2026-12-11 — The gate requires the commit stamp as a pass

**Context:** `smoke-release.ps1` fails on a stale commit stamp only when run with `-Tag <ref> -RequireTagCommit`; without the switches it notes the stamp and passes. `smoke-gate.ps1` read the verdict and the not-run rows, so a report with a noted stamp passed it. Seen on a package built from this tree: stamped `af57ea0c` with `HEAD` at `42456295`, verdict pass, gate pass. 1.44's binaries shipped stamped 26 files behind their own contents, which is the thing the stamp-commit-build order exists to stop.

**Decided:** the gate holds a list of checks a report must carry as a pass (`$script:RequiredPass`), with `Stamped commit` on it. A report with the row noted, or without the row, is not a release's evidence, and the refusal names the row and the switches. Any complete passing report for the same bytes still counts, so a later exploratory run does not erase the release's own.

**Why not make the smoke always require it:** the smoke is also run on shipped packages and on builds made mid-work, where the stamp is rightly behind and the other 25 checks are the point. The requirement belongs where a release is decided.

**Measured:** the 12:42 report fails the gate by name. Four changes to the rule each failed the gate's self-test.

**What would reopen it:** a lane that builds from a tag instead of `HEAD` (the ref changes, the rule does not); a second check that a release must prove and a plain run only notes.

### 2026-12-11 — Both isolated lanes hold: a runner passes the whole smoke on x64 and arm64, and Windows Sandbox installs and walks the sideload package

**Context:** run-list items 8 and 9 of the release smoke gate, started on the owner's word the same afternoon. The question behind both: where do the packages get started when it should not be on the owner's PC, and who starts arm64 and an installed package, which no lane had.

**Measured:**

- **GitHub runners.** `windows-latest` and `windows-11-arm` each built the Store package for its own architecture and passed the whole smoke with `-Tag HEAD -RequireTagCommit` (26 checks, 1 not run) and the gate, in 133 s and 199 s. The session is interactive, UI Automation resolves, PowerShell 7 is present. A registered payload started by its identity on both, with its data in the package's own folder. First start of any arm64 build.
- **Windows Sandbox.** Two commands and no click (`wsb start`, `wsb connect`), 102 s: the shipped sideload package installed with its certificate trusted inside the sandbox only, the window rendered, 14 of 15 surfaces walked (the fifteenth is newer than 1.44), and the unpacked Store payload registered and started. Networking off.

**Choices made in the spikes:** the runner spike ran the real smoke on a real package, not only the capture walk the item named, because a pass there settles more than a window does. Its trigger was a push to a throwaway branch, since a workflow off the default branch cannot be started by hand. The Sandbox kit copies the installed PowerShell 7, so nothing was downloaded, and reads the signing certificate out of the package itself after the repo-root `dev-cert.cer` turned out to be another key.

**Not decided (the owner's):** how Store packages reach a runner (it builds the release packages, or this PC sends them up); which lane carries what in item 10. The measurements point at the runner for the Store packages on both architectures and the Sandbox for what must be installed signed (the sideload package, the Velopack Setup), since the dev certificate lives on this PC and not in GitHub.

**Not known:** anything about the arm64 package that shipped as 1.44; a signed install on a runner; the Velopack Setup anywhere; whether a Roblox client runs in either place.

**What would reopen it:** runner images losing the interactive session or the SDK; `wsb connect` needing a click on another Windows build.

### 2026-12-11 — A list store is read row by row: one junk row costs that row, not the file

**Context:** a staged break in the release smoke put a row that is not an object (`42`) into `favorites.json`, and Saved games came up empty with no log line. `FavoriteGameStore.LoadAsync` read the whole file in one typed pass; `JsonSerializer` throws on the first row of the wrong type, and the `catch (JsonException)` returned an empty list. The next add or remove would have saved that empty list over the file. The row checks added in the stability work (`StoreShape.GoodRows`) only see rows that survive the typed read: a null row, or a row with a missing name. `PrivateServerStore` and `SessionHistoryStore` had the same read and the same hole; 31 new test cases failed on main across the three.

**Decided:**

- **`StoreShape.ReadListFile`** parses the file once as a document and reads each row on its own. A row that is not an object, or that holds a field of the wrong type, is dropped and counted, and the rest are kept. The three list stores use it.
- **A file that is not JSON still reads as empty, and now says so once** (`{File} could not be read as JSON`), with the file name and never the path or the content. It was silent.
- **A list that is not a list** (`"favorites": 42`, a root that is an array) is the wrong-shape warning the missing list already had.
- **A leading byte order mark is not damage.** Windows PowerShell's `Set-Content -Encoding UTF8` writes one, and it made the whole file unreadable.
- **A `version` of the wrong type does not cost the rows;** a whole-number version is written back as it was read.

**Not changed:** a file that is not JSON at all is still replaced by the next save. Keeping a copy aside first is a new file in the data folder and a separate decision. The map-shaped stores (session stats, streamer identities, the icon cache, consent) were not examined for the same hole.

**Measured:** 31 cases red before, green after; 12 changes to the fix each failed a test. On the smoke branch (PR #346) the `unreadable-store` break stages this exact row and expects the old silent result, so that break changes to a file that is not JSON.

**What would reopen it:** a fourth list store written with a typed whole-file read; a field whose wrong type should cost less than the row.

### 2026-12-11 — The isolated lane: an installed pass in the smoke, runners for the Store packages, Sandbox for the signed one

**Context:** every smoke report listed "Installed package" as not run, because the smoke starts an unpacked payload, which has no package identity. Both lane spikes held that morning. The owner was away and had said to move on to the next item; his rulings on which lane carries what, and on who builds the release packages, were not given.

**Decided:**

- **The installed pass is part of the smoke, not a second script.** `scripts/smoke/installed.ps1`, switched on by `smoke-release.ps1 -Installed` (after the two unpacked passes) or `-InstalledOnly`. One report per package keeps the gate's match by SHA-256 as it is. Eleven rows, each something only an installed package has: identity, link-protocol registrations, a start by identity, where the data lands, the logged version, the Welcome, the walk, the run-on-login task, the exit, the log, the removal.
- **It runs only where no RoRoRo lives.** A RoRoRo package on the machine, or the real data folder, is exit 2 before any change: every RoRoRo package has one identity, and a packaged build writes into the real folder in place when it exists. So it can never run on the owner's PC, which is why a lane exists.
- **An unsigned package is registered from its unpacked files; a signed one is installed as it is.** Developer mode is turned on only when it is off, the signer is trusted only with `-TrustSigner`, and both are put back.
- **Two lanes.** `.github/workflows/smoke-lane.yml` (by hand) builds the Store package on `windows-latest` and `windows-11-arm` from the commit it is started on, and passes only on the whole smoke with nothing left out, `smoke-gate.ps1 -RequireInstalled`, a package broken on purpose being caught, and a runner left clean. `scripts/smoke/sandbox-lane.ps1` installs a signed package in Windows Sandbox with no network; the dev certificate never leaves this PC.
- **The release rule is unchanged.** The lanes are offered. A runner's pass is evidence about the release commit, not about the bytes in `dist/` on this PC, and the playbook says so.
- **The smoke scripts' self-tests run in CI.** They carry the rules that stand before a Store commit, and until now only a person ran them.

**Rejected:** re-indenting passes A and B under an `if` (the breaks script finds its lines by exact text; they sit in a block instead); calling the Appx cmdlets from PowerShell 7 (both spikes measured them in Windows PowerShell, and PowerShell 7 reaches that module through a compatibility session some builds lack); making the runner lane mandatory in the playbook before the owner rules on whose packages ship.

**Measured:** run 48878790838 at `883864a3`: both runners, 37 checks passed and 0 not run, in 269 s (x64) and 237 s (arm64); the lane gate passed on both; the break `startup-task-on` (run-on-login turned on in the manifest) failed the installed pass on both, on its own row, with "state 2 (on)". Sandbox: a sideload package built from the same commit passed in 117 s (18 passed, 3 named as not run), and the same package asked for as another version failed on three rows in 38 s. On the owner's PC both switches answered 2 and the Store build was untouched. 45 changes to the new rules each failed a self-test.

**Not built:** a lane for the Velopack Setup. It exists only as a release asset, so a lane must fetch it from a draft release.

**Not known:** a package signed by the Store; a link opened through a registered protocol (the registration is read, nothing is launched through it); the installed pass's clean-up after an early stop on a machine that is not thrown away.

**What would reopen it:** the owner ruling that runner-built packages ship (the gate then needs the runner's reports beside this PC's); a runner image without an interactive session, the Windows SDK or developer-mode registration; Windows moving where it keeps a package's protocol associations or its startup-task state.

### 2026-12-11 — A release's new surface is rehearsed on the installed package with a stand-in client, in the sandbox only

**Context:** 1.44's row for a human check shows only after Roblox stops a real client. It shipped without any automated run having seen it. The spec gave three levels: the view code in the test host (already done by the capture tests), the shipped package with a stand-in, and, only on the owner's ruling, a log-folder override in the product. The owner's answer on the override was no until he had seen the spike.

**Decided:**

- **Level two works, so no override goes into the product.** The shipped 1.44.0.0 sideload package, installed in Windows Sandbox, attached to a process named `RobloxPlayerBeta` whose window was titled as RoRoRo titles an account's, bound a client log written into the sandbox's own Roblox log folder, and showed the row. Nothing in the product was changed.
- **The stand-in is compiled inside the sandbox**, from source, by the Windows PowerShell that machine has. No file named as a Roblox client is ever made on the owner's PC, and the stand-in refuses to start where Roblox is installed.
- **The made-up profile is started only where there is no network.** `rehearse.ps1` refuses on any gateway, as well as on a Roblox folder, a RoRoRo package or data folder, or a running client. That rules out a GitHub runner, and is meant to: the profile carries made-up cookies.
- **A rehearsal is a file, not code:** a fixture cut from a real log, a made-up account, the words only this surface puts on a row, a control (the log up to just before the event, which must leave the row silent), and steps with the sentences the row must then show. The first is `scripts/smoke/rehearsals/1.44-human-check.json`.
- **The reader counts only what is on screen, in the account's own row.** The raw UI Automation view lists collapsed controls; the first control run read one as shown. Anything from the surface on another row is a failure. Silence is taken only after RoRoRo logs that it bound the log, and has to last longer than one of its reads.
- **The sentences are held to the shipped strings** by the script's self-test, which CI runs.
- **Offered, not required.** It runs as `sandbox-lane.ps1 -Rehearsal`, after the installed pass, with its own report. The gate before a Store commit does not read it.

**Rejected:** a log-folder override honoured on a test-data run (test-reachable code in the shipped binary, and not needed); a rehearsal row inside `smoke-release.ps1` (the gate is on main and guarding releases; this stays beside it until the owner rules the lanes in); cutting the network on a runner with a firewall rule so rehearsals could run there (unmeasured, and a rule that fails open would send the made-up cookies out).

**Measured:** the two rows read back with the shipped sentences on the shipped 1.44 bytes; the control silent for 46 s after the bind; through the lane on a package built from `883864a3`, exit 0 in 294 s; a rehearsal broken on purpose failed. Numbers in the run folder's `known-answers.md`.

**Not known:** a rehearsal on arm64 or a Store package; whether Roblox's real log for the next surface can be cut to marker lines the same way; the row in any language but English.

**What would reopen it:** RoRoRo matching a client by more than its process name and window title (the stand-in would stop attaching, and the rehearsal says so as "could not run", not as a pass); Roblox changing the client log's line format; the owner ruling that rehearsals join the release rule, which needs the gate to read `<package>.rehearsal.json`.

### 2026-12-11 — A public issue does not take the support bundle; the FAQ, the issue forms and the incident playbook exist

**Context:** Roadmap Now 2 ("be ready for the day Roblox breaks, and reachable when it does") asked for two issue templates, an FAQ, an incident playbook, a drill, a Discord route and campaign ids. The ready-for-100k board said the bundle's contents had to be checked before a public form asked for it. An issue opened from About was a blank form.

**The check (a source read, `dpapi-cookie-blast-radius`, then read again by hand):** `BuildSupportBundle` writes `snapshot.txt` and the three newest log files. No log call was found that writes a cookie, a ticket, a CSRF token, a webhook URL or a phone-alert key; the launch line carries only a four-byte fingerprint of the cookie. The redactor covers only a line that names `.ROBLOSECURITY`. What the zip does hold: Roblox usernames, display names and user ids (the add-account and launch lines), the Windows user name (the snapshot's `Logs path` and `Data path`, and logged paths), and the code from a pasted share link when its resolve fails (`MainViewModel`, two lines). Up to three 25 MB files.

**Decided:**

- **The "something broke" form asks for the version, the channel, the Windows version and the snapshot's text without its two path lines.** It says not to attach the bundle or a log, and gives support@626labs.dev for them. Two required checkboxes say so again. Blank issues are off.
- **The FAQ says the same**, and names the email as the route for someone with no GitHub account. It answers what people write: one window where two were launched, Roblox already running, SmartScreen, "Error Code: 403", the human check, same server and a different world, how to report.
- **The incident playbook** (`docs/store/incident-playbook.md`) tells six cases apart, puts the feeds first and a binary second, and says which of its parts have never been run.
- **Campaign ids** have a table (`docs/store/campaign-ids.md`); the site's two Store links and the FAQ's now carry one.

**Rejected:** asking for the full bundle with a warning (a warning does not take a posted user id back); a Discord link in the forms or the FAQ (the bot's credential detector is still not verified).

**Left for a release, not done here:** the in-app sentence that says the bundle "contains no secrets" and names Discord only; the share-link code in two log lines; the snapshot's two path lines; a link to the FAQ from About (a new string in nine languages) and from the listing (a Store write).

**Not done, and why:** the drill (a push to every user, the owner's word); the Discord route; ids on the hub, the plugin READMEs and the clan posts (other repos, the owner's posts); the review replies (his click, wording first).

**What would reopen it:** a private attachment route on GitHub; a bundle that leaves the names and paths out by default.

### 2026-12-11 — The packages a runner builds are the release's packages, and the three lanes are the release rule

**Context:** The smoke gate shipped the same day with three isolated lanes "offered, not required": a GitHub runner job that builds, installs and starts the Store packages for x64 and arm64; a Windows Sandbox run that installs the signed sideload file; a rehearsal that shows a release's new surface with a stand-in client. The gate before a Store commit read none of them, and arm64 was allowed as "not started". The owner's rulings that evening: the runner-built packages become the release packages, and the lanes join the rule.

**Decided:**

- **The Store packages come from the lane.** `smoke-lane.yml` builds them; `scripts/smoke/fetch-lane-packages.ps1` takes both from the newest passing run on the release commit, checks each file's hash against the runner's own report, and places package and report together. Both architectures or neither. Bytes built on this PC under the same name are refused unless the caller says to set them aside.
- **`smoke-gate.ps1 -Release` is the rule before a tag and before a Store commit.** x64 and arm64 Store packages each need a passing installed report for their bytes. The sideload file needs two: started unpacked on this PC (both profiles, the walk, nine languages) and installed in the Sandbox. The new surface needs `-Rehearsal <files>`, each with a passing report for the sideload file's bytes, or `-NoRehearsal "<why>"`. Saying nothing fails.
- **One report name per lane** (`.runner.json`, `.sandbox.json`, `.rehearsal.json`, and the local smoke's plain name), so no lane writes over another's evidence.
- **The local rule is unchanged** for a run that is not a release.

**Mine, not the owner's, and his to overrule:** the gate takes the rehearsal as a named file or a stated sentence rather than deciding for itself whether a release has a new surface; the playbook's command runs every rehearsal file in the tree, so a surface an earlier release added is shown again by each later one.

**Rejected:** rebuilding the Store packages on this PC and comparing them to the runner's (two builds of one commit are not byte-identical, so the installed report would be for other bytes); letting arm64 stay "not started" once a runner can start it; a gate that passes when no rehearsal is mentioned.

**Found on the way:** two defects in the merged gate work. A rehearsal report in the report folder crashed the gate before it printed a verdict, and the Sandbox lane wrote its report over the local smoke's. Both are fixed here and both have a self-test.

**Not known:** whether a runner-built package certifies (none has been submitted); whether the fetch works against a real run (it has read made-up folders only: the download was refused in the session that built it); how the rule behaves on the day the lane cannot run. The playbook says what a release does then: it waits, and its report says the packages were not started.

**What would reopen it:** a certification failure traced to the runner's build; GitHub retiring the arm64 runner image; a release whose new surface cannot be cut to a fixture.

### 2026-12-11 — The smoke answers the leftover-clients dialog itself, with Continue and nothing else

**Context:** The owner ruled that the smoke does not refuse while Roblox clients are up, and the design said a startup dialog is answered with "Continue" only. That sentence was in the design, the playbook and the run's notes. It was not in the script. Every real run had no Roblox client up, so RoRoRo never showed the dialog. The first run beside the owner's open game failed with "no main window in 15 s": the dialog is modal and comes before the main window.

**Decided:** `smoke-release.ps1` looks for the dialog on every poll for the main window, in the process it started and no other. It is found by its title in the app's nine languages, read from the resx files. It presses the one button whose name is the `Continue` string, through UI Automation's Invoke, and never a button named by the `ClearStrays` or `CleanUpContinue` strings. Two matches or none press nothing, and the run fails as it did before. Each answer is a note row in the report.

**Rejected:** a setting or switch that skips the dialog on a test-data run (test-only behaviour in the shipped binary, which the owner ruled out); sending the dialog a close (Continue is also its cancel button, so a close answers the same way, but a sent close says nothing about which dialog it reached); pressing by position.

**Measured:** with one game window and one tray client up, a run on a package built from main passes with 24 checks, the dialog answered on all four starts, both clients running afterwards under the same pids, and the app's log saying it kept the idle tray client because another client was running.

**Not known:** the same with more than one game window; an installed package beside a game.

**Owed to the product:** the dialog has no automation ids. Giving its three buttons ids would turn a match on translated words into a lookup, and it belongs in a release, not here.

**What would reopen it:** a reworded title or button (the smoke then stops at "no main window", which is the safe failure); a second dialog before the main window.

### 2026-12-11 — The Velopack Setup gets a lane of its own, before GitHub Latest

**Context:** The release rule starts the Store packages and the sideload file before anything is committed to the Store. The third file a release ships, `RORORO-win-Setup.exe`, is built by `release.yml` when the tag is pushed, after the gate has run. Nothing had ever started one. The owner's five held items are going one at a time; this is the first ("yes to all, and then the next item").

**Decided:** `scripts/smoke/setup-lane.ps1` runs the Setup in Windows Sandbox with no network, and only there. Inside, `scripts/smoke/setup-installed.ps1` does what a person does: a silent install, two starts by the Start-menu shortcut, an outside close each time, the quiet uninstall the uninstall entry names. It reads back the install folder, the file version, the commit stamped into the exe, the uninstall entry, the link scheme, the exit code, the app's log under the smoke's own warning allow-list, and what the uninstall left. The lane sits in Phase 6, before the release is published as Latest. Its report has its own shape and name (`<Setup name>.setup.json`), and `smoke-gate.ps1` passes over it.

**Mine, not the owner's, and his to overrule:** a Setup that fails the lane is not published as Latest until the row is understood. The playbook says so in those words.

**Rejected:** running the Setup on this PC (it installs beside the Store copy and starts a second RoRoRo on the real data folder); asking the gate for the Setup's report (the file does not exist when the gate runs); a runner job that installs it (the runners have a network, and with one the installed copy can fetch and stage an update, so the lane would be reading another build); copying PowerShell 7 into the kit as the Sandbox lane does (the Setup lane needs nothing from it, and the kit stays the Setup and two small files).

**Measured:** the shipped 1.44.0.0 Setup passes in 56 s, 12 checks and 5 named as not run. Asked for 1.43.0.0 it fails five rows and exits 1. Run directly on this PC the inside half refuses and changes nothing.

**Found on the way:** two things. Windows PowerShell 5.1 throws on `@()` around a generic list where PowerShell 7 does not; the lane's first sandbox run passed every row and then lost its report to it, with both self-tests green. The self-test runs under both shells now and hands the verdict a generic list. And **a direct-download uninstall leaves the `roblox-rororo` link registration in the user's hive, naming an exe that is gone.** The app registers it at startup and nothing clears it; `Program.cs` has no Velopack uninstall hook. `docs/PRIVACY.md` says so now. The lane reports it as a note from a short known list, and fails on any other registration left behind.

**Owed to the product:** a Velopack uninstall hook that clears what the app registered (the link scheme, and the run-at-login value when that switch is on). It belongs in a release. On that day the lane's known list is emptied and the note becomes a rule.

**Not known:** whether one Setup-installed version finds, stages and applies the next. Auto-update has been wired since 2026-09-05 and no lane starts it: the sandbox has no network and nothing serves it a release feed. Also not run: the interactive Setup and the SmartScreen prompt, and the walk and the nine languages on the Setup-installed copy.

**What would reopen it:** a Velopack upgrade that changes the install layout or the uninstall entry (the lane then fails by name); a Setup that starts the app after a silent install; a way to serve a release feed inside the sandbox, which would let a lane start the update path.
### 2026-12-11 — The Store commit reads the smoke gate's answer, by package hash

**Context:** The release rule ended in a sentence: the console does not run the gate, so the rule is on whoever runs the commit. The owner said yes to closing that (list item 13, held for his word because it changes another repo) and to merging when ready.

**Decided:** `scripts/smoke-gate.ps1` leaves `smoke-gate.json` beside the reports on every run: the version, whether it ran under `-Release`, pass or fail, each Store package by hash, the lines it printed. It deletes the old record first, so a run that stops early leaves none rather than an earlier pass. The listing console's `commit` (store-listing-console, `engine/smoke_gate.py`), for an app whose config sets `[release] smoke_gate` (RoRoRo only), hashes every package file it is committing and refuses before any request unless the record is a `-Release` pass for this version naming each hash. The one way past is `--smoke-waiver "<the owner's words>"`, at least a sentence, printed and written with the problems it waived to the console's `out/release-log.jsonl`.

**Rejected:** the console running the gate itself (it would need pwsh, this repo's path, the rehearsal list and the sideload file, all of which belong to the release worktree); a flag that turns the check off (the waiver is the only door, and it leaves a line); matching by file name (two builds of one commit share a name and not their bytes).

**Found on the way:** `ship.py --commit-only` called the commit without `--payload`, so it read a default file no app writes. Fixed in the same console PR; without it the gate would never have been seen on that path.

**Not known:** the check on a real commit. The next RoRoRo release is the first.

**What would reopen it:** a release whose packages are committed from a folder the gate did not run on (the record is looked for under the console's `[paths] packages`); a second app that wants the gate.

### 2026-12-12 — A map store is read entry by entry; the aside copy waits on the owner

**Context:** the 2026-12-11 list-store fix left two clauses open: a file that is not JSON is still replaced by the next save, and the map-shaped stores were not examined. The owner handed both to an overnight run ("yes take it overnight while I sleep", 00:03), with a rule: nothing that adds a user-visible string, a new row in `docs/PRIVACY.md`'s table, or a change to `consent.dat` semantics is built without him.

**Found:** a null entry was already salvaged in all four map stores. An entry present with a value of the wrong type was not: one typed read of the whole file threw, the catch returned an empty store with no line at Warning, and the next save wrote it down. Session stats lost every total (and the backfill then replayed 100 history rows and called it everything); streamer identities lost every friend's invented name, and also wrote in place, so a cut-short save reached the same loss; the icon cache refetched every icon, and a byte order mark did it too. Consent has the same hole. So does `settings.json`, outside the four. Detail: `docs/cart-runs/2026-12-12-store-damage-aside/examination.md`.

**Decided:**

- **`StoreShape.ReadMapEntries`** reads a JSON object one entry at a time: an entry that is null, not an object, holds a field of the wrong type, or has a key that does not parse is dropped and counted. Session stats and the icon cache use it; the streamer store does the same in its own loop.
- **Session stats:** a section that is not a map costs that section; a record of the wrong type (peak, longest, streaks) costs the records, not the sections, and turns the backfill latch on when any entry survived, so the history is not counted twice.
- **Streamer identities** save through `<file>.tmp` and a rename, as the other plain stores do. A `.tmp` that lives for one save is not a PRIVACY row; `favorites.json.tmp` already works this way.
- **A file that is not JSON** reads as empty in all three and says so once at Warning (the icon cache said so at Debug).
- **Not built:** the aside copy (a new file in the data folder, so a new PRIVACY row; spec and four questions in `aside-spec.md`), and anything in `consent.dat` (three choices in the examination).

**Measured:** 23 new cases red on `ab9f862a` and green after (10 session stats, 7 streamer, 6 icon cache); a mutation removing the backfill-latch guard fails a test. The streamer store's atomic write is pinned by a source assertion; a cut-short write cannot be staged in-process.

**What would reopen it:** a fourth map store written with a typed whole-file read; the owner's answers on the aside copy or consent; a settings fix.

### 2026-12-12 — The owner's rulings: a damaged store file is set aside, consent and settings are read piece by piece

**Context:** the overnight run parked the aside copy and consent for the owner, and found `settings.json` with the same hole. At 06:14 he took every recommendation on the aside copy, chose option 1 for consent (record by record), and said to build the settings fix.

**Decided:**

- **`settings.json`:** when the ordinary read throws, each setting is tried on its own; one that throws reads as its default and the rest are kept. No code per setting, so a setting added later is covered. The fast startup language read shares it. `AppSettings` takes an optional logger.
- **`consent.dat`:** record by record. A record that cannot be read but names a plugin makes that plugin ask again even beside a good record, so an ambiguous record never grants. A file that does not decrypt or is not JSON says so once. Saves go through `<file>.tmp` and a rename. The owner did not name the temp-file save; it grants nothing new and was added on that reasoning, so drop it if he disagrees.
- **The aside copy** (`Core/StoreAside`): before a save replaces a file whose last read left something behind (not JSON, a wrong shape, a lost section, a dropped entry), the file is renamed to `<file>.corrupt-<yyyyMMdd-HHmmss>` (UTC, the vault's stamp), once per file per run, and only if the file on disk is still the one read (length and last-write time). A file that cannot be moved is copied; one that can be neither stops the save. Seven stores: favorites, private servers, history, stats, streamer identities, settings, consent (still encrypted). Not the icon cache. Never read again, never deleted. One row in `docs/PRIVACY.md`.

**Measured:** settings 7 cases and consent 9 red on the old reads, green after; the aside has 21 cases, and 9 fail with the call switched off. Mutations on the consent doubtful-record rule are caught.

**What would reopen it:** a store that is damaged on every write (asides pile up; a cap would then be the answer); a read that fails with an I/O error, which still reads as empty in four stores and is not yet set aside (found during this build, not changed).

### 2026-12-13 — The plugin update client follows redirects, and is the one anonymous client that does
**Context:** the anonymous feed clients (`IRobloxStatusApi`, `IGamePulseApi`, `IRobloxUpdateProbe`) set `AllowAutoRedirect=false` so a moved feed is seen. The update check reads `manifest.json` from the link a user pasted, and a GitHub `releases/latest/download/` link is a redirect by design.
**Decision:** the named client `PluginUpdateCheck` keeps `UseCookies=false` and follows at most 5 redirects. `ManifestProbe` refuses a final address that is not `https` and caps the body at 64 KB. The exception has its own test beside the anonymous-clients test.
**Consequences:** a host's Set-Cookie is never kept or replayed. A moved link is followed, not reported; an author who needs a notice at a fixed address must publish at one that follows the newest release.
**Evidence:** `App/RobloxHttpClients.cs`, `Core/Plugins/ManifestProbe.cs`, `PluginUpdateCheck_PrimaryHandler_HasUseCookiesFalseAndFollowsHttpsOnly`.

### 2026-12-13 — An update asks first and replaces second, and unpacks beside the old folder
**Context:** the old update path wiped the installed folder before it knew the new files were good, and a failed re-install by link left no working plugin.
**Decision:** Update reads the manifest and shows the consent sheet before any download. Capabilities granted earlier arrive ticked; new ones arrive unticked and marked "New in this version". Then it downloads, verifies, unpacks into `<id>.incoming`, stops the plugin, renames the old folder to `<id>.previous`, renames the new one into place, and deletes `.previous`. If the second rename fails, the first is undone. A fresh install uses the same unpack-beside-and-swap. Startup clears or restores leftovers, and the registry scan ignores both suffixes.
**Consequences:** a cancel or a failure before the swap leaves the installed version untouched and running. Disk holds two copies for a moment.
**Evidence:** `App/Plugins/PluginInstaller.cs`, `App/Plugins/PluginsViewModel.cs`, `PluginInstallerTests`, `PluginsViewModelLaunchConsentTests`.

### 2026-12-13 — The install link is kept only in `consent.dat`
**Context:** the check needs the link a plugin was installed from, and a pasted link can carry a secret in its query string.
**Decision:** `ConsentRecord.InstallSource` holds the link, DPAPI-encrypted with the rest of the record. It is never logged (the installer's "install starting" line no longer carries it; plugin banners replace any address with `<url>`) and never written to `plugin-updates.json`, which is plain JSON and holds only the check time, the version seen, the outcome and, for a plugin that needs a newer RoRoRo, the version it needs. Revoke and uninstall remove the link with the record. A record from an older file has no link and reads as "no update address yet", not as damage.
**Consequences:** a plugin installed before v1.45 is not checked until the user installs it once more from its link.
**Evidence:** `App/Plugins/ConsentStore.cs`, `Core/Plugins/PluginUpdateStore.cs`, `docs/PRIVACY.md`.

### 2026-12-13 — The supervisor drops the pid mapping before it kills
**Context:** a stop RoRoRo caused could be read by the exit handler as the plugin stopping on its own, and counted toward "keeps stopping". A plugin that exited 0 right after starting (a second copy losing its single-instance mutex) had the same effect.
**Decision:** `PluginProcessSupervisor.Stop` and `StopAll` remove the plugin's pid mapping first, then kill. Exit code 0 within 10 s of starting is `ClosedAtStartup`: it leaves the failure count, its banner says another copy may be running, and it offers no Restart.
**Consequences:** a stop we cause is never reported as a plugin stopping. The banner points to Launch on the row.
**Evidence:** `App/Plugins/PluginProcessSupervisor.cs`, `PluginHealthTests`.

### 2026-12-14 — The 1.45 letter names RequestInstall; #360 and the query-string fix move to 1.46
**Context:** the 1.45 reviewer letter's delta line and section 3 were measured before items 13 and 14 added `RequestInstall`, so they said 1.45 adds no capability, RPC or contract change. The approved "Unchanged" paragraph said the app never contacts an address the user did not paste, and a plugin's install request reads `manifest.json` at an address the plugin gave, before the click. Three calls were open: the letter's wording, the Plugins-window read that "about once a day" leaves out, and whether PR #360 and the query-string address fix ride 1.45.
**Decision (the owner, "Go with these"):** the letter names the RPC, its capability, the requested install's reads and 16 new strings, and "Unchanged" gains one exception sentence for the requested manifest read. The code keeps the Plugins-window read; `docs/PRIVACY.md` names it, and the approved paragraph stays as approved. PR #360 (the Store build's link to the web plugin page) waits for 1.46, because it would make "no discovery surface" untrue. The query-string fix waits for 1.46: 1.44 builds the address the same way, so 1.45 adds no new exposure.
**Consequences:** the 1.45 letter is 5578 characters. The plugin contract's comment on `RequestInstall` now gives the shipped order (manifest, sheet, then download).
**Evidence:** `docs/store/reviewer-letter-1.45.0.0.md`, `docs/PRIVACY.md`, `src/ROROROblox.PluginContract/Protos/plugin_contract.proto`.

### 2026-12-14 — 1.45 is stamped; the release runs to the Store commit, and the commit waits
**Context:** the owner asked for the 1.45 Store submission ("Start the RoRoRo 1.45 Store submission. You have my explicit approval."). It is the first release under the 2026-12-11 smoke rule. The 1.44 word named the commit to certification; this one says "start".
**Decision:** the release runs through the stamp, the merge, the runner lane, the sideload build, the smoke lanes, the gate, the tag and the API half of the submission (`apply`, packages, `captions`, `verify`). The commit to certification waits for the owner's word, and the listing console refuses it without a `smoke-gate.ps1 -Release` pass for 1.45 in any case. The listing audit found one gap and left it for the owner: the long description's privacy paragraph lists every outside contact RoRoRo makes, Status.io included, and does not name the daily read of an installed plugin's `manifest.json`.
**Consequences:** the listing writes What's new only, unless the owner takes the proposed privacy sentence (then eight translations and a verifier round before the commit).
**Evidence:** `docs/store/submission-packet-1.45.0.0.md`, `docs/store/whats-new-1.45.0.0.md`, `docs/store/release-notes-1.45.0.0.md`.

### 2026-12-14 — The 1.45 listing names the daily plugin read
**Context:** the 1.45 listing audit found that the long description's privacy paragraph names every outside contact RoRoRo makes, except the daily read of an installed plugin's `manifest.json`.
**Decision (the owner, "yes do it"):** one sentence follows the Status.io sentence in all nine sheets. It says the read happens about once a day, sends nothing about the user, and can be turned off in Settings. The cloud verifier read the long description in eight languages, one per call. It raised no flag on the new sentence. Its 4 "revise" verdicts were all on older text: de and es rule 3 on shipped labels, fr on a bullet shipped since 2026-09-05, and pt-br with no issue listed.
**Consequences:** the listing PR (#366) merged after the tag, so the tag's tree lacks the sentence. The Store console reads its copy from `7d81cede`, not from the tag.
**Evidence:** `docs/store/listing-copy*.md`, `docs/store/listing-translations-1.45-description-delta.json`, `docs/store/submission-packet-1.45.0.0.md` section 7.

### 2026-12-14 — A plugin release between the stamp and the tag fails the tag; 1.45's GitHub build runs from main
**Context:** Ur OCR shipped 0.5.0 and 0.5.1 on 2026-12-13, after the 1.45 stamp. The `v1.45.0.0` tag push ran `release.yml` (run 49331605470), and its plugin catalog drift check failed: the catalog at the tag commit `34d904d6` still said 0.4.0. No draft was made. The app reads the catalog from the latest GitHub release, not from its own files, so the Store packages were not affected.
**Decision (the owner, path A):** #366 bumps the catalog to 0.5.1. After main CI passed, `release.yml` was dispatched from main as 1.45.0.0 (run 49362746073, draft). The tag stays on `34d904d6`. Moving the tag would have broken the stamped-commit check on the runner-built Store packages that had already passed the smoke.
**Consequences:** the direct-download Velopack build carries `7d81cede`, not the tag's commit. Its app code is the same; only docs and the catalog differ. The Setup lane was run with `-Tag 7d81cede… -RequireTagCommit`, and it passed 12 checks, with 5 not run by design. Next time, run `scripts/check-plugin-catalog-drift.ps1` before `finalize-store-build.ps1 -StampOnly`.
**Evidence:** `docs/store/plugins-catalog.json`, `.github/workflows/release.yml`, `dist/smoke/1.45.0.0/RORORO-win-Setup.setup.json` (local).

### 2026-12-14 — 1.45 committed to certification; the console's own gate did not run
**Context:** the owner said "yes commit it to certification". Submission 1152921505702709570 was created through the API with Manual publish. It holds all 12 listings, the two runner-built packages (hashes match the gate's record) and the reviewer letter (saved on the Additional Testing Info page and hash-matched after a reload).
**Decision:** the commit ran at about 12:46 CST, and its status is CommitStarted. The console clone on this PC was on `chore/rororo-live-1.44`, which lacks the smoke-gate refusal (store-listing-console #68), so the console's check did not run. Master's `smoke_gate.check()` was run afterward on the same payload. It found no problems: `release=True pass=True`, with both hashes named.
**Consequences:** the rule held, because `smoke-gate.ps1 -Release` passed for these hashes, but the enforcement was missing. Before a Store commit, check that the console clone is on current master. The 1.45 pin is store-listing-console #72, merged as `cec69c6`.
**Evidence:** `docs/store/submission-packet-1.45.0.0.md`, store-listing-console `apps/rororo-live/config.toml`.

### 2026-12-14 — The 1.45 network trace ran after the commit, with Ur Score on a test folder
**Context:** the 1.45 reviewer letter says the daily plugin check is visible in any network trace as one GET of `manifest.json` from the pasted address. Before the commit, the smoke had seen that read only against `smoke.invalid` behind a network cut.
**Decision (the owner, "yes run the trace with Ur Score"):** a dev build on a test data folder installed Ur Score from its GitHub link, and the Plugins window was reopened to fire the window-open check. The install starts the plugin by design (`CompleteInstallAsync`), so Ur Score ran for 42 s on the test host with no accounts; the session had said it would not start, and said so after.
**Consequences:** the check wrote one row (`seenVersion` 0.7.0, outcome `current`); the install wrote none. The only new remote during the check was GitHub's front end (140.82.112.4). No file holds the link as text. Request headers were not observed. The letter's claim stands as written.
**Evidence:** `docs/store/submission-packet-1.45.0.0.md` ("Letter, owed on submission day", item 2), `dist/smoke/1.45.0.0/trace-1.45.json` (local).

### 2026-12-15 — 1.45 shipped on both channels; the sideload certificate is read from the package
**Context:** the owner clicked Publish at about 13:10 CST, and the public catalog served 1.45.0.0 within minutes. GitHub Phase 6 attaches the sideload package and `dev-cert.cer`. The repo root holds a `dev-cert.cer` whose thumbprint (`4D745C22…`) is not the package's signer.
**Decision (the owner, "yes publish it and set Latest"):** the release attaches the certificate from the v1.44.0.0 release, whose thumbprint (`8232F92D…`) equals the 1.45 sideload package's signer, and was published as Latest at 13:27 CST after `verify-published.ps1 -StoreOnly` passed.
**Consequences:** `verify-published.ps1` passed 7 of 7 after Latest. A release that attaches the repo-root file would give sideload users a certificate that does not match the package, and the install would fail. Read the signer with `Get-AuthenticodeSignature` before attaching, every release; the stray file should be renamed or removed.
**Evidence:** `docs/store/submission-packet-1.45.0.0.md` ("Shipped"), `docs/feature-ledger.md`.

### 2026-12-17 — Rest test readout: rest did not clear the human check; no Rest state
**Context:** the 48-hour rest test (set 2026-12-05) benched PapasbbBri and ItsJustEste from joins and kept ItsJustEstePapa and CECPapa in use. The bench ended 2026-12-06 17:00 CST, and the readout ran 11 days late. Roblox's client logs of both benched accounts' first launches after the bench were gone by then.
**Decision:** no Rest state in RoRoRo on this evidence. PapasbbBri rested about 63 hours and was challenged mid-session on 12-09. ItsJustEste rested about 8 days and shows no check since. No account of the four shows a check in the 12-16 and 12-17 client logs, so the flag lapsing over time fits as well as rest does.
**Consequences:** the next bench reads its first launch's client log the same day, because Roblox keeps about a day of logs. A 403 on `platform-chat-api/v1/get-conversation-metadata` (PapasbbBri only) is a chat request and is not a human check.
**Evidence:** `docs/investigations/2026-12-04-human-check-ledger.md` ("Readout"), RoRoRo's log 12-05 to 12-17, Roblox's client logs from 12-16 and 12-17.

### 2026-12-18 — A refused private-server join counts as a check only with Roblox's mark or a check page after it
**Context:** on 2026-12-15 a squad relaunch into a private server met a human check that 1.44 did not show: the refused join was on `gamejoin.roblox.com/v1/join-private-game`, a path with no known-answer row. Its one case was read from RoRoRo's own log; Roblox had deleted the client log, so whether the line carries `challengedByGcs` is unknown. No `join-private-game` line was in the 11 client logs on disk on 12-18.
**Decision (owner, 2026-12-18, "Guarded build"):** `ClientLogSignals` reads the path as `JoinRequestKind.PrivateServer`. With `challengedByGcs` it counts like `join-game` and `play-with-user`. Without the mark, `LandingFold` holds it as `UnconfirmedRefusal`, which is not a state and holds nothing; a `challengeDisplayed` within 60 s makes it `CheckWaiting`, and a join clears it. Rejected: counting any 403 there (a 403 for another reason, such as no access to the server, would hold the account and alert); waiting for a raw sample (private servers carry the owner's squad launches).
**Consequences:** the watch logs once per log when it holds an unmarked private refusal. `join-game-instance` (server-instance targets) is still unsampled and shows nothing. Keeping a copy of client logs that show an unsampled shape is a separate design with a privacy question (the logs hold other accounts' ids), not in this change.
**Evidence:** `docs/cart-runs/2026-12-10-say-why-not-landed/live-run.md`, `known-answers.md`; dashboard task `task-1797570267026-s0fowxshu`.

### 2026-12-18 — A drop alert nobody routed goes to the desktop; "routed nowhere" names its cause
**Context:** on the owner's PC the 12-18 human-check alert, the 12-15 disconnect alerts and the memory alerts all logged "routed nowhere". His `discord.dat` dated from 2026-08-10, before per-kind lists: `DroppedOutDestination` and `MemoryWarningDestination` were None, no list keys, nothing muted. Drop alerts, and since 1.44 the human-check alert that rides `AlertKind.AccountDroppedOut`, started with no destination on every install that had not ticked a box, a fresh one included. Idle alerts reached him only because `IdleDestinations` defaults to the desktop.
**Decision (owner, 2026-12-18):** `DroppedOutDestinations` is null until chosen, and null routes to the desktop notification. A pre-list file with a singular choice keeps it; an empty list (every box unticked) stays off; the null list is left out of the file so an older binary reads its own empty default. Memory warnings stay opt-in. The "routed nowhere" line now names the cause per kind (muted, inside the quiet period, or no destination), keeping the prefix `tools/MetricSmoke` matches. A pre-list file whose singular None was a deliberate choice cannot be told from one never chosen; it now gets the desktop.
**Consequences:** a fresh install's Alerts status line reads "Desktop only" instead of "No alerts yet". No new strings.
**Evidence:** dashboard decision `Wr3nCGqFcekw1ygKvWru`, task `task-1797613896852-jsp8515ot`; `AlertRouterTests`, `DiscordConfigStoreTests`, `AlertStatusLineTests`.

### 2026-12-18 — A pasted-link and a catalog install ask before they download
**Context:** installing Ur Plug 0.1.0 by pasted link on 2026-12-15, the consent sheet took a long time to appear. `PluginsViewModel.InstallAsync` downloaded and unpacked the whole `plugin.zip` (63 MB for a self-contained plugin) before showing the sheet, and a cancel then deleted the folder. The update path and a plugin's install request (1.45) already asked first. The catalog install calls the same method.
**Decision:** the pasted-link install reads the manifest, runs `EnsureHostCanRun` (so "needs a newer RoRoRo" comes before the sheet), shows the sheet, and only after the click calls `InstallManifestAsync`. A cancel fetches nothing past the manifest and writes nothing. No behaviour change for an already-installed id beyond that: the install still swaps over it after the click.
**Consequences:** `PluginInstaller.InstallAsync` has no production caller; tests still use it. Tests in `PluginUpdateTests` count the requests made before the sheet.
**Evidence:** dashboard task `task-1797397163134-ykpcr0mri`.

### 2026-12-18 — A pasted install link with a ? or # part is refused before any fetch
**Context:** the installer adds `manifest.json` and `plugin.zip` to the end of the link it was given. A link with a query string turned `?token=x` into `?token=x/manifest.json`, so a signed or tokened download link failed in a confusing way, and a `#` part was never sent at all. The owner ruled on 2026-12-14: in 1.46, refuse such a link at paste time with a clear sentence, in nine languages.
**Decision:** `PluginsViewModel.InstallAsync` refuses a pasted link that contains `?` or `#` before it reads anything. The check reads the text, so a link that does not parse is refused the same way. The banner is the new string `Plugin_InstallAddressHasQuery`; the log line names no address; the pasted text stays in the box for the person to edit. The check is not in `PluginInstaller.NormalizeAddress`: a stored install link from an earlier version that carries a query must still reach the update check, and the catalog links carry none.
**Consequences:** a plugin author who serves downloads behind a query-string token cannot be installed by link. That is the ruling; supporting such links would need the installer to build each file address from the link's path, not its end. Tests that pasted a link with a fake secret in the query now put the fake secret in the path.
**Evidence:** dashboard task `task-1797221932859-uglei209u`; `PluginUpdateTests.APastedLinkWithAQueryOrAFragment_IsRefusedBeforeAnyFetch_AndNeverLogged` (4 cases, all fail with the check disabled).

### 2026-12-18 — The Store update log line gives a count, not a version
**Context:** on 2026-12-14 the Store 1.43 build logged "Store update check: 1 update(s) waiting (1.43.0.0); this install is 1.43.0." while 1.44.0.0 waited; the Store installed 1.44 minutes later. `StoreContextUpdateProbe` read the version from `StorePackageUpdate.Package`, which is the package installed now, the one the update applies to.
**Decision:** the probe's seam returns the number of waiting updates and nothing else, and the Information line reads "{Count} update(s) waiting; this install is {Running}." No field of `GetAppAndOptionalStorePackageUpdatesAsync` carries the new version, so the line claims none. The update button already used the count only.
**Consequences:** the log no longer says which version waits. The release log, Partner Center or the Store page says that.
**Evidence:** dashboard task `task-1797302916010-qn19glzzd`; `StoreContextUpdateProbeTests.AFoundUpdate_IsLoggedAtInformation_WithTheCountAndThisInstallsVersion_AndNoOfferedVersion`.

### 2026-12-18 — Every save retries its last move (AtomicFile, ported from Ur OCR)
**Context:** RoRoRo saw three `UnauthorizedAccessException` on `File.Move(tmp, path, overwrite: true)` in one night with Defender on, and listed "store saves have no retry" as backlog (decision ZfHZBcB560F78HJDYI3c). Ur OCR shipped a fix in v0.5.1 (decision bBCE32uaSWo8WJy1C1DU). On main, 19 save sites in 17 files moved their temp file with no retry.
**Decision:** one helper, `Core/AtomicFile`, with `Move` and `MoveAsync`, retries the move up to 8 times, 10 to 640 ms apart (about 1.3 s). Two changes from Ur OCR: only the move is retried, because each site writes and flushes its temp file its own way; and a missing file or folder (`FileNotFoundException`, `DirectoryNotFoundException`) is not retried. Async saves wait with `Task.Delay`. The vault (`AccountStore`, `File.Replace` with its own heal path), the sign-in file aside (`RobloxSignInReset`) and `AppStorageDefender` (its own retry) stay as they were.
**Consequences:** a save that meets a held file now takes up to about 1.3 s longer before it fails, including `LastExitRecorder` at exit. `AtomicFileFenceTests` holds the allow-list exactly. The vault's `File.Replace` path is not reviewed for the same race; that is its own item.
**Evidence:** dashboard task `task-1797253607651-uytbxl0mp`; `AtomicFileTests` hold the real destination open with no sharing. With retries off, 4 behaviour tests failed; with one site put back to a bare move, the fence failed.

### 2026-12-18 — Contract 0.16.0: plugins read the UI language and the installed-plugins list
**Context:** Ur Plug is English only while RoRoRo speaks nine languages, and it can show installed and update state only after a click, because the contract had no locale and no list of installed plugins (dashboard tasks `task-1797438216119-dwf4o240j` and `task-1797438216119-hrby043vf`).
**Decision:** three additive RPCs, NuGet 0.16.0; the wire version the handshake compares stays "1.0". `GetUiLanguage` and `SubscribeUiLanguageChanged` send a BCP 47 name ("en" for the neutral catalog) and are ungated, for the theme's reason; the language switches live, so it is state with a stream that sends the current value on subscribe. `GetInstalledPlugins` answers the id and version of each installed plugin, the caller included, and nothing else, behind a new capability `host.queries.installed-plugins` with its own consent-sheet line (the owner's ruling, 2026-12-18: the list tells a plugin what else the person runs, so it does not ride `host.commands.request-install`).
**Consequences:** the language source is an optional ctor parameter like the theme source, held by a wiring test. `IInstalledPluginsLookup` gained `All()`. A test pins `InstalledPluginInfo` to its two fields, so a third field needs its own decision. The NuGet package is published by hand from the `publish-nuget` workflow after the merge.
**Evidence:** `PluginLanguageAndInstalledListTests`; with the list ungated, the stream's first send removed, or the feed left out of the app wiring, one test failed for each.

### 2026-12-18 — An unsampled join refusal keeps a scrubbed excerpt of its client log
**Context:** `ClientLogSignals` recognises only shapes with a known-answer row. A 403 on any other join path is logged as "no sample" and shown nowhere, and Roblox deletes its client logs in about three days, so the shape is gone before anyone reads it. `join-game-instance` has stayed unsampled for that reason. The owner ruled "excerpt, local, capped" (dashboard decision AAo3LLLRwTk3EQgzOsRA) over a whole-log copy, an off-by-default setting and not building it.
**Decision:** at the two moments the watch logs as unsampled (a 403 on a path `UnsampledRefusedJoinPath` names, and a private-server 403 without Roblox's challenge mark), `ClientLogWatch` notes the refused line. After 60 s, or as soon as the log stops being followed (the loop stops when no client is left), `ClientLogExcerpts` re-reads that one log read-only, cuts the line and 20 lines either side, removes cookie, `.ROBLOSECURITY` and authentication-ticket values, and writes `client-log-samples\<time>-<shape>.txt` through `AtomicFile`. Each save deletes past 10 files and anything over 30 days. The header names the log by file name only. Not sent anywhere and not in the support bundle. Design: `docs/superpowers/specs/2026-12-18-client-log-excerpts-design.md`.
**Consequences:** a refusal noted less than 60 s before RoRoRo exits keeps no excerpt; the Roblox log is still on disk for about three days. The excerpt holds Roblox user ids, place ids and server ids (a PRIVACY.md row says so). AppData sites move from 19 to 20.
**Evidence:** `ClientLogExcerptsTests` and the excerpt tests in `ClientLogWatchTests`; with the closed-log rule, the ticket scrub or the 10-file cap removed, one test failed for each.

### 2026-12-18 — The support bundle's redactor removes the cookie by shape, not only by name
**Context:** the v1.36 cookie blast-radius audit (L1, Low) found that `RedactSecrets` fired only on a line containing `.ROBLOSECURITY`. A bare cookie value logged without its name would go into `logs/*.log` in the bundle as written. No code path logs one today.
**Decision:** one shared helper, `Core/Diagnostics/SecretScrub.Line`, removes a cookie-shaped value, a `.ROBLOSECURITY` value and an authentication-ticket value. The client log excerpts (1.46) and the bundle both call it, so the rule lives in one place. The bundle keeps its older, stricter rule on top: a line that still names the cookie loses everything after the name.
**Consequences:** a ticket-shaped `ticket=` or `authticket:` value in a RoRoRo log now reaches the bundle as `[removed]`. The ticket rule can remove more than the ticket on a launch URI (it stops at whitespace, `&`, `;`, `,` or a quote), which is the safe side.
**Evidence:** `SupportBundleRedactionTests` (6); with the shared scrub taken out of the bundle path, 4 of them fail. Dashboard task `task-1793937987253-23fsyys8f`.

### 2026-12-19 — The Sandbox lane runs on an idle PC; its walk fails under host load, not on the build
**Context:** on 2026-12-18 the 1.46 sideload package failed the Windows Sandbox lane's installed walk 3 of 3 times, at different routes each run (10/15, 14/15, 10/15; UI Automation elements not found, or the shell window not stable within 8 s). The app log was clean and the exit code 0 each time. The runner lane passed the same code 6 of 6 times, installed walks included.
**Decision:** treat it as the environment and rerun on an idle PC, not rerun until green. The control was the 1.45 sideload package, which passed 15/15 in the same lane on 2026-12-14: it failed the same way that night (10/15). This PC was running at least 6 Roblox clients (about 1.4 GB each), CPU 56%, 6.4 of 32 GB free. With them closed (CPU 8%) the next run passed 15/15, and the gate passed.
**Consequences:** before the Sandbox lane, close the Roblox clients. The walk's fixed waits (8 s to stabilise) are too short for a starved Sandbox; a preflight warning on host load, or waits that scale, would make the failure say why. The unpacked smoke on the host passed both walks with the clients running, so the host lane is not affected.
**Evidence:** `docs/store/submission-packet-1.46.0.0.md` section 6; the three failing reports and the 1.45 control report were kept outside the repo. Dashboard decision `JBjRgqSxdrxORGsriIeJ`.

### 2026-12-25 — Who holds the singleton name is asked in full, and the contested banner shows only for Roblox
**Context:** `IsHeldElsewhere()` was true for Roblox and for a compatible tool alike. A compatible tool's Mutex is a shared lock and multi-instance works, yet the banner then said Roblox had the lock. The launch warning needed the same split, or it would have warned about launches that work.
**Decision:** `IMutexHolder.HeldElsewhereBy()` answers `None`, `CompatibleTool` or `Roblox`, testing the Event first. `MutexContestedWatcher` reports contested only for `Roblox`. `IsHeldElsewhere()` stays as that answer compared to `None`; its one production caller was the watcher, so it now has none.
**Consequences:** a shared lock raises no banner. Built for 1.47, not shipped.
**Evidence:** `8c6279e8`, `a1d1a836`; `MutexHolderTests`, `MutexContestedWatcherTests`.

### 2026-12-25 — Every launch names its one-window mode: a required parameter and a source fence
**Context:** a launch in the one-window state goes to the window already open, and RoRoRo said nothing. A check that each entry point has to remember is a check the next entry point forgets.
**Decision:** `LaunchAccountAsync` takes `OneWindowMode` (`Ask`, `Refuse`, `Checked`) with no default. `OneWindowEntryFenceTests` reads the view model: every call names a mode, and `Checked` appears only in the batch and Recycle methods that asked first.
**Consequences:** a new launch path does not compile until it chooses. A new `Checked` caller needs a row in the fence that names the check in front of it.
**Evidence:** `6a065c69`; `src/ROROROblox.Tests/OneWindowEntryFenceTests.cs`.

### 2026-12-25 — Launch anyway on a batch opens only the first account
**Context:** in the one-window state each further launch in a batch goes to the same window, one after another, and ends on the last account.
**Decision:** Launch All and Squad Launch ask once. Launch anyway launches the first account the batch would have launched (the first direct row, because a join-via-friend row waits for somebody else) and the banner counts the rest, once that launch has happened. Cancel launches none.
**Consequences:** the other accounts are not tried. The PRD marked this as assumed; the owner has not ruled on it. The check is read once at the click, so a lock lost in the middle of a batch is not caught.
**Evidence:** `97941ffa`, `0aa4d928`; `OneWindowLaunchTests`; `docs/cart-runs/2026-12-25-launch-warning/prd.md`.

### 2026-12-25 — Auto-rejoin checks before it stops, and a refused rejoin keeps the client (pending the owner's confirmation)
**Context:** auto-rejoin stops the dropped client and then relaunches it. Refusing only at the relaunch would close the window and open nothing. The PRD said a refused relaunch is dropped, not queued.
**Decision:** `RejoinAsync` runs the check before the stop, with the account's own client left out of the count. Refused: nothing is stopped, no budget is spent, the row says why, the log says it once per wait, and a later tick tries again. This departs from the PRD's "drop": nothing has been stopped, and the person's auto-rejoin setting is a standing request. A relaunch already owed after a stop is still dropped when refused, as the PRD says.
**Consequences:** an account can rejoin with no click once the state ends. **Pending the owner's confirmation.**
**Evidence:** `0f2e539a`; `OneWindowLaunchTests`; `MainViewModel.RejoinAsync`.

### 2026-12-25 — The startup auto-launch is refused; the Start button and the tray double-click ask
**Context:** the spec said no launch runs at startup on its own. `LaunchMainOnStartup` does, and it went through the Start button's command, so it would have put a question up with nobody there to click it.
**Decision:** the setting's launch has its own entry, `StartMainOnStartupAsync`, which passes `Refuse`. The button and the tray double-click keep `StartMainCommand`, which passes `Ask`.
**Consequences:** with the setting on, a start in the one-window state launches nothing and the main's row says why. A fence holds the startup path off the button's command.
**Evidence:** `0f2e539a`, `0750c1cd`; `OneWindowEntryFenceTests.TheStartupLaunchOfTheMain_TakesTheStartupEntry_NotTheButtons`.

### 2026-12-25 — The launch warning is 700 px wide, render-tested in 9 languages, and the release smoke cannot route it
**Context:** at 560 px French put Cancel alone on a second button row, and German and pt-BR did the same at 640. The smoke opens surfaces by UI Automation on a profile with no Roblox window.
**Decision:** the window is 700 px. `OneWindowLaunchWindowRenderTests` checks every line and button in all 9 languages. `docs/ui-coverage.json` records it as not routed: every trigger is a launch control on the deny list, the profile has no Roblox window, and no switch is added to open it for the smoke.
**Consequences:** no release lane starts this window. A sandbox rehearsal could, and would need a stand-in that holds the singleton name and a step that clicks Launch.
**Evidence:** `2136d78d`, `91276b4c`; `docs/ui-coverage.json`.

### 2026-12-27 — The local release smoke runs on a quiet PC; 3 walk failures under load were not a code fault
**Context:** the 1.47 sideload smoke failed its UI walk in runs 1 to 3, on a different page each time. Runs 1 and 2 had 6 Roblox game windows open; in run 3 RoRoRo's start was ending 6 hidden clients. The app log was clean each time. The runner lane passed 38 of 38 on x64 and arm64 on the same commit.
**Decision (the owner, "yes run the smoke a 4th time"):** run 4 on a quiet PC, which passed 27 of 27, is the report the gate read. The failed reports stay as evidence in the packet, not in `dist/`.
**Consequences:** close every Roblox game before the local smoke and the Sandbox lane. A walk failure on a loaded PC is re-run quiet before anyone digs.
**Evidence:** `docs/store/submission-packet-1.47.0.0.md` section 6; dashboard decision kz8uxopV5nJPScPEjJvt.

### 2026-12-27 — 1.47 published on certification with no Publish click; the publish mode is read before every commit
**Context:** the session told the owner 1.47 would wait for his Publish click, carrying `Manual` over from 1.43.1 and 1.44. After the commit the submission read `targetPublishMode` Immediate, and certification published it in under 45 minutes. 1.46 also went live with no recorded click.
**Decision (the owner, "let it go live as it is"):** no discard. The content was what he had approved: the gated packages by hash, the reviewed What's new and the pasted reviewer letter.
**Consequences:** before every Store commit the session reads `targetPublishMode` and says in the commit ask whether the release publishes on certification or waits for Publish now. After the commit the only lever is `discard`.
**Evidence:** submission 1152921505702855978; dashboard decisions 2AZ8BjnEOGPKUjacce10 and dVerwHcRPKWEY9hSUVEz.

### 2027-01-01 — The Store edition links to the plugin web page, and the reviewer letter says so briefly
**Context:** #360 puts a link to `626labs.dev/rororo-plugins.html` on the Store edition's Plugins page. Every letter from v1.22 to v1.47 said the Store edition has no discovery surface, which is why #360 was held out of 1.45 to 1.47.
**Decision (the owner, "are we over explaining", then "yes swap it in"):** ship it, and the letter names the link as the change to that sentence in five lines, with no plugin named. The Store What's new leaves the link out, by the listing house rule.
**Consequences:** 1.48 certified and published in about 1 h 25 min with this letter. If a later certification objects, hide the link on the packaged build.
**Evidence:** submission 1152921505702918439; `docs/store/submission-packet-1.48.0.0.md`; dashboard decisions VX4yZVyxMjR9KofQh79K and kBgHBIcZRska8IzXxNS4.

### 2027-01-01 — Roadmap 8: the ceiling stays and follows Roblox, drift clears on a join, and Update Roblox sits in four places
**Context:** on a Roblox update day a batch launch meets the update halfway and fails (the owner's report; the mechanism is not measured). The compat check meant to warn about a new Roblox version had never fired, and its ceiling dated from 2026-07-10.
**Decision (the owner, 2027-01-01):** the ceiling stays and is raised automatically when Roblox ships, with no confirm step. The drift sentence is a plain statement and shows until a launch on that version succeeds on this PC. With games open, Update Roblox offers to close them or to leave them on the old version with a warning. Update Roblox is on the Roblox line, in Tools, in the tray, and offered before a batch, not on a single launch. Calls written as Assumed and not ruled by the owner: the 5-minute cap, no offer for a batch nobody clicked, the plugin reason `roblox-updating`, and no download from the web.
**Consequences:** RoRoRo now starts Roblox's own installer on a click, which the next reviewer letter names. The spike has not run, so nobody has seen that the installer updates Roblox when started with no arguments, or that it shows up mid-batch. The hourly ceiling job is built apart and held on another branch. Built, not released.
**Evidence:** `docs/cart-runs/2027-01-01-roblox-update-action/` (scope, prd, spec); `RobloxUpdaterTests`, `RobloxUpdateFlowTests`, `UpdateBeforeBatchTests`, `RobloxUpdateHoldTests`, `MidBatchUpdateTests`, `SeenWorkingVersionTests`, `CompatDriftLineTests`.

### 2027-01-01 — Correction: the pre-warm gate already reads the version fresh on every batch click
**Context:** the roadmap 8 scope guessed that a batch misses an update because the update check runs every 30 minutes.
**Decision:** the guess is wrong. `MainViewModel.DecidePreWarmAsync` calls `IRobloxUpdateProbe.GetUpdateStateAsync()` on each batch click. The offer before a batch uses that same reading and adds no read.
**Consequences:** the cause of the failed batch stays unmeasured. One real update day, read from RoRoRo's log and Roblox's, is still owed.
**Evidence:** `DecidePreWarmAsync`; `NoFeedInLaunchPathFenceTests`, which allows that one call by name; spec, "Corrections to the scope and PRD".

### 2027-01-01 — The 2026-11-26 ruling that left the drift banner broken is reversed
**Context:** on 2026-11-26 the owner ruled that the version-drift banner stays as it is, unable to fire, with a source fence against a repair by side effect.
**Decision (the owner, roadmap 8):** repair it. The check reads the handler's version and parses the comma spelling, the sentence moves to the Roblox line as a plain statement, the warning strip and the pin tests are removed, and the ceiling moves to `0.751.0.7511608`.
**Consequences:** the repair and the ceiling must ship together. `release.yml` attaches `roblox-compat.json` from the tag, so a normal release carries the new ceiling. While the ceiling job is held, each later Roblox release shows the sentence until a launch joins a game or the ceiling is raised by hand. The compat check does not look for Bloxstrap or Fishstrap, although the PRD asks for silence under a strap.
**Evidence:** the 2026-11-26 entry "Owner rulings on the v1.41 spec"; `RobloxCompatDriftTests`.

### 2027-01-01 — A batch that hits the 120 s pre-warm cap with the installer still running is held, not released
**Context:** since v1.7 the pre-warm gate released the rest of a batch after 120 s, whatever the installer was doing.
**Decision:** before each launch after the first, RoRoRo looks for a running Roblox installer. While one runs, the rest wait up to 5 minutes. If it is still running then, they are not launched and the banner says so.
**Consequences:** at the cap, a batch can now wait up to 5 minutes more and end with accounts not launched, where it used to launch them into the install. A stuck installer process holds every batch for those 5 minutes. Under a strap nothing changes.
**Evidence:** `MainViewModel.WaitOutMidBatchInstallAsync`, `ReleaseBatchAsync`; `MidBatchUpdateTests`; spec part 10.

### 2027-01-01 — Correction: the drift sentence is now silent under a strap
The entry above that reverses the 2026-11-26 ruling says the compat check does not look for a strap; `MainViewModel` now drops the sentence and records no seen-working version under Bloxstrap or Fishstrap (`CompatDriftLineTests`).
