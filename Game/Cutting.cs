using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Alta.Impact;
using Alta.Networking;
using HarmonyLib;
using UnityEngine;

namespace CheetosFarming
{
    // Cutting with a blade, the way the game cuts a vegetable in half (ImpactHitTrigger): what the kitchen's cut rules
    // name (bread, cabbage, whole pieces of meat; kitchen.txt [cut]) comes apart into slices instead. A cabbage still
    // gives its seeds as well (SeedCutting.cs).
    public static class Cutting
    {
        public static int Cut;

        // What the kitchen cuts that the game can't (its halves, the chocolate egg, our own foods made from something
        // that can't be cut) gets the game's cut detection: the whole tomato's impact detector (what a blade's hit
        // lands on) and hit trigger (KitchenCutPatch turns the hit into slices). Server and players' games alike, so
        // the thing's networked parts stay in step (the detector is added after its own).
        public static List<string> MakeCuttable()
        {
            var said = new List<string>();
            if (Main.Kitchen == null) return said;
            NetworkPrefab like = Compat.FindPrefab(CutLike);
            ImpactDetector likeDetector = like != null ? like.GetComponentInChildren<ImpactDetector>(true) : null;
            ImpactHitTrigger likeTrigger = like != null ? like.GetComponentInChildren<ImpactHitTrigger>(true) : null;
            if (likeDetector == null || likeTrigger == null) { said.Add("no '" + CutLike + "' to copy cutting from, so halves can't be cut"); return said; }
            // Plus the produce cut whole into seeds (blueberries: crops.txt cut_seeds).
            IEnumerable<string> seedCuts = Main.BuiltInCrops != null ? Main.BuiltInCrops.All.Where(d => d.CutSeeds > 0).SelectMany(d => d.WildSources) : Enumerable.Empty<string>();
            foreach (string name in Main.Kitchen.Cuts.SelectMany(c => c.Items).Concat(seedCuts).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                NetworkPrefab p = FarmPrefabs.Named(name) ?? Compat.FindPrefab(name);
                if (p == null) { said.Add("cut: no '" + name + "'"); continue; }
                if (p.GetComponentInChildren<ImpactHitTrigger>(true) != null) continue;
                ImpactDetector d = p.GetComponent<ImpactDetector>();
                bool added = d == null;
                if (added)
                {
                    d = p.gameObject.AddComponent<ImpactDetector>();
                    foreach (string f in new[] { "currentSettings", "channels", "isOverridingImpactorEffects", "hardnessLevel" })
                        Traverse.Create(d).Field(f).SetValue(Traverse.Create(likeDetector).Field(f).GetValue());
                    Traverse.Create(d).Field("immunityGroups").SetValue(new List<ImpactImmunityGroup>());
                    Traverse.Create(d).Field("mappedColliders").SetValue(Array.CreateInstance(Traverse.Create(likeDetector).Field("mappedColliders").GetValue().GetType().GetElementType(), 0));
                    Traverse.Create(d).Field("entity").SetValue(p.GetComponent<NetworkEntity>());
                    Traverse.Create(d).Field("detectorCentral").SetValue(p.GetComponent<ImpactDetectorCentral>());
                    AppendBehaviour(p.GetComponent<NetworkEntity>(), d);
                }
                ImpactHitTrigger t = p.gameObject.AddComponent<ImpactHitTrigger>();
                foreach (string f in new[] { "minDamageToDetect", "trigger", "impactTypeFilter" })
                    Traverse.Create(t).Field(f).SetValue(Traverse.Create(likeTrigger).Field(f).GetValue());
                Traverse.Create(t).Field("detector").SetValue(d);
                said.Add("cut: " + name + " can be cut now" + (added ? " (impact detector added)" : ""));
            }
            return said;
        }

        const string CutLike = "Tomato Full Ripe";

        // A networked part added after the prefab was built goes on the end of its entity's list, so every part
        // already there keeps its place.
        static void AppendBehaviour(NetworkEntity e, MonoBehaviour b)
        {
            if (e == null) return;
            var tr = Traverse.Create(e).Field("networkEntityBehaviours");
            var arr = tr.GetValue() as Array;
            Type el = arr != null ? arr.GetType().GetElementType() : typeof(MonoBehaviour);
            int n = arr != null ? arr.Length : 0;
            Array grown = Array.CreateInstance(el, n + 1);
            if (arr != null) Array.Copy(arr, grown, n);
            grown.SetValue(b, n);
            tr.SetValue(grown);
            Traverse.Create(e).Field("hasNetworkBehaviours").SetValue(true);
        }

        // The server: something cut whole into seeds (a blueberry) goes, and its seeds drop where it was.
        public static string IntoSeeds(NetworkEntity whole, CropDef d)
        {
            if (whole == null || whole.IsBeingDestroyed || d == null) return "nothing to cut";
            int n = Yield.SeedsFromCut(Main.Settings, d);
            Vector3 at = whole.transform.position + Vector3.up * 0.05f;
            PlotStore.DestroyEntity(whole);
            Stacks.Spawn(FarmPrefabs.Get(d.SeedHash), n, at);
            Harvest.SeedsMade += n;
            Cut++;
            string msg = "cut " + Compat.PrefabName(whole) + " into " + n + " " + Ids.SeedName(d);
            Main.Log.Msg(msg);
            return msg;
        }

        // The server: the slices, spread a little where the whole thing was, and the whole thing goes.
        public static string Slice(NetworkEntity whole)
        {
            if (whole == null || whole.IsBeingDestroyed || Main.Kitchen == null) return "nothing to cut";
            string name = Compat.PrefabName(whole);
            KitchenCut c = Main.Kitchen.Cut(name);
            if (c == null) return name + " isn't cut by the kitchen";
            NetworkPrefab slice = FarmPrefabs.Named(c.Makes) ?? Compat.FindPrefab(c.Makes);
            if (slice == null) return "no " + c.Makes;
            Vector3 at = whole.transform.position;
            Quaternion turn = Quaternion.Euler(0f, whole.transform.eulerAngles.y, 0f);
            PlotStore.DestroyEntity(whole);
            for (int i = 0; i < c.Count; i++)
            {
                // Side by side along the cut, a little apart, so they fall as slices do.
                Vector3 off = turn * new Vector3((i - (c.Count - 1) / 2f) * 0.045f, 0.03f + 0.012f * i, 0f);
                PlotStore.SpawnItemRot(slice, at + off, turn);
            }
            Cut++;
            string msg = "cut " + name + " into " + c.Count + " " + c.Makes;
            Main.Log.Msg(msg);
            return msg;
        }
    }

    // Runs before the game's own cut (and before SeedCutPatch's postfix, which still drops a cabbage's seeds): a hit
    // on something the kitchen cuts makes slices, and the game's halves never happen.
    [HarmonyPatch(typeof(ImpactHitTrigger), "CheckForValidHit")]
    static class KitchenCutPatch
    {
        static readonly FieldInfo MinDamage = AccessTools.Field(typeof(ImpactHitTrigger), "minDamageToDetect");
        static readonly FieldInfo Filter = AccessTools.Field(typeof(ImpactHitTrigger), "impactTypeFilter");
        static readonly HashSet<uint> Done = new HashSet<uint>();

        [HarmonyPriority(Priority.High)]
        static bool Prefix(ImpactHitTrigger __instance, ImpactHit impact)
        {
            try
            {
                if (!Main.Settings.Enabled || Main.Kitchen == null || impact == null) return true;
                NetworkPrefab root = __instance.GetComponentInParent<NetworkPrefab>();
                if (root == null || root.Entity == null) return true;
                string name = Compat.PrefabName(root.Entity);
                CropDef seedCut = Main.Kitchen.Cut(name) == null ? Main.Crops.BySource(name) : null;
                if (seedCut != null && seedCut.CutSeeds <= 0) seedCut = null;
                if (Main.Kitchen.Cut(name) == null && seedCut == null) return true;
                // Ours from here on: the game's halves never come, on either side.
                if (!Main.IsServer) return false;
                if (impact.HealthDamage < (float)MinDamage.GetValue(__instance)) return false;
                ImpactTypeFilter f = Filter.GetValue(__instance) as ImpactTypeFilter;
                if (f != null && !f.IsValid(impact.ImpactType)) return false;
                if (!Done.Add(root.Entity.Identifier)) return false; // one cut per thing
                if (Done.Count > 1000) Done.Clear();
                if (seedCut != null) Cutting.IntoSeeds(root.Entity, seedCut); else Cutting.Slice(root.Entity);
                return false;
            }
            catch (Exception e) { Main.Log.Warning("kitchen cut: " + e.Message); return true; }
        }
    }
}
