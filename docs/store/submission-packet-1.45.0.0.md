# Submission packet — v1.45.0.0

> **SHIPPED 2026-12-15: Store published (submission 1152921505702709570) and GitHub Latest at 13:27
> CST. Submitted 2026-12-14, about 12:46 CST. See "Submission" and "Shipped" at the end.** Prepared on `release/1.45.0.0`. Source: `main` at `7e3fbfa6`
> (PR #363, the 1.45 Cart run, and PR #364, the corrected reviewer letter) on top of v1.44.0.0
> (live on both channels since 2026-12-11). One feature: RoRoRo tells you when an installed plugin
> has a newer version and updates it only after the consent sheet. With it: a plugin's install
> request, the damaged-file set-aside (#357) and the plugin closed-at-start fix.
> **First release under the 2026-12-11 smoke rule** (`smoke-gate.ps1 -Release`): see section 6.

## The owner's word, and how it is read

2026-12-14, about 09:29 CST: "Start the RoRoRo 1.45 Store submission. You have my explicit
approval." With it, three rulings already settled the same morning: the Plugins-window read stays
in the code and is disclosed; refusing install addresses with a query string moves to 1.46; PR #360
waits for 1.46.

Read as: the release up to the Store commit. That is the stamp, the pull request and its merge, the
runner lane, the sideload build, the smoke lanes, the gate, the tag (which drafts the GitHub
release), and the API half of the submission (`apply`, packages, `captions`, `verify`). **Not read
as covering:** the commit to certification, the Publish click, GitHub Latest, the hub privacy
issue's merge, or the clan post. Those wait for him. The commit also waits for `smoke-gate.ps1
-Release` to pass on this version.

## Open items for Este

1. **Close the Store RoRoRo (1.43) when asked.** The local smoke exits 2 while any RoRoRo runs. The
   three Roblox clients can stay up.
2. **Taken (the owner's word, 2026-12-14: "yes do it").** The long description's privacy paragraph gains one
   sentence after the Status.io sentence, in all nine sheets: "If you installed a plugin from a link, RoRoRo
   also re-reads that plugin's manifest from the link about once a day to see whether a newer version is out,
   sends nothing about you to do it, and has a switch in Settings to turn it off." Translations are by hand,
   with each sheet's own Settings name and register; verifier result in section 7.
3. **Copy you have not read:** the What's new (nine blocks) and the release notes. The reviewer
   letter is the one you approved in #364.
4. **Network trace: done 2026-12-14, on the owner's word** ("yes run the trace with Ur Score"). See
   "Letter, owed on submission day", item 2.
5. **The header button screenshot review** against the mock: the release smoke's walk captures the
   main window; no one has compared it to the mock yet.

## 1. Version

`1.45.0.0`. A minor on 1.44.0.0: a user-visible feature. Fourth component 0. Stamped by
`finalize-store-build.ps1 -Version 1.45.0.0 -StampOnly`: the csproj `<Version>` and the manifest's
`Version` attribute, one line each.

## 2. Listing

### The three-surface audit

Read against the 1.45 release notes on 2026-12-14:

- **Short description:** unchanged. It sells the launcher.
- **Long description:** **changed**: one sentence added to the privacy paragraph (Open items, 2),
  because its list of outside contacts did not name the plugin update read. The plugin bullet ("Optional
  plugins run as separate processes and hold no permissions until you grant each one by name")
  still holds: an update asks again on the consent sheet.
- **Product features (20/20):** unchanged. "Plugin system with per-capability consent and
  out-of-process isolation" still holds.
- **Hub page (`docs/index.md`):** unchanged.
- **`docs/PRIVACY.md`:** changed in #363 and #364 (two file rows, the `consent.dat` row, the
  plugin-publisher host row, two Plugins bullets, the link-registration sentence).

Outcome: **listing audited, one change.** The submission writes What's new and the long description
(one added sentence) on the listings, nothing else. No image change to any listing (the variant B experiment runs to
2027-02-20).

## 3. What's new in this version

`whats-new-1.45.0.0.md`. English 1,071 characters; translations 1,131 (tr) to 1,293 (fr). Every
block is under the 1,500 cap. The quit and nothing-else paragraphs are 1.44's in all eight
translations, copied by script. The eight `listing-copy-<lang>.md` sheets carry the same blocks
(synced by script 2026-12-14), `scripts/export-listing-translations.py` points at 1.45.0.0, and
`listing-translations-1.45-delta.json` is the What's-new slice for the verifier.

Wording calls: no bullet names a catalog or a place to find plugins. The header button is quoted
with each language's shipped `MainWindow_PluginUpdate_one`. The switch is described, not quoted.

## 4. Notes for certification

`reviewer-letter-1.45.0.0.md` / `.paste.txt`, 5,578 characters against the box's 6,000, as corrected
in #364. Since 1.43 it goes on the product-level Additional Testing Info page, not the submission.
The letter's own "before submitting" list (policy re-read, network trace, section 3 re-measure on the
stamped tree) is tracked in section 7.

## 5. Age rating, privacy, screenshots

Age rating unchanged. Screenshots unchanged (experiment). Privacy policy: `docs/PRIVACY.md` changed
since `v1.44.0.0`, so **the hosted privacy page needs the handoff**: `hub-privacy-1.45.0.0.md` (two
passages, with a deploy check). The live hosted section was read on 2026-12-14 and is current
through 1.44 (hub issue #359 closed).

## 6. Smoke

Release commit `34d904d6` (merge of #365), tagged `v1.45.0.0`. First release run under the 2026-12-11
rule; `smoke-gate.ps1 -Release` passed on its first run.

| Package | SHA-256 | Lane | Verdict | Checks |
|---|---|---|---|---|
| `RORORO-Store-x64-1.45.0.0.msix` | `15d69c056db89366bb18faf751ece272c294b3087a0e572560665e7e86df71d7` | runner, run 49328486294: both passes, installed | pass | 38 passed, 0 not run |
| `RORORO-Store-arm64-1.45.0.0.msix` | `2b9a0d02f2375155a6bfb32ff6c4745c767db368be88b4ed5e92c1b783dde525` | runner, run 49328486294: both passes, installed | pass | 38 passed, 0 not run |
| `RORORO-Sideload-x64-1.45.0.0.msix` | `ac6401abb9bec9b28d92f929825f08c08f9a598bf1ee5a4b8f25493ce0eb0d85` | this PC, unpacked | pass | 26 passed, 1 not run |
| `RORORO-Sideload-x64-1.45.0.0.msix` | `ac6401abb9bec9b28d92f929825f08c08f9a598bf1ee5a4b8f25493ce0eb0d85` | Windows Sandbox, installed | pass | 18 passed, 3 not run |

- **The 1.45 surface on the built binary:** the seeded profile carries one made-up plugin with a
  newer version. On this PC the header button read "Plugin update" and the Plugins row read
  "Update available (0.1.0 → 0.2.0)". Its manifest read went to `smoke.invalid` and was answered
  502 by the network cut; 0 outside connections over 175 samples.
- **Rehearsed (a stand-in, not the event):** 1.44: a human check, then a disconnect after it went
  unanswered.
- **New surface needing a Roblox event in this release:** none. The plugin update surface needs a
  plugin release, not a Roblox event, and the seeded profile reaches it.
- **Not run in the reports:** on this PC, the installed package (the Sandbox lane ran it); in the
  Sandbox, passes A and B and the nine languages (this PC ran them).
- **Velopack Setup (after the draft):** `RORORO-win-Setup.exe`, sha256 `c1744b83a77551c7034d7646d57696de73812ba5b128ca49a9a016e70ab8460e`,
  from the release built from main (`7d81cede`, see "Submission"). The Sandbox lane, run with `-Tag 7d81cede… -RequireTagCommit`,
  passed 12 checks with 5 not run: update from an older version, walk, languages, network, interactive Setup.
  Report: `dist/smoke/1.45.0.0/RORORO-win-Setup.setup.json`.
- **Not started at all:** a real Roblox event, and a real plugin update through a built package.
- **The owner's three Roblox clients** were running through the local smoke: 3 before, all still
  running after. The 1.43 Store RoRoRo was quit before it on the owner's word.
- **Gate:** `GATE: pass.` Both Store packages started and passed 38 checks each; the sideload file
  passed 26 unpacked and 18 installed; the rehearsal passed. Record:
  `dist/smoke/1.45.0.0/smoke-gate.json`.
- **Waiver:** none.

## 7. Verification

### Translation verifier (cloud, raw URLs at `7d933960`, 2026-12-14)

**UI strings:** the 16 new and 3 reworded strings in eight languages, 152 pairs, one language per
call. 119 approve, 33 revise:

- **27 overruled, rule 3** ("UI names stay English"). Each quotes the culture's shipped
  `PluginsPage_Launch` or `PluginsPage_Update` label, which is right for a localized UI.
- **3 taken:** es `Plugin_Cap_RequestInstall` "complementos" to "plugins" (every sibling
  capability string says "plugin"); pl `Plugin_UpToDate` "aktualna" to "aktualny" (the 1.45 banner
  treats the plugin name as masculine); id `Plugin_Cap_RequestInstall` typo "kliknmu" to "klikmu".
  Fixed in `ui-<culture>.json` and regenerated with `gen-culture-resx.py`.
- **3 overruled on the facts:** ru and pl `Plugin_NeedsNewerRororo` (the verifier read `{0}` as the
  plugin name; it is the new version, per the key's comment); pl `Plugin_Cap_RequestInstall`
  "wtyczek" (every Polish capability string uses "wtyczka").

**What's new:** eight blocks, all "revise", every flag rule 3 on a quoted label that equals the
culture's shipped `MainWindow_PluginUpdate_one` or `Tray_Quit` string. All overruled; no change.

**Long description, with the plugin update sentence** (raw URL at `1757c034`): eight languages, one
per call (de needed a retry after a 502). 4 approve (ru, pl, tr, id), 4 revise. No flag quotes the
new sentence in any language.

- **de, es: overruled, rule 3.** Each flag quotes the localized page names or the "Stop" label,
  which match the shipped UI.
- **fr: overruled, existing text.** The flag says the "System tray UX." bullet title is missing.
  That French bullet has shipped since `acc65ed3` (2026-09-05), and it carries the full claim.
- **pt-br: "revise" with no issue listed.** There is nothing to act on.

### Letter, owed on submission day

1. **Policy 10.2.2, read again 2026-12-14** (Store Policies version 7.20, published 2026-09-15,
   effective 2026-10-22). It still bars changing or extending the described functionality through
   dynamic inclusion of code. The letter cites the section and quotes none of its text, so nothing
   it says has changed under it.
2. **Network trace, run 2026-12-14 13:19 to 13:21 CST** (after the commit). It used a dev Release
   build of the 1.45 code on a test data folder (`RORORO_DATA_DIR`) with no accounts, beside the
   owner's 3 Roblox clients; all 3 were still running after. Ur Score was installed from
   `https://github.com/estevanhernandez-stack-ed/Ur-Score/releases/latest/download/`, with both
   capabilities ticked on the consent sheet. Then the Plugins window was closed and reopened 20 s
   later. A sampler listed RoRoRo's TCP connections about once a second, 71 samples in all.
   - **The check ran, and it ran once.** Before the reopen, `plugin-updates.json` did not exist: the
     install wrote no row. The reopen wrote one row, `checkedAtUtc` 19:20:42.31Z, `seenVersion`
     0.7.0, `outcome` current. This matches the letter's window-open read, which fires when no row
     is newer than 10 minutes.
   - **Hosts.** The only new remote address during the check was a second `github.com` front end
     (140.82.112.4). The redirect host, `release-assets.githubusercontent.com`, was already
     connected from the app's own start-up reads. No host appeared that the letter does not name.
     Also seen across the run: `api.status.io` (the status feed; the log has its 200) and one
     Akamai address (23.9.49.75). The Akamai address was open before the check, and its name was
     not established; the Roblox feeds sit behind Akamai.
   - **The address is never logged.** No file in the data folder holds the link as text. That
     covers the log (28 lines), `plugin-updates.json` and `settings.json`. `consent.dat` holds it
     encrypted.
   - **Not shown:** request headers. The trace saw hosts, not bytes. The no-cookie and no-account
     claims rest on `PluginUpdateCheck_PrimaryHandler_HasUseCookiesFalseAndFollowsHttpsOnly` and
     the code. The sampler sees a connection only while it is open, at about 1 sample a second, and
     kept-alive connections carry over between phases.
   - **Correction to the plan given to the owner:** the plan said Ur Score would be installed and
     never launched. In fact, an install starts the plugin at once (`CompleteInstallAsync`, by
     design). Ur Score ran 42 s on the test host with no accounts, and it ended with the app. Its
     own process was not sampled.
   - Record: `dist/smoke/1.45.0.0/trace-1.45.json` (local only). The trace script was a one-off and is
     not in the repo.
3. **Section 3 re-measured on the stamped tree** against `v1.44.0.0`: the manifest differs only by
   the version; both `NativeMethods.txt` unchanged; the `.proto` adds one RPC, `RequestInstall`; in
   the added lines of shipped source, 0 input-synthesis or native calls, 0 web addresses, 0
   registry calls; one process end (the plugin the update stops). The letter stands.

## Submission

1. **Listing PR #366** (merged as `7d81cede`): the privacy sentence, and `plugins-catalog.json` updated to Ur OCR
   0.5.1. The tag push's `release.yml` run (49331605470) failed its catalog drift check, because Ur OCR
   released after the stamp. On the owner's word (path A), `release.yml` ran from main as 1.45.0.0 (run
   49362746073). It drafted the release with all 11 assets. The tag stays on `34d904d6`. The Velopack
   build carries `7d81cede`.
2. **Console:** pinned to ref `7d81cede` (store-listing-console #72, `cec69c6`). `plan` showed 24 fields:
   description and release notes on all 12 listings. `apply` created submission 1152921505702709570,
   and the read-back matched every field. The captions already matched. `media --for-real` replaced
   the 1.44 packages with the two 1.45 runner packages (the hashes in section 6). `verify --media` passed.
   The English product name carried over from the published submission: "RoRoRo — Multi-Instance
   Launcher & Account Manager".
3. **Reviewer letter:** saved on the Additional Testing Info page. After a reload, the field
   is 5,578 characters, and its SHA-256 matches the paste file (`6698737d2b43…`, LF line endings).
4. **Commit:** the owner said "yes commit it to certification". The status is CommitStarted, with
   Manual publish. The console clone was on a stale branch without the smoke-gate refusal (#68), so the
   console did not check the gate. Master's `smoke_gate.check()` was run afterward on the same payload
   and found no problems.
5. **Still owed:** the Publish click after certification; then GitHub Phase 6 (sideload file and
   `dev-cert.cer`, release body, Latest), the hub privacy merge and the clan post. The network trace
   ran after the commit; see "Letter, owed on submission day", item 2.

## Shipped

- **Certified:** not observed. The status read `Certification` at 20:52 CST on 2026-12-14 (about
  8 h after the commit) and was not polled after that. The certification time is not known; it is
  under about 24.4 h, the time to the publish click.
- **Publish:** the owner's own click, about 13:10 CST on 2026-12-15 ("I just clicked publish").
  The first read after it, about 13:13 CST, found the public catalog serving 1.45.0.0.
  `verify-published.ps1 -StoreOnly` passed for x64 and arm64 at about 13:26 CST. The API then
  read the submission as `Published`, and as the app's last published submission.
- **GitHub:** the draft from run 49362746073 (11 assets) got the sideload package and
  `dev-cert.cer`, and its notes from `release-notes-1.45.0.0.md` below the edit-log banner, titled
  "RoRoRo v1.45.0.0 — Live on the Microsoft Store". Published as Latest at 13:27:30 CST on the
  owner's word ("yes publish it and set Latest"). `verify-published.ps1` then passed 7 of 7: the
  Store catalog for x64 and arm64, GitHub Latest, 9 of 9 release files, the update feed naming a
  Full package for 1.45.0, the Setup link (HTTP 200) and the privacy page (HTTP 200).
- **The certificate:** the sideload package is signed by thumbprint `8232F92D…94AB87`. The attached
  `dev-cert.cer` is the one from the v1.44.0.0 release, which has that thumbprint. The repo-root
  `dev-cert.cer` is a different certificate (`4D745C22…5E0C16`) and was not attached.
- **The sideload file** attached is the one the smokes started: SHA-256 `AC6401AB…EB0D85`, named
  in `RORORO-Sideload-x64-1.45.0.0.json` and `.sandbox.json`.
- **The bulletin:** the 2026-12-15 daily edition quoted the 2026-12-14 note that the tag run failed
  and "no GitHub draft exists". That note is older than path A; the draft existed from 18:44 CST
  that day.
- **Hosted privacy page:** hub issue 626Labs-LLC/626Labs-LLC.github.io#375, filed 2026-12-15 with
  no hold, pointing at `hub-privacy-1.45.0.0.md` at `7d933960`. `docs/PRIVACY.md` has not changed
  since. The live page had 0 matches for the deploy-check phrase when the issue was filed.
- **No compat run.** `roblox-compat.json` and `known-issues.json` are the same on `main` as at the
  tag; `plugins-catalog.json` changed only by #366, which the release run carried.
- **Still owed:** the clan post, which is the owner's; the hub merge (#375); the header-button
  screenshot review against the mock (open item 5); the first real plugin update through a built
  package; a first start of the arm64 package on real hardware.
