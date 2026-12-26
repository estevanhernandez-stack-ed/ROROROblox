# Build Checklist — Launch warning

> Cart checklist, 2026-12-25, written autonomously on the owner's word ("keep the banner fix, run
> the checklist", 19:44 CST). Inputs: [`scope.md`](scope.md), [`prd.md`](prd.md),
> [`spec.md`](spec.md) in this folder. The banner fix (spec "Open issues" 1) is in scope by the
> owner's ruling. Ships in 1.47.

## Build Preferences

- **Build mode:** Autonomous. This matches the owner's profile (`fully-autonomous`) and every
  RoRoRo Cart run since 1.43. **Assumed:** the owner gave no build-mode answer for this run.
- **Comprehension checks:** N/A (autonomous mode).
- **Git:**
  - Work on branch `feat/launch-warning`, cut from `main`, in a worktree under
    `%USERPROFILE%\.cwt\`. The main clone stays on its current branch.
  - Commit after each item, using conventional commits: `feat(launch): ...`, `test(launch): ...`,
    `i18n: ...`, `docs: ...`. Each message ends with the Co-Authored-By line, written to a file and
    passed with `-F`.
  - **Before every commit, run the full suite:** `dotnet build ROROROblox.slnx -c Release`, then
    `dotnet test ROROROblox.slnx -c Release --no-build`. A filtered run is not the gate.
  - **Holds for the owner's word:** the push, the PR, the merge, the tag and every release step.
- **Verification:** Yes. There is a checkpoint after items 4, 8 and 11. At each one, the build
  stops and reports what is built and what the suite says. It goes on without waiting unless
  something failed.
- **Check-in cadence:** N/A (autonomous mode).

**Rules for every item** (repo `CLAUDE.md`):
- Write each test first and watch it fail. A fixture has a game window open whenever it expects a
  warning, so the promise can fail.
- A `MainViewModel` test disposes the window decorator and calls `StopPeriodicRefresh()`.
- Never launch Roblox or a real RoRoRo against the real data folder. A dev run uses
  `RORORO_DATA_DIR`.
- Never touch the real `appStorage.json` or `RobloxCookies.dat`.

## Checklist

- [x] **1. The name's holder is known: none, a compatible tool, or Roblox**
  Spec ref: `spec.md > Core: the rule > NameHolder and IMutexHolder.HeldElsewhereBy()`
  What to build:
  - Add `NameHolder` (`src/ROROROblox.Core/NameHolder.cs`).
  - Add `HeldElsewhereBy()` to `IMutexHolder`, and implement it in `MutexHolder` from
    `ExistsAsEvent()` (tested first) and `ExistsAsMutex()`.
  - Redefine `IsHeldElsewhere()` as `HeldElsewhereBy() != NameHolder.None`. Its 23 call sites do
    not change.
  - Add the member to the two test fakes (`DiagnosticsCollectorTests`,
    `MutexContestedWatcherTests`).
  Acceptance:
  - A held handle gives `None`. An Event under the name gives `Roblox`. A peer Mutex gives
    `CompatibleTool`. Nothing under the name gives `None`.
  - `IsHeldElsewhere()` returns what it returned before, in every case.
  Verify: The new `MutexHolderTests` cases fail before the change and pass after. Make each kind of
  holder with a real named Event or Mutex under a test-only name, never Roblox's. The full suite
  passes.

- [x] **2. The contested banner shows only when Roblox holds the name, and says what it costs**
  Spec ref: `spec.md > App: the words that change > The contested banner`
  What to build:
  - `MutexContestedWatcher.Poll()` reports contested only when `HeldElsewhereBy() == Roblox`.
  - Add the banner's second sentence in English (`Strings.resx`) and in the 8 translation JSON
    files. Regenerate the 8 culture resx files with `gen-culture-resx.py`.
  Acceptance:
  - A compatible tool holding the name raises no banner.
  - Roblox holding it raises the banner, and the banner reads "...Until it's back, only one
    account can be in a game."
  - The banner's buttons are unchanged.
  Verify: The `MutexContestedWatcherTests` cases for each holder fail before and pass after.
  `CultureKeyParityFenceTests` passes. The full suite passes.

- [x] **3. The one-window rule decides Go, Ask or Refuse**
  Spec ref: `spec.md > Core: the rule > OneWindowRule`
  What to build: `src/ROROROblox.Core/OneWindowRule.cs`, holding `LaunchOrigin`,
  `OneWindowReason`, `OneWindowVerdict` and `Decide(state, holder, windowedClients, origin)`. It
  follows the spec's decision table exactly. It is pure, with no I/O.
  Acceptance:
  - Every row of the table, crossed with both origins, gives the specified verdict.
  - With 0 windows open, the verdict is `Go` in every state.
  - On, or Off with a compatible tool holding the name, is `Go`.
  Verify: Write `OneWindowRuleTests` first and watch it fail to compile, then fail. It passes after
  the change. The full suite passes.

- [x] **4. Every new string exists in 9 languages, and the Start anyway text tells the truth**
  Spec ref: `spec.md > App: the words that change > New keys` and `> The Start anyway text`
  What to build:
  - Add every `OneWindow_*` key from the spec's table to `Strings.resx`. Reuse existing Retry and
    Cancel keys if their meaning matches.
  - Change `RobloxAlreadyRunningWindow_AlreadyHaveAnotherCopyOf` to the spec's text.
  - Add the translations to `docs/store/translations/ui-<culture>.json` for de, es, fr, id, pl,
    pt-BR, ru and tr. Regenerate each culture resx with `gen-culture-resx.py`. Never hand-edit a
    culture resx.
  - Keep the product nouns (RoRoRo, Roblox, Multi-Instance) in English.
  Acceptance:
  - Every key exists in all 9 resx files. Every `{0}` and `{1}` placeholder is kept in each
    language.
  - The startup dialog's Start anyway help names both cases.
  Verify: `CultureKeyParityFenceTests` passes. A grep for the new keys in each culture resx finds
  every one. The full suite passes.
  **Checkpoint 1:** report items 1 to 4 and the suite result.

- [ ] **5. A launch carries a required one-window mode, and automatic launches are refused**
  Spec ref: `spec.md > App: inputs to the rule`, `> App: where the check runs > LaunchAccountAsync gets a required mode`, `> Auto-rejoin and the pending relaunch`, `> The entry points`
  What to build:
  - Add `OneWindowMode` to `MainViewModel`, as a required parameter of `LaunchAccountAsync`.
  - Add the `NameHolderProbe` seam (default `() => NameHolder.None`).
  - Add `CheckOneWindow(origin, excludePid)`. It reads `_multiInstanceState`, the holder probe, and
    `_runningProbe.GetRunningPlayers().Count(HasWindow)`.
  - The `Refuse` path:
    - sets `OneWindow_RowHeld` on the row;
    - logs the Information line;
    - returns 0 before `IsLaunching` is set;
    - removes a refused pending relaunch from `_relaunchPending`.
  - Every caller passes its mode from the spec's entry-point table. Until item 6, the `Ask` path
    treats `Ask` as `Go`; item 6 adds the prompt.
  - Add `OneWindowEntryFenceTests`.
  Acceptance:
  - In the one-window state:
    - auto-rejoin, the pending-relaunch retry and the automatic sign-in reset relaunch start no
      client;
    - each one sets the row text and the log line;
    - a refused pending relaunch is gone from the pending set.
  - Outside the one-window state, every path makes the same launcher calls as today.
  - The fence finds every `LaunchAccountAsync(` call (at least 15), each with an explicit mode.
  Verify: The `OneWindowLaunchTests` automatic cases fail before and pass after. The fence fails
  when one call's mode is removed (try it, then restore it). The full suite passes.

- [ ] **6. A person's launch shows the warning, and its buttons do what they say**
  Spec ref: `spec.md > App: the warning window` (all subsections)
  What to build:
  - Add `Modals/OneWindowLaunchWindow.xaml(.cs)` with:
    - the four lines;
    - the button set per reason, with Enter and Esc as the spec says;
    - async recovery buttons that disable while running and show a status line on failure;
    - Turn it on switching to the Roblox wording when Roblox now holds the name;
    - a posted `WM_CLOSE` counted as `Cancel` plus the outside-close handling;
    - the owner window, or `CenterScreen` and `Topmost` when the main window is hidden.
  - Add the `OneWindowPrompt` and `OneWindowRecovery` seams to `MainViewModel`, and wire the `Ask`
    path: `Recovered` and `LaunchAnyway` launch, `Cancel` returns 0.
  - Link the XAML in `ROROROblox.Tests.csproj`. List the window in `WindowChromeFenceTests`.
  - Use themed brushes, the type ladder through `DynamicResource`, and the rank button styles. Give
    every button an accessible name.
  Acceptance:
  - In the one-window state, a person's single launch calls the prompt exactly once, before any
    client starts. `Cancel` starts nothing and clears the row text.
  - Outside that state, there is no prompt.
  - The button set matches the reason. The default button is never one that closes a game window.
  - A failed Retry keeps the window open, with "Roblox still has the lock."
  Verify: The `OneWindowLaunchTests` person cases and `OneWindowLaunchWindowTests` fail before
  and pass after. `ModalDefaultButtonSafetyTests`, `WindowChromeFenceTests`,
  `AccessibleNamingFenceTests` (the ceiling holds), `ThemedStatusColourTests`,
  `TypeLadderFenceTests`, `ButtonRankFenceTests` and `ButtonStateGateTests` pass. The full suite
  passes.

- [ ] **7. Close Roblox, Retry and Turn it on actually recover the lock**
  Spec ref: `spec.md > App: the warning window > Recovery funcs`
  What to build:
  - In `App.xaml.cs`, set `NameHolderProbe` to `mutex.HeldElsewhereBy`.
  - Set `RecoverMultiInstance` to `TryRecoverMultiInstanceAsync`, which on success also calls
    `vm.SetContested(false)`.
  - Set `TurnMultiInstanceOn`. Split `ToggleMutex`'s acquire branch into a method that both the
    toggle and the seam call, with no change to the toggle's behaviour.
  - Wire all of it where `WireContestedWatcher` wires the banner.
  Acceptance:
  - From the warning, a successful recovery lets the original launch go ahead with no second
    click.
  - The tray toggle behaves exactly as before.
  - The banner's own buttons still work.
  Verify:
  - The VM tests with fake recovery funcs cover success and failure.
  - Do a dev run on a test data folder (`RORORO_DATA_DIR`) with no Roblox running. Toggle
    Multi-Instance off and on from the tray, and confirm the footer follows. **Do not** start a
    Roblox client: the one-window state with a real window is the owner's call, and is listed as
    not run.
  - The full suite passes.

- [ ] **8. Batches ask once, and Launch anyway on a batch opens only the first**
  Spec ref: `spec.md > App: where the check runs > Batches`
  What to build:
  - `LaunchAllCoreAsync` and the Squad Launch path (`DispatchBatchAsync`, `ReleaseBatchAsync`)
    call `CheckOneWindow(Person)` once, after the list is built and before the first launch.
  - On `Ask`, prompt with the batch's names and count:
    - `Recovered` runs the batch with `Checked`;
    - `LaunchAnyway` launches the first account only and sets `OneWindow_BatchCut`;
    - `Cancel` launches nothing.
  Acceptance: Launch All with 4 accounts in the one-window state prompts once. `LaunchAnyway`
  launches exactly 1 and the banner counts the 3 left out. `Cancel` launches 0. Outside the state,
  the batch is unchanged.
  Verify: The batch cases in `OneWindowLaunchTests` fail before and pass after. The fence's
  `Checked` allow-list includes only these methods and Recycle. The full suite passes.
  **Checkpoint 2:** report items 5 to 8 and the suite result.

- [ ] **9. Recycle checks before it stops anything**
  Spec ref: `spec.md > App: where the check runs > Recycle`
  What to build: `RecycleAccountAsync` calls `CheckOneWindow(Person, excludePid: <the account's
  own client>)` before the stop. `Cancel` stops nothing. `Recovered` and `LaunchAnyway` continue,
  and the relaunch passes `Checked`.
  Acceptance:
  - Recycle with only its own window open gives no prompt.
  - Recycle with another account's window open prompts before the stop. `Cancel` leaves both
    clients running.
  Verify: The Recycle cases fail before and pass after, and the stopper fake records no stop on
  `Cancel`. The full suite passes.

- [ ] **10. A plugin's launch is refused with `multi-instance-off`**
  Spec ref: `spec.md > App: where the check runs > The plugin path`
  What to build:
  - Add `PluginLaunchReasonCodes.MultiInstanceOff = "multi-instance-off"`, with its doc comment.
  - In `MainViewModelLaunchInvokerAdapter`, at each site that checks `CheckPending`, call the VM's
    `CheckOneWindow(Automatic)`. On `Refuse`, return
    `(false, OneWindowMessage, 0, MultiInstanceOff)`.
  - `LaunchAccountForPluginAsync` passes `Refuse`.
  Acceptance:
  - In the one-window state, a plugin's launch returns the code before any client starts.
  - With the state On, or a compatible tool holding the name, the plugin launch is unchanged.
  - The reply's shape is unchanged.
  Verify: `OneWindowPluginTests` fails before and passes after. The harness
  (`ROROROblox.PluginTestHarness`) passes. The full suite passes.

- [ ] **11. The warning is reachable by the release smoke and fits at 900 px**
  Spec ref: `spec.md > Tests` (release smoke) and `prd.md > Words that tell the truth` (900 px)
  What to build:
  - Add a `docs/ui-coverage.json` row for `OneWindowLaunchWindow`.
  - Add a `docs/ui-routes.json` route that opens it directly on the made-up profile and closes it
    with Cancel. If the walk cannot open a modal outside its trigger, record it as not routed and
    give the reason.
  - Do a render check. On a dev build with `RORORO_DATA_DIR`, open the window in English and in
    the longest-text language, using the route or a test hook, and capture each.
  Acceptance:
  - `UiCoverageLedgerTests` passes.
  - Both captures show every line and button with no clipping at a 900 px main window.
  Verify: Run the smoke's walk on the route, or record why not. Look at the two captures. The full
  suite passes.
  **Checkpoint 3:** report items 9 to 11, the captures and the suite result.

- [ ] **12. Documentation & security verification**
  Spec ref: `prd.md > What we're building` + `spec.md > all sections`
  What to build:
  - **Docs:**
    - `docs/features.md`: the warning, the automatic refusal and the banner change, with paths and
      gating.
    - `docs/decisions.md`: entries for the `HeldElsewhereBy` split, the required mode and the
      batch's first-only Launch anyway.
    - The `PluginLaunchReasonCodes` doc comment.
    - The run folder's scope, PRD and spec match what was built. Correct anything that changed,
      with a dated note.
    - No README change: the README does not describe launch internals. **Assumed.**
  - **Security:**
    - Check the staged diff with the pre-commit secret scan and local-path guard.
    - Confirm no cookie, `.ROBLOSECURITY` value, cert or user-profile path is added.
    - Run `dotnet list ROROROblox.slnx package --vulnerable --include-transitive`. Nothing new is
      expected, because no package is added. Record the result.
    - Confirm the change adds no network call, no telemetry and no new data file, so
      `docs/PRIVACY.md` does not change.
    - Confirm no `HttpClient` is added (`TypedHttpClientRegistrationTests`).
  - **Push:** this is a hold. On the owner's word, push `feat/launch-warning` and open the PR. CI
    must pass on x64 and arm64.
  Acceptance:
  - The docs are current.
  - The secret scan and the local-path guard are clean.
  - The vulnerable-package check shows nothing new and unaddressed.
  - The PRIVACY check is recorded.
  - The branch is ready to push.
  Verify:
  - `git diff main --stat` shows no whole-file churn (a CRLF check).
  - `git log -p main..HEAD | grep -iE "roblosecurity|password|secret|BEGIN CERT"` finds nothing.
  - The full suite passes one last time.
