// No Big Truck evo for Cities: Skylines II
// Copyright (C) 2026 CityGecko
// Licensed under the GNU General Public License v3 or later. See LICENSE.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Colossal;
using Colossal.Localization;
using Game.SceneFlow;

namespace NoBigTruck
{
    /// <summary>
    /// Texts come from Translations\*.csv next to the mod DLL, same format as No Big Truck Revisited
    /// (Cities: Skylines) so both mods share one Crowdin project: "KEY","text"[,"context"] per line,
    /// en-EN.csv is the English source, the other files are named by Crowdin locale (de-DE.csv, zh-CN.csv).
    /// Each file is registered for the matching game language; missing texts fall back to English (en-US).
    /// </summary>
    public static class Localization
    {
        private const string SourceFile = "en-EN.csv";
        private const string GameFallback = "en-US";

        private static readonly List<(string locale, IDictionarySource source)> s_Registered = new List<(string, IDictionarySource)>();
        private static Dictionary<string, string> s_KeyToLocaleId;
        private static string s_Folder;

        /// <summary>CSV key -> locale ID of the options page entry.</summary>
        private static Dictionary<string, string> BuildKeyMap(Setting s) => new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["TAB_GENERAL"] = s.GetOptionTabLocaleID(Setting.kSection),
            ["GROUP_RULES"] = s.GetOptionGroupLocaleID(Setting.kRuleGroup),
            ["GROUP_KINDS"] = s.GetOptionGroupLocaleID(Setting.kKindGroup),
            ["TAB_BUILDINGS"] = s.GetOptionTabLocaleID(Setting.kBuildingsTab),
            ["TAB_SUPPORT"] = s.GetOptionTabLocaleID(Setting.kSupportTab),
            ["TAB_HELP"] = s.GetOptionTabLocaleID(Setting.kHelpTab),
            ["GROUP_RESET"] = s.GetOptionGroupLocaleID(Setting.kResetGroup),
            ["GROUP_LOG"] = s.GetOptionGroupLocaleID(Setting.kLogGroup),
            ["GROUP_TEST"] = s.GetOptionGroupLocaleID(Setting.kTestGroup),
            ["MOD_VERSION"] = s.GetOptionLabelLocaleID(nameof(Setting.ModVersion)),
            ["MOD_VERSION_DESC"] = s.GetOptionDescLocaleID(nameof(Setting.ModVersion)),
            ["HELP_1"] = s.GetOptionLabelLocaleID(nameof(Setting.Help1)),
            ["HELP_2"] = s.GetOptionLabelLocaleID(nameof(Setting.Help2)),
            ["HELP_3"] = s.GetOptionLabelLocaleID(nameof(Setting.Help3)),
            ["HELP_4"] = s.GetOptionLabelLocaleID(nameof(Setting.Help4)),
            ["HELP_5"] = s.GetOptionLabelLocaleID(nameof(Setting.Help5)),
            ["RESET_ALL"] = s.GetOptionLabelLocaleID(nameof(Setting.ResetAll)),
            ["RESET_ALL_DESC"] = s.GetOptionDescLocaleID(nameof(Setting.ResetAll)),
            ["RESET_ALL_WARNING"] = s.GetOptionWarningLocaleID(nameof(Setting.ResetAll)),
            ["RESET_BUILDINGS"] = s.GetOptionLabelLocaleID(nameof(Setting.ResetBuildings)),
            ["RESET_BUILDINGS_DESC"] = s.GetOptionDescLocaleID(nameof(Setting.ResetBuildings)),
            ["RESET_BUILDINGS_WARNING"] = s.GetOptionWarningLocaleID(nameof(Setting.ResetBuildings)),
            ["OPEN_LOG"] = s.GetOptionLabelLocaleID(nameof(Setting.OpenModLog)),
            ["OPEN_LOG_DESC"] = s.GetOptionDescLocaleID(nameof(Setting.OpenModLog)),
            ["OPEN_GAME_LOG"] = s.GetOptionLabelLocaleID(nameof(Setting.OpenGameLog)),
            ["OPEN_GAME_LOG_DESC"] = s.GetOptionDescLocaleID(nameof(Setting.OpenGameLog)),
            ["OPEN_FOLDER"] = s.GetOptionLabelLocaleID(nameof(Setting.OpenFolder)),
            ["OPEN_FOLDER_DESC"] = s.GetOptionDescLocaleID(nameof(Setting.OpenFolder)),
            ["RULES_ENABLED"] = s.GetOptionLabelLocaleID(nameof(Setting.RulesEnabled)),
            ["RULES_ENABLED_DESC"] = s.GetOptionDescLocaleID(nameof(Setting.RulesEnabled)),
            ["LOG_STATUS"] = s.GetOptionLabelLocaleID(nameof(Setting.LogRuleStatus)),
            ["LOG_STATUS_DESC"] = s.GetOptionDescLocaleID(nameof(Setting.LogRuleStatus)),
            ["KIND_COMMERCIAL"] = s.GetOptionLabelLocaleID(nameof(Setting.Commercial)),
            ["KIND_COMMERCIAL_DESC"] = s.GetOptionDescLocaleID(nameof(Setting.Commercial)),
            ["KIND_OFFICE"] = s.GetOptionLabelLocaleID(nameof(Setting.Office)),
            ["KIND_OFFICE_DESC"] = s.GetOptionDescLocaleID(nameof(Setting.Office)),
            ["KIND_RESIDENTIAL"] = s.GetOptionLabelLocaleID(nameof(Setting.Residential)),
            ["KIND_RESIDENTIAL_DESC"] = s.GetOptionDescLocaleID(nameof(Setting.Residential)),
            ["KIND_INDUSTRY"] = s.GetOptionLabelLocaleID(nameof(Setting.Industry)),
            ["KIND_INDUSTRY_DESC"] = s.GetOptionDescLocaleID(nameof(Setting.Industry)),
            ["KIND_WAREHOUSE"] = s.GetOptionLabelLocaleID(nameof(Setting.Warehouse)),
            ["KIND_WAREHOUSE_DESC"] = s.GetOptionDescLocaleID(nameof(Setting.Warehouse)),
            ["KIND_EXTRACTOR"] = s.GetOptionLabelLocaleID(nameof(Setting.Extractor)),
            ["KIND_EXTRACTOR_DESC"] = s.GetOptionDescLocaleID(nameof(Setting.Extractor)),
            ["KIND_SERVICE"] = s.GetOptionLabelLocaleID(nameof(Setting.Service)),
            ["KIND_SERVICE_DESC"] = s.GetOptionDescLocaleID(nameof(Setting.Service)),
            ["MAX_FRONT#Commercial"] = s.GetOptionLabelLocaleID(nameof(Setting.CommercialMaxFront)),
            ["MAX_FRONT_DESC#Commercial"] = s.GetOptionDescLocaleID(nameof(Setting.CommercialMaxFront)),
            ["MAX_DEPTH#Commercial"] = s.GetOptionLabelLocaleID(nameof(Setting.CommercialMaxDepth)),
            ["MAX_DEPTH_DESC#Commercial"] = s.GetOptionDescLocaleID(nameof(Setting.CommercialMaxDepth)),
            ["MAX_FRONT#Office"] = s.GetOptionLabelLocaleID(nameof(Setting.OfficeMaxFront)),
            ["MAX_FRONT_DESC#Office"] = s.GetOptionDescLocaleID(nameof(Setting.OfficeMaxFront)),
            ["MAX_DEPTH#Office"] = s.GetOptionLabelLocaleID(nameof(Setting.OfficeMaxDepth)),
            ["MAX_DEPTH_DESC#Office"] = s.GetOptionDescLocaleID(nameof(Setting.OfficeMaxDepth)),
            ["MAX_FRONT#Residential"] = s.GetOptionLabelLocaleID(nameof(Setting.ResidentialMaxFront)),
            ["MAX_FRONT_DESC#Residential"] = s.GetOptionDescLocaleID(nameof(Setting.ResidentialMaxFront)),
            ["MAX_DEPTH#Residential"] = s.GetOptionLabelLocaleID(nameof(Setting.ResidentialMaxDepth)),
            ["MAX_DEPTH_DESC#Residential"] = s.GetOptionDescLocaleID(nameof(Setting.ResidentialMaxDepth)),
            ["MAX_FRONT#Industry"] = s.GetOptionLabelLocaleID(nameof(Setting.IndustryMaxFront)),
            ["MAX_FRONT_DESC#Industry"] = s.GetOptionDescLocaleID(nameof(Setting.IndustryMaxFront)),
            ["MAX_DEPTH#Industry"] = s.GetOptionLabelLocaleID(nameof(Setting.IndustryMaxDepth)),
            ["MAX_DEPTH_DESC#Industry"] = s.GetOptionDescLocaleID(nameof(Setting.IndustryMaxDepth)),
            ["MAX_FRONT#Warehouse"] = s.GetOptionLabelLocaleID(nameof(Setting.WarehouseMaxFront)),
            ["MAX_FRONT_DESC#Warehouse"] = s.GetOptionDescLocaleID(nameof(Setting.WarehouseMaxFront)),
            ["MAX_DEPTH#Warehouse"] = s.GetOptionLabelLocaleID(nameof(Setting.WarehouseMaxDepth)),
            ["MAX_DEPTH_DESC#Warehouse"] = s.GetOptionDescLocaleID(nameof(Setting.WarehouseMaxDepth)),
            ["MAX_FRONT#Extractor"] = s.GetOptionLabelLocaleID(nameof(Setting.ExtractorMaxFront)),
            ["MAX_FRONT_DESC#Extractor"] = s.GetOptionDescLocaleID(nameof(Setting.ExtractorMaxFront)),
            ["MAX_DEPTH#Extractor"] = s.GetOptionLabelLocaleID(nameof(Setting.ExtractorMaxDepth)),
            ["MAX_DEPTH_DESC#Extractor"] = s.GetOptionDescLocaleID(nameof(Setting.ExtractorMaxDepth)),
            ["MAX_FRONT#Service"] = s.GetOptionLabelLocaleID(nameof(Setting.ServiceMaxFront)),
            ["MAX_FRONT_DESC#Service"] = s.GetOptionDescLocaleID(nameof(Setting.ServiceMaxFront)),
            ["MAX_DEPTH#Service"] = s.GetOptionLabelLocaleID(nameof(Setting.ServiceMaxDepth)),
            ["MAX_DEPTH_DESC#Service"] = s.GetOptionDescLocaleID(nameof(Setting.ServiceMaxDepth)),
            ["DUMP_ON_LOAD"] = s.GetOptionLabelLocaleID(nameof(Setting.DumpOnLoad)),
            ["DUMP_ON_LOAD_DESC"] = s.GetOptionDescLocaleID(nameof(Setting.DumpOnLoad)),
            ["DUMP_NOW"] = s.GetOptionLabelLocaleID(nameof(Setting.DumpNow)),
            ["DUMP_NOW_DESC"] = s.GetOptionDescLocaleID(nameof(Setting.DumpNow)),
            ["CENSUS_ENABLED"] = s.GetOptionLabelLocaleID(nameof(Setting.CensusEnabled)),
            ["CENSUS_ENABLED_DESC"] = s.GetOptionDescLocaleID(nameof(Setting.CensusEnabled)),
            ["MEASURE_PERF"] = s.GetOptionLabelLocaleID(nameof(Setting.MeasurePerformance)),
            ["MEASURE_PERF_DESC"] = s.GetOptionDescLocaleID(nameof(Setting.MeasurePerformance)),
            ["WRITE_CENSUS"] = s.GetOptionLabelLocaleID(nameof(Setting.WriteCensus)),
            ["WRITE_CENSUS_DESC"] = s.GetOptionDescLocaleID(nameof(Setting.WriteCensus)),
        };

        public static void Register(string modFolder, Setting setting)
        {
            s_Folder = Path.Combine(modFolder, "Translations");
            s_KeyToLocaleId = BuildKeyMap(setting);
            s_KeyToLocaleId["@MOD_NAME"] = setting.GetSettingsLocaleID();

            LocalizationManager manager = GameManager.instance.localizationManager;
            RegisterAll(manager);
            manager.onSupportedLocalesChanged += OnLocalesChanged;
        }

        public static void Unregister()
        {
            LocalizationManager manager = GameManager.instance?.localizationManager;
            if (manager == null)
            {
                return;
            }

            manager.onSupportedLocalesChanged -= OnLocalesChanged;
            foreach (var (locale, source) in s_Registered)
            {
                manager.RemoveSource(locale, source);
            }

            s_Registered.Clear();
        }

        private static void OnLocalesChanged() => RegisterAll(GameManager.instance.localizationManager);

        private static void RegisterAll(LocalizationManager manager)
        {
            try
            {
                Dictionary<string, string> files = Directory.Exists(s_Folder)
                    ? Directory.GetFiles(s_Folder, "*.csv").ToDictionary(f => Path.GetFileNameWithoutExtension(f), f => f, StringComparer.OrdinalIgnoreCase)
                    : new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

                if (!files.TryGetValue(Path.GetFileNameWithoutExtension(SourceFile), out string english))
                {
                    Mod.log.Warn($"Translations: {SourceFile} not found in {s_Folder} - texts missing");
                    return;
                }

                var used = new List<string>();
                foreach (string locale in manager.GetSupportedLocales())
                {
                    if (s_Registered.Any(r => r.locale == locale))
                    {
                        continue;
                    }

                    string file = locale == GameFallback ? english : FindFile(locale, files);
                    if (file == null)
                    {
                        continue;
                    }

                    var source = new CsvSource(file, s_KeyToLocaleId);
                    manager.AddSource(locale, source);
                    s_Registered.Add((locale, source));
                    used.Add($"{locale}<-{Path.GetFileName(file)}");
                }

                if (used.Count > 0)
                {
                    Mod.log.Info("Translations: " + string.Join(", ", used));
                }
            }
            catch (Exception ex)
            {
                Mod.log.Error(ex, "Translations could not be registered");
            }
        }

        /// <summary>Game locale (en-US, de-DE, zh-HANS ...) -> Crowdin file (en-EN, de-DE, zh-CN ...).</summary>
        private static string FindFile(string gameLocale, Dictionary<string, string> files)
        {
            if (files.TryGetValue(gameLocale, out string exact))
            {
                return exact;
            }

            string lower = gameLocale.ToLowerInvariant();
            if (lower.StartsWith("zh-hans", StringComparison.Ordinal) && files.TryGetValue("zh-CN", out string hans)) return hans;
            if (lower.StartsWith("zh-hant", StringComparison.Ordinal) && files.TryGetValue("zh-TW", out string hant)) return hant;

            // Same language, other country (pt-BR <- pt-PT). English variants use the source via fallback.
            string language = lower.Split('-')[0];
            if (language == "en" || language == "zh")
            {
                return null;
            }

            return files.Where(f => f.Key.ToLowerInvariant().Split('-')[0] == language).Select(f => f.Value).FirstOrDefault();
        }

        private sealed class CsvSource : IDictionarySource
        {
            private readonly string m_File;
            private readonly Dictionary<string, string> m_KeyMap;

            public CsvSource(string file, Dictionary<string, string> keyMap)
            {
                m_File = file;
                m_KeyMap = keyMap;
            }

            public IEnumerable<KeyValuePair<string, string>> ReadEntries(IList<IDictionaryEntryError> errors, Dictionary<string, int> indexCounts)
            {
                var entries = new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    { m_KeyMap["@MOD_NAME"], Mod.ModName },
                };

                try
                {
                    foreach (List<string> row in ReadCsv(File.ReadAllText(m_File, Encoding.UTF8)))
                    {
                        if (row.Count < 2 || string.IsNullOrEmpty(row[1]))
                        {
                            continue;
                        }

                        // A map key "KEY#variant" uses the text of KEY (one text for several entries).
                        foreach (KeyValuePair<string, string> map in m_KeyMap)
                        {
                            int hash = map.Key.IndexOf('#');
                            string csvKey = hash < 0 ? map.Key : map.Key.Substring(0, hash);
                            if (csvKey == row[0])
                            {
                                entries[map.Value] = row[1];
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    Mod.log.Error(ex, $"Translations: cannot read {m_File}");
                }

                return entries;
            }

            public void Unload()
            {
            }

            public override string ToString() => $"NoBigTruck {Path.GetFileName(m_File)}";
        }

        /// <summary>Minimal CSV reader: quoted fields, "" inside quotes, commas and line breaks in quotes.</summary>
        private static IEnumerable<List<string>> ReadCsv(string text)
        {
            var row = new List<string>();
            var field = new StringBuilder();
            bool quoted = false;
            int i = text.Length > 0 && text[0] == '﻿' ? 1 : 0;
            for (; i < text.Length; i++)
            {
                char c = text[i];
                if (quoted)
                {
                    if (c == '"')
                    {
                        if (i + 1 < text.Length && text[i + 1] == '"')
                        {
                            field.Append('"');
                            i++;
                        }
                        else
                        {
                            quoted = false;
                        }
                    }
                    else if (c != '\r')
                    {
                        // Line breaks inside a text are kept as \n only, also when git checked the file out with CRLF.
                        field.Append(c);
                    }
                }
                else if (c == '"')
                {
                    quoted = true;
                }
                else if (c == ',')
                {
                    row.Add(field.ToString());
                    field.Clear();
                }
                else if (c == '\n' || c == '\r')
                {
                    if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
                    {
                        i++;
                    }

                    row.Add(field.ToString());
                    field.Clear();
                    if (row.Count > 1 || row[0].Length > 0)
                    {
                        yield return row;
                    }

                    row = new List<string>();
                }
                else
                {
                    field.Append(c);
                }
            }

            if (field.Length > 0 || row.Count > 0)
            {
                row.Add(field.ToString());
                yield return row;
            }
        }
    }
}
