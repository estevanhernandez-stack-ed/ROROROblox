# RoRoRo 1.43.1: recognise Roblox's refused sign-in and reset it

> **Banner, 2026-12-09 (afternoon): the body below is wrong about what the first click closes.**
> The owner ruled that the reset leaves games open. As built: with a game window open, the first
> click ends only the refused client, renames the file and launches again; if that launch is
> refused, the button becomes the close-all reset the body describes (label with the count, the
> more-than-shown guard, then the latch). With no game window open the first click is the
> close-all reset, unchanged. The automatic setting is unchanged: no game window open, close-all,
> never after a gentle reset. The gentle reset never ends a tray client. Evidence and what is not
> known: `docs/decisions.md`, the two 2026-12-09 entries on the staged run and the gentle reset;
> run-list items 7 and 8. The body is kept as written.
>
> **Banner, 2026-12-09 (evening): the body has no balloon.** After the gentle reset's live run
> the owner asked whether the refusal needs its own notification, and said yes to one. As
> built: when the line asks for a click and the main window is not the window in front, one
> balloon (the tray's drawn balloon) says what the line says and names the button; a click
> brings the window forward and resets nothing. Once per run of refusals, never when the
> automatic reset runs. It calls `ShowToast` directly and is not an alert kind.
> `docs/decisions.md`, the 2026-12-09 entry on the balloon; run-list item 9.

Status: draft for the owner's review, 2026-12-09. Nothing is built.

## The problem

Roblox shows "Error Code: 403 / An error was encountered during authentication" on every launch, for every account on the PC. It has happened three times on one PC in eight days (2026-12-02, 12-07, 12-09). RoRoRo says nothing when it happens: on 12-09 it logged three normal exits (`exit code 0`, up 6 s and 16 s) while the owner looked at Roblox's dialog.

## What is measured

| Fact | Where it comes from |
|---|---|
| The refusal is one line in the launched client's own log: `status:403` on `auth.roblox.com/v1/authentication-ticket/redeem`, 53-byte body. | Five refused launches: 12-07 (2), 12-09 (3). |
| It is written 0.39 to 0.53 s into the client's life. | 12-09, three logs. |
| The client then quits on its own after 3 to 12 s, or sits behind Roblox's dialog until the user clicks. | 12-09: two exits (6 s and 16 s), and one client still open more than four minutes after it started. |
| A launch that passes writes `Received web login response` and has no such line. | 12-07 (2), 12-09 (1). |
| The account is good: RoRoRo fetched the ticket and read the account's facts without error in the same minute. | RoRoRo's log, 12-09 07:13. |
| A Windows restart does not clear it. | Boot 07:10:15 on 12-09; Roblox's own login-start client was refused at 07:12:44, before RoRoRo ran. |
| Ending every Roblox process and renaming `%LOCALAPPDATA%\Roblox\LocalStorage\RobloxCookies.dat` aside clears it. Roblox writes a new file two seconds after the next sign-in. | Two of two: 12-07 07:43, 12-09 07:27. |
| Other 403s in a client log are not this: `clientsettings…/user-channel` (54 bytes, the background-client tell), `platform-chat-api` (141 bytes, benign), `gamejoin…/join-game` and `play-with-user` (82 bytes, Roblox's human check). | Logs from 12-07, 12-08, 12-09. |
| From inside the Store package's container, a rename of an existing file in an existing real AppData folder happens in place, with no copy in the package's `LocalCache`. | Probe on 12-09: `Invoke-CommandInDesktopPackage` into `626LabsLLC.RoRoRoBlox`, `cmd /c ren` on a probe folder. A stand-in for the app's own process, not the app. |

## What is not known

- **Why Roblox starts refusing the stored sign-in.** In two of the three occurrences the last or longest-refused session in a Roblox client belonged to an account Roblox had flagged (ELeonDog on 12-07; ItsJustEstePapa signed in last at 22:39 on 12-08 and drew a human check). Two cases, not a cause.
- **Whether a refused redeem can ever be about one account.** Every case so far was PC-wide. The wording says what Roblox did and what has fixed it, and does not promise.
- **Whether the rename clears it on another PC.** One PC so far.

## Design

### 1. Recognise it

`Core/Diagnostics/RefusedSignIn` (static, the shape of `StaleTrayHandoff`):

- `LogShowsRefusedRedeem(text)`: true when one line holds both `authentication-ticket/redeem` and `status:403`. The body size is logged, never matched on.
- `AnyLogShowsRefusedRedeem(logDirectory, fromUtc, toUtc)`: Player logs created in the window, read shared and capped at 64 KB (the three refused logs from 12-09 were 11 to 16 KB whole). Never throws; anything unreadable is "not this".
- The log folder is `StaleTrayHandoff.DefaultLogDirectory`. No new folder site for reading.

Two triggers, both off the UI thread, neither awaited by any launch method:

- **Ten seconds after a launch attaches** (`OnProcessAttached`), one check of logs created since the launch was dispatched, less 5 s of slack. This is the one that catches the client sitting behind Roblox's dialog.
- **At exit** (`OnProcessExited`) when the client lived under 60 s and the launch has not already been checked.

A match sets a refused-sign-in state on the view model, logs one Warning (account id, pid, body size, the stored file's size and last-write time), and sets the row's status text. A later launch that passes sign-in clears it.

### 2. Say it

A new `RobloxNoticeKind.SignInRefused`, second in precedence, after `StaleHandoff`: while it is true no launch can work. Warning tone. Draft English:

> Roblox refused the sign-in on this PC (Error 403). Your account is fine. Resetting Roblox's saved sign-in has fixed this.

The line carries one action button, drawn where the status link and "What changed" are drawn today:

- No game open: **Reset Roblox's sign-in**
- Games open: **Close 3 Roblox windows and reset** (the count is live; the plural form comes from `Plurals.Category`)

The button names its cost, so the click is the consent. There is no modal.

### 3. Fix it

`Core/Diagnostics/RobloxSignInReset`, one reset at a time, launches refused while it runs:

1. End every Roblox client with `RobloxInstanceStopper.StopAll()`, then poll the process list for up to 15 s. If any client is still running, stop: nothing is renamed, the line says so.
2. Rename `RobloxCookies.dat` to `RobloxCookies.dat.rororo-aside` in the same folder, replacing an older aside RoRoRo made. The file is never opened. A missing file is not an error. A failed rename stops the reset and the line says so.
3. Launch the account whose sign-in was refused through the ordinary launch path (stamp, fresh tray client, everything).
4. Read that launch with the same detector. Passed: an Info notice, "Roblox's sign-in was reset. {name} is signed in." Refused again: a Warning, "The reset did not clear it. Roblox still refuses the sign-in on this PC. Reinstalling Roblox has fixed that before.", with no button.

**No loop.** After a reset whose launch is refused again, RoRoRo offers and runs no further reset until a launch passes sign-in or the app restarts.

One aside is kept, not a pile: the file is Roblox's credential store, and copies of old ones are not worth keeping around.

### 4. Fix it without asking, when nothing is open (the owner's "maybe")

A setting, `AutoResetRobloxSignIn`, off by default. The Info notice after a first successful reset carries a button, **Do this automatically next time**, which turns it on. It also sits in Settings as "Reset Roblox's sign-in automatically when no game is open".

When it is on and a refused sign-in is recognised:

- **No game open**: RoRoRo runs the reset without asking and says what it did in the Info notice.
- **Any game open**: nothing runs. The line and its button appear as in section 2.

"No game open" is read from the process list at that moment: every running Roblox client is either windowless or the refused launch's own client. Presence is not used; it can be a phone.

At most one automatic reset per app session until a launch passes sign-in.

### 5. Record it

Every launch dispatch logs one Information line with the stored sign-in file's size and last-write time (metadata only). The next occurrence then shows which launch last wrote the file before the refusals began, which tests the flagged-account pattern.

## Rules this has to keep

- **The macro wall.** No input is synthesized and nothing is injected. RoRoRo ends clients it already ends on "Stop all" and renames one file. It already writes `appStorage.json`, `GlobalBasicSettings` and `ClientAppSettings` in Roblox's folder.
- **No call to roblox.com.** Detection reads a local log.
- **No launch path awaits it.** A fence in the style of `NoFeedInLaunchPathFenceTests`.
- **`AppDataRootFenceTests`.** One new Roblox-folder site (the `LocalStorage` path); the count moves in the same commit.
- **A new setting**: `SettingsBlob`, `IAppSettings`, the four private fakes, `SettingsReachabilityTests`.
- **Strings**: English in `Strings.resx`, the eight culture catalogs, `gen-culture-resx.py`, the verifier on the delta before a tag.
- **Buttons**: `ButtonRankFenceTests`, `ButtonStateGateTests`, `AccessibleNamingFenceTests`.
- **Disclosure**: `docs/PRIVACY.md` and the 1.43.1 reviewer letter say RoRoRo may close Roblox clients and rename Roblox's saved sign-in file, that it never reads or copies it, and when.

## Tests that fail when a promise breaks

- A log with the refused line is recognised; a passing log, a redeem that answered 200, and each of the four other 403 shapes are not. Fixtures are the measured lines with ids removed.
- The reset never renames while a client is still running.
- The reset never opens the file: the test holds it open with delete-sharing only, so a read would throw and the rename succeeds.
- A second refusal after a reset produces no second reset, clicked or automatic.
- The automatic path does nothing when the setting is off, and nothing when a windowed client other than the refused one is running.
- Each is watched failing once with the guard removed.

## What cannot be tested before release, and what can

- No automated run touches roblox.com.
- **The state can probably be staged.** `RobloxCookies.dat.aside-20261209` is the refused file. With Roblox closed and the owner's word, putting it back should bring the refusal back, which would also show the file is the carrier. That gives the dev build a real live run: recognise, click, reset, signed in. Each attempt is a refused sign-in on a real account, so two at most. The stored session may stop being refused with time, so sooner is better.
- The Store build's rename runs for real only after publication. The probe above is the evidence until then.

## Out of scope

- Preventing the state. The cause is not known.
- Reinstalling Roblox or touching anything else in its folder.
- The human check (`join-game` 403, 82 bytes). Nothing in RoRoRo can pass it and nothing tries.
