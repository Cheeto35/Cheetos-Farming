using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CheetosFarming
{
    // The town buildings' material (the game's Buildings atlas: one texture sheet of walls, bricks, planks and roof
    // tiles, drawn tile by tile from uv 3). Our buildings use it as it is, so they look like the town's own. It is
    // loaded with the town; until then a plain stand-in shows and is swapped once the town's material is there.
    public static class TownAtlas
    {
        static Material _found, _standIn;
        static float _nextLook;

        public static Material Get() { return Find() ?? StandIn; }

        public static Material Find()
        {
            if (_found != null) return _found;
            if (Time.realtimeSinceStartup < _nextLook) return null;
            _nextLook = Time.realtimeSinceStartup + 2f;
            List<Material> all = Resources.FindObjectsOfTypeAll<Material>().Where(m => m != null && m.shader != null).ToList();
            _found = all.FirstOrDefault(m => m.name == "Buildings_Atlas_m")
                ?? all.FirstOrDefault(m => m.name.StartsWith("Buildings_Atlas_m"))
                ?? all.FirstOrDefault(m => m.HasProperty("_MainTex") && m.GetTexture("_MainTex") != null && m.GetTexture("_MainTex").name == "Buildings_MainTex_Atlas");
            if (_found != null) Main.Log.Msg("town texture sheet: material '" + _found.name + "' on " + _found.shader.name);
            return _found;
        }

        public static bool IsStandIn(Material m) { return m != null && m == _standIn; }

        static Material StandIn
        {
            get
            {
                if (_standIn != null) return _standIn;
                _standIn = new Material(Models.Plain) { name = "Cheetos Farming town tiles (waiting)" };
                _standIn.hideFlags = HideFlags.DontUnloadUnusedAsset;
                var t = new Texture2D(2, 2);
                t.SetPixels(Enumerable.Repeat(new Color(0.72f, 0.68f, 0.6f), 4).ToArray());
                t.Apply();
                t.hideFlags = HideFlags.DontUnloadUnusedAsset;
                _standIn.SetTexture("_MainTex", t);
                return _standIn;
            }
        }

        // A renderer showing the stand-in gets the town's material as soon as it is loaded.
        public static void SwapWhenFound(GameObject g)
        {
            MeshRenderer r = g != null ? g.GetComponent<MeshRenderer>() : null;
            if (r != null && r.sharedMaterials.Any(IsStandIn) && g.GetComponent<TownAtlasSwap>() == null) g.AddComponent<TownAtlasSwap>();
        }

        // A Unity box of the given size on one town tile, its tile repeated every tileMeters.
        static readonly Dictionary<string, Mesh> Boxes = new Dictionary<string, Mesh>();
        public static Mesh Box(Vector3 size, string tileId, float tileMeters, float vStart = 0f)
        {
            string key = size.ToString("F3") + "|" + tileId + "|" + tileMeters + "|" + vStart.ToString("F3");
            Mesh mesh;
            if (Boxes.TryGetValue(key, out mesh) && mesh != null) return mesh;
            // Timber tiles: the grain runs along each beam, as on the game's own beams.
            TileBoxMesh b = TileBox.Build(new V3(size.x, size.y, size.z), tileMeters, vStart, tileId.StartsWith("wood_"));
            float[] r = BuildingTiles.Rect(BuildingTiles.Get(tileId));
            mesh = new Mesh { name = "Cheetos Farming tile box " + tileId };
            mesh.SetVertices(b.Positions.Select(Models.U).ToList());
            mesh.SetNormals(b.Normals.Select(Models.U).ToList());
            mesh.SetUVs(0, b.Uvs.Select(u => new Vector2(u.X, u.Y)).ToList());
            mesh.SetUVs(3, Enumerable.Repeat(new Vector4(r[0], r[1], r[2], r[3]), b.Positions.Count).ToList());
            mesh.SetTriangles(b.Triangles, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            mesh.hideFlags = HideFlags.DontUnloadUnusedAsset;
            Boxes[key] = mesh;
            return mesh;
        }
    }

    public sealed class TownAtlasSwap : MonoBehaviour
    {
        float _next;

        void Update()
        {
            if (Time.realtimeSinceStartup < _next) return;
            _next = Time.realtimeSinceStartup + 1f;
            Material town = TownAtlas.Find();
            if (town == null) return;
            MeshRenderer r = GetComponent<MeshRenderer>();
            if (r != null) r.sharedMaterials = r.sharedMaterials.Select(m => TownAtlas.IsStandIn(m) ? town : m).ToArray();
            Destroy(this);
        }
    }
}
