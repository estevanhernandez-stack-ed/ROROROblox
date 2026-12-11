# Smoke record: v1.44.0.0, started after it shipped

Machine: Dunder. Date: 2026-12-11. A late record. 1.44.0.0 was read as certified at 06:54 CST and
published by the owner at about 07:09 on a green suite (4,850 unit, 27 harness) with its built binary never started by anyone;
the packet said so under "Still owed". These runs pay that. They were made between 10:45 and 10:59
CST, about three and a half hours after the Store began serving the version, with
`scripts/smoke-release.ps1` at `f90ea6e9` on the two x64 packages that shipped.

**Nothing was found wrong.** Both packages start, show the right version, walk every routed surface
and exit cleanly, on an empty profile with the network on and on a seeded profile with it cut.

## What was started

The same files the packet's section 7 lists, by hash.

| Package | SHA-256 | Verdict | Checks |
|---|---|---|---|
| `RORORO-Store-x64-1.44.0.0.msix` | `9e76119ae59abd4188aea6f6b2c6cd77b7dd66c27dd5d6655cd70c1007fe123b` | pass | 24 passed, 2 not run |
| `RORORO-Sideload-x64-1.44.0.0.msix` | `b270314fae237d6aa629f29546bc6b5f36c12b4b2a7d4586355f9ece74ee57f8` | pass | 24 passed, 2 not run |
| `RORORO-Store-arm64-1.44.0.0.msix` | `18854624a434609d50da5e852bf984c0c88387b3e468cb347ad86e62ef44039d` | **not started** | no lane on this PC runs arm64 |

The Store package is the unsigned file that was uploaded. What a customer installs is the Store's
signed copy, which these runs did not touch. The script unpacks the `.msix`
with `makeappx` and starts the app inside it on a test data folder (`RORORO_DATA_DIR`), so the
package's identity, its protocol handlers and its startup task are not exercised.

## What each run showed

The two reports agree line for line except in timings and counts. Store x64 first, sideload in
brackets where it differs.

| Check | Evidence |
|---|---|
| Manifest | `626LabsLLC.RoRoRoBlox` 1.44.0.0 x64, `runFullTrust` alone, nine languages |
| File version | 1.44.0.0 |
| It started | main window in 2.6 s |
| Test-data mode | title `RoRoRo [test data]`; the log names the test folder |
| Logged version | v1.44.0 |
| Signed compat feed | the startup mutex line reads `source="RemoteConfig"`: the feed's signature verified with the key these bytes ship |
| First-run Welcome | up on a clean profile, closed by its own close |
| Walk, empty profile | 13 of 13 routed surfaces opened and closed with nothing else left open (the export window needs accounts and is walked in the seeded pass) |
| Clean exit | exit code 0 in 0.4 s [0.5 s]; the log says exiting; `last-exit.json` says clean |
| Second start | main window in 2.4 s [1.8 s]; it read the first exit as clean; no Welcome the second time |
| Log, empty profile | 41 entries, no error, no unlisted warning |
| Seeded start | five made-up accounts, one saved game, three history rows; main window in 2.9 s [2.6 s] |
| Seeded rows | all seven seeded names read off the main window |
| About page version | v1.44.0 |
| Walk, seeded profile | 14 of 14 routed surfaces |
| Network cut | 47 [50] requests to 7 hosts, each answered 502 inside the script and never forwarded; 0 connections to an outside address over 221 [194] samples |
| Log, seeded profile | 55 entries, no error, no unlisted warning, with every network read refused |
| The real data folder | 1,679 files, 0 differences before and after |
| Registry values | 14 values, 0 differences |
| Roblox's `LocalStorage` | 14 files, 0 differences |
| Roblox clients | none running before, none started |

## One thing it did find, and it is not a fault in the app

**The commit stamped into the binary is not the tag's.** Both binaries read `5a07e6b6`; `v1.44.0.0`
is `c2b32e8f`. The packages were built from the stamped tree before the release commit existed,
and the SDK writes the commit that is checked out, so the binary names a commit 26 files behind
its own contents. The tree the packages were built from is the tag's tree (the packet's section 8:
`git diff` empty), so the bytes are right and the label is not. The playbook now stamps and commits
first and builds from that commit (Phase 3), and the smoke fails a package whose stamp is not the
release commit (`-RequireTagCommit`). Run that way on the shipped 1.44 package it exits 1 on this
check alone, as it should.

## What was not started

- **The arm64 package.** Certified and published without a start, and still not started.
- **An installed package** of either kind. The sideload package cannot be installed on this PC
  beside the Store build (same identity).
- **The nine languages.** Both runs were in English. Started that afternoon on the Store x64
  bytes; see the section below.
- **What 1.44 adds.** The row that says why an account did not land shows only after Roblox stops
  an account. No launch was made and none will be staged without the owner's word; the packet's
  open item about a first real human check stands.

## The nine languages, started the same afternoon

The smoke gained its language check after the two runs above (run list item 6). At 12:54 CST the
shipped Store x64 package (`9e76119a...`) was run through it: **nine languages through the app's
own picker, 27 of 27 controls in their own words (en, de, es, fr, id, pl, pt-BR, tr, ru), and
after a close and a start the first frame was in Russian, 3 of 3.** Each language is proved on
three controls (the Settings button, the Settings window's title, the Appearance tab) against
that culture's resx.

That run is not filed as a pass and does not replace the 10:45 report. Its two walks failed on
one surface, by name: route 25 (Import accounts) asks for an automation id that was added to the
tree after 1.44, so these bytes do not have it. That is the smoke at a later commit pointed at an
older package, not a fault in 1.44. Its other 23 checks passed.

Not done for the sideload package or arm64.

## Notes

- The first start of this payload, made by hand that morning before the script existed, ended
  the one idle Roblox tray client that was up, which is what a RoRoRo start does by design when
  no game window is open. The script records every Roblox client before and after and fails if a
  windowed one ended. For these two runs none was running, so that rule has only been run
  against made-up process lists.
- The first-run language notice is a WPF `Popup`. The capture harness bound it as the app's window
  until `Get-AppRoot` in `scripts/capture-ui.ps1` learned to skip it (same branch).
- Hosts the app asked for while idle behind the cut: `api.status.io`,
  `clientsettingscdn.roblox.com`, `economy.roblox.com`, `games.roblox.com`, `github.com`,
  `presence.roblox.com`, and the made-up picture host `smoke.invalid`.
- The reports themselves are `dist/smoke/1.44.0.0/RORORO-Store-x64-1.44.0.0.json` and
  `RORORO-Sideload-x64-1.44.0.0.json`, with a `.md` beside each. `dist/` is not in the repo; this
  page is the record. `scripts/smoke-gate.ps1 -Version 1.44.0.0` reads the Store report and passes,
  naming arm64 as not started.
- Measurements behind the script, and every break it was watched failing:
  `docs/cart-runs/2026-12-11-release-smoke-gate/known-answers.md`.
