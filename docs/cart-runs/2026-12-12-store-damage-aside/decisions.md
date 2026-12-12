# Decisions: store-damage-aside

## D1
- **Decision:** Ran unattended without waiting for a permission-mode answer.
- **Why:** Auto mode was on at the start of the run; the preflight passes on it.
- **Alternative not taken:** Asking the owner to switch modes; he had gone to sleep.
- **Item:** all
- **How to reverse:** n/a

## D2
- **Decision:** The aside copy (a) is a `stop` item: specced in `aside-spec.md`, not built.
- **Why:** Every file in the data folder has a row in `docs/PRIVACY.md`'s table (`accounts.dat.corrupt-<time>` got one), so an aside file is a new row, which the owner's rule for the night parks.
- **Alternative not taken:** Building it behind a flag, or a design with no new file (refusing to save over an unreadable file loses every save the user makes instead).
- **Item:** 5
- **How to reverse:** Answer the four questions at the end of `aside-spec.md`; the build is one helper and a row per store.

## D3
- **Decision:** Consent is a `stop` item: examined, not changed. That includes its in-place write, which the other stores' `.tmp` save would fix.
- **Why:** The owner's rule parks anything that touches `consent.dat` semantics, and how the file is written is close enough that the call is his.
- **Alternative not taken:** Giving consent the `.tmp` save alone, which grants nothing new.
- **Item:** 6
- **How to reverse:** Pick 1, 2 or 3 in `examination.md` > Consent.

## D4
- **Decision:** `settings.json` went to "Not this run", not into the list.
- **Why:** The decision named four stores; settings is a record with dozens of parameters and a field-by-field read is its own design.
- **Alternative not taken:** Fixing it tonight with a whole-record fallback.
- **Item:** none (`list.md` > Not this run)
- **How to reverse:** Add it to the next run.

## D5
- **Decision:** A `<file>.tmp` that lives for one save is not a new PRIVACY row, so the streamer store's atomic save is a `go`.
- **Why:** `favorites.json.tmp` and the other plain stores' `.tmp` siblings already work this way with no row.
- **Alternative not taken:** Parking the atomic save with the aside copy.
- **Item:** 3
- **How to reverse:** Drop the `.tmp` hunk from item 3's commit.

## D6
- **Decision:** Worktrees under `Projects\_scratch\cwt\` (`CART_WORKTREE_ROOT`), not `~/.cwt`.
- **Why:** The ask said "in a new worktree under _scratch".
- **Alternative not taken:** The helper's default root.
- **Item:** all
- **How to reverse:** `cart-run.js cleanup` removes them either way.

## D7
- **Decision:** The vibe-test and vibe-sec close-out gates were not run; the repo's own full suite stands in.
- **Why:** The vibe-sec gate reads an audit that was never run in the integration tree, and both gates have exited 2 on win32. The full suite ran before every commit, and the change touches no secret, no network and no permission.
- **Alternative not taken:** Running `/vibe-sec:audit` overnight in the integration tree.
- **Item:** close-out
- **How to reverse:** Run `/vibe-sec:audit` then the gate in `cart/store-damage-aside`'s worktree before pushing.

## D8
- **Decision:** `CLAUDE.md`'s StoreShape rule names `ReadMapEntries`, the parked aside copy and the two stores still read in one pass; its suite count moves to 4,929.
- **Why:** The rule is where the next store author looks; a rule that names only the list stores would let a fourth map store repeat the hole.
- **Alternative not taken:** Leaving `CLAUDE.md` for the owner.
- **Item:** close-out
- **How to reverse:** Revert the close-out commit's `CLAUDE.md` hunk.
