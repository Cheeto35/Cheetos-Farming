using System;

namespace CheetosFarming
{
    // Farm time: seconds the server has been running, added up over every run. Time while the server is off doesn't
    // count, so a restart or an outage never finishes every farm or dries every plot. Saved to clock.txt.
    public sealed class FarmClock
    {
        readonly double _saved;
        double _skipped;
        readonly double _start;
        readonly Func<double> _realtime;

        public FarmClock(double savedSeconds, Func<double> realtime)
        {
            _saved = savedSeconds < 0 ? 0 : savedSeconds;
            _realtime = realtime;
            _start = realtime();
        }

        public double Now { get { return _saved + _skipped + Math.Max(0, _realtime() - _start); } }

        // Testing only (farmdev skip): moves farm time forward.
        public void Skip(double seconds) { if (seconds > 0) _skipped += seconds; }

        // Raises the clock to at least t (the plots' newest timestamp), so a lost clock.txt can't freeze farms.
        public void AtLeast(double t) { double now = Now; if (t > now) _skipped += t - now; }

        // The value to write to clock.txt.
        public double SavedSeconds() { return Now; }
    }
}
