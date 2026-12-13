using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace CheetosFarming
{
    // One kitchen recipe: what goes onto a station and what comes out.
    public sealed class KitchenRecipe
    {
        public string Id;
        public string Station;                                   // grinder, bowl or oven
        public List<KeyValuePair<string, int>> Needs = new List<KeyValuePair<string, int>>(); // group or item name, count
        public bool Water;                                       // bowl recipes: needs water poured in
        public string Makes;                                     // the item it makes
        public int Count = 1;                                    // how many
        public int TotalNeeded { get { return Needs.Sum(n => n.Value); } }
    }

    // Cutting one of these with a blade gives Count of Makes (bread into slices, meat into slices).
    public sealed class KitchenCut
    {
        public string Id;
        public HashSet<string> Items;
        public string Source;    // the first item listed: what one slice's share is worked out from
        public string Makes;
        public int Count = 1;
    }

    // Two things pushed together become Makes (a bread slice and a slice of meat: an open sandwich).
    public sealed class KitchenStack
    {
        public string Id, A, B, Makes;
    }

    // A dish's effect when eaten.
    public sealed class DishDef
    {
        public string Item;      // the dish item's name
        public string Buff;      // the effect's name players see in the README, like "Swift"
        public string Stat;      // the game stat it changes, like "speed" (null for a dish that only heals)
        public bool Multiply;    // true: stat x Value; false: stat + Value
        public float Value;
        public float Heal;       // share of max health it heals at once (0 = none)
        public string Stat2;     // a second stat it changes (the club sandwich: two pies' buffs), or null
        public bool Multiply2;
        public float Value2;
        public string Fish;      // a Town Fishing fish item whose own eating effects the dish gives (FishDishes), or null
        public float Boost = 1f; // ... made this much stronger (strength and how long they last)
    }

    // The kitchen's recipes and dishes, from kitchen.txt:
    //   [group meat]          items = Babu Leg Full Ripe, ...        (a name recipes can use for any of these)
    //   [recipe dough]        station = bowl; needs = Flour; water = yes; makes = Bread Dough
    //   [dish Cornbread]      buff = Swift; stat = speed; multiply = 1.15   (or add = 10)
    //   [dish Bread]          buff = Hearty; heal = 0.5                       (heals half of max health at once)
    //   [cut bread]           items = Bread; makes = Bread Slice; count = 4   (cut with a blade)
    //   [stack open meat]     items = Bread Slice, Cooked Meat Slice; makes = Open Meat Sandwich   (pushed together)
    public sealed class KitchenBook
    {
        readonly Dictionary<string, HashSet<string>> _groups = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
        readonly List<KitchenRecipe> _recipes = new List<KitchenRecipe>();
        readonly Dictionary<string, DishDef> _dishes = new Dictionary<string, DishDef>(StringComparer.OrdinalIgnoreCase);
        readonly List<KitchenCut> _cuts = new List<KitchenCut>();
        readonly List<KitchenStack> _stacks = new List<KitchenStack>();

        public IEnumerable<KitchenRecipe> Recipes { get { return _recipes; } }
        public IEnumerable<DishDef> Dishes { get { return _dishes.Values; } }
        public DishDef Dish(string item) { DishDef d; return item != null && _dishes.TryGetValue(item.Trim(), out d) ? d : null; }

        public IEnumerable<KitchenCut> Cuts { get { return _cuts; } }
        public IEnumerable<KitchenStack> Stacks { get { return _stacks; } }

        // Every item name a recipe, a cut or a stack makes (the mod's own ones become new items).
        public IEnumerable<string> Made { get { return _recipes.Select(r => r.Makes).Concat(_cuts.Select(c => c.Makes)).Concat(_stacks.Select(t => t.Makes)).Distinct(); } }

        // What cutting this item gives (null: it isn't cut by the kitchen's rules).
        public KitchenCut Cut(string item)
        {
            return item == null ? null : _cuts.FirstOrDefault(c => c.Items.Contains(item.Trim()));
        }

        // The cut that makes this slice (null if it isn't one): its source and how many slices it's cut into.
        public KitchenCut SliceOf(string slice)
        {
            return slice == null ? null : _cuts.FirstOrDefault(c => Same(c.Makes, slice.Trim()));
        }

        // What these two pushed together become, either way round (null: nothing). A written rule first; otherwise the
        // sandwich made of the same layers: the same number of bread slices and the same fillings, in any order (two
        // open halves join into one; two open halves of the same filling make that sandwich).
        public string Stack(string a, string b)
        {
            if (a == null || b == null) return null;
            a = a.Trim(); b = b.Trim();
            KitchenStack t = ExactStack(a, b);
            if (t != null) return t.Makes;
            var layers = Layers(a).Concat(Layers(b)).ToList();
            int bread = layers.Count(Bread);
            var fillings = new HashSet<string>(layers.Where(x => !Bread(x)), StringComparer.OrdinalIgnoreCase);
            if (bread < 1 || bread > 2 || fillings.Count == 0) return null;
            bool halves = bread == 2 && IsStackResult(a) && IsStackResult(b);
            string best = null;
            foreach (string made in _stacks.Select(x => x.Makes).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                var mine = Layers(made);
                if (mine.Count(Bread) != bread) continue;
                var mf = new HashSet<string>(mine.Where(x => !Bread(x)), StringComparer.OrdinalIgnoreCase);
                if (!mf.SetEquals(fillings)) continue;
                if (mine.Count == layers.Count) return made;   // the very same layers
                if (best == null && halves) best = made;       // two open halves with the same filling twice
            }
            return best;
        }

        KitchenStack ExactStack(string a, string b)
        {
            return _stacks.FirstOrDefault(x => (Same(x.A, a) && Same(x.B, b)) || (Same(x.A, b) && Same(x.B, a)));
        }

        // Everything a stacked thing is made of (a club sandwich: 2 bread slices, a slice of meat and a leaf); a thing
        // that isn't stacked is its own one layer.
        public List<string> Layers(string item)
        {
            var into = new List<string>();
            AddLayers(item, into, 0);
            return into;
        }

        void AddLayers(string item, List<string> into, int depth)
        {
            KitchenStack t = depth < 8 ? _stacks.FirstOrDefault(x => Same(x.Makes, item)) : null;
            if (t == null) { into.Add(item); return; }
            AddLayers(t.A, into, depth + 1);
            AddLayers(t.B, into, depth + 1);
        }

        static bool Bread(string layer) { return Same(layer, "Bread Slice"); }

        // Is it made by stacking (an open or closed sandwich)?
        public bool IsStackResult(string item) { return item != null && _stacks.Any(x => Same(x.Makes, item.Trim())); }

        // Is this a layer of some sandwich, or a sandwich (so pushing it against things is worth watching)?
        public bool IsStacked(string item)
        {
            if (item == null) return false;
            string n = item.Trim();
            return _stacks.Any(x => Same(x.A, n) || Same(x.B, n) || Same(x.Makes, n));
        }

        static bool Same(string a, string b) { return string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }

        // Does this item count as the need "name" (a group name, or else an exact item name)?
        public bool Fits(string need, string item)
        {
            if (item == null) return false;
            HashSet<string> g;
            if (_groups.TryGetValue(need, out g)) return g.Contains(item.Trim());
            return string.Equals(need, item.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        // The items in a group, or null when the name isn't a group.
        public IEnumerable<string> GroupItems(string name)
        {
            HashSet<string> g;
            return name != null && _groups.TryGetValue(name, out g) ? g : null;
        }

        // What a thing is mostly made of, for its picture in the guide book: the first of its recipe's ingredients that
        // no recipe makes, looking through the ones a recipe makes (bread: its dough, the dough's flour, the flour's
        // wheat). Null if it isn't made by a recipe.
        public string MadeFrom(string item)
        {
            return MadeFrom(item, new HashSet<string>(StringComparer.OrdinalIgnoreCase));
        }

        string MadeFrom(string item, HashSet<string> seen)
        {
            if (item == null || !seen.Add(item)) return null;
            KitchenRecipe r = _recipes.FirstOrDefault(x => string.Equals(x.Makes, item, StringComparison.OrdinalIgnoreCase));
            if (r == null) return null;
            foreach (var n in r.Needs)
                if (!_recipes.Any(x => string.Equals(x.Makes, n.Key, StringComparison.OrdinalIgnoreCase))) return n.Key;
            foreach (var n in r.Needs)
            {
                string deeper = MadeFrom(n.Key, seen);
                if (deeper != null) return deeper;
            }
            return null;
        }

        // Is this item used by any recipe at this station?
        public bool Uses(string station, string item)
        {
            return _recipes.Any(r => r.Station == station && r.Needs.Any(n => Fits(n.Key, item)));
        }

        // The recipe for one item on its own (grinder and oven work on each item by itself).
        public KitchenRecipe Single(string station, string item)
        {
            return _recipes.FirstOrDefault(r => r.Station == station && r.Needs.Count == 1 && r.Needs[0].Value == 1 && !r.Water && Fits(r.Needs[0].Key, item));
        }

        // The best bowl recipe for what's in it: the one using the most ingredients wins. "used" gets the index of
        // each item the recipe takes. Null when nothing fits.
        public KitchenRecipe Match(string station, IList<string> items, bool water, out List<int> used)
        {
            used = null;
            foreach (KitchenRecipe r in _recipes.Where(x => x.Station == station).OrderByDescending(x => x.TotalNeeded).ThenByDescending(x => x.Water))
            {
                if (r.Water && !water) continue;
                var take = new List<int>();
                bool ok = true;
                // Exact-item needs first, then the smallest groups, so a broad group doesn't take an item a narrow need wants.
                foreach (var need in r.Needs.OrderBy(n => GroupSize(n.Key)))
                {
                    int got = 0;
                    for (int i = 0; i < items.Count && got < need.Value; i++)
                    {
                        if (take.Contains(i) || !Fits(need.Key, items[i])) continue;
                        take.Add(i);
                        got++;
                    }
                    if (got < need.Value) { ok = false; break; }
                }
                if (!ok) continue;
                used = take;
                return r;
            }
            return null;
        }

        // The bowl recipe for what's in the mixing bowl's slots (item name and count per slot). "take" says how many of
        // each item the recipe uses; the rest stays in the slots.
        public KitchenRecipe MatchBowl(IList<KeyValuePair<string, int>> docks, bool water, out List<KeyValuePair<string, int>> take)
        {
            take = null;
            var items = new List<string>();
            foreach (var d in docks)
                for (int i = 0; d.Key != null && i < d.Value; i++) items.Add(d.Key);
            List<int> used;
            KitchenRecipe r = Match("bowl", items, water, out used);
            if (r == null) return null;
            take = used.GroupBy(i => items[i]).Select(g => new KeyValuePair<string, int>(g.Key, g.Count())).ToList();
            return r;
        }

        int GroupSize(string need) { HashSet<string> g; return _groups.TryGetValue(need, out g) ? g.Count : 1; }

        public static KitchenBook Parse(string text, List<string> warnings)
        {
            var b = new KitchenBook();
            if (text == null) return b;
            string head = null;
            var f = new Dictionary<string, string>();
            string[] lines = text.Replace("\r", "").Split('\n');
            for (int n = 0; n <= lines.Length; n++)
            {
                string line = n < lines.Length ? lines[n] : "[]";
                int hash = line.IndexOf('#');
                if (hash >= 0) line = line.Substring(0, hash);
                line = line.Trim();
                if (line.Length == 0) continue;
                if (line.StartsWith("[") && line.EndsWith("]"))
                {
                    if (head != null) b.Add(head, f, warnings);
                    head = line.Substring(1, line.Length - 2).Trim();
                    f = new Dictionary<string, string>();
                    continue;
                }
                foreach (string part in line.Split(';'))
                {
                    string p = part.Trim();
                    if (p.Length == 0) continue;
                    int eq = p.IndexOf('=');
                    if (eq <= 0 || head == null) { warnings.Add("kitchen line " + (n + 1) + ": expected [section] or key = value"); continue; }
                    f[p.Substring(0, eq).Trim().ToLowerInvariant()] = p.Substring(eq + 1).Trim();
                }
            }
            b.Check(warnings);
            return b;
        }

        void Add(string head, Dictionary<string, string> f, List<string> warnings)
        {
            int sp = head.IndexOf(' ');
            string kind = sp > 0 ? head.Substring(0, sp).ToLowerInvariant() : head.ToLowerInvariant();
            string name = sp > 0 ? head.Substring(sp + 1).Trim() : "";
            try
            {
                if (name.Length == 0) throw new FormatException("needs a name");
                switch (kind)
                {
                    case "group":
                        _groups[name] = new HashSet<string>(List(Req(f, "items")), StringComparer.OrdinalIgnoreCase);
                        break;
                    case "recipe":
                        var r = new KitchenRecipe { Id = name, Station = Req(f, "station").ToLowerInvariant(), Makes = Req(f, "makes") };
                        if (r.Station != "grinder" && r.Station != "bowl" && r.Station != "oven") throw new FormatException("station must be grinder, bowl or oven");
                        foreach (string need in List(Req(f, "needs")))
                        {
                            int count = 1;
                            string what = need;
                            int x = need.LastIndexOf(" x", StringComparison.OrdinalIgnoreCase);
                            if (x > 0 && int.TryParse(need.Substring(x + 2), NumberStyles.Integer, CultureInfo.InvariantCulture, out count)) what = need.Substring(0, x).Trim();
                            else count = 1;
                            if (count < 1 || count > 9) throw new FormatException("'" + need + "': count must be 1-9");
                            r.Needs.Add(new KeyValuePair<string, int>(what, count));
                        }
                        string w;
                        r.Water = f.TryGetValue("water", out w) && w.ToLowerInvariant() == "yes";
                        string c;
                        if (f.TryGetValue("count", out c) && (!int.TryParse(c, NumberStyles.Integer, CultureInfo.InvariantCulture, out r.Count) || r.Count < 1 || r.Count > 9)) throw new FormatException("count must be 1-9");
                        if (r.Station != "bowl" && (r.Needs.Count != 1 || r.Needs[0].Value != 1 || r.Water)) throw new FormatException("grinder and oven recipes take exactly one item and no water");
                        if (_recipes.Any(o => o.Id == r.Id)) throw new FormatException("listed twice");
                        _recipes.Add(r);
                        break;
                    case "cut":
                        string[] from = List(Req(f, "items"));
                        var cut = new KitchenCut { Id = name, Items = new HashSet<string>(from, StringComparer.OrdinalIgnoreCase), Source = from.Length > 0 ? from[0] : null, Makes = Req(f, "makes") };
                        string cc;
                        if (f.TryGetValue("count", out cc) && (!int.TryParse(cc, NumberStyles.Integer, CultureInfo.InvariantCulture, out cut.Count) || cut.Count < 1 || cut.Count > 9)) throw new FormatException("count must be 1-9");
                        if (_cuts.Any(o => o.Items.Overlaps(cut.Items))) throw new FormatException("an item is cut by another rule already");
                        _cuts.Add(cut);
                        break;
                    case "stack":
                        string[] two = List(Req(f, "items"));
                        if (two.Length != 2) throw new FormatException("a stack is exactly two items");
                        var stk = new KitchenStack { Id = name, A = two[0], B = two[1], Makes = Req(f, "makes") };
                        if (ExactStack(stk.A, stk.B) != null) throw new FormatException("those two are stacked by another rule already");
                        _stacks.Add(stk);
                        break;
                    case "dish":
                        var d = new DishDef { Item = name, Buff = Req(f, "buff") };
                        string m, a, h, st;
                        if (f.TryGetValue("heal", out h)) { d.Heal = Flt(h, "heal"); if (d.Heal <= 0 || d.Heal > 1) throw new FormatException("heal must be above 0 and at most 1 (a share of max health)"); }
                        if (f.TryGetValue("stat", out st) && st.Length > 0)
                        {
                            d.Stat = st;
                            if (f.TryGetValue("multiply", out m)) { d.Multiply = true; d.Value = Flt(m, "multiply"); if (d.Value <= 0) throw new FormatException("multiply must be above 0"); }
                            else if (f.TryGetValue("add", out a)) { d.Multiply = false; d.Value = Flt(a, "add"); }
                            else throw new FormatException("needs multiply = or add =");
                        }
                        string fish, boost;
                        if (f.TryGetValue("fish", out fish) && fish.Length > 0)
                        {
                            d.Fish = fish;
                            if (f.TryGetValue("boost", out boost)) { d.Boost = Flt(boost, "boost"); if (d.Boost <= 0 || d.Boost > 10) throw new FormatException("boost must be above 0 and at most 10"); }
                        }
                        else if (f.ContainsKey("boost")) throw new FormatException("boost goes with fish =");
                        if (d.Stat == null && d.Heal <= 0 && d.Fish == null) throw new FormatException("needs stat =, heal = or fish =");
                        if (f.TryGetValue("stat2", out st) && st.Length > 0)
                        {
                            d.Stat2 = st;
                            if (f.TryGetValue("multiply2", out m)) { d.Multiply2 = true; d.Value2 = Flt(m, "multiply2"); if (d.Value2 <= 0) throw new FormatException("multiply2 must be above 0"); }
                            else if (f.TryGetValue("add2", out a)) { d.Multiply2 = false; d.Value2 = Flt(a, "add2"); }
                            else throw new FormatException("stat2 needs multiply2 = or add2 =");
                        }
                        _dishes[name] = d;
                        break;
                    default:
                        throw new FormatException("unknown section kind '" + kind + "' (group, recipe, cut, stack or dish)");
                }
            }
            catch (FormatException e) { warnings.Add("kitchen [" + head + "] skipped: " + e.Message); }
        }

        // Recipes whose ingredient isn't made anywhere and isn't in a group still work (vanilla items); dishes
        // nobody can make are worth a warning.
        void Check(List<string> warnings)
        {
            foreach (DishDef d in _dishes.Values)
                if (!Made.Any(m => Same(m, d.Item)))
                    warnings.Add("kitchen: dish '" + d.Item + "' isn't made by any recipe, cut or stack");
        }

        static string Req(Dictionary<string, string> f, string key)
        {
            string v;
            if (!f.TryGetValue(key, out v) || v.Length == 0) throw new FormatException("missing " + key);
            return v;
        }

        static string[] List(string v) { return v.Split(',').Select(s => s.Trim()).Where(s => s.Length > 0).ToArray(); }

        static float Flt(string v, string key)
        {
            float d;
            if (!float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out d)) throw new FormatException(key + " '" + v + "' isn't a number");
            return d;
        }
    }
}
