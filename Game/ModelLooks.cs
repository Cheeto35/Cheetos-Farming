using System;
using System.Collections.Generic;
using System.Linq;
using Alta.Inventory;
using Alta.Networking;
using HarmonyLib;
using UnityEngine;

namespace CheetosFarming
{
    // The mod's own models on its things: items, seeds, plot soil, crop plants, tool heads and the town kitchen.
    // Solid shapes (colliders) are made the same way on the server and in players' games; looks only in players' games.
    public static partial class FarmPrefabs
    {
        // Where a plant stands on a plot: the top of the soil tile.
        public const float SoilTop = 0.05f;

        static void Strip<T>(GameObject g) where T : Component
        {
            foreach (T c in g.GetComponentsInChildren<T>(true).ToList()) UnityEngine.Object.DestroyImmediate(c);
        }

        static void StripLooks(GameObject g)
        {
            Strip<LODGroup>(g);
            Strip<Renderer>(g);
            Strip<MeshFilter>(g);
        }

        // An item shown with its model: the vanilla look and solid shape are replaced by the model, centred on the
        // item, and one box the model's size (what's held and what lands on the ground).
        static void ModelBody(NetworkPrefab t, ItemArt art, bool turnInSlots = false)
        {
            StripLooks(t.gameObject);
            foreach (Collider c in t.GetComponentsInChildren<Collider>(true).Where(c => !c.isTrigger && c.gameObject.layer != HeatPointLayer).ToList()) UnityEngine.Object.DestroyImmediate(c);
            List<ObjObject> objs = Models.Load(art.Model, ObjFrame.Item);
            Box b = Models.Bounds(objs);
            var box = t.gameObject.AddComponent<BoxCollider>();
            box.center = Vector3.zero;
            box.size = Vector3.Max(Models.U(b.Size) * art.Scale, Vector3.one * 0.03f);
            Pickup pk = t.GetComponent<Pickup>();
            if (pk != null) Traverse.Create(pk).Field("childrenColliders").SetValue(t.GetComponentsInChildren<Collider>(true));
            if (pk != null && pk.Item != null) CentreInDocks(pk.Item, turnInSlots);
            Transform holder = t.transform;
            if (art.Scale != 1f)
            {
                var g = new GameObject("Model");
                g.transform.SetParent(t.transform, false);
                g.transform.localScale = Vector3.one * art.Scale;
                holder = g.transform;
            }
            Models.ShowAll(holder, art.Model, ObjFrame.Item, Vector3.zero, Quaternion.identity, -Models.U(b.Center), art.Texture, art.Emission);
            Report.Add(t.name + ": model " + art.Model + " (" + art.Texture + "), box " + box.size.ToString("F2"));
        }

        // A docked item sits at the slot moved by its item's stored offset, which was set for the vanilla model it was
        // copied from (a Grass Clump sits 0.3 m down, inside a counter). The models are centred on the item, so the
        // copy's own offsets (the general one and any for every slot) are cleared; the turn is kept.
        // With "turn", items are also turned half round in slots (a seed pouch's label faced the back of a shelf).
        static void CentreInDocks(Item item, bool turn)
        {
            var tr = Traverse.Create(item);
            Vector3 extra = turn ? new Vector3(0f, 180f, 0f) : Vector3.zero;
            var normal = tr.Field("normalPositioning").GetValue<Item.DockPositioning>();
            if (normal != null && (normal.StorePosition != Vector3.zero || turn))
                tr.Field("normalPositioning").SetValue(new Item.DockPositioning(Vector3.zero, normal.StoreEuler + extra));
            var custom = tr.Field("customPositions").GetValue<Item.CustomDockPositioning[]>();
            if (custom != null)
                tr.Field("customPositions").SetValue(custom.Select(c => c != null && c.Type == null ? new Item.CustomDockPositioning(null, Vector3.zero, c.StoreEuler + extra) : c).ToArray());
        }

        // The crumbs that fly when you bite: those of a vanilla food of the same colour (ArtTable.BiteFrom).
        static void EatingLooks(NetworkPrefab t, string item)
        {
            string from = ArtTable.BiteFrom(item);
            NetworkPrefab src = from != null ? Compat.FindPrefab(from) : null;
            EdibleObject theirs = src != null ? src.GetComponentInChildren<EdibleObject>(true) : null;
            if (theirs == null) { if (from != null) Main.Log.Warning("no '" + from + "' to take " + item + "'s bite crumbs from"); return; }
            object fx = Traverse.Create(Traverse.Create(theirs).Field("biteEffects").GetValue()).Field("biteEffect").GetValue();
            foreach (EdibleObject e in t.GetComponentsInChildren<EdibleObject>(true))
                Traverse.Create(Traverse.Create(e).Field("biteEffects").GetValue()).Field("biteEffect").SetValue(fx);
        }

        static bool HasArt(ItemArt a) { return a != null && Models.Has(a.Model) && Models.Has(a.Texture); }

        // A plot: the soil tile model (players' games; plots have no solid shape).
        static bool ModelPlotLook(NetworkPrefab t, bool wet, bool turned)
        {
            string file = turned ? "plot_tile_turned.obj" : "plot_tile.obj", tex = wet ? "plot_soil_wet.png" : "plot_soil_dry.png";
            if (!Models.Has(file) || !Models.Has(tex)) return false;
            foreach (Transform ch in t.transform.Cast<Transform>().ToList()) UnityEngine.Object.DestroyImmediate(ch.gameObject);
            StripLooks(t.gameObject);
            var soil = new GameObject("Soil");
            soil.transform.SetParent(t.transform, false);
            float k = (float)Main.Settings.PlotSize / 0.8f; // the tile is made for the 0.8 m grid
            soil.transform.localScale = new Vector3(k, 1f, k);
            Models.ShowAll(soil.transform, file, ObjFrame.Item, Vector3.zero, Quaternion.identity, Vector3.zero, tex);
            return true;
        }

        // A crop plant shown with one of the mod's models ("farm:<model>" in crops.txt): a stripped vanilla plant
        // with the model in place of its meshes.
        static void ModelVisual(string source, uint hash)
        {
            string name = "Farm Crop " + source, file = ArtTable.VisualModel(source);
            if (!Free(hash, name)) return;
            if (!Models.Has(file)) { Main.Log.Warning("no model " + file + ", so crops shown with it use the sprout instead"); return; }
            NetworkPrefab src = Compat.FindPrefab(Ids.PlotBase);
            if (src == null) { Main.Log.Error("no '" + Ids.PlotBase + "' prefab, so there's no " + name); return; }
            NetworkPrefab t = Clone(src, name, hash);
            StripToVisual(t);
            foreach (Transform ch in t.transform.Cast<Transform>().ToList()) UnityEngine.Object.DestroyImmediate(ch.gameObject);
            StripLooks(t.gameObject);
            Models.ShowAll(t.transform, file, ObjFrame.Item, Vector3.zero, Quaternion.identity, Vector3.zero);
            Publish(hash, t, file);
        }

        // The Hoe Head and Pitchfork Head models replace the Spade Head's meshes (every level of detail and the worn
        // and damaged ones), each laid into its mesh's own frame. They keep the Spade Head's metal materials: the
        // models are mapped onto the same metal texture, so the game colours them by metal and forging heat. The
        // solid shape stays the Spade Head's (it must match the server's).
        static bool ModelHeadLook(NetworkPrefab t, uint hash, string file)
        {
            if (!Models.Has(file)) return false;
            ObjObject o = Models.Load(file, ObjFrame.Item)[0];
            // The models run along their y with the socket at -y; the Spade Head runs along its z with its socket
            // (where the handle goes in) at -z. Turned a quarter about x, the socket lands on the spade's, the fork lies
            // flat like the spade's blade, and the hoe's blade stands across the handle.
            Matrix4x4 turn = Matrix4x4.Rotate(Quaternion.Euler(90f, 0f, 0f));
            Matrix4x4 fromRoot = t.transform.worldToLocalMatrix;
            List<MeshFilter> spade = t.GetComponentsInChildren<MeshFilter>(true).Where(m => m.name.StartsWith("spade_head", StringComparison.OrdinalIgnoreCase)).ToList();
            if (spade.Count == 0) return false;
            HeadMeshKeeper keeper = t.gameObject.AddComponent<HeadMeshKeeper>();
            foreach (MeshFilter mf in spade)
            {
                Matrix4x4 place = (fromRoot * mf.transform.localToWorldMatrix).inverse * turn;
                Mesh spadeMesh = mf.sharedMesh;
                mf.sharedMesh = Models.MeshOf(file + "|" + hash + "|turned|" + mf.name, o, place);
                keeper.Add(mf, spadeMesh, mf.sharedMesh);
                Renderer r = mf.GetComponent<Renderer>();
                if (r != null && r.sharedMaterials.Length > 1) r.sharedMaterials = new[] { r.sharedMaterials[0] };
            }
            // The mould's picture: the head as its blank is cast, flat in the mould's face (the hoe's blade, which hangs
            // down across its neck, laid out straight on from the neck: standing up it stuck out of the mould, seen
            // from above it was a sliver), centred. The spade's flat side is its mesh's z.
            MeshFilter first = spade.FirstOrDefault(m => m.name == "spade_head_LOD0") ?? spade[0];
            ObjObject blank = hash == Ids.HoeHead ? HeadShapes.UnfoldHoe(o) : o;
            Matrix4x4 frame = Matrix4x4.Scale(new Vector3(1f, 1f, 0.35f)) * (fromRoot * first.transform.localToWorldMatrix).inverse * turn;
            Bounds bb = Models.MeshOf(file + "|" + hash + "|turned|flat", blank, frame).bounds;
            HeadGraphic[hash] = Models.MeshOf(file + "|" + hash + "|turned|mould", blank, Matrix4x4.Translate(-bb.center) * frame);
            HeadGraphicScale[hash] = new Vector3(0.5f, 0.5f, 0.5f);
            HeadGraphicRotation[hash] = Vector3.zero;
            Report.Add(t.name + ": model " + file + " on " + spade.Count + " meshes");
            return true;
        }

        // ---- the town kitchen ----

        // The kitchen hall: the building (part "hall", textured with the town's own tiles) and its solid boxes (part
        // "hall_collision") in one file.
        static bool HouseModelsThere() { return Models.Has("kitchen_grinder.obj") && Models.Has("kitchen_bowl.obj") && Models.Has("kitchen_oven.obj"); }

        // The grinding wheel and mixing paddle turn about these points (house frame); the parts' models are laid
        // out from their machine's spot on the floor.
        static readonly Vector3 WheelPivot = new Vector3(-0.1f, 1.15f, 0.05f), PaddlePivot = new Vector3(0f, 1.03f, 0f);

        static void ModelHouse(NetworkPrefab h)
        {
            // The hall itself, built the way the town's buildings are (TownHall.cs): the same blocks, solid
            // everywhere, in the town's tiles in players' games.
            var hall = new GameObject("Hall");
            hall.transform.SetParent(h.transform, false);
            TownHall(hall, new System.Random(311), true);
            var solid = new GameObject("Collision");
            solid.transform.SetParent(h.transform, false);
            // The oven stands free (the collision model has the walls, floor, steps and counters): a box for its brick
            // base and one for the dome, leaving its mouth and ledges (where things go in) open.
            List<V3> oven = Models.Part("kitchen_oven.obj", ObjFrame.House, "oven_body").Positions;
            Vector3 o0 = KitchenHouseLayout.OvenAt;
            Box low = Box.Around(oven.Where(p => p.Y < 0.9f)), dome = Box.Around(oven.Where(p => p.Y >= 0.9f && p.Y < 2.3f));
            dome.Min.X += 0.3f;
            SolidBox(solid, "Oven Base", Shift(low, o0));
            SolidBox(solid, "Oven Dome", Shift(dome, o0));

            if (!Main.IsServer)
            {
                var look = new GameObject("Look");
                look.transform.SetParent(h.transform, false);
                WindowFlowers(look.transform);
                Vector3 g = KitchenHouseLayout.GrinderAt, bo = KitchenHouseLayout.BowlAt;
                Models.Show(look.transform, "kitchen_grinder.obj", ObjFrame.House, Models.Part("kitchen_grinder.obj", ObjFrame.House, "grinder_base"), g, Quaternion.identity, Vector3.zero);
                GameObject wheel = Models.Show(look.transform, "kitchen_grinder.obj", ObjFrame.House, Models.Part("kitchen_grinder.obj", ObjFrame.House, "grinder_wheel"), g + WheelPivot, Quaternion.identity, -WheelPivot);
                Models.Show(look.transform, "kitchen_bowl.obj", ObjFrame.House, Models.Part("kitchen_bowl.obj", ObjFrame.House, "bowl_base"), bo, Quaternion.identity, Vector3.zero);
                GameObject paddle = Models.Show(look.transform, "kitchen_bowl.obj", ObjFrame.House, Models.Part("kitchen_bowl.obj", ObjFrame.House, "bowl_paddle"), bo + PaddlePivot, Quaternion.identity, -PaddlePivot);
                Models.Show(look.transform, "kitchen_oven.obj", ObjFrame.House, Models.Part("kitchen_oven.obj", ObjFrame.House, "oven_body"), o0, Quaternion.identity, Vector3.zero);
                KitchenSpinner sp = h.gameObject.AddComponent<KitchenSpinner>();
                sp.Wheel = wheel != null ? wheel.transform : null;
                sp.Paddle = paddle != null ? paddle.transform : null;
            }
            Report.Add("kitchen house: town-built hall, " + h.GetComponentsInChildren<BoxCollider>().Length + " solid boxes");
        }

        // The game's own flowers (the red and blue ones that grow wild), planted in the window boxes: their looks only,
        // so they can't be picked or knocked out.
        static void WindowFlowers(Transform look)
        {
            NetworkPrefab[] kinds = { Compat.FindPrefab("Flower Red"), Compat.FindPrefab("Flower Blue") };
            if (kinds.Any(k => k == null)) { Main.Log.Warning("no 'Flower Red' / 'Flower Blue' prefab, so the window boxes stay bare"); return; }
            var beds = new GameObject("Window Flowers");
            beds.transform.SetParent(look, false);
            // Soil in each box: the farm plot's soil, squeezed to the box.
            if (Models.Has("plot_tile.obj") && Models.Has("plot_soil_dry.png"))
                foreach (KitchenWindowBox box in KitchenHouseLayout.WindowBoxes)
                {
                    var soil = new GameObject("Window Box Soil");
                    soil.transform.SetParent(beds.transform, false);
                    soil.transform.localPosition = box.Soil + Vector3.up * 0.025f;
                    soil.transform.localRotation = Quaternion.Euler(0f, box.AlongX ? 0f : 90f, 0f);
                    soil.transform.localScale = new Vector3((box.Length + 0.1f) / 0.8f, 0.6f, 0.2f / 0.8f);
                    Models.ShowAll(soil.transform, "plot_tile.obj", ObjFrame.Item, Vector3.zero, Quaternion.identity, Vector3.zero, "plot_soil_dry.png");
                }
            int seed = 1;
            foreach (KitchenWindowBox box in KitchenHouseLayout.WindowBoxes)
                foreach (FlowerSpot f in FlowerRow.Along(new V3(box.Soil.x, box.Soil.y, box.Soil.z), box.AlongX, box.Length, 5, seed++))
                {
                    // A flower's stem ends 0.16 m below its origin; planted a little into the soil, and a bit bigger
                    // than a wild one.
                    const float k = 1.3f;
                    var g = new GameObject("Flower");
                    g.transform.SetParent(beds.transform, false);
                    g.transform.localPosition = Models.U(f.Pos) + Vector3.up * (0.16f * k - 0.03f);
                    g.transform.localRotation = Quaternion.Euler(0f, f.Yaw, 0f);
                    g.transform.localScale = Vector3.one * k;
                    foreach (MeshRenderer r in kinds[f.Kind].GetComponentsInChildren<MeshRenderer>(true))
                    {
                        MeshFilter mf = r.GetComponent<MeshFilter>();
                        if (mf == null || mf.sharedMesh == null) continue;
                        var part = new GameObject(r.name);
                        part.transform.SetParent(g.transform, false);
                        Transform kp = kinds[f.Kind].transform;
                        part.transform.localPosition = kp.InverseTransformPoint(r.transform.position);
                        part.transform.localRotation = Quaternion.Inverse(kp.rotation) * r.transform.rotation;
                        part.transform.localScale = r.transform.lossyScale;
                        part.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                        part.AddComponent<MeshRenderer>().sharedMaterials = r.sharedMaterials;
                    }
                }
            // Someone left a cheese puff in the box left of the door.
            if (Models.Has("cheeto.obj") && KitchenHouseLayout.WindowBoxes.Count > 0)
            {
                var puff = new GameObject("Cheeto");
                puff.transform.SetParent(beds.transform, false);
                // Half sunk in the soil at the end of the box, past the last flower, smaller than a real one.
                puff.transform.localPosition = KitchenHouseLayout.WindowBoxes[0].Soil + new Vector3(0.5f, 0.032f, 0.01f);
                puff.transform.localRotation = Quaternion.Euler(8f, 63f, -14f);
                puff.transform.localScale = Vector3.one * 0.75f;
                Models.ShowAll(puff.transform, "cheeto.obj", ObjFrame.Item, Vector3.zero, Quaternion.identity, Vector3.zero);
            }
        }

        static Box Shift(Box b, Vector3 by)
        {
            V3 d = new V3(by.x, by.y, by.z);
            return new Box { Min = new V3(b.Min.X + d.X, b.Min.Y + d.Y, b.Min.Z + d.Z), Max = new V3(b.Max.X + d.X, b.Max.Y + d.Y, b.Max.Z + d.Z) };
        }

        // Players' movement only bumps into the Ground and Wall layers (not Default): floors and steps are ground,
        // everything else (walls, counters, the oven) is wall.
        static readonly int GroundLayer = LayerMask.NameToLayer("Ground"), WallLayer = LayerMask.NameToLayer("Wall");
        // A cooking part's heat point (kept on what the oven bakes) keeps its own small collider.
        static readonly int HeatPointLayer = LayerMask.NameToLayer("HeatPoint");

        static void SolidBox(GameObject parent, string name, Box b)
        {
            var g = new GameObject(name);
            int layer = b.Max.Y <= 0.05f ? GroundLayer : WallLayer;
            if (layer >= 0) g.layer = layer;
            g.transform.SetParent(parent.transform, false);
            var c = g.AddComponent<BoxCollider>();
            c.center = Models.U(b.Center);
            c.size = Models.U(b.Size);
        }

        // The bowl's water and the oven's fire: shown only while there's water / while it burns, so they're
        // entities of their own (no solid shape, never saved) that the server spawns at the machine's spot.
        static void KitchenEffectPrefab(uint hash, string name, string file, string part)
        {
            if (!Free(hash, name) || !Models.Has(file)) return;
            NetworkPrefab src = Compat.FindPrefab(Ids.PlotBase);
            if (src == null) { Main.Log.Error("no '" + Ids.PlotBase + "' prefab, so there's no " + name); return; }
            NetworkPrefab t = Clone(src, name, hash);
            StripToVisual(t);
            foreach (Transform ch in t.transform.Cast<Transform>().ToList()) UnityEngine.Object.DestroyImmediate(ch.gameObject);
            StripLooks(t.gameObject);
            ObjObject shown = Models.Part(file, ObjFrame.House, part);
            // The oven's fire: its glowing coals, with the game's own campfire flames on them (not the painted cards).
            bool flames = hash == Ids.KitchenFire && !Main.IsServer;
            if (flames) shown = Below(shown, 0.4f);
            Models.Show(t.transform, file, ObjFrame.House, shown, Vector3.zero, Quaternion.identity, Vector3.zero);
            if (flames) CampfireFlames(t.transform, new Vector3(-0.19f, 0.33f, -0.03f), 0.6f);
            Publish(hash, t, file + " (" + part + ")");
        }

        // The part of a model whose triangles lie wholly below a height.
        static ObjObject Below(ObjObject o, float y)
        {
            var r = new ObjObject { Name = o.Name + " low" };
            r.Positions.AddRange(o.Positions); r.Normals.AddRange(o.Normals); r.Uvs.AddRange(o.Uvs); r.PositionIndex.AddRange(o.PositionIndex);
            foreach (ObjSubmesh s in o.Submeshes)
            {
                var keep = new ObjSubmesh { Material = s.Material };
                for (int i = 0; i + 2 < s.Triangles.Count; i += 3)
                    if (o.Positions[s.Triangles[i]].Y < y && o.Positions[s.Triangles[i + 1]].Y < y && o.Positions[s.Triangles[i + 2]].Y < y)
                        keep.Triangles.AddRange(new[] { s.Triangles[i], s.Triangles[i + 1], s.Triangles[i + 2] });
                if (keep.Triangles.Count > 0) r.Submeshes.Add(keep);
            }
            return r;
        }

        // A copy of the flames of the game's always-lit campfire, shrunk to fit.
        static void CampfireFlames(Transform parent, Vector3 at, float scale)
        {
            NetworkPrefab fire = Compat.FindPrefab("Campfire Infinite");
            ParticleSystem ps = fire != null ? fire.GetComponentsInChildren<ParticleSystem>(true).FirstOrDefault(p => p.name == "Particles") : null;
            if (ps == null) { Main.Log.Warning("no campfire flames for the oven"); return; }
            GameObject g = UnityEngine.Object.Instantiate(ps.gameObject, parent, false);
            g.name = "Flames";
            foreach (Component c in g.GetComponentsInChildren<Component>(true))
                if (!(c is Transform || c is ParticleSystem || c is ParticleSystemRenderer || c is Light)) UnityEngine.Object.DestroyImmediate(c);
            g.transform.localPosition = at;
            g.transform.localRotation = Quaternion.identity;
            g.transform.localScale = Vector3.one * scale;
            foreach (ParticleSystem p in g.GetComponentsInChildren<ParticleSystem>(true))
            {
                var main = p.main;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                main.playOnAwake = true;
            }
            Report.Add("oven fire: campfire flames (" + g.GetComponentsInChildren<ParticleSystem>(true).Length + " particle systems)");
        }

        // The kitchen crank: the vanilla crank (what turns and is synced) with the kitchen crank model on it and its
        // handle moved out to the model's grip. The game measures a turn by the hand's angle about the crank's
        // centre, so a longer arm turns the machines just as far per turn.
        const string CrankModel = "kitchen_crank.obj";
        const float GripOut = 0.30f, HandleToGrip = 0.058f; // the vanilla handle's grab shape sits 0.058 m along from its pivot

        static void ModelCrank(NetworkPrefab t, Transform body, Transform hub)
        {
            if (!Models.Has(CrankModel)) return;
            Component crank = t.GetComponentsInChildren<Component>(true).FirstOrDefault(c => c != null && c.GetType().Name == "Crank");
            Transform target = crank != null ? Traverse.Create(crank).Field("target").GetValue<Transform>() : null;
            if (target == null) target = hub;
            List<ObjObject> objs = Models.Load(CrankModel, ObjFrame.House);
            Box b = Models.Bounds(objs);
            Transform handle = hub.Find("Crafting_Deck_Crank_Handle_01_NULL");
            // In the hub's frame the axle is +y (the grip sticks out that way) and the arm points +z.
            if (handle != null) handle.localPosition = new Vector3(0f, b.Max.X - 0.07f - HandleToGrip, GripOut);
            if (Main.IsServer) return;
            foreach (Renderer r in body.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            // The model's axle is its x (grip along +x) and its arm +y; turn it so they lie along the hub's y and z.
            Quaternion targetInRoot = Quaternion.Inverse(t.transform.rotation) * target.rotation;
            Quaternion hubAxes = Quaternion.LookRotation(Vector3.right, Vector3.forward); // model z -> hub x, model y -> hub z
            Quaternion inTarget = Quaternion.Inverse(targetInRoot) * (Quaternion.Inverse(t.transform.rotation) * hub.rotation) * hubAxes;
            foreach (ObjObject o in objs) Models.Show(target, CrankModel, ObjFrame.House, o, target.InverseTransformPoint(hub.position), inTarget, Vector3.zero);
            Report.Add("kitchen crank: model on " + target.name + ", handle " + (handle != null ? handle.localPosition.ToString("F3") : "not found"));
        }
    }

    // Players' games: keeps the Hoe Head and Pitchfork Head shapes. When the game sets a head's metal it swaps in
    // its own copy of the Spade Head mesh, laid onto that metal's part of a texture atlas. This puts the head's own
    // mesh back with the same atlas mapping (worked out from how the spade mesh's uvs moved). A mesh the game made
    // from the head's own mesh (same corners) is left alone.
    // While a head is being forged (not yet hammered), the game draws a copy of the spade mesh whose corner colours
    // carry the forging state (heat, hammering), and its forging metal draws a mesh without them white and
    // see-through: the head then gets its own copy of our mesh, each corner coloured like the nearest corner of the
    // game's copy, kept up to date as the forging goes on.
    public sealed class HeadMeshKeeper : MonoBehaviour
    {
        public List<MeshFilter> Filters = new List<MeshFilter>();
        public List<Mesh> Spade = new List<Mesh>(), Ours = new List<Mesh>();
        // By the game's mesh AND ours: the hoe's and the pitchfork's heads of one metal get the same game mesh (the
        // spade's, laid onto that metal), so keyed by the game's mesh alone the hoe came out as a pitchfork.
        static readonly Dictionary<KeyValuePair<Mesh, Mesh>, Mesh> Remapped = new Dictionary<KeyValuePair<Mesh, Mesh>, Mesh>();
        // Per filter: the game's coloured copy we stand in for, our coloured copy, and which of its corners each of ours follows.
        readonly Dictionary<int, Mesh> _game = new Dictionary<int, Mesh>(), _coloured = new Dictionary<int, Mesh>();
        readonly Dictionary<int, int[]> _nearest = new Dictionary<int, int[]>();
        float _nextColours;

        public void Add(MeshFilter f, Mesh spade, Mesh ours) { Filters.Add(f); Spade.Add(spade); Ours.Add(ours); }

        void LateUpdate()
        {
            bool colours = Time.time >= _nextColours;
            if (colours) _nextColours = Time.time + 0.1f;
            for (int i = 0; i < Filters.Count; i++)
            {
                MeshFilter f = Filters[i];
                if (f == null) continue;
                Mesh m = f.sharedMesh, mine;
                if (_coloured.TryGetValue(i, out mine) && m == mine)
                {
                    if (colours) CopyColours(i);
                    continue;
                }
                if (m == null || m == Ours[i] || m.vertexCount == Ours[i].vertexCount) continue;
                Mesh fix;
                var key = new KeyValuePair<Mesh, Mesh>(m, Ours[i]);
                if (!Remapped.TryGetValue(key, out fix) || fix == null)
                {
                    fix = Remap(Ours[i], Spade[i], m) ?? Ours[i];
                    Remapped[key] = fix;
                }
                if (m.isReadable && m.colors.Length == m.vertexCount && m.vertexCount > 0)
                {
                    Mesh copy;
                    if (_coloured.TryGetValue(i, out copy) && copy != null) Destroy(copy);
                    copy = Instantiate(fix);
                    copy.name = fix.name + " (forging)";
                    _coloured[i] = copy;
                    _game[i] = m;
                    _nearest[i] = Nearest(copy.vertices, m.vertices);
                    CopyColours(i);
                    f.sharedMesh = copy;
                    continue;
                }
                f.sharedMesh = fix;
            }
        }

        void CopyColours(int i)
        {
            Mesh game, mine;
            int[] near;
            if (!_game.TryGetValue(i, out game) || game == null || !_coloured.TryGetValue(i, out mine) || mine == null || !_nearest.TryGetValue(i, out near)) return;
            Color[] from = game.colors;
            if (from.Length != game.vertexCount) return;
            var to = new Color[near.Length];
            for (int k = 0; k < near.Length; k++) to[k] = from[near[k]];
            mine.colors = to;
        }

        // For each of our corners, the game mesh's corner nearest to it (both lie in the spade mesh's frame).
        static int[] Nearest(Vector3[] ours, Vector3[] theirs)
        {
            var r = new int[ours.Length];
            for (int k = 0; k < ours.Length; k++)
            {
                float best = float.MaxValue;
                for (int j = 0; j < theirs.Length; j++)
                {
                    float d = (theirs[j] - ours[k]).sqrMagnitude;
                    if (d < best) { best = d; r[k] = j; }
                }
            }
            return r;
        }

        void OnDestroy() { foreach (Mesh c in _coloured.Values) if (c != null) Destroy(c); }

        // The head's mesh with its uvs moved the way the game moved the spade's (uv' = uv * scale + offset).
        static Mesh Remap(Mesh ours, Mesh spade, Mesh atlased)
        {
            try
            {
                if (spade == null || !spade.isReadable || !atlased.isReadable || spade.vertexCount != atlased.vertexCount) return null;
                Vector2[] a = spade.uv, b = atlased.uv;
                int i0 = 0, iu = -1, iv = -1;
                for (int k = 1; k < a.Length; k++)
                {
                    if (iu < 0 && Mathf.Abs(a[k].x - a[i0].x) > 0.05f) iu = k;
                    if (iv < 0 && Mathf.Abs(a[k].y - a[i0].y) > 0.05f) iv = k;
                }
                if (iu < 0 || iv < 0) return null;
                float su = (b[iu].x - b[i0].x) / (a[iu].x - a[i0].x), sv = (b[iv].y - b[i0].y) / (a[iv].y - a[i0].y);
                float ou = b[i0].x - su * a[i0].x, ov = b[i0].y - sv * a[i0].y;
                Mesh copy = Instantiate(ours);
                copy.name = ours.name + " (metal)";
                copy.uv = ours.uv.Select(u => new Vector2(u.x * su + ou, u.y * sv + ov)).ToArray();
                copy.hideFlags = HideFlags.DontUnloadUnusedAsset;
                return copy;
            }
            catch (Exception e) { Main.Log.Warning("head mesh: " + e.Message); return null; }
        }
    }

    // Players' games: the grinding wheel and the mixing paddle turn with their cranks.
    public sealed class KitchenSpinner : MonoBehaviour
    {
        public Transform Wheel, Paddle;
        Transform _grinder, _bowl;
        Vector3 _grinderAxis, _bowlAxis;
        Quaternion _grinderLast, _bowlLast;
        float _nextFind;

        void Update()
        {
            if (Time.time >= _nextFind)
            {
                _nextFind = Time.time + 2f;
                Find("grinder", ref _grinder, ref _grinderAxis, ref _grinderLast);
                Find("bowl", ref _bowl, ref _bowlAxis, ref _bowlLast);
            }
            float a = Turned(_grinder, _grinderAxis, ref _grinderLast);
            if (Wheel != null && a != 0f) Wheel.Rotate(_grinder.rotation * _grinderAxis, a, Space.World);
            float b = Turned(_bowl, _bowlAxis, ref _bowlLast);
            if (Paddle != null && b != 0f) Paddle.Rotate(Vector3.up, b, Space.Self);
        }

        // The crank at this machine's crank spot: the part of it that turns, and the axis it turns about.
        void Find(string machine, ref Transform turning, ref Vector3 axis, ref Quaternion last)
        {
            if (turning != null) return;
            KitchenSpot s = KitchenHouseLayout.Spots.FirstOrDefault(x => x.Machine == machine && x.Role == "crank");
            if (s == null) return;
            Vector3 at = transform.TransformPoint(s.Pos);
            KitchenPartMarker part = KitchenPartMarker.Live.Where(p => p != null && p.Hash == Ids.KitchenCrank && (p.transform.position - at).sqrMagnitude < 0.35f * 0.35f).FirstOrDefault();
            if (part == null) return;
            Component crank = part.GetComponentsInChildren<Component>(true).FirstOrDefault(c => c != null && c.GetType().Name == "Crank");
            if (crank == null) return;
            var tr = Traverse.Create(crank);
            Transform target = tr.Field("target").GetValue<Transform>();
            if (target == null) return;
            turning = target;
            axis = tr.Field("orientationAxis").GetValue<Vector3>().normalized;
            last = target.rotation;
        }

        // Degrees the crank turned since last frame, about its own axis.
        static float Turned(Transform t, Vector3 axis, ref Quaternion last)
        {
            if (t == null) return 0f;
            Quaternion now = t.rotation;
            Quaternion d = now * Quaternion.Inverse(last);
            last = now;
            float angle;
            Vector3 ax;
            d.ToAngleAxis(out angle, out ax);
            if (angle > 180f) angle -= 360f;
            if (Mathf.Abs(angle) < 0.01f || float.IsNaN(ax.x)) return 0f;
            Vector3 world = now * axis;
            return angle * Mathf.Sign(Vector3.Dot(ax, world));
        }
    }
}
