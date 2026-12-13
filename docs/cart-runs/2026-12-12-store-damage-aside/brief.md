# Run Brief: store-damage-aside

## Ask
"yes take it overnight while I sleep" (the owner, 00:03 on 2026-12-12), answering "Shall I spec the next one, setting aside a store file the app can't read?"

Scope as handed to the run: spec (a) and an examination of (b) in this run folder, then build what the spec makes safe, on local branches only from `origin/main` (`ab9f862a`). Anything that adds a user-visible string, a new file name in `docs/PRIVACY.md`'s table, or touches `consent.dat` semantics is a parked decision for the morning, not built.

## Source
- **Kind:** decision-log follow-up
- **Location:** `docs/decisions.md` > "2026-12-11 — A list store is read row by row" > **Not changed**: (a) "a file that is not JSON at all is still replaced by the next save. Keeping a copy aside first is a new file in the data folder and a separate decision." (b) "The map-shaped stores (session stats, streamer identities, the icon cache, consent) were not examined for the same hole."

## Intent
Know exactly where a damaged store file still costs the user more than the damaged part, fix the places that can be fixed without a new file, a new string or a consent change, and hand the owner a ready spec for the parts that need his word.

## Done when
- An examination of the four map-shaped stores names each hole with the line it lives on and a test that shows it.
- A spec for the aside copy (a) that the owner can approve or cut in one read.
- Every hole that needs no new file name, no new user-visible string and no consent change is fixed with tests on a local branch, full suite green.
- A morning report in this folder.

## Out of scope
- Pushing, PRs, merges, tags (overnight rule).
- Launching RoRoRo or Roblox, Windows Sandbox, downloads (overnight rule; his Store RoRoRo, his main in Pet Sim 99 and its tray client are running).
- `accounts.dat`: it has its own Damaged path (backup, then the corrupt path), unless the examination shows a hole.
- `consent.dat` semantics (owner's rule for the night).

## Inferred
- The aside copy (a) is spec-only tonight: every file in the data folder has a row in `docs/PRIVACY.md`'s table (the `accounts.dat.corrupt-<time>` precedent got one), so any aside file is a new row. (from: `docs/PRIVACY.md` lines 31-50, the owner's parking rule)
- A transient `<file>.tmp` written and renamed in the same call is not a new table row: `favorites.json.tmp` and the other `.tmp` siblings already exist and have none. (from: `FavoriteGameStore.SaveAsync`, `docs/PRIVACY.md`)
- A log line is not a user-visible string: the 2026-12-11 fix added `{File} could not be read as JSON` under the same rules. (from: `StoreShape.WrongShapeWarning.ReportUnreadable`)
- The worktree root is `Projects\_scratch\cwt\` ("in a new worktree under _scratch"). (from: the ask)

## Mode
- **Mode:** Unattended
- **Triggered by:** The ask said so ("take it overnight while I sleep"); auto mode was on at start, so the permission preflight passed.
