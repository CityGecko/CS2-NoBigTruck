// No Big Truck evo for Cities: Skylines II
// Copyright (C) 2026 CityGecko
// Licensed under the GNU General Public License v3 or later. See LICENSE.

using NoBigTruck.Systems;
using Unity.Mathematics;

namespace NoBigTruck.Rules
{
    /// <summary>
    /// The rule in a form jobs can read (copied from the settings every update).
    /// A trip is restricted when ONE of its two ends (the building the truck belongs to, or its target)
    /// is a ticked building kind whose lot is within the limits of that kind: frontage (cells along the
    /// road, lot x) and depth (cells away from the road, lot y), 0 = no limit. In CS2 the lot is always
    /// measured relative to its road, e.g. row houses are 1x3. Buildings keep their lot when they level
    /// up, so the rule stays the same for them.
    /// Restricted trips get a vehicle without trailer if the game has one for the good.
    /// </summary>
    public struct RuleData
    {
        public bool Enabled;
        public uint KindMask;

        // Largest allowed lot per kind in cells: x = frontage, y = depth, 0 = no limit.
        public int2 MaxCommercial;
        public int2 MaxOffice;
        public int2 MaxResidential;
        public int2 MaxIndustry;
        public int2 MaxWarehouse;
        public int2 MaxExtractor;
        public int2 MaxService;

        public static uint Bit(PlaceKind kind) => 1u << (int)kind;

        public bool IsRestricted(PlaceKind kind, int2 lot)
        {
            if (!Enabled || (KindMask & Bit(kind)) == 0)
            {
                return false;
            }

            int2 max = MaxLot(kind);
            return (max.x <= 0 || lot.x <= max.x) && (max.y <= 0 || lot.y <= max.y);
        }

        private int2 MaxLot(PlaceKind kind)
        {
            switch (kind)
            {
                case PlaceKind.Commercial: return MaxCommercial;
                case PlaceKind.Office: return MaxOffice;
                case PlaceKind.Residential: return MaxResidential;
                case PlaceKind.Industry: return MaxIndustry;
                case PlaceKind.Warehouse: return MaxWarehouse;
                case PlaceKind.Extractor: return MaxExtractor;
                case PlaceKind.Service: return MaxService;
                default: return default;
            }
        }

        public static RuleData FromSettings(Setting s)
        {
            var rule = new RuleData();
            if (s == null)
            {
                return rule;
            }

            rule.Enabled = s.RulesEnabled;
            if (s.Commercial) rule.KindMask |= Bit(PlaceKind.Commercial);
            if (s.Office) rule.KindMask |= Bit(PlaceKind.Office);
            if (s.Residential) rule.KindMask |= Bit(PlaceKind.Residential);
            if (s.Industry) rule.KindMask |= Bit(PlaceKind.Industry);
            if (s.Warehouse) rule.KindMask |= Bit(PlaceKind.Warehouse);
            if (s.Extractor) rule.KindMask |= Bit(PlaceKind.Extractor);
            if (s.Service) rule.KindMask |= Bit(PlaceKind.Service);
            rule.MaxCommercial = new int2(s.CommercialMaxFront, s.CommercialMaxDepth);
            rule.MaxOffice = new int2(s.OfficeMaxFront, s.OfficeMaxDepth);
            rule.MaxResidential = new int2(s.ResidentialMaxFront, s.ResidentialMaxDepth);
            rule.MaxIndustry = new int2(s.IndustryMaxFront, s.IndustryMaxDepth);
            rule.MaxWarehouse = new int2(s.WarehouseMaxFront, s.WarehouseMaxDepth);
            rule.MaxExtractor = new int2(s.ExtractorMaxFront, s.ExtractorMaxDepth);
            rule.MaxService = new int2(s.ServiceMaxFront, s.ServiceMaxDepth);
            return rule;
        }

        /// <summary>For the log: "Commercial<=3x* Office Residential" (front x depth, * = no limit).</summary>
        public override string ToString()
        {
            var parts = new System.Collections.Generic.List<string>();
            PlaceKind[] kinds =
            {
                PlaceKind.Commercial, PlaceKind.Office, PlaceKind.Residential, PlaceKind.Industry,
                PlaceKind.Warehouse, PlaceKind.Extractor, PlaceKind.Service,
            };
            foreach (PlaceKind kind in kinds)
            {
                if ((KindMask & Bit(kind)) != 0)
                {
                    int2 max = MaxLot(kind);
                    string front = max.x > 0 ? max.x.ToString() : "*";
                    string depth = max.y > 0 ? max.y.ToString() : "*";
                    parts.Add(math.any(max > 0) ? $"{kind}<={front}x{depth}" : kind.ToString());
                }
            }

            return parts.Count > 0 ? string.Join(" ", parts) : "none";
        }
    }
}
