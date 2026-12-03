# RoRoRo v1.42.0.0: release notes

> **SHIPPED 2026-12-03, both channels.** Tag `v1.42.0.0` on `670b8d3`. The public catalog
> (`displaycatalog`) served 1.42.0.0 for x64 and arm64 by 06:25:40 CST; the GitHub release was published
> as Latest at 06:26 CST. This was drafted 2026-12-01 on `docs/release-1.42` from
> `git log v1.41.0.0..aae426e` (9 commits), `docs/decisions.md` (the three entries dated 2026-11-30
> and 2026-12-01) and the shipped strings. Everything below the `---` is the GitHub release's notes.
> Per the cut-release SOP the GitHub release is published only after the Store serves 1.42, titled
> "Live on the Microsoft Store".
>
> **Before the tag, two lines depend on Este's live pass of the tray handoff** (swap in a main build,
> close one game window, launch an alt, look for "goes to Roblox tray client pid … adopting" and a
> "Roblox - {name}" title):
> - passes: change the first new known issue to "A launch Roblox hands to its tray client was seen
>   adopted once, on one PC." and keep the rest;
> - fails: stop the release. The adoption is the headline fix.
>
> **Known issues were re-verified, not carried over unread.** Shipped files changed since v1.41
> (`git diff --name-only v1.41.0.0..aae426e -- src ':!src/ROROROblox.Tests'
> ':!src/ROROROblox.PluginTestHarness'`, 24 files): `TrayHandoff.cs`, `StaleTrayHandoff.cs`,
> `RobloxInstanceStopper.cs` and its interface, `RobloxProcessTracker.cs` and its interface (exit code
> and uptime on exits), `MainViewModel.cs`, `RobloxNoticeResolver.cs`, `AccountBackoff.cs` with
> `PresenceService.cs` and `AccountFactsService.cs`, `App.xaml.cs` (wiring), the status feed
> (`FeedSchedule.cs`, `RobloxFeeds.cs`, `RobloxStatusApi.cs` and its interface),
> `StoreContextUpdateProbe.cs`, and the seven `Strings*.resx`.
>
> - **Rewritten:** "The update notice hasn't been seen on a real Roblox update day" (Roblox shipped
>   0.749 on 2026-11-30; no run of the notice was recorded that day). "The Store update check has not
>   been seen finding an update" (1.42 logs every answered check).
> - **Dropped:** none.
> - **Carried as written:** every other v1.41 item. The diff doesn't touch the files behind them, with
>   one exception left as written on purpose: "A game you start outside RoRoRo can still land in a
>   tray process" sits on the sweeper #309 changed. The new plan keeps the recorded tray client while
>   games run, which should narrow it, but no outside launch has been tried against it, so the line
>   stays until one is.
> - **New:** the adoption and the update-day plan not seen live, games handed off before 1.42, the
>   record layout, the brief closed flicker, the named notice, and how long a refused account stays
>   paused.

---

# RoRoRo v1.42.0.0: Live on the Microsoft Store

**Download:** [RORORO-win-Setup.exe](https://github.com/estevanhernandez-stack-ed/ROROROblox/releases/latest/download/RORORO-win-Setup.exe)

## Short list, for the GitHub release and the Discord post

```
• Fixed: after you closed one game, new launches could crash about three seconds in until you closed every Roblox window. RoRoRo was ending a helper Roblox keeps in the background. It now leaves that helper alone and follows the launch Roblox hands to it.
• Fixed: when Roblox updated while your games were running, a launch could start without an account row owning it. RoRoRo now checks each installed Roblox version on its own.
• If a launch still crashes at start, the line at the top of the window says so, and names the accounts whose windows to close when it can tell.
• Changed: when Roblox refuses an account, RoRoRo stops asking Roblox about it and checks back at growing gaps, up to once an hour. Signing it in again, launching it or opening its panel checks sooner.
• Changed: Roblox's status page is read every 15 to 20 minutes instead of every ten.
• Quit RoRoRo before updating from the Store: right-click the tray icon, then Quit.
• Nothing else moved. Accounts, themes, plugins, history and every other setting carry over untouched.
```

## Longer form

### Launches that stay up after a game closes

When you close a Roblox game, Roblox doesn't fully let go. It starts a small helper in the background
with no window, writes down which process it is, and hands the next launch to it. RoRoRo used to treat
that helper as a leftover and end it, both before a launch and on its regular tidy-up. Roblox's
note then pointed at a process that was gone, and every launch after that crashed about three seconds
in, until you closed every Roblox window and started over.

RoRoRo now reads Roblox's note (read only, it never writes to it). While any other Roblox game is
running, it leaves the helper the note names alone and ends only the ones it doesn't name. When a
launch goes to that helper, RoRoRo follows it: once the helper opens a game window, it's that
account's window, with the account's name in the title like any other.

### Roblox updating while you play

When Roblox installs an update while your games are running, you end up with two Roblox versions side
by side, and each keeps its own note. RoRoRo used to read that as one note it couldn't make sense of,
so it played safe: it ended nothing and followed nothing, and a launch could open a game no row owned.
It now checks each version against its own note.

### When a launch still crashes at start

If a launch dies within a few seconds and Roblox's own log says why, the line at the top of the window
says Roblox couldn't start that client. When the stuck note is held only by games RoRoRo launched, it
names those accounts, so you close just their windows. Otherwise it tells you to close every Roblox
window, then launch again. RoRoRo never refuses the launch; it only tells you what cleared it.

### Easier on accounts Roblox is refusing

Roblox sometimes challenges an account and stops answering for it ("Challenge required"). RoRoRo kept
asking every 25 seconds anyway, plus its account facts every ten minutes: more than a thousand refused
requests in eight hours for one account here. That isn't proven to cause the challenge, but it's the
part RoRoRo controls.

Now, after Roblox refuses an account, both the status checks and the facts check pause for it, then try
again after 5, 10, 20 and 40 minutes, then once an hour. The first real answer ends the pause, and so
does signing the account in again. Launching it or opening its panel checks once, at most once a
minute. A dropped connection or a Roblox outage pauses nothing.

### Smaller

- Roblox's status page is now read every 15 to 20 minutes instead of every ten, each copy of RoRoRo at
  its own moment. If the status service asks RoRoRo to wait, it waits, for up to six hours.
- On a Store install, each answered update check is now written to RoRoRo's log with the versions it
  saw, so a report can say what the check found.

## Known issues going into the next update

**A launch Roblox hands to its tray client was seen adopted once, on one PC.** On 2026-12-01 a
relaunch after a closed game went to the tray client Roblox's record named, and RoRoRo took that
window as the account's within six seconds. One run is not every setup. If a launch opens a game
window titled just "Roblox" with no row owning it, an issue with the Diagnostics bundle helps a lot.

**A game Roblox handed off under 1.41 or earlier stays off your list until you close it.** Its window
is titled just "Roblox", and RoRoRo finds running games by the account name in the title.

**RoRoRo reads Roblox's tray note from a layout measured on one Roblox version.** If Roblox changes it,
RoRoRo keeps every idle tray client until we catch up. That costs memory and nothing else: nothing is
ended that shouldn't be, and no launch is refused.

**When Roblox updates mid-session, RoRoRo now ends an idle tray client that is the only process left
of its version,** even while a game from the other version runs. That rests on each version keeping
its own note, which a read of two live notes supports. It hasn't been watched on an update day.

**A launch handed to the tray client shows the row closed for a moment** before RoRoRo picks up the
game window.

**The notice that names accounts hasn't been seen on a real crash.** The general one was checked
against a real crash log from 2026-11-30.

**When Roblox stops refusing an account, RoRoRo can take up to an hour to notice on its own.** Signing
it in again, launching it or opening its panel checks within a minute. The pause was tested against a
replay of a real three-hour refusal, not watched through a live one.

**The update notice still hasn't been watched through a Roblox update.** Roblox shipped a client on
2026-11-30, and no run of the notice was recorded that day. The comparison, the hold and the clearing
were tested against recorded answers, and the "current" reading was checked live. If it misbehaves on
the next update day, an issue with the Diagnostics bundle helps a lot.

**Launch multiple on a current client hasn't been run with several real accounts on this build.**
The version check reads "current" live, which is what stops the false hold. A real batch hasn't been
launched through it.

**The status line hasn't been seen during a real Roblox incident.** It was tested against four
recorded answers from the status page. If Roblox words an incident in a way RoRoRo doesn't expect,
that row reads as unknown and nothing shows.

**What "updated" on a saved game tracks isn't known.** It's the date Roblox reports for the game,
and Roblox doesn't say whether that means a publish, a settings change or both.

**The "Roblox is newer than RoRoRo was tested on" warning can't show.** That check reads the
client version with the comma form Roblox uses, which it can't parse. This is older than 1.41 and was
found during this cycle. It's left alone, pinned by a test, until we decide whether to repair or
retire it.

**The Store update check has not been seen finding an update.** 1.41 was the first release the
**Update available** button from 1.40 could find, and nobody has reported seeing it. From 1.42 every
answered check is written to RoRoRo's log with the versions it saw, so the next report can say what
happened. If the call doesn't work from the packaged app, no button shows and nothing else breaks.

**Whether a downloaded direct-download update installs when RoRoRo quits or the next time it
starts isn't measured.** That's why the button says to quit RoRoRo and open it again.

**A direct-download RoRoRo you leave running learns about an update only the next time it starts.**
Its check runs once after startup, at most once a day.

**The update button isn't shown in compact mode.** The whole header is hidden there.

**An alt with an expired sign-in raising the dropped-out alert hasn't been seen on a real account.**
It was tested, with an expired session and a client exiting. After a cancelled Windows shutdown, a
real drop in the next minute stays quiet.

**A failed-launch row hasn't been seen on a real PC.** It was tested against a store that throws. Its
sentence says RoRoRo couldn't sign the account in, which reads loosely for a disk error.

**A lock on the saved-accounts file at startup still shows the "saved accounts can't be unlocked"
screen.** Its text blames a Windows restore. Start Fresh no longer sets a healthy file aside, but the
wording is wrong for a lock.

**A wrong-kind row in a file still makes the whole file unreadable.** A missing or null entry costs
that entry. An entry of the wrong JSON type (text where a number belongs) makes the file unreadable,
and that list starts empty.

**Nobody has seen the backup rescue a real damaged file.** Loading, repairing and scrubbing were
each tested against damaged files in a test folder. No real install has been through any of it.

**If you delete `accounts.dat` by itself to start over, your accounts come back** from the backup.
To reset RoRoRo, delete the whole folder, as the privacy policy describes.

**"Updated … ago" on an account row can read up to six hours just after you start RoRoRo,** even
though the numbers are fresher than that. It corrects itself within a few minutes.

**A close from another program has been timed with `taskkill` only.** Task Manager's End task was
seen to quit RoRoRo cleanly once, on one PC. A tool that posts a close to one of RoRoRo's dialogs
(AutoHotkey's `WinClose`, for one) quits RoRoRo, as it does for the main window.

**The crash line hasn't been seen after a real crash.** Its rules were tested and it was checked in
captures. It waits for the main window: if you keep RoRoRo in the tray, you'll see it the next time
you open the window.

**The launch messages added in 1.38 haven't been seen against live Roblox.** If Roblox signals a
rate limit or outage in a way RoRoRo doesn't recognise, you get the general "Couldn't sign this
account in to Roblox" message with its detail.

**The Store-edition fix hasn't been tried on a PC that only has the Store edition of Roblox.** If the
dialog shows when it shouldn't, or doesn't when it should, an issue with the Diagnostics bundle helps.

**Nobody has seen the rating line on a real Store install yet.** If you leave RoRoRo running for
weeks, you'll see it at your next start, not on the third day.

**The FPS caps added in 1.37 haven't been watched on a live client,** and you still can't type your
own cap.

**None of the three health badges has been seen on a real account yet.** Session expired, Needs
verification and Limited by Roblox were tested against Roblox's documented responses.

**The idle-time fix hasn't been watched live.** It was tested against a replay of the reported switch
between windows.

**A plugin's alert sound is not governed by yours.** Choosing Silent silences RoRoRo. Of the
catalogued plugins, **Ur AFK is the only one that makes a sound**, and its own "sound on grab" switch
is the way to stop it. ([#230](https://github.com/estevanhernandez-stack-ed/ROROROblox/issues/230))

**An account with Roblox presence privacy on will not get idle alerts.** Idle alerts need RoRoRo to
see that an account is in a game, and presence privacy hides exactly that.

**Plugin updates are offered on the direct-download build only.** On a Store install you can still
install and update a plugin by pasting its install link in the Plugins window.

**A verification page that appears mid-game is recovered late,** up to 20 minutes, when Roblox
idle-kicks the account behind it. Then auto-rejoin brings it back.

**A game you start outside RoRoRo can still land in a tray process** in the two minutes before that
process is closed. RoRoRo's own launches are covered.

**Nobody has watched Windows restart RoRoRo yet,** after a crash or a Store update.

**A restart while Roblox holds the multi-instance lock still asks.**

**An unattended rejoin can stop at a Windows dialog** if Roblox is mid-update when auto-rejoin
relaunches an account.

**Two spots still wait for the next open when you change language:** the memory section in Settings
and the Discord presence status line. Both are deliberate.

**Nobody has seen a large group in the alert window,** and two groups for the same stat with
different rules can both alert one account if they finish within milliseconds of each other.

## Compatibility

**No migration.** Your accounts, notes, history and settings carry over.

**Network, changed (listed in the privacy policy):**

- **`api.status.io`, less often.** Every 15 to 20 minutes while the main window is open, instead of
  every ten, and RoRoRo waits if the service asks it to, up to six hours. Still never in the tray,
  never at startup, still nothing about you sent, still behind the Settings switch.
- **Roblox, less often for a refused account.** Presence and account-facts requests pause for an
  account Roblox is refusing, as described above.

No new host. RoRoRo also now reads two things on your own PC that it didn't before, both read only:
Roblox's tray note (a shared-memory record Roblox's running clients keep open) and Roblox's own client
logs, only after a launch crashes at start, to tell whether that crash is the stuck-note kind.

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

**Full Changelog**: https://github.com/estevanhernandez-stack-ed/ROROROblox/compare/v1.41.0.0...v1.42.0.0
