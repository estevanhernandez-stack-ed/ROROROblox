# Known answers: one measured run of the shipped 1.44.0.0 Store x64 package

Run on 2026-12-11, 09:44 to 09:51 CST, on the owner's word ("take it"). Throwaway scripts in the
session scratchpad; nothing here is a tool yet.

**What was run.** `RORORO-Store-x64-1.44.0.0.msix` (SHA-256 `9e76119a…07fe123b`, the file submitted
to the Store) was unpacked with `makeappx unpack` into a new folder under the user's temp folder and
`ROROROblox.App.exe` was started from there, twice, with `RORORO_DATA_DIR` set on the child process
only and pointing at an empty folder. Between the two starts the capture harness walked it.

**State before.** No RoRoRo running. One windowless Roblox client (a tray client), no game window.
Four `626labs.ur-mcp` connector processes belonging to agent sessions.

## What held

| Question | Answer | Evidence |
|---|---|---|
| Does a payload unpacked from an MSIX honour `RORORO_DATA_DIR`? | Yes. | Title `RoRoRo [test data]`; the Warning below; every file the run wrote is in the test folder. |
| Manifest | `626LabsLLC.RoRoRoBlox`, 1.44.0.0, x64, `runFullTrust` only, nine languages (`en-us, pt-BR, fr, de, ru, pl, es, tr, id`). | read from the unpacked `AppxManifest.xml` |
| Unpack time | 2.1 s, 707 files. | |
| Start to main window | 2.8 s on the first start, 2.4 s on the second. | UI Automation, polled every 250 ms |
| Exit on an outside close | 0.5 s both times. | `taskkill` without `/F` on the pid the script started |
| Exit lines | `An external close request arrived; RoRoRo is quitting.` then `ROROROblox exiting (code 0).` | log |
| `last-exit.json` | `{"state":"running",…}` while up; `{"state":"clean",…}` after exit. | file |
| The next start | `Previous session ended: clean (at <time>).` On a first-ever start: `Previous session ended: none (at n/a).` | log |
| Update check | `Velopack reports not-installed; skipping update check.` | log, Debug |
| Compat feed with the shipped key | `Startup mutex: name=Local\ROBLOX_singletonEvent, source="RemoteConfig", acquired=true.` | log |
| Known-issues feed | `Known issues: 3 entries, 2 with a notice, from the release.` | log |
| Roblox feeds | First read 30 s after the window, as designed: status `Ok`, client version `Current`. | log, Debug |
| Warnings in two starts and two exits | One, twice: `RORORO_DATA_DIR is in use: this run keeps its data in <folder>, and leaves the machine-wide registrations (join links, run on login) alone.` | log: 44 lines, 31 INF, 11 DBG, 2 WRN, 0 ERR |
| The old exit warning (`ServiceProvider.DisposeAsync did not complete within 2s`) | Not seen in either exit. | log |
| The real RoRoRo data folder (1,679 files) | 0 differences. | path, length, write ticks, before and after |
| The registry values (14: the `rororo` classes and the Run key) | 0 differences. | |
| Roblox `LocalStorage` (14 files) | 0 differences. | |

## What did not match the evidence note, or was not expected

1. **The log names the version in three parts.** `ROROROblox starting (v1.44.0, OS …)`, and every
   line carries `v1.44.0`. The exe's file version is the four-part `1.44.0.0`. A version check
   compares three parts in the log and four in the file.

2. **The binary's product version names a commit that is not the tag.** It reads
   `1.44.0.0+5a07e6b6…`. That commit is an ancestor of the tag and differs from it in 26 files. The
   package's contents are the tag's (the French string fixed in the release-prep commit is in the
   shipped French resources; the stamped commit has the old one). So the bits are right and the
   stamp is stale: the packages were built from a working tree whose changes were committed
   afterwards. Nothing a user sees is wrong. A check worth having: the stamped commit is the tag's,
   which means building after the release commit, not before it.

3. **The first-run Welcome dialog is invisible to a top-level window listing.** It is a modal owned
   by the main window, so UI Automation shows it under the main window, not at the root. A watch
   over root windows saw only the main window and reported a clean start.

4. **UI Automation drives straight through a modal.** With the Welcome dialog up, the harness opened
   and closed 12 surfaces behind it and reported each OK. A person could not have reached any of
   them. "Opened and closed" is not "reachable" unless the walk also proves no other window is up.

5. **Two routes fail on a first-run, empty profile, and each leaves a dialog behind.**
   - Route 20 (welcome): the first-run Welcome is already open, the route opens a second, the
     match is ambiguous, and the close step fails for the same reason.
   - Route 23 (export accounts): with no accounts the button raises a "Nothing to export" message
     instead of the export window. The message has no `AutomationId`, so nothing closed it.
   Result: `capture-ui.ps1 -Verify` exited 1 with "2 of 14 surfaces failed" and left three stacked
   dialogs. Neither failure is a fault in 1.44; both are routes written for a lived-in profile.

6. **Stacked dialogs can only be closed from the top.** A modal disables every other window on the
   thread; a close sent to a disabled window is ignored. What worked: each round, close the one
   window Windows reports as enabled. Five rounds returned the app to its main window.

7. **A directory listing reads the open log as 0 bytes.** The content was there (read through a
   shared handle). Size from a listing says nothing while the app is up.

8. **The start ended the idle Roblox tray client, as predicted.** `StartupGate: singleton name held
   by Roblox (as an event) … Blocking.` then `Seamless takeover: 1 windowless tray Roblox client(s)
   hold the Event; closing and reclaiming.` then `StopAll: signalled 1/1`. No game was open. Roblox
   wrote to its own two log files for that client as it exited, which is the only change under
   Roblox's folders. So "Roblox's `logs` folder did not change" cannot be a check when a client is up.

9. **The test instance bound the machine-wide plugin pipe** (`\\.\pipe\rororo-plugin-host`). Four
   connector processes from agent sessions were running. Whether any of them talked to the test
   instance was not looked at. For those minutes a session asking the connector about RoRoRo could
   have been answered by an empty test profile.

10. **The exit code could not be read** by a script that found the process by id. The smoke starts
    the child itself, so it holds the handle; this is a note for the build, not a finding.

11. **The app writes host start-up lines to its standard output** (`Now listening on:
    http://pipe:/rororo-plugin-host`, and three more). Harmless; the smoke should not treat stdout
    as empty.

Found while building the smoke script (item 3), same day:

12. **A first-ever start shows a toast, "RoRoRo now speaks your language".** It is a WPF popup: a
    top-level UI Automation element of the process, control type Window, class `Popup`, no
    automation id, no name, with `TitleText` and `BodyText` children. It was up from about 2.6 s
    and gone somewhere between 9 and 20 s. It is not a dialog and must not be counted as an open
    window: the census skips class `Popup`.

13. **The capture harness bound that toast as its scope.** `capture-ui.ps1` took the first top-level
    element the process owns. On a first-ever start that is the toast, and three surfaces (plugins,
    theme builder and one more) then failed inside the harness, not the app. Fixed in the harness:
    it lists the process's top-level elements and skips popups. No earlier capture run hit this
    because none ran on a first-ever profile.

14. **An outside close sent before any window exists does nothing.** A `taskkill` without `/F` a
    fraction of a second after the process starts is lost, and the app goes on starting. The smoke
    waits for the main window before it closes anything.

15. **An outside close with the first-run Welcome up exits clean in 0.5 s.** The modal does not
    hold the exit.

## Breaks watched failing (2026-12-11)

Each row is a run that had to fail and did. The unbroken package exits 0 before and after.

| Break | Result |
|---|---|
| The package repacked with `ROROROblox.Core.dll` removed | exit 1: "It started: the process exited with code -532462766" (an unhandled .NET exception); no process left behind |
| The good package, asked for as 1.44.1.0 | exit 1: Manifest, File version and Logged version failed; the other 13 checks passed |
| A RoRoRo already running (a test instance) | exit 2: nothing started, nothing closed, report written |
| A package path that does not exist | exit 2, report written |
| The verdict ignores a failed check | self-test fails |
| A run with no passing check counts as a pass | self-test fails |
| The log scan ignores `[ERR]` | self-test fails |
| The log scan allows every warning | self-test fails |
| A log whose lines parse as nothing reads as clean | self-test fails |
| A tray client ended beside a game window is let through | self-test fails |
| A windowed client that ended is not named as one | survived the first time (the next rule caught the same case, so the count was right and the wording wrong); the self-test now asserts the wording, and it fails |
| A removed file is not seen by the before/after diff | self-test fails |
| A changed file is not seen by the before/after diff | self-test fails |
| Any stamped commit matches any tag | self-test fails |

| The seeded pass with the child's proxy on a dead port, not the catcher | exit 1: "Network cut: the catcher heard nothing: the proxy was not in force, so nothing proves the cut" |
| The seeded window asked for a row the seeder never wrote | exit 1: "Seeded rows: not on the main window: SmokeAltFive" |
| The About page held to another version | exit 1: "About page version" failed |
| An outside connection is let through the cut's verdict | self-test fails |
| A silent catcher counts as a held cut | self-test fails |
| A sampler that never ran counts as a held cut | self-test fails |
| A compat feed that still read the network counts as a held cut | self-test fails |
| A host's capitals are kept, so one host can count twice | survived the first time (PowerShell's `-eq` ignores case); the assertion now compares case, and it fails |
| No name is ever reported missing from the window | self-test fails |
| A name in the script's list drifts from the seeder's | `SmokeSeedTests.TheSmokeScript_LooksForTheNamesThisSeederWrites` fails |
| The shipped 1.44 package, its stamp required to be `HEAD` (`-Tag HEAD -RequireTagCommit`) | exit 1: "Stamped commit: binary is stamped 5a07e6b6 but HEAD is f90ea6e9"; every other check passed |
| The same, the stamp required to be a ref that does not exist | exit 1: "no-such-ref names no commit in this clone, so it was not compared" |
| The same, the stamp required to be `5a07e6b6` (the unbroken case) | exit 0: "5a07e6b6 is 5a07e6b6" |
| A required stamp match is treated as not required | self-test fails |
| A stamp match is always required | self-test fails |
| A required ref that names nothing is only noted | self-test fails |
| A required stamp that is missing is only noted | self-test fails |
| Another commit passes | self-test fails |
| A ref that names nothing is compared anyway | self-test fails |

### With `scripts/smoke/breaks.ps1` (item 7)

The script runs the good package, then one smoke per break, and exits 0 only when the good one
passed and every break failed on the check it was aimed at, with the expected words in that
check's evidence. A break is a flag, a repacked package with a file removed, or a throwaway copy
of the smoke script with one piece of text replaced (`scripts/smoke-release.break-<name>.ps1`,
ignored by git and deleted afterwards; a replacement whose anchor is not found exactly once is
reported as NOT APPLIED, not as caught). Reports go to a temp folder, never `dist/smoke`.

Three runs. The first, on the shipped 1.44 Store x64 package, caught five of seven and the two
that got through were both worth having (below). The second, on the same package after the fix,
caught four of four seeded breaks. The third, on a package built from this tree (SHA-256
`8a0032b3...`, needed for the two new routes), caught ten of ten; the access-denied break was
added after it and run alone. Every row is from the third run unless it says otherwise.

| Break | Failed on | Evidence |
|---|---|---|
| (the good package) | nothing | exit 0, 25 checks passed, 2 not run |
| The good package asked for as 1.44.1.0 | Manifest, File version, Logged version | "version is '1.44.0.0', expected '1.44.1.0'" |
| `ROROROblox.Core.dll` removed from the package | It started | "the process exited with code -532462766" |
| One route asks for an id the app does not have (`NavAccountsRenamed`) | Walk | "14 of 15 OK; not opened: 03a preferences-accounts; ... no [ListItem] with aid='NavAccountsRenamed'" |
| One route closes its dialog and leaves the Settings window open | Walk | "not opened: 25 import-accounts; ... left open after its close: ShellWindow" |
| The first instance ended by force, not closed | Clean exit, Second start | "exit code -1; ... last-exit.json: 'running'"; the next start logs "Previous session ended: unknown" |
| A file written into the folder the run must leave alone (a decoy stands in for the real one) | Real data folder | "1 difference(s): added: ...written-during-the-run.txt" |
| The seeded `favorites.json` gains a `null` row | Seeded log | "[WRN] ...FavoriteGameStore favorites.json had 1 unusable row(s); they were dropped and the rest kept." |
| The seeded `favorites.json` is cut short and is no longer JSON (until that afternoon: gains a row that is not an object, `42`) | Seeded rows | "not on the main window: Smoke Saved Game" |
| The seeded `accounts.dat` overwritten with words | Seeded log | "[WRN] ...AccountStore accounts.dat was unreadable; recovered 5 account(s) from accounts.dat.bak." |
| `accounts.dat` and `accounts.dat.bak` both overwritten | Seeded start, Seeded rows, About page version, Seeded walk, Seeded log | "windows: MainWindow, 'Saved accounts can't be unlocked'"; all eight names missing |
| This user denied read on the seeded `accounts.dat` (run alone, after the third run) | Seeded rows, Seeded walk, Seeded log | "[ERR] ...MainViewModel Loading the saved accounts failed (UnauthorizedAccessException)"; the walk: "23 export-accounts: ... left open after its close: ShellWindow, 'Nothing to export'" |

What the two that got through the first time taught:

- **A row that is not an object empties the saved games and says nothing.** With `42` in the
  list, `JsonSerializer` throws, `FavoriteGameStore.LoadAsync` catches it and returns an empty
  list with no log line (a `null` row or a row with no name is dropped with a warning; this is
  the other path). The smoke still found "Smoke Test Game" on the window, because the history
  rows carried the same name: the fixture let the check pass. The seeder now gives the saved
  game and the played game different names and place ids ("Smoke Saved Game", "Smoke Played
  Game"), the smoke looks for both, and `SmokeSeedTests` holds them apart. **The silent read is
  a gap in the product, found here and not fixed here**: by the code, the next add or remove
  reads the same empty list and saves it over the file. The favorites cases in
  `StoreWrongShapeTests` and `StoreSalvageTests` are a `null` row and a row with no name; neither
  uses a row that is not an object. Whether the other stores share the gap was not looked at.
  **Fixed the same afternoon on its own branch (PR #347):** the private-server and history stores
  shared it, and all three now read their list row by row, so a junk row costs that row and is
  named in a warning. A build with that fix keeps the saved game when `42` is added, so this
  break changed to a file cut short, which reads as empty before the fix and after it. Run again
  on the package built from `bb5f8296`: caught on Seeded rows.
- **A damaged vault is recovered from its backup.** The break expected missing rows; the app
  read `accounts.dat.bak`, showed all five and warned. That is the 1.39 fix working on shipped
  bytes. The break now expects the warning, and a second break damages both files.

Seen along the way, not looked for: with both vault files damaged the app shows its "Saved
accounts can't be unlocked" dialog, and once that dialog is closed no window is left (the walk
reports "no windows"); the dialog has no automation id. With the vault access-denied the app
stays up with an empty list, and Export raises its stock "Nothing to export" message, which the
harness named as left open and then closed.

A missing culture folder was watched failing once item 6's check existed (the section on the
nine languages, below). The listed "data folder made unwritable" break was not built as written; the
access-denied vault stands in for it and is the one real `[ERR]` line the log scan has been
shown.

### The walk's own rules (item 4)

Thirteen changes, each one replacement in a scratch copy of `smoke-release.ps1` or
`smoke/uia-windows.ps1`, each run against both scripts' self-tests: a non-zero harness exit
ignored, an empty plan passing, a missing surface ignored, an unplanned surface ignored, a
surface reported twice ignored, a FAIL line ignored, a window left open ignored, surfaces
counted instead of named, the plan ignoring the profile, the plan walking a route marked skip, a
route's need never skipping it, a need always skipping it, an unknown need treated as met.
Twelve failed a self-test at once. "An unplanned surface ignored" survived: no assertion had an
extra surface with none missing. It has one now, and all thirteen fail.

One limit of the stamp check, seen on the tree-built package: its binary is stamped `af57ea0c`,
which was HEAD, and the tree had uncommitted changes when it was built. A stamp that matches
says which commit was checked out, not that the tree was clean. The playbook's order (commit,
land on main, build from that commit) is what covers it, not the check.

## The gate (item 13), 2026-12-11

`scripts/smoke-gate.ps1`. Real runs first, then changes to its logic, each of which had to fail
`-SelfTest`.

| Run or break | Result |
|---|---|
| The 1.44 packages with their two reports | exit 0: x64 PASS (24 checks), arm64 NOT STARTED, the two not-run rows printed |
| The same packages, an empty report folder | exit 1 |
| A version with no packages in `dist/` (1.44.1.0) | exit 1 |
| A report for other bytes counts | self-test fails |
| A failing report counts | self-test fails |
| A report for another version counts | self-test fails |
| No package at all passes | self-test fails |
| A missing report is allowed for every architecture, not arm64 alone | self-test fails |
| A report that left a check out (the seeded pass) counts as complete | self-test fails |
| A release where nothing was started passes | self-test fails |
| The oldest matching report is quoted, not the newest | survived the first time; the rule became "any complete passing report for these bytes is evidence, the newest is quoted", and it fails |
| Report times are sorted as text | survived once the rule changed: the printed form is month first, so text order is wrong only across a new year. Times are compared as times now, with a 31 December and 1 January case, and it fails |
| An architecture that was not started is not named | self-test fails |
| The not-run rows of the quoted report are not printed | self-test fails |
| An architecture's capitals are kept | self-test fails |

`finalize-store-build.ps1 -StampOnly` (item 14), run under Windows PowerShell 5.1 as the playbook
runs it: at the tree's own version (1.44.0.0) it exits 0 and `git status` shows no change to the
manifest or the csproj; at 1.44.1.0 it changes one line in each and builds nothing; with
`-RestoreManifest` as well it throws before touching anything.

## The network cut (item 5), measured 2026-12-11

The question: can the seeded pass run without one byte reaching Roblox? Measured in an order that
could not leak, on the shipped 1.44.0.0 payload.

| Run | Profile | Child's proxy | Outside addresses the sampler saw | What the catcher heard |
|---|---|---|---|---|
| Control | empty (no cookie exists) | none | 4 (two GitHub, two CDN) | nothing |
| Cut | empty | the catcher | 0 | 5: `github.com` three times, `api.status.io`, `clientsettingscdn.roblox.com` |
| Seeded | five made-up accounts | the catcher | 0 | 38 in 60 s: the five above, `presence.roblox.com` ten times, `games.roblox.com`, and 22 picture loads to `smoke.invalid` |
| Seeded, walked | the same, all 14 surfaces opened | the catcher | 0 | 50: the same hosts and `economy.roblox.com` |

- **The catcher** is a listener on this PC, started by the script, given to the child as
  `HTTP_PROXY`, `HTTPS_PROXY` and `ALL_PROXY`. It reads the first line of each request, answers 502
  and closes. A tunnel request refused there never sends the request inside it, so no header, and
  no cookie, is ever written to a socket that leaves the PC. It keeps the first line only.
- **Every client that spoke honoured it**: the app's own HTTP clients (feeds, presence, facts,
  pulse) and the picture loader, which is not one of ours. With the cut the log reads `Startup mutex: … source="Default"` where pass A reads
  `source="RemoteConfig"`.
- **The cut logs no warning and no error.** Every refused read is a Debug line (`roblox-status
  read: "Network"`, `Presence poll … returned no data`, `Facts refreshed … error=network`), and
  known issues reads `kept 0 entries from "None": "NetworkFailed"` at Information. The allow-list
  did not grow.
- **The sampler's limit.** A sample takes about half a second. A connection shorter than that,
  from a client that ignored the proxy, could be missed. The control shows it sees the app's real
  clients, which hold their connections open between requests. The catcher is the stronger half:
  it is a count of what was refused, not a sample.
- **An idle seeded profile asks presence for every account every 25 seconds.** Not new, and what
  the app is for; recorded because it is the first time the full list of hosts an idle RoRoRo
  talks to was written down from a measurement: GitHub (three requests at start, one more during
  the walk; which request is which feed was not split out), `presence`, `games`, `economy` and
  `clientsettingscdn` at roblox.com, `api.status.io`, and wherever an account's picture lives.
- **On a seeded profile the smoke can read the window back**: all five rows by name (the renamed
  one by its local name), the note, the saved game, the history rows ("Smoke Test Game · 5 hr
  ago") and the About page's version (`v1.44.0`, three parts, element id `VersionText`).

## What a first-run profile holds

After one start: `.welcome-shown`, `.language-notice-shown`, `known-issues.cache.json` and its
`.sig`, `last-exit.json`, `last-known-mutex.txt`, `last-update-check.txt`, `session-stats.json`,
`logs\rororoblox-<date>.log`. The Welcome is remembered by the `.welcome-shown` marker file, not by
a setting: the second start raised no Welcome. No `settings.json`, `accounts.dat` or `consent.dat`
exists until something writes one.

## The nine languages (item 6), 2026-12-11

In the seeded pass, after the walk: for each of en, de, es, fr, id, pl, pt-BR, tr, ru the script
opens Settings, picks the language in the app's own picker by its native name, and reads three
controls until they match that culture's resx in this tree, letter for letter: the Settings
button on the main window (`MainWindow_Settings`), the Settings window's title
(`Shell_Title_Settings`) and the Appearance tab (`SettingsPage_Appearance`). Russian is picked
last. The app is then closed and started again behind the same cut, and its first frame must be
Russian: the button is read before anything is opened, then the other two.

| Run | Result |
|---|---|
| The package built from this tree (`8a0032b3...`) | pass: "9 languages through the picker, 27 of 27 controls in their own words (en, de, es, fr, id, pl, pt-BR, tr, ru); closed and started again, the first frame was in ru: 3 of 3"; 25 checks passed, 1 not run (an installed package) |
| The shipped 1.44.0.0 Store x64 package (`9e76119a...`) | the same language row, pass. Its two walks fail on route 25 by name ("no [Button] with aid='ImportAccountsButton'"): that id is newer than 1.44. Exit 1, so not filed as a pass |
| The Turkish satellite removed from the package (`breaks.ps1`, `missing-language`) | exit 1: "Nine languages: tr: the picker does not offer 'Türkçe'" |
| The script told the Polish Settings title is another word (`wrong-word`) | exit 1: "Nine languages: pl: the Settings window title reads 'Ustawienia', expected 'Not the Polish word'" |

What that taught:

- **A language whose satellite is missing is not in the picker at all.** The app does not offer
  it and fall back to English; it leaves it out. The check still fails on that language by name.
- **The restart reads the language the picker saved**, not a value the script wrote into
  `settings.json`. The run list asked for a seeded value; picking it through the app and reading
  it back after a restart also proves the pick was saved, and writes nothing by hand.
- **None of the three words is the same as English** in any of the eight other languages. That
  is asserted, on the real resx, in the self-test and again in every run: a word shared with
  English could not tell a language from a fallback, and the row fails as "proves nothing".
- The picker's entries still read as the record's `ToString()` to UI Automation
  ("CultureOption { CultureName = pl, DisplayName = Polski }"), as the sweep script found on
  v1.27. The match is on the `DisplayName` fragment, or the bare name should that be fixed.

The rules, each changed once in a scratch copy and run against the self-tests: fifteen for the
language verdict and comparison (a comparison that ignores capitals, a control not found counting
as fine, a word that never differs, blind spots unseen or ignored, no English words to compare
against counting as fine, trouble ignored, a language
not visited, visited twice, or not wanted, a language's problems ignored, no control read, no
restart, a restart in English, a restart's problems ignored) and one for the gate (the languages
row allowed as not run). All sixteen failed, with the thirteen walk changes run again beside
them and an unchanged copy passing all three self-tests in the same place.

`scripts/sweep-languages.ps1` now calls the same switch (`Set-UiLanguage` in
`scripts/smoke/ui-language.ps1`). The sweep itself was not run: it photographs the owner's real
app. The one call it makes was run on a test instance with an empty test folder: German, Turkish
and English each read back on the Settings button with the main window alone afterwards, and a
wrong expected word made it throw and still close the Settings window.

**The gate no longer lets the languages row be left out.** `smoke-gate.ps1` allowed two not-run
rows; it allows one now (an installed package). The two reports filed for 1.44 that morning list
the languages as not run, so they no longer pass this gate. That is right for the next release
and changes nothing about 1.44, which is published.

**The gate requires the commit stamp as a pass (same day).** The smoke only notes the stamp unless
it is run with `-RequireTagCommit`, and the gate had been passing a report with that note: the
package built from this tree at 12:42 (stamped `af57ea0c`, with `HEAD` at `42456295`) passed it.
`$script:RequiredPass = @('Stamped commit')` now, and the same package and report fail with "did
not hold what a release must prove: Stamped commit". Four changes to the rule each failed the
self-test: the stamp not required when a report is picked, the required list emptied, a note
counted as a pass, and only the newest report considered (a later run without the switches must
not erase an earlier complete one).

**The first run in the release's own order (13:05 to 13:10 CST).** Commit first (`bb5f8296`, a
clean tree), then `finalize-store-build.ps1` at 1.44.0.0 (34 s, no change to the manifest or the
csproj), then the smoke with `-Tag HEAD -RequireTagCommit` on that package (SHA-256 `7ebe2d50…`):
exit 0 in 3 min 34 s, 26 checks passed, 1 not run (an installed package). "Stamped commit:
bb5f8296 is HEAD", 15 of 15 and 16 of 16 surfaces, 27 of 27 language controls and the restart in
Russian, 79 requests to 8 hosts behind the cut with 0 outside connections over 259 samples, the
real data folder at 1,679 files and 0 differences. The gate on that package and report: `GATE:
pass`, exit 0. This is a Store x64 package only; no sideload package was built for it, and the
reports went to a scratch folder so the two filed for 1.44 stay as they were.

## The runner spike (item 8), 2026-12-11

A throwaway workflow on the `spike/runner-smoke` branch, never merged (kept as
`spikes/runner/spike-runner-smoke.yml`). A workflow that is not on the default branch cannot be
started by hand, so its trigger was a push to that one branch. It went further than the item
asked: each runner built the Store package for its own architecture with
`finalize-store-build.ps1`, then ran the whole of `smoke-release.ps1` on it with
`-Tag HEAD -RequireTagCommit`, then the gate.

| Question | `windows-latest` (x64) | `windows-11-arm` (arm64) |
|---|---|---|
| Does a window appear, and does UI Automation resolve it | yes: main window in 5.4 s | yes: main window in 4.7 s |
| The whole smoke | exit 0, 26 checks passed, 1 not run, in 133 s | exit 0, 26 checks passed, 1 not run, in 199 s |
| The walk, the languages | 15 of 15, 16 of 16, 27 of 27 with the restart in Russian | the same |
| The gate | pass | pass |
| PowerShell 7 | 7.6.10 | 7.6.10 |
| The session | interactive, session 2, Explorer running, 1024x768 | the same |
| `makeappx` | SDK 10.0.26100 | SDK 10.0.22621 and 10.0.26100; the x64 tool ran |
| The job, start to end | 4 min 27 s | 6 min 59 s |

Runs: [48859565423](https://github.com/estevanhernandez-stack-ed/ROROROblox/actions/runs/48859565423)
(the smoke) and
[48861249472](https://github.com/estevanhernandez-stack-ed/ROROROblox/actions/runs/48861249472)
(the smoke again, plus the probe below; 238 s and 195 s). **This is the first time an arm64
build of RoRoRo was started by anyone.** It is a package built on the runner from the spike
branch, not the arm64 package that shipped as 1.44.

**A second question, same spike: can a runner start the package by its identity?** Yes, on both.
The package was unpacked, developer mode was switched on in the registry, and
`Add-AppxPackage -Register AppxManifest.xml` took 1 to 2 s. Windows listed
`626LabsLLC.RoRoRoBlox 1.44.0.0` with the family name `626LabsLLC.RoRoRoBlox_wz1chhb2h2v4a`
(the Store install's own), unsigned, in development mode. Started through
`shell:AppsFolder\<family>!ROROROblox`, a window came up in 2.4 s (x64) and 2.5 s (arm64). Its
nine first-run files went to the package's own folder
(`…\Packages\<family>\LocalCache\Local\ROROROblox`) and the real folder was never created,
which is the 2026-10-11 measurement again on a clean machine. `HKCU\Software\Classes\roblox-rororo`
existed after registration. Removing the package removed its data folder.

What the runner did not show:

- Four rows prove nothing there, because a clean machine has nothing to disturb: the real data
  folder (0 files), the registry values (0 and 1), Roblox clients and Roblox's folder (0 files).
- The network cut heard 7 hosts where this PC hears 8 (`clientsettingscdn.roblox.com` is missing).
  Not examined; a machine with no Roblox installed is the likely reason and it is not shown.
- The probe read the process's main-window title as empty on both runners, and the Sandbox did
  the same, so the probe's "window" is a window handle and a start line in the log, not a title.
- A report's time is the runner's local time: UTC on one, Pacific on the other.
- The installed-package probe registers an unpacked payload. It does not install a signed
  package, and it did not walk the app or read the two extension registrations beyond the one
  registry key.

**What it would take to get the Store packages there (question 6).** Two ways, and the spike only
tried the first. (a) The runner builds them, as it did here: the packages that go to Partner
Center are then the runner's, downloaded from the run with their reports, and the gate matches
them by hash as it does now. (b) The packages are built on this PC and sent up (a draft-release
asset or an artifact), and the runner starts those bytes. The sideload package is the catch in
(a): it is signed with the dev certificate, which lives on this PC and nowhere in GitHub.

## The Sandbox spike (item 9), 2026-12-11

Windows Sandbox was already enabled on this PC (Windows 11 Pro), with the `wsb` command line. The
kit is `spikes/sandbox/`: a `.wsb` with the kit folder read-only, a results folder writable,
networking off, and a logon command. No download was needed: the kit's PowerShell 7 is a copy of
the one installed here.

| Question | Answer |
|---|---|
| Did it run without a click | yes, from two commands: `wsb start --config …`, then `wsb connect --id …`. Start alone is headless: no window, no logon session, and the logon command waits. A command can be run as System without a session, but nothing renders there |
| How long | 102 s from start to the last line of the report |
| Was the sideload package installed for real | yes: `RORORO-Sideload-x64-1.44.0.0.msix` (the shipped one) in 4 s, signature kind Developer, under `C:\Program Files\WindowsApps`, with its certificate in `LocalMachine\TrustedPeople` inside the sandbox only |
| Did the window render | yes, in 4.1 s; the screenshot shows the Welcome over the main window and the language notice |
| Did the walk resolve | yes: the Welcome was closed by its own close, then 14 of 15 surfaces OK in 52 s. The one failure is `25 import-accounts`, whose automation id is newer than 1.44, the same result the shipped bytes give on this PC |
| Where the data landed | the package's own folder (7 files); the real folder was never created |
| Can an unpacked Store payload be registered there | yes: the shipped 1.44 Store x64 payload, with developer mode switched on, registered in 1 s and started in 4.1 s |
| The log with no network | 69 lines, no warning, no error |

Two things the first attempt found:

- **The `dev-cert.cer` at the repo root is not the certificate that signed the shipped sideload
  package.** The first install failed with `0x800B0109`. The package's signer has the thumbprint
  `8232F92D…` and expires 2029-05-14; the stray `.cer` has `4D745C22…` and expires 2029-08-12.
  Same subject, another key. The kit now reads the public certificate out of the package's own
  signature (`Get-AuthenticodeSignature`), which cannot be the wrong one. The `.cer` is
  untracked, so nobody outside this PC has it.
- The sideload package and the Store payload share one identity, so the kit removes the first
  before it registers the second.

Not shown by the Sandbox: arm64 (the host is x64); the Velopack Setup; a walk of the registered
Store payload; the languages or the seeded pass inside it (the smoke script itself was not run
there, since it unpacks with `makeappx` and a sandbox has no SDK). The RBX15 kit the roadmap
cites is still not in the local clone, whose last commit is 2026-10-18, before the kit's date.

## What the two spikes say about the lane (item 10), not decided

- **The runner can carry the Store packages**, both architectures, on a clean machine every time,
  in five to seven minutes, with nothing running on the owner's PC. It needs the packages to be
  there (question 6).
- **The Sandbox can carry what must be installed signed**: the sideload package today, the
  Velopack Setup by the same route. x64 only, and it opens a window on this PC's desktop.
- Either can fill the "Installed package" row: the runner by registering the payload, the
  Sandbox by a real install.

## The isolated lane (item 10), 2026-12-11

Built the afternoon both spikes held, on `feat/smoke-installed-lane`. One new pass inside the
smoke, and two places it can run.

**The installed pass** (`scripts/smoke/installed.ps1`, switched on by `smoke-release.ps1
-Installed` after passes A and B, or `-InstalledOnly` alone). The package is installed, started
through the shell by its identity, walked, closed from outside and removed. An unsigned package
(what the Store gets) is registered from its unpacked files, which needs developer mode; a
signed one is installed as it is. Eleven rows, each one something only an installed package has
or does:

| Row | What it holds |
|---|---|
| Installed identity | Windows lists one package: the frozen name, the version asked for, the manifest's architecture, the family `626LabsLLC.RoRoRoBlox_wz1chhb2h2v4a` |
| Installed registrations | every link protocol the manifest declares (the join link among them) is associated with the package, its handler opens `<family>!ROROROblox`, and it is a link scheme for the user |
| Installed start | the shell starts it by identity, a main window appears, and the process runs from the package |
| Installed data folder | the data is under the package's own folder, `%LOCALAPPDATA%\ROROROblox` was not created, and `RORORO_DATA_DIR` was ignored |
| Installed logged version | the log names the version and says "Packaged install" |
| Installed Welcome | the first-run Welcome is up and closes by its own close |
| Installed walk | the 15 surfaces of an empty profile, under the package's identity |
| Installed startup task | Windows holds the run-on-login task, and it is off |
| Installed exit | the outside close ends it: exit code 0, the log's exit line, `last-exit.json` clean |
| Installed log | no error and no unlisted warning |
| Installed removal | the package, its data folder and its link schemes are gone; developer mode and the signer's trust are back as they were |

**It refuses anywhere a RoRoRo lives.** Every RoRoRo package has one identity, so installing over
a real one replaces it, and a packaged build writes into `%LOCALAPPDATA%\ROROROblox` in place when
that folder exists. Either is exit 2 before anything is changed. Measured on this PC, twice (a
Store package with `-Installed`, the sideload package with `-InstalledOnly`): exit 2, naming
`626LabsLLC.RoRoRoBlox_1.43.0.0_x64__wz1chhb2h2v4a`, and the Store build was still there after.
(This PC's Store build was still 1.43.0.0 that afternoon, hours after 1.44 was published.)

**Lane one: GitHub runners** (`.github/workflows/smoke-lane.yml`, started by hand). Each runner
builds the Store package for its own architecture from the commit it is started on, runs the
whole smoke with `-Tag HEAD -RequireTagCommit -Installed`, then `smoke-gate.ps1 -RequireInstalled
-AllowNotStarted none`, then one break. Run 48878790838 at `883864a3`, the first try:

| | `windows-latest` (x64) | `windows-11-arm` (arm64) |
|---|---|---|
| Smoke | exit 0, 37 passed, 0 not run, 269 s | exit 0, 37 passed, 0 not run, 237 s |
| Registered | in 1 s, signature None | in 1 s, signature None |
| Started by identity | main window in 2.4 s | main window in 2.3 s |
| Data | 9 files in the package's folder, no real folder | the same |
| Walk under identity | 15 of 15 | 15 of 15 |
| Lane gate | pass, 37 checks | pass, 37 checks |
| Break | caught | caught |
| Left on the runner | no package, no data folder | the same |
| Whole job | 8 min 37 s | 9 min 23 s |

Run 48883096592 at `b98ccb0c` repeated it with the workflow's last two additions: both runners
green again (37 passed, 0 not run, gate pass, break caught), the four self-tests passed on each,
and the check that fails the job when a RoRoRo package or data folder is left on the runner read
none. While the lane was being built the workflow also ran on every push to its branch, because
a workflow that is not yet on the default branch cannot be started by hand; that trigger is
gone, so **the first run started by hand has not happened** and waits for the merge.

"0 not run" is the first report in which nothing is left out: both unpacked passes, the nine
languages and the installed package, on both architectures.

**The break carried into the lane** is `startup-task-on` in `breaks.ps1`: the manifest's
`Enabled="false"` on the startup task is changed to `"true"`, the package is packed again, and
the installed pass must fail. On both runners it did, on the row it was aimed at: "RoRoRo:
state 2 (on) on a first start; run-on-login must be off until the user turns it on". It is left
out by name on any machine where the installed pass cannot run (`-InstalledLane` runs it).

**Lane two: Windows Sandbox** (`scripts/smoke/sandbox-lane.ps1`), for a signed package. The host
builds a kit (a copy of the installed PowerShell 7, the package, the smoke's own files: 391 MB),
starts a sandbox with no network that sees the kit read-only, and the sandbox runs
`smoke-release.ps1 -InstalledOnly -TrustSigner` with the commit read on the host handed over.
On a sideload package built from `883864a3` (SHA-256 `bc3856c8…84005708`, 107.7 MB, signer
`8232F92D…`):

- **Pass, 117 s end to end**, 18 checks passed and 3 listed as not run (pass A, pass B, the nine
  languages: left out by `-InstalledOnly`, by name). Installed in 6 s, signature Developer, under
  `C:\Program Files\WindowsApps`; main window in 6.8 s; 6 files in the package's folder; 15 of 15
  surfaces; the signer was trusted in the sandbox's `LocalMachine\TrustedPeople` for the run and
  removed. With no network the mutex name came from the built-in default, as it should.
- **The same package asked for as 1.45.0.0: exit 1 in 38 s**, on Manifest, File version and
  Installed identity, and no sandbox was left running.

**The rules were tried.** 45 changes to the installed pass's verdicts, the plan that decides
whether it may run, the manifest reader, the lane name and the gate's `-RequireInstalled` list
were each made in place: all 45 failed a self-test, and the unchanged scripts passed. The smoke
scripts' self-tests now run in CI as well (`ci.yml`), where before only a person ran them.

**What changed from the item as written.** The item said "the nine checks on a real fresh
profile, and three more"; the pass that was built is the eleven rows above, because pass A
already runs the fresh-profile checks on the same bytes and the installed pass is for what
installing changes. The acceptance asks for a report on the Velopack Setup too: **that is not
built**. The Setup exists only as a release asset, so a lane has to fetch it from a draft
release, which on this PC is a download that needs the owner's word and on a runner needs the
draft to exist first. The box stays open for that clause.

**Not decided (the owner's).** The lane is built and offered; the release rule is as it was.
Still his: whether the packages a runner builds are the ones a release ships (then one set of
bytes carries both lanes' reports), or this PC keeps building them and the runner's run is
evidence about the commit, not about the shipped bytes; and whether the Sandbox run on the
sideload package joins Phase 4b.

## A release's new surface, shown by a stand-in (item 11), 2026-12-11

1.44's row for a human check appears only after Roblox stops a real client at one. No smoke of
a fresh or seeded profile reaches it, and it shipped unseen by any automated run. The question
was whether the shipped package could be brought to show it with no test code in the product.
**It can.** The spike held on its first run, on the shipped 1.44.0.0 sideload package
(`dist/RORORO-Sideload-x64-1.44.0.0.msix` of the release build, stamped `5a07e6b6`).

**How.** In Windows Sandbox, with no network:

1. The package is installed and its own data folder (`…\Packages\<family>\LocalCache\Local\ROROROblox`)
   is filled with the smoke's made-up profile before the first start. The seeder runs there
   with its own runtime, because the vault is sealed for the user who writes it. The packaged
   app read the profile: five made-up accounts on the window.
2. A stand-in process named `RobloxPlayerBeta` opens one window titled `Roblox - SmokeAltOne`,
   the title RoRoRo gives that account's window. It is compiled inside the sandbox from
   `scripts/smoke/standin/StandIn.cs` by the Windows PowerShell that machine comes with, so no
   file by that name is ever made on this PC, and it refuses to start where Roblox is installed.
3. RoRoRo is started by its identity. Its start-up gate counts the stand-in ("0 windowless + 1
   windowed leftover Roblox process(es)") and shows the leftover dialog, which is answered with
   Continue, by its whole name; the dialog's other button is "Clean up + continue" and is never
   pressed. The startup scan then logs `Re-attached pid … to account … (title 'SmokeAltOne')`.
4. Lines cut from `a-check-mid-session-then-278.log` are written into the sandbox's own
   `%LOCALAPPDATA%\Roblox\logs`, their times moved so the last line is now and their join lines
   naming the made-up account's user id. RoRoRo logs `Client log bound to account … by "JoinLine"`
   (the log was created 2.1 to 2.9 s after the attach, inside the 10 s window).
5. The row is read through UI Automation.

| Written | RoRoRo's own log | The account's row, read back |
|---|---|---|
| Lines 1 to 84: nine joins and two 403s on another path, no refused join (the control) | bound by JoinLine; no state | nothing from this surface, for 46 s after the bind (longer than one of its 30 s reads) |
| Lines 1 to 89: through the check being drawn | `CheckWaiting … request "JoinGame" #3713` | "Stopped at a human check"; the badge "Human check"; "Clear it in the Roblox app on your phone."; the button "Launch this account by following from now on" |
| Lines 90 to 102: the disconnect | `Dropped … code 278, after a check true` | the badge "Human check"; "Roblox disconnected this client (278). The human check went unanswered. The window is still open." |

Every sentence is the shipped English string (`Shell_Status_CheckWaiting`,
`Shell_Health_HumanCheck`, `Shell_Landing_ClearOnPhone`, `Shell_Landing_FollowOffer`,
`Shell_Landing_Dropped`, `Shell_Landing_CheckUnanswered`, `Shell_Status_WindowStillOpen`).
Nothing from this surface appeared on any other account's row. The 4 min 53 s between the
check and the disconnect in the real session is pressed into the half minute between the two
writes; the first write keeps the session's own pace.

**The reader was wrong once, and the control caught it.** The first control run reported a
sentence 4 s in, before RoRoRo had read anything: the raw UI Automation view lists a button
that is on the window and collapsed. The reader now counts only what is on screen, only in the
account's own row (the list item naming the account that holds the most, since the account's
name is on the window more than once), and reports what is on screen anywhere else as a
failure and what is hidden as a count. A silent reading is taken only after RoRoRo has logged
the bind, and lasts 45 s.

**Built from it:** `scripts/smoke/rehearse.ps1` and a rehearsal file per surface under
`scripts/smoke/rehearsals/` (the first: `1.44-human-check.json`, the table above). A file
names a fixture, a made-up account, the words only this surface puts on a row, a control and
the steps with what the row must then show. `sandbox-lane.ps1 -Rehearsal <file>` runs it in
the same sandbox after the installed pass and writes `<package>.rehearsal.json` beside the
smoke's report; a failure in either is exit 1.

| Run through the lane | Result |
|---|---|
| The shipped 1.44.0.0 sideload package, tag `v1.44.0.0` required | rehearsal pass, 3 readings; the lane is exit 1 on the two smoke rows already recorded for those bytes against this tree (stamped `5a07e6b6`, not the tag; route 25's id is newer than 1.44) |
| A sideload package built from `883864a3` (SHA-256 `bc3856c8…`), that commit required | exit 0 in 294 s: 18 checks passed and 3 named as not run, and 3 readings |
| The same package, a rehearsal file broken on purpose: its one step ends at line 84, before the event, and still expects the badge and the sentence | exit 1 in 318 s: the smoke passed, the control was silent for 45 s, and the step failed after its full 90 s with "the row does not show 'Human check'" |

**It refuses anywhere but a machine that is thrown away:** a Roblox folder, a RoRoRo package
or data folder, a running client or RoRoRo, or any gateway on an interface that is up. The
last is what keeps the made-up profile's made-up cookies off the network, and it means a
GitHub runner refuses too. So a rehearsal is x64 and sideload only for now.

**The rules were tried.** 63 changes made in place to the rehearsal's rules (the file's
checks, the times, the reader, where it may run, the shipped-string check, the verdict), to
the 1.44 file itself and to the lane's joining of the two answers each failed a self-test.
Four survived the first pass (a collapsed control in the account's own row counted as shown;
another row's sentence counted as the account's; a longer or differently capitalised name
taken for the account; the rehearsal's exit code never written) and each got an assertion
before the second pass. The reader's code did not change after the sandbox runs above. The
self-test also holds every rehearsal file in the tree to its fixture, to an account the seeder
makes, and to sentences the app ships: change a string and CI says which rehearsal waits for
the old one.

**What this is not.** A rehearsal shows that the row appears, with these words, when the
client log says what a real log said on 2026-12-09. It does not show Roblox drawing a check,
and a real human check read against 1.44 is still owed. The fixture's lines are the marker
lines of the real log, not the whole log.

## The lanes join the release rule (the owner's rulings 1 and 2), 2026-12-11 evening

The ruling: the packages a runner builds are the release's Store packages, and the three lanes
stop being offered and become required (`brief.md`, "Rulings from the owner, 2026-12-11,
evening"). Built: `scripts/smoke/fetch-lane-packages.ps1`, `smoke-gate.ps1 -Release`, and a
report name per lane.

**Two defects in merged code, found while building it.**

- **The gate crashed on a rehearsal report.** A `<package>.rehearsal.json` in the report folder
  has no `packageSha256` (its field is `sha256`) and no `checks`. Under strict mode main's gate
  stopped with `The property 'packageSha256' cannot be found on this object`, before it printed
  a verdict. Confirmed on main's own code with a scratch `dist/` holding one smoke report and
  one rehearsal report. The Sandbox lane writes that file beside the smoke reports, so any gate
  run after a rehearsal would have hit it. The gate now sorts reports by shape first
  (`Test-SmokeReport`, `Test-RehearsalReport`) and a file that is neither is named and skipped.
- **The Sandbox lane wrote over the local smoke's report.** Both filed `<package>.json` for the
  same sideload file, so the later run replaced the earlier one and the gate saw one lane. The
  Sandbox lane files `<package>.sandbox.json` now, and a runner's report is filed as
  `<package>.runner.json` by the fetch, so a local smoke of a fetched Store package cannot
  replace the runner's report either.

**The release rule, on made-up report folders** (14 command-line runs of the gate, each in a
scratch `dist/` with files of the right shape; the answers below are exit codes and the printed
lines):

| Case | Answer |
|---|---|
| Runner reports for x64 and arm64, a local and a Sandbox report for the sideload file, the rehearsal named | exit 0 |
| The same with `-NoRehearsal "<why>"` and no rehearsal report | exit 0, the sentence printed as STATED |
| The same with neither `-Rehearsal` nor `-NoRehearsal` | exit 1 |
| Both given | exit 1 |
| `-Rehearsal` naming a file that is not there | exit 1 |
| The local rule (`-RequireInstalled -AllowNotStarted none`) on the same folder | exit 0, as before |
| No arm64 package | exit 1 |
| An arm64 package with no report | exit 1 |
| No sideload file | exit 1 |
| The sideload file never installed (no Sandbox report) | exit 1 |
| The sideload file never started unpacked (no local report) | exit 1 |
| The rehearsal named and never run | exit 1 |
| `-Release` with `-AllowNotStarted` | refused before reading anything |
| `-Rehearsal` without `-Release` | refused before reading anything |

All 14 answered as written. The self-tests of the gate, the Sandbox lane, the fetch and the
smoke pass, and both workflow files parse.

**Not run.** The fetch against a real lane run: `gh run download` was refused in the session
that built it, so the script has only read made-up folders. Run 48902661453 on `160be047`
holds the two artifacts (111.8 MB and 105.2 MB, until 2026-12-26). A release under `-Release`.
A runner-built package through certification. The rehearsal's mutants and `breaks.ps1` were not
run again after these changes.

## A start beside a game window (item 3's open clause), 2026-12-11 evening

The owner's main was in Pet Simulator 99 (one game window) with Roblox's tray client beside it,
and he approved the run: his Store RoRoRo (1.43.0.0) was closed with an outside close (exit
code 0, both Roblox clients stayed), the smoke ran three times, and RoRoRo was started again.

| Run | Package | Result |
|---|---|---|
| 1 | The shipped 1.44.0.0 Store x64, the merged script | **exit 1**: "It started: no main window in 15 s". 2 clients before, both running after |
| 2 | The same package, the script with the fix below | every row passed but the walk: 14 of 15 and 15 of 16, both on route 25 |
| 3 | A sideload package built from `883864a3` | **exit 0: 24 checks passed, 1 not run** (the installed package). Walk 15 of 15, seeded walk 16 of 16, nine languages 27 of 27 |

**Run 1 failed because the rule was written and never built.** The design, the playbook and
this file all said a leftover-clients dialog is answered with "Continue". Nothing in
`smoke-release.ps1` did it: every real run before this one had no Roblox client up, so RoRoRo
never asked, and the self-test covered the before-and-after count only. Beside a game RoRoRo
shows `LeftoverProcessesWindow` through `ShowDialog` before the main window exists, so the
smoke waited 15 s for a window that could not come. Nothing was closed: the dialog's default is
Continue, and the smoke ended its own instance.

**The fix.** `Wait-ForMainWindow` now looks, on every poll, for a window of the process it
started whose title is the dialog's title in one of the nine languages (read from the resx
files, not typed in), and presses the one button named for `LeftoverProcessesWindow_Continue`
through UI Automation's Invoke. It presses nothing if it finds two such buttons or none, and it
never presses a button named for `ClearStrays` or `CleanUpContinue`. Each answer is written to
the report as a note row. The self-test holds the words for all nine languages against the
tree. The dialog has no automation ids; one would make this a lookup by id, and it is a
product change for a later release.

**What runs 2 and 3 measured.** RoRoRo asked on all 4 starts of a run (two on the empty
profile, the seeded start, and the restart in Russian, whose title the smoke read as
'Оставшиеся процессы Roblox'). Each time one press, Continue. The test instance's log, run 2:
`StartupGate: singleton name acquired with 1 windowless + 1 windowed leftover Roblox
process(es)`, `Startup paused: … showing the leftover-process dialog`, `Startup resumed:
leftover dialog answered "None"`, and `StopIdleTrayClients: kept idle tray client pid(s) 12856:
another Roblox client is running`. The tray client rule held on 1.44 beside a real game. Both
Roblox clients, same pids, were running after every run. The real data folder: 1,679 files, 0
differences. Registry: 14 values, 0 differences. Roblox's LocalStorage showed 1 difference,
which the report notes and does not hold to zero while a client is running. Behind the cut: 89
requests to 8 hosts, none forwarded, 0 outside connections.

**Run 2's walk failure is the package, not the smoke.** Route 25 opens Import accounts by the
automation id `ImportAccountsButton`, added in `42456295`, after the v1.44.0.0 tag. The shipped
1.44.0.0 binary does not have it, so today's `docs/ui-routes.json` fails that route on the
shipped bytes and passes on a package built from main. A walk is only as old as the package it
walks.

**After.** RoRoRo was started again by its Store identity; it showed the same dialog (three
buttons: Clear strays, Clean up + continue, Continue), Continue was pressed once, and the main
window was up in 9 s with the main's client re-attached.

## The Setup file (item 10's open clause), 2026-12-11 evening

The direct-download channel is `RORORO-win-Setup.exe`, built by `release.yml` when the tag is
pushed. Until this evening nothing had started one. The shipped 1.44.0.0 Setup (111,492,893
bytes, sha256 `c9aa4a6e...752174`, not signed) was downloaded once from the release, on the
owner's word, and run in Windows Sandbox with no network. It was never run on this PC.

**The spike** (a recording script, no judgement, 90 s):

| Question | Answer |
|---|---|
| Does `Setup.exe --silent` install without a click? | Yes: exit 0 in 4.6 s. It does not start the app. |
| Where does it install? | `%LOCALAPPDATA%\RORORO\`: `current\` (651 files), `packages\RORORO-1.44.0-full.nupkg`, `Update.exe`, a `RoRoRo.exe` stub, `velopack.log`. |
| What version is the installed exe? | File version 1.44.0.0; product version `1.44.0.0+c2b32e8f...`, the tag's commit. |
| How does Windows list it? | One entry under the user's own hive, key `RORORO`: RoRoRo 1.44.0, publisher `626 Labs LLC`, `Update.exe --uninstall`, and a quiet form with `--silent`. Shortcuts in the Start menu and on the desktop. |
| Does the installed copy start? | Yes: a window titled `RoRoRo` in 4.1 s by path and 3.4 s by the Start-menu shortcut. The log names v1.44.0, the singleton name is taken, nothing at warning level or above. |
| What does a start register? | `roblox-rororo` under `HKCU\Software\Classes`, running the installed exe with `"%1"`. No run-at-login value. |
| Does it exit cleanly? | Yes, both times: exit code 0 within 0.3 s of an outside close, the log's exit line, `last-exit.json` clean. |
| Does the quiet uninstall work? | Yes: exit 0 in 1.2 s. The install folder, the uninstall entry and both shortcuts are gone. |
| What does the uninstall leave? | The data folder (`docs/PRIVACY.md` already said so) and **the `roblox-rororo` registration, naming an exe that is gone.** Nothing in the product clears it: there is no Velopack uninstall hook. |

**The lane** is `scripts/smoke/setup-lane.ps1` (the host) and `scripts/smoke/setup-installed.ps1`
(what runs in the sandbox, under the Windows PowerShell a sandbox comes with: the kit is the
Setup, that script and the allow-list, with no copy of PowerShell 7). Its report is
`<Setup name>.setup.json`, with the app's own log of the two starts beside it.

| Run | Asked for | Answer |
|---|---|---|
| 1 | 1.44.0.0, `-RequireTagCommit` | Every row passed inside, then **exit 2: "exited 1 and left no report"**. Windows PowerShell 5.1 throws "Argument types do not match" on `@()` around a generic list, and the verdict was handed the rows that way. PowerShell 7 does not, so both self-tests had passed. Fixed; the self-test hands the verdict a generic list now, and runs under both. |
| 2 | the same | **PASS, exit 0, 56 s.** 12 checks passed, 5 named as not run. |
| 3 | 1.43.0.0 on the 1.44 Setup (the break) | **FAIL, exit 1**, six rows. Five were the break: the package name, the file version, the stamped commit (`c2b32e8f` against v1.43.0.0's `2c88a6a5`), the listed version, the logged version. The sixth was the lane's own: "the window is titled ''". The handle shows a moment before the title is set. |
| 4 | 1.44.0.0, after the wait was fixed | PASS, exit 0, 59 s. |
| 5 | the break again | FAIL, exit 1, the five rows and no sixth. |

The rows a pass needs: install, version, registration, start, logged version, link scheme, exit,
second start, log, removal. The stamped commit is a note unless `-RequireTagCommit` is given.
"Setup leaves behind" is a note that names the data folder and the link registration; a
registration left that is not on the script's short known list fails the removal row, and the
list is emptied on the day the product clears its own.

**Where it refuses.** `setup-installed.ps1` answers 2 and changes nothing on a machine with a
Roblox folder, a RoRoRo data folder, an install folder, an uninstall entry, a RoRoRo package, a
running client or RoRoRo, or a gateway. Run directly on this PC it refused on the Roblox folder
(measured). This PC also holds an old `%LOCALAPPDATA%\RORORO` (a `.dead` marker and a log from
2026-07-10), which would have refused it on its own.

**Not run by this lane, and said in every report:** an older Setup-installed version finding,
staging and applying this one (there is no network in the sandbox and nothing there serves a
release feed, so **the update path of the direct-download channel is still started by nobody**);
the walk and the nine languages on the Setup-installed copy; the app's network reads; the
interactive Setup and the SmartScreen prompt on a downloaded file.

## Not measured by this run

- **A start beside a game window, further than the above.** One game window and one tray client,
  on the unpacked payload, three runs on one evening. Not run: an installed package beside a
  game (the installed pass runs in a sandbox, where there is none), more than one game window,
  and a windowless client with no game open beside the script (the app ends a lone tray client
  by design; that start was made by hand before the script existed).
- The nine languages on an installed package (they run on the unpacked payload, arm64 included,
  on a runner), and any word beyond the three probed controls: the check proves the right
  satellite loaded, not that every string is translated.
- The seeded pass with the proxy unset. Not run on purpose: it would send the made-up cookies to
  Roblox.
- The arm64 package that shipped as 1.44, and the shipped packages as the Store installs them. (An
  arm64 build made on a runner was started and passed; a registered payload and a sideload
  install were started in the spikes above, and both run in the lane now.)
- The Velopack Setup's update path: one installed version applying the next (the Setup itself
  is started in a sandbox now, above). A package signed by the Store. A signed install on a runner (the
  dev certificate lives on this PC). A link actually opened through a registered protocol: the
  registration is read, and nothing is launched through it, because a join link starts a launch.
- The installed pass's clean-up after a row stops it early, on a machine that stays: the one
  run that stopped early was in a sandbox, which is thrown away. The runner job fails if a
  package or data folder is left behind.
- Whether a connector process attached to the test instance (item 9).
- A rehearsal on arm64, on a Store package, or anywhere with a network (it refuses there). A
  rehearsal in any language but English. Any surface but 1.44's row: the notice a refused
  sign-in raises, a lost connection (fixture `c`), a refused follow (fixture `b`).
- The stand-in beside a real Roblox client: never run, by design.

## Left on the machine

The unpacked payload and the test folder are under the user's temp folder, in `rororo-smoke-ka`,
kept for the next items. No RoRoRo and no Roblox client is running; the tray client the start
closed was not restarted.

After the evening's runs beside a game (above): the three reports are kept outside the repo,
because a report names the hosts and the clients of a real session. The smoke's kept work
folder from run 2 was deleted. The owner's RoRoRo (Store 1.43.0.0), the main's game window and
the tray client are running.
