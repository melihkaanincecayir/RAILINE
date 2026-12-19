# RAILINE Unified Save System

## Storage format

The game now stores its active profile in:

- `railine_profile_v1.json`
- Recovery copy: `railine_profile_v1.json.bak`
- Temporary write: `railine_profile_v1.json.tmp`

The profile contains:

- `schemaVersion`: format version (currently 3).
- `selectedCountry`: last active country.
- `unlockedCountries`: countries owned by the player.
- `language` and `darkMode`: menu preferences.
- `companyBalance`: one shared company balance.
- `countries`: a serializable list of country IDs and their complete existing `SaveData`.
- `worldSave`: reserved validated world-network snapshot, containing an ordered `cityIds` array and its matching `SaveData`. It remains empty until runtime can build and validate a canonical world snapshot.

A list is used for country entries because Unity's `JsonUtility` does not serialize arbitrary dictionaries. Each country's existing `SaveData` shape is retained, so train, route, station, quest, achievement, and progression fields are not flattened into a new schema. This is intentionally a lossless transition format: city and edge indices remain scoped to their source country until the world-network migration can remap them using stable `countryId + cityName` identities.

## Migration

On first launch after this change, the profile store imports:

- Every `railine_save_*.json` country save.
- The legacy `railine_save.json`, when present.
- The shared balance from `railine_company_balance.dat`.
- Selected country, unlocked countries, language, and theme from the existing PlayerPrefs keys.

The shared balance file takes precedence over the selected country's old balance value. If no shared balance file exists, the selected country's saved balance is used as a fallback.

Legacy files are intentionally not deleted. Schema v1 and v2 profiles are upgraded to schema v3 without flattening or changing any country's indexed game data. The new `worldSave` field remains empty during this compatibility migration; no guessed city-index conversion is performed. During normalization, country IDs are uppercased, duplicate country entries are reduced to one entry (the last valid entry wins), and every country with a saved career is retained in the unlocked-country list. The selected country is also retained as unlocked.

The v1/v2-to-v3 upgrade writes through the existing temporary-file and backup mechanism. The previous profile is retained as `.bak`; if the main file is missing or invalid, startup restores the backup before upgrading it. Legacy country save files are never deleted.

## Runtime behavior

- Switching countries uses `SwitchCountryContext` to change the active country context in place; it does not create a new `Game` for every switch.
- Company balance is shared across all countries.
- Country-specific simulation/progression remains isolated in each country's `SaveData`.
- Unlocks, selected country, language, theme, and game progress are persisted in the unified profile.
- `ResetCareer` starts a completely new career by clearing progress for **all** countries, the shared company balance, and the unlocked-country list. It does not preserve the other country career entries.

## Validation status

The source was reviewed for balanced braces and stale split-save references after the refactor. A Unity Editor compile, play-mode test, and real migration test have not been run in this environment. Before release, test a copy of an existing player's persistent data folder and verify country switching, balance sharing, unlock purchase, restart recovery, and starting a new career.


## World-network migration plan

Phase 1 (schema v2) was a compatibility and preservation step only. It guarantees that all previously saved country partitions survive the transition and that their source country IDs are normalized. It does **not** merge local city indices, edges, or train stop indices yet.

Phase 2 adds `WorldCityIndex`. It creates deterministic IDs in the form `COUNTRY_ID|NORMALIZED_CITY_NAME`, independent of the order in which country files are loaded. `RemapCountrySave` converts local level/platform arrays, hub indices, edge endpoints, and train stop indices into a supplied world index. It validates every referenced index before returning and never mutates the source save. The helper is deliberately not wired into live country loading or profile writes yet: the next phase must define how country-specific statistics, economy, quests, and a single shared train/rail network are merged before any converted data can safely replace the current save.

Phase 3 (schema v3) adds a dedicated `worldSave` envelope with an ordered `cityIds` array, the matching `SaveData`, and a completion flag. `SetWorldSave` rejects missing/duplicate IDs and mismatched level/platform array lengths; it marks the payload as `WORLD` and leaves every country partition intact. v1/v2 migration creates no world snapshot automatically. This is intentional: current runtime saves can contain the active country's cities followed by other playable countries, and that order can differ by active country. Blindly treating these arrays as local-only would corrupt edge and train-stop indices.

The next runtime integration step must build a canonical city list from all playable catalogs, reconstruct the exact source index order for each legacy save, and then reconcile overlapping snapshots. Economy remains in `companyBalance`; network ownership, cumulative statistics, quests, and achievements need explicit merge semantics before a migration can be marked complete. Until then, the original country partitions remain authoritative and recoverable.

## Validation status

The source-level migration path has been reviewed. Unity compilation and a real persistent-data migration have not been run in this environment. Test with a copy of an existing `railine_profile_v1.json`, its backup, and all `railine_save_*.json` files before relying on the new schema in a release.

## Shared world-session architecture (implementation groundwork)

The canonical world-session contract is introduced in `Assets/Scripts/Core/RailineWorldSessionSave.cs`:

- `RailineWorldSessionSave` owns world time plus the shared city, rail, and train collections.
- Cities use stable IDs in the form `COUNTRY_ID|NORMALIZED_CITY_NAME`; runtime list indices are not persistent identities.
- Rails refer to endpoint city IDs rather than array positions.
- Train records carry a stable train ID, owning country ID, route city IDs, route position, and route progress.
- `RailineCountryProgressSave` documents the separate country-progression boundary. Existing `RailineCountrySave.data` remains intact for backward compatibility until a lossless runtime adapter is ready.

This commit is a data-contract foundation only. It does **not** yet change the live simulation, country switching, train ticking, or save migration. The existing `RailineWorldSave.data` compatibility envelope is intentionally retained; it must not be populated with a partial or guessed train snapshot.

## Required runtime integration sequence

1. Build one canonical city catalog for every playable country and map all legacy country/world indices to stable city IDs.
2. Reconcile duplicated city, station, platform, hub, rail, and train snapshots without mutating the original country saves.
3. Move world time, rail construction, and all train simulation into one persistent world session.
4. Keep country statistics, achievements, quests, events, and country-specific progression in separate country partitions.
5. Make country selection change only the active presentation/context; it must not instantiate a second simulation or stop trains.
6. Credit the shared company wallet globally. Attribute country-specific activity to the country in which it occurs, while retaining each train's owner country for fleet/ownership reporting.
7. Add explicit legacy migration, backup/rollback, and tests before marking a world snapshot as migrated.

Until these steps are complete, the previous country saves remain the authoritative recoverable data. Do not delete or overwrite them as part of an intermediate migration.

### World snapshot contract v3

The world-session DTO now describes the operational state needed for a lossless train migration:

- City state: station level, platform count, hub status, passenger waiting/destination demand, and freight stock.
- Rail state: stable endpoint IDs, rail type, color, electrification, sea-crossing flag, construction/electrification timing, completion, length, revenue, and geometry.
- Train state: stable train ID, owner country, stable route city IDs, stop flags, schedule, route position/direction/progress, operating state, dwell/departure timing, revenue/cost, wear/age, passenger manifests, tourist stock, and freight order details.
- The shared company balance is represented at world-session level; it is not duplicated as a per-country wallet.

The current `Game` runtime still uses integer city indices and its `SaveData` train records are intentionally smaller than this operational DTO. The adapter must therefore validate every route, edge endpoint, passenger destination, and freight destination against the canonical world index before committing a world snapshot. Missing or ambiguous mappings must abort migration and leave all legacy saves untouched.

This is still a schema/contract change, not live simulation integration. In particular, do not assume that serializing `SaveData.tr` alone preserves a moving train: it currently stores route and configuration data but not the full in-flight operational state.



## Stable train identity (runtime groundwork)

Every runtime train now receives a persistent `trainId` (GUID) and an `ownerCountryId` when it is created. Both fields are written into the legacy `STrain` save record and restored when that record is loaded. This gives the upcoming world-session adapter a stable train key and an explicit country ownership value instead of relying on list position or the currently selected country.

Older saves do not contain these fields. When loaded, they receive a new train ID and default ownership from the country context that loads the save; the next save persists those values. This is a compatibility bridge, not yet a cross-country world migration. Existing `STrain` records still do not preserve live movement, passenger, freight-order, or breakdown state, so they must not be treated as a complete world-train snapshot.


## Runtime world snapshot capture

`RailineWorldSnapshot.Capture(Game)` creates a version-3 `RailineWorldSessionSave` from the current runtime state without changing the live `Game`. It captures canonical city IDs, station levels/platforms/hubs, waiting passengers and destinations, freight stock, rail construction/electrification/revenue/geometry, and train route and operational fields including passenger manifests, freight order, movement state, breakdown timer and owner country. The capture is validated for duplicate identities, invalid endpoints, missing route cities and invalid passenger/freight references; an invalid snapshot throws and must not be committed.

This section records the original capture-only implementation stage. The later profile persistence and startup restore integration described below supersede that historical limitation. Runtime passenger and freight arrays remain index-based and are remapped through the snapshot city-ID table during restore.


## Profile persistence for world snapshots

The validated version-2 world snapshot is now captured by `RailineView.CaptureCurrentProfile` and stored in `RailineProfile.worldSave.snapshot` alongside its ordered `cityIds`. `RailineProfileStore.SetWorldSave` validates the snapshot and verifies that its city order exactly matches the profile index table before accepting it. Existing country `SaveData` entries are still written independently and remain authoritative for loading the current game. The world snapshot is deliberately marked `migrationComplete = false`; it is persisted as a recovery/verification artifact only and is not yet restored into `Game` or used as the live simulation source. The profile schema remains v3 because the added JSON field is optional and backward-compatible with older profiles.


## Snapshot validation hardening

World snapshot validation now checks city queue and freight-stock dimensions and non-negative finite values, rail endpoint/type/geometry integrity, and whether every consecutive city pair in a train route has a saved rail connection. It also validates train movement direction/progress and tourist stock dimensions, plus freight cargo type and quantity. These checks run both when capturing the runtime snapshot and when assigning it to the profile. This is still validation only: it does not reconstruct runtime objects or change country-switch behavior.


## Stable destination references

Passenger manifests and freight orders now store both their legacy runtime destination index and a canonical `destinationCityId` (`COUNTRY|CITY`). The stable ID is captured from the same ordered city table used by the snapshot and is validated against the world city set. Restore code should resolve the stable ID through a freshly built ID-to-runtime-index dictionary and must not trust the saved numeric position after country ordering changes. The numeric fields remain for v2 compatibility and diagnostics; they are not the authoritative cross-session identity.


## Side-effect-free restore index plan

`RailineWorldRestorePlan.Build(game, snapshot)` now prepares the index remapping needed by a future runtime restore without mutating the running `Game`. It resolves every saved city ID against the current map, maps rail endpoints, converts each train route to runtime city indices, and resolves passenger/freight destinations from stable IDs. It fails before application if any saved city cannot be found. This separation is intentional: the plan can be inspected and validated before any live state is replaced. Runtime application, train reconstruction, and country-switch behavior are still not wired.

## Transactional world infrastructure restore (phase 3.1)

`Game.RestoreWorldInfrastructure(snapshot)` now applies the validated city and rail portion of a world snapshot to an existing `Game` instance. It first builds the side-effect-free restore plan, stages replacement station levels, platforms, hubs, waiting-passenger counts, destination queues, freight stock, and rail objects, and only then commits the staged state. Passenger destination arrays are remapped by stable city IDs into the runtime `Game.D` order. Rail endpoints are likewise mapped to runtime indices, while saved rail length, geometry, construction/electrification state, color, sea-crossing flag, and accumulated revenue are retained.

After commit, the runtime edge lookup tables and shortest-path/demand matrices are rebuilt. The shared world clock and company balance are restored from the snapshot. Train objects are intentionally not reconstructed by this method yet, and `RailineView` does not call this method automatically. Existing profile loading and country switching therefore remain unchanged until train restoration and fallback handling are complete.

## Side-effect-free train reconstruction (phase 3.2)

`Game.RestoreWorldTrains(snapshot)` reconstructs the train collection after the matching world infrastructure has been restored. It builds all replacement trains in a temporary list and replaces the live collection only after every train passes validation. It does not call `MkT` or `Arrive`, so loading a save cannot accidentally board passengers, collect fares, create new passengers, or trigger arrival side effects.

The reconstruction restores stable train ID and owner country, route city indices, stop flags, cumulative route distances, current route position/direction/progress, operating state, dwell and departure timing, revenue/cost/age, schedule, breakdown timer, tourist configuration and stock, passenger manifests, and freight order destination. Passenger and freight destinations are resolved from stable city IDs. Route distance is rebuilt from the matching completed rail type in the restored network; a missing compatible rail aborts before replacing the train list.

The required order is: construct the target country's `Game`, call `RestoreWorldInfrastructure(snapshot)`, then call `RestoreWorldTrains(snapshot)`. These methods are not yet called by `RailineView`; automatic profile migration, country switching, and the shared live simulation remain deliberately disabled until the complete restore path is tested in Unity. No Unity compile or runtime test is claimed for this phase.

## Startup and country-load integration (phase 3.3)

`RailineView.CreateCountryGameWithWorldSnapshot` now attempts to apply the saved shared-world snapshot after constructing the selected country's legacy game. It first validates the complete city/rail/train mapping, then restores infrastructure and replaces the train list with the side-effect-free reconstructed trains. The same path is used on startup and when opening another unlocked country, so the latest shared network and train fleet are presented in either country context.

If validation or application fails, the partially modified `Game` instance is discarded and recreated from the untouched country `SaveData`; a warning is written to the Unity Console. The world snapshot remains optional, and a missing snapshot continues to use the legacy load path. The current `ResetCareer` behavior clears all country career entries, rather than retaining other country saves.

The current country-switch implementation has since moved to `SwitchCountryContext`, which changes the active country context in place instead of constructing a new `Game` on every switch. This document's earlier statements describing per-switch `Game` reconstruction are historical and no longer describe current behavior. Unity compilation and runtime tests have not been run in this environment.


## Sparse passenger destination queues (world snapshot format v3)

`RailineWorldSessionSave.formatVersion` is currently **3**. Each saved city stores passenger destination demand as a sparse `passengerQueue` list. Every entry contains a stable `destinationCityId` and a positive passenger `amount`; zero-valued destinations are omitted. Runtime queues remain dense arrays, and the codec converts between the runtime representation and the sparse snapshot representation.

The reader remains backward-compatible with format v2 snapshots: when a city's sparse queue is empty and its legacy `passengerDestinations` dense array is present, the decoder validates and restores that dense row. New v3 captures leave the legacy dense array empty and write only sparse entries. Unknown destination IDs and invalid amounts abort restoration rather than silently redirecting passengers.

During restore, the saved city ID list and its ID-to-saved-index dictionary are built once and reused for every city's queue. The decoded saved-order queue is then remapped directly through `SavedCityToRuntime` into the runtime city order.

## World snapshot failure fallback

World snapshot capture and profile persistence are isolated from the country profile write. If world snapshot creation fails, `ClearWorldSave(profile)` clears the previous snapshot and its city ID index (`cityIds` becomes empty, `snapshot` becomes null, and `migrationComplete` becomes false). This prevents a stale snapshot from being applied over newer country data. The active country's `SaveData`, selected country, shared balance, and other profile fields remain eligible for the normal profile save; a snapshot failure does not block the country save or a country-context switch.
