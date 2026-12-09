# RoRoRo v1.43.0.0: release notes

> **SHIPPED 2026-12-08 on both channels.** The public Store catalog served 1.43.0.0 at 21:46 CST;
> the GitHub release went Latest at 22:33 CST with everything below the `---` as its notes. One
> paragraph changed between the two, approved by the owner that evening: the known issue on which
> build the fresh background client has run, after the Store build ran it once (packet section 8).
> The rest of this banner is the state on 2026-12-07, before the submission, and is kept as written.
>
> **PREPARED 2026-12-07, NOT SHIPPED.** Copy approved by the owner and version stamped the same
> day; no tag, no Store submission yet. Everything below the `---` is the GitHub release's notes, held until the public
> catalog serves 1.43.0.0. Written from `git diff v1.42.2.0..a2a1c88` (PRs #328 to #332, #334, #335).
>
> **What is measured, from RoRoRo's own log and Roblox's client log on the owner's PC, real accounts:**
> - **The wrong-name fix (#335), 2026-12-07 07:55:59 CST, dev build of main (`532ab1b`, same tree as
>   `a2a1c88`).** One game up; a second account's own game had left tray client 25356. That account's
>   relaunch: Roblox's record named fresh tray client 32168 at 3.3 s, the old one was ended only
>   then, the log read "started fresh for this launch in place of pid 25356 (left by the game of this
>   account)", adoption at 8.8 s. Roblox's log: sign-in accepted, joined as that account's own user
>   id. Window captured in the game, no human check. On 1.42.2 this launch went straight into the old
>   tray client, and on 2026-12-06 it showed the check under another account's name, twice.
> - **The restart fix (#334), 07:58:39 the same morning, same build.** One game up plus the tray
>   client Roblox's record named (44532). RoRoRo was quit and started 0.1 s later with the argument
>   Windows passes on a restart. Log: "restarted by Windows with 1 windowed client(s) open",
>   "StopWindowless: kept windowless client pid(s) 44532", "cleared 0 windowless stray", the game
>   re-attached by title. No stale-record warning at the 30 s and 60 s sweeps. The next launch got a
>   fresh tray client at 3.7 s, was adopted at 9.4 s and joined as its own user id.
> - **Turkish and Indonesian.** Every string through the translation verifier (PR #328, and a delta
>   of four strings after). Live frames of the app in both languages were captured on 2026-12-06
>   (PR #329), and the two History defects in this release were found on them and re-captured after
>   the fix (#331, #332).
>
> **Not done, and said so in the known issues:**
> - A real Store update landing with games open, on the fixed build. The run above staged the same
>   start; it was not an update.
> - The leftover dialog's "Clear strays" with games open: tests only (`StopWindowlessTrayRecordTests`).
> - The packaged 1.43 build and the direct download: neither exists yet.
> - A native speaker's read of Turkish or Indonesian (owner's ruling 2026-12-06: the verifier alone,
>   as for the first six languages).
> - A Roblox update day (owed since v1.41).
>
> **Known issues were re-verified against this diff, not carried over unread.** Shipped files changed
> since v1.42.2.0 (`git diff --stat v1.42.2.0..a2a1c88 -- src ':!src/ROROROblox.Tests'
> ':!src/ROROROblox.PluginTestHarness'`, 19 files, +8,199 / -78): the two new culture resx files
> (3,912 lines each), the manifest (two `Resource Language` lines), `UiCulture.cs`, `Plurals.cs`,
> `App.xaml.cs`, five History files (`SessionGameLabel.cs` new, the page, its code-behind, the stats
> presenter, `LaunchSession.cs`), and the launch and startup path: `MainViewModel.cs`,
> `TrayHandoff.cs`, `TrayOwner.cs`, `RobloxInstanceStopper.cs` and its interface,
> `RobloxNoticeResolver.cs`, and two comment-only files. No English string, proto or NativeMethods
> change.
>
> - **Dropped from the 1.42.2 list:** "The account whose game left the background client still
>   launches straight into it" (it gets a fresh one now); "A Store update that lands while games are
>   running can leave every launch crashing" (fixed, with the limits above).
> - **Rewritten:** the four seconds (now every handed-off launch); what a handed-off launch showed
>   when Roblox asked for its human check (the two 2026-12-06 sightings and the 2026-12-07 run); the
>   build the fresh client has run on.
> - **Carried as written:** launches into a background client take turns; two racing launches and a
>   failed fresh client are tests only; everything in the v1.42.0.0 and v1.42.1.0 lists that 1.42.2
>   carried.
> - **New:** the translations have had no native read; the "Error Code: 403" sign-in dialog and what
>   cleared it; the restart fix has not met a real Store update.
>
> **Open for the owner before publishing:** the "Error Code: 403" item tells people to rename a file
> in Roblox's own folder on the strength of one PC and one cure. It is worded as that. Keep, soften
> or cut.

---

# RoRoRo v1.43.0.0: Live on the Microsoft Store

**Download:** [RORORO-win-Setup.exe](https://github.com/estevanhernandez-stack-ed/ROROROblox/releases/latest/download/RORORO-win-Setup.exe)

## Short list, for the GitHub release and the Discord post

```
• New: RoRoRo speaks Turkish and Indonesian. Nine languages now, the whole app, following Windows or your pick.
• Fixed: relaunching an account after its own game closed could show Roblox's human check under another account's name. Every launch Roblox hands to its background helper now gets a fresh helper first, about four seconds slower.
• Fixed: a Store update that landed while games were running could leave new launches crashing until you closed those games.
• Fixed: History rows for a game you followed someone into read in your language, and a long line no longer breaks inside a duration.
• Still true: quit RoRoRo before updating from the Store (right-click the tray icon, then Quit).
• Nothing else moved. Accounts, themes, plugins, history and every other setting carry over untouched.
```

## New

**Turkish and Indonesian.** The whole app now runs in nine languages: English, French, German,
Russian, Portuguese (Brazil), Polish, Spanish, Turkish and Indonesian. RoRoRo follows the Windows
display language, or you pick one in Settings and it switches on the spot. Product names stay as
they are: RoRoRo, Roblox, plugin names.

Both translations went through the same checker as the first six. Nobody who speaks Turkish or
Indonesian natively has read them yet. If a line reads wrong, [tell us](https://github.com/estevanhernandez-stack-ed/ROROROblox/issues) and quote it.

## Fixed

**Roblox's human check under another account's name, on a relaunch of the same account.** When one
account's game closes, Roblox keeps a background client behind and hands the next launch to it.
1.42.2 gave every other account a fresh background client, and let the account whose game had left
it launch straight in. That shortcut was wrong. The background client carries the last account name
any Roblox client wrote, which is not always the account whose game left it. On 2026-12-06 one
account's relaunch showed the check under another account's name, twice in five minutes.

Every launch Roblox hands to its background client now gets a fresh one first, whoever is
launching. A launch RoRoRo cannot do that for is still held, and the line at the top of the window
says so. It no longer names an account to launch first, because that advice was built on the same
wrong idea.

**A Store update with games open could leave launches crashing.** When the Store updates RoRoRo,
Windows restarts it. On the way back up, RoRoRo cleared Roblox's windowless clients without looking
at which one Roblox was counting on, and with games still open that left every new launch crashing
at start until those games closed. RoRoRo now keeps the one Roblox's own record points to whenever
a game window is open. The "Clear strays" button on the leftover-Roblox dialog follows the same
rule.

**History, in the language you picked.** A game you followed someone into was saved with the words
"Following a friend" in whatever language the app was in that day, and stayed that way. The row is
worded when it is shown now, old rows included. The day-streak tile's second line wraps where it
used to be cut off, and a wrapped line no longer splits a duration between the hours and the
minutes.

## If Roblox keeps asking an account to prove it's human

Nothing in this release changes that, and nothing in RoRoRo can pass the check for you. What got
our accounts back, step by step:
[When Roblox keeps asking an account to prove it's human](https://estevanhernandez-stack-ed.github.io/ROROROblox/support/roblox-human-check/).

## Known issues

Everything in the [v1.42.0.0 list](https://github.com/estevanhernandez-stack-ed/ROROROblox/releases/tag/v1.42.0.0),
the [v1.42.1.0 list](https://github.com/estevanhernandez-stack-ed/ROROROblox/releases/tag/v1.42.1.0)
and the [v1.42.2.0 list](https://github.com/estevanhernandez-stack-ed/ROROROblox/releases/tag/v1.42.2.0)
still stands, except the items below.

**Gone in 1.43**

**"The account whose game left the background client still launches straight into it."** It gets a
fresh one, like everyone else.

**"A Store update that lands while games are running can leave every launch crashing."** Fixed
above, with one limit listed under New.

**New in 1.43**

**Turkish and Indonesian have had no native read.** Checked by the translation checker only, like
the first six languages when they shipped.

**The Store-update fix has not met a real Store update.** It was run on 2026-12-07 by quitting
RoRoRo with a game open and starting it the way Windows does after an update: the background client
was kept, no warning followed, and the next launch went through. "Clear strays" with games open is
covered by tests only. Quitting RoRoRo before a Store update is still the safer order.

**"Error Code: 403. An error was encountered during authentication" on every launch.** Not new in
1.43 and not specific to a RoRoRo version: Roblox's own client shows it, for every account on the
PC, launched from RoRoRo or from a browser. Seen on one PC on 2026-12-02 and again on 2026-12-07,
the second time after an overnight internet drop while an account Roblox had flagged was in a game.
What cleared it on 2026-12-07, tried once: close every Roblox window, end any `RobloxPlayerBeta`
still listed in Task Manager, rename `RobloxCookies.dat` in `%LOCALAPPDATA%\Roblox\LocalStorage`,
and launch again. Roblox writes a new file. On 2026-12-02 what cleared it was renaming the whole
`%LOCALAPPDATA%\Roblox` folder and reinstalling Roblox. Why Roblox gets into this state is not
established. RoRoRo does not detect it yet.

**Changed from the 1.42.2 list**

**A launch that gets a fresh background client takes about four seconds longer, and now that is
every launch Roblox hands to its background client.** That includes relaunching the account you
just closed, and a rejoin RoRoRo starts for you while other games are open. A launch with no other
game open is not affected.

**The fresh background client has run on the Store build of 1.43 once, and on a development build
twice.** Store build, 2026-12-08, one game open and a background client another account's game
had left: Roblox switched over at 3.3 seconds, RoRoRo was following the game at 8.4 seconds, it
joined as the account launched and was not asked for a human check. Development build, the day
before, two launches: 3.3 and 3.7 seconds, 8.8 and 9.4 seconds, the same result. Relaunching the
account whose own game left the background client has run on the development build only. The
direct download runs the same code and has not been run.

**What a handed-off launch shows when Roblox asks for its human check.** On 1.42.2, the account
whose game left the background client was shown the check under another account's name twice on
2026-12-06. With a fresh client, no launch has been seen with a wrong name. Whether a wrong name is
why the check loops on a PC, or why Roblox flags accounts, is still not established.

## Compatibility

**No migration.** Your accounts, notes, history and settings carry over. History rows saved by
earlier versions are read as they are.

**Network:** no new host and no new request.

**New on your PC:** nothing. RoRoRo already started Roblox's own client in its background mode
since 1.42.2; it now does so for more launches, and at startup it ends fewer of Roblox's background
clients than before.

**Languages:** the Store package now lists Turkish and Indonesian. The language RoRoRo starts in
follows Windows unless you picked one.

**Plugins:** the plugin contract did not change.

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

**Full Changelog**: https://github.com/estevanhernandez-stack-ed/ROROROblox/compare/v1.42.2.0...v1.43.0.0
