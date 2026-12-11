# Run List: release-smoke-gate

Branch `spec/release-smoke-gate`, attended. Design: `design.md`. Evidence: `evidence.md`. The owner's rulings: `brief.md`.

**Item 12 is built. The rest waits: items that start the app are held for the owner's word, named on each.** No worker commits, launches RoRoRo, launches Windows Sandbox, or pushes. Every item that starts the app runs the preflight first and stops, without closing anything, if the owner's RoRoRo is up. Roblox clients do not stop a run (ruling 3 in `brief.md`); they are recorded before and after.

Stop classes: **go** needs nothing more than the word to start the list. **hold** needs one named thing first, written on the item. **stop** needs a ruling from the owner.

## Part one: the local gate (items 1 to 7)

- [x] **1. Known answers, before any script is trusted**
  Spec ref: `design.md` > 2; `evidence.md` > "Lines and files a check can anchor to"
  What to build: nothing in the product. By hand and with throwaway commands, unpack the shipped 1.44.0.0 Store x64 package into a temp folder and start it once on an empty test folder. Write `known-answers.md` in this folder: whether an unpacked MSIX payload honours `RORORO_DATA_DIR` (title and Warning); the exact starting, exiting and test-data lines as they appear in the log; every Warning the run logs, each with a one-line reason or "cause not known"; seconds from start to main window; what an outside close does and how long the exit takes; whether `last-exit.json` reads clean; which windows a clean profile raises at start; the before and after of the real data folder, the two registry values and Roblox's folders.
  Acceptance: Done when `known-answers.md` holds each of those as a measured line with the command that produced it, and names anything that did not match `evidence.md`.
  Verify: the real-folder diff reads zero differences. A second start reports the first as clean.
  Stop class: **hold**. It starts the app on this PC, so it needs his RoRoRo closed and his word for this first start. It also records which Roblox clients were up and what the start did to each: that is the known answer ruling 3 rests on.
  Done 2026-12-11, on the owner's word ("take it"): `known-answers.md`. The shipped 1.44.0.0 Store x64 package starts from an unpacked folder in test-data mode (2.8 s), reads the signed feeds with its shipped key, logs one warning (the test-data one), exits clean in 0.5 s on an outside close, and left the real data folder, the registry values and Roblox's `LocalStorage` at zero differences. Eleven things did not match what was read from source; the four that change the build are: the log's version is three-part; the product version names a commit behind the tag; the first-run Welcome is a modal that a root-window listing misses and that UI Automation drives straight through; and two routes fail on an empty profile and leave dialogs behind. The start ended the one idle Roblox tray client, as told to the owner beforehand. **Not measured: a start beside a game window.** That needs a day he has one up and says so.

- [x] **2. A seeder for a lived-in test folder**
  Spec ref: `design.md` > 2, pass B. Depends on 1 (which files a profile holds).
  What to build: `tools/SmokeSeed`, a console project beside `tools/CompatSigner`, referencing Core. `SmokeSeed <empty folder>` writes through the app's own stores: five made-up accounts (obviously fake cookies, made-up user ids, one main, one with a note and a caption colour), a saved game, a few session-history rows, and the `.welcome-shown` and `.language-notice-shown` marker files a profile holds once the Welcome has been seen (measured in item 1: a marker file, not a setting). It refuses a folder that is not empty and refuses the real data folder by path.
  Acceptance: Done when tests show the seeded `accounts.dat` loads through `AccountStore` with five rows; a non-empty folder and the real folder are each refused with a message naming why; no seeded string matches the secret patterns the commit guard scans for.
  Verify: the full suite. Point it at a non-empty folder and see the refusal test fail when the check is removed.
  Stop class: go
  Done 2026-12-11: `tools/SmokeSeed` (Core only) and `SmokeSeedTests` (11 tests). It writes `accounts.dat`, `favorites.json`, `session-history.json` and the two marker files through the app's own stores; the user and place ids sit above 9,000,000,000,000 and every picture address is on `smoke.invalid`, a host that can never resolve. It refuses no folder, a relative path, a folder that does not exist (it does not create one), a folder that is not empty, and the real data folder, anything inside it and anything that holds it; a refusal writes nothing. Nine changes to its rules were each caught by a named test. Run for real: an empty temp folder seeded (exit 0), the same folder again refused (exit 1), the real data folder refused with `RORORO_DATA_DIR` pointing elsewhere (exit 1), and the real folder read 1,679 files and 0 differences before and after. **A seeded profile must not be started with the network on**: the app would send the made-up cookies to Roblox. Pass B starts it only behind item 5's cut.

- [ ] **3. `scripts/smoke-release.ps1`: preflight, unpack, start, version, log, exit, report**
  Spec ref: `design.md` > 1 and 2, checks 1 to 5, 8 and 9. Depends on 1 and 2.
  What to build: the command and its three exit codes. Preflight (read-only; exit 2 on a running RoRoRo, a missing tool, an unreadable package). Roblox clients are recorded, pid and window, before the start and after the exit; a startup dialog is answered with "Continue" only. `makeappx unpack` to a new temp folder. Manifest facts against `-Version`. Start the child with `RORORO_DATA_DIR` set on the child only; prove test-data mode or stop. Read the log through a shared handle (a listing reads an open log as 0 bytes) for the starting line, which carries the version in three parts, and for errors and warnings against `scripts/smoke/log-allowlist.json` (seeded from item 1 with its one entry, the test-data warning, dated with its reason). The script starts the child itself so it holds the handle and can read the exit code. The product version's commit is compared to the tag's. Outside close, exit time, `last-exit.json`, a second start and close. Snapshot and compare the real folders and registry values. Write `dist/smoke/<version>/report.json` and `report.md` with the package SHA-256. It stops only process ids it started, and removes its temp folders.
  Acceptance: Done when a run on the 1.44.0.0 Store x64 package exits 0 with every check carrying its evidence line; a run with a RoRoRo process up exits 2 and has started nothing; a run beside a Roblox client reports that client alive afterwards; the report names the hash that `Get-FileHash` gives for the file.
  Verify: item 7's breaks. A `-SelfTest` switch covers the pure parts (manifest reader, log scanner, allow-list matcher, snapshot diff) with made-up inputs, the pattern `capture-ui.ps1` already uses.
  Stop class: go to build; **hold** for each real run (his RoRoRo closed).
  Built 2026-12-11, both passes; the box stays open for one clause. Three of the four acceptance clauses are measured: the shipped 1.44.0.0 Store x64 package exits 0 in under three minutes with 24 checks passed and 2 listed as not run (nine languages, an installed package), report in `dist/smoke/1.44.0.0/` named for the package file and carrying the SHA-256 `9e76119a…`; beside a running RoRoRo (a test instance started for the purpose) it exits 2, starts nothing, closes nothing, and still writes a report; breaks are in `known-answers.md`. **Not measured: a run beside a Roblox client.** None was up, and none is launched without the owner's word; the rule is covered by the self-test with made-up process lists only. The walk on an empty profile is 13 of the 14 routable surfaces; the export route is skipped by name there because its "Nothing to export" message cannot be closed by id (item 4). Along the way `capture-ui.ps1` got a fix: its scope was the first top-level element the process owns, which on a first-ever start is the language notice toast.

- [ ] **4. The walk, and a ledger so it covers what it claims**
  Spec ref: `design.md` > 3; `evidence.md` (5 of 23 windows routed)
  What to build: `docs/ui-coverage.json`: every window and shell page in the tree, each marked routed, route to add, needs a staged state, or needs Roblox, with a one-line reason. A fence test that fails when a window in the tree is missing from the ledger or a "routed" row has no route. New routes for the reachable ones (expected: Import accounts, Rename, the caption colour picker, the Known issues page, Join by link if an id can be given to its trigger), each needing only an `AutomationId` on existing XAML. `smoke-release.ps1` runs `capture-ui.ps1 -Verify` in pass B and records each surface. From item 1: the harness gains a window census at any depth (a surface counts only when nothing else is open, because UI Automation drives through a modal), an unwind that closes stacked dialogs from the top, and a profile tag on routes so the welcome and export routes are skipped by name on an empty profile; the "Nothing to export" message gets an `AutomationId`.
  Acceptance: Done when the fence passes with all 23 windows and 7 pages in the ledger; the smoke report lists every routed surface as opened and closed; the count of routed windows is recorded with its direction (5 before).
  Verify: the full suite (`AccessibleNamingFenceTests` and the window fences still hold). Rename one `AutomationId` in a scratch copy and see the walk fail on that surface by name.
  Stop class: go

- [x] **5. The seeded pass sends nothing**
  Spec ref: `design.md` > 2, pass B; `brief.md` ruling 2
  What to build: first the measurement: start pass B with a dead local proxy on the child and sample the child's TCP connections for the whole pass. Write the result into `known-answers.md`: which clients honoured the proxy, and whether any connection left loopback. Then the check: the smoke fails pass B on any non-loopback remote address.
  Acceptance: Done when the measured run shows zero non-loopback connections over a full pass B, or the item records which client ignored the proxy and pass B is moved to the isolated lane only.
  Verify: run pass B once with the proxy unset in a scratch copy of the script and see the check fail. That one run sends the made-up cookies to Roblox a handful of times, so it is done once, on the owner's word, or skipped and the check is proved with a loopback-only fake instead.
  Stop class: hold (his RoRoRo closed). The owner ruled yes on the cut.
  Done 2026-12-11, measured in an order that could not leak. First an empty profile, which holds no cookie: with no proxy the sampler saw four outside addresses (so it can see one); with the proxy it saw none and the catcher heard five requests. Only then the seeded profile behind the same proxy: zero outside connections over a full pass, and the catcher heard every request (GitHub, presence, games, economy, the client-settings CDN, status.io, and the picture loads to `smoke.invalid`). A request answered 502 at the tunnel never carries its headers, so no made-up cookie left the PC. The proxy is not a dead port but a catcher inside the script, so the check has two halves: nothing outside, and the catcher heard the app. The Verify run with the proxy unset was **not** done (it would send the made-up cookies to Roblox); in its place a run with the child's proxy pointed at a dead port failed the check by name ("the catcher heard nothing"), and four changes to the verdict's rules each failed the self-test. Detail and the limit of the sampler (about two samples a second) in `known-answers.md`.

- [ ] **6. Nine languages, each proved by its own words**
  Spec ref: `design.md` > 2, check 7. Depends on 3 and 4.
  What to build: in pass B, for each of en, de, es, fr, id, pl, pt-BR, ru, tr: switch through the picker by native name, read back three controls with stable ids (the Settings button, one page title, one tab), and compare each to that culture's value in its resx at this commit. One culture is also seeded into `settings.json` and applied by a restart. The switch code is lifted from `sweep-languages.ps1` into a shared function so both scripts use one copy.
  Acceptance: Done when the report shows 9 cultures and 27 matches, and the restart culture matched on its first frame.
  Verify: in a scratch copy, change one expected value and see that culture fail by name; remove a culture's satellite folder from a scratch copy of the unpacked payload and see that culture fail (it would fall back to English).
  Stop class: go to build; hold for the run.

- [ ] **7. Every check watched failing**
  Spec ref: `design.md` > 2, "each has a break that was watched failing"; the standing rule on fixtures shaped to pass
  What to build: `scripts/smoke/breaks.ps1`, which makes a scratch copy of an unpacked payload per break and runs the smoke against it: a manifest with another version; a missing required DLL (no window); a data folder made unwritable (an error in the log); an injected unlisted Warning (through a seeded settings value that is known to warn, found in item 1); a renamed route id; a missing culture folder; a child force-ended by the script mid-run (not a clean exit); a file written into a decoy "real" folder (the invariance check, pointed at a decoy so the real folder is never the target).
  Acceptance: Done when each break exits 1 with the right check named in the report, and the unbroken payload still exits 0. The table of breaks and results goes in `known-answers.md`.
  Verify: the table.
  Stop class: go to build; hold for the runs.
  Partly done 2026-12-11, by hand, with no `breaks.ps1` yet: two of the eight breaks (another version; a missing required DLL), three more on the seeded pass (a row that is not there, another About version, a proxy the catcher never hears) and sixteen changes to the script's own logic, each caught. Table in `known-answers.md`. Still to watch failing in a real run: an error or an unlisted warning in the log, an unclean exit, a write into a decoy real folder, a renamed route, a missing culture folder.

## Part two: the isolated lane (items 8 to 11)

- [ ] **8. Spike: can a GitHub runner show the window and drive it?**
  Spec ref: `design.md` > 4; `brief.md` rulings 1, 4 and 6
  What to build: a throwaway workflow on a branch, manual trigger only: on `windows-latest` and `windows-11-arm`, build the app, start it on a test folder, run `capture-ui.ps1 -Verify`, upload the log and report. One hour, then a written answer in `known-answers.md`: does a window appear, does UI Automation resolve it, does PowerShell 7 exist, how long it takes, and what it would take to get the Store packages there (a temporary draft-release asset, or a rebuild).
  Acceptance: Done when the answer is written with the run links, yes or no per runner.
  Verify: the runs.
  Stop class: **hold**. It pushes a branch and runs Actions minutes; pushing is the owner's word.

- [ ] **9. Spike: can Windows Sandbox run the kit unattended?**
  Spec ref: `design.md` > 4; Roadmap Now 4
  What to build: a `.wsb` with a read-only mapped folder (one package, the kit, a portable PowerShell 7) and a writable results folder, networking off, a logon command that installs the sideload package with the dev certificate trusted inside the sandbox only, starts the app, runs the walk and writes the report. One hour, then a written answer: did it run without a click, did the window render, did the walk resolve, can an unpacked Store payload be registered there. Also look for the RBX15 kit the roadmap cites, which was not found in the local clone.
  Acceptance: Done when the answer is written with the report it produced, or with the point where it stopped.
  Verify: the report file in the results folder.
  Stop class: **hold**. It opens a Sandbox window on the owner's desktop and needs his word. Getting a portable PowerShell is a download and needs his word too.

- [ ] **10. Build the isolated lane on the spike that held**
  Spec ref: `design.md` > 4. Depends on 3, 4, 6 and on 8 or 9.
  What to build: the lane the spikes support: install the real package on a clean machine, run the nine checks on a real fresh profile, and add the three that only an installed package has: the package is registered with the expected identity and version, the two protocol registrations and the startup task exist, and the data landed where a Store install keeps it. The Velopack Setup gets the same run from the draft release. The report uses the same shape and names the lane.
  Acceptance: Done when a passing report exists for the sideload x64 package and the Velopack Setup from a clean machine, and, if the runner held, for arm64.
  Verify: one break from item 7 carried into the lane and watched failing there.
  Stop class: **hold** on 8 and 9; question 6 is decided there.

- [ ] **11. Spike, then build: a release's new surface, shown by a stand-in**
  Spec ref: `design.md` > 5; `evidence.md` > "The did-not-land row"
  What to build: on the isolated machine only: a stand-in executable named as a Roblox client that opens a window titled as RoRoRo titles an account's window and does nothing else, and a fixture writer that creates a client log in that machine's Roblox log folder inside the bind window, cut from the fixtures under `src/ROROROblox.Tests/Fixtures/ClientLogs/`. Start them, start the installed app, wait for the row, read the row's sentence and badge through UI Automation. First rehearsal: 1.44's human-check row and its disconnected-after-a-check row. Each later release adds a rehearsal file for its own surface, or its packet says why it has none.
  Acceptance: Done when the two rows are read back from the installed 1.44 package with the sentences the spec gives, or the spike records exactly where the shipped code refused the stand-in.
  Verify: change the fixture to a log with no check and see the row not appear.
  Stop class: **hold** on 10. If the stand-in cannot reach the row: **stop**. The owner's ruling on a product override is no until he has seen the spike. Never run on the owner's PC.

## Part three: after publish, and the rule (items 12 to 15)

- [x] **12. `scripts/verify-published.ps1`**
  Spec ref: `design.md` > 6
  What to build: the command. Catalog for x64 and arm64, `releases/latest`, a HEAD on the Setup link, `releases.win.json`, the three attached feed files, the two pages. `-WaitMinutes` polls the catalog. Exit 0 or 1, one line per check. Nothing is downloaded beyond the small JSON bodies.
  Acceptance: Done when it exits 0 for 1.44.0.0 today and 1 for a version that does not exist, naming each failed check. A `-SelfTest` switch runs the parsers on saved response shapes with made-up values.
  Verify: both runs.
  Stop class: go. Read-only against public pages.
  Built 2026-12-11: `scripts/verify-published.ps1`, with `-StoreOnly` for the read before GitHub Latest, `-WaitMinutes` to poll the catalog, and `-Page` for a release's own pages. Runs: 1.44.0.0 passed 8 of 8 and exited 0; 1.44.1.0 (does not exist) failed 5 of 7 and exited 1, each named; 1.43.1.0 with `-StoreOnly` failed, as it should now that the catalog serves 1.44. `-SelfTest` passes, and two breaks were made in scratch copies and caught: a version pattern that also matched a longer version, and a feed check that accepted a Delta alone. One change from the design: the site has no support index page (it answers 404), so the script checks the privacy page and takes any other page by `-Page`. Not yet in the playbook: that is item 14.

- [ ] **13. The gate at the commit**
  Spec ref: `design.md` > 7
  What to build: `scripts/smoke-gate.ps1 -Version <version>`: finds the Store packages in `dist/`, hashes them, and passes only when a passing report under `dist/smoke/<version>/` names each hash; prints what was not started. Then, separately and only on the owner's word: one refusal in the store-listing-console so `commit` will not run without the gate's pass or an explicit waiver flag that prints the waiver into the release log.
  Acceptance: Done when the gate passes on a matching report, fails on a report for other bytes, fails on a failing report, and fails on none. The console change is a second step with its own PR in that repo.
  Verify: the four cases, under `-SelfTest` with made-up reports.
  Stop class: go for the script; **hold** for the console change (another repo, the owner's word).
  Script built 2026-12-11: `scripts/smoke-gate.ps1`. It matches a report to a package by SHA-256, never by file name, and takes any passing, complete report for those bytes as evidence, quoting the newest. Beyond the four cases it also fails on no package at all, a report for another version, a could-not-run report, a report that left out the seeded pass (`-EmptyProfileOnly`), and a release where nothing at all was started. arm64 with no report is let through and printed as NOT STARTED (ruling 4; `-AllowNotStarted` is the list, and it empties the day an arm lane exists). The two rows every report lists as not run (nine languages, an installed package) are allowed by name and printed. Eleven changes to its logic were each caught by `-SelfTest`; two survived first and changed the script: which report speaks when several match, and report times sorted as text (month first, so wrong only across a new year; times are now compared as times). Real runs: the 1.44 packages with their reports exit 0 (x64 PASS, arm64 NOT STARTED); an empty report folder exits 1; a version with no packages exits 1. The box stays open for the console refusal, which waits for the owner's word.

- [x] **14. The playbook phase, and the records that go with it**
  Spec ref: `design.md` > 7
  What to build: `docs/store/release-playbook.md`: a new phase after the sideload build ("Start what you built"), the isolated lane after the draft exists, the gate before the commit, the could-not-run procedure (one phone notification naming what to close, then wait and recheck), the waiver, and `verify-published.ps1` as the precondition for GitHub Latest. The build moves after the release commit, so the commit stamped into the binary is the tag's (item 1 found 1.44's stamp 26 files behind its contents). The submission packet template gains a Smoke section (reports, hashes, what was not started, any waiver in the owner's words). `CLAUDE.md` gains the hard rule in three lines. `docs/roadmap.md` Now 4 gets a dated banner: the smoke gate was pulled ahead on 2026-12-11, and the line about the dev connector's UI tools is corrected (they drive Ur Task's windows; RoRoRo's driver is `capture-ui.ps1`). `docs/decisions.md` gets the entry.
  Acceptance: Done when the playbook can be followed start to end with the smoke in it, and nothing in it claims a lane that does not exist yet.
  Verify: the full suite (docs are read by tests).
  Stop class: go, after 3 and 12 exist. The isolated-lane paragraph is written when 10 lands, not before.
  Done 2026-12-11. The playbook keeps its phase numbers (other files cite them) and gains a banner with the run order, Phase 3 as stamp, commit, build, a new Phase 4b, the tag alone in Phase 5, `verify-published.ps1` before Phase 6's publish step, and the gate at the head of Phase 7. There is no packet template file (each packet is modelled on the last), so the Smoke section's skeleton lives in Phase 4b. Two script changes the order needed: `finalize-store-build.ps1 -StampOnly` (patch, no build; a second run at the same version changes nothing, checked), and `smoke-release.ps1 -RequireTagCommit` now fails on a ref that names nothing or a binary with no stamp, where it used to note them (six changes to that rule each caught by the self-test; three real runs on the shipped 1.44 package: `-Tag HEAD` exit 1 on the stamp alone, `-Tag 5a07e6b6` exit 0, a ref that does not exist exit 1). The playbook passes `-Tag HEAD` because the smoke runs before the tag exists. Also written: the hard rule in `CLAUDE.md`, the dated banner on roadmap Now 4, the entry in `docs/decisions.md`. Nothing in the playbook describes the isolated lane; it says in three places what no lane starts.

- [x] **15. Pay the 1.44 debt with it, then use it on the next release**
  Spec ref: `brief.md` > Done when; the 1.44 packet's "still owed" (a first start of the packaged build)
  What to build: nothing new. Run the local smoke on the shipped 1.44.0.0 Store x64 and sideload packages and file the reports in the 1.44 packet as a late record: started after publish, on these hashes. When 10 exists, the same for the installed packages. The next release is the first one gated.
  Acceptance: Done when the 1.44 packet's "still owed" line about a first start is replaced by the report, or by what the smoke found.
  Verify: the report.
  Stop class: hold (his RoRoRo closed). **If the smoke finds a fault in 1.44, that is a stop: it goes to the owner before anything else on this list.**
  Done 2026-12-11, 10:45 to 10:59 CST, with no RoRoRo and no Roblox client up: Store x64 and sideload x64 each pass, 24 checks, 2 not run. No fault in the app. One finding about the build (the commit stamp, fixed in item 14's order). Record: `docs/store/smoke-2026-12-11-release-1.44.0.0.md`; the 1.44 packet's "Still owed" line now names what is left (arm64, an installed package) and points at it. Still to come under this item: the installed packages when item 10 exists, and the next release, which is the first one gated.

## Order and size

1, then 2 and 12 side by side, then 3, 4, 6, 7, 13, 14, 15. That is the local gate, and it is enough to gate the next release's x64 packages. 5 follows 3. 8 and 9 are an hour each and can run any time after 3. 10 and 11 follow the spikes.

Rough size: part one is three to four working sessions, most of it item 3 and item 7. Part three is one. Part two cannot be sized before the spikes.
