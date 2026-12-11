using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Alta.Inventory;
using Alta.Liquid;
using Alta.Networking;
using HarmonyLib;
using UnityEngine;

namespace CheetosFarming
{
    // The watering can: a copy of the game's wooden bucket (it already fills from water and pours) that holds 3 levels
    // of water and waters 10 plots with them (Watering.cs). Made at the crafting table from metal plates and buckles (ToolRecipes.cs).
    // It looks like the can model (watering_can.obj: body, carrying handle over the top running front to back, a grip
    // at the back, the spout out the front, +z here). The bucket's solid shape, grips, water and pour point are moved
    // to the can's, the same on the server and in players' games.
    public static partial class FarmPrefabs
    {
        const string CanModel = "watering_can.obj";
        // The bucket's body (0.36 m to the rim, about 0.2 m round) squeezed to the can's (0.30 m, 0.14-0.16 m round).
        static readonly Vector3 CanSqueeze = new Vector3(0.8f, 0.83f, 0.8f);
        // Where the can is held and pours, from the model.
        // Its carrying handle and back grip, from the model (solid, so it can be grabbed there).
        static readonly Vector3 CanHandle = new Vector3(0f, 0.37f, -0.008f), CanGrip = new Vector3(0f, 0.21f, -0.205f);
        // The water leaves at the rose, but only once the can is tipped: the lip is the rose at the rim's height.
        static readonly Vector3 CanLip = new Vector3(0f, 0.30f, 0.40f);
        const float CanLipRadius = 0.03f;
        // The game's tip measure is minus the cosine of the tilt: 75 degrees.
        static readonly float CanTipThreshold = -Mathf.Cos(75f * Mathf.Deg2Rad);

        static Transform Child(NetworkPrefab t, string name)
        {
            return t.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == name);
        }

        // The can's solid shape and handling (server and players' games alike).
        static void CanShape(NetworkPrefab t)
        {
            Transform shape = Child(t, "Primitive Collision"), liquid = Child(t, "Liquid"), pour = Child(t, "Pouring Particles Parent");
            if (shape != null) shape.localScale = CanSqueeze;
            if (liquid != null)
            {
                liquid.localScale = CanSqueeze;
                liquid.localPosition = Vector3.Scale(liquid.localPosition, CanSqueeze);
                FitWater(t, liquid);
            }
            // The bucket's side handles and bail aren't on the can.
            Transform handles = Child(t, "Handles Meshes");
            if (handles != null)
                foreach (Collider c in handles.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            var solid = new GameObject("Watering Can Solid");
            solid.transform.SetParent(t.transform, false);
            SolidBox(solid.transform, "Handle", CanHandle, new Vector3(0.03f, 0.03f, 0.19f));
            SolidBox(solid.transform, "Grip", CanGrip, new Vector3(0.025f, 0.15f, 0.03f));
            // The spout: from low on the front up to the rose.
            var spout = SolidBox(solid.transform, "Spout", new Vector3(0f, 0.17f, 0.29f), new Vector3(0.04f, 0.04f, 0.27f));
            spout.transform.localRotation = Quaternion.Euler(-20f, 0f, 0f);
            SolidBox(solid.transform, "Rose", new Vector3(0f, 0.21f, 0.42f), new Vector3(0.09f, 0.09f, 0.03f));
            Transform tight = Child(t, "Tight Grip");
            if (tight != null) tight.localPosition = CanHandle;
            if (pour != null) pour.localPosition = CanLip;
            foreach (PourableContainer pc in t.GetComponentsInChildren<PourableContainer>(true))
                Traverse.Create(pc).Field("containerLipRadius").SetValue(CanLipRadius);
            Pickup pk = t.GetComponent<Pickup>();
            if (pk == null) return;
            Traverse.Create(pk).Field("childrenColliders").SetValue(t.GetComponentsInChildren<Collider>(true).Where(c => c.enabled).ToArray());
            // Held in one hand (the bucket needs two), only by its carrying handle and its back grip: wherever it's
            // grabbed, the hand goes to the nearer of the two and slides along it, like a tool's handle.
            Traverse.Create(pk).Field("minHandsToPickup").SetValue(1);
            Traverse.Create(pk).Field("isCumbersome").SetValue(false);
            GrabPoint[] holds = CanHolds();
            if (holds != null) { Traverse.Create(pk).Field("grabPoints").SetValue(holds); Traverse.Create(pk).Field("grabPointsScale").SetValue(1f); }
            else
            {
                Report.Add("watering can: no tool handle grip to copy, so it's held anywhere");
                var points = Traverse.Create(pk).Field("grabPoints").GetValue() as System.Array;
                if (points != null) Traverse.Create(pk).Field("grabPoints").SetValue(System.Array.CreateInstance(points.GetType().GetElementType(), 0));
            }
            // It pours once tipped 75 degrees, however full (the bucket needs tipping right over when it's full).
            foreach (Alta.Cooking.CookingLiquidVisualTippingPointController tc in t.GetComponentsInChildren<Alta.Cooking.CookingLiquidVisualTippingPointController>(true))
            {
                var tips = new Alta.Cooking.CookingLiquidVisualTippingPointController.TippingSettings[Ids.WateringCanLevels];
                for (int i = 0; i < tips.Length; i++)
                    tips[i] = new Alta.Cooking.CookingLiquidVisualTippingPointController.TippingSettings { TipThreshold = CanTipThreshold, VisualTipLimit = CanTipThreshold + 0.05f };
                Traverse.Create(tc).Field("surfaceTipLimitAtDifferentFullnesses").SetValue(tips);
            }
        }

        // The bucket's water is wider than the can near its top and showed outside its sides: it's narrowed to fit
        // the can (12.6 cm round at the rim). The water's surface is a big circle the game cuts to the body of water
        // (its "Liquid Volume"), so the body of water is what's measured.
        const float CanWaterRadius = 0.12f;
        static void FitWater(NetworkPrefab t, Transform liquid)
        {
            float half = 0f;
            Matrix4x4 toCan = t.transform.worldToLocalMatrix;
            foreach (MeshFilter mf in liquid.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null || mf.name.IndexOf("Volume", System.StringComparison.OrdinalIgnoreCase) < 0) continue;
                Bounds mb = mf.sharedMesh.bounds;
                Matrix4x4 m = toCan * mf.transform.localToWorldMatrix;
                for (int k = 0; k < 8; k++)
                {
                    Vector3 c = mb.center + Vector3.Scale(mb.extents, new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1));
                    Vector3 p = m.MultiplyPoint3x4(c);
                    half = Mathf.Max(half, Mathf.Abs(p.x), Mathf.Abs(p.z));
                }
            }
            if (half <= CanWaterRadius) return; // (the server has no meshes; nothing to fit)
            float f = CanWaterRadius / half;
            liquid.localScale = Vector3.Scale(liquid.localScale, new Vector3(f, 1f, f));
            liquid.localPosition = new Vector3(liquid.localPosition.x * f, liquid.localPosition.y, liquid.localPosition.z * f);
            Report.Add("watering can: water " + half.ToString("F3") + " m round, narrowed to " + CanWaterRadius);
        }

        // The can's handle and back grip as bars the hand slides along (CanBuild.Holds), each a copy of the game's
        // short handle grip.
        static GrabPoint[] CanHolds()
        {
            List<CanHold> holds = CanBuild.Holds();
            var points = new GrabPoint[holds.Count];
            for (int i = 0; i < holds.Count; i++)
            {
                Vector3 from = new Vector3(holds[i].From.X, holds[i].From.Y, holds[i].From.Z), along = new Vector3(holds[i].Along.X, holds[i].Along.Y, holds[i].Along.Z);
                points[i] = BarGrip(from, along, 0f);
                if (points[i] == null) return null;
            }
            return points;
        }

        // A grip the hand slides along, from "from" for "along", turned to it, the palm "offset" out from it.
        internal static GrabPoint BarGrip(Vector3 from, Vector3 along, float offset)
        {
            NetworkPrefab handle = Compat.FindPrefab("Handle Short");
            Pickup hp = handle != null ? handle.GetComponent<Pickup>() : null;
            GrabPoint[] theirs = hp != null ? hp.GrabPoints : null;
            if (theirs == null || theirs.Length == 0) return null;
            var g = (GrabPoint)AccessTools.Method(typeof(object), "MemberwiseClone").Invoke(theirs[0], null);
            var tg = Traverse.Create(g);
            tg.Field("transform").SetValue(null);
            tg.Field("isUsingLocal").SetValue(true);
            tg.Field("rotationMode").SetValue(RotationMode.Pole);
            tg.Field("rotationEuler").SetValue(Vector3.zero);
            tg.Field("poleForward").SetValue(along.sqrMagnitude > 0f ? along.normalized : Vector3.up);
            tg.Field("position").SetValue(from);
            tg.Field("linear").SetValue(along);
            tg.Field("offset").SetValue(offset);
            return g;
        }

        static GameObject SolidBox(Transform parent, string name, Vector3 at, Vector3 size)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = at;
            g.AddComponent<BoxCollider>().size = size;
            return g;
        }

        // Players' games: the can model in place of the bucket's wood and metal (the game's water stays, squeezed
        // into the can with the rest).
        static void CanLook(NetworkPrefab t)
        {
            if (!Models.Has(CanModel) || !Models.Has("watering_can.png")) { Report.Add("watering can: no model, so it looks like the bucket"); return; }
            Transform mesh = Child(t, "Mesh");
            if (mesh != null)
                foreach (Renderer r in mesh.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            LODGroup lod = t.GetComponent<LODGroup>();
            if (lod != null) UnityEngine.Object.DestroyImmediate(lod);
            var holder = new GameObject("Watering Can Look");
            holder.transform.SetParent(t.transform, false);
            // Each part of the can is drawn in the material of the crafting piece it was made from: the bucket's
            // material slots (saved and sent to players by the game) draw our parts instead of the bucket's. The
            // painted can shows until a slot's material arrives.
            var result = t.GetComponent<Alta.Crafting.GenericCraftingResult>();
            PhysicalMaterialPart[] slots = result != null ? Traverse.Create(result).Field("parts").GetValue<PhysicalMaterialPart[]>() : null;
            PhysicalMaterialChannel leather = BagStrapChannel();
            List<CanPart> pieces = CanBuild.Parts();
            Material painted = null;
            for (int i = 0; i < pieces.Count; i++)
            {
                GameObject g;
                string look = CanBuild.LookPart(i);
                if (look != null)
                {
                    g = Models.Show(holder.transform, CanModel, ObjFrame.Item, Models.Part(CanModel, ObjFrame.Item, look), Vector3.zero, Quaternion.identity, Vector3.zero, "watering_can.png");
                    Renderer pr = g != null ? g.GetComponentInChildren<Renderer>(true) : null;
                    if (painted == null && pr != null) painted = pr.sharedMaterial;
                }
                else
                {
                    // The leather straps aren't in the model: their pieces' own shapes, wrapped round the handle and grip.
                    g = new GameObject("can " + pieces[i].Name);
                    g.transform.SetParent(holder.transform, false);
                    g.AddComponent<MeshFilter>().sharedMesh = ToolRecipes.PieceMesh(pieces[i], "farm_can_look_" + pieces[i].Name.Replace(' ', '_'));
                    g.AddComponent<MeshRenderer>().sharedMaterial = painted;
                }
                int slot = CanBuild.ResultSlot(i);
                if (g == null || slots == null || slot < 0 || slot >= slots.Length || slots[slot] == null) continue;
                Traverse.Create(slots[slot]).Field("renderers").SetValue(g.GetComponentsInChildren<Renderer>(true));
                Traverse.Create(slots[slot]).Field("materialChannel").SetValue(pieces[i].Source == "strap" ? leather : PhysicalMaterialChannel.B);
            }
            if (slots == null) Report.Add("watering can: no material slots, so it stays the painted can");
        }

        // The channel a leather strap is drawn with: the bag's handle wrap's (the piece the can's straps copy).
        static PhysicalMaterialChannel BagStrapChannel()
        {
            NetworkPrefab bag = Compat.FindPrefab("Bag");
            PhysicalMaterialPart wrap = bag != null ? bag.GetComponentsInChildren<PhysicalMaterialPart>(true).FirstOrDefault(p => p.name.Contains("handle_wraps")) : null;
            return wrap != null ? Traverse.Create(wrap).Field("materialChannel").GetValue<PhysicalMaterialChannel>() : PhysicalMaterialChannel.A;
        }

        static void WateringCanPrefab()
        {
            if (!Free(Ids.WateringCan, Ids.WateringCanName)) return;
            NetworkPrefab src = Compat.FindPrefab(Ids.WateringCanBase);
            Pickup sp = src != null ? src.GetComponent<Pickup>() : null;
            if (sp == null || sp.Item == null) { Main.Log.Error("no '" + Ids.WateringCanBase + "', so there's no watering can"); return; }
            Item item = Compat.CloneItem(sp.Item, Ids.WateringCan + 100, Ids.WateringCanName, Ids.WateringCan, Report);
            if (item == null) return;
            NetworkPrefab t = Clone(src, Ids.WateringCanName, Ids.WateringCan);
            Compat.SetPickupItem(t.GetComponent<Pickup>(), item);
            // Drawn as the can (its recipe page shows this), not as the bucket it's copied from.
            Alta.Pages.Glyph drawing = GuideBook.Drawing("watering_can");
            if (drawing != null) Traverse.Create(item).Field("glyph").SetValue(drawing);
            int size = Ids.WateringCanLevels;
            foreach (LiquidContainer c in t.GetComponentsInChildren<LiquidContainer>(true))
                Traverse.Create(c).Field("containerSize").SetValue(size);
            CanShape(t);
            if (!Main.IsServer) CanLook(t);
            Publish(Ids.WateringCan, t, Ids.WateringCanBase);
            Report.Add("watering can: " + size + " levels, " + Ids.WateringCanPlots + " plots a fill");
        }
    }
}
