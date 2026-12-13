using System;
using System.Collections.Generic;
using System.Linq;

namespace CheetosFarming
{
    // One fish from the Town Fishing mod: its name in our dishes and the names of its items in that mod.
    public sealed class FishKind
    {
        public string Id;      // Town Fishing's name for it: RiverPerch, Copperfin ...
        public string Name;    // what our dishes call it: River Perch, Copperfin ...
        public float[] Skin;   // its skin colour (the edge of a slice), red/green/blue 0-1
        public FishKind(string id, string name, float r, float g, float b) { Id = id; Name = name; Skin = new[] { r, g, b }; }

        // Town Fishing's items (its item names are its prefab names).
        public string Whole { get { return "ATT_Fish_" + Id; } }
        public string WholeCooked { get { return Whole + "_Cooked"; } }
        public string RawSlice { get { return Whole + "_Sashimi"; } }
        public string CookedSlice { get { return Whole + "_CookedSlice"; } }

        // Our dishes made with it.
        public string OpenSandwich { get { return "Open " + Name + " Sandwich"; } }
        public string Sandwich { get { return Name + " Sandwich"; } }
        public string RawPie { get { return "Raw " + Name + " Pie"; } }
        public string Pie { get { return Name + " Pie"; } }
        public string[] Dishes { get { return new[] { OpenSandwich, Sandwich, RawPie, Pie }; } }
    }

    // Fish sandwiches and pies, for servers that also run Town Fishing (github.com/calebv2/TownFishing). Nothing here
    // needs that mod: without it there are simply no fish slices to make them from.
    //   Open <Fish> Sandwich = Bread Slice + that fish's cooked slice; <Fish> Sandwich = that + a second Bread Slice
    //   Raw <Fish> Pie (mixing bowl) = Flour + 2 slices of that fish (raw or cooked) + water; <Fish> Pie (oven)
    // Eaten, a fish dish gives what the whole cooked fish gives in Town Fishing (food and its bonus), made stronger
    // (kitchen.txt: boost on the dish).
    public static class FishDishes
    {
        public static readonly FishKind[] Kinds =
        {
            new FishKind("RiverPerch", "River Perch", 0.74f, 0.72f, 0.36f),
            new FishKind("Copperfin", "Copperfin", 0.93f, 0.55f, 0.25f),
            new FishKind("MoonTrout", "Moon Trout", 0.62f, 0.64f, 0.72f),
            new FishKind("Swiftfin", "Swiftfin", 0.27f, 0.72f, 0.66f),
            new FishKind("Cavefin", "Cavefin", 0.45f, 0.38f, 0.55f),
        };

        // The fish kind one of our fish dishes is made with (null: not a fish dish).
        public static FishKind KindOfDish(string item)
        {
            if (item == null) return null;
            string n = item.Trim();
            return Kinds.FirstOrDefault(k => k.Dishes.Any(d => string.Equals(d, n, StringComparison.OrdinalIgnoreCase)));
        }

        public static bool IsFishDish(string item) { return KindOfDish(item) != null; }

        // Is it one of Town Fishing's fish items (whole or sliced, raw or cooked)?
        public static bool IsFishItem(string item)
        {
            return item != null && item.Trim().StartsWith("ATT_Fish_", StringComparison.OrdinalIgnoreCase);
        }

        // A fish effect made stronger by "boost": the strength it's applied with and how long it lasts both grow
        // (an instant effect stays instant). Durations are whole seconds, at least 1 once there is one.
        public static float Strength(float strength, float boost) { return strength * Boost(boost); }

        public static int Seconds(int seconds, float boost)
        {
            if (seconds <= 0) return seconds;
            return Math.Max(1, (int)Math.Round(seconds * Boost(boost), MidpointRounding.AwayFromZero));
        }

        public static uint Seconds(uint seconds, float boost)
        {
            if (seconds == 0) return 0;
            return (uint)Math.Max(1.0, Math.Round(seconds * Boost(boost), MidpointRounding.AwayFromZero));
        }

        static float Boost(float boost) { return boost > 0 ? boost : 1f; }

        // The kitchen.txt sections for every fish (the same ones the built-in kitchen.txt has), for a server's own
        // kitchen.txt that predates them.
        public static string KitchenText(float sandwichBoost, float pieBoost)
        {
            var w = new System.Text.StringBuilder();
            foreach (FishKind k in Kinds)
            {
                string g = k.Name.ToLowerInvariant();
                w.Append("[group ").Append(g).Append(" slice]\nitems = ").Append(k.RawSlice).Append(", ").Append(k.CookedSlice).Append("\n\n");
                w.Append("[recipe raw ").Append(g).Append(" pie]\nstation = bowl; needs = Flour, ").Append(g).Append(" slice x2; water = yes; makes = ").Append(k.RawPie).Append("\n\n");
                w.Append("[recipe ").Append(g).Append(" pie]\nstation = oven; needs = ").Append(k.RawPie).Append("; makes = ").Append(k.Pie).Append("\n\n");
                w.Append("[stack open ").Append(g).Append(" sandwich]\nitems = Bread Slice, ").Append(k.CookedSlice).Append("; makes = ").Append(k.OpenSandwich).Append("\n\n");
                w.Append("[stack ").Append(g).Append(" sandwich]\nitems = ").Append(k.OpenSandwich).Append(", Bread Slice; makes = ").Append(k.Sandwich).Append("\n\n");
                w.Append("[dish ").Append(k.Sandwich).Append("]\nbuff = ").Append(k.Name).Append(" Feast; fish = ").Append(k.WholeCooked).Append("; boost = ").Append(Num(sandwichBoost)).Append("\n\n");
                w.Append("[dish ").Append(k.Pie).Append("]\nbuff = ").Append(k.Name).Append(" Feast; fish = ").Append(k.WholeCooked).Append("; boost = ").Append(Num(pieBoost)).Append("\n\n");
            }
            return w.ToString();
        }

        static string Num(float f) { return f.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture); }
    }
}
