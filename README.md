# RAILINE

RAILINE is a railway network and transport management game. Build connections between cities, unlock and upgrade stations, and operate passenger, tourist and freight services across the map.

## Requirements

- **Unity Editor:** 6000.7.0f1 (Unity 6)
- **Target platform:** Windows PC
- **Render pipeline:** Universal Render Pipeline (URP)
- **Input:** Unity Input System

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

- City unlocking, station upgrades, hubs and platform capacity.
- Railway construction, electrification, high-speed rail and maglev.
- Passenger routes, intermediate stops and departure schedules.
- Tourist services with configurable locomotive and carriage layouts.
- Freight production, contracts and freight train management.
- Random events, paid interventions, goals, achievements and performance reports.
- Passenger-demand heatmap.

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
| `Esc` | Cancel rail drawing; otherwise open the game menu |

## Project structure

- `Assets/Scripts/Core/` — game data, simulation, progression and persistence.
- `Assets/Scripts/Unity/RailineView.cs` — runtime startup, map input and interaction.
- `Assets/Scripts/Unity/RailineRendering.cs` — GL map geometry and train/rail rendering.
- `Assets/Scripts/Unity/RailinePanel.cs` — shared IMGUI styles, panel layout and menu.
- `Assets/Scripts/Unity/RailineTabs.cs` — sidebar tab content.
- `Assets/Resources/Data/Cities.json` — city data loaded by the game.
- `Assets/Resources/` — runtime images and other resources (menu logo images are PNG files).
- `Assets/Scenes/RAILINE.unity` — main Unity scene.

### UI and rendering architecture

The current game uses Unity IMGUI for interactive panels and custom GL triangle drawing for the map. Map geometry is drawn during the `EventType.Repaint` pass; other IMGUI events are used for input and control handling. A migration to UI Toolkit is a larger future refactor, not a prerequisite for running the current Windows build.

## Development notes

- Keep Unity-generated `.meta` files under version control so asset GUIDs remain stable.
- When changing simulation code, pay particular attention to the per-frame `Game.Step()` path and avoid repeated collection scans or allocations there.
- The repository's Unity Editor version is recorded in `ProjectSettings/ProjectVersion.txt`.
