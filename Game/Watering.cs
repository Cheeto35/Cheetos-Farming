using System;
using System.Collections.Generic;
using System.Linq;
using Alta.Liquid;
using Alta.Networking;
using HarmonyLib;
using UnityEngine;

namespace CheetosFarming
{
    // Pouring water over a plot waters it, from any container: a bucket, the watering can, a canteen, a bowl, a potion
    // bottle. It takes a whole sip (what the game's glass potion bottle holds): what's poured on one plot adds up, and
    // only once a full sip has gone on it is it watered (the same for filling the mixing bowl). The server already
    // works out who is pouring (PourableContainer.StartPouring/StopPouring); we keep that list and check where each
    // one is pouring.
    public static class Watering
    {
        public static readonly HashSet<PourableContainer> Pouring = new HashSet<PourableContainer>();
        public static int Watered, Sips;
        static readonly SipMeter Meter = new SipMeter();
        static int _sip;

        // One sip, in the game's water levels: what its glass potion bottle holds.
        public static int SipLevels
        {
            get
            {
                if (_sip > 0) return _sip;
                NetworkPrefab bottle = Compat.FindPrefab("Potion Medium");
                ILiquidContainer c = bottle != null ? bottle.GetComponentInChildren<ILiquidContainer>(true) : null;
                _sip = c != null && c.ContainerSize > 0 ? c.ContainerSize : 1;
                Main.Log.Msg("a sip of water is " + _sip + " level(s) (the glass potion bottle's size)");
                return _sip;
            }
        }

        public static void Check()
        {
            if (Pouring.Count == 0) return;
            foreach (PourableContainer pc in Pouring.ToList())
            {
                if (pc == null) { Pouring.Remove(pc); continue; }
                CheckOne(pc);
            }
        }

        // Where one pourer is pouring, and whether a whole sip more has gone there.
        static void CheckOne(PourableContainer pc)
        {
            int id = pc.GetInstanceID();
            ILiquidContainer c = pc.InternalContainer;
            // (An emptied container has no liquid left: the sip that emptied it still counts, as poured water.)
            bool water = c != null && (c.ContainedLiquid == null || c.ContainedLiquid.Liquid == null ? c.CurrentContentLevel == 0 : c.ContainedLiquid.Liquid.name == "Water");
            if (!water) { Meter.Stop(id); return; }
            Vector3 p = PourPoint(pc);
            KitchenMachine bowl = KitchenMachines.BowlAt(p);
            KitchenMarker kit = bowl == null ? KitchenWork.BowlAt(p) : null;
            PlotRuntime r = null;
            if (bowl == null && kit == null)
            {
                r = PlotStore.At(p);
                if (r == null || !r.Contains(p, 0.2f) || p.y < r.Center.y - 0.2f || p.y > r.Center.y + 2.5f) { Meter.Stop(id); return; }
            }
            string target = bowl != null ? "bowl " + bowl.GetHashCode() : kit != null ? "kit " + kit.GetInstanceID() : "plot " + r.State.Key;
            // The watering can's water is counted in parts of a level (a plot takes 0.3 of one); everything else in
            // whole sips.
            int sips = IsCan(pc) ? Meter.Poured(id, target, c.CurrentContentLevel - OutProgress(c), Ids.WateringCanSip)
                                 : Meter.Poured(id, target, c.CurrentContentLevel, SipLevels);
            if (sips <= 0) return;
            Sips += sips;
            if (bowl != null) KitchenMachines.FillBowl(bowl);
            else if (kit != null) KitchenWork.FillBowl(kit);
            else Water(r);
        }

        static bool IsCan(PourableContainer pc)
        {
            NetworkPrefab p = pc.GetComponentInParent<NetworkPrefab>();
            return p != null && p.Entity != null && Compat.PrefabName(p.Entity) == Ids.WateringCanName;
        }

        // How far the next level on its way out of a container has got (0 to 1; it leaves when this reaches 1).
        static float OutProgress(ILiquidContainer c)
        {
            var i = c as ILiquidContainerInternal;
            LiquidTransition t = i != null ? i.OutTransition : null;
            return t != null && !t.IsFinished ? Mathf.Clamp01(t.Progress) : 0f;
        }

        // Where the water leaves: the middle of the container's lip (the watering can's is at its rose), or the
        // container itself if it has none.
        static readonly System.Reflection.FieldInfo PourParent = AccessTools.Field(typeof(PourableContainer), "pouringParticlesParent");
        static Vector3 PourPoint(PourableContainer pc)
        {
            Transform lip = PourParent != null ? PourParent.GetValue(pc) as Transform : null;
            return lip != null ? lip.position : pc.transform.position;
        }

        // The game stops a pour the moment its container runs dry, before the next check: the sip that emptied it is
        // counted here first. (StopPouring runs every frame for containers that aren't pouring; only real stops count.)
        public static void Stopped(PourableContainer pc)
        {
            if (pc == null || !Pouring.Remove(pc)) return;
            try { CheckOne(pc); } catch (Exception e) { Main.Log.Warning("last sip: " + e.Message); }
            Meter.Stop(pc.GetInstanceID());
        }

        public static void Water(PlotRuntime r)
        {
            bool wasDry = r.State.WaterSecondsLeft <= 0;
            double now = Main.Clock.Now;
            CropGrowth.Advance(r.State, now, Main.Crops.Get, Main.Settings); // count growth up to now first
            r.State.WaterSecondsLeft = Main.Settings.WaterMinutes * 60;
            r.State.LastActivity = now;
            PlotStore.MarkDirty();
            PlotStore.Refresh(r);
            if (wasDry) { Watered++; Main.Log.Msg("watered plot " + r.State.Key); }
        }
    }

    [HarmonyPatch(typeof(PourableContainer), "StartPouring")]
    static class PourStartPatch
    {
        static void Postfix(PourableContainer __instance) { if (Main.IsServer) Watering.Pouring.Add(__instance); }
    }

    [HarmonyPatch(typeof(PourableContainer), "StopPouring")]
    static class PourStopPatch
    {
        static void Postfix(PourableContainer __instance) { if (Main.IsServer) Watering.Stopped(__instance); }
    }
}
