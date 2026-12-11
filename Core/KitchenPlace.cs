using System;
using System.Collections.Generic;
using System.Globalization;

namespace CheetosFarming
{
    // Where the town kitchen stands, kept in kitchen-place.txt:
    //   v1|x|y|z|yaw|despawned|entityId
    // X/Y/Z is the middle of the entrance on the ground. Yaw points from the door into the building (degrees,
    // 0 = +z, turning toward +x, like Unity's y rotation). EntityId is the house entity the server last spawned.
    public sealed class KitchenPlace
    {
        public double X, Y, Z, Yaw;
        public bool Despawned;
        public uint EntityId;

        // The house's floor is this far above the ground (clear of the grass; it was 0.6 until grass poked through).
        public const double FloorLift = 0.7;

        // A house standing lower than that (built before it was raised) is rebuilt.
        public static bool TooLow(double houseY, double groundY) { return houseY < groundY + FloorLift - 0.05; }

        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        // The spot the owner chose: the meadow between the Town Hall and the archery shrine.
        public static KitchenPlace Default { get { return FromPlayer(-854.313, 160.998, 142.731, -0.750825, 0.653861); } }

        // A player standing doorDistance in front of the entrance, facing it (fx, fz: their facing on the ground).
        public static KitchenPlace FromPlayer(double px, double py, double pz, double fx, double fz, double doorDistance = 3)
        {
            double len = Math.Sqrt(fx * fx + fz * fz);
            if (len < 1e-6) { fx = 0; fz = 1; len = 1; }
            fx /= len; fz /= len;
            double yaw = Math.Atan2(fx, fz) * 180 / Math.PI;
            if (yaw < 0) yaw += 360;
            return new KitchenPlace { X = px + fx * doorDistance, Y = py, Z = pz + fz * doorDistance, Yaw = yaw };
        }

        // The point depth/2 in from the entrance, along Yaw.
        public static void Center(KitchenPlace p, double depth, out double cx, out double cz)
        {
            double r = p.Yaw * Math.PI / 180;
            cx = p.X + Math.Sin(r) * depth / 2;
            cz = p.Z + Math.Cos(r) * depth / 2;
        }

        public string Serialize()
        {
            return "# Cheetos Farming: where the town kitchen stands (farm kitchen move changes it).\n"
                + "v1|" + X.ToString("R", Inv) + "|" + Y.ToString("R", Inv) + "|" + Z.ToString("R", Inv) + "|" + Yaw.ToString("R", Inv)
                + "|" + (Despawned ? "1" : "0") + "|" + EntityId.ToString(Inv) + "\n";
        }

        // No file (empty text) means the default spot. A file that can't be read gives the default spot and a warning.
        public static KitchenPlace Parse(string text, List<string> warnings)
        {
            if (string.IsNullOrEmpty(text) || text.Trim().Length == 0) return Default;
            foreach (string raw in text.Replace("\r", "").Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                string[] f = line.Split('|');
                double x, y, z, yaw;
                uint id;
                if (f.Length == 7 && f[0] == "v1" && D(f[1], out x) && D(f[2], out y) && D(f[3], out z) && D(f[4], out yaw)
                    && (f[5] == "0" || f[5] == "1") && uint.TryParse(f[6], NumberStyles.Integer, Inv, out id))
                    return new KitchenPlace { X = x, Y = y, Z = z, Yaw = yaw, Despawned = f[5] == "1", EntityId = id };
                break;
            }
            warnings.Add("kitchen-place.txt couldn't be read; using the default spot");
            return Default;
        }

        static bool D(string s, out double v) { return double.TryParse(s, NumberStyles.Float, Inv, out v); }
    }
}
