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
    }

    public sealed class GameController
    {
        public readonly LevelModel Level;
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

        public GameController(LevelModel level, GameEvents events, IGameInput input, Rng rng)
        {
            Level = level; Events = events; Input = input; _rng = rng;
            Reset();
        }

        public void Reset()
        {
            Level.Reset();
            Crowd = new Crowd(_rng);
            State = "Idle"; Time = 0; Z = 0; X = 0;
            _fightAcc = 0; _loseActive = false; _loseTimer = -1; _finishT = 0; _flags.Clear();
            _runEnded = false; _reachedEnd = false; _endT = 0;
            Coins = 0;
            Crowd.Add(Level.StartCount);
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
            if (State != "Idle") Crowd.Update(dt);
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
                var ids = Crowd.Add(after - before);
                g.Done = true; g.TakenSide = side;
                Events.EmitGateApplied(new GateAppliedArgs { GateIndex = g.Index, Side = side, Op = lane.Op, Value = lane.Value, Before = before, After = after, Ids = ids });
                Events.EmitCount(Crowd.Count);
            }
        }

        // ---- jump pad + gap ----------------------------------------------------------------
        // A unit on the pad takes off and flies over the gap; a grounded unit entering the gap falls and dies.
        private void CheckGaps()
        {
            var fell = new List<int>();
            bool bounced = false;
            foreach (var gap in Level.Gaps)
            {
                var p = gap.Pad; double landZ = Level.RampEndZ(gap) + Level.FlightLength(gap);
                foreach (var u in Crowd.Units)
                {
                    double wz = Z + u.Oz, wx = X + u.Ox;
                    bool air = u.Air != null && u.Air == gap.Id;
                    if (!air && !u.PadDone && wz >= p.Z && wz <= p.Z + p.Depth && wx >= p.XMin && wx <= p.XMax)
                    { u.Air = gap.Id; u.PadDone = true; bounced = true; }
                    if (u.Air != null && u.Air == gap.Id) { if (wz >= landZ) u.Air = null; }
                    else if (wz > gap.ZStart + 0.3 && wz < gap.ZEnd) fell.Add(u.Id);
                }
            }
            if (bounced) Events.EmitPadBounce();
            if (fell.Count > 0) KillUnits(fell, "fall");
        }

        public bool IsAirborne(Unit u)
        {
            if (u.Air == null) return false;
            var gap = Level.FindGap(u.Air);
            return gap != null && Level.JumpOffset(gap, Z + u.Oz) > 0.35;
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
                var hits = new List<KeyValuePair<int, double>>();
                foreach (var s in Level.Saws)
                {
                    double sx = Level.SawX(s, Time);
                    foreach (var u in Crowd.Units)
                    {
                        if (IsAirborne(u)) continue;
                        double dx = X + u.Ox - sx, dz = Z + u.Oz - s.Z;
                        double d2 = dx * dx + dz * dz;
                        if (d2 < (s.Radius + r) * (s.Radius + r) && !hits.Any(h => h.Key == u.Id)) hits.Add(new KeyValuePair<int, double>(u.Id, d2));
                    }
                }
                if (hits.Count > 0)
                {
                    int cap = Math.Max(GameConfig.SawMinPerTick, (int)Math.Ceiling(GameConfig.SawFraction * Crowd.Count));
                    KillUnits(hits.OrderBy(h => h.Value).Take(cap).Select(h => h.Key).ToList(), "saw");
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
            _fightAcc += dt;
            while (_fightAcc >= GameConfig.FightTick && State == "Fighting")
            {
                _fightAcc -= GameConfig.FightTick;
                b.Hp -= GameConfig.FightPerTick;
                Events.EmitBossCount(Math.Max(0, b.Hp), b.Count);
                var units = Crowd.Units.OrderByDescending(u => u.Oz).Take(Math.Min(GameConfig.FightPerTick, Crowd.Count)).Select(u => u.Id).ToList();
                KillUnits(units, "boss");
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
                        var ids = Crowd.Units.OrderByDescending(u => u.Oz).Take(b.Hp).Select(u => u.Id).ToList();
                        b.Broken = true;
                        KillUnits(ids, "barrier");
                        Events.EmitBarrierBreak(b.Index, b.Label, b.Hp);
                    }
                    else
                    {
                        KillUnits(Crowd.Units.Select(u => u.Id).ToList(), "barrier");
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
