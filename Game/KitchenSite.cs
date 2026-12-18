using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Alta.Inventory;
using Alta.Networking;
using HarmonyLib;
using UnityEngine;

namespace CheetosFarming
{
    // The one town kitchen: where it stands (kitchen-place.txt), keeping exactly one house with all its parts there
    // while players are near, and the spawn / despawn / move commands. The house and parts are ordinary saved
    // entities, so what's in the slots survives restarts.
    public static class KitchenSite
    {
        const float NearPlayer = 64f, AdoptWithin = 25f, Settle = 10f;
        static KitchenPlace _place;
        static float _next, _playerSince = -1f;

        static string FilePath { get { return Path.Combine(Main.Dir, "kitchen-place.txt"); } }

        public static KitchenPlace Place
        {
            get
            {
                if (_place != null) return _place;
                var w = new List<string>();
                string text = File.Exists(FilePath) ? File.ReadAllText(FilePath) : "";
                _place = KitchenPlace.Parse(text, w);
                foreach (string x in w) Main.Log.Warning(x);
                return _place;
            }
        }

        static void Save()
        {
            try { Directory.CreateDirectory(Main.Dir); File.WriteAllText(FilePath, Place.Serialize().Replace("\n", Environment.NewLine)); }
            catch (Exception e) { Main.Log.Error("couldn't save kitchen-place.txt: " + e.Message); }
        }

        static Vector3 Spot { get { return new Vector3((float)Place.X, (float)Place.Y, (float)Place.Z); } }
        static Quaternion Facing { get { return Quaternion.Euler(0f, (float)Place.Yaw, 0f); } }

        // Server, every few seconds: once a player has been near the spot for a while (so the saved kitchen has had
        // time to load), make sure there's exactly one house there with all its parts.
        // Kitchen Kits and the old set-down kitchens (from before the town kitchen) that load are removed.
        public static readonly List<NetworkEntity> OldKitchens = new List<NetworkEntity>();
        static readonly List<KeyValuePair<NetworkEntity, float>> Later = new List<KeyValuePair<NetworkEntity, float>>();
        static readonly List<KeyValuePair<NetworkPrefab, Vector3>> Drops = new List<KeyValuePair<NetworkPrefab, Vector3>>();
        static float _dropAt;

        // Every frame on the server: parts waiting to be removed.
        public static void Update()
        {
            float now = Time.realtimeSinceStartup;
            if (Drops.Count > 0 && Later.Count == 0 && now >= _dropAt)
            {
                foreach (var kv in Drops) PlotStore.SpawnItem(kv.Key, kv.Value);
                Drops.Clear();
            }
            if (Later.Count == 0) return;
            foreach (var kv in Later.Where(x => x.Value <= now).ToList())
            {
                Later.Remove(kv);
                if (kv.Key != null && !kv.Key.IsBeingDestroyed) PlotStore.DestroyEntity(kv.Key);
                _dropAt = now + 0.5f;
            }
        }

        public static void Tick()
        {
            if (!Main.IsServer || Time.realtimeSinceStartup < _next) return;
            _next = Time.realtimeSinceStartup + 3f;
            foreach (NetworkEntity old in OldKitchens.ToList())
            {
                OldKitchens.Remove(old);
                if (old == null || old.IsBeingDestroyed) continue;
                Main.Log.Msg("kitchen: removed an old " + old.name + " at " + old.transform.position.ToString("F1") + " (the kitchen is a building in town now)");
                PlotStore.DestroyEntity(old);
            }
            // A kitchen left standing where it was before a move (it wasn't loaded when it moved) goes as soon as it
            // loads; what's in its slots drops where it stood.
            foreach (NetworkEntity stray in Houses().Where(h => (h.transform.position - Spot).sqrMagnitude > AdoptWithin * AdoptWithin).ToList())
            {
                Main.Log.Msg("kitchen: removing the old kitchen at " + stray.transform.position.ToString("F1") + " (it moved to " + Spot.ToString("F1") + ")");
                Remove(stray, true);
            }
            bool near = Compat.Players().Any(p => (p.PlayerController.transform.position - Spot).sqrMagnitude < NearPlayer * NearPlayer);
            if (!near) { _playerSince = -1f; return; }
            if (_playerSince < 0) _playerSince = Time.realtimeSinceStartup;
            if (Time.realtimeSinceStartup - _playerSince < Settle) return;
            try { EnsureOne(); }
            catch (Exception e) { Main.Log.Warning("kitchen: " + e.Message); }
        }

        static List<NetworkEntity> Houses()
        {
            return KitchenHouseMarker.Live.Where(h => h != null).Select(h => h.GetComponent<NetworkEntity>())
                .Where(e => e != null && !e.IsBeingDestroyed && !Later.Any(x => x.Key == e)).ToList();
        }

        static float _rebuildAt;

        public static void EnsureOne()
        {
            if (Time.realtimeSinceStartup < _rebuildAt) return; // the old house is still going
            List<NetworkEntity> houses = Houses().Where(h => (h.transform.position - Spot).sqrMagnitude < AdoptWithin * AdoptWithin).ToList();
            if (Place.Despawned)
            {
                foreach (NetworkEntity h in houses) { Main.Log.Msg("kitchen: removing a kitchen that was despawned"); Remove(h, false); }
                return;
            }
            NetworkEntity keep = houses.FirstOrDefault(h => h.Identifier == Place.EntityId) ?? houses.FirstOrDefault();
            foreach (NetworkEntity extra in houses.Where(h => h != keep)) { Main.Log.Warning("kitchen: removing a second kitchen house"); Remove(extra, false); }
            if (keep == null) { Main.Log.Msg("kitchen: " + SpawnHere()); return; }
            // A house built before the floor was raised (grass came through it) is built again, a little higher; what's
            // in its slots drops to the new floor.
            float gy;
            Vector3 spot = Spot;
            if (PlotStore.Ground(spot.x, spot.y + 2f, spot.z, out gy) && KitchenPlace.TooLow(keep.transform.position.y, gy))
            {
                Main.Log.Msg("kitchen: the house stands at the old height (" + (keep.transform.position.y - gy).ToString("F2") + " m up), building it again " + KitchenPlace.FloorLift + " m up");
                Remove(keep, true);
                _rebuildAt = Time.realtimeSinceStartup + 2f;
                return;
            }
            if (keep.Identifier != Place.EntityId) { Place.EntityId = keep.Identifier; Save(); }
            SpawnMissingParts(keep.transform);
            SpawnMissingFurniture(keep.transform);
            ClearOldLayout(keep.transform);
            BookOnLectern(keep.transform);
        }

        // The lectern's book starts at the lectern's foot (the game's lectern only brings it back when it strays far or
        // its candle is lit): one lying down there is put on the lectern, the lectern's own way.
        static readonly System.Reflection.MethodInfo ResetBook = typeof(Alta.Pages.PositionRestrictor).GetMethod("ResetLocation", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        static readonly Dictionary<uint, float> BooklessSince = new Dictionary<uint, float>();
        static void BookOnLectern(Transform house)
        {
            GuideBook.UnlockPages();
            KitchenFurniture f = KitchenHouseLayout.Furniture.FirstOrDefault(x => x.Hash == Ids.KitchenLectern);
            NetworkEntity lec = f != null ? FindFurniture(house, f, FurnitureAt(house, f)) : null;
            Alta.Pages.BookRestrictor br = lec != null ? lec.GetComponent<Alta.Pages.BookRestrictor>() : null;
            Alta.Pages.Book book = lec != null ? lec.GetComponentInChildren<Alta.Pages.Book>() : null;
            // A lectern whose book didn't load with it (or is another book, like one saved before the guide book's ids
            // changed) is set out again, with a fresh book.
            Alta.Pages.Book own = br != null ? Traverse.Create(br).Field("bookOnServer").GetValue<Alta.Pages.Book>() : null;
            if (lec != null && br != null && (own == null || own.Collection != GuideBook.Collection))
            {
                float first;
                if (!BooklessSince.TryGetValue(lec.Identifier, out first)) BooklessSince[lec.Identifier] = first = Time.realtimeSinceStartup;
                if (Time.realtimeSinceStartup - first > 15f)
                {
                    Main.Log.Msg("kitchen: the lectern has no guide book, setting it out again");
                    BooklessSince.Remove(lec.Identifier);
                    TakeAway(lec);
                }
                return;
            }
            Transform spot = br != null ? Traverse.Create(br).Field("spawnLocation").GetValue<Transform>() : null;
            if (book == null || spot == null || ResetBook == null) return;
            Pickup p = book.GetComponent<Pickup>();
            if (p == null || p.IsInteractedWith || p.IsDocked || book.transform.position.y > lec.transform.position.y + 0.6f) return;
            if (((Vector3)(book.transform.position - lec.transform.position)).sqrMagnitude > 1.5f * 1.5f) return;
            ResetBook.Invoke(br, new object[] { p, spot.position, false, true });
        }

        static string SpawnHere()
        {
            Vector3 at = Spot;
            float gy;
            if (PlotStore.Ground(at.x, at.y + 2f, at.z, out gy)) at.y = gy;
            at.y += KitchenHouseLayout.FloorLift;
            NetworkEntity h = PlotStore.SpawnItemRot(FarmPrefabs.Get(Ids.KitchenHouse), at, Facing);
            if (h == null) return "couldn't spawn the kitchen house";
            Place.EntityId = h.Identifier;
            Save();
            int parts = SpawnMissingParts(h.transform) + SpawnMissingFurniture(h.transform);
            ClearOldLayout(h.transform);
            return "built the kitchen at " + at.ToString("F1") + " (" + parts + " parts)";
        }

        // Spawns each part whose spot in the house is empty.
        static int SpawnMissingParts(Transform house)
        {
            List<KitchenPartMarker> parts = KitchenPartMarker.Live.Where(p => p != null && !Later.Any(x => x.Key != null && x.Key.gameObject == p.gameObject)).ToList();
            int n = 0;
            foreach (KitchenSpot s in KitchenHouseLayout.Spots)
            {
                Vector3 at = house.TransformPoint(s.Pos);
                Quaternion rot = house.rotation * Quaternion.Euler(0f, s.Yaw, 0f);
                KitchenPartMarker have = parts.Where(p => p.Hash == s.Prefab && (p.transform.position - at).sqrMagnitude < 0.35f * 0.35f)
                    .OrderBy(p => (p.transform.position - at).sqrMagnitude).FirstOrDefault();
                if (have != null)
                {
                    bool placed = (have.transform.position - at).sqrMagnitude < 0.02f * 0.02f && Quaternion.Angle(have.transform.rotation, rot) < 2f;
                    if (placed || s.Role != "crank") continue;
                    // A crank from an older layout (it holds nothing): replaced by one in the right place.
                    NetworkEntity old = have.GetComponent<NetworkEntity>();
                    if (old != null) { Main.Log.Msg("kitchen: moving the " + s.Machine + " crank to its new place"); PlotStore.DestroyEntity(old); }
                    parts.Remove(have);
                }
                if (PlotStore.SpawnItemRot(FarmPrefabs.Get(s.Prefab), at, rot) != null) n++;
            }
            return n;
        }

        // ---- shelves and the water crate ----

        static Vector3 FurnitureAt(Transform house, KitchenFurniture f)
        {
            Vector3 at = house.TransformPoint(f.Pos);
            float gy;
            if (f.OnGround && PlotStore.Ground(at.x, at.y + 2f, at.z, out gy)) at.y = gy;
            return at;
        }

        // The piece of furniture standing at its spot (within 0.5 m), if there is one.
        static NetworkEntity FindFurniture(Transform house, KitchenFurniture f, Vector3 at) { return AllFurniture(house, f, at).FirstOrDefault(); }

        // Every piece of this furniture standing at its spot. Looked up among the entities near the house (the game's
        // tables and shelves are solid only through their meshes, which the server doesn't have, so a search by solid
        // shape never found them and each check set out another).
        static List<NetworkEntity> AllFurniture(Transform house, KitchenFurniture f, Vector3 at)
        {
            var list = new List<NetworkEntity>();
            foreach (NetworkEntity e in Nearby(house.position))
            {
                if (e == null || e.IsBeingDestroyed || Later.Any(x => x.Key == e) || Compat.PrefabName(e) != f.Name) continue;
                Vector3 d = e.transform.position - at; d.y = 0f;
                if (d.sqrMagnitude < 0.5f * 0.5f && Mathf.Abs(e.transform.position.y - at.y) < 1.5f) list.Add(e);
            }
            return list;
        }

        // The entities within 16 m of the house, from the game's own list of every entity (read once per check). Always
        // read around the house itself: read around each piece of furniture, the spots are more than 8 m apart, so one
        // check went through the whole list about six times.
        static List<NetworkEntity> _nearby;
        static Vector3 _nearbyAt;
        static float _nearbyTime = -100f;
        static readonly System.Reflection.FieldInfo SceneEntities = typeof(NetworkScene).GetField("entityManager", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        static List<NetworkEntity> Nearby(Vector3 at)
        {
            if (_nearby != null && Time.realtimeSinceStartup - _nearbyTime < 0.5f && (_nearbyAt - at).sqrMagnitude < 8f * 8f) return _nearby;
            _nearby = new List<NetworkEntity>();
            _nearbyAt = at;
            _nearbyTime = Time.realtimeSinceStartup;
            object em = SceneEntities != null && NetworkSceneManager.Current != null ? SceneEntities.GetValue(NetworkSceneManager.Current) : null;
            var all = em != null ? AccessTools.Method(em.GetType(), "IterateEntities").Invoke(em, null) as System.Collections.IEnumerable : null;
            if (all == null) return _nearby;
            foreach (object o in all)
            {
                NetworkEntity e = o as NetworkEntity;
                if (e != null && !e.IsBeingDestroyed && (e.transform.position - at).sqrMagnitude < 16f * 16f) _nearby.Add(e);
            }
            return _nearby;
        }

        // A new piece of furniture is near the house from now on (the list was read before it was set out).
        static void Noted(NetworkEntity e) { if (e != null && _nearby != null) _nearby.Add(e); }

        static readonly HashSet<string> Missing = new HashSet<string>();
        static int SpawnMissingFurniture(Transform house)
        {
            int n = 0;
            foreach (KitchenFurniture f in KitchenHouseLayout.Furniture)
            {
                Vector3 at = FurnitureAt(house, f);
                if (FindFurniture(house, f, at) != null) continue;
                NetworkPrefab p = f.Hash != 0 ? FarmPrefabs.Get(f.Hash) : Compat.FindPrefab(f.Name);
                if (p == null)
                {
                    if (Missing.Add(f.Name)) Main.Log.Warning("kitchen: no '" + f.Name + "' prefab, so the kitchen has none" + (f.Hash == Ids.KitchenLectern ? " (the guide book didn't load: see the error above)" : ""));
                    continue;
                }
                NetworkEntity made = PlotStore.SpawnItemRot(p, at, house.rotation * Quaternion.Euler(0f, f.Yaw, 0f) * Quaternion.Euler(f.Pitch, 0f, 0f));
                if (made != null) { n++; Noted(made); }
            }
            return n;
        }

        // Shelves and the water crate go with the house; what's on the shelves drops (in pouches) first.
        static void RemoveFurniture(Transform house)
        {
            foreach (KitchenFurniture f in KitchenHouseLayout.Furniture)
                foreach (NetworkEntity e in AllFurniture(house, f, FurnitureAt(house, f))) TakeAway(e);
        }

        // When the house's layout changes (the cottage became the hall): parts standing where no spot is any more, and
        // what stood outside the cottage (its well and shelves), are taken away; what they hold drops to the floor.
        static void ClearOldLayout(Transform house)
        {
            foreach (KitchenPartMarker p in KitchenPartMarker.Live.Where(p => p != null && (p.transform.position - house.position).sqrMagnitude < 14f * 14f).ToList())
            {
                NetworkEntity e = p.GetComponent<NetworkEntity>();
                if (e == null || e.IsBeingDestroyed || Later.Any(x => x.Key == e)) continue;
                bool onSpot = KitchenHouseLayout.Spots.Any(s => s.Prefab == p.Hash && (house.TransformPoint(s.Pos) - p.transform.position).sqrMagnitude < 0.35f * 0.35f);
                if (onSpot) continue;
                Main.Log.Msg("kitchen: taking away a " + Compat.PrefabName(e) + " from the old layout");
                RemovePart(p, true);
            }
            // Copies of the guide book no lectern looks after (a replaced lectern leaves its book behind). A book a
            // lectern owns stays, wherever a reader takes it.
            // Looked for among the entities near the house; only a book no lectern near the house owns needs the search
            // through every lectern in the world.
            var near = new HashSet<Alta.Pages.Book>();
            var owned = new HashSet<Alta.Pages.Book>();
            foreach (NetworkEntity e in Nearby(house.position))
            {
                if (e == null || e.IsBeingDestroyed) continue;
                Alta.Pages.Book nb = e.GetComponent<Alta.Pages.Book>();
                if (nb != null) near.Add(nb);
                Alta.Pages.BookRestrictor nr = e.GetComponent<Alta.Pages.BookRestrictor>();
                Alta.Pages.Book ob = nr != null ? Traverse.Create(nr).Field("bookOnServer").GetValue<Alta.Pages.Book>() : null;
                if (ob != null) owned.Add(ob);
            }
            if (near.Any(b => b != null && b.Collection == GuideBook.Collection && !owned.Contains(b)))
                owned.UnionWith(UnityEngine.Object.FindObjectsOfType<Alta.Pages.BookRestrictor>()
                    .Select(r => Traverse.Create(r).Field("bookOnServer").GetValue<Alta.Pages.Book>()).Where(x => x != null));
            foreach (Alta.Pages.Book b in near)
            {
                if (b == null || b.Collection != GuideBook.Collection || owned.Contains(b) || (b.transform.position - house.position).sqrMagnitude > 14f * 14f) continue;
                Pickup bp = b.GetComponent<Pickup>();
                if (bp != null && bp.IsInteractedWith) continue;
                NetworkEntity e = b.GetComponent<NetworkEntity>();
                if (e == null || e.IsBeingDestroyed || Later.Any(x => x.Key == e)) continue;
                Main.Log.Msg("kitchen: taking away a guide book left off its lectern");
                Later.Add(new KeyValuePair<NetworkEntity, float>(e, Time.realtimeSinceStartup + 2f));
            }
            foreach (KitchenFurniture f in KitchenHouseLayout.Retired)
                foreach (NetworkEntity e in AllFurniture(house, f, FurnitureAt(house, f)))
                {
                    Main.Log.Msg("kitchen: taking away the " + f.Name + " from the old layout");
                    TakeAway(e);
                }
            // Extra copies of a piece of furniture on its spot (an earlier check that couldn't see them set out more).
            foreach (KitchenFurniture f in KitchenHouseLayout.Furniture)
                foreach (NetworkEntity e in AllFurniture(house, f, FurnitureAt(house, f)).Skip(1))
                {
                    Main.Log.Msg("kitchen: taking away a second " + f.Name);
                    TakeAway(e);
                }
        }

        // What a piece of furniture holds drops (in pouches), then it goes.
        static void TakeAway(NetworkEntity e)
        {
            foreach (PickupDock d in e.GetComponentsInChildren<PickupDock>(true))
                if (d.QuantityStored > 0) d.UndockAll();
            Later.Add(new KeyValuePair<NetworkEntity, float>(e, Time.realtimeSinceStartup + 2f));
        }

        // Removes a house and its parts. With dropItems, whatever is in the slots drops to the floor first.
        static int Remove(NetworkEntity house, bool dropItems)
        {
            int dropped = 0;
            List<KitchenPartMarker> parts = KitchenPartMarker.Live.Where(p => p != null && (p.transform.position - house.transform.position).sqrMagnitude < 14f * 14f).ToList();
            foreach (KitchenPartMarker p in parts) dropped += RemovePart(p, dropItems);
            RemoveFurniture(house.transform);
            // Parts go a moment later: a stack of 2 or more is moved into a pouch that the game spawns next frame,
            // and removing the slot before that would take the stack with it.
            Later.Add(new KeyValuePair<NetworkEntity, float>(house, Time.realtimeSinceStartup + 2f));
            return dropped;
        }

        // Removes one part (a moment later); with dropItems, what's in its slot drops first. Returns how many dropped.
        static int RemovePart(KitchenPartMarker p, bool dropItems)
        {
            int dropped = 0;
            PickupDock d = p.GetComponentInChildren<PickupDock>(true);
            if (dropItems && d != null && d.QuantityStored > 0)
            {
                dropped += d.QuantityStored;
                if (d.QuantityStored > 1) d.UndockAll(); // the game moves a stack into a pouch on the floor
                else
                {
                    // A single item stays tied to its slot when undocked, and one dropped near the slot is pulled
                    // back in by its auto-dock area; so a fresh one is dropped once the slot is gone.
                    string name = KitchenMachines.DockedName(d);
                    NetworkPrefab pf = name != null ? (FarmPrefabs.Named(name) ?? Compat.FindPrefab(name)) : null;
                    if (pf != null) Drops.Add(new KeyValuePair<NetworkPrefab, Vector3>(pf, d.transform.position + Vector3.up * 0.2f));
                    d.DestroyAmountToEmpty();
                }
            }
            NetworkEntity e = p.GetComponent<NetworkEntity>();
            if (e != null) Later.Add(new KeyValuePair<NetworkEntity, float>(e, Time.realtimeSinceStartup + 2f));
            return dropped;
        }

        // ---- commands ----

        public static string Spawn()
        {
            Place.Despawned = false;
            Save();
            List<NetworkEntity> houses = Houses().Where(h => (h.transform.position - Spot).sqrMagnitude < AdoptWithin * AdoptWithin).ToList();
            if (houses.Count > 0) { EnsureOne(); return "the kitchen is already there"; }
            if (!Compat.Players().Any(p => (p.PlayerController.transform.position - Spot).sqrMagnitude < NearPlayer * NearPlayer))
                return "the kitchen will be built when a player is near " + Spot.ToString("F0");
            return SpawnHere();
        }

        public static string Despawn()
        {
            Place.Despawned = true;
            Save();
            int n = 0, dropped = 0;
            foreach (NetworkEntity h in Houses()) { dropped += Remove(h, true); n++; }
            return n == 0 ? "the kitchen is despawned (it isn't loaded now; it will be removed when a player is near)"
                : "removed the kitchen" + (dropped > 0 ? "; " + dropped + " item(s) from its slots dropped to the floor" : "");
        }

        public static string Move(KitchenPlace to)
        {
            int dropped = 0;
            foreach (NetworkEntity h in Houses()) dropped += Remove(h, true);
            to.Despawned = false;
            _place = to;
            Save();
            _playerSince = -1f;
            string built = Compat.Players().Any(p => (p.PlayerController.transform.position - Spot).sqrMagnitude < NearPlayer * NearPlayer) ? SpawnHere() : "it will be built when a player is near";
            return "moved the kitchen to " + Spot.ToString("F1") + " facing " + to.Yaw.ToString("F0") + ": " + built
                + (dropped > 0 ? "; " + dropped + " item(s) from its slots dropped at the old spot" : "");
        }

        public static string MoveToPlayer(string name)
        {
            Player p = Compat.Players().FirstOrDefault(x => x.UserInfo != null && x.UserInfo.Username != null && x.UserInfo.Username.Equals(name, StringComparison.OrdinalIgnoreCase));
            if (p == null) return "no player '" + name + "' online";
            Transform head = p.PlayerController.Head != null ? p.PlayerController.Head : p.PlayerController.transform;
            Vector3 pos = p.PlayerController.transform.position;
            return Move(KitchenPlace.FromPlayer(pos.x, pos.y, pos.z, head.forward.x, head.forward.z));
        }

        public static string Where()
        {
            NetworkEntity h = Houses().FirstOrDefault(x => x.Identifier == Place.EntityId) ?? Houses().FirstOrDefault();
            return "kitchen entrance " + Spot.ToString("F1") + ", facing " + Place.Yaw.ToString("F0") + (Place.Despawned ? ", despawned" : "")
                + "; house " + (h != null ? "loaded (" + h.Identifier + ") with " + KitchenMachines.All.Count(m => m.House != null && m.House.gameObject == h.gameObject) + " machines" : "not loaded");
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(NetworkPrefab), "Initialize")]
    static class OldKitchenPatch
    {
        static void Postfix(NetworkPrefab __instance)
        {
            if (!Main.IsServer || __instance == null || (__instance.Hash != Ids.KitchenKit && __instance.Hash != Ids.Kitchen)) return;
            NetworkEntity e = __instance.GetComponent<NetworkEntity>();
            if (e != null) KitchenSite.OldKitchens.Add(e);
        }
    }
}
