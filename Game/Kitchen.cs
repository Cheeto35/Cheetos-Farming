using System;
using System.Collections.Generic;
using System.Linq;
using Alta.Networking;
using UnityEngine;

namespace CheetosFarming
{
    // On every kitchen, so the server can find them without searching the world. Holds the kitchen's moment-to-moment
    // state (never saved: a restart empties the bowl's water and the oven's timers, nothing else).
    public sealed class KitchenMarker : MonoBehaviour
    {
        public static readonly HashSet<KitchenMarker> Live = new HashSet<KitchenMarker>();
        public double BowlWaterUntil;
        public readonly Strokes Grind = new Strokes(), Stir = new Strokes(), Pack = new Strokes();
        public readonly Dictionary<uint, double> InOvenSince = new Dictionary<uint, double>();
        void OnEnable() { Live.Add(this); }
        void OnDisable() { Live.Remove(this); }

        public Vector3 World(Vector3 local) { return transform.TransformPoint(local); }
        public Vector3 Local(Vector3 world) { return transform.InverseTransformPoint(world); }
        public NetworkEntity Entity { get { return GetComponent<NetworkEntity>(); } }
    }

    // Pushes of a held tool into one spot: counts each time the tip goes in, within a few seconds of each other.
    public sealed class Strokes
    {
        public int Count;
        public float Start;
        public bool In;

        // Returns true when the n-th push in a row lands.
        public bool Track(bool inside, int needed, float window)
        {
            bool done = false;
            if (inside && !In)
            {
                float t = Time.realtimeSinceStartup;
                if (t - Start > window) { Count = 0; Start = t; }
                Count++;
                if (Count >= needed) { Count = 0; done = true; }
            }
            In = inside;
            return done;
        }
    }

    // What happens at a kitchen (server):
    //   Grinding stone: put wheat or corn on it, then push something (a stone, a hammer, a stick) down onto it a few
    //                   times. Each one turns into flour or cornmeal.
    //   Mixing bowl:    pour water in, add the ingredients, then stir (push something into the bowl) a few times. The
    //                   best matching recipe uses up its ingredients and the water, and its result pops out.
    //   Oven:           put a dough or raw pie in or on the oven; it's baked after bake_seconds.
    //   Packing up:     push the Pitchfork down onto the empty middle of the counter three times to turn the kitchen
    //                   back into a Kitchen Kit.
    public static class KitchenWork
    {
        static float _next, _nextOven;
        public static int Ground, Mixed, Baked, Packed;
        public static string LastResult = "";
        static readonly Collider[] Hits = new Collider[256];

        // Spots in the kitchen's own frame (z up), from the prefab's layout.
        public static Vector3 BowlCenter { get { return FarmPrefabs.BowlAt + new Vector3(0, 0, 0.12f); } }
        public static Vector3 GrinderTop { get { return FarmPrefabs.GrinderAt + new Vector3(0, 0, 0.18f); } }
        static Vector3 OvenMid { get { return FarmPrefabs.OvenAt + new Vector3(0, 0, 0.8f); } }
        public static readonly Vector3 CounterMiddle = new Vector3(0f, 0f, 1.0f);

        public static void Update()
        {
            if (KitchenMarker.Live.Count == 0 || !Main.Settings.Enabled) return;
            float t = Time.realtimeSinceStartup;
            if (t < _next) return;
            _next = t + 0.2f;
            List<Player> players = Compat.Players().ToList();
            bool oven = t >= _nextOven;
            if (oven) _nextOven = t + 1f;
            foreach (KitchenMarker k in KitchenMarker.Live.ToList())
            {
                if (k == null) continue;
                try
                {
                    bool near = false;
                    foreach (Player p in players)
                    {
                        Vector3 pos = p.PlayerController.transform.position;
                        if ((pos - k.transform.position).sqrMagnitude > 6f * 6f) continue;
                        near = true;
                        foreach (Pickup held in Compat.HeldBy(p)) Tool(k, held);
                    }
                    if (oven && (near || k.InOvenSince.Count > 0)) Bake(k);
                }
                catch (Exception e) { Main.Log.Warning("kitchen: " + e.Message); }
            }
        }

        // The lowest point of a held thing, as the tip that pushes into the bowl or onto the stone.
        static Vector3 Tip(Pickup held)
        {
            Collider[] cs = held.GetComponentsInChildren<Collider>();
            if (cs.Length == 0) return held.transform.position;
            Collider low = cs[0];
            foreach (Collider c in cs) if (!c.isTrigger && c.bounds.min.y < low.bounds.min.y) low = c;
            return new Vector3(low.bounds.center.x, low.bounds.min.y, low.bounds.center.z);
        }

        static float Flat(Vector3 a, Vector3 b) { return new Vector2(a.x - b.x, a.y - b.y).magnitude; } // kitchen frame: x,y are flat

        static void Tool(KitchenMarker k, Pickup held)
        {
            NetworkEntity he = held.GetComponent<NetworkEntity>();
            Push(k, Tip(held), FarmPrefabs.IsPitchfork(he));
        }

        // One moment of a held tool's tip near a kitchen (world position).
        public static void Push(KitchenMarker k, Vector3 tipWorld, bool isPitchfork)
        {
            Vector3 tip = k.Local(tipWorld);
            // Grinding: the tip comes down onto the stone.
            bool onStone = Flat(tip, GrinderTop) < 0.28f && tip.z < GrinderTop.z + 0.06f && tip.z > GrinderTop.z - 0.3f;
            if (k.Grind.Track(onStone, Main.Settings.GrindTurns, 6f)) LastResult = GrindNow(k);
            // Stirring: the tip goes down into the bowl.
            bool inBowl = Flat(tip, BowlCenter) < 0.25f && tip.z < BowlCenter.z + 0.06f && tip.z > FarmPrefabs.BowlAt.z - 0.05f;
            if (k.Stir.Track(inBowl, Main.Settings.StirTurns, 8f)) LastResult = MixNow(k);
            // Packing up: the pitchfork pushed onto the bare middle of the counter.
            bool onCounter = isPitchfork && Flat(tip, CounterMiddle) < 0.2f && tip.z < CounterMiddle.z + 0.06f && tip.z > CounterMiddle.z - 0.3f;
            if (k.Pack.Track(onCounter, 3, 6f)) LastResult = PackUp(k);
        }

        // Loose things (not held or docked) within r of a point, one per entity, with their item names.
        static List<KeyValuePair<NetworkEntity, string>> Loose(Vector3 at, float r)
        {
            var list = new List<KeyValuePair<NetworkEntity, string>>();
            var seen = new HashSet<uint>();
            int n = Physics.OverlapSphereNonAlloc(at, r, Hits, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Collider c = Hits[i];
                if (c == null || c.attachedRigidbody == null) continue;
                Pickup pk = c.attachedRigidbody.GetComponent<Pickup>();
                NetworkEntity e = pk != null ? pk.GetComponent<NetworkEntity>() : null;
                if (e == null || e.IsBeingDestroyed || pk.IsInteractedWith || pk.Dock != null || pk.IsCraftedChild) continue;
                if (!seen.Add(e.Identifier)) continue;
                string name = Compat.PrefabName(e);
                if (name != null) list.Add(new KeyValuePair<NetworkEntity, string>(e, name));
            }
            return list;
        }

        static NetworkEntity Make(string item, Vector3 at)
        {
            NetworkPrefab p = FarmPrefabs.Named(item) ?? Compat.FindPrefab(item);
            if (p == null) { Main.Log.Warning("kitchen: no item called '" + item + "'"); return null; }
            return PlotStore.SpawnItem(p, at);
        }

        public static string GrindNow(KitchenMarker k)
        {
            int n = 0;
            foreach (var kv in Loose(k.World(GrinderTop), 0.35f))
            {
                KitchenRecipe r = Main.Kitchen.Single("grinder", kv.Value);
                if (r == null) continue;
                Vector3 at = kv.Key.transform.position + Vector3.up * 0.05f;
                PlotStore.DestroyEntity(kv.Key);
                for (int i = 0; i < r.Count; i++) Make(r.Makes, at + Vector3.up * 0.08f * i);
                n++;
            }
            Ground += n;
            string msg = n > 0 ? "ground " + n + " item(s)" : "nothing on the grinding stone to grind";
            Main.Log.Msg("kitchen: " + msg);
            return msg;
        }

        public static string MixNow(KitchenMarker k)
        {
            List<KeyValuePair<NetworkEntity, string>> inBowl = Loose(k.World(BowlCenter), 0.32f);
            bool water = k.BowlWaterUntil > Time.realtimeSinceStartup;
            List<int> used;
            KitchenRecipe r = Main.Kitchen.Match("bowl", inBowl.Select(x => x.Value).ToList(), water, out used);
            string msg;
            if (r == null)
            {
                msg = "the bowl's " + (inBowl.Count == 0 ? "empty" : "mix (" + string.Join(", ", inBowl.Select(x => x.Value).ToArray()) + ")") + " doesn't make anything" + (water ? "" : " (no water in it)");
            }
            else
            {
                foreach (int i in used) PlotStore.DestroyEntity(inBowl[i].Key);
                if (r.Water) k.BowlWaterUntil = 0;
                Vector3 at = k.World(BowlCenter + new Vector3(0, 0, 0.25f));
                for (int i = 0; i < r.Count; i++) Make(r.Makes, at + Vector3.up * 0.1f * i);
                Mixed++;
                msg = "mixed " + r.Makes;
            }
            Main.Log.Msg("kitchen: " + msg);
            return msg;
        }

        // Called every second for kitchens near players (and ones with something baking).
        public static void Bake(KitchenMarker k)
        {
            double now = Time.realtimeSinceStartup;
            var seen = new HashSet<uint>();
            foreach (var kv in Loose(k.World(OvenMid), 0.95f))
            {
                Vector3 l = k.Local(kv.Key.transform.position);
                if (Flat(l, FarmPrefabs.OvenAt) > 0.5f || l.z < -0.1f || l.z > 1.95f) continue;
                KitchenRecipe r = Main.Kitchen.Single("oven", kv.Value);
                if (r == null) continue;
                uint id = kv.Key.Identifier;
                seen.Add(id);
                double since;
                if (!k.InOvenSince.TryGetValue(id, out since)) { k.InOvenSince[id] = now; continue; }
                if (now - since < Main.Settings.BakeSeconds) continue;
                Vector3 at = kv.Key.transform.position + Vector3.up * 0.05f;
                PlotStore.DestroyEntity(kv.Key);
                for (int i = 0; i < r.Count; i++) Make(r.Makes, at + Vector3.up * 0.1f * i);
                k.InOvenSince.Remove(id);
                Baked++;
                LastResult = "baked " + r.Makes;
                Main.Log.Msg("kitchen: " + LastResult);
            }
            foreach (uint id in k.InOvenSince.Keys.Where(x => !seen.Contains(x)).ToList()) k.InOvenSince.Remove(id); // taken out early: starts over
        }

        // Water poured into the bowl stays a while (Watering calls this for every pouring container).
        // The old set-down kitchen's bowl a container's lip is over (null: none).
        public static KitchenMarker BowlAt(Vector3 lip)
        {
            foreach (KitchenMarker k in KitchenMarker.Live)
            {
                if (k == null) continue;
                Vector3 l = k.Local(lip);
                if (Flat(l, BowlCenter) > 0.35f || l.z < BowlCenter.z - 0.1f || l.z > BowlCenter.z + 1.5f) continue;
                return k;
            }
            return null;
        }

        public static void FillBowl(KitchenMarker k)
        {
            bool was = k.BowlWaterUntil > Time.realtimeSinceStartup;
            k.BowlWaterUntil = Time.realtimeSinceStartup + Main.Settings.BowlWaterMinutes * 60;
            if (!was) Main.Log.Msg("kitchen: water in the mixing bowl");
        }

        // Turns a kitchen back into a Kitchen Kit at the same spot.
        public static string PackUp(KitchenMarker k)
        {
            Vector3 at = k.World(CounterMiddle) + Vector3.up * 0.3f;
            NetworkEntity e = k.Entity;
            if (e == null) return "no kitchen";
            PlotStore.DestroyEntity(e);
            PlotStore.SpawnItem(FarmPrefabs.Get(Ids.KitchenKit), at);
            Packed++;
            Main.Log.Msg("kitchen at " + at.ToString("F1") + " packed back into a Kitchen Kit");
            return "packed up";
        }

        public static KitchenMarker Nearest(Vector3 p, float within)
        {
            KitchenMarker best = null;
            float bd = within * within;
            foreach (KitchenMarker k in KitchenMarker.Live)
            {
                if (k == null) continue;
                float d = (k.transform.position - p).sqrMagnitude;
                if (d < bd) { bd = d; best = k; }
            }
            return best;
        }
    }
}
