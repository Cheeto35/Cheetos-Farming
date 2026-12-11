using System;
using System.Collections.Generic;
using System.Linq;
using Alta.Networking;
using HarmonyLib;
using UnityEngine;

namespace CheetosFarming
{
    // Striking the ground with the hoe: three strikes close together (within StrikeMeters of each other, each within
    // StrikeWindow seconds of the last) turn that spot into a farm plot. The hoe digs into the ground like a spade, so
    // each strike has to be pulled back out; the window is long enough for that. The server hears about each strike
    // through DiggingImpactor.Bury, which runs once per strike whether the player's game or the server saw the hit.
    public static class Tilling
    {
        public const int StrikesNeeded = 3;
        public const float StrikeWindow = 30f, StrikeMeters = 1.0f;
        static readonly List<Strike> Recent = new List<Strike>();
        public static int Tilled, Struck;
        public static string LastResult = "";

        sealed class Strike { public Vector3 At; public int Count; public float Time; }

        public static void OnHoeStrike(Vector3 hit)
        {
            if (!Main.Settings.Enabled) return;
            Struck++;
            float now = Time.realtimeSinceStartup;
            Recent.RemoveAll(x => now - x.Time > StrikeWindow);
            Strike s = Recent.FirstOrDefault(x => Flat(x.At - hit) <= StrikeMeters && Mathf.Abs(x.At.y - hit.y) <= 0.75f);
            if (s == null) { s = new Strike(); Recent.Add(s); }
            s.At = hit; s.Count++; s.Time = now;
            if (s.Count < StrikesNeeded) { LastResult = "strike " + s.Count + "/" + StrikesNeeded; Main.Log.Msg("hoe strike " + s.Count + "/" + StrikesNeeded + " at " + hit.ToString("F2")); return; }
            Recent.Remove(s);
            LastResult = TryTill(hit);
            Main.Log.Msg("hoe at " + hit.ToString("F2") + ": " + LastResult);
        }

        static float Flat(Vector3 d) { d.y = 0f; return d.magnitude; }

        // Digging into an existing plot with a shovel three times (each within StrikeWindow of the last) removes it:
        // the ground goes back to how it was, and whatever grew there goes with it.
        static readonly DigTally ShovelDigs = new DigTally(StrikesNeeded, StrikeWindow);
        public static void OnShovelDig(Vector3 hit)
        {
            if (!Main.Settings.Enabled) return;
            PlotRuntime r = PlotStore.At(hit);
            if (r == null || !r.Contains(hit, 0.15f)) return;
            if (!ShovelDigs.Dig(r.State.Key, Time.realtimeSinceStartup)) { Main.Log.Msg("shovel dig on plot " + r.State.Key); return; }
            PlotStore.Remove(r, "dug up with a shovel");
            LastResult = "dug up the plot";
        }

        // Makes a plot at the grid cell holding this point, if the ground there can be farmed.
        public static string TryTill(Vector3 hit)
        {
            double size = Main.Settings.PlotSize;
            string key = PlotGrid.CellKey(PlotStore.Level, hit.x, hit.y, hit.z, size);
            if (PlotStore.At(hit) != null) return "There's already a plot here";
            double cx, cz;
            PlotGrid.CellCenter(hit.x, hit.z, size, out cx, out cz);
            float h = (float)size / 2f - 0.05f;
            var heights = new double[5];
            float[][] pts = { new[] { 0f, 0f }, new[] { -h, -h }, new[] { h, -h }, new[] { -h, h }, new[] { h, h } };
            for (int i = 0; i < 5; i++)
            {
                float gy;
                if (!PlotStore.Ground((float)cx + pts[i][0], hit.y, (float)cz + pts[i][1], out gy)) return "You can only farm on open ground";
                heights[i] = gy;
            }
            if (!PlotGrid.FlatEnough(heights, size, Main.Settings.MaxSlopeDegrees)) return "Too steep to farm here";
            if (Underwater(new Vector3((float)cx, (float)heights[0], (float)cz))) return "You can't farm under water";
            // The key uses the ground height at the center, so a plot's key never depends on where the hoe hit.
            key = PlotGrid.CellKey(PlotStore.Level, cx, heights[0], cz, size);
            PlotRuntime r = PlotStore.Create(key, new Vector3((float)cx, (float)heights[0], (float)cz), Main.Clock.Now);
            PlotStore.Tick(Main.Clock.Now);
            Tilled++;
            return "Tilled a farm plot (" + r.State.Key + ")";
        }

        // Water surfaces in the world are liquid containers with trigger colliders.
        public static bool Underwater(Vector3 p)
        {
            foreach (Collider c in Physics.OverlapSphere(p + Vector3.up * 0.15f, 0.1f, ~0, QueryTriggerInteraction.Collide))
                if (c != null && c.isTrigger && c.GetComponentInParent<Alta.Liquid.LiquidContainer>() != null && c.attachedRigidbody == null) return true;
            return false;
        }
    }

    // Bury runs on the server once for every strike that sticks a digging tool into the ground: when a player's game
    // reports it (SyncBuried) and when the server sees the hit itself. Loading a save doesn't call it.
    [HarmonyPatch(typeof(DiggingImpactor), "Bury")]
    static class HoeStrikePatch
    {
        static readonly System.Reflection.FieldInfo Pivot = AccessTools.Field(typeof(DiggingImpactor), "pivot");
        static readonly System.Reflection.FieldInfo Settings = AccessTools.Field(typeof(DiggingImpactor), "settings");

        static void Postfix(DiggingImpactor __instance)
        {
            try
            {
                if (__instance == null) return;
                // Players' games: the game throws up its dirt only when a buried spade is levered out; a hoe is pulled
                // straight back up, so each strike throws its dirt as it bites in instead.
                if (!Main.IsServer)
                {
                    if (FarmPrefabs.PartOf(__instance, Ids.Hoe, Ids.HoeHead))
                    {
                        var s = Settings.GetValue(__instance) as DiggingImpactorSettings;
                        if (s != null) s.DigEffect((Vector3)Pivot.GetValue(__instance));
                    }
                    return;
                }
                if (FarmPrefabs.PartOf(__instance, Ids.Hoe, Ids.HoeHead)) Tilling.OnHoeStrike((Vector3)Pivot.GetValue(__instance));
                // A Pitchfork Head sticking into a plot is a stab (counted like the hoe's strikes).
                else if (FarmPrefabs.PartOf(__instance, Ids.PitchforkHead)) Pitchfork.OnStab((Vector3)Pivot.GetValue(__instance));
                // Any other digging tool (the game's shovel) digging into a plot: three digs remove it.
                else Tilling.OnShovelDig((Vector3)Pivot.GetValue(__instance));
            }
            catch (Exception e) { Main.Log.Warning("hoe strike: " + e.Message); }
        }
    }
}
