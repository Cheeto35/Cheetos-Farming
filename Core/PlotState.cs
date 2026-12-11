using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace CheetosFarming
{
    // One farm plot's saved data. Plots are keyed by grid cell (PlotGrid.CellKey), never by entity id.
    // Saved as one line of plots.txt:  v1|key|owner|water|turned|lastUpdate|lastActivity|spot;spot;...
    // where a spot is "cropId,stage,progress" or "-" for an empty one.
    public sealed class PlotState
    {
        public string Key;
        public string Owner = "";        // empty: anyone can tend it (kept for a later ownership option)
        public SpotState[] Spots;
        public double WaterSecondsLeft;
        public bool Turned;
        public double LastUpdate;        // farm clock
        public double LastActivity;      // farm clock: last till, plant, water, turn or harvest

        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static PlotState New(string key, int spots, double now)
        {
            var p = new PlotState { Key = key, Spots = new SpotState[spots], LastUpdate = now, LastActivity = now };
            for (int i = 0; i < spots; i++) p.Spots[i] = new SpotState();
            return p;
        }

        static string Clean(string s) { return (s ?? "").Replace("|", "").Replace(";", "").Replace(",", ""); }
        static string D(double d) { return d.ToString("R", Inv); }

        public string ToLine()
        {
            var sb = new StringBuilder("v1|");
            sb.Append(Clean(Key)).Append('|').Append(Clean(Owner)).Append('|').Append(D(WaterSecondsLeft)).Append('|')
              .Append(Turned ? "1" : "0").Append('|').Append(D(LastUpdate)).Append('|').Append(D(LastActivity)).Append('|');
            for (int i = 0; i < Spots.Length; i++)
            {
                if (i > 0) sb.Append(';');
                SpotState s = Spots[i];
                if (s == null || s.CropId == null) sb.Append('-');
                else sb.Append(Clean(s.CropId)).Append(',').Append(s.Stage.ToString(Inv)).Append(',').Append(D(s.StageProgress));
            }
            return sb.ToString();
        }

        public static PlotState FromLine(string line, out string error)
        {
            error = null;
            if (line == null) { error = "empty line"; return null; }
            string[] f = line.Trim().Split('|');
            if (f[0] != "v1") { error = "unknown version '" + f[0] + "'"; return null; }
            if (f.Length != 8) { error = "expected 8 fields, got " + f.Length; return null; }
            var p = new PlotState { Key = f[1], Owner = f[2] };
            if (p.Key.Length == 0) { error = "no key"; return null; }
            if (!Num(f[3], out p.WaterSecondsLeft)) { error = "bad water '" + f[3] + "'"; return null; }
            if (f[4] != "0" && f[4] != "1") { error = "bad turned '" + f[4] + "'"; return null; }
            p.Turned = f[4] == "1";
            if (!Num(f[5], out p.LastUpdate)) { error = "bad last update '" + f[5] + "'"; return null; }
            if (!Num(f[6], out p.LastActivity)) { error = "bad last activity '" + f[6] + "'"; return null; }
            string[] spots = f[7].Split(';');
            if (spots.Length < 1 || spots.Length > 9) { error = "bad spot count " + spots.Length; return null; }
            p.Spots = new SpotState[spots.Length];
            for (int i = 0; i < spots.Length; i++)
            {
                if (spots[i] == "-") { p.Spots[i] = new SpotState(); continue; }
                string[] s = spots[i].Split(',');
                int stage;
                double prog;
                if (s.Length != 3 || s[0].Length == 0 || !int.TryParse(s[1], NumberStyles.Integer, Inv, out stage) || stage < 0 || !Num(s[2], out prog))
                { error = "bad spot " + (i + 1) + " '" + spots[i] + "'"; return null; }
                p.Spots[i] = new SpotState { CropId = s[0], Stage = stage, StageProgress = prog };
            }
            return p;
        }

        static bool Num(string s, out double d)
        {
            return double.TryParse(s, NumberStyles.Float, Inv, out d) && !double.IsNaN(d) && !double.IsInfinity(d);
        }

        public bool IsEmpty
        {
            get
            {
                foreach (SpotState s in Spots) if (s != null && s.CropId != null) return false;
                return true;
            }
        }

        // An empty plot nobody has touched for abandon_hours turns back into ground. Planted plots never do.
        public static bool IsAbandoned(PlotState p, double now, Settings s)
        {
            return s.AbandonHours > 0 && p.IsEmpty && now - p.LastActivity >= s.AbandonHours * 3600;
        }
    }
}
