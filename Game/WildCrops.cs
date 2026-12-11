using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Alta.Chunks;
using Alta.Networking;
using UnityEngine;

namespace CheetosFarming
{
    public sealed class WildRuntime
    {
        public WildState State;
        public Vector3 Pos { get { return new Vector3((float)State.X, (float)State.Y, (float)State.Z); } }
        public NetworkEntity Visual;
        public NetworkEntity Pull;      // the produce in the ground, a copy of the game's buried carrot (not saved)
    }

    // Crops grow wild (wheat, corn, strawberry, cabbage, potato, carrot, onion, garlic; never mushrooms) only in the
    // wild areas (WildAreas: beside the kitchen, the Upper Town Farmlands, the Hebios camps), while a player is near. Each shows its growing plant with the produce standing in it; grabbing the produce and pulling up takes
    // it out of the ground, the game's own way (WildPull.cs). Cut it up for seeds. wild.txt is the record; the plants
    // shown in the world are rebuilt from it near players, like farm plots, and unpicked ones wither after wild_days.
    public static class WildCrops
    {
        static readonly List<WildRuntime> Wild = new List<WildRuntime>();
        static readonly Dictionary<string, float> NextSpawn = new Dictionary<string, float>();
        static readonly System.Random Rng = new System.Random();
        static bool _loaded, _dirty;
        static float _next, _saveAt, _nextLoad;
        public static int Spawned, Picked, Withered;
        public static string LastSpawn = "";

        static string FilePath { get { return Path.Combine(Main.Dir, "wild.txt"); } }
        public static IEnumerable<WildRuntime> All { get { return Wild; } }
        public static int Count { get { return Wild.Count; } }
        static void MarkDirty() { if (!_dirty) _saveAt = Time.realtimeSinceStartup + 5f; _dirty = true; }

        public static void Update()
        {
            float t = Time.realtimeSinceStartup;
            if (!_loaded)
            {
                if (!FarmPrefabs.Done || t < _nextLoad) return;
                _nextLoad = t + 5f;
                try { Load(); } catch (Exception e) { Main.Log.Warning("couldn't read wild.txt, will try again: " + e.Message); return; }
            }
            if (_dirty && t >= _saveAt) Save();
            if (!Main.Settings.Enabled) return;
            if (t < _next) return;
            _next = t + 1f;
            Tick(t);
        }

        static void Tick(float t)
        {
            double now = Main.Clock.Now;
            List<Player> players = Compat.Players().ToList();
            float range = (float)Main.Settings.ActivationMeters;
            foreach (WildRuntime w in Wild.ToList())
            {
                if (w.State.Withered(now, Main.Settings)) { Remove(w); Withered++; continue; }
                bool near = players.Any(p => Flat(p.PlayerController.transform.position, w.Pos) <= range);
                if (near && !Alive(w.Visual)) Show(w);
                else if (!near && Alive(w.Visual)) Hide(w);
            }
            // New ones grow only in the wild areas, while a player is near enough to see them grow.
            foreach (WildArea a in WildAreas.All)
            {
                float when;
                if (NextSpawn.TryGetValue(a.Name, out when) && t < when) continue;
                NextSpawn[a.Name] = t + (float)Main.Settings.WildSpawnSeconds;
                if (!players.Any(p => a.Distance(p.PlayerController.transform.position.x, p.PlayerController.transform.position.z) - a.Radius <= range)) continue;
                WildArea area = a;
                int inArea = Wild.Count(w => area.Contains(w.State.X, w.State.Z));
                if (!WildRules.AreaNeedsMore(inArea, a.Max, Wild.Count, Main.Settings)) continue;
                LastSpawn = a.Name + ": " + TrySpawnIn(a, now);
            }
        }

        static float Flat(Vector3 a, Vector3 b) { return new Vector2(a.x - b.x, a.z - b.z).magnitude; }
        static bool Alive(NetworkEntity e) { return e != null && !e.IsBeingDestroyed; }

        static void Show(WildRuntime w)
        {
            CropDef d = Main.Crops.Get(w.State.Crop);
            if (d == null) return;
            // The growing plant, with the produce itself standing in it to be pulled out.
            int stage = Math.Max(0, d.LastStage - 1);
            uint hash = FarmPrefabs.Visual(d.StageVisuals[stage]);
            if (hash == 0) hash = FarmPrefabs.Visual(d.StageVisuals[d.LastStage]);
            if (hash == 0) return;
            Quaternion turn = Quaternion.Euler(0f, (float)(Math.Abs(w.State.X * 37 + w.State.Z * 11) % 360), 0f);
            w.Visual = PlotStore.Spawn(hash, w.Pos, turn);
            uint pull = Ids.WildPull(Main.BuiltInCrops, d.Id);
            if (pull != 0) w.Pull = PlotStore.Spawn(pull, w.Pos, turn);
        }

        static void Hide(WildRuntime w)
        {
            if (Alive(w.Visual)) PlotStore.DestroyEntity(w.Visual);
            if (Alive(w.Pull))
            {
                // The produce still in the ground goes with it.
                SpawnBuried sb = w.Pull.GetComponent<SpawnBuried>();
                Interactable held = sb != null ? HarmonyLib.Traverse.Create(sb).Field("spawnedItem").GetValue<Interactable>() : null;
                if (held != null && held.Entity != null && !held.Entity.IsBeingDestroyed && held.transform.parent == w.Pull.transform) PlotStore.DestroyEntity(held.Entity);
                PlotStore.DestroyEntity(w.Pull);
            }
            w.Visual = null;
            w.Pull = null;
        }

        // Picks a spot in the area: open, gentle ground (what a hoe could dig), not under a roof or water and not on a
        // farm plot.
        public static string TrySpawnIn(WildArea a, double now)
        {
            CropDef d = WildRules.Pick(Main.Crops.All, Rng);
            if (d == null) return "no crop grows wild";
            string why = "no spot found";
            for (int i = 0; i < 10; i++)
            {
                double ang = Rng.NextDouble() * Math.PI * 2, r = a.Radius * Math.Sqrt(Rng.NextDouble());
                Vector3 at;
                string bad = Spot(new Vector3((float)(a.X + Math.Cos(ang) * r), 200f, (float)(a.Z + Math.Sin(ang) * r)), out at);
                if (bad != null) { why = bad; continue; }
                return Add(d, at, now);
            }
            return why;
        }

        public static string Add(CropDef d, Vector3 at, double now)
        {
            var w = new WildRuntime { State = new WildState { Crop = d.Id, X = at.x, Y = at.y, Z = at.z, Born = now } };
            Wild.Add(w);
            MarkDirty();
            Spawned++;
            string msg = "wild " + d.Name + " at " + at.ToString("F1");
            Main.Log.Msg(msg);
            return msg;
        }

        // Why a spot is no good (null if it's fine), and the ground point there.
        public static string Spot(Vector3 near, out Vector3 at)
        {
            at = near;
            RaycastHit best = new RaycastHit();
            float bd = float.MaxValue;
            foreach (RaycastHit h in Physics.RaycastAll(new Vector3(near.x, near.y + 60f, near.z), Vector3.down, 400f, PlotStore.GroundMask, QueryTriggerInteraction.Ignore))
                if (h.collider != null && h.collider.attachedRigidbody == null && h.distance < bd) { bd = h.distance; best = h; }
            if (bd == float.MaxValue) return "no ground";
            at = best.point;
            // The highest solid thing above that ground must be the ground itself (not under a roof, rock or tree).
            RaycastHit top;
            if (Physics.Raycast(new Vector3(at.x, at.y + 60f, at.z), Vector3.down, out top, 60f - 0.05f, ~0, QueryTriggerInteraction.Ignore) && top.point.y > at.y + 0.3f) return "covered";
            if (best.normal.y < Mathf.Cos(25f * Mathf.Deg2Rad)) return "too steep";
            if (Tilling.Underwater(at)) return "under water";
            if (PlotStore.Nearest(at, 3f) != null) return "next to a farm plot";
            Vector3 spot = at;
            if (Wild.Any(w => (w.Pos - spot).sqrMagnitude < 4f * 4f)) return "next to another wild crop";
            if (KitchenWork.Nearest(at, 6f) != null) return "next to a kitchen";
            if (WildAreas.Inside(at.x, at.z) == null) return "outside the wild areas";
            return null;
        }

        // ---- picking ----

        // The game pulled a wild crop's produce out of the ground: the plant goes and the crop is off the record.
        public static void OnPulled(NetworkEntity pull)
        {
            WildRuntime w = Wild.FirstOrDefault(x => x.Pull == pull);
            if (w == null) return;
            w.Pull = null; // the game removes it itself
            Remove(w);
            Picked++;
            CropDef d = Main.Crops.Get(w.State.Crop);
            Main.Log.Msg("pulled wild " + (d != null ? d.Name : w.State.Crop) + " at " + w.Pos.ToString("F1"));
        }

        public static string Pick(WildRuntime w)
        {
            CropDef d = Main.Crops.Get(w.State.Crop);
            Remove(w);
            if (d == null) return "unknown crop";
            int produce = WildRules.WildProduce(Rng, System.Math.Max(1, d.BaseYieldMax)); // a wild find: 1-2
            int seeds = Yield.HarvestSeeds(Main.Settings, Rng);
            if (seeds < 1) seeds = 1; // a wild find always gives something to plant
            Vector3 at = w.Pos + Vector3.up * 0.35f;
            NetworkPrefab prod = FarmPrefabs.Named(d.ProducePrefab) ?? Compat.FindPrefab(d.ProducePrefab);
            for (int k = 0; k < produce; k++) PlotStore.SpawnItem(prod, at + new Vector3(0.1f * k, 0.06f * k, 0));
            Stacks.Spawn(FarmPrefabs.Get(d.SeedHash), seeds, at + new Vector3(-0.1f, 0.06f * produce, 0.1f));
            Picked++;
            string msg = "picked wild " + d.Name + ": " + produce + " and " + seeds + " seeds";
            Main.Log.Msg(msg);
            return msg;
        }

        static void Remove(WildRuntime w)
        {
            Hide(w);
            Wild.Remove(w);
            MarkDirty();
        }

        public static void Clear() { foreach (WildRuntime w in Wild.ToList()) Remove(w); }

        // ---- load / save ----

        static readonly List<string> Kept = new List<string>();

        static void Load()
        {
            Wild.Clear(); Kept.Clear();
            int n = 0, gone = 0;
            if (File.Exists(FilePath))
                foreach (string line in File.ReadAllLines(FilePath))
                {
                    if (line.Trim().Length == 0 || line.StartsWith("#")) continue;
                    string err;
                    WildState s = WildState.FromLine(line, out err);
                    if (s == null || Main.Crops.Get(s.Crop) == null) { Kept.Add(line); continue; }
                    // Wild crops grow only in the wild areas now; ones from before, elsewhere, are gone.
                    if (WildAreas.Inside(s.X, s.Z) == null) { gone++; continue; }
                    Wild.Add(new WildRuntime { State = s });
                    n++;
                }
            _loaded = true;
            if (gone > 0) _dirty = true;
            Main.Log.Msg("loaded " + n + " wild crops" + (gone > 0 ? ", " + gone + " outside the wild areas taken away" : "") + (Kept.Count > 0 ? ", kept " + Kept.Count + " line(s) it couldn't use" : ""));
        }

        public static void Save()
        {
            if (!_loaded) return;
            try
            {
                Directory.CreateDirectory(Main.Dir);
                var lines = new List<string> { "# Cheetos Farming wild crops. One line per plant; see the mod's README." };
                lines.AddRange(Wild.Select(w => w.State.ToLine()));
                lines.AddRange(Kept);
                string tmp = FilePath + ".tmp";
                File.WriteAllLines(tmp, lines.ToArray());
                if (File.Exists(FilePath)) File.Replace(tmp, FilePath, null);
                else File.Move(tmp, FilePath);
                _dirty = false;
            }
            catch (Exception e) { Main.Log.Warning("couldn't save wild.txt: " + e.Message); }
        }
    }
}
