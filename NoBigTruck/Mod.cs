// No Big Truck evo for Cities: Skylines II
// Copyright (C) 2026 CityGecko
// Licensed under the GNU General Public License v3 or later. See LICENSE.

using Colossal.IO.AssetDatabase;
using Colossal.Logging;
using Game;
using Game.Modding;
using Game.SceneFlow;

namespace NoBigTruck
{
    public class Mod : IMod
    {
        public const string ModName = "No Big Truck evo";

        /// <summary>From the project file, e.g. 1.0.0. Keep in step with ModVersion in PublishConfiguration.xml.</summary>
        public static string Version => typeof(Mod).Assembly.GetName().Version.ToString(3);

        public static ILog log = LogManager.GetLogger(nameof(NoBigTruck)).SetShowsErrorsInUI(false);

        public static Setting Settings { get; private set; }

        public void OnLoad(UpdateSystem updateSystem)
        {
            log.Info($"{ModName} {Version} loading");

            string modFolder = null;
            if (GameManager.instance.modManager.TryGetExecutableAsset(this, out var asset))
            {
                log.Info($"Mod asset at {asset.path}");
                modFolder = System.IO.Path.GetDirectoryName(asset.path);
            }

            Settings = new Setting(this);
            Settings.RegisterInOptionsUI();
            if (modFolder != null)
            {
                Localization.Register(modFolder, Settings);
            }

            AssetDatabase.global.LoadSettings(nameof(NoBigTruck), Settings, new Setting(this));
            Settings.NormalizeSizes();

            // Phase 1: the rule.
            // Purchases and exports: limit the order before the game books it. Also runs before ResourceBuyerSystem.
            updateSystem.UpdateBefore<Rules.OrderLimitSystem, Game.Simulation.ResourceExporterSystem>(SystemUpdatePhase.GameSimulation);
            // Transfers between warehouses: split big transfers before the game picks the truck.
            updateSystem.UpdateBefore<Rules.TripSplitSystem, Game.Simulation.TripNeededSystem>(SystemUpdatePhase.GameSimulation);
            // Goods deliveries to buildings (construction material): switch a new semi-trailer to a truck
            // without trailer in the frame it appears, before the game registers it anywhere.
            updateSystem.UpdateBefore<Rules.SemiSwapSystem>(SystemUpdatePhase.Modification1);

            // Phase 0: development tools, read only.
            // Truck list: every delivery truck prefab and the truck combinations the game chooses from.
            updateSystem.UpdateAt<Systems.TruckDumpSystem>(SystemUpdatePhase.MainLoop);
            // Truck census: counts new delivery trucks by source, target and size. Runs while the game
            // still marks new vehicles as Created (Modification phases, before Cleanup).
            updateSystem.UpdateAt<Systems.TruckCensusSystem>(SystemUpdatePhase.ModificationEnd);
        }

        public void OnDispose()
        {
            log.Info(nameof(OnDispose));
            Localization.Unregister();
            if (Settings != null)
            {
                Settings.UnregisterInOptionsUI();
                Settings = null;
            }
        }
    }
}
