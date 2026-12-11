using System.Globalization;
using System.Linq;
using Alta.Console;

namespace CheetosFarming
{
    // Server console commands, like "farm status".
    [Module("farm", "Cheetos Farming: till, plant, water and harvest")]
    public static class FarmCommands
    {
        // The town kitchen: farm kitchen spawn | despawn | move <player> | move <x> <y> <z> <yaw> | where
        [Module("kitchen", "The town kitchen: spawn, despawn, move or find it")]
        public static class Kitchen
        {
            [Command("spawn", "Build the town kitchen at its spot")]
            public static string Spawn() { return KitchenSite.Spawn(); }

            [Command("despawn", "Remove the town kitchen (what's in its slots drops to the floor); it stays gone until spawn")]
            public static string Despawn() { return KitchenSite.Despawn(); }

            [Command("move", "Move the town kitchen: move <player> (door 3 m in front of them, facing them) or move <x> <y> <z> <yaw> (entrance on the ground; yaw points into the building)")]
            public static string Move(string target, string y = "", string z = "", string yaw = "")
            {
                double fx, fy, fz, fyaw;
                var inv = CultureInfo.InvariantCulture;
                if (double.TryParse(target, NumberStyles.Float, inv, out fx) && double.TryParse(y, NumberStyles.Float, inv, out fy)
                    && double.TryParse(z, NumberStyles.Float, inv, out fz) && double.TryParse(yaw, NumberStyles.Float, inv, out fyaw))
                    return KitchenSite.Move(new KitchenPlace { X = fx, Y = fy, Z = fz, Yaw = ((fyaw % 360) + 360) % 360 });
                if (y.Length > 0) return "use move <player> or move <x> <y> <z> <yaw>";
                return KitchenSite.MoveToPlayer(target);
            }

            [Command("where", "Where the town kitchen is and whether it's loaded")]
            public static string Where() { return KitchenSite.Where(); }
        }

        [Command("bookpage", "Put the watering can recipe page into every crafting book in the world")]
        public static string BookPage() { return RecipePages.IntoBooks(); }

        [Command("status", "How many plots there are and what's growing")]
        public static string Status()
        {
            int planted = 0, ripe = 0, wet = 0, active = 0;
            foreach (PlotRuntime r in PlotStore.All)
            {
                if (r.Active) active++;
                if (r.State.WaterSecondsLeft > 0) wet++;
                foreach (SpotState s in r.State.Spots)
                {
                    if (s.CropId == null) continue;
                    planted++;
                    if (CropGrowth.IsHarvestable(s, Main.Crops.Get(s.CropId))) ripe++;
                }
            }
            return "Cheetos Farming " + Main.Version + (Main.Settings.Enabled ? "" : " (turned off)") + ": " + PlotStore.Count + " plots (" + active + " near players, "
                + wet + " watered), " + planted + " crops planted, " + ripe + " ripe; " + Main.Crops.All.Count() + " crop types; "
                + FarmPrefabs.All.Count() + " prefabs registered. Since start: " + Tilling.Struck + " hoe strikes, " + Tilling.Tilled + " tilled, " + Harvest.Planted + " planted, "
                + Watering.Watered + " watered, " + Harvest.Harvested + " harvested, " + Harvest.SeedsMade + " seeds cut, "
                + Pitchfork.Turned + " turned, " + Pitchfork.Cleared + " cleared. Work per tick: plots " + PlotStore.LastTickMs.ToString("0.00", CultureInfo.InvariantCulture)
                + " ms (max " + PlotStore.MaxTickMs.ToString("0.00", CultureInfo.InvariantCulture) + "), hands " + Harvest.LastMs.ToString("0.00", CultureInfo.InvariantCulture)
                + " ms (max " + Harvest.MaxMs.ToString("0.00", CultureInfo.InvariantCulture) + "). Farm clock " + (Main.Clock != null ? (Main.Clock.Now / 3600).ToString("0.0", CultureInfo.InvariantCulture) + " h" : "-")
                + ". Wild crops: " + WildCrops.Count + " growing; since start " + WildCrops.Spawned + " grew, " + WildCrops.Picked + " picked, " + WildCrops.Withered + " withered."
                + " Kitchens: " + KitchenMarker.Live.Count + " loaded; " + (Main.Kitchen != null ? Main.Kitchen.Recipes.Count() : 0) + " recipes; since start " + KitchenWork.Ground + " ground, "
                + KitchenWork.Mixed + " mixed, " + KitchenWork.Baked + " baked, " + Dishes.Eaten + " dishes eaten, " + Dishes.PointsBack + " hunger points held back.";
        }

        [Command("recipes", "List the kitchen recipes and what each dish does")]
        public static string Recipes()
        {
            if (Main.Kitchen == null) return "no kitchen recipes";
            var sb = new System.Text.StringBuilder();
            foreach (KitchenRecipe r in Main.Kitchen.Recipes)
                sb.Append(r.Station + ": " + string.Join(" + ", r.Needs.Select(n => n.Value > 1 ? n.Key + " x" + n.Value : n.Key).ToArray()) + (r.Water ? " + water" : "") + " -> " + r.Makes).AppendLine();
            foreach (DishDef d in Main.Kitchen.Dishes)
                sb.Append(d.Item + ": " + d.Buff + " (" + d.Stat + (d.Multiply ? " x" : " +") + d.Value.ToString(CultureInfo.InvariantCulture) + ")").AppendLine();
            return sb.ToString();
        }

        [Command("reload", "Reload config.txt, crops.txt and kitchen.txt")]
        public static string Reload()
        {
            string s = Main.LoadSettings();
            PlotStore.EnforceSize();
            return s + "; " + Main.LoadCrops() + "; " + Main.LoadKitchen();
        }
    }
}
