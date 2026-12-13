using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using MelonLoader;

[assembly: MelonInfo(typeof(CheetosFarming.Main), "Cheetos Farming", "1.1.0", "Cheeto35")]
[assembly: MelonGame("Alta", "A Township Tale")]

namespace CheetosFarming
{
    public class Main : MelonMod
    {
        public const string Version = "1.2.0";
        public static MelonLogger.Instance Log;
        public static bool IsServer;
        public static Settings Settings = new Settings();
        public static FarmClock Clock;
        public static KitchenBook BuiltInKitchen; // the recipes built into the mod (the guide book is drawn from these)
        public static CropCatalog BuiltInCrops;   // the table built into the mod: decides every id
        public static CropCatalog Crops;          // the table in use: the server's override file, or the built-in one
        public static KitchenBook Kitchen;        // recipes and dishes: the server's kitchen.txt, or the built-in one

        public static string Dir { get { return Path.Combine(Path.Combine(Path.GetDirectoryName(UnityEngine.Application.dataPath), "UserData"), "CheetosFarming"); } }
        static string ConfigPath { get { return Path.Combine(Dir, "config.txt"); } }
        static string ClockPath { get { return Path.Combine(Dir, "clock.txt"); } }
        static string CropsPath { get { return Path.Combine(Dir, "crops.txt"); } }
        static string KitchenPath { get { return Path.Combine(Dir, "kitchen.txt"); } }

        float _nextClockSave, _nextError, _nextRegister;

        public override void OnInitializeMelon()
        {
            Log = LoggerInstance;
            IsServer = ApplicationManager.IsHeadless
                || CommandLineArguments.Contains(CommandLineArguments.StartServerArgument);
            Log.Msg(LoadSettings());
            Log.Msg(LoadCrops());
            Log.Msg(LoadKitchen());
            if (IsServer) Clock = new FarmClock(ReadClock(), () => UnityEngine.Time.realtimeSinceStartup);
            Alta.Console.CommandService.CommandCollection.Collect(typeof(Main).Assembly);
            Log.Msg("Cheetos Farming " + Version + " ready (" + (IsServer ? "server" : "player") + ")");
        }

        public override void OnUpdate()
        {
            try
            {
                if ((!FarmPrefabs.Done || !ToolRecipes.Done || !Smithing.Done) && UnityEngine.Time.realtimeSinceStartup >= _nextRegister)
                {
                    _nextRegister = UnityEngine.Time.realtimeSinceStartup + 2f;
                    FarmPrefabs.Register();
                    ToolRecipes.Register();
                    Smithing.Register();
                }
                KitchenMachines.Update();
                if (!IsServer) { SandwichHand.Update(); return; }
                PlotStore.Update();
                Harvest.Update();
                KitchenWork.Update();
                KitchenSite.Update();
                KitchenSite.Tick();
                WildCrops.Update();
                Dishes.Update();
                Sandwiches.Update();
                if (UnityEngine.Time.realtimeSinceStartup >= _nextClockSave)
                {
                    _nextClockSave = UnityEngine.Time.realtimeSinceStartup + 60f;
                    SaveClock();
                }
            }
            catch (Exception e)
            {
                if (UnityEngine.Time.unscaledTime > _nextError) { Log.Warning(e.ToString()); _nextError = UnityEngine.Time.unscaledTime + 10f; }
            }
        }

        public override void OnApplicationQuit()
        {
            if (!IsServer) return;
            SaveClock();
            PlotStore.Save();
            WildCrops.Save();
        }

        static double ReadClock()
        {
            try
            {
                double d;
                if (File.Exists(ClockPath) && double.TryParse(File.ReadAllText(ClockPath).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out d)) return d;
            }
            catch (Exception e) { Log.Warning("couldn't read " + ClockPath + ": " + e.Message); }
            return 0;
        }

        public static void SaveClock()
        {
            if (Clock == null) return;
            try
            {
                Directory.CreateDirectory(Dir);
                string tmp = ClockPath + ".tmp";
                File.WriteAllText(tmp, Clock.SavedSeconds().ToString("R", CultureInfo.InvariantCulture));
                if (File.Exists(ClockPath)) File.Replace(tmp, ClockPath, null);
                else File.Move(tmp, ClockPath);
            }
            catch (Exception e) { Log.Warning("couldn't save " + ClockPath + ": " + e.Message); }
        }

        static string BuiltInCropsText() { return Resource("crops.txt"); }

        static string Resource(string name)
        {
            using (Stream st = typeof(Main).Assembly.GetManifestResourceStream(name))
            using (StreamReader r = new StreamReader(st))
                return r.ReadToEnd();
        }

        // The built-in kitchen recipes, then UserData/CheetosFarming/kitchen.txt on a server that has one.
        public static string LoadKitchen()
        {
            var w = new List<string>();
            Kitchen = BuiltInKitchen = KitchenBook.Parse(Resource("kitchen.txt"), w);
            foreach (string x in w) Log.Error("built-in kitchen: " + x);
            if (!IsServer || !File.Exists(KitchenPath)) return Kitchen.Recipes.Count() + " kitchen recipes";
            try
            {
                w.Clear();
                string text = File.ReadAllText(KitchenPath);
                KitchenBook over = KitchenBook.Parse(text, w);
                // A kitchen.txt from before the fish dishes gets the built-in ones (it has no fish dish at all).
                bool fish = !over.Dishes.Any(d => d.Fish != null || FishDishes.IsFishDish(d.Item));
                if (fish) { w.Clear(); over = KitchenBook.Parse(text + "\n" + FishDishes.KitchenText(1.25f, 1.5f), w); }
                foreach (string x in w) Log.Warning(KitchenPath + ": " + x);
                Kitchen = over;
                return over.Recipes.Count() + " kitchen recipes from " + KitchenPath + (fish ? " (with the built-in fish dishes added)" : "");
            }
            catch (Exception e) { return "couldn't read " + KitchenPath + ", using the built-in recipes: " + e.Message; }
        }

        // The built-in crop table, then UserData/CheetosFarming/crops.txt on a server that has one.
        public static string LoadCrops()
        {
            var w = new List<string>();
            BuiltInCrops = CropCatalog.Parse(BuiltInCropsText(), w);
            foreach (string x in w) Log.Error("built-in crops: " + x);
            Crops = BuiltInCrops;
            if (!IsServer || !File.Exists(CropsPath)) return BuiltInCrops.All.Count() + " crops";
            try
            {
                w.Clear();
                CropCatalog over = CropCatalog.Parse(File.ReadAllText(CropsPath), w);
                foreach (string x in w) Log.Warning(CropsPath + ": " + x);
                foreach (CropDef d in over.All)
                    if (BuiltInCrops.BySeedHash(d.SeedHash) == null) Log.Warning(CropsPath + ": crop '" + d.Id + "' has seed_hash " + d.SeedHash + ", which players' games don't know; its seeds won't show up");
                Crops = over;
                return over.All.Count() + " crops from " + CropsPath;
            }
            catch (Exception e) { return "couldn't read " + CropsPath + ", using the built-in crops: " + e.Message; }
        }

        public static string LoadSettings()
        {
            try
            {
                Directory.CreateDirectory(Dir);
                if (!File.Exists(ConfigPath)) File.WriteAllText(ConfigPath, Settings.DefaultFile.Replace("\n", Environment.NewLine));
                List<string> warnings = new List<string>();
                Settings = Settings.Parse(File.ReadAllText(ConfigPath), warnings);
                foreach (string w in warnings) Log.Warning("config: " + w);
                return "loaded " + ConfigPath + (warnings.Count > 0 ? " with " + warnings.Count + " warning(s)" : "");
            }
            catch (Exception e)
            {
                Settings = new Settings();
                return "couldn't read " + ConfigPath + ", using defaults: " + e.Message;
            }
        }
    }
}
