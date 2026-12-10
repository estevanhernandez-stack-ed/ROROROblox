# Run Brief: roblox-signin-reset

## Ask
"we are gettin g the 403 popup again, Jow can we have the app fix that?"

"go ahead, run the cure and spec the 1.43.1 Maybe after we do the one-click consent, maybe we allow it to be fixed without user consent, unless the user has accounts in."

## Source
- **Kind:** one-line ask, planned from repo reality and the morning's logs
- **Location:** chat, 2026-12-09 07:16 and 07:26 CST. Spec: `docs/superpowers/specs/2026-12-09-roblox-signin-reset-design.md`. Dashboard decisions `7VueJJKiJ80ZlMFW0E9R`, `Xa3VbzzTuxxeojq9N0Vq`, `GHjdDiJe8hL1QdGkBhrZ`.

## Intent
When Roblox refuses the sign-in for the whole PC, RoRoRo says what it is and fixes it on one click, and with the owner's say-so fixes it without asking when no game is open.

## Done when
- A launch whose sign-in Roblox refuses puts a notice on the Roblox line within about ten seconds, with a button that resets Roblox's saved sign-in and launches the account again.
- A reset that does not clear the refusal says so once and does not repeat.
- The full suite passes and each new promise has a test that was watched failing.
- `docs/PRIVACY.md` and a 1.43.1 reviewer letter disclose it.

## Out of scope
- Preventing the refusal: the cause is not established.
- The version bump, the Store submission and the tag: release steps, on the owner's word.
- Roblox's human check on join: nothing in RoRoRo can pass it.

## Inferred
Each line is something the owner did not say.
- The click is the consent and there is no modal: the button's label names how many Roblox windows it closes. (from: "one-click consent"; a modal would be a second click)
- "Accounts in" means a Roblox client with a window other than the refused one, read from the process list, not presence. (from: `docs/decisions.md` 2026-12-07, presence can be a phone)
- The automatic path is a setting, off by default, switched on from the notice after a first successful reset or from Settings. (from: "after we do the one-click consent"; my reading of two possible ones, the other being "ship it in a later release")
- At most one automatic reset per app session until a launch passes, and no second reset of any kind after one that did not clear it. (from: my earlier "no loop"; a default)
- One set-aside copy is kept and an older one is replaced. (from: the file is Roblox's credential store; a default)
- The detector keys on the redeem line alone, not on the body size or on Roblox's "WebLogin authentication is failed" line, which is only written when the dialog is dismissed. (from: the 12-09 logs)
- The reset items are classed `hold`: they touch Roblox's sign-in, which is auth. (from: the stop-class defaults)
- The vehicle is 1.43.1.0 with only this in it. (from: my recommendation, which the owner took by saying "spec the 1.43.1")

## Mode
- **Mode:** Attended
- **Triggered by:** attended by default (07:40 local, six items). The ask was "spec", so the run stops here for the owner's review before any item is built.
