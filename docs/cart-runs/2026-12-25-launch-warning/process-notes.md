## /build

Autonomous build, 2026-12-25, 19:49 to 22:05 CST. Worktree `%USERPROFILE%\.cwt\rrr-launch-warning`, branch
`feat/launch-warning`, cut from main `276af2d7`. Each item went to a Sonnet worker, one at a time. The
orchestrator checked each report against the item's acceptance lines and the commit before ticking it.

- **Items completed:** 12 of 12.
- **Suite:** 5,203 unit tests before, 5,440 after. 29 harness tests before and after. 0 fail on the final tree.
- **Commits:** 18 on the branch, nothing pushed. Push, PR, merge and tag are held for the owner's word.

### Revisions during the build

No checklist item was split or reordered. Item 5's worker found 3 gaps in the spec. The orchestrator checked each
one against the code and sent the fixes back into item 5:

1. Auto-rejoin stopped the dropped client before the launch that the rule refused. In the one-window state that
   would close a game window and never bring it back. The check now runs before the stop. A refused rejoin keeps the
   client and tries again on the next tick, which departs from the PRD's "drop". **This waits for the owner's
   confirmation.**
2. A startup launch exists (`LaunchMainOnStartup`). It is now automatic and refused.
3. Plugin autostart runs before the tray's first status. Until that status arrives, the check answers Go.

The orchestrator changed 2 things itself:

- The `OneWindow_BatchCut` English. The spec's text read "1 more were left out" for a batch of 2.
- The warning's width, from 560 to 700 px. At 560 px, French, pt-BR and German wrapped Cancel alone onto a second
  row. The render test now checks all 9 languages.

The full list of differences from the spec is the "Corrected in /build" banner in `spec.md`.

### Checkpoints

All 3 checkpoints (after items 4, 8 and 11) reported a green suite. The build did not wait at them: the checklist
says to go on unless something failed.

`LibraryPulseRenderTests` failed in 2 of 3 full runs during item 8, a different test each time. The class passes
alone, and it was green in every later run.

### Not run

- **Every live run.** The owner's Store RoRoRo 1.46 was running with 6 Roblox clients all evening. RoRoRo runs one
  copy at a time, so no worker started a dev build. These were not driven live:
  - the tray toggle;
  - the banner's buttons;
  - the warning in a real one-window state.
- **The release smoke walk.** It cannot open this window. The reason is in `docs/ui-coverage.json`.
- **The translation verifier**, on the 17 `OneWindow_*` keys, the banner sentence and the Start anyway text. It
  runs before the 1.47 tag.
- **The enforcer gates** (`/vibe-test:gate`, `/vibe-sec:audit` and its gate). Their result is "not evaluated". The
  build's own gates ran instead: the full suite before every commit, the repo's secret scan and local-path guard,
  and the vulnerable-package check (9 of 9 projects clean).

### Process gaps

- Item 6's worker wrote the window code before its tests. It then stubbed the code back and watched 27 tests fail.
  That proves the tests can fail, but it is not test-first.
- Item 10's worker added the reason-code constant before its red run, so that run had no compile-failure stage.

### Known leftovers

- A flagged (follow-the-main) account can keep the held row text after the state ends, if the main is not joinable
  at that moment.
- When a batch launch fails, the batch's fallback banner says "dispatched". That wording is unchanged from before
  this build.
- The repo `CLAUDE.md` has no hard-rule line for the required `OneWindowMode` and its source fence.

### Impressions

The pure rule, the required parameter and the source fence held. Every launch path added later must choose a mode,
or the build fails. The workers' most valuable output was the 3 spec gaps found by reading the code around the call
sites. The plan alone would have shipped an auto-rejoin that closes a game window.
