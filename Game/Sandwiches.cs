using System;
using System.Collections.Generic;
using System.Linq;
using Alta.Inventory;
using Alta.Networking;
using UnityEngine;

namespace CheetosFarming
{
    // Sandwiches are stacked by hand (kitchen.txt [stack]): hold the bread (or the open sandwich), bring a filling
    // against it and let go of the filling. The two become the next layer, and it stays in the hand that held the
    // bread (SandwichHand, in the player's game, takes it into that hand). A filling let go onto a slice lying down
    // joins it too. Nothing is taken out of a hand. Runs on the server.
    public static class Sandwiches
    {
        const float Tick = 0.1f, Settle = 0.6f, Gap = 0.025f, Reach = 0.35f;
        static readonly Dictionary<Pickup, float> Released = new Dictionary<Pickup, float>();
        static HashSet<Pickup> _held = new HashSet<Pickup>();
        static readonly Collider[] Near = new Collider[64];
        static float _next;
        public static int Made;

        public static void Update()
        {
            if (!Main.IsServer || !Main.Settings.Enabled || Main.Kitchen == null) return;
            float now = Time.realtimeSinceStartup;
            if (now < _next) return;
            _next = now + Tick;
            var held = new HashSet<Pickup>(HeldItems().Where(p => Main.Kitchen.IsStacked(Compat.PrefabName(p.Entity))));
            // Just let go of: watched for a moment while it settles against what it was let go onto.
            foreach (Pickup p in _held)
                if (p != null && !held.Contains(p) && p.Entity != null && !p.Entity.IsBeingDestroyed && p.Dock == null) Released[p] = now + Settle;
            _held = held;
            foreach (Pickup p in Released.Keys.ToList())
            {
                if (p == null || p.Entity == null || p.Entity.IsBeingDestroyed || p.Dock != null || now > Released[p] || held.Contains(p)) { Released.Remove(p); continue; }
                string a = Compat.PrefabName(p.Entity);
                foreach (Pickup other in Around(p))
                {
                    string makes = Main.Kitchen.Stack(a, Compat.PrefabName(other.Entity));
                    if (makes == null || !Close(p, other)) continue;
                    Released.Remove(p);
                    try { Join(p, other, makes); }
                    catch (Exception e) { Main.Log.Warning("sandwich: " + e.Message); }
                    return; // things changed; look again next tick
                }
            }
        }

        // "let" was let go against "onto": they become one. Held, it stays where the hand has it (the hand drops the
        // old piece and the player's game picks the new one up); lying, it lies where the lower of them was.
        public static string Join(Pickup let, Pickup onto, string makes)
        {
            NetworkPrefab p = FarmPrefabs.Named(makes) ?? Compat.FindPrefab(makes);
            if (p == null) return "no " + makes;
            bool inHand = onto.IsInteractedWith;
            Pickup at = inHand ? onto : (let.transform.position.y <= onto.transform.position.y ? let : onto);
            Vector3 pos = at.transform.position + (inHand ? Vector3.zero : Vector3.up * 0.02f);
            Quaternion turn = inHand ? onto.transform.rotation : Quaternion.Euler(0f, at.transform.eulerAngles.y, 0f);
            string an = Compat.PrefabName(let.Entity), bn = Compat.PrefabName(onto.Entity);
            if (inHand) onto.ForceDrop(true);
            PlotStore.DestroyEntity(let.Entity);
            PlotStore.DestroyEntity(onto.Entity);
            NetworkEntity made = PlotStore.SpawnItemRot(p, pos, turn);
            Made++;
            string msg = an + " onto " + bn + (inHand ? " (held)" : "") + " -> " + makes;
            Main.Log.Msg("sandwich: " + msg);
            return msg;
        }

        public static IEnumerable<Pickup> HeldItems()
        {
            foreach (Player p in Compat.Players())
            {
                if (p == null || p.PlayerController == null) continue;
                foreach (var hand in new[] { p.PlayerController.LeftController, p.PlayerController.RightController })
                {
                    Interactor i = hand != null ? hand.Interactor : null;
                    Pickup held = i != null && i.IsInteracting && i.InteractingWith != null ? (i.InteractingWith as Pickup ?? i.InteractingWith.GetComponentInParent<Pickup>()) : null;
                    if (held != null && held.Entity != null && held.Dock == null) yield return held;
                }
            }
        }

        // Things near one (held or lying, not in a slot, not itself).
        public static IEnumerable<Pickup> Around(Pickup one)
        {
            var found = new HashSet<Pickup>();
            int n = Physics.OverlapSphereNonAlloc(one.transform.position, Reach, Near, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Pickup o = Near[i] != null ? Near[i].GetComponentInParent<Pickup>() : null;
                if (o == null || o == one || o.Entity == null || o.Entity.IsBeingDestroyed || o.Dock != null || !found.Add(o)) continue;
                yield return o;
            }
        }

        // Are their solid shapes within Gap of each other?
        public static bool Close(Pickup a, Pickup b)
        {
            Bounds ba, bb;
            if (!SolidBounds(a, out ba) || !SolidBounds(b, out bb)) return false;
            ba.Expand(Gap * 2f);
            return ba.Intersects(bb);
        }

        static bool SolidBounds(Pickup p, out Bounds b)
        {
            b = default(Bounds);
            bool any = false;
            foreach (Collider c in p.GetComponentsInChildren<Collider>())
            {
                if (c == null || !c.enabled || c.isTrigger) continue;
                if (!any) { b = c.bounds; any = true; } else b.Encapsulate(c.bounds);
            }
            return any;
        }
    }

    // The player's game: when a sandwich part in one of our hands is turned into the next layer, that hand takes the
    // new piece (it appears where the hand was holding the old one).
    public static class SandwichHand
    {
        // Our hand still had it this recently when it vanished: it was turned into the next layer in our hand (a
        // filling we let go of ourselves vanishes a good tenth of a second or more after we let go).
        const float StillHeld = 0.06f, Look = 1.5f;
        sealed class Watch { public Pickup Held; public float LastHeld; public Vector3 At; public float Until; }
        static readonly Watch[] Hands = { new Watch(), new Watch() };
        static readonly Collider[] Near = new Collider[64];

        public static void Update()
        {
            if (Main.IsServer || Main.Kitchen == null) return;
            PlayerController pc = PlayerController.Current;
            if (pc == null || pc.LeftController == null || pc.RightController == null) return;
            float now = Time.unscaledTime;
            Controller[] cs = { pc.LeftController, pc.RightController };
            for (int h = 0; h < 2; h++)
            {
                Interactor i = cs[h].Interactor;
                Watch w = Hands[h];
                Pickup held = i != null && i.IsInteracting && i.InteractingWith != null ? (i.InteractingWith as Pickup ?? i.InteractingWith.GetComponentInParent<Pickup>()) : null;
                if (held != null && held.Entity != null && Main.Kitchen.IsStacked(Compat.PrefabName(held.Entity)))
                {
                    w.Held = held; w.LastHeld = now; w.At = held.transform.position; w.Until = 0f;
                    continue;
                }
                if ((object)w.Held != null)
                {
                    bool gone = w.Held == null || w.Held.Entity == null || w.Held.Entity.IsBeingDestroyed;
                    if (gone && now - w.LastHeld <= StillHeld + Time.unscaledDeltaTime) w.Until = now + Look;
                    if (gone || now - w.LastHeld > 1f) w.Held = null;
                }
                if (w.Until == 0f) continue;
                if (now > w.Until) { w.Until = 0f; continue; }
                if (i == null || i.IsInteracting) continue;
                Pickup made = FindMade(w.At);
                if (made == null) continue;
                i.ResetTimeout();
                i.StartInteract(made);
                w.Until = 0f;
            }
        }

        // A sandwich layer lying (not held, not in a slot) close to where the hand was.
        static Pickup FindMade(Vector3 at)
        {
            int n = Physics.OverlapSphereNonAlloc(at, 0.3f, Near, ~0, QueryTriggerInteraction.Ignore);
            Pickup best = null; float bestD = float.MaxValue;
            for (int k = 0; k < n; k++)
            {
                Pickup p = Near[k] != null ? Near[k].GetComponentInParent<Pickup>() : null;
                if (p == null || p.Entity == null || p.Dock != null || p.IsInteractedWith || !Main.Kitchen.IsStackResult(Compat.PrefabName(p.Entity))) continue;
                float d = (p.transform.position - at).sqrMagnitude;
                if (d < bestD) { bestD = d; best = p; }
            }
            return best;
        }
    }
}
