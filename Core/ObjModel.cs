using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace CheetosFarming
{
    public struct V2 { public float X, Y; public V2(float x, float y) { X = x; Y = y; } }

    public struct V3
    {
        public float X, Y, Z;
        public V3(float x, float y, float z) { X = x; Y = y; Z = z; }
    }

    // An axis-aligned box.
    public struct Box
    {
        public V3 Min, Max;
        public V3 Center { get { return new V3((Min.X + Max.X) / 2, (Min.Y + Max.Y) / 2, (Min.Z + Max.Z) / 2); } }
        public V3 Size { get { return new V3(Max.X - Min.X, Max.Y - Min.Y, Max.Z - Min.Z); } }

        public static Box Around(IEnumerable<V3> points)
        {
            var b = new Box { Min = new V3(float.MaxValue, float.MaxValue, float.MaxValue), Max = new V3(float.MinValue, float.MinValue, float.MinValue) };
            foreach (V3 p in points)
            {
                b.Min = new V3(Math.Min(b.Min.X, p.X), Math.Min(b.Min.Y, p.Y), Math.Min(b.Min.Z, p.Z));
                b.Max = new V3(Math.Max(b.Max.X, p.X), Math.Max(b.Max.Y, p.Y), Math.Max(b.Max.Z, p.Z));
            }
            return b;
        }
    }

    // How a model's Blender axes become the game's. Blender's OBJ export writes Blender (X, Y, Z) as (X, Z, -Y).
    //   Item:  the model's own frame, as the art references were exported (the game's x mirrored): (-x, y, z).
    //   House: the kitchen house's frame (Blender X = the house's x, Blender Y = its z): (x, y, -z).
    // Both are mirror images, so every triangle's winding is flipped to keep it facing out.
    public enum ObjFrame { Item, House }

    public sealed class ObjSubmesh
    {
        public string Material;
        public readonly List<int> Triangles = new List<int>();
    }

    // One object of an OBJ file: its own corners (each position + uv + normal once) and a submesh per material.
    public sealed class ObjObject
    {
        public string Name = "";
        public readonly List<V3> Positions = new List<V3>();
        public readonly List<V3> Normals = new List<V3>();
        public readonly List<V2> Uvs = new List<V2>();
        public readonly List<ObjSubmesh> Submeshes = new List<ObjSubmesh>();
        internal readonly List<int> PositionIndex = new List<int>(); // which file position each corner came from

        public Box Bounds() { return Box.Around(Positions); }
    }

    public sealed class ObjMaterial
    {
        public string Name, Texture, Emission;
        public bool Cutout;
    }

    public static class ObjReader
    {
        static float F(string s) { return float.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture); }

        static V3 ToGame(float x, float y, float z, ObjFrame frame)
        {
            return frame == ObjFrame.Item ? new V3(-x, y, z) : new V3(x, y, -z);
        }

        static int Index(string s, int count)
        {
            int i = int.Parse(s, CultureInfo.InvariantCulture);
            return i < 0 ? count + i : i - 1;
        }

        // Models whose open shapes (a pie's dish and filling) the inside-out check misreads: never turned. Their
        // faces are drawn from both sides instead (some of their pieces face in, some out: turned, the filling went
        // see-through; left alone, the underside did).
        static readonly string[] NeverTurned = { "pie_closed.obj", "pie_lattice.obj" };

        public static bool TurnsPieces(string file) { return System.Array.IndexOf(NeverTurned, file) < 0; }
        public static bool TwoSided(string file) { return System.Array.IndexOf(NeverTurned, file) >= 0 || System.Array.IndexOf(BothSides, file) >= 0; }

        // Turned right side out but drawn from both sides too: the watering can, drawn in the game's metals (one side
        // of a face only) part by part, showed through from inside.
        static readonly string[] BothSides = { "watering_can.obj" };

        public static List<ObjObject> Parse(string text, ObjFrame frame, bool turnPieces = true, bool twoSided = false)
        {
            var pos = new List<V3>();
            var uv = new List<V2>();
            var nrm = new List<V3>();
            var objects = new List<ObjObject>();
            ObjObject cur = null;
            ObjSubmesh sub = null;
            string material = "";
            var corners = new Dictionary<string, int>();

            Func<ObjObject> current = () =>
            {
                if (cur == null) { cur = new ObjObject(); objects.Add(cur); corners.Clear(); sub = null; }
                return cur;
            };

            foreach (string raw in text.Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                string[] p = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                switch (p[0])
                {
                    case "v": pos.Add(ToGame(F(p[1]), F(p[2]), F(p[3]), frame)); break;
                    case "vt": uv.Add(new V2(F(p[1]), p.Length > 2 ? F(p[2]) : 0f)); break;
                    case "vn": nrm.Add(ToGame(F(p[1]), F(p[2]), F(p[3]), frame)); break;
                    case "o":
                    case "g":
                        cur = new ObjObject { Name = p.Length > 1 ? line.Substring(p[0].Length).Trim() : "" };
                        objects.Add(cur);
                        corners.Clear();
                        sub = null;
                        break;
                    case "usemtl":
                        material = p.Length > 1 ? line.Substring(6).Trim() : "";
                        sub = null;
                        break;
                    case "f":
                    {
                        ObjObject o = current();
                        if (sub == null || sub.Material != material)
                        {
                            sub = o.Submeshes.FirstOrDefault(s => s.Material == material);
                            if (sub == null) { sub = new ObjSubmesh { Material = material }; o.Submeshes.Add(sub); }
                        }
                        var face = new List<int>();
                        for (int i = 1; i < p.Length; i++)
                        {
                            int c;
                            if (!corners.TryGetValue(material + "|" + p[i], out c))
                            {
                                string[] k = p[i].Split('/');
                                int vi = Index(k[0], pos.Count);
                                c = o.Positions.Count;
                                o.Positions.Add(pos[vi]);
                                o.PositionIndex.Add(vi);
                                o.Uvs.Add(k.Length > 1 && k[1].Length > 0 ? uv[Index(k[1], uv.Count)] : new V2(0, 0));
                                o.Normals.Add(k.Length > 2 && k[2].Length > 0 ? nrm[Index(k[2], nrm.Count)] : new V3(0, 1, 0));
                                corners[material + "|" + p[i]] = c;
                            }
                            face.Add(c);
                        }
                        // A fan from the first corner; each triangle wound the other way round (the frame is mirrored).
                        for (int i = 1; i + 1 < face.Count; i++)
                        {
                            sub.Triangles.Add(face[0]);
                            sub.Triangles.Add(face[i + 1]);
                            sub.Triangles.Add(face[i]);
                        }
                        break;
                    }
                }
            }
            List<ObjObject> result = objects.Where(o => o.Positions.Count > 0).ToList();
            // Some item models have pieces built inside out (faces and normals pointing in): turn those right side out.
            // (Not the house frame: a room's walls are seen from inside, and would look inside out.)
            if (frame == ObjFrame.Item && turnPieces) foreach (ObjObject o in result) TurnOutPieces(o);
            if (twoSided) foreach (ObjObject o in result) BackFaces(o);
            return result;
        }

        // Gives every face a back: a copy wound the other way, on its own copies of the corners with reversed normals.
        static void BackFaces(ObjObject o)
        {
            var copies = new Dictionary<int, int>();
            foreach (ObjSubmesh s in o.Submeshes)
            {
                int n = s.Triangles.Count;
                for (int t = 0; t + 2 < n; t += 3)
                {
                    var c = new int[3];
                    for (int k = 0; k < 3; k++)
                    {
                        int cn = s.Triangles[t + k], m;
                        if (!copies.TryGetValue(cn, out m))
                        {
                            m = o.Positions.Count;
                            o.Positions.Add(o.Positions[cn]);
                            o.Uvs.Add(o.Uvs[cn]);
                            V3 nm = o.Normals[cn];
                            o.Normals.Add(new V3(-nm.X, -nm.Y, -nm.Z));
                            o.PositionIndex.Add(o.PositionIndex[cn]);
                            copies[cn] = m;
                        }
                        c[k] = m;
                    }
                    s.Triangles.Add(c[0]); s.Triangles.Add(c[2]); s.Triangles.Add(c[1]);
                }
            }
        }

        // The volume the object's faces enclose: positive when they face out (for a closed shape).
        public static float Volume(ObjObject o)
        {
            double v = 0;
            foreach (ObjSubmesh s in o.Submeshes)
                for (int t = 0; t + 2 < s.Triangles.Count; t += 3)
                    v += Signed(o.Positions[s.Triangles[t]], o.Positions[s.Triangles[t + 1]], o.Positions[s.Triangles[t + 2]]);
            return (float)v;
        }

        // Some models have pieces built inside out: faces (and their normals) pointing in, so the inside wall shows
        // and the outside is invisible. A piece counts as inside out when, measured around its own centre, it encloses
        // clearly negative volume: at least 7% of its bounding box, and 30% of all its faces' volume. (Leaf cards and
        // other thin, double-sided pieces come to nearly nothing and are left alone.) Such a piece has its faces wound
        // the same way as their neighbours across shared edges, and is then turned to face out. A turned face is
        // rewound onto its own copies of its corners with reversed normals.
        static void TurnOutPieces(ObjObject o)
        {
            var tris = new List<int[]>();
            for (int si = 0; si < o.Submeshes.Count; si++)
                for (int t = 0; t + 2 < o.Submeshes[si].Triangles.Count; t += 3)
                    tris.Add(new[] { si, t });
            Func<int, int, int> corner = (ti, k) => o.Submeshes[tris[ti][0]].Triangles[tris[ti][1] + k];
            Func<int, int, int> pos = (ti, k) => o.PositionIndex[corner(ti, k)];
            Func<int, int, long> key = (x, y) => x < y ? ((long)x << 32) | (uint)y : ((long)y << 32) | (uint)x;
            var byEdge = new Dictionary<long, List<int>>();
            for (int ti = 0; ti < tris.Count; ti++)
                for (int k = 0; k < 3; k++)
                {
                    long e = key(pos(ti, k), pos(ti, (k + 1) % 3));
                    List<int> l;
                    if (!byEdge.TryGetValue(e, out l)) byEdge[e] = l = new List<int>();
                    l.Add(ti);
                }
            Func<int, int, int, bool> runs = (ti, x, y) =>
            {
                for (int k = 0; k < 3; k++) if (pos(ti, k) == x && pos(ti, (k + 1) % 3) == y) return true;
                return false;
            };
            var flip = new bool[tris.Count];
            var seen = new bool[tris.Count];
            for (int seed = 0; seed < tris.Count; seed++)
            {
                if (seen[seed]) continue;
                // The connected piece around this triangle.
                var piece = new List<int>();
                var queue = new Queue<int>();
                seen[seed] = true;
                queue.Enqueue(seed);
                while (queue.Count > 0)
                {
                    int ti = queue.Dequeue();
                    piece.Add(ti);
                    for (int k = 0; k < 3; k++)
                        foreach (int nb in byEdge[key(pos(ti, k), pos(ti, (k + 1) % 3))])
                            if (!seen[nb]) { seen[nb] = true; queue.Enqueue(nb); }
                }
                // Its volume around its own centre, against its bounding box and all its faces' volume.
                var pts = piece.SelectMany(ti => new[] { o.Positions[corner(ti, 0)], o.Positions[corner(ti, 1)], o.Positions[corner(ti, 2)] }).ToList();
                Box bb = Box.Around(pts);
                V3 c = new V3(pts.Average(p => p.X), pts.Average(p => p.Y), pts.Average(p => p.Z));
                Func<int, double> vol = ti => Signed(Minus(o.Positions[corner(ti, 0)], c), Minus(o.Positions[corner(ti, 1)], c), Minus(o.Positions[corner(ti, 2)], c));
                double total = piece.Sum(vol), all = piece.Sum(ti => Math.Abs(vol(ti)));
                double box = (double)bb.Size.X * bb.Size.Y * bb.Size.Z;
                if (box <= 0 || all <= 0 || total / box >= -0.07 || total / all >= -0.3) continue;
                // Wind the piece's faces like their neighbours (across edges shared by exactly two faces).
                var set = new Dictionary<int, bool> { { piece[0], false } };
                queue.Enqueue(piece[0]);
                while (queue.Count > 0)
                {
                    int ti = queue.Dequeue();
                    for (int k = 0; k < 3; k++)
                    {
                        int x = pos(ti, k), y = pos(ti, (k + 1) % 3);
                        List<int> l = byEdge[key(x, y)];
                        if (l.Count != 2) continue;
                        foreach (int nb in l)
                        {
                            if (nb == ti || set.ContainsKey(nb)) continue;
                            bool same = runs(nb, x, y);
                            set[nb] = set[ti] ? !same : same;
                            queue.Enqueue(nb);
                        }
                    }
                }
                foreach (int ti in piece) if (!set.ContainsKey(ti)) set[ti] = false;
                double oriented = piece.Sum(ti => set[ti] ? -vol(ti) : vol(ti));
                foreach (int ti in piece) flip[ti] = oriented < 0 ? !set[ti] : set[ti];
            }
            var copies = new Dictionary<int, int>();
            for (int ti = 0; ti < tris.Count; ti++)
            {
                if (!flip[ti]) continue;
                List<int> tl = o.Submeshes[tris[ti][0]].Triangles;
                int start = tris[ti][1];
                for (int k = 0; k < 3; k++)
                {
                    int cn = tl[start + k], n;
                    if (!copies.TryGetValue(cn, out n))
                    {
                        n = o.Positions.Count;
                        o.Positions.Add(o.Positions[cn]);
                        o.Uvs.Add(o.Uvs[cn]);
                        V3 nm = o.Normals[cn];
                        o.Normals.Add(new V3(-nm.X, -nm.Y, -nm.Z));
                        o.PositionIndex.Add(o.PositionIndex[cn]);
                        copies[cn] = n;
                    }
                    tl[start + k] = n;
                }
                int sw = tl[start + 1]; tl[start + 1] = tl[start + 2]; tl[start + 2] = sw;
            }
        }

        static V3 Minus(V3 a, V3 b) { return new V3(a.X - b.X, a.Y - b.Y, a.Z - b.Z); }

        static double Signed(V3 a, V3 b, V3 c)
        {
            // Mirroring the axes and flipping the winding cancel out, so this is the OBJ's own signed volume.
            return (a.X * (b.Y * c.Z - b.Z * c.Y) - a.Y * (b.X * c.Z - b.Z * c.X) + a.Z * (b.X * c.Y - b.Y * c.X)) / 6.0;
        }

        public static Dictionary<string, ObjMaterial> ParseMtl(string text)
        {
            var result = new Dictionary<string, ObjMaterial>();
            ObjMaterial cur = null;
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                int sp = line.IndexOfAny(new[] { ' ', '\t' });
                string key = sp < 0 ? line : line.Substring(0, sp), rest = sp < 0 ? "" : line.Substring(sp + 1).Trim();
                if (key == "newmtl") { cur = new ObjMaterial { Name = rest }; result[rest] = cur; continue; }
                if (cur == null) continue;
                if (key == "map_Kd") cur.Texture = rest;
                else if (key == "map_Ke") cur.Emission = rest;
                else if (key == "map_d") cur.Cutout = true;
            }
            return result;
        }

        // The separate connected pieces of an object (faces joined by shared positions), as boxes.
        public static List<Box> Islands(ObjObject o)
        {
            var parent = new Dictionary<int, int>();
            Func<int, int> find = null;
            find = i =>
            {
                int p;
                if (!parent.TryGetValue(i, out p)) { parent[i] = i; return i; }
                if (p == i) return i;
                int r = find(p);
                parent[i] = r;
                return r;
            };
            foreach (ObjSubmesh s in o.Submeshes)
                for (int t = 0; t + 2 < s.Triangles.Count; t += 3)
                {
                    int a = find(o.PositionIndex[s.Triangles[t]]);
                    for (int k = 1; k < 3; k++)
                    {
                        int b = find(o.PositionIndex[s.Triangles[t + k]]);
                        if (a != b) parent[b] = a;
                    }
                }
            var groups = new Dictionary<int, List<V3>>();
            for (int c = 0; c < o.Positions.Count; c++)
            {
                int root = find(o.PositionIndex[c]);
                List<V3> g;
                if (!groups.TryGetValue(root, out g)) groups[root] = g = new List<V3>();
                g.Add(o.Positions[c]);
            }
            return groups.Values.Select(Box.Around).ToList();
        }
    }
}
