# RoRoRo v1.45.0.0: release notes

> **SHIPPED 2026-12-15.** Store live after the owner's publish click (about 13:10 CST); GitHub
> release published as Latest at 13:27 CST on his word ("yes publish it and set Latest"), with
> everything below the `---` as its notes. Record: `submission-packet-1.45.0.0.md`, "Shipped".
> Prepared 2026-12-14 on `release/1.45.0.0`, after the owner asked for the Store submission ("Start
> the RoRoRo 1.45 Store submission. You have my explicit approval.").
>
> **Built by the 1.45 Cart run** (`docs/cart-runs/2026-12-11-plugin-update-notices/`, design and
> list; run report in the scratch worktree): PR #363, merged `28fdf234`. The letter corrections are
> PR #364, merged `7e3fbfa6`. The owner's three rulings on 2026-12-14: the Plugins-window read stays
> and is disclosed; refusing an install address with a query string moves to 1.46; PR #360 (the web
> plugin page link) waits for 1.46.
>
> **What is tests only: all of the update behaviour.** No plugin with a newer release was updated
> through a built package. The suite covers the check, the header button, the consent sheet before
> the download, the swap and its roll-back, and the request order (the sheet before any download,
> measured by the request count in `PluginInstallRequestTests`). The release smoke starts the built
> package and walks its surfaces with the network cut; it does not perform an update.
>
> **Known issues were read against this diff, not carried over unread.** Shipped files changed
> since v1.44.0.0: the plugin installer, its consent sheet and Plugins window, a new update scheduler
> and store, the main window's header, the settings page, the plugin host's contract (one RPC), the
> eight store classes that now set a damaged file aside, and the resource files. Nothing touches the
> launch path, the tray handoff, the sign-in reset or the client-log reader. Every entry in the
> 1.42.0 to 1.44 lists stands as published.

---

# RoRoRo v1.45.0.0

**Download:** [RORORO-win-Setup.exe](https://github.com/estevanhernandez-stack-ed/ROROROblox/releases/latest/download/RORORO-win-Setup.exe)

RoRoRo 1.45 tells you when a plugin you installed has a newer version, and updates it only after you
say yes on the same consent sheet an install shows.

## Short list, for the GitHub release and the Discord post

```
• New: when a plugin you installed from a link has a newer version, a "Plugin update" button shows in the main window. The update asks for your consent first, like an install. If anything fails, the old version stays.
• New: a plugin you allowed to can ask RoRoRo to install another plugin. RoRoRo shows its own consent sheet, and nothing installs without your click.
• New: if RoRoRo cannot read all of one of its own files, it keeps the rows it could read and sets the file aside instead of saving over it.
• Fixed: a plugin that closes itself right after it starts is no longer shown as a crash.
• Still true: quit RoRoRo before updating from the Store (right-click the tray icon, then Quit).
• Nothing else moved. Accounts, themes, plugins, history and every other setting carry over untouched.
```

## New

**Plugin updates.** For each plugin you installed by pasting its link, RoRoRo re-reads that plugin's
`manifest.json` from the same link about once a day while it runs. Opening the Plugins window also
checks, if the last check was more than 10 minutes ago. When a newer version is out, a **Plugin
update** button shows in the main window, and the plugin's row in the Plugins window gets an
**Update** button.

Clicking Update shows the consent sheet for the new version before anything is downloaded.
Capabilities you granted before arrive ticked. New ones arrive unticked and marked "New in this
version". RoRoRo unpacks the new files beside the old ones and swaps them only when that worked. If
any step fails, the old version stays.

The check sends no account, no cookie and nothing about you. To turn it off, clear **Check installed
plugins for updates** in Settings. With it off, nothing is read, not even when you open the Plugins
window.

**A plugin installed before 1.45 is not checked.** RoRoRo did not keep the link it came from. Its row
says so. Install it once more from its link, and RoRoRo checks it from then on.

**A plugin can ask to install another plugin.** A plugin you granted that right can hand RoRoRo a
plugin's link. RoRoRo reads that plugin's manifest, then shows its own consent sheet with
"Requested by" and the asking plugin's name. Nothing is downloaded or installed until you click
Install. Cancel, and nothing is left on your PC.

**A damaged file is set aside, not saved over.** If RoRoRo cannot read all of one of its own files
(favorites, private servers, history, session stats, streamer names, settings or plugin consent),
it keeps every row it could read, renames the file to `<name>.corrupt-<time>`, and then saves. Before,
the next save replaced the damaged file and anything left in it was gone. RoRoRo never reads or
deletes the renamed copy. Delete it yourself once you no longer want it.

## Fixed

**A plugin that closes itself is not a crash.** A plugin that exits normally within 10 seconds of
starting is usually a second copy finding the first one already running. Its row now says it closed
itself and that another copy may be running, instead of showing a crash. Banners with no Restart
button now say where Launch is.

## Known issues

Everything in the [v1.42.0.0 list](https://github.com/estevanhernandez-stack-ed/ROROROblox/releases/tag/v1.42.0.0),
the [v1.42.1.0 list](https://github.com/estevanhernandez-stack-ed/ROROROblox/releases/tag/v1.42.1.0),
the [v1.42.2.0 list](https://github.com/estevanhernandez-stack-ed/ROROROblox/releases/tag/v1.42.2.0),
the [v1.43.0.0 list](https://github.com/estevanhernandez-stack-ed/ROROROblox/releases/tag/v1.43.0.0),
the [v1.43.1.0 list](https://github.com/estevanhernandez-stack-ed/ROROROblox/releases/tag/v1.43.1.0)
and the [v1.44.0.0 list](https://github.com/estevanhernandez-stack-ed/ROROROblox/releases/tag/v1.44.0.0)
still stands.

**New in 1.45**

**No real plugin update has run through this version yet.** It was tested in the suite against
made-up plugins. The first plugin release after 1.45 is the first real one. If the button does not
show, or an update does not finish, open an issue.

**Plugins installed before 1.45 need one reinstall** from their link before they are checked.

**An install link with a query string** (the part after `?`) does not install correctly. That was
already true before 1.45, and the fix is planned for 1.46. Links from a GitHub release page do not
have one.

## Compatibility

**No migration.** Your accounts, notes, history, plugins and settings carry over.

**Network:** no new host of RoRoRo's own. The update check reads `manifest.json` from the link each
plugin was installed from, and nothing else.

**New on your PC:** `plugin-updates.json` in RoRoRo's folder (when each plugin was last checked, and
the newest version seen; no link). `consent.dat` keeps each plugin's install link, encrypted. A
damaged file is kept as `<name>.corrupt-<time>` beside it.

**Plugins:** the plugin contract gains one call, RequestInstall, behind one new capability that you
grant on the consent sheet. Existing plugins keep working unchanged.

**Updating from the Store:** quit RoRoRo first (right-click the tray icon, then Quit). An update that
lands while RoRoRo is running can fail to install.

## Other channels

Also on the [Microsoft Store](https://apps.microsoft.com/detail/9NMJCS390KWB). The Store build
updates itself through the Store.

A signed sideload MSIX ships with each release for anyone who prefers it. The dev certificate did not
rotate this release, so nobody needs to re-import anything.

**If you only ever installed from the Store,** your saved accounts and settings live inside the app's
own package folder, and uninstalling RoRoRo removes them. If you've ever run the direct download on
that PC, they live in `%LOCALAPPDATA%\ROROROblox` and survive an uninstall. The privacy policy
explains how to tell which one you have.

## Issues, ideas

[Open an issue](https://github.com/estevanhernandez-stack-ed/ROROROblox/issues): bugs, requests,
anything that reads wrong. [Privacy policy](https://github.com/estevanhernandez-stack-ed/ROROROblox/blob/main/docs/PRIVACY.md).

**Full Changelog**: https://github.com/estevanhernandez-stack-ed/ROROROblox/compare/v1.44.0.0...v1.45.0.0
