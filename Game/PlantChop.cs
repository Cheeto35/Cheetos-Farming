using System;
using System.Linq;
using Alta.Networking;
using HarmonyLib;
using UnityEngine;

namespace CheetosFarming
{
    // An old plant comes out of its plot with an axe, the way the game's saplings and young trees do: each planted spot
    // has a trunk, a copy of the game's young apple tree (its health, wood-cutting impact detector and death) with
    // nothing of the tree shown, only a thin solid trunk at the plant's base. One axe blow fells it, as it does the
    // game's young trees, and the spot is left empty for a new seed.
    public static partial class FarmPrefabs
    {
        const float TrunkRadius = 0.05f, TrunkHeight = 0.45f;

        static void PlantChopPrefab()
        {
            if (!Free(Ids.PlantChop, Ids.PlantChopName)) return;
            NetworkPrefab src = Compat.FindPrefab(Ids.PlantChopBase);
            if (src == null || src.GetComponentInChildren<HealthObject>(true) == null) { Main.Log.Error("no '" + Ids.PlantChopBase + "' with health, so plants in plots can't be cut down"); return; }
            NetworkPrefab t = Clone(src, Ids.PlantChopName, Ids.PlantChop);
            // Nothing of the tree shows (its meshes are emptied, not removed: its death effect fades them).
            foreach (MeshFilter mf in t.GetComponentsInChildren<MeshFilter>(true)) mf.sharedMesh = null;
            foreach (LODGroup l in t.GetComponentsInChildren<LODGroup>(true)) UnityEngine.Object.DestroyImmediate(l);
            // It mustn't cut the pathfinding mesh (each change makes the server redo its pathfinding).
            foreach (Component c in t.GetComponentsInChildren<Component>(true).Where(c => c != null && (c.GetType().Name == "NavmeshCut" || c.GetType().Name == "GraphUpdateScene")).ToList())
                UnityEngine.Object.DestroyImmediate(c);
            // One thin trunk at the plant's base, the only solid part.
            var cols = t.GetComponentsInChildren<Collider>(true).ToList();
            CapsuleCollider trunk = cols.OfType<CapsuleCollider>().FirstOrDefault();
            if (trunk == null) { Main.Log.Error(Ids.PlantChopBase + " has no capsule, so plants in plots can't be cut down"); return; }
            foreach (Collider c in cols) if (c != trunk) UnityEngine.Object.DestroyImmediate(c);
            trunk.transform.SetParent(t.transform, false);
            trunk.transform.localPosition = Vector3.zero;
            trunk.transform.localRotation = Quaternion.identity;
            trunk.transform.localScale = Vector3.one;
            trunk.direction = 1;
            trunk.radius = TrunkRadius;
            trunk.height = TrunkHeight;
            trunk.center = new Vector3(0f, TrunkHeight / 2f, 0f);
            Publish(Ids.PlantChop, t, Ids.PlantChopBase);
        }
    }

    // Server: a plant's trunk felled: its spot is cut down (empty).
    [HarmonyPatch(typeof(HealthObject), "OnKilled")]
    static class PlantChopKilledPatch
    {
        static void Postfix(HealthObject __instance)
        {
            try
            {
                if (!Main.IsServer || __instance == null) return;
                NetworkEntity e = __instance.GetComponentInParent<NetworkEntity>();
                if (e == null || e.Prefab == null || e.Prefab.Hash != Ids.PlantChop) return;
                PlotStore.CutDown(e);
            }
            catch (Exception ex) { Main.Log.Warning("plant cut down: " + ex.Message); }
        }
    }
}
