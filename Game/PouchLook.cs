using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Alta.Inventory;
using Alta.Networking;
using HarmonyLib;
using UnityEngine;

namespace CheetosFarming
{
    // Seeds, flour and cornmeal look and handle like the game's pouch: one is the game's own pouch (its mesh, solid
    // shape and grip), recoloured, with a round picture on its front patch. Several stack in the game's pouch like
    // anything else, and that pouch shows the same colour and picture with its own number (PouchDress).
    public static partial class FarmPrefabs
    {
        static NetworkPrefab VanillaPouch() { return Compat.FindPrefab("Pouch"); }

        static bool PouchBody(NetworkPrefab t, PouchArt art)
        {
            NetworkPrefab pouch = VanillaPouch();
            if (pouch == null) { Main.Log.Warning("no 'Pouch' prefab, so " + t.name + " keeps its own shape"); return false; }
            Transform pr = pouch.transform;

            // Our look and shape out; the pouch's look, solid shape, tight grip and grip points in.
            StripLooks(t.gameObject);
            foreach (Collider c in t.GetComponentsInChildren<Collider>(true).ToList()) UnityEngine.Object.DestroyImmediate(c);
            foreach (string child in new[] { "Collision", "Tight Grip", "Grab Points", "Mesh" })
            {
                Transform from = pr.Find(child);
                if (from == null) continue;
                Transform mine = t.transform.Find(child);
                if (mine != null) UnityEngine.Object.DestroyImmediate(mine.gameObject);
                GameObject copy = UnityEngine.Object.Instantiate(from.gameObject, t.transform, false);
                copy.name = child;
                if (child != "Mesh") StripLooks(copy);
            }
            Pickup pk = t.GetComponent<Pickup>(), theirs = pouch.GetComponent<Pickup>();
            CopyGrip(theirs, pk, t.transform);
            Traverse.Create(pk).Field("childrenColliders").SetValue(t.GetComponentsInChildren<Collider>(true).Where(c => !c.isTrigger).ToArray());

            // In slots, sit like a pouch; and stack in the game's pouch like seeds and berries do.
            if (pk.Item != null && theirs.Item != null)
            {
                var mineItem = Traverse.Create(pk.Item);
                var pouchItem = Traverse.Create(theirs.Item);
                // Placed in every kind of slot exactly as the game's pouch is (its own positions for particular slots,
                // and its size in slots that shrink things), not as the item it was copied from.
                foreach (string f in new[] { "normalPositioning", "scaledPositioning", "customPositions", "customPositionsWhenCrafted", "storeScale" })
                    if (pouchItem.Field(f).FieldExists()) mineItem.Field(f).SetValue(pouchItem.Field(f).GetValue());
                mineItem.Field("isStackable").SetValue(true);
                mineItem.Field("isStackableWhenCrafted").SetValue(true);
            }

            // Only the closest of the pouch's detail levels (the copy has no level switcher), in the bag's colour.
            Transform mesh = t.transform.Find("Mesh");
            if (mesh != null)
                foreach (Transform lod in mesh.Cast<Transform>().Skip(1).ToList()) UnityEngine.Object.DestroyImmediate(lod.gameObject);
            if (!Main.IsServer && mesh != null)
                foreach (MeshRenderer r in mesh.GetComponentsInChildren<MeshRenderer>(true))
                    r.sharedMaterials = r.sharedMaterials.Select(m => PouchLooks.Recoloured(m, art)).ToArray();
            PouchLooks.AddBadge(t.transform, art, true);
            PouchLooks.Register(t.GetComponent<NetworkPrefab>().Hash, art);
            FixBehaviours(t);
            Report.Add(t.name + ": the game's pouch, recoloured, with " + art.Badge);
            return true;
        }

        static void CopyGrip(Pickup from, Pickup to, Transform root)
        {
            var tf = Traverse.Create(from);
            var tt = Traverse.Create(to);
            tt.Field("isTightGrab").SetValue(tf.Field("isTightGrab").GetValue());
            tt.Field("grabPointsScale").SetValue(tf.Field("grabPointsScale").GetValue());
            var points = tf.Field("grabPoints").GetValue() as IList;
            if (points == null) return;
            MethodInfo clone = typeof(object).GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic);
            IList copy = (IList)Activator.CreateInstance(points.GetType(), points.Count);
            for (int i = 0; i < points.Count; i++)
            {
                object p = clone.Invoke(points[i], null);
                var tp = Traverse.Create(p);
                Transform at = tp.Field("transform").GetValue<Transform>();
                if (at != null) tp.Field("transform").SetValue(root.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == at.name && x.parent != null && x.parent.name == at.parent.name));
                if (copy.IsFixedSize) copy[i] = p; else copy.Add(p);
            }
            tt.Field("grabPoints").SetValue(copy);
        }

        // Players' games: the game's pouch is dressed as what it holds when that's one of ours.
        static void DressVanillaPouch()
        {
            NetworkPrefab pouch = VanillaPouch();
            if (pouch == null || Main.IsServer || pouch.GetComponent<PouchDress>() != null) return;
            PouchLooks.AddBadge(pouch.transform, null, false);
            pouch.gameObject.AddComponent<PouchDress>();
        }
    }

    public static class PouchLooks
    {
        static readonly Dictionary<uint, PouchArt> ByPrefab = new Dictionary<uint, PouchArt>();
        static readonly Dictionary<string, Material> Mats = new Dictionary<string, Material>();
        static Color[] _tile;
        static int _tileSize;

        // The pouch's tile in the game's wood texture sheet (x, y, width, height), from the game's pouch mesh.
        static readonly Vector4 Rect = new Vector4(0.50122f, 0.37622f, 0.06006f, 0.06006f);
        // The front patch: its middle, in the pouch's frame (the pouch's front is its -z), and the badge's size.
        static readonly Vector3 PatchAt = new Vector3(0f, 0.072f, -0.071f);
        const float BadgeSize = 0.075f;

        public static void Register(uint prefab, PouchArt art) { ByPrefab[prefab] = art; }

        public static PouchArt For(uint prefab) { PouchArt a; return ByPrefab.TryGetValue(prefab, out a) ? a : null; }

        public static bool IsPouchItem(NetworkEntity e) { return e != null && e.Prefab != null && ByPrefab.ContainsKey(e.Prefab.Hash); }

        // The pouch's material with its tile recoloured to the bag colour: the tile is copied out of the game's sheet,
        // tinted keeping its shading, and the shader is pointed at it through the texture's scale and offset.
        public static Material Recoloured(Material pouchMat, PouchArt art)
        {
            if (pouchMat == null || art == null) return pouchMat;
            string key = pouchMat.name + "|" + art.R + "," + art.G + "," + art.B;
            Material m;
            if (Mats.TryGetValue(key, out m) && m != null) return m;
            Texture2D tex = Tinted(pouchMat.GetTexture("_MainTex"), new Color(art.R, art.G, art.B));
            if (tex == null) return pouchMat;
            m = new Material(pouchMat) { name = "Cheetos Farming pouch " + art.Badge };
            m.hideFlags = HideFlags.DontUnloadUnusedAsset;
            m.SetTexture("_MainTex", tex);
            m.SetTextureScale("_MainTex", new Vector2(1f / Rect.z, 1f / Rect.w));
            m.SetTextureOffset("_MainTex", new Vector2(-Rect.x / Rect.z, -Rect.y / Rect.w));
            if (m.HasProperty("_BumpMap")) m.SetTexture("_BumpMap", FarmPrefabs.FlatNormal());
            Mats[key] = m;
            return m;
        }

        static Texture2D Tinted(Texture sheet, Color tint)
        {
            if (_tile == null)
            {
                if (sheet == null) return null;
                _tileSize = 256;
                RenderTexture rt = RenderTexture.GetTemporary(_tileSize, _tileSize, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                RenderTexture was = RenderTexture.active;
                try
                {
                    Graphics.Blit(sheet, rt, new Vector2(Rect.z, Rect.w), new Vector2(Rect.x, Rect.y));
                    RenderTexture.active = rt;
                    var read = new Texture2D(_tileSize, _tileSize, TextureFormat.RGBA32, false);
                    read.ReadPixels(new Rect(0, 0, _tileSize, _tileSize), 0, 0);
                    read.Apply();
                    _tile = read.GetPixels();
                    UnityEngine.Object.Destroy(read);
                }
                finally { RenderTexture.active = was; RenderTexture.ReleaseTemporary(rt); }
            }
            // Brightness relative to the pouch's usual brown, laid over the bag colour.
            float mean = _tile.Average(c => c.grayscale);
            var px = new Color[_tile.Length];
            for (int i = 0; i < px.Length; i++)
            {
                float k = Mathf.Clamp(1.2f * _tile[i].grayscale / Mathf.Max(0.05f, mean), 0f, 1.7f);
                px[i] = new Color(Mathf.Clamp01(tint.r * k), Mathf.Clamp01(tint.g * k), Mathf.Clamp01(tint.b * k), 1f);
            }
            var t = new Texture2D(_tileSize, _tileSize, TextureFormat.RGBA32, true) { name = "Cheetos Farming pouch tint", wrapMode = TextureWrapMode.Repeat };
            t.SetPixels(px);
            t.Apply(true, true);
            t.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return t;
        }

        // The round picture on the pouch's front patch (shown, or hidden until PouchDress shows one).
        public static void AddBadge(Transform pouch, PouchArt art, bool shown)
        {
            if (Main.IsServer) return;
            var g = new GameObject("Cheetos Badge");
            g.transform.SetParent(pouch, false);
            g.transform.localPosition = PatchAt;
            g.AddComponent<MeshFilter>().sharedMesh = BadgeMesh();
            var r = g.AddComponent<MeshRenderer>();
            if (art != null) r.sharedMaterial = Models.CutoutMaterial(art.Badge);
            g.SetActive(shown);
        }

        public static void ShowBadge(GameObject badge, PouchArt art)
        {
            if (badge == null) return;
            if (art != null) badge.GetComponent<MeshRenderer>().sharedMaterial = Models.CutoutMaterial(art.Badge);
            badge.SetActive(art != null);
        }

        static Mesh _badge;
        static Mesh BadgeMesh()
        {
            if (_badge != null) return _badge;
            float s = BadgeSize / 2;
            _badge = new Mesh { name = "Cheetos Farming badge" };
            _badge.SetVertices(new List<Vector3> { new Vector3(-s, -s, 0), new Vector3(s, -s, 0), new Vector3(s, s, 0), new Vector3(-s, s, 0) });
            _badge.SetNormals(Enumerable.Repeat(new Vector3(0, 0, -1), 4).ToList());
            // Seen from the front (-z), x runs to the left: the picture's left edge is at +x.
            _badge.SetUVs(0, new List<Vector2> { new Vector2(1, 0), new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1) });
            _badge.SetUVs(3, Enumerable.Repeat(new Vector4(0, 0, 1, 1), 4).ToList());
            _badge.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0);
            _badge.RecalculateBounds();
            _badge.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return _badge;
        }
    }

    // On the game's pouch (players' games): while it holds one of ours, it takes that thing's colour and picture, and
    // the one at its mouth is hidden (it would show a pouch in the pouch).
    public sealed class PouchDress : MonoBehaviour
    {
        PickupDock _dock;
        MeshRenderer[] _rs;
        Material[][] _orig;
        GameObject _badge;
        PouchArt _shown;
        float _next;
        readonly List<Renderer> _hidden = new List<Renderer>();

        void Start()
        {
            _dock = GetComponentInChildren<PickupDock>(true);
            Transform mesh = transform.Find("Mesh");
            _rs = mesh != null ? mesh.GetComponentsInChildren<MeshRenderer>(true) : new MeshRenderer[0];
            _orig = _rs.Select(r => r.sharedMaterials).ToArray();
            Transform b = transform.Find("Cheetos Badge");
            _badge = b != null ? b.gameObject : null;
        }

        void Update()
        {
            if (Time.time < _next || _dock == null) return;
            _next = Time.time + 0.25f;
            Pickup docked = _dock.QuantityStored > 0 ? _dock.DockedPickup : null;
            NetworkEntity e = docked != null ? docked.GetComponent<NetworkEntity>() : null;
            PouchArt art = e != null && e.Prefab != null ? PouchLooks.For(e.Prefab.Hash) : null;
            if (art != _shown)
            {
                for (int i = 0; i < _rs.Length; i++)
                    _rs[i].sharedMaterials = art == null ? _orig[i] : _orig[i].Select(m => PouchLooks.Recoloured(m, art)).ToArray();
                PouchLooks.ShowBadge(_badge, art);
                _shown = art;
            }
            // Show again what left; hide ours at the mouth.
            foreach (Renderer r in _hidden.ToList())
                if (r == null || docked == null || !r.transform.IsChildOf(docked.transform)) { if (r != null) r.enabled = true; _hidden.Remove(r); }
            if (art != null && docked != null)
                foreach (Renderer r in docked.GetComponentsInChildren<Renderer>(true))
                    if (r.enabled) { r.enabled = false; _hidden.Add(r); }
        }

        void OnDisable() { foreach (Renderer r in _hidden) if (r != null) r.enabled = true; _hidden.Clear(); }
    }

    // Spawning things in a stack: one on its own, or several in the game's pouch (as the game's spawners do).
    public static class Stacks
    {
        public static NetworkEntity Spawn(NetworkPrefab p, int n, Vector3 at)
        {
            if (p == null || n <= 0) return null;
            if (n == 1) return PlotStore.SpawnItem(p, at);
            NetworkPrefab pouch = Compat.FindPrefab("Pouch");
            NetworkEntity bag = pouch != null ? PlotStore.SpawnItem(pouch, at) : null;
            PickupDock dock = bag != null ? bag.GetComponentInChildren<PickupDock>(true) : null;
            NetworkEntity one = PlotStore.SpawnItem(p, at + Vector3.up * 0.25f);
            Pickup pk = one != null ? one.GetComponent<Pickup>() : null;
            if (dock == null || pk == null) return one;
            try
            {
                var res = pk.DockInto(null, dock, n, true);
                Main.Log.Msg("spawned " + n + " " + p.name + " in a pouch (" + res + ")");
            }
            catch (Exception ex) { Main.Log.Warning("couldn't put " + n + " " + p.name + " in a pouch: " + ex.Message); }
            return bag;
        }
    }
}
