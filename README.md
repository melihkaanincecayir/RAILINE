# RAILINE

RAILINE is a railway network and transport management game built with Unity 6. Build a railway company across multiple countries, develop city stations, operate passenger, tourist and freight services, and connect national networks with international routes. The game uses one shared company balance while infrastructure and operating progress are stored per country.

## Project status

This repository contains the Unity project and its runtime implementation. The project is under active development; a successful source update does not imply that a Unity Editor build or a complete gameplay test has been run. See [release readiness](docs/RELEASE_READINESS.md) for known verification tasks.

## Requirements

- **Unity Editor:** 6000.7.0f1 (Unity 6)
- **Target platform:** Windows PC
- **Render pipeline:** Universal Render Pipeline (URP)
- **Input:** Unity Input System
- **Tests:** Unity Test Framework 1.9.0 is included in the package manifest.

The project dependencies are recorded in `Packages/manifest.json`.

## Open and run

1. Install Unity **6000.7.0f1** with Unity Hub.
2. In Unity Hub, choose **Add > Add project from disk** and select the cloned RAILINE repository folder (the folder containing `Assets`, `Packages` and `ProjectSettings`).
3. Open the project and allow Unity to import assets and resolve packages.
4. Open `Assets/Scenes/RAILINE.unity`.
5. Press **Play**.

The runtime creates the RAILINE game object automatically after a scene loads. You do **not** need to create a separate `RailineBootstrap` object.

## Build for Windows

1. Open **File > Build Profiles**.
2. Select **Windows** as the active platform (install the Windows Build Support module through Unity Hub if it is missing).
3. Confirm that `Assets/Scenes/RAILINE.unity` is enabled in the scene list.
4. Choose **Build** and select an output folder.

## Gameplay systems

- **Multi-country world map:** country catalog, country-specific city data and country border geometry are loaded from Resources.
- **Country progression:** playable countries can be unlocked from the world map. Unlock prices are grouped into three population tiers; the current values are defined by `CountryUnlockPricing`.
- **Single global company:** all unlocked countries belong to the same company and share its cash balance.
- **Country-specific networks:** stations, rails, trains and local progress are maintained in separate country game saves.
- **International railway connections:** connect eligible stations in unlocked countries. Land-border connections and supported sea crossings have different construction costs.
- **Passenger services:** passenger trains, intermediate stops, departure schedules, station upgrades and passenger-demand visualization.
- **Tourist services:** configurable tourist routes, locomotives and carriage layouts.
- **Freight and logistics:** freight production, contracts and freight train management.
- **Progression and operations:** random events, paid interventions, goals, achievements, a step-by-step tutorial and performance reports.
- **Multi-currency display:** switch the displayed currency between TRY (TL), EUR and USD from the in-game HUD. The current display conversion uses the project's configured fixed rate (1 EUR/USD = 50 TL); this is a display setting, not a live exchange-rate feed.
- **Company overview:** aggregate fleet, stations, completed rails and performance across unlocked country saves.

### Main sidebar sections

The sidebar currently exposes these sections:

1. Stations
2. Rail Network
3. Passenger Trains
4. Tourist Routes
5. International Trains
6. Freight & Logistics
7. Event Center
8. Passenger Demand
9. Performance
10. Goals
11. Countries (world-map country selection and unlocks)

The exact display language and ordering are controlled by the in-game interface. The HUD also provides a **Controls** reference for keyboard shortcuts and mouse actions, and a **Tutorial** entry to replay the guided introduction.

## Controls

| Input | Action |
|---|---|
| Left-click a city | Select a city; in rail mode select route endpoints |
| Left mouse + drag | Pan the map |
| Mouse wheel | Zoom toward or away from the pointer |
| `W A S D` / arrow keys | Pan the map |
| `+` / `=` | Zoom in |
| `-` | Zoom out |
| `0` | Fit the map to the screen |
| `R` | Toggle rail drawing mode |
| `Y` | Toggle the passenger-demand heatmap |
| `Space` | Pause / resume |
| `1` / `2` / `3` / `4` | Set simulation speed to 1× / 2× / 4× / 8× |
| `M` | Toggle background music |
| `Esc` | Cancel active rail drawing; otherwise open the game menu. With the main menu open, press `Esc` again to resume the game. In Settings or Controls, it returns to the main menu. |

## Tutorial and controls

- The tutorial is presented as a sequence of guided steps and can be replayed from the in-game HUD.
- Tutorial text is scrollable when a step contains more content than the available card area.
- The in-game Controls panel documents map navigation, rail drawing, city unlocking and upgrades, train management, freight/tourism, currency selection and sidebar navigation.
- `Esc` is context-sensitive: it cancels active rail drawing first; otherwise it opens the in-game menu. Pressing it again from the main menu resumes the current game. From Settings or Controls, it returns to the main menu.

## Project structure

- `Assets/Scripts/Core/` — simulation, country data models, progression and save serialization.
- `Assets/Scripts/Unity/RailineView.cs` — runtime startup, country switching, map input and interaction.
- `Assets/Scripts/Unity/RailineRendering.cs` — map geometry, country markers and train/rail rendering.
- `Assets/Scripts/Unity/RailinePanel.cs` — shared IMGUI styles, panel layout and menu.
- `Assets/Scripts/Unity/RailineTabs.cs` — sidebar tab content, international routes and company overview.
- `Assets/Resources/Data/Countries.json` — country catalog and population metadata.
- `Assets/Resources/Data/Countries/` — country-specific city data files.
- `Assets/Resources/Data/CountryBorders.json` — country border polygons.
- `Assets/Resources/Data/RailwayHubs.json` — designated railway hub cities.
- `Assets/Scenes/RAILINE.unity` — main Unity scene.

### UI and rendering architecture

The current game uses Unity IMGUI for interactive panels and custom GL triangle drawing for the map. Map geometry is drawn during the `EventType.Repaint` pass; other IMGUI events are used for input and control handling. A migration to UI Toolkit is a larger future refactor, not a prerequisite for running the current Windows build.

## Persistence overview

The current implementation stores country network progress in per-country JSON save files and stores the shared company balance separately. Country selection, unlocked-country ownership, menu language and theme are also persisted through PlayerPrefs. This is a known persistence consolidation task; see [release readiness](docs/RELEASE_READINESS.md). Do not manually delete only one part of the save data when troubleshooting a player's career.

## Development notes

- Keep Unity-generated `.meta` files under version control so asset GUIDs remain stable.
- When changing simulation code, pay particular attention to the per-frame `Game.Step()` path and avoid repeated collection scans or allocations there.
- The repository's Unity Editor version is recorded in `ProjectSettings/ProjectVersion.txt`.
- The Unity Test Framework package is installed, but test coverage and Editor test execution still need to be established.
- Country boundary and population data should be accompanied by explicit source, license, date and disputed-territory display notes before a public release.
