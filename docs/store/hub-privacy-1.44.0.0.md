# Hosted privacy page: RoRoRo 1.44.0.0

For the hub repo (`626Labs-LLC/626Labs-LLC.github.io`, `privacy.html`, the section under
`<h3 id="privacy-rororo">`). Source: `docs/PRIVACY.md` on `spec/now1-say-why-not-landed`
(`git diff v1.43.1.0 -- docs/PRIVACY.md`: one new bullet in the summary, one sentence on the
`session-history.json` row, and the new section "Saying why an account did not land").

**The live section is current through 1.43.1.** Read on 2026-12-11: it carries the sign-in reset's
two passages (`RobloxCookies.dat.rororo-aside` twice) and hub issue #349 is closed. It says nothing
about reading Roblox's client log (`Roblox\logs` 0 times).

## 1. Where data lives: add to the end of the paragraph

After the paragraph's last sentence (it ends "its size, and when it was last written."), add:

```html
Since 1.44 RoRoRo also reads the log files Roblox's own client writes in <code>%LOCALAPPDATA%\Roblox\logs</code>, read-only, about every 30 seconds while a Roblox client it started is running. It looks for five kinds of line (a refused join, Roblox's human check, a join, a disconnect and a lost connection) so that the account's row can say why it did not land. It keeps what happened, Roblox's disconnect code and the time: in memory, in its local log, and as one fixed word and the code on that session's row in <code>session-history.json</code>. No line of Roblox's log is kept, and nothing about it is sent anywhere; an alert you already set up now says the reason. RoRoRo never changes anything in Roblox's folders for this and never presses, clicks or types in the Roblox window.
```

## Unchanged

**What is collected**, **What touches the network**, **Third parties** and **Removal**. 1.44
contacts no new address, adds no third party and leaves no new file anywhere.

## Deploy check

After the hub merges:

```bash
curl -s https://626labs.dev/privacy.html | grep -o 'why it did not land' | wc -l
```

Expect **1**. Not `grep -c`, which counts lines, and the paragraph is one line.

## If the owner changes the privacy page before publishing

The Store submission for 1.44 is held unpublished after certification so that `docs/PRIVACY.md`
can still change. If it does, this passage is rewritten from the changed section before the hub
issue is acted on.
