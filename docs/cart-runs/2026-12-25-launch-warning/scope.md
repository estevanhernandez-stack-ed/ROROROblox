# Launch warning: say so when only one window will open

> Cart scope, 2026-12-25, written autonomously on the owner's word ("yes write the Cart scope for the
> launch warning", 18:41 CST). The owner gave no interview. Every line under "Assumed" is a call he
> has not made. Scope only: no code, no spec, no plan yet.

> **Corrected in /build, 2026-12-25.** What was built differs in detail; see the list at the top of
> [`spec.md`](spec.md).

## Idea

When RoRoRo does not hold the multi-instance lock and a Roblox game window is open, a launch says so
before it starts, names the reason, and offers the fix. Today the launch goes ahead in silence, Roblox
hands it to the window that is already open, and the user sees one window and no reason.

## Who it's for

The Store user who starts Roblox before RoRoRo, or picks **Start anyway** in the "Roblox is already
running" dialog, and then clicks Launch on a second account. They do not know what a singleton is,
and they should not need to. All they see is that the app does not do the one thing it is for.

Evidence that this person exists (Store reviews, the only support source with this report):

| Date | Stars | Version | Words |
|---|---|---|---|
| 2026-12-20 | 1, US | 1.45 | "i cant even lunch multiple accounts like whats the point of RoRoRo" |
| 2026-12-07 | 4, GB | 1.42.2 | "sometimes when I try to launch 2 accounts it just only opens 1 roblox instance" |

Neither review says how the user got there. The cause behind them is not established. This scope is
built on the path the code shows is silent, not on a confirmed cause.

## What the launch-path read found (2026-12-25)

- **The launch never looks at the lock.** `LaunchAccountAsync` (`MainViewModel.cs:2038`) and
  `LaunchAllCoreAsync` (`:2750`) do not read the multi-instance state or `_isContested`.
  `_isContested` only sets the banner text (`:619`).
- **RoRoRo reaches "not on" by 3 roads:**
  1. **Start anyway.** The startup dialog's Start anyway, when Roblox holds the name
     (`App.xaml.cs:654-691`). The tray reads Off, and the contested watcher shows its banner.
  2. **Roblox takes the name later.** Roblox takes the name while RoRoRo runs. The contested watcher
     raises the banner with Close Roblox and Retry (`WireContestedWatcher`, `App.xaml.cs:3368`).
  3. **The user turns it off.** The user switches Multi-Instance off from the tray menu.

  A fourth state, Error, means the handle was lost.
- **The words are partly true at best:**
  - The banner, `Shell_MultiInstance_ContestedBanner`, reads: "Roblox has the multi-instance lock —
    it's probably running in your system tray." It does not say that only one account will open.
  - The dialog text, `RobloxAlreadyRunningWindow_AlreadyHaveAnotherCopyOf`, says "Start anyway —
    multi-instance keeps working". That is true only when another copy of RoRoRo or a compatible
    tool holds the lock. When Roblox holds it, Start anyway leaves the app opening one window.
- **Not found:** any check for a launch that lands in an existing *windowed* client while the footer
  reads "Multi-Instance on". That would happen, for example, if Roblox renamed its lock and the compat
  feed had not caught up. The tray-handoff code (`TrayHandoff`, `TraySwapper`) covers windowless
  clients only.

## Goals

- A user who is about to get one window is told so before the click does anything, in words they
  can act on.
- The fix is one click away: the same Close Roblox and Retry the banner already has.
- The Start anyway text stops promising something it cannot keep.
- No launch is blocked that would have worked.

## What "done" looks like

- With multi-instance not on and a Roblox game window open, Launch on an account shows a themed
  prompt before any client starts. The prompt says:
  - only the open window will be used;
  - why: Roblox holds the lock, or the user turned Multi-Instance off;
  - what fixes it: Close Roblox for me, Retry, Launch anyway, Cancel.
- With multi-instance on, or with no game window open, Launch behaves exactly as it does today, and
  no prompt shows.
- Launch All asks once for the whole batch, not once per account.
- The banner adds the consequence: until the lock is back, only one account can be in a game.
- The Start anyway text names its one true case and says what happens in the other.
- All new and changed strings are in all 9 languages, through the translation pipeline.
- The tests cover each of the 3 roads and both "no prompt" cases. Each test was watched failing
  first. The full suite passes.

## What's explicitly cut

- **Detecting a merged launch while the footer says On.** No known answer exists for what that
  looks like. The 2026-12-03 lesson applies: build a signal from a validated log line, or not at
  all. An open question, not part of this build.
- **Blocking the launch outright.** Roblox's own handoff still lets the user play one account.
  "Launch anyway" stays.
- **Changing the startup dialog's choices or the seamless takeover.** Only its words change.
- **Ending a game window without the user's click.** Close Roblox stays a button. A windowed
  client may hold unsaved progress.
- **Telemetry or counting how often the prompt shows.** RoRoRo sends nothing about use.

## Assumed (calls the owner has not made; 2 and 5 are now ruled, see below)

1. **"Game window open" means a windowed Roblox client.** A windowless tray client alone does not
   trigger the prompt. The launch's existing handoff path (`TraySwapper`) already deals with those.
2. **Automatic launches never prompt.** Auto-rejoin, a pending relaunch and a plugin's
   `launch_account` cannot answer a dialog. The default here: an automatic launch while not on is
   refused with a logged reason, and a plugin gets a new reason code, for example
   `multi-instance-off`. The contract's shape does not change. This needs the owner's ruling,
   because today such launches go ahead.
3. **A user who turned Multi-Instance off on purpose** still sees the prompt. Its reason line says
   they turned it off, and it offers "Turn it on" in place of Close Roblox. No "don't ask again"
   option in this build.
4. **The Error state** gets the same prompt, with the Error wording the footer already has.
5. **Version:** rides the next minor release. It is not a hotfix: the reviews describe a confusing
   moment, not a regression.

## Loose implementation notes (non-binding, for /spec)

- A pure decision type, a sibling of `BlockedStartupDecision`: given the multi-instance state, the
  windowed-client count and the launch's origin (person or automatic), return Go, Ask or Refuse.
  Most of the tests live there.
- The prompt is a new modal, so the fences apply:
  - link it into the test csproj (`ModalDefaultButtonSafetyTests`);
  - list it in `WindowChromeFenceTests`;
  - add a `docs/ui-coverage.json` row;
  - its default button is Cancel or Retry, never Launch anyway.
- It reads the windowed-client count from the process list RoRoRo already keeps. It does not await
  a feed (`NoFeedInLaunchPathFenceTests`).
- Its strings go in `docs/store/translations/ui-<culture>.json`, then `gen-culture-resx.py` for
  the 8 cultures, then the verifier on the delta before the tag.
- The Close Roblox and Retry buttons call the same `TryRecoverMultiInstanceAsync` the banner
  uses, and nothing new.

## The owner's rulings (2026-12-25, 18:48 CST)

"refuse automatic launches, ride 1.47, skip merged detection"

1. **Automatic launches are refused** while multi-instance is not on and a Roblox game window is
   open: auto-rejoin, a pending relaunch and a plugin's `launch_account`. Each refusal logs its
   reason. A plugin gets a new reason code, and the contract's shape does not change. Assumption 2
   is now a requirement.
2. **Rides 1.47.** Assumption 5 is settled.
3. **Merged-launch detection is cut**, not deferred. The cut above stands, and no staged capture is
   owed for it.
