using System;
using System.Collections.Generic;
using System.Linq;
using Alta.StatSystem;
using HarmonyLib;
using UnityEngine;

namespace CheetosFarming
{
    // On every dish: tells the server who finished eating it, so their effect can start.
    public sealed class DishMarker : MonoBehaviour
    {
        EdibleObject _edible;
        bool _hooked;

        void Start()
        {
            if (!Main.IsServer || _hooked) return;
            _edible = GetComponent<EdibleObject>();
            if (_edible == null) return;
            _edible.FinishedEating.Invoked += Eaten;
            _hooked = true;
        }

        void OnDestroy()
        {
            if (_hooked && _edible != null) _edible.FinishedEating.Invoked -= Eaten;
        }

        void Eaten(EdibleObject e)
        {
            try
            {
                var consumers = Traverse.Create(e).Field("consumers").GetValue() as System.Collections.IDictionary;
                if (consumers == null) return;
                foreach (object k in consumers.Keys)
                {
                    var cm = k as ConsumptionManager;
                    StatManager sm = cm != null ? Traverse.Create(cm).Field("statManager").GetValue() as StatManager : null;
                    if (sm == null) continue;
                    Dishes.Eat(sm, Compat.PrefabName(e.Entity), cm);
                    break;
                }
            }
            catch (Exception ex) { Main.Log.Warning("dish: " + ex.Message); }
        }
    }

    // On a slice of one of our dishes (a bread slice): eating it fills its share of what the dish fills, no buff.
    public sealed class SliceMarker : MonoBehaviour
    {
        public float Share = 1f;
        EdibleObject _edible;
        bool _hooked;

        void Start()
        {
            if (!Main.IsServer || _hooked) return;
            _edible = GetComponent<EdibleObject>();
            if (_edible == null) return;
            _edible.FinishedEating.Invoked += Eaten;
            _hooked = true;
        }

        void OnDestroy()
        {
            if (_hooked && _edible != null) _edible.FinishedEating.Invoked -= Eaten;
        }

        void Eaten(EdibleObject e)
        {
            try
            {
                var consumers = Traverse.Create(e).Field("consumers").GetValue() as System.Collections.IDictionary;
                if (consumers == null) return;
                foreach (object k in consumers.Keys)
                {
                    var cm = k as ConsumptionManager;
                    StatManager sm = cm != null ? Traverse.Create(cm).Field("statManager").GetValue() as StatManager : null;
                    if (sm == null) continue;
                    Main.Log.Msg("ate a slice: " + Dishes.Fill(sm, Share));
                    break;
                }
            }
            catch (Exception ex) { Main.Log.Warning("slice: " + ex.Message); }
        }
    }

    // Dish effects: each dish gives one stat effect for buff_minutes (different dishes stack, the same dish again
    // restarts its timer), and every dish makes hunger drain much more slowly for well_fed_minutes.
    public static class Dishes
    {
        static readonly BuffBook Book = new BuffBook();
        static readonly Dictionary<string, TimedStatModifier> Applied = new Dictionary<string, TimedStatModifier>();
        static readonly Dictionary<string, StatManager> Managers = new Dictionary<string, StatManager>();
        static readonly Dictionary<string, float> LastFullness = new Dictionary<string, float>();
        static readonly Dictionary<string, double> Carry = new Dictionary<string, double>();
        static float _next;
        public static int Eaten, PointsBack;

        static string Key(StatManager sm) { return sm.GetInstanceID().ToString(); }
        static double Now { get { return Time.realtimeSinceStartup; } }

        public static string Eat(StatManager sm, string dishName, ConsumptionManager eater = null)
        {
            DishDef d = Main.Kitchen != null ? Main.Kitchen.Dish(dishName) : null;
            if (sm == null || d == null) return "not a dish: " + dishName;
            string who = Key(sm);
            Managers[who] = sm;
            bool had = Book.Eat(who, d.Item, Now, Main.Settings.BuffMinutes * 60, Main.Settings.WellFedMinutes * 60);
            string slot = who + "|" + d.Item;
            TimedStatModifier old;
            if (had && Applied.TryGetValue(slot, out old) && old != null)
            {
                try { old.Cancel(); old.Remove(); } catch (Exception e) { Main.Log.Warning("couldn't end the old " + d.Buff + ": " + e.Message); }
            }
            Applied.Remove(slot);
            var said = new List<string>();
            Stat stat;
            if (d.Stat == null) { }
            else if (sm.GetStat(d.Stat, out stat))
            {
                var mod = new StatModifier(stat, d.Value, d.Multiply);
                Applied[slot] = sm.ApplyTimedModifier(mod, (float)(Main.Settings.BuffMinutes * 60));
                said.Add(d.Buff + " (" + d.Stat + (d.Multiply ? " x" : " +") + d.Value + ") for " + Main.Settings.BuffMinutes + " min" + (had ? ", restarted" : ""));
            }
            else said.Add("the player has no '" + d.Stat + "' stat, so no " + d.Buff);
            if (d.Stat2 != null)
            {
                string slot2 = slot + "|2";
                TimedStatModifier old2;
                if (had && Applied.TryGetValue(slot2, out old2) && old2 != null)
                {
                    try { old2.Cancel(); old2.Remove(); } catch (Exception e) { Main.Log.Warning("couldn't end the old " + d.Buff + ": " + e.Message); }
                }
                Applied.Remove(slot2);
                Stat stat2;
                if (sm.GetStat(d.Stat2, out stat2))
                {
                    Applied[slot2] = sm.ApplyTimedModifier(new StatModifier(stat2, d.Value2, d.Multiply2), (float)(Main.Settings.BuffMinutes * 60));
                    said.Add(d.Stat2 + (d.Multiply2 ? " x" : " +") + d.Value2);
                }
                else said.Add("the player has no '" + d.Stat2 + "' stat");
            }
            if (d.Heal > 0) said.Add(Heal(sm, d.Heal));
            // A fish dish (Town Fishing) gives that fish's own effects, stronger, in place of the usual filling; with no
            // such fish on the server it fills like any dish.
            string fish = d.Fish != null ? FishFood.Give(eater, d.Fish, d.Boost) : null;
            if (fish != null) said.Add(fish);
            else
            {
                if (d.Fish != null) said.Add("no " + d.Fish + " on this server (is Town Fishing installed?), so it fills like any dish");
                said.Add(Fill(sm, 1f));
            }
            string result = d.Item + ": " + string.Join("; ", said.ToArray());
            Stat full;
            if (sm.GetStat("fullness", out full)) LastFullness[who] = full.Value;
            Eaten++;
            Main.Log.Msg("ate " + result + "; well fed for " + Main.Settings.WellFedMinutes + " min");
            return result;
        }

        // A dish fills a share of the hunger bar and takes some stomach room (fullness), whatever vanilla food it
        // was copied from (its own eating effects are removed).
        public static string Fill(StatManager sm, float share)
        {
            Stat hunger, full;
            string said = "";
            if (sm.GetStat("hunger", out hunger))
            {
                float before = hunger.Base;
                // The bar runs 0-1 (a cooked potato nourishes 0.2); the stat can go up to its maximum (2).
                hunger.Base = Mathf.Min(hunger.Maximum, hunger.Base + (float)Main.Settings.DishHunger * share);
                said += "hunger " + before.ToString("F2") + " -> " + hunger.Base.ToString("F2");
            }
            if (sm.GetStat("fullness", out full))
            {
                float before = full.Base;
                full.Base = Mathf.Min(full.Maximum, full.Base + (float)Main.Settings.DishFullness * share);
                said += ", fullness " + before.ToString("F0") + " -> " + full.Base.ToString("F0");
            }
            return said;
        }

        // Heals a share of max health at once, the way the game's healing potions add to the health stat.
        static string Heal(StatManager sm, float share)
        {
            Stat health, max;
            if (!sm.GetStat("health", out health)) return "the player has no health stat, so no healing";
            float cap = sm.GetStat("maxhealth", out max) ? max.Value : health.Base;
            float before = health.Base;
            health.Base = Mathf.Min(cap, health.Base + share * cap);
            return "healed " + (health.Base - before).ToString("F2") + " (" + before.ToString("F2") + " -> " + health.Base.ToString("F2") + " of " + cap.ToString("F2") + ")";
        }

        // Once a second: give back a share of the hunger well-fed players lost.
        public static void Update()
        {
            if (Managers.Count == 0) return;
            float t = Time.realtimeSinceStartup;
            if (t < _next) return;
            _next = t + 1f;
            double now = Now;
            foreach (var kv in Managers.ToList())
            {
                StatManager sm = kv.Value;
                if (sm == null) { Forget(kv.Key); continue; }
                if (!Book.WellFed(kv.Key, now)) { if (!Book.Active(kv.Key, now).Any()) Forget(kv.Key); continue; }
                Stat full;
                if (!sm.GetStat("fullness", out full)) continue;
                float last;
                if (!LastFullness.TryGetValue(kv.Key, out last)) last = full.Value;
                if (full.Value < last)
                {
                    double c;
                    Carry.TryGetValue(kv.Key, out c);
                    int back = Hunger.Refund(ref c, last - full.Value, Main.Settings.HungerSlowdown);
                    Carry[kv.Key] = c;
                    if (back > 0)
                    {
                        full.Base = Mathf.Min(full.Base + back, full.Maximum);
                        PointsBack += back;
                    }
                }
                LastFullness[kv.Key] = full.Value;
            }
            Book.Prune(now);
        }

        static void Forget(string who)
        {
            Managers.Remove(who); LastFullness.Remove(who); Carry.Remove(who);
            foreach (string slot in Applied.Keys.Where(s => s.StartsWith(who + "|")).ToList()) Applied.Remove(slot);
        }

        public static string Describe(StatManager sm)
        {
            if (sm == null) return "no player";
            string who = Key(sm);
            double now = Now;
            return "effects: " + string.Join(", ", Book.Active(who, now).ToArray()) + (Book.WellFed(who, now) ? "; well fed for " + (Book.WellFedLeft(who, now) / 60).ToString("0.0") + " min" : "; not well fed");
        }

        public static int Active { get { return Managers.Count; } }
    }
}
