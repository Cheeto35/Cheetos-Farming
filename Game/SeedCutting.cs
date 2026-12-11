using System;
using System.Collections.Generic;
using System.Reflection;
using Alta.Impact;
using Alta.Networking;
using HarmonyLib;
using UnityEngine;

namespace CheetosFarming
{
    // Cutting a whole vegetable, fruit or mushroom (the game splits it with ImpactHitTrigger) also drops its seeds.
    [HarmonyPatch(typeof(ImpactHitTrigger), "CheckForValidHit")]
    static class SeedCutPatch
    {
        static readonly FieldInfo MinDamage = AccessTools.Field(typeof(ImpactHitTrigger), "minDamageToDetect");
        static readonly FieldInfo Filter = AccessTools.Field(typeof(ImpactHitTrigger), "impactTypeFilter");
        static readonly HashSet<uint> Done = new HashSet<uint>();

        static void Postfix(ImpactHitTrigger __instance, ImpactHit impact)
        {
            try
            {
                if (!Main.IsServer || !Main.Settings.Enabled || impact == null) return;
                if (impact.HealthDamage < (float)MinDamage.GetValue(__instance)) return;
                ImpactTypeFilter f = Filter.GetValue(__instance) as ImpactTypeFilter;
                if (f != null && !f.IsValid(impact.ImpactType)) return;
                NetworkPrefab root = __instance.GetComponentInParent<NetworkPrefab>();
                CropDef d = root != null && root.Entity != null ? Main.Crops.BySource(Compat.PrefabName(root.Entity)) : null;
                if (d == null || d.CutSeeds > 0) return; // (cut whole into seeds: Cutting.IntoSeeds)
                if (!Done.Add(root.Entity.Identifier)) return; // one cut, one handful of seeds
                if (Done.Count > 1000) Done.Clear();
                Harvest.OnCut(root.Entity);
            }
            catch (Exception e) { Main.Log.Warning("seed cut: " + e.Message); }
        }
    }
}
