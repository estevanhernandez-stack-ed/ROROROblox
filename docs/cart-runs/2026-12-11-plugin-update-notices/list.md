# Run List: plugin-update-notices

Branch `spec/plugin-update-notices`, attended. Design: `design.md`. Evidence: `evidence.md`. The owner's ruling and the open questions: `brief.md`.

**Nothing here is built.** The list waits for the owner's answers to the six questions at the foot of `brief.md`; items that depend on one name it. No worker commits, launches RoRoRo, or pushes. Every item runs the full suite (`dotnet build ROROROblox.slnx -c Release`, then `dotnet test ROROROblox.slnx -c Release --no-build`) before it is called done.

Stop classes: **go** needs nothing more than the word to start the list. **hold** needs one named thing first, written on the item. **stop** needs a ruling from the owner.

## Part one: what does not wait on the policy question

- [ ] **1. Known answers, before the design is trusted**
  Spec ref: `evidence.md` > "Not known"; `design.md` > 3
  What to build: nothing in the product. With throwaway commands, read `https://github.com/estevanhernandez-stack-ed/rororo-ur-task/releases/latest/download/manifest.json` once, anonymously, with a plain client: how many redirects, the final host, the body's size, whether the answer carries an `ETag`, and what a second request with `If-None-Match` returns. Read the five first-party manifests the same way and write each one's `id`, `version`, `minHostVersion` and whether it parses with `PluginManifest.Parse` (a scratch test). Write `known-answers.md` in this folder. (S)
  Acceptance: Done when `known-answers.md` holds each of those as a measured line with the command that produced it, and says whether five hops and 64 KB (`design.md` > 3) are enough with room to spare.
  Verify: the numbers are from this run's own requests, not from memory. Anything that does not match `evidence.md` is named.
  Stop class: **hold**. It makes about a dozen anonymous requests to github.com from this PC; it needs the owner's word for that.

- [ ] **2. Exit 0 right after starting is not a crash, and a banner without Restart says where Launch is**
  Spec ref: `design.md` > 6; issue #303, "Related bug"
  What to build: in `PluginsViewModel.OnPluginExited`, `ClosedAtStartup` leaves the startup-failure count and gets its own banner with no Restart; the health line gains the hint. `Plugin_KeepsFailingBanner` and `Plugin_CouldNotStartBanner` end with where Launch is. New and changed strings in `Strings.resx` and the eight `ui-<culture>.json` files, then `gen-culture-resx.py` for each. (S)
  Acceptance: Done when three exits with code 0 inside the window raise the "another copy may already be running" banner each time and never the "keeps stopping" one; three non-zero exits still raise "keeps stopping"; both no-Restart banners name Launch; the culture parity fence passes.
  Verify: `PluginHealthTests`. Put `ClosedAtStartup` back into the count and see the first test fail.
  Stop class: go

- [ ] **3. The address is kept, encrypted**
  Spec ref: `design.md` > 2
  What to build: `ConsentRecord.InstallSource`; written by the install path from the address the installer used; kept by `GrantAsync` and `SetAutostartAsync`; gone on revoke and uninstall. A record from an older `consent.dat` reads with no address. The address is never logged. (S)
  Acceptance: Done when a test installs from a made-up address and reads it back from a fresh `ConsentStore` on the same file; a grant and an autostart toggle each keep it; an older file's records load with no address and no warning; a grep of the test's captured log finds no address.
  Verify: the consent store's tests and `PluginsViewModelLaunchConsentTests`. Drop the field from `GrantAsync`'s rewrite and see a test fail.
  Stop class: go

- [ ] **4. An update asks first and replaces second, and a failed replace leaves the old version**
  Spec ref: `design.md` > 5; `evidence.md` > "The update state that already exists"
  What to build: `PluginInstaller.ReadManifestAsync`; an install that unpacks into `<id>.incoming` and swaps; the fresh-install path onto the same unpack-and-swap. `PluginsViewModel`'s update path in the design's seven steps: manifest, consent sheet (granted capabilities ticked, new ones marked and unticked), download and verify, unpack beside, stop, swap, write consent, start again. `PluginRegistry.ScanAsync` ignores `.incoming` and `.previous`; startup removes strays. The consent sheet gains the "New in this version" mark (a string in nine languages). (M)
  Acceptance: Done when tests show: a cancelled sheet leaves the old folder byte-for-byte and the plugin running; a hash mismatch does the same; a zip that fails to unpack does the same and leaves no `.incoming`; a good update ends with the new version in place, consent holding the new grant and the old address, and a start with reason `update`; a capability the new version adds is unticked on arrival; a failed second rename restores the old folder.
  Verify: `PluginInstallerTests`, `PluginsViewModelLaunchConsentTests`. Move the stop-and-delete back before the unpack and see the failed-unpack test fail.
  Stop class: go. Question 3 (pre-ticked consent) changes one default here; build it as recommended and it is one line to flip.

## Part two: the check and the notice

- [ ] **5. The manifest reader and its client**
  Spec ref: `design.md` > 3 ("The client", "How an answer is read")
  What to build: `Core/Plugins/ManifestProbe` (address in; capped bytes or an outcome out); the named client `PluginUpdateCheck` in `App.xaml.cs` with User-Agent `RORORO/<version>`, cookies off, redirects on with a cap of five, fifteen seconds; the https check on the final address; the App-side evaluator that parses, compares ids and versions (one shared lenient version helper, taken from `MarketplacePlan`) and names one of the six outcomes. (M)
  Acceptance: Done when tests with a stub handler show each outcome: newer, current, a different id, an unparseable body, a body over the cap, a 404, a timeout, a redirect that ends on `http`, a `minHostVersion` above the host. The handler test for the new client passes and says why redirects are on.
  Verify: `TypedHttpClientRegistrationTests` and the new evaluator tests. Turn `UseCookies` on in the registration and see the handler test fail.
  Stop class: go to build. **hold** for one real read against a first-party address (the owner's word, with item 1).

- [ ] **6. What the check learned, and when it runs**
  Spec ref: `design.md` > 2 (`plugin-updates.json`), 3 ("When it runs")
  What to build: the store (through `AppDataRoot`, read with `StoreShape`); the scheduler: sixty seconds after the main window is first shown, every twenty-four hours after, on opening the Plugins window when the last check is older than ten minutes; one plugin at a time; skipped inside twenty-three hours. The setting `CheckPluginUpdates` (default on) with its control in Settings, the four fakes, and the "off means no request" test. The constant `PluginUpdateCheckMode`. (M)
  Acceptance: Done when, with a fake clock and a stub reader: nothing is read before the window is shown; one read per plugin happens at sixty seconds and none again inside twenty-three hours; the setting off produces zero reads on every trigger; a wrong-shaped `plugin-updates.json` keeps its good rows and warns once; no launch-named method reaches the scheduler.
  Verify: `NoFeedInLaunchPathFenceTests`, `StoreWrongShapeTests`, `StoreSalvageTests`, `AppDataRootPathPinTests`, `SettingsReachabilityTests`, the new scheduler tests. Remove the setting check from one trigger and see the "off" test fail.
  Stop class: go. Question 2 (on by default) is one default here.

- [ ] **7. The notice: a header button, the row, and a row with no address**
  Spec ref: `design.md` > 4
  What to build: the header button on the main window (visible on any `newer` outcome, a plural label, a tooltip naming plugin and versions, opens the Plugins window); the row's update label and button fed by the store on both builds, so `MarketplaceEnabled` no longer gates update state; the "No update address yet" line; the "needs RoRoRo X" line. Strings in nine languages. An `AutomationId` on the button and its entry in `docs/ui-coverage.json`. (M)
  Acceptance: Done when the button shows with one `newer` row and hides with none, on a packaged and an unpackaged distribution mode alike; the label reads right for one and for three; a plugin with no address shows its line and no Update button; the fences for button rank, naming, themed colours and culture parity pass with their counts unchanged or moved in this commit with the reason.
  Verify: `PluginsViewModelMarketplaceTests`, `MarketplacePlanTests`, the fences. Screenshot the header in the dark and light themes against the existing "Update available" button; no mock exists, so the comparison is to that button's size, rank and spacing.
  Stop class: go

- [ ] **8. The fallback mode, built and tested, not shipped**
  Spec ref: `design.md` > 7
  What to build: with `PluginUpdateCheckMode.OnRequest`: no timer, no read on opening the window, no header button, no setting; a "Check for updates" button in the Plugins window that runs the reader once. (S)
  Acceptance: Done when a test under `OnRequest` shows zero reads from every automatic trigger and one read per plugin from the button, and the update path of item 4 works unchanged.
  Verify: flip the constant in a scratch build and run the suite: only tests that name the mode change their answer.
  Stop class: go

## Part three: the words, and the release's evidence

- [ ] **9. The privacy page, the author guide, the installer's comment, the maps**
  Spec ref: `design.md` > 8, 10
  What to build: the three changes to `docs/PRIVACY.md`; `docs/plugins/AUTHOR_GUIDE.md`; `PluginInstaller`'s header comment; `docs/features.md`, `docs/architecture.md`, `docs/decisions.md`, CLAUDE.md (the redirect exception; consent before replace). The listing's one privacy sentence in the six listing-copy sheets, held for the release's own listing pass. (S)
  Acceptance: Done when a grep for "Never auto-fetched" and "never polls" in `docs/PRIVACY.md` finds neither, each replaced by the sentence in the design; the hosts table and the stored-data table each have their row; the author guide says what makes an update noticeable.
  Verify: read the page against the code built in items 5 and 6: the cadence, the file names and the switch's label are the shipped ones.
  Stop class: **hold** for question 5: the owner reads the privacy sentence and the reviewer paragraph before they are written into the tree.

- [ ] **10. The reviewer letter's paragraph**
  Spec ref: `design.md` > 9; `brief.md` > "The policy read"
  What to build: `docs/store/reviewer-letter-<version>.md` and its paste file, with the paragraph first. The live policy page is read again on the day, and the letter quotes nothing from it that has changed. (S)
  Acceptance: Done when the letter states the changed sentence before anything else, in the words the owner approved, and names what is unchanged.
  Verify: the letter's claims against the build: a network trace of a test run shows one GET of `manifest.json` per plugin and nothing else from the check.
  Stop class: **stop**. The owner's wording, and question 4 (ask Microsoft first, or disclose and submit).

- [ ] **11. The smoke shows the notice on the built package**
  Spec ref: `design.md` > 11, last row
  What to build: `tools/SmokeSeed` writes one made-up installed plugin (a folder with a manifest and no executable that could start) and a `plugin-updates.json` row with outcome `newer`; `smoke-release.ps1`'s seeded pass reads the header button and the row's label; a break in `scripts/smoke/breaks.ps1` that removes the row and must fail that check. The seeded profile still starts only behind the cut, so the check itself makes no request. (S)
  Acceptance: Done when a smoke run on a package built from the branch shows the button row as a pass with its label as evidence, the network cut still reports zero outside connections, and the break fails on its aimed check.
  Verify: the smoke's self-test and one real run with the owner's RoRoRo closed.
  Stop class: go to build; **hold** for the real run.

- [ ] **12. One live update, seen**
  Spec ref: `brief.md` > "Done when"
  What to build: nothing. On a dev build with a test data folder: install a first-party plugin by link at a version behind its newest (a versioned address will not do, so this needs a plugin whose newest release is ahead of an installed copy), wait for the check or open the Plugins window, see the button, click Update, answer the sheet, see the new version running. Then the same with the sheet cancelled. Write what was seen into `known-answers.md`. (S)
  Acceptance: Done when both runs are written down with their log lines, and the packet for the release names anything in the "Done when" list that was seen only in tests.
  Verify: the log shows the manifest read, the outcome, the consent grant and the start with reason `update`, and no address.
  Stop class: **hold**. It starts a dev build (the owner's RoRoRo closed) and a plugin process, and installs from GitHub.

## Part four: RequestInstall (issue #362, added 2026-12-13)

- [ ] **13. The RPC, its capability, and the host's install from a request**
  Spec ref: `design.md` > 13
  What to build: the proto messages and RPC; `PluginCapability.HostCommandsRequestInstall` and its consent line in nine languages; the `RpcMethodCapabilityMap` entry; the `PluginHostService` override; a provider interface (optional ctor parameter) that hands the request to `PluginsViewModel`, which runs the pasted-link install with "Requested by" on the sheet and answers when the sheet is answered; one request open at a time; `InstallSource` written from the request. The PluginContract NuGet minor bump. (M)
  Acceptance: Done when tests show: a call without the capability is denied; a declined sheet answers `declined` and leaves nothing on disk; a granted sheet answers `installed` and the new plugin's consent holds the request's address; a second call while one is open answers `failed`; an installed id answers `already-installed`; no address in the captured log.
  Verify: `RpcMethodCapabilityMapTests`, the harness's `CapabilityMap_CoversEveryHostMethod`, `PluginsViewModelLaunchConsentTests`. Remove the map entry and see both coverage tests fail.
  Stop class: go. It builds on item 3 (`InstallSource`) and item 4 (the install path).

- [ ] **14. The words for RequestInstall**
  Spec ref: `design.md` > 13 ("Store words")
  What to build: the reviewer paragraph's added sentence and the PRIVACY sentence, with items 9 and 10.
  Acceptance: Done when both read as in the design, in the words the owner approved.
  Verify: against the build of item 13.
  Stop class: **hold** for question 5, with items 9 and 10.

## Not this run

- The library plugin itself: its own repo and spec, after 1.45 is live (issue #362).
- The release: version bump, packages, the lanes, the Store submission. It follows the playbook once the list is done and the owner says which version.
- A notice for RoRoRo's own plugins that were installed before this release. Question 1.
- Signing plugin manifests. A manifest read over https from the author's own address is as trusted as the install was; a signature is a contract change for every author.
