# Questions people ask

Short answers to what comes up most. Most of them start the same way: read what RoRoRo already
says. The line at the top of the main window and the Multi-Instance mark at the bottom usually name
the case you are in.

- [I launched two accounts and only one Roblox window opened](#i-launched-two-accounts-and-only-one-roblox-window-opened)
- [RoRoRo says Roblox is already running](#rororo-says-roblox-is-already-running)
- [Windows warns me when I run Setup.exe](#windows-warns-me-when-i-run-setupexe)
- [Roblox says "Error Code: 403" on every launch](#roblox-says-error-code-403-on-every-launch)
- [Roblox keeps asking one account to press and hold](#roblox-keeps-asking-one-account-to-press-and-hold)
- [My accounts joined the same server and I can't see each other](#my-accounts-joined-the-same-server-and-i-cant-see-each-other)
- [Something else broke. How do I tell you?](#something-else-broke-how-do-i-tell-you)

## I launched two accounts and only one Roblox window opened

Look at the bottom of RoRoRo's main window first.

- **It says "Multi-Instance off".** Roblox lets one client run at a time until this is on.
  Right-click RoRoRo's icon by the clock and click **Multi-Instance**.
- **It says "Multi-Instance error".** RoRoRo lost the lock that lets clients run side by side.
  Right-click the tray icon and click **Multi-Instance** to take it back.
- **A banner says "Roblox has the multi-instance lock".** Roblox started before RoRoRo did and is
  holding it, often with no window at all, just an icon by the clock. See the next question.
- **It says "Multi-Instance on" and you launched the same account twice.** Each window needs its
  own Roblox account. Add a second account with **Add account**, then launch both.
- **The line at the top says a launch was held, or that Roblox has an update.** Do what the line
  says. During a Roblox update the first client installs it and the others wait until it is done.

## RoRoRo says Roblox is already running

RoRoRo has to take Roblox's one-at-a-time lock before Roblox does. If Roblox is already up when
RoRoRo starts, a window titled **Roblox is already running** says so. Roblox can be running with
no window at all: it starts with Windows and sits in the tray.

Pick one:

- **Close Roblox for me.** RoRoRo closes it and carries on. If a game window is open, it asks
  before closing anything.
- **Do it yourself, then Retry.** Click the **^** by the clock, right-click the Roblox icon,
  choose **Quit Roblox**, then press **Retry**.
- **Start anyway.** For when another copy of RoRoRo or a compatible tool already holds the lock.
  Side-by-side clients keep working, and a banner stays up while RoRoRo is not the one holding it.

If you chose Start anyway and want RoRoRo holding the lock again: close every Roblox window, quit
Roblox from the tray, then right-click RoRoRo's tray icon, choose **Quit**, and start RoRoRo again.
It takes the lock as it starts.

You don't have to stop Roblox starting with Windows. RoRoRo catches it either way.

## Windows warns me when I run Setup.exe

That is SmartScreen, and it shows on the direct download because that installer is not signed.
Click **More info**, then **Run anyway**. It asks once per PC.

To skip it entirely, [install RoRoRo from the Microsoft Store](https://apps.microsoft.com/detail/9NMJCS390KWB?cid=github-faq).
That build is signed by Microsoft and updates through the Store.

## Roblox says "Error Code: 403" on every launch

The box reads "Error Code: 403. An error was encountered during authentication." Every account
gets it, from RoRoRo and from a browser, and restarting Windows does not clear it. It is Roblox's
own client refusing its sign-in on that PC. It is not about any one account: when we hit it, the
same accounts signed in on another PC.

On RoRoRo 1.43.1 or newer:

1. Bring RoRoRo forward. Roblox's error box sits in front of it. The line at the top of the window
   reads **Roblox refused the sign-in on this PC (Error 403)**.
2. Click **Reset Roblox's sign-in**. RoRoRo closes the one client that was refused, sets Roblox's
   saved sign-in file aside and launches your account again. Games you have open stay open.
3. If Roblox still refuses, the button changes to **Close N Roblox windows and reset**. That one
   closes every Roblox client first.
4. If that does not clear it either, the line says so. Reinstalling Roblox has fixed that before.

RoRoRo renames that one file and nothing else. It never opens, reads, copies or deletes it, and
your saved accounts in RoRoRo are not touched. Roblox makes a new file the next time it signs in.

A 403 that comes with **Press and hold**, on one account only, is a different thing. That is the
next question.

## Roblox keeps asking one account to press and hold

That is Roblox's human check, and it belongs to the account, not to your PC or to RoRoRo. On a PC
it often does not pass. The short version: stop launching that account, pass the check in the
Roblox app on your phone, and if the phone asks again too, wait a few hours and try the phone
again.

The full page, with what RoRoRo shows on the account's row: [When Roblox keeps asking an account
to prove it's human](roblox-human-check.md).

## My accounts joined the same server and I can't see each other

In Pet Simulator 99 that is usually the game, not a failed join. Pet Sim spreads its worlds across
linked servers, so it may move an account to its own world right after it joins.

A full server is the other common one. Roblox puts the account in line ("server full, waiting in
line") and lets it in as spots open. The join is coming, it is just late. Don't restart that
account or it loses its place.

## Something else broke. How do I tell you?

First, **Tools**, then **Known Roblox issues**. It lists Roblox-side problems we already know
about, each with a workaround.

If it is not there:

- **With a GitHub account:** [open an issue](https://github.com/estevanhernandez-stack-ed/ROROROblox/issues/new/choose).
  The form asks for your RoRoRo version, where you got it and your Windows version. Issues are
  public, so no cookies, passwords or private server links.
- **Without one, or for anything private:** email [support@626labs.dev](mailto:support@626labs.dev).

Either way, the exact words on screen help most: the line at the top of RoRoRo's window, or the
error code Roblox showed.

We may ask for the support bundle: **Tools**, then **Diagnostics**, then **Save support bundle
(.zip)**. RoRoRo never writes cookies or passwords to its logs. The bundle does hold your account
names, Roblox user ids and your Windows user name, so send it by email and not on a public issue.
[How to grab your logs](how-to-grab-your-logs.md) has the long version.
