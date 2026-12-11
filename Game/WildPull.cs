using System.Linq;
using Alta.Networking;
using HarmonyLib;
using UnityEngine;

namespace CheetosFarming
{
    // A wild crop is pulled out of the ground like the game's wild carrots: a copy of the game's buried carrot (its
    // dirt mound and pull handle) holding the crop's produce, sunk in the ground. Grabbing the produce and pulling up
    // hands it to the player; the game does the pulling.
    public static partial class FarmPrefabs
    {
        static void WildPulls()
        {
            foreach (CropDef d in Main.BuiltInCrops.All.Where(c => c.SpawnsWild))
            {
                CropDef crop = d;
                Try(Ids.WildPullName(crop), delegate { WildPull(crop); });
            }
        }

        static void WildPull(CropDef d)
        {
            uint hash = Ids.WildPull(Main.BuiltInCrops, d.Id);
            string name = Ids.WildPullName(d);
            if (hash == 0 || !Free(hash, name)) return;
            NetworkPrefab src = Compat.FindPrefab(Ids.WildPullBase);
            NetworkPrefab prod = Named(d.ProducePrefab) ?? Compat.FindPrefab(d.ProducePrefab);
            if (src == null || prod == null) { Main.Log.Error("no '" + Ids.WildPullBase + "' or '" + d.ProducePrefab + "' prefab, so wild " + d.Name + " can't be pulled"); return; }
            NetworkPrefab t = Clone(src, name, hash);
            SpawnBuried sb = t.GetComponent<SpawnBuried>();
            Traverse.Create(sb).Field("spawnDistribution").SetValue(null);
            // A crop harvested as a plant comes up as that plant, its produce on it (seeds when it's picked clean);
            // the others as their produce.
            NetworkPrefab plant = d.Harvest == HarvestKind.Plant ? Get(Ids.MotherPlant(Main.BuiltInCrops, d.Id)) : null;
            Traverse.Create(sb).Field("spawnPrefab").SetValue(plant ?? prod);
            // How far up the produce stands: its centre 3/4 of its half height above the ground, as if it grew there.
            ItemArt art = ArtTable.ForItem(d.ProducePrefab);
            float half = art != null && Models.Has(art.Model) ? Models.U(Models.Bounds(Models.Load(art.Model, ObjFrame.Item)).Size).y * art.Scale / 2f : 0.1f;
            WildPullMarker m = t.gameObject.AddComponent<WildPullMarker>();
            m.Crop = d.Id;
            m.Lift = plant != null ? 0f : half * 0.75f;
            Publish(hash, t, Ids.WildPullBase);
        }
    }

    public sealed class WildPullMarker : MonoBehaviour
    {
        public string Crop;
        public float Lift;
    }

    // The produce stands in the ground at our height (the game reads a buried carrot's offset from its item).
    [HarmonyPatch(typeof(SpawnBuried), "RegisterPickup")]
    static class WildPullPlacePatch
    {
        static void Postfix(SpawnBuried __instance)
        {
            WildPullMarker m = __instance.GetComponent<WildPullMarker>();
            if (m == null) return;
            Interactable item = Traverse.Create(__instance).Field("spawnedItem").GetValue<Interactable>();
            if (item == null) return;
            item.transform.localPosition = Vector3.up * m.Lift;
            item.transform.localRotation = Quaternion.identity;
        }
    }

    // A wild plant comes up with only 1-2 produce on it (the plant itself is the farmed one, which holds more): while
    // a wild pull spawns its plant, the plant's count is cut down.
    [HarmonyPatch(typeof(SpawnBuried), "Spawn")]
    static class WildPullSpawnPatch
    {
        internal static bool Wild;
        static void Prefix(SpawnBuried __instance) { Wild = Main.IsServer && __instance.GetComponent<WildPullMarker>() != null; }
        static void Postfix() { Wild = false; }
    }

    [HarmonyPatch(typeof(PotatoSapling), "EvaluateCount")]
    static class WildPlantCountPatch
    {
        static readonly System.Random Rng = new System.Random();
        static void Postfix(PotatoSapling __instance, ref int __result)
        {
            if (!WildPullSpawnPatch.Wild || __instance.GetComponentInParent<MotherPlantMarker>() == null) return;
            int max = Traverse.Create(__instance).Field("maximum").GetValue<int>();
            __result = WildRules.WildProduce(Rng, System.Math.Max(1, max));
        }
    }

    // Pulled out: the wild crop is gone from the record (the produce is the player's now).
    [HarmonyPatch(typeof(SpawnBuried), "ReleaseSpawned")]
    static class WildPullReleasePatch
    {
        static void Prefix(SpawnBuried __instance)
        {
            if (!Main.IsServer || __instance.GetComponent<WildPullMarker>() == null) return;
            WildCrops.OnPulled(__instance.GetComponent<NetworkEntity>());
        }
    }
}
