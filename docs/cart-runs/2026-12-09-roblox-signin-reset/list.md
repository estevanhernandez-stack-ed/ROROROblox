# Run List: roblox-signin-reset

Branch `spec/1.43.1-signin-reset`, attended. Spec: `docs/superpowers/specs/2026-12-09-roblox-signin-reset-design.md`. No worker launches the app or a Roblox client. The full suite (`dotnet build ROROROblox.slnx -c Release`, then `dotnet test ROROROblox.slnx -c Release --no-build`) runs before every commit. Workers do not commit. Nothing is pushed without the owner's word.

- [x] **1. A refused sign-in is recognised and said**
  Spec ref: spec > Design 1, 2 and 5
  What to build:
  **(a) The detector.** `src/ROROROblox.Core/Diagnostics/RefusedSignIn.cs`, static, the shape of `StaleTrayHandoff.cs` beside it: `LogShowsRefusedRedeem(string?)` (one line holding both `authentication-ticket/redeem` and `status:403`), `AnyLogShowsRefusedRedeem(logDirectory, fromUtc, toUtc)` (Player logs created in the window, read shared, capped at 64 KB, never throws), and a metadata-only read of the stored sign-in file (exists, length, last-write) at `%LOCALAPPDATA%\Roblox\LocalStorage\RobloxCookies.dat`. The log folder comes from `StaleTrayHandoff.DefaultLogDirectory`. The `LocalStorage` path is one new Roblox-folder site: add the file to `RobloxFolderSites` in `AppDataRootFenceTests` in the same commit.
  **(b) The triggers.** In `MainViewModel`: ten seconds after `OnProcessAttached` for a launch, and in `OnProcessExited` when the client lived under 60 s and that launch was not already checked. Both run on a background task behind a test seam (the pattern of `StaleHandoffLogCheck` and `StaleHandoffCheckTask`), with an injectable delay so tests do not sleep. No launch method awaits either. Add a fence in the style of `NoFeedInLaunchPathFenceTests` that fails if a launch-named method or `RobloxLauncher.cs` names the detector.
  **(c) The notice.** `RobloxNoticeKind.SignInRefused`, second in the enum after `StaleHandoff`; inputs on `RobloxLineInputs`; text from the catalog. The row's status text says the sign-in was refused. A launch that passes sign-in clears both. No button yet.
  **(d) The record.** One Information line at every launch dispatch with the stored file's size and last-write time, and one Warning on a match (account id, pid, body size, the same metadata). Never the file's contents.
  **(e) Strings.** English in `Strings.resx`; the same keys in the eight `docs/store/translations/ui-<culture>.json` files, matching each catalog's existing words for "sign-in" and "Roblox window"; then `python scripts/gen-culture-resx.py <culture>` for each. Never hand-edit a culture resx.
  Size M.
  Acceptance: Done when tests show the detector true on the measured refused line and false on a passing log, a redeem that answered 200, and the four other 403 shapes in the spec's table; false on a log outside the window and on an unreadable file; the view model raising the notice from a fake check after the injected delay and at a short exit, once per launch; a passing launch clearing it; the notice second in precedence in `RobloxNoticeResolverTests`; the launch-path fence and `AppDataRootFenceTests` passing.
  Verify: the full suite. Remove the `status:403` half of the match and see the false-positive tests fail.
  Stop class: go

- [x] **2. One click resets Roblox's saved sign-in and launches again**
  Spec ref: spec > Design 2 and 3. Depends on 1.
  What to build:
  **(a) The reset.** `src/ROROROblox.Core/Diagnostics/RobloxSignInReset.cs`: ends every client through `RobloxInstanceStopper.StopAll()`, polls the process probe for up to 15 s, and stops with a named result if any client remains. Then renames the file to `RobloxCookies.dat.rororo-aside` in place, replacing an older aside. It never opens the file. A missing file is success. A failed rename is a named result. Injectable clock, probe and file system seam.
  **(b) The button.** One action button on the Roblox line, drawn in the template that draws `RobloxLine_StatusLink` and `RobloxLine_WhatChanged` (`MainWindow.xaml` near lines 109 and 131). Label "Reset Roblox's sign-in" with no game open, "Close {n} Roblox windows and reset" otherwise, with the count live and the plural form from `Plurals.Category`. An existing button style, an accessible name, no local brushes.
  **(c) The flow.** Click: launches are refused while it runs; reset; launch the refused account through the ordinary launch command; read that launch with item 1's detector. Passed: an Info notice naming the account. Refused again: a Warning with no button. After that, no reset is offered or run until a launch passes sign-in. Clients still running or a failed rename: the line says which, and the button stays for a retry by hand.
  **(d) Strings**, as item 1(e).
  Size M.
  Acceptance: Done when tests show: no rename while the probe still lists a client; the rename succeeding on a file held open with delete-sharing only (a read would throw); an older aside replaced; a missing file passing; the button's label for zero, one and several open games; one click producing exactly one reset and one launch; a second refusal producing the Warning and no further reset on a second click; the button fences, the accessible-naming fence, the loc and culture-parity fences passing.
  Verify: the full suite. Remove the still-running guard and see its test fail; remove the no-loop latch and see its test fail.
  Stop class: hold

- [x] **3. The reset runs without asking when no game is open**
  Spec ref: spec > Design 4; the owner's "maybe" (dashboard `GHjdDiJe8hL1QdGkBhrZ`). Depends on 2.
  What to build: A setting `AutoResetRobloxSignIn`, default false: a default parameter on `SettingsBlob` in `Core/AppSettings.cs`, an `IAppSettings` member, the four private fakes (`MainViewModelTests`, `RobloxLauncherTests`, `StreamerIdentityProviderTests`, `Discord/DiscordTestHarness`), and a Settings control so `SettingsReachabilityTests` passes. The Info notice after a successful clicked reset carries a button, "Do this automatically next time", that turns it on. With it on, a recognised refusal runs item 2's flow without a click when every running Roblox client is windowless or is the refused launch's own client, and at most once per app session until a launch passes. With any other windowed client running, nothing runs and item 2's button shows. Strings as item 1(e).
  Size M.
  Acceptance: Done when tests show: nothing automatic with the setting off; nothing automatic with a windowed client other than the refused one running; one automatic reset with none; no second automatic reset in the session after one that did not clear it; the opt-in button writing the setting; settings reachability passing.
  Verify: the full suite. Make the open-game check always answer "none" and see its test fail.
  Stop class: hold

- [x] **4. The new strings pass the translation verifier**
  Spec ref: CLAUDE.md > the eight culture catalogs; `scripts/export-ui-translations.py`
  What to build: `python scripts/export-ui-translations.py`, slice `docs/store/ui-translations.json` to the keys items 1 to 3 added, ingest, review per language, and apply fixes to the `ui-<culture>.json` sources, then regenerate. Size S.
  Acceptance: Done when every new key in the eight cultures has a verifier verdict and no open fix, and `CultureKeyParityFenceTests` passes.
  Verify: the verifier's review status for the batch; the full suite.
  Stop class: go
  State 2026-12-09: done. The cloud verifier judged all 128 pairs twice, each time from a pushed commit. At `2d612d4`: 123 approve, 5 revise. Four of the five flagged "before" as added to "Resetting Roblox's saved sign-in has fixed this."; all eight languages say it, on purpose, so the English gained the word (`6f0e3f9`) and the translations stayed. At `6f0e3f9`: 126 approve, 2 revise, and no flag on that line. The open flags (Turkish in the first run, French and German in the second) are one finding on one string: the setting's description says "Roblox window" where the English says "Roblox game window". Overruled: all eight languages say it that way, the button's own English says "Roblox windows", and a windowed client is what the code counts. Before that pass, all 128 pairs were read on the session model and eleven wordings fixed (`08a393e`). The local verifier judged nothing.

- [x] **5. Docs, disclosure and a whole green suite**
  Spec ref: CLAUDE.md > Decisions, Hard rules; `docs/PRIVACY.md`; `docs/features.md`
  What to build: `docs/PRIVACY.md` says RoRoRo may close Roblox clients and rename Roblox's saved sign-in file, never reads or copies it, and when it does so. `docs/store/reviewer-letter-1.43.1.0.md` and its `.paste.txt` disclose the same. `docs/features.md` gains the row. `docs/decisions.md` gains the three entries already on the dashboard (the 12-09 recurrence and what a restart showed; the second cure; the design and the automatic path) plus the packaged-rename probe. `CLAUDE.md` gains one hard-rule line. The known-issue paragraph in the 1.43 notes is carried into a 1.43.1 notes draft as fixed. Size S.
  Acceptance: Done when the build has 0 errors, the full suite passes, and the docs name what was run and what was not.
  Verify: the two commands in the header.
  Stop class: go

- [x] **6. A live run on the owner's word**
  Spec ref: spec > What cannot be tested before release, and what can
  What to build: Not a build item. With every Roblox client closed and the owner's word for each step: put `RobloxCookies.dat.aside-20261209` back as `RobloxCookies.dat`, launch one account from a dev build on real data, and watch RoRoRo recognise the refusal, reset on the click, and sign the account in. Two refused sign-ins at most. If the restored file is no longer refused, say so and stop: the run then waits for the next real occurrence. After publication, one reset on the Store build confirms the rename from the package.
  Acceptance: Done when the report says which of these ran, with times from Roblox's log.
  Verify: Roblox's client log for each launch.
  Stop class: stop
  State 2026-12-09: ran, 14:36 to 14:55 CST, record in `live-run.md`. Two refused sign-ins on one test account, both recognised. Ran: recognition (twice), a by-hand reset with a game left open (passed), the button's reset with no game open (passed, relaunch signed in). Did not run: the automatic setting, the button with games open, the Store build. Found and fixed: the reset button was drawn under "+1 more" when a second notice was true.

- [x] **7. The reset leaves the games open**
  Spec ref: the spec's banner of 2026-12-09; `docs/decisions.md`, "The gentle reset is built". The owner's ruling, 2026-12-09, after item 6. Depends on 2.
  What to build:
  **(a) The reset.** `RobloxSignInReset.ResetLeavingOtherClientsAsync(accountId, refusedPid, endTrackedClient)`: ends the refused account's tracked client through `StopAccount`, polls the process list for that one pid for up to 15 s, renames the file. Never `StopAll`. Never a tray client.
  **(b) The flow.** In `MainViewModel`: with another game window open and the gentle reset untried, a click runs (a) and launches again. Passed: the Info notice, as before. Refused: the line says the reset did not clear it with windows open, the button stays and now names the windows it will close, and the next click is the close-all reset with its guard and its latch. Nothing was set aside (the client would not exit, the file would not move): the gentle reset is not spent. With no game window open the first click is the close-all reset, unchanged. The automatic setting is unchanged and never runs after a gentle reset.
  **(c) The words.** The button reads "Reset Roblox's sign-in" until its click will close windows. One new sentence, `RobloxLine_SignInStillRefusedGamesOpen`, in nine languages.
  Size M.
  Acceptance: Done when tests show the gentle reset never calling `StopAll` and leaving the other pids in the list; no rename while the refused pid is listed; the first click with a game open producing one gentle reset, no close-all, one launch; a refused relaunch after it not latching, saying so, and the next click closing every window; a refused relaunch after that latching; a gentle reset that set nothing aside not being spent; a launch that passes re-arming it.
  Verify: the full suite. Make the click never gentle, and make the gentle reset call `StopAll`: thirteen tests fail.
  Stop class: hold
  State 2026-12-09: built. Suite 4,616 unit + 27 harness, 0 failed. Both breaks were made and thirteen tests failed. The one new string went through the cloud verifier at `cf3eca1` with the other sixteen: 136 pairs judged, 136 approve, none to revise.

- [x] **8. A live run of the gentle reset, on the owner's word**
  Spec ref: `live-run.md` > What it does not show
  What to build: Not a build item. The owner's walk-through and this are one sitting. Stage the refusal as item 6 did, with one of the owner's games open, on a dev build with real data, his word for each step, two refused sign-ins at most on one healthy account. First refusal: the button, pressed by him, with his game open; the game stays, the account signs in. Second refusal, with the setting on and no game open: the automatic reset. Never end a tray client by hand.
  Acceptance: Done when `live-run.md` gains a second table with times from Roblox's log, and says which of these ran. If the gentle reset does not clear it, record that, press the second button, and record that.
  Verify: Roblox's client log for each launch; a screenshot of each state of the line.
  Stop class: stop
  State 2026-12-09: ran, 16:01 to 16:36 CST, second table in `live-run.md`. Two refused sign-ins on one test account, both recognised. Ran: the button pressed by the owner with one of his games open (the game stayed, the account signed in 5 s after the click), and the automatic reset with the setting on and no game open (signed in 14 s after the launch, no click). Did not run: the second button after a gentle reset that did not clear it, the latch, the Store build. Found: RoRoRo logs a stale tray record after a gentle reset (wrong, log only), and the fix sits in a window the user is not looking at, which became item 9.

- [x] **9. A balloon says where the fix is**
  Spec ref: the spec's second banner of 2026-12-09; `docs/decisions.md`, "The refused sign-in gets a balloon". The owner's question after item 8's first refusal, and his yes. Depends on 1.
  What to build: when the line asks for a click (the refused sentence with its button) and RoRoRo's main window is not the window in front, one balloon through the tray's existing drawn balloon. Title: the line's first sentence. Body: the line's second sentence, then "Click here to open RoRoRo, then press" and the button's own label, filled in from the button's string. A click brings the window forward on the refused account's row and resets nothing. One per run of refusals. None when the automatic reset is about to run, none when a reset's own relaunch is refused, none once resets are latched off. Not a new alert kind: no destinations, no Discord or phone leg, no settings row.
  Size S.
  Acceptance: Done when tests show one balloon naming the button and carrying the account; none while the window is in front, and that moment not spending it; none for a second refusal in the run, and one again after a launch passes; none when the automatic reset runs; the two strings fitting 63 and 255 characters in nine languages with the label filled in; the balloon's words matching the line's in nine languages; exactly three callers of `ShowToast` in the app.
  Verify: the full suite. Five breaks (shown in front, shown every time, never re-armed, shown with the automatic reset, no account on it): one test red for each.
  Stop class: hold
  State 2026-12-09: built. Suite 4,651 unit + 27 harness, 0 failed. The five breaks were made and each turned one test red. No live look: both of the sitting's refused sign-ins were spent before it was built. Three drawn captures instead, in `captures/`: `balloon-refused-en.png`, `-de.png` (the longest title, 61 of 63 characters) and `-fr.png` (the longest body). The cloud verifier judged the two new strings at `d1c60b3` with the other seventeen: 152 pairs, 151 approve, 1 to revise. Both new strings are approved in all eight languages (16 of 16). The one flag is the finding item 4 overruled, "Roblox window" for "Roblox game window" in the setting's description, raised this time for Indonesian.
