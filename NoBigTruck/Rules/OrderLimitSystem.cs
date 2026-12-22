// No Big Truck evo for Cities: Skylines II
// Copyright (C) 2026 CityGecko
// Licensed under the GNU General Public License v3 or later. See LICENSE.

using Game;
using Game.Citizens;
using Game.Common;
using Game.Companies;
using Game.Pathfind;
using Game.Tools;
using NoBigTruck.Systems;
using Unity.Burst;
using Unity.Burst.Intrinsics;
using Unity.Collections;
using Unity.Entities;
using Unity.Jobs;
using Unity.Mathematics;

namespace NoBigTruck.Rules
{
    /// <summary>
    /// Limits purchase orders (shops, offices, factories, service buildings) and export orders of companies
    /// to the load of the largest truck without trailer for the good, if the rule covers one end of the trip.
    /// This happens BEFORE the game books the sale: only the smaller amount is ordered, paid and taken from
    /// the seller, the game picks the small truck by itself, and the buyer orders again when it needs more.
    /// (Splitting the finished trip instead left parts waiting for a free truck; the game does not count
    /// waiting trips for goods from warehouses, so companies could order the same goods again.)
    ///
    /// Runs before ResourceExporterSystem, which is also before ResourceBuyerSystem. Orders appear at the end
    /// of a frame and path results outside the simulation, so one run per simulation step sees both in time.
    /// </summary>
    public partial class OrderLimitSystem : GameSystemBase
    {
        private EntityQuery m_BuyerQuery;
        private EntityQuery m_ExporterQuery;
        private TripSplitSystem m_Trucks;
        private PlaceLookup m_Places;
        private NativeArray<int> m_Counter;
        private JobHandle m_LastJob;

        /// <summary>Orders limited so far.</summary>
        public int ReadCounter()
        {
            m_LastJob.Complete();
            return m_Counter[0];
        }

        protected override void OnCreate()
        {
            base.OnCreate();
            m_Trucks = World.GetOrCreateSystemManaged<TripSplitSystem>();
            m_BuyerQuery = GetEntityQuery(new EntityQueryDesc
            {
                All = new[] { ComponentType.ReadWrite<ResourceBuyer>() },
                None = new[] { ComponentType.ReadOnly<Citizen>(), ComponentType.ReadOnly<Deleted>(), ComponentType.ReadOnly<Temp>() },
            });
            m_ExporterQuery = GetEntityQuery(new EntityQueryDesc
            {
                All = new[] { ComponentType.ReadWrite<ResourceExporter>() },
                None = new[] { ComponentType.ReadOnly<Deleted>(), ComponentType.ReadOnly<Temp>() },
            });
            m_Places.Init(this);
            m_Counter = new NativeArray<int>(1, Allocator.Persistent);
            RequireAnyForUpdate(m_BuyerQuery, m_ExporterQuery);
            Mod.log.Info($"{nameof(OrderLimitSystem)} created");
        }

        protected override void OnDestroy()
        {
            m_LastJob.Complete();
            m_Counter.Dispose();
            base.OnDestroy();
        }

        protected override void OnUpdate()
        {
            RuleData rule = RuleData.FromSettings(Mod.Settings);
            if (!rule.Enabled || rule.KindMask == 0 || !m_Trucks.TryGetRigidCapacity(out NativeArray<int> capacity))
            {
                return;
            }

            bool sample = Perf.Orders.NextSample();
            if (sample)
            {
                CompleteDependency();
            }

            long start = sample ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
            m_Places.Update(this);
            var limit = new Limiter
            {
                Places = m_Places,
                Paths = GetComponentLookup<PathInformation>(true),
                Rule = rule,
                RigidCapacity = capacity,
                Counter = m_Counter,
            };

            JobHandle buyers = JobChunkExtensions.Schedule(new BuyerJob
            {
                EntityType = GetEntityTypeHandle(),
                BuyerType = GetComponentTypeHandle<ResourceBuyer>(false),
                Limit = limit,
            }, m_BuyerQuery, Dependency);

            // One after the other: both jobs write the counter.
            m_LastJob = JobChunkExtensions.Schedule(new ExporterJob
            {
                EntityType = GetEntityTypeHandle(),
                ExporterType = GetComponentTypeHandle<ResourceExporter>(false),
                Limit = limit,
            }, m_ExporterQuery, buyers);
            Dependency = m_LastJob;
            m_Trucks.AddCapacityReader(m_LastJob);
            if (sample)
            {
                m_LastJob.Complete();
                Perf.Orders.End(start);
            }
        }

        private struct Limiter
        {
            public PlaceLookup Places;
            [ReadOnly] public ComponentLookup<PathInformation> Paths;
            public RuleData Rule;
            [ReadOnly] public NativeArray<int> RigidCapacity;
            public NativeArray<int> Counter;

            /// <summary>The amount to order: unchanged, or the load of the truck without trailer.</summary>
            public int Apply(Entity company, Game.Economy.Resource resource, int amount)
            {
                int index = TripSplitSystem.ResourceIndex(resource);
                if (index < 0)
                {
                    return amount;
                }

                int cap = RigidCapacity[index];
                if (cap <= 0 || amount <= cap)
                {
                    return amount;
                }

                PlaceKind homeKind = Places.Classify(company, out int2 homeLot);
                if (!Rule.IsRestricted(homeKind, homeLot))
                {
                    // The other end is known once the path to it has been found.
                    if (!Paths.HasComponent(company))
                    {
                        return amount;
                    }

                    PathInformation path = Paths[company];
                    if ((path.m_State & PathFlags.Pending) != 0)
                    {
                        return amount;
                    }

                    PlaceKind otherKind = Places.Classify(path.m_Destination, out int2 otherLot);
                    if (!Rule.IsRestricted(otherKind, otherLot))
                    {
                        return amount;
                    }
                }

                Counter[0] = Counter[0] + 1;
                return cap;
            }
        }

        [BurstCompile]
        private struct BuyerJob : IJobChunk
        {
            [ReadOnly] public EntityTypeHandle EntityType;
            public ComponentTypeHandle<ResourceBuyer> BuyerType;
            public Limiter Limit;

            public void Execute(in ArchetypeChunk chunk, int unfilteredChunkIndex, bool useEnabledMask, in v128 chunkEnabledMask)
            {
                NativeArray<Entity> entities = chunk.GetNativeArray(EntityType);
                NativeArray<ResourceBuyer> buyers = chunk.GetNativeArray(ref BuyerType);
                for (int i = 0; i < chunk.Count; i++)
                {
                    ResourceBuyer buyer = buyers[i];
                    int amount = Limit.Apply(entities[i], buyer.m_ResourceNeeded, buyer.m_AmountNeeded);
                    if (amount != buyer.m_AmountNeeded)
                    {
                        buyer.m_AmountNeeded = amount;
                        buyers[i] = buyer;
                    }
                }
            }
        }

        [BurstCompile]
        private struct ExporterJob : IJobChunk
        {
            [ReadOnly] public EntityTypeHandle EntityType;
            public ComponentTypeHandle<ResourceExporter> ExporterType;
            public Limiter Limit;

            public void Execute(in ArchetypeChunk chunk, int unfilteredChunkIndex, bool useEnabledMask, in v128 chunkEnabledMask)
            {
                NativeArray<Entity> entities = chunk.GetNativeArray(EntityType);
                NativeArray<ResourceExporter> exporters = chunk.GetNativeArray(ref ExporterType);
                for (int i = 0; i < chunk.Count; i++)
                {
                    ResourceExporter exporter = exporters[i];
                    int amount = Limit.Apply(entities[i], exporter.m_Resource, exporter.m_Amount);
                    if (amount != exporter.m_Amount)
                    {
                        exporter.m_Amount = amount;
                        exporters[i] = exporter;
                    }
                }
            }
        }
    }
}
