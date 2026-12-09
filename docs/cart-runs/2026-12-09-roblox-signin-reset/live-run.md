# Staged live run, 2026-12-09 (run-list item 6)

The built flow met a real refusal twice, on the owner's PC, on his word for each step. Recognition
worked both times, the button's reset worked the one time it was pressed, and a by-hand reset that
left a game open worked the one time it was tried. The run also found a layout bug that hid the
button, fixed the same day.

Build under test: the dev build of this branch at `6f0e3f9` (`Build: dev`), on the owner's real
data, with his Store build closed for the run. One test account took both refusals. Times are
Central, from Roblox's client log and RoRoRo's log.

## How the refusal was staged

Roblox's saved sign-in file from the morning's refusal (`RobloxCookies.dat.aside-20261209`, last
written 07:15:58 inside the refused window) was put back as `RobloxCookies.dat` by rename, and the
good file was renamed aside. No file was opened or copied. The staged file reproduced the refusal
every time it was in place.

## What happened

| Time | Step | Result |
|---|---|---|
| 14:36:36 | Dev build started with one game open (the owner's, running since 07:27) | Leftover dialog, "Continue"; re-attached to the game |
| 14:37:26 | Refused file staged; test account launched | No client started: Roblox refused the account's own saved sign-in in RoRoRo (403 on the launch ticket). Account-level, not this bug. The owner signed the account in again at 14:42:48 |
| 14:44:32 | Staged again; test account launched, game still open | **Refusal 1.** Client pid 25696: 403 on `auth.roblox.com` ticket redeem 0.61 s into its life, body 53 bytes |
| 14:44:42 | | RoRoRo logged the refusal 10 s after attach. The line read the refused sentence; the button read "Close 1 Roblox window and reset" (it counts the other game, not the refused client) |
| 14:46:03 | **By hand, the gentle order:** ended only the refused client, renamed the file aside, left the game open | No windowless client existed at that moment |
| 14:46:13 | Test account launched again | **Passed.** Client pid 8328 joined the place 1.07 s into its life; no 403 on the redeem; Roblox wrote a new file at 14:46:18; RoRoRo's refused line cleared by itself. The game never closed |
| 14:47:18 | Test account stopped | Roblox left a tray client (pid 56724) |
| 14:47:59 | **Mistake:** ended that tray client by hand before staging again | Roblox's tray record then named a dead pid with a game still open |
| 14:48:10 | Staged; test account launched | Client pid 64236 died at start, exit code 0xC0000409: the stale tray handoff (#309). It never reached sign-in, so this is not a refusal. RoRoRo named the game that had to close |
| 14:52:45 | Owner's word; staged; his game closed through RoRoRo (it closed itself, exit code 0) | Stale record cleared at 14:52:53. Roblox's new tray client (pid 53696) logged 403s with 54-byte bodies on three signed-in endpoints 0.29 s in |
| 14:53:14 | Test account launched | RoRoRo ended the idle tray client itself, then **refusal 2.** Client pid 69536: 403 on the redeem 0.38 s in, body 53 bytes. Recognised at 14:53:24; the button read "Reset Roblox's sign-in" |
| 14:53:59 | **The button, pressed** (UI Automation invoke) | 14:54:00.43 reset started; one client ended; file renamed to `RobloxCookies.dat.rororo-aside` at 14:54:00.97, 545 ms after the start; relaunch dispatched the same millisecond |
| 14:54:01 | The relaunch | **Passed.** Client pid 48932 joined the place 0.98 s into its life. 14:54:11 RoRoRo logged "Sign-in reset worked"; the line read "Roblox's sign-in was reset. [account] is signed in." with "Do this automatically next time" (not pressed) |
| 14:55:10 | Dev build closed; Store build started | |

Refused sign-ins: two, the budget. One launch that never reached Roblox, one that died at start.

## What it shows

- **Recognition works** on a real refusal, twice, and RoRoRo's own "passed" reading cleared the
  line when the next launch signed in.
- **The built reset works** on a real refusal, once: end, rename, relaunch, confirm, in under 12 s.
- **Games do not have to close** for the rename to clear the refusal: one trial, by hand, one game
  left open, no background client present.
- **A refused client rewrites the stored file** at its own start (2055 to 2031 bytes at 14:44:36,
  back to 2055 at 14:53:17), and the rewritten file is still refused.
- **The per-launch file facts line works**: each launch logged the file's presence, length and
  last-write time, and `exists=false` after each rename.

## What it found wrong

- **The reset button was drawn under "+1 more".** The owner's line had a second notice (known
  issues), and the "more" toggle sat in a ninth grid column the template did not define, so it
  landed on the sign-in buttons' cell and covered them. The button was pressed through UI
  Automation; a person could not have seen or clicked it. Fixed: the column is defined, and
  `TheSignInButtons_AreNotDrawnUnderTheMoreToggle_AtBothWidths` failed on the old layout with the
  two controls in the identical rectangle.
- **Ending Roblox's tray client by hand, with a game open, brought back #309.** CLAUDE.md already
  says so. The reset as built never does this (it ends everything), and a gentler reset must not
  either.

## What it does not show

- The automatic reset (the opt-in setting). Not run.
- The reset with games open through the button (the button was pressed with no game open).
- A background client that loaded the refused sign-in, with a game open and only the file renamed.
- The Store build, the direct download, a second PC.
- Why the earlier stale record (naming the dead refused client, 14:46:13) did not crash the next
  launch when the later one (naming a dead tray client, 14:48:10) did.

## A lead, not a cause

RoRoRo's log shows Roblox refusing three of the owner's saved accounts at the account level (403 on
presence, facts and the launch ticket) from about 23:30 on 2026-12-08. The PC-wide refusal appeared
at the next boot, 07:12 on 12-09. The earlier notes record an account Roblox was challenging in
two of the three sightings; this is the same pattern seen from RoRoRo's side. The staged file
refused a healthy, freshly signed-in account, so whatever the state is, the file carries it.

## Left on the PC

`%LOCALAPPDATA%\Roblox\LocalStorage` now holds the live `RobloxCookies.dat` (written 14:54:05),
`RobloxCookies.dat.rororo-aside` (the refused file, the specimen for any later staging),
`RobloxCookies.dat.aside-20261207`, and two good files set aside during staging
(`RobloxCookies.dat.good-20261209-0727`, `RobloxCookies.dat.good-20261209-1446`). The last two are
spare copies of working sign-ins and can be deleted.
