using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Alta.Chunks;
using Alta.Networking;
using UnityEngine;

namespace CheetosFarming
{
    // A plot while the server runs: its saved state plus the things shown in the world for it.
    public sealed class PlotRuntime
    {
        public PlotState State;
        public Vector3 Center;          // the plot's center on the ground
        public float[] SpotY;           // ground height under each spot
        public NetworkEntity Plot;      // the dirt square (dry or watered look)
        public uint PlotLook;           // which soil look is shown (Ids.PlotLook)
        public NetworkEntity[] Visuals; // the crop model on each spot
        public uint[] VisualHash;
        public NetworkEntity[] Trunks;  // what an axe hits on each planted spot (FarmPrefabs.PlantChopPrefab)
        public bool Active;             // a player is near: shown and growing

        // Pitchfork strokes
        public int Stabs;
        public float StabsStart;
        public bool ForkIn;

        public Vector3 SpotPos(int i)
        {
            double dx, dz;
            PlotGrid.SpotOffset(i, State.Spots.Length, Main.Settings.PlotSize, out dx, out dz);
            float y = SpotY != null && i < SpotY.Length ? SpotY[i] : Center.y;
            return new Vector3(Center.x + (float)dx, y, Center.z + (float)dz);
        }

        public bool Contains(Vector3 p, float margin)
        {
            float half = (float)Main.Settings.PlotSize / 2f + margin;
            return Mathf.Abs(p.x - Center.x) <= half && Mathf.Abs(p.z - Center.z) <= half;
        }
    }

    // All plots on the server. plots.txt is the record; plots and crop models in the world are rebuilt from it
    // whenever a player comes within activation_meters, and the world save never holds them.
    public static class PlotStore
    {
        public const string Level = "world";
        static readonly Dictionary<string, PlotRuntime> Plots = new Dictionary<string, PlotRuntime>();
        static readonly Dictionary<string, PlotRuntime> ByColumn = new Dictionary<string, PlotRuntime>();
        static bool _dirty, _loaded;
        static float _nextTick, _saveAt;
        static int _groundMask = -2;

        static string FilePath { get { return Path.Combine(Main.Dir, "plots.txt"); } }

        public static IEnumerable<PlotRuntime> All { get { return Plots.Values; } }
        public static int Count { get { return Plots.Count; } }
        // Plots to show again next frame (not in the middle of the game's own handling of a pulled plant).
        static readonly HashSet<PlotRuntime> Soon = new HashSet<PlotRuntime>();
        public static void RefreshSoon(PlotRuntime r) { Soon.Add(r); }
        public static void MarkDirty() { if (!_dirty) _saveAt = Time.realtimeSinceStartup + 5f; _dirty = true; }

        static string Column(float x, float z)
        {
            double size = Main.Settings.PlotSize;
            return Math.Floor(x / size).ToString() + ":" + Math.Floor(z / size).ToString();
        }

        public static PlotRuntime At(Vector3 p)
        {
            PlotRuntime r;
            return ByColumn.TryGetValue(Column(p.x, p.z), out r) ? r : null;
        }

        public static PlotRuntime Nearest(Vector3 p, float within)
        {
            PlotRuntime best = null;
            float bd = within * within;
            foreach (PlotRuntime r in Plots.Values)
            {
                float d = (r.Center - p).sqrMagnitude;
                if (d < bd) { bd = d; best = r; }
            }
            return best;
        }

        // ---- ground ----

        // The layers the hoe digs into (terrain). Read from the hoe's own digging settings.
        public static int GroundMask
        {
            get
            {
                if (_groundMask != -2) return _groundMask;
                _groundMask = Physics.DefaultRaycastLayers;
                NetworkPrefab hoe = FarmPrefabs.Get(Ids.Hoe);
                DiggingImpactor di = hoe != null ? hoe.GetComponentInChildren<DiggingImpactor>(true) : null;
                if (di != null)
                {
                    var settings = HarmonyLib.Traverse.Create(di).Field("settings").GetValue() as DiggingImpactorSettings;
                    if (settings != null && settings.TargetLayersValue != 0) _groundMask = settings.TargetLayersValue;
                }
                return _groundMask;
            }
        }

        // The ground (terrain, not items or buildings) under x,z near height y.
        public static bool Ground(float x, float y, float z, out float groundY)
        {
            groundY = y;
            RaycastHit[] hits = Physics.RaycastAll(new Vector3(x, y + 4f, z), Vector3.down, 10f, GroundMask, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            bool found = false;
            foreach (RaycastHit h in hits)
            {
                if (h.collider == null || h.collider.attachedRigidbody != null) continue;
                if (h.distance < best) { best = h.distance; groundY = h.point.y; found = true; }
            }
            return found;
        }

        // ---- create / remove ----

        public static PlotRuntime Create(string key, Vector3 center, double now)
        {
            var r = new PlotRuntime { State = PlotState.New(key, Main.Settings.SeedSpots, now), Center = center };
            Add(r);
            MarkDirty();
            Main.Log.Msg("new plot " + key + " at " + center.ToString("F1"));
            return r;
        }

        static void Add(PlotRuntime r)
        {
            Plots[r.State.Key] = r;
            ByColumn[Column(r.Center.x, r.Center.z)] = r;
        }

        public static void Remove(PlotRuntime r, string why)
        {
            Despawn(r);
            Plots.Remove(r.State.Key);
            ByColumn.Remove(Column(r.Center.x, r.Center.z));
            MarkDirty();
            Main.Log.Msg("plot " + r.State.Key + " removed: " + why);
        }

        // ---- load / save ----

        static readonly List<string> Kept = new List<string>(); // lines we couldn't read: written back unchanged
        public static double LockedSize;                          // plot_size the saved plots were made with
        static float _nextLoad;

        // Reads plots.txt. If the file can't be read, nothing is loaded and nothing is saved until it can be.
        public static void Load()
        {
            string[] lines = File.Exists(FilePath) ? File.ReadAllLines(FilePath) : new string[0];
            Plots.Clear(); ByColumn.Clear(); Kept.Clear(); LockedSize = 0;
            foreach (string line in lines)
            {
                double sz;
                if (line.StartsWith("# size=") && double.TryParse(line.Substring(7).Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out sz) && sz > 0) LockedSize = sz;
            }
            EnforceSize();
            int n = 0;
            double newest = 0;
            foreach (string line in lines)
            {
                if (line.Trim().Length == 0 || line.StartsWith("#")) continue;
                string err;
                PlotState s = PlotState.FromLine(line, out err);
                double x, y, z;
                if (s == null || !PlotGrid.TryParseKey(s.Key, Main.Settings.PlotSize, out x, out y, out z))
                {
                    Kept.Add(line);
                    Main.Log.Warning("plots.txt: kept a line it couldn't read (" + (err ?? "bad key") + "): " + (line.Length > 80 ? line.Substring(0, 80) + "..." : line));
                    continue;
                }
                Add(new PlotRuntime { State = s, Center = new Vector3((float)x, (float)y, (float)z) });
                newest = Math.Max(newest, Math.Max(s.LastUpdate, s.LastActivity));
                n++;
            }
            _loaded = true;
            // A lost or damaged clock.txt must not leave every plot's time in the future (that would freeze them).
            if (Main.Clock != null && newest > Main.Clock.Now)
            {
                Main.Log.Warning("the farm clock (" + Main.Clock.Now.ToString("0") + ") was behind the plots (" + newest.ToString("0") + "); moved it forward");
                Main.Clock.AtLeast(newest);
                Main.SaveClock();
            }
            Main.Log.Msg("loaded " + n + " plots" + (Kept.Count > 0 ? ", kept " + Kept.Count + " line(s) it couldn't read" : ""));
        }

        // The plot size is fixed now; plots saved by a test build with another size sit off the grid.
        public static void EnforceSize()
        {
            if (LockedSize <= 0 || Math.Abs(LockedSize - Main.Settings.PlotSize) < 1e-9) return;
            Main.Log.Warning("the saved plots were made " + LockedSize + " m wide, but plots are " + Main.Settings.PlotSize + " m now; delete plots.txt (with the server stopped) to start fresh");
        }

        public static void Save()
        {
            if (!_loaded) return;
            try
            {
                Directory.CreateDirectory(Main.Dir);
                if (Plots.Count > 0 && LockedSize <= 0) LockedSize = Main.Settings.PlotSize;
                if (Plots.Count == 0 && Kept.Count == 0) LockedSize = 0;
                var lines = new List<string> { "# Cheetos Farming plots. One line per plot; see the mod's README." };
                if (LockedSize > 0) lines.Add("# size=" + LockedSize.ToString("R", System.Globalization.CultureInfo.InvariantCulture));
                lines.AddRange(Plots.Values.Select(r => r.State.ToLine()));
                lines.AddRange(Kept);
                string tmp = FilePath + ".tmp";
                File.WriteAllLines(tmp, lines.ToArray());
                if (File.Exists(FilePath)) File.Replace(tmp, FilePath, null);
                else File.Move(tmp, FilePath);
                _dirty = false;
                Main.SaveClock(); // keep the clock in step with the plots' timestamps
            }
            catch (Exception e) { Main.Log.Warning("couldn't save plots.txt: " + e.Message); }
        }

        // ---- the tick ----

        public static void Update()
        {
            float t = Time.realtimeSinceStartup;
            if (!_loaded)
            {
                if (!FarmPrefabs.Done || t < _nextLoad) return;
                _nextLoad = t + 5f;
                try { Load(); }
                catch (Exception e) { Main.Log.Warning("couldn't read plots.txt, will try again: " + e.Message); return; }
            }
            if (_dirty && t >= _saveAt) Save(); // soon after a change: a server stopped by force never runs its quit code
            if (Soon.Count > 0)
            {
                var now = Soon.ToList();
                Soon.Clear();
                foreach (PlotRuntime r in now) { try { Refresh(r); } catch (Exception e) { Main.Log.Warning("plot " + r.State.Key + ": " + e.Message); } }
            }
            if (!Main.Settings.Enabled || t < _nextTick) return;
            _nextTick = t + (float)Main.Settings.TickSeconds;
            Tick(Main.Clock.Now);
        }

        public static double LastTickMs, MaxTickMs;

        public static void Tick(double now)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            try { TickInner(now); }
            finally
            {
                LastTickMs = sw.Elapsed.TotalMilliseconds;
                if (LastTickMs > MaxTickMs) MaxTickMs = LastTickMs;
            }
        }

        static void TickInner(double now)
        {
            List<Vector3> players = Compat.Players().Select(p => p.PlayerController.transform.position).ToList();
            float range = (float)Main.Settings.ActivationMeters;
            foreach (PlotRuntime r in Plots.Values.ToList())
            {
                bool near = false;
                foreach (Vector3 p in players)
                {
                    float dx = p.x - r.Center.x, dz = p.z - r.Center.z;
                    if (dx * dx + dz * dz <= range * range) { near = true; break; }
                }
                if (!near) { r.Active = false; continue; }
                try
                {
                    string before = Stages(r.State);
                    CropGrowth.Advance(r.State, now, Main.Crops.Get, Main.Settings);
                    Harvest.DropGroundCrops(r);
                    if (PlotState.IsAbandoned(r.State, now, Main.Settings)) { Remove(r, "abandoned"); continue; }
                    if (!r.Active) Activate(r);
                    Refresh(r);
                    // Growth in between is replayed from the saved state, so only save when something visible changed.
                    if (Stages(r.State) != before) MarkDirty();
                }
                catch (Exception e) { Main.Log.Warning("plot " + r.State.Key + ": " + e.Message); }
            }
        }

        static string Stages(PlotState s)
        {
            var sb = new System.Text.StringBuilder(s.WaterSecondsLeft > 0 ? "w" : "d");
            foreach (SpotState sp in s.Spots) sb.Append(sp.CropId == null ? "-" : sp.Stage.ToString());
            return sb.ToString();
        }

        // Find the real ground under the plot and its spots the first time a player comes near.
        static void Activate(PlotRuntime r)
        {
            float gy;
            if (Ground(r.Center.x, r.Center.y, r.Center.z, out gy)) r.Center.y = gy;
            int n = r.State.Spots.Length;
            r.SpotY = new float[n];
            for (int i = 0; i < n; i++)
            {
                Vector3 sp = r.SpotPos(i);
                r.SpotY[i] = Ground(sp.x, r.Center.y, sp.z, out gy) ? gy : r.Center.y;
            }
            if (r.Visuals == null || r.Visuals.Length != n) { r.Visuals = new NetworkEntity[n]; r.VisualHash = new uint[n]; r.Trunks = new NetworkEntity[n]; }
            r.Active = true;
        }

        static bool Alive(NetworkEntity e) { return e != null && !e.IsBeingDestroyed; }

        // Make what's shown match the saved state: dry or watered soil, and the right model on each spot.
        public static void Refresh(PlotRuntime r)
        {
            if (!r.Active) return;
            uint look = Ids.PlotLook(r.State.WaterSecondsLeft > 0, r.State.Turned);
            if (!Alive(r.Plot) || r.PlotLook != look)
            {
                Destroy(r.Plot);
                r.Plot = Spawn(look, r.Center + Vector3.up * 0.01f, Quaternion.identity);
                r.PlotLook = look;
            }
            for (int i = 0; i < r.State.Spots.Length; i++)
            {
                SpotState s = r.State.Spots[i];
                uint want = 0;
                if (s.CropId != null)
                {
                    CropDef d = Main.Crops.Get(s.CropId);
                    if (d != null)
                    {
                        int stage = Math.Min(s.Stage, d.StageVisuals.Length - 1);
                        // A ripe crop harvested as a plant is that plant in the ground, to pull out; a ripe bush is the
                        // bush with its fruit on it.
                        // One that ripens into a game thing (the big cave mushroom: the mines' own) is that thing.
                        if (CropGrowth.IsHarvestable(s, d)) want = FarmPrefabs.RipeLook(d);
                        if (want == 0 && (d.Harvest == HarvestKind.Plant || d.Harvest == HarvestKind.Bush) && CropGrowth.IsHarvestable(s, d)) want = FarmPrefabs.PlantPull(d);
                        if (want == 0) want = FarmPrefabs.Visual(d.StageVisuals[stage]);
                        if (want == 0) want = FarmPrefabs.Visual(d.StageVisuals[0]);
                    }
                }
                // A planted spot has a trunk an axe can hit (the plant's gone when it's cut down).
                if (r.Trunks != null)
                {
                    bool planted = s.CropId != null && FarmPrefabs.Get(Ids.PlantChop) != null;
                    if (planted && !Alive(r.Trunks[i])) r.Trunks[i] = Spawn(Ids.PlantChop, r.SpotPos(i) + Vector3.up * FarmPrefabs.SoilTop, Quaternion.identity);
                    else if (!planted && r.Trunks[i] != null) { Destroy(r.Trunks[i]); r.Trunks[i] = null; }
                }
                if (r.VisualHash[i] == want && (want == 0 || Alive(r.Visuals[i]))) continue;
                Destroy(r.Visuals[i]);
                r.Visuals[i] = want != 0 ? Spawn(want, r.SpotPos(i) + Vector3.up * FarmPrefabs.SoilTop, Quaternion.Euler(0f, (i * 97) % 360, 0f)) : null;
                r.VisualHash[i] = want;
            }
        }

        // A plant's trunk was felled with an axe: its spot is cut down, left empty for a new seed.
        public static void CutDown(NetworkEntity trunk)
        {
            foreach (PlotRuntime r in Plots.Values)
            {
                if (r.Trunks == null) continue;
                int i = Array.IndexOf(r.Trunks, trunk);
                if (i < 0) continue;
                SpotState s = r.State.Spots[i];
                Main.Log.Msg("cut down " + (s.CropId ?? "nothing") + " in " + r.State.Key + " spot " + (i + 1));
                r.Trunks[i] = null;
                Destroy(trunk);
                s.CropId = null;
                s.Stage = 0;
                s.StageProgress = 0;
                Refresh(r);
                MarkDirty();
                return;
            }
        }

        static void Despawn(PlotRuntime r)
        {
            Destroy(r.Plot); r.Plot = null;
            if (r.Visuals != null) for (int i = 0; i < r.Visuals.Length; i++) { Destroy(r.Visuals[i]); r.Visuals[i] = null; r.VisualHash[i] = 0; }
            if (r.Trunks != null) for (int i = 0; i < r.Trunks.Length; i++) { Destroy(r.Trunks[i]); r.Trunks[i] = null; }
            r.Active = false;
        }

        static void Destroy(NetworkEntity e)
        {
            if (!Alive(e)) return;
            // A plant taken away isn't one picked clean: no seeds from it (MotherPlantBreakPatch).
            foreach (MotherPlantMarker m in e.GetComponentsInChildren<MotherPlantMarker>(true)) m.Clearing = true;
            // What's inside goes first, deepest first (a plant's produce, then the plant, then its place in the
            // ground): the game removing them along with it threw half way and left copies behind. Only what the game
            // would remove with it (not saved on its own).
            foreach (NetworkPrefab c in e.GetComponentsInChildren<NetworkPrefab>(true).Where(c => c != null && c.Entity != null && c.Entity != e).OrderByDescending(c => Depth(c.transform)).ToList())
            {
                ATT.Saving.SaveMode sm = c.SaveMode;
                if (sm != ATT.Saving.SaveMode.Child && sm != ATT.Saving.SaveMode.Creature && sm != ATT.Saving.SaveMode.Ignore) continue;
                if (!Alive(c.Entity)) continue;
                try { c.Entity.SceneDestroy(); } catch (Exception ex) { Main.Log.Warning("couldn't remove " + c.name + " from " + e.name + ": " + ex.GetType().Name + ": " + ex.Message + " at " + FirstFrames(ex)); }
            }
            if (!Alive(e)) return;
            try { e.SceneDestroy(); } catch (Exception ex) { Main.Log.Warning("couldn't remove " + e.name + ": " + ex.GetType().Name + ": " + ex.Message + " at " + FirstFrames(ex)); }
        }

        static int Depth(Transform t) { int d = 0; for (; t != null; t = t.parent) d++; return d; }

        static string FirstFrames(Exception ex)
        {
            string st = ex.StackTrace ?? "";
            string[] lines = st.Split('\n');
            return string.Join(" < ", lines.Take(4).Select(l => l.Trim()).ToArray());
        }

        // Spawns one of our prefabs, never saved with the world.
        public static NetworkEntity Spawn(uint hash, Vector3 pos, Quaternion rot)
        {
            NetworkPrefab p = FarmPrefabs.Get(hash);
            if (p == null) return null;
            Chunk chunk = LocationChunkHelper.GetBestContaining(pos);
            if (chunk == null) return null;
            return SpawnHelper.Spawn(p, SpawnData.Default, chunk, pos, rot, delegate (NetworkEntity e) { e.Prefab.SaveMode = ATT.Saving.SaveMode.Ignore; });
        }

        // Spawns a normal (saved) item, like produce or seeds.
        public static NetworkEntity SpawnItem(NetworkPrefab p, Vector3 pos)
        {
            if (p == null) return null;
            Chunk chunk = LocationChunkHelper.GetBestContaining(pos);
            if (chunk == null) return null;
            return SpawnHelper.Spawn(p, SpawnData.Default, chunk, pos, Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f));
        }

        public static NetworkEntity SpawnItemRot(NetworkPrefab p, Vector3 pos, Quaternion rot)
        {
            if (p == null) return null;
            Chunk chunk = LocationChunkHelper.GetBestContaining(pos);
            if (chunk == null) return null;
            return SpawnHelper.Spawn(p, SpawnData.Default, chunk, pos, rot);
        }

        public static void DestroyEntity(NetworkEntity e) { Destroy(e); }
    }
}
