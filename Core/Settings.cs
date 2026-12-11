using System;
using System.Collections.Generic;
using System.Globalization;

namespace CheetosFarming
{
    // Reads UserData/CheetosFarming/config.txt. One "key = value" per line, "#" for comments. Anything that doesn't
    // make sense keeps its default.
    public sealed class Settings
    {
        public bool Enabled = true;
        public double GrowthMultiplier = 2.0;   // farmed crops grow this much faster than the same plant in the wild
        public double YieldMultiplier = 2.5;    // and give this much more
        public double WaterMinutes = 720;       // how long one watering lasts: long enough to ripen any crop
        public double TurnedSoilBoost = 1.25;   // growth speed-up for one cycle after turning the soil with a pitchfork
        public double AbandonHours = 72;        // an empty plot nobody touches for this long turns back into ground (0 = never)
        public double TickSeconds = 5;          // how often each plot near a player updates
        public int SeedSpots = 1;               // plants per plot (1 = one plant in the middle)
        public readonly double PlotSize = 0.8;  // plot grid in meters: fixed, because players' games draw the plot tile this size
        public double MaxSlopeDegrees = 15;     // steeper ground can't be tilled
        public int SeedsPerCut = 2;             // seeds from cutting one plant
        public int HarvestSeedsMin = 1;         // seeds dropped by each harvest
        public int HarvestSeedsMax = 3;
        public double ActivationMeters = 64;    // plots within this distance of a player are shown and grow

        // Wild crops (the mod's new crops grow wild near players)
        public bool WildEnabled = true;
        // No longer used (wild crops grow in fixed areas, WildAreas.cs); still read so old config files don't warn.
        public int WildPerPlayer = 4;
        public double WildMeters = 80;          // how far from players wild crops grow
        public double WildSpawnSeconds = 90;    // how often a new one may sprout near each player
        public int WildMaxTotal = 60;           // wild crops in the whole world at most
        public double WildDays = 3;             // unpicked wild crops wither after this many days of server time

        // Kitchen
        public int GrindTurns = 2;              // full turns of the grinding wheel's crank to grind a batch
        public int StirTurns = 2;               // full turns of the mixing bowl's crank to stir
        // Left over from the old portable kitchen: still read from older config files, no longer written.
        public double BakeSeconds = 30;
        public double OvenFuelSeconds = 60;
        public double BowlWaterMinutes = 10;    // water poured into the mixing bowl stays this long
        public double BuffMinutes = 15;         // how long a dish's effect lasts
        public double WellFedMinutes = 30;      // how long a dish slows hunger
        public double DishHunger = 0.75;        // share of the hunger bar a dish fills
        public double DishFullness = 2;         // fullness (stomach) points a dish uses
        public double HungerSlowdown = 0.75;    // share of hunger held back while well fed (0.75 = hunger drains at a quarter speed)

        // Players' games
        public bool ShowLabels = true;          // (old floating labels: still read from older config files, no longer used)

        public const string DefaultFile =
            "# Cheetos Farming settings. Delete this file to go back to the defaults.\n" +
            "enabled = true              # false turns farming off\n" +
            "growth_multiplier = 2       # farmed crops grow this many times faster than wild ones (0.1-20)\n" +
            "yield_multiplier = 2.5      # and give this many times more (0.1-20)\n" +
            "water_minutes = 720         # how long one watering keeps a plot wet, in minutes; 720 ripens any crop (1-10080)\n" +
            "turned_soil_boost = 1.25    # growth speed-up after turning the soil with a pitchfork (1-20)\n" +
            "abandon_hours = 72          # empty plots nobody touches for this long turn back into ground; 0 = never (0-8760)\n" +
            "tick_seconds = 5            # how often plots near players update (1-60)\n" +
            "seed_spots = 1              # plants per plot, in a square grid inside it (1-9)\n" +
            "max_slope_degrees = 15      # steeper ground can't be tilled (0-45)\n" +
            "seeds_per_cut = 2           # seeds you get from cutting up one plant (1-10)\n" +
            "harvest_seeds_min = 1       # seeds each harvest drops (0-10)\n" +
            "harvest_seeds_max = 3       # (0-10)\n" +
            "activation_meters = 64      # plots this close to a player show up and grow (16-256)\n" +
            "\n" +
            "# Wild crops: wheat, corn, strawberries and cabbages grow wild near players.\n" +
            "wild_enabled = true         # false stops new wild crops from growing\n" +
            "wild_spawn_seconds = 90     # how often a new one may grow in each wild area while a player is near (10-3600)\n" +
            "wild_max_total = 60         # wild crops in the whole world at most (0-500)\n" +
            "wild_days = 3               # unpicked wild crops wither after this many days of server time (0.1-60)\n" +
            "\n" +
            "# Kitchen\n" +
            "grind_turns = 2             # full turns of the grinding wheel's crank to grind a batch (1-10)\n" +
            "stir_turns = 2              # full turns of the mixing bowl's crank to stir (1-10)\n" +
            "bowl_water_minutes = 10     # water poured into the mixing bowl stays this long (1-1440)\n" +
            "buff_minutes = 15           # how long a dish's effect lasts (1-240)\n" +
            "well_fed_minutes = 30       # how long a dish slows hunger (0-480)\n" +
            "dish_hunger = 0.75          # share of the hunger bar a dish fills (0-1)\n" +
            "dish_fullness = 2           # stomach (fullness) points a dish uses (0-6)\n" +
            "hunger_slowdown = 0.75      # share of hunger held back while well fed; 0.75 = a quarter of the drain (0-1)\n";

        public static Settings Parse(string text, List<string> warnings)
        {
            Settings s = new Settings();
            if (text == null) return s;
            string[] lines = text.Replace("\r", "").Split('\n');
            for (int n = 0; n < lines.Length; n++)
            {
                string line = lines[n];
                int hash = line.IndexOf('#');
                if (hash >= 0) line = line.Substring(0, hash);
                line = line.Trim();
                if (line.Length == 0) continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) { warnings.Add("line " + (n + 1) + ": expected key = value"); continue; }
                string key = line.Substring(0, eq).Trim().ToLowerInvariant();
                string val = line.Substring(eq + 1).Trim();
                switch (key)
                {
                    case "enabled": s.Enabled = Bool(val, s.Enabled, key, warnings); break;
                    case "growth_multiplier": s.GrowthMultiplier = Num(val, s.GrowthMultiplier, 0.1, 20, key, warnings); break;
                    case "yield_multiplier": s.YieldMultiplier = Num(val, s.YieldMultiplier, 0.1, 20, key, warnings); break;
                    case "water_minutes": s.WaterMinutes = Num(val, s.WaterMinutes, 1, 10080, key, warnings); break;
                    case "turned_soil_boost": s.TurnedSoilBoost = Num(val, s.TurnedSoilBoost, 1, 20, key, warnings); break;
                    case "abandon_hours": s.AbandonHours = Num(val, s.AbandonHours, 0, 8760, key, warnings); break;
                    case "tick_seconds": s.TickSeconds = Num(val, s.TickSeconds, 1, 60, key, warnings); break;
                    case "seed_spots": s.SeedSpots = (int)Num(val, s.SeedSpots, 1, 9, key, warnings); break;
                    case "plot_size": warnings.Add("plot_size can't be changed any more (plots are always " + s.PlotSize.ToString(CultureInfo.InvariantCulture) + " m); ignored"); break;
                    case "max_slope_degrees": s.MaxSlopeDegrees = Num(val, s.MaxSlopeDegrees, 0, 45, key, warnings); break;
                    case "seeds_per_cut": s.SeedsPerCut = (int)Num(val, s.SeedsPerCut, 1, 10, key, warnings); break;
                    case "harvest_seeds_min": s.HarvestSeedsMin = (int)Num(val, s.HarvestSeedsMin, 0, 10, key, warnings); break;
                    case "harvest_seeds_max": s.HarvestSeedsMax = (int)Num(val, s.HarvestSeedsMax, 0, 10, key, warnings); break;
                    case "activation_meters": s.ActivationMeters = Num(val, s.ActivationMeters, 16, 256, key, warnings); break;
                    case "wild_enabled": s.WildEnabled = Bool(val, s.WildEnabled, key, warnings); break;
                    case "wild_per_player": s.WildPerPlayer = (int)Num(val, s.WildPerPlayer, 0, 20, key, warnings); break;
                    case "wild_meters": s.WildMeters = Num(val, s.WildMeters, 20, 256, key, warnings); break;
                    case "wild_spawn_seconds": s.WildSpawnSeconds = Num(val, s.WildSpawnSeconds, 10, 3600, key, warnings); break;
                    case "wild_max_total": s.WildMaxTotal = (int)Num(val, s.WildMaxTotal, 0, 500, key, warnings); break;
                    case "wild_days": s.WildDays = Num(val, s.WildDays, 0.1, 60, key, warnings); break;
                    case "grind_turns": s.GrindTurns = (int)Num(val, s.GrindTurns, 1, 10, key, warnings); break;
                    case "stir_turns": s.StirTurns = (int)Num(val, s.StirTurns, 1, 10, key, warnings); break;
                    case "grind_strokes": warnings.Add("grind_strokes is now grind_turns (crank turns); ignored"); break;
                    case "stir_strokes": warnings.Add("stir_strokes is now stir_turns (crank turns); ignored"); break;
                    case "oven_fuel_seconds": s.OvenFuelSeconds = Num(val, s.OvenFuelSeconds, 5, 3600, key, warnings); break;
                    case "bake_seconds": s.BakeSeconds = Num(val, s.BakeSeconds, 1, 3600, key, warnings); break;
                    case "bowl_water_minutes": s.BowlWaterMinutes = Num(val, s.BowlWaterMinutes, 1, 1440, key, warnings); break;
                    case "buff_minutes": s.BuffMinutes = Num(val, s.BuffMinutes, 1, 240, key, warnings); break;
                    case "well_fed_minutes": s.WellFedMinutes = Num(val, s.WellFedMinutes, 0, 480, key, warnings); break;
                    case "show_labels": s.ShowLabels = Bool(val, s.ShowLabels, key, warnings); break;
                    case "dish_hunger": s.DishHunger = Num(val, s.DishHunger, 0, 1, key, warnings); break;
                    case "dish_fullness": s.DishFullness = Num(val, s.DishFullness, 0, 6, key, warnings); break;
                    case "hunger_slowdown": s.HungerSlowdown = Num(val, s.HungerSlowdown, 0, 1, key, warnings); break;
                    default: warnings.Add("unknown setting '" + key + "'"); break;
                }
            }
            if (s.HarvestSeedsMax < s.HarvestSeedsMin)
            {
                warnings.Add("harvest_seeds_max is below harvest_seeds_min; using " + s.HarvestSeedsMin + " for both");
                s.HarvestSeedsMax = s.HarvestSeedsMin;
            }
            return s;
        }

        static bool Bool(string val, bool def, string key, List<string> warnings)
        {
            switch (val.ToLowerInvariant())
            {
                case "true": case "yes": case "on": case "1": return true;
                case "false": case "no": case "off": case "0": return false;
            }
            warnings.Add(key + ": '" + val + "' must be true or false; keeping " + (def ? "true" : "false"));
            return def;
        }

        static double Num(string val, double def, double min, double max, string key, List<string> warnings)
        {
            double d;
            if (!double.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out d))
            {
                warnings.Add(key + ": '" + val + "' isn't a number; keeping " + def.ToString(CultureInfo.InvariantCulture));
                return def;
            }
            if (d < min || d > max)
            {
                double c = Math.Max(min, Math.Min(max, d));
                warnings.Add(key + ": " + val + " is outside " + min.ToString(CultureInfo.InvariantCulture) + "-" + max.ToString(CultureInfo.InvariantCulture) + "; using " + c.ToString(CultureInfo.InvariantCulture));
                return c;
            }
            return d;
        }
    }
}
