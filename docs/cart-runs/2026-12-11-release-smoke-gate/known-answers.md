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

Not yet watched failing: an error or an unlisted warning in a real log, an unclean exit, a write
into the real data folder, a renamed route, a missing culture folder. Those are item 7's.

## What a first-run profile holds

After one start: `.welcome-shown`, `.language-notice-shown`, `known-issues.cache.json` and its
`.sig`, `last-exit.json`, `last-known-mutex.txt`, `last-update-check.txt`, `session-stats.json`,
`logs\rororoblox-<date>.log`. The Welcome is remembered by the `.welcome-shown` marker file, not by
a setting: the second start raised no Welcome. No `settings.json`, `accounts.dat` or `consent.dat`
exists until something writes one.

## Not measured by this run

- **A start beside a game window.** No game was open, so ruling 3's real question (does a start
  beside a game and a tray client leave both alone) has no answer yet. It needs a day the owner
  has a game up and says so. The smoke script's rule for it has only run on made-up process lists.
- A seeded profile: rows, the export window, the nine languages.
- The network cut.
- arm64, and any installed package.
- Whether a connector process attached to the test instance (item 9).

## Left on the machine

The unpacked payload and the test folder are under the user's temp folder, in `rororo-smoke-ka`,
kept for the next items. No RoRoRo and no Roblox client is running; the tray client the start
closed was not restarted.
