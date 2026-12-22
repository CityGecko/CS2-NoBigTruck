// No Big Truck evo for Cities: Skylines II
// Copyright (C) 2026 CityGecko
// Licensed under the GNU General Public License v3 or later. See LICENSE.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Colossal.Serialization.Entities;
using Game;
using Game.Economy;
using Game.Prefabs;
using Game.Vehicles;
using Unity.Collections;
using Unity.Entities;

namespace NoBigTruck.Systems
{
    /// <summary>
    /// Phase 0 development tool, read only. Writes to ModsData\NoBigTruck:
    /// 1. trucks_*.tsv  - every delivery truck prefab (size class, capacity, goods, tractor/trailer),
    /// 2. combos_*.tsv  - the truck combinations the game chooses from (DeliveryTruckSelectData),
    /// 3. goods_*.txt   - per good: is there a combination without large vehicles and without trailers?
    ///    If not, No Big Truck evo has nothing to switch to for that good.
    /// </summary>
    public partial class TruckDumpSystem : GameSystemBase
    {
        private EntityQuery m_TruckQuery;

        private static readonly FieldInfo s_SelectItems =
            typeof(DeliveryTruckSelectData).GetField("m_Items", BindingFlags.NonPublic | BindingFlags.Instance);

        protected override void OnCreate()
        {
            base.OnCreate();
            m_TruckQuery = GetEntityQuery(ComponentType.ReadOnly<PrefabData>(), ComponentType.ReadOnly<DeliveryTruckData>());
            Mod.log.Info($"{nameof(TruckDumpSystem)} created");
        }

        protected override void OnUpdate()
        {
            Perf.Frame(UnityEngine.Time.unscaledDeltaTime);
        }

        protected override void OnGameLoadingComplete(Purpose purpose, GameMode mode)
        {
            base.OnGameLoadingComplete(purpose, mode);
            if (Mod.Settings != null && Mod.Settings.DumpOnLoad && mode == GameMode.Game)
            {
                WriteDump($"load-{mode}");
            }
        }

        public static string OutputFolder
        {
            get
            {
                string folder = Path.Combine(UnityEngine.Application.persistentDataPath, "ModsData", nameof(NoBigTruck));
                Directory.CreateDirectory(folder);
                return folder;
            }
        }

        public static string FileStamp()
        {
            string version = string.Concat(UnityEngine.Application.version.Split(Path.GetInvalidFileNameChars())).Replace(' ', '_');
            return $"{version}_{DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture)}";
        }

        public void WriteDump(string reason)
        {
            try
            {
                string folder = OutputFolder;
                string stamp = FileStamp();
                EntityManager em = EntityManager;

                // ---- 1. truck prefabs
                var trucks = new StringBuilder();
                trucks.AppendLine("Name\tSizeClass\tCargoCapacity\tCostToDrive\tGoods\tTractorTrailerType\tFixedTrailer\tTrailerType\tTrailerMovement\tFixedTractor\tLocked");
                int truckCount = 0;
                using (NativeArray<Entity> entities = m_TruckQuery.ToEntityArray(Allocator.Temp))
                {
                    var rows = new List<string>();
                    foreach (Entity e in entities)
                    {
                        DeliveryTruckData d = em.GetComponentData<DeliveryTruckData>(e);
                        string tractorType = string.Empty, fixedTrailer = string.Empty, trailerType = string.Empty, trailerMove = string.Empty, fixedTractor = string.Empty;
                        if (em.HasComponent<CarTractorData>(e))
                        {
                            CarTractorData t = em.GetComponentData<CarTractorData>(e);
                            tractorType = t.m_TrailerType.ToString();
                            fixedTrailer = TruckClassifier.PrefabName(em, t.m_FixedTrailer);
                        }

                        if (em.HasComponent<CarTrailerData>(e))
                        {
                            CarTrailerData t = em.GetComponentData<CarTrailerData>(e);
                            trailerType = t.m_TrailerType.ToString();
                            trailerMove = t.m_MovementType.ToString();
                            fixedTractor = TruckClassifier.PrefabName(em, t.m_FixedTractor);
                        }

                        rows.Add(string.Join("\t",
                            TruckClassifier.PrefabName(em, e),
                            TruckClassifier.SizeOf(em, e),
                            d.m_CargoCapacity,
                            d.m_CostToDrive,
                            d.m_TransportedResources,
                            tractorType, fixedTrailer, trailerType, trailerMove, fixedTractor,
                            em.HasComponent<Locked>(e) ? "1" : "0"));
                    }

                    rows.Sort(StringComparer.Ordinal);
                    rows.ForEach(r => trucks.AppendLine(r));
                    truckCount = rows.Count;
                }

                File.WriteAllText(Path.Combine(folder, $"trucks_{stamp}.tsv"), trucks.ToString(), new UTF8Encoding(true));

                // ---- 2. combinations the game chooses from
                DeliveryTruckSelectItem[] items = ReadSelectItems();
                var combos = new StringBuilder();
                combos.AppendLine("Capacity\tCost\tGoods\tBig\tLargeVehicle\tTrailers\tPrefab1\tSize1\tPrefab2\tPrefab3\tPrefab4");
                foreach (DeliveryTruckSelectItem item in items)
                {
                    bool large = IsLarge(em, item);
                    int trailers = TrailerCount(item);
                    combos.AppendLine(string.Join("\t",
                        item.m_Capacity, item.m_Cost, item.m_Resources,
                        large || trailers > 0 ? "1" : "0", large ? "1" : "0", trailers,
                        TruckClassifier.PrefabName(em, item.m_Prefab1), TruckClassifier.SizeOf(em, item.m_Prefab1),
                        TruckClassifier.PrefabName(em, item.m_Prefab2),
                        TruckClassifier.PrefabName(em, item.m_Prefab3),
                        TruckClassifier.PrefabName(em, item.m_Prefab4)));
                }

                File.WriteAllText(Path.Combine(folder, $"combos_{stamp}.tsv"), combos.ToString(), new UTF8Encoding(true));

                // ---- 3. per good: small alternative available?
                var goods = new StringBuilder();
                goods.AppendLine($"{Mod.ModName} - truck choice per good");
                goods.AppendLine($"Game version: {UnityEngine.Application.version}, written {DateTime.Now:yyyy-MM-dd HH:mm:ss} ({reason})");
                goods.AppendLine($"Truck prefabs: {truckCount}, combinations: {items.Length}");
                if (Game.SceneFlow.GameManager.instance.gameMode != GameMode.Game)
                {
                    goods.AppendLine($"WARNING: no city loaded (mode {Game.SceneFlow.GameManager.instance.gameMode}) - the game builds the truck combinations only for a loaded city, the list below is incomplete.");
                    Mod.log.Warn("Truck dump without a loaded city: the combination list is incomplete");
                }
                goods.AppendLine("Size class is no help: in 1.7 every truck incl. the delivery van is Large, only the motorbike is Small.");
                goods.AppendLine("Kinds: rigid = one vehicle without trailer, semi = tractor with trailer(s).");
                goods.AppendLine();
                foreach (Resource r in Enum.GetValues(typeof(Resource)).Cast<Resource>())
                {
                    if (r == Resource.NoResource || r == Resource.All || !IsSingleFlag((ulong)r))
                    {
                        continue;
                    }

                    var matching = items.Where(i => (i.m_Resources & r) == r).OrderBy(i => i.m_Capacity).ToList();
                    if (matching.Count == 0)
                    {
                        continue;
                    }

                    bool hasSemi = matching.Any(i => TrailerCount(i) > 0);
                    bool hasRigid = matching.Any(i => TrailerCount(i) == 0);
                    string note = hasSemi && !hasRigid ? "   <- semi only, nothing to switch to" : string.Empty;
                    goods.AppendLine($"{r,-22} " + string.Join(", ", matching.Select(i =>
                        $"{(TrailerCount(i) > 0 ? "semi" : "rigid")} {TruckClassifier.PrefabName(em, i.m_Prefab1)}{(TrailerCount(i) > 0 ? "+" + TrailerCount(i) : string.Empty)} {i.m_Capacity}")) + note);
                }

                goods.AppendLine();
                goods.AppendLine("Old summary (Large or trailer counted as big):");
                goods.AppendLine($"{"Good",-22} {"small combos",12} {"max small cap.",15} {"big combos",11} {"max big cap.",13}");
                foreach (Resource r in Enum.GetValues(typeof(Resource)).Cast<Resource>())
                {
                    if (r == Resource.NoResource || r == Resource.All || !IsSingleFlag((ulong)r))
                    {
                        continue;
                    }

                    var matching = items.Where(i => (i.m_Resources & r) == r).ToList();
                    if (matching.Count == 0)
                    {
                        continue;
                    }

                    var small = matching.Where(i => !IsLarge(em, i) && TrailerCount(i) == 0).ToList();
                    var big = matching.Except(small).ToList();
                    goods.AppendLine($"{r,-22} {small.Count,12} {(small.Count > 0 ? small.Max(i => i.m_Capacity) : 0),15} {big.Count,11} {(big.Count > 0 ? big.Max(i => i.m_Capacity) : 0),13}{(small.Count == 0 ? "   <- no small truck" : string.Empty)}");
                }

                string goodsPath = Path.Combine(folder, $"goods_{stamp}.txt");
                File.WriteAllText(goodsPath, goods.ToString(), new UTF8Encoding(false));
                Mod.log.Info($"Truck dump ({reason}): {truckCount} truck prefabs, {items.Length} combinations -> {goodsPath}");
            }
            catch (Exception ex)
            {
                Mod.log.Error(ex, "Truck dump failed");
            }
        }

        private DeliveryTruckSelectItem[] ReadSelectItems()
        {
            if (s_SelectItems == null)
            {
                Mod.log.Warn("DeliveryTruckSelectData.m_Items not found - game changed?");
                return Array.Empty<DeliveryTruckSelectItem>();
            }

            DeliveryTruckSelectData data = World.GetOrCreateSystemManaged<VehicleCapacitySystem>().GetDeliveryTruckSelectData();
            var array = (NativeArray<DeliveryTruckSelectItem>)s_SelectItems.GetValue(data);
            return array.IsCreated ? array.ToArray() : Array.Empty<DeliveryTruckSelectItem>();
        }

        private static bool IsLarge(EntityManager em, DeliveryTruckSelectItem item) =>
            TruckClassifier.SizeOf(em, item.m_Prefab1) == SizeClass.Large
            || TruckClassifier.SizeOf(em, item.m_Prefab2) == SizeClass.Large
            || TruckClassifier.SizeOf(em, item.m_Prefab3) == SizeClass.Large
            || TruckClassifier.SizeOf(em, item.m_Prefab4) == SizeClass.Large;

        private static int TrailerCount(DeliveryTruckSelectItem item) =>
            (item.m_Prefab2 != Entity.Null ? 1 : 0) + (item.m_Prefab3 != Entity.Null ? 1 : 0) + (item.m_Prefab4 != Entity.Null ? 1 : 0);

        private static bool IsSingleFlag(ulong v) => v != 0 && (v & (v - 1)) == 0;
    }
}
