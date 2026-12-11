using System.Linq;
using Alta.Heat;
using Alta.Inventory;
using Alta.Networking;
using HarmonyLib;
using UnityEngine;

namespace CheetosFarming
{
    // The oven's hearth, made from the game's own parts: the smelter's fuel slot (its square bubble and count) and
    // the area in front of it that takes fuel thrown in, and a fire that burns that fuel. It's lit like a campfire,
    // by striking flint at the fire box, shows campfire flames, and while it burns its heat fills the baking space
    // over the hearth ledge: whatever sits there cooks as it would over a fire (raw doughs and pies into their
    // dishes, LinkOvenRecipes). The part's frame is the oven's (house frame with the oven at the origin).
    public static partial class FarmPrefabs
    {
        // Oven frame: the fire box under the dome, its mouth facing -x; the baking space over the hearth ledge. The fuel
        // slot sits in the middle of the fire box's mouth, flush with its iron frame.
        static readonly Vector3 FireBox = new Vector3(-0.2f, 0.45f, 0f), FuelSlotAt = new Vector3(-0.6f, 0.4f, 0f);
        static readonly Vector3 SparkCentre = new Vector3(-0.45f, 0.45f, 0f), SparkSize = new Vector3(0.9f, 0.6f, 0.8f);
        static readonly Vector3 HeatCentre = new Vector3(-0.35f, 1.15f, 0f), HeatSize = new Vector3(0.8f, 0.5f, 1.4f);
        public const float OvenHeat = 190f;   // a raw potato cooks at 180 and starts burning at 200

        static void KitchenHearthPrefab()
        {
            if (!Free(Ids.KitchenHearth, Ids.KitchenHearthName)) return;
            NetworkPrefab smelter = Compat.FindPrefab(Ids.HearthBase), campfire = Compat.FindPrefab(Ids.FlameBase);
            if (smelter == null) { Main.Log.Error("no '" + Ids.HearthBase + "', so the oven has no fire"); return; }
            NetworkPrefab t = Clone(smelter, Ids.KitchenHearthName, Ids.KitchenHearth);
            Transform fireT = t.transform.Find("Fire"), fuelT = t.transform.Find("Dock Fuel"), areaT = t.transform.Find("Fuel Dock Area");
            if (fireT == null || fuelT == null) { Main.Log.Error(Ids.HearthBase + " has no fire or fuel slot, so the oven has no fire"); return; }
            PruneChildren(t, x => x == fireT || x == fuelT || x == areaT);
            KeepOnly(t, c => c.gameObject != t.gameObject || c is NetworkEntity || c is NetworkPrefab);
            foreach (LinearHeatArea l in fireT.GetComponentsInChildren<LinearHeatArea>(true)) UnityEngine.Object.DestroyImmediate(l);

            // The fuel slot at the fire box's mouth, square side out; fuel thrown at the mouth goes into it.
            fuelT.localPosition = FuelSlotAt;
            fuelT.localRotation = Quaternion.Euler(0f, 90f, 0f);
            if (areaT != null)
            {
                areaT.localPosition = FuelSlotAt + new Vector3(-0.05f, 0.15f, 0f);
                areaT.localRotation = Quaternion.identity;
                foreach (BoxCollider b in areaT.GetComponents<BoxCollider>()) { b.center = Vector3.zero; b.size = new Vector3(0.5f, 0.5f, 0.75f); }
            }

            // The fire in the fire box: burns what's in the slot (none: it goes out), lit by flint sparks hitting it.
            fireT.localPosition = FireBox;
            fireT.localRotation = Quaternion.identity;
            Fire fire = fireT.GetComponent<Fire>();
            var tf = Traverse.Create(fire);
            tf.Field("isFuelBased").SetValue(true);
            tf.Field("baseFuel").SetValue(0f);
            tf.Field("fuelDock").SetValue(fuelT.GetComponent<PickupDock>());
            tf.Field("fuelArea").SetValue(null);
            Fire camp = campfire != null ? campfire.GetComponentInChildren<Fire>(true) : null;
            // The campfire's flames and their settings (the smelter's own fire has none, so its flames don't show).
            if (camp != null) { tf.Field("fireEffect").SetValue(Traverse.Create(camp).Field("fireEffect").GetValue()); tf.Field("settings").SetValue(Traverse.Create(camp).Field("settings").GetValue()); }
            // Flint sparks only light what's within 10 cm of where the flints meet: the whole fire box and the fuel at
            // its mouth catch them.
            var spark = fireT.gameObject.AddComponent<BoxCollider>();
            spark.isTrigger = true;
            spark.center = SparkCentre - FireBox;
            spark.size = SparkSize;
            // Its heat fills the baking space (the smelter's is 2000 degrees).
            HeatArea heat = fireT.GetComponent<HeatArea>();
            if (heat != null) Traverse.Create(heat).Field("targetTemperature").SetValue(OvenHeat);
            Transform hc = fireT.Find("Heat Area Collider");
            if (hc != null)
            {
                hc.localPosition = HeatCentre - FireBox;
                hc.localRotation = Quaternion.identity;
                hc.localScale = Vector3.one;
                foreach (BoxCollider b in hc.GetComponents<BoxCollider>()) { b.center = Vector3.zero; b.size = HeatSize; }
            }
            t.gameObject.AddComponent<KitchenPartMarker>();
            FixBehaviours(t);
            Publish(Ids.KitchenHearth, t, Ids.HearthBase + " (fuel and fire)");
        }
    }
}

namespace CheetosFarming
{
    // The oven's fire burns its fuel slot like the game's (one piece at a time, each for its own time), but only
    // takes another piece while there's something on the oven's input slot to cook: the piece burning when the
    // input empties burns out, then the fire goes out. The first piece always burns, so it can be lit to warm up.
    [HarmonyPatch(typeof(Alta.Heat.Fire), "FuelDock")]
    static class OvenFuelPatch
    {
        static readonly System.Reflection.MethodInfo GetFuel = AccessTools.Method(typeof(Alta.Heat.Fire), "GetFuel");
        static readonly System.Reflection.MethodInfo SetProgress = AccessTools.Method(typeof(Alta.Heat.Fire), "SetProgress");
        static readonly System.Reflection.FieldInfo Progress = AccessTools.Field(typeof(Alta.Heat.Fire), "fuelConsumptionProgress");
        static readonly System.Reflection.FieldInfo MaxEfficiency = AccessTools.Field(typeof(Alta.Heat.Fire), "maximumEfficiency");

        static bool Prefix(Alta.Heat.Fire __instance, ref System.Collections.IEnumerator __result)
        {
            KitchenMachine oven = OvenOf(__instance);
            if (oven == null || GetFuel == null || SetProgress == null || Progress == null || MaxEfficiency == null) return true;
            __result = Burn(__instance, oven);
            return false;
        }

        static KitchenMachine OvenOf(Alta.Heat.Fire f)
        {
            Alta.Heat.HeatArea heat = f.GetComponent<Alta.Heat.HeatArea>();
            return heat != null ? KitchenMachines.All.FirstOrDefault(m => m.Kind == "oven" && m.Heat == heat) : null;
        }

        public static bool HasFood(KitchenMachine oven)
        {
            PickupDock input = oven.Dock("in1");
            return input != null && input.QuantityStored > 0;
        }

        static System.Collections.IEnumerator Burn(Alta.Heat.Fire f, KitchenMachine oven)
        {
            PickupDock dock = Traverse.Create(f).Field("fuelDock").GetValue<PickupDock>();
            float max = (float)MaxEfficiency.GetValue(f);
            bool first = true;
            while (dock != null && !dock.Entity.IsBeingDestroyed && dock.QuantityStored > 0 && (first || HasFood(oven)))
            {
                first = false;
                var fuel = GetFuel.Invoke(f, new object[] { dock.DockedPickup }) as Fuel;
                if (fuel == null) break;
                dock.DestroyAmount(1);
                float burn = Mathf.Max(0.1f, fuel.DockedBurnDuration);
                for (float p = 0f; p < 1f; p += Time.deltaTime / burn)
                {
                    Progress.SetValue(f, p);
                    // The fire's state, worked out as the game does (this piece's progress and the pieces waiting).
                    float left = fuel.EfficiencyValue * p + fuel.EfficiencyValue * dock.QuantityStored;
                    SetProgress.Invoke(f, new object[] { 1f - Mathf.Min(max, left) / max });
                    yield return null;
                }
            }
        }
    }
}
