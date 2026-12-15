# Security policy

RoRoRo keeps a Roblox session cookie for every account you save. A report about how it protects them is welcome, and it gets a private reply.

RoRoRo never sees a Roblox password. Sign-in happens on Roblox's own page, inside a WebView2 window, and RoRoRo keeps only the session cookie that page sets.

## Supported versions

Only the latest release gets security fixes. That is the current Microsoft Store version, or the latest [GitHub release](https://github.com/estevanhernandez-stack-ed/ROROROblox/releases) for a direct install. On an older version, update first and check that the issue is still there.

## Report a vulnerability

Report it privately. Do not open a public issue for a security problem.

**Email:** estevan@626labs.dev

Include:

- What the issue is and what it lets someone do.
- The shortest steps that reproduce it.
- The RoRoRo version, and whether it is the Store install or the direct download.
- The Windows version you reproduced it on.

Do not send a real session cookie or a copy of `accounts.dat`. A support bundle holds account names and Roblox user ids, so send one by email only, never on a public page.

### Encrypted email

Use the maintainer's GPG key for details you would not put on the wire in plain text.

- **Fingerprint:** `E52F 4A54 4426 1AE7 0D12  D817 B928 75D4 F623 6B8A`
- **UID:** `Estevan Hernandez <estevan@626labs.dev>`

```bash
gpg --keyserver hkps://keys.openpgp.org --recv-keys E52F4A5444261AE70D12D817B92875D4F6236B8A
```

Check the full 40-character fingerprint before you encrypt. A short key ID is not enough.

## What happens after you report

- **Acknowledgement:** within 7 days. Best effort: this is a one-maintainer project.
- **Triage and first assessment:** within 14 days.
- **Private fix window:** up to 90 calendar days from the report.
- **Public disclosure:** at the fix release or at the 90-day mark, whichever comes first.

If 90 days pass with no fix and no agreed extension, you are free to publish. Tell us first, so a notice is ready for users.

## Scope

**In scope:**

- The RoRoRo app: everything under `src/`.
- The account vault: `accounts.dat` and its backup, encrypted with Windows DPAPI for the current Windows user.
- Sign-in capture: the WebView2 window that loads Roblox's sign-in page and reads the session cookie.
- Account export and import: the passphrase-protected bundle (PBKDF2-HMAC-SHA256 and AES-GCM).
- The signed feeds: `roblox-compat.json` and `known-issues.json`. Each ships with a detached ECDSA P-256 signature that the app checks before it uses the file.
- The plugin system: the named pipe that plugins connect to, the capability check on every call, and the consent records in `consent.dat`.
- The release pipeline: `.github/workflows/` and the update channel for direct installs.

**Out of scope:**

- Roblox Corporation's services, sign-in flow and APIs. Report those to Roblox.
- Evasion, injection and client patching. The Store build never synthesizes input and never injects into the Roblox client, by design.
- A plugin's own code. Report that in the plugin's repository.

## Not findings

- **"RoRoRo has no master password."** That is a design choice. Your Windows account is the trust root.
- **"Another program running as the same Windows user can read the vault."** DPAPI ties the vault to the Windows user, so software that runs as you can ask Windows to decrypt it. That is how DPAPI works, and it is the documented boundary.
- **"The vault file does not open on another PC."** That is DPAPI doing its job. Use the passphrase-protected export to move accounts.

## Safe harbor

We do not pursue legal action against a researcher who:

- Makes a good-faith effort to follow this policy.
- Reports privately first and gives us the window above.
- Does not access, change or destroy data beyond what the demonstration needs.
- Does not deny service to other users or disrupt them.

If you are not sure whether something is covered, email first and ask.

## References

- [`docs/PRIVACY.md`](docs/PRIVACY.md): what RoRoRo stores and what it sends.
- [`docs/security-audit-2026-05-04.md`](docs/security-audit-2026-05-04.md): the v1.1 audit and the v1.3.x re-scan.
- [`docs/architecture.md`](docs/architecture.md): the stores, the plugin host and the data flow.
