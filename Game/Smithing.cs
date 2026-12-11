using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Alta.Inventory;
using Alta.Loot;
using HarmonyLib;
using UnityEngine;

namespace CheetosFarming
{
    // Moulds and loot for the smithed heads, the way the game does it for its own tool heads:
    //   - each head gets a mould definition (a copy of the Spade Head's: any ingot, same cost), so a mould with it
    //     in the smelter pours that head. It's in the pool of moulds found as loot, and pressing a head in the
    //     mould press copies its mould.
    //   - on the server, each head joins the loot tables wherever the Scythe Blade is (rare loot in mines and
    //     ruins), with the same counts.
    public static class Smithing
    {
        public const string MouldBase = "Spade Head Mould", LootLike = "Scythe Blade";
        public static bool Done;
        public static readonly List<string> Registered = new List<string>();
        // Loaded loot tables are kept here so the game can't unload them and drop the added entries.
        static LootTable[] _tables;

        public static void Register()
        {
            if (Done || !FarmPrefabs.Done) return;
            Alta.HashedGeneralValue<MouldDefinition>.CheckItems();
            var items = Traverse.Create(typeof(Alta.HashedGeneralValue<MouldDefinition>)).Field("items").GetValue() as IDictionary;
            if (items == null || items.Count == 0) return;
            Done = true;
            MouldDefinition like = Alta.HashedGeneralValue<MouldDefinition>.All.FirstOrDefault(d => d != null && d.name == MouldBase);
            if (like == null) { Main.Log.Error("no '" + MouldBase + "', so the farming tool heads have no moulds"); return; }
            var byName = Traverse.Create(typeof(Alta.HashedGeneralValue<MouldDefinition>)).Field("itemsByName").GetValue() as IDictionary;
            foreach (KeyValuePair<uint, Item> kv in FarmPrefabs.HeadItems)
            {
                try { Mould(items, byName, like, kv.Key, kv.Value); }
                catch (Exception e) { Main.Log.Error(kv.Value.name + " mould failed: " + e); }
            }
            // The game builds its product -> mould and findable lists once; make it build them again with ours.
            Traverse.Create(typeof(MouldDefinition)).Field("definitions").SetValue(null);
            Traverse.Create(typeof(MouldDefinition)).Field("findable").SetValue(null);
            if (Main.IsServer)
            {
                try { AddLoot(); }
                catch (Exception e) { Main.Log.Error("loot tables: " + e); }
            }
        }

        static void Mould(IDictionary items, IDictionary byName, MouldDefinition like, uint hash, Item product)
        {
            string name = product.name + " Mould";
            if (items.Contains(hash))
            {
                var have = items[hash] as MouldDefinition;
                Main.Log.Error("mould id " + hash + " is already used by '" + (have != null ? have.name : "?") + "', so there's no " + name);
                return;
            }
            MouldDefinition d = UnityEngine.Object.Instantiate(like);
            d.name = name;
            UnityEngine.Object.DontDestroyOnLoad(d);
            var t = Traverse.Create(d);
            t.Field("hash").SetValue(unchecked((int)hash));
            t.Field("product").SetValue(product);
            t.Field("isFindable").SetValue(true);
            Mesh g;
            if (FarmPrefabs.HeadGraphic.TryGetValue(hash, out g) && g != null)
            {
                t.Field("graphic").SetValue(g);
                t.Field("graphicScaleNew").SetValue(FarmPrefabs.HeadGraphicScale[hash]);
                t.Field("graphicRotation").SetValue(FarmPrefabs.HeadGraphicRotation[hash]);
                Vector3 at;
                if (FarmPrefabs.HeadGraphicPosition.TryGetValue(hash, out at)) t.Field("graphicPosition").SetValue(at);
            }
            items[hash] = d;
            if (byName != null) byName[name] = d;
            MouldItemComponent mc = product.GetComponent<MouldItemComponent>();
            if (mc != null) Traverse.Create(mc).Field("definition").SetValue(d);
            string line = "mould '" + name + "' (" + hash + ") -> " + product.name + ", cost " + d.Cost + " ingots";
            Registered.Add(line);
            Main.Log.Msg(line);
        }

        static void AddLoot()
        {
            _tables = Resources.LoadAll<LootTable>("Items/Loot Tables/");
            int added = 0;
            foreach (LootTable table in _tables)
                foreach (LootTable.RarityList r in table.Entries)
                {
                    if (r == null || r.Entries == null) continue;
                    LootTable.Entry like = r.Entries.FirstOrDefault(e => e != null && e.Item != null && e.Item.name == LootLike);
                    if (like == null) continue;
                    var list = r.Entries.ToList();
                    foreach (Item head in FarmPrefabs.HeadItems.Values)
                    {
                        if (list.Any(e => e != null && e.Item == head)) continue;
                        var entry = new LootTable.Entry();
                        var et = Traverse.Create(entry);
                        et.Field("item").SetValue(head);
                        et.Field("minimum").SetValue(like.Minimum);
                        et.Field("maximum").SetValue(like.Maximum);
                        list.Add(entry);
                        added++;
                        string line = "loot: " + head.name + " in '" + table.name + "' " + (r.Rarity != null ? r.Rarity.name : "?");
                        Registered.Add(line);
                        Main.Log.Msg(line);
                    }
                    Traverse.Create(r).Field("entries").SetValue(list.ToArray());
                }
            if (added == 0) Main.Log.Warning("no loot table has a " + LootLike + ", so the farming tool heads aren't found as loot");
        }
    }
}
