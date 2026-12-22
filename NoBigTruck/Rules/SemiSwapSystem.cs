// No Big Truck evo for Cities: Skylines II
// Copyright (C) 2026 CityGecko
// Licensed under the GNU General Public License v3 or later. See LICENSE.

using System;
using System.Collections.Generic;
using System.Linq;
using Game;
using Game.Common;
using Game.Economy;
using Game.Prefabs;
using Game.Vehicles;
using NoBigTruck.Systems;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace NoBigTruck.Rules
{
    /// <summary>
    /// Goods deliveries to buildings (construction material, upkeep) do not go through trip orders: the
    /// delivering facility (outside connection, warehouse) creates the truck directly, always as big as the
    /// good allows, and takes the loaded amount from its stock. This system runs at the very start of
    /// Modification1, in the frame the truck appears (still marked Created, not yet registered anywhere):
    /// if the rule covers the trip, the semi-trailer becomes the largest vehicle without trailer for the
    /// good, the trailers are removed and the part of the load that no longer fits goes back to the stock
    /// of the delivering facility. Tractor and rigid trucks share the same entity layout in 1.7.
    /// </summary>
    public partial class SemiSwapSystem : GameSystemBase
    {
        private EntityQuery m_NewSemiQuery;
        private TripSplitSystem m_TripSplit;
        private readonly HashSet<string> m_ReportedArchetypes = new HashSet<string>(StringComparer.Ordinal);

        public int Swapped { get; private set; }

        public int Refunded { get; private set; }

        protected override void OnCreate()
        {
            base.OnCreate();
            m_TripSplit = World.GetOrCreateSystemManaged<TripSplitSystem>();
            m_NewSemiQuery = GetEntityQuery(
                ComponentType.ReadOnly<Game.Vehicles.DeliveryTruck>(),
                ComponentType.ReadOnly<GoodsDeliveryVehicle>(),
                ComponentType.ReadOnly<Created>(),
                ComponentType.ReadOnly<LayoutElement>(),
                ComponentType.ReadOnly<Target>(),
                ComponentType.ReadOnly<Owner>(),
                ComponentType.ReadOnly<PrefabRef>());
            RequireForUpdate(m_NewSemiQuery);
            Mod.log.Info($"{nameof(SemiSwapSystem)} created");
        }

        protected override void OnUpdate()
        {
            RuleData rule = RuleData.FromSettings(Mod.Settings);
            if (!rule.Enabled || rule.KindMask == 0)
            {
                return;
            }

            long start = Perf.Swap.Begin();
            EntityManager em = EntityManager;
            using (NativeArray<Entity> trucks = m_NewSemiQuery.ToEntityArray(Allocator.Temp))
            {
                foreach (Entity truck in trucks)
                {
                    try
                    {
                        TrySwap(em, truck, rule);
                    }
                    catch (Exception ex)
                    {
                        Mod.log.Error(ex, $"Semi swap failed for truck {truck.Index}:{truck.Version}");
                    }
                }
            }

            Perf.Swap.End(start);
        }

        private void TrySwap(EntityManager em, Entity truck, RuleData rule)
        {
            DynamicBuffer<LayoutElement> layout = em.GetBuffer<LayoutElement>(truck, true);
            if (layout.Length < 2)
            {
                return;
            }

            // Cargo is on the trailers.
            Resource resource = Resource.NoResource;
            int total = 0;
            var trailers = new List<Entity>();
            for (int i = 0; i < layout.Length; i++)
            {
                Entity vehicle = layout[i].m_Vehicle;
                if (vehicle == truck)
                {
                    continue;
                }

                trailers.Add(vehicle);
                if (em.HasComponent<Game.Vehicles.DeliveryTruck>(vehicle))
                {
                    Game.Vehicles.DeliveryTruck t = em.GetComponentData<Game.Vehicles.DeliveryTruck>(vehicle);
                    if (t.m_Resource != Resource.NoResource)
                    {
                        resource = t.m_Resource;
                        total += t.m_Amount;
                    }
                }
            }

            if (resource == Resource.NoResource)
            {
                return;
            }

            Entity rigid = m_TripSplit.RigidAlternative(resource, out int capacity);
            if (rigid == Entity.Null || capacity <= 0)
            {
                return;
            }

            Entity owner = em.GetComponentData<Owner>(truck).m_Owner;
            Entity target = em.GetComponentData<Target>(truck).m_Target;
            PlaceKind homeKind = TruckClassifier.Classify(em, owner, out _, out int2 homeLot);
            PlaceKind otherKind = TruckClassifier.Classify(em, target, out _, out int2 otherLot);
            if (!rule.IsRestricted(homeKind, homeLot) && !rule.IsRestricted(otherKind, otherLot))
            {
                return;
            }

            int load = math.min(total, capacity);
            int refund = total - load;

            ReportArchetypeDifference(em, truck, rigid);

            Game.Vehicles.DeliveryTruck lead = em.GetComponentData<Game.Vehicles.DeliveryTruck>(truck);
            lead.m_Resource = resource;
            lead.m_Amount = load;
            em.SetComponentData(truck, lead);
            em.SetComponentData(truck, new PrefabRef { m_Prefab = rigid });
            em.RemoveComponent<LayoutElement>(truck);
            foreach (Entity trailer in trailers)
            {
                em.DestroyEntity(trailer);
            }

            if (refund > 0 && em.HasBuffer<Resources>(owner))
            {
                EconomyUtils.AddResources(resource, refund, em.GetBuffer<Resources>(owner));
                Refunded += refund;
            }

            Swapped++;
        }

        /// <summary>
        /// Adds components the rigid truck's layout has and the semi lacks (none expected in 1.7) and
        /// reports each difference once in the log, so a game update that changes the layouts shows up.
        /// </summary>
        private void ReportArchetypeDifference(EntityManager em, Entity truck, Entity rigid)
        {
            if (!em.HasComponent<ObjectData>(rigid))
            {
                return;
            }

            EntityArchetype archetype = em.GetComponentData<ObjectData>(rigid).m_Archetype;
            using (NativeArray<ComponentType> wanted = archetype.GetComponentTypes(Allocator.Temp))
            {
                foreach (ComponentType type in wanted)
                {
                    if (!em.HasComponent(truck, type))
                    {
                        em.AddComponent(truck, type);
                        string name = type.GetManagedType()?.Name ?? type.ToString();
                        if (m_ReportedArchetypes.Add(name))
                        {
                            Mod.log.Warn($"Semi swap: added component {name} that the semi did not have");
                        }
                    }
                }
            }
        }
    }
}
