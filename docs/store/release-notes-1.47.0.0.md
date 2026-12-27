# RoRoRo v1.47.0.0: release notes

> **PREPARED 2026-12-27 on `docs/1.47-notes-letter`, NOT SHIPPED.** The owner asked for these notes on
> 2026-12-27. He has not read this file. Everything below the `---` is the GitHub release's notes, held
> until the Store is live and he says so.
>
> **Built from PRs #393 to #399**, all merged 2026-12-25 to 2026-12-27 on top of v1.46.0.0. The launch
> warning came from the Cart run `docs/cart-runs/2026-12-25-launch-warning/`; #394, #395 and #396 are a
> bug bash of #359, #358 and #260; #397 to #399 are translations and copy.
>
> **What was seen live, and what is tests only.** On 2026-12-26 a dev build of main `b14d3bbe`, on the
> owner's real accounts, met a real one-window state twice: Roblox started outside RoRoRo held the lock.
> A single launch's warning closed Roblox and launched the account; a batch of 3 cut to one account
> with the batch line. The same run proved the client-log watch on a real human check (1.44's owed
> item 11). Not seen live: Retry, Turn it on, an automatic launch held, Recycle asking, and both
> streamer fixes. The release smoke cannot open the warning, because only a real Roblox client can
> hold the lock (`docs/ui-coverage.json`). Nothing here was seen through a built package.
>
> **Known issues were read against this diff, not carried over unread.** Shipped files changed since
> v1.46.0.0: the launch paths in `MainViewModel` (one rule, `OneWindowRule`, decides go, ask or refuse
> for every launch), a new warning window, the name-holder probe in `MutexHolder`, the contested-lock
> watcher, the plugin launch adapter (one new reason code), the streamer alias picker, and 17 new
> strings plus 3 reworded ones in 9 languages. Nothing touches the tray handoff, the sign-in reset, the
> client-log watch or any store's save path. Every entry in the 1.42.0 to 1.46 lists stands as
> published.

---

# RoRoRo v1.47.0.0

**Download:** [RORORO-win-Setup.exe](https://github.com/estevanhernandez-stack-ed/ROROROblox/releases/latest/download/RORORO-win-Setup.exe)

RoRoRo 1.47 tells you when only one Roblox window can open, and what it can do about it, before a
launch takes over the game you already have open.

## Short list, for the GitHub release

```
• New: when Multi-Instance is off, or Roblox is holding the multi-instance lock, a launch shows a warning that says why. From there RoRoRo can close Roblox for you, check again, turn Multi-Instance back on, or launch anyway.
• New: launching several accounts asks once. Launch anyway opens one account and tells you how many were left out.
• Changed: while only one window can open, auto-rejoin waits and tries again later, and a plugin's launch is refused. The account's row says why.
• Changed: in that state, Recycle asks before it stops anything.
• Fixed: turning on streamer mode now hides account names that were already on screen.
• Fixed: two accounts could get the same streamer alias. A repeated alias now takes a number.
• Still true: quit RoRoRo before updating from the Store (right-click the tray icon, then Quit).
• Nothing else moved. Accounts, themes, plugins, history and every other setting carry over untouched.
```

## New

**A warning before a launch that cannot open a second window.** RoRoRo runs several Roblox windows by
holding a name that Roblox's own client also wants. When Roblox gets it first (a game started outside
RoRoRo, or Roblox running hidden in the system tray), when RoRoRo lost the lock, or when you turned
Multi-Instance off, only one Roblox window can open. Until now a launch in that state went ahead, and
Roblox put it in the window that was already open. Now a launch you click shows a warning that says
which of the three it is, with these choices:

- **Close Roblox for me** (Roblox holds the lock, or it was lost). RoRoRo asks first if a game window
  is open, closes Roblox, takes the lock back and launches the account.
- **Retry** (the same two cases). For when you closed Roblox yourself.
- **Turn it on** (you turned Multi-Instance off). RoRoRo takes the lock and launches the account.
- **Launch anyway.** The launch goes ahead in the one window.
- **Cancel.** Nothing starts.

The warning shows only when a game window is open. With no game open, a launch goes ahead as before.

**A batch is asked once.** Launch multiple and Squad Launch run the check once, after the accounts are
chosen and before the first launch. Launch anyway opens the first account the batch would have
launched, and the status line names it and counts the rest. Cancel launches none.

## Changed

**Automatic launches never take over an open game.** While only one window can open, auto-rejoin
leaves the dropped client alone and tries again on a later check. A plugin's launch is refused before
any client starts, with the reason `multi-instance-off`. The relaunch after an automatic sign-in reset
is dropped. Each held account's row says why it did not launch. The launch-the-main-account-at-startup
setting is refused the same way instead of asking.

**Recycle asks first.** In the one-window state, Recycle shows the warning before it stops the
account's client. Cancel stops nothing and launches nothing.

**The lock banner shows only when Roblox holds the lock.** Another multi-instance tool that holds the
name shares it, and several windows still open, so RoRoRo no longer warns about it. The banner and the
startup notice now say Roblox may be open in a game or hidden in your system tray, and that until the
lock is back only one account can be in a game.

## Fixed

**Turning on streamer mode left real names on screen** (#359). The status line ("Added …") and some
lines about Roblox were written with account names before the switch, and stayed. Turning streamer
mode on now clears the status line and redraws the others with aliases. The "signed in as a different
account" notice also masks that account's name.

**Two accounts could get the same streamer alias** (#358). With a long friends list the alias pool ran
out and handed out the same name again, starting from the same place on every launch. A repeated alias
now takes a number, such as "CaptainNoodle 2". Aliases already saved as duplicates stay until you
reroll all identities in Settings.

## Known issues

Everything in the [v1.42.0.0 list](https://github.com/estevanhernandez-stack-ed/ROROROblox/releases/tag/v1.42.0.0),
the [v1.42.1.0 list](https://github.com/estevanhernandez-stack-ed/ROROROblox/releases/tag/v1.42.1.0),
the [v1.42.2.0 list](https://github.com/estevanhernandez-stack-ed/ROROROblox/releases/tag/v1.42.2.0),
the [v1.43.0.0 list](https://github.com/estevanhernandez-stack-ed/ROROROblox/releases/tag/v1.43.0.0),
the [v1.43.1.0 list](https://github.com/estevanhernandez-stack-ed/ROROROblox/releases/tag/v1.43.1.0),
the [v1.44.0.0 list](https://github.com/estevanhernandez-stack-ed/ROROROblox/releases/tag/v1.44.0.0),
the [v1.45.0.0 list](https://github.com/estevanhernandez-stack-ed/ROROROblox/releases/tag/v1.45.0.0)
and the [v1.46.0.0 list](https://github.com/estevanhernandez-stack-ed/ROROROblox/releases/tag/v1.46.0.0)
still stands.

**New in 1.47**

**A relaunch after an automatic sign-in reset is dropped, not queued**, when only one window can open.
Launch the account yourself once the lock is back.

**A follow-the-main account can keep its "not launched" line** after the one-window state ends, if the
main account is not in a game it can be followed into at that moment. The next launch clears it.

**Saved duplicate aliases are not renamed.** Reroll all identities in Settings to clear them.

## Compatibility

**No migration.** Your accounts, notes, history, plugins and settings carry over.

**Network:** no new host. Nothing new is sent anywhere.

**Plugins:** the plugin contract is unchanged. A launch a plugin asks for can now be refused with the
reason `multi-instance-off`, and is worth retrying once the lock is back.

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

**Full Changelog**: https://github.com/estevanhernandez-stack-ed/ROROROblox/compare/v1.46.0.0...v1.47.0.0
