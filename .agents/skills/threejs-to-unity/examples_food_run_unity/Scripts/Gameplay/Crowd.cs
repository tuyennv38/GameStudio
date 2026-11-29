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
        // hex-packed lattice sorted from the centre outwards (in units of one unit size); shape from the video (see GameConfig)
        private static readonly double[] LatX, LatZ;
        static Crowd()
        {
            var pts = new List<KeyValuePair<double, double>>();
            for (int r = -40; r <= 40; r++)
                for (int c = -32; c <= 32; c++)
                    pts.Add(new KeyValuePair<double, double>(c + (Math.Abs(r) % 2 != 0 ? 0.5 : 0), r * GameConfig.RowDz));
            double k = GameConfig.DepthStretch;
            var sorted = pts.OrderBy(p => p.Key * p.Key + (p.Value / k) * (p.Value / k)).ThenBy(p => p.Key).ToList(); // stable, like JS sort
            LatX = sorted.Select(p => p.Key).ToArray();
            LatZ = sorted.Select(p => p.Value).ToArray();
        }

        private readonly Rng _rng;
        private double _push;
        public List<Unit> Units = new List<Unit>();
        private int _nextId = 1;

        private readonly double _floor, _hold; // per level: units keep size `floor` instead of shrinking further; past `hold` units the pack keeps its width
        private readonly double _roadHalf; // half width of the road: a big pack fills the lane edge to edge, extra units line up along z; pushed against a wall the units slide forward (Update)
        private int _frN = -1; private double _frVal;
        public Crowd(Rng rng, double floor = -1, double hold = double.PositiveInfinity, double roadHalf = double.PositiveInfinity)
        { _rng = rng; _floor = floor < 0 ? GameConfig.UnitSizeMin : floor; _hold = hold; _roadHalf = roadHalf; }
        public int Count { get { return Units.Count; } }

        public double UnitSize(int n = -1)
        {
            if (n < 0) n = Count;
            double s = Math.Max(_floor, GameConfig.UnitSizeMax / (1 + GameConfig.UnitSizeShrink * Math.Sqrt(Math.Max(0, n - 1))));
            if (n > _hold) s = _floor * Math.Sqrt(_hold / n); // big crowds: shrink only as much as needed to stay inside the road
            return Math.Min(GameConfig.UnitSizeMax, Math.Max(GameConfig.UnitSizeMin, s));
        }
        public double UnitRadius() { return UnitSize() * GameConfig.UnitRadiusScale; }

        public double FormationRadius(int n = -1)
        {
            if (n < 0) n = Count;
            if (n == _frN) return _frVal;
            int i = Nth(Math.Max(1, n), UnitSize(n));
            _frN = n; _frVal = UnitSize(n) * (Math.Sqrt(LatX[i] * LatX[i] + LatZ[i] * LatZ[i]) + 0.6);
            return _frVal;
        }

        // slot of unit i; u = unit size * packing is computed once per layout (not once per unit)
        private static void Slot(int i, double u, out double x, out double z)
        {
            if (i < LatX.Length) { x = LatX[i] * u; z = LatZ[i] * u; return; }
            double r = u * 0.62 * Math.Sqrt(i), a = i * Golden;
            x = r * Math.Cos(a); z = r * Math.Sin(a) * GameConfig.DepthSquash;
        }

        // widest slot centre allowed for units of this size: the whole lane minus the steering margin, the unit's own half width and a hair
        private double Limit(double size) { return Math.Max(0, _roadHalf - GameConfig.WallMargin - size * 0.5); }

        // lattice index of the n-th point that fits inside the lane
        private int Nth(int n, double size)
        {
            double L = Limit(size) / (size * GameConfig.Packing); int cnt = 0;
            for (int j = 0; j < LatX.Length; j++) if (Math.Abs(LatX[j]) <= L && ++cnt == n) return j;
            return LatX.Length - 1;
        }

        // slots in lattice order, skipping the points wider than the lane: a big crowd fills the lane, then grows along z
        private void Relayout()
        {
            int n = Units.Count;
            double size = UnitSize(n), u = size * GameConfig.Packing, L = Limit(size) / u; int j = 0;
            for (int i = 0; i < n; i++)
            {
                while (j < LatX.Length && Math.Abs(LatX[j]) > L) j++;
                var un = Units[i];
                if (j < LatX.Length) { un.Tx = LatX[j] * u; un.Tz = LatZ[j] * u; j++; }
                else Slot(i, u, out un.Tx, out un.Tz); // fallback for absurdly large crowds
            }
            _frN = -1;
        }

        // Units are pooled: a crowd that grows and shrinks all the time (saws, boss, gates) never allocates after warm-up.
        private readonly Stack<Unit> _pool = new Stack<Unit>();
        private readonly HashSet<int> _removeSet = new HashSet<int>();
        private readonly List<int> _removed = new List<int>();

        // new units are born at the centre and spill outwards (gate bloom)
        public int[] Add(int n, bool burst = true)
        {
            var ids = new int[n]; // handed to the views through GateApplied (one small array per gate)
            bool first = Units.Count == 0;
            if (Units.Capacity < Units.Count + n) Units.Capacity = Units.Count + n;
            for (int k = 0; k < n; k++)
            {
                int id = _nextId++;
                const double jitter = 0.05;
                var u = _pool.Count > 0 ? _pool.Pop() : new Unit();
                u.Id = id; u.Tx = u.Tz = 0; u.Air = null; u.PadDone = false;
                bool b = burst && !first;
                u.Ox = b ? (_rng.Next() - 0.5) * jitter : 0;
                u.Oz = b ? (_rng.Next() - 0.5) * jitter : 0;
                u.Delay = b ? _rng.Next() * GameConfig.BloomStagger : 0;
                u.Age = b ? 0 : 99;
                Units.Add(u);
                ids[k] = id;
            }
            Relayout();
            if (!burst || first) { for (int i = 0; i < Units.Count; i++) { var u = Units[i]; u.Ox = u.Tx; u.Oz = u.Tz; } }
            else _push = GameConfig.PushTime; // the whole pack is pushed outward quickly while the newcomers spill out
            return ids;
        }

        // removes the units with these ids (in place, order kept). The returned list is reused by the next call:
        // read it before removing again. Ids are returned in crowd order.
        public List<int> Remove(List<int> ids)
        {
            _removeSet.Clear(); for (int i = 0; i < ids.Count; i++) _removeSet.Add(ids[i]);
            _removed.Clear();
            int w = 0;
            for (int r = 0; r < Units.Count; r++)
            {
                var u = Units[r];
                if (_removeSet.Contains(u.Id)) { _removed.Add(u.Id); _pool.Push(u); }
                else Units[w++] = u;
            }
            Units.RemoveRange(w, Units.Count - w);
            Relayout();
            return _removed;
        }

        public void Update(double dt, double groupX = 0)
        {
            double kBase = 1 - Math.Exp(-(_push > 0 ? GameConfig.PushRate : GameConfig.EaseRate) * dt);
            if (_push > 0) _push -= dt;
            double kBloom = 1 - Math.Exp(-GameConfig.BloomRate * dt);
            double xMax = Math.Max(0, _roadHalf - GameConfig.WallMargin - UnitSize() * 0.5), spread = GameConfig.WallSpread;
            for (int i = 0; i < Units.Count; i++)
            {
                var u = Units[i];
                if (u.Delay > 0) { u.Delay -= dt; continue; }
                u.Age += dt;
                double k = u.Age < GameConfig.BloomTime ? kBloom : kBase;
                // wall squeeze: a slot that would end up past a wall is moved onto the wall and slid forward by the overshoot
                double ex = u.Tx, ez = u.Tz, wx = groupX + ex;
                if (wx > xMax) { ez += (wx - xMax) * spread; ex = xMax - groupX; }
                else if (wx < -xMax) { ez += (-xMax - wx) * spread; ex = -xMax - groupX; }
                u.Ox += (ex - u.Ox) * k;
                u.Oz += (ez - u.Oz) * k;
            }
        }
    }
}
