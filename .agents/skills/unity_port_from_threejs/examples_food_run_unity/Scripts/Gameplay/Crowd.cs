// Crowd: the group of burger units. Pure logic, port of src/gameplay/Crowd.js.
// Offsets are relative to the group centre in gameplay space (x right, z forward).
using System;
using System.Collections.Generic;
using System.Linq;

namespace FoodRun
{
    public sealed class Unit
    {
        public int Id;
        public double Ox, Oz, Tx, Tz, Delay, Age;
        public string Air;      // gap id while the unit is jumping, else null
        public bool PadDone;
    }

    public sealed class Crowd
    {
        private const double Golden = 2.39996323;
        private const double RowDz = 0.6;

        // hex-packed lattice sorted from the centre outwards (in units of one unit size)
        private static readonly double[] LatX, LatZ;
        static Crowd()
        {
            var pts = new List<KeyValuePair<double, double>>();
            for (int r = -26; r <= 26; r++)
                for (int c = -30; c <= 30; c++)
                    pts.Add(new KeyValuePair<double, double>(c + (Math.Abs(r) % 2 != 0 ? 0.5 : 0), r * RowDz));
            var sorted = pts.OrderBy(p => p.Key * p.Key + p.Value * p.Value).ThenBy(p => p.Key).ToList(); // stable, like JS sort
            LatX = sorted.Select(p => p.Key).ToArray();
            LatZ = sorted.Select(p => p.Value).ToArray();
        }

        private readonly Rng _rng;
        public List<Unit> Units = new List<Unit>();
        private int _nextId = 1;

        public Crowd(Rng rng) { _rng = rng; }
        public int Count { get { return Units.Count; } }

        public double UnitSize(int n = -1)
        {
            if (n < 0) n = Count;
            double s = GameConfig.UnitSizeMax / (1 + GameConfig.UnitSizeShrink * Math.Sqrt(Math.Max(0, n - 1)));
            return Math.Min(GameConfig.UnitSizeMax, Math.Max(GameConfig.UnitSizeMin, s));
        }
        public double UnitRadius() { return UnitSize() * GameConfig.UnitRadiusScale; }

        public double FormationRadius(int n = -1)
        {
            if (n < 0) n = Count;
            int i = Math.Min(Math.Max(1, n), LatX.Length) - 1;
            return UnitSize(n) * (Math.Sqrt(LatX[i] * LatX[i] + LatZ[i] * LatZ[i]) + 0.6);
        }

        private void Slot(int i, int n, out double x, out double z)
        {
            double u = UnitSize(n) * GameConfig.Packing;
            if (i < LatX.Length) { x = LatX[i] * u; z = LatZ[i] * u; return; }
            double r = u * 0.62 * Math.Sqrt(i), a = i * Golden;
            x = r * Math.Cos(a); z = r * Math.Sin(a) * GameConfig.DepthSquash;
        }

        private void Relayout()
        {
            int n = Units.Count;
            for (int i = 0; i < n; i++) { Slot(i, n, out Units[i].Tx, out Units[i].Tz); }
        }

        // new units are born at the centre and spill outwards (gate bloom)
        public int[] Add(int n, bool burst = true)
        {
            var ids = new int[n];
            bool first = Units.Count == 0;
            for (int k = 0; k < n; k++)
            {
                int id = _nextId++;
                const double jitter = 0.05;
                var u = new Unit { Id = id };
                bool b = burst && !first;
                u.Ox = b ? (_rng.Next() - 0.5) * jitter : 0;
                u.Oz = b ? (_rng.Next() - 0.5) * jitter : 0;
                u.Delay = b ? _rng.Next() * GameConfig.BloomStagger : 0;
                u.Age = b ? 0 : 99;
                Units.Add(u);
                ids[k] = id;
            }
            Relayout();
            if (!burst || first) foreach (var u in Units) { u.Ox = u.Tx; u.Oz = u.Tz; }
            return ids;
        }

        public List<int> Remove(IEnumerable<int> ids)
        {
            var set = new HashSet<int>(ids);
            var removed = Units.Where(u => set.Contains(u.Id)).Select(u => u.Id).ToList();
            Units = Units.Where(u => !set.Contains(u.Id)).ToList();
            Relayout();
            return removed;
        }

        public void Update(double dt)
        {
            double kBase = 1 - Math.Exp(-GameConfig.EaseRate * dt);
            double kBloom = 1 - Math.Exp(-GameConfig.BloomRate * dt);
            foreach (var u in Units)
            {
                if (u.Delay > 0) { u.Delay -= dt; continue; }
                u.Age += dt;
                double k = u.Age < GameConfig.BloomTime ? kBloom : kBase;
                u.Ox += (u.Tx - u.Ox) * k;
                u.Oz += (u.Tz - u.Oz) * k;
            }
        }
    }
}
