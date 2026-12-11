# Submission packet — v1.43.1.0

> **SHIPPED 2026-12-10 on both channels** (section 8). The banner below is the state on
> 2026-12-09, before the tag, and is kept as written.
>
> **STAMPED AND BUILT 2026-12-09, NOT SHIPPED.** Source: main at `8691536` (the merge of PR #339,
> the sign-in reset), stamped 1.43.1.0 on `chore/release-1.43.1`. Three packages built (section 7).
> No tag and no Store write when this was written. One change on top of v1.43.0.0, which went live
> on both channels on 2026-12-08: RoRoRo recognises the Roblox client's own refused sign-in
> ("Error Code: 403") and can reset it.

## Open items for Este

1. **The release word. GIVEN 2026-12-09, 21:05 CST** ("go ahead with the 1.43.1 release"), after
   the merge word for PR #339 the same evening. Taken to cover the stamp, the builds, this branch's
   merge, the tag and the Store writes that stop short of the commit. **Still asked for by name:**
   posting the reviewer letter on the Additional Testing Info page, and the commit to certification.
2. **Copy he approved and that changed afterwards, never re-read.** The reviewer letter, the
   release notes and `docs/PRIVACY.md` each list the passages in their banners (the gentle reset,
   the second sitting's counts, the notification). He was told twice that the re-read gated the
   release and gave the release word without asking for a change. They go as written unless he
   says otherwise before the letter is posted and the GitHub release is published.
3. **New copy he has not seen: the What's new.** `whats-new-1.43.1.0.md`, nine blocks, three
   bullets. It is public on the Store the moment the submission publishes. It is put in front of
   him with the commit question. A change to any block reopens the verifier for that language.
4. **The reviewer letter was cut to fit the box.** The approved letter had grown to 6,191
   characters; the Additional Testing Info box takes 6,000. Seven sentences or clauses that
   repeated something said elsewhere in the letter came out (section 4 below). Now 5,803.
5. **A live look at the notification** is still owed (built after the day's two refused sign-ins
   were spent), as are a reset on a packaged build and on a second PC. All three are in the release
   notes' known issues or banner.

**Closed out 2026-12-10.** Item 1: the letter and the commit were given at 23:51 CST on 12-09
("yes to both, go ahead"), and the publish click and the GitHub release at 18:38 CST on 12-10
in the same words. Items 2 and 3: he asked for no change, and the copy shipped as written.
Item 4: the cut letter is the one posted. Item 5 stands.

## 1. Version

`1.43.1.0`. A patch on 1.43.0.0: one fix-shaped feature, no manifest change beyond the version.
Fourth component 0. Stamped 2026-12-09 by `finalize-store-build.ps1 -Version 1.43.1.0`: the csproj
`<Version>` and the manifest's `Version` attribute, one line each, nothing else.

## 2. Listing

### The three-surface audit

Read against the 1.43.1 release notes on 2026-12-09:

- **Short description:** unchanged. It sells the launcher; a reset for a rare Roblox-side failure
  is not a reason to install.
- **Long description:** unchanged. The privacy paragraph is about what leaves the machine, and the
  reset sends nothing and contacts no new address. The trademark paragraph says RoRoRo "does not
  inject into, hook into, or alter the Roblox process in any way". That still holds: the reset ends
  Roblox processes (as Stop and Recycle always have) and renames one file in Roblox's data folder
  (RoRoRo has written Roblox's settings files since v1.2). Neither alters a running process.
- **Product features (20/20):** unchanged. No entry is displaced for this.
- **Hub page (`docs/index.md`):** unchanged. Its "What you get" list has no line this makes wrong.
- **`docs/PRIVACY.md`:** changed in PR #339 (the reset's own section). It is the page the Store
  listing points at and went live with that merge.

Outcome: **listing audited, unchanged.** The submission writes What's new and nothing else on the
listings. No image change to any listing (the variant B experiment runs to 2027-02-20).

## 3. What's new in this version

`whats-new-1.43.1.0.md`. English 762 characters; translations 786 (ru) to 972 (fr). Every block is
under the 1,500 cap and every line is 64 characters or fewer. The quit and nothing-else paragraphs
are 1.43's in all eight translations, copied by script. The eight `listing-copy-<lang>.md` sheets
carry the same blocks (synced by script 2026-12-09; the Turkish and Indonesian sheets gained the
"Synced" note the other six already had), `scripts/export-listing-translations.py` points at
1.43.1.0, and `listing-translations-1.43.1-delta.json` is the What's-new slice for the verifier.

Wording calls: the first bullet says what the button does and does not say it clears the error
(one PC so far). "Sometimes" is three sightings on one PC. English quotes Roblox's dialog
("Error Code: 403"); the translations use the words of the app's own line in that language, not a
guess at Roblox's translated dialog.

## 4. Notes for certification

`reviewer-letter-1.43.1.0.md` / `.paste.txt`, 5,803 characters. It leads with what a code review
would find: two calls that end Roblox processes, one file renamed in Roblox's data folder, one
metadata read, one log read, one setting, one notification. Its "how to see it" gives the setting
and says the notice cannot be produced on demand.

**Cut on 2026-12-09 to fit the 6,000-character box** (it was 6,191; 1.43's letter was 4,640). Out,
each because the letter says it elsewhere: in section 1, how the refusal is recognised (now a
clause on section 2's "One log read") and "With a game window open the app still waits for the
click"; in the greeting, "no change to existing English text" (section 3's Text line); in section
2, "not a pile" and the sentence "The app never writes to a process, injects into nothing, and
sends no input" (section 3's input line and closing sentence); in section 3, which of the 21 files
are resource files; in section 4, "In ordinary use nothing on the main window changes from
v1.43.0.0." No claim was added or changed.

## 5. Age rating, privacy, screenshots

Age rating unchanged. Screenshots unchanged (experiment). Privacy policy: `docs/PRIVACY.md` changed
since `v1.43.0.0`, so **the hosted privacy page needs the handoff**: `hub-privacy-1.43.1.0.md`
(two passages, with a deploy check). The live hosted section was read on 2026-12-09 and is current
through 1.42 (hub issues #327 and #329 closed).

## 7. Verification

- **Section 3 of the letter, measured on the stamped tree of `chore/release-1.43.1` against
  `v1.43.0.0`, 2026-12-09:**
  - `git diff --stat v1.43.0.0 -- src/ROROROblox.App/Package.appxmanifest '*.proto'
    '*NativeMethods.txt' '*.csproj' docs/PRIVACY.md docs/index.md`: the manifest and the csproj, one
    line each (the two `Version` values), and `docs/PRIVACY.md` (+19 / -1). No `.proto`,
    `NativeMethods.txt` or `docs/index.md` change. No capability change: each package's manifest
    lists `runFullTrust` and nothing else, as before.
  - Added lines under `src` (the two test projects excluded): 1,814. Matching
    `SendInput|keybd_event|mouse_event|SetWindowsHookEx|SendMessage|PostMessage|WriteProcessMemory|OpenProcess|DllImport|LibraryImport`:
    **0**.
  - Web addresses in those lines: no `http(s)://` at all; the one host name is `auth.roblox.com`,
    once, in a comment.
  - Matching `Registry\.|RegistryKey|CreateSubKey|SetValue\(`: **0**.
  - Matching `Process\.Start|ProcessStartInfo|\.Kill\(|TerminateProcess|File\.Write|FileMode\.(Create|Append|OpenOrCreate)|FileAccess\.(Write|ReadWrite)`:
    **0**. The lines that end a process or move a file are three: `_stopper.StopAll()`,
    `_stopper.StopAccount(accountId)` and `File.Move(path, aside, overwrite: true)`, all in
    `RobloxSignInReset.cs`.
  - Shipped source: 23 files, +1,814 / -10. Two of the 23 are the stamp (csproj, manifest); the
    letter's 21 is the count before the stamp. Three files are new (`RefusedSignIn.cs`,
    `RobloxSignInReset.cs`, `StoredSignInFile.cs`), nine are resource files.
- **Live runs, dev build, owner's PC, real accounts, 2026-12-09**
  (`docs/cart-runs/2026-12-09-roblox-signin-reset/live-run.md`): four refused sign-ins staged by
  putting the refused file back. The close-all button cleared one (14:54), a by-hand rename with a
  game open cleared one (14:46), the gentle button with a game open cleared one (16:09), and the
  automatic reset cleared one with no click (16:35, 14.2 s from launch to game). After the last one
  the account stayed in its game for 4 h 29 min and closed cleanly.
- **Not seen live:** the notification; the second button after a gentle reset that did not clear
  it; the no-loop latch; any reset on a packaged build; a second PC.
- **UI translations:** nineteen strings in eight languages, 152 pairs, through the cloud verifier
  at `d1c60b3`: 151 approve; the one flag overruled (`docs/decisions.md`, 2026-12-09).
- **Listing verifier (What's new, eight languages):** run 2026-12-09 on
  `listing-translations-1.43.1-delta.json` at `221ecdd`, one language per call, no cap violations.
  All eight read "revise", ten issues in all, every one the verifier's rule 3 (UI names stay
  English). Eight are the tray's Quit label in the quit paragraph, which is 1.43's published text:
  each quoted word equals the shipped `Tray_Quit` string in that language (Quitter, Beenden,
  Выйти, Sair, Zakończ, Salir, Çıkış, Keluar), read from the eight culture resx files on this
  branch. Two (Spanish, Turkish) ask for the error to be quoted in English as "Error Code: 403";
  the translations use the app's own words for it on purpose (section 3). All ten are overruled.
  No issue was raised on the wording of the three new bullets in any language. No copy changed
  after the run. The verifier's gate still reads 0 of 8 approved; no approval was recorded in
  the tool.
- **Plugin catalog drift check:** clean on 2026-12-09 (`scripts/check-plugin-catalog-drift.ps1`,
  exit 0): Ur Task 0.13.1, Ur OCR 0.4.0, Ur AFK 0.5.2, ur-mcp 0.5.0, Ur Score 0.7.0. `release.yml`
  runs the same check on the tag.
- **Full suite:** see the commit that adds this file; CI on the PR is the x64 and arm64 record.
- **Packages:** built 2026-12-09 from the stamped tree, in a worktree at `8691536` plus the stamp.
  Each was opened and its `AppxManifest.xml` read: identity `626LabsLLC.RoRoRoBlox`, version
  `1.43.1.0`, publisher `CN=177BCE59-0966-4975-9962-10E36652141F`, display name `RoRoRo`, nine
  `Resource Language` entries (`en-us`, `pt-BR`, `fr`, `de`, `ru`, `pl`, `es`, `tr`, `id`), eight
  satellite folders.
  - `RORORO-Store-x64-1.43.1.0.msix`: x64, 112,790,019 bytes, unsigned (Partner Center signs),
    SHA-256 `F4D47B069F4D3F6E1ED550342C981BA1944B3CF14B6A88F52455B9C018305563`.
  - `RORORO-Store-arm64-1.43.1.0.msix`: arm64, 106,289,972 bytes, unsigned,
    SHA-256 `9D85D93E206A27F01A453D351C0E29E8934CDBFAF8A6AE36B2753238FBDFB03E`.
  - `RORORO-Sideload-x64-1.43.1.0.msix`: x64, 112,812,717 bytes, signed by the dev cert
    (thumbprint `8232F92D70CE24B9EF2CCEB4B458F8C26D94AB87`, the same as `dev-cert.pfx`; subject
    equals the manifest's publisher),
    SHA-256 `48255F68848E3C2461A64E665C980E17D752E9144A649C994185CC7C3ED5AB6F`.
  - Not done: no package was installed or run.

## 8. Shipped

- **Store:** submission `1152921505702661723` (Partner Center's "Submission 46"), created from the
  published `1152921505702631379`, written and committed through the Store API from the listing
  console. `plan` showed twelve changed fields, all `releaseNotes`; nothing else on any listing
  was written. Both packages went up in one ZIP, 219,080,289 bytes, 27 blocks of 8 MiB. Committed
  at 23:54 CST 2026-12-09 on the owner's word ("yes to both, go ahead", 23:51), `CommitStarted`
  for about five minutes, `PreProcessing` at 23:59:58, in certification by about 00:00. Read as
  `Release` with publish mode `Manual` at 11:18 CST on 12-10: certified and held for the click.
  That is under 11.4 h from the commit. It was not polled overnight, so the true time is shorter
  and not known.
- **Images:** none written. The twelve listings' `images` arrays and the seven trailers compared
  equal between the published and the pending submission before the commit (the variant B
  experiment). `verify --media` read 216 ok lines and none failed, before and after the Partner
  Center visit for the letter.
- **The pending product name lagged again.** The new pending submission read the older reserved
  English name, as on 1.43; `media` carried the published one. Once in certification it read the
  name-test value, and the public catalog after publish serves it unchanged.
- **Notes for certification:** posted from Chrome on the owner's word (the same 23:51 message), on
  the product-level Additional Testing Info page, replacing the 1.43 letter. The saved text
  matched `reviewer-letter-1.43.1.0.paste.txt` by SHA-256 after a reload: 5,804 characters, the
  letter's 5,803 and the file's final line break. The listing page was not opened.
- **Publish:** the owner's publish mode is manual, so a certified submission waits for a click.
  He delegated it for the first time ("yes to both, go ahead", 18:38 CST 2026-12-10, to a question
  naming the click and the GitHub release). Clicked from Chrome at about 18:40 CST on the
  Application overview page, signed in as the 626LabsLLC account with no password asked. Partner
  Center then read "has started publishing"; the API read `Certification`, having read `Release`
  before the click. A poll of the public catalog first read 1.43.1.0, x64 and arm64, at 18:48:58
  CST, about eight minutes after the click.
- **Tag:** `v1.43.1.0` on `6fca49f`, the merge of #340 (the stamp and these documents).
  `release.yml` run 48466476491 green; `ci.yml` run 48465719772 green on `main` at the same commit.
- **No check on the Store build before the GitHub release,** unlike 1.42.2 and 1.43. The one thing
  this release adds is the reset, and seeing it needs a refused sign-in, which has to be staged
  and is asked for by name. So the first reset on a Store install is still the proof, as the
  release notes say.
- **GitHub release:** published as Latest 2026-12-11 00:49:18 UTC (2026-12-10 18:49 CST) on the
  same word, titled "RoRoRo v1.43.1.0 — Live on the Microsoft Store", 13 assets, including
  `RORORO-Sideload-x64-1.43.1.0.msix` (112,812,717 bytes, SHA-256
  `48255F68848E3C2461A64E665C980E17D752E9144A649C994185CC7C3ED5AB6F`, signer
  `8232F92D70CE24B9EF2CCEB4B458F8C26D94AB87`) and `dev-cert.cer` (832 bytes, the public half
  exported from `dev-cert.pfx`, same thumbprint). The body is the release notes below their `---`,
  unchanged. `releases/latest/download/RORORO-win-Setup.exe` and `roblox-compat.json` redirected
  to the v1.43.1.0 assets and `releases.win.json` named 1.43.1 right after. It followed the
  catalog by under a minute.
- **No compat run.** `known-issues.json` and `roblox-compat.json` are the same on `main` as at the
  tag, so the pair `release.yml` signed is current.
- **Hosted privacy page:** hub issue #349 was still open at ship and the hosted page did not carry
  the two passages. The Store listing's privacy link is `docs/PRIVACY.md` in this repository,
  which has carried them since PR #339.
- **Still owed live:** the notification; a reset on a Store install and on the direct download; a
  second PC.
