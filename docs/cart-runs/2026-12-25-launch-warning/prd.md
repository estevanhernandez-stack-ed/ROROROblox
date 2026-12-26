# Launch warning — Product Requirements

> Cart PRD, 2026-12-25, written autonomously on the owner's word ("run the prd for the launch
> warning", 19:23 CST). Input: [`scope.md`](scope.md) in this folder, including the owner's
> rulings at its end. There was no interview. Every call the owner has not made is marked
> **Assumed** where it appears and is listed again under "Open questions". No code, no technical
> design. Ships in 1.47.

> **Corrected in /build, 2026-12-25.** The build differs from this PRD in places (the startup
> launch, auto-rejoin, the sign-in reset's words, the smoke route). See the list at the top of
> [`spec.md`](spec.md).

## Problem statement

A RoRoRo user who does not hold the multi-instance lock gets exactly one Roblox window, whatever
they click. There are three ways to get there:

1. Roblox was running first, and the user picked Start anyway.
2. Roblox took the lock while RoRoRo was running.
3. The user switched Multi-Instance off.

The second launch goes to the window that is already open. RoRoRo says nothing at the moment it
matters, so the user's only conclusion is that the app does not do its one job. Two Store reviews
say exactly that: 1 star on 2026-12-20, 4 stars on 2026-12-07. A banner exists for the second road,
but it never says what the user loses.

## Terms

| Term | Meaning in this document |
|---|---|
| **Not on** | The footer reads "Multi-Instance off" or "Multi-Instance error". RoRoRo does not hold the lock, for any of the 3 reasons above or because the handle was lost. |
| **Game window open** | At least one Roblox client with a visible window is running, whether RoRoRo launched it or not. A client with no window (the tray client) does not count. |
| **One-window state** | Not on, and a game window open. This is the only state in which anything in this PRD changes behavior. |
| **Person's launch** | A launch that a click starts in RoRoRo's window: Launch, Launch All, Squad Launch, Open Home, Recycle, Follow, Join by link, Friend follow, and Join from Discord. |
| **Automatic launch** | A launch nobody clicked for: auto-rejoin, a pending relaunch, the automatic sign-in reset's relaunch, a plugin's launch request, and any launch at startup. |

**Assumed:** the split of Recycle and Join from Discord into "person's launch". A person starts
each one, even though Join from Discord arrives from outside the window. /spec confirms the full
list against the code. The rule for any entry point not named here: if a person clicked for it,
it asks; if not, it is refused.

## User stories

### Epic: The warning before a person's launch

- As a user in the one-window state, I want to be told before my click does anything, so that I
  am not left wondering why the second account never opened.
  - [ ] A person's launch in the one-window state shows the warning before any Roblox client
        starts and before any account's identity is stamped.
  - [ ] The warning is a themed RoRoRo window, not a stock Windows message box.
  - [ ] Its first line states the result in plain words, for example "Only one Roblox window can
        open right now."
  - [ ] Its second line names the reason, picked from the state:
        Roblox is holding the multi-instance lock (it may be hidden in the system tray), or you
        turned Multi-Instance off, or RoRoRo lost the lock.
  - [ ] It names the account the user tried to launch.
  - [ ] It says what happens if they go ahead anyway: Roblox will use the window that is already
        open.
  - [ ] Outside the one-window state, no launch shows the warning. Each of these is tested:
        multi-instance on, with any number of windows open; not on with no game window open;
        not on with only a tray client running.

- As a user who sees the warning, I want the fix to be one click away, so that I can get
  multi-instance back without hunting for the tray icon.
  - [ ] When Roblox holds the lock, the warning offers **Close Roblox for me**, **Retry**,
        **Launch anyway** and **Cancel**.
  - [ ] When the user turned Multi-Instance off, it offers **Turn it on**, **Launch anyway** and
        **Cancel**. It offers no Close Roblox, because Roblox is not the cause.
  - [ ] When the lock was lost (the Error state), it offers the Roblox-holds-the-lock choices
        and uses the Error wording the footer already has.
  - [ ] **Close Roblox for me** does what the banner's button does today: it closes Roblox,
        tries for the lock, and reports the result. If the lock comes back, the original launch
        then goes ahead with no second click. If it does not come back, the warning stays open
        with a line that says so, and the launch has not started.
  - [ ] **Retry** tries for the lock without closing anything. On success the launch goes ahead.
        On failure the warning stays and says the lock is still held.
  - [ ] **Turn it on** switches Multi-Instance on. If the lock is taken, the launch goes ahead.
        If Roblox now holds the lock, the warning changes to the Roblox-holds-the-lock version.
  - [ ] **Launch anyway** starts the launch exactly as it starts today.
  - [ ] **Cancel** and the window's close button start nothing, change nothing and leave the
        account's row as it was.
  - [ ] Every choice that closes a game window is its own button with its own label. No default
        button closes a game window. The default (Enter) is Retry, or Cancel when Retry is not
        offered. Esc is Cancel.
  - [ ] **Assumed:** Close Roblox for me asks no second "are you sure", because its label says
        what it does. The banner's button asks none today.

- As a user who launches several accounts at once, I want to be asked once, so that a batch
  does not bury me in dialogs.
  - [ ] Launch All and Squad Launch in the one-window state show the warning once, before the
        first account starts. It counts the accounts: "You asked for 4 accounts. Only one Roblox
        window can open right now."
  - [ ] If the lock comes back through the warning, the whole batch goes ahead as it would have.
  - [ ] **Launch anyway** on a batch launches only the first account and says that the rest were
        left out. **Assumed:** launching the others would only hand each one to the same window,
        one after another, ending on the last account. Nobody wants that.
  - [ ] **Cancel** on a batch starts none of it.

### Epic: Automatic launches refused

- As a user in the one-window state, I want nothing automatic to throw my open window to another
  account, so that a game I am playing is not taken over behind my back.
  - [ ] Auto-rejoin does not launch in the one-window state. The account's row shows why, in the
        words the warning uses, and the log says why.
  - [ ] A pending relaunch does not launch in the one-window state. It is dropped, not queued,
        and the row and the log say so. [Changed in /build for a rejoin that has stopped nothing yet: spec note 4.] **Assumed:** a later attempt would carry the same risk.
  - [ ] The automatic sign-in reset's relaunch does not launch in the one-window state. It ends
        with the reset's own words plus the reason. [Built as the row's held text: spec note 12.]
  - [ ] A plugin's launch request in the one-window state is refused before any client starts.
        It gets the reason code `multi-instance-off` and a one-line message. The reply's shape is
        unchanged; a plugin built against the current contract reads the code as an unknown
        refusal and does not crash.
  - [ ] Each refusal raises no dialog and no phone alert. **Assumed:** the row and the log are
        enough, and an alert for a refusal the user did not ask for would be noise. An alert
        already set up for a dropped account still fires as it does today.
  - [ ] When the state ends (the lock is back, or the game window closes), automatic launches
        work again with no action from the user. Nothing refused earlier is retried on its own.
  - [ ] Outside the one-window state, every automatic launch behaves exactly as it does today.

### Epic: Words that tell the truth

- As a user who sees the contested banner, I want it to say what I lose, so that I fix it before
  I need it.
  - [ ] The banner keeps its current first sentence and adds one more: until the lock is back,
        only one account can be in a game.
  - [ ] The banner's buttons are unchanged.

- As a user at the "Roblox is already running" dialog, I want Start anyway to say what it does,
  so that I do not pick it thinking multi-instance still works.
  - [ ] The help text under Start anyway names its one good case (another copy of RoRoRo or a
        compatible tool holds the lock) and the other case (if Roblox itself holds it, only one
        account can open until you close Roblox).
  - [ ] The dialog's buttons and what they do are unchanged.

- As a user who reads RoRoRo in one of its 9 languages, I want the new words in my language, so
  that the warning works for me too.
  - [ ] Every new or changed string exists in English and in de, es, fr, id, pl, pt-BR, ru and tr.
  - [ ] Each one goes through the translation verifier before the 1.47 tag, as on every release.
  - [ ] Product nouns stay English, as the rest of the app does: RoRoRo, Roblox, Multi-Instance.
  - [ ] The warning fits at 900 px wide in every language, with no clipped text. The longest
        language is checked on screen.

### Epic: Proof

- As the owner, I want each promise tested against the code that keeps it, so that a later change
  cannot quietly break it.
  - [ ] Each story above has a test that was watched failing before the change that passes it.
  - [ ] There is a test for each of the 3 roads to "not on", and one for the Error state.
  - [ ] There is a test for each "no warning" case under the first epic.
  - [ ] There is a test for each automatic entry point listed in Terms.
  - [ ] A test fails if a person's launch path or an automatic path is added without passing
        through the same check. /spec decides the mechanism.
  - [ ] The new window passes the existing fences: default-button safety, window chrome, the UI
        coverage ledger, accessible names and themed colours.
  - [ ] No launch path awaits a feed. The check reads only state RoRoRo already holds in memory.
  - [ ] The full suite passes on x64 and arm64.
  - [ ] The release smoke opens the warning once on a test profile (a route in the UI walk) and
        closes it with Cancel, or the coverage ledger says why it cannot.

## What we're building

1. **The one-window check.** It is the single rule that answers "is this the one-window state?"
   for every launch.
2. **The warning window for a person's launch.** It has 3 reason variants and 4 choices (3 when
   the user turned Multi-Instance off). A batch is asked once.
3. **The refusal for automatic launches**, with the row text, the log line and the plugin reason
   code `multi-instance-off`.
4. **The banner sentence and the Start anyway text.**
5. **Strings in 9 languages**, verified.
6. **Tests and the smoke route.**
7. **Records:**
   - `docs/features.md`;
   - the reason-code list in `PluginLaunchReasonCodes`;
   - the 1.47 release notes, What's new and reviewer letter, which say what changed for a user
     who starts Roblox first;
   - `docs/decisions.md`.

## What we'd add with more time

- **"Don't ask again" for users who keep Multi-Instance off on purpose.** It is not in this build,
  so that the warning cannot be silenced before anyone knows whether it helps.
- **An account picker in a batch's Launch anyway.** It would let the user choose which one account
  gets the window, instead of the first.
- **Answering the two Store reviews** once 1.47 is live, pointing at the change.

## Non-goals

- **Detecting a launch that merges into an open window while the footer reads On.** The owner cut
  it on 2026-12-25. No known log line shows it, and a signal built without one is the 1.42.1
  mistake.
- **Blocking a person's launch.** Launch anyway always stays: one account in one window still works.
- **Closing a game window without a click.** A windowed client may hold unsaved progress.
- **Changing the startup dialog's choices, the seamless takeover, or the tray-handoff logic.**
  Only words change at startup.
- **Counting how often the warning shows.** RoRoRo sends no usage data.

## Open questions

1. ~~**The plugin contract.**~~ Answered 2026-12-25. Reason codes are host-side strings
   (`src/ROROROblox.App/Plugins/PluginLaunchReasonCodes.cs`) carried on the existing
   `LaunchResult.reason_code` field. `human-check-pending` was added the same way in 1.44 with no
   contract change. `multi-instance-off` needs no version bump and no NuGet publish.
2. **The pending-relaunch drop (assumed above).** Drop, or hold until the state ends? Can wait
   for /spec. The default is drop.
3. **Join from Discord while RoRoRo is minimised to the tray.** The warning needs a visible owner
   window. Bring RoRoRo's window forward first, or show the warning on its own? Can wait for
   /spec.
4. **Startup launches.** If any launch runs during startup before the gate's state is final, it
   is treated as automatic. /spec confirms there is such a path at all (`StartMainAsync` is the
   candidate).
