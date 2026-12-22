// No Big Truck evo for Cities: Skylines II
// Copyright (C) 2026 CityGecko
// Licensed under the GNU General Public License v3 or later. See LICENSE.

using Game.Buildings;
using Game.Companies;
using Game.Prefabs;
using Game.Vehicles;
using Game.Zones;
using Unity.Entities;
using Unity.Mathematics;

namespace NoBigTruck.Systems
{
    /// <summary>
    /// Building kinds a delivery can come from or go to. Same idea as the source and target types of
    /// No Big Truck for Cities: Skylines, adapted to the CS2 company model.
    /// </summary>
    public enum PlaceKind
    {
        Unknown,
        Outside,
        Warehouse,
        CargoStation,
        Industry,
        Extractor,
        Commercial,
        Office,
        Residential,
        Service,
    }

    /// <summary>Read-only helpers shared by the Phase 0 systems.</summary>
    public static class TruckClassifier
    {
        /// <summary>
        /// The company or building entity a truck belongs to or drives to may be a company (renter);
        /// returns the building it rents, otherwise the entity itself.
        /// </summary>
        public static Entity ResolveBuilding(EntityManager em, Entity entity)
        {
            if (entity != Entity.Null && em.HasComponent<PropertyRenter>(entity))
            {
                return em.GetComponentData<PropertyRenter>(entity).m_Property;
            }

            return entity;
        }

        /// <summary>The company renting a building, if the entity is a building with one renter company.</summary>
        public static Entity ResolveCompany(EntityManager em, Entity entity)
        {
            if (entity == Entity.Null || em.HasComponent<CompanyData>(entity))
            {
                return entity;
            }

            if (em.HasBuffer<Renter>(entity))
            {
                DynamicBuffer<Renter> renters = em.GetBuffer<Renter>(entity, true);
                for (int i = 0; i < renters.Length; i++)
                {
                    if (em.HasComponent<CompanyData>(renters[i].m_Renter))
                    {
                        return renters[i].m_Renter;
                    }
                }
            }

            return entity;
        }

        public static PlaceKind Classify(EntityManager em, Entity entity, out string zoneName, out int2 lotSize)
        {
            zoneName = string.Empty;
            lotSize = default;
            if (entity == Entity.Null || !em.Exists(entity))
            {
                return PlaceKind.Unknown;
            }

            Entity building = ResolveBuilding(em, entity);
            Entity company = ResolveCompany(em, entity);

            if (building != Entity.Null && em.HasComponent<PrefabRef>(building))
            {
                Entity prefab = em.GetComponentData<PrefabRef>(building).m_Prefab;
                if (em.HasComponent<BuildingData>(prefab))
                {
                    lotSize = em.GetComponentData<BuildingData>(prefab).m_LotSize;
                }

                if (em.HasComponent<SpawnableBuildingData>(prefab))
                {
                    Entity zone = em.GetComponentData<SpawnableBuildingData>(prefab).m_ZonePrefab;
                    zoneName = PrefabName(em, zone);
                }
            }

            if (em.HasComponent<Game.Objects.OutsideConnection>(building) || em.HasComponent<Game.Objects.OutsideConnection>(entity))
            {
                return PlaceKind.Outside;
            }

            // Cargo train station, harbour, cargo airport: storage company inside a transport station.
            if (em.HasComponent<Game.Buildings.CargoTransportStation>(building))
            {
                return PlaceKind.CargoStation;
            }

            if (em.HasComponent<Game.Companies.StorageCompany>(company))
            {
                return PlaceKind.Warehouse;
            }

            if (em.HasComponent<Game.Companies.ExtractorCompany>(company))
            {
                return PlaceKind.Extractor;
            }

            // Commercial before industrial: shops and restaurants carry ProcessingCompany as well.
            if (em.HasComponent<CommercialCompany>(company) || em.HasComponent<CommercialProperty>(building))
            {
                return PlaceKind.Commercial;
            }

            if (em.HasComponent<IndustrialCompany>(company) || em.HasComponent<Game.Companies.ProcessingCompany>(company))
            {
                // Offices are industrial companies in CS2; the building tells them apart.
                return em.HasComponent<OfficeProperty>(building) ? PlaceKind.Office : PlaceKind.Industry;
            }

            if (em.HasComponent<ResidentialProperty>(building))
            {
                return PlaceKind.Residential;
            }

            if (building != Entity.Null && em.HasComponent<PrefabRef>(building))
            {
                Entity prefab = em.GetComponentData<PrefabRef>(building).m_Prefab;
                if (em.HasComponent<SpawnableBuildingData>(prefab))
                {
                    Entity zone = em.GetComponentData<SpawnableBuildingData>(prefab).m_ZonePrefab;
                    if (em.HasComponent<ZoneData>(zone))
                    {
                        switch (em.GetComponentData<ZoneData>(zone).m_AreaType)
                        {
                            case AreaType.Commercial: return PlaceKind.Commercial;
                            case AreaType.Industrial: return PlaceKind.Industry;
                            case AreaType.Residential: return PlaceKind.Residential;
                        }
                    }
                }
                else
                {
                    // Not zoned: a service building (post, garbage, hospital ...).
                    return PlaceKind.Service;
                }
            }

            return PlaceKind.Unknown;
        }

        /// <summary>Size class of a vehicle prefab, Undefined if it has no CarData.</summary>
        public static SizeClass SizeOf(EntityManager em, Entity prefab) =>
            prefab != Entity.Null && em.HasComponent<CarData>(prefab) ? em.GetComponentData<CarData>(prefab).m_SizeClass : SizeClass.Undefined;

        public static string PrefabName(EntityManager em, Entity prefab)
        {
            if (prefab == Entity.Null)
            {
                return string.Empty;
            }

            PrefabSystem prefabSystem = em.World.GetExistingSystemManaged<PrefabSystem>();
            if (prefabSystem != null && prefabSystem.TryGetPrefab(prefab, out PrefabBase p))
            {
                return p.name;
            }

            return prefabSystem != null ? prefabSystem.GetPrefabName(prefab) : $"Entity({prefab.Index}:{prefab.Version})";
        }
    }
}
