# Update Roblox before a batch — Checklist

> Cart checklist, 2027-01-01. Built from [`spec.md`](spec.md), section numbers in brackets. The build
> is unattended overnight on the owner's word ("take the rest overnight"). It uses local branches
> only: no push, no PR, and it never runs the real Roblox installer. The gate for each item is a
> Release build plus the full suite.

| # | Item | Spec | Stop class | Done when |
|---|---|---|---|---|
| 1 | Compat check reads Roblox's version; seen-working record | §1, §2 | go | `CheckAsync` parses the comma spelling, reads the handler first, and honours a seen-working version; the store is pinned in `AppDataRootPathPinTests`; tests cover both spellings and the record |
| 2 | Drift sentence on the Roblox line, cleared on a join; first ceiling raise | §3, §4 | go | Drift goes through the resolver after Update at Info; the ▲ strip is gone; a join records the version and clears the sentence; `roblox-compat.json` max is `0.751.0.7511608` |
| 3 | Ceiling job: `--raise-ceiling` and `compat-ceiling.yml` | §5 | **hold** | the tool's tests cover higher, equal, lower, garbage and a `mutexName` change; the workflow reads the released file, signs only on change, adds no secret |
| 4 | `IRobloxUpdater`, with the installer locator and the process seam | §6 | go | six results, each tested with a fake starter and a fake clock; never starts a process in tests |
| 5 | Update flow, the choice window, the Roblox line button, Tools and tray | §7, §11 | go | the window is themed, with Cancel as default, and fenced; Close uses `StopAccount` and never a tray client; the command is disabled under a strap and with no Roblox |
| 6 | Offer before a batch | §8 | go | offer only when behind (Pending + Newer), more than one target, a person's click, and no strap; Update first continues the same targets; `NoFeedInLaunchPathFenceTests` passes unchanged |
| 7 | Holds while updating | §9 | go | auto-rejoin skips, plugins refused with `roblox-updating`, startup waits; tests for each |
| 8 | A batch that meets an update anyway | §10 | go | the rest of the batch waits on a running installer, then resumes, with a cap |
| 9 | Strings in 8 cultures | §12 | go | every new key in the 8 JSON sources and regenerated; `CultureKeyParityFenceTests` passes |
| 10 | Docs and the run folder | §13 | go | PRIVACY row, features rows, decisions entries, coverage rows, the reviewer-letter draft; the Cart docs committed |

Item 3 is **hold** because it is a CI job that signs and publishes to every client with the compat
key. It stays on its branch for the owner's review.
