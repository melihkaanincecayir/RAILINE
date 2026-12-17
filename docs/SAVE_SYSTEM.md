# RAILINE Unified Save System

## Storage format

The game now stores its active profile in:

- `railine_profile_v1.json`
- Recovery copy: `railine_profile_v1.json.bak`
- Temporary write: `railine_profile_v1.json.tmp`

The profile contains:

- `schemaVersion`: format version (currently 1).
- `selectedCountry`: last active country.
- `unlockedCountries`: countries owned by the player.
- `language` and `darkMode`: menu preferences.
- `companyBalance`: one shared company balance.
- `countries`: a serializable list of country IDs and their complete existing `SaveData`.

A list is used for country entries because Unity's `JsonUtility` does not serialize arbitrary dictionaries. Each country's existing `SaveData` shape is retained, so train, route, station, quest, achievement, and progression fields are not flattened into a new schema.

## Migration

On first launch after this change, the profile store imports:

- Every `railine_save_*.json` country save.
- The legacy `railine_save.json`, when present.
- The shared balance from `railine_company_balance.dat`.
- Selected country, unlocked countries, language, and theme from the existing PlayerPrefs keys.

The shared balance file takes precedence over the selected country's old balance value. If no shared balance file exists, the selected country's saved balance is used as a fallback.

Legacy files are intentionally not deleted. The migration writes and reads back a temporary profile before replacing the main profile. The previous profile is retained as a backup, and startup attempts to restore that backup if the main file is missing or invalid.

## Runtime behavior

- Switching countries saves the active country and then loads the destination country's save.
- Company balance is shared across all countries.
- Country-specific simulation/progression remains isolated in each country's `SaveData`.
- Unlocks, selected country, language, theme, and game progress are persisted in the unified profile.
- Starting a new career resets the selected country's progress, company balance, and unlocked-country list. Other country save entries are retained, matching the previous behavior of keeping other country save files.

## Validation status

The source was reviewed for balanced braces and stale split-save references after the refactor. A Unity Editor compile, play-mode test, and real migration test have not been run in this environment. Before release, test a copy of an existing player's persistent data folder and verify country switching, balance sharing, unlock purchase, restart recovery, and starting a new career.
