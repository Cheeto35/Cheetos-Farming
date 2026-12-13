using System;
using System.Collections.Generic;
using System.Linq;
using Alta.Inventory;
using Alta.Networking;
using HarmonyLib;
using UnityEngine;

namespace CheetosFarming
{
    // The town kitchen's prefabs:
    //   Kitchen House: the kitchen cottage model with its machines (grinding wheel, mixing bowl, oven) and solid
    //     boxes from its collision model; or, if the models are missing, a cottage of painted blocks.
    //   Kitchen Slot / Kitchen Fuel Slot: the Coin Press's input dock on its own (food / fuel).
    //   Kitchen Output: the Coin Press's output dock on its own.
    //   Kitchen Crank: the Crafting Deck's crank on its own, with the kitchen crank model.
    //   Kitchen Bowl Water / Kitchen Oven Fire: looks the server shows while the bowl has water / the oven burns.
    // KitchenSite places one house and the parts at the house's spots; KitchenMachines runs them.
    public static partial class FarmPrefabs
    {
        static void KitchenBuildingPrefabs()
        {
            KitchenHousePrefab();
            KitchenDockPart(Ids.KitchenSlot, Ids.KitchenSlotName, "Input", false);
            KitchenDockPart(Ids.KitchenFuelSlot, Ids.KitchenFuelSlotName, "Input", true);
            KitchenDockPart(Ids.KitchenOutput, Ids.KitchenOutputName, "Output", false);
            KitchenDockPart(Ids.KitchenOvenSlot, Ids.KitchenOvenSlotName, "Input", false, true);
            KitchenDockPart(Ids.KitchenOvenOutput, Ids.KitchenOvenOutputName, "Output", false, true);
            KitchenHearthPrefab();
            KitchenCrankPrefab();
            KitchenEffectPrefab(Ids.KitchenWater, Ids.KitchenWaterName, "kitchen_bowl.obj", "bowl_water");
            KitchenEffectPrefab(Ids.KitchenFire, Ids.KitchenFireName, "kitchen_oven.obj", "oven_fire");
            KitchenWellPrefab();
            KitchenTablePrefab();
            PouchesSitDown();
        }

        // The kitchen's slots hold things at their middle; a pouch (seeds, flour, cornmeal, or the game's pouch with a
        // stack in it) has its origin at its bottom, so it stood half out of the slot's bubble. In the kitchen's slots
        // only, pouches sit this much lower.
        const float PouchDrop = 0.06f;
        static void PouchesSitDown()
        {
            var items = new List<Item>();
            foreach (CropDef d in Main.BuiltInCrops.All)
            {
                NetworkPrefab s = Get(d.SeedHash);
                Pickup pk = s != null ? s.GetComponent<Pickup>() : null;
                if (pk != null && pk.Item != null) items.Add(pk.Item);
            }
            foreach (string n in new[] { "Flour", "Cornmeal" })
            {
                NetworkPrefab s = Named(n);
                Pickup pk = s != null ? s.GetComponent<Pickup>() : null;
                if (pk != null && pk.Item != null) items.Add(pk.Item);
            }
            NetworkPrefab pouch = Compat.FindPrefab("Pouch");
            Pickup pp = pouch != null ? pouch.GetComponent<Pickup>() : null;
            if (pp != null && pp.Item != null) items.Add(pp.Item);
            foreach (Item it in items.Distinct())
            {
                var tr = Traverse.Create(it);
                var normal = tr.Field("normalPositioning").GetValue<Item.DockPositioning>();
                Vector3 at = normal != null ? normal.StorePosition : Vector3.zero, turn = normal != null ? normal.StoreEuler : Vector3.zero;
                var custom = (tr.Field("customPositions").GetValue<Item.CustomDockPositioning[]>() ?? new Item.CustomDockPositioning[0]).ToList();
                foreach (PickupDockSettings s in DockSettings.Values)
                    if (!custom.Any(c => c != null && c.Type == s)) custom.Add(new Item.CustomDockPositioning(s, at + Vector3.down * PouchDrop, turn));
                tr.Field("customPositions").SetValue(custom.ToArray());
            }
        }

        // The game's table, solid with boxes: its own solid shape is its meshes, which the server doesn't have (things
        // put on it fell through, and the kitchen couldn't tell it was there). Boxes measured from the meshes, in the
        // frame of its "Collision" node; layer Wall, so players walk into it too.
        static readonly float[][] TableBoxes =
        {
            new[] { 0.013f, 0.927f, -0.002f, 1.013f, 0.077f, 0.592f },   // top
            new[] { 0.85f, 0.437f, 0.449f, 0.085f, 0.436f, 0.085f }, new[] { 0.85f, 0.437f, -0.45f, 0.085f, 0.436f, 0.085f },
            new[] { -0.85f, 0.437f, 0.45f, 0.085f, 0.436f, 0.085f }, new[] { -0.85f, 0.437f, -0.45f, 0.085f, 0.436f, 0.085f },
            new[] { 0.001f, 0.554f, 0.444f, 0.779f, 0.053f, 0.053f }, new[] { 0.001f, 0.554f, -0.447f, 0.779f, 0.053f, 0.053f },
            new[] { 0.85f, 0.302f, 0.001f, 0.048f, 0.05f, 0.377f }, new[] { -0.85f, 0.302f, 0.001f, 0.048f, 0.05f, 0.377f },
        };

        static void KitchenTablePrefab()
        {
            if (!Free(Ids.KitchenTable, Ids.KitchenTableName)) return;
            NetworkPrefab src = Compat.FindPrefab(Ids.TablePrefab);
            if (src == null) { Main.Log.Error("no '" + Ids.TablePrefab + "', so the kitchen has no tables"); return; }
            NetworkPrefab t = Clone(src, Ids.KitchenTableName, Ids.KitchenTable);
            Transform col = t.transform.Find("Collision");
            if (col == null) { Main.Log.Error(Ids.TablePrefab + " has no 'Collision', so the kitchen's tables aren't solid"); return; }
            foreach (Transform ch in col.Cast<Transform>().ToList()) UnityEngine.Object.DestroyImmediate(ch.gameObject);
            int wall = LayerMask.NameToLayer("Wall");
            foreach (float[] b in TableBoxes)
            {
                var g = new GameObject("Box");
                g.transform.SetParent(col, false);
                if (wall >= 0) g.layer = wall;
                var bc = g.AddComponent<BoxCollider>();
                bc.center = new Vector3(b[0], b[1], b[2]);
                bc.size = new Vector3(b[3] * 2f, b[4] * 2f, b[5] * 2f);
            }
            // The game's placed table breaks when hit (2 health), and even with the hits turned off it still sounds
            // and sparks like something taking damage. The kitchen's are like the tables in the town's buildings:
            // nothing on them takes hits at all (no impact detector, no health).
            foreach (Alta.Impact.ImpactDetector d in t.GetComponentsInChildren<Alta.Impact.ImpactDetector>(true)) UnityEngine.Object.DestroyImmediate(d);
            foreach (HealthObject h in t.GetComponentsInChildren<HealthObject>(true)) UnityEngine.Object.DestroyImmediate(h);
            if (t.GetComponentInChildren<HealthObject>(true) != null || t.GetComponentInChildren<Alta.Impact.ImpactDetector>(true) != null)
                Main.Log.Warning("the kitchen table kept its health or impact detector");
            FixBehaviours(t);
            Publish(Ids.KitchenTable, t, Ids.TablePrefab + " (solid boxes, can't be broken)");
        }

        static void KitchenHousePrefab()
        {
            if (!Free(Ids.KitchenHouse, Ids.KitchenHouseName)) return;
            NetworkPrefab table = Compat.FindPrefab(Ids.KitchenBase);
            if (table == null) { Main.Log.Error("no '" + Ids.KitchenBase + "', so there's no kitchen house"); return; }
            NetworkPrefab h = Clone(table, Ids.KitchenHouseName, Ids.KitchenHouse);
            foreach (Transform ch in h.transform.Cast<Transform>().ToList()) UnityEngine.Object.DestroyImmediate(ch.gameObject);
            KeepOnly(h, c => c.gameObject == h.gameObject && (c is NetworkEntity || c is NetworkPrefab || c is Rigidbody || c.GetType().Name == "ChunkDetector"));
            Rigidbody rb = h.GetComponent<Rigidbody>();
            if (rb != null) { rb.isKinematic = true; rb.useGravity = false; }
            if (HouseModelsThere()) ModelHouse(h);
            else { HouseShell(h); HouseBodies(h); }
            h.gameObject.AddComponent<KitchenHouseMarker>();
            FixBehaviours(h);
            Publish(Ids.KitchenHouse, h, Ids.KitchenBase);
        }

        // A kitchen slot: the Coin Press's output dock on its own (the game's slot with a bubble and a count; the
        // press's input has neither), with the kitchen's rules: inputs take what the recipes use (from the press's
        // input rules), the fuel slot the smelter's fuels, outputs only hand things out.
        static void KitchenDockPart(uint hash, string name, string role, bool fuel, bool anyFood = false)
        {
            const string dockName = "Output";
            if (!Free(hash, name)) return;
            NetworkPrefab press = Compat.FindPrefab(Ids.SlotBase);
            if (press == null) { Main.Log.Error("no '" + Ids.SlotBase + "', so there's no " + name); return; }
            NetworkPrefab t = Clone(press, name, hash);
            Transform keep = t.transform.Find(dockName);
            if (keep == null) { Main.Log.Error(Ids.SlotBase + " has no '" + dockName + "' dock, so there's no " + name); return; }
            PruneChildren(t, x => x == keep || x.name.StartsWith("DockVisual"));
            KeepOnly(t, c => c.gameObject != t.gameObject || c is NetworkEntity || c is NetworkPrefab);
            // The slot's box sits on the surface at the part's origin (centred there, half of it sank into the tray),
            // its bubble's face (where the count shows) towards the part's -z, as the press's output faces its user.
            keep.localRotation = Quaternion.Euler(0f, 180f, 0f);
            BoxCollider box = keep.GetComponent<BoxCollider>();
            keep.localPosition = box != null ? new Vector3(box.center.x, box.size.y / 2 - box.center.y, box.center.z) : Vector3.zero;
            PickupDock dock = keep.GetComponent<PickupDock>();
            Transform input = press.transform.Find("Input");
            PickupDock inputDock = input != null ? input.GetComponent<PickupDock>() : null;
            bool output = role == "Output";
            PickupDockSettings like = output || inputDock == null ? (dock != null ? dock.Settings : null) : inputDock.Settings;
            if (dock != null) Traverse.Create(dock).Field("settings").SetValue(anyFood ? AnyFoodSettings(name, output) : KitchenDockSettings(like, name, fuel, output));
            t.gameObject.AddComponent<KitchenPartMarker>();
            FixBehaviours(t);
            Publish(hash, t, Ids.SlotBase + " (" + dockName + ")");
        }

        static void KitchenCrankPrefab()
        {
            if (!Free(Ids.KitchenCrank, Ids.KitchenCrankName)) return;
            NetworkPrefab deck = Compat.FindPrefab(Ids.CrankBase);
            if (deck == null) { Main.Log.Error("no '" + Ids.CrankBase + "', so there's no kitchen crank"); return; }
            NetworkPrefab t = Clone(deck, Ids.KitchenCrankName, Ids.KitchenCrank);
            Transform body = t.transform.Find("Crafting_Deck_01");
            Transform hub = body != null ? body.Find("Crafting_Deck_Crank_NULL") : null;
            if (hub == null) { Main.Log.Error(Ids.CrankBase + " has no crank, so there's no kitchen crank"); return; }
            PruneChildren(t, x => x == body);
            foreach (Transform ch in body.Cast<Transform>().ToList())
                if (ch != hub && !ch.name.StartsWith("Rotation Center")) DestroyEntitiesIn(t, ch);
            KeepOnly(t, c => c.gameObject != t.gameObject || c is NetworkEntity || c is NetworkPrefab);
            // The hub sits at the root's origin, its axle along the root's x.
            body.localPosition = -hub.localPosition;
            ModelCrank(t, body, hub);
            t.gameObject.AddComponent<KitchenPartMarker>();
            FixBehaviours(t);
            Publish(Ids.KitchenCrank, t, Ids.CrankBase + " (crank)");
        }

        // ---- the house: a small cottage of painted blocks in the town's colours ----
        static readonly Color WallColor = new Color(0.86f, 0.8f, 0.66f), BeamColor = new Color(0.33f, 0.21f, 0.12f),
            FloorColor = new Color(0.55f, 0.37f, 0.22f), RoofColor = new Color(0.62f, 0.2f, 0.17f),
            StoneColor = new Color(0.62f, 0.62f, 0.6f), BrickColor = new Color(0.58f, 0.3f, 0.22f), ClayColor = new Color(0.78f, 0.52f, 0.35f),
            SootColor = new Color(0.12f, 0.1f, 0.09f), TrayColor = new Color(0.72f, 0.55f, 0.36f);

        static void HouseShell(NetworkPrefab h)
        {
            const float W = KitchenHouseLayout.Width, D = KitchenHouseLayout.Depth, H = KitchenHouseLayout.WallHeight, T = KitchenHouseLayout.Wall;
            const float DW = KitchenHouseLayout.DoorWidth, DH = KitchenHouseLayout.DoorHeight;
            var shell = new GameObject("Shell");
            shell.transform.SetParent(h.transform, false);
            float ow = W + 2 * T, side = (ow - DW) / 2, zb = D + T / 2, zf = -T / 2;
            // The floor sits FloorLift above the ground (the house is spawned that much up), above the grass; walls and
            // posts reach B below the floor so uneven ground never shows a gap under them.
            const float B = KitchenHouseLayout.FloorLift + 0.4f;
            Block(shell, "Floor", new Vector3(0f, -B / 2, D / 2), new Vector3(ow, B, D + 2 * T), 0f, FloorColor);
            // Two steps up to the doorway.
            Block(shell, "Step", new Vector3(0f, -B / 2 - KitchenHouseLayout.FloorLift / 3, zf - T / 2 - 0.25f), new Vector3(DW + 0.4f, B, 0.5f), 0f, BeamColor);
            Block(shell, "Step", new Vector3(0f, -B / 2 - KitchenHouseLayout.FloorLift * 2 / 3, zf - T / 2 - 0.75f), new Vector3(DW + 0.4f, B, 0.5f), 0f, BeamColor);
            Block(shell, "Back Wall", new Vector3(0f, (H - B) / 2, zb), new Vector3(ow, H + B, T), 0f, WallColor);
            Block(shell, "Left Wall", new Vector3(-W / 2 - T / 2, (H - B) / 2, D / 2), new Vector3(T, H + B, D), 0f, WallColor);
            Block(shell, "Right Wall", new Vector3(W / 2 + T / 2, (H - B) / 2, D / 2), new Vector3(T, H + B, D), 0f, WallColor);
            Block(shell, "Front Wall Left", new Vector3(-(DW / 2 + side / 2), (H - B) / 2, zf), new Vector3(side, H + B, T), 0f, WallColor);
            Block(shell, "Front Wall Right", new Vector3(DW / 2 + side / 2, (H - B) / 2, zf), new Vector3(side, H + B, T), 0f, WallColor);
            Block(shell, "Over Door", new Vector3(0f, (DH + H) / 2, zf), new Vector3(DW, H - DH, T), 0f, WallColor);
            // Timber: corner posts, door posts, a beam along the top of each long wall and one at knee height.
            foreach (float x in new[] { -ow / 2, ow / 2 })
                foreach (float z in new[] { zf, zb })
                    Block(shell, "Post", new Vector3(x, (H - B) / 2, z), new Vector3(0.28f, H + B + 0.05f, 0.28f), 0f, BeamColor);
            foreach (float x in new[] { -DW / 2, DW / 2 })
                Block(shell, "Door Post", new Vector3(x, DH / 2, zf), new Vector3(0.16f, DH, 0.3f), 0f, BeamColor);
            Block(shell, "Door Beam", new Vector3(0f, DH + 0.08f, zf), new Vector3(DW + 0.2f, 0.16f, 0.3f), 0f, BeamColor);
            foreach (float z in new[] { zf, zb })
            {
                Block(shell, "Top Beam", new Vector3(0f, H, z), new Vector3(ow + 0.1f, 0.18f, 0.3f), 0f, BeamColor);
                Block(shell, "Band", new Vector3(z == zf ? -(DW / 2 + side / 2) : 0f, 1.0f, z), new Vector3(z == zf ? side : ow, 0.12f, 0.26f), 0f, BeamColor);
                if (z == zf) Block(shell, "Band", new Vector3(DW / 2 + side / 2, 1.0f, z), new Vector3(side, 0.12f, 0.26f), 0f, BeamColor);
            }
            foreach (float x in new[] { -ow / 2, ow / 2 })
            {
                Block(shell, "Top Beam", new Vector3(x, H, D / 2), new Vector3(0.3f, 0.18f, D + T), 0f, BeamColor);
                Block(shell, "Band", new Vector3(x, 1.0f, D / 2), new Vector3(0.26f, 0.12f, D + T), 0f, BeamColor);
            }
            // Gable roof, ridge running front to back, with an overhang; the gable ends are stepped walls.
            const float rise = 1.4f, over = 0.35f;
            float run = ow / 2 + over;
            float ang = Mathf.Atan2(rise, ow / 2) * Mathf.Rad2Deg;
            float slope = run / Mathf.Cos(ang * Mathf.Deg2Rad);
            float drop = Mathf.Tan(ang * Mathf.Deg2Rad) * run;
            foreach (int sgn in new[] { -1, 1 })
                Block(shell, "Roof", new Vector3(sgn * run / 2, H + rise - drop / 2 + 0.07f, D / 2), new Vector3(slope + 0.05f, 0.14f, D + 2 * T + 2 * over), -sgn * ang, RoofColor);
            Block(shell, "Ridge", new Vector3(0f, H + rise + 0.1f, D / 2), new Vector3(0.22f, 0.22f, D + 2 * T + 2 * over + 0.05f), 0f, BeamColor);
            const int steps = 5;
            foreach (float z in new[] { zf, zb })
                for (int i = 0; i < steps; i++)
                {
                    float y0 = rise * i / steps, w = ow * (1f - (i + 0.5f) / steps);
                    Block(shell, "Gable", new Vector3(0f, H + y0 + rise / steps / 2, z), new Vector3(w, rise / steps, T), 0f, WallColor);
                }
        }

        // One solid block of the house: a box collider everywhere, a painted cube in players' games.
        static void Block(GameObject parent, string name, Vector3 pos, Vector3 size, float rollZ, Color c)
        {
            Block(parent, name, pos, size, Quaternion.Euler(0f, 0f, rollZ), c, PrimitiveType.Cube);
        }

        static void Block(GameObject parent, string name, Vector3 pos, Vector3 size, Quaternion rot, Color c, PrimitiveType shape)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent.transform, false);
            g.transform.localPosition = pos;
            g.transform.localRotation = rot;
            g.transform.localScale = size;
            g.AddComponent<BoxCollider>();
            if (Main.IsServer) return;
            g.AddComponent<MeshFilter>().sharedMesh = PrimitiveMesh(shape);
            g.AddComponent<MeshRenderer>().sharedMaterial = PaintedMaterial(c);
        }

        static readonly Dictionary<PrimitiveType, Mesh> Primitives = new Dictionary<PrimitiveType, Mesh>();
        static Mesh PrimitiveMesh(PrimitiveType t)
        {
            if (t == PrimitiveType.Cube) return CubeMesh();
            Mesh m;
            if (Primitives.TryGetValue(t, out m) && m != null) return m;
            GameObject g = GameObject.CreatePrimitive(t);
            m = g.GetComponent<MeshFilter>().sharedMesh;
            UnityEngine.Object.DestroyImmediate(g);
            Primitives[t] = m;
            return m;
        }

        static readonly Dictionary<Color, Material> Painted = new Dictionary<Color, Material>();
        // A material of one even colour (the dirt chunks' material, every colour texture painted, a flat normal map).
        static Material PaintedMaterial(Color c)
        {
            Material m;
            if (Painted.TryGetValue(c, out m) && m != null) return m;
            Renderer like = DirtChunks().Select(x => x.GetComponent<Renderer>()).FirstOrDefault(r => r != null && r.sharedMaterial != null);
            m = like != null ? new Material(like.sharedMaterial) : new Material(Shader.Find("Standard"));
            m.name = "Cheetos Farming paint";
            m.hideFlags = HideFlags.DontUnloadUnusedAsset;
            foreach (string n in m.GetTexturePropertyNames())
            {
                string low = n.ToLowerInvariant();
                if (low.Contains("normal") || low.Contains("bump")) { m.SetTexture(n, FlatNormal()); continue; }
                if (low.Contains("mask") || low.Contains("noise")) continue;
                m.SetTexture(n, Solid(c));
            }
            if (m.HasProperty("_Color")) m.color = Color.white;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            Painted[c] = m;
            return m;
        }

        // The machine bodies built into the house: counters, the grinding wheel, the bowl and the oven.
        static void HouseBodies(NetworkPrefab h)
        {
            Vector3 g = KitchenHouseLayout.GrinderAt, b = KitchenHouseLayout.BowlAt, o = KitchenHouseLayout.OvenAt;
            const float top = KitchenHouseLayout.Top;
            Part(h, "Grinder Counter", "Placed Table", g, Quaternion.Euler(-90f, 90f, 0f), Vector3.one);
            Part(h, "Bowl Counter", "Placed Table", b, Quaternion.Euler(-90f, 0f, 0f), Vector3.one);
            Part(h, "Mixing Bowl", "Wooden Bowl", KitchenHouseLayout.BowlCenter - new Vector3(0f, 0.08f, 0f), Quaternion.identity, Vector3.one * 2.5f);
            var bodies = new GameObject("Machine Bodies");
            bodies.transform.SetParent(h.transform, false);
            // Grinding wheel: an upright stone disc on an axle, facing you as you stand at the counter.
            Block(bodies, "Grinding Wheel", g + new Vector3(-0.1f, top + 0.3f, 0.05f), new Vector3(0.6f, 0.07f, 0.6f), Quaternion.Euler(0f, 0f, 90f), StoneColor, PrimitiveType.Cylinder);
            Block(bodies, "Wheel Axle", g + new Vector3(-0.1f, top + 0.3f, 0.05f), new Vector3(0.08f, 0.2f, 0.08f), Quaternion.Euler(0f, 0f, 90f), BeamColor, PrimitiveType.Cylinder);
            Block(bodies, "Wheel Stand", g + new Vector3(-0.1f, top + 0.13f, 0.05f), new Vector3(0.3f, 0.26f, 0.12f), Quaternion.identity, BeamColor, PrimitiveType.Cube);
            // Oven: a brick base, a clay dome with a dark mouth facing the room, and a small chimney.
            Vector3 ov = o + new Vector3(0.15f, 0f, 0f);
            Block(bodies, "Oven Base", ov + new Vector3(0f, 0.35f, 0f), new Vector3(0.9f, 0.7f, 1.1f), Quaternion.identity, BrickColor, PrimitiveType.Cube);
            Block(bodies, "Oven Dome", ov + new Vector3(0f, 0.7f, 0f), new Vector3(0.85f, 0.8f, 1.0f), Quaternion.identity, ClayColor, PrimitiveType.Sphere);
            Block(bodies, "Oven Mouth", ov + new Vector3(-0.42f, 0.82f, 0f), new Vector3(0.06f, 0.26f, 0.36f), Quaternion.identity, SootColor, PrimitiveType.Cube);
            Block(bodies, "Chimney", ov + new Vector3(0.15f, 1.2f, 0.2f), new Vector3(0.18f, 0.4f, 0.18f), Quaternion.identity, BrickColor, PrimitiveType.Cube);
            // A tray under every slot, so you can see where things go (outputs darker).
            foreach (KitchenSpot sp in KitchenHouseLayout.Spots)
            {
                if (sp.Role == "crank") continue;
                Color c = sp.Role == "out" ? BeamColor : sp.Role == "fuel" ? SootColor : TrayColor;
                Block(bodies, "Tray " + sp.Machine + " " + sp.Role, sp.Pos - new Vector3(0f, 0.01f, 0f), new Vector3(0.26f, 0.02f, 0.26f), Quaternion.Euler(0f, sp.Yaw, 0f), c, PrimitiveType.Cube);
            }
        }

        // Removes the root's children that "keep" says no to, with the networked parts inside them.
        static void PruneChildren(NetworkPrefab t, Func<Transform, bool> keep)
        {
            foreach (Transform ch in t.transform.Cast<Transform>().ToList())
                if (!keep(ch)) DestroyEntitiesIn(t, ch);
        }

        static void DestroyEntitiesIn(NetworkPrefab t, Transform sub)
        {
            List<NetworkEntity> embedded = Compat.EmbeddedEntities(t);
            if (embedded != null)
                foreach (NetworkEntity e in sub.GetComponentsInChildren<NetworkEntity>(true)) embedded.Remove(e);
            UnityEngine.Object.DestroyImmediate(sub.gameObject);
        }

        // The kitchen's own dock rules: food slots take what the kitchen's recipes use, the fuel slot takes the
        // smelter's fuels, and outputs only hand things out.
        static readonly Dictionary<string, PickupDockSettings> DockSettings = new Dictionary<string, PickupDockSettings>();
        static PickupDockSettings KitchenDockSettings(PickupDockSettings like, string name, bool fuel, bool output)
        {
            PickupDockSettings s;
            if (DockSettings.TryGetValue(name, out s)) return s;
            PickupDockSettings from = fuel ? Resources.FindObjectsOfTypeAll<PickupDockSettings>().FirstOrDefault(x => x.name == Ids.FuelSettings) ?? like : like;
            s = UnityEngine.Object.Instantiate(from);
            s.name = name + " Dock";
            UnityEngine.Object.DontDestroyOnLoad(s);
            var tr = Traverse.Create(s);
            if (!fuel)
            {
                tr.Field("includedTags").SetValue(new List<PickupTag>());
                tr.Field("excludedTags").SetValue(new List<PickupTag>());
                tr.Field("includedItems").SetValue(KitchenItems(output));
                FoodDocks[s] = output;
            }
            if (fuel) tr.Field("maxContainedStacks").SetValue(KitchenRules.MaxBatch);
            else
            {
                // The grinder's and the bowl's slots hold 3 hand stacks of one thing, like the oven's; the trays any batch.
                tr.Field("maxContainedStacks").SetValue(output ? -1 : KitchenRules.OvenHandStacks);
                OvenDockStacking.Settings.Add(s);
            }
            if (output) tr.Field("isHandDockingAllowed").SetValue(false);
            DockSettings[name] = s;
            return s;
        }

        // The oven's slots take any one thing (as a shelf does), up to a batch.
        static PickupDockSettings AnyFoodSettings(string name, bool output)
        {
            PickupDockSettings s;
            if (DockSettings.TryGetValue(name, out s)) return s;
            NetworkPrefab shelf = Compat.FindPrefab(Ids.ShelfPrefab) ?? Compat.FindPrefab("Shelf");
            PickupDock sd = shelf != null ? shelf.GetComponentInChildren<PickupDock>(true) : null;
            if (sd == null) throw new Exception("no shelf slot to copy for the oven's slots");
            s = UnityEngine.Object.Instantiate(sd.Settings);
            s.name = name + " Dock";
            UnityEngine.Object.DontDestroyOnLoad(s);
            // The middle slot: 3 hand stacks; the outputs: room for any cooked batch.
            Traverse.Create(s).Field("maxContainedStacks").SetValue(output ? -1 : KitchenRules.OvenHandStacks);
            if (output) Traverse.Create(s).Field("isHandDockingAllowed").SetValue(false);
            DockSettings[name] = s;
            OvenDockStacking.Settings.Add(s);
            return s;
        }

        // Food slots (true for an output) and how many prefabs the game had when their item lists were made.
        static readonly Dictionary<PickupDockSettings, bool> FoodDocks = new Dictionary<PickupDockSettings, bool>();
        static int _prefabsSeen = -1;

        // Other mods can add prefabs after this one (Town Fishing's fish come with SyncLib, and on a player's game
        // only once they've joined), so a slot's item list misses them. When the game has more prefabs than the
        // lists were made with, the missing items are added. Cheap when nothing changed: one count.
        public static void AddLateItems()
        {
            if (FoodDocks.Count == 0 || !Compat.PrefabMapReady()) return;
            ICollection<NetworkPrefab> all = PrefabManager.AllPrefabs as ICollection<NetworkPrefab>;
            int n = all != null ? all.Count : 0;
            if (n == _prefabsSeen) return;
            _prefabsSeen = n;
            foreach (KeyValuePair<PickupDockSettings, bool> kv in FoodDocks)
            {
                if (kv.Key == null) continue;
                List<Item> have = kv.Key.IncludedItems;
                foreach (Item it in KitchenItems(kv.Value))
                    if (!have.Contains(it)) have.Add(it);
            }
        }

        // Items a kitchen slot takes (anything a recipe uses) or an output holds (anything a recipe makes).
        static List<Item> KitchenItems(bool made)
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            // What grinds into seeds goes in; the seeds come out.
            if (Main.BuiltInCrops != null)
                foreach (CropDef d in Main.BuiltInCrops.All.Where(x => x.GrindFrom.Length > 0))
                {
                    if (made) names.Add(Ids.SeedName(d)); else foreach (string g in d.GrindFrom) names.Add(g);
                }
            if (Main.Kitchen != null)
                foreach (KitchenRecipe r in Main.Kitchen.Recipes)
                {
                    if (made) { names.Add(r.Makes); continue; }
                    foreach (var n in r.Needs)
                    {
                        IEnumerable<string> g = Main.Kitchen.GroupItems(n.Key);
                        if (g != null) foreach (string i in g) names.Add(i); else names.Add(n.Key);
                    }
                }
            var items = new List<Item>();
            foreach (string n in names)
            {
                NetworkPrefab p = Named(n) ?? Compat.FindPrefab(n);
                Pickup pk = p != null ? p.GetComponent<Pickup>() : null;
                if (pk != null && pk.Item != null && !items.Contains(pk.Item)) items.Add(pk.Item);
            }
            return items;
        }
    }

    // On the kitchen's parts, so the server and dev commands can tell them apart from vanilla docks and cranks.
    public sealed class KitchenPartMarker : MonoBehaviour
    {
        public static readonly HashSet<KitchenPartMarker> Live = new HashSet<KitchenPartMarker>();
        uint _hash;
        public uint Hash { get { if (_hash == 0) { NetworkPrefab p = GetComponent<NetworkPrefab>(); _hash = p != null ? p.Hash : 0; } return _hash; } }
        void OnEnable() { Live.Add(this); }
        void OnDisable() { Live.Remove(this); }
    }

    // On the kitchen house, so the site can find it.
    public sealed class KitchenHouseMarker : MonoBehaviour
    {
        public static readonly HashSet<KitchenHouseMarker> Live = new HashSet<KitchenHouseMarker>();
        void OnEnable() { Live.Add(this); }
        void OnDisable() { Live.Remove(this); }
    }

    // The oven's slots hold a batch of one kind of food, even food the game doesn't stack: a second one goes in on
    // top of the first, as it does on the grinder (5 of them; 3 hand stacks of food that stacks).
    [HarmonyPatch(typeof(PickupDock), "CheckAllowed", new[] { typeof(Item) })]
    static class OvenDockStacking
    {
        public static readonly HashSet<PickupDockSettings> Settings = new HashSet<PickupDockSettings>();

        static void Prefix() { FarmPrefabs.AddLateItems(); }

        static void Postfix(PickupDock __instance, Item item, ref PickupDock.AllowedResult __result)
        {
            if (__result != PickupDock.AllowedResult.WrongItem || item == null || __instance == null || !__instance.HasDockedPickup) return;
            if (!Settings.Contains(__instance.Settings)) return;
            Pickup docked = __instance.DockedPickup;
            if (docked != null && docked.Item == item) __result = PickupDock.AllowedResult.Ok;
        }
    }

    [HarmonyPatch(typeof(PickupDock), "MaxQuantityCurrentlyPossible", MethodType.Getter)]
    static class OvenDockSize
    {
        static void Postfix(PickupDock __instance, ref int __result)
        {
            if (__instance == null || !__instance.HasDockedPickup || !OvenDockStacking.Settings.Contains(__instance.Settings)) return;
            if (__instance.Settings.MaxContainedStacks <= -1) return;
            Pickup docked = __instance.DockedPickup;
            if (docked != null && docked.Item != null) __result = KitchenRules.OvenHolds(docked.Item.IsStackable ? docked.Item.DockedStackSize : 1);
        }
    }
}
