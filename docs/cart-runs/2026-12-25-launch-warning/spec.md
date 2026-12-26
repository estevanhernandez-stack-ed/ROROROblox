# Launch warning — Technical Spec

> Cart spec, 2026-12-25, written autonomously on the owner's word ("run the spec for the launch
> warning", 19:36 CST). Inputs: [`scope.md`](scope.md) and [`prd.md`](prd.md) in this folder.
> Code read on `main` at `276af2d7`. Line numbers are from that read and will drift. Find code by
> the names given here, not by the numbers. No code is written by this document. Ships in 1.47.

> **Corrected in /build, 2026-12-25.** The build differs from this spec in the places below. Where
> they disagree, the code and this list are right. Bracketed notes mark the lines in the body.
>
> 1. `IsHeldElsewhere()` had 1 production caller (`MutexContestedWatcher`), not 23. That caller now
>    reads `HeldElsewhereBy()`, so none is left.
> 2. `OneWindow_BatchCut` in English is "Launched {0}. Left out: {1} more. Only one Roblox window can
>    open right now."
> 3. A startup launch does exist: `LaunchMainOnStartup` runs `StartMainOnStartupAsync` with `Refuse`.
>    "No launch runs at startup on its own" is wrong, and so is the answer it gave to PRD open
>    question 4.
> 4. Auto-rejoin checks before the stop. A rejoin refused there stops nothing and is retried on a
>    later tick, not dropped (**the owner has not confirmed this**). A pending relaunch already owed,
>    and the `Refuse` backstop after a stop, still drop.
> 5. Before the tray's first status, the check answers `Go`.
> 6. The window is 700 px wide. There is no smoke route, and the routed modals do not open
>    "directly" either. `docs/ui-coverage.json` holds the reason.
> 7. Recycle asks the one-window question before the flagged-launch question.
> 8. The plugin check runs after the row's own refusals (expired, sign in again, check pending,
>    launching, running) and before the flagged-follow refusal, on the UI dispatcher.
> 9. A batch's "first account" is the first direct row. Launch All asks before the headroom
>    warning (F-082). A batch of 1 shows no cut banner, and the cut banner shows only if the launch
>    happened.
> 10. `OneWindowRecovery` has a fourth member, `HolderNow`, so Turn it on can switch to the Roblox
>     wording.
> 11. The stop-all confirm behind Close Roblox for me is owned by the warning when the warning is
>     open.
> 12. A refused automatic sign-in reset relaunch shows `OneWindow_RowHeld` on the row, not the
>     reset's own words plus the reason. The reset's notice clears.
> 13. Known leftover: a follow-the-main account can keep the held row text after the state ends
>     while the main is not joinable.

## Stack

There is no new stack, no new package and no new external service. The work is C# on .NET 10, WPF
(WPF-UI themed dictionaries), xUnit, and the existing translation pipeline. See
[`docs/architecture.md`](../../architecture.md) for modules and startup order. The repo
[`CLAUDE.md`](../../../CLAUDE.md) hard rules apply in full. The rules this work touches are listed
under "Key technical decisions".

## Runtime & deployment

The change rides 1.47 on both channels, through the standard release
([`docs/store/release-playbook.md`](../../store/release-playbook.md)). Nothing about identity or
signing changes:

| Item | Value |
|---|---|
| Store package | `626LabsLLC.RoRoRoBlox` |
| Publisher | `CN=177BCE59-0966-4975-9962-10E36652141F` |
| Velopack packId | `RORORO` |
| Velopack signing | Azure Artifact Signing (first used on 1.46) |
| Version | 4-part, the fourth part always 0 |

The plugin contract does not change. The new reason code is a host-side string on the existing
`LaunchResult.reason_code` field, as `human-check-pending` was in 1.44. There is no NuGet publish.

## Architecture overview

One pure rule decides what a launch does. Every launch entry point calls it before anything
starts. A person's launch can be asked about; an automatic launch is refused.

The diagram shows how a launch reaches the rule, and what each answer does.

```mermaid
flowchart TD
    A[Entry point] --> B{Origin}
    B -->|person, single| C[LaunchAccountAsync with OneWindowMode.Ask]
    B -->|person, batch| D[Batch asks once, then OneWindowMode.Checked per account]
    B -->|automatic| E[LaunchAccountAsync with OneWindowMode.Refuse]
    B -->|plugin| P[Plugin adapter: rule first, then OneWindowMode.Refuse]
    C & D & E & P --> R[OneWindowRule.Decide]
    R -->|Go| G[launch as today]
    R -->|Ask| W[OneWindowLaunchWindow]
    R -->|Refuse| X[row text + log line, no launch]
    P -->|Refuse| PR[reply multi-instance-off]
    W -->|lock back| G
    W -->|Launch anyway| G
    W -->|Cancel| N[nothing starts]
```

The rule reads 3 inputs, each already held in memory or read synchronously:

1. the tray's `MultiInstanceState`;
2. who holds the singleton name, when RoRoRo does not;
3. how many Roblox clients have a window.

No input is a network read or an await, so `NoFeedInLaunchPathFenceTests` holds.

## Core: the rule

Implements `prd.md > The warning before a person's launch` and `prd.md > Automatic launches refused`
(the decision only).

### `NameHolder` and `IMutexHolder.HeldElsewhereBy()`

**Finding behind this:** `IMutexHolder.IsHeldElsewhere()` (`MutexHolder.cs:199`) returns true for
*either* kind of holder: `ExistsAsMutex()`, a compatible tool that keeps multi-instance working, or
`ExistsAsEvent()`, Roblox's own singleton, which ends multi-instance. `MutexContestedWatcher`
reports both as "contested", and the banner then says "Roblox has the multi-instance lock" in both
cases. The rule must tell them apart. If it does not, it warns in the shared-lock case, where a
launch works. That would break the PRD line "No launch is blocked that would have worked".

- Add `enum NameHolder { None, CompatibleTool, Roblox }` in `ROROROblox.Core`.
- Add `NameHolder HeldElsewhereBy()` to `IMutexHolder`. `MutexHolder` implements it from the two
  probes it already has: the handle is held by us → `None`; `ExistsAsEvent()` → `Roblox`;
  `ExistsAsMutex()` → `CompatibleTool`; neither → `None`. Event is tested first, because an Event
  under the name is the state that stops multi-instance.
- `IsHeldElsewhere()` stays, defined as `HeldElsewhereBy() != NameHolder.None`. Its 23 call sites
  do not change. [Corrected in /build: 1 production caller, which moved; see note 1.]
- Two test fakes implement `IMutexHolder`: `DiagnosticsCollectorTests` and
  `MutexContestedWatcherTests`. Each gets the member.

### `OneWindowRule`

This is a new static class in `ROROROblox.Core` (`OneWindowRule.cs`). It is pure, has no I/O, and
is where most of the tests live. It is a sibling of `AppLifecycle.BlockedStartupDecision` in shape.

```text
enum LaunchOrigin   { Person, Automatic }
enum OneWindowReason { RobloxHoldsLock, TurnedOff, LockLost }
abstract record OneWindowVerdict
    Go
    Ask(OneWindowReason Reason)
    Refuse(OneWindowReason Reason)

static OneWindowVerdict Decide(MultiInstanceState state, NameHolder holder,
                               int windowedClients, LaunchOrigin origin)
```

The decision table, in order:

| # | Condition | Verdict |
|---|---|---|
| 1 | `windowedClients <= 0` | `Go`. With no game window open, Roblox has no window to hand the launch to. |
| 2 | `state == On` | `Go` |
| 3 | `state == Off` and `holder == CompatibleTool` | `Go`. This is the shared lock, and multi-instance works. |
| 4 | `state == Error` | reason `LockLost` |
| 5 | `state == Off` and `holder == Roblox` | reason `RobloxHoldsLock` |
| 6 | `state == Off` and `holder == None` | reason `TurnedOff` |
| — | For rows 4 to 6: `Person` gives `Ask(reason)`, and `Automatic` gives `Refuse(reason)`. | |

Row 6 covers the tray toggle: the user released the lock, and a game window is open.

## App: inputs to the rule

### The windowed-client count

Read it from `IRobloxRunningProbe.GetRunningPlayers()`, which `MainViewModel` already holds as
`_runningProbe`. Count the entries with `HasWindow`. The probe is a synchronous process listing,
used today on launch-adjacent paths (`MainViewModel.cs:5029`). It is not a feed. A windowless tray
client has `HasWindow == false`, so it never counts, as the PRD's "Terms" section requires.

**Recycle adjustment:** see "Recycle" below.

### The state and the holder

- `MultiInstanceState` is `MainViewModel._multiInstanceState`, already kept current by
  `OnTrayStatusChanged`.
- The holder is read when the rule runs, through a new constructor-free seam on `MainViewModel`:
  `internal Func<NameHolder> NameHolderProbe { get; set; }`. It follows the `FlaggedLaunchPrompt`
  pattern (`MainViewModel.cs:981`). `App` sets it to `mutex.HeldElsewhereBy` at wiring time, and
  tests set it directly. The default is `() => NameHolder.None`. This seam was chosen over a
  constructor parameter: `MainViewModel`'s constructor has many test construction sites, and
  property seams are this class's established way to inject a dialog or a probe.

### One method that gathers the three

`private OneWindowVerdict CheckOneWindow(LaunchOrigin origin, int excludePid = 0)` on
`MainViewModel` reads the three inputs and calls `OneWindowRule.Decide`. Every path calls it. The
call sites never assemble the inputs themselves.

## App: the warning window

Implements `prd.md > The warning before a person's launch`.

### `Modals/OneWindowLaunchWindow.xaml(.cs)`

This is a new themed modal, built on the pattern of `RobloxAlreadyRunningWindow`, which already
takes recovery callbacks and does async work while it stays open.

- **Construction:** `(OneWindowAsk ask, Func<Task<bool>> closeRobloxAndRecover,
  Func<Task<bool>> retry, Func<Task<bool>> turnOn)`.
  - `OneWindowAsk` is `(OneWindowReason Reason, IReadOnlyList<string> AccountNames,
    int RequestedCount)`.
  - `RequestedCount > 1` marks a batch.
- **Content:**
  - Line 1, the result: `OneWindow_Title` ("Only one Roblox window can open right now.").
  - Line 2, the reason: `OneWindow_Reason_RobloxHoldsLock`, `OneWindow_Reason_TurnedOff` or
    `OneWindow_Reason_LockLost`.
  - Line 3, the account: `OneWindow_Account` ("You asked for {0}."), or `OneWindow_Batch` ("You
    asked for {0} accounts.").
  - Line 4, the consequence: `OneWindow_AnywayMeans` ("If you launch anyway, Roblox uses the
    window that is already open."). In a batch it is `OneWindow_AnywayMeansBatch` ("If you launch
    anyway, only {0} opens. The rest are left out.").
- **Buttons, by reason:**

  | Reason | Buttons, left to right | Default (Enter) | Esc |
  |---|---|---|---|
  | `RobloxHoldsLock`, `LockLost` | Close Roblox for me · Retry · Launch anyway · Cancel | Retry | Cancel |
  | `TurnedOff` | Turn it on · Launch anyway · Cancel | Cancel | Cancel |

- **Async buttons.** Close Roblox for me, Retry and Turn it on disable every button while they run,
  then:
  - **Success:** close the window with `Outcome = Recovered`.
  - **Failure:** stay open, re-enable the buttons and show a status line:
    `OneWindow_StillHeld` ("Roblox still has the lock.") or `OneWindow_TurnOnFailed` ("Roblox
    took the lock first.").
  - **Turn it on when Roblox now holds the name:** the window switches in place to the
    `RobloxHoldsLock` buttons and wording.
- **Outcome:** `enum OneWindowOutcome { Recovered, LaunchAnyway, Cancel }`. The window's close
  button gives `Cancel`.
- **A posted `WM_CLOSE`** quits the app, per the hard rule (`ThreadCloseWatcher`). The modal
  follows `RobloxAlreadyRunningWindow`'s `ClosedFromOutside` handling, and the caller then starts
  nothing.
- **Owner:**
  - The main window, when it is visible.
  - When the main window is hidden, for example during a Discord join while RoRoRo sits in the
    tray, the modal opens with no owner, `WindowStartupLocation.CenterScreen` and `Topmost=true`.
    The main window is not brought forward.
  - This answers `prd.md` Open question 3. A join that arrives from outside should not pull the
    whole app forward to ask one question.
- **The fences:**
  - Link the XAML into `ROROROblox.Tests.csproj` beside `FlaggedLaunchWindow.xaml`, for
    `ModalDefaultButtonSafetyTests`.
  - Add the window to `WindowChromeFenceTests`.
  - Give every button an `AutomationProperties.Name` (`AccessibleNamingFenceTests`, a ceiling
    that must hold).
  - Colours come from themed brushes only, and type sizes come from the ladder tokens, through
    `DynamicResource`.
  - No button paints itself. Each button uses the rank styles (`ButtonRankFenceTests`,
    `ButtonStateGateTests`).

### The prompt seam

`internal Func<OneWindowAsk, OneWindowRecovery, OneWindowOutcome> OneWindowPrompt { get; set; }`
on `MainViewModel`. It defaults to `Modals.OneWindowLaunchWindow.Ask`, the same shape as
`FlaggedLaunchPrompt`. `OneWindowRecovery` bundles the three recovery funcs (below), so tests can
fake both the answer and the recovery.

### Recovery funcs

The VM cannot await today's banner events (`RequestCloseRobloxForMe` and `RequestRetryMutex` are
fire-and-forget `Action`s). Add two seams that `App` sets in `WireContestedWatcher`:

- `internal Func<bool, Task<bool>> RecoverMultiInstance` → `TryRecoverMultiInstanceAsync(closeRobloxFirst)`
  (`App.xaml.cs:3279`). On success, `App` also calls `vm.SetContested(false)`, as the banner path
  does.
- `internal Func<Task<bool>> TurnMultiInstanceOn` runs the acquire half of `ToggleMutex`
  (`App.xaml.cs:3181`): `mutex.Acquire()`, `tray.UpdateStatus(...)`, and the plugin bus event. It
  returns whether the lock was taken. Refactor `ToggleMutex`'s acquire branch into a method that
  both call. The behaviour does not change.

The banner keeps its own buttons, wired as today.

## App: where the check runs

Implements `prd.md > The warning before a person's launch` and `prd.md > Automatic launches refused`.

### `LaunchAccountAsync` gets a required mode

Add `OneWindowMode oneWindow` as a **required** parameter (no default value), with
`enum OneWindowMode { Ask, Refuse, Checked }`.

- **`Checked`:** a batch already asked, or the caller already decided. The method does not check
  again.
- **Why required:** a new launch path that forgets the check does not compile. That is the
  "a test fails if a path is added without the check" item in `prd.md > Proof`, enforced by the
  compiler. A source-reading fence backs it (see "Tests"), because a caller could still pass
  `Checked` without asking.

**Where it runs.** After the two existing guards (sign-in resetting, session refused) and before
`IsLaunching` is set. So a cancelled or refused launch leaves no "Launching" text, no defender, no
stamp and no handoff gate, the same as the flagged-launch decision. The mode means:

- `Ask` → `CheckOneWindow(Person)`:
  - `Go` launches as today.
  - `Ask` shows the prompt. `Recovered` and `LaunchAnyway` go on with the launch. `Cancel` returns
    0 with `StatusText` cleared.
- `Refuse` → `CheckOneWindow(Automatic)`:
  - `Go` launches as today.
  - `Refuse` sets `summary.StatusText = Loc.Get("OneWindow_RowHeld")` ("Not launched: only one
    Roblox window can open right now."). It logs at Information:
    `Launch for {AccountId} not sent: one-window state ({Reason}); automatic launches are refused.`
    It returns 0.
- `Checked` → no check.

### The entry points

Each entry point and the mode it passes:

| Entry point (method) | Origin | Mode |
|---|---|---|
| Launch button (`LaunchAccountCommand`, `MainViewModel.cs:338`) | person | `Ask` |
| Open Roblox Home (`:349`, `:875`) | person | `Ask` |
| Library Play / Play as (`LaunchAccountByIdAsync`, `:2511`) | person | `Ask` |
| Join by link (`OpenJoinByLinkAsync`, `:3479`) | person | `Ask` |
| Friend follow (`OpenFriendFollowAsync`, `:3609`) | person | `Ask` |
| Game picker on a row (`WireAccountSummary`, `:5539`) | person | `Ask` |
| Follow an alt (`FollowAltAsync`, `:5756`) | person | `Ask` |
| Start main (`StartMainAsync`, `:5853`) | person | `Ask` |
| Join from Discord (`HandleDiscordJoinAsync`, `:2025`) | person | `Ask` |
| Manual sign-in reset relaunch (`ResetSignInCoreAsync(automatic: false)`, `:7493`) | person | `Ask` |
| Automatic sign-in reset relaunch (`ResetSignInCoreAsync(automatic: true)`) | automatic | `Refuse` |
| Auto-rejoin and the pending-relaunch retry (`:4540`, `:4748`) | automatic | `Refuse` |
| Plugin launch (`LaunchAccountForPluginAsync`, `:1916`) | plugin | `Refuse`, after the adapter's own check |
| Recycle (`LaunchForRecycleAsync`, `:2501`) | person | see "Recycle" |
| Launch All (`LaunchAllCoreAsync`) | person | batch |
| Squad Launch (`DispatchBatchAsync`, `ReleaseBatchAsync`) | person | batch |

**`StartMainAsync` is a person's launch.** It backs `StartMainCommand`, a button. No launch runs at
startup on its own. [Wrong: `LaunchMainOnStartup` does; see note 3.] This answers `prd.md` Open question 4.

### Batches

`LaunchAllCoreAsync` and the Squad Launch path call `CheckOneWindow(Person)` once, after the batch
list is built and before the first launch. If the verdict is `Ask`, they show the prompt with the
batch's names and count:

- `Recovered`: the batch runs as today, passing `Checked` to each launch.
- `LaunchAnyway`: only the first account of the batch launches, with `Checked`. `StatusBanner`
  then shows `OneWindow_BatchCut` ("Launched {0}. {1} more were left out: only one Roblox window
  can open right now.").
- `Cancel`: nothing launches.

A batch's per-account launches pass `Checked`. The state can change mid-batch, for example when
Roblox takes the lock. In that case the next per-account launch hands off as it would today. This
is accepted: the check is a warning at the moment of the click, not a lock.

### Recycle

Recycle stops the account's client and then relaunches it (`AccountRecycler`). The check runs in
`RecycleAccountAsync` **before the stop**, with `excludePid` set to the account's own client.
Otherwise:

- the stop would close the user's window and then fail to relaunch; or
- the relaunch would land in another account's window.

If the account's own window is the only one open, the count is 0 after the exclusion, and the
verdict is `Go`. The relaunch itself then passes `Checked`.

### Auto-rejoin and the pending relaunch

[Changed in /build: auto-rejoin also checks before the stop; see note 4.] Auto-rejoin passes `Refuse`. When a pending relaunch is refused, it is **removed** from
`_relaunchPending`, and the row text and log line say why. This answers `prd.md` Open question 2
with the PRD default: drop, do not hold. Nothing refused is retried on its own. The account's next
drop, after the state ends, rejoins as normal.

### The plugin path

In `MainViewModelLaunchInvokerAdapter`, beside the `CheckPending` refusal (`:86`, `:171`), add:
call the VM's `CheckOneWindow(Automatic)`. On `Refuse`, return
`(false, OneWindowMessage, 0, PluginLaunchReasonCodes.MultiInstanceOff)`. The rule runs before any
client starts. The same sites that call `CheckPending` today get the new check.

- New constant: `PluginLaunchReasonCodes.MultiInstanceOff = "multi-instance-off"`, with a doc
  comment in the style of `HumanCheckPending`: what it means, and when it clears (when the lock
  is back or no game window is open).
- `OneWindowMessage` is English and fixed, like `HumanCheckMessage`. Plugins read the code, not
  the prose.

## App: the words that change

Implements `prd.md > Words that tell the truth`.

### The contested banner

- **The change:** `Shell_MultiInstance_ContestedBanner` keeps its first sentence and adds one more:
  "Until it's back, only one account can be in a game."
- **Second finding:** because of the `IsHeldElsewhere` finding above, the banner shows today when a
  *compatible tool* holds the name. Its words are false then: it says Roblox holds it, and
  multi-instance works. Fix it in the same change:
  - `MutexContestedWatcher.Poll()` reports contested only when `HeldElsewhereBy() == Roblox`.
  - `MutexContestedWatcherTests` gets a case for each holder.
  - **Assumed:** the owner wants this. It is the same truth fix, at about 3 lines. It is listed
    under "Open issues" so it can be cut.

### The Start anyway text

`RobloxAlreadyRunningWindow_AlreadyHaveAnotherCopyOf` becomes: "Start anyway keeps multi-instance
working only if another copy of RoRoRo or a compatible tool holds the lock. If Roblox holds it,
only one account can open until you close Roblox."

### New keys

| Key | English |
|---|---|
| `OneWindow_Title` | Only one Roblox window can open right now. |
| `OneWindow_Reason_RobloxHoldsLock` | Roblox is holding the multi-instance lock. It may be running hidden in your system tray. |
| `OneWindow_Reason_TurnedOff` | You turned Multi-Instance off. |
| `OneWindow_Reason_LockLost` | RoRoRo lost the multi-instance lock. |
| `OneWindow_Account` | You asked for {0}. |
| `OneWindow_Batch` | You asked for {0} accounts. |
| `OneWindow_AnywayMeans` | If you launch anyway, Roblox uses the window that is already open. |
| `OneWindow_AnywayMeansBatch` | If you launch anyway, only {0} opens. The rest are left out. |
| `OneWindow_CloseRoblox` | Close Roblox for me |
| `OneWindow_Retry` | Retry |
| `OneWindow_TurnOn` | Turn it on |
| `OneWindow_LaunchAnyway` | Launch anyway |
| `OneWindow_Cancel` | Cancel |
| `OneWindow_StillHeld` | Roblox still has the lock. |
| `OneWindow_TurnOnFailed` | Roblox took the lock first. |
| `OneWindow_RowHeld` | Not launched: only one Roblox window can open right now. |
| `OneWindow_BatchCut` | Launched {0}. Left out: {1} more. Only one Roblox window can open right now. (Changed in /build, 2026-12-25: "1 more were left out" was wrong for a batch of 2.) |

Reuse existing keys where they say the same thing (Retry and Cancel may already exist; /build
checks first). English goes into `Strings.resx` by hand. Then:

1. Add each key to `docs/store/translations/ui-<culture>.json` for de, es, fr, id, pl, pt-BR, ru
   and tr.
2. Run `python scripts/gen-culture-resx.py <culture>` for each culture. Never hand-edit a culture
   resx (CLAUDE.md).
3. Before the 1.47 tag, run the verifier on the delta (`scripts/export-ui-translations.py`, then
   slice, ingest and review per language).

`SettingsReachabilityTests` is not touched, because no setting is added.

## Data model

Nothing is persisted. The one-window state is read fresh at each launch and never saved. No store,
file or setting changes, so no `StoreShape`, `StoreAside` or `PRIVACY.md` row is needed.

## File structure

```text
src/ROROROblox.Core/
  NameHolder.cs                         NEW  enum None | CompatibleTool | Roblox
  IMutexHolder.cs                       EDIT + NameHolder HeldElsewhereBy()
  MutexHolder.cs                        EDIT implement it from ExistsAsEvent / ExistsAsMutex
  OneWindowRule.cs                      NEW  LaunchOrigin, OneWindowReason, OneWindowVerdict, Decide()
  Diagnostics/MutexContestedWatcher.cs  EDIT contested only when the holder is Roblox
src/ROROROblox.App/
  Modals/OneWindowLaunchWindow.xaml     NEW  the warning
  Modals/OneWindowLaunchWindow.xaml.cs  NEW  Ask(), async recovery buttons, outcome
  ViewModels/MainViewModel.cs           EDIT OneWindowMode, CheckOneWindow, seams, every entry point
  Plugins/PluginLaunchReasonCodes.cs    EDIT + MultiInstanceOff
  Plugins/Adapters/MainViewModelLaunchInvokerAdapter.cs  EDIT refuse with multi-instance-off
  App.xaml.cs                           EDIT set NameHolderProbe, RecoverMultiInstance, TurnMultiInstanceOn; split ToggleMutex's acquire
  Properties/Strings.resx               EDIT new keys, banner sentence, Start anyway text
  Properties/Strings.<8 cultures>.resx  GEN  from the translation json, never by hand
src/ROROROblox.Tests/
  OneWindowRuleTests.cs                 NEW  the decision table, row by row
  OneWindowLaunchTests.cs               NEW  VM: each entry point, each outcome, batches, Recycle
  OneWindowPluginTests.cs               NEW  adapter refusal and reason code
  OneWindowLaunchWindowTests.cs         NEW  buttons per reason, default and Esc, async failure path
  OneWindowEntryFenceTests.cs           NEW  source fence on LaunchAccountAsync callers (see Tests)
  MutexHolderTests.cs / MutexContestedWatcherTests.cs / DiagnosticsCollectorTests.cs  EDIT
  ROROROblox.Tests.csproj               EDIT link OneWindowLaunchWindow.xaml
docs/
  store/translations/ui-<culture>.json  EDIT 8 files
  ui-coverage.json, ui-routes.json      EDIT the new window, routed
  features.md, decisions.md             EDIT at the end of the build
```

## Tests

Implements `prd.md > Proof`. Write each test first and watch it fail. Fixtures are shaped so the
promise can fail (the estate rule), so a fixture must have a game window open whenever a test
expects a warning.

- **`OneWindowRuleTests`:** one test per row of the decision table, crossed with both origins.
  It includes the `CompatibleTool` row (the "would have worked" guarantee) and the windowless
  case (count 0, with a tray client present).
- **`OneWindowLaunchTests`:** each entry point in the table, on a VM with a fake
  `OneWindowPrompt`, a fake `NameHolderProbe` and a fake running probe:
  - a person's path calls the prompt exactly once, and an automatic path never calls it;
  - `Cancel` starts nothing, and the launcher fake records no call;
  - `Recovered` and `LaunchAnyway` start the launch;
  - a batch prompts once, and `LaunchAnyway` launches exactly 1 account and sets `OneWindow_BatchCut`;
  - Recycle with only its own window gives no prompt, and Recycle with 2 windows prompts before the
    stop (the stopper fake records no stop);
  - a refused pending relaunch is removed from the pending set, and nothing retries it;
  - outside the one-window state, every path is unchanged, so the launch fakes see today's calls.
- **`OneWindowPluginTests`:** the adapter returns `multi-instance-off` before any client starts. It
  is unaffected when the state is `On` or the holder is `CompatibleTool`.
- **`OneWindowLaunchWindowTests`:** the button set per reason; Enter and Esc as specified; a failed
  recovery keeps the window open with the status line; Turn it on switching to the Roblox wording.
- **`OneWindowEntryFenceTests`:** a source fence that reads `MainViewModel.cs` and lists every call
  to `LaunchAccountAsync(`. It asserts that each call passes an explicit `OneWindowMode.` member.
  It asserts that `Checked` appears only inside the batch, Recycle and post-check methods it
  allow-lists. It has a vacuity floor (at least 15 calls found).
- **Existing fences** this change must pass: `ModalDefaultButtonSafetyTests`,
  `WindowChromeFenceTests`, `AccessibleNamingFenceTests`, `ThemedStatusColourTests`,
  `TypeLadderFenceTests`, `ButtonRankFenceTests`, `ButtonStateGateTests`, `UiCoverageLedgerTests`,
  `CultureKeyParityFenceTests`, `NoFeedInLaunchPathFenceTests` and
  `TypedHttpClientRegistrationTests` (no new client).
- **Test construction rules** (CLAUDE.md): a test that builds a `MainViewModel` disposes the window
  decorator and calls `StopPeriodicRefresh()`. No test writes the real `appStorage.json`
  (`AppStorageTestIsolation`).
- **The release smoke:** add a route in `docs/ui-routes.json` that opens `OneWindowLaunchWindow`
  on the made-up profile and closes it with Cancel. The smoke cannot create a real Roblox window,
  so the route opens the window directly, as other routed modals do. [Not so; see note 6.] If it cannot, the
  `ui-coverage.json` row records it as not routed, with the reason.
- **The gate:** the full suite on x64 and arm64 (`ci.yml`), plus a local full run before every
  commit.

## Key technical decisions

1. **One pure rule, many callers.** All judgment lives in `OneWindowRule.Decide`, which is testable
   with no WPF, no processes and no mutex. Entry points only pick an origin.
2. **A required parameter, not a default.** `OneWindowMode` has no default, so a new launch path
   cannot skip the choice silently. The source fence catches a dishonest `Checked`.
3. **Telling Roblox apart from a compatible tool.** Without `HeldElsewhereBy()`, the rule would
   warn when multi-instance works. That is the false-positive case the PRD forbids.
4. **The check runs before any side effect.** It runs before `IsLaunching`, the identity defender,
   the stamp and the handoff gate, following the flagged-launch decision's placement. For Recycle,
   it runs before the stop.
5. **Property seams for the prompt, the probe and the recovery funcs.** This matches
   `FlaggedLaunchPrompt` and keeps `MainViewModel`'s constructor and its test construction sites
   unchanged.
6. **Not a lock.** The check is read once at the click. Mid-batch changes are accepted. Holding
   the state for the whole batch would need a lock on the singleton, and nothing else here needs one.
7. **Hard rules respected:**
   - **Core observes, plugins act.** The macro wall is untouched.
   - **No launch awaits a feed.**
   - **Themed brushes are replaced, never mutated.**
   - **Translations are generated, never hand-edited.**
   - **A new modal is linked and listed.**
   - **A posted `WM_CLOSE` quits the app.** The modal honours it.

## Dependencies & external services

None are new. The work uses the Roblox singleton behaviour RoRoRo already depends on, documented
in [`docs/architecture.md`](../../architecture.md#the-two-core-ideas). The translation verifier
(the existing MCP) runs before the tag, as on every release.

## Open issues

1. **The contested banner fix (the second finding).** It is in scope by assumption. Cut it if the
   owner wants the change smaller. The new banner sentence would then still say Roblox when a
   compatible tool holds the lock.
2. **Retry and Cancel keys.** Reuse the existing strings if their meanings match. /build checks.
3. **The smoke route.** The route opens the modal directly, because the made-up profile has no
   Roblox window. If the UI walk cannot open a modal outside its normal trigger, the ledger row
   says so.
4. **The 1.47 copy.** The release notes, What's new and reviewer letter describe the warning, and
   the Store review replies drafted on 2026-12-25 stay valid. These are written at release time,
   not in this build.
