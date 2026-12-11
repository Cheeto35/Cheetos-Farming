using System;

namespace CheetosFarming
{
    // Rules for the town kitchen's machines that don't touch the game.
    public static class KitchenRules
    {
        public const int MaxBatch = 5;   // grinder and oven take up to this many at once
        public const int BowlDocks = 3;  // the mixing bowl's ingredient slots

        // What one slice of a piece cut into "count" is worth of it: the slices add up to the whole piece.
        public static double SliceShare(int count) { return count < 1 ? 1.0 : 1.0 / count; }
        public const float OvenSpeed = 3f; // the oven cooks this many times as fast as a campfire
        public const int OvenHandStacks = 3; // the oven's middle slot holds this many hand stacks of one food

        // Flat foods are held like discs: by the rim, flat in the hand, like the game's gold coin.
        public static bool HeldLikeDisc(string item)
        {
            if (item == null) return false;
            string n = item.Trim();
            return n == "Corn Batter" || n == "Cornbread" || n.EndsWith(" Slice") || n.EndsWith(" Piece") || n.EndsWith(" Leaf") || n.EndsWith(" Sandwich") || n.EndsWith(" Pie");
        }

        // Foods held by their own shape, not the potato's grip they were copied from.
        static readonly string[] ShapeHeld = { "Bread", "Bread Dough", "Glow Bun", "Glow Bun Dough", "Cabbage", "Strawberry" };
        public static bool HeldByShape(string item) { return item != null && System.Array.IndexOf(ShapeHeld, item.Trim()) >= 0; }

        // How a food this size (x, y, z metres) is held: a long one (its longest side half again its next) along
        // that side, sliding over its middle; a round one anywhere round it. The palm sits on its surface.
        public struct FoodGrip { public bool Pole; public int Axis; public float Slide, Offset; }
        public static FoodGrip ShapeGrip(float x, float y, float z)
        {
            float[] s = { x, y, z };
            int a = 0;
            for (int i = 1; i < 3; i++) if (s[i] > s[a]) a = i;
            float second = 0f, rest = 0f;
            for (int i = 0; i < 3; i++) if (i != a) { second = System.Math.Max(second, s[i]); rest += s[i]; }
            System.Func<float, float> palm = r => System.Math.Max(0.02f, System.Math.Min(0.09f, r));
            if (s[a] >= 1.5f * second) return new FoodGrip { Pole = true, Axis = a, Slide = s[a] - second, Offset = palm(rest / 4f) };
            return new FoodGrip { Pole = false, Axis = a, Slide = 0f, Offset = palm((x + y + z) / 6f) };
        }

        // The game's stew parts a crop standing in for "standIn" could be: its list ("<food> Cookable Collection",
        // like Potato's) or a kind of food (Berries, Poultry).
        public static string[] StewIngredientNames(string standIn)
        {
            if (standIn == null || standIn.Trim().Length == 0) return new string[0];
            string n = standIn.Trim();
            return new[] { n + " Cookable Collection", n };
        }

        // Where a flat food is held: 8 grips round its rim (an ellipse its width x by depth z, lying flat, centred),
        // each this far in from the edge (the gold coin's), turned "Turn" degrees round the up axis from the one on +x.
        public const float DiscInset = 0.013f;
        public struct DiscGrip { public V3 At; public float Turn; }
        public static System.Collections.Generic.List<DiscGrip> DiscGrips(float width, float depth)
        {
            var list = new System.Collections.Generic.List<DiscGrip>();
            float rx = System.Math.Max(0f, width / 2 - DiscInset), rz = System.Math.Max(0f, depth / 2 - DiscInset);
            for (int k = 0; k < 8; k++)
            {
                double a = k * System.Math.PI / 4;
                list.Add(new DiscGrip { At = new V3((float)System.Math.Cos(a) * rx, 0f, (float)System.Math.Sin(a) * rz), Turn = k * 45f });
            }
            return list;
        }

        // Whether the server watches hands and pours (planting, watering, filling the mixing bowl): while there are farm
        // plots, an old portable kitchen, or a kitchen hall. A new server has the hall before anyone digs a plot.
        public static bool HandWorkNeeded(int plots, int oldKitchens, int kitchenHalls) { return plots > 0 || oldKitchens > 0 || kitchenHalls > 0; }

        // How many of what's in the oven's middle slot one bake cooks: 5 at a time.
        public static int OvenBake(int inSlot) { return System.Math.Max(0, System.Math.Min(inSlot, MaxBatch)); }

        // How many of one food the oven's middle slot holds: 3 hand stacks of it (a hand stack is the game's stack
        // size), or a batch of 5 of something that comes one at a time.
        public static int OvenHolds(int stackSize) { return stackSize > 1 ? OvenHandStacks * stackSize : MaxBatch; }

        // A slot's count after a reload: the oven's slots keep their whole batch; the others hold up to a batch.
        public static int SavedCount(int saved, bool oven) { return oven ? saved : System.Math.Min(saved, MaxBatch); }

        // How far one second in the oven cooks something the game takes this long to cook on a fire (1 = done).
        public static float OvenStep(float gameSeconds) { return OvenSpeed / System.Math.Max(OvenSpeed, gameSeconds); }

        // A dish takes a little longer to eat than the food it's made like: a quarter more bites (at least one more),
        // each a fifth longer.
        public static int DishBites(int bites) { return bites + System.Math.Max(1, (bites + 3) / 4); }
        public static float DishBiteSeconds(float seconds) { return seconds * 1.2f; }

        // How many of one thing a kitchen slot holds (the grinder's, the mixing bowl's and the oven's alike): 3 hand
        // stacks of it, or a batch of 5 of something that comes one at a time.
        public static int SlotHolds(int stackSize) { return OvenHolds(stackSize); }

        // Grinding the smallest whole form of a plant (a half, a piece, a berry): one seed for each.
        public static int SeedsFromGrinding(int items) { return Math.Max(0, items); }

        // One turn's grinding: one recipe's worth of what's in the slot ("need" of it) into "makes" of the product, if
        // the tray is empty or already holds the product and has room for it. The slot can hold much more; it's worked
        // through a recipe at a time.
        public static bool GrindOnce(string inItem, int inCount, string outItem, int outCount, string product, int need, int makes, int outMax, out int take, out int made)
        {
            take = 0; made = 0;
            if (inItem == null || product == null || need < 1 || inCount < need) return false;
            if (outCount > 0 && outItem != product) return false;
            if (outCount + makes > outMax) return false;
            take = need; made = makes;
            return true;
        }

        // Grinding a batch: everything in the input becomes the product, if the output is empty (or already holds the
        // product) and has room for it all. Nothing happens otherwise, so nothing is lost.
        public static bool GrinderBatch(string inItem, int inCount, string outItem, int outCount, string product, out int made, int outMax = MaxBatch)
        {
            made = 0;
            if (inItem == null || inCount <= 0 || product == null) return false;
            if (outCount > 0 && outItem != product) return false;
            if (outCount + inCount > outMax) return false;
            made = inCount;
            return true;
        }
    }

    // Counts a crank's turning toward one action. Only forward turning counts, so jiggling the handle back and forth
    // does nothing; each full action (degreesPerAction of forward turning) is reported once and the count restarts.
    public sealed class TurnCounter
    {
        readonly float _perAction;
        public float Progress { get; private set; }

        public TurnCounter(float degreesPerAction) { _perAction = degreesPerAction <= 0 ? 360f : degreesPerAction; }

        public bool Add(float deltaDegrees)
        {
            if (deltaDegrees <= 0) return false;
            Progress += deltaDegrees;
            if (Progress < _perAction) return false;
            Progress = 0f;
            return true;
        }
    }

    // Counts digs on each thing (a plot, by its key): the Needed'th dig within Window seconds of the one before is
    // reported once and the count starts over.
    public sealed class DigTally
    {
        readonly int _needed;
        readonly float _window;
        readonly System.Collections.Generic.Dictionary<string, int> _count = new System.Collections.Generic.Dictionary<string, int>();
        readonly System.Collections.Generic.Dictionary<string, float> _last = new System.Collections.Generic.Dictionary<string, float>();

        public DigTally(int needed, float window) { _needed = Math.Max(1, needed); _window = window; }

        public bool Dig(string key, float now)
        {
            if (key == null) return false;
            int n; float last;
            if (!_count.TryGetValue(key, out n) || !_last.TryGetValue(key, out last) || now - last > _window) n = 0;
            n++;
            _last[key] = now;
            if (n < _needed) { _count[key] = n; return false; }
            _count.Remove(key); _last.Remove(key);
            return true;
        }
    }
}
