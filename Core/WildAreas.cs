using System;
using System.Collections.Generic;
using System.Linq;

namespace CheetosFarming
{
    // A place where crops grow wild: a circle on the ground (x, z) holding at most Max of them.
    public sealed class WildArea
    {
        public string Name;
        public double X, Z, Radius;
        public int Max;
        public WildArea(string name, double x, double z, double radius, int max) { Name = name; X = x; Z = z; Radius = radius; Max = max; }

        public double Distance(double x, double z) { return Math.Sqrt((x - X) * (x - X) + (z - Z) * (z - Z)); }
        public bool Contains(double x, double z) { return Distance(x, z) <= Radius; }
    }

    // The only places crops grow wild (found from the world's own area markers): beside the kitchen hall and the upper
    // town well, the Upper Town Farmlands before the archery shrine, and the five Hebios (bandit) camps.
    public static class WildAreas
    {
        public static readonly IList<WildArea> All = new List<WildArea>
        {
            new WildArea("Kitchen and well", -862, 136, 30, 6),
            new WildArea("Upper Town Farmlands", -849, 253, 45, 12),
            new WildArea("Hebios Camp A", -384, -176, 25, 4),
            new WildArea("Hebios Camp B", -305, -130, 25, 4),
            new WildArea("Hebios Camp C", -148, 4, 25, 4),
            new WildArea("Hebios Camp D", -101, -143, 25, 4),
            new WildArea("Hebios Camp E", -113, 215, 25, 4),
        }.AsReadOnly();

        // The area this point is in (null: none).
        public static WildArea Inside(double x, double z) { return All.FirstOrDefault(a => a.Contains(x, z)); }

        // Areas whose edge is within reach of this point.
        public static IEnumerable<WildArea> Near(double x, double z, double reach) { return All.Where(a => a.Distance(x, z) - a.Radius <= reach); }
    }
}
