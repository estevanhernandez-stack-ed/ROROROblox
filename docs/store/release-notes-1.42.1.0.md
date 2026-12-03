# RoRoRo v1.42.1.0: release notes

> **PREPARED 2026-12-03 on `fix/1.42.1-hotfix`, NOT SHIPPED.** A hotfix on v1.42.0.0 for two things
> seen live the morning 1.42 published. Nothing is tagged, built for the Store or written to the Store
> yet. Everything below the `---` is the GitHub release's notes. Per the cut-release SOP the GitHub
> release is published only after the Store serves 1.42.1.
>
> **Owed before the tag:**
> - the translation verifier on the four new keys, six languages (`RobloxLine_HandoffRefused`,
>   `RobloxLine_HandoffRefused_Named`, `Shell_Health_SignInAgain`, `Shell_Status_SignInAgain`);
> - one live pass on the owner's PC: close one account's game while others run, launch a different
>   account and see the held-launch line; then launch the first account and see it adopted;
> - `ci.yml` green on `main`.
>
> **Known issues carried from 1.42.0:** not yet re-verified against this diff. Do that when the
> release is prepared, from the files this branch changes.

---

## Fixed

**A launch could open as the wrong account.** In 1.42.0, if you launched an account shortly after a
different account's game had closed, Roblox could run the new game signed in as that other account,
inside a window RoRoRo titled with the account you picked. RoRoRo now checks whose sign-in Roblox's
background client is carrying. If it is not the account you are launching, RoRoRo holds the launch and
the line at the top of the window says who to launch first.

What this means day to day: after one account's game closes while your other accounts keep running,
launch that same account next, or close every Roblox window first. Any other account is held until
you do one of those.

**An account Roblox keeps refusing now says "Sign in again."** It used to say "Limited by Roblox —
re-capture or wait", and Launch still tried a join that could only fail. Now, once Roblox has refused
the account, RoRoRo has waited five minutes and Roblox has refused it again, the row says to sign in
again and Launch opens the sign-in.

## If Roblox keeps asking an account to prove it's human

This is what got eight accounts back on one PC:

1. Sign the account in again in RoRoRo (Re-authenticate on its row).
2. Open the Roblox app on your phone as that account, join any game, and pass the Press and hold
   check there. On the PC the same check loops.
3. Launch the account from RoRoRo.

Full page: `docs/support/roblox-human-check.md`.

## Known issues

- The held launch has been tested against a replay of the 2026-12-03 sequence, not yet seen live.
- A background Roblox client left by a game you started outside RoRoRo holds every launch until you
  close every Roblox window. RoRoRo cannot tell whose sign-in it carries.
- Whether opening as the wrong account is what made Roblox flag accounts is not established. One
  account's first refusal came eight seconds after it happened.
