# Hosted privacy page: RoRoRo 1.48.0.0

For the hub repo (`626Labs-LLC/626Labs-LLC.github.io`, `privacy.html`, the section under
`<h3 id="privacy-rororo">`). Source: `docs/PRIVACY.md` on `docs/1.48-notes-letter`
(`git diff v1.47.0.0 -- docs/PRIVACY.md`: one sentence added to the paragraph that says RoRoRo makes
no other network connections).

**The live section is current through 1.46.** Read on 2027-01-01: it carries the 1.46 passage
(`client-log-samples` once), and no sentence in it is about links that open in the browser. 1.47
changed nothing in `docs/PRIVACY.md`.

## 1. What touches the network: add one sentence

Find the end of the paragraph that starts `<strong>What touches the network.`:

```html
Discord's playing status uses a local pipe to the Discord app on your PC, which is not a network connection.
```

Add after it, in the same paragraph:

```html
Since 1.48, the About page's links (help on the 626Labs Discord, the Ur Task walkthrough on YouTube, the 626Labs feedback form) and the Store edition's link to the plugin page on 626labs.dev open in your browser; RoRoRo does not fetch them. The feedback link carries RoRoRo's version number in its address, and nothing else about you.
```

## Unchanged

**What is collected**, **Where data lives**, **Third parties** and **Removal**. 1.48 adds no request
the app makes, no file and no third party. Discord and YouTube are reached only in the user's browser,
on a click.

## Deploy check

After the hub merges:

```bash
curl -s https://626labs.dev/privacy.html | grep -o 'Since 1.48, the About page' | wc -l
```

Expect **1**. Not `grep -c`, which counts lines, and the paragraph is one line.

## If the owner changes the privacy page before publishing

If `docs/PRIVACY.md` changes before the 1.48 Store submission is published, this passage is
rewritten from the changed section before the hub issue is acted on.
