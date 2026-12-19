# Hosted privacy page: RoRoRo 1.46.0.0

For the hub repo (`626Labs-LLC/626Labs-LLC.github.io`, `privacy.html`, the section under
`<h3 id="privacy-rororo">`). Source: `docs/PRIVACY.md` on `release/1.46.0.0`
(`git diff v1.45.0.0 -- docs/PRIVACY.md`: one new file row, `client-log-samples\`, and two sentences
corrected that said no line of Roblox's log is kept).

**The live section is current through 1.45.** Read on 2026-12-18: it carries the 1.45 set-aside and
plugin-update passages (`corrupt` 3 times, `manifest` 2 times), and says nothing about log copies
(`client-log` 0 times, `samples` 0 times). One of its sentences is false from 1.46 on: "No line of
Roblox's log is kept, and nothing about it is sent anywhere;".

## 1. Where data lives: replace one sentence

Find, in the paragraph about Roblox's client log:

```html
No line of Roblox's log is kept, and nothing about it is sent anywhere; an alert you already set up now says the reason.
```

Replace it with:

```html
Nothing from Roblox's log is sent anywhere; an alert you already set up now says the reason. Since 1.46, when Roblox refuses a join in a way RoRoRo has no sample of, RoRoRo keeps that line and up to 20 lines on each side in a <code>client-log-samples</code> folder beside its other files, with cookie and sign-in ticket values removed. Roblox user ids, place ids and server ids stay in the copy. It keeps at most 10 such files and none older than 30 days; they are never sent anywhere and are not in the support bundle.
```

## Unchanged

**What is collected**, **What touches the network**, **Third parties** and **Removal**. 1.46 adds no
host and no third party. The desktop notification that drop and check alerts now show by default is
a Windows notification on the PC, not a network call.

## Deploy check

After the hub merges:

```bash
curl -s https://626labs.dev/privacy.html | grep -o 'client-log-samples' | wc -l
```

Expect **1**. Not `grep -c`, which counts lines, and the paragraph is one line.

## If the owner changes the privacy page before publishing

If `docs/PRIVACY.md` changes before the 1.46 Store submission is published, this passage is
rewritten from the changed section before the hub issue is acted on.
