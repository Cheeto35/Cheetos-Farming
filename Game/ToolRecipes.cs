using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Alta.Crafting;
using Alta.Pages;
using HarmonyLib;
using UnityEngine;

namespace CheetosFarming
{
    // Crafting-table recipes: the Watering Can, built in its own shape (Core/CanBuild) from plates, buckles and leather
    // straps, each piece taking its material and nailing from a game piece of the same stuff. The table builds
    // whatever recipe page is placed on it, and the station spawns the recipe's result when it's done. The recipe
    // goes into every recipe book that has the cauldron's page.
    // (The Hoe and the Pitchfork aren't made here: their heads are smithed, see Smithing.cs.)
    public static class ToolRecipes
    {
        public const uint KitchenKitRecipe = 52692;
        const string Barrel = "Barrel Bag Recipe";
        public static bool Done;
        public static readonly List<string> Registered = new List<string>();

        static object Copy(object o) { return AccessTools.Method(typeof(object), "MemberwiseClone").Invoke(o, null); }

        public static void Register()
        {
            if (Done || !FarmPrefabs.Done) return;
            Alta.HashedGeneralValue<GenericCraftingRecipe>.CheckItems();
            var items = Traverse.Create(typeof(Alta.HashedGeneralValue<GenericCraftingRecipe>)).Field("items").GetValue() as IDictionary;
            if (items == null || items.Count == 0) return;
            Done = true;
            try
            {
                // The watering can is made at the crafting table; the table spawns the can when it's done.
                GenericCraftingRecipe like = Find(Ids.WateringCanRecipeLike);
                if (like == null) Main.Log.Error("no '" + Ids.WateringCanRecipeLike + "', so the watering can has no recipe");
                else if (FarmPrefabs.Get(Ids.WateringCan) == null) Main.Log.Error("no watering can prefab, so it has no recipe");
                else Make(items, like, Ids.WateringCanRecipe, "Watering Can Recipe", Ids.WateringCan, CanPieces(like));
            }
            catch (Exception e) { Main.Log.Error("watering can recipe failed: " + e); }
        }

        public static GenericCraftingRecipe CanRecipe;

        // The can, built piece by piece in its own shape (Core/CanBuild: body plate; 3 ring buckles, 6 nails round
        // each, twice the game's time to nail them; spout plate, 1 nail each side of its base; handle and grip
        // buckles, 1 nail at each end; a leather strap round each, 1 nail). Each step is a level of the build (the table wants every piece of a level before
        // the next). The material, look and nailing of each piece come from a game piece of the same stuff: the medium
        // cauldron's plate and buckles, a bag's leather wrap.
        static GenericCraftingPieceDefinition[] CanPieces(GenericCraftingRecipe cauldron)
        {
            int plate = Array.FindIndex(cauldron.Pieces, x => Source(x) == "Hard Plate Metal Medium Square" && HasNails(x));
            if (plate < 0) plate = Array.FindIndex(cauldron.Pieces, x => Source(x) == "Hard Plate Metal Medium Square");
            int bits = Array.FindIndex(cauldron.Pieces, x => Source(x) == "Hard Metal Small Bits" && HasNails(x));
            GenericCraftingPieceDefinition strap = StrapPiece("standard_bag_handle_wraps_LOD0");
            if (plate < 0 || bits < 0 || strap == null) throw new Exception("no plate, buckle or leather strap piece to copy");
            var list = new List<GenericCraftingPieceDefinition>();
            List<CanPart> parts = CanBuild.Parts();
            int[] slots = CanResultHashes();
            for (int i = 0; i < parts.Count; i++)
            {
                CanPart part = parts[i];
                GenericCraftingPieceDefinition d = part.Source == "plate" ? Piece(cauldron, plate) : part.Source == "bits" ? Piece(cauldron, bits) : Copy(strap);
                d.level = part.Level;
                d.hash = unchecked((int)(Ids.WateringCanRecipe * 16 + i));
                d.position.position = Vector3.zero;
                d.position.rotation = Quaternion.identity;
                d.position.scale = Vector3.one;
                Mesh m = PieceMesh(part, "farm_can_" + part.Name.Replace(' ', '_'));
                d.mesh = m;
                d.collisionMesh = m;
                if (d.nailSettings == null) d.nailSettings = (NailSettings)Copy(cauldron.Pieces[bits].nailSettings);
                d.nailSettings.nails = part.Nails.Select(n => Nail(n)).ToArray();
                d.nailSettings.nailTime *= part.NailTimeScale;
                // The finished can keeps this piece's material in its own slot (and takes it back from there when
                // the can is put back on the table), so each part of the can shows what it was made of.
                int slot = CanBuild.ResultSlot(i);
                if (slots != null && slot >= 0 && slot < slots.Length) d.resultHash = slots[slot];
                list.Add(d);
            }
            return list.ToArray();
        }

        // The finished can's material slots (the game's wooden bucket's, which the can is copied from), in order.
        static int[] CanResultHashes()
        {
            Alta.Networking.NetworkPrefab can = FarmPrefabs.Get(Ids.WateringCan);
            GenericCraftingResult r = can != null ? can.GetComponent<GenericCraftingResult>() : null;
            int[] hashes = r != null ? Traverse.Create(r).Field("hashes").GetValue<int[]>() : null;
            if (hashes == null || hashes.Length < 11) { Main.Log.Warning("the watering can has no material slots, so it shows iron whatever it's made of"); return null; }
            return hashes;
        }

        static bool HasNails(GenericCraftingPieceDefinition d) { return d.nailSettings != null && d.nailSettings.nails != null && d.nailSettings.nails.Length > 0 && d.nailSettings.nailDefinition != null; }

        static GenericCraftingPieceDefinition Copy(GenericCraftingPieceDefinition src)
        {
            var d = (GenericCraftingPieceDefinition)Copy((object)src);
            d.position = (SerializedTransform)Copy(d.position);
            if (d.nailSettings != null) d.nailSettings = (NailSettings)Copy(d.nailSettings);
            return d;
        }

        static SerializedTransform Nail(CanNail n)
        {
            var t = (SerializedTransform)Activator.CreateInstance(typeof(SerializedTransform), true);
            t.position = new Vector3(n.At.X, n.At.Y, n.At.Z);
            t.rotation = Quaternion.LookRotation(new Vector3(n.Dir.X, n.Dir.Y, n.Dir.Z), Mathf.Abs(n.Dir.Y) > 0.9f ? Vector3.forward : Vector3.up);
            t.scale = Vector3.one;
            return t;
        }

        // Both faces, so it shows and is hit from either side.
        public static Mesh PieceMesh(CanPart part, string name)
        {
            int n = part.Positions.Count;
            var verts = new Vector3[n * 2];
            for (int i = 0; i < n; i++) verts[i] = verts[n + i] = new Vector3(part.Positions[i].X, part.Positions[i].Y, part.Positions[i].Z);
            var tris = new int[part.Triangles.Count * 2];
            for (int i = 0; i < part.Triangles.Count; i += 3)
            {
                tris[i] = part.Triangles[i]; tris[i + 1] = part.Triangles[i + 1]; tris[i + 2] = part.Triangles[i + 2];
                int j = part.Triangles.Count + i;
                tris[j] = n + part.Triangles[i]; tris[j + 1] = n + part.Triangles[i + 2]; tris[j + 2] = n + part.Triangles[i + 1];
            }
            var m = new Mesh { name = name, vertices = verts, triangles = tris };
            // Wrapped round the can (the piece's metal or leather texture runs round it and up it).
            var uv = new Vector2[verts.Length];
            for (int i = 0; i < verts.Length; i++) uv[i] = new Vector2(Mathf.Atan2(verts[i].z, verts[i].x) / (2f * Mathf.PI) + 0.5f, verts[i].y / 0.4f);
            m.uv = uv;
            m.RecalculateNormals();
            m.RecalculateBounds();
            UnityEngine.Object.DontDestroyOnLoad(m);
            return m;
        }

        static string Source(GenericCraftingPieceDefinition d)
        {
            var src = Traverse.Create(d).Field("source").GetValue() as UnityEngine.Object;
            return src != null ? src.name : "";
        }

        // A leather strap piece (Soft Fabric Medium Strips) from any recipe, by its shape's name.
        static GenericCraftingPieceDefinition StrapPiece(string mesh)
        {
            foreach (GenericCraftingRecipe r in Alta.HashedGeneralValue<GenericCraftingRecipe>.All)
            {
                if (r == null || r.Pieces == null) continue;
                for (int i = 0; i < r.Pieces.Length; i++)
                {
                    var m = Traverse.Create(r.Pieces[i]).Field("mesh").GetValue() as Mesh;
                    if (m != null && m.name == mesh && Source(r.Pieces[i]) == "Soft Fabric Medium Strips") return Piece(r, i);
                }
            }
            return null;
        }

        static GenericCraftingRecipe Find(string name)
        {
            return Alta.HashedGeneralValue<GenericCraftingRecipe>.All.FirstOrDefault(r => r != null && r.name == name);
        }

        static GenericCraftingPieceDefinition Piece(GenericCraftingRecipe r, int i)
        {
            var d = (GenericCraftingPieceDefinition)Copy(r.Pieces[i]);
            d.position = (SerializedTransform)Copy(d.position);
            if (d.nailSettings != null)
            {
                d.nailSettings = (NailSettings)Copy(d.nailSettings);
                if (d.nailSettings.nails != null) d.nailSettings.nails = d.nailSettings.nails.Select(n => (SerializedTransform)Copy(n)).ToArray();
            }
            return d;
        }

        static void Make(IDictionary items, GenericCraftingRecipe like, uint hash, string name, uint result, GenericCraftingPieceDefinition[] pieces)
        {
            if (items.Contains(hash))
            {
                var have = items[hash] as GenericCraftingRecipe;
                Main.Log.Error("recipe id " + hash + " is already used by '" + (have != null ? have.name : "?") + "', so there's no " + name);
                return;
            }
            GenericCraftingRecipe r = UnityEngine.Object.Instantiate(like);
            r.name = name;
            UnityEngine.Object.DontDestroyOnLoad(r);
            Traverse.Create(r).Field("hash").SetValue(unchecked((int)hash));
            Traverse.Create(r).Field("resultHash").SetValue(result);
            Traverse.Create(r).Field("pieces").SetValue(pieces);
            items[hash] = r;
            if (hash == Ids.WateringCanRecipe)
            {
                CanRecipe = r;
                // Its page shows the can, where the cauldron's shows the cauldron (same place and size).
                Glyph can = GuideBook.Drawing("watering_can");
                var mine = Traverse.Create(r).Field("uniqueGlyphs");
                var theirs = mine.GetValue<Glyph.Positioning[]>();
                if (can != null && theirs != null && theirs.Length > 0)
                    mine.SetValue(new[] { new Glyph.Positioning(can, theirs[0].Position, theirs[0].Rotation, theirs[0].Scale) });
            }
            var byName = Traverse.Create(typeof(Alta.HashedGeneralValue<GenericCraftingRecipe>)).Field("itemsByName").GetValue() as IDictionary;
            if (byName != null) byName[name] = r;
            Traverse.Create(typeof(GenericCraftingRecipe)).Field("mappedResult").SetValue(null);

            int books = 0;
            foreach (PageCollection c in Alta.HashedGeneralValue<PageCollection>.All)
            {
                var bases = Traverse.Create(c).Field("pageBases");
                var arr = bases.GetValue<UnityEngine.Object[]>();
                if (arr == null || !arr.Contains(like) || arr.Contains(r)) continue;
                bases.SetValue(arr.Concat(new UnityEngine.Object[] { r }).ToArray());
                books++;
            }
            string line = "recipe '" + name + "' (" + hash + ") -> " + result + ", " + pieces.Length + " pieces, in " + books + " book(s)";
            Registered.Add(line);
            Main.Log.Msg(line);
        }
    }
}
