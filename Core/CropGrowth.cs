using System;

namespace CheetosFarming
{
    // How a ripe crop is harvested: hand: reach into it where it grows to pick it (and it grows again); plant: it comes
    // out of the ground in one piece holding its produce, picked off one by one (MotherPlant); ground: it just lies
    // there ripe, picked up like any item; bush: it stays where it grows (a small one of the game's own fruit trees or
    // bushes, or its own plant: a pumpkin vine, a mushroom clump), its produce on it to pick off, and it grows again.
    public enum HarvestKind { Hand, Plant, Ground, Bush }

    // Where a plant holds its produce: up its stalk, under it (root crops), on the ground round it (pumpkins), one in
    // the middle of its leaves, at the tops of its stalks (wheat), on the stalk's sides pointing out along its leaves
    // (corn cobs), round the top of a clump (mushrooms) or a few nestled in its leaves (cabbage heads).
    public enum ProduceAt { Top, Roots, Ground, Centre, Crown, Side, Clump, Cluster }

    // One crop from the crop table (crops.txt). Stages: sprout, growing, ripe. The last stage lasts 0 s: it's the
    // ripe, harvestable one.
    public sealed class CropDef
    {
        public string Id;
        public string Name;
        public double[] StageSeconds;   // farm seconds per stage at 1x speed; the last one is 0
        public bool Regrows;            // after harvest, go back to RegrowStage instead of leaving the spot empty
        public int RegrowStage = 1;
        public uint SeedHash;           // the seed prefab (52630+)
        public uint SeedItemHash;       // the seed's item
        public string ProducePrefab;    // vanilla produce spawned on harvest
        public int BaseYieldMin = 1, BaseYieldMax = 1;
        public string[] StageVisuals;   // vanilla prefabs the visual clones are made from, one per stage
        public string[] WildSources;    // vanilla items that cut into this crop's seeds
        public HarvestKind Harvest;     // harvest = hand | plant | ground (default: hand for regrowing crops, else plant)
        public ProduceAt ProduceAt;     // produce_at = top | roots (hangs under the plant: potatoes) | ground (pumpkins)
        public bool ProduceOnRoots { get { return ProduceAt == ProduceAt.Roots; } }
        public float ProduceSpread = 1f; // produce_spread = how far out from the plant's middle its produce sits (1: the layout's own)
        public float ProduceLift;        // produce_lift = metres the produce sits higher on its plant than the layout's own
        public V3 ProduceTurn;          // produce_turn = x, y, z degrees each produce is turned on its plant (carrots stand up)
        public string RipePrefab;       // ripe = a game prefab that stands in the plot once ripe and is cut down to harvest (the big cave mushroom: the mines' own)
        public string BushPrefab;       // bush = the game's fruit tree or bush it grows on (harvest = bush; none: its own plant)
        public float BushScale = 1f;    // bush_scale = how big that is in the plot (the game's are full size trees)
        public float BushScaleUp = -1f; // bush_scale = width x height: how tall it is, if not as the width
        public float BushHeight { get { return BushScaleUp > 0 ? BushScaleUp : BushScale; } }
        public string[] GrindFrom = new string[0]; // grind = what goes in the grinding wheel for one seed each (the smallest whole form: halves, pieces, berries)
        public int CutSeeds;            // cut_seeds = cut whole with a blade, one becomes this many seeds and is used up (blueberries); 0: halves and seeds_per_cut
        public string StewAs;           // stew_as = the game's stew part it stands in for (Potato, Eggplant, Berries...; none: not a stew food)
        public bool SpawnsWild;         // grows wild near players (the mod's new crops), picked by hand for produce and seeds
        public double WildWeight = 1;   // how often it's picked among the wild crops

        public int LastStage { get { return StageSeconds.Length - 1; } }
    }

    // One seed spot of a plot. CropId null = empty.
    public sealed class SpotState
    {
        public string CropId;
        public int Stage;
        public double StageProgress;
    }

    public static class CropGrowth
    {
        // Moves every spot from plot.LastUpdate to now. Crops only grow while the plot has water; a dry plot just
        // pauses. The pitchfork's turned-soil boost lasts until everything planted is ripe.
        public static void Advance(PlotState plot, double now, Func<string, CropDef> crops, Settings s)
        {
            double dt = now - plot.LastUpdate;
            if (dt <= 0) return;
            double wet = Math.Min(dt, Math.Max(0, plot.WaterSecondsLeft));
            plot.WaterSecondsLeft = Math.Max(0, plot.WaterSecondsLeft - wet);
            plot.LastUpdate = now;

            double grow = wet * s.GrowthMultiplier * (plot.Turned ? s.TurnedSoilBoost : 1.0);
            bool any = false, allRipe = true;
            foreach (SpotState sp in plot.Spots)
            {
                if (sp == null || sp.CropId == null) continue;
                CropDef d = crops(sp.CropId);
                if (d == null) continue; // a crop removed from the table: leave it as it is
                any = true;
                if (grow > 0) Grow(sp, d, grow);
                if (!IsHarvestable(sp, d)) allRipe = false;
            }
            if (any && allRipe) plot.Turned = false;
        }

        static void Grow(SpotState sp, CropDef d, double grow)
        {
            if (sp.Stage < 0) sp.Stage = 0;
            while (grow > 0 && sp.Stage < d.LastStage)
            {
                double need = d.StageSeconds[sp.Stage] - sp.StageProgress;
                if (grow >= need)
                {
                    grow -= need;
                    sp.Stage++;
                    sp.StageProgress = 0;
                }
                else
                {
                    sp.StageProgress += grow;
                    grow = 0;
                }
            }
            if (sp.Stage >= d.LastStage) { sp.Stage = d.LastStage; sp.StageProgress = 0; }
        }

        public static bool IsHarvestable(SpotState spot, CropDef def)
        {
            return spot != null && spot.CropId != null && def != null && spot.Stage >= def.LastStage;
        }

        // A harvest: the spot empties (or a regrowing crop goes back to growing) and the plot's water is used up, so
        // the next crop needs watering again.
        public static void Harvested(PlotState plot, SpotState spot, CropDef def)
        {
            AfterHarvest(spot, def);
            plot.WaterSecondsLeft = 0;
        }

        public static void AfterHarvest(SpotState spot, CropDef def)
        {
            if (def != null && def.Regrows)
            {
                spot.Stage = Math.Min(def.RegrowStage, def.LastStage);
                spot.StageProgress = 0;
                return;
            }
            spot.CropId = null;
            spot.Stage = 0;
            spot.StageProgress = 0;
        }

        // 0-1 progress of the whole crop, for status messages.
        public static double Fraction(SpotState spot, CropDef def)
        {
            if (spot.CropId == null || def == null) return 0;
            double total = 0, done = 0;
            for (int i = 0; i < def.LastStage; i++)
            {
                total += def.StageSeconds[i];
                if (i < spot.Stage) done += def.StageSeconds[i];
                else if (i == spot.Stage) done += spot.StageProgress;
            }
            return total <= 0 ? 1 : Math.Min(1, done / total);
        }
    }
}
