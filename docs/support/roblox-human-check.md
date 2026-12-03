# When Roblox keeps asking an account to prove it's human

Roblox sometimes flags an account and asks for a human check before it will let that account join a
game. On a PC the check can loop: you press and hold, it spins, and it asks again. This page is the
way out that worked.

## How it looks in RoRoRo

- The account's row says **Limited by Roblox**, **Sign in again** or **Needs verification**.
- A launch opens Roblox and shows a **Press and hold** check that never passes, or the launch does
  nothing at all.
- Other accounts on the same PC launch fine.

## What to do

Do these for one account at a time.

1. **Sign the account in again in RoRoRo.** Click **Re-authenticate** on the row (or click the badge).
   Roblox may ask you to prove you're human while you sign in. Finish it.
2. **Pass the check on your phone.** Open the Roblox app on a phone, signed in as the same account,
   and join any game. Roblox shows **Press and hold** there too. Hold it until it passes.
3. **Launch the account from RoRoRo.**

The check belongs to the account, on Roblox's side. Passing it on the phone clears it for the PC.

## Why the phone

The check on the PC client looped for every account we tried. The same check passed on the Roblox
mobile app the first time, for all eight accounts on one PC (2026-12-03). We don't know why the PC
check loops. We only know the phone gets through.

## Also worth doing

- **Sign out of roblox.com in your browser** if it is signed in as one of the accounts you run in
  RoRoRo. A browser session for the same account has been part of this loop before.
- **Update RoRoRo to 1.42.1 or newer.** In 1.42.0, a launch made right after another account's game
  closed could come up under that other account's name, so the check on the PC named the wrong
  account. 1.42.1 holds such a launch and tells you which account to launch first.

## What RoRoRo will not do

RoRoRo never presses, holds, clicks or types into Roblox for you. The human check is yours to pass.

## What we don't know

- Why Roblox flags an account in the first place. It has happened to accounts that were sitting idle.
- Why the phone check sometimes fails too. Later on 2026-12-03 it ended in a page-not-found error for
  one account, and that account stayed locked out.
- How long a flag lasts if you do nothing. Waiting several hours did not clear the two accounts we
  watched; signing in again and passing the check did.
