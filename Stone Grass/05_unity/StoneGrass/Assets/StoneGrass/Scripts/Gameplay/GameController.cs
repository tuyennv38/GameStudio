// GameController: port of src/gameplay/GameController.js. Plain C# (no UnityEngine) so it also runs offline (offline_parity.mjs).
// Port rules (what keeps it bit-identical to the three.js build): double everywhere, formulas line by line, same order of
// operations, events raised in the same order as bus.emit in JS.
// States: "Idle" (tutorial, waiting for the first drag) -> "Mowing" <-> "Selling". There is no Win/Lose (spec NOT_OBSERVED).
using System;

namespace StoneGrass
{
    public interface IGameInput
    {
        double DirX { get; }
        double DirZ { get; }
        bool Touching { get; }
        void Update(double dt);
        bool ConsumeTouchStart();
        void Reset();
        void Sync();
    }

    // flying-block pool entry (allocated once, no per-block objects at runtime)
    public sealed class FlyingBlock { public bool Active; public double T, Sx, Sz; public int Slot; }

    public sealed class GameController
    {
        public readonly GameEvents Events; public readonly LevelModel Level; public IGameInput Input;
        public readonly FlyingBlock[] Flying;
        public int SawCount;

        public string State; public double Time, X, Z, Heading, Speed;
        public int Gauge; public bool Full; public int Coins, Collected;
        public int Air; public int Sales; public int Sold;
        public double SawX, SawZ;
        private double _blockAcc; private int _queue; private double _cubeCd;
        private double _sellAcc, _payAcc, _payT;
        private readonly Rng _rng;

        public GameController(GameEvents events, LevelModel level, IGameInput input, Rng rng = null)
        {
            Events = events; Level = level; Input = input; _rng = rng;
            Flying = new FlyingBlock[GameConfig.GaugePoolSize];
            for (int i = 0; i < Flying.Length; i++) Flying[i] = new FlyingBlock();
            SawCount = GameConfig.SawsStartCount;
            Reset();
        }

        public void Reset()
        {
            Level.Reset();
            var lv = Level;
            State = "Idle";
            Time = 0;
            X = lv.Start.X; Z = lv.Start.Z; Heading = GameConfig.MowerStartHeading; Speed = 0;
            Gauge = 0; Full = false;
            Coins = 0; Collected = 0;
            _blockAcc = 0; _queue = 0;
            _cubeCd = 0; Air = 0;
            for (int i = 0; i < Flying.Length; i++) Flying[i].Active = false;
            _sellAcc = 0; _payAcc = 0; _payT = 0; Sold = 0; Sales = 0;
            SawX = X; SawZ = Z;
            Events.EmitReset();
            Events.EmitState(State);
        }

        private void SetState(string s) { State = s; Events.EmitState(s); }

        public void SetSawCount(int n) { SawCount = n < 1 ? 1 : (n > 3 ? 3 : n); }

        // Saw centre i in gameplay axes. right vector = (cos h, -sin h).
        public void SawPos(int i, out double x, out double z)
        {
            double lat = GameConfig.SawsLateral[SawCount][i], f = GameConfig.SawsForward;
            double s = Math.Sin(Heading), c = Math.Cos(Heading);
            x = X + s * f + c * lat;
            z = Z + c * f - s * lat;
        }

        public void Tick(double dt)
        {
            dt = Math.Min(dt, 0.05);
            Input.Update(dt);
            if (State == "Idle")
            {
                if (Input.ConsumeTouchStart()) SetState("Mowing");
                return;
            }
            Time += dt;
            MoveMower(dt);
            CutGrass();
            LaunchBlocks(dt);
            LandBlocks(dt);
            CheckSell();
            Sell(dt);
        }

        private void MoveMower(double dt)
        {
            double dx = Input.DirX, dz = Input.DirZ;
            double mag = Math.Sqrt(dx * dx + dz * dz);
            double target = 0;
            if (mag > GameConfig.MowerDeadzone)
            {
                double want = Math.Atan2(dx, dz);
                double d = want - Heading;
                while (d > Math.PI) d -= 2 * Math.PI;
                while (d < -Math.PI) d += 2 * Math.PI;
                double step = GameConfig.MowerTurnRate * dt;
                Heading += d > step ? step : (d < -step ? -step : d);
                target = GameConfig.MowerSpeed;
            }
            double a = GameConfig.MowerAccel * dt;
            if (Speed < target) Speed = Math.Min(target, Speed + a); else Speed = Math.Max(target, Speed - a);
            X += Math.Sin(Heading) * Speed * dt;
            Z += Math.Cos(Heading) * Speed * dt;
            var b = Level.Bounds;
            if (X < b.XMin) X = b.XMin; else if (X > b.XMax) X = b.XMax;
            if (Z < b.ZMin) Z = b.ZMin; else if (Z > b.ZMax) Z = b.ZMax;
        }

        // FEEL-01: every uncut cell touched by a saw is cut at once; cut cells turn into blocks at gauge.yieldPerCell each.
        private void CutGrass()
        {
            int cells = 0;
            for (int i = 0; i < SawCount; i++)
            {
                double px, pz; SawPos(i, out px, out pz);
                cells += Level.Field.CutDisc(px, pz, GameConfig.SawsRadius);
                if (i == 0 || cells > 0) { SawX = px; SawZ = pz; }
            }
            if (cells > 0)
            {
                if (Full) { _blockAcc = 0; return; } // GAP: cutting while full (NOT_OBSERVED) gives nothing
                _blockAcc += cells * GameConfig.GaugeYieldPerCell;
                int whole = (int)Math.Floor(_blockAcc);
                _queue += whole; _blockAcc -= whole;
            }
        }

        // FEEL-02: one block leaves the saw every spawnInterval while blocks are queued.
        private void LaunchBlocks(double dt)
        {
            if (_cubeCd > 0) _cubeCd -= dt;
            while (_queue > 0 && _cubeCd <= 0)
            {
                if (Gauge + Air >= GameConfig.GaugeMax) { _queue = 0; break; }
                FlyingBlock c = null;
                for (int i = 0; i < Flying.Length; i++) if (!Flying[i].Active) { c = Flying[i]; break; }
                if (c == null) { _queue = 0; break; }
                c.Active = true; c.T = 0; c.Sx = SawX; c.Sz = SawZ; c.Slot = Gauge + Air;
                Air++; _queue--; _cubeCd += GameConfig.GaugeSpawnInterval;
                Events.EmitBlockLaunched(c.Slot);
            }
            if (_queue == 0 && _cubeCd < 0) _cubeCd = 0;
        }

        private void LandBlocks(double dt)
        {
            for (int i = 0; i < Flying.Length; i++)
            {
                var c = Flying[i];
                if (!c.Active) continue;
                c.T += dt / GameConfig.GaugeFlight;
                if (c.T >= 1)
                {
                    c.Active = false; Air--;
                    Gauge++; Collected++;
                    Events.EmitGaugeChanged(Gauge);
                    if (Gauge >= GameConfig.GaugeMax && !Full) { Full = true; Events.EmitGaugeFull(Gauge); }
                }
            }
        }

        private void CheckSell()
        {
            if (State == "Mowing" && Gauge > 0 && Level.InPad(X, Z))
            {
                _sellAcc = 0; _payAcc = 0; _payT = 0; Sold = 0;
                SetState("Selling");
                Events.EmitSellStart(Gauge);
            }
        }

        // FEEL-04: the tower drains into the funnel; coins are paid in steps of payBatch.
        private void Sell(double dt)
        {
            if (State != "Selling") return;
            if (!Level.InPad(X, Z)) { SetState("Mowing"); Events.EmitSellCancel(); return; }
            _sellAcc += GameConfig.SellBlocksPerSec * dt;
            int n = (int)Math.Floor(_sellAcc);
            if (n > Gauge) n = Gauge;
            _sellAcc -= Math.Floor(_sellAcc);
            if (n > 0)
            {
                Gauge -= n; Sold += n; _payAcc += n * GameConfig.SellCoinPerBlock;
                if (Full && Gauge < GameConfig.GaugeMax) Full = false;
                Events.EmitSellBlocks(n, Gauge);
                Events.EmitGaugeChanged(Gauge);
            }
            _payT += dt;
            bool done = Gauge == 0;
            if (_payT >= GameConfig.SellPayBatch || done)
            {
                _payT = 0;
                int gain = (int)Math.Floor(_payAcc);
                if (gain > 0) { _payAcc -= gain; Coins += gain; Events.EmitSellPaid(gain, Coins); }
            }
            if (done)
            {
                Sales++;
                Events.EmitSellDone(Sold, Coins);
                SetState("Mowing");
            }
        }

        public void Restart() { Reset(); }
    }
}
