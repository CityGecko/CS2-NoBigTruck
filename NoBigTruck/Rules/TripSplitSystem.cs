// No Big Truck evo for Cities: Skylines II
// Copyright (C) 2026 CityGecko
// Licensed under the GNU General Public License v3 or later. See LICENSE.

using System;
using System.Reflection;

using Game;
using Game.Buildings;
using Game.Citizens;
using Game.Common;
using Game.Companies;
using Game.Economy;
using Game.Prefabs;
using Game.Simulation;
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
    /// Transfers between warehouses: splits a big transfer trip into parts no bigger than the largest truck
    /// without trailer for the good, right before the game's TripNeededSystem picks the truck by good and
    /// amount. The goods have already left the sender's stock at this point, so the total has to stay the same.
    /// Purchases and exports are limited earlier by <see cref="OrderLimitSystem"/>.
    ///
    /// Runs every 16th simulation step, in the same step as TripNeededSystem (see GetUpdateInterval), and only
    /// looks at the entities that can send transfers: warehouses, cargo stations and outside connections.
    /// Also keeps the list of the largest truck without trailer per good for the other rule systems.
    /// </summary>
    public partial class TripSplitSystem : GameSystemBase
    {
        public const int ResourceSlots = 64;
        private const int MaxParts = 10;
        private const int UpdateInterval = 16;

        // The game's minimum order of a company. Smaller vehicles (delivery motorbike, 100) are no
        // replacement for a semi-trailer: the buyer would run dry.
        private const int MinCapacity = 2000;

        private static readonly FieldInfo s_SelectItems =
            typeof(DeliveryTruckSelectData).GetField("m_Items", BindingFlags.NonPublic | BindingFlags.Instance);

        private EntityQuery m_TripQuery;
        private PlaceLookup m_Places;
        private NativeArray<int> m_RigidCapacity;
        private NativeArray<Entity> m_RigidPrefab;
        private NativeArray<int> m_Counters;
        private JobHandle m_LastJob;
        private bool m_ChoiceValid;
        private ulong m_AllGoods;
        private int m_RunsToRefresh;

        /// <summary>Trips split so far (index 0) and extra trips created by splitting (index 1).</summary>
        public int2 ReadCounters()
        {
            m_LastJob.Complete();
            return new int2(m_Counters[0], m_Counters[1]);
        }

        /// <summary>Largest vehicle without trailer for a good (prefab, capacity), or Entity.Null.</summary>
        public Entity RigidAlternative(Resource resource, out int capacity)
        {
            capacity = 0;
            int index = ResourceIndex(resource);
            if (index < 0 || !m_ChoiceValid)
            {
                return Entity.Null;
            }

            m_LastJob.Complete();
            capacity = m_RigidCapacity[index];
            return m_RigidPrefab[index];
        }

        /// <summary>True if the game transports this good by truck at all.</summary>
        public bool HasTruck(Resource resource)
        {
            int index = ResourceIndex(resource);
            return index >= 0 && m_ChoiceValid && (m_AllGoods & (1UL << index)) != 0;
        }

        /// <summary>Capacity per good for jobs; report the job with <see cref="AddCapacityReader"/>.</summary>
        public bool TryGetRigidCapacity(out NativeArray<int> capacity)
        {
            // This system runs only every 16th step: do not let the first orders after the start slip through.
            if (!m_ChoiceValid && s_SelectItems != null)
            {
                RefreshChoice();
            }

            capacity = m_RigidCapacity;
            return m_ChoiceValid;
        }

        public void AddCapacityReader(JobHandle job) => m_LastJob = JobHandle.CombineDependencies(m_LastJob, job);

        public static int ResourceIndex(Resource resource)
        {
            ulong v = (ulong)resource;
            if (v == 0 || (v & (v - 1)) != 0)
            {
                return -1;
            }

            int index = math.tzcnt(v);
            return index < ResourceSlots ? index : -1;
        }

        /// <summary>
        /// Same interval as TripNeededSystem. With UpdateBefore and no offset of its own, the game gives this
        /// system the offset of TripNeededSystem, so it still runs directly before it, each time.
        /// </summary>
        public override int GetUpdateInterval(SystemUpdatePhase phase) => UpdateInterval;

        protected override void OnCreate()
        {
            base.OnCreate();
            m_TripQuery = GetEntityQuery(new EntityQueryDesc
            {
                // Transfer trips come from the game's CarStorageTransferRequestSystem only, which needs the request buffer.
                All = new[] { ComponentType.ReadWrite<TripNeeded>(), ComponentType.ReadOnly<StorageTransferRequest>() },
                None = new[] { ComponentType.ReadOnly<Deleted>(), ComponentType.ReadOnly<Temp>() },
            });
            m_Places.Init(this);
            m_RigidCapacity = new NativeArray<int>(ResourceSlots, Allocator.Persistent);
            m_RigidPrefab = new NativeArray<Entity>(ResourceSlots, Allocator.Persistent);
            m_Counters = new NativeArray<int>(2, Allocator.Persistent);
            Mod.log.Info($"{nameof(TripSplitSystem)} created");
        }

        protected override void OnDestroy()
        {
            m_LastJob.Complete();
            m_RigidCapacity.Dispose();
            m_RigidPrefab.Dispose();
            m_Counters.Dispose();
            base.OnDestroy();
        }

        protected override void OnGameLoadingComplete(Colossal.Serialization.Entities.Purpose purpose, GameMode mode)
        {
            base.OnGameLoadingComplete(purpose, mode);
            m_RunsToRefresh = 0;
            m_ChoiceLogged = false;
            World.GetOrCreateSystemManaged<StockSystem>().NewCity();
        }

        protected override void OnUpdate()
        {
            if (--m_RunsToRefresh <= 0)
            {
                RefreshChoice();
                m_RunsToRefresh = 1024 / UpdateInterval;
            }

            if (DateTime.Now >= m_NextStatus)
            {
                m_NextStatus = DateTime.Now.AddMinutes(5);
                LogStatus();
            }

            RuleData rule = RuleData.FromSettings(Mod.Settings);
            // Transfers run between warehouses, cargo stations and outside connections; only the first can be ticked.
            if (!rule.Enabled || (rule.KindMask & RuleData.Bit(PlaceKind.Warehouse)) == 0 || !m_ChoiceValid)
            {
                return;
            }

            bool sample = Perf.Transfers.NextSample();
            if (sample)
            {
                CompleteDependency();
            }

            long start = sample ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
            m_Places.Update(this);
            var job = new SplitJob
            {
                EntityType = GetEntityTypeHandle(),
                TripType = GetBufferTypeHandle<TripNeeded>(false),
                ServiceRequests = GetComponentLookup<ServiceRequest>(true),
                Places = m_Places,
                Rule = rule,
                RigidCapacity = m_RigidCapacity,
                Counters = m_Counters,
            };

            // Single-threaded: the work per frame is small and the counters need no atomics.
            Dependency = JobChunkExtensions.Schedule(job, m_TripQuery, Dependency);
            AddCapacityReader(Dependency);
            if (sample)
            {
                m_LastJob.Complete();
                Perf.Transfers.End(start);
            }
        }

        private DateTime m_NextStatus = DateTime.Now.AddMinutes(5);

        /// <summary>One log line with what the rule did so far (also written with the truck count).</summary>
        public void LogStatus()
        {
            int2 split = ReadCounters();
            SemiSwapSystem swap = World.GetExistingSystemManaged<SemiSwapSystem>();
            RuleData rule = RuleData.FromSettings(Mod.Settings);
            Mod.log.Info($"Rule {(rule.Enabled ? "on" : "off")} ({rule}): " +
                $"{World.GetExistingSystemManaged<OrderLimitSystem>()?.ReadCounter() ?? 0} orders limited to a truck without trailer, " +
                $"{split.x} warehouse transfers split into {split.x + split.y} smaller trips, " +
                $"{swap?.Swapped ?? 0} semi-trailer deliveries switched to a truck without trailer ({swap?.Refunded ?? 0} goods back to stock)");
            if (Mod.Settings != null && Mod.Settings.CensusEnabled && m_ChoiceValid
                && Game.SceneFlow.GameManager.instance.gameMode == GameMode.Game)
            {
                World.GetOrCreateSystemManaged<StockSystem>().WriteStock();
            }

            string perf = Perf.Report();
            if (perf != null)
            {
                Mod.log.Info(perf);
            }
        }

        /// <summary>Reads the truck combinations of the game: largest vehicle without trailer per good.</summary>
        private void RefreshChoice()
        {
            m_LastJob.Complete();
            for (int i = 0; i < ResourceSlots; i++)
            {
                m_RigidCapacity[i] = 0;
                m_RigidPrefab[i] = Entity.Null;
            }

            m_ChoiceValid = false;
            if (s_SelectItems == null)
            {
                Mod.log.Warn("DeliveryTruckSelectData.m_Items not found - rules inactive (game changed?)");
                return;
            }

            DeliveryTruckSelectData data = World.GetOrCreateSystemManaged<VehicleCapacitySystem>().GetDeliveryTruckSelectData();
            var items = (NativeArray<DeliveryTruckSelectItem>)s_SelectItems.GetValue(data);
            if (!items.IsCreated || items.Length == 0)
            {
                return;
            }

            m_AllGoods = 0;
            foreach (DeliveryTruckSelectItem item in items)
            {
                m_AllGoods |= (ulong)item.m_Resources;
                if (item.m_Prefab2 != Entity.Null || item.m_Capacity < MinCapacity)
                {
                    continue; // has trailers, or too small to replace a semi-trailer
                }

                for (int i = 0; i < ResourceSlots; i++)
                {
                    var resource = (Resource)(1UL << i);
                    if ((item.m_Resources & resource) != 0 && item.m_Capacity > m_RigidCapacity[i])
                    {
                        m_RigidCapacity[i] = item.m_Capacity;
                        m_RigidPrefab[i] = item.m_Prefab1;
                    }
                }
            }

            m_ChoiceValid = true;
            var sb = new System.Text.StringBuilder("Vehicles without trailer per good (max capacity):");
            for (int i = 0; i < ResourceSlots; i++)
            {
                if (m_RigidCapacity[i] > 0)
                {
                    sb.Append(' ').Append((Resource)(1UL << i)).Append('=').Append(m_RigidCapacity[i]);
                }
            }

            if (!m_ChoiceLogged)
            {
                Mod.log.Info(sb.ToString() + ". Goods not listed only have semi-trailers - nothing to switch to.");
                m_ChoiceLogged = true;
            }
        }

        private bool m_ChoiceLogged;

        [BurstCompile]
        private struct SplitJob : IJobChunk
        {
            [ReadOnly] public EntityTypeHandle EntityType;
            public BufferTypeHandle<TripNeeded> TripType;
            [ReadOnly] public ComponentLookup<ServiceRequest> ServiceRequests;
            public PlaceLookup Places;
            public RuleData Rule;
            [ReadOnly] public NativeArray<int> RigidCapacity;
            public NativeArray<int> Counters;

            public void Execute(in ArchetypeChunk chunk, int unfilteredChunkIndex, bool useEnabledMask, in v128 chunkEnabledMask)
            {
                NativeArray<Entity> entities = chunk.GetNativeArray(EntityType);
                BufferAccessor<TripNeeded> trips = chunk.GetBufferAccessor(ref TripType);
                for (int e = 0; e < chunk.Count; e++)
                {
                    DynamicBuffer<TripNeeded> buffer = trips[e];
                    if (buffer.Length == 0)
                    {
                        continue;
                    }

                    bool homeKnown = false;
                    bool homeRestricted = false;
                    for (int i = 0; i < buffer.Length; i++)
                    {
                        TripNeeded trip = buffer[i];
                        if (trip.m_Purpose != Purpose.StorageTransfer)
                        {
                            continue;
                        }

                        int amount = math.abs(trip.m_Data);
                        int index = ResourceIndex(trip.m_Resource);
                        if (index < 0)
                        {
                            continue;
                        }

                        int cap = RigidCapacity[index];
                        if (cap <= 0 || amount <= cap || ServiceRequests.HasComponent(trip.m_TargetAgent))
                        {
                            continue;
                        }

                        if (!homeKnown)
                        {
                            PlaceKind homeKind = Places.Classify(entities[e], out int2 homeLot);
                            homeRestricted = Rule.IsRestricted(homeKind, homeLot);
                            homeKnown = true;
                        }

                        if (!homeRestricted)
                        {
                            PlaceKind otherKind = Places.Classify(trip.m_TargetAgent, out int2 otherLot);
                            if (!Rule.IsRestricted(otherKind, otherLot))
                            {
                                continue;
                            }
                        }

                        int parts = (amount + cap - 1) / cap;
                        if (parts > MaxParts)
                        {
                            continue; // unusually big order: leave it to the game
                        }

                        int sign = trip.m_Data < 0 ? -1 : 1;
                        int rest = amount;
                        TripNeeded part = trip;
                        part.m_Data = sign * math.min(cap, rest);
                        buffer[i] = part;
                        rest = FillWaitingTrips(buffer, i, part, sign, cap, rest - cap);
                        parts = 1 + (rest + cap - 1) / cap;
                        for (int p = 1; p < parts; p++)
                        {
                            part.m_Data = sign * math.min(cap, rest);
                            rest -= cap;
                            buffer.Insert(i + p, part);
                        }

                        i += parts - 1;
                        Counters[0] = Counters[0] + 1;
                        Counters[1] = Counters[1] + parts - 1;
                    }
                }
            }

            /// <summary>
            /// Puts the rest of a split trip on waiting trips with the same good and target that still have room.
            /// Cargo stations have few trucks: four loads of 25000 become five trips of 20000, not eight.
            /// </summary>
            private static int FillWaitingTrips(DynamicBuffer<TripNeeded> buffer, int self, in TripNeeded trip, int sign, int cap, int rest)
            {
                for (int i = 0; i < buffer.Length && rest > 0; i++)
                {
                    TripNeeded other = buffer[i];
                    int room = cap - math.abs(other.m_Data);
                    if (i == self || room <= 0 || other.m_Purpose != Purpose.StorageTransfer || other.m_Resource != trip.m_Resource
                        || other.m_TargetAgent != trip.m_TargetAgent || other.m_Data * sign <= 0)
                    {
                        continue;
                    }

                    int add = math.min(room, rest);
                    other.m_Data += sign * add;
                    buffer[i] = other;
                    rest -= add;
                }

                return rest;
            }
        }
    }
}
