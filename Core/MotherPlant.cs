using System;
using System.Collections.Generic;

namespace CheetosFarming
{
    // A crop harvested as one plant (harvest = plant) or one that stays where it grows (harvest = bush): this is where
    // the plant holds its produce, in the plant's frame (its base on the ground at the origin, y up).
    public static class MotherPlant
    {
        public const int Count = 8;   // the most produce one plant holds
        public const int GroundCount = 3; // the most a vine holds lying round it (pumpkins)

        // Corn: the cobs grow just under the leaves that leave the stalk in the cob band, pointing out along them
        // (plant_corn: leaves at about 50, -90 and 120 degrees), as heights up the plant.
        static readonly float[] CornAngles = { 50f, -90f, 120f };
        static readonly float[] CornHeights = { 0.53f, 0.42f, 0.47f };
        public const float CornLean = 35f, CobHalf = 0.12f, StalkRadius = 0.02f;

        // The most produce each layout holds.
        public static int MostAt(ProduceAt at)
        {
            switch (at)
            {
                case ProduceAt.Ground: return GroundCount;
                case ProduceAt.Centre: return 1;
                case ProduceAt.Crown: return 3;
                case ProduceAt.Side: return CornAngles.Length;
                case ProduceAt.Clump: return 5;
                case ProduceAt.Cluster: return 5;
                default: return Count;
            }
        }

        // Root crops hang under the plant, clear of the hand holding it (as the game's potatoes do); the others sit up
        // the stalk, below its top. The first spots are the ones used first.
        public static List<V3> Spots(ProduceAt at, float height)
        {
            var list = new List<V3>();
            switch (at)
            {
                case ProduceAt.Centre:
                    list.Add(new V3(0f, 0.15f, 0f));
                    return list;
                case ProduceAt.Ground:
                    // Pumpkins lie on the ground round the vine's base, in the gaps its leaves leave (30, 150 and 270
                    // degrees), far enough out not to overlap the stem.
                    for (int i = 0; i < GroundCount; i++)
                    {
                        double a = i * 2 * Math.PI / GroundCount + Math.PI / 6;
                        list.Add(new V3((float)Math.Cos(a) * 0.46f, 0.2f, (float)Math.Sin(a) * 0.46f));
                    }
                    return list;
                case ProduceAt.Crown:
                    // Wheat: the sheaves stand at the tops of the stalks as the plant's ears, leaning out a little.
                    for (int i = 0; i < 3; i++)
                    {
                        double a = (90 + 120 * i) * Math.PI / 180;
                        list.Add(new V3((float)Math.Cos(a) * 0.035f, height - 0.12f, (float)Math.Sin(a) * 0.035f));
                    }
                    return list;
                case ProduceAt.Side:
                    // Corn: each cob's foot on the stalk, the cob pointing up and out along its leaf.
                    for (int i = 0; i < CornAngles.Length; i++)
                    {
                        double a = CornAngles[i] * Math.PI / 180, lean = CornLean * Math.PI / 180;
                        float r = StalkRadius + CobHalf * (float)Math.Sin(lean);
                        float y = height * CornHeights[i] + CobHalf * (float)Math.Cos(lean);
                        list.Add(new V3((float)Math.Cos(a) * r, y, (float)Math.Sin(a) * r));
                    }
                    return list;
                case ProduceAt.Clump:
                    // Mushrooms: spread round the edge of their clump (two first on opposite sides), leaning out so their
                    // caps (about 0.12 m across) don't touch, the middle last.
                    foreach (double deg in new[] { 0.0, 180, 90, 270 })
                    {
                        double a = deg * Math.PI / 180;
                        list.Add(new V3((float)Math.Cos(a) * 0.11f, height - 0.02f, (float)Math.Sin(a) * 0.11f));
                    }
                    list.Add(new V3(0f, height, 0f));
                    return list;
                case ProduceAt.Cluster:
                    // Cabbage: one head in the middle of the leaves, the rest round it, nestled in the leaves.
                    list.Add(new V3(0f, 0.15f, 0f));
                    foreach (double deg in new[] { 45.0, 225, 135, 315 })
                    {
                        double a = deg * Math.PI / 180;
                        list.Add(new V3((float)Math.Cos(a) * 0.21f, 0.09f, (float)Math.Sin(a) * 0.21f));
                    }
                    return list;
            }
            bool roots = at == ProduceAt.Roots;
            for (int i = 0; i < Count; i++)
            {
                double a = i * 2.39996;            // golden angle: evenly round the stalk
                float ring = i % 2 == 0 ? 0.07f : 0.1f;
                float y = roots ? -0.12f - 0.16f * i / (Count - 1) : height * (0.4f + 0.45f * i / (Count - 1));
                list.Add(new V3((float)Math.Cos(a) * ring, y, (float)Math.Sin(a) * ring));
            }
            return list;
        }

        // The layout's spots pulled in (or pushed out) round the plant's middle by produce_spread, and raised by
        // produce_lift.
        public static List<V3> Spots(CropDef d, float height)
        {
            var list = Spots(d.ProduceAt, height);
            if (d.ProduceSpread == 1f && d.ProduceLift == 0f) return list;
            return list.ConvertAll(v => new V3(v.X * d.ProduceSpread, v.Y + d.ProduceLift, v.Z * d.ProduceSpread));
        }

        // How far each spot's produce leans out from the plant's middle, in degrees (0: it stands as it is).
        public static float Lean(ProduceAt at, V3 spot)
        {
            bool middle = Math.Abs(spot.X) < 1e-4f && Math.Abs(spot.Z) < 1e-4f;
            switch (at)
            {
                case ProduceAt.Crown: return 12f;
                case ProduceAt.Side: return CornLean;
                case ProduceAt.Clump: return middle ? 0f : 30f;
                case ProduceAt.Cluster: return middle ? 0f : 25f;
                default: return 0f;
            }
        }

        // How much produce a plant holds for this much yield times yield_multiplier: at least 1, at most a spot each.
        public static int CountFor(int yield, double multiplier)
        {
            return CountFor(yield, multiplier, ProduceAt.Top);
        }

        public static int CountFor(int yield, double multiplier, ProduceAt at)
        {
            return Math.Max(1, Math.Min(MostAt(at), (int)Math.Floor(yield * multiplier)));
        }
    }
}
