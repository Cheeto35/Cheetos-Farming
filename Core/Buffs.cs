using System;
using System.Collections.Generic;
using System.Linq;

namespace CheetosFarming
{
    // Which dish effects each player has and until when. Effects from different dishes stack; eating the same dish
    // again restarts its timer instead of adding a second copy.
    public sealed class BuffBook
    {
        readonly Dictionary<string, Dictionary<string, double>> _until = new Dictionary<string, Dictionary<string, double>>();
        readonly Dictionary<string, double> _wellFedUntil = new Dictionary<string, double>();

        // Records an eaten dish. Returns true if the player already had this dish's effect (so the old one must go).
        public bool Eat(string player, string dish, double now, double buffSeconds, double wellFedSeconds)
        {
            Dictionary<string, double> mine;
            if (!_until.TryGetValue(player, out mine)) _until[player] = mine = new Dictionary<string, double>();
            double was;
            bool had = mine.TryGetValue(dish, out was) && was > now;
            mine[dish] = now + buffSeconds;
            double fed;
            if (wellFedSeconds > 0 && (!_wellFedUntil.TryGetValue(player, out fed) || fed < now + wellFedSeconds)) _wellFedUntil[player] = now + wellFedSeconds;
            return had;
        }

        public bool Has(string player, string dish, double now)
        {
            Dictionary<string, double> mine;
            double u;
            return _until.TryGetValue(player, out mine) && mine.TryGetValue(dish, out u) && u > now;
        }

        public IEnumerable<string> Active(string player, double now)
        {
            Dictionary<string, double> mine;
            if (!_until.TryGetValue(player, out mine)) return new string[0];
            return mine.Where(kv => kv.Value > now).Select(kv => kv.Key).ToList();
        }

        public bool WellFed(string player, double now) { double u; return _wellFedUntil.TryGetValue(player, out u) && u > now; }

        public double WellFedLeft(string player, double now) { double u; return _wellFedUntil.TryGetValue(player, out u) ? Math.Max(0, u - now) : 0; }

        // Forget effects that ran out.
        public void Prune(double now)
        {
            foreach (var kv in _until.ToList())
            {
                foreach (string d in kv.Value.Where(x => x.Value <= now).Select(x => x.Key).ToList()) kv.Value.Remove(d);
                if (kv.Value.Count == 0) _until.Remove(kv.Key);
            }
            foreach (string p in _wellFedUntil.Where(x => x.Value <= now).Select(x => x.Key).ToList()) _wellFedUntil.Remove(p);
        }
    }

    // Slower hunger: the game takes one point of fullness at a time. While a player is well fed we give back a share
    // of every point lost, carrying the fraction over so the average is exact.
    public static class Hunger
    {
        public static int Refund(ref double carry, double lost, double share)
        {
            if (lost <= 0 || share <= 0) return 0;
            carry += lost * Math.Min(1.0, share);
            int back = (int)Math.Floor(carry + 1e-9);
            carry -= back;
            return back;
        }
    }
}
