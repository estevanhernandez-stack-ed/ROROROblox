# Run List: 1-45-build

Each item's full What to build, Acceptance and Verify are in `docs/cart-runs/2026-12-11-plugin-update-notices/list.md` under the same number; `design.md` in that folder is the spec. Item numbers here keep the source list's numbers. Check for every item: `dotnet build ROROROblox.slnx -c Release`, then `dotnet test ROROROblox.slnx -c Release --no-build`, in the item's worktree.

- [ ] **2. Exit 0 right after starting is not a crash; a banner without Restart says where Launch is**
  Spec ref: source list item 2; design.md > 6
  What to build: as source item 2. (S)
  Acceptance: as source item 2, and the full suite passes.
  Verify: as source item 2.
  Stop class: go

- [ ] **3. The install address is kept, encrypted, in consent.dat**
  Spec ref: source list item 3; design.md > 2
  What to build: as source item 3, on top of #357's record-by-record `ConsentStore`. (S)
  Acceptance: as source item 3, and the full suite passes.
  Verify: as source item 3.
  Stop class: go

- [ ] **4. An update asks first, replaces second, and a failed replace leaves the old version**
  Spec ref: source list item 4; design.md > 5
  What to build: as source item 4. (M)
  Acceptance: as source item 4, and the full suite passes.
  Verify: as source item 4.
  Stop class: go

- [ ] **5. The manifest reader and its client**
  Spec ref: source list item 5; design.md > 3
  What to build: as source item 5, with stub handlers only. No request to a real address. (M)
  Carried from item 4 (D5): `PluginsViewModel.IsNewer` moves onto the shared lenient version helper. Today, when either version string does not parse, any difference counts as newer, so an older or garbled version can be offered as an update. With the helper, an unparseable version is never "newer".
  Acceptance: as source item 5, and the full suite passes. A test shows an unparseable offered version and an older one each produce no update.
  Verify: as source item 5.
  Stop class: go

- [ ] **6. What the check learned, and when it runs**
  Spec ref: source list item 6; design.md > 2, 3
  What to build: as source item 6. (M)
  Acceptance: as source item 6, and the full suite passes.
  Verify: as source item 6.
  Stop class: go

- [ ] **7. The notice: the header button, the row, a row with no address**
  Spec ref: source list item 7; design.md > 4
  What to build: as source item 7. (M)
  Carried from item 4 (D5): the "update failed" and "install failed" banners show the raw exception text, which can carry the install address ("GET {uri} returned N"), and an address can carry a secret in its query string. The banners get the same `<url>` replacement the log lines already use.
  Carried from item 6 (D8): (a) a failed check keeps a `newer` row but replaces a `needs-newer-rororo` row, so the row's "needs RoRoRo X" line can vanish on one bad network day; `PluginUpdateScheduler.Merge` keeps `needs-newer-rororo` the same way it keeps `newer`, with a test. (b) Step 6 of an install or update clears the plugin's `newer` row (`PluginUpdateStore.SaveRowAsync` or `RemoveRowAsync`, which nothing calls yet). (c) The Settings switch "Check installed plugins for updates." has no description line under it, unlike its neighbours; add one in the approved privacy wording's terms (about once a day, reads that plugin's manifest from its own link, nothing installs without a click), nine languages.
  Acceptance: as source item 7, and the full suite passes. A test fails an update and an install against an address with a made-up query secret and finds neither the host nor the secret in `StatusBanner`. Screenshot comparison is owed to the owner's review, not this run (nothing launches RoRoRo).
  Verify: as source item 7, tests and fences only.
  Stop class: go

- [ ] **8. The fallback mode, built and tested, not shipped**
  Spec ref: source list item 8; design.md > 7
  What to build: as source item 8. (S)
  Acceptance: as source item 8, and the full suite passes.
  Verify: as source item 8.
  Stop class: go

- [ ] **9. The privacy page, the author guide, the installer's comment, the maps**
  Spec ref: source list item 9; design.md > 8, 10
  What to build: as source item 9, in the approved words. (S)
  Acceptance: as source item 9, and the full suite passes.
  Verify: as source item 9.
  Stop class: go

- [ ] **10. The reviewer letter's paragraph**
  Spec ref: source list item 10; design.md > 9, 13
  What to build: `docs/store/reviewer-letter-1.45.0.0.md` and its paste file, plugin paragraph first, in the approved words, with the RequestInstall sentence. The live policy page read is owed on the day of submission and is noted in the letter's header, not done here. (S)
  Acceptance: as source item 10, and the full suite passes.
  Verify: the letter's claims against the code built in items 4 to 8.
  Stop class: go

- [ ] **11. The smoke shows the notice on the built package (scripts only)**
  Spec ref: source list item 11; design.md > 11
  What to build: the SmokeSeed rows, the smoke check and the break, as source item 11. No smoke run here. (S)
  Acceptance: the smoke script's self-test passes and the full suite passes.
  Verify: `smoke-release.ps1` self-test (or `breaks.ps1` dry check) if one exists; otherwise a parse check of the changed scripts.
  Stop class: go

- [ ] **13. RequestInstall: the RPC, its capability, the host's install from a request**
  Spec ref: source list item 13; design.md > 13; issue #362
  What to build: as source item 13. (M)
  Acceptance: as source item 13, and the full suite and harness pass.
  Verify: as source item 13.
  Stop class: hold

- [ ] **14. The words for RequestInstall**
  Spec ref: source list item 14; design.md > 13
  What to build: the RequestInstall sentence in `docs/PRIVACY.md` and the reviewer letter, in the approved words. (S)
  Acceptance: as source item 14, and the full suite passes.
  Verify: against the build of item 13.
  Stop class: hold (depends on 13)

## Not this run

- Source item 1, item 5's real read, item 11's real run, item 12. Each needs the owner's word.
- **Owed before the 1.45 tag:** the translation verifier on every new UI key this run adds (from item 4: `ConsentSheet_NewInThisVersion`, `Plugin_UpToDate`, `Plugin_UpdateCancelled`; from item 6: `SettingsPage_CheckPluginUpdates`; from item 7: `MainWindow_PluginUpdate_one/few/many/other`, `MainWindow_PluginUpdateTooltipLine`, `Plugin_NoUpdateAddress`, `Plugin_NeedsNewerRororo`, `SettingsPage_CheckPluginUpdates_Description`; from item 8: `PluginsPage_CheckForUpdates`; from item 13 (held): `Plugin_Cap_RequestInstall`, `Plugin_Consent_RequestedBy`; later items add theirs to this line). `python scripts/export-ui-translations.py`, slice to the delta, ingest, review per language (CLAUDE.md). It calls the verifier service, so it is not done unattended.
- **Owner's ruling wanted: "about once a day" leaves out one trigger.** The approved words (reviewer paragraph, PRIVACY.md hosts row, the listing sentence) say the check reads "about once a day". The code also reads when the Plugins window opens, if the last read is over 10 minutes old and the switch is on (`PluginUpdateScheduler.NotePluginsWindowOpened`, design section 3). The letter's section 2 states it and its header flags it; the approved words are unchanged. Either add the trigger to the approved words, or drop the trigger from the code (then only the timer reads). Found by item 10.
- **Owner's ruling wanted: an install address with a query string.** The installer adds its slash and file names to the whole address, so `https://host/path?token=x` becomes `...?token=x/manifest.json`: the file name lands inside the query and the request asks for the wrong thing. Install, update and the daily check all build it that way today (items 3, 4, 5 noted it). Either refuse an address with a query at paste time with a clear sentence, or insert the file name before the query. Not changed unattended: it changes what a pasted address means.
- The release, and the library plugin.
