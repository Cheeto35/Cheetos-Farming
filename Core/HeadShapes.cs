using System;
using System.Collections.Generic;
using System.Linq;

namespace CheetosFarming
{
    // Shapes made from the tool head models.
    public static class HeadShapes
    {
        // The hoe as its blank is cast, for its mould's picture: the blade (the part hanging down across the end of
        // the neck, z above Cut) turned a quarter about x so it carries straight on past the end of the neck, lying
        // flat. A copy; the model itself is left as it is.
        const float Cut = 0.05f;
        public static ObjObject UnfoldHoe(ObjObject hoe)
        {
            var blade = new List<int>();
            for (int i = 0; i < hoe.Positions.Count; i++) if (hoe.Positions[i].Z > Cut) blade.Add(i);
            var copy = new ObjObject { Name = hoe.Name + " unfolded" };
            copy.Positions.AddRange(hoe.Positions);
            copy.Normals.AddRange(hoe.Normals);
            copy.Uvs.AddRange(hoe.Uvs);
            copy.PositionIndex.AddRange(hoe.PositionIndex);
            foreach (ObjSubmesh s in hoe.Submeshes)
            {
                var m = new ObjSubmesh { Material = s.Material };
                m.Triangles.AddRange(s.Triangles);
                copy.Submeshes.Add(m);
            }
            if (blade.Count == 0) return copy;
            float yEnd = hoe.Positions.Max(p => p.Y);
            float z0 = blade.Min(i => hoe.Positions[i].Z);
            float yMid = (blade.Min(i => hoe.Positions[i].Y) + blade.Max(i => hoe.Positions[i].Y)) / 2;
            foreach (int i in blade)
            {
                V3 p = hoe.Positions[i], n = hoe.Normals[i];
                // (y, z) -> (z, -y): a quarter turn about x, so faces keep facing out.
                copy.Positions[i] = new V3(p.X, yEnd + (p.Z - z0), -(p.Y - yMid));
                copy.Normals[i] = new V3(n.X, n.Z, -n.Y);
            }
            return copy;
        }
    }
}
