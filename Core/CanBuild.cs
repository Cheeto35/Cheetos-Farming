using System;
using System.Collections.Generic;

namespace CheetosFarming
{
    // A nail on a crafting piece: where its head sits and the way it's hammered in.
    public struct CanNail
    {
        public V3 At, Dir;
        public CanNail(V3 at, V3 dir) { At = at; Dir = dir; }
    }

    // One piece of the watering can on the crafting table: its shape (in the can's frame, standing on y 0, spout to
    // +z), the material it's made from ("plate", "bits" or "strap"), its build step and its nails.
    // Where the finished can is held: a bar the hand slides along, from From for Along.
    public sealed class CanHold
    {
        public string Name;
        public V3 From, Along;
    }

    public sealed class CanPart
    {
        public string Name, Source;
        public int Level;
        public float NailTimeScale = 1f;   // times the game's time to nail it before it pops out
        public readonly List<V3> Positions = new List<V3>();
        public readonly List<int> Triangles = new List<int>();
        public readonly List<CanNail> Nails = new List<CanNail>();
        public CanPart(string name, string source, int level) { Name = name; Source = source; Level = level; }
    }

    // The watering can's build at the crafting table, piece by piece, in the shape of the can model
    // (watering_can.obj): a body 0.14 m round and 0.30 m tall, a carrying handle arching over the top front to back,
    // a grip on the back and a spout rising from low on the front to the rose.
    //   1 plate: the body.  3 buckles: rings at the foot, the middle and the rim, 6 nails round each.
    //   1 plate: the spout, 1 nail each side of its base.  2 buckles: the handle and the grip, 1 nail at each end.
    //   The rings get twice the game's time to nail.
    //   2 leather straps: a wrap round the middle of each handle, 1 nail each.
    public static class CanBuild
    {
        const int Segs = 24;
        public const float BodyR = 0.14f, Wall = 0.006f, Rim = 0.30f;
        const float RingOut = 0.148f, RingH = 0.024f, NailR = 0.150f;
        static readonly float[] RingY = { 0.012f, 0.11f, 0.288f };

        // The finished can shows each piece in the material it was made of: piece i is drawn as this part of
        // watering_can.obj (null: as its own piece shape, the leather straps) ...
        public static string LookPart(int piece) { return piece >= 0 && piece < Looks.Length ? Looks[piece] : null; }
        static readonly string[] Looks = { "body", "ring_foot", "ring_middle", "ring_rim", "spout", "handle", "grip", null, null };

        // ... and keeps its material in this slot of the can's material parts (the game's wooden bucket's list:
        // 0-4 and 7-12 are iron, 5 and 6 oak, so a can made before this shows iron everywhere).
        public static int ResultSlot(int piece) { return piece >= 0 && piece < Slots.Length ? Slots[piece] : -1; }
        static readonly int[] Slots = { 0, 1, 2, 3, 4, 7, 8, 9, 10 };

        // The can is held only by its carrying handle (along the top, front to back) and its back grip (up the
        // back), as the model has them.
        public static List<CanHold> Holds()
        {
            return new List<CanHold>
            {
                new CanHold { Name = "handle", From = new V3(0f, 0.372f, -0.08f), Along = new V3(0f, 0f, 0.15f) },
                new CanHold { Name = "grip", From = new V3(0f, 0.16f, -0.202f), Along = new V3(0f, 0.10f, 0f) },
            };
        }

        public static List<CanPart> Parts()
        {
            var list = new List<CanPart>();

            var core = new CanPart("core", "plate", 0);
            Band(core, BodyR - Wall, BodyR, 0f, Rim);
            Disc(core, BodyR - Wall, 0f, Wall);
            list.Add(core);

            string[] rings = { "ring foot", "ring middle", "ring rim" };
            for (int r = 0; r < 3; r++)
            {
                var ring = new CanPart(rings[r], "bits", 1) { NailTimeScale = 2f };
                Band(ring, BodyR, RingOut, RingY[r] - RingH / 2, RingY[r] + RingH / 2);
                for (int k = 0; k < 6; k++)
                {
                    double a = k * Math.PI / 3;
                    float c = (float)Math.Cos(a), s = (float)Math.Sin(a);
                    ring.Nails.Add(new CanNail(new V3(c * NailR, RingY[r], s * NailR), new V3(-c, 0, -s)));
                }
                list.Add(ring);
            }

            // The spout: a plate against the body low on the front, the pipe up to the rose.
            var spout = new CanPart("spout", "plate", 2);
            Block(spout, new V3(-0.05f, 0.035f, 0.135f), new V3(0.05f, 0.095f, 0.145f));
            V3 a0 = new V3(0, 0.065f, 0.12f), a1 = new V3(0, 0.215f, 0.385f);
            Tube(spout, new[] { a0, a1 }, 0.022f, true);
            V3 axis = Norm(Sub(a1, a0));
            Tube(spout, new[] { a1, Add(a1, Mul(axis, 0.03f)) }, 0.045f, true);
            foreach (float x in new[] { -0.04f, 0.04f })
                spout.Nails.Add(new CanNail(new V3(x, 0.065f, 0.146f), new V3(0, 0, -1)));
            list.Add(spout);

            // The carrying handle: an arch over the top, its feet on the rim at the back and the front.
            var handle = new CanPart("handle", "bits", 3);
            var arch = new List<V3>();
            for (int i = 0; i <= 12; i++)
            {
                double t = i * Math.PI / 12;
                arch.Add(new V3(0, Rim + 0.08f * (float)Math.Sin(t), -0.137f * (float)Math.Cos(t)));
            }
            arch[0] = new V3(0, Rim + 0.006f, -0.137f);
            arch[12] = new V3(0, Rim + 0.006f, 0.137f);
            Tube(handle, arch.ToArray(), 0.011f, true);
            foreach (float z in new[] { -0.137f, 0.137f })
            {
                Block(handle, new V3(-0.016f, Rim, z - 0.012f), new V3(0.016f, Rim + 0.006f, z + 0.012f));
                handle.Nails.Add(new CanNail(new V3(0, Rim + 0.007f, z), new V3(0, -1, 0)));
            }
            list.Add(handle);

            // The grip: a loop out from the back of the body, its ends on pads against the body.
            var grip = new CanPart("grip", "bits", 3);
            Tube(grip, new[] { new V3(0, 0.145f, -0.143f), new V3(0, 0.15f, -0.185f), new V3(0, 0.18f, -0.21f), new V3(0, 0.23f, -0.21f), new V3(0, 0.26f, -0.185f), new V3(0, 0.265f, -0.143f) }, 0.011f, true);
            foreach (float y in new[] { 0.145f, 0.265f })
            {
                Block(grip, new V3(-0.016f, y - 0.012f, -0.149f), new V3(0.016f, y + 0.012f, -0.141f));
                grip.Nails.Add(new CanNail(new V3(0, y, -0.150f), new V3(0, 0, 1)));
            }
            list.Add(grip);

            // A leather wrap round the middle of each.
            var hs = new CanPart("handle strap", "strap", 4);
            Tube(hs, new[] { new V3(0, Rim + 0.08f, -0.03f), new V3(0, Rim + 0.08f, 0.03f) }, 0.017f, true);
            hs.Nails.Add(new CanNail(new V3(0, Rim + 0.08f + 0.018f, 0), new V3(0, -1, 0)));
            list.Add(hs);
            var gs = new CanPart("grip strap", "strap", 4);
            Tube(gs, new[] { new V3(0, 0.18f, -0.21f), new V3(0, 0.23f, -0.21f) }, 0.017f, true);
            gs.Nails.Add(new CanNail(new V3(0, 0.205f, -0.228f), new V3(0, 0, 1)));
            list.Add(gs);
            return list;
        }

        // ---- shapes ----

        // A ring round the y axis between two radii and two heights (outer, inner, top and bottom faces).
        static void Band(CanPart p, float rIn, float rOut, float y0, float y1)
        {
            int b = p.Positions.Count;
            for (int i = 0; i < Segs; i++)
            {
                double a = i * 2 * Math.PI / Segs;
                float c = (float)Math.Cos(a), s = (float)Math.Sin(a);
                p.Positions.Add(new V3(c * rOut, y0, s * rOut));
                p.Positions.Add(new V3(c * rOut, y1, s * rOut));
                p.Positions.Add(new V3(c * rIn, y1, s * rIn));
                p.Positions.Add(new V3(c * rIn, y0, s * rIn));
            }
            for (int i = 0; i < Segs; i++)
            {
                int j = (i + 1) % Segs;
                for (int k = 0; k < 4; k++)
                {
                    int k2 = (k + 1) % 4;
                    Quad(p, b + i * 4 + k, b + i * 4 + k2, b + j * 4 + k2, b + j * 4 + k);
                }
            }
        }

        // A flat round plate on the y axis.
        static void Disc(CanPart p, float r, float y0, float y1)
        {
            int b = p.Positions.Count;
            p.Positions.Add(new V3(0, y0, 0));
            p.Positions.Add(new V3(0, y1, 0));
            for (int i = 0; i < Segs; i++)
            {
                double a = i * 2 * Math.PI / Segs;
                float c = (float)Math.Cos(a), s = (float)Math.Sin(a);
                p.Positions.Add(new V3(c * r, y0, s * r));
                p.Positions.Add(new V3(c * r, y1, s * r));
            }
            for (int i = 0; i < Segs; i++)
            {
                int j = (i + 1) % Segs;
                int lo = b + 2 + i * 2, hi = lo + 1, lo2 = b + 2 + j * 2, hi2 = lo2 + 1;
                Tri(p, b, lo2, lo); Tri(p, b + 1, hi, hi2); Quad(p, lo, lo2, hi2, hi);
            }
        }

        // An axis-aligned block.
        static void Block(CanPart p, V3 mn, V3 mx)
        {
            int b = p.Positions.Count;
            for (int i = 0; i < 8; i++)
                p.Positions.Add(new V3((i & 1) == 0 ? mn.X : mx.X, (i & 2) == 0 ? mn.Y : mx.Y, (i & 4) == 0 ? mn.Z : mx.Z));
            int[][] faces = { new[] { 0, 2, 3, 1 }, new[] { 4, 5, 7, 6 }, new[] { 0, 1, 5, 4 }, new[] { 2, 6, 7, 3 }, new[] { 0, 4, 6, 2 }, new[] { 1, 3, 7, 5 } };
            foreach (int[] f in faces) Quad(p, b + f[0], b + f[1], b + f[2], b + f[3]);
        }

        // A round tube along a path, capped at both ends.
        static void Tube(CanPart p, V3[] path, float r, bool caps)
        {
            const int n = 10;
            int b = p.Positions.Count;
            for (int i = 0; i < path.Length; i++)
            {
                V3 t = i == 0 ? Sub(path[1], path[0]) : i == path.Length - 1 ? Sub(path[i], path[i - 1]) : Sub(path[i + 1], path[i - 1]);
                t = Norm(t);
                V3 refv = Math.Abs(t.X) < 0.9f ? new V3(1, 0, 0) : new V3(0, 1, 0);
                V3 u = Norm(Cross(t, refv)), v = Cross(t, u);
                for (int k = 0; k < n; k++)
                {
                    double a = k * 2 * Math.PI / n;
                    p.Positions.Add(Add(path[i], Add(Mul(u, r * (float)Math.Cos(a)), Mul(v, r * (float)Math.Sin(a)))));
                }
            }
            for (int i = 0; i + 1 < path.Length; i++)
                for (int k = 0; k < n; k++)
                {
                    int k2 = (k + 1) % n;
                    Quad(p, b + i * n + k, b + (i + 1) * n + k, b + (i + 1) * n + k2, b + i * n + k2);
                }
            if (!caps) return;
            int c0 = p.Positions.Count;
            p.Positions.Add(path[0]);
            p.Positions.Add(path[path.Length - 1]);
            int last = b + (path.Length - 1) * n;
            for (int k = 0; k < n; k++)
            {
                int k2 = (k + 1) % n;
                Tri(p, c0, b + k2, b + k);
                Tri(p, c0 + 1, last + k, last + k2);
            }
        }

        static void Quad(CanPart p, int a, int b, int c, int d) { Tri(p, a, b, c); Tri(p, a, c, d); }
        static void Tri(CanPart p, int a, int b, int c) { p.Triangles.Add(a); p.Triangles.Add(b); p.Triangles.Add(c); }

        static V3 Add(V3 a, V3 b) { return new V3(a.X + b.X, a.Y + b.Y, a.Z + b.Z); }
        static V3 Sub(V3 a, V3 b) { return new V3(a.X - b.X, a.Y - b.Y, a.Z - b.Z); }
        static V3 Mul(V3 a, float s) { return new V3(a.X * s, a.Y * s, a.Z * s); }
        static V3 Cross(V3 a, V3 b) { return new V3(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X); }
        static V3 Norm(V3 a) { float l = (float)Math.Sqrt(a.X * a.X + a.Y * a.Y + a.Z * a.Z); return l < 1e-9f ? a : Mul(a, 1f / l); }
    }
}
