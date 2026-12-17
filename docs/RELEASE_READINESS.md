# RAILINE — Release Readiness

This document separates behavior verified by source inspection from work that still requires implementation or a Unity Editor run. It is not a claim that the game has passed release QA.

## 1. Documentation

- [x] README describes the multi-country map, country unlocking, shared company balance, country-specific networks, international connections and current sidebar sections.
- [x] README identifies the current persistence split and the outstanding consolidation task.
- [ ] Add screenshots and a short first-run guide after the next verified Windows build.

## 2. Save-data consolidation

### Current behavior observed in source

- Country network state is written as one JSON file per country: `railine_save_<COUNTRY>.json`.
- The shared company balance is written separately to `railine_company_balance.dat`.
- Selected country is stored in PlayerPrefs key `railine-selected-country-v1`.
- Unlocked countries are stored in PlayerPrefs key `railine-unlocked-countries-v3`.
- Menu language is stored in `railine-menu-language-v1`.
- Theme is stored in `railine-dark`.
- A legacy `railine_save.json` path is still checked during startup.

### Risks to address

- A partial deletion or failed write can leave company balance, ownership and country progress out of sync.
- Country switching writes the active country before loading the target country; this path needs regression tests.
- New career creation resets the active country file and shared balance and replaces the unlocked-country list. This must be treated as a deliberate destructive operation.
- Save writes currently use direct file writes rather than an atomic temp-file/replace strategy.

### Planned target

Introduce a versioned root profile envelope with:
- `schemaVersion` and save-format metadata.
- Selected country, unlocked country IDs, language and theme.
- Shared company balance.
- A country-ID keyed collection of each country's `SaveData`.
- Migration from the current per-country JSON files, shared-balance file, legacy save file and PlayerPrefs keys.
- Atomic write strategy (write temporary file, validate, then replace the previous profile).
- Backup of the pre-migration files until the new profile has been read back successfully.

**Important:** Do not remove the old files or PlayerPrefs keys until migration has been verified against real existing player data and a rollback path has been tested.

## 3. Deterministic randomness and tests

- `Game.Core.cs` currently initializes `rng` with `new Random()` and does not expose a persisted seed.
- `Game.Progress.cs` consumes that generator for random event selection.
- `com.unity.test-framework` version 1.9.0 is present in `Packages/manifest.json`.
- Package presence does not prove that test assemblies, test cases or passing test runs exist.

Required tests:
1. Same seed produces the same random event sequence.
2. Different seeds can produce different sequences.
3. Save/load preserves the random stream position or enough RNG state to resume deterministically.
4. Switching countries preserves each country's stations, rails and trains.
5. Shared balance is identical after switching between unlocked countries.
6. Unlocking a country deducts the price once and preserves ownership after restart.
7. Starting a new career resets only the intended career data.
8. Corrupt, truncated and older-version saves fail safely and can be recovered from backup.

## 4. Geographic and population data provenance

The repository contains:
- `Assets/Resources/Data/Countries.json` — country catalog and population values.
- `Assets/Resources/Data/CountryBorders.json` — country border polygon data.
- `Assets/Resources/Data/Countries/*.json` — country city and population data.
- `Assets/Resources/Data/RailwayHubs.json` — designated hub cities.

The source inspection performed for this audit did not establish authoritative upstream sources, acquisition dates or redistribution licenses for every geographic and population dataset. Do not describe these datasets as officially sourced until each file has a documented provenance record.

Before release, create a data inventory with one row per dataset:
- upstream provider and exact dataset/version;
- retrieval date and relevant reference date (especially for population);
- license and attribution requirements;
- modifications, simplification and transformation steps;
- known coverage gaps and accuracy limitations.

### Sensitive borders and disputed territories

Country border rendering is a product and editorial decision, not something to silently infer from the polygon data. Before release, decide and document:
- which geographic standard or map provider is followed;
- how disputed territories and contested borders are rendered;
- how the game handles regions such as Crimea and other disputed areas;
- whether a neutral boundary style or an explicit map-data disclaimer is appropriate.

No political or legal position is asserted by this technical checklist.

## 5. Code organization and maintainability

- Keep simulation rules in the Core layer and Unity input/rendering/IMGUI behavior in the Unity layer.
- Split large partial classes by cohesive responsibility (persistence, country selection, map input, rendering, individual tab groups) rather than splitting only by line count.
- Preserve public behavior and serialized field names while refactoring.
- Add focused tests before moving code, then compare behavior after each extraction.
- Avoid changing gameplay balance or UI layout as part of structural refactors.

## 6. Release gate

A release candidate should not be marked ready until:
- [ ] Unity 6000.7.0f1 imports the project without compile errors.
- [ ] Windows build completes.
- [ ] EditMode and PlayMode test suites pass.
- [ ] Existing-save migration is tested using copies of representative legacy saves.
- [ ] Country switching, international links and shared balance pass regression tests.
- [ ] Data provenance, license and disputed-border decisions are documented.
- [ ] A clean install and an upgrade install are both tested.
