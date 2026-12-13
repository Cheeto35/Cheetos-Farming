using System;
using System.Collections.Generic;
using System.Linq;
using Alta.Inventory;
using Alta.Networking;
using HarmonyLib;
using UnityEngine;

namespace CheetosFarming
{
    // A new item the mod adds: a copy of a vanilla item with its own id, name, size and color.
    public sealed class NewItem
    {
        public string Name;
        public uint Hash, ItemHash;
        public string Base;      // vanilla prefab it's copied from
        public string ItemFrom;  // vanilla item the new item's details are copied from (the base's own if null)
        public Vector3 Scale = Vector3.one;
        public Color Paint;      // players' games: the item is painted this solid color
        public bool Edible;      // keeps the vanilla food's eating (dishes); false removes it
        public bool Glow;
        public bool Stacks;      // can go in a pouch with others like it (the Pouch's own item details can't)

        public NewItem(string name, uint hash, string bas, Vector3 scale, Color paint, bool edible)
        {
            Name = name; Hash = hash; ItemHash = hash + 100; Base = bas; Scale = scale; Paint = paint; Edible = edible;
        }
    }

    public static partial class FarmPrefabs
    {
        static readonly Vector3 PieShape = new Vector3(1.8f, 0.6f, 1.8f), LoafShape = new Vector3(1.6f, 1.1f, 1.25f),
            SliceShape = new Vector3(1.4f, 0.3f, 1.3f), LeafShape = new Vector3(1.6f, 0.15f, 1.5f), SandwichShape = new Vector3(1.4f, 0.8f, 1.3f);

        // Every new item. Their ids never change (saved worlds hold them). Names match crops.txt and kitchen.txt.
        // Ids skip 52804 (a vanilla prefab) and item 52926 (the vanilla Bow String).
        static readonly NewItem[] FirstItems =
        {
            // Wheat is held like the corn cob (a rod); its item details stay the grass clump's.
            new NewItem("Wheat", 52802, "Eggplant Full Ripe", new Vector3(0.8f, 1.4f, 0.8f), new Color(0.93f, 0.78f, 0.35f), false) { ItemFrom = "Grass Clump" },
            new NewItem("Corn", 52803, "Eggplant Full Ripe", new Vector3(0.8f, 0.8f, 1.3f), new Color(0.98f, 0.82f, 0.2f), true),
            new NewItem("Strawberry", 52808, "Blueberry Full Ripe", Vector3.one * 1.7f, new Color(0.85f, 0.1f, 0.12f), true),
            new NewItem("Cabbage", 52805, "Apple Full Ripe", Vector3.one * 1.35f, new Color(0.55f, 0.8f, 0.4f), true),
            // Sacks are held by the body like a loaf (the pouch's grip took them by the neck); item details stay a pouch's.
            new NewItem("Flour", 52806, "Potato Full Cooked", Vector3.one * 0.6f, new Color(0.96f, 0.94f, 0.88f), false) { ItemFrom = "Pouch", Stacks = true },
            new NewItem("Cornmeal", 52807, "Potato Full Cooked", Vector3.one * 0.6f, new Color(0.96f, 0.84f, 0.4f), false) { ItemFrom = "Pouch", Stacks = true },

            new NewItem("Bread Dough", 52810, "Potato Full Cooked", LoafShape, new Color(0.94f, 0.9f, 0.78f), false),
            new NewItem("Corn Batter", 52811, "pumpkin piece cooked", Vector3.one * 1.6f, new Color(0.96f, 0.9f, 0.55f), false),
            new NewItem("Raw Strawberry Pie", 52812, "Apple Full Cooked", PieShape, new Color(0.93f, 0.8f, 0.75f), false),
            new NewItem("Raw Apple Pie", 52813, "Apple Full Cooked", PieShape, new Color(0.93f, 0.87f, 0.72f), false),
            new NewItem("Raw Meat Pie", 52814, "Apple Full Cooked", PieShape, new Color(0.9f, 0.82f, 0.72f), false),
            new NewItem("Raw Vegetable Pie", 52815, "Apple Full Cooked", PieShape, new Color(0.88f, 0.9f, 0.72f), false),
            new NewItem("Glow Bun Dough", 52816, "Potato Full Cooked", Vector3.one, new Color(0.82f, 0.96f, 0.95f), false),

            new NewItem("Bread", 52820, "Potato Full Cooked", LoafShape, new Color(0.78f, 0.52f, 0.25f), true),
            new NewItem("Cornbread", 52821, "pumpkin piece cooked", Vector3.one * 1.6f, new Color(0.93f, 0.7f, 0.22f), true),
            new NewItem("Strawberry Pie", 52822, "Apple Full Cooked", PieShape, new Color(0.86f, 0.42f, 0.36f), true),
            new NewItem("Apple Pie", 52823, "Apple Full Cooked", PieShape, new Color(0.84f, 0.6f, 0.3f), true),
            new NewItem("Meat Pie", 52824, "Apple Full Cooked", PieShape, new Color(0.6f, 0.38f, 0.2f), true),
            new NewItem("Vegetable Pie", 52825, "Apple Full Cooked", PieShape, new Color(0.66f, 0.62f, 0.3f), true),
            new NewItem("Glow Bun", 52828, "Potato Full Cooked", Vector3.one, new Color(0.45f, 0.95f, 0.9f), true) { Glow = true },

            // Slices (cut with a blade), sandwiches (stacked by hand) and a pie for every kind of food.
            new NewItem("Bread Slice", Ids.BreadSlice, "Potato Full Cooked", SliceShape, new Color(0.92f, 0.82f, 0.62f), true),
            new NewItem("Lettuce Leaf", Ids.LettuceLeaf, "Onion Full Ripe", LeafShape, new Color(0.47f, 0.73f, 0.27f), true) { ItemHash = Ids.LettuceLeafItem },
            new NewItem("Raw Meat Slice", Ids.RawMeatSlice, "Dais Meat Half Ripe", SliceShape, new Color(0.8f, 0.37f, 0.37f), true),
            new NewItem("Cooked Meat Slice", Ids.CookedMeatSlice, "Dais Meat Half Cooked", SliceShape, new Color(0.55f, 0.31f, 0.18f), true),
            new NewItem("Open Meat Sandwich", Ids.OpenMeatSandwich, "Potato Full Cooked", SandwichShape, new Color(0.85f, 0.7f, 0.5f), false),
            new NewItem("Open Garden Sandwich", Ids.OpenGardenSandwich, "Potato Full Cooked", SandwichShape, new Color(0.75f, 0.8f, 0.5f), false),
            new NewItem("Open Club Sandwich", Ids.OpenClubSandwich, "Potato Full Cooked", SandwichShape, new Color(0.8f, 0.75f, 0.5f), false),
            new NewItem("Meat Sandwich", Ids.MeatSandwich, "Potato Full Cooked", SandwichShape, new Color(0.85f, 0.65f, 0.42f), true),
            new NewItem("Garden Sandwich", Ids.GardenSandwich, "Potato Full Cooked", SandwichShape, new Color(0.8f, 0.78f, 0.45f), true),
            new NewItem("Club Sandwich", Ids.ClubSandwich, "Potato Full Cooked", SandwichShape, new Color(0.82f, 0.7f, 0.42f), true),
            new NewItem("Raw Berry Pie", Ids.RawBerryPie, "Apple Full Cooked", PieShape, new Color(0.82f, 0.8f, 0.85f), false),
            new NewItem("Raw Pumpkin Pie", Ids.RawPumpkinPie, "Apple Full Cooked", PieShape, new Color(0.93f, 0.8f, 0.6f), false),
            new NewItem("Raw Poultry Pie", Ids.RawPoultryPie, "Apple Full Cooked", PieShape, new Color(0.93f, 0.86f, 0.72f), false),
            new NewItem("Raw Mushroom Pie", Ids.RawMushroomPie, "Apple Full Cooked", PieShape, new Color(0.86f, 0.83f, 0.76f), false),
            new NewItem("Raw Sweet Pie", Ids.RawSweetPie, "Apple Full Cooked", PieShape, new Color(0.95f, 0.82f, 0.86f), false),
            new NewItem("Berry Pie", Ids.BerryPie, "Apple Full Cooked", PieShape, new Color(0.35f, 0.3f, 0.6f), true),
            new NewItem("Pumpkin Pie", Ids.PumpkinPie, "Apple Full Cooked", PieShape, new Color(0.85f, 0.48f, 0.18f), true),
            new NewItem("Poultry Pie", Ids.PoultryPie, "Apple Full Cooked", PieShape, new Color(0.78f, 0.6f, 0.32f), true),
            new NewItem("Mushroom Pie", Ids.MushroomPie, "Apple Full Cooked", PieShape, new Color(0.55f, 0.47f, 0.38f), true),
            new NewItem("Sweet Pie", Ids.SweetPie, "Apple Full Cooked", PieShape, new Color(0.9f, 0.5f, 0.68f), true),

            // Slices cut from the game's halves (each eaten for its share of the half), a sandwich for every
            // pie, and the open lettuce and tomato sandwiches the garden one is built from.
            new NewItem("Apple Slice", Ids.AppleSlice, "Apple Half Ripe", SliceShape, new Color(0.92f, 0.85f, 0.6f), true),
            new NewItem("Tomato Slice", Ids.TomatoSlice, "Tomato Half Ripe", SliceShape, new Color(0.85f, 0.22f, 0.18f), true),
            new NewItem("Mushroom Slice", Ids.MushroomSlice, "MushroomBrown Half Ripe", SliceShape, new Color(0.75f, 0.63f, 0.47f), true),
            new NewItem("Pumpkin Slice", Ids.PumpkinSlice, "pumpkin piece ripe", SliceShape, new Color(0.9f, 0.5f, 0.16f), true),
            new NewItem("Strawberry Slice", Ids.StrawberrySlice, "Tomato Half Ripe", SliceShape, new Color(0.88f, 0.24f, 0.31f), true),
            new NewItem("Chocolate Piece", Ids.ChocolatePiece, "Chocolate Easter Egg", SliceShape, new Color(0.43f, 0.25f, 0.14f), true),
            new NewItem("Raw Poultry Slice", Ids.RawPoultrySlice, "SpriggullDrumstick Half Ripe", SliceShape, new Color(0.92f, 0.72f, 0.65f), true),
            new NewItem("Cooked Poultry Slice", Ids.CookedPoultrySlice, "SpriggullDrumstick Half Cooked", SliceShape, new Color(0.78f, 0.57f, 0.3f), true),
            new NewItem("Open Strawberry Sandwich", Ids.OpenStrawberrySandwich, "Potato Full Cooked", SandwichShape, new Color(0.88f, 0.55f, 0.5f), false),
            new NewItem("Open Apple Sandwich", Ids.OpenAppleSandwich, "Potato Full Cooked", SandwichShape, new Color(0.9f, 0.82f, 0.58f), false),
            new NewItem("Open Berry Sandwich", Ids.OpenBerrySandwich, "Potato Full Cooked", SandwichShape, new Color(0.6f, 0.55f, 0.7f), false),
            new NewItem("Open Pumpkin Sandwich", Ids.OpenPumpkinSandwich, "Potato Full Cooked", SandwichShape, new Color(0.9f, 0.62f, 0.35f), false),
            new NewItem("Open Poultry Sandwich", Ids.OpenPoultrySandwich, "Potato Full Cooked", SandwichShape, new Color(0.82f, 0.65f, 0.42f), false),
            new NewItem("Open Mushroom Sandwich", Ids.OpenMushroomSandwich, "Potato Full Cooked", SandwichShape, new Color(0.78f, 0.68f, 0.52f), false),
            new NewItem("Open Sweet Sandwich", Ids.OpenSweetSandwich, "Potato Full Cooked", SandwichShape, new Color(0.62f, 0.45f, 0.33f), false),
            new NewItem("Open Lettuce Sandwich", Ids.OpenLettuceSandwich, "Potato Full Cooked", SandwichShape, new Color(0.75f, 0.8f, 0.5f), false),
            new NewItem("Open Tomato Sandwich", Ids.OpenTomatoSandwich, "Potato Full Cooked", SandwichShape, new Color(0.88f, 0.5f, 0.4f), false) { ItemHash = Ids.OpenTomatoSandwichItem },
            new NewItem("Strawberry Sandwich", Ids.StrawberrySandwich, "Potato Full Cooked", SandwichShape, new Color(0.88f, 0.6f, 0.5f), true),
            new NewItem("Apple Sandwich", Ids.AppleSandwich, "Potato Full Cooked", SandwichShape, new Color(0.9f, 0.82f, 0.58f), true),
            new NewItem("Berry Sandwich", Ids.BerrySandwich, "Potato Full Cooked", SandwichShape, new Color(0.62f, 0.56f, 0.7f), true),
            new NewItem("Pumpkin Sandwich", Ids.PumpkinSandwich, "Potato Full Cooked", SandwichShape, new Color(0.9f, 0.64f, 0.38f), true),
            new NewItem("Poultry Sandwich", Ids.PoultrySandwich, "Potato Full Cooked", SandwichShape, new Color(0.82f, 0.66f, 0.44f), true),
            new NewItem("Mushroom Sandwich", Ids.MushroomSandwich, "Potato Full Cooked", SandwichShape, new Color(0.78f, 0.69f, 0.54f), true),
            new NewItem("Sweet Sandwich", Ids.SweetSandwich, "Potato Full Cooked", SandwichShape, new Color(0.62f, 0.46f, 0.34f), true),
        };

        public static readonly NewItem[] Items = FirstItems.Concat(FishItems()).ToArray();

        // Fish sandwiches and pies (FishDishes): made like the poultry sandwich and the lattice pies, painted with each
        // fish's colours (ArtTable). They're always there, with or without the Town Fishing mod, so saved ones load.
        static IEnumerable<NewItem> FishItems()
        {
            for (int k = 0; k < FishDishes.Kinds.Length; k++)
            {
                FishKind f = FishDishes.Kinds[k];
                // Painted (when there's no model) the cooked fish's tan, with a touch of its skin colour.
                Color c = Color.Lerp(new Color(0.9f, 0.68f, 0.45f), new Color(f.Skin[0], f.Skin[1], f.Skin[2]), 0.25f);
                yield return new NewItem(f.OpenSandwich, Ids.FishDish(k, 0), "Potato Full Cooked", SandwichShape, c, false);
                yield return new NewItem(f.Sandwich, Ids.FishDish(k, 1), "Potato Full Cooked", SandwichShape, c, true);
                yield return new NewItem(f.RawPie, Ids.FishDish(k, 2), "Apple Full Cooked", PieShape, Color.Lerp(c, Color.white, 0.4f), false);
                yield return new NewItem(f.Pie, Ids.FishDish(k, 3), "Apple Full Cooked", PieShape, c * 0.85f, true);
            }
        }

        static readonly Dictionary<string, NetworkPrefab> ByName = new Dictionary<string, NetworkPrefab>(StringComparer.OrdinalIgnoreCase);

        // One of the mod's own items by name (null if it isn't one).
        public static NetworkPrefab Named(string name) { NetworkPrefab p; return name != null && ByName.TryGetValue(name.Trim(), out p) ? p : null; }

        public static bool IsKitchenKit(NetworkEntity e) { return e != null && e.Prefab != null && e.Prefab.Hash == Ids.KitchenKit; }

        // Vanilla parts that would turn the copy back into vanilla things (cooking, halving, docking, disposing).
        static readonly HashSet<string> ItemKeeps = new HashSet<string>
        {
            "Transform", "MeshFilter", "MeshRenderer", "SkinnedMeshRenderer", "LODGroup", "NetworkEntity", "NetworkPrefab",
            "NetworkRigidbody", "Rigidbody", "ChunkDetector", "Pickup", "PickupDecay", "EdibleObject", "InteractableEvents",
            "BoxCollider", "SphereCollider", "CapsuleCollider", "MeshCollider", "CenterOfMass",
        };

        static void NewItemPrefab(NewItem it)
        {
            if (!Free(it.Hash, it.Name)) return;
            NetworkPrefab src = Compat.FindPrefab(it.Base);
            NetworkPrefab itemSrc = it.ItemFrom != null ? Compat.FindPrefab(it.ItemFrom) : src;
            Pickup sp = itemSrc != null ? itemSrc.GetComponent<Pickup>() : null;
            if (src == null || src.GetComponent<Pickup>() == null || sp == null || sp.Item == null) { Main.Log.Error("no '" + it.Base + "' item, so there's no " + it.Name); return; }
            Item item = Compat.CloneItem(sp.Item, it.ItemHash, it.Name, it.Hash, Report);
            if (item == null) return;
            if (it.Stacks) { Traverse.Create(item).Field("isStackable").SetValue(true); Traverse.Create(item).Field("isStackableWhenCrafted").SetValue(true); }
            NetworkPrefab t = Clone(src, it.Name, it.Hash);
            Compat.SetPickupItem(t.GetComponent<Pickup>(), item);
            // What the oven bakes keeps the game's cooking part (its heat point and Cookable): the oven's heat cooks
            // it the game's way, into its dish (LinkOvenRecipes).
            bool bakes = Main.Kitchen != null && Main.Kitchen.Single("oven", it.Name) != null;
            // What the kitchen cuts up (bread, cabbage) keeps the game's cut detection (the part that splits a vegetable
            // when a blade hits it); Cutting.cs makes the slices instead of the vegetable's halves.
            bool cuts = Main.Kitchen != null && Main.Kitchen.Cut(it.Name) != null;
            // A crop that goes in the game's stews (stew_as) keeps the game's cooking part too: the pot only takes
            // food that has one. It doesn't cook on a fire (it would turn into the food it was copied from).
            CropDef crop = Main.BuiltInCrops != null ? Main.BuiltInCrops.BySource(it.Name) : null;
            string stewAs = crop != null ? crop.StewAs : null;
            if (stewAs != null) bakes = true;
            KeepOnly(t, c =>
            {
                string n = c.GetType().Name;
                if (bakes && c.transform != t.transform && c.transform.name == "Cooking") return true;
                if (cuts && (n == "ImpactDetector" || n == "ImpactHitTrigger")) return true;
                if (n == "EdibleObject" && !it.Edible) return false;
                if ((n == "NetworkEntity" || n == "NetworkPrefab") && c.gameObject != t.gameObject) return false;
                return ItemKeeps.Contains(n);
            });
            ItemArt art = ArtTable.ForItem(it.Name);
            bool model = HasArt(art);
            PouchArt pouchArt = ArtTable.ForPouch(it.Name);
            if (pouchArt != null && PouchBody(t, pouchArt)) model = true;
            else if (model) ModelBody(t, art); else ScaleBody(t, it.Scale);
            // Flat foods are held like discs, the way the game's gold coin is: by the rim, flat in the hand.
            Pickup held = t.GetComponent<Pickup>();
            if (held != null && KitchenRules.HeldLikeDisc(it.Name)) DiscGrip(held, t);
            else if (held != null && KitchenRules.HeldByShape(it.Name)) ShapeGrip(held, t);
            if (stewAs != null) StewPart(t, item, stewAs);
            // Some bases (pulled leaves) hang still until grabbed; the new items fall and rest like any item.
            Rigidbody rb = t.GetComponent<Rigidbody>();
            if (rb != null) { rb.isKinematic = false; rb.useGravity = true; }
            if (it.Edible) EatingLooks(t, it.Name);
            KitchenCut slice = it.Edible && Main.Kitchen != null ? Main.Kitchen.SliceOf(it.Name) : null;
            if (slice != null) SliceFood(t, slice);
            if (it.Edible && Main.Kitchen != null && Main.Kitchen.Dish(it.Name) != null)
            {
                t.gameObject.AddComponent<DishMarker>();
                // A dish fills hunger its own way (Dishes.Eat), not with the vanilla food's effects.
                foreach (EdibleObject e in t.GetComponentsInChildren<EdibleObject>(true))
                {
                    Traverse.Create(e).Field("consumptionEffects").SetValue(Array.CreateInstance(Traverse.Create(e).Field("consumptionEffects").GetValue().GetType().GetElementType(), 0));
                    // A dish takes a little longer to eat than the food it's made like.
                    var bites = Traverse.Create(e).Field("biteEffects");
                    object be = bites.GetValue();
                    if (be != null)
                    {
                        var tb = Traverse.Create(be);
                        tb.Field("numberOfBites").SetValue(KitchenRules.DishBites(tb.Field("numberOfBites").GetValue<int>()));
                        tb.Field("biteDuration").SetValue(KitchenRules.DishBiteSeconds(tb.Field("biteDuration").GetValue<float>()));
                        bites.SetValue(be); // (in case it's a struct)
                    }
                }
            }
            if (!Main.IsServer && !model) Paint(t, it.Paint, it.Glow);
            Publish(it.Hash, t, it.Base);
            ByName[it.Name] = t;
        }

        // The gold coin is a disc with 4 grips just inside its rim (lying in its x-y plane); the one on +x holds the
        // hand turned (90, 0, 0). Laid flat (its z up, a turn of -90 round x) that grip is the food's own turn, so a
        // flat food gets 8 grips round its rim (KitchenRules.DiscGrips), each that one turned round the up axis to
        // its place. The rest of each grip (thumb, left hand flipped) is the coin's.
        static void DiscGrip(Pickup held, NetworkPrefab t)
        {
            NetworkPrefab coin = Compat.FindPrefab("GoldCoin");
            Pickup cp = coin != null ? coin.GetComponent<Pickup>() : null;
            GrabPoint[] theirs = cp != null ? cp.GrabPoints : null;
            if (theirs == null || theirs.Length == 0) { Main.Log.Warning("no gold coin grip to copy, so " + t.name + " keeps its grip"); return; }
            Bounds b;
            if (!SolidBounds(t, out b)) { Main.Log.Warning(t.name + " has no box to grip round"); return; }
            var clone = AccessTools.Method(typeof(object), "MemberwiseClone");
            var grips = KitchenRules.DiscGrips(b.size.x, b.size.z);
            var points = new GrabPoint[grips.Count];
            for (int k = 0; k < grips.Count; k++)
            {
                var g = (GrabPoint)clone.Invoke(theirs[0], null);
                var tg = Traverse.Create(g);
                tg.Field("transform").SetValue(null);
                tg.Field("isUsingLocal").SetValue(true);
                tg.Field("rotationMode").SetValue(RotationMode.FixedFlip);
                tg.Field("isSetupWithLeft").SetValue(false);
                tg.Field("offset").SetValue(0f);
                tg.Field("linear").SetValue(Vector3.zero);
                tg.Field("position").SetValue(b.center + new Vector3(grips[k].At.X, grips[k].At.Y, grips[k].At.Z));
                tg.Field("rotationEuler").SetValue(Quaternion.AngleAxis(-grips[k].Turn, Vector3.up).eulerAngles);
                points[k] = g;
            }
            Traverse.Create(held).Field("grabPoints").SetValue(points);
            Traverse.Create(held).Field("grabPointsScale").SetValue(1f);
        }

        // The item's own solid boxes (its model's), round its middle.
        static bool SolidBounds(NetworkPrefab t, out Bounds b)
        {
            b = new Bounds();
            bool any = false;
            foreach (Collider c in t.GetComponents<Collider>())
            {
                var box = c as BoxCollider;
                if (box == null || box.isTrigger) continue;
                var bb = new Bounds(box.center, box.size);
                if (!any) { b = bb; any = true; } else b.Encapsulate(bb);
            }
            return any;
        }

        // Held by its own shape (KitchenRules.ShapeGrip): a long food along its length like a handle, a round one
        // anywhere round it like the potato it's copied from, the palm on its surface either way.
        static void ShapeGrip(Pickup held, NetworkPrefab t)
        {
            Bounds b;
            if (!SolidBounds(t, out b)) { Main.Log.Warning(t.name + " has no box to grip round"); return; }
            KitchenRules.FoodGrip fg = KitchenRules.ShapeGrip(b.size.x, b.size.y, b.size.z);
            GrabPoint g;
            if (fg.Pole)
            {
                Vector3 axis = fg.Axis == 0 ? Vector3.right : fg.Axis == 1 ? Vector3.up : Vector3.forward;
                g = BarGrip(b.center - axis * fg.Slide / 2f, axis * fg.Slide, fg.Offset);
            }
            else
            {
                GrabPoint[] own = held.GrabPoints;
                if (own == null || own.Length == 0) { Main.Log.Warning(t.name + " has no grip to fit"); return; }
                g = (GrabPoint)AccessTools.Method(typeof(object), "MemberwiseClone").Invoke(own[0], null);
                var tg = Traverse.Create(g);
                tg.Field("transform").SetValue(null);
                tg.Field("isUsingLocal").SetValue(true);
                tg.Field("rotationMode").SetValue(RotationMode.Free);
                tg.Field("position").SetValue(b.center);
                tg.Field("linear").SetValue(Vector3.zero);
                tg.Field("offset").SetValue(fg.Offset);
            }
            if (g == null) { Main.Log.Warning("no grip to copy, so " + t.name + " keeps its own"); return; }
            Traverse.Create(held).Field("grabPoints").SetValue(new[] { g });
            Traverse.Create(held).Field("grabPointsScale").SetValue(1f);
        }

        // A crop that goes in the game's stews in place of another food (crops.txt stew_as): its item counts as that
        // food in the stew recipes (on that food's list, or of its kind), with that food's look in the pot and its
        // effects; and it doesn't cook on a fire.
        static void StewPart(NetworkPrefab t, Item item, string standIn)
        {
            foreach (Alta.Cooking.Cookable ck in t.GetComponentsInChildren<Alta.Cooking.Cookable>(true))
            {
                Traverse.Create(ck).Field("isCookable").SetValue(false);
                Traverse.Create(ck).Field("isBurnable").SetValue(false);
            }
            if (t.GetComponentInChildren<Alta.Cooking.Cookable>(true) == null) { Report.Add(t.name + ": no cooking part, so it can't go in a stew"); return; }
            var all = Resources.FindObjectsOfTypeAll<Alta.Cooking.StewIngredientBase>();
            Alta.Cooking.StewIngredientBase def = null;
            foreach (string n in KitchenRules.StewIngredientNames(standIn))
            {
                def = all.FirstOrDefault(d => d != null && d.name == n);
                if (def != null) break;
            }
            if (def == null) { Report.Add(t.name + ": no stew part '" + standIn + "', so it isn't a stew food"); return; }
            // The item's parts are shared with the food it was copied from (corn's are the eggplant's): it gets its own
            // copy of the stand-in's stew part (its look in the pot and its effects) in place of that one.
            var comps = Traverse.Create(item).Field("components").GetValue<List<ItemComponent>>();
            Alta.Cooking.CookableItem like = def.Cookables.FirstOrDefault(c => c != null && c.name.Contains("Full Ripe")) ?? def.Cookables.FirstOrDefault(c => c != null);
            Alta.Cooking.CookableItem old = comps != null ? comps.OfType<Alta.Cooking.CookableItem>().FirstOrDefault() : null;
            if (comps == null || (like == null && old == null)) { Report.Add(t.name + ": no stew part to copy, so it isn't a stew food"); return; }
            var mine = UnityEngine.Object.Instantiate(like ?? old);
            mine.name = item.name + " (CookableItem)";
            UnityEngine.Object.DontDestroyOnLoad(mine);
            if (old != null) comps[comps.IndexOf(old)] = mine; else comps.Add(mine);
            var tm = Traverse.Create(mine);
            var cat = def as Alta.Cooking.CookableCategoryDefinition;
            if (cat != null) tm.Field("category").SetValue(cat);
            var col = def as Alta.Cooking.CookableCollectionDefinition;
            if (col != null)
            {
                var list = Traverse.Create(col).Field("cookables").GetValue<List<Alta.Cooking.CookableItem>>();
                if (list != null && !list.Contains(mine)) list.Add(mine);
                Traverse.Create(col).Field("cookableLookup").SetValue(null);
            }
            Report.Add(t.name + ": goes in stews as " + def.name);
        }

        // A slice is eaten for its share of what it was cut from (the slices of a piece add up to the piece), and
        // gives no buff. Cut from a game food: that food's own effects, each shared out. Cut from one of our dishes
        // (bread): its share of the dish's filling (SliceMarker).
        static void SliceFood(NetworkPrefab t, KitchenCut cut)
        {
            double share = KitchenRules.SliceShare(cut.Count);
            EdibleObject mine = t.GetComponentInChildren<EdibleObject>(true);
            if (mine == null) return;
            var effects = Traverse.Create(mine).Field("consumptionEffects");
            Type el = effects.GetValue().GetType().GetElementType();
            if (Main.Kitchen.Dish(cut.Source) != null)
            {
                effects.SetValue(Array.CreateInstance(el, 0));
                t.gameObject.AddComponent<SliceMarker>().Share = (float)share;
                Report.Add(t.name + ": " + share.ToString("F2") + " of a " + cut.Source + "'s filling");
                return;
            }
            NetworkPrefab src = Named(cut.Source) ?? Compat.FindPrefab(cut.Source);
            EdibleObject theirs = src != null ? src.GetComponentInChildren<EdibleObject>(true) : null;
            var list = theirs != null ? Traverse.Create(theirs).Field("consumptionEffects").GetValue() as Array : null;
            if (list == null) { Report.Add(t.name + ": no '" + cut.Source + "' food to share, so it eats as it was"); return; }
            Array shared = Array.CreateInstance(el, list.Length);
            for (int i = 0; i < list.Length; i++)
            {
                object e = AccessTools.Method(typeof(object), "MemberwiseClone").Invoke(list.GetValue(i), null);
                var te = Traverse.Create(e).Field("strengthMultiplier");
                te.SetValue((float)(te.GetValue<float>() * share));
                shared.SetValue(e, i);
            }
            effects.SetValue(shared);
            // As many bites as its share of the source's, at least one.
            var bites = Traverse.Create(mine).Field("biteEffects");
            object be = bites.GetValue(), theirBites = Traverse.Create(theirs).Field("biteEffects").GetValue();
            if (be != null && theirBites != null)
            {
                int n = Math.Max(1, (int)Math.Round(Traverse.Create(theirBites).Field("numberOfBites").GetValue<int>() * share));
                Traverse.Create(be).Field("numberOfBites").SetValue(n);
                bites.SetValue(be);
            }
            Report.Add(t.name + ": " + share.ToString("F2") + " of a " + cut.Source + " (" + list.Length + " effects)");
        }

        // Oven recipes: each raw thing cooks into its dish, at a raw potato's temperatures, and never burns.
        static void LinkOvenRecipes()
        {
            if (Main.Kitchen == null) return;
            NetworkPrefab rawPotato = Compat.FindPrefab("Potato Full Ripe");
            Alta.Cooking.Cookable like = rawPotato != null ? rawPotato.GetComponentInChildren<Alta.Cooking.Cookable>(true) : null;
            foreach (KitchenRecipe r in Main.Kitchen.Recipes.Where(x => x.Station == "oven"))
            {
                NetworkPrefab raw = Named(r.Needs[0].Key), dish = Named(r.Makes);
                Alta.Cooking.Cookable c = raw != null ? raw.GetComponentInChildren<Alta.Cooking.Cookable>(true) : null;
                if (c == null || dish == null) { Main.Log.Warning("oven: '" + r.Needs[0].Key + "' can't cook into '" + r.Makes + "'"); continue; }
                var tc = Traverse.Create(c);
                if (like != null) tc.Field("cookingTemperatures").SetValue(Traverse.Create(like).Field("cookingTemperatures").GetValue());
                tc.Field("isCookable").SetValue(true);
                tc.Field("cookedVersion").SetValue(dish);
                if (like != null) tc.Field("cookedEffect").SetValue(Traverse.Create(like).Field("cookedEffect").GetValue());
                tc.Field("isBurnable").SetValue(false);
                tc.Field("burntVersion").SetValue(null);
                Report.Add(raw.name + " cooks into " + dish.name);
            }
        }

        // Removes every component (on the prefab and its children) that "keep" says no to, and keeps the prefab's lists
        // of its own networked parts in step.
        static void KeepOnly(NetworkPrefab t, Func<Component, bool> keep)
        {
            List<NetworkEntity> embedded = Compat.EmbeddedEntities(t);
            for (int pass = 0; pass < 4; pass++)
            {
                foreach (Component c in t.GetComponentsInChildren<Component>(true))
                {
                    if (c == null || c is Transform || keep(c)) continue;
                    var ne = c as NetworkEntity;
                    if (ne != null && embedded != null) embedded.Remove(ne);
                    try { UnityEngine.Object.DestroyImmediate(c); } catch { }
                }
            }
            FixBehaviours(t);
        }

        // Resizes a prefab. Spawning resets the root's own scale, so the root's children are scaled instead, and
        // colliders sitting on the root itself get their sizes scaled.
        static void ScaleBody(NetworkPrefab t, Vector3 k)
        {
            if (k == Vector3.one) return;
            foreach (Transform ch in t.transform.Cast<Transform>().ToList())
            {
                ch.localPosition = Vector3.Scale(ch.localPosition, k);
                ch.localScale = Vector3.Scale(ch.localScale, k);
            }
            float m = Mathf.Max(k.x, Mathf.Max(k.y, k.z));
            foreach (Collider c in t.GetComponents<Collider>())
            {
                var b = c as BoxCollider;
                if (b != null) { b.center = Vector3.Scale(b.center, k); b.size = Vector3.Scale(b.size, k); continue; }
                var sp = c as SphereCollider;
                if (sp != null) { sp.center = Vector3.Scale(sp.center, k); sp.radius *= m; continue; }
                var cp = c as CapsuleCollider;
                if (cp != null) { cp.center = Vector3.Scale(cp.center, k); cp.radius *= m; cp.height *= m; continue; }
                var mc = c as MeshCollider;
                if (mc != null)
                {
                    // A mesh collider can't be resized in place: move it to a scaled child of its own.
                    var g = new GameObject("Scaled Collider");
                    g.layer = t.gameObject.layer;
                    g.transform.SetParent(t.transform, false);
                    g.transform.localScale = k;
                    var copy = g.AddComponent<MeshCollider>();
                    copy.sharedMesh = mc.sharedMesh;
                    copy.convex = mc.convex;
                    copy.sharedMaterial = mc.sharedMaterial;
                    copy.isTrigger = mc.isTrigger;
                    UnityEngine.Object.DestroyImmediate(mc);
                }
            }
            // The pickup keeps its own list of colliders; it must match what's there now.
            Pickup pk = t.GetComponent<Pickup>();
            if (pk != null) Traverse.Create(pk).Field("childrenColliders").SetValue(t.GetComponentsInChildren<Collider>(true));
        }

        static readonly string[] TextureProps = { "_MainTex", "_BaseMap", "_BaseColorMap", "_Albedo", "_AlbedoMap", "_MainTexture", "_DetailAlbedoMap" };

        static readonly Dictionary<Color, Texture2D> Solids = new Dictionary<Color, Texture2D>();

        // A tiny texture of one color: the game's shaders take their color from the texture.
        static Texture2D Solid(Color c)
        {
            Texture2D t;
            if (Solids.TryGetValue(c, out t) && t != null) return t;
            t = new Texture2D(4, 4, TextureFormat.RGBA32, false) { name = "Cheetos Farming paint", hideFlags = HideFlags.DontUnloadUnusedAsset };
            var px = new Color[16];
            for (int i = 0; i < 16; i++) px[i] = c;
            t.SetPixels(px);
            t.Apply(false, false);
            Solids[c] = t;
            return t;
        }

        // Players' games: a solid color, so a purple eggplant can become a yellow corn cob.
        static void Paint(NetworkPrefab t, Color c, bool glow)
        {
            PaintRenderers(t.name, t.GetComponentsInChildren<Renderer>(true), c, glow);
        }

        static void PaintRenderers(string what, IEnumerable<Renderer> renderers, Color c, bool glow)
        {
            foreach (Renderer r in renderers)
            {
                if (r == null) continue;
                Material[] mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    var m = new Material(mats[i]) { name = mats[i].name + " (farm)" };
                    m.hideFlags = HideFlags.DontUnloadUnusedAsset;
                    bool any = false;
                    foreach (string p in TextureProps)
                        if (m.HasProperty(p)) { m.SetTexture(p, Solid(c)); any = true; }
                    if (m.HasProperty("_Color")) { m.color = Color.white; any = true; }
                    if (m.HasProperty("_BaseColor")) { m.SetColor("_BaseColor", Color.white); any = true; }
                    if (glow && m.HasProperty("_EmissionColor")) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", c * 0.8f); }
                    if (!any) Report.Add("note: " + what + " material '" + m.name + "' (shader " + (m.shader != null ? m.shader.name : "?") + ") has no color to paint");
                    mats[i] = m;
                }
                r.sharedMaterials = mats;
            }
        }

        // ---- the kitchen ----

        // Where things are on the kitchen, in its own frame (the vanilla table it's built from stands with +z up;
        // x runs along the counter). Kitchen.cs uses the same numbers for where to look for ingredients.
        public static readonly Vector3 BowlAt = new Vector3(-0.55f, 0f, 1.0f), GrinderAt = new Vector3(0.55f, 0f, 1.0f), OvenAt = new Vector3(1.6f, 0f, 0f);
        public const float BowlScale = 2.5f, OvenScale = 2.2f;
        static readonly Vector3 GrinderScale = new Vector3(3.6f, 1.2f, 3.6f); // a flat slab about 0.5 m across and 0.17 m high

        static void KitchenPrefabs()
        {
            NetworkPrefab table = Compat.FindPrefab(Ids.KitchenBase);
            if (table == null) { Main.Log.Error("no '" + Ids.KitchenBase + "' prefab, so there's no kitchen"); return; }
            if (Free(Ids.Kitchen, Ids.KitchenName))
            {
                NetworkPrefab k = Clone(table, Ids.KitchenName, Ids.Kitchen);
                // The counter: just the table's look and its solid shape. No breaking, no loot, no crafting.
                KeepOnly(k, c =>
                {
                    if (c is MeshFilter || c is Renderer || c is LODGroup || c is Collider) return true;
                    return c.gameObject == k.gameObject && (c is NetworkEntity || c is NetworkPrefab || c is Rigidbody || c.GetType().Name == "ChunkDetector");
                });
                Rigidbody rb = k.GetComponent<Rigidbody>();
                if (rb != null) { rb.isKinematic = true; rb.useGravity = false; }
                // Copies along x so the root's (z-up) frame holds the parts upright: +90 degrees about x turns their +y into +z.
                Quaternion upright = Quaternion.Euler(90f, 0f, 0f);
                Part(k, "Mixing Bowl", "Wooden Bowl", BowlAt, upright, Vector3.one * BowlScale);
                Part(k, "Grinding Stone", "Stone", GrinderAt + new Vector3(0f, 0f, 0.09f), upright, GrinderScale);
                Part(k, "Oven", "tallPot", OvenAt, upright, Vector3.one * OvenScale);
                k.gameObject.AddComponent<KitchenMarker>();
                FixBehaviours(k);
                Publish(Ids.Kitchen, k, Ids.KitchenBase);
            }
            if (!Has(Ids.Kitchen) || !Free(Ids.KitchenKit, Ids.KitchenKitName)) return;
            NetworkPrefab placer = Compat.FindPrefab(Ids.KitchenKitBase);
            Pickup pp = placer != null ? placer.GetComponent<Pickup>() : null;
            if (pp == null || pp.Item == null) { Main.Log.Error("no '" + Ids.KitchenKitBase + "', so there's no Kitchen Kit"); return; }
            Item item = Compat.CloneItem(pp.Item, Ids.KitchenKitItem, Ids.KitchenKitName, Ids.KitchenKit, Report);
            if (item == null) return;
            NetworkPrefab kit = Clone(placer, Ids.KitchenKitName, Ids.KitchenKit);
            Compat.SetPickupItem(kit.GetComponent<Pickup>(), item);
            // The vanilla Table Placer turns into a table where it's set down; ours turns into a kitchen.
            Component crafter = kit.GetComponents<Component>().FirstOrDefault(c => c != null && c.GetType().Name == "RaycastCrafter");
            if (crafter == null) { Main.Log.Error("the Table Placer has no RaycastCrafter, so the Kitchen Kit can't be set down"); return; }
            Traverse.Create(crafter).Field("prefabToReplaceWith").SetValue(Get(Ids.Kitchen));
            ScaleBody(kit, Vector3.one * 1.6f);
            if (!Main.IsServer) Tint(kit, new Color(1f, 0.75f, 0.5f));
            Publish(Ids.KitchenKit, kit, Ids.KitchenKitBase);
        }

        // Copies a vanilla object's look and solid shape onto the kitchen as a plain part (no entity of its own).
        static void Part(NetworkPrefab kitchen, string name, string from, Vector3 pos, Quaternion rot, Vector3 scale)
        {
            NetworkPrefab src = Compat.FindPrefab(from);
            if (src == null) { Main.Log.Warning("no '" + from + "' prefab, so the kitchen has no " + name.ToLowerInvariant()); return; }
            GameObject g = UnityEngine.Object.Instantiate(src.gameObject, kitchen.transform, false);
            g.name = name;
            // The bowl's liquid surface would show as a full bowl.
            foreach (Transform ch in g.GetComponentsInChildren<Transform>(true).Where(x => x != g.transform && x.name.StartsWith("Liquid")).ToList())
                if (ch != null) UnityEngine.Object.DestroyImmediate(ch.gameObject);
            for (int pass = 0; pass < 4; pass++)
                foreach (Component c in g.GetComponentsInChildren<Component>(true))
                {
                    if (c == null || c is Transform || c is MeshFilter || c is Renderer || c is LODGroup || (c is Collider && !((Collider)c).isTrigger)) continue;
                    try { UnityEngine.Object.DestroyImmediate(c); } catch { }
                }
            g.transform.localPosition = pos;
            g.transform.localRotation = rot;
            g.transform.localScale = scale;
        }
    }
}
