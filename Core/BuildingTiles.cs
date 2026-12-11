using System.Collections.Generic;

namespace CheetosFarming
{
    // The town buildings' texture sheet (the game's Buildings atlas) is a grid of tiles: walls, bricks, planks,
    // roof tiles, timber. A model made for it names a tile per face ("tile_<id>" materials, UVs 0-1 over the tile);
    // the game's atlas shader draws that tile from the sheet. Cells are in eighths of the sheet, from its top left.
    public static class BuildingTiles
    {
        public sealed class Tile
        {
            public string Id;
            public int Col, Row, W, H;   // eighths of the sheet; row 0 is the top
            public Tile(string id, int col, int row, int w, int h) { Id = id; Col = col; Row = row; W = w; H = h; }
        }

        // The sheet keeps a thin gap around each tile (5 px of 2048) so neighbours don't bleed in.
        public const float Gap = 0.00244f;

        public static readonly Tile[] All =
        {
            new Tile("plaster_gray", 0, 0, 1, 1),
            new Tile("wood_light", 2, 0, 1, 1),
            new Tile("thatch_gray", 3, 0, 1, 1),
            new Tile("crate_parts", 0, 1, 1, 1),
            new Tile("metal_panels_blue", 1, 1, 1, 1),
            new Tile("rocks_gray", 2, 1, 1, 1),
            new Tile("rocks_gray_2", 3, 1, 1, 1),
            new Tile("stones_gray", 4, 1, 1, 1),
            new Tile("stones_gray_2", 5, 1, 1, 1),
            new Tile("cobbles_blue", 6, 1, 1, 1),
            new Tile("rock_face", 7, 1, 1, 1),
            new Tile("wood_dark", 4, 2, 1, 1),
            new Tile("wood_light_2", 5, 2, 1, 1),
            new Tile("roof_tiles_red", 6, 2, 1, 1),
            new Tile("log_end", 7, 2, 1, 1),
            new Tile("wood_carved_trim", 4, 3, 1, 1),
            new Tile("stone_panels_dark", 5, 3, 2, 1),
            new Tile("log_end_2", 7, 3, 1, 1),
            new Tile("planks_dark", 0, 4, 2, 2),
            new Tile("brick_blue", 2, 4, 2, 2),
            new Tile("brick_gray", 4, 4, 2, 2),
            new Tile("roof_slate_blue", 6, 4, 2, 2),
            new Tile("beam_over_cream_brick", 0, 6, 2, 2),
            new Tile("planks_orange", 2, 6, 2, 2),
            new Tile("beams_log_ends", 4, 6, 2, 2),
            new Tile("brick_cream", 6, 6, 2, 2),
        };

        static Dictionary<string, Tile> _byId;

        public static Tile Get(string id)
        {
            if (_byId == null) { _byId = new Dictionary<string, Tile>(); foreach (Tile t in All) _byId[t.Id] = t; }
            Tile x;
            return id != null && _byId.TryGetValue(id, out x) ? x : null;
        }

        // The tile a material names ("tile_brick_cream" -> brick_cream), or null.
        public static Tile ForMaterial(string material)
        {
            return material != null && material.StartsWith("tile_") ? Get(material.Substring(5)) : null;
        }

        // The tile's rectangle in the sheet's UV space (x, y from the bottom left, width, height), inside its gap:
        // what the atlas shader reads from uv 3.
        public static float[] Rect(Tile t)
        {
            return new[] { t.Col / 8f + Gap, 1f - (t.Row + t.H) / 8f + Gap, t.W / 8f - 2 * Gap, t.H / 8f - 2 * Gap };
        }
    }
}
