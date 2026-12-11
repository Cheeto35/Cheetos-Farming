using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Alta.Networking;
using UnityEngine;
using UnityEngine.Rendering;

namespace CheetosFarming
{
    // The mod's own models (Models\ in the source, built into the DLL as "Models/<file>"). Each is read once. In
    // players' games they become meshes and materials on the game's own shaders: the atlas shaders, told that the
    // whole texture is one tile (uv channel 3 = the tile's rectangle, x y width height).
    public static class Models
    {
        const string Prefix = "Models/";
        static HashSet<string> _names;
        static readonly Dictionary<string, List<ObjObject>> Objs = new Dictionary<string, List<ObjObject>>();
        static readonly Dictionary<string, Dictionary<string, ObjMaterial>> Mtls = new Dictionary<string, Dictionary<string, ObjMaterial>>();
        static readonly Dictionary<string, Texture2D> Textures = new Dictionary<string, Texture2D>();
        static readonly Dictionary<string, Material> Mats = new Dictionary<string, Material>();
        static readonly Dictionary<string, Mesh> Meshes = new Dictionary<string, Mesh>();

        public static bool Has(string file)
        {
            if (_names == null) _names = new HashSet<string>(typeof(Models).Assembly.GetManifestResourceNames().Where(n => n.StartsWith(Prefix)).Select(n => n.Substring(Prefix.Length)));
            return file != null && _names.Contains(file);
        }

        static Stream Open(string file)
        {
            Stream s = typeof(Models).Assembly.GetManifestResourceStream(Prefix + file);
            if (s == null) throw new FileNotFoundException("no built-in model file " + file);
            return s;
        }

        static string Text(string file) { using (var r = new StreamReader(Open(file))) return r.ReadToEnd(); }

        static byte[] Bytes(string file)
        {
            using (Stream s = Open(file))
            using (var m = new MemoryStream()) { s.CopyTo(m); return m.ToArray(); }
        }

        public static List<ObjObject> Load(string file, ObjFrame frame)
        {
            string key = file + "|" + frame;
            List<ObjObject> o;
            if (!Objs.TryGetValue(key, out o)) Objs[key] = o = ObjReader.Parse(Text(file), frame, ObjReader.TurnsPieces(file), ObjReader.TwoSided(file));
            return o;
        }

        public static ObjObject Part(string file, ObjFrame frame, string name)
        {
            ObjObject o = Load(file, frame).FirstOrDefault(x => x.Name == name);
            if (o == null) throw new Exception(file + " has no part '" + name + "'");
            return o;
        }

        public static Box Bounds(IEnumerable<ObjObject> objs) { return Box.Around(objs.SelectMany(o => o.Positions)); }

        public static Vector3 U(V3 v) { return new Vector3(v.X, v.Y, v.Z); }

        static Dictionary<string, ObjMaterial> Mtl(string objFile)
        {
            string file = Path.ChangeExtension(objFile, ".mtl");
            Dictionary<string, ObjMaterial> m;
            if (!Mtls.TryGetValue(file, out m)) Mtls[file] = m = Has(file) ? ObjReader.ParseMtl(Text(file)) : new Dictionary<string, ObjMaterial>();
            return m;
        }

        // A mesh of one model part, its points moved by "place" (players' games only).
        public static Mesh MeshOf(string key, ObjObject o, Matrix4x4 place)
        {
            Mesh mesh;
            if (Meshes.TryGetValue(key, out mesh) && mesh != null) return mesh;
            mesh = new Mesh { name = "Cheetos Farming " + o.Name };
            if (o.Positions.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(o.Positions.Select(p => place.MultiplyPoint3x4(U(p))).ToList());
            mesh.SetNormals(o.Normals.Select(n => place.MultiplyVector(U(n)).normalized).ToList());
            mesh.SetUVs(0, o.Uvs.Select(u => new Vector2(u.X, u.Y)).ToList());
            // The game's atlas shaders read the texture tile from uv 3: for our own textures the whole texture is the
            // tile; faces of a "tile_<id>" material get that tile of the town's texture sheet (each material has its
            // own corners, so no corner is on two tiles).
            var tile = new List<Vector4>(o.Positions.Count);
            for (int i = 0; i < o.Positions.Count; i++) tile.Add(new Vector4(0f, 0f, 1f, 1f));
            foreach (ObjSubmesh s in o.Submeshes)
            {
                BuildingTiles.Tile bt = BuildingTiles.ForMaterial(s.Material);
                if (bt == null) continue;
                float[] r = BuildingTiles.Rect(bt);
                foreach (int c in s.Triangles) tile[c] = new Vector4(r[0], r[1], r[2], r[3]);
            }
            mesh.SetUVs(3, tile);
            mesh.subMeshCount = o.Submeshes.Count;
            for (int i = 0; i < o.Submeshes.Count; i++) mesh.SetTriangles(o.Submeshes[i].Triangles, i);
            mesh.RecalculateBounds();
            mesh.hideFlags = HideFlags.DontUnloadUnusedAsset;
            UnityEngine.Object.DontDestroyOnLoad(mesh);
            Meshes[key] = mesh;
            return mesh;
        }

        // Shows a model part under "parent" (players' games only; null on the server). Its points are moved by
        // "shift" first (so a moving part can turn about its own pivot). "texture" and "emission" replace what the
        // .mtl names (for the models with a texture per item).
        public static GameObject Show(Transform parent, string objFile, ObjFrame frame, ObjObject o, Vector3 at, Quaternion rot, Vector3 shift, string texture = null, string emission = null)
        {
            if (Main.IsServer) return null;
            var g = new GameObject(string.IsNullOrEmpty(o.Name) ? Path.GetFileNameWithoutExtension(objFile) : o.Name);
            g.layer = parent.gameObject.layer;
            g.transform.SetParent(parent, false);
            g.transform.localPosition = at;
            g.transform.localRotation = rot;
            g.AddComponent<MeshFilter>().sharedMesh = MeshOf(objFile + "|" + frame + "|" + o.Name + "|" + shift.ToString("F4"), o, Matrix4x4.Translate(shift));
            g.AddComponent<MeshRenderer>().sharedMaterials = MaterialsOf(objFile, o, texture, emission);
            TownAtlas.SwapWhenFound(g);
            return g;
        }

        // Every part of a model, each at the same place.
        public static void ShowAll(Transform parent, string objFile, ObjFrame frame, Vector3 at, Quaternion rot, Vector3 shift, string texture = null, string emission = null)
        {
            foreach (ObjObject o in Load(objFile, frame)) Show(parent, objFile, frame, o, at, rot, shift, texture, emission);
        }

        public static Material[] MaterialsOf(string objFile, ObjObject o, string texture, string emission)
        {
            Dictionary<string, ObjMaterial> mtl = Mtl(objFile);
            return o.Submeshes.Select(s =>
            {
                if (BuildingTiles.ForMaterial(s.Material) != null) return TownAtlas.Get();
                ObjMaterial m;
                if (!mtl.TryGetValue(s.Material, out m)) m = new ObjMaterial { Name = s.Material };
                return Make(m, texture ?? m.Texture, texture != null ? emission : (emission ?? m.Emission));
            }).ToArray();
        }

        // ---- materials ----

        static Material _plain, _leaf;

        // A vanilla material on the given shader, found on a vanilla prefab (or anywhere loaded).
        static Material Template(string shader, string prefab)
        {
            NetworkPrefab p = Compat.FindPrefab(prefab);
            Material m = p == null ? null : p.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials)
                .FirstOrDefault(x => x != null && x.shader != null && x.shader.name.Contains(shader));
            if (m == null) m = Resources.FindObjectsOfTypeAll<Material>().FirstOrDefault(x => x != null && x.shader != null && x.shader.name.Contains(shader));
            if (m == null) throw new Exception("no material on a " + shader + " shader");
            return m;
        }

        // A cut-out picture (a badge, a page): the game's leaf shader, which drops the texture's clear parts.
        public static Material CutoutMaterial(string texture) { return Make(new ObjMaterial { Name = texture, Cutout = true }, texture, null); }

        internal static Material Plain { get { return _plain != null ? _plain : (_plain = Template("SimpleStandardAtlasedTexcoord", "Potato Full Cooked")); } }
        static Material Leaf { get { return _leaf != null ? _leaf : (_leaf = Template("NoWindFoliageAtlasedTexcoord", "Carrot Leaves")); } }

        // Painted models use the game's item shader; cut-out leaves its leaf shader; glowing flames the item shader
        // blended by the texture's alpha.
        static Material Make(ObjMaterial m, string texture, string emission)
        {
            // A plant's glowing parts (the glowing mushroom's threads) are solid cut-out leaves that glow, not see-through
            // flames (the clump's roots showed through it).
            bool plant = (texture ?? m.Name ?? "").StartsWith("plant_", StringComparison.OrdinalIgnoreCase);
            bool flame = m.Cutout && emission != null && !plant, leaf = m.Cutout && !flame;
            string key = texture + "|" + emission + "|" + (flame ? "flame" : leaf ? "leaf" : "plain");
            Material mat;
            if (Mats.TryGetValue(key, out mat) && mat != null) return mat;
            mat = new Material(leaf ? Leaf : Plain) { name = "Cheetos Farming " + Path.GetFileNameWithoutExtension(texture ?? m.Name) };
            mat.hideFlags = HideFlags.DontUnloadUnusedAsset;
            if (texture != null) mat.SetTexture("_MainTex", Tex(texture, false));
            if (mat.HasProperty("_BumpMap")) mat.SetTexture("_BumpMap", FarmPrefabs.FlatNormal());
            // Leaves and flames are already modelled with a back side.
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", (float)CullMode.Back);
            if (emission != null)
            {
                mat.SetTexture("_EmissionMap", Tex(emission, false));
                mat.SetColor("_Emission", Color.white);
                mat.SetFloat("_IsUsingEmission", 1f);
                mat.SetFloat("_EmissionStrength", 1.5f);
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            if (flame)
            {
                mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                mat.SetFloat("_ZWrite", 0f);
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.renderQueue = (int)RenderQueue.Transparent;
            }
            Mats[key] = mat;
            return mat;
        }

        // A built-in texture (players' games), read once.
        public static Texture2D Texture(string file) { return Tex(file, false); }

        static Texture2D Tex(string file, bool linear)
        {
            Texture2D t;
            if (Textures.TryGetValue(file, out t) && t != null) return t;
            t = new Texture2D(2, 2, TextureFormat.RGBA32, true, linear) { name = "Cheetos Farming " + Path.GetFileNameWithoutExtension(file) };
            if (!ImageConversion.LoadImage(t, Bytes(file), true)) throw new Exception("couldn't read " + file);
            t.wrapMode = TextureWrapMode.Repeat;
            t.filterMode = FilterMode.Trilinear;
            t.anisoLevel = 4;
            t.hideFlags = HideFlags.DontUnloadUnusedAsset;
            UnityEngine.Object.DontDestroyOnLoad(t);
            Textures[file] = t;
            return t;
        }
    }
}
