using System.Linq;
using Alta.Networking;
using HarmonyLib;
using UnityEngine;

namespace CheetosFarming
{
    // The kitchen's water: a copy of the town well's working part (crank, rope, hook for a bucket, and the water the
    // bucket fills from). A town well's water is 12 m down a shaft; the kitchen well is shallow (its water a little
    // above its foot), so the rope is shortened to match and the deep shaft's swimming water and darkness are left out.
    public static partial class FarmPrefabs
    {
        public const float WellRope = 1.45f;     // the longest the rope pays out (a town well's is ~12 m)
        public const float WellWater = 0.3f;     // the water's height above the well's foot

        static void KitchenWellPrefab()
        {
            if (!Free(Ids.KitchenWell, Ids.KitchenWellName)) return;
            NetworkPrefab src = Compat.FindPrefab(Ids.WellBase);
            if (src == null) { Main.Log.Error("no '" + Ids.WellBase + "' prefab, so the kitchen has no well"); return; }
            NetworkPrefab t = Clone(src, Ids.KitchenWellName, Ids.KitchenWell);
            foreach (string gone in new[] { "Water Triggers", "Darkness Group" })
            {
                Transform g = t.transform.Find(gone);
                if (g != null) UnityEngine.Object.DestroyImmediate(g.gameObject);
            }
            foreach (Transform w in t.GetComponentsInChildren<Transform>(true).Where(x => x.name == "Liquid Trigger" || x.name == "Heat Area"))
                w.localPosition = new Vector3(w.localPosition.x, WellWater, w.localPosition.z);
            foreach (CrankControlledRope rope in t.GetComponentsInChildren<CrankControlledRope>(true))
            {
                var tr = Traverse.Create(rope).Field("lineLength");
                AnimationCurve c = tr.GetValue<AnimationCurve>();
                if (c == null || c.length == 0) continue;
                float max = c.keys.Max(k => k.value);
                if (max <= WellRope) continue;
                float k2 = WellRope / max;
                tr.SetValue(new AnimationCurve(c.keys.Select(k => new Keyframe(k.time, k.value * k2, k.inTangent * k2, k.outTangent * k2)).ToArray()));
                Report.Add(Ids.KitchenWellName + ": rope " + max.ToString("F1") + " m -> " + WellRope + " m");
            }
            Publish(Ids.KitchenWell, t, Ids.WellBase);
        }
    }
}
