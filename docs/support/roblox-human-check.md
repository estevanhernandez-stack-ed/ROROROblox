# When Roblox keeps asking an account to prove it's human

Roblox sometimes flags an account and puts a human check, **Press and hold**, in front of joining a
game. On a PC that check often does not pass: you hold, it spins, and it asks again or closes. This
page is what got our accounts back, measured on eight accounts on one PC on 2026-12-03 and 2026-12-04.

## The short version

1. **Stop launching that account.** Trying again on the PC gets you nothing.
2. **Pass the check on your phone.** Roblox app, same account, join any game, press and hold.
3. **If the phone asks again too, wait and try the phone later.** For us that meant the next morning.
4. **Then launch from RoRoRo.**

## How it looks

**At launch.** Roblox opens, shows **Press and hold**, and within seconds asks again or closes. The
account's row in RoRoRo may say **Limited by Roblox**, **Sign in again** or **Needs verification**.
From 1.44 it can also say **Human check** (see the next section).

**In the middle of a session.** The check comes up inside a game that was already running. This
happens when the game moves you to another server, which Pet Simulator 99 does on a timer. If nobody
answers, Roblox disconnects that client about 20 minutes later.

**Either way,** your other accounts on the same PC keep working.

## What RoRoRo shows (1.44 and newer)

RoRoRo reads what Roblox's own client wrote in its log, about every 30 seconds while the client runs,
and puts it on the account's row. It reads; it never touches the Roblox window.

- **Stopped at a human check**, with a **Human check** badge: Roblox's check page is on screen in that
  client right now. The row says where it clears: the Roblox app on your phone.
- **Disconnected by Roblox (278)**, with the same badge and "The human check went unanswered.": the
  check sat there and Roblox dropped the client. The number is Roblox's own code. If the dead window
  is still up, the row says so.
- **Roblox refused this join**, no badge: Roblox turned the join down and no check page was drawn.
- **Lost connection to the game**, no badge: not a check. Roblox lost the game server.

The same words are on that session's row in History, and in the "dropped out" alert if you have it
on. The alert goes out when the check appears, not twenty minutes later when Roblox gives up.

While an account is stopped like this, RoRoRo does not launch it by itself: auto-rejoin holds it,
Launch All leaves it out and says so, and a plugin's launch is refused. Your own click on Launch
still goes through, because that launch is the only way to find out the phone cleared it. The first
join lifts all of it.

Under a human check the row may also offer **Launch this account by following from now on**. That
sets the follow mark for the account, the same one in its right-click menu, and only if you click.

What this rests on: three days of logs from one PC (2026-12-08 to 12-10). If Roblox changes what it
writes, the row says nothing rather than guessing.

## What to do

One account at a time.

1. **Leave it alone on the PC.** Every launch we made into a refused account was refused again, 2 to
   63 seconds after the check appeared. It made no difference how the client was started.
2. **If the row says Sign in again,** click **Re-authenticate** on the row and finish signing in. If
   it does not say that, skip this step.
3. **Open the Roblox app on a phone,** signed in as that account, and join any game. **Press and
   hold** comes up there too. Hold until it passes.
   - Roblox sometimes asks for more first: a "suspicious activity" step, which has you take a live
     picture of yourself.
     Finish it, then the hold works.
4. **If the phone check spins and asks again, stop.** Come back later. Three accounts whose phone
   check looped in the evening passed on the first try the next morning, 8 to 10 hours later.
5. **Launch the account from RoRoRo.**

The check belongs to the account, on Roblox's side. Passing it on the phone gets the account back in
on the PC. It may be asked again later.

**Telling a phone check that will pass from one that won't.** Something we've seen, not a rule:

- **Likely to pass:** the check comes up almost as soon as the game opens, and a spinner shows at
  once in the middle of the Press and hold button.
- **Likely not to:** the app looks like it is going into the game first and the check comes up late,
  and no spinner shows in the button after a proper hold. Stop there and try later.

## So you don't chase the wrong fix

- **It is the account, not your PC and not the way it was launched.** One account was refused on the
  very first launch after a restart, in a brand-new Roblox client. It passed the check on the phone
  and was in the game 15 minutes later, with nothing changed on the PC.
- **The same accounts get picked again.** Of our eight, four were challenged again and again over two
  days. The other four were never challenged once.
- **An account that got through can be challenged again later.** Two accounts joined fine, played for
  about 85 minutes, and were challenged when the game moved them to another server.
- **It is not an account setting.** We compared phone, email, ID check and two-step verification on
  accounts Roblox kept checking and accounts it never checked. Nothing separated them.

## What you can do to keep out of it

We do not know how to stop Roblox flagging an account. These are the parts in your hands.

- **Update RoRoRo to 1.42.1 or newer.** In 1.42.0, a launch made right after another account's game
  closed could show the check under that other account's name. 1.42.1 holds such a launch instead.
- **Do not launch into a refusal over and over.** It did not help once, and we cannot tell whether it
  makes the flag last longer.
- **On 1.43.1 or older, turn off "Rejoin if it drops out" for an account that is being checked.** With
  it on, those versions relaunch the account up to three times an hour before giving up. It is in the
  menu you get by right-clicking the account's row. From 1.44, auto-rejoin holds an account it can see
  is stopped at a check.
- **Sign out of roblox.com in your browser** if it is signed in as one of the accounts you run in
  RoRoRo. A browser session for the same account has been part of this loop before.
- **Check on long sessions.** A check that comes up mid-session sits there unanswered until Roblox
  disconnects the client. Once that happens the account's row in RoRoRo no longer shows it in a game.
  From 1.44 the row and the alert say so when the check appears.

RoRoRo does its part quietly: when Roblox refuses an account, RoRoRo stops its own background checks
on that account for a while instead of asking every few seconds (since 1.42).

## What RoRoRo will not do

RoRoRo never presses, holds, clicks or types into Roblox for you. The human check is yours to pass.

## What we don't know

- Why Roblox flags an account in the first place. It has happened to accounts that were sitting idle.
- Why the check on the PC loops.
- The shortest wait that works when the phone refuses too. Ours was overnight. Earlier the same day,
  one phone check ended in a page-not-found error, and waiting a few hours without passing any check
  did not clear two accounts.
- Whether passing the check on the phone rescues a session that is already showing it on the PC.
- Whether running several accounts from one PC is part of why Roblox picks some of them.
