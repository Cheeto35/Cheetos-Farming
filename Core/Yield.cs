using System;

namespace CheetosFarming
{
    // How much a harvest gives.
    public static class Yield
    {
        // The crop's base yield times yield_multiplier. A fraction becomes one more with that chance (2.5 = 2 or 3).
        public static int Harvest(CropDef d, Settings s, Random r)
        {
            double v = r.Next(d.BaseYieldMin, d.BaseYieldMax + 1) * s.YieldMultiplier;
            int whole = (int)Math.Floor(v);
            if (r.NextDouble() < v - whole) whole++;
            return Math.Max(1, whole);
        }

        public static int HarvestSeeds(Settings s, Random r) { return r.Next(s.HarvestSeedsMin, s.HarvestSeedsMax + 1); }

        public static int SeedsFromCut(Settings s) { return s.SeedsPerCut; }

        // Seeds from cutting one of this crop's produce: its own count when it's cut whole into seeds (cut_seeds).
        public static int SeedsFromCut(Settings s, CropDef d) { return d != null && d.CutSeeds > 0 ? d.CutSeeds : s.SeedsPerCut; }
    }
}
