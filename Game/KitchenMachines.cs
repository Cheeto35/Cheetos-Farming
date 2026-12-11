using System;
using System.Collections.Generic;
using System.Linq;
using Alta.Inventory;
using Alta.Networking;
using HarmonyLib;
using UnityEngine;

namespace CheetosFarming
{
    // One of the town kitchen's machines: its slots by role and its crank, found at the house's spots.
    public sealed class KitchenMachine
    {
        public string Kind;                 // grinder, bowl or oven
        public KitchenHouseMarker House;
        public readonly Dictionary<string, PickupDock> Docks = new Dictionary<string, PickupDock>();
        public Crank Handle;
        public TurnCounter Turns;
        public double WaterUntil;           // bowl: water poured in lasts until then (realtime)
        public NetworkEntity Effect;        // the bowl's water while it shows
        public Alta.Heat.HeatArea Heat;     // oven: its fire's heat (while lit)
        public HashSet<Alta.Heat.HeatPoint> Heated = new HashSet<Alta.Heat.HeatPoint>();
        public Dictionary<Alta.Cooking.Cookable, float> Cooking = new Dictionary<Alta.Cooking.Cookable, float>();
        public string Last = "";

        public PickupDock Dock(string role) { PickupDock d; return Docks.TryGetValue(role, out d) ? d : null; }
    }

    // Runs the town kitchen's machines. The grinding wheel and the mixing bowl work when their crank has been turned
    // far enough forward; the oven bakes one item at a time while it has fuel. Players' games use the same lookup so
    // each slot only takes what its machine can use.
    public static class KitchenMachines
    {
        static readonly Dictionary<KitchenHouseMarker, Dictionary<string, KitchenMachine>> Houses = new Dictionary<KitchenHouseMarker, Dictionary<string, KitchenMachine>>();
        static readonly HashSet<PickupDock> Filtered = new HashSet<PickupDock>();
        static readonly HashSet<Crank> Hooked = new HashSet<Crank>();
        static float _nextLink, _nextTick;

        public static IEnumerable<KitchenMachine> All { get { return Houses.Values.SelectMany(h => h.Values); } }

        public static KitchenMachine Nearest(Vector3 p, string kind)
        {
            return All.Where(m => m.Kind == kind && m.House != null).OrderBy(m => (m.House.transform.position - p).sqrMagnitude).FirstOrDefault();
        }

        public static void Update()
        {
            float now = Time.realtimeSinceStartup;
            if (now >= _nextLink) { _nextLink = now + 3f; Link(); }
            if (!Main.IsServer || now < _nextTick) return;
            float dt = _nextTick == 0 ? 1f : 1f + (now - _nextTick);
            _nextTick = now + 1f;
            foreach (KitchenMachine m in All.Where(x => x.Kind == "oven").ToList())
            {
                try { OvenHeat(m); }
                catch (Exception e) { Main.Log.Warning("oven: " + e.Message); }
            }
            foreach (KitchenMachine m in All.ToList())
            {
                try { ShowEffect(m); }
                catch (Exception e) { Main.Log.Warning("kitchen " + m.Kind + " look: " + e.Message); }
            }
        }

        static bool Alive(NetworkEntity e) { return e != null && !e.IsBeingDestroyed; }

        // Server: the bowl's water shows while there's water in it, the oven's fire while it bakes.
        static void ShowEffect(KitchenMachine m)
        {
            uint hash = m.Kind == "bowl" ? Ids.KitchenWater : 0;
            if (hash == 0 || FarmPrefabs.Get(hash) == null) return;
            bool want = m.House != null && m.WaterUntil > Time.realtimeSinceStartup;
            if (want == Alive(m.Effect)) return;
            if (!want) { PlotStore.DestroyEntity(m.Effect); m.Effect = null; return; }
            Transform h = m.House.transform;
            Vector3 spot = m.Kind == "bowl" ? KitchenHouseLayout.BowlAt : KitchenHouseLayout.OvenAt;
            m.Effect = PlotStore.Spawn(hash, h.TransformPoint(spot), h.rotation);
        }

        // Finds each house's parts at its spots (a part within 0.35 m of its spot, of the right kind).
        static void Link()
        {
            foreach (KitchenHouseMarker gone in Houses.Keys.Where(h => h == null || !KitchenHouseMarker.Live.Contains(h)).ToList())
            {
                foreach (KitchenMachine m in Houses[gone].Values)
                    if (Main.IsServer && Alive(m.Effect)) PlotStore.DestroyEntity(m.Effect);
                Houses.Remove(gone);
            }
            List<KitchenPartMarker> parts = KitchenPartMarker.Live.Where(p => p != null).ToList();
            foreach (KitchenHouseMarker h in KitchenHouseMarker.Live.ToList())
            {
                if (h == null) continue;
                Dictionary<string, KitchenMachine> ms;
                if (!Houses.TryGetValue(h, out ms)) Houses[h] = ms = new Dictionary<string, KitchenMachine>();
                foreach (KitchenSpot s in KitchenHouseLayout.Spots)
                {
                    KitchenMachine m;
                    if (!ms.TryGetValue(s.Machine, out m))
                    {
                        ms[s.Machine] = m = new KitchenMachine { Kind = s.Machine, House = h };
                        m.Turns = new TurnCounter(360f * (s.Machine == "grinder" ? Main.Settings.GrindTurns : Main.Settings.StirTurns));
                    }
                    Vector3 at = h.transform.TransformPoint(s.Pos);
                    KitchenPartMarker part = parts.Where(p => p.Hash == s.Prefab && (p.transform.position - at).sqrMagnitude < 0.35f * 0.35f)
                        .OrderBy(p => (p.transform.position - at).sqrMagnitude).FirstOrDefault();
                    if (part == null) continue;
                    if (s.Role == "hearth") { m.Heat = part.GetComponentInChildren<Alta.Heat.HeatArea>(true); continue; }
                    if (s.Role == "crank")
                    {
                        Crank c = part.GetComponentInChildren<Crank>(true);
                        if (c != null && m.Handle != c) { m.Handle = c; HookCrank(m, c); }
                        continue;
                    }
                    PickupDock d = part.GetComponentInChildren<PickupDock>(true);
                    if (d == null) continue;
                    m.Docks[s.Role] = d;
                    if (Filtered.Add(d)) HookDock(m, s.Role, d);
                }
            }
        }

        static void HookCrank(KitchenMachine m, Crank c)
        {
            if (!Main.IsServer || !Hooked.Add(c)) return;
            float len = Traverse.Create(c).Field("lengthPerRevolution").GetValue<float>();
            if (len <= 0) len = 1f;
            c.DeltaProvided += delta => { try { Turn(m, delta * 360f / len); } catch (Exception e) { Main.Log.Warning("crank: " + e.Message); } };
        }

        // Slots only take what their machine can use, one kind of item each, up to a batch.
        static void HookDock(KitchenMachine m, string role, PickupDock d)
        {
            d.DockFilter += delegate (Interactor interactor, Pickup pickup, ref bool result)
            {
                if (!result || pickup == null) return;
                // Outputs are filled by the machine (no interactor); players only take things out of them.
                if (role == "out") { if (interactor != null) result = false; return; }
                // The oven takes any food (it cooks whatever is on its hearth); its fuel slot keeps the smelter's rules.
                if (role == "fuel" || m.Kind == "oven") return;
                string name = ItemName(pickup);
                if (name == null || Main.Kitchen == null) { result = false; return; }
                bool usable = m.Kind == "bowl" ? Main.Kitchen.Uses("bowl", name) : Main.Kitchen.Single(m.Kind, name) != null || (m.Kind == "grinder" && Main.Crops.ByGrind(name) != null);
                string have = DockedName(d);
                result = usable && (have == null || have == name) && d.QuantityStored < Holds(pickup.Item);
            };
        }

        // ---- oven ----

        // Server, every second: while the oven's fire burns, what sits in its slots is in its heat (an item in a slot
        // has its own heat point switched off, so the fire's heat area wouldn't find it). The game doesn't cook
        // things in slots, so the oven does: as long as the game would take at that heat (its own cooking times),
        // then the game's own swap to the cooked version. Nothing burns in the oven (it isn't that hot).
        static readonly System.Reflection.MethodInfo SpawnCooked = typeof(Alta.Cooking.Cookable).GetMethod("SpawnCookedVersion", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

        static void OvenHeat(KitchenMachine m)
        {
            var cooking = new Dictionary<Alta.Cooking.Cookable, float>();
            var want = new HashSet<Alta.Heat.HeatPoint>();
            if (m.Heat != null && m.Heat.IsActive)
                foreach (string role in new[] { "in1" })
                {
                    PickupDock d = m.Dock(role);
                    Pickup p = d != null && d.QuantityStored > 0 ? d.DockedPickup : null;
                    if (p == null) continue;
                    foreach (Alta.Heat.HeatPoint hp in p.GetComponentsInChildren<Alta.Heat.HeatPoint>(true)) want.Add(hp);
                    foreach (Alta.Cooking.Cookable c in p.GetComponentsInChildren<Alta.Cooking.Cookable>(true))
                    {
                        if (!c.IsCookable) continue;
                        // Cooked food whose next stage is burnt stays warm instead.
                        NetworkPrefab next = Traverse.Create(c).Field("cookedVersion").GetValue<NetworkPrefab>();
                        if (next != null && next.name.IndexOf("Burnt", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                        float t = c.CurrentTemperature, done;
                        m.Cooking.TryGetValue(c, out done);
                        var temps = Traverse.Create(c);
                        if (t >= c.OptimalCookingTemperature) done += KitchenRules.OvenStep(temps.Property("OptimalCookingDuration").GetValue<float>());
                        else if (t > c.WeakCookingTemperature) done += KitchenRules.OvenStep(temps.Property("WeakCookingDuration").GetValue<float>());
                        if (done < 1f) { cooking[c] = done; continue; }
                        // 5 bake at a time. With more in the slot, 5 come off it and 5 cooked ones go into an output;
                        // the rest start their own bake.
                        int count = Math.Max(1, d.QuantityStored);
                        int bake = KitchenRules.OvenBake(count);
                        if (count > bake)
                        {
                            if (next == null) continue;
                            PickupDock into = new[] { m.Dock("out"), m.Dock("out2") }.FirstOrDefault(o => o != null && !o.Entity.IsBeingDestroyed && (o.QuantityStored == 0 || (o.DockedPickup != null && o.DockedPickup.Entity != null && o.DockedPickup.Entity.Prefab != null && o.DockedPickup.Entity.Prefab.Hash == next.Hash)));
                            if (into == null) { cooking[c] = done; continue; } // outputs hold something else: it waits
                            d.DestroyAmount(bake);
                            if (into.QuantityStored > 0) into.QuantityStored += bake;
                            else SpawnHelper.SpawnDocked(next.Hash, bake, SpawnData.DontGenerate, into);
                            Main.Log.Msg("kitchen oven: cooked " + bake + " " + p.name + ", " + (count - bake) + " to go");
                            m.Last = "cooked " + bake + " " + p.name;
                            continue;
                        }
                        // The last 5 or fewer cook together: the game swaps the one item it sees (the slot shows one
                        // for the lot) and the slot's count would be lost with it, so the cooked one goes in as that many.
                        Main.Log.Msg("kitchen oven: cooked " + count + " " + p.name);
                        m.Last = "cooked " + count + " " + p.name;
                        // The cooked batch goes into the output slot (the game drops it where the raw one was); if that
                        // has something else in it or is full, the other output, else back into the input slot.
                        PickupDock slot = d, output = m.Dock("out"), output2 = m.Dock("out2");
                        Alta.Networking.NetworkEntityHandler back = null;
                        back = e =>
                        {
                            c.SwappedToCookedVersion -= back;
                            Pickup cooked = e != null ? e.GetComponent<Pickup>() : null;
                            if (cooked == null) return;
                            try
                            {
                                if (slot != null && slot.DockedPickup == null && slot.QuantityStored != 0) slot.QuantityStored = 0;
                                if (output != null && !output.Entity.IsBeingDestroyed && cooked.DockInto(null, output, count, true) == PickupDock.AllowedResult.Ok) return;
                                if (output2 != null && !output2.Entity.IsBeingDestroyed && cooked.DockInto(null, output2, count, true) == PickupDock.AllowedResult.Ok) return;
                                if (slot != null && !slot.Entity.IsBeingDestroyed) cooked.DockInto(null, slot, count, true);
                            }
                            catch (Exception ex) { Main.Log.Warning("oven: couldn't put it in a slot: " + ex.Message); }
                        };
                        c.SwappedToCookedVersion += back;
                        SpawnCooked.Invoke(c, null);
                    }
                }
            m.Cooking = cooking;
            foreach (Alta.Heat.HeatPoint hp in m.Heated.Where(h => h != null && !want.Contains(h)))
                if (m.Heat != null) m.Heat.DeregisterHeatPointExternal(hp);
            foreach (Alta.Heat.HeatPoint hp in want.Where(h => !m.Heated.Contains(h)))
                m.Heat.RegisterHeatPointExternal(hp);
            m.Heated = want;
        }

        // ---- crank ----

        public static string Turn(KitchenMachine m, float degrees)
        {
            if (m == null || !m.Turns.Add(degrees)) return "turning (" + (m != null ? m.Turns.Progress.ToString("F0") : "?") + " degrees)";
            m.Last = m.Kind == "grinder" ? Grind(m) : m.Kind == "bowl" ? Stir(m) : "nothing";
            Main.Log.Msg("kitchen " + m.Kind + ": " + m.Last);
            return m.Last;
        }

        // How many of an item a kitchen slot or tray holds (3 hand stacks of it).
        static int Holds(Item item) { return KitchenRules.SlotHolds(item != null && item.IsStackable ? item.DockedStackSize : 1); }

        static int Holds(string itemName)
        {
            NetworkPrefab p = itemName != null ? (FarmPrefabs.Named(itemName) ?? Compat.FindPrefab(itemName)) : null;
            Pickup pk = p != null ? p.GetComponent<Pickup>() : null;
            return Holds(pk != null ? pk.Item : null);
        }

        static string Grind(KitchenMachine m)
        {
            PickupDock inD = m.Dock("in1"), outD = m.Dock("out");
            if (inD == null || outD == null) return "the grinding wheel isn't complete";
            string name = DockedName(inD);
            KitchenRecipe r = name != null ? Main.Kitchen.Single("grinder", name) : null;
            // The smallest whole form of a plant (a half, a piece, a berry) grinds into its seeds, one each.
            CropDef seeds = r == null && name != null ? Main.Crops.ByGrind(name) : null;
            if (r == null && seeds == null) return "nothing to grind";
            string product = r != null ? r.Makes : Ids.SeedName(seeds);
            // One recipe a turn (a recipe's worth of the grain into its flour, or one plant piece into one seed); the
            // slot holds plenty to work through.
            int need = r != null && r.Needs.Count > 0 ? Math.Max(1, r.Needs.First().Value) : 1;
            int makes = r != null ? r.Count : KitchenRules.SeedsFromGrinding(1);
            int take, made;
            if (!KitchenRules.GrindOnce(name, inD.QuantityStored, DockedName(outD), outD.QuantityStored, product, need, makes, Holds(product) * 3, out take, out made))
                return inD.QuantityStored < need ? "not enough " + name + " to grind" : "take the " + DockedName(outD) + " out first";
            inD.DestroyAmount(take);
            Put(outD, product, made);
            return "ground " + take + " " + name + " into " + made + " " + product + " (" + inD.QuantityStored + " left)";
        }

        static string Stir(KitchenMachine m)
        {
            PickupDock outD = m.Dock("out");
            var ins = new[] { "in1", "in2", "in3" }.Select(m.Dock).Where(d => d != null).ToList();
            if (outD == null || ins.Count == 0) return "the mixing bowl isn't complete";
            var contents = ins.Where(d => DockedName(d) != null).Select(d => new KeyValuePair<string, int>(DockedName(d), d.QuantityStored)).ToList();
            bool water = m.WaterUntil > Time.realtimeSinceStartup;
            List<KeyValuePair<string, int>> take;
            KitchenRecipe r = Main.Kitchen.MatchBowl(contents, water, out take);
            if (r == null) return "the bowl's mix (" + string.Join(", ", contents.Select(c => c.Value + " " + c.Key).ToArray()) + ") doesn't make anything" + (water ? "" : " (no water in it)");
            string have = DockedName(outD);
            if (have != null && (have != r.Makes || outD.QuantityStored + r.Count > Holds(r.Makes) * 3)) return "take the " + have + " out first";
            foreach (var t in take)
            {
                int left = t.Value;
                foreach (PickupDock d in ins)
                {
                    if (left <= 0) break;
                    if (DockedName(d) != t.Key) continue;
                    int n = Math.Min(left, d.QuantityStored);
                    d.DestroyAmount(n);
                    left -= n;
                }
            }
            if (r.Water) m.WaterUntil = 0;
            Put(outD, r.Makes, r.Count);
            return "mixed " + r.Makes;
        }

        // ---- bowl water ----

        // Water poured into the mixing bowl (Watering calls this for every pouring container).
        // The mixing bowl a container's lip is over (null: none).
        public static KitchenMachine BowlAt(Vector3 lip)
        {
            foreach (KitchenMachine m in All.Where(x => x.Kind == "bowl" && x.House != null))
            {
                Vector3 l = m.House.transform.InverseTransformPoint(lip) - KitchenHouseLayout.BowlCenter;
                if (new Vector2(l.x, l.z).magnitude > 0.35f || l.y < -0.1f || l.y > 1.5f) continue;
                return m;
            }
            return null;
        }

        // A whole sip of water went into the bowl.
        public static void FillBowl(KitchenMachine m)
        {
            bool was = m.WaterUntil > Time.realtimeSinceStartup;
            m.WaterUntil = Time.realtimeSinceStartup + Main.Settings.BowlWaterMinutes * 60;
            if (!was) Main.Log.Msg("kitchen: water in the mixing bowl");
        }

        // ---- docks ----

        public static string DockedName(PickupDock d)
        {
            if (d == null || d.QuantityStored <= 0 || d.DockedPickup == null) return null;
            return ItemName(d.DockedPickup);
        }

        static string ItemName(Pickup p)
        {
            NetworkEntity e = p != null ? p.GetComponent<NetworkEntity>() : null;
            return e != null ? Compat.PrefabName(e) : null;
        }

        static void Put(PickupDock d, string item, int count)
        {
            if (count <= 0) return;
            if (d.QuantityStored > 0) { d.QuantityStored += count; return; }
            CropDef seedOf = Main.Crops.All.FirstOrDefault(c => string.Equals(Ids.SeedName(c), item, StringComparison.OrdinalIgnoreCase));
            NetworkPrefab p = seedOf != null ? FarmPrefabs.Get(seedOf.SeedHash) : (FarmPrefabs.Named(item) ?? Compat.FindPrefab(item));
            if (p == null) { Main.Log.Warning("kitchen: no '" + item + "' to make"); return; }
            SpawnHelper.SpawnDocked(p.Hash, count, SpawnData.DontGenerate, d);
        }
    }
}

namespace CheetosFarming
{
    // A dock that loads cuts its stack to 1 when the item type isn't stackable. The kitchen's slots hold batches (up
    // to 5; the oven's whole batch), so for them the saved count is put back after the load.
    static class KitchenDockLoad
    {
        public static readonly Dictionary<PickupDock, int> Saved = new Dictionary<PickupDock, int>();
        public static bool Mine(PickupDock d) { return d != null && d.GetComponentInParent<KitchenPartMarker>() != null; }

        public static void Restore(PickupDock d)
        {
            int q;
            if (d == null || !Saved.TryGetValue(d, out q)) return;
            if (d.QuantityStored != q && d.DockedPickup != null) d.QuantityStored = q;
        }
    }

    [HarmonyPatch]
    static class KitchenDockLoadRemember
    {
        static System.Reflection.MethodBase TargetMethod()
        {
            return AccessTools.GetDeclaredMethods(typeof(PickupDock)).First(m => m.Name.EndsWith(".Load") && m.GetParameters().Length == 2 && m.GetParameters()[0].ParameterType.Name == "PickupDockSaveData");
        }

        static void Prefix(PickupDock __instance, object data)
        {
            try
            {
                if (!KitchenDockLoad.Mine(__instance)) return;
                int q = Traverse.Create(data).Field("quantity").GetValue<int>();
                if (q > 1) KitchenDockLoad.Saved[__instance] = KitchenRules.SavedCount(q, OvenDockStacking.Settings.Contains(__instance.Settings));
            }
            catch (Exception e) { Main.Log.Warning("kitchen slot load: " + e.Message); }
        }

        static void Postfix(PickupDock __instance) { KitchenDockLoad.Restore(__instance); }
    }

    [HarmonyPatch(typeof(PickupDock), "LoadDockPickup")]
    static class KitchenDockLoadPickup
    {
        static void Postfix(PickupDock __instance) { KitchenDockLoad.Restore(__instance); }
    }

    [HarmonyPatch]
    static class KitchenDockLoadSetup
    {
        static System.Reflection.MethodBase TargetMethod()
        {
            return AccessTools.GetDeclaredMethods(typeof(PickupDock)).First(m => m.Name.EndsWith("LoadSetup") && m.GetParameters().Length == 0);
        }

        static void Postfix(PickupDock __instance) { KitchenDockLoad.Restore(__instance); }
    }
}
