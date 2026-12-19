# Submission packet — v1.46.0.0

> **PREPARED 2026-12-18 on `release/1.46.0.0`, NOT SUBMITTED.** Source: `main` at `829cc058` (PRs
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

1. **Quit the Store RoRoRo (1.45, pid 74400 at 23:00) when asked.** The local smoke exits 2 while any
   RoRoRo runs.
2. **Copy you have not read:** the What's new (nine blocks), the release notes and the reviewer letter.
3. **The Store commit and the Publish click.**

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

To be filled in.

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

To be filled in.
