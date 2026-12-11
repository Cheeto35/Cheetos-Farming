using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace CheetosFarming
{
    // The crop table: every crop plots can grow. Parsed from crops.txt ([id] blocks of key = value lines).
    public sealed class CropCatalog
    {
        readonly List<CropDef> _all = new List<CropDef>();
        readonly Dictionary<string, CropDef> _byId = new Dictionary<string, CropDef>();
        readonly Dictionary<string, CropDef> _bySource = new Dictionary<string, CropDef>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<uint, CropDef> _bySeed = new Dictionary<uint, CropDef>();

        public IEnumerable<CropDef> All { get { return _all; } }
        public CropDef Get(string id) { CropDef d; return id != null && _byId.TryGetValue(id, out d) ? d : null; }
        public CropDef BySource(string prefabName) { CropDef d; return prefabName != null && _bySource.TryGetValue(prefabName.Trim(), out d) ? d : null; }
        // The crop whose ripe plant is this game thing (ripe =; the mines' Large Cave Mushroom is the big cave mushroom's).
        public CropDef ByRipe(string prefabName) { return prefabName == null ? null : _all.FirstOrDefault(d => d.RipePrefab != null && string.Equals(d.RipePrefab, prefabName.Trim(), StringComparison.OrdinalIgnoreCase)); }
        // The crop whose seeds this grinds into (grind =), or null.
        public CropDef ByGrind(string item) { return item == null ? null : _all.FirstOrDefault(d => d.GrindFrom.Any(g => string.Equals(g, item.Trim(), StringComparison.OrdinalIgnoreCase))); }
        public CropDef BySeedHash(uint hash) { CropDef d; return _bySeed.TryGetValue(hash, out d) ? d : null; }

        public static CropCatalog Parse(string text, List<string> warnings)
        {
            var c = new CropCatalog();
            if (text == null) return c;
            string id = null;
            var fields = new Dictionary<string, string>();
            string[] lines = text.Replace("\r", "").Split('\n');
            for (int n = 0; n <= lines.Length; n++)
            {
                string line = n < lines.Length ? lines[n] : "[]";
                int hash = line.IndexOf('#');
                if (hash >= 0) line = line.Substring(0, hash);
                line = line.Trim();
                if (line.Length == 0) continue;
                if (line.StartsWith("[") && line.EndsWith("]"))
                {
                    if (id != null) c.Add(id, fields, warnings);
                    id = line.Substring(1, line.Length - 2).Trim().ToLowerInvariant();
                    fields = new Dictionary<string, string>();
                    continue;
                }
                int eq = line.IndexOf('=');
                if (eq <= 0 || id == null) { warnings.Add("crops line " + (n + 1) + ": expected [crop] or key = value"); continue; }
                fields[line.Substring(0, eq).Trim().ToLowerInvariant()] = line.Substring(eq + 1).Trim();
            }
            return c;
        }

        void Add(string id, Dictionary<string, string> f, List<string> warnings)
        {
            string err = null;
            var d = new CropDef { Id = id };
            try
            {
                d.Name = Req(f, "name");
                d.SeedHash = UInt(Req(f, "seed_hash"), "seed_hash");
                d.SeedItemHash = UInt(Req(f, "seed_item"), "seed_item");
                d.ProducePrefab = Req(f, "produce");
                string[] y = Req(f, "yield").Split('-');
                if (y.Length != 2) throw new FormatException("yield must look like 1-2");
                d.BaseYieldMin = (int)UInt(y[0], "yield"); d.BaseYieldMax = (int)UInt(y[1], "yield");
                if (d.BaseYieldMin < 1 || d.BaseYieldMax < d.BaseYieldMin) throw new FormatException("yield must be at least 1 and min <= max");
                d.StageSeconds = List(Req(f, "stages")).Select(s => Dbl(s, "stages")).ToArray();
                if (d.StageSeconds.Length < 2 || d.StageSeconds[d.StageSeconds.Length - 1] != 0 || d.StageSeconds.Take(d.StageSeconds.Length - 1).Any(x => x <= 0))
                    throw new FormatException("stages must be 2 or more positive times ending in 0");
                string rg = Req(f, "regrows").ToLowerInvariant();
                if (rg != "yes" && rg != "no") throw new FormatException("regrows must be yes or no");
                d.Regrows = rg == "yes";
                string hv;
                d.Harvest = d.Regrows ? HarvestKind.Hand : HarvestKind.Plant;
                if (f.TryGetValue("harvest", out hv))
                {
                    hv = hv.ToLowerInvariant();
                    if (hv == "hand") d.Harvest = HarvestKind.Hand;
                    else if (hv == "plant") d.Harvest = HarvestKind.Plant;
                    else if (hv == "ground") d.Harvest = HarvestKind.Ground;
                    else if (hv == "bush") d.Harvest = HarvestKind.Bush;
                    else throw new FormatException("harvest must be hand, plant, ground or bush");
                }
                string rp;
                if (f.TryGetValue("ripe", out rp) && rp.Trim().Length > 0) d.RipePrefab = rp.Trim();
                if (d.Harvest == HarvestKind.Bush)
                {
                    // No bush: it stays as its own plant (a pumpkin vine, a mushroom clump).
                    string bp;
                    if (f.TryGetValue("bush", out bp) && bp.Trim().Length > 0) d.BushPrefab = bp.Trim();
                    string bs;
                    if (f.TryGetValue("bush_scale", out bs))
                    {
                        // "0.45" or "0.5 x 0.3" (wider than it's tall).
                        string[] wh = bs.ToLowerInvariant().Split('x');
                        if (wh.Length > 2) throw new FormatException("bush_scale must look like 0.4 or 0.5 x 0.3");
                        d.BushScale = (float)Dbl(wh[0].Trim(), "bush_scale");
                        if (wh.Length == 2) d.BushScaleUp = (float)Dbl(wh[1].Trim(), "bush_scale");
                    }
                    if (d.BushScale <= 0 || d.BushScale > 1 || (d.BushScaleUp != -1f && (d.BushScaleUp <= 0 || d.BushScaleUp > 1))) throw new FormatException("bush_scale must be above 0 and at most 1");
                }
                string gr;
                if (f.TryGetValue("grind", out gr) && gr.Trim().Length > 0) d.GrindFrom = gr.Split(',').Select(x => x.Trim()).Where(x => x.Length > 0).ToArray();
                string cs;
                if (f.TryGetValue("cut_seeds", out cs) && cs.Trim().Length > 0)
                {
                    d.CutSeeds = (int)Dbl(cs.Trim(), "cut_seeds");
                    if (d.CutSeeds < 0 || d.CutSeeds > 10) throw new FormatException("cut_seeds must be 0-10");
                }
                string sa;
                if (f.TryGetValue("stew_as", out sa) && sa.Trim().Length > 0) d.StewAs = sa.Trim();
                string pa;
                if (f.TryGetValue("produce_at", out pa))
                {
                    pa = pa.ToLowerInvariant();
                    if (pa == "roots") d.ProduceAt = ProduceAt.Roots;
                    else if (pa == "top") d.ProduceAt = ProduceAt.Top;
                    else if (pa == "ground") d.ProduceAt = ProduceAt.Ground;
                    else if (pa == "centre" || pa == "center") d.ProduceAt = ProduceAt.Centre;
                    else if (pa == "crown") d.ProduceAt = ProduceAt.Crown;
                    else if (pa == "side") d.ProduceAt = ProduceAt.Side;
                    else if (pa == "clump") d.ProduceAt = ProduceAt.Clump;
                    else if (pa == "cluster") d.ProduceAt = ProduceAt.Cluster;
                    else throw new FormatException("produce_at must be roots, top, ground, centre, crown, side, clump or cluster");
                }
                string ps;
                if (f.TryGetValue("produce_spread", out ps))
                {
                    d.ProduceSpread = (float)Dbl(ps, "produce_spread");
                    if (d.ProduceSpread < 0.2f || d.ProduceSpread > 3f) throw new FormatException("produce_spread must be from 0.2 to 3");
                }
                string pl;
                if (f.TryGetValue("produce_lift", out pl))
                {
                    d.ProduceLift = (float)Dbl(pl, "produce_lift");
                    if (d.ProduceLift < -0.5f || d.ProduceLift > 0.5f) throw new FormatException("produce_lift must be from -0.5 to 0.5");
                }
                string pt;
                if (f.TryGetValue("produce_turn", out pt))
                {
                    double[] t = List(pt).Select(x => Dbl(x, "produce_turn")).ToArray();
                    if (t.Length != 3) throw new FormatException("produce_turn must be 3 angles");
                    d.ProduceTurn = new V3((float)t[0], (float)t[1], (float)t[2]);
                }
                d.StageVisuals = List(Req(f, "visuals"));
                if (d.StageVisuals.Length != d.StageSeconds.Length) throw new FormatException("visuals needs one model per stage");
                d.WildSources = List(Req(f, "wild"));
                string ws;
                if (f.TryGetValue("wild_spawn", out ws))
                {
                    ws = ws.ToLowerInvariant();
                    if (ws == "no") d.SpawnsWild = false;
                    else if (ws == "yes") d.SpawnsWild = true;
                    else { d.SpawnsWild = true; d.WildWeight = Dbl(ws, "wild_spawn"); if (d.WildWeight <= 0) throw new FormatException("wild_spawn must be yes, no or a weight above 0"); }
                }
            }
            catch (Exception e) { err = e.Message; }
            if (err == null && _byId.ContainsKey(id)) err = "listed twice";
            if (err == null && _bySeed.ContainsKey(d.SeedHash)) err = "seed_hash " + d.SeedHash + " is used by " + _bySeed[d.SeedHash].Id;
            if (err != null) { warnings.Add("crop '" + id + "' skipped: " + err); return; }
            _all.Add(d);
            _byId[id] = d;
            _bySeed[d.SeedHash] = d;
            foreach (string w in d.WildSources) if (!_bySource.ContainsKey(w)) _bySource[w] = d;
            if (!_bySource.ContainsKey(d.ProducePrefab)) _bySource[d.ProducePrefab] = d;
        }

        static string Req(Dictionary<string, string> f, string key)
        {
            string v;
            if (!f.TryGetValue(key, out v) || v.Length == 0) throw new FormatException("missing " + key);
            return v;
        }

        static string[] List(string v) { return v.Split(',').Select(s => s.Trim()).Where(s => s.Length > 0).ToArray(); }

        static uint UInt(string v, string key)
        {
            uint u;
            if (!uint.TryParse(v.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out u)) throw new FormatException(key + " '" + v + "' isn't a whole number");
            return u;
        }

        static double Dbl(string v, string key)
        {
            double d;
            if (!double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out d)) throw new FormatException(key + " '" + v + "' isn't a number");
            return d;
        }
    }
}
