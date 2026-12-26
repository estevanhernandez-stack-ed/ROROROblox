# Submission packet — v1.46.0.0

> **PREPARED 2026-12-18 on `release/1.46.0.0`; the API half done and COMMITTED 2026-12-19; PUBLISHED on both channels (Store seen 2026-12-24, GitHub Latest 2026-12-24 11:40 CST).** Source: `main` at `829cc058` (PRs
> #379 to #389) on top of v1.45.0.0 (live on both channels since 2026-12-15). Sections 6, 7 and
> "Submission" are filled in as the run goes; a follow-up PR records them, as on 1.45.

## The owner's word, and how it is read

2026-12-18, about 22:55 CST, after the 1.46 work merged: "go through store submission", in answer to
the offer to run the release through the smoke gate and stop before the submission.

Read as the 1.45 packet read its owner's word: the release up to the Store commit. That is the
stamp, this pull request and its merge, the runner lane, the sideload build, the smoke lanes, the
gate, the tag (which drafts the GitHub release), and the API half of the submission (`apply`,
packages, `captions`, `verify`), plus the reviewer letter on the Additional Testing Info page.
**Not read as covering:** the commit to certification, the Publish click, GitHub Latest, the hub
privacy issue's merge. Those wait for him. The commit also waits for `smoke-gate.ps1 -Release`.

Listing ruling the same evening (asked during the Phase 2 audit): "Replace it" (section 2).

## Open items for Este

1. ~~Quit the Store RoRoRo when asked.~~ Done 2026-12-19 morning, and the Roblox clients closed for the
   Sandbox lane (section 6).
2. **Copy you have not read:** the What's new (nine blocks), the release notes and the reviewer letter.
3. ~~The Store commit and the Publish click.~~ Committed 2026-12-19; Published by 2026-12-24 (see "Publish").

## 1. Version

`1.46.0.0`. A minor on 1.45.0.0: user-visible behaviour changes (desktop alerts by default, the
consent order) and a plugin contract addition. Fourth component 0. Stamped by
`finalize-store-build.ps1 -Version 1.46.0.0 -StampOnly`: the csproj `<Version>` and the manifest's
`Version` attribute, one line each.

## 2. Listing

### The three-surface audit

Read against the 1.46 release notes on 2026-12-18:

- **Short description:** unchanged.
- **Long description:** **changed**, one sentence in all nine sheets. The alerts entry ended "A fresh
  install makes no alert calls at all — nothing fires until you set a destination up." #381 makes that
  false. Replaced, on the owner's word, with "On a fresh install, drop and check alerts show as desktop
  notifications, and nothing is sent anywhere until you set up Discord or your phone." The privacy
  paragraph still holds: 1.46 adds no network contact, and the log copies stay on the PC.
- **Product features (20/20):** unchanged. The alerts features name destinations, not defaults.
- **Hub page (`docs/index.md`):** unchanged.
- **`docs/PRIVACY.md`:** one row added in #387 (`client-log-samples\`).

Outcome: **listing audited, one change.** The submission writes What's new and the long description on
the listings, nothing else. No image change (the variant B experiment runs to 2027-02-20).

## 3. What's new in this version

`whats-new-1.46.0.0.md`. English 970 characters; translations 1,080 (id) to 1,247 (de). Every block
is under the 1,500 cap. The quit and nothing-else paragraphs are 1.45's in all eight translations,
copied by script. The eight `listing-copy-<lang>.md` sheets carry the same blocks (synced by script
2026-12-18), and `scripts/export-listing-translations.py` points at 1.46.0.0.

Wording calls: no UI label is quoted. "Human check" is each culture's shipped
`Shell_Health_HumanCheck` word and "Settings" its `MainWindow_Settings`.

## 4. Notes for certification

`reviewer-letter-1.46.0.0.md` / `.paste.txt`, 3,998 characters against the box's 6,000. Leads with
the plugin contract's three calls; states that 1.46 adds no host and no request. Section 3 measured
on the pre-stamp tree against `v1.45.0.0`: every count in the input-synthesis, native, registry,
web-address and process greps is 0; the manifest and both `NativeMethods.txt` are unchanged. No
network trace is owed (no new request).

## 5. Age rating, privacy, screenshots

Age rating unchanged. Screenshots unchanged (experiment). Privacy policy: `docs/PRIVACY.md` changed
since `v1.45.0.0`, so the hosted privacy page needs a handoff (`hub-privacy-1.46.0.0.md`; the live
section, read 2026-12-18, is current through 1.45 and says "No line of Roblox's log is kept").

**Found in this audit and fixed in this PR:** #387 added the `client-log-samples\` row, but two older
sentences in `docs/PRIVACY.md` (the TL;DR bullet and "What it keeps" under "Saying why an account did
not land") still said no line of Roblox's log is kept or copied. Both now name the one exception.
This is the page the Store listing links to.

**Found and left for its own task:** the Diagnostics bundle section says the bundle holds no account
names and no account ids. The logs inside it can hold both. That was already true before 1.46; dashboard
task `o4n3zzjyw` (support bundle: make it fit for what the app says about it) owns it.

## 6. Smoke

**`smoke-gate.ps1 -Version 1.46.0.0 -Release -Rehearsal <the one rehearsal file>`: GATE: pass**
(2026-12-19, about 07:03 CST). Record: `dist/smoke/1.46.0.0/smoke-gate.json`.

| Package | Lane | Result |
|---|---|---|
| `RORORO-Store-x64-1.46.0.0.msix` (sha256 `40d970c2…`) | runner, installed (`smoke-lane.yml` run 50448650165, on `632ea1b9`) | 38 checks passed |
| `RORORO-Store-arm64-1.46.0.0.msix` (sha256 `2db40951…`) | runner, installed, native arm64 | 38 checks passed |
| `RORORO-Sideload-x64-1.46.0.0.msix` (sha256 `e0522e61…`, signer `8232F92D…`) | unpacked on this PC (`smoke-release.ps1 -Tag HEAD -RequireTagCommit`) | 25 passed, 1 not run (installed package, by design); both walks 15/15 and 16/16; nine languages; network cut held, 0 outside connections |
| same | installed in Windows Sandbox (`sandbox-lane.ps1`) | 18 passed, 3 not run (by design); walk 15/15 |
| same | rehearsal in the Sandbox: "a human check, then a disconnect after it went unanswered" | 3 of 3 readings as the rehearsal says |

**The Sandbox lane failed three times first, and the build was not the cause.** On 2026-12-18 between
23:35 and 23:50 the installed walk failed 3 of 3 runs, at different routes each time (10/15, 14/15,
10/15: UI Automation elements not found, or the shell window not stable within 8 s). The app log was
clean every time and the app exited with code 0. A control run of the **1.45** sideload package, which
passed 15/15 in the same lane on 2026-12-14, failed the same way that night (10/15). At the time this PC
ran at least 6 Roblox clients (about 1.4 GB each), CPU 56%, 6.4 of 32 GB free. With the clients closed
the next morning (CPU 8%), the first run passed 15/15. The walk's fixed waits are too short for a
starved Sandbox. Run this lane on an idle PC. Decision `JBjRgqSxdrxORGsriIeJ`. The unpacked smoke on
this PC passed both walks with the same clients running, which is consistent.

The rehearsal raised a desktop notification inside the Sandbox, which the owner saw. That is the 1.46
default (a fresh install shows drop and check alerts on the desktop), rehearsed, not seen live.

**What no lane started:** a Setup-installed (direct download) version updating to this one, and a real
Roblox event. The Setup lane (`setup-lane.ps1`) runs once `release.yml` has made the Setup, before
GitHub Latest.

## 7. Verification

### Translation verifier (cloud, raw URLs at `6086991a`, 2026-12-18, one language per call)

**What's new:** 1 approve (es), 7 revise. Every flag is rule 3 ("UI names stay English") on a quoted
word that is the culture's shipped label: `MainWindow_Settings` (fr Paramètres, ru настройках, pt-BR
Configurações, tr Ayarlar, id Pengaturan) or the quit paragraph carried from 1.45 (`Tray_Quit`: fr
Quitter, de Beenden, ru Выйти, pt-BR Sair, pl Zakończ, es Salir, tr Çıkış, id Keluar). All overruled,
as on 1.41 to 1.45; no change.

**Long description:** 4 approve (ru, pt-br, tr, es; es on a second call, because the first call's
verdict did not come back), 4 revise.

- **de, pl, id: blocker on the new sentence, overruled on the facts.** Each says "check alerts" was
  made "verification" or "bot-check" alerts. In the English, "check" is Roblox's human check, and each
  translation uses its culture's shipped `Shell_Health_HumanCheck` word (Bot-Prüfung, weryfikacja
  człowieka, verifikasi manusia), the same word its What's new block uses.
- **fr, de: rule 3 on older text** (the page names, "Paramètres"), overruled: they match the shipped
  UI and have shipped since before 1.45.
- **de, minor, older text:** "hosts" is flagged as an uninflected English verb; the verifier marked it
  not applicable. No change in this release.

No translation changed after the check.

## Submission

- **Tag:** `v1.46.0.0` on `632ea1b9` (the merge of #390), pushed 2026-12-19 about 07:04 CST.
  `release.yml` run 50490615833 drafts the GitHub release; it is the first tag run signed through
  Azure Artifact Signing (#371).
- **Console:** `apps/rororo-live/config.toml` pinned to `ref = "632ea1b9"`, `version = "1.46.0.0"`,
  packages `RORORO-Store-{x64,arm64}-1.46.0.0.msix` (copied from the release worktree's dist into the
  main clone's dist with the gate record; both hashes checked against `smoke-gate.json`).
- **Submission `1152921505702767578`**, created by `apply` on 2026-12-19. The plan changed 24 fields:
  `description` and `releaseNotes` in all 12 listings. All 24 read back and match.
- **Captions:** already matched; nothing written.
- **Packages:** 1.45 x64 and arm64 out, 1.46 x64 and arm64 in. ZIP 219,558,173 bytes uploaded, manifest
  read back. Screenshots and trailers untouched (listing experiment until 2027-02-20). The engine
  carried the published English product name onto the submission, because the pending read held a
  different one; no name was written.
- **`verify --media`:** VERIFIED. Every listing field, caption and package the payload carries.
- **Reviewer letter:** saved on the Additional Testing Info page in Partner Center, reloaded, and the
  saved text's SHA-256 matches `reviewer-letter-1.46.0.0.paste.txt` (3,998 characters).
- **Committed** 2026-12-19 09:19 CST on the owner's word, "Send it" (from his phone, through another
  session, in answer to "Should I send 1.46 to certification?"). The console's gate check passed on
  both package hashes; status `CommitStarted`, then `PreProcessing` at 09:22 with no errors.
- **Hub privacy page:** merged 2026-12-22 as hub PR #385 (`626Labs-LLC/626Labs-LLC.github.io`), the
  prepared passage applied unchanged. Deploy check 2026-12-24: `client-log-samples` 1 time on
  https://626labs.dev/privacy.html, the old sentence 0 times. Nothing on 1.46 is open.

## Publish

- **Store:** seen `Published` on 2026-12-24 10:28 CST; 1.46 is `lastPublishedApplicationSubmission`,
  nothing pending. The exact time was not recorded, because the watch ended with its session. The
  record does not say whether it went live on its own (the overview page said it would) or on the
  owner's click, though the API's `targetPublishMode` read `Manual`.
- **Setup lane** (owner's "yes please", 2026-12-24 11:26 CST): the draft's `RORORO-win-Setup.exe`,
  111,803,600 bytes, sha256 `d3433582…`, signature **Valid**. 1.46 is the first release whose Setup
  is signed through Azure Artifact Signing. The lane passed: 12 checks passed, 5 not run (update,
  walk, languages, network and the interactive prompt, as on every Setup report).
  Report: `dist/smoke/1.46.0.0/RORORO-win-Setup.setup.json`.
- **GitHub:** body set from the release notes, then `--draft=false --latest`. Step 1 of Phase 6 (attach
  the sideload pair) was missed before the un-draft. `verify-published.ps1` caught it (7 checks,
  1 failed: two files missing). The pair went up minutes later: the sideload whose sha256
  `e0522e61…` the local, Sandbox and rehearsal reports name, and 1.45's `dev-cert.cer`
  (thumbprint `8232F92D…`, the same as the package's signer). Re-run: all 7 checks passed.
