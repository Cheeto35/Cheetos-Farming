using System;
using System.Collections.Generic;
using System.Linq;
using Alta.Inventory;
using Alta.Networking;
using HarmonyLib;
using UnityEngine;

namespace CheetosFarming
{
    // Crops harvested as one plant (harvest = plant), made the way the game makes its wild potatoes:
    //   <Crop> Plant: a copy of the game's Potato Sapling. It grows its produce on itself as it's made (a growth of
    //     one stage, the ripe produce, so the game saves and loads them with it); grab a produce to take it off. The
    //     last one taken breaks the plant, and it drops 1-3 seeds.
    //   Ripe <Crop> Plant: the same plant buried in a plot's spot (a copy of the game's Buried Pullup Potato Sapling):
    //     a ripe crop shows as this, and grabbing the plant and pulling up brings it out of the ground in one piece.
    //     Its produce can't be taken off until it's out of the ground.
    // The plant looks like the crop's growing stage, its produce on top, under it (root crops) or lying round it
    // (pumpkins on their vine); the potato keeps the game's own potato plant, and mushrooms grow on its bare roots.
    // Crops that stay where they grow (harvest = bush) are made the same way, but the plant can't be pulled up or held:
    // a small copy of the game's fruit tree or bush (its fruit hangs where the game's tree grows it), or with no bush
    // the crop's own plant (the pumpkin vine, a mushroom clump) holding its produce as a plant would. The produce is
    // taken off by grabbing it; the last one taken leaves the spot growing its next.
    public static partial class FarmPrefabs
    {
        static void MotherPlants()
        {
            foreach (CropDef d in Main.BuiltInCrops.All.Where(c => c.Harvest == HarvestKind.Plant || c.Harvest == HarvestKind.Bush))
            {
                CropDef crop = d;
                Try(Ids.MotherPlantName(crop), delegate { MotherPlant(crop); });
                // Players' games: the game's onions and garlic carry their own leaves (wild ones are pulled up by
                // them); ours come off a plant that has its leaves, so theirs only show while they're buried wild.
                if (!Main.IsServer && d.Harvest == HarvestKind.Plant)
                    Try(d.Name + " produce", delegate
                    {
                        NetworkPrefab p = Compat.FindPrefab(crop.ProducePrefab);
                        if (p != null && p.GetComponent<ProduceLeaves>() == null) p.gameObject.AddComponent<ProduceLeaves>();
                    });
            }
        }

        static bool _stageLogged;

        static void MotherPlant(CropDef d)
        {
            bool bush = d.Harvest == HarvestKind.Bush;
            uint hash = Ids.MotherPlant(Main.BuiltInCrops, d.Id), pullHash = Ids.PlantPullOf(hash);
            string name = Ids.MotherPlantName(d), pullName = Ids.PlantPullName(d);
            if (hash == 0 || !Free(hash, name) || !Free(pullHash, pullName)) return;
            NetworkPrefab sapling = Compat.FindPrefab(Ids.MotherPlantBase), buried = Compat.FindPrefab(Ids.PlantPullBase);
            NetworkPrefab prod = Named(d.ProducePrefab) ?? Compat.FindPrefab(d.ProducePrefab);
            bool tree = bush && d.BushPrefab != null;   // a bush with no tree stays as its own plant (pumpkin vine, mushrooms)
            NetworkPrefab bushFrom = tree ? Compat.FindPrefab(d.BushPrefab) : null;
            if (sapling == null || buried == null || prod == null || (tree && bushFrom == null)) { Main.Log.Error("no '" + Ids.MotherPlantBase + "', '" + Ids.PlantPullBase + "', '" + d.ProducePrefab + "'" + (tree ? " or '" + d.BushPrefab + "'" : "") + ", so " + d.Name + " has no plant"); return; }
            PotatoSapling ps = sapling.GetComponentInChildren<PotatoSapling>(true);
            GrowthDefinition like = ps != null ? Traverse.Create(ps).Field("growth").GetValue<GrowthDefinition>() : null;
            if (like == null || like.Stages == null || like.Stages.Length == 0) { Main.Log.Error(Ids.MotherPlantBase + " grows no potatoes, so " + d.Name + " has no plant"); return; }

            // The produce: a growth of one stage, the ripe produce, done at once.
            GrowthDefinition growth = UnityEngine.Object.Instantiate(like);
            growth.name = d.Name + " Plant Produce";
            UnityEngine.Object.DontDestroyOnLoad(growth);
            GrowthStage stage = (GrowthStage)AccessTools.Method(typeof(object), "MemberwiseClone").Invoke(like.Stages[like.Stages.Length - 1], null);
            var pipe = (ObjectPipeline)AccessTools.Method(typeof(object), "MemberwiseClone").Invoke(stage.Prefabs, null);
            Traverse.Create(pipe).Field("input").SetValue(prod);
            Traverse.Create(pipe).Field("pipeline").SetValue(new int[0]);
            pipe.Reset();
            var ts = Traverse.Create(stage);
            if (!_stageLogged) { _stageLogged = true; Main.Log.Msg("potato produce stage turns its potatoes " + stage.LocalRotation + " at " + stage.LocalPosition + " (plants use their own spots instead)"); }
            ts.Field("prefabs").SetValue(pipe);
            ts.Field("duration").SetValue(0f);
            ts.Field("survivalRate").SetValue(1f);
            ts.Field("isUsingRadius").SetValue(false);
            // The potato's stage turns its potatoes over (they hang under the plant upside down): ours stand as the
            // spot says.
            ts.Field("localPosition").SetValue(Vector3.zero);
            ts.Field("localRotation").SetValue(Vector3.zero);
            Traverse.Create(growth).Field("stages").SetValue(new[] { stage });
            GuideBook.Registered(growth, hash);

            // The plant.
            Pickup sp = sapling.GetComponent<Pickup>();
            Item item = sp != null && sp.Item != null ? Compat.CloneItem(sp.Item, hash + 100, name, hash, Report) : null;
            if (item == null) return;
            NetworkPrefab t = Clone(sapling, name, hash);
            Compat.SetPickupItem(t.GetComponent<Pickup>(), item);
            PotatoSapling mine = t.GetComponentInChildren<PotatoSapling>(true);
            var tm = Traverse.Create(mine);
            tm.Field("growth").SetValue(growth);
            tm.Field("prefab").SetValue(null);
            int lo = global::CheetosFarming.MotherPlant.CountFor(d.BaseYieldMin, Main.Settings.YieldMultiplier, d.ProduceAt);
            int hi = global::CheetosFarming.MotherPlant.CountFor(d.BaseYieldMax, Main.Settings.YieldMultiplier, d.ProduceAt);
            tm.Field("minimum").SetValue(lo);
            tm.Field("maximum").SetValue(Math.Max(lo, hi));
            float height = PlantHeight(d);
            Vector3[] spotPos;
            Quaternion[] spotRot;
            if (tree) BushSpots(bushFrom, new Vector3(d.BushScale, d.BushHeight, d.BushScale), out spotPos, out spotRot);
            else
            {
                List<V3> spots = global::CheetosFarming.MotherPlant.Spots(d, height);
                spotPos = spots.Select(v => Models.U(v)).ToArray();
                Quaternion turn = Quaternion.Euler(d.ProduceTurn.X, d.ProduceTurn.Y, d.ProduceTurn.Z);
                spotRot = spots.Select((v, i) => Leaning(spotPos[i], global::CheetosFarming.MotherPlant.Lean(d.ProduceAt, v)) * Quaternion.Euler(0f, i * 137.5f, 0f) * turn).ToArray();
            }
            SpawnPositions positions = mine.GetComponent<SpawnPositions>();
            var tp = Traverse.Create(positions);
            tp.Field("transforms").SetValue(new Transform[0]);
            tp.Field("positions").SetValue(spotPos);
            tp.Field("rotations").SetValue(spotRot);
            Pickup tpk = t.GetComponent<Pickup>();
            if (bush)
            {
                // Nothing of the bush itself to take hold of: only its fruit.
                foreach (Collider c in t.GetComponentsInChildren<Collider>(true).ToList()) UnityEngine.Object.DestroyImmediate(c);
                if (tpk != null) Traverse.Create(tpk).Field("childrenColliders").SetValue(new Collider[0]);
            }
            else
            {
                // A stalk to take hold of, up the plant's middle (the potato plant's own solid shape is a small lump
                // at its base).
                var stalk = new GameObject("Stalk");
                stalk.transform.SetParent(t.transform, false);
                var cap = stalk.AddComponent<CapsuleCollider>();
                float sh = d.ProduceAt == ProduceAt.Roots || d.Id.EndsWith("mushroom", StringComparison.Ordinal) ? 0.28f : Mathf.Max(0.3f, height);
                cap.direction = 1; cap.radius = 0.035f; cap.height = sh; cap.center = new Vector3(0f, sh / 2f, 0f);
                if (tpk != null) Traverse.Create(tpk).Field("childrenColliders").SetValue(t.GetComponentsInChildren<Collider>(true).Where(c => !c.isTrigger && c.GetComponentInParent<PotatoSapling>() == null).ToArray());
            }
            if (!Main.IsServer) MotherPlantLook(t, d);
            MotherPlantMarker marker = t.gameObject.AddComponent<MotherPlantMarker>();
            marker.Crop = d.Id; marker.Bush = bush;
            Publish(hash, t, Ids.MotherPlantBase);

            // The same plant in the ground.
            NetworkPrefab b = Clone(buried, pullName, pullHash);
            Traverse.Create(b.GetComponent<SpawnBuried>()).Field("spawnDistribution").SetValue(null);
            Traverse.Create(b.GetComponent<SpawnBuried>()).Field("spawnPrefab").SetValue(t);
            // The potato plant keeps the game's own depth; the others stand on the ground.
            PlantPullMarker pm = b.gameObject.AddComponent<PlantPullMarker>();
            pm.Lift = d.Id == "potato" ? float.NaN : 0f;
            pm.Bush = bush;
            if (bush) foreach (Collider c in b.GetComponentsInChildren<Collider>(true).ToList()) UnityEngine.Object.DestroyImmediate(c);
            Publish(pullHash, b, Ids.PlantPullBase);
        }

        // A produce leaning this many degrees out from the plant's middle (away from its stalk).
        static Quaternion Leaning(Vector3 at, float degrees)
        {
            var flat = new Vector3(at.x, 0f, at.z);
            if (degrees == 0f || flat.sqrMagnitude < 1e-8f) return Quaternion.identity;
            float a = degrees * Mathf.Deg2Rad;
            return Quaternion.FromToRotation(Vector3.up, Vector3.up * Mathf.Cos(a) + flat.normalized * Mathf.Sin(a));
        }

        // Where a small bush holds its fruit: where the game's full-size one grows it, shrunk with it, up to a plant's
        // most produce, picked evenly round the bush.
        static void BushSpots(NetworkPrefab bush, Vector3 k, out Vector3[] pos, out Quaternion[] rot)
        {
            SpawnPositions sp = bush.GetComponentInChildren<SpawnPositions>(true);
            var tp = sp != null ? Traverse.Create(sp) : null;
            Vector3[] all = tp != null ? tp.Field("positions").GetValue<Vector3[]>() : null;
            Quaternion[] rots = tp != null ? tp.Field("rotations").GetValue<Quaternion[]>() : null;
            if (all == null || all.Length == 0)
            {
                List<V3> s = global::CheetosFarming.MotherPlant.Spots(ProduceAt.Top, 0.6f);
                pos = s.Select(v => Models.U(v)).ToArray();
                rot = s.Select(v => Quaternion.identity).ToArray();
                return;
            }
            var order = Enumerable.Range(0, all.Length).OrderBy(i => Mathf.Atan2(all[i].z, all[i].x)).ToList();
            int n = Math.Min(global::CheetosFarming.MotherPlant.Count, order.Count);
            // Spread round the bush; the spots are taken in this order (first the first few), so alternate sides.
            var pick = Enumerable.Range(0, n).Select(i => order[(i * order.Count / n + (i % 2) * order.Count / 2) % order.Count]).Distinct().ToList();
            pos = pick.Select(i => Vector3.Scale(all[i], k)).ToArray();
            rot = pick.Select(i => rots != null && i < rots.Length ? rots[i] : Quaternion.identity).ToArray();
        }

        // How tall the plant stands (its produce sits below its top): the growing stage's model, or a mushroom's
        // clump of roots. The server works it out the same way (from the model file, no meshes needed).
        static float PlantHeight(CropDef d)
        {
            string own = ArtTable.PlantModel(d);
            if (Models.Has(own)) return Models.Bounds(Models.Load(own, ObjFrame.Item)).Max.Y;
            string look = d.StageVisuals.Length > 1 ? d.StageVisuals[1] : null;
            if (look != null && ArtTable.IsModel(look))
            {
                string file = ArtTable.VisualModel(look);
                if (Models.Has(file)) return Models.U(Models.Bounds(Models.Load(file, ObjFrame.Item)).Size).y;
            }
            return 0.18f;
        }

        // Players' games: the plant shows the crop's growing stage instead of the potato's leaves (the potato keeps
        // them; mushrooms keep only the roots), a bush the small copy of its tree, a pumpkin vine the game's grown
        // pumpkin vine.
        static void MotherPlantLook(NetworkPrefab t, CropDef d)
        {
            // The crop's own plant model (leaves, stalk and roots), drawn instead of the potato plant.
            string own = ArtTable.PlantModel(d);
            if ((d.Harvest == HarvestKind.Plant || (d.Harvest == HarvestKind.Bush && d.BushPrefab == null)) && Models.Has(own))
            {
                foreach (Renderer r in t.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
                LODGroup l0 = t.GetComponent<LODGroup>();
                if (l0 != null) UnityEngine.Object.DestroyImmediate(l0);
                var holder0 = new GameObject("Plant Look");
                holder0.transform.SetParent(t.transform, false);
                Models.ShowAll(holder0.transform, own, ObjFrame.Item, Vector3.zero, Quaternion.identity, Vector3.zero);
                return;
            }
            // The potato keeps the game's potato plant; so does the carrot (the game's carrot leaves lie on their side).
            if (d.Id == "potato" || d.Id == "carrot") return;
            bool mushroom = d.Id.EndsWith("mushroom", StringComparison.Ordinal);
            foreach (Renderer r in t.GetComponentsInChildren<Renderer>(true))
            {
                if (mushroom && r.transform.parent != null && r.transform.parent.name.IndexOf("root", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                r.enabled = false;
            }
            LODGroup lod = t.GetComponent<LODGroup>();
            if (lod != null) UnityEngine.Object.DestroyImmediate(lod);
            if (mushroom) return;
            string src = d.BushPrefab ?? (d.ProduceAt == ProduceAt.Ground ? d.StageVisuals[d.StageVisuals.Length - 1] : d.StageVisuals[1]);
            Vector3 k = d.BushPrefab != null ? new Vector3(d.BushScale, d.BushHeight, d.BushScale) : Vector3.one;
            Vector3 k0;
            src = SizedPrefab(src, out k0);
            k = Vector3.Scale(k, k0);
            NetworkPrefab look = ArtTable.IsModel(src) ? Get(Visual(src)) : Compat.FindPrefab(src);
            if (look == null) return;
            var holder = new GameObject("Plant Look");
            holder.transform.SetParent(t.transform, false);
            holder.transform.localScale = k;
            foreach (MeshFilter mf in look.GetComponentsInChildren<MeshFilter>(true))
            {
                MeshRenderer mr = mf.GetComponent<MeshRenderer>();
                if (mr == null || mf.sharedMesh == null || mf.name.Contains("LOD1") || mf.name.Contains("LOD2") || mf.name.IndexOf("Impostor", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                var g = new GameObject(mf.name);
                g.transform.SetParent(holder.transform, false);
                Matrix4x4 m = look.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                g.transform.localPosition = m.MultiplyPoint3x4(Vector3.zero);
                g.transform.localRotation = m.rotation;
                g.transform.localScale = m.lossyScale;
                g.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                g.AddComponent<MeshRenderer>().sharedMaterials = mr.sharedMaterials;
            }
        }
    }

    // On a crop's mother plant (the server spawns seeds when it breaks).
    public sealed class MotherPlantMarker : MonoBehaviour
    {
        public string Crop;
        public bool Bush;
        // Being taken away by the mod (its player walked off, the record dropped it): its produce goes with it, which
        // the game counts as picked clean, but it isn't, so it drops no seeds.
        public bool Clearing;
    }

    // On the buried plant in a plot's spot; Lift = how high the plant stands in it (NaN: as the game puts it).
    public sealed class PlantPullMarker : MonoBehaviour { public float Lift; public bool Bush; }

    // The plant stands in the ground at our height (the game reads a buried plant's depth from its item).
    [HarmonyPatch(typeof(SpawnBuried), "RegisterPickup")]
    static class PlantPullPlacePatch
    {
        static void Postfix(SpawnBuried __instance)
        {
            PlantPullMarker m = __instance.GetComponent<PlantPullMarker>();
            if (m == null || float.IsNaN(m.Lift)) return;
            Interactable item = Traverse.Create(__instance).Field("spawnedItem").GetValue<Interactable>();
            if (item == null) return;
            item.transform.localPosition = Vector3.up * m.Lift;
            item.transform.localRotation = Quaternion.identity;
            // A bush stays where it grows.
            if (m.Bush) { PullPickup pull = __instance.GetComponent<PullPickup>(); if (pull != null) pull.PullDistance = 1000f; }
        }
    }

    // Pulled out of the ground: the plot's spot is harvested (the plant is the player's now).
    [HarmonyPatch(typeof(SpawnBuried), "ReleaseSpawned")]
    static class PlantPullReleasePatch
    {
        static void Prefix(SpawnBuried __instance)
        {
            if (!Main.IsServer || __instance.GetComponent<PlantPullMarker>() == null) return;
            // Out of the ground without a hand pulling it up (dug up): it pops up clear of the soil instead of
            // falling through it.
            Interactable item = Traverse.Create(__instance).Field("spawnedItem").GetValue<Interactable>();
            if (item != null && !item.IsInteractedWith) item.transform.position += Vector3.up * 0.3f;
            if (item != null) PlantSync.Soon(item.GetComponentInChildren<PullPickupGroup>(true));
            try { Harvest.OnPlantPulled(__instance.GetComponent<NetworkEntity>()); }
            catch (Exception e) { Main.Log.Warning("plant pulled: " + e.Message); }
        }
    }

    // The last produce picked off a plant breaks it: it drops its seeds where it was.
    [HarmonyPatch(typeof(DisposablePickup), "DisposeDestroy")]
    static class MotherPlantBreakPatch
    {
        static void Prefix(DisposablePickup __instance)
        {
            if (!Main.IsServer) return;
            MotherPlantMarker m = __instance.GetComponent<MotherPlantMarker>();
            if (m == null || m.Clearing) return;
            // Picked clean while still in the ground (a bush): the spot is harvested (a bush grows its next fruit)
            // and the plant's place in the ground goes too.
            SpawnBuried buried = __instance.GetComponentInParent<SpawnBuried>();
            if (buried != null)
            {
                NetworkEntity pull = buried.GetComponent<NetworkEntity>();
                try { Harvest.OnPlantPulled(pull); Harvest.DestroySoon(pull); }
                catch (Exception e) { Main.Log.Warning("plant picked in the ground: " + e.Message); }
            }
            try { Harvest.OnPlantBroken(m.Crop, __instance.transform.position); }
            catch (Exception e) { Main.Log.Warning("plant broken: " + e.Message); }
        }
    }
}

namespace CheetosFarming
{
    // A crop's plant holds its produce as ordinary items: grabbing one takes it off the plant into the hand (the
    // game's potato plant only lets go of a potato pulled away while the plant is held in the other hand, which
    // players found didn't work). The plant and its produce don't bump into each other (overlapping, they threw the
    // plant around).
    [HarmonyPatch(typeof(PullPickupGroup), "Add")]
    static class MotherPlantAddPatch
    {
        // Players' games are told about each piece as it's added, often before they know the piece exists, so it
        // never got attached there (it stayed where it grew, apart from the plant): the whole list is sent again a few
        // times (PlantSync), and a piece that's already on the plant isn't added twice.
        static bool Prefix(PullPickupGroup __instance, Pickup child)
        {
            if (__instance == null || child == null || __instance.GetComponentInParent<MotherPlantMarker>() == null) return true;
            var held = Traverse.Create(__instance).Field("pickups").GetValue<List<Pickup>>();
            return held == null || !held.Contains(child);
        }

        static readonly System.Reflection.MethodInfo IfHeld = AccessTools.Method(typeof(PullPickupGroup), "IfHeld");
        static readonly System.Reflection.EventInfo Filter = typeof(Interactable).GetEvent("InteractionFilter");

        static void Postfix(PullPickupGroup __instance, Pickup child)
        {
            if (__instance == null || child == null) return;
            MotherPlantMarker m = __instance.GetComponentInParent<MotherPlantMarker>();
            if (m == null) return;
            try
            {
                Interactable group = Traverse.Create(__instance).Field("interactable").GetValue<Interactable>();
                if (group != null) child.ForwardTo.Remove(group);
                if (IfHeld != null && Filter != null) Filter.RemoveEventHandler(child, Delegate.CreateDelegate(Filter.EventHandlerType, __instance, IfHeld));
                // A plant's produce stays on it until it's pulled out of the ground (a bush's fruit can always be
                // taken).
                if (!m.Bush && Filter != null && child.GetComponent<ProduceInGround>() == null)
                {
                    ProduceInGround g = child.gameObject.AddComponent<ProduceInGround>();
                    g.Plant = m;
                    Filter.AddEventHandler(child, Delegate.CreateDelegate(Filter.EventHandlerType, g, ProduceInGround.CheckMethod));
                }
                foreach (Collider a in m.GetComponentsInChildren<Collider>(true))
                {
                    if (a.GetComponentInParent<Pickup>() != m.GetComponent<Pickup>()) continue; // another produce
                    foreach (Collider b in child.GetComponentsInChildren<Collider>(true)) Physics.IgnoreCollision(a, b, true);
                }
                foreach (Pickup other in __instance.GetComponentsInChildren<Pickup>(true))
                    if (other != child)
                        foreach (Collider a in other.GetComponentsInChildren<Collider>(true))
                            foreach (Collider b in child.GetComponentsInChildren<Collider>(true)) Physics.IgnoreCollision(a, b, true);
                if (Main.IsServer)
                {
                    MotherProduce mp = child.GetComponent<MotherProduce>() ?? child.gameObject.AddComponent<MotherProduce>();
                    mp.Hook(__instance, child);
                    PlantSync.Soon(__instance);
                }
            }
            catch (Exception e) { Main.Log.Warning("plant produce: " + e.Message); }
        }
    }

    // Server: sends a plant's whole list of produce to players' games again, 0.5, 2 and 5 s after it last changed.
    public sealed class PlantSync : MonoBehaviour
    {
        PullPickupGroup _group;
        float _start;
        int _sent;
        static readonly float[] At = { 0.5f, 2f, 5f };

        public static void Soon(PullPickupGroup g)
        {
            if (g == null) return;
            PlantSync s = g.GetComponent<PlantSync>() ?? g.gameObject.AddComponent<PlantSync>();
            s._group = g; s._start = Time.realtimeSinceStartup; s._sent = 0; s.enabled = true;
        }

        void Update()
        {
            if (_group == null || _sent >= At.Length) { enabled = false; return; }
            if (Time.realtimeSinceStartup - _start < At[_sent]) return;
            _sent++;
            try
            {
                object sync = Traverse.Create(_group).Field("syncAddAll").GetValue();
                // SendToChunks(params IPlayer[] except), with nobody left out.
                System.Reflection.MethodInfo send = sync == null ? null : sync.GetType().GetMethods().FirstOrDefault(mi => mi.Name == "SendToChunks" && mi.GetParameters().Length == 1 && mi.GetParameters()[0].ParameterType.IsArray);
                if (send != null) send.Invoke(sync, new object[] { Array.CreateInstance(send.GetParameters()[0].ParameterType.GetElementType(), 0) });
            }
            catch (Exception e) { Main.Log.Warning("plant sync: " + e.Message); enabled = false; }
        }
    }

    // Server: on a crop's produce while it's on its plant. Grabbed: it comes off the plant (into the hand).
    public sealed class MotherProduce : MonoBehaviour
    {
        PullPickupGroup _group;
        Pickup _me;
        bool _hooked;

        public void Hook(PullPickupGroup group, Pickup me)
        {
            _group = group; _me = me;
            if (_hooked) return;
            _hooked = true;
            me.InteractionStarted += Grabbed;
        }

        void Grabbed(Interactable i, Interactor who)
        {
            if (_group == null || _me == null) return;
            var held = Traverse.Create(_group).Field("pickups").GetValue<List<Pickup>>();
            if (held == null || !held.Contains(_me)) return;
            MotherPlantMarker m = _group.GetComponentInParent<MotherPlantMarker>();
            if (m != null && !m.Bush && ProduceInGround.Buried(m)) return;
            try { _group.Remove(_me); }
            catch (Exception e) { Main.Log.Warning("plant produce: " + e.Message); }
        }
    }

    // On a plant's produce (both sides): it can't be grabbed while its plant is still in the ground.
    public sealed class ProduceInGround : MonoBehaviour
    {
        public MotherPlantMarker Plant;
        public static readonly System.Reflection.MethodInfo CheckMethod = typeof(ProduceInGround).GetMethod("Check");

        public static bool Buried(MotherPlantMarker plant)
        {
            if (plant == null) return false;
            SpawnBuried b = plant.GetComponentInParent<SpawnBuried>();
            return b != null && b.gameObject != plant.gameObject;
        }

        public void Check(Interactor interactor, Interactable interactable, ref bool result)
        {
            if (result && Plant != null && Buried(Plant) && interactable != null && interactable.transform.IsChildOf(Plant.transform)) result = false;
        }
    }

    // Players' games, on the game's produce that grows its own leaves (onion, garlic): the leaves show only while
    // it's buried in the wild (they're what's pulled); dug up, picked off a plant or loose, it's the bulb and roots.
    public sealed class ProduceLeaves : MonoBehaviour
    {
        float _until;

        // The leaves: built in (garlic, carrot) or spawned with it as their own piece (onion), anywhere under it.
        public static IEnumerable<Transform> Parts(Transform root)
        {
            foreach (Transform t in root)
            {
                if (t.name.IndexOf("Leaves", StringComparison.OrdinalIgnoreCase) >= 0 || t.name.IndexOf("Stalk", StringComparison.OrdinalIgnoreCase) >= 0) { yield return t; continue; }
                foreach (Transform d in Parts(t)) yield return d;
            }
        }

        void OnEnable() { _until = Time.realtimeSinceStartup + 10f; Apply(); }
        void OnTransformParentChanged() { _until = Time.realtimeSinceStartup + 10f; Apply(); }
        void OnTransformChildrenChanged() { _until = Time.realtimeSinceStartup + 10f; Apply(); }

        void Update()
        {
            if (Time.realtimeSinceStartup > _until) return;
            Apply();
        }

        void Apply()
        {
            bool wild = GetComponentInParent<SpawnBuried>() != null && GetComponentInParent<MotherPlantMarker>() == null;
            foreach (Transform t in Parts(transform))
            {
                foreach (Renderer r in t.GetComponentsInChildren<Renderer>(true)) r.enabled = wild;
                foreach (Collider c in t.GetComponentsInChildren<Collider>(true)) c.enabled = wild;
            }
        }
    }
}
