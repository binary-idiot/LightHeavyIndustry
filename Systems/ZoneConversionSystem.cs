using System;
using System.Collections.Generic;
using Game;
using Game.Buildings;
using Game.Common;
using Game.Prefabs;
using Game.Zones;
using Unity.Collections;
using Unity.Entities;

namespace LightHeavyIndustry.Systems
{
    /// <summary>
    /// Converts all Light, Heavy, and Warehouse Industry buildings and zoned cells back to vanilla Industrial.
    /// Use this before uninstalling the mod to prevent buildings from disappearing or lots becoming condemned.
    /// </summary>
    public partial class ZoneConversionSystem : GameSystemBase
    {
        private PrefabSystem _prefabSystem;
        private EntityQuery _allBuildingsQuery;
        private EntityQuery _zoneQuery;
        private EntityQuery _spawnableBuildingQuery;
        private EntityQuery _zoneBlocksQuery;

        protected override void OnCreate()
        {
            base.OnCreate();

            _prefabSystem = World.GetOrCreateSystemManaged<PrefabSystem>();

            _allBuildingsQuery = GetEntityQuery(new EntityQueryDesc
            {
                All = new[]
                {
                    ComponentType.ReadOnly<Building>(),
                    ComponentType.ReadOnly<PrefabRef>()
                },
                None = new[] { ComponentType.ReadOnly<Deleted>() }
            });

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

            _zoneBlocksQuery = GetEntityQuery(new EntityQueryDesc
            {
                All = new[]
                {
                    ComponentType.ReadOnly<Block>(),
                    ComponentType.ReadWrite<Cell>()
                },
                None = new[] { ComponentType.ReadOnly<Deleted>() }
            });

            Mod.log.Info("ZoneConversionSystem created");
        }

        protected override void OnUpdate()
        {
            if (!Setting.PendingConvertToVanilla)
                return;

            Setting.PendingConvertToVanilla = false;

            try
            {
                Mod.log.Info("=== Converting All Industry Back to Vanilla ===");

                if (!TryResolveZones(out var vanillaZone, out var vanillaZoneType, out var customZoneTypes))
                {
                    Mod.log.Error("Cannot find vanilla Industrial Manufacturing zone!");
                    return;
                }

                var vanillaBuildingEntities = BuildVanillaBuildingLookup(vanillaZone);
                int convertedBuildings = ConvertAllBuildings(vanillaBuildingEntities);
                int convertedBlocks = ConvertAllZonedCells(vanillaZoneType, customZoneTypes);

                Mod.log.Info($"=== Conversion Complete: {convertedBuildings} buildings and {convertedBlocks} zone blocks converted ===");
                Mod.log.Info("Save your city, then you can safely uninstall the mod.");
            }
            catch (Exception ex)
            {
                Mod.log.Error(ex, "Zone conversion failed");
            }
        }

        private bool TryResolveZones(out ZonePrefab vanillaZone, out ZoneType vanillaZoneType, out HashSet<ushort> customZoneIndices)
        {
            vanillaZone = null;
            vanillaZoneType = default;
            customZoneIndices = new HashSet<ushort>();

            using var zoneEntities = _zoneQuery.ToEntityArray(Allocator.Temp);
            foreach (var entity in zoneEntities)
            {
                if (!_prefabSystem.TryGetPrefab<ZonePrefab>(entity, out var zone))
                    continue;

                var zoneData = EntityManager.GetComponentData<ZoneData>(entity);
                if (zone.name == "Industrial Manufacturing")
                {
                    vanillaZone = zone;
                    vanillaZoneType = zoneData.m_ZoneType;
                }
                else if (zone.name == LightHeavyIndustryZoningSystem.LightZoneName ||
                         zone.name == LightHeavyIndustryZoningSystem.HeavyZoneName ||
                         zone.name == LightHeavyIndustryZoningSystem.WarehouseZoneName)
                {
                    customZoneIndices.Add(zoneData.m_ZoneType.m_Index);
                }
            }

            return vanillaZone != null;
        }

        private Dictionary<string, Entity> BuildVanillaBuildingLookup(ZonePrefab vanillaZone)
        {
            var lookup = new Dictionary<string, Entity>(StringComparer.Ordinal);
            using var prefabEntities = _spawnableBuildingQuery.ToEntityArray(Allocator.Temp);

            foreach (var entity in prefabEntities)
            {
                if (!_prefabSystem.TryGetPrefab<BuildingPrefab>(entity, out var building))
                    continue;

                if (building.TryGet<SpawnableBuilding>(out var spawnable) && spawnable.m_ZoneType == vanillaZone)
                {
                    lookup[building.name] = entity;
                }
            }

            return lookup;
        }

        private int ConvertAllBuildings(Dictionary<string, Entity> vanillaBuildingEntities)
        {
            using var buildings = _allBuildingsQuery.ToEntityArray(Allocator.Temp);
            int convertedCount = 0;

            Mod.log.Info($"Scanning {buildings.Length} buildings...");

            foreach (var buildingEntity in buildings)
            {
                var prefabRef = EntityManager.GetComponentData<PrefabRef>(buildingEntity);
                if (!_prefabSystem.TryGetPrefab<BuildingPrefab>(prefabRef.m_Prefab, out var buildingPrefab))
                    continue;

                string vanillaName = StripCustomPrefix(buildingPrefab.name);
                if (vanillaName == null)
                    continue;

                if (vanillaBuildingEntities.TryGetValue(vanillaName, out var vanillaPrefabEntity))
                {
                    prefabRef.m_Prefab = vanillaPrefabEntity;
                    EntityManager.SetComponentData(buildingEntity, prefabRef);
                    if (!EntityManager.HasComponent<Updated>(buildingEntity))
                    {
                        EntityManager.AddComponent<Updated>(buildingEntity);
                    }

                    convertedCount++;
                    if (convertedCount <= 10)
                    {
                        Mod.log.Info($"  Converted building: {buildingPrefab.name} -> {vanillaName}");
                    }
                }
                else
                {
                    Mod.log.Warn($"Could not find vanilla building: {vanillaName}");
                }
            }

            return convertedCount;
        }

        private int ConvertAllZonedCells(ZoneType vanillaZoneType, HashSet<ushort> customZoneIndices)
        {
            if (customZoneIndices.Count == 0)
                return 0;

            using var blocks = _zoneBlocksQuery.ToEntityArray(Allocator.Temp);
            int modifiedBlocks = 0;
            int convertedCells = 0;

            foreach (var blockEntity in blocks)
            {
                var cells = EntityManager.GetBuffer<Cell>(blockEntity);
                bool blockModified = false;

                for (int i = 0; i < cells.Length; i++)
                {
                    var cell = cells[i];
                    if (customZoneIndices.Contains(cell.m_Zone.m_Index))
                    {
                        cell.m_Zone = vanillaZoneType;
                        cells[i] = cell;
                        blockModified = true;
                        convertedCells++;
                    }
                }

                if (blockModified)
                {
                    modifiedBlocks++;
                    if (!EntityManager.HasComponent<Updated>(blockEntity))
                    {
                        EntityManager.AddComponent<Updated>(blockEntity);
                    }
                }
            }

            Mod.log.Info($"Converted {convertedCells} zoned cells across {modifiedBlocks} zone blocks to vanilla Industrial Manufacturing");
            return modifiedBlocks;
        }

        private static string StripCustomPrefix(string name)
        {
            if (name.StartsWith(LightHeavyIndustryZoningSystem.LightBuildingPrefix, StringComparison.Ordinal))
                return name.Substring(LightHeavyIndustryZoningSystem.LightBuildingPrefix.Length);
            if (name.StartsWith(LightHeavyIndustryZoningSystem.HeavyBuildingPrefix, StringComparison.Ordinal))
                return name.Substring(LightHeavyIndustryZoningSystem.HeavyBuildingPrefix.Length);
            if (name.StartsWith(LightHeavyIndustryZoningSystem.WarehouseBuildingPrefix, StringComparison.Ordinal))
                return name.Substring(LightHeavyIndustryZoningSystem.WarehouseBuildingPrefix.Length);
            return null;
        }
    }
}
