using System;
using System.Collections.Generic;
using System.Linq;
using Alta.Inventory;
using Alta.Networking;
using HarmonyLib;
using UnityEngine;

namespace CheetosFarming
{
    // The mod's new things are copies of vanilla prefabs, added to the game's prefab table with fixed ids on the
    // server and in every player's game (so they need the mod):
    //   the old whole Hoe and Pitchfork (kept so ones already made still work), the smithed Hoe Head and Pitchfork
    //   Head (SmithParts.cs), one seed per crop, the farm plot (dry and watered),
    //   and the crop models shown on plots (cut down to just their meshes).
    // Plots and crop models are never saved with the world: plots.txt is the record, and they're rebuilt from it.
    // The copies sit under a switched-off object so they don't come alive by themselves.
    public static partial class FarmPrefabs
    {
        static GameObject _holder;
        static readonly Dictionary<uint, NetworkPrefab> Made = new Dictionary<uint, NetworkPrefab>();
        static readonly Dictionary<string, uint> VisualIds = new Dictionary<string, uint>();
        public static readonly List<string> Report = new List<string>();
        public static bool Done;

        public static NetworkPrefab Get(uint hash) { NetworkPrefab p; return Made.TryGetValue(hash, out p) ? p : null; }
        public static bool Has(uint hash) { return Made.ContainsKey(hash); }
        public static IEnumerable<uint> All { get { return Made.Keys; } }

        // The prefab id a crop stage is shown with (0 if that model couldn't be made).
        public static uint PlantPull(CropDef d) { uint h = Ids.MotherPlant(Main.BuiltInCrops, d.Id); return h != 0 && Made.ContainsKey(Ids.PlantPullOf(h)) ? Ids.PlantPullOf(h) : 0; }
        public static uint Visual(string source) { uint h; return source != null && VisualIds.TryGetValue(source, out h) && Made.ContainsKey(h) ? h : 0; }


        // Safe to call more than once. Runs once the game has loaded its prefab table.
        public static void Register()
        {
            if (Done || !Compat.PrefabMapReady() || Main.BuiltInCrops == null) return;
            if (Compat.FindPrefab(Ids.HoeBase) == null) return; // not loaded yet
            Done = true;
            Report.Clear();
            if (_holder == null)
            {
                _holder = new GameObject("Cheetos Farming prefab templates");
                _holder.SetActive(false);
                UnityEngine.Object.DontDestroyOnLoad(_holder);
            }
            Try("hoe", delegate { Tool(Ids.Hoe, Ids.HoeItem, Ids.HoeBase, Ids.HoeName); });
            Try("pitchfork", delegate { Tool(Ids.Pitchfork, Ids.PitchforkItem, Ids.PitchforkBase, Ids.PitchforkName); });
            Try("hoe head", delegate { Head(Ids.HoeHead, Ids.HoeHeadItem, Ids.HoeHeadName, false); });
            Try("pitchfork head", delegate { Head(Ids.PitchforkHead, Ids.PitchforkHeadItem, Ids.PitchforkHeadName, true); });
            // New items first: the new crops' models are made from them.
            foreach (NewItem it in Items)
            {
                NewItem item = it;
                Try(item.Name, delegate { NewItemPrefab(item); });
            }
            Try("oven recipes", LinkOvenRecipes);
            Try("guide book", delegate { GuideBook.Register(); foreach (string line in GuideBook.Report) Report.Add(line); });
            foreach (CropDef d in Main.BuiltInCrops.All)
            {
                CropDef crop = d;
                Try(Ids.SeedName(crop), delegate { Seed(crop); });
            }
            Try("plot", delegate { Plot(Ids.PlotDry, Ids.PlotDryName, false, false); Plot(Ids.PlotWet, Ids.PlotWetName, true, false); Plot(Ids.PlotDryTurned, Ids.PlotDryTurnedName, false, true); Plot(Ids.PlotWetTurned, Ids.PlotWetTurnedName, true, true); });
            List<string> sources = Ids.VisualSources(Main.BuiltInCrops);
            for (int i = 0; i < sources.Count; i++)
            {
                string src = sources[i];
                uint hash = Ids.FirstVisual + (uint)i;
                VisualIds[src] = hash;
                Try("model " + src, delegate { Visual(src, hash); });
            }
            Try("kitchen", KitchenPrefabs);
            Try("kitchen building", KitchenBuildingPrefabs);
            Try("kitchen lectern", KitchenLecternPrefab);
            Try("plant trunk", PlantChopPrefab);
            Try("watering can", WateringCanPrefab);
            Try("ripe plants", RipePrefabs);
            Try("cutting", delegate { foreach (string line in Cutting.MakeCuttable()) Report.Add(line); });
            MotherPlants();
            WildPulls();
            Try("pouch dressing", DressVanillaPouch);
            Main.Log.Msg("registered " + Made.Count + " farming prefabs");
            foreach (string line in Report) Main.Log.Msg("  " + line);
        }

        static void Try(string what, Action a)
        {
            try { a(); }
            catch (Exception e) { Main.Log.Error(what + ": registration failed, it stays off: " + e); }
        }

        static bool Free(uint hash, string name)
        {
            NetworkPrefab have = Compat.PrefabAt(hash);
            if (have == null) return true;
            if (Made.ContainsKey(hash)) return false;
            Main.Log.Error("prefab id " + hash + " is already used by '" + have.name + "' (another mod?), so " + name + " is turned off");
            return false;
        }

        static NetworkPrefab Clone(NetworkPrefab src, string name, uint hash)
        {
            NetworkPrefab copy = UnityEngine.Object.Instantiate(src, _holder.transform, false);
            copy.name = name;
            Compat.SetPrefabHash(copy, hash);
            return copy;
        }

        static void Publish(uint hash, NetworkPrefab p, string from)
        {
            Compat.PutPrefab(hash, p);
            Made[hash] = p;
            Report.Add(hash + " '" + p.name + "' from '" + from + "'");
        }

        static void Tool(uint hash, uint itemHash, string baseName, string name)
        {
            if (!Free(hash, name)) return;
            NetworkPrefab src = Compat.FindPrefab(baseName);
            if (src == null) { Main.Log.Error("no '" + baseName + "' prefab, so there's no " + name); return; }
            Pickup sp = src.GetComponent<Pickup>();
            Item item = sp != null && sp.Item != null ? Compat.CloneItem(sp.Item, itemHash, name, hash, Report) : null;
            if (item == null) return;
            NetworkPrefab t = Clone(src, name, hash);
            Compat.SetPickupItem(t.GetComponent<Pickup>(), item);
            Publish(hash, t, baseName);
        }

        static void Seed(CropDef d)
        {
            string name = Ids.SeedName(d);
            if (!Free(d.SeedHash, name)) return;
            NetworkPrefab src = Compat.FindPrefab(Ids.SeedBase);
            if (src == null) { Main.Log.Error("no '" + Ids.SeedBase + "' prefab, so there are no seeds"); return; }
            Item item = Compat.CloneItem(src.GetComponent<Pickup>().Item, d.SeedItemHash, name, d.SeedHash, Report);
            if (item == null) return;
            NetworkPrefab t = Clone(src, name, d.SeedHash);
            Compat.SetPickupItem(t.GetComponent<Pickup>(), item);
            // The oak seed plants an oak tree when it hits the ground; ours is planted in plots instead.
            foreach (Component c in t.GetComponentsInChildren<Component>(true))
                if (c != null && c.GetType().Name == "RaycastCrafter") UnityEngine.Object.DestroyImmediate(c);
            FixBehaviours(t);
            t.gameObject.AddComponent<SeedMarker>();
            ItemArt art = ArtTable.ForSeed(d);
            if (HasArt(art)) { if (!PouchBody(t, ArtTable.ForSeedPouch(d))) ModelBody(t, art, true); }
            else if (!Main.IsServer) Tint(t, SeedColor(d));
            Publish(d.SeedHash, t, Ids.SeedBase);
        }

        static void Plot(uint hash, string name, bool wet, bool turned)
        {
            if (!Free(hash, name)) return;
            NetworkPrefab src = Compat.FindPrefab(Ids.PlotBase);
            if (src == null) { Main.Log.Error("no '" + Ids.PlotBase + "' prefab, so there are no plots"); return; }
            NetworkPrefab t = Clone(src, name, hash);
            foreach (Transform ch in t.transform.Cast<Transform>().ToList())
                if (ch.name.IndexOf("Gotera", StringComparison.OrdinalIgnoreCase) >= 0) UnityEngine.Object.DestroyImmediate(ch.gameObject);
            StripToVisual(t);
            if (!Main.IsServer)
            {
                try { if (!ModelPlotLook(t, wet, turned)) SquarePlotLook(t, wet, turned); }
                catch (Exception e) { Main.Log.Warning(name + ": look not changed: " + e.Message); }
            }
            Publish(hash, t, Ids.PlotBase);
        }

        static void Visual(string source, uint hash)
        {
            if (ArtTable.IsModel(source)) { ModelVisual(source, hash); return; }
            string name = "Farm Crop " + source;
            if (!Free(hash, name)) return;
            // "Apple Tree * 0.27": the game's prefab shown at that size; "Blueberry Tree * 0.5 x 0.3": that wide and tall.
            Vector3 scale;
            string prefab = SizedPrefab(source, out scale);
            NetworkPrefab src = Compat.FindPrefab(prefab);
            if (src == null) { Main.Log.Warning("no '" + prefab + "' prefab, so crops shown with it use the sprout instead"); return; }
            NetworkPrefab t = Clone(src, name, hash);
            StripToVisual(t);
            if (scale != Vector3.one) ScaleParts(t, scale);
            Publish(hash, t, prefab);
        }

        // "Name * k" or "Name * w x h": the prefab's name and the size it's shown at (1 if none).
        public static string SizedPrefab(string source, out Vector3 scale)
        {
            scale = Vector3.one;
            int star = source.IndexOf(" * ", StringComparison.Ordinal);
            if (star <= 0) return source;
            string[] wh = source.Substring(star + 3).ToLowerInvariant().Split('x');
            float w, h;
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            if (!float.TryParse(wh[0].Trim(), System.Globalization.NumberStyles.Float, ci, out w)) return source;
            h = w;
            if (wh.Length == 2 && !float.TryParse(wh[1].Trim(), System.Globalization.NumberStyles.Float, ci, out h)) return source;
            scale = new Vector3(w, h, w);
            return source.Substring(0, star);
        }

        // Shrinks everything under the root (a spawned entity's root keeps its prefab's size).
        public static void ScaleParts(NetworkPrefab t, float k) { ScaleParts(t, Vector3.one * k); }

        public static void ScaleParts(NetworkPrefab t, Vector3 k)
        {
            if (k.x != k.y)
            {
                // Wider than tall: the parts go into one holder sized so (a part turned on its side would be squashed
                // along the wrong way).
                var holder = new GameObject("Sized");
                holder.transform.SetParent(t.transform, false);
                foreach (Transform ch in t.transform.Cast<Transform>().Where(c => c != holder.transform).ToList()) ch.SetParent(holder.transform, false);
                holder.transform.localScale = k;
            }
            else foreach (Transform ch in t.transform.Cast<Transform>().ToList())
            {
                ch.localPosition *= k.x;
                ch.localScale *= k.x;
            }
            LODGroup lod = t.GetComponent<LODGroup>();
            if (lod != null) lod.size *= Mathf.Max(k.x, k.y);
        }

        // Leaves only the meshes: no pickup, physics, colliders, spawners or inner entities. The prefab's lists of
        // its own parts are updated to match, or the game would trip over the removed ones.
        static void StripToVisual(NetworkPrefab t)
        {
            NetworkEntity rootEntity = t.GetComponent<NetworkEntity>();
            List<NetworkEntity> embedded = Compat.EmbeddedEntities(t);
            for (int pass = 0; pass < 4; pass++)
            {
                foreach (Component c in t.GetComponentsInChildren<Component>(true))
                {
                    if (c == null || c is Transform || c is MeshFilter || c is Renderer || c is LODGroup) continue;
                    if (c.gameObject == t.gameObject && (c is NetworkEntity || c is NetworkPrefab)) continue;
                    var ne = c as NetworkEntity;
                    if (ne != null && embedded != null) embedded.Remove(ne);
                    try { UnityEngine.Object.DestroyImmediate(c); } catch { }
                }
            }
            FixBehaviours(t);
            Traverse.Create(rootEntity).Field("commonPickup").SetValue(null);
            Traverse.Create(rootEntity).Field("commonInteractable").SetValue(null);
            Traverse.Create(rootEntity).Field("commonImpactTool").SetValue(null);
        }

        // The entity's saved list of its networked parts must only hold parts that still exist.
        static void FixBehaviours(NetworkPrefab t)
        {
            foreach (NetworkEntity e in t.GetComponentsInChildren<NetworkEntity>(true))
            {
                MonoBehaviour[] arr = e.GetComponents<MonoBehaviour>().Where(m => m != null && m is INetworkEntityBehaviour).ToArray();
                Traverse.Create(e).Field("networkEntityBehaviours").SetValue(arr);
                Traverse.Create(e).Field("hasNetworkBehaviours").SetValue(arr.Length > 0);
            }
        }

        // Players' games: stretch the dirt mound into a flat square about plot_size wide.
        // Soil colours (the game's shaders take their colour from the texture, so the tile is painted, not tinted).
        static readonly Color DrySoil = new Color(0.46f, 0.32f, 0.21f), WetSoil = new Color(0.25f, 0.16f, 0.11f);
        static readonly Color DryClod = new Color(0.38f, 0.26f, 0.17f), WetClod = new Color(0.2f, 0.13f, 0.09f);
        const float TileShare = 0.92f;   // the tile leaves a thin gap to the next plot, so a field shows its grid

        // A plot is a flat square tile of soil a little smaller than its grid cell. Turned soil has clods on top.
        static void SquarePlotLook(NetworkPrefab t, bool wet, bool turned)
        {
            // The digging chunks' material paints to one solid colour; the sapling's soil material has a second
            // texture that paint doesn't reach (half the tile kept the old dirt).
            Renderer like = DirtChunks().Select(m => m.GetComponent<Renderer>()).FirstOrDefault(r => r != null && r.sharedMaterial != null)
                ?? t.GetComponentsInChildren<Renderer>(true).FirstOrDefault(r => r.sharedMaterial != null);
            Material mat = like != null ? like.sharedMaterial : null;
            if (mat == null) throw new Exception("no soil material");
            foreach (Transform ch in t.transform.Cast<Transform>().ToList()) UnityEngine.Object.DestroyImmediate(ch.gameObject);
            foreach (Component c in t.GetComponents<Component>().Where(c => c is Renderer || c is MeshFilter || c is LODGroup).ToList()) UnityEngine.Object.DestroyImmediate(c);

            float w = (float)Main.Settings.PlotSize * TileShare;
            var soil = new GameObject("Soil");
            soil.transform.SetParent(t.transform, false);
            soil.transform.localScale = new Vector3(w, 0.05f, w);
            soil.AddComponent<MeshFilter>().sharedMesh = CubeMesh();
            soil.AddComponent<MeshRenderer>().sharedMaterial = mat;
            PaintRenderers(t.name, new Renderer[] { soil.GetComponent<Renderer>() }, wet ? WetSoil : DrySoil, false);
            PaintEveryTexture(soil.GetComponent<Renderer>(), wet ? WetSoil : DrySoil);
            if (turned) AddClods(t, w, wet ? WetClod : DryClod);
        }

        // The soil shader blends in a second texture that the usual paint doesn't name: paint every colour texture it
        // has (not normal maps or masks), so the tile is one even colour.
        static bool _toldSlots;
        static void PaintEveryTexture(Renderer r, Color c)
        {
            Material m = r != null ? r.sharedMaterial : null;
            if (m == null) return;
            string[] names = m.GetTexturePropertyNames();
            if (!_toldSlots) { _toldSlots = true; Report.Add("plot soil shader " + (m.shader != null ? m.shader.name : "?") + " textures: " + string.Join(", ", names)); }
            foreach (string n in names)
            {
                string low = n.ToLowerInvariant();
                if (low.Contains("normal") || low.Contains("bump")) { m.SetTexture(n, FlatNormal()); continue; }
                if (low.Contains("mask") || low.Contains("noise")) continue;
                m.SetTexture(n, Solid(c));
            }
        }

        // A normal map with no bumps. The soil's own normal map put the old dirt's relief on half the tile. Linear (not
        // sRGB), and flat for both ways the game may read it (red x alpha, or alpha, for x; green for y).
        static Texture2D _flat;
        internal static Texture2D FlatNormal()
        {
            if (_flat != null) return _flat;
            _flat = new Texture2D(4, 4, TextureFormat.RGBA32, false, true) { name = "Cheetos Farming flat normal", hideFlags = HideFlags.DontUnloadUnusedAsset };
            var px = new Color[16];
            for (int i = 0; i < 16; i++) px[i] = new Color(1f, 0.5f, 1f, 0.5f);
            _flat.SetPixels(px);
            _flat.Apply(false, false);
            return _flat;
        }

        // The small dirt chunks a spade throws up when digging.
        static List<MeshFilter> DirtChunks()
        {
            NetworkPrefab mound = Compat.FindPrefab("Digging Dirt Mound");
            return mound == null ? new List<MeshFilter>() : mound.GetComponentsInChildren<MeshFilter>(true)
                .Where(m => m.sharedMesh != null && m.name.StartsWith("digging_chunk") && m.name.EndsWith("LOD0")).ToList();
        }

        static Mesh _cube;
        static Mesh CubeMesh()
        {
            if (_cube != null) return _cube;
            GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _cube = g.GetComponent<MeshFilter>().sharedMesh;
            UnityEngine.Object.DestroyImmediate(g);
            return _cube;
        }

        // Nine clods of dirt (the game's digging chunks) in a loose 3 x 3 over the tile.
        static void AddClods(NetworkPrefab t, float w, Color c)
        {
            List<MeshFilter> chunks = DirtChunks();
            if (chunks.Count == 0) { Main.Log.Warning("no dirt chunks, so turned soil looks like plain soil"); return; }
            var rs = new List<Renderer>();
            for (int i = 0; i < 9; i++)
            {
                MeshFilter from = chunks[i % chunks.Count];
                var g = new GameObject("Clod " + i);
                g.transform.SetParent(t.transform, false);
                float jx = ((i * 37) % 10 - 4.5f) * 0.012f, jz = ((i * 61) % 10 - 4.5f) * 0.012f;
                g.transform.localPosition = new Vector3(((i % 3) - 1) * w * 0.3f + jx, 0.025f, ((i / 3) - 1) * w * 0.3f + jz);
                g.transform.localRotation = Quaternion.Euler(0f, (i * 83) % 360, 0f);
                g.transform.localScale = Vector3.one * 0.85f;
                g.AddComponent<MeshFilter>().sharedMesh = from.sharedMesh;
                var r = g.AddComponent<MeshRenderer>();
                Renderer fr = from.GetComponent<Renderer>();
                r.sharedMaterial = fr != null ? fr.sharedMaterial : null;
                rs.Add(r);
            }
            PaintRenderers(t.name, rs, c, false);
        }

        static Color SeedColor(CropDef d)
        {
            int h = 0;
            foreach (char c in d.Id) h = h * 31 + c;
            return Color.HSVToRGB(Mathf.Abs(h % 360) / 360f, 0.55f, 0.95f);
        }

        static void Tint(NetworkPrefab t, Color c)
        {
            foreach (Renderer r in t.GetComponentsInChildren<Renderer>(true))
            {
                Material[] mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    var m = new Material(mats[i]) { name = mats[i].name + " (farm)" };
                    m.hideFlags = HideFlags.DontUnloadUnusedAsset;
                    if (m.HasProperty("_Color")) m.color = m.color * c;
                    if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", m.GetColor("_BaseColor") * c);
                    mats[i] = m;
                }
                r.sharedMaterials = mats;
            }
        }
    }

    // Marks a seed so the server can find seeds lying on plots without searching every object in the world.
    // Only seeds a player has held get planted, so seeds dropping from a harvest never plant themselves on a plot.
    public sealed class SeedMarker : MonoBehaviour
    {
        public static readonly HashSet<SeedMarker> Live = new HashSet<SeedMarker>();
        public bool EverHeld;
        void OnEnable() { Live.Add(this); }
        void OnDisable() { Live.Remove(this); }
    }

    [HarmonyPatch(typeof(PrefabManager), "PrepareSpawnSetups")]
    static class PrefabTablePatch
    {
        static void Postfix() { FarmPrefabs.Register(); }
    }
}
