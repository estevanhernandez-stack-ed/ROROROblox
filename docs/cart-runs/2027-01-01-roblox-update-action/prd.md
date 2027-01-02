# Update Roblox before a batch — Product Requirements

> Cart PRD, 2027-01-01, on the owner's word ("run the prd", 22:44 CST). Input: [`scope.md`](scope.md)
> and its six owner calls, and [`evidence.md`](evidence.md). Written autonomously (fully-autonomous
> profile): every call the owner has not made is marked **Assumed** where it appears and is listed again
> under "Open questions". No code, no technical design. The spike in the scope runs before `/spec`.

## Problem statement

On a Roblox update day, a batch launch (Launch All, Squad Launch, a multi-select launch) meets a
Roblox update partway through and fails: some windows open, some do not, and nothing says why (the
owner, 2027-01-01). RoRoRo already has a 120 s hold for this, and it did not save the batch. How it
fails is not yet measured; the spike reads one real update day.

A second, quieter problem: the compat check that was meant to say "Roblox moved past what RoRoRo has
seen" has never fired. It cannot read Roblox's version spelling, and its ceiling has not moved since
July.

## Terms

| Term | Meaning in this document |
|---|---|
| **Installed version** | The Roblox version a launch will run: the one the `roblox-player` link handler points at. When the handler cannot be read, the newest installed version. |
| **Latest version** | The version Roblox's public client-version endpoint reports, as RoRoRo last read it. |
| **Behind** | The installed version is numerically lower than the latest version. A mismatch alone is not "behind". An installed version that is higher (a rollback on Roblox's side) is not behind. |
| **Parity** | The installed version equals the latest version RoRoRo held when the update started. |
| **Ceiling** | `knownGoodVersionMax` in the signed `roblox-compat.json`: the newest Roblox version RoRoRo's feed names. |
| **Seen working** | A Roblox version under which a client launched by RoRoRo on this PC joined a game. |
| **Game window** | A Roblox client with a visible window. The windowless tray client is not a game window. |
| **Strap** | Bloxstrap or Fishstrap owns the `roblox-player` handler. |
| **Batch launch** | One click that launches more than one account: Launch All, Squad Launch, a multi-select launch. |

## User stories

### Epic: The drift banner works

- As a user whose Roblox just updated past anything RoRoRo's feed names, I want a plain sentence that
  says so, so that I know why something may behave differently today.
  - [ ] The check reads Roblox's version in the spelling Roblox uses (`0, 749, 0, 7490123`) and in the
        dotted spelling. Both give the same answer.
  - [ ] It reads the installed version as defined above (the handler first).
  - [ ] When the installed version is above the ceiling and not seen working, the Roblox line shows one
        plain sentence, for example "Roblox updated to 0.749. RoRoRo hasn't run this version yet." No
        warning colour, no icon that reads as an error.
  - [ ] When the installed version is at or below the ceiling, nothing shows.
  - [ ] When the installed version is below `knownGoodVersionMin`, the existing downgrade wording
        applies. **Assumed:** the downgrade case keeps its current words; it is not reworded here.
  - [ ] Under a strap, nothing shows (the strap manages versions).
  - [ ] With no network or a feed whose signature fails, nothing shows, as today.
  - [ ] The sentence takes its place in the Roblox line's precedence after the update notice.
        **Assumed:** contested, outage, known issue, update, then this.
  - [ ] It reads in all nine languages, and the version number goes through the app's number format.

- As that user, I want the sentence to go away once RoRoRo has run the new version on my PC, so that it
  does not nag me for a week.
  - [ ] When a client that RoRoRo launched joins a game while the installed version is above the
        ceiling, RoRoRo records that version as seen working, and the sentence clears at once.
  - [ ] A version recorded as seen working never shows the sentence again on this PC, even after a
        restart, until Roblox moves to a newer version.
  - [ ] A launch that fails, or a client that starts and never joins, does not record anything.
  - [ ] **Assumed:** the record is one version number in a small local file under RoRoRo's data folder,
        listed in `docs/PRIVACY.md`. It holds no account.

### Epic: The ceiling follows Roblox

- As the owner, I want the ceiling raised on its own when Roblox ships, so that I never have to
  remember it (owner's call 2).
  - [ ] A scheduled job runs every hour.
  - [ ] It reads Roblox's latest Windows client version from the same public endpoint the app reads.
  - [ ] When that version is above the ceiling, it sets `knownGoodVersionMax` to it, keeps every other
        field as it was (`knownGoodVersionMin`, `mutexName`), updates `generatedAt`, signs the file with
        the compat key, and re-attaches the json and `.sig` to the latest release, the way the `compat`
        workflow does today.
  - [ ] When the version is equal or lower, it changes nothing and publishes nothing.
  - [ ] It never lowers the ceiling.
  - [ ] It never changes `mutexName`. A job that would write a different `mutexName` fails instead.
  - [ ] If the endpoint fails, answers something that is not a Roblox version, or the signing step
        fails, the job fails visibly in Actions and publishes nothing.
  - [ ] The first raise ships in the same release as the banner fix, so no install sees the sentence
        for a version Roblox released months ago.
  - [ ] **Assumed:** the job also runs by hand from Actions, like `compat.yml`.

### Epic: Update Roblox, on a click

- As a user, I want one control that updates Roblox now, so that I can update before I play instead of
  in the middle of a batch.
  - [ ] **Update Roblox** appears in three places: on the Roblox line when the update notice shows, in
        the Tools menu, and in the tray menu (owner's call 6).
  - [ ] The Tools and tray items are always there, including when RoRoRo has not seen an update.
  - [ ] It is not offered on a single account's Launch (owner's call 6).
  - [ ] Under a strap, the Tools and tray items are disabled with a tooltip that says the strap manages
        Roblox updates, and the Roblox line shows no button (the notice is already off there).
  - [ ] With Roblox not installed, the items are disabled and say so.
  - [ ] A click with no game window open starts Roblox's own installer, once, and shows progress in
        RoRoRo: a plain line such as "Updating Roblox..." and the account launches it is holding, if any.
  - [ ] While it runs, a second click does nothing new; the items read "Updating Roblox..." and are
        disabled.
  - [ ] It ends in exactly one of four results, each said in one plain sentence:
        - **Updated:** the installed version reached parity. "Roblox is up to date (0.749)."
        - **Already current:** there was nothing to install. "Roblox is already up to date."
        - **Did not finish:** the installer exited without parity. The sentence says so and offers
          **Try again**.
        - **Took too long:** no parity by the time cap. The sentence says so; the installer is left
          running, and RoRoRo keeps watching.
  - [ ] **Assumed:** the time cap is 5 minutes. The Mac lesson says a fixed 180 s wait was too slow, so
        the wait ends on parity, not on the clock; the cap only ends the wait.
  - [ ] When the latest version RoRoRo holds is ahead of what the installer installs (the Mac lesson),
        the result is **Updated** at the installer's version, not a dead end. **Assumed:** parity is
        re-read from the endpoint once when the installer exits, before calling it Did not finish.
  - [ ] Nothing in this epic blocks or slows a launch path that is not waiting on it.

### Epic: Game windows are open

- As a user with games running, I want to choose between closing them and keeping them, so that an
  update never takes my games without asking (owner's call 3).
  - [ ] A click on Update Roblox with one or more game windows open shows one themed RoRoRo window
        before anything is closed or installed.
  - [ ] It names the accounts whose games are open (by the names RoRoRo shows), and says a game not
        launched by RoRoRo is open when there is one.
  - [ ] It offers **Close them and update**, **Update and keep them**, and **Cancel**. Cancel is the
        default button and Esc.
  - [ ] **Update and keep them** carries the warning, in the window and not after: the open games stay
        on the old version until they are closed, and the next launch uses the new one.
  - [ ] **Close them and update** closes the game windows through RoRoRo's normal stop, waits for them
        to exit, then updates as above. It never ends the tray client while a game window is still
        open (#309).
  - [ ] A game that will not close within the stop's usual time is named, and the update does not start.
        **Assumed:** the window says which one and offers Try again or Cancel.
  - [ ] Auto-rejoin does not relaunch an account whose game this flow closed, for as long as the update
        runs.

### Epic: The offer in front of a batch

- As a user starting a batch while Roblox is behind, I want RoRoRo to offer to update first, so that the
  batch never meets the update halfway.
  - [ ] A batch launch, when RoRoRo already holds a reading that says "behind", shows one themed window
        before any client starts: **Update Roblox first**, **Launch anyway**, **Cancel**.
  - [ ] It decides from what RoRoRo already holds in memory. The click never waits on a network read.
        With no reading yet, or a reading older than the check's normal cadence, no offer shows and the
        batch runs as today.
  - [ ] **Update Roblox first** runs the update (with the game-windows window first, if games are open),
        then, on **Updated** or **Already current**, runs the batch that was asked for, with the same
        accounts in the same order.
  - [ ] On **Did not finish** or **Took too long**, the batch does not start. The sentence says the
        batch is held and offers **Launch anyway**.
  - [ ] **Launch anyway** runs the batch exactly as today, the 120 s hold included.
  - [ ] Under a strap, no offer shows.
  - [ ] A batch started by something other than a click (the startup launch, a plugin) never shows the
        offer and never updates Roblox. **Assumed:** it runs as today.

### Epic: A batch that meets an update anyway

**Assumed in the scope, kept as a requirement pending the spike.**

- As a user whose batch is already running when Roblox starts installing, I want the rest of the batch
  to wait instead of failing, so that I do not end up with half my accounts open and no reason.
  - [ ] When a local sign shows an install starting after the batch began (the Roblox installer process
        appears, or a new Roblox version folder appears), the accounts not yet launched are held.
  - [ ] The held accounts show one plain line that says Roblox is installing an update and they will
        launch after it.
  - [ ] When the install reaches parity, the held accounts launch in order. **Assumed:** with no further
        click.
  - [ ] When it does not finish within the cap, the held accounts are not launched, and the line offers
        Launch anyway.
  - [ ] This uses local signs only; no network read is awaited.
  - [ ] Accounts already launched are left alone.

### Epic: Automatic launches during an update

- As a user, I want nothing to launch on its own while Roblox is updating, so that an automatic launch
  does not start the same failure.
  - [ ] While RoRoRo's own update runs, auto-rejoin holds, a plugin's launch request is refused with a
        reason plugins can read, and the startup launch waits. **Assumed:** the plugin reason is
        `roblox-updating`, and it needs a capability-map entry like any other reason.
  - [ ] When the update ends, each resumes by its own rules.

### Epic: Tell the people who review and use it

- [ ] The reviewer letter names the new process start: RoRoRo starts Roblox's own installer on the
      user's click. Nothing is downloaded. No input is sent.
- [ ] `docs/PRIVACY.md` gains the seen-working file.
- [ ] The release notes say what Update Roblox does, where it is, and what the sentence means.
- [ ] Every new window is linked into the modal safety fence, listed in the window chrome fence, and has
      a `docs/ui-coverage.json` row. **Assumed:** not routed in the smoke (it needs a real Roblox
      update), with that reason.

## Edge cases and "what if"

- **Roblox is already installing** when the user clicks (the installer process is running). Update
  Roblox does not start a second one; it waits on the one that is running and says so.
- **RoRoRo quits while the update runs.** The installer keeps going; nothing is lost. On the next start,
  the ordinary checks read whatever version is installed.
- **The user starts Roblox from the website** during RoRoRo's update. RoRoRo does not stop it. It
  counts as a game window for the next click.
- **Only the tray client is running, no game window.** That is "no game window open": the update starts
  without the choice window. How the tray client is handled while Roblox installs is a spike question.
- **Offline.** No reading, so no batch offer. A click on Update Roblox still runs the installer, which
  does its own download or fails; the result sentence reports what happened.
- **A rollback on Roblox's side** (installed higher than latest). Not behind: no offer, no update
  notice link, no drift sentence if at or below the ceiling.
- **Keep them, then launch another account.** The new launch runs the new version next to old-version
  games. Whether that works under one multi-instance lock is spike question 3; if it does not, the
  warning in the choice window must say so, and this requirement changes.
- **A sign-in reset or a human check in progress.** Update Roblox does not touch `RobloxCookies.dat` or
  `appStorage.json`. It starts Roblox's installer and nothing else.
- **Two RoRoRo users on one PC.** Roblox installs per Windows user; each RoRoRo sees its own.

## What we're building

All epics above, except where the spike says a requirement cannot hold. The parse fix, the first
ceiling raise and the seen-working clear ship together.

## What we'd add with more time

- Updating Roblox on a timer or at startup, with no click (cut in the scope).
- A per-user setting to always update before a batch without asking.
- Showing Roblox's "what changed" notes inside RoRoRo.
- A compat ceiling per architecture (x64 and arm64 clients share one today).

## Open questions (Assumed above)

1. The downgrade wording stays as it is.
2. The sentence's place in the Roblox line: after the update notice.
3. The seen-working record is a local file listed in PRIVACY.md.
4. The job can also be run by hand.
5. The update's time cap is 5 minutes.
6. Parity is re-read from the endpoint once when the installer exits.
7. A game that will not close: the window names it and offers Try again or Cancel.
8. A batch not started by a click never gets the offer.
9. The mid-batch hold resumes with no further click.
10. The plugin refusal reason is `roblox-updating`.
11. The new windows are not routed in the smoke.
