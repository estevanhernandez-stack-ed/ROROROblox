# Design: plugin update notices (option B)

The owner's ruling, the policy read and the open questions are in `brief.md`. What the tree holds today is in `evidence.md`. Section numbers here are what `list.md` cites.

## 1. The shape in one paragraph

When a plugin is installed by link, RoRoRo keeps that link, encrypted. Once a day it reads `manifest.json` from the same link, and nothing else. If the version there is newer than the installed one, the main window shows a button. The button opens the Plugins window, where the plugin's row offers Update. Update shows the consent sheet for the new version first; on a grant it downloads, verifies, swaps the folder and starts the plugin again. Until the click, nothing is downloaded but the manifest, and nothing is installed.

## 2. What is stored

- **The address, in `consent.dat`.** `ConsentRecord` gains `InstallSource` (nullable string): the address exactly as the installer used it, after the trailing slash is added. It is written when an install or an update is granted, from the address that install used. `consent.dat` is already DPAPI-encrypted for the Windows user, and a pasted address can carry a secret in its query string. A record read from an older file has no `InstallSource`; that is a plugin with no update address, not a damaged record.
- **`GrantAsync` and `SetAutostartAsync` keep `InstallSource`** when they rewrite a record. Revoke removes the record and the address with it. Uninstall removes both.
- **What the check learned, in `plugin-updates.json`** through `AppDataRoot.Combine`, plain JSON, no address in it. Per plugin id: `checkedAtUtc`, `seenVersion` (the newest version the address has named), `outcome` (`current`, `newer`, `needs-newer-rororo`, `unreachable`, `not-this-plugin`, `unreadable`). The store reads with `StoreShape`: good rows kept, bad rows dropped, one warning naming the file. A missing or unreadable file means "never checked", and the next check rewrites it.
- **Nothing else.** No list of plugins the user does not have. No address the user did not paste.

## 3. The check

**What it asks.** One `GET <InstallSource>manifest.json` per installed plugin that has an address. Never `manifest.sha256`, never `plugin.zip`.

**The client.** A named client of its own, `PluginUpdateCheck`:
- User-Agent `RORORO/<version>`. This is RoRoRo asking, not the installer.
- `UseCookies=false`.
- **Redirects are followed**, by the handler, at most five, and the check refuses an answer whose final address is not `https`. This is a stated exception to the anonymous-feed rule. The rule exists so a moved feed is seen and a third party's cookie is not kept; here the address is the user's own choice and GitHub's `latest/download` is a redirect by design. The exception gets its own test (`PluginUpdateCheck_PrimaryHandler_HasUseCookiesFalseAndFollowsHttpsOnly`) beside the anonymous-clients test, so it reads as a decision.
- A fifteen-second timeout. The body is read with a cap of 64 KB; a longer body is `unreadable`. `FeedBody` is internal to Core, so the capped read is done by a small reader in Core (`Core/Plugins/ManifestProbe`: address in, bytes or an outcome out) that the App calls. Core never parses the manifest; `PluginManifest.Parse` stays where it is.

**How an answer is read.**
- Parsed with `PluginManifest.Parse`. A parse failure is `unreadable`.
- The manifest's `id` must equal the installed plugin's id. Otherwise `not-this-plugin`, and no notice.
- Versions are compared with the lenient parse `MarketplacePlan` already has (moved to one shared helper). Newer than installed is `newer`. Equal or older is `current`.
- If the new manifest's `minHostVersion` is above this RoRoRo, the outcome is `needs-newer-rororo`: the row says so, and there is no Update button.
- Any failure (no network, a 404, a timeout) is `unreachable`. It is logged at Debug with the plugin id and the outcome, never the address. A failure never shows the user anything and never clears a notice already earned.

**When it runs.**
- First: sixty seconds after the main window is first shown.
- Then: once every twenty-four hours while RoRoRo runs, tray included, on the same kind of timer the known-issues refresh uses.
- Also: when the Plugins window opens, if the last check is older than ten minutes.
- One plugin at a time, a second apart. A plugin checked inside the last twenty-three hours is skipped by the timer.
- **Never** in a launch path, never awaited by startup, never before the window is first shown. `NoFeedInLaunchPathFenceTests` gets the check's type name in its scan list.
- **Off means off.** A setting, `CheckPluginUpdates`, default on. With it off no timer is armed, opening the Plugins window asks nothing, and a test asserts the client is never called.

## 4. The notice

- **A header button on the main window**, beside the app's own "Update available" button and built the same way: visible only when at least one installed plugin's outcome is `newer`. Label: "Plugin update" for one, "{0} plugin updates" for more (a plural family). Tooltip names them: "RoRoRo Ur Task 0.13.1 is out. You have 0.13.0." The click opens the Plugins window.
- **On the plugin's row**: the existing "Update available (0.13.0 → 0.13.1)" label and the existing Update button, now fed by `plugin-updates.json` on both builds.
- **A row with no address**: "No update address yet. Install it once more from its link and RoRoRo will tell you about updates." No button.
- **`needs-newer-rororo`**: "0.14.0 is out and needs RoRoRo 1.46 or newer."
- **No tray balloon and no alert.** The balloon's callers stay at three.
- The button is a ranked, named button (`ButtonRankFenceTests`, `AccessibleNamingFenceTests`); its colours are `DynamicResource` tokens.

## 5. The update

One path for both builds, and it is not today's `UpdatePluginAsync`.

1. **Read the manifest** from the stored address (the same reader as the check). If it is no longer newer, say so and stop.
2. **Show the consent sheet for the new manifest**, before anything is downloaded or touched. Capabilities granted to the installed version arrive ticked. A capability the new version adds is marked "New in this version" and arrives unticked. Cancel ends here: the installed version is untouched and still running.
3. **Download and verify** `manifest.sha256` and `plugin.zip` with the installer's client. A failure ends here with the installed version untouched.
4. **Unpack into a sibling folder** (`plugins\<id>.incoming`), with the installer's zip-slip and entrypoint checks. A failure deletes the sibling and ends here.
5. **Stop** what runs out of the plugin's folder (the hook the installer already has), **swap**: rename the old folder to `<id>.previous`, rename the sibling into place, delete `.previous`. If the second rename fails, the first is undone.
6. **Write consent** (the grant from step 2, `InstallSource` kept) and clear the plugin's `newer` outcome.
7. **Start it again** if it was running before, with launch reason `update`.

`PluginInstaller` gains the two halves this needs (`ReadManifestAsync`, and an install that takes a manifest already read and unpacks beside the target). A fresh install keeps its order of steps and its behaviour; only its unpack moves onto the same sibling-then-swap code, so a failed re-install by link also stops deleting a working plugin. `PluginRegistry.ScanAsync` ignores `.incoming` and `.previous` folders, and startup removes any left behind.

A copy of the plugin that runs from outside RoRoRo's plugins folder is not looked for and not ended. If it holds the plugin's single-instance mutex, the start in step 7 exits with code 0 at once, and section 6 says the right thing.

## 6. The two defects

- **Exit 0 right after starting is not a failure.** `ClosedAtStartup` leaves the "keeps stopping" count. Its banner is its own sentence: "{0} closed itself right after starting. Another copy of it may already be running. Close that one, then press Launch on its row." No Restart button on that banner, because pressing it repeats the same exit. The row's health line gains the same hint.
- **A banner with no Restart says where Launch is.** `Plugin_KeepsFailingBanner` and `Plugin_CouldNotStartBanner` each end with "Launch is on its row in the list."

Both ship in the same release whether or not the check does.

## 7. The fallback: click-only (option A)

One constant, `PluginUpdateCheckMode`, with two values.

- **`Scheduled`** is everything above.
- **`OnRequest`**: no timer, no read when the Plugins window opens, no header button. The Plugins window gains a "Check for updates" button that runs the same reader once over the installed plugins. Everything in sections 2, 5 and 6 is unchanged. The setting disappears (there is nothing to switch off).

What would make `OnRequest` the shipped shape: the owner's word before submission, or a certification report that names the scheduled read. Both modes are built and tested in this run so the change is a constant and a resubmission, not a second design.

## 8. What the privacy page says

`docs/PRIVACY.md` changes in three places, and the listing's privacy paragraph gets one sentence (nine languages, through the verifier).

- The hosts table's plugin row becomes: "Plugin-publisher addresses. When **you** paste a plugin's install link, RoRoRo fetches `manifest.json`, `manifest.sha256` and `plugin.zip` from it. *(v1.45+)* After that, about once a day while RoRoRo runs, it re-reads `manifest.json` from the same link, and nothing else, to see whether a newer version is out. It sends no account, no cookie and no identifier beyond the address any web request carries. A switch in Settings, **Check installed plugins for updates**, turns the daily read off. Nothing is downloaded or installed until you click Update and answer the consent sheet."
- The stored-data table's `consent.dat` row adds "and the link each plugin was installed from". A new row for `plugin-updates.json`: "When each installed plugin was last checked and the newest version seen. No link. Plain."
- Under Plugins, "never auto-fetches plugins, never polls a curated list" becomes "never fetches a plugin you did not install, never reads a curated list, and never installs or updates anything without your click".

The listing sentence: "If you install a plugin, RoRoRo checks that plugin's own link about once a day for a newer version; you can turn that off, and nothing updates without your click."

## 9. The reviewer paragraph (draft, for the top of the letter)

> WHAT CHANGED IN PLUGINS, AND WHAT DID NOT (POLICY 10.2.2)
>
> One sentence in our earlier letters changes with this version, so we are stating it first.
>
> Before: the app never contacted a plugin's address after the user installed it.
>
> Now: for a plugin the user has already installed by pasting its link, the app re-reads that plugin's manifest.json from the same link about once a day, and shows "Plugin update" in its main window when the version there is newer. That is the whole change. The manifest is a small JSON file; no code is fetched. Nothing is downloaded beyond it and nothing is installed until the user clicks Update, and the update shows the same consent sheet as an install, before any file is replaced. A switch in Settings turns the daily read off.
>
> Unchanged: the Store edition ships no plugin catalog and no discovery surface. It never reads a curated list from a server and never contacts an address the user did not paste. Plugins are separate programs the user chooses, verified against the author's SHA-256 before extraction, run out-of-process, and limited to the capabilities the user grants.
>
> To see it: Plugins > paste a plugin's link > Install. The daily read needs a newer release at that link to show anything; the manifest request is visible in any network trace as a GET of manifest.json from the pasted address.

The words "polls" and "auto-fetch" are not softened and not hidden. The letter says what the app now does in the first paragraph the reviewer reads.

## 10. Other documents

- `docs/plugins/AUTHOR_GUIDE.md`: what an author must do to have updates noticed (publish at an address that follows the newest release, keep `manifest.json` at it, raise `version`); that `updateFeed` is still unread by RoRoRo; that a second copy should exit 0 and what RoRoRo now says when it does.
- `PluginInstaller`'s header comment: installs stay user-initiated; the manifest read is the one request RoRoRo makes on its own, and it names where that is.
- `docs/features.md`, `docs/architecture.md` (the check's place in startup order: armed after the window is first shown), `docs/decisions.md`, CLAUDE.md (the redirect exception, the consent-before-replace rule).

## 11. Tests and fences that move

| Fence or suite | Why it moves |
|---|---|
| `TypedHttpClientRegistrationTests` | the new client: cookies off, redirects on and held to https, with the reason |
| `NoFeedInLaunchPathFenceTests` | the check's type joins the scan; a positive control on the timer body |
| `StoreWrongShapeTests`, `StoreSalvageTests` | `plugin-updates.json` |
| `AppDataRootPathPinTests.SiteTable` | the new file's site |
| `SettingsReachabilityTests`, the four `IAppSettings` fakes | `CheckPluginUpdates` |
| `CultureKeyParityFenceTests`, the translation verifier | the new strings, eight cultures |
| `ButtonRankFenceTests`, `AccessibleNamingFenceTests` | the header button |
| `MarketplacePlanTests`, `PluginsViewModelMarketplaceTests` | update state from the stored address, on both builds |
| `PluginInstallerTests` | manifest-only read; unpack beside and swap; a failed unpack leaves the old version |
| `PluginsViewModelLaunchConsentTests` | consent before replace; cancel leaves the plugin running; pre-ticked and new capabilities |
| `PluginHealthTests` | exit 0 at startup leaves the count; the two banner sentences |
| `ConsentStore` tests | `InstallSource` kept across grant, autostart and an older file |
| `docs/ui-coverage.json`, `docs/ui-routes.json` | the header button is a new control on a routed page; no new window |
| `tools/SmokeSeed`, `smoke-release.ps1` | the seeded profile gains a made-up installed plugin and a `plugin-updates.json` row that says `newer`, so the release smoke shows the header button on the built package with the network cut. That shows the notice, not the check: the check needs an https address, and the smoke's cut refuses every request. No Roblox event is involved, so this release needs no rehearsal file and its packet says so. |

## 12. What this design does not know

- Whether certification accepts the changed sentence. The fallback exists for that.
- Whether once a day from every install is noticeable to GitHub's rate limits for unauthenticated asset requests. One request per plugin per day per PC is small; it is not measured.
- Whether authors outside 626 Labs publish at an address that follows the newest release. One who pastes a versioned address gets no notices, and nothing in RoRoRo can tell the two apart.

## 13. RequestInstall (issue #362, added 2026-12-13)

> **Corrected 2026-12-14 (the owner's ruling):** step 3's order is replaced by the update path's order. The host reads `manifest.json`, checks the id and the host version, shows the consent sheet, and downloads, verifies and unpacks only after the click. A decline fetches nothing past the manifest and leaves nothing on disk. The rest of this section stands.

A plugin hands the host one install link. The host does everything else, through the same path as a link the user pastes. This exists so a library plugin can show the catalog in its own window and still never install anything itself.

**The contract.** One new RPC in `plugin_contract.proto`: `rpc RequestInstall(InstallRequest) returns (InstallResult);`. `InstallRequest` holds `url` (string). `InstallResult` holds `outcome` (`installed`, `declined`, `already-installed`, `needs-newer-rororo`, `failed`) and `detail` (a short reason, no address). It is additive: the wire `contract_version` stays "1.0", as with the theming RPCs, and the PluginContract NuGet package takes a minor bump.

**The capability.** `PluginCapability.HostCommandsRequestInstall = "host.commands.request-install"`. Its consent-sheet line, in nine languages: "Ask RoRoRo to install other plugins. RoRoRo shows you its own consent sheet for each one, and nothing installs without your click."

**What the host does with a call.**
1. Checks the capability (`RpcMethodCapabilityMap`; absence is denial, as for every RPC).
2. Refuses a second request while one is open, from any plugin: `failed`, "another install is waiting for you".
3. Brings the Plugins window forward and runs the pasted-link install with `url`: download, SHA-256 check, manifest read, then the consent sheet. The sheet names the plugin that asked ("Requested by RoRoRo Library").
4. Answers when the person has answered the sheet, or when the install fails. Never before.
5. Stores `url` as the new plugin's `InstallSource` (section 2), the same as a pasted link. So a plugin installed this way gets update notices.

**What the host never does on this path.** Install without the sheet. Pre-tick the new plugin's capabilities. Take a list. Install an update by this route (an installed id answers `already-installed`; updates go through section 5). Log the address.

**Older hosts.** The library plugin's manifest sets `minHostVersion` to 1.45.0.0, so a host before 1.45 refuses to install it at all. If the call still reaches a host without the RPC, the plugin reads `Unimplemented` and tells the user to update RoRoRo.

**Repo rules it meets** (CLAUDE.md): an `RpcMethodCapabilityMap` entry, a `PluginCapability` entry, a `PluginHostService` override, a provider interface as an optional ctor parameter so the two test construction sites compile, and coverage from `RpcMethodCapabilityMapTests` and the harness's `CapabilityMap_CoversEveryHostMethod`.

**Store words.** The reviewer paragraph (section 9) gains one sentence under "Now": "A plugin the user has installed and granted the right to can ask the app to install another plugin by its link; the app then shows its own consent sheet for that plugin, and nothing installs without the user's click." `docs/PRIVACY.md` gains the same sentence under Plugins. Both wait on question 5 with the rest of sections 8 and 9.
