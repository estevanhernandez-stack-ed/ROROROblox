# Notes for certification — reviewer letter (v1.48.0.0)

> **PREPARED 2027-01-01, NOT SUBMITTED.** Drafted from `git diff v1.47.0.0..main` (main `71bbde52`)
> before the stamp. The paste-ready text is `reviewer-letter-1.48.0.0.paste.txt`, from the greeting
> to `support@626labs.dev`; the text below the `---` is the same words (3,774 characters). **Partner
> Center only:** the Additional Testing Information page holds the v1.47.0.0 letter: select
> everything and replace it. The box takes 6,000 characters.
>
> **The 10.2.2 posture moved, and the letter leads with it.** Every letter from v1.22 to v1.47 said
> the Store edition ships "no plugin catalog and no discovery surface". #360 (held out of 1.45, 1.46
> and 1.47 for exactly that reason, `docs/decisions.md` 2026-12-14) puts a link to
> `626labs.dev/rororo-plugins.html` on the Store edition's Plugins page, and that page lists the
> input-sending plugins with their install links. The walkthrough link on the About page points at a
> video of one of them. The letter says the second half of the old sentence is no longer true, names
> the three plugins that send input, and keeps the parts that still hold: the app fetches nothing,
> shows no list, and installs only through Install from URL and the consent sheet. **The owner reads
> this wording before the Store commit.** If certification objects, the smallest change is to hide
> the Plugins link (and the walkthrough link) on the packaged build; both are one binding.
>
> **Section 2 needs no Roblox account.** All four links are visible on first run.
>
> **Before submitting (owed on the day):**
>
> 1. Re-measure section 3 on the stamped tree against `v1.47.0.0` (the manifest, the `.proto`, both
>    `NativeMethods.txt`, the input-synthesis grep, the new-URL grep, registry, process calls, file
>    writes, string counts). Measured 2027-01-01 on `71bbde52`: as written.
> 2. Re-count the paste file's characters if any words change (limit 6,000).
>
> No network trace is owed: 1.48 adds no request the app makes. The four links open in the browser.

---

Hello reviewer,

RoRoRo is a launcher that runs several Roblox clients side by side, each
signed in as a different account the user saved. This is v1.48.0.0.
Certification last saw v1.47.0.0, so this is one version's delta. The app
makes no new network request, and there is no new manifest capability, no
new plugin capability, and no input sent to any window. This version adds
four links that open in the user's browser. One of them makes a sentence in
our earlier letters untrue, so this letter starts there.

1. WHAT CHANGED

- NEW: the Plugins page has a link to our web page of RoRoRo plugins,
  https://626labs.dev/rororo-plugins.html. It shows only in the Store
  edition.
- NEW: the About page's Links list has three more links: help on our
  Discord server (https://discord.gg/xe2AFGJQMn), the Ur Task walkthrough
  video on YouTube (https://youtu.be/hXA3ou_kLHc), and our feedback form
  (https://626labs.dev/feedback/?app=rororo&v=<version>). The feedback
  address carries the app's name and version number, and nothing else.
- FIX: on the direct-download build, the "No plugins installed" message no
  longer draws over the plugin catalog. The Store edition has no catalog,
  so nothing changes there.
- TEXT: "626Labs" is now written without a space in three strings, and one
  Turkish word is corrected.

PLUGINS (POLICY 10.2.2): WHAT CHANGED

Our letters through v1.47 said the Store edition ships no plugin catalog
and no discovery surface. The first half is still true. The second half is
no longer true, and we want to say so plainly.

The Plugins page now has one link to a page on our website that lists our
plugins with their install links. Three of them (Ur Task, Ur OCR and Ur AFK)
send keystrokes or clicks to Roblox windows for the user. That is why they
are separate programs and not part of this app. The walkthrough video on
the About page shows Ur Task.

What did not change:

- The app fetches nothing for this. The link opens the page in the user's
  default browser. The app reads no catalog and shows no list of plugins.
- Installing takes the same path as before. The user copies a link from the
  page, pastes it into Install from URL, reads the consent sheet that lists
  what the plugin asks for, and clicks Install. Nothing installs without
  that click, and the SHA-256 check is unchanged.
- The app itself still sends no input to any window and injects into
  nothing.

2. HOW TO SEE IT

Open Plugins: the link is under the Install from URL box. Open About: the
three links are in its Links list. Each opens the default browser. None
needs a saved account or Roblox.

3. NOTHING ELSE MOVED

Measured against the v1.47.0.0 tag on the 1.48 tree, not assumed:

  - Package.appxmanifest, plugin_contract.proto and both NativeMethods.txt
    are unchanged.
  - Network: the app makes no new request. The only web addresses in added
    lines of shipped source are the four links above, and the app opens
    each in the browser on a click. It does not fetch them.
  - Input synthesis and native calls: in every added line of shipped source
    the count of SendInput, keybd_event, mouse_event, SetWindowsHookEx,
    SendMessage, PostMessage, WriteProcessMemory, OpenProcess, DllImport and
    LibraryImport is zero.
  - Registry: no added line of shipped source touches it.
  - File writes: none added.
  - Process starts: none added beyond opening the four links, through the
    same open-in-browser calls the app's other links use.
  - Text: 4 new English strings and 2 reworded ones, each in the eight
    other languages.

The app still launches the official Roblox client unmodified and injects into
nothing. It is not affiliated with, endorsed by, or sponsored by Roblox
Corporation.

Thank you,
626 Labs LLC
support@626labs.dev
