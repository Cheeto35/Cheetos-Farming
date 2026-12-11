using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace CheetosFarming
{
    // One wild crop growing in the world (the mod's new crops grow wild near players). Saved one per line in
    // wild.txt: v1|crop|x|y|z|born   (born = farm clock seconds).
    public sealed class WildState
    {
        public string Crop;
        public double X, Y, Z;
        public double Born;

        static string F(double d) { return d.ToString("0.###", CultureInfo.InvariantCulture); }

        public string ToLine() { return "v1|" + Crop + "|" + F(X) + "|" + F(Y) + "|" + F(Z) + "|" + F(Born); }

        public static WildState FromLine(string line, out string error)
        {
            error = null;
            string[] p = (line ?? "").Trim().Split('|');
            if (p.Length != 6 || p[0] != "v1") { error = "not a v1 wild line"; return null; }
            var s = new WildState { Crop = p[1].Trim() };
            if (s.Crop.Length == 0) { error = "no crop"; return null; }
            if (!D(p[2], out s.X) || !D(p[3], out s.Y) || !D(p[4], out s.Z) || !D(p[5], out s.Born)) { error = "bad number"; return null; }
            return s;
        }

        static bool D(string v, out double d) { return double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out d) && !double.IsNaN(d) && !double.IsInfinity(d); }

        public bool Withered(double now, Settings s) { return now - Born > s.WildDays * 86400.0; }
    }

    public static class WildRules
    {
        // How much produce a wild plant comes up with: 1 or 2 (a farmed one gives far more), never more than the
        // plant has spots for.
        public static int WildProduce(System.Random rng, int spots)
        {
            return System.Math.Max(1, System.Math.Min(spots, 1 + rng.Next(2)));
        }

        // Should another wild crop grow near a player who has "near" of them around already?
        public static bool NeedsMore(int near, int total, Settings s)
        {
            return s.WildEnabled && near < s.WildPerPlayer && total < s.WildMaxTotal;
        }

        // Should another wild crop grow in an area that has "inArea" already (at most max), with "total" in the world?
        public static bool AreaNeedsMore(int inArea, int max, int total, Settings s)
        {
            return s.WildEnabled && inArea < max && total < s.WildMaxTotal;
        }

        // Picks one of the crops that grow wild, by their weights. Null if none do.
        public static CropDef Pick(IEnumerable<CropDef> crops, Random rng)
        {
            List<CropDef> wild = crops.Where(c => c.SpawnsWild && c.WildWeight > 0).ToList();
            if (wild.Count == 0) return null;
            double total = wild.Sum(c => c.WildWeight), r = rng.NextDouble() * total;
            foreach (CropDef c in wild)
            {
                if (r < c.WildWeight) return c;
                r -= c.WildWeight;
            }
            return wild[wild.Count - 1];
        }
    }
}
