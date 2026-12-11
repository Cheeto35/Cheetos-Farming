using System.Collections.Generic;

namespace CheetosFarming
{
    // Water counts in whole sips (one sip is what the game's glass potion bottle holds). The game keeps a container's
    // water as a whole-number level; while a container pours on one thing (a plot, the mixing bowl), its level has to
    // drop by a full sip before that counts. A splash that stops short, or moves on to something else, counts nothing.
    public sealed class SipMeter
    {
        sealed class Pour { public string Target; public double From; }
        readonly Dictionary<int, Pour> _pours = new Dictionary<int, Pour>();

        // Pourer (its id) is pouring on target with its level now: how many whole sips went on it since last time.
        public int Poured(int pourer, string target, int level, int sip)
        {
            return Poured(pourer, target, (double)level, sip < 1 ? 1.0 : sip);
        }

        // The same with the water left counted in parts of a level (the level, less how far the next level on its
        // way out has got), and a sip that may be part of a level (the watering can's 0.3).
        public int Poured(int pourer, string target, double amount, double sip)
        {
            const double Slack = 1e-6;
            if (sip <= 0) sip = 1;
            Pour p;
            if (!_pours.TryGetValue(pourer, out p) || p.Target != target || amount > p.From + Slack)
            {
                _pours[pourer] = new Pour { Target = target, From = amount };
                return 0;
            }
            int sips = (int)System.Math.Floor((p.From - amount + Slack) / sip);
            if (sips < 0) sips = 0;
            p.From -= sips * sip;
            return sips;
        }

        // The pourer stopped (or isn't over anything): what it poured short of a sip is lost.
        public void Stop(int pourer) { _pours.Remove(pourer); }

        public int Count { get { return _pours.Count; } }
    }
}
