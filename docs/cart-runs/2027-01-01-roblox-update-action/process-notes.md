# Process Notes

## /scope

- 2027-01-01, 22:05 to 22:30 CST. Autonomy fully-autonomous, Architect persona, builder mode. The owner picked item 8 over 7 ("scope 8 first").
- Evidence read first from the tree (`evidence.md`). The headline facts: the drift banner cannot fire (comma version spelling), and the ceiling is from July.
- Three owner calls, one question each: the ceiling stays; it is raised automatically when Roblox ships (chosen over an owner-confirm step, with the consequence stated first); with games open, offer both close-and-update and keep-them-with-a-warning.
- The problem came from the owner, not the roadmap: "update starts in the middle of batch launch and fails". The mechanism is not shown; the scope names a likely gap (the 30-min check cadence) as unmeasured.
- Cuts marked Assumed: no update without a click, no web download, no version management, none under a strap.
- One deepening round (the owner asked: "lets take on the questions"), three questions, one at a time. His first answer reframed the cadence question: the banner clears locally on a successful launch, so the job's timer stopped mattering much. Plain wording. Update Roblox also in Tools and the tray, not on a single launch.

## /prd

- 2027-01-01, 22:44 CST, on "run the prd". Written autonomously per the fully-autonomous profile; no interview round. 11 calls marked Assumed and listed at the foot.
- Added beyond the scope: the terms table (installed = handler version, behind = numerically lower, parity), four result states for the update, a 5-minute cap that ends the wait (the wait itself ends on parity), the game-window choice with Cancel as default, automatic launches held during the update (plugin reason `roblox-updating`), the seen-working record as a small local file, and the job never lowering the ceiling or touching `mutexName`.
- Edge cases worth the owner's eye: an installer already running, a rollback on Roblox's side, keep-them then launch another account (depends on spike question 3), offline.
- The mid-batch hold stays Assumed pending the spike.
