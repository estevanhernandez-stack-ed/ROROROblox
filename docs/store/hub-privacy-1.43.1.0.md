# Hosted privacy page: RoRoRo 1.43.1.0

For the hub repo (`626Labs-LLC/626Labs-LLC.github.io`, `privacy.html`, the section under
`<h3 id="privacy-rororo">`). Source: `docs/PRIVACY.md` on `main` at `8691536`
(`git diff v1.43.0.0..8691536 -- docs/PRIVACY.md`: one new bullet in the summary, one clause in the
memory section, and the new section "Resetting Roblox's sign-in").

**The live section is current through 1.42.** Read on 2026-12-09: it carries the 1.41 and 1.42
passages (`Status.io` 5 times, `15 to 20` once) and hub issues #327 and #329 are closed. It says
nothing about the sign-in reset (`RobloxCookies` 0 times). 1.43.0.0 changed nothing in
`docs/PRIVACY.md`, so this handoff is the only one outstanding.

## 1. Where data lives: add to the end of the paragraph

After the paragraph's last sentence (it ends "encrypted with a password you set."), add:

```html
Since 1.43.1 RoRoRo can set aside one file that is not its own. When Roblox's own client refuses its sign-in on your PC ("Error Code: 403"), a button in RoRoRo closes the refused Roblox client and renames Roblox's saved sign-in file, <code>RobloxCookies.dat</code> in <code>%LOCALAPPDATA%\Roblox\LocalStorage</code>, to <code>RobloxCookies.dat.rororo-aside</code> in the same folder, so that Roblox makes a new one. RoRoRo never opens, reads, copies or sends that file. It does this without a click only if you turn on the setting for it, which is off until you do, and then only while no Roblox game window is open. At each launch RoRoRo also writes three facts about that file to its local log: whether it exists, its size, and when it was last written.
```

## 2. Removal: add before the sentence that starts "The app's own policy lists"

```html
One file can be left outside both folders: <code>RobloxCookies.dat.rororo-aside</code>, in <code>%LOCALAPPDATA%\Roblox\LocalStorage</code>, after a sign-in reset. Uninstalling RoRoRo does not remove it. Delete it yourself whenever you like.
```

## Unchanged

**What is collected**, **What touches the network** and **Third parties**. 1.43.1 contacts no new
address and adds no third party. The reset reads a log file the Roblox client wrote on the same PC
and renames one file there; nothing is sent.

## Deploy check

After the hub merges:

```bash
curl -s https://626labs.dev/privacy.html | grep -o 'RobloxCookies.dat.rororo-aside' | wc -l
```

Expect **2** (one in each passage). Not `grep -c`, which counts lines, and each paragraph is one
line.
