# Spec: set a store file aside before saving over what could not be read

Status: **approved and built** (2026-12-12, 06:14: the owner took every recommendation: A1, B1, C2, D as drafted). Built as `Core/StoreAside.cs`, called first in each listed store's save; `StoreAsideTests`. Where the build differs from the text below: a file that cannot be moved is copied aside instead, and only a file that can be neither moved nor copied stops the save. The PRIVACY row names the seven stores and says the consent copy stays encrypted.

## The problem, in one line

A store file RoRoRo cannot read is read as empty, and the next save writes over it: whatever was in it is gone, including the case where a person could have opened it in Notepad and fixed one comma.

## The rule

**Before a save replaces a file whose last read could not use all of it, the file on disk is renamed to `<file>.corrupt-<time>`, and then the save goes ahead.** `<time>` is UTC, `yyyyMMdd-HHmmss`, the stamp `AccountStore` already uses for `accounts.dat.corrupt-<time>` (`src/ROROROblox.Core/AccountStore.cs:841`), so the data folder has one pattern for "RoRoRo set this aside".

- **Which reads count** (owner's choice A, below). Recommended: any read that left something behind. The file was not JSON (`ListFileState.Unreadable`), was JSON with no list or a null section (`NoList`, a missing section), or had entries dropped (`Dropped > 0`).
- **When:** at the save, never at the read. A run that only reads never makes a copy, and a file that is never saved over is never renamed. The store remembers, from its last read, that the file held more than it used; the save checks that the file on disk is still the one it read (same length and last-write time) before renaming it, so a file the user replaced in between is not set aside.
- **Rename, not copy.** One move, then the ordinary `.tmp`-and-rename save. If the rename fails (the file is open elsewhere), the save does not go ahead and the store keeps its in-memory rows for that run, logged once; nothing is lost and nothing is overwritten.
- **Once per file per run.** After the save the file on disk is good, so a second aside needs new damage.
- **Never read again, never deleted.** Same as the vault's. RoRoRo does not look at them, offer them, or clean them up (owner's choice B).
- **Said once at Warning, file names only:** `{File} could not be read in full; it was set aside as {Aside} before saving.` Never a path, never content.

## Which stores

| Store | In | Why |
|---|---|---|
| `favorites.json` | yes | the user's library |
| `private-servers.json` | yes | links the user pasted; a soft credential, so the aside holds one too |
| `session-history.json` | yes | 100 rows of history, and the stats backfill's source |
| `session-stats.json` | yes | lifetime totals that cannot be rebuilt past the last 100 history rows |
| `streamer-identities.dat` | yes | friends' invented names, which must not change on stream |
| `game-icons.json` | **no** | a cache; everything in it is fetched again |
| `consent.dat` | owner's choice C | see `examination.md` > Consent |
| `settings.json` | not this spec | its read is one typed pass and needs its own fix first (`list.md` > Not this run) |
| `accounts.dat` | already has its own | the Damaged path and Start fresh |

## Where it lives in the code

- One helper beside `StoreShape`: `StoreAside.SetAsideBeforeSave(string path, FileStamp seen, ILogger?)`, returning the aside's name or null. The path is the store's own `_filePath`, which already comes from `AppDataRoot.Combine`, so there is no new `SpecialFolder.LocalApplicationData` site and `AppDataRootFenceTests` is unchanged; the aside is a sibling of a file that already has a row in `AppDataRootPathPinTests.SiteTable`.
- Each store's load records a `FileStamp?` (length, last-write UTC) when the read left something behind; each save calls the helper first when it holds one, then clears it.
- Tests: a row per store in `StoreSalvageTests` (unreadable, wrong shape, dropped: the aside exists with the original bytes, the new file has the good rows, the warning names both files and no path); the "file changed in between" case; the rename that fails (file held open: no save, rows kept, one warning); a read-only run makes no aside; a second save in the same run makes no second aside; `RORORO_DATA_DIR` isolation holds (the aside lands in the test folder).

## What changes for the user

- `docs/PRIVACY.md` gets one row: "`<store file>.corrupt-<time>`: a copy of a store file RoRoRo could not read in full, set aside before saving over it. It holds whatever that file held (for `private-servers.json`, private-server links). RoRoRo does not read it again; delete it yourself." **This is the line that needs the owner.**
- Nothing in the app UI. No new string in `Strings.resx`, so no translation round.
- The support bundle collects logs only (`DiagnosticsPage.xaml.cs:254`), so the asides never leave the PC; the warning line names them, which is how a support reply would know to ask.

## What would make it wrong

- A store that is damaged on every write (a disk fault, another program writing the file) would leave one aside per run. Choice B's cap is the answer if that is judged likely.
- A store file that holds a secret: none of the "yes" rows do today (`private-servers.json` holds soft credentials, and the file it sets aside is already plain text in the same folder). A future DPAPI store added to the list would set aside an encrypted file, which is the vault's precedent.

## The owner's questions

- **A. Which reads count?** (1) Any read that left something behind: not JSON, a missing list, or dropped entries. *Recommended:* the fixes from this run made dropped entries the common case, and a dropped entry is exactly as lost as a dropped file. (2) Only a file that was not JSON, the case the decision named.
- **B. Ever cleaned up?** (1) Never, like the vault's. *Recommended:* one pattern, no deletion RoRoRo has to justify. (2) Keep the newest three per store and delete older ones.
- **C. Consent?** (1) Out: consent stays "anything damaged means everyone asks again". (2) In: the unreadable `consent.dat` is set aside (still encrypted) before the next grant replaces it. *Recommended:* 2, since it changes nothing about what is granted and keeps the other plugins' records recoverable by hand.
- **D. The PRIVACY row as drafted above,** or your wording.
