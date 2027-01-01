# RoRoRo v1.48.0.0: release notes

> **PREPARED 2027-01-01 on `docs/1.48-notes-letter`, NOT SHIPPED.** The owner asked for the release
> on 2027-01-01 ("Take it all"). He has not read this file. Everything below the `---` is the GitHub
> release's notes, held until the Store is live and he says so.
>
> **Built from PRs #360, #404, #405, #406 and #407**, merged 2026-12-29 to 2026-12-31 (Central time) on top of
> v1.47.0.0. #360 waited from 1.45 for the reviewer letter (see `reviewer-letter-1.48.0.0.md`). #403
> and the investigation commits are docs only.
>
> **What was seen live, and what is tests only.** The feedback form answered 200 on 2026-12-31 at
> about 18:38 and on 2027-01-01; the plugin page, the Discord invite and the YouTube link answered on
> 2027-01-01 (200, 301 and 303). `FeedbackUrlTests` pins the feedback address and
> `PluginsViewModelMarketplaceTests` pins when the Plugins link shows. Nobody has clicked the four
> links in a built package yet: the release smoke opens both pages but clicks no link.
>
> **Known issues were read against this diff, not carried over unread.** Shipped files changed since
> v1.47.0.0: the About page (three links and the feedback address), the Plugins page (the web link and
> the empty-state flags), `App.xaml.cs` (one constructor argument), and 4 new strings plus 2 reworded
> ones in 9 languages. Nothing touches a launch path, a store, the tray handoff, the sign-in reset or
> the client-log watch. Every entry in the 1.42.0 to 1.47 lists stands as published.

---

# RoRoRo v1.48.0.0

**Download:** [RORORO-win-Setup.exe](https://github.com/estevanhernandez-stack-ed/ROROROblox/releases/latest/download/RORORO-win-Setup.exe)

RoRoRo 1.48 is a small one: the About page now points you to help, a walkthrough and a feedback
form, and the Plugins page stops drawing its empty message over the plugin list.

## Short list, for the GitHub release

```
• New: the About page links to help on the 626Labs Discord, the Ur Task walkthrough on YouTube, and a form to send feedback to 626Labs.
• New, Microsoft Store edition: the Plugins page links to RoRoRo's plugin page on the web, where you can copy a plugin's install link.
• Fixed: with no plugins installed, "No plugins installed" no longer draws over the Available list.
• Still true: quit RoRoRo before updating from the Store (right-click the tray icon, then Quit).
• Nothing else moved. Accounts, themes, plugins, history and every other setting carry over untouched.
```

## New

**Help, a walkthrough and feedback, from the About page.** The Links list on the About page has three
more links:

- **Get help on the 626Labs Discord.** Ask there when something in RoRoRo does not work.
- **Watch the Ur Task walkthrough on YouTube.** How to record a macro once and play it on your alts.
- **Send feedback to 626Labs.** A short form on 626labs.dev. The link fills in RoRoRo and your version
  number for you, and nothing else. The form does not promise a reply; for a bug you want answered,
  open an issue.

**The Store edition's Plugins page links to the plugin page on the web.** The Microsoft Store edition
has no plugin list inside the app, so until now a Store user had to find plugins some other way. The
Plugins page now has a link under the Install from URL box to
[626labs.dev/rororo-plugins.html](https://626labs.dev/rororo-plugins.html). Copy a plugin's install
link there, paste it into Install from URL, and the consent sheet shows as before. The direct download
already lists plugins under Available, so it does not show this link.

## Fixed

**"No plugins installed" drew over the Available list** (direct download). With no plugin installed,
the message sat in the middle of the page on top of the plugins you could install. It now shows as a
line above Available when there are plugins to list, and in the middle of the page only when there is
nothing at all.

**Text.** "626Labs" is written without a space everywhere in the app. The Turkish walkthrough link
says "rehber videosu" (a guide video), not "tanıtım videosu" (a promotional one).

## Known issues

Everything in the [v1.42.0.0 list](https://github.com/estevanhernandez-stack-ed/ROROROblox/releases/tag/v1.42.0.0),
the [v1.42.1.0 list](https://github.com/estevanhernandez-stack-ed/ROROROblox/releases/tag/v1.42.1.0),
the [v1.42.2.0 list](https://github.com/estevanhernandez-stack-ed/ROROROblox/releases/tag/v1.42.2.0),
the [v1.43.0.0 list](https://github.com/estevanhernandez-stack-ed/ROROROblox/releases/tag/v1.43.0.0),
the [v1.43.1.0 list](https://github.com/estevanhernandez-stack-ed/ROROROblox/releases/tag/v1.43.1.0),
the [v1.44.0.0 list](https://github.com/estevanhernandez-stack-ed/ROROROblox/releases/tag/v1.44.0.0),
the [v1.45.0.0 list](https://github.com/estevanhernandez-stack-ed/ROROROblox/releases/tag/v1.45.0.0),
the [v1.46.0.0 list](https://github.com/estevanhernandez-stack-ed/ROROROblox/releases/tag/v1.46.0.0)
and the [v1.47.0.0 list](https://github.com/estevanhernandez-stack-ed/ROROROblox/releases/tag/v1.47.0.0)
still stands. Nothing new in 1.48.

## Compatibility

**No migration.** Your accounts, notes, history, plugins and settings carry over.

**Network:** RoRoRo makes no new request. The four new links open in your browser; RoRoRo does not
fetch them. The feedback link carries RoRoRo's version number in its address.

**Plugins:** the plugin contract is unchanged.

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

**Full Changelog**: https://github.com/estevanhernandez-stack-ed/ROROROblox/compare/v1.47.0.0...v1.48.0.0
