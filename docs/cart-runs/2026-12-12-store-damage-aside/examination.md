# The map-shaped stores: what one bad entry still costs

Examined on `ab9f862a` (main, 2026-12-12), for the open clause in `docs/decisions.md` > "2026-12-11 — A list store is read row by row" > **Not changed**.

**Verdict: three of the four had the list stores' hole, in its other form.** A null entry was already salvaged everywhere (`StoreSalvageTests`, the session stats, streamer, icon and consent cases). An entry that is present but holds a value of the wrong type (`"launches":"four"`, `"FakeAvatarId":5`) is not: a typed read of the whole file throws on it, the catch returns an empty store with no line at Warning, and the next save writes that empty store, plus whatever the save added, over every good entry. A leading byte order mark does the same where the file is read as bytes. Consent has it too, and the choice there is the owner's.

| Store | File | One wrong-typed entry costs | Not JSON costs | Said in the log | Save |
|---|---|---|---|---|---|
| Session stats | `session-stats.json` | every section (accounts, games, days, months, records) | the same | nothing | `.tmp` and a rename |
| Streamer identities | `streamer-identities.dat` | every invented name | the same | nothing | **written in place** |
| Icon cache | `game-icons.json` | every cached icon (fetched again) | the same | Debug only | `.tmp` and a rename |
| Consent | `consent.dat` (DPAPI) | every plugin's consent | the same, and so does a file another user or another PC encrypted | nothing | **written in place** |

## Session stats

`src/ROROROblox.Core/SessionStatsStore.cs:274-312`. `LoadAsync` reads the text and calls `JsonSerializer.Deserialize<Blob>` once (line 281). The salvage after it (lines 287-304) only ever sees a blob that parsed: null entries and null sections are dropped there. An entry whose value has a field of the wrong type throws a `JsonException` out of line 281, and the catch at 306-311 returns `new Blob()`, silently.

What the user loses: the next `ApplyAsync` (every launch and every session end) saves the empty blob with the one event applied. Lifetime totals, per-account and per-game rows, 400 days of buckets, the month folds, the peak and the longest session go. The empty blob also has `Backfilled = false`, so the next start replays the surviving history rows (the last 100) into it: the page comes back with about twenty days of history and calls it everything.

A key that does not parse as its type (`"accounts":{"not-a-guid":{...}}`, `"games":{"x":{...}}`) throws the same way.

`ReadAllTextAsync` strips a byte order mark, so the BOM case does not apply here.

**Fixable tonight, no new file, no new string:** read each section entry by entry from a document. Item 2.

## Streamer identities

`src/ROROROblox.Core/StreamerMode/FileStreamerIdentityStore.cs`. `ParseOrEmpty` (lines 46-63) calls `JsonSerializer.Deserialize<Dictionary<string, StreamerIdentity?>>` once. A struct row with a field of the wrong type throws; both callers catch everything (`LoadAllAsync` line 36, `ReadExistingOrEmptyAsync` line 92) and return an empty map, silently.

What the user loses: `SaveAsync` (lines 65-76) merges into that empty map, so the next friend who gets an invented name is the only one left in the file, and every other friend gets a new invented name on the next stream. On a stream that is the thing the feature exists to prevent: a friend's invented name changing on camera.

A second hole: `SaveAsync` writes the file in place (`File.WriteAllTextAsync(_path, …)`, line 73). A save cut short (power, a crash, a kill) leaves a half file, which is not JSON, which reads as empty, which the next save then replaces with one entry. Every other plain store writes `<file>.tmp` and renames it over the file.

**Fixable tonight:** entry by entry, a warning on a file that is not JSON, and the `.tmp` save. Item 3. The `.tmp` sibling is not a new row in `docs/PRIVACY.md`: it lives for the length of one save, and `favorites.json.tmp` and the others already work this way with no row.

## The icon cache

`src/ROROROblox.Core/Library/GameIconCache.cs:145-175`. `JsonSerializer.Deserialize<Blob>(bytes, …)` once (line 158), on the raw bytes, so a byte order mark makes the file unreadable too (the list stores had the same and were fixed on 2026-12-11). A `JsonException` is logged at Debug (line 172) and the cache starts empty; the next resolve saves only the new icon.

What the user loses: nothing they made. Every icon is fetched again from Roblox, one request per saved game, on the next library view. It is a cache, so the stakes are bandwidth and a page of placeholders.

**Fixable tonight:** entry by entry, the BOM, and the line at Warning so a support bundle shows it. Item 4. The lowest stakes of the three; done for the same rule everywhere, not for the loss.

## Consent

`src/ROROROblox.App/Plugins/ConsentStore.cs:71-135`. DPAPI-encrypted JSON list. `JsonSerializer.Deserialize<List<ConsentRecord>>` once (line 82): a record with a field of the wrong type throws, the catch at 123-126 returns an empty map, silently. A file that does not decrypt (another Windows user, another PC, a file cut short) is the catch at 118-122: empty, silently. `SaveAsync` (129-135) writes in place, so a cut-short save is the second case.

What the user loses: every plugin asks for consent again. That is the safe direction, and it is why this store was written that way. But the next grant writes a list holding only that plugin, so the other plugins' records are gone for good, including any autostart switch, even when the damage was one field in one record and the rest of the file was readable.

**Not built: consent semantics are the owner's.** Item 6 lays out the choices:

1. Entry by entry, as the other stores now are: one bad record costs that plugin's consent, the rest stand. Changes what a damaged file grants (more than today, exactly what the user granted before).
2. Keep "any damage means everyone asks again", and set the unreadable file aside before the next grant replaces it (the aside spec, with `consent.dat` added). Changes nothing about what is granted.
3. Leave it.

The `.tmp` save is the same choice in miniature: it changes nothing about what is granted, but it is a change to how `consent.dat` is written, and the night's rule parks that too.

## Seen in passing, not in the four

- **`settings.json`** (`src/ROROROblox.Core/AppSettings.cs:677-687`): one typed read; one setting of the wrong type resets every setting, silently ("we log nothing because we have no logger surface in Core yet", line 685), and the next change writes the defaults. The largest of the holes found, and outside the decision's list. Listed under "Not this run".
- **`accounts.dat`**: not examined; it has its own Damaged path, and nothing seen tonight touches it.
- `known-issues-dismissed.json`, `rating-ask.json`, `last-exit.json`, `discord.dat`, `notify.dat`: not examined.

## What the fixes do not change

A file that is not JSON at all still reads as empty and is still replaced by the next save, in every store: that is the aside copy, item 5, and it waits for the owner. What the fixes change is that this now happens only to a file with nothing readable in it, and it says so once at Warning with the file name.
