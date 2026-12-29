# Decisions: 1-45-build

## D1
- Decision: Base the run on `spec/plugin-update-notices` with `origin/main` merged in (`1f4855fe`).
- Why: the branch was 32 commits behind main, and #357 rewrote `ConsentStore.cs`, which item 3 extends. The owner confirmed the run on that base.
- Alternative not taken: `--base origin/main` (would drop the four spec commits) or `--base HEAD` (builds on stale code).
- Item: all
- How to reverse: `cart-run.js cleanup`, then init again with another base.

## D2
- Decision: The helper's item numbers 1 to 12 map to source list items 2 to 11, 13 and 14, in that order. `list.md` keeps the source numbers.
- Why: the helper numbers from 1; the source list's numbers are what the spec, the owner and issue #362 cite.
- Alternative not taken: renumbering the source list.
- Item: all
- How to reverse: not needed; a mapping only.

## D3
- Decision: Source item 13 (RequestInstall) runs as `hold`; item 14 depends on it and is held too.
- Why: it adds a plugin capability, a permission surface, which unattended-run.md classes as `hold`. The owner walks it through before it merges.
- Alternative not taken: `go`, as the source list had it.
- Item: 13, 14
- How to reverse: on the owner's word, merge the hold branch into `cart/1-45-build`.

## D4
- Decision: Items 3 and 4 (consent.dat's install address; consent before replace) stay `go`.
- Why: they touch consent, but the owner ruled the consent design on 2026-12-11 (question 3) and approved the Store words on 2026-12-13. Nothing leaves the machine before the owner's review either way.
- Alternative not taken: `hold`, which would stack items 5 to 11 on hold branches.
- Item: 3, 4
- How to reverse: revert their merges on the integration branch.

## D5 (item 4): accepted with two notes for later items
- The update path falls back to the catalog row's address when a plugin has no stored InstallSource (installed before item 3). The first update stores it. Kept: it keeps today's sideload catalog Update button working; the Store build has no catalog, so it changes nothing there.
- Fresh installs now stop the plugin after the unpack, not before. Needed so a failed unpack never stops a working plugin.
- Startup recovery renames `<id>.previous` back when `<id>` is missing (a crash between the two renames), beyond the design's "remove".
- Note, not fixed: `PluginsViewModel.IsNewer` treats any difference as newer when either version string does not parse. Item 5's shared lenient version helper should own this.
- Note, not fixed: the update-failed banner shows the raw exception text, which can carry the address ("GET {uri} returned N"). Logs replace it with `<url>`. Worth the same replacement in the banner; candidate for item 7 or a follow-up.
- Translation verifier owed on 3 new keys (ConsentSheet_NewInThisVersion, Plugin_UpToDate, Plugin_UpdateCancelled) before the tag.

## D6 (item 4 gate): one full-suite failure outside the change, then green
- My first full-suite run on item 4 failed 1 test: `SessionStatsBackfillTests.BackfillSeedsFromExistingRowsAndCountsTheEndlessOnes`. It does not touch plugins. The worker's own gate passed it.
- It passed 3 of 3 runs alone, and the full suite passed on a second run of the unchanged tree (4,993 unit, 27 harness).
- The test reads a fixed fixture into a per-test temp file; the only shared input found is `DayKey.For`'s local time zone, and no test changes that. The first run's error text was cut by my output filter, so the failing assertion is not known. Recorded as a flake under full-suite load, cause not shown. Same family as the session-stats flake seen on item 2's worker run. Revisit if it shows again: capture the full output.

## D7 (item 5): accepted
- Named client `PluginUpdateCheck`, not typed; `ManifestProbe` and `PluginUpdateEvaluator` registered as plain singletons, wired to nothing yet (item 6 wires the schedule and the fence scan).
- `PluginVersion` is the one lenient parse; MarketplacePlan, the evaluator and the update path use it. Unparseable is never newer (the carried fold-in from D5, tested with "banana").
- Query-string addresses: raised a third time; put on the list's "Not this run" for the owner's ruling, not changed.
- The worker's first full run had a third unrelated flake: `StartupDialogExternalCloseTests.Leftover_APostedClose_IsReportedAsFromOutside` (16 s), passed alone 3 of 3 and in its second full run. Error text not captured. Flakes this run so far: SessionStats (item 2 worker, item 4 my run), StartupDialogExternalClose (item 5 worker).

## D8 (item 6): accepted, one fence moved
- `AppDataRootOverrideTests` site count 18 to 19 for `plugin-updates.json`, moved in the same commit with its reason. No other fence moved.
- The switch's English label ends in a period ("Check installed plugins for updates."), forced by `PreferencesCopyTests`; design section 8 shows none. The privacy page (item 9) quotes the label; use the period-less bold form there as approved, the period is UI punctuation.
- Window-open staleness is the newest `checkedAtUtc` of any row, so it survives restarts.
- A failed check keeps `newer` and replaces `needs-newer-rororo`. Carried to item 7 to keep both. Also carried: clear `newer` after an install or update; a description line for the switch.
- Item 8 needs a small public `RunNowAsync` on the scheduler for the "Check for updates" button, and the switch hidden in that mode.

## D9 (item 7 review): a test that passed only by suite order, and the supervisor fix behind it
- Item 7's worker found `PluginUpdateTests.GoodUpdate_PutsNewVersionInPlace_KeepsAddress_AndStartsWithReasonUpdate` (built in item 4) failing alone, passing in the full suite. Reproduced: 3 of 3 alone.
- Cause, two parts. (1) The test never set `PluginsViewModel.DispatcherSource`; in the full suite another test owns a WPF App, so exit updates were queued to a dispatcher that never ran and the banner assertion passed by accident. (2) `PluginProcessSupervisor.Stop` called `Kill` before dropping the pid mapping. The fake starter reports the exit synchronously, inside the lock, so the exit was pinned on the plugin and "stopped, click to restart" painted over "updated".
- Production was not affected: the installer's real stop hook (`StopByInstallDirAsync`) calls `Stop` first, and a real `Process.Exited` arrives later on another thread, after the mapping is gone.
- Fix: `Stop` drops the mapping before `Kill`; `StopAll` snapshots and clears before killing (it would also have thrown on a synchronous exit while enumerating). The test sets `DispatcherSource = () => null`, as the seam's own comment says tests must. Proven: with the old order put back, the test fails with the reported banner; with the fix, all 309 plugin tests pass alone.
- Committed on the item 7 branch as its own commit, after the full suite.
- Other test files that build a `PluginsViewModel` without setting `DispatcherSource` may hide the same kind of order dependence. Not swept in this run; noted for the report.
- D9 follow-up: the first full run after the fix failed GoodUpdate with the same banner. Cause: my own revert experiment. `Copy-Item` kept the backup's older write time, so after the restore the incremental build judged ROROROblox.App.dll (built from the swapped copy at 23:05:01) newer than the source (23:04:12) and did not rebuild; the suite ran the old order. Touched the source and reran. Lesson for any revert-to-prove step: restore by writing the content, or touch the file, then rebuild.
- D9 second follow-up: my commit of the fix on item 7's branch failed (a PowerShell here-string piped to `git commit -F -` was read as a path), and the same command block went on to `finish --item 6 --result merged`. The helper merged item 7 at 2948c274 WITHOUT the fix and removed worktree 06, losing the staged edits. Item 7's own work is intact on cart/1-45-build (3a6aa6c3). The fix was reapplied by hand in worktree 07 (item 8's branch, cut from 3a6aa6c3), full suite run there, and committed as its own commit before item 8's work. It reaches the integration branch with item 8. Lesson: never chain `finish` after a commit in one command block; check the commit landed first. Commit messages go in a file.

## D10 (item 8): accepted
- `PluginUpdateScheduler.RunNowAsync` runs one pass regardless of mode, the 23 h skip, the 10 min rule and the setting; the button is the only caller and shows only under OnRequest. The shipped constant stays Scheduled.
- The Settings switch hides by a named panel collapsed in code-behind under OnRequest. Not seen on a rendered page (no test builds SettingsPage): the claim rests on a truth-table test and XAML/code-behind checks. Owed to the owner's visual review if OnRequest is ever switched on.
- No result line after a manual check ("checked, nothing new"); rows update in place. A deliberate cut to avoid more strings; revisit if OnRequest ships.
- Translation verifier list updated with item 7 and item 8 keys.

## D11 (item 10): accepted, one ruling raised
- Letter written with the approved plugin paragraph first and verbatim; item 14 placeholders in both files; a "Before submitting" checklist for the owner (live policy read, network trace, re-measure on the stamped tree, re-count after item 14). 4,916 of 6,000 characters before item 14.
- #360 is not in the tree, so the letter does not describe it.
- Ruling raised, words not changed: the approved "about once a day" omits the window-open read (over 10 minutes stale, switch on). Same gap in PRIVACY.md's hosts row and the listing sentence. On the list for the owner.

## D12 (item 11): accepted, real run held
- SmokeSeed seeds `smoke.fake-plugin` 0.1.0 (manifest only; entrypoint named but never written; autostart off; no capabilities), a consent record with a fake `https://example.invalid/smoke-plugin/` address (the seeder writes the DPAPI envelope itself because SmokeSeed references Core only; a test reads it back through the real ConsentStore and PluginRegistry), and a `newer` row (0.2.0, checked one minute before the seed).
- New smoke check "Plugin update notice" (button by AutomationId, then the row label on the Plugins page); new break `plugin-check-removed`. `smoke-release.ps1 -SelfTest` and `breaks.ps1 -List` were run after reading that they start nothing; both scripts parse.
- HELD for the owner: the real smoke run and the break run on a built package. Untested live: the row label's arrow glyph under UI Automation, and the 25 s wait under the network cut.
- Fourth unrelated flake this run: `MainViewModelTests.SquadLaunch_PublicPlace_SendsTheRestOfTheSquadToTheServerTheFirstAccountGot` [10 s] failed once in the worker's first full run, passed 3 of 3 alone and in its second full run. Error text not captured. Flakes so far: SessionStatsBackfill (twice), StartupDialogExternalClose, SquadLaunch_PublicPlace. All pass alone; none in code this run touched.

## D13 (item 13, HELD for the owner): RequestInstall built; review these first
1. **Code on disk before the click.** On the request path, as on the pasted-link path, the zip is downloaded, verified and unpacked into `plugins\<id>` BEFORE the consent sheet shows; a decline deletes the folder (tested: nothing left). Design section 13 step 3 says this order. But the approved letter and privacy sentence say "nothing installs without the user's click", and here another plugin's request puts code on disk before it. Nothing can start it (no consent record, no grant), and the update path (item 4) already asks first. The alternative: read the manifest, show the sheet, then download and unpack (the update path's order), for requests only or for every install. Owner's call.
2. **Every capability arrives unticked** on this path, host.* included (the pasted-link sheet pre-ticks host.*). Tested on the row model and the real window.
3. **Busy refusal (added, not in the design):** a request while the Plugins window is mid-action answers `failed`, "RoRoRo is busy with another plugin action".
4. **A plugin that disconnects mid-sheet** leaves its request open until the person answers the sheet; the call is not tied to the gRPC cancellation token. The sheet is on screen, so the person clears it.
5. PluginContract 0.14.0 to 0.15.0, not published. Wire `contract_version` stays "1.0".
6. New keys `Plugin_Cap_RequestInstall`, `Plugin_Consent_RequestedBy` join the translation-verifier list.
- Flake seen by the worker, fifth this run: `MainViewModelTests.WhenASessionEnds_ThePanelRefreshesAfterTheRowIsStamped_AndFactsAreEnqueued` (TimeoutException at MainViewModelTests.cs:2164), passed 3 of 3 alone and in the next full run.

## D14 (item 14, HELD, stacked on item 13): approved words placed; a conflict found
- The design section 13 sentence went in word for word: under "Now" in the reviewer letter and its paste file, and as an "Install requests" bullet under Plugins in PRIVACY.md. Placeholders removed. The paste file is 5,098 of 6,000 characters. The body under the letter's `---` matches the paste file, whitespace aside (checked by script).
- **Conflict, raised in the letter header, words not changed:** the approved "Unchanged" paragraph says the app never contacts an address the user did not paste. RequestInstall fetches an address another plugin handed it, and (D13 point 1) unpacks it before the consent sheet. PRIVACY.md line 128 ("never fetches a plugin you did not install") has the same gap. Two fixes: change the words, or move requests to the update path's order (manifest, sheet, then download). The second fixes D13 point 1 as well. Owner's call before submission.
- Full suite on 0ef28c14: 5,128 unit + 29 harness pass, 0 fail.

## D15 (2026-12-14, the owner's word: "go with the request order fix, then push it")
- RequestInstall now uses the update path's order: manifest, id and host checks, consent sheet, then download and unpack (`8b209f46`). A decline makes one request and leaves nothing on disk. A new test pins it: the sheet sees 1 request and an empty plugins folder. Design section 13 is banner-corrected.
- The owner's ruling cleared the holds on items 13 and 14. Both merged into `cart/1-45-build` at `986f7457`; the merged tree is byte-identical to `8b209f46`. Pushed to origin.
- Full suite: 4 runs. Runs 1-3 each failed one unrelated test, a different one each time (ThreadCloseWatcher APostedSysCommandClose, LibraryPulseRender x2, SessionStatsStore DaysBeyondTheLimit with UnauthorizedAccess on a temp-file move). Each passed 3 of 3 alone. The box had 3 Roblox clients running. Run 4 passed: 5,129 unit + 29 harness.
- **Still open for the owner:** a request still makes one GET of `manifest.json` at an address a plugin handed over, before the click. The approved "Unchanged" sentence ("never contacts an address the user did not paste") is not quite true for that GET. The words are unchanged, and the letter header says so.
