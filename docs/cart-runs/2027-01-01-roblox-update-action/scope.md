# Update Roblox before a batch, and a compat ceiling that follows Roblox

> Cart scope, 2027-01-01, roadmap Next 8. Written from the owner's answers in chat (22:10 to 22:29 CST).
> Facts behind it: [`evidence.md`](evidence.md). Lines marked **Assumed** are calls the owner has not
> made. Scope only: no spec, no plan, no code.

## Idea

Stop a Roblox update from breaking a batch launch in the middle. RoRoRo updates Roblox first, on a
click, and only then starts the batch. The compat check that was meant to warn about a new Roblox
version finally works, and its ceiling follows Roblox on its own.

## Who it's for

Anyone who launches several accounts at once. On a Roblox update day, **the update starts in the middle
of the batch and the batch fails** (the owner, 2027-01-01). A user sees some windows open, some not,
and no reason.

**Not yet shown:** how it fails. The 120 s hold (pre-warm gate, v1.7) is meant to catch this. A likely
gap, read from the code and not measured: the update check runs every 30 min while the window is
visible, so a Roblox release inside that window is not seen and the batch is not held. The update-day
runs owed since 1.41 are the way to see it. The spike below reads one.

## The owner's calls (2027-01-01)

1. **The ceiling stays,** and the compat run raises it on each Roblox release.
2. **It is raised automatically when Roblox ships,** with no confirmation step. So the drift banner
   shows only in the gap before the job runs, or on a downgrade. A bad Roblox version is named through
   the known-issues feed, as today.
3. **With games open, Update Roblox offers both:** close them and update, or update and leave them
   running on the old version, with a warning.

## What "done" looks like

- **Update Roblox.** A button on the "Roblox has an update" line, an item in the Tools menu and the
  tray, and an offer in front of a batch launch when RoRoRo already knows Roblox is behind. It runs Roblox's own installer once, waits until
  the installed version matches, then runs the batch it was asked for.
- **Numerically behind only.** The offer shows only when the installed version is lower than the
  endpoint's, never on a mismatch alone, and it always has **Launch anyway** (the RoRoRo Mac lesson).
- **Games open:** one window with Close them and update, or Update and keep them (the warning says
  they stay on the old version, and which accounts they are).
- **The drift banner works, and clears on a good launch.** `CheckAsync` reads the installed version through
  `RobloxVersion.TryParseInstalled`, and reads the version a launch will run (the handler), not the
  newest folder.
- **The ceiling moves on its own.** A scheduled workflow reads Roblox's client version, and when it is
  above the signed ceiling, raises the ceiling, signs `roblox-compat.json` and re-attaches it (the
  `compat` workflow, on a timer). The parse fix and the first ceiling move ship in one change, or every
  install sees the banner.
- **A batch that meets an update anyway stops cleanly.** **Assumed:** when a local signal shows an
  install starting mid-batch (the installer process, a new version folder), the batch pauses the
  remaining accounts and says why, instead of launching into it. No network read.

## What's explicitly cut

- **A confirmation step before the ceiling moves.** The owner's call 2.
- **Managing Roblox versions** (pinning, rollback, choosing a channel). That is bootstrapper ground
  and outside the posture in spec §7.1.
- **Updating under Bloxstrap or Fishstrap.** They own the handler and the update; the notice is already
  off under them, and the action is too.
- **Updating at startup or on a timer with no click.** **Assumed:** the update runs only when a person
  asks, or accepts the offer in front of a batch. Automatic updates are a later call.
- **Downloading an installer from the web.** **Assumed:** the action starts the Roblox launcher
  already on disk. If the spike shows that the launcher cannot update itself, the scope comes back to
  the owner before any download is designed.

## Rules it must keep

- **No launch path awaits a Roblox feed** (`NoFeedInLaunchPathFenceTests`). The offer in front of a
  batch reads the update state RoRoRo already holds in memory; a launch never waits on a GET.
- **The macro wall.** Starting Roblox's installer is a process start of Roblox's own binary, not input
  and not injection. It goes in the reviewer letter by name, and the letter's "no process start" line
  changes.
- **Tray clients (#309).** Close them and update ends game windows through the existing stop path.
  It never ends a tray client while a game runs.
- **Signed feed.** The ceiling job signs with the same CI key as `compat.yml`; nothing unsigned is
  published.

## The spike, before the spec

1. Does `RobloxPlayerLauncher.exe`, run with no link, update Roblox and exit? How long does it take,
   and what does it leave running?
2. Does the installer hold a single-instance lock? What happens when two start?
3. Does a client on the old version and a client on the new version run side by side under one
   multi-instance lock?
4. One real update day, read from RoRoRo's log and Roblox's: how a batch fails when an update starts
   in the middle.

Items 1 to 3 update the real Roblox on this PC and start real clients, so they need the owner's word
and a day Roblox has an update waiting. Item 4 needs a Roblox release.

## Answered in the deepening round (2027-01-01, 22:31 to 22:43 CST)

4. **The banner shows until a launch on that Roblox version succeeds on this PC** ("until it launches
   successfully"). A client on the new version starting and joining clears it, and RoRoRo remembers
   that version as seen working, so it does not come back. The ceiling job's timer is hourly; with the
   local clear it matters less.
5. **The banner's words are a plain statement,** in the update notice's tone, for example "Roblox
   updated to 0.749. RoRoRo hasn't run this version yet." Not a warning.
6. **Update Roblox also sits in the Tools menu and the tray,** always there, including when the check
   has not seen an update. **Not on a single launch:** Roblox already updates itself there without a
   failure.

## Loose implementation notes

- Fix `CheckAsync` to parse with `RobloxVersion.TryParseInstalled` and to read `GetHandlerRobloxVersion`
  first, falling back to the newest folder.
- The ceiling job reads `clientsettingscdn.roblox.com/v2/client-version/WindowsPlayer` (already a
  documented endpoint RoRoRo calls) and writes `knownGoodVersionMax`; `knownGoodVersionMin` stays.
- The offer sits where `PreWarmGate.Decide` runs today, on the state `RobloxFeeds` holds.
- The wait for parity reuses `CompareInstalledTo`; the Mac lesson says 180 s was too slow, so the wait
  ends on parity, not on a timer, with a cap and a clear message when it hits it.
