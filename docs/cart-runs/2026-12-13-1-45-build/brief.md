# Run Brief: 1-45-build

## Ask
The owner, 2026-12-13 8:58 PM: "start building the 1.45 list". Then, to the session's recommendation of an unattended run (12 items, 9 PM): "yes run it unattended".

## Source
- **Kind:** an existing, ruled run list
- **Location:** `docs/cart-runs/2026-12-11-plugin-update-notices/` (brief.md, design.md, evidence.md, list.md) on `spec/plugin-update-notices`, pushed at `624ef861`. Every item below points at its item there; that file holds the full What / Acceptance / Verify.

## Intent
Build RoRoRo 1.45's plugin work: Roadmap Now 3 (plugin update notices, option B), its two defects, and `RequestInstall` (issue #362), on local branches, ready for the owner's review.

## Done when
- Every go item is merged into `cart/1-45-build` with the full suite green after it.
- Every hold item is built and checked on its own branch.
- `report.md` says what was built, what is held, what was parked, and what was seen only in tests.

## Out of scope
- Source list item 1 (anonymous GitHub requests), item 5's one real read, item 11's real smoke run, item 12 (a live update). Each needs the owner's word on its own.
- The release itself: version stamp, packages, lanes, Store submission.
- The library plugin (its own repo, after 1.45 ships).
- Any push, PR, or dashboard task status change.

## Inferred
- **Base:** `spec/plugin-update-notices` with `origin/main` merged (`1f4855fe`). The branch was 32 commits behind, and #357 rewrote `ConsentStore.cs`, which item 3 extends. (from: the start-of-run confirmation)
- **Item numbers keep the source list's numbers** so the two files cross-reference without a table.
- **Stop classes:** the source list's go/hold are kept. Item 13 is upgraded to `hold`: it adds a plugin capability (a permission surface) and is held for the owner's walkthrough; item 14 depends on it. (from: unattended-run.md § Stop classes)
- **Per-item check:** the repo's full gate, `dotnet build ROROROblox.slnx -c Release` then `dotnet test ROROROblox.slnx -c Release --no-build`, run in the item's worktree. (from: CLAUDE.md, the owner's rule "full suite before every commit")

## Mode
Unattended. Trigger: the owner's confirmation of the recommendation (12 items, 9 PM). Auto mode was on at start (permission preflight passed).

## Rules carried from the ask
- Never launch RoRoRo or Roblox. No request to a real plugin address.
- Never hand-edit a culture resx: add keys to `docs/store/translations/ui-<culture>.json` and run `python scripts/gen-culture-resx.py <culture>` for de, es, fr, id, pl, pt-BR, ru, tr.
- Repo CLAUDE.md hard rules hold, including the fences, `AppDataRoot`, `StoreShape`/`StoreAside`, the typed-client handler rows, and the RPC capability map.
