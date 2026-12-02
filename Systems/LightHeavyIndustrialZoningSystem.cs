using Game;
using Game.Common;
using Game.Economy;
using Game.Prefabs;
using Game.SceneFlow;
using Game.Zones;
using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Collections;
using Unity.Entities;
using UnityEngine;

namespace LightHeavyIndustry.Systems
{
    public enum ZoneKind
    {
        Light,
        Heavy,
        Warehouse
    }

    /// <summary>
    /// Creates Light Industry, Heavy Industry, and Warehouse zone types and reactively clones
    /// vanilla, DLC, Region Pack, and custom industrial building prefabs into them.
    /// </summary>
    public partial class LightHeavyIndustryZoningSystem : GameSystemBase
    {
        private const string VanillaIndustrialZoneName = "Industrial Manufacturing";
        public const string LightZoneName = "LightIndustrialManufacturing";
        public const string HeavyZoneName = "HeavyIndustrialManufacturing";
        public const string WarehouseZoneName = "WarehouseIndustrial";

        public const string LightBuildingPrefix = "LightIndustrial_";
        public const string HeavyBuildingPrefix = "HeavyIndustrial_";
        public const string WarehouseBuildingPrefix = "WarehouseIndustrial_";

        private PrefabSystem _prefabSystem;
        private EntityQuery _zoneQuery;
        private EntityQuery _spawnableBuildingQuery;

        private ZonePrefab _vanillaIndustrialZone;
        private ZonePrefab _lightIndustryZone;
        private ZonePrefab _heavyIndustryZone;
        private ZonePrefab _warehouseZone;

        private bool _zonesCreated;
        private bool _settingsRegistered;
        private int _lastObservedBuildingCount = -1;

        private readonly HashSet<BuildingPrefab> _processedSourceBuildings = new();
        private readonly List<BuildingPrefab> _allDiscoveredSourceBuildings = new();

        private static readonly ResourceInEditor[] LightManufacturedResources =
        {
            ResourceInEditor.ConvenienceFood,
            ResourceInEditor.Food,
            ResourceInEditor.Furniture,
            ResourceInEditor.Paper,
            ResourceInEditor.Electronics,
            ResourceInEditor.Machinery,
            ResourceInEditor.Pharmaceuticals,
            ResourceInEditor.Beverages,
            ResourceInEditor.Textiles,
            ResourceInEditor.Timber
        };

        private static readonly ResourceInEditor[] LightStoredResources =
        {
            ResourceInEditor.ConvenienceFood,
            ResourceInEditor.Food,
            ResourceInEditor.Furniture,
            ResourceInEditor.Paper,
            ResourceInEditor.Electronics,
            ResourceInEditor.Machinery,
            ResourceInEditor.Pharmaceuticals,
            ResourceInEditor.Beverages,
            ResourceInEditor.Textiles,
            ResourceInEditor.Timber,
            ResourceInEditor.Vehicles,
            ResourceInEditor.Wood,
            ResourceInEditor.Grain,
            ResourceInEditor.Livestock,
            ResourceInEditor.Fish,
            ResourceInEditor.Vegetables,
            ResourceInEditor.Cotton
        };

        private static readonly ResourceInEditor[] HeavyManufacturedResources =
        {
            ResourceInEditor.Metals,
            ResourceInEditor.Petrochemicals,
            ResourceInEditor.Steel,
            ResourceInEditor.Minerals,
            ResourceInEditor.Chemicals,
            ResourceInEditor.Plastics,
            ResourceInEditor.Concrete,
            ResourceInEditor.Vehicles
        };

        private static readonly ResourceInEditor[] HeavyStoredResources =
        {
            ResourceInEditor.Metals,
            ResourceInEditor.Petrochemicals,
            ResourceInEditor.Steel,
            ResourceInEditor.Minerals,
            ResourceInEditor.Chemicals,
            ResourceInEditor.Plastics,
            ResourceInEditor.Concrete,
            ResourceInEditor.Oil,
            ResourceInEditor.Ore,
            ResourceInEditor.Coal,
            ResourceInEditor.Stone
        };

        private static readonly ResourceInEditor[] WarehouseStoredResources =
            LightStoredResources.Concat(HeavyStoredResources).Distinct().ToArray();

        private static readonly HashSet<ResourceInEditor> LightManufacturedSet = new(LightManufacturedResources);
        private static readonly HashSet<ResourceInEditor> HeavyManufacturedSet = new(HeavyManufacturedResources);
        private static readonly HashSet<ResourceInEditor> LightStoredSet = new(LightStoredResources);
        private static readonly HashSet<ResourceInEditor> HeavyStoredSet = new(HeavyStoredResources);

        private static readonly HashSet<string> EffectNamesToRemove = new(StringComparer.OrdinalIgnoreCase)
        {
            "FireBigVFX", "FireEmbersVFX", "FireMediumVFX", "FireMovingMediumVFX",
            "FireSmallVFX", "FireTinyVFX", "GasFlareFIreVFX", "SmokeFromFireVFX",
            "WaterVaporFactoryBig", "WaterVaporFactorySmallVFX", "WaterVaporHugeVFX",
            "IndustrialChimneyLarge01 Agriculture", "IndustrialChimneyLarge02 Forestry",
            "IndustrialChimneyLarge03 Oil", "IndustrialChimneyLarge04 Ore",
            "IndustrialChimneyLargeRandom01",
            "IndustrialChimneyMedium01 Agriculture", "IndustrialChimneyMedium02 Forestry",
            "IndustrialChimneyMedium03 Oil", "IndustrialChimneyMedium04 Ore",
            "IndustrialChimneyMediumRandom01",
            "IndustrialChimneySmall01 Agriculture", "IndustrialChimneySmall02 Forestry",
            "IndustrialChimneySmall03 Oil", "IndustrialChimneySmall04 Ore",
            "IndustrialChimneySmallRandom01",
            "IndustrialManufacturingDecoration03_2x2 Oil",
            "IndustrialManufacturingDecoration04_2x2 Ore",
            "IndustrialManufacturingDecoration04_2x4 Ore",
            "IndustrialManufacturingDecorationRandom01_2x2",
            "IndustrialManufacturingDecorationRandom01_2x4",
            "WarningLight01", "WarningLight02", "WarningLightRandom01"
        };

        private const float LIGHT_DECORATION_PROBABILITY = 0.1f;

        private static readonly HashSet<string> ReducedProbabilityDecorations = new(StringComparer.OrdinalIgnoreCase)
        {
            "IndustrialManufacturingDecoration01_1x1 Agriculture",
            "IndustrialManufacturingDecoration01_1x3 Agriculture",
            "IndustrialManufacturingDecoration01_2x2 Agriculture",
            "IndustrialManufacturingDecoration01_2x4 Agriculture",
            "IndustrialManufacturingDecoration02_1x1 Forestry",
            "IndustrialManufacturingDecoration02_1x3 Forestry",
            "IndustrialManufacturingDecoration02_2x2 Forestry",
            "IndustrialManufacturingDecoration02_2x4 Forestru",
            "IndustrialManufacturingDecoration03_1x1 Oil",
            "IndustrialManufacturingDecoration03_1x3 Oil",
            "IndustrialManufacturingDecoration03_2x4 Oil",
            "IndustrialManufacturingDecoration04_1x1 Ore",
            "IndustrialManufacturingDecoration04_1x3 Ore",
            "IndustrialManufacturingDecoration05_1x1 Aquaculture",
            "IndustrialManufacturingDecoration05_1x3 Aquaculture",
            "IndustrialManufacturingDecoration05_2x2 Aquaculture",
            "IndustrialManufacturingDecoration05_2x4 Aquaculture",
            "IndustrialManufacturingDecorationRandom01_1x1",
            "IndustrialManufacturingDecorationRandom01_1x3"
        };

        // Unprefixed source prefab names excluded from Light Industry
        private static readonly HashSet<string> HardcodedLightBlacklist = new(StringComparer.OrdinalIgnoreCase)
        {
            "IndustrialStorageOre01_L1_6x6",
            "IndustrialStorageOre01_L2_6x6",
            "IndustrialStorageOre01_L3_6x6",
            "IndustrialStorageOre01_L4_6x6",
            "IndustrialStorageOre01_L5_6x6"
        };

        private static readonly HashSet<string> HardcodedHeavyBlacklist = new(StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> HardcodedWarehouseBlacklist = new(StringComparer.OrdinalIgnoreCase);

        protected override void OnCreate()
        {
            base.OnCreate();

            _prefabSystem = World.GetOrCreateSystemManaged<PrefabSystem>();

            _zoneQuery = GetEntityQuery(new EntityQueryDesc
            {
                All = new[]
                {
                    ComponentType.ReadOnly<PrefabData>(),
                    ComponentType.ReadOnly<ZoneData>()
                },
                None = new[] { ComponentType.ReadOnly<Deleted>() }
            });

            _spawnableBuildingQuery = GetEntityQuery(new EntityQueryDesc
            {
                All = new[]
                {
                    ComponentType.ReadOnly<PrefabData>(),
                    ComponentType.ReadOnly<SpawnableBuildingData>()
                },
                None = new[] { ComponentType.ReadOnly<Deleted>() }
            });

            PopulateDropdownsWithPlaceholder();
            Mod.log.Info("LightHeavyIndustryZoningSystem created (reactive ECS discovery mode)");
        }

        private void PopulateDropdownsWithPlaceholder()
        {
            Setting.AvailableLightBuildingNames.Clear();
            Setting.AvailableHeavyBuildingNames.Clear();
            Setting.AvailableWarehouseBuildingNames.Clear();

            Setting.AvailableLightBuildingNames.Add("LoadingPlaceholder");
            Setting.AvailableHeavyBuildingNames.Add("LoadingPlaceholder");
            Setting.AvailableWarehouseBuildingNames.Add("LoadingPlaceholder");
        }

        protected override void OnUpdate()
        {
            try
            {
                if (!_zonesCreated)
                {
                    if (!TryInitializeCustomZones())
                        return;
                }

                int currentBuildingCount = _spawnableBuildingQuery.CalculateEntityCount();
                if (currentBuildingCount != _lastObservedBuildingCount)
                {
                    _lastObservedBuildingCount = currentBuildingCount;
                    ProcessNewlyLoadedIndustrialBuildings();
                }
            }
            catch (Exception ex)
            {
                Mod.log.Error(ex, "Error in LightHeavyIndustryZoningSystem.OnUpdate");
            }
        }

        private bool TryInitializeCustomZones()
        {
            using var zoneEntities = _zoneQuery.ToEntityArray(Allocator.Temp);
            if (zoneEntities.Length == 0)
                return false;

            var discoveredIndustrialZones = new List<string>();
            foreach (var entity in zoneEntities)
            {
                if (_prefabSystem.TryGetPrefab<ZonePrefab>(entity, out var zone))
                {
                    if (zone.m_AreaType == AreaType.Industrial && !zone.m_Office)
                    {
                        discoveredIndustrialZones.Add(zone.name);
                    }

                    if (zone.name == VanillaIndustrialZoneName)
                    {
                        _vanillaIndustrialZone = zone;
                    }
                }
            }

            if (_vanillaIndustrialZone == null)
                return false;

            Mod.log.Info($"=== Initializing Industry Zoning Expanded (CS2 1.7+) ===");
            Mod.log.Info($"Discovered industrial ZonePrefabs ({discoveredIndustrialZones.Count}): {string.Join(", ", discoveredIndustrialZones)}");

            _lightIndustryZone = CreateCustomZone(
                _vanillaIndustrialZone,
                LightZoneName,
                edgeColor: null,
                applyLightPollution: true,
                allowedManufactured: LightManufacturedResources,
                allowedStored: Mod.Settings.EnableWarehouseZone ? Array.Empty<ResourceInEditor>() : LightStoredResources,
                spaceMultiplierScale: EconomicConstants.LIGHT_PRODUCTION_MULTIPLIER,
                electricityMult: EconomicConstants.LIGHT_ELECTRICITY_MULTIPLIER,
                waterMult: EconomicConstants.LIGHT_WATER_MULTIPLIER,
                garbageMult: EconomicConstants.LIGHT_GARBAGE_MULTIPLIER,
                upkeepMult: EconomicConstants.LIGHT_UPKEEP_MULTIPLIER,
                iconName: "LightIndustry.svg");

            if (_lightIndustryZone != null)
            {
                _prefabSystem.AddPrefab(_lightIndustryZone);
                Mod.log.Info($"Registered zone: {_lightIndustryZone.name}");
            }

            _heavyIndustryZone = CreateCustomZone(
                _vanillaIndustrialZone,
                HeavyZoneName,
                edgeColor: new Color(1.0f, 0.5f, 0.0f),
                applyLightPollution: false,
                allowedManufactured: HeavyManufacturedResources,
                allowedStored: Mod.Settings.EnableWarehouseZone ? Array.Empty<ResourceInEditor>() : HeavyStoredResources,
                spaceMultiplierScale: EconomicConstants.HEAVY_PRODUCTION_MULTIPLIER,
                electricityMult: EconomicConstants.HEAVY_ELECTRICITY_MULTIPLIER,
                waterMult: EconomicConstants.HEAVY_WATER_MULTIPLIER,
                garbageMult: EconomicConstants.HEAVY_GARBAGE_MULTIPLIER,
                upkeepMult: EconomicConstants.HEAVY_UPKEEP_MULTIPLIER,
                iconName: "HeavyIndustry.svg");

            if (_heavyIndustryZone != null)
            {
                _prefabSystem.AddPrefab(_heavyIndustryZone);
                Mod.log.Info($"Registered zone: {_heavyIndustryZone.name}");
            }

            if (Mod.Settings.EnableWarehouseZone)
            {
                _warehouseZone = CreateCustomZone(
                    _vanillaIndustrialZone,
                    WarehouseZoneName,
                    edgeColor: new Color(0.65f, 0.75f, 0.0f),
                    applyLightPollution: true,
                    allowedManufactured: Array.Empty<ResourceInEditor>(),
                    allowedStored: WarehouseStoredResources,
                    spaceMultiplierScale: 1.0f,
                    electricityMult: EconomicConstants.LIGHT_ELECTRICITY_MULTIPLIER,
                    waterMult: EconomicConstants.LIGHT_WATER_MULTIPLIER,
                    garbageMult: EconomicConstants.LIGHT_GARBAGE_MULTIPLIER,
                    upkeepMult: EconomicConstants.LIGHT_UPKEEP_MULTIPLIER,
                    iconName: "Warehouses.svg");

                if (_warehouseZone != null)
                {
                    _prefabSystem.AddPrefab(_warehouseZone);
                    Mod.log.Info($"Registered zone: {_warehouseZone.name}");
                }
            }
            else
            {
                Mod.log.Info("Warehouse zone disabled - warehouses will spawn in Light/Heavy zones");
            }

            _zonesCreated = true;
            RegisterZoneLabels();
            LogEconomicSummary();
            return true;
        }

        private void ProcessNewlyLoadedIndustrialBuildings()
        {
            using var buildingEntities = _spawnableBuildingQuery.ToEntityArray(Allocator.Temp);
            var newSourceBuildings = new List<BuildingPrefab>();

            foreach (var entity in buildingEntities)
            {
                if (!_prefabSystem.TryGetPrefab<BuildingPrefab>(entity, out var building))
                    continue;

                if (_processedSourceBuildings.Contains(building))
                    continue;

                if (building.name.StartsWith(LightBuildingPrefix, StringComparison.Ordinal) ||
                    building.name.StartsWith(HeavyBuildingPrefix, StringComparison.Ordinal) ||
                    building.name.StartsWith(WarehouseBuildingPrefix, StringComparison.Ordinal))
                {
                    continue;
                }

                if (!building.TryGet<SpawnableBuilding>(out var spawnable) || spawnable.m_ZoneType != _vanillaIndustrialZone)
                    continue;

                _processedSourceBuildings.Add(building);
                _allDiscoveredSourceBuildings.Add(building);
                newSourceBuildings.Add(building);
            }

            if (newSourceBuildings.Count == 0)
                return;

            var warehouses = newSourceBuildings.Where(IsWarehouseTypeBuilding).ToArray();
            var manufacturing = newSourceBuildings.Where(b => !IsWarehouseTypeBuilding(b)).ToArray();

            int packAssetCount = newSourceBuildings.Count(b => b.Has<AssetPackItem>() || b.Has<ThemeObject>());
            Mod.log.Info($"Discovered {newSourceBuildings.Count} industrial source buildings ({manufacturing.Length} manufacturing, {warehouses.Length} warehouse, {packAssetCount} with AssetPack/Theme metadata)");

            var lightSource = Mod.Settings.EnableWarehouseZone ? manufacturing : newSourceBuildings.ToArray();
            var heavySource = Mod.Settings.EnableWarehouseZone ? manufacturing : newSourceBuildings.ToArray();

            if (_lightIndustryZone != null)
            {
                var lightClones = CloneBuildingsForZone(lightSource, _lightIndustryZone, ZoneKind.Light, LightBuildingPrefix, removeChimneys: true);
                RegisterClonedBuildings(lightClones, "Light");
            }

            if (_heavyIndustryZone != null)
            {
                var heavyClones = CloneBuildingsForZone(heavySource, _heavyIndustryZone, ZoneKind.Heavy, HeavyBuildingPrefix, removeChimneys: false);
                RegisterClonedBuildings(heavyClones, "Heavy");
            }

            if (Mod.Settings.EnableWarehouseZone && _warehouseZone != null)
            {
                var warehouseClones = CloneBuildingsForZone(warehouses, _warehouseZone, ZoneKind.Warehouse, WarehouseBuildingPrefix, removeChimneys: true);
                RegisterClonedBuildings(warehouseClones, "Warehouse");
            }

            PopulateSettingsDropdowns();
        }

        private void RegisterClonedBuildings(List<BuildingPrefab> buildings, string label)
        {
            var levelCounts = new int[6];
            foreach (var building in buildings)
            {
                _prefabSystem.AddPrefab(building);
                if (building.TryGet<SpawnableBuilding>(out var sb) && sb.m_Level >= 1 && sb.m_Level <= 5)
                {
                    levelCounts[sb.m_Level]++;
                }
            }

            Mod.log.Info($"Registered {buildings.Count} {label} buildings (L1={levelCounts[1]}, L2={levelCounts[2]}, L3={levelCounts[3]}, L4={levelCounts[4]}, L5={levelCounts[5]})");
        }

        private static bool IsWarehouseTypeBuilding(BuildingPrefab building)
        {
            if (!building.TryGet<BuildingProperties>(out var buildingProps))
                return false;

            bool hasManufactured = buildingProps.m_AllowedManufactured != null && buildingProps.m_AllowedManufactured.Length > 0;
            bool hasStored = buildingProps.m_AllowedStored != null && buildingProps.m_AllowedStored.Length > 0;

            return hasStored && !hasManufactured;
        }

        private ZonePrefab CreateCustomZone(
            ZonePrefab sourceZone,
            string newName,
            Color? edgeColor,
            bool applyLightPollution,
            ResourceInEditor[] allowedManufactured,
            ResourceInEditor[] allowedStored,
            float spaceMultiplierScale,
            float electricityMult,
            float waterMult,
            float garbageMult,
            float upkeepMult,
            string iconName)
        {
            if (sourceZone.Clone(newName) is not ZonePrefab zone)
            {
                Mod.log.Error($"Failed to clone ZonePrefab for {newName}");
                return null;
            }

            zone.Remove<ObsoleteIdentifiers>();

            if (edgeColor.HasValue)
            {
                zone.m_Edge = edgeColor.Value;
            }

            if (applyLightPollution && zone.TryGet<ZonePollution>(out var zonePollution))
            {
                zonePollution.m_AirPollution = PollutionConstants.LIGHT_INDUSTRY_AIR;
                zonePollution.m_GroundPollution = PollutionConstants.LIGHT_INDUSTRY_GROUND;
                zonePollution.m_NoisePollution = PollutionConstants.LIGHT_INDUSTRY_NOISE;
            }

            if (zone.TryGet<ZoneProperties>(out var zoneProperties))
            {
                zoneProperties.m_AllowedManufactured = allowedManufactured;
                zoneProperties.m_AllowedStored = allowedStored;
                zoneProperties.m_SpaceMultiplier *= spaceMultiplierScale;
            }

            if (zone.TryGet<ZoneServiceConsumption>(out var zoneConsumption))
            {
                zoneConsumption.m_ElectricityConsumption *= electricityMult;
                zoneConsumption.m_WaterConsumption *= waterMult;
                zoneConsumption.m_GarbageAccumulation *= garbageMult;
                zoneConsumption.m_Upkeep *= upkeepMult;
            }

            if (zone.TryGet<UIObject>(out var uiObj))
            {
                uiObj.m_Icon = $"coui://{Mod.HostName}/{iconName}";
            }

            return zone;
        }

        private List<BuildingPrefab> CloneBuildingsForZone(
            BuildingPrefab[] sourceBuildings,
            ZonePrefab targetZone,
            ZoneKind zoneKind,
            string prefix,
            bool removeChimneys)
        {
            var clonedBuildings = new List<BuildingPrefab>();
            int blacklistedCount = 0;
            int whitelistedCount = 0;
            int filteredOutCount = 0;
            int totalChimneysRemoved = 0;

            var hardcodedBlacklist = zoneKind switch
            {
                ZoneKind.Light => HardcodedLightBlacklist,
                ZoneKind.Heavy => HardcodedHeavyBlacklist,
                ZoneKind.Warehouse => HardcodedWarehouseBlacklist,
                _ => HardcodedHeavyBlacklist
            };

            var userBlacklist = zoneKind switch
            {
                ZoneKind.Light => Mod.Settings.LightIndustryBlacklist,
                ZoneKind.Heavy => Mod.Settings.HeavyIndustryBlacklist,
                ZoneKind.Warehouse => Mod.Settings.WarehouseBlacklist,
                _ => Mod.Settings.HeavyIndustryBlacklist
            };

            var userWhitelist = zoneKind switch
            {
                ZoneKind.Light => Mod.Settings.LightIndustryWhitelist,
                ZoneKind.Heavy => Mod.Settings.HeavyIndustryWhitelist,
                ZoneKind.Warehouse => Mod.Settings.WarehouseWhitelist,
                _ => Mod.Settings.HeavyIndustryWhitelist
            };

            var combinedBlacklist = new HashSet<string>(hardcodedBlacklist, StringComparer.OrdinalIgnoreCase);
            foreach (var item in userBlacklist)
            {
                combinedBlacklist.Add(item);
            }

            foreach (var sourceBuilding in sourceBuildings)
            {
                try
                {
                    bool isWhitelisted = userWhitelist.Contains(sourceBuilding.name);
                    if (!isWhitelisted && combinedBlacklist.Contains(sourceBuilding.name))
                    {
                        blacklistedCount++;
                        continue;
                    }

                    bool isWarehouseBuilding = IsWarehouseTypeBuilding(sourceBuilding);
                    if (zoneKind == ZoneKind.Warehouse && !isWarehouseBuilding)
                    {
                        filteredOutCount++;
                        continue;
                    }

                    if (zoneKind != ZoneKind.Warehouse && Mod.Settings.EnableWarehouseZone && isWarehouseBuilding)
                    {
                        filteredOutCount++;
                        continue;
                    }

                    if (!CanBuildingServeZone(sourceBuilding, zoneKind, isWarehouseBuilding))
                    {
                        filteredOutCount++;
                        continue;
                    }

                    if (isWhitelisted)
                    {
                        whitelistedCount++;
                    }

                    var newName = $"{prefix}{sourceBuilding.name}";
                    if (sourceBuilding.Clone(newName) is not BuildingPrefab building)
                    {
                        Mod.log.Warn($"Failed to clone building: {sourceBuilding.name}");
                        continue;
                    }

                    building.Remove<ObsoleteIdentifiers>();

                    if (building.TryGet<SpawnableBuilding>(out var spawnableBuilding))
                    {
                        spawnableBuilding.m_ZoneType = targetZone;
                    }

                    ApplyBuildingPropertiesFiltering(building, zoneKind, isWarehouseBuilding);

                    if (removeChimneys)
                    {
                        totalChimneysRemoved += RemoveChimneysFromPrefabComponents(building);
                    }

                    clonedBuildings.Add(building);
                }
                catch (Exception ex)
                {
                    Mod.log.Error(ex, $"Failed to clone building {sourceBuilding.name}");
                }
            }

            if (blacklistedCount > 0 || whitelistedCount > 0 || filteredOutCount > 0 || totalChimneysRemoved > 0)
            {
                Mod.log.Info($"[{zoneKind}] Cloned={clonedBuildings.Count}, Blacklisted={blacklistedCount}, Whitelisted={whitelistedCount}, Filtered={filteredOutCount}, SubObjectsRemoved={totalChimneysRemoved}");
            }

            return clonedBuildings;
        }

        private static bool CanBuildingServeZone(BuildingPrefab sourceBuilding, ZoneKind zoneKind, bool isWarehouseBuilding)
        {
            if (!sourceBuilding.TryGet<BuildingProperties>(out var props))
                return zoneKind != ZoneKind.Warehouse;

            if (zoneKind == ZoneKind.Warehouse)
                return isWarehouseBuilding;

            if (isWarehouseBuilding)
            {
                if (props.m_AllowedStored == null || props.m_AllowedStored.Length == 0)
                    return true;

                var zoneStoredSet = zoneKind == ZoneKind.Light ? LightStoredSet : HeavyStoredSet;
                return props.m_AllowedStored.Any(r => zoneStoredSet.Contains(r));
            }

            if (props.m_AllowedManufactured == null || props.m_AllowedManufactured.Length == 0)
                return true;

            var zoneMfgSet = zoneKind == ZoneKind.Light ? LightManufacturedSet : HeavyManufacturedSet;
            return props.m_AllowedManufactured.Any(r => zoneMfgSet.Contains(r));
        }

        private static void ApplyBuildingPropertiesFiltering(BuildingPrefab building, ZoneKind zoneKind, bool isWarehouseBuilding)
        {
            if (!building.TryGet<BuildingProperties>(out var buildingProperties))
                return;

            if (zoneKind == ZoneKind.Warehouse || isWarehouseBuilding)
            {
                // Warehouse buildings: NO manufacturing
                buildingProperties.m_AllowedManufactured = Array.Empty<ResourceInEditor>();

                if (zoneKind != ZoneKind.Warehouse && buildingProperties.m_AllowedStored != null && buildingProperties.m_AllowedStored.Length > 0)
                {
                    var zoneStoredSet = zoneKind == ZoneKind.Light ? LightStoredSet : HeavyStoredSet;
                    buildingProperties.m_AllowedStored = buildingProperties.m_AllowedStored.Where(r => zoneStoredSet.Contains(r)).ToArray();
                }

                return;
            }

            // CRITICAL: Manufacturing buildings must have empty m_AllowedStored so BuildingProperties
            // does not attach WarehouseData and misclassify them as warehouses in ZoneSpawnSystem.
            buildingProperties.m_AllowedStored = Array.Empty<ResourceInEditor>();

            var targetMfgArray = zoneKind == ZoneKind.Light ? LightManufacturedResources : HeavyManufacturedResources;
            var targetMfgSet = zoneKind == ZoneKind.Light ? LightManufacturedSet : HeavyManufacturedSet;

            if (buildingProperties.m_AllowedManufactured != null && buildingProperties.m_AllowedManufactured.Length > 0)
            {
                buildingProperties.m_AllowedManufactured = buildingProperties.m_AllowedManufactured
                    .Where(r => targetMfgSet.Contains(r))
                    .ToArray();
            }
            else
            {
                buildingProperties.m_AllowedManufactured = targetMfgArray;
            }
        }

        private static int RemoveChimneysFromPrefabComponents(BuildingPrefab building)
        {
            int removedCount = 0;
            var random = new System.Random(building.name.GetHashCode());

            try
            {
                var componentsList = new List<ComponentBase>();
                building.GetComponents(componentsList);

                foreach (var component in componentsList)
                {
                    if (component is ObjectSubObjects subObjectsComponent &&
                        subObjectsComponent.m_SubObjects != null &&
                        subObjectsComponent.m_SubObjects.Length > 0)
                    {
                        var filteredSubObjects = new List<ObjectSubObjectInfo>();

                        foreach (var subObjInfo in subObjectsComponent.m_SubObjects)
                        {
                            if (subObjInfo.m_Object == null)
                            {
                                filteredSubObjects.Add(subObjInfo);
                                continue;
                            }

                            string prefabName = subObjInfo.m_Object.name;
                            bool shouldRemove = EffectNamesToRemove.Contains(prefabName);

                            if (!shouldRemove)
                            {
                                string lowerName = prefabName.ToLowerInvariant();
                                if (lowerName.Contains("chimney") ||
                                    lowerName.Contains("smoke") ||
                                    lowerName.Contains("steam") ||
                                    lowerName.Contains("vapor") ||
                                    lowerName.Contains("fire") ||
                                    lowerName.Contains("warninglight"))
                                {
                                    shouldRemove = true;
                                }
                            }

                            if (!shouldRemove && ReducedProbabilityDecorations.Contains(prefabName))
                            {
                                if (random.NextDouble() > LIGHT_DECORATION_PROBABILITY)
                                {
                                    shouldRemove = true;
                                }
                            }

                            if (shouldRemove)
                            {
                                removedCount++;
                            }
                            else
                            {
                                filteredSubObjects.Add(subObjInfo);
                            }
                        }

                        if (filteredSubObjects.Count < subObjectsComponent.m_SubObjects.Length)
                        {
                            subObjectsComponent.m_SubObjects = filteredSubObjects.ToArray();
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Mod.log.Error(ex, $"Error removing chimneys from prefab {building.name}");
            }

            return removedCount;
        }

        private void RegisterZoneLabels()
        {
            try
            {
                if (_lightIndustryZone == null || !_prefabSystem.TryGetEntity(_lightIndustryZone, out var lightEntity))
                {
                    Mod.log.Warn("Could not get entity for Light Industry zone");
                    return;
                }

                if (_heavyIndustryZone == null || !_prefabSystem.TryGetEntity(_heavyIndustryZone, out var heavyEntity))
                {
                    Mod.log.Warn("Could not get entity for Heavy Industry zone");
                    return;
                }

                Entity warehouseEntity = Entity.Null;
                if (_warehouseZone != null && !_prefabSystem.TryGetEntity(_warehouseZone, out warehouseEntity))
                {
                    Mod.log.Warn("Could not get entity for Warehouse zone");
                }

                var localeSource = new ZoneLocalizationSource(lightEntity, heavyEntity, warehouseEntity);
                foreach (var localeId in GameManager.instance.localizationManager.GetSupportedLocales())
                {
                    GameManager.instance.localizationManager.AddSource(localeId, localeSource);
                }

                Mod.log.Info("Zone UI labels registered successfully");
            }
            catch (Exception ex)
            {
                Mod.log.Error(ex, "Failed to register zone labels");
            }
        }

        private void PopulateSettingsDropdowns()
        {
            try
            {
                Setting.AvailableLightBuildingNames.Clear();
                Setting.AvailableHeavyBuildingNames.Clear();
                Setting.AvailableWarehouseBuildingNames.Clear();

                foreach (var building in _allDiscoveredSourceBuildings.OrderBy(b => b.name))
                {
                    Setting.AvailableLightBuildingNames.Add(building.name);
                    Setting.AvailableHeavyBuildingNames.Add(building.name);

                    if (IsWarehouseTypeBuilding(building))
                    {
                        Setting.AvailableWarehouseBuildingNames.Add(building.name);
                    }
                }

                if (!_settingsRegistered)
                {
                    Mod.Settings.RegisterInOptionsUI();
                    _settingsRegistered = true;
                    Mod.log.Info($"Settings UI registered ({Setting.AvailableLightBuildingNames.Count} total, {Setting.AvailableWarehouseBuildingNames.Count} warehouses)");
                }
            }
            catch (Exception ex)
            {
                Mod.log.Error(ex, "Failed to populate settings dropdowns");
            }
        }

        private void LogEconomicSummary()
        {
            Mod.log.Info("=== Economic Configuration Summary ===");
            Mod.log.Info($"LIGHT: SpaceMult={EconomicConstants.LIGHT_PRODUCTION_MULTIPLIER:P0}, Elec={EconomicConstants.LIGHT_ELECTRICITY_MULTIPLIER:P0}, Water={EconomicConstants.LIGHT_WATER_MULTIPLIER:P0}, Garbage={EconomicConstants.LIGHT_GARBAGE_MULTIPLIER:P0}, Upkeep={EconomicConstants.LIGHT_UPKEEP_MULTIPLIER:P0}, Pollution={PollutionConstants.LIGHT_INDUSTRY_AIR}/{PollutionConstants.LIGHT_INDUSTRY_GROUND}/{PollutionConstants.LIGHT_INDUSTRY_NOISE}");
            Mod.log.Info($"HEAVY: SpaceMult={EconomicConstants.HEAVY_PRODUCTION_MULTIPLIER:P0}, Elec={EconomicConstants.HEAVY_ELECTRICITY_MULTIPLIER:P0}, Water={EconomicConstants.HEAVY_WATER_MULTIPLIER:P0}, Garbage={EconomicConstants.HEAVY_GARBAGE_MULTIPLIER:P0}, Upkeep={EconomicConstants.HEAVY_UPKEEP_MULTIPLIER:P0}, Pollution=Vanilla");
            Mod.log.Info($"WAREHOUSE ZONE: {(Mod.Settings.EnableWarehouseZone ? "Enabled" : "Disabled")}");
        }
    }
}
