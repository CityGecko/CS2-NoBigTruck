// No Big Truck evo for Cities: Skylines II
// Copyright (C) 2026 CityGecko
// Licensed under the GNU General Public License v3 or later. See LICENSE.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Colossal.Serialization.Entities;
using Game;
using Game.Common;
using Game.Economy;
using Game.Prefabs;
using Game.Vehicles;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace NoBigTruck.Systems
{
    /// <summary>
    /// Phase 0 development tool, read only: counts every new delivery truck by source kind, target kind,
    /// target zone, target lot size and truck size. Shows how often a No Big Truck rule would apply and
    /// which building kinds exist in CS2. Runs in ModificationEnd, where new vehicles still carry Created.
    /// </summary>
    public partial class TruckCensusSystem : GameSystemBase
    {
        private const int MaxExamples = 3;

        private EntityQuery m_NewTruckQuery;
        private readonly Dictionary<string, Row> m_Rows = new Dictionary<string, Row>(StringComparer.Ordinal);
        private int m_Total;
        private DateTime m_Since = DateTime.Now;

        private sealed class Row
        {
            public int Count;
            public readonly List<string> Examples = new List<string>();
        }

        protected override void OnCreate()
        {
            base.OnCreate();
            m_NewTruckQuery = GetEntityQuery(
                ComponentType.ReadOnly<Game.Vehicles.DeliveryTruck>(),
                ComponentType.ReadOnly<Created>(),
                ComponentType.ReadOnly<PrefabRef>(),
                ComponentType.ReadOnly<Target>());
            RequireForUpdate(m_NewTruckQuery);
            Mod.log.Info($"{nameof(TruckCensusSystem)} created");
        }

        protected override void OnGameLoadingComplete(Purpose purpose, GameMode mode)
        {
            base.OnGameLoadingComplete(purpose, mode);
            if (m_Total > 0)
            {
                WriteCensus("new city loaded", reset: true);
            }

            Reset();
        }

        protected override void OnUpdate()
        {
            if (Mod.Settings == null || !Mod.Settings.CensusEnabled)
            {
                return;
            }

            long start = Perf.Census.Begin();
            EntityManager em = EntityManager;
            using (NativeArray<Entity> trucks = m_NewTruckQuery.ToEntityArray(Allocator.Temp))
            {
                foreach (Entity truck in trucks)
                {
                    // Trailers are vehicles of their own; count the leading vehicle only.
                    if (em.HasComponent<Controller>(truck) && em.GetComponentData<Controller>(truck).m_Controller != truck)
                    {
                        continue;
                    }

                    Count(em, truck);
                }
            }

            Perf.Census.End(start);
        }

        private void Count(EntityManager em, Entity truck)
        {
            Entity prefab = em.GetComponentData<PrefabRef>(truck).m_Prefab;
            Entity target = em.GetComponentData<Target>(truck).m_Target;
            Entity source = em.HasComponent<Game.Objects.TripSource>(truck) ? em.GetComponentData<Game.Objects.TripSource>(truck).m_Source : Entity.Null;
            Entity owner = em.HasComponent<Owner>(truck) ? em.GetComponentData<Owner>(truck).m_Owner : Entity.Null;
            Game.Vehicles.DeliveryTruck state = em.GetComponentData<Game.Vehicles.DeliveryTruck>(truck);

            // Home = the company/building the truck belongs to; Other = the trip target.
            // "fetch" trucks (shops, offices, factories buying goods) drive empty to the seller and back home
            // loaded, so for a No Big Truck rule BOTH ends matter.
            PlaceKind homeKind = TruckClassifier.Classify(em, owner != Entity.Null ? owner : source, out string homeZone, out int2 homeLot);
            PlaceKind otherKind = TruckClassifier.Classify(em, target, out string otherZone, out int2 otherLot);

            Resource good = state.m_Resource;
            int amount = state.m_Amount;
            int trailers = 0;
            if (em.HasBuffer<LayoutElement>(truck))
            {
                DynamicBuffer<LayoutElement> layout = em.GetBuffer<LayoutElement>(truck, true);
                trailers = math.max(0, layout.Length - 1);
                for (int i = 1; i < layout.Length && good == Resource.NoResource; i++)
                {
                    Entity trailer = layout[i].m_Vehicle;
                    if (em.HasComponent<Game.Vehicles.DeliveryTruck>(trailer))
                    {
                        // The tractor carries nothing, the cargo is on the trailer.
                        Game.Vehicles.DeliveryTruck t = em.GetComponentData<Game.Vehicles.DeliveryTruck>(trailer);
                        good = t.m_Resource;
                        amount = t.m_Amount;
                    }
                }
            }

            // Size class does not separate vans from big trucks (all Large in 1.7); trailers do.
            string kind = trailers > 0 ? $"semi+{trailers}" : "rigid";
            string direction = (state.m_State & DeliveryTruckFlags.Buying) != 0 ? "fetch" : "deliver";

            string key = string.Join("\t", homeKind, homeZone, $"{homeLot.x}x{homeLot.y}", otherKind, otherZone, $"{otherLot.x}x{otherLot.y}", direction, kind, good);
            if (!m_Rows.TryGetValue(key, out Row row))
            {
                row = new Row();
                m_Rows[key] = row;
            }

            row.Count++;
            m_Total++;
            if (row.Examples.Count < MaxExamples)
            {
                row.Examples.Add($"{TruckClassifier.PrefabName(em, prefab)} {amount}");
            }
        }

        public void WriteCensus(string reason, bool reset)
        {
            try
            {
                string path = Path.Combine(TruckDumpSystem.OutputFolder, $"census_{TruckDumpSystem.FileStamp()}.tsv");
                var sb = new StringBuilder();
                sb.AppendLine("Count\tHome\tHomeZone\tHomeLot\tOther\tOtherZone\tOtherLot\tDirection\tKind\tGood\tExamples (truck amount)");
                foreach (var kv in m_Rows.OrderByDescending(r => r.Value.Count))
                {
                    sb.AppendLine($"{kv.Value.Count}\t{kv.Key}\t{string.Join(" | ", kv.Value.Examples)}");
                }

                File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
                Mod.log.Info($"Truck census ({reason}): {m_Total} trucks since {m_Since:HH:mm:ss}, {m_Rows.Count} rows -> {path}");
                World.GetExistingSystemManaged<Rules.TripSplitSystem>()?.LogStatus();
            }
            catch (Exception ex)
            {
                Mod.log.Error(ex, "Truck census failed");
            }

            if (reset)
            {
                Reset();
            }
        }

        private void Reset()
        {
            m_Rows.Clear();
            m_Total = 0;
            m_Since = DateTime.Now;
        }
    }
}
