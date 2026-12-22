// No Big Truck evo for Cities: Skylines II
// Copyright (C) 2026 CityGecko
// Licensed under the GNU General Public License v3 or later. See LICENSE.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Game;
using Game.Buildings;
using Game.Common;
using Game.Companies;
using Game.Economy;
using Game.Prefabs;
using Game.Tools;
using Game.Vehicles;
using NoBigTruck.Rules;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace NoBigTruck.Systems
{
    /// <summary>
    /// Development tool, read only: how much stock of their input goods the buying companies have.
    /// Written with every rule status (5 minutes) while trucks are counted, one file per game session, so the
    /// development over time shows whether companies with limited orders run dry. Goods that only exist as
    /// semi-trailer load are not limited and serve as comparison. Not updated by the game, called on demand.
    /// </summary>
    public partial class StockSystem : GameSystemBase
    {
        private const int LowStock = 4000; // the game orders again below this amount or 25 % of the share
        private const int MaxExamples = 5;

        private EntityQuery m_CompanyQuery;
        private string m_Path;

        private sealed class Row
        {
            public int Companies;
            public int Empty;
            public int EmptyNothingComing;
            public int Low;
            public long Stock;
            public long Coming;
            public long Share;
            public readonly List<string> Examples = new List<string>();
        }

        protected override void OnCreate()
        {
            base.OnCreate();
            m_CompanyQuery = GetEntityQuery(
                ComponentType.ReadOnly<BuyingCompany>(),
                ComponentType.ReadOnly<PropertyRenter>(),
                ComponentType.ReadOnly<PrefabRef>(),
                ComponentType.ReadOnly<Resources>(),
                ComponentType.Exclude<Deleted>(),
                ComponentType.Exclude<Temp>());
        }

        protected override void OnUpdate()
        {
        }

        /// <summary>Starts a new file, so different cities are not mixed.</summary>
        public void NewCity() => m_Path = null;

        public void WriteStock()
        {
            try
            {
                EntityManager em = EntityManager;
                TripSplitSystem trucks = World.GetOrCreateSystemManaged<TripSplitSystem>();
                RuleData rule = RuleData.FromSettings(Mod.Settings);
                var rows = new SortedDictionary<string, Row>(StringComparer.Ordinal);
                var limitedTotal = new Row();
                var otherTotal = new Row();

                using (NativeArray<Entity> companies = m_CompanyQuery.ToEntityArray(Allocator.Temp))
                {
                    foreach (Entity company in companies)
                    {
                        Entity prefab = em.GetComponentData<PrefabRef>(company).m_Prefab;
                        if (!em.HasComponent<IndustrialProcessData>(prefab))
                        {
                            continue;
                        }

                        IndustrialProcessData process = em.GetComponentData<IndustrialProcessData>(prefab);
                        Resource first = process.m_Input1.m_Resource;
                        Resource second = process.m_Input2.m_Resource;
                        Resource output = process.m_Output.m_Resource;
                        int parts = (second != Resource.NoResource ? 2 : 1) + (output != first ? 1 : 0);
                        int share = em.HasComponent<StorageLimitData>(prefab) ? em.GetComponentData<StorageLimitData>(prefab).m_Limit / parts : 0;
                        PlaceKind kind = TruckClassifier.Classify(em, company, out _, out int2 lot);
                        bool restricted = rule.IsRestricted(kind, lot);

                        foreach (Resource good in new[] { first, second })
                        {
                            // Goods without a truck (money, services, software ...) have no delivery to watch.
                            if (good == Resource.NoResource || !trucks.HasTruck(good))
                            {
                                continue;
                            }

                            int stock = EconomyUtils.GetResources(good, em.GetBuffer<Resources>(company, true));
                            int coming = Coming(em, company, good);
                            trucks.RigidAlternative(good, out int capacity);
                            bool limited = restricted && capacity > 0;
                            string key = $"{kind}\t{good}\t{(limited ? $"limited to {capacity}" : "not limited")}";
                            if (!rows.TryGetValue(key, out Row row))
                            {
                                rows[key] = row = new Row();
                            }

                            foreach (Row r in new[] { row, limited ? limitedTotal : otherTotal })
                            {
                                r.Companies++;
                                r.Stock += stock;
                                r.Coming += coming;
                                r.Share += share;
                                r.Low += stock < LowStock ? 1 : 0;
                                r.Empty += stock <= 0 ? 1 : 0;
                                r.EmptyNothingComing += stock <= 0 && coming <= 0 ? 1 : 0;
                            }

                            if (stock <= 0 && row.Examples.Count < MaxExamples)
                            {
                                row.Examples.Add($"{TruckClassifier.PrefabName(em, prefab)} {lot.x}x{lot.y} coming {coming}");
                            }
                        }
                    }
                }

                string now = DateTime.Now.ToString("HH:mm:ss");
                var sb = new StringBuilder();
                if (m_Path == null)
                {
                    m_Path = Path.Combine(TruckDumpSystem.OutputFolder, $"stock_{TruckDumpSystem.FileStamp()}.tsv");
                    sb.AppendLine("Time\tKind\tGood\tRule\tCompanies\tEmpty\tEmptyNothingComing\tLow\tAverageStock\tAverageComing\tAverageStorageShare\tEmpty examples");
                }

                foreach (KeyValuePair<string, Row> kv in rows)
                {
                    Row r = kv.Value;
                    sb.AppendLine(string.Join("\t", now, kv.Key, r.Companies, r.Empty, r.EmptyNothingComing, r.Low,
                        r.Stock / r.Companies, r.Coming / r.Companies, r.Share / r.Companies, string.Join(" | ", r.Examples)));
                }

                File.AppendAllText(m_Path, sb.ToString(), new UTF8Encoding(false));
                Mod.log.Info($"Stock of input goods: limited {Summary(limitedTotal)}; not limited {Summary(otherTotal)} -> {Path.GetFileName(m_Path)}");
            }
            catch (Exception ex)
            {
                Mod.log.Error(ex, "Stock report failed");
            }
        }

        private static string Summary(Row r) => r.Companies == 0
            ? "none"
            : $"{r.Companies} stocks, {r.Empty} empty ({r.EmptyNothingComing} with nothing on the way), {r.Low} below {LowStock}, average {r.Stock / r.Companies}";

        /// <summary>Load of the company's own trucks that fetch this good.</summary>
        private static int Coming(EntityManager em, Entity company, Resource good)
        {
            if (!em.HasBuffer<OwnedVehicle>(company))
            {
                return 0;
            }

            int sum = 0;
            DynamicBuffer<OwnedVehicle> vehicles = em.GetBuffer<OwnedVehicle>(company, true);
            for (int i = 0; i < vehicles.Length; i++)
            {
                Entity vehicle = vehicles[i].m_Vehicle;
                if (!em.HasComponent<Game.Vehicles.DeliveryTruck>(vehicle)
                    || (em.GetComponentData<Game.Vehicles.DeliveryTruck>(vehicle).m_State & DeliveryTruckFlags.Buying) == 0)
                {
                    continue;
                }

                if (em.HasBuffer<LayoutElement>(vehicle) && em.GetBuffer<LayoutElement>(vehicle, true).Length > 0)
                {
                    DynamicBuffer<LayoutElement> layout = em.GetBuffer<LayoutElement>(vehicle, true);
                    for (int j = 0; j < layout.Length; j++)
                    {
                        sum += Load(em, layout[j].m_Vehicle, good);
                    }
                }
                else
                {
                    sum += Load(em, vehicle, good);
                }
            }

            return sum;
        }

        private static int Load(EntityManager em, Entity vehicle, Resource good)
        {
            if (!em.HasComponent<Game.Vehicles.DeliveryTruck>(vehicle))
            {
                return 0;
            }

            Game.Vehicles.DeliveryTruck truck = em.GetComponentData<Game.Vehicles.DeliveryTruck>(vehicle);
            return truck.m_Resource == good ? truck.m_Amount : 0;
        }
    }
}
