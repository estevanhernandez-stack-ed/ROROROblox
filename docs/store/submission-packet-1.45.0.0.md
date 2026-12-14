# Submission packet — v1.45.0.0

> **PREPARED 2026-12-14 on `release/1.45.0.0`, NOT SUBMITTED.** Source: `main` at `7e3fbfa6`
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
2. **The long description's privacy paragraph** lists every outside contact RoRoRo makes, Status.io
   included, which sends nothing about the user. 1.45 adds one: the daily read of an installed
   plugin's `manifest.json`. Not edited, because listing copy is yours. Proposed sentence, to go
   after the Status.io sentence: "If you installed a plugin from a link, RoRoRo also re-reads that
   plugin's manifest from the link about once a day to see if a newer version is out, sends nothing
   about you to do it, and has a switch in Settings to turn it off." Saying yes means eight
   translations and a verifier round before the commit.
3. **Copy you have not read:** the What's new (nine blocks) and the release notes. The reviewer
   letter is the one you approved in #364.
4. **Owed on submission day, from the letter:** the network trace of one check needs a dev build
   started with a plugin installed from a link, which means real requests to that plugin's address.
   Not done without your word.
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
- **Long description:** unchanged, **with one open item** (Open items, 2): the privacy paragraph's
  list of outside contacts does not name the plugin update read. The plugin bullet ("Optional
  plugins run as separate processes and hold no permissions until you grant each one by name")
  still holds: an update asks again on the consent sheet.
- **Product features (20/20):** unchanged. "Plugin system with per-capability consent and
  out-of-process isolation" still holds.
- **Hub page (`docs/index.md`):** unchanged.
- **`docs/PRIVACY.md`:** changed in #363 and #364 (two file rows, the `consent.dat` row, the
  plugin-publisher host row, two Plugins bullets, the link-registration sentence).

Outcome so far: **listing audited, unchanged pending item 2.** The submission writes What's new and
nothing else on the listings. No image change to any listing (the variant B experiment runs to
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

Filled in as the lanes run.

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
