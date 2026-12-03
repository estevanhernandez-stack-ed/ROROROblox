# Notes for certification — reviewer letter (v1.42.1.0)

> **PREPARED 2026-12-03 on `docs/release-1.42.1`, NOT SHIPPED.** The paste-ready text is
> `reviewer-letter-1.42.1.0.paste.txt`, from the greeting to `support@626labs.dev`. **Partner Center
> only:** `submit_write.py` never sends `notesForCertification`. The box is on the product-level
> **Additional Testing Information** page and holds the v1.42.0.0 letter: select everything and replace
> it.
>
> **Section 3 was measured on `21e2dd3` and on this branch at `cf07f52` against `v1.42.0.0` on
> 2026-12-03**, same result (`submission-packet-1.42.1.0.md` section 7 has the commands). The branch
> adds five translated resx values to `21e2dd3`. Re-run the commands on the tagged commit; only the
> manifest's Version attribute should move.
>
> **Why this letter names `OpenProcess`.** The grep the letter has always quoted counts it, and 1.42.1
> adds one call and its declaration in `Core/Diagnostics/ProcessParent.cs`, with
> `PROCESS_QUERY_LIMITED_INFORMATION` only. The letter says what it is instead of claiming zero.
>
> **Section 1 says what was measured.** The first bullet describes Roblox's check appearing under
> another account's name. It does not say a launch signed in as another account: that was never shown
> (`docs/decisions.md`, 2026-12-03).
>
> **Section 4 is the dev-build pass of 2026-12-03 12:36**, restated as steps a reviewer can do.

---

Hello reviewer,

RoRoRo is a launcher that runs several Roblox clients side by side, each signed
in as a different account the user saved. This is v1.42.1.0. Certification
last saw v1.42.0.0, so this is one version's delta: a fix to which launches the
app lets reuse a background Roblox process, and a clearer state for an account
Roblox keeps refusing. No new host, no new capability.

1. WHAT CHANGED

- FIXED: v1.42.0.0 followed a launch that the official Roblox client hands to
  its own windowless background process. That process keeps the account name
  it loaded when it started. So when the user closed one account's game and
  launched a different account, Roblox's own human-verification screen could
  appear under the first account's name. The app now reads which process
  started the background process (read only) and matches it to the game it saw
  exit. Only the account whose game left that process may reuse it. Any other
  launch is held before anything is requested from Roblox, and the existing
  notice line in the main window tells the user which account to launch first.
- CHANGED: when Roblox has refused an account (401 or 403), the app has waited
  five minutes, and Roblox refuses it again, the account's row reads "Sign in
  again" and its Launch button opens the app's existing sign-in window instead
  of starting a join. A plugin's launch request for that account is answered
  with a failure message.

2. WHAT A CODE REVIEW WOULD FIND

Three new native imports in one new file (Core/Diagnostics/ProcessParent.cs),
all read-only inspection of the user's own Roblox client processes: kernel32
OpenProcess with PROCESS_QUERY_LIMITED_INFORMATION only, ntdll
NtQueryInformationProcess (ProcessBasicInformation) to read the parent process
id, and kernel32 CloseHandle. The app already opened Roblox processes the same
way to read their command lines. It never writes to a process, injects into
nothing, and sends no input.

No new registry access, no new file read, no new network address.

Ending processes: unchanged in kind. Before a launch the app still ends idle
windowless Roblox processes that Roblox's record does not name, as in
v1.42.0.0. A held launch requests nothing from Roblox.

3. NOTHING ELSE MOVED

Measured against the v1.42.0.0 tag on 2026-12-03, not assumed:

  - Package.appxmanifest: no change but the Version attribute. No new
    capability.
  - plugin_contract.proto and both NativeMethods.txt: unchanged. No capability,
    consent prompt or RPC.
  - Network: no new host and no new address in added lines of shipped source.
    A held launch and a "Sign in again" row each send fewer requests than
    before.
  - Input synthesis: in every added line of shipped source the count of
    SendInput, keybd_event, mouse_event, SetWindowsHookEx, SendMessage,
    PostMessage and WriteProcessMemory is zero. OpenProcess appears twice (its
    declaration and one call, query-limited access), and the three DllImport
    lines are the ones named above.
  - Registry: no new read or write.
  - Text: four new strings in English and the six translated languages.

The app still launches the official Roblox client unmodified and injects into
nothing. It is not affiliated with, endorsed by, or sponsored by Roblox
Corporation.

4. HOW TO SEE IT

The fix shows only with Roblox running: sign in two saved accounts and launch
both. Press Stop on the first account, then Stop on the second. Launch the
first: the launch is held, and the line at the top of the main window names
the second account. Launch the second: it opens. Launch the first again: it
opens. "Sign in again" appears only for an account Roblox is refusing.

Thank you,
626 Labs LLC
support@626labs.dev
