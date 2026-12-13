using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Alta.Inventory;
using Alta.Networking;
using Alta.Pages;
using HarmonyLib;
using UnityEngine;

namespace CheetosFarming
{
    // The kitchen's guide book, made like the game's own: a book on a lectern (the game's Lectern, which keeps its
    // book), its pages drawn in the game's recipe-page style (the same frame, the station in the corner, the dish in
    // the middle, what goes in around it with tally marks for how many). The pictures are ink drawings of the mod's
    // things (Models\glyph_*.png) beside the game's own (water bucket, coal, flint, apples, meat ...); the mod's items
    // use their drawings as their glyphs too.
    //   page 1: how the kitchen goes together (grain -> grinding wheel -> flour -> bowl -> dough -> oven -> bread)
    //   then every recipe, grinding wheel first, then the mixing bowl, then the oven.
    public static class GuideBook
    {
        // Our glyphs, pages and the book's page collection are the game's kinds of things, under our own ids. The game
        // sends these ids to players' games in 16 bits (SerializeHashed), so they must be below 65536 (bigger ones
        // arrived cut short, naming nothing: a blank cover and blank pages). Each kind has its own table.
        const uint GlyphIds = Ids.BookGlyphs, PageIds = Ids.BookPages, CollectionId = Ids.BookCollection;

        static readonly Dictionary<string, Glyph> Ours = new Dictionary<string, Glyph>();
        public static PageCollection Collection { get; private set; }
        public static readonly List<string> Report = new List<string>();

        // What each of the mod's items is drawn as.
        static readonly Dictionary<string, string> ItemGlyphs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "Wheat", "wheat" }, { "Corn", "corn" }, { "Strawberry", "strawberry" }, { "Cabbage", "cabbage" },
            { "Flour", "flour" }, { "Cornmeal", "cornmeal" },
            { "Bread Dough", "bread_dough" }, { "Bread", "bread" }, { "Corn Batter", "corn_batter" }, { "Cornbread", "cornbread" },
            { "Raw Strawberry Pie", "pie_raw" }, { "Raw Apple Pie", "pie_raw" }, { "Strawberry Pie", "pie" }, { "Apple Pie", "pie" },
            { "Raw Meat Pie", "pie_closed_raw" }, { "Raw Vegetable Pie", "pie_closed_raw" }, { "Meat Pie", "pie_closed" }, { "Vegetable Pie", "pie_closed" },
            { "Glow Bun Dough", "glow_bun_dough" }, { "Glow Bun", "glow_bun" },
            { "Raw Berry Pie", "pie_raw" }, { "Raw Pumpkin Pie", "pie_raw" }, { "Raw Sweet Pie", "pie_raw" },
            { "Berry Pie", "pie" }, { "Pumpkin Pie", "pie" }, { "Sweet Pie", "pie" },
            { "Raw Poultry Pie", "pie_closed_raw" }, { "Raw Mushroom Pie", "pie_closed_raw" }, { "Poultry Pie", "pie_closed" }, { "Mushroom Pie", "pie_closed" },
            { "Bread Slice", "bread_slice" }, { "Lettuce Leaf", "lettuce" }, { "Raw Meat Slice", "meat_slice" }, { "Cooked Meat Slice", "meat_slice" },
            { "Open Meat Sandwich", "sandwich" }, { "Open Garden Sandwich", "sandwich" }, { "Open Club Sandwich", "sandwich" },
            { "Meat Sandwich", "sandwich" }, { "Garden Sandwich", "sandwich" }, { "Club Sandwich", "sandwich" },
            { Ids.WateringCanName, "watering_can" },
            // (The newer slices are drawn as the game's halves they're cut from: their items carry that drawing.)
            { "Open Lettuce Sandwich", "sandwich" }, { "Open Tomato Sandwich", "sandwich" },
            { "Open Strawberry Sandwich", "sandwich" }, { "Open Apple Sandwich", "sandwich" }, { "Open Berry Sandwich", "sandwich" },
            { "Open Pumpkin Sandwich", "sandwich" }, { "Open Poultry Sandwich", "sandwich" }, { "Open Mushroom Sandwich", "sandwich" },
            { "Open Sweet Sandwich", "sandwich" }, { "Strawberry Sandwich", "sandwich" }, { "Apple Sandwich", "sandwich" },
            { "Berry Sandwich", "sandwich" }, { "Pumpkin Sandwich", "sandwich" }, { "Poultry Sandwich", "sandwich" },
            { "Mushroom Sandwich", "sandwich" }, { "Sweet Sandwich", "sandwich" },
        };

        static readonly string[] Drawings =
        {
            "wheat", "corn", "strawberry", "cabbage", "flour", "cornmeal", "bread_dough", "bread", "corn_batter", "cornbread",
            "pie_raw", "pie", "pie_closed_raw", "pie_closed", "glow_bun_dough", "glow_bun", "grinder", "bowl", "oven", "crank",
            "hoe", "pitchfork", "sprout", "plot", "cover", "water",
            // Added later (after the others, so theirs keep their ids).
            "bread_slice", "lettuce", "meat_slice", "sandwich", "watering_can", "knife", "hand",
        };

        public static void Register()
        {
            for (int i = 0; i < Drawings.Length; i++) Ours[Drawings[i]] = MakeGlyph(Drawings[i], GlyphIds + (uint)i);
            // Fish dishes are drawn as the sandwich and the lattice pie.
            foreach (FishKind f in FishDishes.Kinds)
            {
                ItemGlyphs[f.OpenSandwich] = "sandwich"; ItemGlyphs[f.Sandwich] = "sandwich";
                ItemGlyphs[f.RawPie] = "pie_raw"; ItemGlyphs[f.Pie] = "pie";
            }
            foreach (var kv in ItemGlyphs)
            {
                NetworkPrefab p = FarmPrefabs.Named(kv.Key);
                Pickup pk = p != null ? p.GetComponent<Pickup>() : null;
                Glyph g;
                if (pk != null && pk.Item != null && Ours.TryGetValue(kv.Value, out g)) Traverse.Create(pk.Item).Field("glyph").SetValue(g);
            }
            List<Page> pages = Pages();
            for (int i = 0; i < pages.Count; i++) { Registered(pages[i], PageIds + (uint)i); PageHashes.Add(PageIds + (uint)i); }
            var c = ScriptableObject.CreateInstance<PageCollection>();
            c.name = "Cheetos Farming Kitchen Book";
            UnityEngine.Object.DontDestroyOnLoad(c);
            var tc = Traverse.Create(c);
            tc.Field("preferredProvider").SetValue(StaticPageProvider.Instance != null ? StaticPageProvider.Instance.Identifier : 1);
            tc.Field("pageBases").SetValue(pages.Cast<UnityEngine.Object>().ToArray());
            tc.Field("initialPages").SetValue(Enumerable.Range(0, pages.Count).ToArray());
            PageCollection crafting = All<PageCollection>().FirstOrDefault(x => x.name == "Generic Crafting Collection");
            // The crafting book's binding, with a loaf of bread on the cover.
            if (crafting != null && crafting.Flairs != null)
            {
                var mine = (FlairSettings)AccessTools.Method(typeof(object), "MemberwiseClone").Invoke(crafting.Flairs, null);
                Traverse.Create(mine).Field("glyph").SetValue(Ours["cover"]);
                tc.Field("flairs").SetValue(mine);
            }
            Collection = Registered(c, CollectionId);
            Report.Add("kitchen book: " + pages.Count + " pages, " + Ours.Count + " drawings");
        }

        // Server: the game only puts pages into a book once the world has them (crafting books fill in as recipes are
        // found), so a new book showed 0/17 and no pages. The kitchen's pages are the world's from the start.
        static readonly List<uint> PageHashes = new List<uint>();
        public static void UnlockPages()
        {
            GlobalPagesManager g = GlobalPagesManager.Instance;
            if (!Main.IsServer || g == null || StaticPageProvider.Instance == null || PageHashes.Count == 0) return;
            int provider = StaticPageProvider.Instance.Identifier;
            var have = new HashSet<long>();
            foreach (var p in g.AddedPages) have.Add(((long)p.Item1 << 32) | p.Item2);
            int added = 0;
            foreach (uint h in PageHashes)
                if (!have.Contains(((long)provider << 32) | h)) { g.AddPage(provider, h); added++; }
            if (added > 0) Main.Log.Msg("kitchen book: " + added + " pages added to the world");
        }

        // ---- the game's registries ----

        static IEnumerable<T> All<T>() where T : Alta.HashedGeneralValue<T>
        {
            IDictionary d = Table<T>();
            return d != null ? d.Values.OfType<T>() : Enumerable.Empty<T>();
        }

        static IDictionary Table<T>() where T : Alta.HashedGeneralValue<T>
        {
            MethodInfo check = typeof(Alta.HashedGeneralValue<T>).GetMethod("CheckItems", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            if (check != null) check.Invoke(null, null);
            return Traverse.Create(typeof(Alta.HashedGeneralValue<T>)).Field("items").GetValue() as IDictionary;
        }

        public static T Registered<T>(T v, uint hash) where T : Alta.HashedGeneralValue<T>
        {
            IDictionary d = Table<T>();
            if (d == null) throw new Exception("no table of " + typeof(T).Name);
            if (d.Contains(hash) && d[hash] != (object)v) throw new Exception(typeof(T).Name + " id " + hash + " is taken by " + d[hash]);
            Traverse.Create(v).Field("hash").SetValue(unchecked((int)hash));
            d[hash] = v;
            return v;
        }

        static Glyph MakeGlyph(string name, uint hash)
        {
            var g = ScriptableObject.CreateInstance<Glyph>();
            g.name = "Glyph_Cheetos_" + name;
            UnityEngine.Object.DontDestroyOnLoad(g);
            if (!Main.IsServer)
            {
                Texture2D t = Models.Texture("glyph_" + name + ".png");
                Sprite s = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f);
                s.name = g.name;
                UnityEngine.Object.DontDestroyOnLoad(s);
                Traverse.Create(g).Field("sprite").SetValue(s);
            }
            return Registered(g, hash);
        }

        static Glyph Vanilla(string glyphName) { return All<Glyph>().FirstOrDefault(x => x.name == glyphName); }

        // A thing's picture: one of ours, or the game's item's.
        // One of our drawings by name (null if there's none).
        public static Glyph Drawing(string name) { Glyph g; return name != null && Ours.TryGetValue(name, out g) ? g : null; }

        static Glyph Of(string item)
        {
            string ours;
            if (ItemGlyphs.TryGetValue(item, out ours)) return Ours[ours];
            IEnumerable<string> group = Book != null ? Book.GroupItems(item) : null;
            string first = group != null ? group.First() : item;
            NetworkPrefab p = FarmPrefabs.Named(first) ?? Compat.FindPrefab(first);
            Pickup pk = p != null ? p.GetComponent<Pickup>() : null;
            Glyph g = pk != null && pk.Item != null ? pk.Item.Glyph : null;
            if (g != null) return g;
            // Things the game drew no picture for: a crop's seeds are a sprout; a mushroom, the brown mushroom's.
            if (Main.Crops != null && Main.Crops.All.Any(d => string.Equals(Ids.SeedName(d), first, StringComparison.OrdinalIgnoreCase))) return Ours["sprout"];
            if (first.IndexOf("Mushroom", StringComparison.OrdinalIgnoreCase) >= 0 && !first.StartsWith("MushroomBrown", StringComparison.OrdinalIgnoreCase)) return Of("MushroomBrown Full Ripe");
            return null;
        }

        // ---- pages ----

        static GenericCraftingRecipePageSettings Settings { get { return Alta.Global.GlobalSettings<GenericCraftingRecipePageSettings>.Instance; } }

        static readonly MethodInfo Segments = typeof(GeneratedPageProvider<Alta.Crafting.GenericCraftingRecipe>).GetMethod("GenerateCircleSegments", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.FlattenHierarchy);

        // The book is drawn from the recipes built into the mod, the same on the server and in players' games (a page's
        // id is its place in the book, so both sides must make the same pages, whatever a server's kitchen.txt says).
        static KitchenBook Book { get { return Main.BuiltInKitchen ?? Main.Kitchen; } }

        // One page, made safely: a page that can't be drawn is left blank (and said in the log) rather than losing the
        // whole book, and with it the kitchen's lectern.
        static void Add(List<Page> pages, string what, Func<Page> make)
        {
            Page p = null;
            try { p = make(); }
            catch (Exception e) { Main.Log.Warning("kitchen book: couldn't draw the page for " + what + ", it's left blank: " + e.Message); }
            if (p == null)
            {
                p = ScriptableObject.CreateInstance<Page>();
                p.name = "Cheetos Farming Kitchen Book " + what;
                UnityEngine.Object.DontDestroyOnLoad(p);
            }
            pages.Add(p);
        }

        static List<Page> Pages()
        {
            var pages = new List<Page>();
            Add(pages, "the overview", Overview);
            foreach (string station in new[] { "grinder", "bowl", "oven" })
                // (Fish dishes have no pages: Town Fishing's slices have no drawings, and a page's id is its place in
                // the book, so pages added in the middle would change the pages of books already in the world.)
                foreach (KitchenRecipe recipe in Book.Recipes.Where(x => x.Station == station && !FishDishes.IsFishDish(x.Makes)))
                {
                    KitchenRecipe r = recipe;
                    string st = station;
                    Add(pages, r.Makes, delegate
                    {
                        // Only what goes in (the station in the corner says where), its marks the least it takes (a batch
                        // can be bigger); water as a drop.
                        var stuff = new List<KeyValuePair<Glyph, int>>();
                        foreach (var n in r.Needs) stuff.Add(new KeyValuePair<Glyph, int>(Of(n.Key), n.Value));
                        if (r.Water) stuff.Add(new KeyValuePair<Glyph, int>(Ours["water"], 1));
                        // What it's made of, small on the edge of what it makes (a strawberry on a strawberry pie).
                        string from = Book.MadeFrom(r.Makes);
                        Glyph hint = from != null ? Of(from) : null;
                        if (hint == Of(r.Makes) || st == "grinder") hint = null;   // the sacks already show their grain
                        return RecipePage(r.Makes, Ours[st], Of(r.Makes), r.Count, stuff, hint);
                    });
                }
            // Cutting (a knife in the corner): the whole thing round the slices, as many marks as it gives.
            foreach (KitchenCut cut in Book.Cuts)
            {
                KitchenCut c = cut;
                Add(pages, c.Makes, delegate
                {
                    string first = c.Items.First();
                    var stuff = new List<KeyValuePair<Glyph, int>> { new KeyValuePair<Glyph, int>(Of(first), 1) };
                    return RecipePage(c.Makes + " (cut " + c.Id + ")", Ours["knife"], Of(c.Makes), c.Count, stuff, Of(first));
                });
            }
            // Sandwiches (a hand in the corner): each finished sandwich with every layer that goes in it.
            foreach (KitchenStack stack in Book.Stacks.Where(x => Book.Dish(x.Makes) != null && !FishDishes.IsFishDish(x.Makes)))
            {
                KitchenStack t = stack;
                Add(pages, t.Makes, delegate
                {
                    var layers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                    Layers(t.Makes, layers, 0);
                    var stuff = layers.Select(kv => new KeyValuePair<Glyph, int>(Of(kv.Key), kv.Value)).ToList();
                    string filling = layers.Keys.FirstOrDefault(k => !k.Equals("Bread Slice", StringComparison.OrdinalIgnoreCase));
                    return RecipePage(t.Makes, Ours["hand"], Of(t.Makes), 1, stuff, filling != null ? Of(filling) : null);
                });
            }
            return pages;
        }

        // Everything a stacked thing is made of, counted (a club sandwich: 2 bread slices, a leaf, a slice of meat).
        static void Layers(string item, Dictionary<string, int> into, int depth)
        {
            KitchenStack t = depth < 8 ? Book.Stacks.FirstOrDefault(x => string.Equals(x.Makes, item, StringComparison.OrdinalIgnoreCase)) : null;
            if (t == null) { int n; into.TryGetValue(item, out n); into[item] = n + 1; return; }
            Layers(t.A, into, depth + 1);
            Layers(t.B, into, depth + 1);
        }

        static PageData Framed(Glyph corner, bool circles = true)
        {
            var d = new PageData(null, null);
            GenericCraftingRecipePageSettings s = Settings;
            if (s == null || s.template == null) return d;
            foreach (Glyph.Positioning g in s.template.Data.Glyphs)
                if (circles || g.Glyph == null || g.Glyph.name != "Glyph_Circle")
                    d.Glyphs.Add(g.Glyph != null && g.Glyph.name == "Glyph_Generic-Crafting" ? new Glyph.Positioning(corner, g.Position, g.Rotation, g.Scale) : g.Copy());
            return d;
        }

        static Page NewPage(string name, PageData d)
        {
            var p = ScriptableObject.CreateInstance<Page>();
            p.name = "Cheetos Kitchen " + name;
            UnityEngine.Object.DontDestroyOnLoad(p);
            Traverse.Create(p).Field("data").SetValue(d);
            Traverse.Create(p).Field("components").SetValue(new Alta.HashedGeneralValue[0]);
            return p;
        }

        static void Marks(PageData d, GlyphPosition at, int count)
        {
            GenericCraftingRecipePageSettings s = Settings;
            if (count > 0 && Segments != null && s != null) Segments.Invoke(null, new object[] { d, at, count, s.circleSegment1Scale, s.circleSegment10Scale });
        }

        // The game's recipe page: what's made in the middle (with how many), what goes in around it.
        static Page RecipePage(string name, Glyph station, Glyph made, int count, List<KeyValuePair<Glyph, int>> stuff, Glyph hint = null)
        {
            PageData d = Framed(station);
            GenericCraftingRecipePageSettings s = Settings;
            if (s != null && made != null)
            {
                Glyph.Positioning at = s.itemPosition.Create(made);
                d.Glyphs.Add(at);
                if (hint != null)
                {
                    // A circle against the lower left of the big one (the page is clear there), holding what it's made of.
                    Vector2 badge = at.Position + new Vector2(-0.33f, -0.1f) * (at.Scale / 2.1f);
                    Glyph circle = Vanilla("Glyph_Circle");
                    if (circle != null) d.Glyphs.Add(new Glyph.Positioning(circle, badge, 0f, at.Scale * 0.66f));
                    d.Glyphs.Add(new Glyph.Positioning(hint, badge, 0f, at.Scale * 0.5f));
                }
                if (count > 1) Marks(d, s.itemPosition, count);
                for (int i = 0; i < stuff.Count && i < s.materialPositions.Length; i++)
                {
                    if (stuff[i].Key == null) continue;
                    d.Glyphs.Add(s.materialPositions[i].Create(stuff[i].Key));
                    Marks(d, s.materialPositions[i], stuff[i].Value);
                }
            }
            return NewPage(name, d);
        }

        // How the kitchen goes together: three rows, each "what goes in -> station -> what comes out".
        static Page Overview()
        {
            PageData d = Framed(Ours["oven"], false);
            Glyph arrow = Vanilla("Glyph_Arrow");
            GenericCraftingRecipePageSettings s = Settings;
            float k = s != null ? s.itemPosition.scale * 0.45f : 0.9f;
            string[][] rows =
            {
                new[] { "wheat", "grinder", "flour" },
                new[] { "flour", "bowl", "bread_dough" },
                new[] { "bread_dough", "oven", "bread" },
            };
            for (int r = 0; r < rows.Length; r++)
            {
                float y = 0.9f - r * 0.3f;
                for (int c = 0; c < 3; c++)
                {
                    float x = 0.16f + c * 0.27f;
                    d.Glyphs.Add(new Glyph.Positioning(Ours[rows[r][c]], new Vector2(x, y), 0f, c == 1 ? k * 1.2f : k));
                    if (c < 2 && arrow != null) d.Glyphs.Add(new Glyph.Positioning(arrow, new Vector2(x + 0.135f, y), 270f, k * 0.5f));
                }
            }
            return NewPage("how it goes together", d);
        }
    }

    // The kitchen's lectern: the game's Lectern, holding the guide book.
    public static partial class FarmPrefabs
    {
        static void KitchenLecternPrefab()
        {
            if (!Free(Ids.KitchenLectern, Ids.KitchenLecternName) || GuideBook.Collection == null) return;
            NetworkPrefab src = Compat.FindPrefab(Ids.LecternBase);
            if (src == null) { Main.Log.Error("no '" + Ids.LecternBase + "', so the kitchen has no book"); return; }
            NetworkPrefab t = Clone(src, Ids.KitchenLecternName, Ids.KitchenLectern);
            BookRestrictor br = t.GetComponent<BookRestrictor>();
            if (br != null) Traverse.Create(br).Field("collection").SetValue(GuideBook.Collection);
            // The lectern's solid shape comes with its look, which the server doesn't have, so its book fell to the
            // floor there: a plate under the book's place and a post, solid everywhere.
            Transform spot = br != null ? Traverse.Create(br).Field("spawnLocation").GetValue<Transform>() : null;
            var solid = new GameObject("Cheetos Solid");
            solid.transform.SetParent(t.transform, false);
            Vector3 top = spot != null ? spot.localPosition : new Vector3(-0.1f, 1.28f, -0.1f);
            // The plate is the lectern's slanted board, just under the book as the lectern lays it down (the book's
            // cover faces its x; its back cover is 3.3 cm below the middle).
            var plate = new GameObject("Plate");
            plate.transform.SetParent(solid.transform, false);
            plate.transform.localPosition = top;
            plate.transform.localRotation = spot != null ? spot.localRotation : Quaternion.Euler(0f, 91.4f, 70.6f);
            var pb = plate.AddComponent<BoxCollider>();
            pb.center = new Vector3(-0.055f, 0f, 0f);
            pb.size = new Vector3(0.04f, 0.55f, 0.7f);
            var post = new GameObject("Post");
            post.transform.SetParent(solid.transform, false);
            int wall = LayerMask.NameToLayer("Wall");
            if (wall >= 0) post.layer = wall;
            var pc = post.AddComponent<BoxCollider>();
            pc.center = new Vector3(top.x, (top.y - 0.15f) / 2, top.z);
            pc.size = new Vector3(0.3f, top.y - 0.15f, 0.3f);
            FixBehaviours(t);
            Publish(Ids.KitchenLectern, t, Ids.LecternBase);
        }
    }
}
