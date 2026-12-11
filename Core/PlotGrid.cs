using System;
using System.Collections.Generic;
using System.Globalization;

namespace CheetosFarming
{
    // Plots sit on a grid of plot_size squares, so fields line up and two plots can't overlap.
    public static class PlotGrid
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static string CellKey(string level, double x, double y, double z, double size)
        {
            long cx = (long)Math.Floor(x / size), cz = (long)Math.Floor(z / size), cy = (long)Math.Round(y / size);
            return level + ":" + cx.ToString(Inv) + ":" + cy.ToString(Inv) + ":" + cz.ToString(Inv);
        }

        public static void CellCenter(double x, double z, double size, out double cx, out double cz)
        {
            cx = (Math.Floor(x / size) + 0.5) * size;
            cz = (Math.Floor(z / size) + 0.5) * size;
        }

        // Back from a key to the cell's center (y is the rounded height; the game finds the real ground).
        public static bool TryParseKey(string key, double size, out double x, out double y, out double z)
        {
            x = y = z = 0;
            string[] f = key.Split(':');
            long cx, cy, cz;
            if (f.Length != 4 || !long.TryParse(f[1], NumberStyles.Integer, Inv, out cx) || !long.TryParse(f[2], NumberStyles.Integer, Inv, out cy)
                || !long.TryParse(f[3], NumberStyles.Integer, Inv, out cz)) return false;
            x = (cx + 0.5) * size; y = cy * size; z = (cz + 0.5) * size;
            return true;
        }

        // heights: the ground at the 4 corners and the center. The drop from the highest to the lowest point across
        // the plot's diagonal must be no steeper than maxSlopeDegrees.
        public static bool FlatEnough(double[] heights, double size, double maxSlopeDegrees)
        {
            if (heights == null || heights.Length == 0) return false;
            double lo = double.MaxValue, hi = double.MinValue;
            foreach (double h in heights) { lo = Math.Min(lo, h); hi = Math.Max(hi, h); }
            double slope = Math.Atan2(hi - lo, size * Math.Sqrt(2)) * 180 / Math.PI;
            return slope <= maxSlopeDegrees;
        }

        public static bool IsFree(ICollection<string> taken, string key) { return !taken.Contains(key); }

        // Spot positions inside a plot, as offsets from its center (meters): a square grid of n spots.
        public static void SpotOffset(int index, int count, double size, out double dx, out double dz)
        {
            int side = (int)Math.Ceiling(Math.Sqrt(count));
            int row = index / side, col = index % side;
            double step = size / side;
            dx = (col + 0.5) * step - size / 2;
            dz = (row + 0.5) * step - size / 2;
        }
    }
}
