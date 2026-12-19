# RoRoRo v1.46.0.0: release notes

> **PREPARED 2026-12-18 on `release/1.46.0.0`, NOT SHIPPED.** The owner asked for the release through
> the Store submission on 2026-12-18 ("go through store submission"). He has not read this file.
> Everything below the `---` is the GitHub release's notes, held until the Store is live and he says so.
>
> **Built from PRs #379 to #389**, all merged 2026-12-18 on top of v1.45.0.0. No Cart run: each was a
> single dashboard task or a ruling made the same day.
>
> **What is tests only.** The desktop default for drop and check alerts, the private-server rule and
> the log excerpts were not seen on a real Roblox event through a built package. The release smoke
> starts the built package and walks its surfaces with the network cut; it raises no Roblox event.
> `join-game-instance` stays unsampled: an excerpt from a real refusal is the first sample.
>
> **Known issues were read against this diff, not carried over unread.** Shipped files changed since
> v1.45.0.0: the alert router and its settings, the plugin installer's pasted-link path, the plugin
> host (three RPCs, one capability), the client-log reader and a new excerpt writer, the Store update
> probe's log line, the support bundle's redactor, the Follow badge's colour on an expired row, and the
> save path of every JSON store (a retried move). Nothing touches the launch path, the tray handoff or
> the sign-in reset. The 1.45 known issue about install links with a query string is closed by #383;
> every other entry in the 1.42.0 to 1.45 lists stands as published.

---

# RoRoRo v1.46.0.0

**Download:** [RORORO-win-Setup.exe](https://github.com/estevanhernandez-stack-ed/ROROROblox/releases/latest/download/RORORO-win-Setup.exe)

RoRoRo 1.46 sends drop and check alerts to your desktop even if you never set alerts up, and asks
before it downloads a plugin from a pasted link.

## Short list, for the GitHub release and the Discord post

```
• New: when an account drops out of a game or stops at a human check, RoRoRo shows a desktop notification, even if you never set up alerts. Change it or turn it off in Alerts.
• Changed: pasting a plugin's link shows the consent sheet before anything downloads. A link with a ? or # in it is refused with a message.
• Changed: a refused private-server join counts as a human check only when Roblox marks it as one.
• New: when Roblox refuses a join in a way RoRoRo does not know yet, RoRoRo keeps a short copy of that part of Roblox's log on your PC, with sign-in values removed.
• Fixed: a save that met a file held by another program could fail. RoRoRo now tries again for about a second.
• Fixed: the Follow badge is readable on an expired account.
• Still true: quit RoRoRo before updating from the Store (right-click the tray icon, then Quit).
• Nothing else moved. Accounts, themes, plugins, history and every other setting carry over untouched.
```

## New

**Drop and check alerts reach your desktop by default.** Until now an alert that nobody had routed
went nowhere. Now, when an account drops out of a game, or Roblox stops it at a human check, RoRoRo
shows a desktop notification unless you chose something else. If you already picked where these
alerts go, your choice stays. If you unticked every box, they stay off. Memory warnings are still off
until you turn them on. The Alerts page's status line now reads "Desktop only" on a new install, and
a line in RoRoRo's log says why an alert went nowhere (muted, inside the quiet period, or no
destination).

**A copy of an unknown refusal, kept on your PC.** RoRoRo reads Roblox's own client log to say why a
launch did not land. When Roblox refuses a join in a way RoRoRo has no sample of yet, RoRoRo now keeps
that refused line and 20 lines on each side in `client-log-samples\` in RoRoRo's folder. Cookie and
sign-in ticket values are removed before the copy is written. It keeps at most 10 copies and none
older than 30 days. Nothing is sent anywhere, and the copy is not in the support bundle. Roblox's own
log is never changed. The copy holds Roblox user ids, place ids and server ids, so share it only with
someone you trust. It exists so that a future version can recognise that refusal.

**Plugins can read RoRoRo's language and the installed-plugins list.** The plugin contract gains
three calls. A plugin can read RoRoRo's UI language, and follow it when you change it in Settings. A
plugin you grant the new "See which plugins you have installed" right can read each installed
plugin's id and version, and nothing else about them.

## Changed

**A pasted plugin link asks first.** Installing a plugin by pasting its link now reads the plugin's
manifest, shows the consent sheet, and downloads only after you click Install. If the plugin needs a
newer RoRoRo, you see that before the sheet. Cancel, and nothing past the manifest is fetched.

**A link with a `?` or `#` in it is refused.** RoRoRo shows a message and leaves the link in the box
for you to edit. Before, such a link did not install correctly. Links from a GitHub release page have
neither.

**A refused private-server join is a human check only when Roblox says so.** A 403 on a private-server
join now holds the account, and raises a check alert, only when Roblox marks it as a challenge or
shows a check page within a minute. A refusal without that mark, such as having no access to the
server, holds nothing.

## Fixed

**A save could fail when another program held the file.** Every RoRoRo file save now tries its last
step again, up to 8 times over about a second, when another program has the file open. Saved accounts
keep their own, older safeguard.

**The Follow badge on an expired account was hard to read.** Its cyan text measured 3.54:1 under the
Magenta Heat theme. On an expired row it is now white, like the other badges there.

**The support bundle now removes a sign-in cookie by its shape**, not only when the line names it.
No version of RoRoRo has logged one; this is a second guard.

## Known issues

Everything in the [v1.42.0.0 list](https://github.com/estevanhernandez-stack-ed/ROROROblox/releases/tag/v1.42.0.0),
the [v1.42.1.0 list](https://github.com/estevanhernandez-stack-ed/ROROROblox/releases/tag/v1.42.1.0),
the [v1.42.2.0 list](https://github.com/estevanhernandez-stack-ed/ROROROblox/releases/tag/v1.42.2.0),
the [v1.43.0.0 list](https://github.com/estevanhernandez-stack-ed/ROROROblox/releases/tag/v1.43.0.0),
the [v1.43.1.0 list](https://github.com/estevanhernandez-stack-ed/ROROROblox/releases/tag/v1.43.1.0),
the [v1.44.0.0 list](https://github.com/estevanhernandez-stack-ed/ROROROblox/releases/tag/v1.44.0.0)
and the [v1.45.0.0 list](https://github.com/estevanhernandez-stack-ed/ROROROblox/releases/tag/v1.45.0.0)
still stands, except the install link with a query string, which 1.46 refuses with a message.

**New in 1.46**

**A refused join to a specific server shows nothing yet.** Joining one named server
(`join-game-instance`) has no sample, so a refusal there is kept as a log copy and shown nowhere. The
first copy from a real refusal is how a later version learns it.

**A refusal in the last minute before you quit RoRoRo keeps no copy.** RoRoRo waits about a minute
before it copies the log. Roblox keeps its own log for about three days.

## Compatibility

**No migration.** Your accounts, notes, history, plugins and settings carry over. If you never chose
where drop and check alerts go, they now go to your desktop.

**Network:** no new host. Nothing new is sent anywhere.

**New on your PC:** `client-log-samples\` in RoRoRo's folder, up to 10 short text files, each removed
after 30 days.

**Plugins:** the plugin contract (NuGet 0.16.0) gains three calls and one capability. Existing
plugins keep working unchanged.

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

**Full Changelog**: https://github.com/estevanhernandez-stack-ed/ROROROblox/compare/v1.45.0.0...v1.46.0.0
