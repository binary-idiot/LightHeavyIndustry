# AGENTS.md — Industry Zoning Expanded (`LightHeavyIndustry`)

## Project Overview
Local Cities: Skylines II code mod based on `SirKitTheShort/LightHeavyIndustry` (`upstream`), updated for **CS2 1.7.0f1** (`net48`).
- Creates three industrial zones cloned from vanilla `"Industrial Manufacturing"`:
  - `LightIndustrialManufacturing` (consumer goods + `Timber`, reduced pollution, no chimneys/smoke VFX, `ZoneServiceConsumption` + `ZoneProperties.m_SpaceMultiplier` scaling)
  - `HeavyIndustrialManufacturing` (heavy materials + `Vehicles`, vanilla pollution, `ZoneServiceConsumption` + `ZoneProperties.m_SpaceMultiplier` scaling)
  - `WarehouseIndustrial` (optional via `EnableWarehouseZone`, storage-only, reduced pollution, no chimneys)
- Reactively discovers and clones vanilla, DLC, Region Pack, and third-party custom industrial `BuildingPrefab`s as they register in `PrefabSystem`.

## Architecture & Key CS2 1.7.0f1 Contracts
- **No private reflection on `PrefabSystem`**: `LightHeavyIndustryZoningSystem` uses ECS `EntityQuery`s (`PrefabData` + `ZoneData` and `PrefabData` + `SpawnableBuildingData`) and public `PrefabSystem.TryGetPrefab<T>`.
- **Zone-to-Building inheritance (`IZoneBuildingComponent`)**:
  - `ZoneProperties`, `ZonePollution`, and `ZoneServiceConsumption` on `ZonePrefab` propagate to buildings during `BuildingInitializeSystem` / `PrefabSystem` initialization.
  - Economic modifiers (`ZoneServiceConsumption` multipliers and `ZoneProperties.m_SpaceMultiplier`) must be applied to the cloned `ZonePrefab` **before** `_prefabSystem.AddPrefab(zone)`.
- **Manufacturing vs. Warehouse separation (`WarehouseData`)**:
  - `BuildingProperties.GetPrefabComponents` adds `WarehouseData` whenever `m_AllowedStored` is non-empty.
  - `ZoneSpawnSystem.EvaluateSpawnAreas.SelectBuilding` uses `Has<WarehouseData>()` to distinguish storage buildings from manufacturing buildings.
  - Therefore, manufacturing buildings with `BuildingProperties` **must** have `m_AllowedStored = Array.Empty<ResourceInEditor>()`.
- **Safe cloning**: Call `clone.Remove<ObsoleteIdentifiers>()` on cloned prefabs (matching `PrefabSystem.DuplicatePrefab`) while preserving `AssetPackItem`, `ThemeObject`, and `ContentPrerequisite`.
- **UI resources**: `UIManager.defaultUISystem.AddHostLocation(HostName, uiPath)` (1.7.0f1 signature has 2 optional params `shouldWatch = true, priority = 0`, requiring compilation against 1.7.0f1 `Colossal.UI.dll`).
- **Safe Uninstall**: `Setting.PendingConvertToVanilla` triggers `ZoneConversionSystem` to revert `LightIndustrial_`, `HeavyIndustrial_`, and `WarehouseIndustrial_` buildings and zoned `Game.Zones.Cell` entries back to vanilla `"Industrial Manufacturing"`.

## Build, Deploy, Verify, Rollback
Run from repository root (`e:\Jonah\Documents\Programming\personal\mods\LightHeavyIndustry`):
- **Build**: `.\scripts\build.ps1` (uses `%LOCALAPPDATA%\Microsoft\dotnet\dotnet.exe` if present, targeting `net48` against `K:\SteamLibrary\steamapps\common\Cities Skylines II\Cities2_Data\Managed`).
- **Deploy locally**: `.\scripts\deploy-local.ps1` -> copies `LightHeavyIndustry.dll`, `.pdb`, and `UI\*.svg` to `%USERPROFILE%\AppData\LocalLow\Colossal Order\Cities Skylines II\Mods\LightHeavyIndustry`.
- **Rollback**: `.\scripts\rollback.ps1` -> removes the local `Mods\LightHeavyIndustry` folder without touching saves or Paradox Mods playsets.
- **Check logs**: `.\scripts\check-logs.ps1` -> inspects `LightHeavyIndustry.log`, `Modding.log`, `UI.log`, and `Player.log`.

## Future Game Patch Update Checklist
1. Check `Player.log` / `Modding.log` for `MissingMethodException`, `MissingFieldException`, or `TypeLoadException`.
2. Run `.\scripts\build.ps1` against the updated `Cities2_Data\Managed` DLLs.
3. Use `Colossal.Mono.Cecil.dll` (in `Cities2_Data\Managed`) via PowerShell to inspect changed types:
   - `Colossal.UI.UISystem` (`AddHostLocation` / `RemoveHostLocation`)
   - `Game.Prefabs.ZonePrefab`, `ZoneProperties`, `ZonePollution`, `ZoneServiceConsumption`, `BuildingProperties`, `SpawnableBuilding`
   - `Game.Economy.ResourceInEditor` (check for newly added industrial resources)
   - `Game.Simulation.ZoneSpawnSystem` / `Game.Prefabs.BuildingInitializeSystem` / `Game.Zones.Cell`
4. Test in a **disposable test playset and test save** before touching main saves.
