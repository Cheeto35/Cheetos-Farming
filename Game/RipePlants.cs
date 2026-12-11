using System;
using System.Linq;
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
}
