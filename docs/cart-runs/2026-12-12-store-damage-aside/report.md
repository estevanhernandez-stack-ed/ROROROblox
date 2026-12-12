# Run Report: store-damage-aside

4 merged, 0 held, 0 parked, 2 stopped.

**The verdict:** three of the four map-shaped stores had the list stores' hole in its other form, an entry of the wrong type, and all three are fixed on a local branch. The aside copy is specced and waits on four answers from you. Consent is examined and waits on one.

## Ready to push
- **Integration branch:** `cart/store-damage-aside` (base `ab9f862a`, `origin/main` at the start)
- **Commits:**
  - `1ee00978` docs(stores): examine the map-shaped stores, spec the aside copy
  - `5f0aedc5` fix(stats): one wrong-typed entry costs that entry, not the rollup
  - `3d48545a` fix(streamer): one wrong-typed entry costs that name; save atomically
  - `be994290` fix(icons): one wrong-typed entry costs that icon, not the cache
  - plus one merge commit per item and the close-out commit (`docs/decisions.md`, `CLAUDE.md`, this run folder)
- **Checks:** full suite (`dotnet build ROROROblox.slnx -c Release`, then `dotnet test ROROROblox.slnx -c Release --no-build`) green before every commit; last run 4,929 unit + 27 harness pass, 19 + 1 skipped by design. 23 new cases were red on `ab9f862a` before each fix and green after (10 session stats, 7 streamer, 6 icon cache). A mutation removing the session-stats backfill guard fails a test. Close-out gates: vibe-test not run; vibe-sec not evaluated (no audit run in the integration tree, D7).

To push and open the PR:
```bash
git -C "<repo>" push -u origin cart/store-damage-aside:cart/store-damage-aside
gh pr create --base main --head cart/store-damage-aside --title "fix(stores): a map store is read entry by entry" --body-file <body>
```
Pushing waits for your say-so. Then read main's CI to the end after the merge.

## Waiting on you
None held. Two answers wanted, both in the stopped items below.

## Parked
None.

## Stopped
- **Item 5: set a copy aside before an unreadable store file is replaced**
  - Surface: a new file in the data folder, so a new row in `docs/PRIVACY.md`'s table (your rule for the night).
  - What it would take: `aside-spec.md`. One helper beside `StoreShape`, a stamp recorded at each load that left something behind, a rename to `<file>.corrupt-<time>` at the next save (the vault's stamp), one Warning line, a PRIVACY row, a test row per store. About a sitting. Four questions at the end of the spec: which reads count (recommended: any read that left something behind), cleanup (recommended: never, like the vault's), consent in or out (recommended: in, set aside still encrypted), and the PRIVACY row's wording.
- **Item 6: consent**
  - Surface: `consent.dat` semantics.
  - What it would take: pick one of three in `examination.md` > Consent. Today one damaged record, or a file that will not decrypt, makes every plugin ask again (safe), and the next grant then writes a file with only that plugin in it, so the others' records and autostart switches are gone for good. It also writes in place.

## Decisions to skim
Full ledger: `decisions.md`. Highest stakes:
- D2: the aside copy is spec-only, because any aside file is a PRIVACY row.
- D3: consent untouched, its in-place write included.
- Session stats: a wrong-typed record turns the backfill latch on when totals survive, or the next start would count the last 100 history rows twice (`5f0aedc5`).
- D4: `settings.json` has the same hole and the biggest blast radius of anything found (one wrong-typed setting resets every setting, silently). Not built; it needs its own design.

## Left untouched
- `.claude/worktrees/` (untracked in your checkout at the start; not touched).
- Your checkout stayed on `main` at `ab9f862a`. This run folder also sits there untracked, as the run helper made it; the committed copy is on `cart/store-damage-aside`.
- Worktrees: `Projects\_scratch\cwt\rororoblox-store-damage-aside\int` (integration). Item worktrees were removed as they merged. `cart-run.js cleanup --run docs/cart-runs/2026-12-12-store-damage-aside` after your review.
- Nothing launched: no RoRoRo, no Roblox, no Sandbox, no download. Your Store RoRoRo, your main and its tray client were not touched.

## Morning addendum (06:14 onward, owner present)

The owner answered: aside copy as recommended (A1, B1, C2, D as drafted), consent option 1, and build the settings fix. Items 5 and 6 are superseded by three new items, all merged on this branch:

- **Item 7** `46aae932` fix(settings): one wrong-typed setting costs that setting, not all. 7 cases red on the old read.
- **Item 8** `bb645768` fix(consent): one bad record costs that plugin's consent, not all. 9 cases red on the old read; the "ambiguous record grants nothing" rule is mutation-checked. Includes a `.tmp` save the owner did not name (grants nothing new; drop it if unwanted).
- **Item 9** `07c3ae5a` feat(stores): set a damaged store file aside before saving over it. 21 cases, 9 fail with the call off. PRIVACY row added. Differs from the spec text in one place: a file held open is copied aside instead of stopping the save; only a file that can be neither moved nor copied stops it.

Full suite after item 9: 4,967 unit + 27 harness pass.

**Found while building, not changed:** favorites, private servers, history and settings still read an I/O error (the file locked by another program at that moment) as empty, and the next save writes over every row. Not set aside either, since nothing was read. The next hole.
