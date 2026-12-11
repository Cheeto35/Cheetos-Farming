using System.Collections.Generic;

namespace CheetosFarming
{
    public sealed class TileBoxMesh
    {
        public readonly List<V3> Positions = new List<V3>(), Normals = new List<V3>();
        public readonly List<V2> Uvs = new List<V2>();
        public readonly List<int> Triangles = new List<int>();
    }

    // A box for buildings put together from blocks (the tile test house): 4 corners per face, each face's texture
    // repeated once every tileMeters (the game's atlas shader repeats a tile when uvs go past 1).
    public static class TileBox
    {
        public static TileBoxMesh Build(V3 size, float tileMeters)
        {
            return Build(size, tileMeters, 0f, false);
        }

        // vStart: the texture starts this far up the tile (in tiles) at the box's bottom. grain: timber, whose grain
        // (the tile's up) runs along the box's longest side on every face that side lies in.
        public static TileBoxMesh Build(V3 size, float tileMeters, float vStart, bool grain)
        {
            var m = new TileBoxMesh();
            float hx = size.X / 2, hy = size.Y / 2, hz = size.Z / 2;
            int longest = size.X >= size.Y && size.X >= size.Z ? 0 : size.Y >= size.Z ? 1 : 2;
            V3 along = longest == 0 ? new V3(1, 0, 0) : longest == 1 ? new V3(0, 1, 0) : new V3(0, 0, 1);
            // Each face: its normal, and the two directions its texture runs (right, up as seen from outside).
            Face(m, new V3(0, 0, -1), new V3(1, 0, 0), new V3(0, 1, 0), hx, hy, hz, tileMeters, vStart, grain, along);
            Face(m, new V3(0, 0, 1), new V3(-1, 0, 0), new V3(0, 1, 0), hx, hy, hz, tileMeters, vStart, grain, along);
            Face(m, new V3(1, 0, 0), new V3(0, 0, 1), new V3(0, 1, 0), hx, hy, hz, tileMeters, vStart, grain, along);
            Face(m, new V3(-1, 0, 0), new V3(0, 0, -1), new V3(0, 1, 0), hx, hy, hz, tileMeters, vStart, grain, along);
            Face(m, new V3(0, 1, 0), new V3(1, 0, 0), new V3(0, 0, 1), hx, hy, hz, tileMeters, vStart, grain, along);
            Face(m, new V3(0, -1, 0), new V3(1, 0, 0), new V3(0, 0, -1), hx, hy, hz, tileMeters, vStart, grain, along);
            return m;
        }

        static float Dot(V3 a, float hx, float hy, float hz) { return System.Math.Abs(a.X) * hx + System.Math.Abs(a.Y) * hy + System.Math.Abs(a.Z) * hz; }

        static void Face(TileBoxMesh m, V3 n, V3 r, V3 u, float hx, float hy, float hz, float tile, float vStart, bool grain, V3 along)
        {
            float d = Dot(n, hx, hy, hz), w = Dot(r, hx, hy, hz), h = Dot(u, hx, hy, hz);
            // Timber whose length runs across this face's texture: turn the texture so its up runs along the length.
            bool turn = grain && System.Math.Abs(r.X * along.X + r.Y * along.Y + r.Z * along.Z) > 0.5f;
            int first = m.Positions.Count;
            for (int i = 0; i < 4; i++)
            {
                float sr = (i == 1 || i == 2) ? 1 : -1, su = i >= 2 ? 1 : -1;
                m.Positions.Add(new V3(n.X * d + r.X * w * sr + u.X * h * su, n.Y * d + r.Y * w * sr + u.Y * h * su, n.Z * d + r.Z * w * sr + u.Z * h * su));
                m.Normals.Add(n);
                float a = (sr + 1) * w / tile, b = (su + 1) * h / tile;
                m.Uvs.Add(turn ? new V2(b, a + vStart) : new V2(a, b + vStart));
            }
            // Corners 0..3 go round the face bottom-left, bottom-right, top-right, top-left as seen from outside;
            // Unity shows the side seen clockwise.
            m.Triangles.AddRange(new[] { first, first + 3, first + 2, first, first + 2, first + 1 });
        }
    }

    public struct FlowerSpot
    {
        public V3 Pos;
        public float Yaw;
        public int Kind;   // 0 or 1: which of the game's two flowers
    }

    // Flowers planted along a window box.
    public static class FlowerRow
    {
        public static List<FlowerSpot> Along(V3 centre, bool alongX, float length, int n, int seed)
        {
            var row = new List<FlowerSpot>();
            var rnd = new System.Random(seed);
            float usable = length - 0.1f - 0.08f;
            for (int i = 0; i < n; i++)
            {
                float t = n == 1 ? 0f : -usable / 2 + usable * i / (n - 1);
                // Each a little off the line and turned its own way; the turns spread round the circle.
                float yaw = (i * 360f / n + (float)rnd.NextDouble() * (300f / n)) % 360f;
                V3 p = alongX ? new V3(centre.X + t, centre.Y, centre.Z) : new V3(centre.X, centre.Y, centre.Z + t);
                row.Add(new FlowerSpot { Pos = p, Yaw = yaw, Kind = i % 2 });
            }
            return row;
        }
    }

    // One course of a wall (the kitchen hall's): a tile from Y0 to Y1, repeated every Meters, starting VStart up the
    // tile at Y0.
    public sealed class WallCourse
    {
        public float Y0, Y1, Meters, VStart;
        public string Tile;

        // The cream brick tile (2 m): from the bottom, a skirting of big slabs, then 5 rows of bricks from BricksFrom
        // up to BricksTo, a band of square blocks along its top.
        public const float BricksFrom = 0.5f, BricksTo = 0.889f, BrickRow = (BricksTo - BricksFrom) / 5f;

        // Cream brick from the floor to brickTop (the tile once, then more of its brick rows, carrying on from the
        // rows below, and its band of square blocks at the top), orange planks from there to the eaves (none if the
        // brick goes up to them).
        public static List<WallCourse> Hall(float brickTop, float eaves)
        {
            const float m = 2f;
            float firstTop = BricksTo * m;                      // the tile's rows end here; its top band comes last
            float band = (1f - BricksTo) * m;
            float rows = brickTop - band - firstTop;            // the height of rows to add, a whole number of them
            int n = System.Math.Max(0, (int)System.Math.Round(rows / (BrickRow * m)));
            float extra = n * BrickRow * m;
            var list = new List<WallCourse>();
            list.Add(new WallCourse { Y0 = 0f, Y1 = firstTop, Tile = "brick_cream", Meters = m, VStart = 0f });
            float y = firstTop;
            if (n > 0) { list.Add(new WallCourse { Y0 = y, Y1 = y + extra, Tile = "brick_cream", Meters = m, VStart = BricksTo - n * BrickRow }); y += extra; }
            list.Add(new WallCourse { Y0 = y, Y1 = brickTop, Tile = "brick_cream", Meters = m, VStart = BricksTo });
            if (eaves > brickTop + 0.01f) list.Add(new WallCourse { Y0 = brickTop, Y1 = eaves, Tile = "planks_orange", Meters = m, VStart = 0f });
            return list;
        }
    }
}
