# Run Brief: plugin-update-notices

## Ask
Roadmap Now 3, "Plugins tell you when they have an update", issue #303 (the owner's ask of 2026-11-26 after needing an install link to move Ur Task from 0.13.0 to 0.13.1).

The owner's ruling on the design question, 2026-12-11: "6 lets review together", then, after the options were laid out, "I'm okay with your recommendations." The recommendation was option B.

## Source
- **Kind:** a roadmap item with an open design question, now ruled; planned from the tree and from the live policy text
- **Location:** `docs/roadmap.md` > Now 3; issue #303; `design.md` and `evidence.md` in this folder

## Intent
A person who installed a plugin by pasting its link finds out, without opening the Plugins window, that a newer version is out, and gets it with one click and the consent sheet they already know, on the Store build as well as the direct download, with no catalog and nothing downloaded or installed until they click.

## Done when
- RoRoRo keeps the address a plugin was installed from, encrypted, and re-reads only that plugin's `manifest.json` from it on a schedule.
- When that manifest names a newer version, the main window says so outside the Plugins window, in nine languages.
- Update is one click, then the consent sheet, then the replace. Cancelling the sheet, a failed download or a failed unpack leaves the installed version in place and working.
- A plugin that exits with code 0 right after starting is not called a crash and does not count toward "keeps stopping".
- A banner that has no Restart button says where Launch is.
- The check can be switched off in Settings, and with it off RoRoRo makes no such request.
- `docs/PRIVACY.md`, the listing's privacy paragraph, the author guide and the reviewer letter say what the app now does, in the same words.
- The click-only fallback (option A) is one constant away, and the run says what would make it the shipped shape.

## Out of scope
- A catalog on the Store build. Nothing here reads a curated list; the direct-download build keeps its catalog for the "Available" list only.
- Guessing an address for a plugin installed before this release. No address is derived from `updateFeed`, from a catalog entry or from a first-party id.
- Reading `updateFeed`. It is an atom feed address, optional, and carried by two of the five first-party plugins on the owner's PC.
- Ending a copy of a plugin that runs from outside RoRoRo's plugins folder. RoRoRo says another copy may be running; it does not go looking for it.
- A fresh install's order of steps (download, unpack, then consent). Only the update path changes.
- Automatic updates. Nothing is replaced without the click and the sheet.
- The release itself. This run ends at a spec and a list.

## Inferred
Each line is something the owner did not say.
- **Existing installs get no notice until they are installed once more by link.** The pasted address is not kept today (`PluginsViewModel.InstallAsync` clears it), so there is nothing to re-read. Their row says so. (from: the tree; the "no guessing" line above)
- **The address lives in `consent.dat`**, which is already DPAPI-encrypted, not in a new plain file. A pasted address can carry a secret in its query string; the install code already scrubs addresses from the log for that reason. (from: `PluginsViewModel.InstallAsync`'s log comment)
- **The check follows redirects**, https only, a few hops. GitHub's `releases/latest/download/` answers with redirects, and that is the address shape every first-party plugin is installed from. This is an exception to the anonymous-feed rule (`AllowAutoRedirect=false`) and gets its own row in the handler test with the reason. (from: `docs/store/plugins-catalog.json`; CLAUDE.md's rule and why it exists)
- **The notice is a header button, not a tray balloon.** The main window already has an "Update available" button for RoRoRo itself; `SignInToastTests` holds the tray balloon's callers at three and calls a fourth "a decision, not a convenience". (from: `MainViewModel.UpdateButton*`, CLAUDE.md)
- **Once a day is the schedule**, first read a minute after the main window is first shown, plus when the Plugins window opens. Never in a launch path. (from: the feeds rule; nothing about a plugin release needs faster)
- **The consent sheet on an update shows what was granted before as ticked, and anything new as new and unticked.** "The same consent sheet" was the ruling; pre-ticking is mine. (from: `ConsentStore.GrantAsync` replaces the grant list)
- **An update asks for consent before it replaces anything.** Today's update path (direct download only) skips the sheet entirely, and today's install path would delete the plugin's folder if the sheet were cancelled. (from: `PluginsViewModel.UpdatePluginAsync`, `InstallAsync`)
- **One mechanism for both builds.** The direct-download build's update state moves from the catalog to the pasted address too, so the Store build and the direct download behave the same. (from: `MarketplacePlan`)
- **The two defects ship in the same release** whether or not the check does. (from: the ruling's "ship regardless")

## Mode
Attended, spec only. Nothing is built and nothing is pushed without the owner's word. Unattended was not offered: the ask is a spec, and the design changes a sentence a Store reviewer certified.

## The policy read (2026-12-11)

Microsoft Store Policies, document version 7.20, effective 2026-10-22, read from the live page through a fetch on 2026-12-11. The text that bears on this:

- **10.2.2:** "Your product must not attempt to fundamentally change or extend its described functionality or introduce features or functionality that are in violation of Store Policies through any form of dynamic inclusion of code. Your product should not, for example, download a remote script and subsequently execute that script in a manner that is not consistent with the described functionality"
- **10.2.3:** "…your product must not offer to install secondary software that is not developed by you and does not enhance the functionality of your product."
- **10.1.5:** "Your product may, with user consent and after initial download of the primary product, enable acquisition of: … Add-ons or extensions, excluding non-Microsoft drivers or NT services, that enhance the functionality of the product."

What that says and does not say:

- Nothing in the text forbids reading a version number from an address the user gave. Reading a manifest includes no code. Installing a plugin with consent is what 10.1.5 describes.
- Nothing in the text blesses it either. What RoRoRo was certified on is its own sentence in the reviewer letter, restated in 1.22: "the app never polls for plugins or reads a curated list from a server." Option B keeps the second half and changes the first: the app still never looks for plugins the user did not install, and it now re-reads the manifest of one they did.
- So the risk is not the policy text. It is that a reviewer reads the changed sentence as a changed posture. That is why the ruling said its own small release, disclosed, with A as the fallback.

## Open questions for the owner

1. **Existing installs.** Recommendation: no guessing. A plugin installed before this release shows "No update address yet. Install it once more from its link and RoRoRo will tell you about updates." on its row. The alternative, deriving the address for first-party ids, puts a list of addresses in the Store binary, which is a catalog by another name.
2. **On by default?** Recommendation: on, with a switch in Settings ("Check installed plugins for updates"), and said plainly in the privacy page. Off by default makes the feature invisible to the people it is for. With it on, each installed plugin's host sees one request a day from the PC.
3. **Pre-ticked consent on an update.** Recommendation: yes. Capabilities granted before stay ticked; a capability the new version adds is marked new and starts unticked.
4. **Ask Microsoft first, or disclose and submit?** Recommendation: disclose and submit, as its own release with nothing else in it but the two defects, the paragraph at the top of the letter. If certification refuses it, the fallback is a one-constant change (the timer off, a "Check for updates" button in the Plugins window on) and a resubmission.
5. **The reviewer paragraph and the privacy sentence** are drafted in `design.md` > 8 and 9. They change words a reviewer has read before, so they need your eyes before anything is built on them.
6. **Which release.** Recommendation: 1.45.0.0, alone. Nothing else rides with it.

## The owner's answers (2026-12-11, 8:14 PM)

"Yes to all", given to the session's recommendations above, in the same message that said yes to merging #351 to #353, the known-issues push, the fetch test and this branch's push.

1. Existing installs: no guessing. The row asks for one reinstall from the plugin's link.
2. On by default, with the Settings switch, said plainly on the privacy page.
3. An update's consent sheet keeps the capabilities granted before ticked; one the new version adds starts unticked and is marked new.
4. Disclose and submit. The fallback is the one-constant change in `design.md`.
5. **Still open in substance.** "Yes" accepts that the paragraph and the sentence are drafted; it is not a read of their words. Both are written into the reviewer letter and `docs/PRIVACY.md` only after the owner has read the drafts in `design.md` > 8 and 9. List item 10 stays stop-class for that reason.
6. 1.45.0.0, alone, with the two defects.

**Not asked for, and not started:** building the list. Items 1 and 12 need the owner's word on their own (a dozen anonymous GitHub requests for item 1; item 12 as written).

## Scope addendum (2026-12-13): RequestInstall joins 1.45

The owner's word, 2026-12-13 7:45 PM: "yes, add it to the 1.45 scope with Now 3". That answer was to the session's recommendation to put the RPC from issue #362 into this release.

**This supersedes answer 6 above ("1.45.0.0, alone, with the two defects") and narrows answer 4's "nothing else in it".** 1.45 now carries Now 3, the two defects, and the `RequestInstall` RPC. The reasons given: both changes go through the same install path and the same consent sheet; the reviewer letter's changed plugin sentence is written once, for both; the plugin contract changes once.

Rulings on #362 that this run inherits:
- The library plugin is a plugin like the others. No Partner Center question first (the owner, 2026-12-13).
- The RPC ships in every build, the Store build included.
- The library plugin reads the catalog from the GitHub release (`releases/latest/download/plugins-catalog.json`). The host reads no catalog for it.

Still open:
- **7. What else rides 1.45: answered.** The owner, 2026-12-13 8:13 PM: "ride along". Main's unreleased work since 1.44 (#357 the store-damage set-aside, #347, the smoke lanes) and PR #360 once merged ship in 1.45 with Now 3 and RequestInstall. No 1.44.x first. The reviewer letter therefore covers more than plugins: the plugin paragraph stays first, and the rest follows it.
- The library plugin's own repo, name and spec are not part of this run. It ships after 1.45 is live.

## Question 5 answered (2026-12-13, 8:55 PM)

The owner read `design.md` sections 8, 9 and 13 on a review page and answered "approved". The privacy page changes, the listing sentence, the reviewer paragraph and the RequestInstall sentence go into the tree in those words. Items 9, 10 and 14 lose their question-5 hold. Item 10 keeps one step: the live policy page is read again on the day the letter is written.
