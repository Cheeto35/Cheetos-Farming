using System;
using System.Collections.Generic;
using System.Linq;
using Alta.Networking;
using UnityEngine;

namespace CheetosFarming
{
    // The kitchen hall, built the way the town's buildings are: 9 x 7 m inside, in the town's own tiles and put
    // together like the crafting building: a stone plinth, cream brick walls, a course of the brick-with-beam tile,
    // orange planks up to the eaves and in the gables, dark timber posts that don't stand quite straight, a steep red
    // tile roof laid in uneven strips with a ridge beam curling up at its ends, a brick chimney over the oven, a
    // little canopy over the door and brick steps. Nothing is quite square, like the town's buildings.
    public static partial class FarmPrefabs
    {
        const float HW = 4.5f, HD = 7f, HT = 0.25f, HTop = 3.2f, HRise = 3.0f;

        // A little off: +-amount.
        static float Off(System.Random r, float amount) { return ((float)r.NextDouble() * 2f - 1f) * amount; }

        // An opening in a wall: from a to b along the wall, y0 to y1 up.
        struct Hole { public float A, B, Y0, Y1; public Hole(float a, float b, float y0, float y1) { A = a; B = b; Y0 = y0; Y1 = y1; } }

        // The hall built the town's way, in the house frame. For the kitchen (kitchen = true) its chimney rises from the
        // oven's.
        public static void TownHall(GameObject g, System.Random r, bool kitchen)
        {
            HallShell(g, r, kitchen);
            HallRoof(g, r);

        }

        // The hall's windows (along each wall; the side windows match each other), shared with the window boxes'
        // flowers (KitchenHouseLayout.WindowBoxes).
        public static readonly float[][] FrontWindows = { new[] { -3.35f, -2.25f }, new[] { 2.25f, 3.35f } }, SideWindows = { new[] { 2.45f, 3.55f }, new[] { 5.55f, 6.65f } };
        public const float SillY = 1.4f, LintelY = 2.6f;

        static void HallShell(GameObject g, System.Random r, bool kitchen)
        {
            float ox = HW + HT, zf = 0f, zb = HD + HT / 2;
            // Plinth of grey stones, a little wider than the walls, and the plank floor.
            TileBlock(g, "Plinth", new Vector3(0f, -0.5f, HD / 2), new Vector3(2 * ox + 0.2f, 1.0f, HD + 2 * HT + 0.2f), "stones_gray", 1.6f);
            TileBlock(g, "Floor", new Vector3(0f, -0.04f, HD / 2), new Vector3(2 * HW, 0.1f, HD), "planks_orange", 2f);
            // Brick steps up to the doorway, each a little crooked.
            // (The top step stands just below the floor and in front of the plinth: level with them, their faces flickered.)
            for (int i = 0; i < 3; i++)
                TileBlock(g, "Step", new Vector3(Off(r, 0.03f), -0.2f * i - 0.1f - 0.42f, -0.43f - 0.34f * i), new Vector3(2.6f + 0.2f * i, 0.2f + 0.8f, 0.36f), Quaternion.Euler(0f, Off(r, 1.5f), 0f), "brick_cream", 1.6f);

            // Walls: openings where the hall has them (doorway, windows).
            var front = new List<Hole> { new Hole(-0.9f, 0.9f, 0f, 2.4f) };
            front.AddRange(FrontWindows.Select(w => new Hole(w[0], w[1], SillY, LintelY)));
            var back = new List<Hole> { new Hole(-3.05f, -2.15f, 2.2f, 2.9f), new Hole(1.75f, 2.65f, 2.2f, 2.9f) };
            var left = SideWindows.Select(w => new Hole(w[0], w[1], SillY, LintelY)).ToList();
            var right = SideWindows.Select(w => new Hole(w[0], w[1], SillY, LintelY)).ToList();
            HallWall(g, "Front", true, zf, -ox, ox, front);
            HallWall(g, "Back", true, zb, -ox, ox, back);
            HallWall(g, "Left", false, -HW - HT / 2, -HT / 2, HD + HT, left);
            HallWall(g, "Right", false, HW + HT / 2, -HT / 2, HD + HT, right);
            foreach (Hole w in front.Skip(1)) WindowFrame(g, r, true, zf, -1f, w);
            foreach (Hole w in back) WindowFrame(g, r, true, zb, 1f, w);
            foreach (Hole w in left) WindowFrame(g, r, false, -HW - HT / 2, -1f, w);
            foreach (Hole w in right) WindowFrame(g, r, false, HW + HT / 2, 1f, w);

            // Doorway: dark posts and a lintel that sticks out past them.
            foreach (float x in new[] { -0.98f, 0.98f })
                TileBlock(g, "Door Post", new Vector3(x, 1.2f, zf), new Vector3(0.18f, 2.45f, 0.34f), Quaternion.Euler(Off(r, 1f), 0f, Off(r, 1.2f)), "wood_dark", 1.2f);
            TileBlock(g, "Door Lintel", new Vector3(Off(r, 0.04f), 2.5f, zf - 0.03f), new Vector3(2.5f, 0.2f, 0.36f), Quaternion.Euler(0f, 0f, Off(r, 1.5f)), "wood_dark", 1.2f);

            // Timber posts: corners, the long sides between their windows, either side of the door; standing a little proud
            // of the walls, leaning a touch, down into the ground.
            var posts = new List<Vector3> { new Vector3(-ox, 0f, zf), new Vector3(ox, 0f, zf), new Vector3(-ox, 0f, zb), new Vector3(ox, 0f, zb),
                new Vector3(-ox, 0f, 4.55f), new Vector3(ox, 0f, 4.55f), new Vector3(-1.6f, 0f, zf - 0.05f), new Vector3(1.6f, 0f, zf - 0.05f) };
            foreach (Vector3 p in posts)
            {
                float top = HTop + 0.35f + Off(r, 0.1f), bottom = -1.0f;
                TileBlock(g, "Post", p + new Vector3(0f, (top + bottom) / 2, 0f), new Vector3(0.28f, top - bottom, 0.28f), Quaternion.Euler(Off(r, 0.7f), Off(r, 4f), Off(r, 0.7f)), "wood_dark", 1.2f);
            }
            // A plate beam along the top of each wall, under the roof, not quite level.
            foreach (float z in new[] { zf, zb })
                TileBlock(g, "Wall Plate", new Vector3(Off(r, 0.05f), HTop + 0.1f, z), new Vector3(2 * ox + 0.5f, 0.22f, 0.34f), Quaternion.Euler(0f, 0f, Off(r, 0.8f)), "wood_dark", 1.2f);
            foreach (float x in new[] { -ox, ox })
                TileBlock(g, "Wall Plate", new Vector3(x, HTop + 0.1f, HD / 2 + Off(r, 0.05f)), new Vector3(0.34f, 0.22f, HD + 2 * HT + 0.4f), Quaternion.Euler(Off(r, 0.8f), 0f, 0f), "wood_dark", 1.2f);

            // Gables of upright planks, front and back, stepped under the roof, with a barge board on each edge.
            const int steps = 12;
            float ang = Mathf.Atan2(HRise, ox) * Mathf.Rad2Deg;
            foreach (float z in new[] { zf, zb })
            {
                for (int i = 0; i < steps; i++)
                {
                    float y0 = HTop + HRise * i / steps, w = 2 * ox * (1f - (i + 0.5f) / steps);
                    TileBlock(g, "Gable", new Vector3(0f, y0 + HRise / steps / 2 + 0.2f, z), new Vector3(w, HRise / steps, HT), "planks_orange", 2f);
                }
            }

            // Window boxes under the front and side windows.
            // Window boxes under the front and side windows, clear of the walls (their soil: KitchenHouseLayout.WindowBoxes).
            foreach (Hole w in front.Skip(1)) TileBlock(g, "Window Box", new Vector3((w.A + w.B) / 2, w.Y0 - 0.17f, zf - HT / 2 - 0.16f), new Vector3(w.B - w.A + 0.1f, 0.2f, 0.26f), "wood_dark", 1.2f);
            foreach (Hole w in left) TileBlock(g, "Window Box", new Vector3(-ox - 0.16f, w.Y0 - 0.17f, (w.A + w.B) / 2), new Vector3(0.26f, 0.2f, w.B - w.A + 0.1f), "wood_dark", 1.2f);
            foreach (Hole w in right) TileBlock(g, "Window Box", new Vector3(ox + 0.16f, w.Y0 - 0.17f, (w.A + w.B) / 2), new Vector3(0.26f, 0.2f, w.B - w.A + 0.1f), "wood_dark", 1.2f);

            // A canopy over the door on two leaning posts.
            foreach (float x in new[] { -1.35f, 1.35f })
                TileBlock(g, "Canopy Post", new Vector3(x, 0.81f, -1.45f), new Vector3(0.2f, 3.62f, 0.2f), Quaternion.Euler(Off(r, 0.6f), 0f, Off(r, 0.6f)), "wood_dark", 1.2f);
            TileBlock(g, "Canopy Beam", new Vector3(0f, 2.62f, -1.45f), new Vector3(3.2f, 0.2f, 0.24f), Quaternion.Euler(0f, 0f, Off(r, 1.5f)), "wood_dark", 1.2f);
            TileBlock(g, "Canopy", new Vector3(Off(r, 0.05f), 2.85f, -0.85f), new Vector3(3.5f, 0.16f, 1.9f), Quaternion.Euler(-14f, Off(r, 1.5f), Off(r, 1.2f)), "roof_tiles_red", 1.2f);

            // A brick chimney where the hall's oven stands, up through the roof: on the kitchen, carrying on from the oven's
            // own stack; on the test copy, from the floor.
            float cx = kitchen ? 4.21f : 4.05f, roofAt = HTop + HRise * (ox - cx) / ox + 0.3f, from = kitchen ? 3.55f : 0f, w2 = kitchen ? 0.46f : 0.7f;
            TileBlock(g, "Chimney", new Vector3(cx, (from + roofAt + 1.0f) / 2, 4.5f), new Vector3(w2, roofAt + 1.0f - from, w2 + 0.04f), Quaternion.Euler(0f, Off(r, 2f), 0f), "brick_gray", 1.4f);
            TileBlock(g, "Chimney Cap", new Vector3(cx, roofAt + 1.07f, 4.5f), new Vector3(w2 + 0.16f, 0.14f, w2 + 0.2f), Quaternion.Euler(0f, Off(r, 5f), 0f), "stones_gray", 1.2f);
        }

        // One wall run (along x at z = at, or along z at x = at) from a to b, with openings: cream brick from the floor
        // over the windows to the eaves, where the roof starts (the same brick all the way, its rows carrying on). Each
        // course is cut round the openings.
        static void HallWall(GameObject g, string name, bool alongX, float at, float a, float b, List<Hole> holes)
        {
            foreach (WallCourse c in WallCourse.Hall(HTop, HTop))
            {
                var pieces = new List<Rect> { Rect.MinMaxRect(a, c.Y0, b, c.Y1) };
                foreach (Hole h in holes)
                {
                    var next = new List<Rect>();
                    foreach (Rect p in pieces) next.AddRange(Cut(p, Rect.MinMaxRect(h.A, h.Y0, h.B, h.Y1)));
                    pieces = next;
                }
                foreach (Rect p in pieces)
                {
                    if (p.width < 0.01f || p.height < 0.01f) continue;
                    Vector3 mid = alongX ? new Vector3(p.center.x, p.center.y, at) : new Vector3(at, p.center.y, p.center.x);
                    Vector3 size = alongX ? new Vector3(p.width, p.height, HT) : new Vector3(HT, p.height, p.width);
                    // Each piece starts its texture where the course's would be at its bottom (pieces over a window
                    // carry on the rows beside it).
                    TileBlock(g, name + " " + c.Tile, mid, size, Quaternion.identity, c.Tile, c.Meters, c.VStart + (p.yMin - c.Y0) / c.Meters);
                }
            }
        }

        // A rectangle with a hole cut out: up to four pieces (left, right, below, above).
        static IEnumerable<Rect> Cut(Rect p, Rect h)
        {
            if (h.xMin >= p.xMax || h.xMax <= p.xMin || h.yMin >= p.yMax || h.yMax <= p.yMin) { yield return p; yield break; }
            if (h.xMin > p.xMin) yield return Rect.MinMaxRect(p.xMin, p.yMin, h.xMin, p.yMax);
            if (h.xMax < p.xMax) yield return Rect.MinMaxRect(h.xMax, p.yMin, p.xMax, p.yMax);
            float x0 = Mathf.Max(p.xMin, h.xMin), x1 = Mathf.Min(p.xMax, h.xMax);
            if (h.yMin > p.yMin) yield return Rect.MinMaxRect(x0, p.yMin, x1, h.yMin);
            if (h.yMax < p.yMax) yield return Rect.MinMaxRect(x0, h.yMax, x1, p.yMax);
        }

        // Dark timber round a window, its sill sticking out on the outside (out = the side the outside is on).
        static void WindowFrame(GameObject g, System.Random r, bool alongX, float at, float outSide, Hole w)
        {
            float mid = (w.A + w.B) / 2, wd = w.B - w.A, ht = w.Y1 - w.Y0;
            Func<float, float, float, Vector3> P = (along, y, outBy) => alongX ? new Vector3(along, y, at + outSide * outBy) : new Vector3(at + outSide * outBy, y, along);
            Func<float, float, float, Vector3> S = (along, y, depth) => alongX ? new Vector3(along, y, depth) : new Vector3(depth, y, along);
            // Every piece stands proud of both faces of the wall (flush with one, it flickered), square to the wall.
            // No face of the frame lies in the same plane as a face of the wall's edge round the opening (they flickered):
            // the sill stands a little above the opening's bottom, the head reaches a little below its top, the jambs
            // a little into it.
            TileBlock(g, "Window Sill", P(mid, w.Y0 - 0.03f, 0.05f), S(wd + 0.36f, 0.1f, HT + 0.2f), "wood_dark", 1.2f);
            TileBlock(g, "Window Head", P(mid, w.Y1 + 0.04f, 0.02f), S(wd + 0.3f, 0.12f, HT + 0.1f), "wood_dark", 1.2f);
            foreach (float x in new[] { w.A - 0.03f, w.B + 0.03f })
                TileBlock(g, "Window Jamb", P(x, (w.Y0 + w.Y1) / 2, 0.01f), S(0.1f, ht + 0.06f, HT + 0.08f), "wood_dark", 1.2f);
            // A cross of glazing bars.
            TileBlock(g, "Window Bar", P(mid, (w.Y0 + w.Y1) / 2, 0f), S(0.05f, ht - 0.02f, 0.05f), "wood_dark", 1.2f);
            TileBlock(g, "Window Bar", P(mid, (w.Y0 + w.Y1) / 2, 0f), S(wd - 0.02f, 0.05f, 0.05f), "wood_dark", 1.2f);
        }

        // The roof: each slope in uneven overlapping strips of red tiles (not quite the same thickness, height or
        // angle), a row of chunky tiles along the eaves, fascia boards, and a big ridge beam whose ends curl up.
        static void HallRoof(GameObject g, System.Random r)
        {
            float ox = HW + HT, over = 0.55f, run = ox + over;
            float ang = Mathf.Atan2(HRise, ox) * Mathf.Rad2Deg, rad = ang * Mathf.Deg2Rad;
            float slope = run / Mathf.Cos(rad), drop = Mathf.Tan(rad) * run;
            float len = HD + 2 * HT + 2 * over, z0 = HD / 2 - len / 2;
            const int strips = 5;
            foreach (int sgn in new[] { -1, 1 })
            {
                for (int i = 0; i < strips; i++)
                {
                    float sl = len / strips + 0.12f, zc = z0 + len * (i + 0.5f) / strips + Off(r, 0.04f);
                    float th = 0.18f + Off(r, 0.04f);
                    TileBlock(g, "Roof", new Vector3(sgn * run / 2 + Off(r, 0.03f), HTop + HRise - drop / 2 + 0.3f + Off(r, 0.03f), zc), new Vector3(slope + 0.1f + Off(r, 0.08f), th, sl),
                        Quaternion.Euler(Off(r, 1.2f), Off(r, 0.8f), -sgn * (ang + Off(r, 1.2f))), "roof_tiles_red", 1.1f);
                }
                // The eaves: a thicker row of tiles and a fascia board.
                float ex = sgn * (run - 0.25f), ey = HTop + HRise - Mathf.Tan(rad) * (run - 0.25f) + 0.3f;
                TileBlock(g, "Eave Tiles", new Vector3(ex, ey + 0.06f, HD / 2 + Off(r, 0.05f)), new Vector3(0.6f, 0.26f, len + 0.1f), Quaternion.Euler(Off(r, 0.8f), 0f, -sgn * (ang - 4f + Off(r, 2f))), "roof_tiles_red", 0.9f);
                TileBlock(g, "Fascia", new Vector3(sgn * (run + 0.02f), ey - 0.2f, HD / 2), new Vector3(0.1f, 0.3f, len + 0.2f), Quaternion.Euler(Off(r, 0.8f), 0f, Off(r, 2f)), "wood_dark", 1.2f);
                // Barge boards along the gable edges, front and back.
                foreach (float z in new[] { z0 - 0.05f, z0 + len + 0.05f })
                    TileBlock(g, "Barge Board", new Vector3(sgn * run / 2, HTop + HRise - drop / 2 + 0.22f, z), new Vector3(slope + 0.2f, 0.3f, 0.12f), Quaternion.Euler(0f, 0f, -sgn * (ang + Off(r, 1f))), "wood_dark", 1.2f);
            }
            // Ridge beam, longer than the roof, its ends curling up like the crafting building's.
            float ry = HTop + HRise + 0.42f;
            // Inside: three trusses, each a tie beam across the walls (the middle one carries the hanging lantern), a
            // king post up to the ridge and a rafter under each slope.
            float tieY = HTop - 0.15f;
            foreach (float z in new[] { 1.75f, 3.5f, 5.25f })
            {
                TileBlock(g, "Tie Beam", new Vector3(0f, tieY, z + Off(r, 0.03f)), new Vector3(2 * ox, 0.2f, 0.22f), Quaternion.Euler(0f, Off(r, 0.6f), Off(r, 0.5f)), "wood_dark", 1.2f);
                TileBlock(g, "King Post", new Vector3(0f, (tieY + ry) / 2, z), new Vector3(0.18f, ry - tieY - 0.1f, 0.18f), "wood_dark", 1.2f);
                foreach (int sgn in new[] { -1, 1 })
                {
                    float half = ox / 2;
                    float y = HTop + HRise - Mathf.Tan(rad) * half + 0.3f - 0.11f / Mathf.Cos(rad) - 0.09f / Mathf.Cos(rad);
                    TileBlock(g, "Rafter", new Vector3(sgn * half, y, z), new Vector3(ox / Mathf.Cos(rad), 0.16f, 0.15f), Quaternion.Euler(0f, 0f, -sgn * ang), "wood_dark", 1.2f);
                }
            }
            TileBlock(g, "Ridge", new Vector3(0f, ry, HD / 2), new Vector3(0.36f, 0.34f, len + 0.6f), Quaternion.Euler(Off(r, 0.6f), Off(r, 0.8f), Off(r, 1.5f)), "wood_light", 1.2f);
            // Each end: a piece rising from the ridge's end, then a steeper tip on it (a turn of -end * a degrees about x
            // lifts the outer end).
            foreach (int end in new[] { -1, 1 })
            {
                float zEnd = HD / 2 + end * (len / 2 + 0.3f);
                TileBlock(g, "Ridge Curl", new Vector3(0f, ry + 0.13f, zEnd + end * 0.3f), new Vector3(0.32f, 0.3f, 0.7f), Quaternion.Euler(-end * 24f, Off(r, 3f), Off(r, 2f)), "wood_light", 1.2f);
                TileBlock(g, "Ridge Curl Tip", new Vector3(0f, ry + 0.36f, zEnd + end * 0.66f), new Vector3(0.28f, 0.28f, 0.45f), Quaternion.Euler(-end * 52f, Off(r, 4f), Off(r, 3f)), "wood_light", 1.2f);
            }
        }

        static void TileBlock(GameObject parent, string name, Vector3 pos, Vector3 size, string tile, float tileMeters)
        {
            TileBlock(parent, name, pos, size, Quaternion.identity, tile, tileMeters);
        }

        // One block: solid everywhere (floors are ground, the rest wall); in players' games, the town tile on it.
        static void TileBlock(GameObject parent, string name, Vector3 pos, Vector3 size, Quaternion rot, string tile, float tileMeters, float vStart = 0f)
        {
            var g = new GameObject(name);
            int layer = pos.y + size.y / 2 <= 0.05f && Quaternion.Angle(rot, Quaternion.identity) < 1f ? GroundLayer : WallLayer;
            if (layer >= 0) g.layer = layer;
            g.transform.SetParent(parent.transform, false);
            g.transform.localPosition = pos;
            g.transform.localRotation = rot;
            g.AddComponent<BoxCollider>().size = size;
            if (Main.IsServer) return;
            g.AddComponent<MeshFilter>().sharedMesh = TownAtlas.Box(size, tile, tileMeters, vStart);
            g.AddComponent<MeshRenderer>().sharedMaterial = TownAtlas.Get();
            TownAtlas.SwapWhenFound(g);
        }
    }
}
