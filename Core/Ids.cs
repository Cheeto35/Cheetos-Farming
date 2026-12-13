using System.Collections.Generic;
using System.Linq;

namespace CheetosFarming
{
    // Fixed ids for everything the mod adds. Prefabs 52600-52699, items 52700-52799 (spawn messages carry 16-bit
    // prefab hashes). Each one is checked against the game's tables at startup; a taken id turns that thing off.
    public static class Ids
    {
        public const uint Hoe = 52600, HoeItem = 52700;
        public const uint Pitchfork = 52601, PitchforkItem = 52701;
        public const uint PlotDry = 52602, PlotWet = 52603;
        // The same soil after a pitchfork turned it (clods on top), dry and watered.
        public const uint PlotDryTurned = 52606, PlotWetTurned = 52607;

        // What an axe hits on a plant in a plot: the game's young apple tree (it falls to one axe blow, like the
        // game's saplings) with nothing of it shown, a thin trunk at the plant's base.
        public const uint PlantChop = 52608;
        public const string PlantChopBase = "Apple Tree Stage 2", PlantChopName = "Farm Plant Trunk";
        // Smithed tool heads (made in the smelter from their moulds, fitted on a handle). Their mould definitions use
        // the same numbers in the game's mould table.
        public const uint HoeHead = 52604, HoeHeadItem = 52704;
        public const uint PitchforkHead = 52605, PitchforkHeadItem = 52705;
        public const string HoeHeadName = "Hoe Head", PitchforkHeadName = "Pitchfork Head";
        public const string HeadBase = "Spade Head";
        public const uint FirstVisual = 52650, LastVisual = 52699;

        public const string HoeName = "Hoe", PitchforkName = "Pitchfork";
        public const string PlotDryName = "Farm Plot", PlotWetName = "Farm Plot Watered";
        public const string PlotDryTurnedName = "Farm Plot Turned", PlotWetTurnedName = "Farm Plot Watered Turned";

        // Which plot look to show for soil that is (or isn't) wet and turned.
        public static uint PlotLook(bool wet, bool turned)
        {
            return turned ? (wet ? PlotWetTurned : PlotDryTurned) : (wet ? PlotWet : PlotDry);
        }

        // Vanilla prefabs the new things are copied from.
        public const string HoeBase = "Rusty Spade", PitchforkBase = "Rusty Pitchfork";
        public const string SeedBase = "Oak Tree Seed", PlotBase = "Sapling Freshly Planted";

        // Kitchen and new items: prefabs 52800-52899, items 52900-52999.
        public const uint KitchenKit = 52800, KitchenKitItem = 52900, Kitchen = 52801;
        public const string KitchenKitName = "Kitchen Kit", KitchenName = "Kitchen";
        public const string KitchenKitBase = "Table Placer", KitchenBase = "Placed Table";

        // The town kitchen: a house (a small cottage of painted blocks) and the parts its machines are made of. The
        // grinding wheel and mixing bowl are food slots + an output + a crank; the oven is a food slot + a fuel slot +
        // an output. KitchenSite places them in the house.
        public const uint KitchenHouse = 52840, KitchenSlot = 52841, KitchenFuelSlot = 52842, KitchenOutput = 52843, KitchenCrank = 52844;
        public const string KitchenHouseName = "Kitchen House", KitchenSlotName = "Kitchen Slot", KitchenFuelSlotName = "Kitchen Fuel Slot",
            KitchenOutputName = "Kitchen Output", KitchenCrankName = "Kitchen Crank";
        public const string SlotBase = "Coin Press", CrankBase = "Crafting Deck", FuelSettings = "Fuel Dock";
        // Shown only while there's water in the mixing bowl / while the oven burns: the server spawns them (never
        // saved), so every player sees the same.
        public const uint KitchenWater = 52845, KitchenFire = 52846;
        public const string KitchenWaterName = "Kitchen Bowl Water", KitchenFireName = "Kitchen Oven Fire";
        // The kitchen's well: the town well's crank, rope and water, made shallow (KitchenWell.cs).
        public const uint KitchenWell = 52847;
        public const string KitchenWellName = "Kitchen Well", WellBase = "Water Well Dynamic";
        // Vanilla shelves stand in the kitchen as they are, and the kitchen's water is the game's water crate (the
        // one outside the smithy, which never runs dry). The well is no longer used; its prefab stays so a saved
        // one still loads, and is taken away.
        public const string ShelfPrefab = "Shelf Short", WaterCratePrefab = "Concoction Crate", TablePrefab = "Placed Table", LanternPrefab = "Ceiling Lantern Lit";
        // The oven: its hearth (the smelter's fuel slot, the area you throw fuel into and its fire, lit with flint;
        // while it burns, the oven's heat cooks what's on the hearth the game's way) and the slots on the hearth,
        // which take any food.
        public const uint KitchenHearth = 52849, KitchenOvenSlot = 52838;
        // The oven's output: takes whatever comes out of it (not from hands).
        public const uint KitchenOvenOutput = 52834;
        public const string KitchenOvenOutputName = "Kitchen Oven Output";
        // The kitchen's guide book on the game's lectern (GuideBook.cs).
        public const uint KitchenLectern = 52837;
        // The game's table with solid boxes (its own are meshes, which the server doesn't have).
        public const uint KitchenTable = 52839;
        public const string KitchenTableName = "Kitchen Table";
        public const string KitchenLecternName = "Kitchen Lectern", LecternBase = "Lectern";
        // The book's drawings (glyphs), pages and page collection, each in the game's own table for its kind. The game
        // sends these to players' games as 16-bit numbers, so every one must be below 65536.
        public const uint BookGlyphs = 52900, BookPages = 52900, BookCollection = 52900, MaxBookGlyphs = 40, MaxBookPages = 40;
        public const string KitchenHearthName = "Kitchen Oven Hearth", KitchenOvenSlotName = "Kitchen Oven Slot", HearthBase = "Smelter", FlameBase = "Campfire";
        // Taken by test buildings in early versions: never reuse them.
        public const uint TileTestHouse = 52848;
        public const uint HallTownTest = 52836;

        // Later items: prefabs 53500-53539, items +100 (the 528xx ranges are full). The watering can is a copy
        // of the game's bucket; the rest are kitchen items (FarmPrefabs.Items).
        public const uint WateringCan = 53500;
        public const string WateringCanName = "Watering Can", WateringCanBase = "Wooden Bucket";
        // It holds 3 levels of water (all it gives a bucket or barrel) but waters 10 plots a fill: on a plot, each
        // WateringCanSip of a level is one plot's worth.
        public const int WateringCanLevels = 3, WateringCanPlots = 10;
        public const double WateringCanSip = (double)WateringCanLevels / WateringCanPlots;
        // Its recipe at the crafting table: the medium cauldron's pieces, all metal plates and buckles (small bits).
        public const uint WateringCanRecipe = 52693;
        public const string WateringCanRecipeLike = "Cauldron Medium Crafting Recipe";
        public const uint BreadSlice = 53501, LettuceLeaf = 53502, RawMeatSlice = 53503, CookedMeatSlice = 53504;
        public const uint OpenMeatSandwich = 53505, OpenGardenSandwich = 53506, OpenClubSandwich = 53507;
        public const uint MeatSandwich = 53508, GardenSandwich = 53509, ClubSandwich = 53510;
        public const uint RawBerryPie = 53511, RawPumpkinPie = 53512, RawPoultryPie = 53513, RawMushroomPie = 53514, RawSweetPie = 53515;
        public const uint BerryPie = 53516, PumpkinPie = 53517, PoultryPie = 53518, MushroomPie = 53519, SweetPie = 53520;
        // The lettuce leaf's item can't be 53602 (the game's Blueberry Bite Burnt).
        public const uint LettuceLeafItem = 53621;
        public static readonly uint[] Round15Items =
        {
            WateringCan, BreadSlice, LettuceLeaf, RawMeatSlice, CookedMeatSlice, OpenMeatSandwich, OpenGardenSandwich, OpenClubSandwich,
            MeatSandwich, GardenSandwich, ClubSandwich, RawBerryPie, RawPumpkinPie, RawPoultryPie, RawMushroomPie, RawSweetPie,
            BerryPie, PumpkinPie, PoultryPie, MushroomPie, SweetPie,
        };

        // More slices (cut from the game's halves), a sandwich for every pie, and the two open sandwiches the
        // garden one is built from: prefabs 53700-53723, items +100.
        public const uint AppleSlice = 53700, TomatoSlice = 53701, MushroomSlice = 53702, PumpkinSlice = 53703, StrawberrySlice = 53704;
        public const uint ChocolatePiece = 53705, RawPoultrySlice = 53706, CookedPoultrySlice = 53707;
        public const uint OpenStrawberrySandwich = 53708, OpenAppleSandwich = 53709, OpenBerrySandwich = 53710, OpenPumpkinSandwich = 53711;
        public const uint OpenPoultrySandwich = 53712, OpenMushroomSandwich = 53713, OpenSweetSandwich = 53714;
        public const uint OpenLettuceSandwich = 53715, OpenTomatoSandwich = 53716;
        // Its item can't be 53816 (the game's Spike Tall).
        public const uint OpenTomatoSandwichItem = 53831;
        public const uint StrawberrySandwich = 53717, AppleSandwich = 53718, BerrySandwich = 53719, PumpkinSandwich = 53720;
        public const uint PoultrySandwich = 53721, MushroomSandwich = 53722, SweetSandwich = 53723;
        public static readonly uint[] Round16Items =
        {
            AppleSlice, TomatoSlice, MushroomSlice, PumpkinSlice, StrawberrySlice, ChocolatePiece, RawPoultrySlice, CookedPoultrySlice,
            OpenStrawberrySandwich, OpenAppleSandwich, OpenBerrySandwich, OpenPumpkinSandwich, OpenPoultrySandwich, OpenMushroomSandwich,
            OpenSweetSandwich, OpenLettuceSandwich, OpenTomatoSandwich, StrawberrySandwich, AppleSandwich, BerrySandwich, PumpkinSandwich,
            PoultrySandwich, MushroomSandwich, SweetSandwich,
        };

        // The big cave mushroom ripe in a plot: a copy of the mines' Large Cave Mushroom, cut down like one.
        public const uint BigCaveMushroomRipe = 53724;
        public const string BigCaveMushroomRipeName = "Farm Large Cave Mushroom", BigCaveMushroomRipeBase = "Large Cave Mushroom";

        // Fish sandwiches and pies (FishDishes, with the Town Fishing mod): prefabs 53740-53759, items +100. Four per
        // fish in FishDishes.Kinds order: open sandwich, sandwich, raw pie, pie.
        public const uint FirstFishDish = 53740, LastFishDish = 53759;
        public static uint FishDish(int kind, int which) { return FirstFishDish + (uint)(kind * 4 + which); }

        public static string SeedName(CropDef d) { return d.Name + " Seeds"; }

        // Crops harvested as one plant (MotherPlant): the plant holding its produce (items +100), and the same plant
        // buried in a plot's spot, pulled out of the ground like the game's wild potatoes. One of each per such crop,
        // in crop table order.
        public const uint FirstMotherPlant = 52860, LastMotherPlant = 52869, FirstPlantPull = 52870;
        public const string MotherPlantBase = "Potato Sapling", PlantPullBase = "Buried Pullup Potato Sapling";
        public static string MotherPlantName(CropDef d) { return d.Name + " Plant"; }
        public static string PlantPullName(CropDef d) { return "Ripe " + d.Name + " Plant"; }

        // The plants that were first pulled up whole keep these ids (worlds have them saved); plants added later (the
        // pumpkin vine, the fruit bushes) are in 53300-53319, their buried ones +20, items +100.
        static readonly string[] FirstPlants = { "potato", "carrot", "onion", "garlic", "brown_mushroom", "red_mushroom", "glowing_mushroom", "wheat", "corn", "cabbage" };
        public const uint FirstGardenPlant = 53300, LastGardenPlant = 53319;

        // The plant prefab of a crop harvested as a plant or a bush (from the crop table built into the mod), or 0.
        public static uint MotherPlant(CropCatalog builtIn, string cropId)
        {
            int old = System.Array.IndexOf(FirstPlants, cropId);
            CropDef me = builtIn.Get(cropId);
            if (me == null || (me.Harvest != HarvestKind.Plant && me.Harvest != HarvestKind.Bush)) return 0;
            if (old >= 0) return FirstMotherPlant + (uint)old;   // kept when a plant became one that stays (mushrooms)
            uint i = 0;
            foreach (CropDef d in builtIn.All)
            {
                if ((d.Harvest != HarvestKind.Plant && d.Harvest != HarvestKind.Bush) || System.Array.IndexOf(FirstPlants, d.Id) >= 0) continue;
                if (d.Id == cropId) return FirstGardenPlant + i <= LastGardenPlant ? FirstGardenPlant + i : 0;
                i++;
            }
            return 0;
        }

        // The buried (ripe, in the plot) one of a plant.
        public static uint PlantPullOf(uint plant) { return plant >= FirstGardenPlant ? plant + 20 : plant + 10; }

        // Wild crops: each crop that grows wild is pulled out of the ground like the game's wild carrots, with a copy
        // of the game's buried carrot that holds the crop's produce. One prefab per such crop, in crop table order.
        public const uint FirstWildPull = 52850, LastWildPull = 52859;
        public const string WildPullBase = "Buried Pullup Carrot";
        public static string WildPullName(CropDef d) { return "Wild " + d.Name; }

        // The pull-up prefab of a crop that grows wild (from the crop table built into the mod), or 0.
        public static uint WildPull(CropCatalog builtIn, string cropId)
        {
            int i = 0;
            foreach (CropDef d in builtIn.All)
            {
                if (!d.SpawnsWild) continue;
                if (d.Id == cropId) return FirstWildPull + (uint)i <= LastWildPull ? FirstWildPull + (uint)i : 0;
                i++;
            }
            return 0;
        }

        // Every vanilla model a crop stage is shown with, in a fixed order taken from the crop table built into the
        // mod (never a server's override file, so every player's game gives each one the same id).
        public static List<string> VisualSources(CropCatalog builtIn)
        {
            var list = new List<string>();
            foreach (CropDef d in builtIn.All)
                foreach (string v in d.StageVisuals)
                    if (!list.Contains(v)) list.Add(v);
            return list.Take((int)(LastVisual - FirstVisual + 1)).ToList();
        }
    }
}
