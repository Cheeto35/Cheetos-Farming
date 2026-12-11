using System.Collections.Generic;
using UnityEngine;

namespace CheetosFarming
{
    // One machine part's place in the house: its role and its pose in the house's frame.
    public sealed class KitchenSpot
    {
        public string Machine;   // grinder, bowl or oven
        public string Role;      // in1..in3, fuel, out, crank
        public uint Prefab;      // Ids.KitchenSlot, KitchenFuelSlot, KitchenOutput or KitchenCrank
        public Vector3 Pos;
        public float Yaw;
        public KitchenSpot(string machine, string role, uint prefab, Vector3 pos, float yaw) { Machine = machine; Role = role; Prefab = prefab; Pos = pos; Yaw = yaw; }
    }

    // A vanilla thing that stands with the kitchen (a shelf, the well): by prefab name, or one of the mod's prefabs.
    public sealed class KitchenFurniture
    {
        public string Name;
        public uint Hash;        // 0 for a vanilla prefab found by Name
        public Vector3 Pos;      // house frame; with OnGround, y is the ground's height there
        public float Yaw;
        public bool OnGround;
        public float Pitch;      // turned about x after the yaw (the game's table is made lying on its back: -90)
        public KitchenFurniture(string name, uint hash, Vector3 pos, float yaw, bool onGround, float pitch = 0f) { Name = name; Hash = hash; Pos = pos; Yaw = yaw; OnGround = onGround; Pitch = pitch; }
    }

    // A window box outside the hall: the middle of its soil's top, which way it runs, and its length.
    public sealed class KitchenWindowBox
    {
        public Vector3 Soil;
        public bool AlongX;
        public float Length;
        public KitchenWindowBox(Vector3 soil, bool alongX, float length) { Soil = soil; AlongX = alongX; Length = length; }
    }

    // The house's frame: origin at the middle of the doorway on the floor, +z into the building, +x to the right as
    // you walk in, +y up. The room is Width x Depth inside, the front wall (with the doorway) at z = 0.
    public static class KitchenHouseLayout
    {
        public const float Width = 9f, Depth = 7f, WallHeight = 3.2f, Wall = 0.25f, DoorWidth = 1.8f, DoorHeight = 2.4f;
        public const float Top = 0.95f; // counter top
        public const float FloorLift = (float)KitchenPlace.FloorLift; // the floor is this far above the ground (clear of the grass); steps lead up

        // Machines, as seen from the doorway: grinding wheel on the left, mixing bowl at the back, oven on the right.
        public static readonly Vector3 LecternAt = new Vector3(-3.85f, 0f, 0.77f);
        public static readonly Vector3 GrinderAt = new Vector3(-3.9f, 0f, 3.5f), BowlAt = new Vector3(0f, 0f, 6.4f), OvenAt = new Vector3(3.85f, 0f, 4.5f);

        public static readonly List<KitchenSpot> Spots = new List<KitchenSpot>
        {
            // Grinder: counter along the left wall; you stand on its +x side.
            new KitchenSpot("grinder", "in1", Ids.KitchenSlot, GrinderAt + new Vector3(0.1f, Top, -0.45f), 90f),
            new KitchenSpot("grinder", "out", Ids.KitchenOutput, GrinderAt + new Vector3(0.15f, Top, 0.5f), 90f),
            // Both cranks turn about the house's x (the grinding wheel's axle); turned 180 degrees, their grip points +x.
            new KitchenSpot("grinder", "crank", Ids.KitchenCrank, GrinderAt + new Vector3(0.5f, Top + 0.2f, 0.05f), 180f),
            // Bowl: counter along the back wall; you stand on its -z side.
            new KitchenSpot("bowl", "in1", Ids.KitchenSlot, BowlAt + new Vector3(-0.65f, Top, 0f), 180f),
            new KitchenSpot("bowl", "in2", Ids.KitchenSlot, BowlAt + new Vector3(-0.35f, Top, -0.2f), 180f),
            new KitchenSpot("bowl", "in3", Ids.KitchenSlot, BowlAt + new Vector3(0.35f, Top, -0.2f), 180f),
            new KitchenSpot("bowl", "out", Ids.KitchenOutput, BowlAt + new Vector3(0.65f, Top, 0f), 180f),
            // On a post in front of the counter, to the right (a crank right in front of the bowl would sweep its rim).
            new KitchenSpot("bowl", "crank", Ids.KitchenCrank, BowlAt + new Vector3(0.14f, Top + 0.2f, -0.68f), 180f),
            // Oven: against the right wall; you stand on its -x side.
            // Oven: three slots on the hearth ledge in front of its mouth (any food; it cooks while the fire burns), and
            // the hearth part: the fire box below with its fuel slot (OvenHearth.cs).
            // The middle slot takes what's to be cooked; what comes out goes into the slot to its right, or when that's
            // taken, the one to its left.
            new KitchenSpot("oven", "in1", Ids.KitchenOvenSlot, OvenAt + new Vector3(-0.45f, Top, 0f), 270f),
            new KitchenSpot("oven", "out", Ids.KitchenOvenOutput, OvenAt + new Vector3(-0.45f, Top, 0.45f), 270f),
            new KitchenSpot("oven", "out2", Ids.KitchenOvenOutput, OvenAt + new Vector3(-0.45f, Top, -0.45f), 270f),
            new KitchenSpot("oven", "hearth", Ids.KitchenHearth, OvenAt, 0f),
        };

        // The game's things in the hall: four short shelves against the walls (a shelf's open side is its -z), the
        // game's table in the middle and one under the mixing bowl (sunk a little so the bowl rests on it), a
        // hanging lantern from the middle tie beam, and the game's water crate (the one outside the smithy, which
        // never runs dry) on the ground left of the steps.
        public static readonly List<KitchenFurniture> Furniture = new List<KitchenFurniture>
        {
            new KitchenFurniture(Ids.ShelfPrefab, 0, new Vector3(4.18f, 0f, 1.4f), 90f, false),
            new KitchenFurniture(Ids.ShelfPrefab, 0, new Vector3(-4.18f, 0f, 5.6f), 270f, false),
            new KitchenFurniture(Ids.ShelfPrefab, 0, new Vector3(-2.6f, 0f, 6.68f), 0f, false),
            new KitchenFurniture(Ids.ShelfPrefab, 0, new Vector3(2.2f, 0f, 6.68f), 0f, false),
            new KitchenFurniture(Ids.KitchenTableName, Ids.KitchenTable, new Vector3(0f, 0f, 3.2f), 0f, false, -90f),
            new KitchenFurniture(Ids.KitchenTableName, Ids.KitchenTable, new Vector3(0f, -0.08f, 6.43f), 0f, false, -90f),
            // The grinding wheel's table along the left wall (sunk the same, its top where the counter's was).
            new KitchenFurniture(Ids.KitchenTableName, Ids.KitchenTable, new Vector3(-3.91f, -0.08f, 3.5f), 90f, false, -90f),
            new KitchenFurniture(Ids.LanternPrefab, 0, new Vector3(0f, 2.96f, 3.5f), 0f, false),
            // The guide book on its lectern, in the corner left of the door, turned to face the room (its reading side
            // is its -z).
            new KitchenFurniture(Ids.KitchenLecternName, Ids.KitchenLectern, LecternAt, 225f, false),
            new KitchenFurniture(Ids.WaterCratePrefab, 0, new Vector3(-1.9f, 0f, -0.75f), 0f, true),
        };

        // What the cottage had outside it, taken away when the hall replaces it (what's on the shelves drops first).
        public static readonly List<KitchenFurniture> Retired = new List<KitchenFurniture>
        {
            new KitchenFurniture(Ids.KitchenWellName, Ids.KitchenWell, new Vector3(-2.3f, 0f, -1.3f), 0f, true),
            new KitchenFurniture("Shelf", 0, new Vector3(2.0f, 0f, -1.2f), 0f, true),
            new KitchenFurniture("Shelf", 0, new Vector3(4.2f, 0f, -1.2f), 0f, true),
            // The full-height shelves the hall had before its short ones.
            new KitchenFurniture("Shelf", 0, new Vector3(4.18f, 0f, 1.4f), 90f, false),
            new KitchenFurniture("Shelf", 0, new Vector3(-4.18f, 0f, 5.6f), 270f, false),
            new KitchenFurniture("Shelf", 0, new Vector3(-2.6f, 0f, 6.68f), 0f, false),
            new KitchenFurniture("Shelf", 0, new Vector3(2.2f, 0f, 6.68f), 0f, false),
            // The game's own table (solid only through meshes the server doesn't have: things fell through it).
            new KitchenFurniture(Ids.TablePrefab, 0, new Vector3(0f, 0f, 3.2f), 0f, false, -90f),
            new KitchenFurniture(Ids.TablePrefab, 0, new Vector3(0f, -0.08f, 6.43f), 0f, false, -90f),
            // The lectern's first place, beside the door.
            new KitchenFurniture(Ids.KitchenLecternName, Ids.KitchenLectern, new Vector3(-2.4f, 0f, 1.3f), 270f, false),
        };

        // The window boxes under the front and side windows (the hall's, FarmPrefabs.TownHall): the middle of their soil.
        public static readonly List<KitchenWindowBox> WindowBoxes = new List<KitchenWindowBox>
        {
            new KitchenWindowBox(new Vector3(-2.8f, 1.3f, -0.285f), true, 1.0f),
            new KitchenWindowBox(new Vector3(2.8f, 1.3f, -0.285f), true, 1.0f),
            new KitchenWindowBox(new Vector3(-4.91f, 1.3f, 3.0f), false, 1.0f),
            new KitchenWindowBox(new Vector3(-4.91f, 1.3f, 6.1f), false, 1.0f),
            new KitchenWindowBox(new Vector3(4.91f, 1.3f, 3.0f), false, 1.0f),
            new KitchenWindowBox(new Vector3(4.91f, 1.3f, 6.1f), false, 1.0f),
        };

        // Where the bowl's water goes (the pour hook looks here), in the house frame.
        public static Vector3 BowlCenter { get { return BowlAt + new Vector3(0f, Top + 0.08f, 0f); } }
    }
}
