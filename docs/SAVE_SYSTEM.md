# RAILINE Unified Save System

## Storage format

The game now stores its active profile in:

- `railine_profile_v1.json`
- Recovery copy: `railine_profile_v1.json.bak`
- Temporary write: `railine_profile_v1.json.tmp`

The profile contains:

- `schemaVersion`: format version (currently 2).
- `selectedCountry`: last active country.
- `unlockedCountries`: countries owned by the player.
- `language` and `darkMode`: menu preferences.
- `companyBalance`: one shared company balance.
- `countries`: a serializable list of country IDs and their complete existing `SaveData`.

A list is used for country entries because Unity's `JsonUtility` does not serialize arbitrary dictionaries. Each country's existing `SaveData` shape is retained, so train, route, station, quest, achievement, and progression fields are not flattened into a new schema. This is intentionally a lossless transition format: city and edge indices remain scoped to their source country until the world-network migration can remap them using stable `countryId + cityName` identities.

## Migration

On first launch after this change, the profile store imports:

- Every `railine_save_*.json` country save.
- The legacy `railine_save.json`, when present.
- The shared balance from `railine_company_balance.dat`.
- Selected country, unlocked countries, language, and theme from the existing PlayerPrefs keys.

The shared balance file takes precedence over the selected country's old balance value. If no shared balance file exists, the selected country's saved balance is used as a fallback.

Legacy files are intentionally not deleted. Schema v1 profiles are upgraded to schema v2 without flattening or changing any country's indexed game data. During normalization, country IDs are uppercased, duplicate country entries are reduced to one entry (the last valid entry wins), and every country with a saved career is retained in the unlocked-country list. The selected country is also retained as unlocked.

The v1-to-v2 upgrade writes through the existing temporary-file and backup mechanism. The previous profile is retained as `.bak`; if the main file is missing or invalid, startup restores the backup before upgrading it. Legacy country save files are never deleted.

## Runtime behavior

- Switching countries currently saves the active country and then loads the destination country's save. The v2 migration does not yet change runtime country switching.
- Company balance is shared across all countries.
- Country-specific simulation/progression remains isolated in each country's `SaveData`.
- Unlocks, selected country, language, theme, and game progress are persisted in the unified profile.
- Starting a new career resets the selected country's progress, company balance, and unlocked-country list. Other country save entries are retained, matching the previous behavior of keeping other country save files.

## Validation status

The source was reviewed for balanced braces and stale split-save references after the refactor. A Unity Editor compile, play-mode test, and real migration test have not been run in this environment. Before release, test a copy of an existing player's persistent data folder and verify country switching, balance sharing, unlock purchase, restart recovery, and starting a new career.


## World-network migration plan

Phase 1 (schema v2) is a compatibility and preservation step only. It guarantees that all previously saved country partitions survive the transition and that their source country IDs are normalized. It does **not** merge local city indices, edges, or train stop indices yet.

Phase 2 adds `WorldCityIndex`. It creates deterministic IDs in the form `COUNTRY_ID|NORMALIZED_CITY_NAME`, independent of the order in which country files are loaded. `RemapCountrySave` converts local level/platform arrays, hub indices, edge endpoints, and train stop indices into a supplied world index. It validates every referenced index before returning and never mutates the source save. The helper is deliberately not wired into live country loading or profile writes yet: the next phase must define how country-specific statistics, economy, quests, and a single shared train/rail network are merged before any converted data can safely replace the current save.

Phase 3 will load all playable city catalogs into one deterministic world-city index, remap each saved country partition, and define merge rules for economy, statistics, quests, achievements, and the shared company network. A migration must validate all references before committing the new world save. If any reference cannot be resolved, the original country partition remains available and the migration must not overwrite it.

## Validation status

The source-level migration path has been reviewed. Unity compilation and a real persistent-data migration have not been run in this environment. Test with a copy of an existing `railine_profile_v1.json`, its backup, and all `railine_save_*.json` files before relying on the new schema in a release.
