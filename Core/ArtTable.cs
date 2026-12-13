using System;
using System.Collections.Generic;

namespace CheetosFarming
{
    // A model shipped in the mod (Models\) and the texture it's painted with.
    public sealed class ItemArt
    {
        public string Model, Texture, Emission;
        public float Scale = 1f;   // the model is shown this much bigger than it was made
        public ItemArt(string model, string texture, string emission = null, float scale = 1f) { Model = model; Texture = texture; Emission = emission; Scale = scale; }
    }

    // Something carried like the game's pouch (seeds, flour, cornmeal): the game's pouch recoloured to the bag
    // colour, with a round picture on its front patch.
    public sealed class PouchArt
    {
        public float R, G, B;
        public string Badge;
        public PouchArt(float r, float g, float b, string badge) { R = r; G = g; B = b; Badge = badge; }
    }

    // Which shipped model each of the mod's things is shown with.
    public static class ArtTable
    {
        // A crop look named "farm:<model>" in crops.txt is one of the mod's own models; any other name is a vanilla
        // prefab.
        public const string ModelPrefix = "farm:";

        static readonly Dictionary<string, ItemArt> Items = new Dictionary<string, ItemArt>(StringComparer.OrdinalIgnoreCase)
        {
            { "Wheat", new ItemArt("wheat.obj", "wheat.png") },
            { "Corn", new ItemArt("corn.obj", "corn.png") },
            { "Strawberry", new ItemArt("strawberry.obj", "strawberry.png") },
            { "Cabbage", new ItemArt("cabbage.obj", "cabbage.png") },
            { "Flour", new ItemArt("flour_sack.obj", "flour_sack_flour.png") },
            { "Cornmeal", new ItemArt("flour_sack.obj", "flour_sack_cornmeal.png") },
            { "Bread Dough", new ItemArt("bread.obj", "bread_dough.png") },
            { "Bread", new ItemArt("bread.obj", "bread_baked.png") },
            { "Corn Batter", new ItemArt("corn_batter.obj", "corn_batter.png") },
            { "Cornbread", new ItemArt("cornbread.obj", "cornbread.png") },
            { "Raw Strawberry Pie", new ItemArt("pie_lattice.obj", "pie_lattice_strawberry_raw.png") },
            { "Strawberry Pie", new ItemArt("pie_lattice.obj", "pie_lattice_strawberry_cooked.png") },
            { "Raw Apple Pie", new ItemArt("pie_lattice.obj", "pie_lattice_apple_raw.png") },
            { "Apple Pie", new ItemArt("pie_lattice.obj", "pie_lattice_apple_cooked.png") },
            { "Raw Meat Pie", new ItemArt("pie_closed.obj", "pie_closed_meat_raw.png") },
            { "Meat Pie", new ItemArt("pie_closed.obj", "pie_closed_meat_cooked.png") },
            { "Raw Vegetable Pie", new ItemArt("pie_closed.obj", "pie_closed_vegetable_raw.png") },
            { "Vegetable Pie", new ItemArt("pie_closed.obj", "pie_closed_vegetable_cooked.png") },
            // About a loaf's size (the model was made the size of a small roll).
            { "Glow Bun Dough", new ItemArt("glow_bun.obj", "glow_bun_dough.png", null, 1.5f) },
            { "Glow Bun", new ItemArt("glow_bun.obj", "glow_bun_cooked.png", "glow_bun_cooked_emission.png", 1.5f) },
            // More pies: new fillings painted on the same pie models. The first slices and sandwiches share one sheet
            // (sandwich.png); one meat slice model, raw or cooked by its texture.
            { "Raw Berry Pie", new ItemArt("pie_lattice.obj", "pie_lattice_berry_raw.png") },
            { "Berry Pie", new ItemArt("pie_lattice.obj", "pie_lattice_berry_cooked.png") },
            { "Raw Pumpkin Pie", new ItemArt("pie_lattice.obj", "pie_lattice_pumpkin_raw.png") },
            { "Pumpkin Pie", new ItemArt("pie_lattice.obj", "pie_lattice_pumpkin_cooked.png") },
            { "Raw Sweet Pie", new ItemArt("pie_lattice.obj", "pie_lattice_sweet_raw.png") },
            { "Sweet Pie", new ItemArt("pie_lattice.obj", "pie_lattice_sweet_cooked.png") },
            { "Raw Poultry Pie", new ItemArt("pie_closed.obj", "pie_closed_poultry_raw.png") },
            { "Poultry Pie", new ItemArt("pie_closed.obj", "pie_closed_poultry_cooked.png") },
            { "Raw Mushroom Pie", new ItemArt("pie_closed.obj", "pie_closed_mushroom_raw.png") },
            { "Mushroom Pie", new ItemArt("pie_closed.obj", "pie_closed_mushroom_cooked.png") },
            { "Bread Slice", new ItemArt("bread_slice.obj", "bread_slice.png") },
            { "Lettuce Leaf", new ItemArt("lettuce_leaf.obj", "lettuce_leaf.png") },
            { "Raw Meat Slice", new ItemArt("meat_slice.obj", "meat_slice_raw.png") },
            { "Cooked Meat Slice", new ItemArt("meat_slice.obj", "meat_slice_cooked.png") },
            { "Open Meat Sandwich", new ItemArt("sandwich_open_meat.obj", "sandwich.png") },
            { "Open Garden Sandwich", new ItemArt("sandwich_open_garden.obj", "sandwich_more.png") }, // lettuce and tomato
            { "Open Club Sandwich", new ItemArt("sandwich_open_club.obj", "sandwich.png") },
            { "Meat Sandwich", new ItemArt("sandwich_meat.obj", "sandwich.png") },
            { "Garden Sandwich", new ItemArt("sandwich_garden.obj", "sandwich_more.png") },
            { "Club Sandwich", new ItemArt("sandwich_club.obj", "sandwich.png") },
            // The other slices and sandwiches: every slice its own model, the sandwiches stacked from them on one shared
            // sheet, sandwich_more.png. The lettuce-only open sandwich keeps the first sheet.
            { "Apple Slice", new ItemArt("apple_slice.obj", "apple_slice.png") },
            { "Tomato Slice", new ItemArt("tomato_slice.obj", "tomato_slice.png") },
            { "Mushroom Slice", new ItemArt("mushroom_slice.obj", "mushroom_slice.png") },
            { "Pumpkin Slice", new ItemArt("pumpkin_slice.obj", "pumpkin_slice.png") },
            { "Strawberry Slice", new ItemArt("strawberry_slice.obj", "strawberry_slice.png") },
            { "Chocolate Piece", new ItemArt("chocolate_piece.obj", "chocolate_piece.png") },
            { "Raw Poultry Slice", new ItemArt("poultry_slice.obj", "poultry_slice_raw.png") },
            { "Cooked Poultry Slice", new ItemArt("poultry_slice.obj", "poultry_slice_cooked.png") },
            { "Open Lettuce Sandwich", new ItemArt("sandwich_open_lettuce.obj", "sandwich.png") },
            { "Open Tomato Sandwich", new ItemArt("sandwich_open_tomato.obj", "sandwich_more.png") },
            { "Open Strawberry Sandwich", new ItemArt("sandwich_open_strawberry.obj", "sandwich_more.png") },
            { "Open Apple Sandwich", new ItemArt("sandwich_open_apple.obj", "sandwich_more.png") },
            { "Open Berry Sandwich", new ItemArt("sandwich_open_berry.obj", "sandwich_more.png") },
            { "Open Pumpkin Sandwich", new ItemArt("sandwich_open_pumpkin.obj", "sandwich_more.png") },
            { "Open Poultry Sandwich", new ItemArt("sandwich_open_poultry.obj", "sandwich_more.png") },
            { "Open Mushroom Sandwich", new ItemArt("sandwich_open_mushroom.obj", "sandwich_more.png") },
            { "Open Sweet Sandwich", new ItemArt("sandwich_open_sweet.obj", "sandwich_more.png") },
            { "Strawberry Sandwich", new ItemArt("sandwich_strawberry.obj", "sandwich_more.png") },
            { "Apple Sandwich", new ItemArt("sandwich_apple.obj", "sandwich_more.png") },
            { "Berry Sandwich", new ItemArt("sandwich_berry.obj", "sandwich_more.png") },
            { "Pumpkin Sandwich", new ItemArt("sandwich_pumpkin.obj", "sandwich_more.png") },
            { "Poultry Sandwich", new ItemArt("sandwich_poultry.obj", "sandwich_more.png") },
            { "Mushroom Sandwich", new ItemArt("sandwich_mushroom.obj", "sandwich_more.png") },
            { "Sweet Sandwich", new ItemArt("sandwich_sweet.obj", "sandwich_more.png") },
        };

        // The vanilla food whose bite crumbs (the bits that fly when you take a bite) suit each item's colour; null
        // keeps the crumbs of the food it was copied from.
        static readonly Dictionary<string, string> Bites = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "Strawberry", "Tomato Full Ripe" },
            { "Cabbage", "Onion Full Ripe" },
            { "Cornbread", "Potato Full Cooked" },
            { "Strawberry Pie", "Tomato Full Cooked" },
            { "Apple Pie", "Potato Full Cooked" },
            { "Meat Pie", "Potato Full Cooked" },
            { "Vegetable Pie", "Potato Full Cooked" },
            { "Glow Bun", "MushroomGlowing Full Cooked" },
            { "Berry Pie", "Tomato Full Cooked" }, { "Pumpkin Pie", "Potato Full Cooked" }, { "Sweet Pie", "Tomato Full Cooked" },
            { "Poultry Pie", "Potato Full Cooked" }, { "Mushroom Pie", "Potato Full Cooked" },
            { "Meat Sandwich", "Potato Full Cooked" }, { "Garden Sandwich", "Potato Full Cooked" }, { "Club Sandwich", "Potato Full Cooked" },
        };

        // Fish sandwiches and pies (FishDishes): the poultry sandwich with each fish's filling on its own sheet
        // (sandwich_fish.png), and the lattice pie filled with that fish (tools/fish_art.py in the tests makes them).
        static ArtTable()
        {
            foreach (FishKind f in FishDishes.Kinds)
            {
                string id = f.Id.ToLowerInvariant();
                Items[f.OpenSandwich] = new ItemArt("sandwich_open_fish_" + id + ".obj", "sandwich_fish.png");
                Items[f.Sandwich] = new ItemArt("sandwich_fish_" + id + ".obj", "sandwich_fish.png");
                Items[f.RawPie] = new ItemArt("pie_lattice.obj", "pie_lattice_fish_" + id + "_raw.png");
                Items[f.Pie] = new ItemArt("pie_lattice.obj", "pie_lattice_fish_" + id + "_cooked.png");
                Bites[f.Sandwich] = "Potato Full Cooked";
                Bites[f.Pie] = "Potato Full Cooked";
            }
        }

        public static string BiteFrom(string item) { string v; return item != null && Bites.TryGetValue(item.Trim(), out v) ? v : null; }

        // The model a new item is shown with (null for anything else).
        public static ItemArt ForItem(string name) { ItemArt a; return name != null && Items.TryGetValue(name.Trim(), out a) ? a : null; }

        // Seed bags' colours (from the seed pouch paintings).
        static readonly Dictionary<string, float[]> SeedBags = new Dictionary<string, float[]>(StringComparer.OrdinalIgnoreCase)
        {
            { "apple", new[] { 0.84f, 0.65f, 0.58f } }, { "blueberry", new[] { 0.63f, 0.69f, 0.83f } },
            { "brown_mushroom", new[] { 0.78f, 0.65f, 0.52f } }, { "cabbage", new[] { 0.67f, 0.78f, 0.56f } },
            { "carrot", new[] { 0.89f, 0.72f, 0.57f } }, { "corn", new[] { 0.90f, 0.83f, 0.55f } },
            { "eggplant", new[] { 0.72f, 0.62f, 0.78f } }, { "garlic", new[] { 0.86f, 0.82f, 0.75f } },
            { "glowing_mushroom", new[] { 0.54f, 0.73f, 0.74f } }, { "onion", new[] { 0.78f, 0.65f, 0.71f } },
            { "potato", new[] { 0.75f, 0.64f, 0.47f } }, { "pumpkin", new[] { 0.85f, 0.67f, 0.47f } },
            { "red_mushroom", new[] { 0.86f, 0.65f, 0.62f } }, { "strawberry", new[] { 0.91f, 0.68f, 0.70f } },
            { "tomato", new[] { 0.85f, 0.62f, 0.56f } }, { "wheat", new[] { 0.87f, 0.79f, 0.56f } },
            { "cave_mushroom", new[] { 0.66f, 0.72f, 0.82f } }, { "poison_mushroom", new[] { 0.74f, 0.62f, 0.84f } },
        };

        // A crop's seeds as a pouch: its bag colour and its picture.
        public static PouchArt ForSeedPouch(CropDef d)
        {
            float[] c;
            if (!SeedBags.TryGetValue(d.Id, out c)) c = new[] { 0.8f, 0.7f, 0.55f };
            return new PouchArt(c[0], c[1], c[2], "badge_" + d.Id + ".png");
        }

        // Flour and cornmeal are pouches too: cream with the wheat, yellow with the corn.
        public static PouchArt ForPouch(string item)
        {
            if (item == null) return null;
            if (item.Trim().Equals("Flour", StringComparison.OrdinalIgnoreCase)) return new PouchArt(0.95f, 0.92f, 0.84f, "badge_wheat.png");
            if (item.Trim().Equals("Cornmeal", StringComparison.OrdinalIgnoreCase)) return new PouchArt(0.96f, 0.82f, 0.36f, "badge_corn.png");
            return null;
        }

        // Every crop's seeds: one seed pouch, painted with that crop.
        // The crop's own plant (harvest = plant): leaves, stalk and roots, its produce hung on it by the mod.
        public static string PlantModel(CropDef d) { return "plant_" + d.Id + ".obj"; }

        public static ItemArt ForSeed(CropDef d) { return new ItemArt("seed_pouch.obj", "seed_pouch_" + d.Id + ".png"); }

        public static bool IsModel(string look) { return look != null && look.StartsWith(ModelPrefix, StringComparison.OrdinalIgnoreCase); }

        // "farm:wheat_ripe" -> "wheat_ripe.obj"
        public static string VisualModel(string look) { return look.Substring(ModelPrefix.Length).Trim() + ".obj"; }
    }
}
