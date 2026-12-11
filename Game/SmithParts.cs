using System;
using System.Collections.Generic;
using System.Linq;
using Alta.Inventory;
using Alta.Networking;
using HarmonyLib;
using UnityEngine;

namespace CheetosFarming
{
    // The Hoe Head and the Pitchfork Head: smithed tool heads, made like every vanilla tool head. A mould in the
    // smelter turns ingots into the head, the head is hammered on the anvil and fitted onto a handle. Both are copies
    // of the vanilla Spade Head, so heating, forging, durability and the handle joint all work as they do for it.
    //   Hoe Head:       a shorter, wider spade blade. It digs, and a dig on flat ground tills a plot.
    //   Pitchfork Head: the Rusty Pitchfork's fork on the Spade Head's socket. It sticks into the ground like a
    //                   spade (that's how it reaches into a plot's soil) but never digs anything up (ForkDigPatch).
    public static partial class FarmPrefabs
    {
        // The new heads' items, by prefab id (Smithing gives each its mould).
        public static readonly Dictionary<uint, Item> HeadItems = new Dictionary<uint, Item>();
        // Players' games: the mesh each head's mould shows, and how it's turned and sized there.
        public static readonly Dictionary<uint, Mesh> HeadGraphic = new Dictionary<uint, Mesh>();
        public static readonly Dictionary<uint, Vector3> HeadGraphicScale = new Dictionary<uint, Vector3>();
        public static readonly Dictionary<uint, Vector3> HeadGraphicRotation = new Dictionary<uint, Vector3>();
        public static readonly Dictionary<uint, Vector3> HeadGraphicPosition = new Dictionary<uint, Vector3>();

        // Hoe head: the blade is 30% wider and 25% shorter than a spade's (visual frame: x across, y along the tool).
        static readonly Vector3 HoeLook = new Vector3(1.3f, 0.75f, 1f);

        // A held tool counts as a hoe or pitchfork if it is the old whole tool or has the new head anywhere on it.
        public static bool IsHoe(NetworkEntity e) { return HasPart(e, Ids.Hoe, Ids.HoeHead); }
        public static bool IsPitchfork(NetworkEntity e) { return HasPart(e, Ids.Pitchfork, Ids.PitchforkHead); }

        public static bool HasHead(NetworkEntity e, uint head)
        {
            if (e == null) return false;
            if (e.Prefab != null && e.Prefab.Hash == head) return true;
            foreach (NetworkEntity c in e.GetComponentsInChildren<NetworkEntity>(true))
                if (c != null && c.Prefab != null && c.Prefab.Hash == head) return true;
            return false;
        }

        static bool HasPart(NetworkEntity e, uint whole, uint head)
        {
            if (e == null) return false;
            if (e.Prefab != null && (e.Prefab.Hash == whole || e.Prefab.Hash == head)) return true;
            foreach (NetworkEntity c in e.GetComponentsInChildren<NetworkEntity>(true))
                if (c != null && c.Prefab != null && c.Prefab.Hash == head) return true;
            return false;
        }

        // True if this behaviour sits on one of these prefabs, or on a part joined under one (a head on a handle).
        public static bool PartOf(Component c, params uint[] hashes)
        {
            if (c == null) return false;
            foreach (NetworkPrefab p in c.GetComponentsInParent<NetworkPrefab>(true))
                if (p != null && Array.IndexOf(hashes, p.Hash) >= 0) return true;
            return false;
        }

        static void Head(uint hash, uint itemHash, string name, bool fork)
        {
            if (!Free(hash, name)) return;
            NetworkPrefab src = Compat.FindPrefab(Ids.HeadBase);
            if (src == null) { Main.Log.Error("no '" + Ids.HeadBase + "' prefab, so there's no " + name); return; }
            Pickup sp = src.GetComponent<Pickup>();
            Item item = sp != null && sp.Item != null ? Compat.CloneItem(sp.Item, itemHash, name, hash, Report) : null;
            if (item == null) return;
            OwnMouldComponent(item);
            NetworkPrefab t = Clone(src, name, hash);
            Compat.SetPickupItem(t.GetComponent<Pickup>(), item);
            if (!fork) { HoeBladeSolid(t); HoeForgeSpots(t); }
            if (!Main.IsServer)
            {
                try
                {
                    if (!ModelHeadLook(t, hash, fork ? "pitchfork_head.obj" : "hoe_head.obj"))
                    {
                        if (fork) ForkLook(t, hash); else HoeLookOn(t, hash);
                    }
                }
                catch (Exception e) { Main.Log.Warning(name + ": look not changed: " + e.Message); }
            }
            HeadItems[hash] = item;
            Publish(hash, t, Ids.HeadBase);
        }

        // The hoe's blade hangs down across the end of its neck (hoe_head.obj turned into the Spade Head's frame), but
        // the Spade Head's solid shape is a flat plate running straight on from the handle, and only that box digs (the
        // game's impact map names it). So the head's own box becomes the blade, the neck gets a plain box of its own,
        // and digging points out of the blade's edge (a swing brings the edge down into the ground; pulling the head
        // back up frees it). Server and players' games alike (the shape must be the same everywhere).
        public static readonly Vector3 HoeBladeCentre = new Vector3(0f, -0.16f, 0.078f), HoeBladeSize = new Vector3(0.32f, 0.27f, 0.075f);
        public static readonly Vector3 HoeNeckCentre = new Vector3(0f, 0f, -0.11f), HoeNeckSize = new Vector3(0.055f, 0.045f, 0.25f);
        // Where the hammer has to land to forge the Hoe Head: the Spade Head's four forging spots lie along its flat
        // plate, which the hoe doesn't have (its blade hangs down from the neck), so hammering the blade missed them
        // all. They're spread over the blade's face instead, two across and two down. Server and players' games alike.
        static void HoeForgeSpots(NetworkPrefab t)
        {
            Alta.Blacksmithing.ForgedPoint[] spots = t.GetComponentsInChildren<Alta.Blacksmithing.ForgedPoint>(true).OrderBy(p => p.name).ToArray();
            if (spots.Length == 0) { Main.Log.Warning("the Hoe Head has no forging spots"); return; }
            float dx = HoeBladeSize.x * 0.25f, dy = HoeBladeSize.y * 0.22f;
            Vector3[] at =
            {
                HoeBladeCentre + new Vector3(-dx, dy, 0f), HoeBladeCentre + new Vector3(-dx, -dy, 0f),
                HoeBladeCentre + new Vector3(dx, dy, 0f), HoeBladeCentre + new Vector3(dx, -dy, 0f),
            };
            for (int i = 0; i < spots.Length; i++)
                spots[i].transform.position = t.transform.TransformPoint(at[i % at.Length]);
            Report.Add("hoe head: " + spots.Length + " forging spots moved onto the blade");
        }

        static void HoeBladeSolid(NetworkPrefab t)
        {
            Transform hc = t.transform.Find("Head Collision");
            if (hc == null) { Main.Log.Warning("the Hoe Head has no 'Head Collision', so its blade isn't solid"); return; }
            BoxCollider digs = MappedBox(t) ?? hc.GetComponent<BoxCollider>();
            if (digs == null) { Main.Log.Warning("the Hoe Head has no solid box, so its blade isn't solid"); return; }
            Report.Add("hoe head: digging box was " + digs.center.ToString("F3") + " size " + digs.size.ToString("F3") + " on '" + digs.name + "'");
            Transform bt = digs.transform;
            digs.center = bt.InverseTransformPoint(t.transform.TransformPoint(HoeBladeCentre));
            digs.size = HoeBladeSize;
            var neck = bt.gameObject.AddComponent<BoxCollider>();
            neck.center = bt.InverseTransformPoint(t.transform.TransformPoint(HoeNeckCentre));
            neck.size = HoeNeckSize;
            Pickup pk = t.GetComponent<Pickup>();
            if (pk != null)
            {
                var tc = Traverse.Create(pk).Field("childrenColliders");
                Collider[] had = tc.GetValue<Collider[]>() ?? new Collider[0];
                if (Array.IndexOf(had, neck) < 0) tc.SetValue(had.Concat(new Collider[] { neck }).ToArray());
            }
            // Digging goes out of the blade's edge (down from the neck), and the head pulls out back up.
            Transform imp = t.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == "Digging Impactor");
            if (imp != null)
            {
                imp.rotation = t.transform.rotation * Quaternion.LookRotation(Vector3.down, Vector3.forward);
                // The spade's digging only counts a blow travelling straight along its digging direction (its values'
                // direction power is 4): players swing a hoe every which way, and none of their strikes counted. The
                // hoe gets its own copy that counts a strike from any direction; only the blade's box can dig, and it
                // still has to travel far enough.
                Component ic = imp.GetComponents<Component>().FirstOrDefault(c => c != null && c.GetType().Name == "Impactor");
                var iv = ic != null ? Traverse.Create(ic).Field("impactorValues") : null;
                ScriptableObject values = iv != null ? iv.GetValue() as ScriptableObject : null;
                if (values != null)
                {
                    ScriptableObject mine = UnityEngine.Object.Instantiate(values);
                    mine.name = "Hoe Head Digging Impactor";
                    UnityEngine.Object.DontDestroyOnLoad(mine);
                    Traverse.Create(mine).Field("directionPower").SetValue(0f);
                    iv.SetValue(mine);
                    Report.Add("hoe head: digging counts a blade strike from any direction (was direction power " + Traverse.Create(values).Field("directionPower").GetValue() + ")");
                }
                else Main.Log.Warning("the Hoe Head's digging impactor has no values, so it digs only straight down");
            }
            else Main.Log.Warning("the Hoe Head has no 'Digging Impactor', so it digs like a spade");
            DiggingImpactor di = t.GetComponent<DiggingImpactor>();
            if (di != null) Traverse.Create(di).Field("pullOutDirection").SetValue(Vector3.up);
        }

        // The box the game's impact map lets dig (the head's first mapped collider).
        static BoxCollider MappedBox(NetworkPrefab t)
        {
            try
            {
                Component map = t.GetComponentsInChildren<Component>(true).FirstOrDefault(c => c != null && c.GetType().Name == "ImpactorMap");
                var elements = map != null ? Traverse.Create(map).Field("elements").GetValue() as Array : null;
                if (elements == null || elements.Length == 0) return null;
                return Traverse.Create(elements.GetValue(0)).Field("collider").GetValue() as BoxCollider;
            }
            catch (Exception e) { Main.Log.Warning("hoe head impact map: " + e.Message); return null; }
        }

        // The cloned item shares the Spade Head's mould component; pressing it in the mould press would make a
        // Spade Head mould. Give it its own (Smithing points it at the head's mould).
        static void OwnMouldComponent(Item item)
        {
            var list = Traverse.Create(item).Field("components").GetValue() as List<ItemComponent>;
            if (list == null) return;
            for (int i = 0; i < list.Count; i++)
            {
                if (!(list[i] is MouldItemComponent)) continue;
                var mine = UnityEngine.Object.Instantiate(list[i]);
                mine.name = item.name + " (MouldItemComponent)";
                UnityEngine.Object.DontDestroyOnLoad(mine);
                Traverse.Create(mine).Field("definition").SetValue(null);
                list[i] = mine;
            }
        }

        // The Spade Head's visual: a child "Spade Head" (turned 90 degrees, holding the LOD and worn meshes) and a
        // "spade_head_damaged_LOD0" child (same turn).
        static List<Transform> VisualNodes(NetworkPrefab t)
        {
            var list = new List<Transform>();
            foreach (Transform ch in t.transform)
                if (ch.name == "Spade Head" || ch.name.StartsWith("spade_head", StringComparison.OrdinalIgnoreCase)) list.Add(ch);
            return list;
        }

        static void HoeLookOn(NetworkPrefab t, uint hash)
        {
            // Only the meshes are resized. The "Spade Head" node also holds the head's segment colliders, and those
            // must stay the server's shape: a dropped head is moved by the player's game, and a squashed collider
            // there let a finished Hoe Head fall through the ground. (Each mesh sits unturned in the node, or turned
            // like it, so resizing it in its own frame looks the same as resizing the node.)
            foreach (MeshFilter mf in t.GetComponentsInChildren<MeshFilter>(true))
                if (mf.name.StartsWith("spade_head", StringComparison.OrdinalIgnoreCase))
                    mf.transform.localScale = Vector3.Scale(mf.transform.localScale, HoeLook);
            MeshFilter lod0 = t.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(m => m.name == "spade_head_LOD0");
            if (lod0 != null) HeadGraphic[hash] = lod0.sharedMesh;
            HeadGraphicScale[hash] = Vector3.Scale(new Vector3(0.5f, 0.5f, 0.5f), HoeLook);
            HeadGraphicRotation[hash] = Vector3.zero;
        }

        // Show the Rusty Pitchfork's fork (its crossbar and four tines) instead of the spade blade. The spade meshes
        // stay (the game's forging colours them) but shrink to nothing; the fork is a separate mesh on the visual
        // node, its crossbar where the spade blade starts.
        static void ForkLook(NetworkPrefab t, uint hash)
        {
            NetworkPrefab rusty = Compat.FindPrefab(Ids.PitchforkBase);
            if (rusty == null) throw new Exception("no " + Ids.PitchforkBase);
            List<MeshFilter> parts = rusty.GetComponentsInChildren<MeshFilter>(true)
                .Where(m => m.sharedMesh != null && m.transform.parent != null && m.transform.parent.name.EndsWith("LOD0_grp")
                    && (m.name.StartsWith("rusty_fork_body") || m.name.StartsWith("rusty_forkSpike"))).ToList();
            if (parts.Count == 0) throw new Exception("no fork meshes");
            Transform frame = parts[0].transform.parent;
            Transform node = VisualNodes(t).FirstOrDefault(v => v.name == "Spade Head");
            MeshFilter spade = t.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(m => m.name == "spade_head_LOD0");
            if (node == null || spade == null || spade.sharedMesh == null) throw new Exception("no spade visual");

            // Fork bounds in the pitchfork's mesh frame (the tines already point along +y, away from the handle).
            Bounds fb = new Bounds();
            bool first = true;
            foreach (MeshFilter p in parts)
            {
                Matrix4x4 m = frame.worldToLocalMatrix * p.transform.localToWorldMatrix;
                Bounds b = p.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 w = m.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)));
                    if (first) { fb = new Bounds(w, Vector3.zero); first = false; } else fb.Encapsulate(w);
                }
            }
            Bounds sb = spade.sharedMesh.bounds;
            Vector3 offset = new Vector3(sb.center.x - fb.center.x, sb.min.y - fb.min.y, sb.center.z - fb.center.z);

            var fork = new GameObject("Pitchfork Fork");
            fork.transform.SetParent(node, false);
            fork.transform.localPosition = offset;
            // The fork keeps the Rusty Pitchfork's own material: the head's metal materials are laid out for the
            // spade's texture and look like glass on the fork.
            MeshFilter bodyPart = parts.FirstOrDefault(p => p.name.StartsWith("rusty_fork_body")) ?? parts[0];
            Renderer from = bodyPart.GetComponent<Renderer>();
            Mesh graphic = null;
            bool joined = parts.All(p => p.sharedMesh.isReadable);
            if (joined)
            {
                var ci = parts.Select(p => new CombineInstance { mesh = p.sharedMesh, transform = frame.worldToLocalMatrix * p.transform.localToWorldMatrix }).ToArray();
                graphic = new Mesh { name = "pitchfork_head" };
                graphic.CombineMeshes(ci, true, true);
                graphic.RecalculateBounds();
                UnityEngine.Object.DontDestroyOnLoad(graphic);
                Piece(fork.transform, graphic, Matrix4x4.identity, from);
            }
            else
                foreach (MeshFilter p in parts) Piece(fork.transform, p.sharedMesh, frame.worldToLocalMatrix * p.transform.localToWorldMatrix, from);

            foreach (Transform v in VisualNodes(t))
                foreach (MeshFilter mf in v.GetComponentsInChildren<MeshFilter>(true))
                    if (mf.name.StartsWith("spade_head", StringComparison.OrdinalIgnoreCase)) mf.transform.localScale = Vector3.one * 0.0001f;

            HeadGraphic[hash] = graphic ?? parts.First(p => p.name.StartsWith("rusty_fork_body")).sharedMesh;
            HeadGraphicScale[hash] = new Vector3(0.5f, 0.5f, 0.5f);
            HeadGraphicRotation[hash] = Vector3.zero;
            // The fork mesh sits about a metre from its own origin (it was cut from a whole pitchfork): centre it.
            Bounds gb = graphic != null ? graphic.bounds : fb;
            HeadGraphicPosition[hash] = -0.5f * gb.center;
            Report.Add("pitchfork head: fork " + (joined ? "joined into one mesh" : "as " + parts.Count + " meshes") + ", moved " + offset.ToString("F3"));
        }

        static void Piece(Transform parent, Mesh mesh, Matrix4x4 m, Renderer from)
        {
            var g = new GameObject(mesh.name);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = m.GetColumn(3);
            g.transform.localRotation = Quaternion.LookRotation(m.GetColumn(2), m.GetColumn(1));
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            g.AddComponent<MeshRenderer>().sharedMaterial = from != null ? from.sharedMaterial : null;
        }
    }

    // The Hoe and Pitchfork heads keep the Spade Head's digging part (the game's impact and crafting code expects it),
    // so they stick into the ground like a spade: that's how a strike or a stab is noticed. Pulling them out digs
    // nothing, so tilling and stabbing never leave holes in the ground or in a plot.
    [HarmonyPatch(typeof(DiggingImpactor), "Dig")]
    static class ForkDigPatch
    {
        static bool Prefix(DiggingImpactor __instance)
        {
            return !FarmPrefabs.PartOf(__instance, Ids.PitchforkHead, Ids.Pitchfork, Ids.HoeHead, Ids.Hoe);
        }
    }

    // A farm tool saved while stuck in the ground would load stuck in place (floating if the ground there changed,
    // and impossible to pull out). It loads loose instead.
    [HarmonyPatch(typeof(DiggingImpactor), "InitializeAsServer")]
    static class FarmToolLoadsLoosePatch
    {
        static readonly System.Reflection.FieldInfo Ratio = AccessTools.Field(typeof(DiggingImpactor), "efficiencyRatio");

        static void Prefix(DiggingImpactor __instance)
        {
            try
            {
                if (__instance == null || !FarmPrefabs.PartOf(__instance, Ids.PitchforkHead, Ids.Pitchfork, Ids.HoeHead, Ids.Hoe)) return;
                if ((float)Ratio.GetValue(__instance) > 0f)
                {
                    Ratio.SetValue(__instance, -1f);
                    Main.Log.Msg("farm tool " + __instance.name + " was saved stuck in the ground; it loads loose");
                }
            }
            catch (Exception e) { Main.Log.Warning("farm tool load: " + e.Message); }
        }
    }

    // The Pitchfork Head needs no hammering: it comes out of the smelter finished and fits a handle straight away.
    // (Its look is the Rusty Pitchfork's fork, which doesn't show the forging colours anyway.)
    [HarmonyPatch]
    static class ForkForgedPatch
    {
        static System.Reflection.MethodBase TargetMethod()
        {
            return AccessTools.Method(typeof(Alta.Blacksmithing.ForgedModel).BaseType, "InitializeAsServer");
        }

        static void Postfix(object __instance)
        {
            try
            {
                var fm = __instance as Alta.Blacksmithing.ForgedModel;
                if (fm == null || fm.IsDone || !FarmPrefabs.PartOf(fm, Ids.PitchforkHead)) return;
                fm.ForceComplete(false);
            }
            catch (Exception e) { Main.Log.Warning("pitchfork head finish: " + e.Message); }
        }
    }
}
