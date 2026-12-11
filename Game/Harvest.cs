using System;
using System.Collections.Generic;
using System.Linq;
using Alta.Inventory;
using Alta.Networking;
using UnityEngine;

namespace CheetosFarming
{
    // Planting, harvesting and the pitchfork: the things players do with their hands on a plot. Runs on the server
    // four times a second, only around plots near players.
    public static class Harvest
    {
        static readonly System.Random Rng = new System.Random();
        static float _next;
        public static int Planted, Harvested, SeedsMade;
        static readonly Dictionary<int, Transform> BladeCache = new Dictionary<int, Transform>();

        // Things to take away a moment later (not in the middle of the game's own handling of them).
        static readonly List<KeyValuePair<NetworkEntity, float>> Soon = new List<KeyValuePair<NetworkEntity, float>>();
        public static void DestroySoon(NetworkEntity e) { if (e != null) Soon.Add(new KeyValuePair<NetworkEntity, float>(e, Time.realtimeSinceStartup + 1f)); }

        public static void Update()
        {
            if (Soon.Count > 0)
                foreach (var kv in Soon.Where(x => x.Value <= Time.realtimeSinceStartup).ToList())
                {
                    Soon.Remove(kv);
                    PlotStore.DestroyEntity(kv.Key);
                }
            if (!Main.Settings.Enabled || !KitchenRules.HandWorkNeeded(PlotStore.Count, KitchenMarker.Live.Count, KitchenHouseMarker.Live.Count)) return;
            float t = Time.realtimeSinceStartup;
            if (t < _next) return;
            _next = t + 0.25f;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            try { Hands(); }
            finally
            {
                LastMs = sw.Elapsed.TotalMilliseconds;
                if (LastMs > MaxMs) MaxMs = LastMs;
            }
        }

        public static double LastMs, MaxMs;

        static void Hands()
        {
            PlantSeeds();
            Watering.Check();
            foreach (Player p in Compat.Players())
            {
                Vector3 pos = p.PlayerController.transform.position;
                PlotRuntime near = PlotStore.Nearest(pos, 6f);
                if (near == null) continue;
                foreach (Vector3 hand in Compat.Hands(p)) TryHand(hand);
                foreach (Pickup held in Compat.HeldBy(p))
                {
                    NetworkEntity e = held.GetComponent<NetworkEntity>();
                    // The old whole pitchfork is tracked by its tip; a Pitchfork Head counts stabs as it sticks in (Pitchfork.OnStab).
                    if (FarmPrefabs.IsPitchfork(e) && !FarmPrefabs.HasHead(e, Ids.PitchforkHead)) Pitchfork.Track(held);
                    Transform blade = Blade(held);
                    if (blade != null) TryBlade(blade.position);
                }
            }
        }

        // ---- planting ----

        // A seed pouch held down at a plot's soil plants its seed there (a dropped one lying on a plot does too), and
        // is used up. The game's pouch holding a stack of seeds, held down at the soil, plants one and holds one fewer.
        // Only seeds a player has held plant, so harvest drops don't.
        static readonly Dictionary<int, float> PlantedAt = new Dictionary<int, float>();

        static void PlantSeeds()
        {
            float now = Time.realtimeSinceStartup;
            foreach (SeedMarker m in SeedMarker.Live.Where(x => x != null).ToList())
            {
                Pickup pk = m.GetComponent<Pickup>();
                NetworkEntity e = m.GetComponent<NetworkEntity>();
                if (pk == null || e == null || e.IsBeingDestroyed) continue;
                if (pk.IsInteractedWith || pk.Dock != null) m.EverHeld = true;
                if (pk.Dock != null || !m.EverHeld) continue; // seeds from a harvest or a cut wait until someone picks them up
                CropDef d = Main.Crops.BySeedHash(e.Prefab.Hash);
                if (d != null && PlantAt(m.transform.position, d, m.GetInstanceID(), now)) PlotStore.DestroyEntity(e);
            }
            foreach (Player p in Compat.Players())
                foreach (Pickup held in Compat.HeldBy(p))
                {
                    NetworkEntity e = held.GetComponent<NetworkEntity>();
                    if (e == null || e.Prefab == null || e.Prefab.name != "Pouch") continue;
                    PickupDock dock = held.GetComponentInChildren<PickupDock>(true);
                    NetworkEntity inside = dock != null && dock.QuantityStored > 0 && dock.DockedPickup != null ? dock.DockedPickup.GetComponent<NetworkEntity>() : null;
                    CropDef d = inside != null && inside.Prefab != null ? Main.Crops.BySeedHash(inside.Prefab.Hash) : null;
                    if (d != null && PlantAt(held.transform.position, d, held.GetInstanceID(), now)) dock.DestroyAmount(1);
                }
            if (PlantedAt.Count > 200) PlantedAt.Clear();
        }

        // Plants one seed of d at the plot spot nearest p, if p is down at an active plot's soil (at most every half
        // second for the same pouch).
        static bool PlantAt(Vector3 p, CropDef d, int key, float now)
        {
            PlotRuntime r = PlotStore.At(p);
            if (r == null || !r.Active || !r.Contains(p, 0f) || !SeedCount.Dipped(p.y, r.Center.y + FarmPrefabs.SoilTop)) return false;
            float last;
            if (PlantedAt.TryGetValue(key, out last) && now - last < 0.5f) return false;
            int spot = EmptySpotNear(r, p);
            if (spot < 0) return false;
            Plant(r, spot, d);
            PlantedAt[key] = now;
            return true;
        }

        static int EmptySpotNear(PlotRuntime r, Vector3 p)
        {
            int best = -1;
            float bd = float.MaxValue;
            for (int i = 0; i < r.State.Spots.Length; i++)
            {
                if (r.State.Spots[i].CropId != null) continue;
                Vector3 s = r.SpotPos(i);
                float d = (s.x - p.x) * (s.x - p.x) + (s.z - p.z) * (s.z - p.z);
                if (d < bd) { bd = d; best = i; }
            }
            return best;
        }

        public static void Plant(PlotRuntime r, int spot, CropDef d)
        {
            double now = Main.Clock.Now;
            CropGrowth.Advance(r.State, now, Main.Crops.Get, Main.Settings);
            SpotState s = r.State.Spots[spot];
            s.CropId = d.Id; s.Stage = 0; s.StageProgress = 0;
            r.State.LastActivity = now;
            PlotStore.MarkDirty();
            PlotStore.Refresh(r);
            Planted++;
            Main.Log.Msg("planted " + d.Name + " in " + r.State.Key + " spot " + (spot + 1));
        }

        // ---- harvesting ----

        // A hand reaching into a ripe bush picks it (the other crops are pulled up as a plant, or lie on the ground).
        static void TryHand(Vector3 hand)
        {
            PlotRuntime r = PlotStore.At(hand);
            if (r == null || !r.Active) return;
            int i = RipeSpotNear(r, hand, 0.3f);
            if (i >= 0) Pick(r, i, 0);
        }

        // A scythe blade sweeping through ripe bushes cuts each one, with one extra produce.
        static void TryBlade(Vector3 blade)
        {
            PlotRuntime r = PlotStore.At(blade);
            if (r == null || !r.Active) return;
            int i = RipeSpotNear(r, blade, 0.4f);
            if (i >= 0) Pick(r, i, 1);
        }

        static int RipeSpotNear(PlotRuntime r, Vector3 p, float radius)
        {
            for (int i = 0; i < r.State.Spots.Length; i++)
            {
                SpotState s = r.State.Spots[i];
                CropDef d = s.CropId != null ? Main.Crops.Get(s.CropId) : null;
                if (!CropGrowth.IsHarvestable(s, d) || d.Harvest != HarvestKind.Hand) continue;
                Vector3 sp = r.SpotPos(i);
                if (p.y < sp.y - 0.15f || p.y > sp.y + 0.7f) continue;
                if ((new Vector2(sp.x - p.x, sp.z - p.z)).magnitude <= radius) return i;
            }
            return -1;
        }

        public static string Pick(PlotRuntime r, int i, int bonus)
        {
            SpotState s = r.State.Spots[i];
            CropDef d = s.CropId != null ? Main.Crops.Get(s.CropId) : null;
            if (!CropGrowth.IsHarvestable(s, d)) return "nothing ripe there";
            int produce = Yield.Harvest(d, Main.Settings, Rng) + bonus;
            int seeds = Yield.HarvestSeeds(Main.Settings, Rng);
            // Drops land just outside the plot, so the seeds aren't planted again on the spot.
            Vector3 sp = r.SpotPos(i);
            Vector3 dir = sp - r.Center; dir.y = 0;
            if (dir.sqrMagnitude < 0.0001f) dir = Vector3.forward;
            Vector3 at = r.Center + dir.normalized * ((float)Main.Settings.PlotSize * 0.5f + 0.3f) + Vector3.up * 0.35f;
            NetworkPrefab prod = Compat.FindPrefab(d.ProducePrefab);
            for (int k = 0; k < produce; k++) PlotStore.SpawnItem(prod, at + Jitter(k));
            Stacks.Spawn(FarmPrefabs.Get(d.SeedHash), seeds, at + Jitter(produce));
            CropGrowth.Harvested(r.State, s, d);
            r.State.LastActivity = Main.Clock.Now;
            PlotStore.MarkDirty();
            PlotStore.Refresh(r);
            Harvested++;
            string msg = "harvested " + produce + " " + d.Name + (prod == null ? " (no '" + d.ProducePrefab + "' prefab!)" : "") + " and " + seeds + " seeds from " + r.State.Key;
            Main.Log.Msg(msg);
            return msg;
        }

        // A ground crop (pumpkins) that has ripened lies there: its produce is spawned on the spot as ordinary items
        // to pick up, and the spot is done. No seeds: cutting the produce up gives them.
        public static void DropGroundCrops(PlotRuntime r)
        {
            for (int i = 0; i < r.State.Spots.Length; i++)
            {
                SpotState s = r.State.Spots[i];
                CropDef d = s.CropId != null ? Main.Crops.Get(s.CropId) : null;
                if (d == null || d.Harvest != HarvestKind.Ground || !CropGrowth.IsHarvestable(s, d)) continue;
                int n = Rng.Next(d.BaseYieldMin, d.BaseYieldMax + 1);
                NetworkPrefab prod = Compat.FindPrefab(d.ProducePrefab);
                Vector3 sp = r.SpotPos(i) + Vector3.up * (FarmPrefabs.SoilTop + 0.25f);
                for (int k = 0; k < n; k++) PlotStore.SpawnItem(prod, sp + new Vector3(Mathf.Cos(k * 2.1f) * 0.22f * (k > 0 ? 1 : 0), k * 0.05f, Mathf.Sin(k * 2.1f) * 0.22f * (k > 0 ? 1 : 0)));
                CropGrowth.Harvested(r.State, s, d);
                r.State.LastActivity = Main.Clock.Now;
                PlotStore.MarkDirty();
                Harvested++;
                Main.Log.Msg("ripe: " + n + " " + d.Name + " on " + r.State.Key);
            }
        }

        // A ripe crop's game thing was cut down (RipeMarker): it falls apart the game's way (the big cave mushroom
        // into its halves), its seeds drop beside it and the spot is harvested (the crop grows again).
        public static void OnRipeCut(NetworkEntity ripe)
        {
            foreach (PlotRuntime r in PlotStore.All.ToList())
            {
                if (r.Visuals == null) continue;
                for (int i = 0; i < r.Visuals.Length; i++)
                {
                    if (r.Visuals[i] != ripe) continue;
                    r.Visuals[i] = null;
                    r.VisualHash[i] = 0;
                    SpotState s = r.State.Spots[i];
                    CropDef d = s.CropId != null ? Main.Crops.Get(s.CropId) : null;
                    int seeds = Math.Max(1, Yield.HarvestSeeds(Main.Settings, Rng));
                    if (d != null)
                    {
                        Stacks.Spawn(FarmPrefabs.Get(d.SeedHash), seeds, r.SpotPos(i) + Vector3.up * 0.4f);
                        CropGrowth.Harvested(r.State, s, d);
                    }
                    r.State.LastActivity = Main.Clock.Now;
                    PlotStore.MarkDirty();
                    PlotStore.RefreshSoon(r);
                    Harvested++;
                    Main.Log.Msg("cut down " + (d != null ? d.Name : "a ripe plant") + " in " + r.State.Key + ": " + seeds + " seeds");
                    return;
                }
            }
        }

        // A ripe plant pulled out of its spot (PlantPullReleasePatch): the spot is harvested. The plant came up with
        // its produce; the pulled thing stops being the spot's look (the plot shows the spot empty next refresh).
        public static void OnPlantPulled(NetworkEntity pull)
        {
            foreach (PlotRuntime r in PlotStore.All.ToList())
            {
                if (r.Visuals == null) continue;
                for (int i = 0; i < r.Visuals.Length; i++)
                {
                    if (r.Visuals[i] != pull) continue;
                    r.Visuals[i] = null;
                    r.VisualHash[i] = 0;
                    SpotState s = r.State.Spots[i];
                    CropDef d = s.CropId != null ? Main.Crops.Get(s.CropId) : null;
                    if (d != null) CropGrowth.Harvested(r.State, s, d);
                    r.State.LastActivity = Main.Clock.Now;
                    PlotStore.MarkDirty();
                    PlotStore.RefreshSoon(r);
                    Harvested++;
                    Main.Log.Msg("pulled up " + (d != null ? d.Name : "a plant") + " from " + r.State.Key);
                    return;
                }
            }
        }

        // The last produce picked off a plant: it breaks, dropping 1-3 of its seeds.
        public static void OnPlantBroken(string cropId, Vector3 at)
        {
            CropDef d = Main.Crops.Get(cropId);
            if (d == null) return;
            int n = Yield.HarvestSeeds(Main.Settings, Rng);
            if (n > 0) Stacks.Spawn(FarmPrefabs.Get(d.SeedHash), n, at + Vector3.up * 0.15f);
            SeedsMade += n;
            Main.Log.Msg(d.Name + " plant picked clean: " + n + " seeds");
        }

        static Vector3 Jitter(int k)
        {
            float a = k * 2.4f;
            return new Vector3(Mathf.Cos(a) * 0.12f, k * 0.06f, Mathf.Sin(a) * 0.12f);
        }

        // The scythe blade part of a held tool, if it has one.
        static Transform Blade(Pickup held)
        {
            Transform t;
            int id = held.GetInstanceID();
            if (BladeCache.TryGetValue(id, out t) && (t == null || t.IsChildOf(held.transform))) return t;
            t = null;
            foreach (NetworkEntity e in held.GetComponentsInChildren<NetworkEntity>(true))
                if (e.name.IndexOf("Scythe Blade", StringComparison.OrdinalIgnoreCase) >= 0) { t = e.transform; break; }
            if (BladeCache.Count > 500) BladeCache.Clear();
            BladeCache[id] = t;
            return t;
        }

        // ---- seeds from plants ----

        // Cutting a whole vegetable or fruit (the game splits it in halves) also gives its seeds.
        public static void OnCut(NetworkEntity whole)
        {
            if (whole == null) return;
            CropDef d = Main.Crops.BySource(Compat.PrefabName(whole));
            if (d == null) return;
            int n = Yield.SeedsFromCut(Main.Settings, d);
            Vector3 at = whole.transform.position + Vector3.up * 0.15f;
            Stacks.Spawn(FarmPrefabs.Get(d.SeedHash), n, at);
            SeedsMade += n;
            Main.Log.Msg("cut " + whole.name + " into " + n + " " + Ids.SeedName(d));
        }
    }

    // Pitchfork: push it into a plot's soil three times within 30 s. On a plot with nothing growing past a sprout it
    // turns the soil (faster growth for one crop cycle); on a plot with older crops it clears them away.
    public static class Pitchfork
    {
        public static int Turned, Cleared;
        // The fork sticks into the soil and has to be pulled back out between stabs.
        const float StabWindow = 30f;

        public static void Track(Pickup fork)
        {
            Collider[] cs = fork.GetComponentsInChildren<Collider>();
            if (cs.Length == 0) return;
            Vector3 low = cs[0].bounds.min;
            Vector3 lowCenter = cs[0].bounds.center;
            foreach (Collider c in cs) if (c.bounds.min.y < low.y) { low = c.bounds.min; lowCenter = c.bounds.center; }
            Vector3 tip = new Vector3(lowCenter.x, low.y, lowCenter.z);
            PlotRuntime r = PlotStore.At(tip);
            if (r == null || !r.Active || !r.Contains(tip, 0f)) return;
            bool inSoil = tip.y < r.Center.y - 0.03f;
            if (inSoil && !r.ForkIn) Stab(r);
            r.ForkIn = inSoil;
        }

        // A Pitchfork Head stuck into the ground at this point (the game's dig event, once per stab).
        public static void OnStab(Vector3 at)
        {
            PlotRuntime r = PlotStore.At(at) ?? PlotStore.Nearest(at, 0.6f);
            if (r == null || !r.Active) return;
            Stab(r);
        }

        static void Stab(PlotRuntime r)
        {
            float t = Time.realtimeSinceStartup;
            if (t - r.StabsStart > StabWindow) { r.Stabs = 0; r.StabsStart = t; }
            r.Stabs++;
            Main.Log.Msg("pitchfork stab " + r.Stabs + "/3 on " + r.State.Key);
            if (r.Stabs < 3) return;
            r.Stabs = 0;
            Use(r);
        }

        public static string Use(PlotRuntime r)
        {
            double now = Main.Clock.Now;
            CropGrowth.Advance(r.State, now, Main.Crops.Get, Main.Settings);
            bool old = r.State.Spots.Any(s => s.CropId != null && s.Stage > 0);
            string msg;
            if (old)
            {
                // Ripe crops are harvested, not thrown away; only unripe ones are cleared.
                for (int i = 0; i < r.State.Spots.Length; i++)
                {
                    SpotState s = r.State.Spots[i];
                    if (s.CropId != null && CropGrowth.IsHarvestable(s, Main.Crops.Get(s.CropId))) Harvest.Pick(r, i, 0);
                }
                foreach (SpotState s in r.State.Spots) { s.CropId = null; s.Stage = 0; s.StageProgress = 0; }
                r.State.Turned = false;
                Cleared++;
                msg = "cleared plot " + r.State.Key;
            }
            else
            {
                r.State.Turned = true;
                Turned++;
                msg = "turned the soil of plot " + r.State.Key;
            }
            r.State.LastActivity = now;
            PlotStore.MarkDirty();
            PlotStore.Refresh(r);
            Main.Log.Msg(msg);
            return msg;
        }
    }
}
