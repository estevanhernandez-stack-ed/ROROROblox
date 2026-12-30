# Run Report: 1-45-build

10 merged, 2 held, 0 parked, 0 stopped.

**Update 2026-12-14:** on the owner's word, the request-order fix landed (`8b209f46`), items 13 and 14 merged (`986f7457`), and `cart/1-45-build` is pushed to origin. No PR yet. See D15.

## Ready to push
- **Integration branch:** `cart/1-45-build` at `b45b8ad9` (base `624ef861`, which carries `origin/main` at `a8ccdf28` through `1f4855fe`).
- **Commits (first-parent):**
  - `ef68c11c` merge: item 01 exit0-banners (source item 2)
  - `12441eb9` merge: item 02 install-source (source item 3)
  - `7e2873ac` merge: item 03 consent-before-replace (source item 4)
  - `dbcd8f51` merge: item 04 manifest-reader (source item 5)
  - `3498d338` merge: item 05 check-store-schedule (source item 6)
  - `3a6aa6c3` merge: item 06 header-notice (source item 7)
  - `7e351c9c` merge: item 07 fallback-mode (source item 8; also carries the supervisor stop-order fix `195d2066`, see D9)
  - `960dd4a1` merge: item 08 privacy-docs (source item 9)
  - `cdb861a3` merge: item 09 reviewer-letter (source item 10)
  - `b45b8ad9` merge: item 10 smoke-scripts (source item 11)
- **Checks:** every item ran `dotnet build ROROROblox.slnx -c Release` and then `dotnet test ROROROblox.slnx -c Release --no-build` before its commit. The last full run on the integration line passed: 5,102 unit and 27 harness tests. The close-out gates are **not evaluated**: no vibe-test or vibe-sec audit ran in this tree. `ci.yml` (x64 and arm64, `guards`) runs only after a push.

To push and open the PR:
```bash
git -C "<integration worktree>" push -u origin cart/1-45-build:cart/1-45-build
gh pr create --base main --head cart/1-45-build --title "1.45: plugin update notices" --body-file <file>
```
Pushing waits for your word.

## Waiting on you
- **Item 13 (helper 11): RequestInstall** (`cart/1-45-build--11-request-install`, `d61f2fa1`; 5,128 unit and 29 harness pass)
  - Look at: D13, all 6 points. Point 1 comes first: on the request path, the zip is downloaded and unpacked before the consent sheet shows. A decline deletes it, and nothing can start it. The update path already asks first.
  - Held because: it adds the plugin permission `host.commands.request-install`.
  - Stacked on this hold, also held:
    - **Item 14 (helper 12): RequestInstall words** (`cart/1-45-build--12-request-install-words`, `0ef28c14`; 5,128 unit and 29 harness pass). The approved sentence is placed in the letter, the paste file and PRIVACY.md. **It conflicts with the approved "Unchanged" paragraph:** that paragraph says the app "never contacts an address the user did not paste". Fix it with new words, or by giving requests the update path's order (manifest, sheet, then download). The second fix also closes D13 point 1.

**Owed before the tag or the Store submission (not done by this run):**
1. **Cadence ruling:** "about once a day" leaves out the Plugins-window read (the last read over 10 minutes old, switch on). This affects the letter paragraph, the PRIVACY hosts row and the listing sentence. Dashboard task `task-1797227732596-6jtqay383`.
2. **Query-string ruling:** for an install address with a query string, the installer appends file names after the query. Task `task-1797221932859-uglei209u`.
3. **Translation verifier** on the new keys from items 4, 6, 7, 8 and 13 (`list.md` lists them). Task `task-1797220494275-eh21uzyji`.
4. **The real smoke run, held from item 11:** `pwsh scripts/smoke-release.ps1 -Package dist/<pkg>.msix -Version <x.y.z.0> -Tag HEAD -RequireTagCommit` and `pwsh scripts/smoke/breaks.ps1 -Package dist/<pkg>.msix -Version <x.y.z.0> -Only plugin-check-removed`. Not tested live: the row arrow glyph under UI Automation, and the 25 s wait under the network cut.
5. **Screenshot review** of the header button `ToolbarPluginUpdate` against the mock. No rendered capture was made, because the run did not start the app.
6. **On submission day:** read the live Store policy 10.2.2 again, take a network trace of one check (one GET of `manifest.json` per plugin), and re-measure letter section 3 on the stamped tree.
7. **Source holds that this run did not touch:** item 1 (anonymous GitHub requests), item 5's one real read, and item 12 (live update). Each needs your word.

## Parked
None.

## Stopped
None.

## Decisions to skim
Full ledger: `decisions.md` (D1 to D14). Highest stakes:
- D13: RequestInstall puts code on disk before the click. Every capability arrives unticked. A busy refusal was added. PluginContract 0.15.0 is not published.
- D14: the approved "Unchanged" words conflict with RequestInstall. The words are not changed; you decide.
- D9: the GoodUpdate test passed only by suite order. Fixed in the supervisor (drop the mapping before the kill) and in `DispatcherSource`. Follow-up: other `PluginsViewModel` tests may hide the same order dependence. They were not swept.
- D11: the cadence mismatch is raised and the words are not changed.
- D12 / flakes: 5 unrelated tests failed once each this run (SessionStatsBackfill twice, StartupDialogExternalClose, SquadLaunch_PublicPlace, WhenASessionEnds). Each passed alone and on the next full run. None is in code this run touched.

## Left untouched
None. The builder tree had no uncommitted files at run start. Worktrees stay under `~/.cwt/rororo-plugin-no-1-45-build/` until `cart-run.js cleanup`, which runs after your review.
