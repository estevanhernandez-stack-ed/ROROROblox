# Release playbook — RORORO

> **Recurring per-release runbook.** First-submission bringup (Partner Center reservation, IARC questionnaire, listing copy, screenshots, privacy policy hosting) lives in [`submission-checklist.md`](submission-checklist.md) — that's a one-time setup. This doc is the loop we run every time we ship a new version: v1.3.1.0 → v1.3.2.0 → v1.3.2.1 → v1.3.3.0 → next.

> **Two distribution channels per release.** Microsoft Store (`dist/RORORO-Store-<arch>-<version>.msix`, x64 AND arm64, unsigned — Partner Center signs after upload) and GitHub Release (Velopack `Setup.exe` — self-updating from wired versions, see the Phase 6 note — + `RORORO-Sideload-<arch>-<version>.msix` + `dev-cert.cer` for cert-import users). Both ship from the same tag.

> **Two shared docs own the Store half, and they are cross-app.** Phase 7's submission is run from [`store-listing-console/docs/release-loop.md`](../../../store-listing-console/docs/release-loop.md) — one owner per section, the agent runs every command including the commit, and its evidence table is the only place a Store API behaviour counts as known. Anything about `Package.appxmanifest` — which restricted capabilities we may declare, how a justification is worded, and where a packaged build's data actually lands on a customer's machine versus this one — is in [`msix-capabilities.md`](../../../store-listing-console/docs/msix-capabilities.md). Read the storage section before touching any privacy copy about uninstall; the claim in [`PRIVACY.md`](../PRIVACY.md) currently rests on a measurement this machine cannot make.

> **Since v1.43 (2026-12-08) the whole Store submission goes through the API, and Phase 7 below is partly history.** Listing text, a new language's screenshots and both packages are written by the listing console (`apply`, then `media --for-real`, which uploads one ZIP; then `captions`, `verify --media`, and `commit` on the owner's word). Nobody opens the Packages page or the listing page. **Notes for certification moved off the submission** to the product-level page Additional Testing Info (`/dashboard/products/9NMJCS390KWB/suppinfo/additionaltestinginfo`): paste `reviewer-letter-<version>.paste.txt` there, save, reload and compare. A new listing language needs a description and at least one screenshot, gets `create = true` on its console row for that one release, and publishes under the package's display name unless a product name is reserved for it. Until 2027-02-20 the console's `[media] listings` keeps screenshot writes off the ten older listings (the variant B experiment). Record: `submission-packet-1.43.0.0.md` section 8 and `docs/decisions.md`, 2026-12-08.

> **A certified submission waits for a click (written down 2026-12-10, on 1.43.1).** RoRoRo's publish mode is manual. Through the API a certified submission reads `Release` with `targetPublishMode` `Manual`: that is certified and held, not rolling out, and the public catalog keeps serving the old version until **Publish now** is clicked on the Application overview page. The click is the owner's unless he delegates it by name. After it the API reads `Certification` again for a while; the public catalog is the proof (1.43.1 took about eight minutes). **The compat run after a release is only for a changed feed:** when `known-issues.json` and `roblox-compat.json` are the same on `main` as at the tag, the pair `release.yml` signed is current and nothing needs re-signing.

> **Nothing goes to the Store that was not started (the owner's rule, 2026-12-11).** 1.44.0.0 was certified and published on a green suite with its built binary never started by anyone. Four things changed that day. The version is stamped and committed **before** the packages are built, so the commit written into the binary is the release commit (Phase 3). The built x64 packages are started by `scripts/smoke-release.ps1` (Phase 4b). `scripts/smoke-gate.ps1` stands before the Store commit (Phase 7). `scripts/verify-published.ps1` stands before GitHub Latest (Phase 6). **The order a release runs in is 1, 2, 3, 4, 4b, 5, 7, then, once the Store serves the version, the last step of 6, and 8.** On this PC nothing starts the arm64 package or an installed package; two isolated lanes built the same day can (Phase 4b, "The isolated lanes"), they are not yet part of the rule, and every release's packet says in plain words what was started and where. First record: [`smoke-2026-12-11-release-1.44.0.0.md`](smoke-2026-12-11-release-1.44.0.0.md), made after 1.44 shipped.

---

## Preconditions

- **Working tree clean on `main`.** `git status` empty, all PRs merged, CI green on the latest commit.
- **Dev RoRoRo is closed.** A running RoRoRo holds locks on `Core.dll`; `dotnet publish` will fail with "file is being used by another process." Quit it from the tray before building.
- **For Phase 4b: no RoRoRo of any kind is running, and `pwsh` (PowerShell 7) and the Windows SDK's `makeappx.exe` are installed.** The smoke exits 2 (could not run) instead of starting beside a running RoRoRo, the Store build included, and it never closes one. Check with `Get-Process ROROROblox.App`.
- **`ROROROBLOX_DEV_CERT_PASSWORD` env var is set in your user scope.** This is the dev-cert.pfx password — generated by `scripts/generate-dev-cert.ps1` and stored as a user-scope env var so the build script can read it without prompting. Verify with `[Environment]::GetEnvironmentVariable('ROROROBLOX_DEV_CERT_PASSWORD','User')`.
- **`dev-cert.pfx` and `dev-cert.cer` exist at repo root.** If missing, regenerate:
  ```powershell
  powershell -ExecutionPolicy Bypass -File scripts/generate-dev-cert.ps1 -Password '<pwd>'
  ```
  The new cert will trigger SmartScreen for users who imported the old one — call that out in release notes.
- **Plugin catalog matches live releases.** The tag now fails in `release.yml` on catalog drift; check by hand first with `pwsh -File scripts/check-plugin-catalog-drift.ps1` (exit 0 = clean) and fix `latestVersion` in `docs/store/plugins-catalog.json` if it reports DRIFT.
- **`gh` CLI is authenticated.** It lives at `C:\Program Files\GitHub CLI\gh.exe` (not on PATH from inside Claude Code — invoke via full path). Verify: `& "C:\Program Files\GitHub CLI\gh.exe" auth status`.

---

## Phase 1 — Pick the version

**Format:** `MAJOR.MINOR.BUILD.0` — four components, **the 4th MUST be 0** for Microsoft Store. Non-zero revisions get rejected at upload validation:

> "Apps are not allowed to have a Version with a revision number other than zero specified in the app manifest."

This bit us on v1.3.2.1 → had to bump to v1.3.3.0 mid-flight. `scripts/finalize-store-build.ps1` now hard-fails if you pass a non-`.0` version (the version check near the top of the script), but the rule is on you to remember when picking.

**Bump rules:**

| Change type | Bump | Example |
|---|---|---|
| Feature, breaking-ish, user-visible | MINOR (3rd→0, 4th=0) | 1.3.3.0 → 1.4.0.0 |
| Bug fix, small UX, JSON-compat schema bump | BUILD (3rd, 4th=0) | 1.3.3.0 → 1.3.4.0 |
| **Resubmission after Store rejection** | BUILD (3rd, 4th=0) | 1.3.2.0 → 1.3.3.0 (NOT 1.3.2.1) |

**Where the version lives** — three files must agree. `finalize-store-build.ps1` patches the first two for you; the third is hand-written.

1. `src/ROROROblox.App/ROROROblox.App.csproj` — `<Version>` element (assembly version → About box)
2. `src/ROROROblox.App/Package.appxmanifest` — `<Identity Version>` attribute
3. `docs/store/release-notes-X.Y.Z.0.md` — clan-facing notes (you write this)

---

## Phase 2 — Write the release notes

Create `docs/store/release-notes-X.Y.Z.0.md`. Tone: clan-facing, builder-to-builder, not Microsoft-reviewer formal. The Pet Sim 99 audience reads these in Discord — second person, sentence case, no jargon, no apologies.

**Required sections** (model after `release-notes-1.23.0.0.md`):

- **Download** — link to `rororo-win-Setup.exe` on the latest release
- **Short list, for the GitHub release and the Discord post** — a **fenced block** of
  `•` bullets, one per user-visible change, ending on the "nothing else moved" line.
  Fenced because the whole point is that it travels into Discord unchanged; markdown
  dashes render as someone else's list. v1.24 through v1.27 all shipped it this way and
  v1.28 was drafted with dashes before this line existed.
- **What changed** — one or two H3 sections per user-visible fix/feature, written as the *outcome* the user feels, not the diff
- **Compatibility** — new permissions / migrations / deps. "None" is a valid section if it's clean.
- **Known issues going into the next update** — anything that didn't make this release. Be honest; the clan reads these. **Verify each known-issue still applies before carrying it forward** from the previous release — `git log <prev-tag>..HEAD --grep='<topic>'` + a 60-second smoke. Carry-forward without verification is how we shipped a stale FPS-cap-bleed paragraph in v1.3.3.0 → v1.3.4.0 (the gate fix had already landed in `02aa4c4` pre-1.3.3.0). If a section is dropped, log it in an **Edit log** block in the file preamble (above the `---` markers, so it stays in-repo and out of the GH body).
- **Other channels** — Microsoft Store link + sideload MSIX call-out. Mention dev-cert rotation if it happened this release.
- **Issues, ideas** — repo issue link + privacy policy link.

The block between `---` markers in the file gets pasted directly into the GitHub Release body in Phase 6.

**Write the reviewer letter in this phase too.** `docs/store/reviewer-letter-X.Y.Z.0.md` plus its
`.paste.txt`, modelled on the previous release's. It is a per-release artifact going back to v1.7 and
this phase list never named it, which is exactly how the v1.32.1.0 cut reached the Partner Center
screen without one — the owner asked for it mid-submission. Every claim in it gets verified against
`git diff <prev-tag>..HEAD`, not carried forward: the manifest line, the `.proto` diff, the
input-synthesis grep and the new-URL grep. Partner Center only — `submit_write.py` never sends
`notesForCertification`.

**Then audit the listing surfaces against what shipped** (standing rule per Este, 2026-09-05): with the fresh release notes beside you, re-read `listing-copy.md`'s **short description**, **long description**, and **product features** blocks — and the **hub page** (`docs/index.md`, the GitHub Pages front door), whose "What you get" list drifts the same way. A shipped feature that earns a listing claim gets a feature entry (cap 20, ≤200 chars each); a change that makes an existing public claim incomplete gets the description edited — the motivating case is v1.25, where the long description's privacy paragraph said nothing leaves your machine except Roblox calls and your webhook until phone alerts made that incomplete. Record the outcome either way in the submission packet's listing section: what changed, or "listing audited, unchanged."

**Then hand the hosted privacy page its text** (#300, added 2026-11-27). RoRoRo has two privacy policies. `docs/PRIVACY.md` renders at `https://estevanhernandez-stack-ed.github.io/ROROROblox/privacy/`, which is **the URL the Store listing points at** (`listing-copy.md`), and it updates itself when `main` does. The RoRoRo section of the 626 Labs-wide page, `https://626labs.dev/privacy.html#privacy-rororo` (hub repo `626Labs-LLC/626Labs-LLC.github.io`, `privacy.html`, under `<h3 id="privacy-rororo">`), does not, and by 1.40 it was four releases behind.

1. **Decide whether the release needs one.** It does if `git diff <prev-tag>..HEAD -- docs/PRIVACY.md` is not empty, or if the release notes name a new file, network call or third party. Otherwise record "hosted privacy page: unchanged" in the submission packet and stop.
2. **Write `docs/store/hub-privacy-<version>.md`:** the exact HTML to insert or replace, in the hosted page's wording, paragraph by paragraph (What is collected, Where data lives, What touches the network, Third parties, Removal), with `docs/PRIVACY.md` named as the source. Read the live section first so the handoff starts from what is actually published.
3. **Include a deploy check** the hub can run after merge: `curl -s <page> | grep -o '<phrase only the new text has>' | wc -l` and the count to expect. Not `grep -c`, which counts lines, and the paragraph is one line.
4. **File it as a hub issue** titled `privacy: RoRoRo <version>, <what changed>`, linking the handoff file.
5. **Order.** The Store reviewer reads the repo page, which goes live with the merge, so the hub handoff does not gate Phase 7. File it in the same session anyway; catching up four releases at once is the failure this step exists for. First run: `hub-privacy-1.41.0.0.md`.

---

## Phase 3 — Build the Store MSIX

> **Changed 2026-12-11: stamp, commit, then build.** Through 1.44 this phase built from an
> uncommitted stamped tree and Phase 5 committed afterwards. The SDK writes the checked-out commit
> into the binary's product version, so 1.44.0.0's binary names `5a07e6b6`, a commit 26 files
> behind its own contents, where the tag is `c2b32e8f`. The bytes were right and the label was
> not. Now the commit comes first, and Phase 4b fails a package whose stamp is not that commit.

**3a. Stamp.** Run the command below with `-StampOnly` added. It patches the manifest and the csproj `<Version>` and builds nothing.

**3b. Commit the stamp and land it on `main`.**

```powershell
git add src/ROROROblox.App/ROROROblox.App.csproj `
        src/ROROROblox.App/Package.appxmanifest `
        docs/store/release-notes-X.Y.Z.0.md
git commit -m "chore(release): bump version to X.Y.Z.0"
```

Straight to `main` or through a pull request, whichever the release uses. Either way read `main`'s own CI run to the end before going on (`ci.yml`, which has the `guards` job that `release.yml` does not run). The commit `main` ends on is **the release commit**: the packages are built from it and Phase 5 tags it. With a pull request that is the merge commit, not the branch's.

**3c. Build from the release commit.** Check out `main` at that commit with a clean tree (`git status` empty), then run the command below as written, and again with `-Architecture arm64`. Run from there it finds nothing left to stamp, and `git status` is still empty afterwards. If it is not, stop: what is being built is not the commit.

`finalize-store-build.ps1` patches the manifest to Partner Center identity, patches the csproj `<Version>`, runs `build-msix.ps1 -Store`, leaves the MSIX at `dist/RORORO-Store-<arch>-<version>.msix` (unsigned — Partner Center signs after upload).

```powershell
powershell -ExecutionPolicy Bypass -File scripts/finalize-store-build.ps1 `
    -IdentityName       "626LabsLLC.RoRoRoBlox" `
    -PublisherCN        "CN=177BCE59-0966-4975-9962-10E36652141F" `
    -PublisherDisplayName "626Labs LLC" `
    -Version            "X.Y.Z.0"
```

The four identity values are constants — copy them as-is. The Publisher CN is the Partner Center reservation GUID for `626Labs.ROROROblox` (Store ID `9NMJCS390KWB`). It never changes between releases; only the version does.

**Self-contained runtime is on by default.** The MSIX bundles .NET 10 Desktop Runtime → ~77 MB instead of ~5 MB, but installs cleanly on a fresh Win11 box without the user having to chase down a .NET install. Don't flip it off (we tried framework-dependent in earlier builds; it broke on systems without .NET 10).

**After this completes successfully:**
- `dist/RORORO-Store-x64-<version>.msix` and `dist/RORORO-Store-arm64-<version>.msix` are your Partner Center upload artifacts, both of them
- `src/ROROROblox.App/Package.appxmanifest` is now patched to Partner Center identity (Publisher = `CN=177BCE59-...`)
- `src/ROROROblox.App/ROROROblox.App.csproj` is patched to the version you just shipped

The stamp is already committed (3b), so nothing here waits for Phase 5. Sideload build next, then the smoke, then the tag.

---

## Phase 4 — Build the Sideload MSIX

> **Corrected 2026-08-22 (v1.22.0.0 cut).** This phase used to prescribe a manifest "dance" —
> temp-patch Publisher to `CN=Estevan Hernandez`, build, restore — because the original dev cert
> carried that subject. The current `dev-cert.pfx` (generated ~2026-05-14, expires 2029) carries
> the **Partner Center CN as its subject** — that's `generate-dev-cert.ps1`'s default (line 19),
> so sideload and Store installs share a package identity. Same subject string, still a different
> key from the Store cert; the never-the-same-key rule is intact. Running the old dance against
> this cert produces exactly the `0x8007000b` it claimed to prevent — that's what it did on the
> v1.22.0.0 cut. No dance: build straight from the finalize-patched manifest.

One command, straight after Phase 3 (the manifest is already in Partner Center identity state,
which now matches the dev cert's subject):

```powershell
$certPwd = [Environment]::GetEnvironmentVariable('ROROROBLOX_DEV_CERT_PASSWORD','User')
powershell -ExecutionPolicy Bypass -File scripts/build-msix.ps1 `
    -Sideload -CertPath dev-cert.pfx -CertPassword $certPwd
```

(Don't name the password variable `$pwd` — it shadows PowerShell's automatic current-path
variable.)

**Verify before shipping:** `Get-AuthenticodeSignature dist/RORORO-Sideload-<arch>-<version>.msix`
— expect the signer subject to equal the packed manifest's Publisher. `Status: UnknownError` is
normal on a box that hasn't imported the cert; a missing signature is not.

**Output:** `dist/RORORO-Sideload-<arch>-<version>.msix` (~91 MB, signed). Testers need the public
half, `dev-cert.cer`, to trust the sig. **Check the `.cer` against the pfx before attaching it**
(corrected 2026-11-05): on Dunder the repo-root `dev-cert.cer` is a stray from 2026-08-12 with a
different key (`4D745C22…`). The `.cer` that matches `dev-cert.pfx` (`8232F92D…`) is the one
attached to every release since; v1.36 re-downloaded v1.35's copy with
`gh release download v1.35.0.0 -p dev-cert.cer`. Compare the `Thumbprint` of
`X509Certificate2(pfx, password)` and `X509Certificate2(cer)`.

**If the dev cert is ever regenerated with a different subject**, the manifest Publisher and cert
subject must agree at signing time — that's what `0x8007000b` means. With the current generator
default they agree by construction.

---

## Phase 4b — Start what you built

> **New 2026-12-11.** The owner's rule: a fully automated release needs fully automated smoke
> testing. Before this phase nothing between the build and a customer's PC started the binary.
> Spec, measurements and every break the script was watched failing:
> `docs/cart-runs/2026-12-11-release-smoke-gate/`.

Two commands, about three and a half minutes each (3 min 34 s measured with the nine languages), before anything is tagged. A failure here costs nothing yet.

```powershell
pwsh scripts/smoke-release.ps1 -Package dist/RORORO-Store-x64-X.Y.Z.0.msix    -Version X.Y.Z.0 -Tag HEAD -RequireTagCommit
pwsh scripts/smoke-release.ps1 -Package dist/RORORO-Sideload-x64-X.Y.Z.0.msix -Version X.Y.Z.0 -Tag HEAD -RequireTagCommit
```

Each unpacks the `.msix` and starts the app inside it on a test data folder, in two passes. **Pass A** is a first run on an empty profile with the network on: the manifest, the file version, the commit stamp, the window, the logged version, the signed compat feed read with the key these bytes ship, the first-run Welcome, a walk of every routed surface, a clean exit, a second start and the log. **Pass B** is a profile of five made-up accounts written by `tools/SmokeSeed`, with the network cut: the rows, the About page's version, the walk again with the surfaces that need accounts, the nine languages (each picked through the app's own picker and read back on three controls against its resx, then a close and a start that must come up in the last one picked), the exit and the log, while a proxy inside the script answers every request with 502 and a sampler watches for any connection that leaves the PC. Then it compares the real data folder, the registry values, Roblox's `LocalStorage` and the list of Roblox clients with what they were before. The report is `dist/smoke/X.Y.Z.0/<package name>.json` with a `.md` beside it, and it carries the package's SHA-256.

`-Tag HEAD -RequireTagCommit` holds the build to Phase 3's order. The tag does not exist yet, so the ref is `HEAD`, which is the release commit; a binary stamped with anything else, or with nothing, fails. The gate in Phase 7 reads that row: a report whose commit stamp is only noted (a run without these two switches) is refused, so the switches are not optional for a release.

| Exit | Meaning | What to do |
|---|---|---|
| 0 | pass | Go on to Phase 5. |
| 1 | fail | Stop. Nothing is tagged. The report names the check. A fix is a new commit, so it is Phase 3b again: new packages are new bytes, and the gate in Phase 7 compares hashes, so an old report does not cover them. |
| 2 | could not run | RoRoRo is open on this PC, or a tool is missing. Never a pass and never a skip. See below. |

**What it does not start, named in the packet every release:** the arm64 package (no lane on this PC runs it), an installed package (identity, protocol handlers and the startup task are not exercised by an unpacked payload), and whatever the release adds that needs a real Roblox event. The first two are what the isolated lanes below are for; a packet names them as not started unless a lane's report is quoted.

**The isolated lanes (built 2026-12-11; offered, not yet required).** `smoke-release.ps1 -Installed` installs the package, starts it by its identity, walks it and removes it (eleven more rows: identity, link protocols, the run-on-login task, where the data lands, a clean removal). It answers 2 on any machine with a RoRoRo package or the real data folder, which is this PC, so it runs in one of two places:

```powershell
# The Store packages, x64 and arm64, built from the release commit and registered on clean runners (about nine minutes):
gh workflow run smoke-lane.yml --ref <the release commit's branch>     # then: gh run watch
# The signed sideload package, installed in Windows Sandbox on this PC (about two minutes; the Sandbox window opens):
pwsh scripts/smoke/sandbox-lane.ps1 -Package dist/RORORO-Sideload-x64-X.Y.Z.0.msix -Version X.Y.Z.0 -Tag HEAD -RequireTagCommit
```

The runner job passes only when the smoke passed with nothing left out, `smoke-gate.ps1 -RequireInstalled` passed, a package broken on purpose was caught, and nothing was left on the runner. **What a runner's pass is evidence about:** the release commit, on both architectures, installed. It is not evidence about the bytes in `dist/` on this PC, because the runner built its own; the gate before the Store commit (Phase 7) still reads this PC's reports. Whether the runner's packages become the ones that ship is the owner's call and is not made. The Sandbox run is evidence about the sideload file itself. Neither lane starts the Velopack Setup.

**A release's new surface (built 2026-12-11; offered, not yet required).** What a release adds that shows only after a real Roblox event is not reached by any pass above. `sandbox-lane.ps1 -Rehearsal` brings it up on the installed sideload package with a stand-in client and a client log cut from a fixture, and reads the row back:

```powershell
pwsh scripts/smoke/sandbox-lane.ps1 -Package dist/RORORO-Sideload-x64-X.Y.Z.0.msix -Version X.Y.Z.0 -Tag HEAD -RequireTagCommit -Rehearsal scripts/smoke/rehearsals/1.44-human-check.json
```

About five minutes; the report is `dist/smoke/X.Y.Z.0/<package>.rehearsal.json`. A release whose new surface needs a Roblox event adds a rehearsal file for it under `scripts/smoke/rehearsals/` (a fixture cut from a real log, a control, the sentences the row must show), or its packet says why it has none. Earlier files keep running: each is a surface that must still appear. It runs only in the sandbox: it refuses where Roblox or RoRoRo lives or where there is a network, so never on this PC and not on a runner. **A rehearsal is not the event.** The packet says "rehearsed", never "seen live", and a real occurrence read against the release is still owed.

**When it could not run because RoRoRo is open.** The smoke never closes a RoRoRo it did not start. Attended: quit RoRoRo from the tray and run it again. Unattended: the tag waits. Prepare the Store submission as far as `verify --media` if that helps (it stays uncommitted and can be thrown away), send the owner **one** phone notification that names what to close ("RoRoRo is open. Close it and the release smoke runs."), then check again on a timer without closing anything. One notification, not one per check. If the run ends without the smoke, the first line of the release report says the built packages were not started, in those words, and neither the tag nor the Store commit has happened.

**It does not refuse while Roblox clients are up** (the owner's ruling, 2026-12-11). It records every client before and after, answers a leftover-clients dialog with "Continue" and nothing else, and fails the run if a windowed client ended, or a windowless one ended while a game was open. A RoRoRo start with no game window open ends a lone tray client; that is the app's design and the report notes it. As of 2026-12-11 the script's rule has been run against made-up process lists only: every real run so far had no Roblox client up, and the one start that did end an idle tray client was made by hand before the script existed.

**Never start the seeded folder by hand.** Its cookies are made-up words, and with the network on the app would still send them to Roblox. The script starts it only behind its own cut.

**A waiver is the owner's word**, quoted in the packet with its date. Nobody else waives, and a green suite is not one.

**The packet gets a Smoke section** (packets are modelled on the last one; 1.44's has the late form in its section 8):

```markdown
## Smoke

| Package | SHA-256 | Verdict | Checks |
|---|---|---|---|
| `RORORO-Store-x64-X.Y.Z.0.msix` | `<hash>` | pass | N passed, N not run |
| `RORORO-Sideload-x64-X.Y.Z.0.msix` | `<hash>` | pass | N passed, N not run |
| `RORORO-Store-arm64-X.Y.Z.0.msix` | `<hash>` | not started | no lane runs arm64 |

- **Not run in the reports:** <the not-run rows, by name>
- **Not started at all:** <arm64, an installed package, the release's new surface, ...>
- **Gate:** <the output of smoke-gate.ps1, pasted>
- **Waiver:** none. <or the owner's words and the date>
```

---

## Phase 5 — Commit, tag, push

> **Changed 2026-12-11: the commit moved to Phase 3b.** What is left here is the tag, and it goes
> on the commit the packages were built from, after Phase 4b passed on them.

```powershell
git status                 # empty, on main
git rev-parse HEAD         # the release commit: the one the smoke reports name as the stamp
git tag vX.Y.Z.0
git push origin vX.Y.Z.0
```

Pushing the tag fires `.github/workflows/release.yml`:

1. Builds + tests
2. Downloads the prior release's `*-full.nupkg` (for delta computation)
3. Runs `scripts/build-velopack-release.ps1` → `dist/release/rororo-win-Setup.exe`, `*-full.nupkg`, `*-delta.nupkg`, `releases.win.json`
4. Creates a **DRAFT** GitHub Release named `RORORO vX.Y.Z.0` with those four assets attached

The draft state is intentional — a botched build can't go live silently. You finalize it manually in Phase 6.

**Workflow run usually takes ~6 minutes.** Watch with `& "C:\Program Files\GitHub CLI\gh.exe" run watch --repo estevanhernandez-stack-ed/ROROROblox` or open the Actions tab in the browser.

---

## Phase 6 — Finalize the GitHub Release

The Velopack workflow drafted the release with auto-update artifacts. You attach the sideload pair, paste the body, and publish.

```powershell
$gh = "C:\Program Files\GitHub CLI\gh.exe"
$repo = 'estevanhernandez-stack-ed/ROROROblox'

# 1. Attach sideload MSIX + dev-cert (so cert-import-flow users can install).
& $gh release upload vX.Y.Z.0 `
    dist/RORORO-Sideload-x64-X.Y.Z.0.msix `
    dev-cert.cer `
    --repo $repo

# 2. Set the body from the release notes BELOW the edit-log banner. Passing the whole
#    file publishes the banner, which is written for whoever writes the NEXT release.
#    -Encoding UTF8 on the read, or an em-dash becomes three characters (see Phase 3).
# Match the heading on its own line: the file's TITLE is "# RoRoRo vX.Y.Z.0 — release notes",
# which a bare IndexOf finds first and so publishes the edit log (v1.31, corrected 2026-09-23).
$notes = (Get-Content docs/store/release-notes-X.Y.Z.0.md -Raw -Encoding UTF8) -replace "`r`n", "`n"
$body = $notes.Substring($notes.IndexOf("`n# RoRoRo vX.Y.Z.0`n") + 1)
$bodyPath = Join-Path $env:TEMP 'rororo-release-body.md'
[IO.File]::WriteAllText($bodyPath, $body, (New-Object Text.UTF8Encoding $false))
& $gh release edit vX.Y.Z.0 `
    --notes-file $bodyPath `
    --repo $repo

# 3. Publish (un-draft). NOT YET: this step waits for the Store. See below the block.
& $gh release edit vX.Y.Z.0 `
    --draft=false `
    --latest `
    --repo $repo
```

**Step 3 waits for two things (the standing rule; a command since 2026-12-11).** Steps 1 and 2 can be done while the release is a draft. Step 3 runs only when the Store serves the version and the owner has said so:

```powershell
pwsh scripts/verify-published.ps1 -Version X.Y.Z.0 -StoreOnly -WaitMinutes 20   # exit 0: the public catalog serves X.Y.Z.0 for x64 and arm64
```

The catalog lags the Publish click by seven or eight minutes (1.43.1, 1.44). After step 3, the same command without `-StoreOnly` checks the rest: `releases/latest`, the Setup link, `releases.win.json`, the three attached feed files and the privacy page. Add `-Page <url>` for a page the release changed.

**Direct-download installs self-update only from wired versions.** Download+apply was wired on 2026-09-05 (build-plan item 11): a wired version finds an update within 24h, downloads it, and applies it silently when the app exits. But anyone on the check-only versions (v1.0 through v1.25) still gets nothing automatically — they must run one newer `Setup.exe` by hand, and the Discord post has to say so until the clan is over that hump. The first wired release's post says "one last Setup.exe." Store users update through the Store. (This line promised "auto-update within 24h" until 2026-08-30, then denied it until 2026-09-05.)

---

## Phase 7 — Microsoft Store submission

> **The gate before the commit (since 2026-12-11).** Before `submit_write.py commit`, from this repo:
>
> ```powershell
> pwsh scripts/smoke-gate.ps1 -Version X.Y.Z.0
> ```
>
> It hashes each `RORORO-Store-*-X.Y.Z.0.msix` in `dist/` and exits 0 only when a passing, complete
> Phase 4b report names that hash. No report, a failing or could-not-run report, a report for
> other bytes or another version, a report that left out the seeded pass or the nine languages, or a report whose commit stamp is not a pass: exit 1, and **no
> commit**. The arm64 package has no lane, so the gate lets it through and prints it as NOT
> STARTED; that line goes into the packet. Paste the gate's output into the packet's Smoke
> section. The listing console does not run the gate itself yet, so the rule is on whoever runs
> the commit. The only way past a failing gate is the owner's waiver, quoted in the packet.

1. Open Partner Center → Apps → RORORO → **Packages**.
2. Drag BOTH `dist/RORORO-Store-x64-<version>.msix` and `dist/RORORO-Store-arm64-<version>.msix` into the Packages slot. Wait for upload + validation. If validation fails on version (4th component non-zero), bump and re-run from Phase 3.
3. Edit **Notes for certification** — **Partner Center only; the API cannot do this one.** `submit_write.py` never sends `notesForCertification`, and it read as empty through the API on v1.28 even after the letter was pasted, so confirm it on the Partner Center screen or not at all. Paste the fenced block from `docs/store/reviewer-letter-X.Y.Z.0.md` (the one below the single `---` marker; the file has one marker, not a pair) (the per-version reviewer letter; leads with that release's disclosure-surface change + the trademark disclaimer). This is reviewer-only, not shown to users.
4. **Fill "What's new in this version" on all ten listing rows.** Two ways, and since v1.28 the first is the one to use.

   **Through the listing console (preferred).** Commit the copy in this repo, point `apps/rororo-live/config.toml` at that commit, rebuild, then `submit_write.py plan` / `apply`. It writes all ten rows in one call, refuses anything over cap, and checks each block opens with the version. Runbook: `store-listing-console/docs/api-update-listings.md`.

   **The console and `scripts/export-listing-translations.py` read each language's What's new from its `listing-copy-<code>.md` sheet, not from `whats-new-X.Y.Z.0.md`.** Copy each language block from the whats-new file into its sheet's "What's new in this version (vX.Y.Z.0, …)" section in the same commit that writes the translations, and bump `WHATS_NEW_VERSION` in the export. On 1.41 the translations were written only into the whats-new file, and the sheets still carried 1.40's block until the verifier flagged a blocker in all six languages (2026-11-27). Verify with the cloud verifier on the pushed raw URL, **one language per call**; a `bothShapes` call and the local server judged nothing on 1.41. Its rule 3 ("UI names stay English") is wrong for RoRoRo since the UI was localized: overrule a rule-3 flag when the quoted label matches that culture's shipped resx string, and act on it when it does not.

   **Mixing the API and Partner Center on one submission is fine** — measured on v1.28, submission 1152921505701878932, against a rule that said it was not. Write the listings through the API, upload the packages and paste the reviewer letter in Partner Center, then commit. **Neither tool sees the other's edits until that commit.** Partner Center will show Store listings as "Unchanged" and serve the previous version's text while the API reports the previous version's packages; both views are incomplete and the commit reconciles them in about two minutes. Verify each half from the side that made it, and do not trust an API read of a submission in flight.

   **By hand**, if the console is unavailable: paste the fenced block from `docs/store/whats-new-X.Y.Z.0.md` into each row. Ten rows, seven blocks — German serves two rows and French three.

   **DO NOT SKIP — this is the public update-note Store users see, and it's the step that keeps getting left off.** It's a *different field* from Notes for certification (step 3): step 3 is private to Microsoft's reviewer; this one is public. Both must be filled every release. (Partner Center: Store listings → [language] → "What's new in this version".)
5. **Apply the listing changes from the submission packet's listing section** (Store listings → [language]) — the Phase 2 audit recorded them there: feature entries to add, and any short/long description replacement (paste blocks live in `listing-copy.md`). If the packet says "listing audited, unchanged," skip.
6. **Submit to the Store**. Status moves through *In submission* → *Certification* → *Publishing* (success) or *Failed* (rejection). Typical turnaround 24-72h.

If the previous version is still pending certification, Partner Center stages this submission to replace it (you don't get duplicate submissions). The new MSIX takes over the slot; the previous one is implicitly withdrawn.

---

## Phase 8 — Clan announcement

Once the GitHub Release is live (don't post until after Phase 6's `--draft=false`):

1. Copy the highlights from `release-notes-X.Y.Z.0.md` (the **What changed** H3s).
2. Post in the Pet Sim 99 clan Discord: 1-2 sentence preamble + the highlights + the `Setup.exe` download link.
3. If the dev-cert rotated this release, call it out plainly: *"the dev-cert was rotated, so re-import the new `dev-cert.cer` before the sideload install."* No apology, no jargon.

Microsoft Store users update automatically through the Store — no announcement needed for them.

---

## Gotcha log (from the v1.3.x cycles)

These are the failure modes we hit. Hit one of these again, recognize it, and move past it fast.

| Symptom | Root cause | Fix |
|---|---|---|
| `dotnet publish` errors on `Core.dll` locked file | Dev RoRoRo is running and holding the DLL | Quit RoRoRo from the tray, re-run |
| Store validation rejects: "revision number other than zero" | 4th version component is non-zero (e.g., `1.3.2.1`) | Bump 3rd component instead (`1.3.3.0`); `finalize-store-build.ps1` now hard-fails on this |
| `signtool` errors with `0x8007000b` on sideload | Manifest Publisher CN ≠ dev-cert subject. Since ~2026-05 the dev cert's subject IS the Partner Center CN, so the old "patch to `CN=Estevan Hernandez`" dance now CAUSES this error instead of fixing it (v1.22.0.0 hit this) | No manifest patch — build sideload straight from the finalize-patched manifest (Phase 4, corrected 2026-08-22) |
| Setup.exe install on fresh Win11 fails with .NET-missing error | MSIX was framework-dependent, not self-contained | Already fixed — `build-msix.ps1` line 157 has `--self-contained true`. Don't flip it off |
| `gh` command "not recognized" inside Claude Code | `gh` binary isn't on the harness PATH | Invoke via full path: `& "C:\Program Files\GitHub CLI\gh.exe"` |
| GitHub plugin MCP tools don't surface | Plugin manifest loads, transport doesn't until full Claude Code restart | Use `gh` CLI binary via full path; same auth, same scopes |
| `dev-cert.pfx` password unknown | Password stored only in user-scope env var, not in repo | If lost, regenerate cert (`scripts/generate-dev-cert.ps1`) — sideload users will need to re-import the new `.cer` |
| Store rejects with trademark complaint | Disclaimer not present on a required surface | Re-check `docs/store/submission-checklist.md` — disclaimer must appear on Store description, copyright field, manifest `<Description>`, About box, README, privacy policy |
| Stale known-issue paragraph survives across releases | Phase 2 carry-forward without re-verification | `git log <prev-tag>..HEAD --grep='<topic>'` before re-pasting; if dropped, log it in the file preamble Edit log block (v1.3.3.0 → v1.3.4.0 hit this on FPS cap bleed) |
| Package validation rejects: PublisherDisplayName doesn't match publisher | Identity constant retyped from brand copy ("626 Labs LLC", spaced) instead of copied from Phase 3 — Partner Center's registered name is `626Labs LLC`, no space | Copy the Phase 3 command verbatim, never retype the four identity constants (v1.8.0.0 hit this, 2026-07-02) |
| Reviewer letter too long for the Notes-for-certification field | Full-defense letter shape (v1.4 style) re-used on a routine release | Deltas stated in full, everything else one line, reference (don't re-litigate) the v1.4 10.2.2 defense — the 1.7.0.0 letter is the model |

---

## Reference

- [`submission-checklist.md`](submission-checklist.md) — first-submission bringup (run once)
- [`incident-playbook.md`](incident-playbook.md) — the day Roblox breaks: telling the cases apart, the first 30 minutes, when a binary is warranted
- [`campaign-ids.md`](campaign-ids.md) — the `?cid=` on every Store link RoRoRo controls; a new link gets a row
- [`listing-copy.md`](listing-copy.md) — Store listing copy; its short-description, long-description, and features blocks are audited every release in Phase 2
- [`localization-plan.md`](localization-plan.md) — listing-language expansion (Este's cross-app ruling 2026-09-05): listing translations first, manifest languages never before real UI localization; once listing languages exist, Phase 2 translates each release's whats-new per language
- [`reviewer-letter.md`](reviewer-letter.md) — Notes-for-cert template
- [`release-notes-1.23.0.0.md`](release-notes-1.23.0.0.md) — most recent release notes (model new ones after this)
- [`scripts/finalize-store-build.ps1`](../../scripts/finalize-store-build.ps1) — Phase 3 (`-StampOnly` for 3a)
- [`scripts/smoke-release.ps1`](../../scripts/smoke-release.ps1) — Phase 4b; `-SelfTest` runs its rules on made-up inputs
- [`scripts/smoke-gate.ps1`](../../scripts/smoke-gate.ps1) — the gate before the Store commit, Phase 7
- [`scripts/verify-published.ps1`](../../scripts/verify-published.ps1) — the read before GitHub Latest, Phase 6
- [`tools/SmokeSeed`](../../tools/SmokeSeed) — the made-up profile for the smoke's second pass
- [`scripts/build-msix.ps1`](../../scripts/build-msix.ps1) — Phase 4 (called by finalize)
- [`scripts/generate-dev-cert.ps1`](../../scripts/generate-dev-cert.ps1) — dev-cert rotation
- [`.github/workflows/release.yml`](../../.github/workflows/release.yml) — Phase 5 trigger (the tag)
