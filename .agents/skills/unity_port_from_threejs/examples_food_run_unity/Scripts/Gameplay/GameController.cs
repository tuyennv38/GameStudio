// GameController: the whole M01 rule set as a state machine (port of src/gameplay/GameController.js).
// No rendering and no UnityEngine dependency other than none: runs in plain C# (and in EditMode tests).
// States: Idle -> Running <-> Fighting -> Finished -> Win | Lose
using System;
using System.Collections.Generic;
using System.Linq;

namespace FoodRun
{
    public interface IGameInput
    {
        void Update(double dt);
        double NormX { get; }            // 0 = left edge of the screen, 1 = right edge
        bool ConsumeTouchStart();
        void Reset();                    // a new run starts: the (relative) finger position is back in the middle
        void Sync(double normX);         // the game reports where the group really may be (road limit), so there is no dead zone
    }

    public sealed class GameController
    {
        public LevelModel Level { get; private set; }
        public readonly List<LevelModel> Levels;
        public int LevelIndex { get; private set; }
        public int LevelNumber { get { return LevelIndex + 1; } }
        public readonly GameEvents Events;
        public IGameInput Input;
        public Crowd Crowd;
        public string State;
        public double Time, X, Z;
        public int Coins;
        private readonly Rng _rng;

        private double _fightAcc, _finishT, _endT, _sawAcc;
        private double _loseTimer = -1; private bool _loseActive;
        private bool _runEnded, _reachedEnd;
        private readonly HashSet<string> _flags = new HashSet<string>();

        // scratch buffers reused every tick (no per-tick allocation in the hot paths)
        private readonly List<int> _ids = new List<int>();
        private readonly HashSet<int> _seen = new HashSet<int>();
        private struct Pick { public double Key; public int Order, Id; }
        private readonly List<Pick> _picks = new List<Pick>();
        private static readonly Comparison<Pick> ByKeyAsc = (a, b) => { int c = a.Key.CompareTo(b.Key); return c != 0 ? c : a.Order.CompareTo(b.Order); };   // stable, like LINQ OrderBy
        private static readonly Comparison<Pick> ByKeyDesc = (a, b) => { int c = b.Key.CompareTo(a.Key); return c != 0 ? c : a.Order.CompareTo(b.Order); };  // stable, like OrderByDescending

        // ids of the k units furthest forward (largest Oz); ties keep crowd order. Result in _ids.
        private List<int> PickFront(int k)
        {
            _ids.Clear();
            int n = Crowd.Units.Count; if (k > n) k = n;
            if (k >= n) { for (int i = 0; i < n; i++) _ids.Add(Crowd.Units[i].Id); return _ids; }
            _picks.Clear();
            for (int i = 0; i < n; i++) _picks.Add(new Pick { Key = Crowd.Units[i].Oz, Order = i, Id = Crowd.Units[i].Id });
            _picks.Sort(ByKeyDesc);
            for (int i = 0; i < k; i++) _ids.Add(_picks[i].Id);
            return _ids;
        }

        public GameController(LevelModel level, GameEvents events, IGameInput input, Rng rng) : this(new List<LevelModel> { level }, events, input, rng) { }

        // several levels: NextLevel() cycles through them
        public GameController(List<LevelModel> levels, GameEvents events, IGameInput input, Rng rng)
        {
            Levels = levels; LevelIndex = 0; Level = levels[0]; Events = events; Input = input; _rng = rng;
            Reset();
        }

        // switch level: views rebuild on LevelLoaded, then everything resets
        public void LoadLevel(int i) { LevelIndex = i; Level = Levels[i]; Events.EmitLevelLoaded(i, Level); Reset(); }
        public void NextLevel() { LoadLevel((LevelIndex + 1) % Levels.Count); }

        public void Reset()
        {
            Level.Reset();
            Crowd = new Crowd(_rng, Level.UnitSizeFloor, Level.UnitSizeHold, Level.RoadHalfWidth);
            State = "Idle"; Time = 0; Z = 0; X = 0;
            _fightAcc = 0; _loseActive = false; _loseTimer = -1; _finishT = 0; _flags.Clear();
            _runEnded = false; _reachedEnd = false; _endT = 0;
            Coins = 0;
            Crowd.Add(Level.StartCount);
            Input.Reset(); // relative drag: the new run starts with the finger "in the middle"
            Events.EmitReset();
            Events.EmitState(State);
            Events.EmitCount(Crowd.Count);
        }

        public double ClampX { get { return Level.RoadHalfWidth - GameConfig.ClampMargin; } }
        private void SetState(string s) { State = s; Events.EmitState(s); }

        public void Tick(double dt)
        {
            dt = Math.Min(dt, 0.05);
            Input.Update(dt);
            switch (State)
            {
                case "Idle": if (Input.ConsumeTouchStart()) SetState("Running"); break;
                case "Running": TickRunning(dt); break;
                case "Fighting": TickFighting(dt); break;
                case "Finished": TickFinished(dt); break;
            }
            if (State != "Idle") Crowd.Update(dt, X);
            if (_loseActive)
            {
                _loseTimer -= dt;
                if (_loseTimer <= 0) { _loseActive = false; SetState("Lose"); Events.EmitResultLose(); }
            }
        }

        // ---- movement ----------------------------------------------------------------------
        private void SteerX(double dt)
        {
            double hw = Level.RoadHalfWidth;
            double target = (Input.NormX - 0.5) * 2 * hw;
            target = Math.Max(-ClampX, Math.Min(ClampX, target));
            Input.Sync(target / (2 * hw) + 0.5); // keep the input inside the reachable range
            double k = 1 - Math.Exp(-dt / Math.Max(0.0001, GameConfig.FollowSmooth));
            X += (target - X) * k;
        }

        private void TickRunning(double dt)
        {
            Time += dt;
            SteerX(dt);
            double prev = Z;
            Z += GameConfig.RunSpeed * dt;
            CheckGates(prev);
            CheckGaps();
            CheckSaws(dt);
            if (State == "Lose" || _loseActive) return;
            CheckBoss();
            if (State == "Running" && Z >= Level.FinishZ) StartFinish();
        }

        // ---- gates -------------------------------------------------------------------------
        private void CheckGates(double prev)
        {
            foreach (var g in Level.Gates)
            {
                if (g.Done || !(prev < g.Z && Z >= g.Z)) continue;
                string side = X < 0 ? "left" : "right";
                var lane = side == "left" ? g.Left : g.Right;
                int before = Crowd.Count;
                int after = lane.Op == "add" ? before + lane.Value : before * lane.Value;
                if (after > Level.MaxCount) after = Level.MaxCount; // crowd cap
                var ids = Crowd.Add(after - before);
                g.Done = true; g.TakenSide = side;
                Events.EmitGateApplied(new GateAppliedArgs { GateIndex = g.Index, Side = side, Op = lane.Op, Value = lane.Value, Before = before, After = after, Ids = ids });
                Events.EmitCount(Crowd.Count);
            }
        }

        // ---- jump ramp + gap ---------------------------------------------------------------
        // The CROWD takes the ramp as a whole: when its centre reaches the ramp and is over it (margin = half the pack),
        // every unit leaves the ground together, flies the same arc (a function of the crowd's z) and lands together.
        // If the centre misses the ramp nobody jumps, and units that enter the gap fall.
        private void CheckGaps()
        {
            var fell = _ids; fell.Clear();
            bool bounced = false;
            foreach (var gap in Level.Gaps)
            {
                var p = gap.Pad; double landZ = Level.RampEndZ(gap) + Level.FlightLength(gap);
                if (gap.State == null && Z >= p.Z)
                {
                    double tol = Crowd.FormationRadius() * 0.5;
                    if (X >= p.XMin - tol && X <= p.XMax + tol)
                    {
                        gap.State = "air";
                        foreach (var u in Crowd.Units) { u.Air = gap.Id; u.PadDone = true; }
                        bounced = true;
                    }
                    else gap.State = "missed";
                }
                if (gap.State == "air" && Z >= landZ) { gap.State = "done"; foreach (var u in Crowd.Units) u.Air = null; } // the whole crowd lands together
                if (gap.State == "missed")
                    foreach (var u in Crowd.Units) { double wz = Z + u.Oz; if (wz > gap.ZStart + 0.3 && wz < gap.ZEnd) fell.Add(u.Id); }
            }
            if (bounced) Events.EmitPadBounce();
            if (fell.Count > 0) KillUnits(fell, "fall");
        }

        public bool IsAirborne(Unit u)
        {
            if (u.Air == null) return false;
            var gap = Level.FindGap(u.Air);
            return gap != null && Level.JumpOffset(gap, Z) > 0.35; // same height for every airborne unit (group arc)
        }

        // ---- saws --------------------------------------------------------------------------
        // Cut on a fixed tick; each tick removes at most max(min, ceil(fraction*count)) overlapped units.
        private void CheckSaws(double dt)
        {
            _sawAcc += dt;
            if (_sawAcc >= GameConfig.SawTick)
            {
                _sawAcc %= GameConfig.SawTick;
                double r = Crowd.UnitRadius();
                _picks.Clear(); _seen.Clear();
                foreach (var s in Level.Saws)
                {
                    double sx = Level.SawX(s, Time);
                    foreach (var u in Crowd.Units)
                    {
                        if (IsAirborne(u)) continue;
                        double dx = X + u.Ox - sx, dz = Z + u.Oz - s.Z;
                        double d2 = dx * dx + dz * dz;
                        if (d2 < (s.Radius + r) * (s.Radius + r) && _seen.Add(u.Id)) _picks.Add(new Pick { Key = d2, Order = _picks.Count, Id = u.Id });
                    }
                }
                if (_picks.Count > 0)
                {
                    int cap = Math.Max(GameConfig.SawMinPerTick, (int)Math.Ceiling(GameConfig.SawFraction * Crowd.Count));
                    _picks.Sort(ByKeyAsc);
                    _ids.Clear(); for (int i = 0; i < _picks.Count && i < cap; i++) _ids.Add(_picks[i].Id);
                    KillUnits(_ids, "saw");
                }
            }
            foreach (var s in Level.Saws)
            {
                if (s.Row && !s.Crossed && Z >= s.Z)
                {
                    s.Crossed = true;
                    if (s.Id == "row_0") Events.EmitCrowdSquash();
                }
            }
        }

        private void KillUnits(List<int> ids, string cause)
        {
            var removed = Crowd.Remove(ids);
            foreach (int id in removed) Events.EmitUnitKilled(id, cause);
            Events.EmitCount(Crowd.Count);
            if (Crowd.Count <= 0 && !_loseActive && State != "Lose" && State != "Finished" && State != "Win")
            {
                _loseActive = true; _loseTimer = GameConfig.LoseDelay;
                Events.EmitCrowdWiped();
            }
        }

        // ---- boss --------------------------------------------------------------------------
        private void CheckBoss()
        {
            var b = Level.Boss;
            if (!b.Alive) return;
            double stopZ = b.Z - b.Radius - GameConfig.FightStopGap;
            if (!b.Triggered && Z >= stopZ - 9) { b.Triggered = true; b.State = "angry"; Events.EmitBossState("angry"); }
            if (Z >= stopZ)
            {
                Z = stopZ; _fightAcc = 0; b.State = "panic";
                Events.EmitBossState("panic");
                SetState("Fighting");
            }
        }

        private void TickFighting(double dt)
        {
            SteerX(dt);
            if (_loseActive) return;
            var b = Level.Boss;
            int perTick = b.PerTick > 0 ? b.PerTick : GameConfig.FightPerTick; // levels with big crowds fight faster
            _fightAcc += dt;
            while (_fightAcc >= GameConfig.FightTick && State == "Fighting")
            {
                _fightAcc -= GameConfig.FightTick;
                b.Hp -= perTick;
                Events.EmitBossCount(Math.Max(0, b.Hp), b.Count);
                KillUnits(PickFront(perTick), "boss");
                if (b.Hp <= 0) { BossDies(); return; }
                if (Crowd.Count <= 0) { Events.EmitBossState("smile"); return; }
            }
        }

        private void BossDies()
        {
            var b = Level.Boss;
            b.Alive = false; b.Hp = 0;
            Events.EmitBossState("dead");
            SetState("Running");
        }

        // ---- finish ------------------------------------------------------------------------
        private void StartFinish()
        {
            _finishT = 0; _flags.Clear(); _runEnded = false; _endT = 0;
            SetState("Finished");
            Events.EmitWinFinish();
        }

        // After the finish line the crowd runs down the rainbow runway and rams the rank barriers.
        // A barrier costs `hp` units and splits in two when the crowd has enough; otherwise the crowd is used up.
        private void TickFinished(double dt)
        {
            _finishT += dt;
            SteerX(dt);
            X += (0 - X) * Math.Min(1, dt * 3);
            if (!_runEnded)
            {
                Z += GameConfig.RunSpeed * dt;
                foreach (var b in Level.Barriers)
                {
                    if (b.Broken || Z < b.Z - 0.4) continue;
                    if (Crowd.Count >= b.Hp)
                    {
                        var ids = PickFront(b.Hp);
                        b.Broken = true;
                        KillUnits(ids, "barrier");
                        Events.EmitBarrierBreak(b.Index, b.Label, b.Hp);
                    }
                    else
                    {
                        _ids.Clear(); for (int i = 0; i < Crowd.Units.Count; i++) _ids.Add(Crowd.Units[i].Id);
                        KillUnits(_ids, "barrier");
                        Z = b.Z - 0.4; _runEnded = true; _reachedEnd = false;
                        Events.EmitBarrierBlocked(b.Index, b.Label);
                        break;
                    }
                }
                if (!_runEnded && Z >= Level.RunwayEndZ) { Z = Level.RunwayEndZ; _runEnded = true; _reachedEnd = true; }
                if (_runEnded) _endT = 0;
                return;
            }
            _endT += dt;
            double t = _endT;
            if (_reachedEnd && t >= GameConfig.FriesPopAt && _flags.Add("fries")) Events.EmitWinFries();
            if (t >= GameConfig.CoinAt && _flags.Add("coin")) { Coins += Level.CoinsOnWin; Events.EmitWinCoin(Coins); }
            if (t >= GameConfig.CardAt && _flags.Add("card")) { SetState("Win"); Events.EmitResultWin(Coins, Level.GaugePercent); }
        }

        public void Restart() { Reset(); }
    }
}
