# Submission packet — v1.47.0.0

> **SHIPPED 2026-12-27: Store live (published on certification) and GitHub Latest.** Submission
> 1152921505702855978. See "Shipped" at the end. Source:
> `main` at `239fb41b` (PRs #393 to #401) on top of v1.46.0.0 (live on both channels since
> 2026-12-24). The "Submission" section is filled in as the run goes.

## The owner's word, and how it is read

Each step of this release was asked for by name on 2026-12-27:

- "write the 1.47 what's new", then "yes push it, open the PR and run the verifier" (#399).
- "yes write the release notes and reviewer letter", then "push it, open the PR and merge once green" (#400).
- "yes stamp it and tag v1.47.0.0" (#401, tag on `239fb41b`).
- "yes start the smoke lane", "yes run the fetch", "run the sideload build".
- "yes quit the dev RoRoRo and run the smoke"; after the games were closed, "run the smoke again" and
  "yes run the smoke a 4th time".
- "yes run the sandbox lane with that wording" (the gate's no-rehearsal reason, section 6).
- "yes write the packet and prep the Store submission".

Read as covering the API half of the submission (`apply`, packages, `verify`), not the reviewer
letter on the Additional Testing Information page (a Partner Center visit, asked for separately),
the commit to certification, the Publish click, the Setup lane or GitHub Latest. Those wait for him.
The tag went on before the smoke lanes, at his word; the playbook puts it after (Phase 5).

## Open items for Este

1. ~~The reviewer letter on the Additional Testing Information page.~~ Saved 2026-12-27 (Submission).
2. **Copy you have not read:** the release notes and the reviewer letter. (The What's new was shown in
   chat before #399.) Both are now public: the notes as the GitHub release body, the letter with Microsoft.
3. ~~The Store commit and the Publish click.~~ Committed on "yes commit it to certification"; no click was
   needed, because the submission published on certification (Shipped).

## 1. Version

`1.47.0.0`. A minor on 1.46.0.0: a new warning window and changed launch behaviour. Fourth component
0. Stamped by `finalize-store-build.ps1 -Version 1.47.0.0 -StampOnly`: the csproj `<Version>` and the
manifest's `Version` attribute, one line each (#401). The plugin catalog drift check passed before the
stamp (6 of 6).

## 2. Listing

### The three-surface audit

Read against the 1.47 release notes on 2026-12-27:

- **Short description:** unchanged. "One-click multi-instance launcher" still holds.
- **Long description:** unchanged. No sentence describes what a launch does when only one window can
  open, and streamer mode is not claimed.
- **Product features (20/20):** unchanged. The tray and Recycle features stay true; Recycle now asks
  first only in the one-window state.
- **Hub page (`docs/index.md`):** unchanged since `v1.46.0.0`.
- **`docs/PRIVACY.md`:** unchanged since `v1.46.0.0`. 1.47 adds no file, request or third party, so
  the hosted privacy page needs no handoff.

Outcome: **listing audited, unchanged.** The submission writes What's new on the 12 listings and
nothing else. No image change (the variant B experiment runs to 2027-02-20).

## 3. What's new in this version

`whats-new-1.47.0.0.md`. English 1,078 characters; translations 1,215 (pl) to 1,312 (de). Every
block is under the 1,500 cap. Six bullets: the one-window warning, the batch asked once, automatic
launches held, Recycle asking, and the two streamer fixes (#359, #358). The quit and nothing-else
paragraphs are 1.46's in all eight translations, copied by script. The eight sheets carry the same
blocks (#399), and `scripts/export-listing-translations.py` points at 1.47.0.0.

Wording calls: no UI label is quoted. "Multi-Instance" keeps its name in every language (the owner's
ruling); "Recycle" ships untranslated in every culture. "Multi-instance lock", "auto-rejoin" and
"streamer mode" follow each culture's shipped resx string.

## 4. Notes for certification

`reviewer-letter-1.47.0.0.md` / `.paste.txt`, 3,769 characters against the box's 6,000. Leads with
the one-window warning, and says that closing Roblox from it reuses the existing banner recovery
(`TryRecoverMultiInstanceAsync`), so no process call is added. Plugins: one new refusal reason,
`multi-instance-off`, on the unchanged contract. Section 3 measured on `0c8a1ffa` and again on the
stamped tree `239fb41b` against `v1.46.0.0`: the manifest (version line only), the `.proto` and
both `NativeMethods.txt` are unchanged; the input-synthesis, native, registry and process greps
count 0; the only web addresses are the two XAML namespaces; 17 new strings and 3 reworded. No
network trace is owed (no new request).

## 5. Age rating, privacy, screenshots

Age rating unchanged. Screenshots unchanged (experiment). Privacy policy unchanged (section 2).

## 6. Smoke

**`smoke-gate.ps1 -Version 1.47.0.0 -Release -NoRehearsal "<reason>"`: GATE: pass** (2026-12-27,
about 13:08 CST). Record: `dist/smoke/1.47.0.0/smoke-gate.json`.

| Package | Lane | Result |
|---|---|---|
| `RORORO-Store-x64-1.47.0.0.msix` (sha256 `f17d5f9c…`) | runner, installed (`smoke-lane.yml` run 52150108005, on `239fb41b`) | 38 checks passed |
| `RORORO-Store-arm64-1.47.0.0.msix` (sha256 `4cb52ef6…`) | runner, installed, native arm64 | 38 checks passed |
| `RORORO-Sideload-x64-1.47.0.0.msix` (sha256 `f58133b4…`, signer `8232F92D…`) | unpacked on this PC (`smoke-release.ps1 -Tag HEAD -RequireTagCommit`), run 4 | 27 passed, 1 not run (installed package, by design); walks 15/15 and 16/16; nine languages; network cut held |
| same | installed in Windows Sandbox (`sandbox-lane.ps1`) | 18 passed, 3 not run (by design); walk 15/15 |
| same | rehearsal in the Sandbox: the 1.44 human check, as a regression read | 3 of 3 readings as the rehearsal says |

**The stated reason for no rehearsal** (the owner's approved wording): "1.47's new surface, the
one-window warning, needs a real Roblox client holding the lock, which the sandbox cannot host. It was
seen live on 2026-12-26 on a dev build of b14d3bbe; Close Roblox for me and a batch cut to one passed."

**The local smoke failed three times first, and the build was not shown to be the cause.**

| Run | Time (CST) | Roblox clients before | Result |
|---|---|---|---|
| 1 | 12:51 | 7, 6 with a window | fail: walk 13/15 (Plugins, Known Roblox issues left open); seeded walk 15/16 (About never settled) |
| 2 | 12:55 | 7, 6 with a window | fail: seeded walk 15/16 (Tools > About not invokable) |
| 3 | 13:01 | 6, none with a window (RoRoRo's start ended all 6) | fail: walk 14/15 (Import accounts button not invokable) |
| 4 | 13:04 | 0 | pass, 27 of 27 |

Every page that failed passed in another local run and on both runners. The failure moved between
pages, which fits the walk's fixed waits under load, the same finding as 1.46's Sandbox lane
(decision `JBjRgqSxdrxORGsriIeJ`). Never before had the local smoke run beside more than 3 game windows.
Decision `kz8uxopV5nJPScPEjJvt`. Runs 1 to 3's reports are not in the repo; their failing rows are
quoted above. Run the local smoke with no game window open.

**What no lane started:** the one-window warning (it needs a real Roblox client holding the lock), a
Setup-installed version updating to this one, and a real Roblox event. The Setup lane runs on the
drafted Setup before GitHub Latest.

## 7. Verification

### Translation verifier (cloud, raw URL at `ee94dd51`, 2026-12-27, both shapes)

**What's new:** 8 revise, all on one point. Rule 3 ("UI names stay English") on the tray's Quit word
in the quit paragraph carried from 1.46, which is each culture's shipped `Tray_Quit` (de Beenden, fr
Quitter, ru Выйти, pt-BR Sair, pl Zakończ, es Salir, tr Çıkış, id Keluar). Overruled, as on 1.41 to
1.46. No issue on the headline or the six new bullets. Posted on #399.

### UI strings (cloud, the 1.47 delta, 2026-12-26)

The 3 reworded lock notices (#398): 24 of 24 approve. 9 flags on other keys overruled, with the
reasons on #398.

## Submission

- **Tag:** `v1.47.0.0` on `239fb41b` (the merge of #401), pushed 2026-12-27 about 12:05 CST.
  `release.yml` run 52149956274 passed and drafted the GitHub release (11 assets).
- **Console:** `apps/rororo-live/config.toml` on branch `chore/rororo-live-1.47`, pinned to
  `ref = "239fb41b"`, `version = "1.47.0.0"`, packages `RORORO-Store-{x64,arm64}-1.47.0.0.msix`
  (copied from the release worktree's dist into the main clone's dist with the gate record; all three
  hashes checked against the gate's). Payload `ready=true`, `apiReady=true`.
- **Plan:** 12 fields change, all `releaseNotes`, against the published submission
  1152921505702767578. The counts match section 3.
- **Submission `1152921505702855978`**, created by `ship.py apps/rororo-live --yes` on 2026-12-27
  about 13:15 CST (the first run stopped at its own prompt with no terminal, and sent nothing).
  All 12 `releaseNotes` fields read back and match.
- **Captions:** already matched; nothing written.
- **Packages:** 1.46 x64 and arm64 `PendingDelete`, 1.47 x64 and arm64 `PendingUpload`. ZIP of 2
  files, 219,619,666 bytes, Put Block List accepted (marker `out/rororo-live-media-1152921505702855978.json`
  in the console). Screenshots and trailers untouched (listing experiment until 2027-02-20).
- **`verify --media`:** VERIFIED, 216 `ok` lines, status `PendingCommit`. Output saved to the console's
  `out/rororo-live-verify-1152921505702855978.txt`.
- **Reviewer letter:** saved from Chrome on the Additional Testing Info page 2026-12-27 about 13:25
  CST, on the owner's word ("yes paste the reviewer letter through Chrome"). The box held 1.46's
  letter (3,998 characters). After "Save description" and a reload, the box's SHA-256 (line endings
  normalized) matches `reviewer-letter-1.47.0.0.paste.txt`: 3,769 characters. The account picker took
  the 626LabsLLC account on the first click.
- **`verify --media` after the visit:** VERIFIED again, 216 `ok` lines, `PendingCommit`. Output in the
  console's `out/rororo-live-verify-1152921505702855978-after-notes.txt`.
- **Committed** 2026-12-27 at 13:21 CST on the owner's word ("yes commit it to certification"):
  `python engine/ship.py apps/rororo-live --commit-only 1152921505702855978 --notes-done --yes`. The verify ran
  again and passed. The smoke gate read `smoke-gate.json` (release=True, pass=True, 19:10:59Z) and matched both
  Store packages by hash (x64 `f17d5f9c10c5…`, arm64 `4cb52ef65f6a…`). Status CommitStarted, then
  PreProcessing, then Release. Release log line: `{"at": "2026-12-27T19:21:12+00:00", "version": "1.47.0.0",
  "smokeGate": "pass", "problems": [], "waiver": null}`.

## Shipped

- **Publish mode: Immediate, not Manual.** Read after the commit: status `Release`, `targetPublishMode`
  Immediate, no errors, one `SalesUnsupportedWarning`, both 1.47.0.0 packages `Uploaded`. The session had told the
  owner the release would wait for his Publish click; it did not. He said "let it go live as it is"; no discard.
  From now on the mode is read before the commit ask.
- **Store live:** `verify-published.ps1 -StoreOnly` read 1.47.0.0 on the public catalog, x64 and arm64, at the
  first read, about 14:17 CST.
- **Setup lane** ("yes run the setup lane"): the draft's own `RORORO-win-Setup.exe`, 111,822,840 bytes, sha256
  `ef4e97c6c896780e…`, signature Valid (CN=626Labs LLC through Artifact Signing, Microsoft timestamp). In Windows
  Sandbox: 12 pass, 5 not run (update from an older version, the walk, the languages, the network reads, the
  interactive Setup). Report: `dist/smoke/1.47.0.0/RORORO-win-Setup.setup.json`.
- **GitHub** ("yes check the Store and run Phase 6"): the sideload msix and 1.46's `dev-cert.cer` attached
  before un-draft (thumbprint `8232F92D70CE24B9EF2CCEB4B458F8C26D94AB87`, matched against the package's signer);
  body from the `# RoRoRo v1.47.0.0` heading; `--draft=false --latest` about 14:20 CST. `verify-published.ps1`:
  7 of 7 (catalog x64 and arm64, Latest is v1.47.0.0, 9 of 9 release files, the feed expects 1.47.0 Full, the
  Setup link and the privacy page HTTP 200).
- **Records:** this packet, `CLAUDE.md`, `docs/feature-ledger.md` (with the 1.46 line that was missed at its ship)
  and `docs/decisions.md`. Console: `chore/rororo-live-1.47`.
- **Still not run live:** Multi-Instance off with two launches, then Turn it on.
