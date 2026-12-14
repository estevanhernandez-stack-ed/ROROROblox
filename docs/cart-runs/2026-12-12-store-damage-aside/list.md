# Run List: store-damage-aside

- [x] **1. The examination of the map-shaped stores and the aside-copy spec are written**
  Spec ref: `docs/decisions.md > 2026-12-11 — A list store is read row by row > Not changed`
  What to build: `examination.md` (each of session stats, streamer identities, the icon cache and consent: how it reads, what one bad entry costs, what a file that is not JSON costs, what the next save writes, with file and line) and `aside-spec.md` (the copy set aside before an unreadable file is replaced: which stores, the name, when it is made, how many are kept, what PRIVACY says, what would make it wrong) in this run folder.
  Acceptance: Done when both files exist on the item branch, every hole named carries a line reference, and the spec ends in the owner's questions in one place.
  Verify: Full suite (`dotnet build ROROROblox.slnx -c Release`, `dotnet test ROROROblox.slnx -c Release --no-build`) green before the commit.
  Stop class: go

- [x] **2. Session stats: one entry of the wrong type costs that entry, not the file**
  Spec ref: `examination.md > Session stats`
  What to build: `SessionStatsStore.LoadAsync` parses once as a document (byte order mark stripped) and reads each of the four sections entry by entry; an entry that throws or whose key does not parse is dropped and counted; a scalar of the wrong type costs the scalars, not the sections, and never re-opens the backfill latch on a file that kept rows; a file that is not JSON warns once (`ReportUnreadable`), where it was silent.
  Acceptance: Done when tests in `StoreSalvageTests` (wrong-typed account, game, day and month entries; an unparseable key; a wrong-typed scalar; a BOM) and `StoreWrongShapeTests` (not JSON warns) fail on `ab9f862a` and pass after, and the next save writes the kept entries back.
  Verify: The new tests red before the change, green after; full suite green.
  Stop class: go

- [x] **3. Streamer identities: one entry of the wrong type costs that entry, and a save is atomic**
  Spec ref: `examination.md > Streamer identities`
  What to build: `FileStreamerIdentityStore` reads entry by entry from a document (BOM stripped), warns once on a file that is not JSON, and saves through `<file>.tmp` and a rename, as every other plain store does, so a save cut short cannot leave a half file that the next save then replaces with one entry.
  Acceptance: Done when tests for a wrong-typed entry, a BOM, a not-JSON warning and a stale `.tmp` fail before and pass after.
  Verify: Same as item 2.
  Stop class: go

- [x] **4. The icon cache: one entry of the wrong type costs that icon, not the cache**
  Spec ref: `examination.md > The icon cache`
  What to build: `GameIconCache.Load` reads entry by entry (BOM stripped) and says once at Warning that the file could not be read as JSON, where it said so at Debug.
  Acceptance: Done when tests for a wrong-typed entry, a BOM and the warning fail before and pass after.
  Verify: Same as item 2.
  Stop class: go

- [ ] **5. Set a copy aside before an unreadable store file is replaced (a)**
  Spec ref: `aside-spec.md`
  What to build: nothing tonight. The copy is a new file in the data folder, and every file there has a row in `docs/PRIVACY.md`'s table.
  Acceptance: The spec is complete enough to build from the owner's yes.
  Verify: n/a
  Stop class: stop

- [ ] **6. Consent: what a damaged `consent.dat` costs the other plugins**
  Spec ref: `examination.md > Consent`
  What to build: nothing tonight. Any change is a change to consent semantics.
  Acceptance: The examination names the hole and the choices.
  Verify: n/a
  Stop class: stop

## Not this run

- `settings.json` reads with one typed pass (`AppSettings.LoadAsync`, `src/ROROROblox.Core/AppSettings.cs:677-687`): one setting of the wrong type resets every setting, silently, and the next save writes the defaults. Found during the examination, outside the four stores the decision named, and a field-by-field read of a record with dozens of parameters is its own design.
