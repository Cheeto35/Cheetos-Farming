using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Alta.Inventory;
using Alta.Networking;
using HarmonyLib;
using UnityEngine;

namespace CheetosFarming
{
    // Everything the mod reads or changes inside the game's own tables, in one place.
    public static class Compat
    {
        static readonly FieldInfo PrefabMapField = AccessTools.Field(typeof(PrefabManager), "prefabMap");
        static readonly FieldInfo PrefabHashField = AccessTools.Field(typeof(NetworkPrefab), "hash");

        static Dictionary<uint, NetworkPrefab> PrefabMap { get { return PrefabMapField.GetValue(null) as Dictionary<uint, NetworkPrefab>; } }

        public static bool PrefabMapReady() { var m = PrefabMap; return m != null && m.Count > 0; }

        public static NetworkPrefab PrefabAt(uint hash)
        {
            var map = PrefabMap;
            NetworkPrefab p;
            return map != null && map.TryGetValue(hash, out p) ? p : null;
        }

        public static NetworkPrefab FindPrefab(string name)
        {
            var map = PrefabMap;
            if (map == null) return null;
            foreach (NetworkPrefab p in map.Values) if (p != null && p.name == name) return p;
            return null;
        }

        // The vanilla name of what an entity is (entity objects are renamed "<id> - <name>(Clone)").
        public static string PrefabName(NetworkEntity e)
        {
            if (e == null || e.Prefab == null) return null;
            NetworkPrefab p = PrefabAt(e.Prefab.Hash);
            return p != null ? p.name : null;
        }

        public static void PutPrefab(uint hash, NetworkPrefab p) { PrefabMap[hash] = p; }
        public static void SetPrefabHash(NetworkPrefab p, uint hash) { PrefabHashField.SetValue(p, unchecked((int)hash)); }

        // Items (what a pickup is: its name, weight, which prefab it spawns).
        static IDictionary ItemTable
        {
            get
            {
                Alta.HashedGeneralValue<Item>.CheckItems();
                return Traverse.Create(typeof(Alta.HashedGeneralValue<Item>)).Field("items").GetValue() as IDictionary;
            }
        }

        public static Item ItemAt(uint hash)
        {
            var t = ItemTable;
            return t != null && t.Contains(hash) ? t[hash] as Item : null;
        }

        // A copy of a vanilla item under our own id and name, pointing at our prefab. Null if the id is taken.
        public static Item CloneItem(Item vanilla, uint hash, string name, uint prefabHash, List<string> report)
        {
            var items = ItemTable;
            var byName = Traverse.Create(typeof(Alta.HashedGeneralValue<Item>)).Field("itemsByName").GetValue() as IDictionary;
            if (items == null) { report.Add("item table not loaded"); return null; }
            if (items.Contains(hash))
            {
                Item have = items[hash] as Item;
                if (have != null && have.name == name) return have;
                Main.Log.Error("item id " + hash + " is already used by '" + (have != null ? have.name : "?") + "', so " + name + " is turned off");
                return null;
            }
            Item it = Object.Instantiate(vanilla);
            it.name = name;
            Object.DontDestroyOnLoad(it);
            Traverse.Create(it).Field("hash").SetValue(unchecked((int)hash));
            Traverse.Create(it).Field("prefabHash").SetValue(prefabHash);
            items[hash] = it;
            if (byName != null) byName[name] = it;
            return it;
        }

        public static void SetPickupItem(Pickup p, Item item) { Traverse.Create(p).Field("item").SetValue(item); }

        // The prefab's list of entities inside it (each needs to exist on every copy).
        public static List<NetworkEntity> EmbeddedEntities(NetworkPrefab p)
        {
            return Traverse.Create(p).Field("embeddedEntities").GetValue() as List<NetworkEntity>;
        }

        public static IEnumerable<Player> Players()
        {
            foreach (Alta.Networking.Scripts.Player.IPlayer ip in Player.AllPlayers)
            {
                Player p = ip as Player;
                if (p != null && p.PlayerController != null) yield return p;
            }
        }

        public static IEnumerable<Vector3> Hands(Player p)
        {
            var pc = p.PlayerController;
            if (pc.LeftController != null) yield return pc.LeftController.transform.position;
            if (pc.RightController != null) yield return pc.RightController.transform.position;
        }

        // What a hand holds: the whole crafted tool, not just the part that was grabbed.
        public static Pickup HeldRoot(Interactor interactor)
        {
            if (interactor == null || !interactor.IsInteracting) return null;
            Interactable held = interactor.InteractingWith;
            if (held == null) return null;
            Pickup p = held as Pickup ?? held.GetComponentInParent<Pickup>();
            int guard = 0;
            while (p != null && p.IsCraftedChild && p.CraftingPart != null && p.CraftingPart.ConnectedTo != null && guard++ < 32)
                p = p.CraftingPart.ConnectedTo.Pickup;
            return p;
        }

        public static IEnumerable<Pickup> HeldBy(Player p)
        {
            var pc = p.PlayerController;
            Pickup a = pc.LeftController != null ? HeldRoot(pc.LeftController.Interactor) : null;
            Pickup b = pc.RightController != null ? HeldRoot(pc.RightController.Interactor) : null;
            if (a != null) yield return a;
            if (b != null && b != a) yield return b;
        }
    }
}
