# Design: a release smoke gate

Read `evidence.md` first, then `known-answers.md`: one measured run of the shipped 1.44.0.0 package
(2026-12-11) that confirmed most of this page and changed four things, marked **measured** below.

## 1. One command, three answers

```
pwsh scripts/smoke-release.ps1 -Package dist/RORORO-Store-x64-<version>.msix -Version <version>
```

| Exit | Meaning | What the release does |
|---|---|---|
| 0 | Pass. These bytes started, walked and exited cleanly. | The Store commit may go ahead. |
| 1 | Fail. The bits are bad, or a check found something. | Stop. Fix, rebuild, smoke again. |
| 2 | Could not run. The owner's RoRoRo was open, or a tool was missing. | Alert the owner, wait, try again. No Store commit until it passes or he waives it. Never recorded as a pass, never as a skip. |

It writes `dist/smoke/<version>/report.json` and `report.md`: the package's SHA-256 and size, the
lane, each check with its evidence line, the log excerpt for anything that failed, and what was
**not** started (for example "arm64 package: not started"). `dist/` is ignored by git.

## 2. The local lane (this PC)

**Preflight, all read-only. Any miss is exit 2.**
- No `ROROROblox.App` process, from any path. The script never closes one.
- Roblox clients do not stop the run (the owner's ruling, 2026-12-11: "if I start you on the path,
  I know what's going to happen"). A RoRoRo start acts on Roblox processes (re-attach, the leftover
  dialog, the windowless clean-up), so the script records every `RobloxPlayerBeta` pid, and whether
  it has a window, before the start and after the exit. A startup dialog is answered with
  "Continue" and nothing else; the clean-up buttons are on the deny list.
- PowerShell 7, `makeappx`, and the package file with a readable manifest.

**The bytes.** `makeappx unpack` into a new folder under the user's temp folder, outside every repo.
The unpacked folder has no package identity and no `Update.exe` above it, so `RORORO_DATA_DIR` should
apply. The script proves that on every run: if the title is not `RoRoRo [test data]` or the log does
not name the test folder, it ends the process it started and exits 1 before any walk.

**Two passes on the same bytes.**

| Pass | Profile | Network | What only this pass shows |
|---|---|---|---|
| A, first run | Empty test folder | On | The first-run Welcome is up, as a modal under the main window, and closes (**measured**: a listing of root windows misses it); the signed compat feed read with the shipped key (`source="RemoteConfig"`); the anonymous feeds start. The same requests any user's first start makes, and no account exists to carry a cookie. The walk on this pass skips the two routes that need a lived-in profile. |
| B, lived-in | Seeded: made-up accounts, fake cookies, a saved game, history rows | Cut | The main window with rows; every routed surface; the nine languages. Nothing leaves the machine. |

The cut is a dead local proxy handed to the child process only, and it is proved, not trusted: the
script samples the child's TCP connections through the pass and fails on any remote address that is
not loopback. Item 5 measures whether the proxy cut holds for every client in the app; if one ignores
it, pass B runs only on the isolated lane, where the network can be switched off outright.

**Checks.** Each one names the line or element it reads, and each has a break that was watched
failing (run list item 7).

| # | Check | Reads |
|---|---|---|
| 1 | Manifest is the stamp | identity `626LabsLLC.RoRoRoBlox`, version, architecture, `runFullTrust` and nothing else, the nine languages |
| 2 | It started | a main window within 15 s (**measured**: 2.8 s and 2.4 s) |
| 3 | Test-data mode is on | window title; the Warning naming the folder |
| 4 | The binary's version is the stamp | `ROROROblox starting (v…)`, which carries three parts (**measured**: `v1.44.0`); the exe's file version, four parts; the About page read through UI Automation; and the commit in the product version is the tag's commit (**measured**: 1.44's names an ancestor 26 files behind, because the packages were built before the release commit) |
| 5 | The log is clean | no Error or Critical line; every Warning matches `scripts/smoke/log-allowlist.json` |
| 6 | Every routed surface opens and closes, and a person could have reached it | `capture-ui.ps1 -Verify` over `docs/ui-routes.json`; a deny-list hit aborts. Before each surface, a census of every window at any depth must show the main window alone (**measured**: UI Automation drives through a modal, so 12 surfaces read OK behind the first-run Welcome). After a failed surface, dialogs are unwound from the top, one enabled window at a time |
| 7 | Nine languages | for each culture: switch through the picker, read three controls back and compare to that culture's own resx value at this commit; one culture is also applied through a restart, because a saved language takes a different path than a live switch |
| 8 | It exits cleanly | an outside close (a posted `WM_CLOSE`, what `taskkill` without `/F` sends); the process ends within 10 s (**measured**: 0.5 s, twice); `ROROROblox exiting (code 0).`; `last-exit.json` reads clean; a second start does not report a crash; no RoRoRo or plugin process is left |
| 9 | Nothing real changed | path, length and write time of the real RoRoRo data folder and the two registry values, before and after: zero differences. With no Roblox client up, the same for Roblox's `LocalStorage` and `logs` folders (a running client writes there itself). The Roblox clients before and after: a windowed client that ended, or a windowless one that ended while a game was open, fails the run and goes to the owner. A lone windowless client ended by the start is the app's designed takeover, and is reported, not failed |

The script stops only the process ids it started.

## 3. The walk covers what it says it covers

The route file reaches 5 of 23 windows. "Every page and modal reachable without Roblox" needs a
ledger, kept beside the route file: every window and shell page, each marked **routed**, **reachable,
route to add**, **needs a staged state** (the leftover dialog, the already-running gate, the corrupt
vault dialog), or **needs Roblox** (cookie capture, friend follow, a launch). A fence test fails when
a window exists in the tree and not in the ledger, so a new modal cannot join the app without someone
deciding how the smoke sees it. Routes are added for the reachable ones; a route needs an
`AutomationId`, which is an attribute on existing XAML and nothing else.

## 4. The isolated lane (a machine that never had RoRoRo)

What only it can do: the local lane cannot install a package (the Store build holds the identity)
and cannot start arm64. The gate does not depend on it (ruling 1); a release is fuller with it. The
isolated lane installs the
real packages and runs the same nine checks on a real fresh profile, which also covers what an
unpacked run cannot: package identity, the manifest's protocol and startup-task registrations, the
redirected data folder, and the Velopack installer.

Two candidates, neither measured (`evidence.md`). Items 8 and 9 are one-hour spikes with a written
answer each: can the lane show a WPF window and drive it through UI Automation, unattended, and how
do the packages get in. The lane is built on the answers (item 10), not on a guess made today.

## 5. Showing a release's new surface without a real Roblox event

Three levels, cheapest first, and the report says which one a release reached.

1. **The view code, in the test host.** The opt-in capture tests already render 1.44's rows. The
   smoke runs the capture set the release names and attaches the frames. No app, no package.
2. **The shipped package, on the isolated machine, with a stand-in.** A stand-in process named as a
   Roblox client, titled as RoRoRo titles an account's window, and a fixture log written into that
   machine's own Roblox log folder inside the bind window. The startup scan attaches, the watch
   binds, the row appears, the script reads it through UI Automation. No test code in the product.
   Never on the owner's PC: the log folder there is the real one. Item 11 is the spike.
3. **Fallback, only on the owner's ruling.** A log-folder override the product honours only on a
   test-data run, behind the same decision that gates `RORORO_DATA_DIR`, with a fence test. It puts
   test-reachable code in the shipped binary, which is why it is not the default.

A real human check is still owed on 1.44 (the earlier run's item 11). A rehearsal does not retire it.

## 6. After publish: one command

```
pwsh scripts/verify-published.ps1 -Version <version> [-WaitMinutes 20]
```

Store catalog serves the version for x64 and arm64; GitHub `releases/latest` is the tag; the Setup
link answers (a HEAD request, nothing downloaded); `releases.win.json` names the version; the signed
compat pair and `plugins-catalog.json` are attached; the privacy page answers, and so does any page
the release names with `-Page`. With
`-WaitMinutes` it polls the catalog, which lagged the publish click by 7 to 8 minutes both times
measured. Its catalog check passing is the precondition for setting GitHub Latest.

## 7. The gate in the playbook

- **New phase after the sideload build, before the tag:** smoke each built x64 package locally. A
  failure here costs nothing yet.
- **After the tag's draft exists, before the Store commit:** the isolated lane, when it exists.
- **The rule at the commit:** `scripts/smoke-gate.ps1 -Version <version>` reads the reports and the
  files in `dist/` and passes only when a passing report names the SHA-256 of each Store package
  about to be committed. No report, a failing report, or a report for other bytes: no commit.
- **When the smoke cannot run (exit 2) on an unattended release:** carry the submission through
  `verify --media` (it stays uncommitted and can be thrown away), then send the owner one phone
  notification that names what to close ("RoRoRo is open. Close it and the release smoke runs."),
  wait, and check again on a timer without closing anything. One notification, not one per check.
  If the run ends without the smoke, the release report's first line says the built bits were not
  started. Never downgrade to "skipped".
- **A waiver** is the owner's word, quoted in the submission packet with the date.
- **What is named, every release:** anything the smoke did not start, in the packet and in the
  release report, in plain words.
