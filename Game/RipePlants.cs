using System;
using System.Linq;
using HarmonyLib;
using Alta.Networking;
using UnityEngine;

namespace CheetosFarming
{
    // Crops that ripen into one of the game's own things standing in the plot (crops.txt ripe =): the big cave
    // mushroom becomes the mines' Large Cave Mushroom. It's cut down the same way (a blade's slash breaks it and it
    // falls apart into its halves); its seeds drop with them and the crop grows again (Harvest.OnRipeCut).
    public static partial class FarmPrefabs
    {
        // The copy for one ripe = prefab (only the big cave mushroom's so far), or 0.
        public static uint RipeLook(CropDef d)
        {
            if (d == null || d.RipePrefab == null) return 0;
            return d.RipePrefab == Ids.BigCaveMushroomRipeBase && Made.ContainsKey(Ids.BigCaveMushroomRipe) ? Ids.BigCaveMushroomRipe : 0;
        }

        static void RipePrefabs()
        {
            if (!Free(Ids.BigCaveMushroomRipe, Ids.BigCaveMushroomRipeName)) return;
            NetworkPrefab src = Compat.FindPrefab(Ids.BigCaveMushroomRipeBase);
            if (src == null) { Main.Log.Error("no '" + Ids.BigCaveMushroomRipeBase + "', so the big cave mushroom ripens as a clump"); return; }
            NetworkPrefab t = Clone(src, Ids.BigCaveMushroomRipeName, Ids.BigCaveMushroomRipe);
            t.gameObject.AddComponent<RipeMarker>();
            Publish(Ids.BigCaveMushroomRipe, t, Ids.BigCaveMushroomRipeBase);
        }
    }

    // On a ripe plant standing in a plot: tells the server when it's cut down.
    public sealed class RipeMarker : MonoBehaviour
    {
        HealthObject _health;
        bool _hooked;

        void Start()
        {
            if (!Main.IsServer || _hooked) return;
            _health = GetComponent<HealthObject>();
            if (_health == null) return;
            _health.Killed += Cut;
            _hooked = true;
        }

        void OnDestroy()
        {
            if (_hooked && _health != null) _health.Killed -= Cut;
        }

        void Cut(Alta.Impact.DamageData hit)
        {
            try { Harvest.OnRipeCut(GetComponent<NetworkEntity>()); }
            catch (Exception e) { Main.Log.Warning("ripe plant: " + e.Message); }
        }
    }

    // The game's own ripe things found in the world (the mines' Large Cave Mushrooms): cut down, they drop their crop's
    // seeds beside their halves, the way cutting up other produce does. Their halves can't be cut, so this is how the
    // crop is started. Checked as anything dies (the mines' mushrooms load with the world, before the mod is ready to
    // mark them).
    [HarmonyPatch(typeof(HealthObject), "OnKilled")]
    static class WildRipeSeedsPatch
    {
        // The game things crops ripen into (ripe =), by their prefab id, looked up once.
        static System.Collections.Generic.Dictionary<uint, CropDef> _byHash;
        static CropDef ByHash(uint hash)
        {
            if (_byHash == null)
            {
                if (!FarmPrefabs.Done || Main.Crops == null) return null;
                _byHash = new System.Collections.Generic.Dictionary<uint, CropDef>();
                foreach (CropDef c in Main.Crops.All.Where(x => x.RipePrefab != null))
                {
                    NetworkPrefab p = Compat.FindPrefab(c.RipePrefab);
                    if (p != null) _byHash[p.Hash] = c;
                }
            }
            CropDef d;
            return _byHash.TryGetValue(hash, out d) ? d : null;
        }

        static void Postfix(HealthObject __instance)
        {
            try
            {
                if (!Main.IsServer || __instance == null || !Main.Settings.Enabled) return;
                NetworkEntity e = __instance.GetComponent<NetworkEntity>();
                if (e == null || e.Prefab == null || FarmPrefabs.Has(e.Prefab.Hash)) return;
                CropDef d = ByHash(e.Prefab.Hash);
                if (d == null) return;
                int n = Yield.SeedsFromCut(Main.Settings, d);
                Stacks.Spawn(FarmPrefabs.Get(d.SeedHash), n, __instance.transform.position + Vector3.up * 0.4f);
                Harvest.SeedsMade += n;
                Main.Log.Msg("cut down a " + Compat.PrefabName(e) + ": " + n + " " + Ids.SeedName(d));
            }
            catch (Exception ex) { Main.Log.Warning("cut down: " + ex.Message); }
        }
    }
}
