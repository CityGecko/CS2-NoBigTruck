// No Big Truck evo for Cities: Skylines II
// Copyright (C) 2026 CityGecko
// Licensed under the GNU General Public License v3 or later. See LICENSE.

using Game.Buildings;
using Game.Companies;
using Game.Prefabs;
using Game.Zones;
using NoBigTruck.Systems;
using Unity.Entities;
using Unity.Mathematics;

namespace NoBigTruck.Rules
{
    /// <summary>
    /// Job version of <see cref="TruckClassifier.Classify"/>: which kind of place an entity (company,
    /// building or outside connection) is, and the lot size of its building. Same order of checks.
    /// </summary>
    public struct PlaceLookup
    {
        [Unity.Collections.ReadOnly] public ComponentLookup<PropertyRenter> PropertyRenters;
        [Unity.Collections.ReadOnly] public BufferLookup<Renter> Renters;
        [Unity.Collections.ReadOnly] public ComponentLookup<CompanyData> Companies;
        [Unity.Collections.ReadOnly] public ComponentLookup<Game.Objects.OutsideConnection> OutsideConnections;
        [Unity.Collections.ReadOnly] public ComponentLookup<Game.Buildings.CargoTransportStation> CargoStations;
        [Unity.Collections.ReadOnly] public ComponentLookup<Game.Companies.StorageCompany> Storages;
        [Unity.Collections.ReadOnly] public ComponentLookup<Game.Companies.ExtractorCompany> Extractors;
        [Unity.Collections.ReadOnly] public ComponentLookup<CommercialCompany> CommercialCompanies;
        [Unity.Collections.ReadOnly] public ComponentLookup<CommercialProperty> CommercialProperties;
        [Unity.Collections.ReadOnly] public ComponentLookup<IndustrialCompany> IndustrialCompanies;
        [Unity.Collections.ReadOnly] public ComponentLookup<Game.Companies.ProcessingCompany> Processings;
        [Unity.Collections.ReadOnly] public ComponentLookup<OfficeProperty> Offices;
        [Unity.Collections.ReadOnly] public ComponentLookup<ResidentialProperty> Residentials;
        [Unity.Collections.ReadOnly] public ComponentLookup<PrefabRef> PrefabRefs;
        [Unity.Collections.ReadOnly] public ComponentLookup<BuildingData> BuildingDatas;
        [Unity.Collections.ReadOnly] public ComponentLookup<SpawnableBuildingData> Spawnables;
        [Unity.Collections.ReadOnly] public ComponentLookup<ZoneData> Zones;

        public void Init(SystemBase system)
        {
            PropertyRenters = system.GetComponentLookup<PropertyRenter>(true);
            Renters = system.GetBufferLookup<Renter>(true);
            Companies = system.GetComponentLookup<CompanyData>(true);
            OutsideConnections = system.GetComponentLookup<Game.Objects.OutsideConnection>(true);
            CargoStations = system.GetComponentLookup<Game.Buildings.CargoTransportStation>(true);
            Storages = system.GetComponentLookup<Game.Companies.StorageCompany>(true);
            Extractors = system.GetComponentLookup<Game.Companies.ExtractorCompany>(true);
            CommercialCompanies = system.GetComponentLookup<CommercialCompany>(true);
            CommercialProperties = system.GetComponentLookup<CommercialProperty>(true);
            IndustrialCompanies = system.GetComponentLookup<IndustrialCompany>(true);
            Processings = system.GetComponentLookup<Game.Companies.ProcessingCompany>(true);
            Offices = system.GetComponentLookup<OfficeProperty>(true);
            Residentials = system.GetComponentLookup<ResidentialProperty>(true);
            PrefabRefs = system.GetComponentLookup<PrefabRef>(true);
            BuildingDatas = system.GetComponentLookup<BuildingData>(true);
            Spawnables = system.GetComponentLookup<SpawnableBuildingData>(true);
            Zones = system.GetComponentLookup<ZoneData>(true);
        }

        public void Update(SystemBase system)
        {
            PropertyRenters.Update(system);
            Renters.Update(system);
            Companies.Update(system);
            OutsideConnections.Update(system);
            CargoStations.Update(system);
            Storages.Update(system);
            Extractors.Update(system);
            CommercialCompanies.Update(system);
            CommercialProperties.Update(system);
            IndustrialCompanies.Update(system);
            Processings.Update(system);
            Offices.Update(system);
            Residentials.Update(system);
            PrefabRefs.Update(system);
            BuildingDatas.Update(system);
            Spawnables.Update(system);
            Zones.Update(system);
        }

        public PlaceKind Classify(Entity entity, out int2 lot)
        {
            lot = default;
            if (entity == Entity.Null)
            {
                return PlaceKind.Unknown;
            }

            Entity building = PropertyRenters.HasComponent(entity) ? PropertyRenters[entity].m_Property : entity;
            Entity company = entity;
            if (!Companies.HasComponent(entity) && Renters.HasBuffer(entity))
            {
                DynamicBuffer<Renter> renters = Renters[entity];
                for (int i = 0; i < renters.Length; i++)
                {
                    if (Companies.HasComponent(renters[i].m_Renter))
                    {
                        company = renters[i].m_Renter;
                        break;
                    }
                }
            }

            Entity prefab = Entity.Null;
            if (PrefabRefs.HasComponent(building))
            {
                prefab = PrefabRefs[building].m_Prefab;
                if (BuildingDatas.HasComponent(prefab))
                {
                    lot = BuildingDatas[prefab].m_LotSize;
                }
            }

            if (OutsideConnections.HasComponent(building) || OutsideConnections.HasComponent(entity)) return PlaceKind.Outside;
            if (CargoStations.HasComponent(building)) return PlaceKind.CargoStation;
            if (Storages.HasComponent(company)) return PlaceKind.Warehouse;
            if (Extractors.HasComponent(company)) return PlaceKind.Extractor;
            if (CommercialCompanies.HasComponent(company) || CommercialProperties.HasComponent(building)) return PlaceKind.Commercial;
            if (IndustrialCompanies.HasComponent(company) || Processings.HasComponent(company))
            {
                return Offices.HasComponent(building) ? PlaceKind.Office : PlaceKind.Industry;
            }

            if (Residentials.HasComponent(building)) return PlaceKind.Residential;

            if (prefab != Entity.Null)
            {
                if (Spawnables.HasComponent(prefab))
                {
                    Entity zone = Spawnables[prefab].m_ZonePrefab;
                    if (Zones.HasComponent(zone))
                    {
                        switch (Zones[zone].m_AreaType)
                        {
                            case AreaType.Commercial: return PlaceKind.Commercial;
                            case AreaType.Industrial: return PlaceKind.Industry;
                            case AreaType.Residential: return PlaceKind.Residential;
                        }
                    }
                }
                else if (BuildingDatas.HasComponent(prefab))
                {
                    return PlaceKind.Service;
                }
            }

            return PlaceKind.Unknown;
        }
    }
}
