using System;
using System.Collections.Generic;
using System.Linq;
using Alta.Alchemy;
using Alta.Networking;
using Alta.StatSystem;
using HarmonyLib;
using UnityEngine;

namespace CheetosFarming
{
    // Fish dishes (FishDishes) give what the Town Fishing mod's whole cooked fish gives when eaten, made stronger. The
    // fish's effects are read from its item when the dish is eaten (that mod's items only exist once it has registered
    // them, after ours), so nothing here needs it: with no such fish, the dish fills like any other dish. Runs on the
    // server, where eating takes effect.
    public static class FishFood
    {
        // Timed bonuses whose length is part of the effect itself (Town Fishing's strength and speed copies), made
        // longer once per effect and boost.
        static readonly Dictionary<string, EffectDefinition> Longer = new Dictionary<string, EffectDefinition>();
        static readonly System.Reflection.MethodInfo Handle = AccessTools.Method(typeof(ConsumptionManager), "HandleConsumptionEffects");

        // The fish item's own eating effects, or null when there's no such item (Town Fishing isn't on the server).
        public static EffectDefinitionApplication[] EffectsOf(string fishItem)
        {
            NetworkPrefab p = fishItem != null ? Compat.FindPrefab(fishItem.Trim()) : null;
            EdibleObject e = p != null ? p.GetComponentInChildren<EdibleObject>(true) : null;
            EffectDefinitionApplication[] fx = e != null ? e.ConsumptionEffects : null;
            return fx != null && fx.Length > 0 ? fx : null;
        }

        // Gives the fish's effects, boost times as strong and as long, the way the game gives a food's effects.
        // Returns what it did (for the log), or null when the fish isn't there.
        public static string Give(ConsumptionManager cm, string fishItem, float boost)
        {
            EffectDefinitionApplication[] fx = EffectsOf(fishItem);
            if (fx == null || cm == null || Handle == null) return null;
            var said = new List<string>();
            List<EffectDefinitionApplication> stronger = Boosted(fx, boost, said);
            Handle.Invoke(cm, new object[] { stronger });
            return fishItem + " x" + boost.ToString("0.##") + ": " + string.Join(", ", said.ToArray());
        }

        public static List<EffectDefinitionApplication> Boosted(IEnumerable<EffectDefinitionApplication> fx, float boost, List<string> said)
        {
            var list = new List<EffectDefinitionApplication>();
            foreach (EffectDefinitionApplication a in fx)
            {
                if (a == null || a.EffectToModify == null) continue;
                int secs = Traverse.Create(a).Field("durationInSeconds").GetValue<int>();
                EffectDefinition eff = LongerOf(a.EffectToModify, boost);
                var b = new EffectDefinitionApplication(eff, FishDishes.Strength(a.StrengthMultiplier, boost), FishDishes.Seconds(secs, boost));
                list.Add(b);
                if (said != null)
                {
                    string n = a.EffectToModify.name;
                    string len = secs > 0 ? " over " + FishDishes.Seconds(secs, boost) + " s" : "";
                    var ind = eff as IndirectStatModifierDefinition;
                    if (ind != null) len += " for " + Traverse.Create(ind).Field("duration").GetValue<uint>() + " s";
                    said.Add(n + " " + a.StrengthMultiplier.ToString("0.###") + " -> " + b.StrengthMultiplier.ToString("0.###") + len);
                }
            }
            return list;
        }

        // A timed stat bonus lasts as long as the effect says, unless its strength already sets how long; then a copy
        // that lasts boost times as long.
        static EffectDefinition LongerOf(EffectDefinition eff, float boost)
        {
            var ind = eff as IndirectStatModifierDefinition;
            if (ind == null || boost == 1f) return eff;
            var tr = Traverse.Create(ind);
            int usage = Convert.ToInt32(tr.Field("strengthAffects").GetValue());
            if ((usage & 1) != 0) return eff;    // strength sets its length: the stronger strength already makes it longer
            uint dur = tr.Field("duration").GetValue<uint>();
            if (dur == 0) return eff;
            string key = eff.GetInstanceID() + "|" + boost.ToString("R");
            EffectDefinition copy;
            if (Longer.TryGetValue(key, out copy) && copy != null) return copy;
            var made = UnityEngine.Object.Instantiate(ind);
            made.name = eff.name;
            UnityEngine.Object.DontDestroyOnLoad(made);
            Traverse.Create(made).Field("duration").SetValue(FishDishes.Seconds(dur, boost));
            Longer[key] = made;
            return made;
        }
    }
}
