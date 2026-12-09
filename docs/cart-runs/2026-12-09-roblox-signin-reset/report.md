# Run report: roblox-signin-reset (1.43.1)

Attended run, 2026-12-09. Branch `spec/1.43.1-signin-reset`, from `8efd77e`. Nothing pushed.

## What landed

| Item | State | Commit |
|---|---|---|
| Spec and run list | done | `8ec0237` |
| 1. A refused sign-in is recognised and said | done | `28bb02d` |
| 2. One click resets Roblox's saved sign-in and launches again | done, class hold | `b715e1a` |
| 3. The reset runs without asking when no game is open | done, class hold | `1afd200` |
| 4. The new strings pass the translation verifier | done | `08a393e` (session-model read, eleven fixes), `6f0e3f9` (the English gained "before") |
| 5. Docs, disclosure and a whole green suite | done | this commit |
| 6. A live run on the owner's word | ran 2026-12-09, record in `live-run.md` | the fix it led to is in the commit that adds `live-run.md` |
| 7. The reset leaves the games open | done, class hold (the owner's ruling after item 6) | the commit that adds item 7 to the list |
| 8. A live run of the gentle reset | not run; waits for the owner's word | |

Suite on the branch's last tree: 4,616 unit + 27 harness passed, 0 failed (4,598 when this report was first written), 16 opt-in capture
tests and 1 harness test skipped by design. Each build item was verified by breaking the code its
acceptance line names and watching the test fail.

## What is open

- **Item 4 closed after this report was first written.** The branch was pushed on the owner's word
  (PR #339) and the cloud verifier judged all 128 pairs: 126 approve, and one overruled finding
  on one string. The run list's item 4 has the detail.
- **Items 2 and 3 are class hold:** the owner walks through both before a merge. Captures of the
  line's four states are in `captures/`.
- **Item 6.** Staging the refusal from `RobloxCookies.dat.aside-20261209` on a dev build, two
  refused sign-ins at most, each step on the owner's word.
- **Release steps,** each on the owner's word: push and PR, version bump to 1.43.1.0, the
  what's-new text and its sheets, the submission packet, tag, Store submission.

## Nits carried

- The opt-in button shares the reset button's grid cell in `MainWindow.xaml`.
- The Settings checkbox's failure path shows a stock `MessageBox`, copied from the feeds switch.
- The setting is read synchronously on the check's background thread.
- A resx comment calls the Resetting line Info tone; the code draws it as Warning.
- The automatic reset's path through the real UI dispatcher has no live run.

## Where the reasoning is

`docs/decisions.md`, three entries dated 2026-12-09. Spec:
`docs/superpowers/specs/2026-12-09-roblox-signin-reset-design.md`.
