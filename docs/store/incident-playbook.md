# Incident playbook: the day Roblox breaks

> Written 2026-12-11 (roadmap Now 2). **Nothing in here has been run as an incident.** The
> known-issues push and the compat run have each been done on quiet days; the rest is the plan,
> and the parts that are guesses say so. Correct this page after the first real one.

**The drill, timed 2026-12-11 (section 5).** A true entry (`signin-403-on-this-pc-2026-12`,
`notify: false`, PR #353), on the owner's word:

| Step | Time (CST) | From the merge |
|---|---|---|
| PR merged | 20:15:17 | 0 |
| `compat` run ended, success (dispatched 20:15:39, run 48918065674) | 20:17:05 | 1 min 48 s |
| `releases/latest/download/known-issues.json` served the new bytes (polled every 5 s) | 20:17:19 | 2 min 2 s |
| A RoRoRo already running (Store 1.43.0.0, started 19:13:17) logged "Known issues: 4 entries, 2 with a notice, from the release." | 23:13:18 | 2 h 58 min |
| A fresh start | not measured | |

The running copy read it on its four-hour refresh, counted from its own start, not from the
push: four hours after 19:13 is 23:13 to the second. So the wait for a running app is up to four
hours, and depends on when it started, not on when the push went out. The fresh start was not
run: one RoRoRo at a time on this PC, and the sandbox has no network.

**The feeds are the first response. A binary is the second.** Store certification took about 32,
34, 26, 11 and 5 hours on 1.41, 1.42, 1.43, 1.43.1 and 1.44. A known-issues entry reaches a running app in four
hours at most, and a signed compat push reaches it at its next start. Past `compat` runs took 52
to 88 seconds.

## 1. Which case is it (ten minutes)

Ask three things before anything else: **is it everyone or one person, is it every account or
one, and does a browser launch work with RoRoRo closed.**

| Case | Who | What it looks like | Where the proof is | First response |
|---|---|---|---|---|
| **Roblox is down** | Everyone, with or without RoRoRo | Joins fail, the site errors | `status.roblox.com`; RoRoRo's top line reads "Roblox reports an outage" | Nothing to ship. Say so in Discord. |
| **The singleton name changed** | Everyone on the new Roblox client | The second launch brings the first window forward instead of opening. RoRoRo still reads "Multi-Instance on". Started the day Roblox updated. | Roblox's version in a Diagnostics snapshot is newer than yesterday's. The name is no longer `Local\ROBLOX_singletonEvent`. | Section 3: a compat push. No binary. |
| **Roblox shipped a bad client** | Everyone on that Roblox version, with or without RoRoRo | A crash, a freeze, a leak in the Roblox window itself | Roblox's DevForum; the same thing in a browser-launched client | Section 2: a known-issues entry with `robloxVersions`. |
| **The launch contract changed** | Every RoRoRo user, every account | No launch gets a client, and a browser launch still works | RoRoRo's log: the ticket or CSRF call answers an error on every account. The `auth-ticket-flow-validator` agent reads the flow against the spec. | A known-issues entry now, then section 4: this one needs a binary. |
| **One PC's Roblox data is bad** | One PC, every account, browser launches too | Roblox's box "Error Code: 403 ... during authentication" | Roblox's client log: 403 on `authentication-ticket/redeem` | Not an incident. 1.43.1's reset clears it (`docs/support/faq.md`). It becomes one only if many PCs report it the same day. |
| **Roblox is checking an account** | One account, or a few; the others run | "Press and hold" that never passes; the row's badge reads "Human check" | The row; Roblox's client log: 403 on `join-game`, then a challenge | Not ours to fix. `docs/support/roblox-human-check.md`; the entry `human-check-loop-2026-12` is live. |

Two traps. A 403 means three different things above: read which request got it. And a client
update the same day is a coincidence until the old client is shown working: check dates before
blaming Roblox.

**The version ceiling warns nobody today.** `knownGoodVersionMax` in `roblox-compat.json` has
read 0.729.24 since 2026-07-10 and no banner comes of it (roadmap Next 8). Do not wait for RoRoRo
to announce a bad Roblox version by itself.

## 2. The first 30 minutes

1. **A known-issues entry.** Edit `known-issues.json` on a branch: `id`, `postedAt`, `notify`,
   `title`, `symptom`, `workaround`; optional `rororoHelps` (feature keys `memory-watchdog`,
   `fps-caps`, `recycle`), `links` (absolute https only) and `robloxVersions` (`from` inclusive,
   `fixedIn` exclusive). `notify: true` raises a one-time notice in the main window for people the
   entry applies to; `false` only lists it under Tools, Known Roblox issues. Write what the person
   sees and what to do, in their words. Never "safe", never a promise about Roblox. CI fails a bad
   file (`KnownIssuesPublishingFenceTests`).
2. **Merge it, then run `compat`.** Actions, compat, Run workflow, on main. It validates the file
   with the app's own parser, signs it and attaches it to the release marked Latest. The compat
   file goes first, so a bad known-issues file cannot block a name push.
3. **Check it landed.** Download `known-issues.json` from `releases/latest/download/` and read
   your entry in it. In a running RoRoRo's log the line is
   `Known issues: N entries, M with a notice, from the release.`
4. **A Discord post** (the owner's): what people see, what to do right now, that a notice is on
   its way to the app. Same voice as the release posts, no jargon.
5. **A pinned GitHub issue**: one title people will search for, what is known, the workaround,
   and edits as it moves. Pinning and posting are the owner's click or his word.

A pre-release reaches nobody, and the app reads only the release marked Latest. If Latest changes
during an incident, the new one must carry the feed files; `release.yml` attaches them.

## 3. A singleton name change

It has not happened while RoRoRo has shipped, as far as this repo records. So this section is the
design, exercised once as a no-op (2026-08-30).

1. **Find the new name.** Not rehearsed, and no script for it exists in the tree. The name is a
   named Event a running Roblox client holds in its session's `BaseNamedObjects`; a handle
   lister run against `RobloxPlayerBeta` should show it. Write the method down here the first
   time it is done.
2. **Edit `roblox-compat.json`** on main: `mutexName`, and bump `generatedAt`. Raise
   `knownGoodVersionMax` in the same edit if the new client is otherwise fine.
3. **Run `compat`.** Clients read it at their next start, with a two-second budget. One that
   cannot fetch or verify keeps its last good name and says so only at Debug.
4. **Tell people to restart RoRoRo with Roblox closed.** A running RoRoRo holds the old name
   until it restarts. This belongs in the known-issues entry and the Discord post.

If the mechanism changed and not just the name (Roblox stops using a named object, or guards it),
no feed can express it. That is section 4.

## 4. When a binary is warranted

Only when the feeds cannot carry the fix: anything but a name or words. Typical: the launch
contract changed, the mechanism changed, RoRoRo itself does harm on the new client (loses data,
closes clients, loops).

- **Hotfix shape:** one item on its own branch, the full suite, then the release playbook as
  written, smoke and gate included. The gate is not skipped on a bad day unless the owner says
  so, and the release notes then say the built bits were not started.
- **Two channels, two clocks.** The direct download reaches wired installs within a day of the
  GitHub release going Latest and applies when the app next exits. The Store waits for
  certification. The standing rule is that GitHub goes Latest after the Store is live; going
  first on an incident is the owner's call that day, not a default.
- **A Store user cannot be told to install the sideload package.** It shares the Store build's
  identity and will not install beside it. The direct download is a separate install (the two
  side by side on one PC is not measured here; only one RoRoRo runs at a time either way). On a
  Store-only PC it starts with no accounts, because a Store-only install keeps its data inside
  the package folder. Moving accounts across is Settings' encrypted export and import. Say that
  before sending a Store user to Setup.exe.
- Keep the known-issues entry up until both channels serve the fix, then retire it with a
  second compat run.

## 5. The drill (run 2026-12-11; times at the top)

How it was run, and how to run it again:

1. Pick something true: a wording fix to a live entry, or a real entry with `notify: false`.
   Never a made-up issue. It reaches every user.
2. Note the merge time. Run `compat`. Note when the run ends and when
   `releases/latest/download/known-issues.json` serves the new bytes.
3. Leave one RoRoRo running and start a second PC's copy fresh. The fresh one should show it at
   start; the running one within four hours. Read both times off the log line in section 2.
4. Write the four times at the top of this page.

Answered by the drill: GitHub's download address served the replaced asset 14 seconds after the
run ended, and a running client reads on its own four-hour clock, so one that started just before
the push waits nearly the full four hours. Still not measured: a fresh start reading it.

## Also owed on Roblox's next client day

The three update-day runs from 1.41 (`docs/store/smoke-2026-11-26-roblox-feeds.md`): the update
notice and the batch hold have not been seen on a real update.
