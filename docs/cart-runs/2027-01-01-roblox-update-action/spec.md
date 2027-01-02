# Update Roblox before a batch — Technical spec

> Cart spec, 2027-01-01, on the owner's word ("run the spec and take the rest overnight", 22:47 CST).
> Inputs: [`prd.md`](prd.md), [`scope.md`](scope.md), [`evidence.md`](evidence.md), and the tree at
> `5c9233c6`. Written autonomously. The PRD's 11 **Assumed** calls are taken as written. Calls
> made here are marked **Spec call**. The spike has not run, so every line that depends on how
> Roblox's installer behaves is marked **Spike-dependent**. Nothing built from this spec is run
> against the real Roblox on this PC.

## Corrections to the scope and PRD, found in the code

1. **The pre-warm gate already reads the version fresh.** `MainViewModel.DecidePreWarmAsync` calls
   `IRobloxUpdateProbe.GetUpdateStateAsync()` on every batch click. `NoFeedInLaunchPathFenceTests`
   allows this one call and names it. The scope's guess (the 30-min check misses a release) is
   wrong. The cause of the reported failure is still not measured.
2. **So the batch offer reads the state the gate already reads.** The PRD says the offer "never
   waits on a network read". It adds no read of its own: it uses the `RobloxUpdateState` that
   `DecidePreWarmAsync` already gets. **Spec call:** this keeps the fence as it is.
3. **The drift sentence has a slot already.** `RobloxNoticeResolver` has `RobloxNoticeKind.Drift`
   and `RobloxLineInputs.DriftText`, always empty ("until the drift banner is repaired"). The old
   `RobloxCompatBanner` (the ▲ strip in `MainWindow.xaml` at about line 2482) is a second surface
   for the same fact. **Spec call:** the drift sentence goes through the resolver's slot at
   `RobloxNoticeTone.Info`, and the ▲ strip goes. One surface, one precedence rule. The resolver's
   order puts Drift before Update today; the PRD asks for after. **Spec call:** move Drift after
   Update. Its tests pin the order and move with it.
4. **Roblox's latest is `0.751.0.7511608`** (read 2027-01-01 22:50 CST). The first ceiling raise is
   that version.

## Parts

### 1. Compat check reads Roblox's version (Core)

`src/ROROROblox.Core/RobloxCompatChecker.cs`

- `CheckAsync` reads the installed version through `GetHandlerRobloxVersion()` first, then falls
  back to `GetInstalledRobloxVersion()`. Both go through `RobloxVersion.TryParseInstalled`.
- The min and max from the feed also go through `TryParseInstalled`, so a dotted string and a
  comma string compare the same.
- Remove the comment in `RobloxVersion.cs` that says the banner cannot fire.
- `CompatDrift` gains nothing. `UpdatedTo` keeps its meaning (above the ceiling).

### 2. Seen-working record (Core)

New `src/ROROROblox.Core/Compat/SeenWorkingVersion.cs`:

- One file, `AppDataRoot.Combine("roblox-seen-working.txt")`: a single version string.
- `Version? Read()`, `void Record(Version v)`. `Record` writes only when `v` is higher than the
  stored one. Save through `AtomicFile.Move`. A file that does not parse reads as none, and is not
  set aside (**Spec call:** one line of cache-like data; a bad file costs one sentence showing
  again).
- Registered as a singleton. It gets a row in `AppDataRootPathPinTests.SiteTable`, and a row in
  `docs/PRIVACY.md`.
- `CheckAsync` takes the stored version into account: when installed > ceiling and installed <=
  seen-working, there is no drift.

### 3. The drift sentence and its clear (App)

- `MainViewModel.LoadCompatBannerAsync` sets a new `_driftText` and calls the Roblox line's
  refresh, in place of `RobloxCompatBanner`. The call site at about line 7796 passes `_driftText`.
- The new strings are `CoreMsg_Compat_NotSeenYet` ("Roblox updated to {0}. RoRoRo hasn't run this
  version yet.") for `UpdatedTo`. `DowngradedTo` keeps its string (PRD Assumed 1). The version
  goes out as `Major.Minor` (`0.751`). **Spec call:** the build number is noise to a reader.
- **The clear.** Where a launch is recorded as joined (the landing path that sets an account's
  "in game" state from the client log's join line, `ClientLogWatch` to `LandingFold`), the VM
  calls `SeenWorkingVersion.Record(installed)` with the handler version, then clears
  `_driftText` if it now names a seen version. **Spec call:** a presence "InGame" reading counts
  too, because presence is the signal accounts without a followed log have.
- No launch path awaits any of this. `Record` is a file write on the landing path, not a launch
  path.

### 4. First ceiling raise (data)

`roblox-compat.json`: `knownGoodVersionMax` becomes `0.751.0.7511608`, `generatedAt` becomes
2027-01-01. Nothing else changes. The owner pushes it with the `compat` workflow at release time,
as today.

### 5. The ceiling job (CI)

- `tools/CompatSigner` gains `--raise-ceiling <compat.json> <version>`. It writes
  `knownGoodVersionMax` only when `<version>` parses and is higher. It refuses to write any other
  field, and it exits 0 with `unchanged` when the version is not higher. Unit tests cover it in
  `ROROROblox.Tests`.
- New `.github/workflows/compat-ceiling.yml`: `schedule: cron '7 * * * *'` plus
  `workflow_dispatch`. It reads the endpoint, runs `--raise-ceiling` on a copy of the *released*
  `roblox-compat.json` (downloaded from the latest release, not from main, so the job cannot
  publish a main-branch edit no one pushed), and stops when it prints `unchanged`. Then it checks
  that `mutexName` still equals the released one, signs with the existing compat key secret,
  uploads with `--clobber`, and opens no commit. **Spec call:** the released file is the source
  of truth, and main's copy is reconciled at the next release. Both the reason and the drift go
  in the workflow's header.
- The job reads an existing secret only. It adds no secret.

### 6. The updater (Core)

New `src/ROROROblox.Core/Diagnostics/RobloxUpdater.cs`, with `IRobloxUpdater`:

```
Task<RobloxUpdateResult> UpdateAsync(Version? target, IProgress<string>? progress, CancellationToken ct)
enum RobloxUpdateResult { Updated, AlreadyCurrent, DidNotFinish, TookTooLong, NotInstalled, StrapManaged }
```

- **Spike-dependent.** It starts `RobloxPlayerInstaller.exe` from the handler's version folder,
  with no arguments. That file is present in the current version folder on this PC. The locator
  is its own small class (`RobloxInstallerLocator`), so the spike can change the file name or the
  arguments in one place.
- If the installer process is already running, it does not start a second one. It waits on the
  running one.
- It waits until `GetHandlerRobloxVersion()` parses to `>= target`, polling the disk every 2 s,
  with a 5-min cap (PRD Assumed 5). When the installer exits without parity, it re-reads the
  latest version once through `IRobloxUpdateProbe.GetUpdateStateAsync` (PRD Assumed 6). If that
  now says Current, the result is Updated.
- A `target` of null (Tools or tray with no held reading) means: run the installer, wait for it
  to exit, and compare the handler version before and after. If it is higher, Updated. If the
  same, AlreadyCurrent.
- The process start goes through an `IProcessStarter` seam. The tests never start a process.
- The updater never touches `appStorage.json`, `RobloxCookies.dat`, or the tray client.
- It logs one line at each step, with versions and pids and no paths under the user folder.

### 7. The update flow (App)

New `src/ROROROblox.App/Update/RobloxUpdateFlow.cs`, owned by `MainViewModel`:

- `bool IsUpdating`, raised to the UI. `UpdateRobloxCommand` is disabled while it is true, under
  a strap, and with Roblox not installed (its tooltip says which).
- `Task<RobloxUpdateResult> RunAsync(UpdateReason reason)`:
  1. Game windows are open (`RunningRobloxScanner`, windowed clients only). Show
     `UpdateRobloxChoiceWindow`: it names the accounts and offers Close them and update, Update
     and keep them, and Cancel (Cancel is the default and Esc). Keep has the warning line.
  2. Close: call `StopAccount` for each windowed RoRoRo client, and for a client RoRoRo did not
     launch use the existing window-close path, then wait for those pids (20 s, the stop's usual
     time). Never `StopAll`, never a tray client (#309). If one does not exit, the window says
     which one (PRD Assumed 7).
  3. Set `IsUpdating`. It holds auto-rejoin, refuses plugin launches with `roblox-updating`, and
     the startup launch waits (Part 9).
  4. Call `IRobloxUpdater.UpdateAsync`. Show progress on the status banner.
  5. Show the result sentence on the status banner: 4 results, each with its own key.
- The Roblox line's Update notice gets `WithAction: true` and an "Update Roblox" button, bound to
  the command. `RobloxNotice` gains the flag. This follows the pattern of the sign-in reset button
  (`WithReset`).

### 8. The batch offer (App)

- `DecidePreWarmAsync` also returns the `RobloxUpdateState` it read (a small record in place of
  the bare enum). The fence's strings for that method still hold: it still contains
  `return PreWarmDecision.LaunchAllNow;` and `ReportUpdateState(state)`.
- In `DispatchBatchAsync`, right after the decision, when `targets.Count > 1`, the caller is a
  person's click (a new `bool askUpdate` parameter, false for the startup launch and for plugins
  per PRD Assumed 8), no strap, and `state.Kind == Pending && state.Direction == Newer`: show
  `UpdateBeforeBatchWindow` with Update Roblox first, Launch anyway, and Cancel.
  - Update first: run `RobloxUpdateFlow.RunAsync`. On Updated or AlreadyCurrent, continue the
    same `DispatchBatchAsync` with the same targets. Re-decide the pre-warm after the update, a
    fresh read that is already allowed. On anything else, stop. The banner says the batch is held,
    and the Launch anyway words are in that sentence's button.
  - Launch anyway: fall through to today's path.
  - Cancel: return, and nothing launches.
- The window is a themed RoRoRo modal. Cancel is the default.

### 9. Holds while updating (App)

- Auto-rejoin: the rejoin pass skips every account while `IsUpdating`, the same way it skips
  `CheckPending`, and logs once.
- Plugins: the launch RPC handlers refuse with reason `roblox-updating` while `IsUpdating`. The
  reason string joins the existing refusal reasons. It is a reason, not a capability, so it needs
  no `RpcMethodCapabilityMap` entry. **Spec call**, checked against `human-check-pending`, which
  has none.
- The startup launch waits for `IsUpdating` to go false (it cannot start while a click-driven
  update runs, but the guard is cheap).

### 10. A batch that meets an update anyway (App)

- Inside the release loop (`ReleaseBatchAsync`), before each launch after the first, check
  `_updateProbe.IsInstallerRunning()`. That is a local process scan and no feed. If it is running,
  the banner reads "Roblox is installing an update. The rest of the batch launches after it." It
  polls every 2 s until the installer is gone, with the 5-min cap. On the cap, it stops the batch
  with the held sentence.
- **Spike-dependent.** Whether the installer shows up mid-batch at all is item 4 of the spike.
  The check costs a process scan per launch.
- The fence scans `ReleaseBatchAsync`. `IsInstallerRunning` is not a feed read. Confirm against
  the fence's list, and add it to the allow-list with a comment if the fence names it.

### 11. Tools and tray

- Tools menu: an `Update Roblox` item above `Stop all Roblox instances`, bound to
  `UpdateRobloxCommand`, with `AutomationProperties.Name`.
- Tray: an item after Stop all. It raises `RequestUpdateRoblox`, which `TrayWiring` routes to
  the command on the UI dispatcher. Under a strap it is disabled (set when the menu opens).

### 12. Strings and languages

- New keys go in `Strings.resx` and in `docs/store/translations/ui-<culture>.json` for the 8
  cultures, then through `python scripts/gen-culture-resx.py <culture>`. I write the translations.
  The verifier pass waits for the release, as the keystone says.
- Keys (prefix `Shell_RobloxUpdate_`): MenuItem, Tooltip_Strap, Tooltip_NotInstalled, Progress,
  Updated, AlreadyCurrent, DidNotFinish, TookTooLong, Held, InstallingMidBatch, Choice_Title,
  Choice_Body, Choice_Close, Choice_Keep, Choice_KeepWarning, Choice_NotClosed, Offer_Title,
  Offer_Body, Offer_UpdateFirst, Offer_LaunchAnyway, and `CoreMsg_Compat_NotSeenYet`.
- `Tray_UpdateRoblox`.

### 13. Fences and docs

- Both new windows get linked into `ROROROblox.Tests.csproj` (the modal safety fence) and listed
  in `WindowChromeFenceTests`. Each gets a `docs/ui-coverage.json` row, not routed, with the reason
  "shows only with a pending Roblox update or open games" (PRD Assumed 11).
- `docs/PRIVACY.md`: the seen-working row.
- `docs/features.md`: an Update Roblox row. The drift banner row moves from broken to working.
- `docs/decisions.md`: one entry for the design, one for the correction in item 1 above.
- Reviewer letter: a draft paragraph at `docs/store/reviewer-letter-next-draft.md`. It says that
  RoRoRo starts Roblox's own installer on the user's click, downloads nothing itself, and sends
  no input. It is not sent. It joins the next release's letter.

## What is not built tonight

- Nothing runs the real installer. The spike (four questions in `scope.md`) needs the owner's
  word and a day with an update waiting.
- The ceiling job is not dispatched, and `compat.yml` is not run. Both are remote.
- No push, no PR.

## Test plan

Every part gets unit tests in `ROROROblox.Tests`, with the existing fakes (`IAppSettings` fakes,
the probe fakes, and `MainViewModel` construction with its dispose rules). Key cases:

- Parse: the comma spelling and the dotted spelling give the same drift answer. Handler first.
- Seen-working: it records only higher versions, and it clears the sentence.
- Resolver order: Drift after Update, at Info.
- `--raise-ceiling`: higher, equal, lower, garbage input, and a try to change `mutexName`.
- Updater: already running, exits with parity, exits without parity then re-read says Current,
  cap reached, null target. A fake process starter and a fake clock.
- Flow: no games; games with Close, Keep and Cancel; a game that will not close; strap.
- Batch offer: behind shows the offer, current does not, Older does not, strap does not, a single
  target does not, a non-click does not, and Update first continues the same targets.
- Holds: auto-rejoin, plugin refusal reason, startup.
- Mid-batch: the installer appears after launch 1, the rest wait, then resume.
- Gate before every commit: the full suite, `dotnet test ROROROblox.slnx -c Release --no-build`.
