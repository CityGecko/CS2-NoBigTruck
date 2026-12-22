// No Big Truck evo for Cities: Skylines II
// Copyright (C) 2026 CityGecko
// Licensed under the GNU General Public License v3 or later. See LICENSE.

using System;
using System.Diagnostics;
using System.IO;
using Colossal.IO.AssetDatabase;
using Game.Modding;
using Game.Settings;
using Unity.Entities;

namespace NoBigTruck
{
    [FileLocation(nameof(NoBigTruck))]
    [SettingsUITabOrder(kSection, kHelpTab, kBuildingsTab, kSupportTab)]
    [SettingsUIGroupOrder(kVersionGroup, kRuleGroup, kHelpGroup, kKindGroup, kResetGroup, kLogGroup, kTestGroup)]
    [SettingsUIShowGroupName(kRuleGroup, kResetGroup, kKindGroup, kLogGroup, kTestGroup)]
    public class Setting : ModSetting
    {
        public const string kSection = "Main";
        public const string kHelpTab = "HelpTab";
        public const string kBuildingsTab = "BuildingsTab";
        public const string kSupportTab = "SupportTab";
        public const string kVersionGroup = "Version";
        public const string kRuleGroup = "Rule";
        public const string kHelpGroup = "Help";
        public const string kResetGroup = "Reset";
        public const string kKindGroup = "Kinds";
        public const string kLogGroup = "Log";
        public const string kTestGroup = "Test";
        private const string kLogButtons = "LogButtons";

        // Slider ranges in cells. Zoned buildings grow up to 6x6; larger lots are signature or special
        // buildings, covered by 0 (no limit) only. Extractors go up to about 10, service buildings vary.
        public const int kMaxZonedLot = 6;
        public const int kMaxExtractorLot = 10;
        public const int kMaxServiceLot = 20;

        public Setting(IMod mod) : base(mod)
        {
            SetDefaults();
        }

        [SettingsUISection(kSection, kVersionGroup)]
        public string ModVersion => Mod.Version;

        // ---------------------------------------------------------------- rule

        /// <summary>Master switch: no semi-trailers to or from the ticked building kinds.</summary>
        [SettingsUISection(kSection, kRuleGroup)]
        public bool RulesEnabled { get; set; }

        // ---------------------------------------------------------------- help

        // One paragraph each. The text is the label, see Localization.

        [SettingsUIMultilineText]
        [SettingsUISection(kHelpTab, kHelpGroup)]
        public string Help1 => string.Empty;

        [SettingsUIMultilineText]
        [SettingsUISection(kHelpTab, kHelpGroup)]
        public string Help2 => string.Empty;

        [SettingsUIMultilineText]
        [SettingsUISection(kHelpTab, kHelpGroup)]
        public string Help3 => string.Empty;

        [SettingsUIMultilineText]
        [SettingsUISection(kHelpTab, kHelpGroup)]
        public string Help4 => string.Empty;

        [SettingsUIMultilineText]
        [SettingsUISection(kHelpTab, kHelpGroup)]
        public string Help5 => string.Empty;

        // ---------------------------------------------------------------- reset

        [SettingsUIButton]
        [SettingsUIConfirmation]
        [SettingsUISection(kSection, kResetGroup)]
        public bool ResetAll
        {
            set
            {
                SetDefaults();
                ApplyAndSave();
                Mod.log.Info("Options reset to defaults");
            }
        }

        // ---------------------------------------------------------------- buildings

        // Each building kind: checkbox + largest allowed lot in cells, frontage (along the road) and
        // depth (away from the road), 0 = no limit. The sliders are hidden while the kind is not ticked.

        [SettingsUISection(kBuildingsTab, kKindGroup)]
        public bool Commercial { get; set; }

        [SettingsUISlider(min = 0, max = kMaxZonedLot, step = 1)]
        [SettingsUISection(kBuildingsTab, kKindGroup)]
        [SettingsUIHideByCondition(typeof(Setting), nameof(CommercialOff))]
        public int CommercialMaxFront { get; set; }

        [SettingsUISlider(min = 0, max = kMaxZonedLot, step = 1)]
        [SettingsUISection(kBuildingsTab, kKindGroup)]
        [SettingsUIHideByCondition(typeof(Setting), nameof(CommercialOff))]
        public int CommercialMaxDepth { get; set; }

        [SettingsUISection(kBuildingsTab, kKindGroup)]
        public bool Office { get; set; }

        [SettingsUISlider(min = 0, max = kMaxZonedLot, step = 1)]
        [SettingsUISection(kBuildingsTab, kKindGroup)]
        [SettingsUIHideByCondition(typeof(Setting), nameof(OfficeOff))]
        public int OfficeMaxFront { get; set; }

        [SettingsUISlider(min = 0, max = kMaxZonedLot, step = 1)]
        [SettingsUISection(kBuildingsTab, kKindGroup)]
        [SettingsUIHideByCondition(typeof(Setting), nameof(OfficeOff))]
        public int OfficeMaxDepth { get; set; }

        [SettingsUISection(kBuildingsTab, kKindGroup)]
        public bool Residential { get; set; }

        [SettingsUISlider(min = 0, max = kMaxZonedLot, step = 1)]
        [SettingsUISection(kBuildingsTab, kKindGroup)]
        [SettingsUIHideByCondition(typeof(Setting), nameof(ResidentialOff))]
        public int ResidentialMaxFront { get; set; }

        [SettingsUISlider(min = 0, max = kMaxZonedLot, step = 1)]
        [SettingsUISection(kBuildingsTab, kKindGroup)]
        [SettingsUIHideByCondition(typeof(Setting), nameof(ResidentialOff))]
        public int ResidentialMaxDepth { get; set; }

        [SettingsUISection(kBuildingsTab, kKindGroup)]
        public bool Industry { get; set; }

        [SettingsUISlider(min = 0, max = kMaxZonedLot, step = 1)]
        [SettingsUISection(kBuildingsTab, kKindGroup)]
        [SettingsUIHideByCondition(typeof(Setting), nameof(IndustryOff))]
        public int IndustryMaxFront { get; set; }

        [SettingsUISlider(min = 0, max = kMaxZonedLot, step = 1)]
        [SettingsUISection(kBuildingsTab, kKindGroup)]
        [SettingsUIHideByCondition(typeof(Setting), nameof(IndustryOff))]
        public int IndustryMaxDepth { get; set; }

        [SettingsUISection(kBuildingsTab, kKindGroup)]
        public bool Warehouse { get; set; }

        [SettingsUISlider(min = 0, max = kMaxZonedLot, step = 1)]
        [SettingsUISection(kBuildingsTab, kKindGroup)]
        [SettingsUIHideByCondition(typeof(Setting), nameof(WarehouseOff))]
        public int WarehouseMaxFront { get; set; }

        [SettingsUISlider(min = 0, max = kMaxZonedLot, step = 1)]
        [SettingsUISection(kBuildingsTab, kKindGroup)]
        [SettingsUIHideByCondition(typeof(Setting), nameof(WarehouseOff))]
        public int WarehouseMaxDepth { get; set; }

        [SettingsUISection(kBuildingsTab, kKindGroup)]
        public bool Extractor { get; set; }

        [SettingsUISlider(min = 0, max = kMaxExtractorLot, step = 1)]
        [SettingsUISection(kBuildingsTab, kKindGroup)]
        [SettingsUIHideByCondition(typeof(Setting), nameof(ExtractorOff))]
        public int ExtractorMaxFront { get; set; }

        [SettingsUISlider(min = 0, max = kMaxExtractorLot, step = 1)]
        [SettingsUISection(kBuildingsTab, kKindGroup)]
        [SettingsUIHideByCondition(typeof(Setting), nameof(ExtractorOff))]
        public int ExtractorMaxDepth { get; set; }

        [SettingsUISection(kBuildingsTab, kKindGroup)]
        public bool Service { get; set; }

        [SettingsUISlider(min = 0, max = kMaxServiceLot, step = 1)]
        [SettingsUISection(kBuildingsTab, kKindGroup)]
        [SettingsUIHideByCondition(typeof(Setting), nameof(ServiceOff))]
        public int ServiceMaxFront { get; set; }

        [SettingsUISlider(min = 0, max = kMaxServiceLot, step = 1)]
        [SettingsUISection(kBuildingsTab, kKindGroup)]
        [SettingsUIHideByCondition(typeof(Setting), nameof(ServiceOff))]
        public int ServiceMaxDepth { get; set; }

        public bool CommercialOff() => !Commercial;
        public bool OfficeOff() => !Office;
        public bool ResidentialOff() => !Residential;
        public bool IndustryOff() => !Industry;
        public bool WarehouseOff() => !Warehouse;
        public bool ExtractorOff() => !Extractor;
        public bool ServiceOff() => !Service;

        /// <summary>Resets the building kinds and sizes only; main switch and test tools stay as they are.</summary>
        [SettingsUIButton]
        [SettingsUIConfirmation]
        [SettingsUISection(kBuildingsTab, kResetGroup)]
        public bool ResetBuildings
        {
            set
            {
                SetBuildingDefaults();
                ApplyAndSave();
                Mod.log.Info("Building options reset to defaults");
            }
        }

        // ---------------------------------------------------------------- support

        [SettingsUIButton]
        [SettingsUIButtonGroup(kLogButtons)]
        [SettingsUISection(kSupportTab, kLogGroup)]
        public bool OpenModLog
        {
            set { Open(Path.Combine(UnityEngine.Application.persistentDataPath, "Logs", nameof(NoBigTruck) + ".log")); }
        }

        [SettingsUIButton]
        [SettingsUIButtonGroup(kLogButtons)]
        [SettingsUISection(kSupportTab, kLogGroup)]
        public bool OpenGameLog
        {
            set { Open(UnityEngine.Application.consoleLogPath); }
        }

        private static void Open(string path)
        {
            try
            {
                Process.Start(new ProcessStartInfo { FileName = Path.GetFullPath(path), UseShellExecute = true });
            }
            catch (Exception ex)
            {
                Mod.log.Warn(ex, $"Cannot open {path}");
            }
        }

        /// <summary>Writes what the rule did so far to NoBigTruck.log.</summary>
        [SettingsUIButton]
        [SettingsUISection(kSupportTab, kLogGroup)]
        public bool LogRuleStatus
        {
            set
            {
                World.DefaultGameObjectInjectionWorld?
                    .GetExistingSystemManaged<Rules.TripSplitSystem>()?
                    .LogStatus();
            }
        }

        // ---------------------------------------------------------------- test tools

        /// <summary>Write the truck list each time a city or the editor has finished loading.</summary>
        [SettingsUISection(kSupportTab, kTestGroup)]
        public bool DumpOnLoad { get; set; }

        /// <summary>Write the truck list now (needs a loaded city for the truck combinations).</summary>
        [SettingsUIButton]
        [SettingsUISection(kSupportTab, kTestGroup)]
        public bool DumpNow
        {
            set
            {
                World.DefaultGameObjectInjectionWorld?
                    .GetExistingSystemManaged<Systems.TruckDumpSystem>()?
                    .WriteDump("button");
            }
        }

        /// <summary>Count every new delivery truck (source, target, size) while a city is running.</summary>
        [SettingsUISection(kSupportTab, kTestGroup)]
        public bool CensusEnabled { get; set; }

        /// <summary>Write the counted trucks to a file and start counting again.</summary>
        [SettingsUIButton]
        [SettingsUISection(kSupportTab, kTestGroup)]
        public bool WriteCensus
        {
            set
            {
                World.DefaultGameObjectInjectionWorld?
                    .GetExistingSystemManaged<Systems.TruckCensusSystem>()?
                    .WriteCensus("button", reset: true);
            }
        }

        /// <summary>Folder with the files of the test tools.</summary>
        [SettingsUIButton]
        [SettingsUISection(kSupportTab, kTestGroup)]
        public bool OpenFolder
        {
            set { Open(Systems.TruckDumpSystem.OutputFolder); }
        }

        /// <summary>Measure what the mod costs per frame; reported with the rule status.</summary>
        [SettingsUISection(kSupportTab, kTestGroup)]
        public bool MeasurePerformance { get; set; }

        /// <summary>Saved values beyond the slider range (earlier test versions went up to 20) become 0 = no limit.</summary>
        public void NormalizeSizes()
        {
            CommercialMaxFront = InRange(CommercialMaxFront, kMaxZonedLot);
            CommercialMaxDepth = InRange(CommercialMaxDepth, kMaxZonedLot);
            OfficeMaxFront = InRange(OfficeMaxFront, kMaxZonedLot);
            OfficeMaxDepth = InRange(OfficeMaxDepth, kMaxZonedLot);
            ResidentialMaxFront = InRange(ResidentialMaxFront, kMaxZonedLot);
            ResidentialMaxDepth = InRange(ResidentialMaxDepth, kMaxZonedLot);
            IndustryMaxFront = InRange(IndustryMaxFront, kMaxZonedLot);
            IndustryMaxDepth = InRange(IndustryMaxDepth, kMaxZonedLot);
            WarehouseMaxFront = InRange(WarehouseMaxFront, kMaxZonedLot);
            WarehouseMaxDepth = InRange(WarehouseMaxDepth, kMaxZonedLot);
            ExtractorMaxFront = InRange(ExtractorMaxFront, kMaxExtractorLot);
            ExtractorMaxDepth = InRange(ExtractorMaxDepth, kMaxExtractorLot);
            ServiceMaxFront = InRange(ServiceMaxFront, kMaxServiceLot);
            ServiceMaxDepth = InRange(ServiceMaxDepth, kMaxServiceLot);
        }

        private static int InRange(int value, int max) => value < 0 || value > max ? 0 : value;

        public override void SetDefaults()
        {
            RulesEnabled = true;
            SetBuildingDefaults();

            // Test tools: only on when somebody looks for a problem.
            DumpOnLoad = false;
            CensusEnabled = false;
            MeasurePerformance = false;
        }

        private void SetBuildingDefaults()
        {
            // Defaults like No Big Truck for Cities: Skylines: shops get no big trucks. Offices and homes
            // (construction material) are the other places where semi-trailers look out of place in CS2.
            Commercial = true;
            Office = true;
            Residential = true;
            Industry = false;
            Warehouse = false;
            Extractor = false;
            Service = false;
            CommercialMaxFront = 2;
            CommercialMaxDepth = 0;
            OfficeMaxFront = 2;
            OfficeMaxDepth = 0;
            ResidentialMaxFront = 2;
            ResidentialMaxDepth = 0;
            IndustryMaxFront = 0;
            IndustryMaxDepth = 0;
            WarehouseMaxFront = 0;
            WarehouseMaxDepth = 0;
            ExtractorMaxFront = 0;
            ExtractorMaxDepth = 0;
            ServiceMaxFront = 0;
            ServiceMaxDepth = 0;
        }
    }
}
