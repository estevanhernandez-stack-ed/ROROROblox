# Evidence: what the tree holds today

Read from `origin/main` at `160be047` on 2026-12-11. File paths are under `src/ROROROblox.App/Plugins/` unless they say otherwise. Nothing here was run; these are source reads, and item 1 of the list turns the ones a design rests on into measured lines.

## The install path

- **`PluginInstaller.InstallAsync(baseUrl, requireCapabilities)`** refuses anything but `https://`, then reads `manifest.json`, checks `minHostVersion`, reads `manifest.sha256` and `plugin.zip`, compares the hash, calls a stop hook for anything running out of the plugin's folder, **deletes the folder**, unpacks into it, and checks the entrypoint exists. A failed unpack deletes the folder. Its header comment says: "User-initiated only … never from auto-discovery or background polling. Store-policy 10.2.2 clean."
- **Its HTTP client** is a named client registered in `App.xaml.cs` (about line 1626): User-Agent `ROROROblox-PluginInstaller/<version>`, a ten-minute timeout, and no primary handler of its own, so it follows redirects and keeps a cookie container. It has to follow redirects: `releases/latest/download/` on GitHub is a redirect.
- **`PluginsViewModel.InstallAsync`** calls the installer, then shows the consent sheet. A cancelled sheet deletes the just-unpacked folder. On a grant it writes `consent.dat`, reloads, and starts the plugin. **It then clears the pasted address** (`InstallUrlInput = string.Empty`). The address is stored nowhere. The log line for a failed install replaces every address with `<url>`, with a comment that a signed address carries a secret.
- **`ConsentStore`** is `consent.dat`, DPAPI-encrypted for the Windows user. A record is `PluginId`, `GrantedCapabilities`, `AutostartEnabled`. `GrantAsync` replaces the capability list and keeps autostart.
- **`PluginRegistry.ScanAsync`** lists one plugin per folder that holds a parseable `manifest.json`.

## The update state that already exists

- **`MarketplacePlan.Build`** joins installed plugins with a catalog and marks `UpdateAvailable(from, to)` when the catalog's `latestVersion` parses newer. Its version parse is lenient (a `-beta` tail is dropped, three parts and four compare equal).
- **`PluginsViewModel.MarketplaceEnabled`** is `!IsPackaged`. The catalog is fetched only then, from `…/ROROROblox/releases/latest/download/plugins-catalog.json`, on opening the Plugins window. The Store build never fetches it and so never shows an update.
- **`UpdatePluginAsync`** calls the installer with the catalog's `installUrl` and restarts the plugin if it was running. **It shows no consent sheet.** A new version that declares a new capability is installed without the user seeing it; the capability stays ungranted, so the host refuses those calls, but nothing tells the user why.
- **`PluginManifest.UpdateFeed`** is parsed and read by nothing. The author guide describes it as an optional GitHub Releases atom feed for the plugin's own update flow. On the owner's PC two of five installed first-party plugins carry it.
- **Every first-party plugin's install address** in `docs/store/plugins-catalog.json` has the shape `https://github.com/<owner>/<repo>/releases/latest/download/`, an address that follows the newest release.

## The two defects from 2026-11-26

- **A second copy reported as a crash loop.** `PluginProcessExit.Kind` already tells exit 0 inside ten seconds apart (`ClosedAtStartup`, "the plugin declined to run (often a second copy)") and the row's health line already reads "Closed itself right after starting." But `PluginsViewModel.OnPluginExited` counts `ClosedAtStartup` with the crashes, and three inside a minute raise `Plugin_KeepsFailingBanner`: "{0} keeps stopping as it starts. Restarting won't fix it: send your RoRoRo log to 626 Labs." Below three, the banner is `Plugin_StoppedClickRestart`: "{0} stopped -- click to restart." Neither says another copy may be running.
- **A banner that retires Restart says nothing about Launch.** `Plugin_KeepsFailingBanner` and `Plugin_CouldNotStartBanner` clear `_bannerPluginId`, which hides Restart. Neither names the Launch button on the plugin's row.

## What the app has told the reviewer and the user

- **Reviewer letter 1.22** (the last to restate it): "The Store edition ships no plugin catalog and no discovery surface; the app never polls for plugins or reads a curated list from a server. Plugin install is user-initiated: the user brings a release URL from outside the app, pastes it into the Plugins window, and clicks Install."
- **`docs/PRIVACY.md`**, the hosts table: "Plugin-publisher URLs: Only when **you** paste a plugin install URL … Never auto-fetched." And under Plugins: "The Microsoft Store edition never auto-fetches plugins, never polls a curated list, and never bundles plugin code in its own MSIX."

## Rules in CLAUDE.md a design here touches

- A new anonymous HTTP client takes the `UseCookies=false`, `AllowAutoRedirect=false` handler and a row in `AnonymousClients_PrimaryHandler_HasUseCookiesFalseAndNoRedirects`. A feed body is read through `Core/Feeds/FeedBody` with a cap. (`FeedBody` is internal to Core, and Core's internals are visible to the tests only.)
- No launch path awaits a feed (`NoFeedInLaunchPathFenceTests`).
- Every data path goes through `AppDataRoot`; a JSON store checks its shape (`StoreWrongShapeTests`, `StoreSalvageTests`).
- A new setting is a `SettingsBlob` parameter, an `IAppSettings` member, four private fakes and a reachable control (`SettingsReachabilityTests`).
- New strings go into `docs/store/translations/ui-<culture>.json` for eight cultures and through `gen-culture-resx.py`; the translation verifier runs on the delta before a tag.
- The tray balloon's callers are held at three (`SignInToastTests`).
- User-Agent is `RORORO/<version>`; the installer's is `ROROROblox-PluginInstaller/<version>`.

## Not known

- Whether GitHub's `releases/latest/download/manifest.json` answers a conditional request (`If-None-Match`) in a way worth using. Item 1 measures it.
- How many hops that address takes today, and the size of a real manifest.
- Whether a Store reviewer treats the changed sentence as a changed posture. Only a submission answers it.
