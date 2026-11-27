// LevelModel: runtime copy of level_m01.json (parsed with MiniJson so numbers stay double).
// Port of src/gameplay/LevelModel.js.
using System;
using System.Collections.Generic;
using static FoodRun.MiniJson;

namespace FoodRun
{
    public sealed class GateLane { public string Op; public int Value; }

    public sealed class GateModel
    {
        public int Index; public double Z; public GateLane Left, Right; public bool Done; public string TakenSide;
    }

    public sealed class SawModel
    {
        public string Id; public double Z, X, Radius; public bool HasPatrol; public double Amplitude, AngularSpeed, Phase;
        public bool ShowRing, Row, Crossed;
    }

    public sealed class PadModel { public double Z, Depth, XMin, XMax; }

    public sealed class GapModel
    {
        public string Id; public string State; /* null|air|done|missed: how the CROWD handled this gap */ public double ZStart, ZEnd, RampAngleDeg, LandingMargin; public PadModel Pad;
    }

    public sealed class BarrierModel { public int Index; public double Z; public int Hp; public string Label; public bool Broken; }

    public sealed class BossModel
    {
        public double Z, Radius; public int Count, PerTick; public bool Alive, Triggered; public int Hp; public string State; // PerTick 0 = use GameConfig.FightPerTick
    }

    public struct JumpState
    {
        public double Offset; public string Phase; public double T; // Phase: ramp|launch|fly|land|null
    }

    public sealed class LevelModel
    {
        private readonly Dictionary<string, object> _data;
        public string Id, Name;
        public double UnitSizeFloor = GameConfig.UnitSizeMin, UnitSizeHold = double.PositiveInfinity; // units stop shrinking at the floor (until `hold` units)
        public int MaxCount = int.MaxValue; // cap of the crowd (level 2 reaches 2000)
        public double RoadHalfWidth;
        public int StartCount;
        public double FinishZ;
        public int CoinsOnWin, GaugePercent;
        public double RunwayZStart, RunwayStripLength, RunwayEndZ; public int RunwayStrips; public string BannerText;
        public List<GateModel> Gates; public List<SawModel> Saws; public List<BarrierModel> Barriers;
        public List<GapModel> Gaps; public BossModel Boss;

        public LevelModel(string json)
        {
            _data = Obj(Parse(json));
            Id = Str(_data, "id");
            Name = _data.ContainsKey("name") ? Str(_data, "name") : Id;
            MaxCount = _data.ContainsKey("maxCount") ? (int)Num(_data, "maxCount") : int.MaxValue;
            if (_data.ContainsKey("unitSize"))
            {
                var us = Obj(_data["unitSize"]);
                if (us.ContainsKey("floor")) UnitSizeFloor = Num(us, "floor");
                if (us.ContainsKey("hold")) UnitSizeHold = Num(us, "hold");
            }
            RoadHalfWidth = Num(_data, "roadHalfWidth");
            StartCount = (int)Num(_data, "startCount");
            FinishZ = Num(Obj(_data["finish"]), "z");
            var rw = Obj(_data["runway"]);
            RunwayZStart = Num(rw, "zStart"); RunwayStrips = (int)Num(rw, "strips"); RunwayStripLength = Num(rw, "stripLength");
            RunwayEndZ = Num(rw, "endZ"); BannerText = Str(rw, "bannerText");
            var rewards = Obj(_data["rewards"]);
            CoinsOnWin = (int)Num(rewards, "coinsOnWin"); GaugePercent = (int)Num(rewards, "gaugePercent");
            Reset();
        }

        public void Reset()
        {
            var d = _data;
            Gates = new List<GateModel>();
            int gi = 0;
            foreach (var go in Arr(d["gates"]))
            {
                var g = Obj(go);
                Gates.Add(new GateModel
                {
                    Index = gi++, Z = Num(g, "z"),
                    Left = Lane(Obj(g["left"])), Right = Lane(Obj(g["right"])), Done = false, TakenSide = null,
                });
            }
            Saws = new List<SawModel>();
            foreach (var so in Arr(d["saws"]))
            {
                var s = Obj(so);
                var sm = new SawModel { Id = Str(s, "id"), Z = Num(s, "z"), X = Num(s, "x"), Radius = Num(s, "radius"), ShowRing = Bool(s, "showRing"), Row = Bool(s, "row") };
                if (s.ContainsKey("patrol"))
                {
                    var p = Obj(s["patrol"]); sm.HasPatrol = true;
                    sm.Amplitude = Num(p, "amplitude"); sm.AngularSpeed = Num(p, "angularSpeed"); sm.Phase = Num(p, "phase");
                }
                Saws.Add(sm);
            }
            Barriers = new List<BarrierModel>();
            int bi = 0;
            foreach (var bo in Arr(Obj(d["runway"])["barriers"]))
            {
                var b = Obj(bo);
                Barriers.Add(new BarrierModel { Index = bi++, Z = Num(b, "z"), Hp = (int)Num(b, "hp"), Label = Str(b, "label"), Broken = false });
            }
            var bj = Obj(d["boss"]);
            Boss = new BossModel { Z = Num(bj, "z"), Count = (int)Num(bj, "count"), Radius = Num(bj, "radius"), Alive = true, Triggered = false, State = "smile" };
            Boss.PerTick = bj.ContainsKey("perTick") ? (int)Num(bj, "perTick") : 0;
            Boss.Hp = Boss.Count;
            Gaps = new List<GapModel>();
            if (d.ContainsKey("gaps"))
                foreach (var go in Arr(d["gaps"]))
                {
                    var g = Obj(go); var pad = Obj(g["pad"]); var jump = Obj(g["jump"]);
                    Gaps.Add(new GapModel
                    {
                        Id = Str(g, "id"), ZStart = Num(g, "zStart"), ZEnd = Num(g, "zEnd"),
                        Pad = new PadModel { Z = Num(pad, "z"), Depth = Num(pad, "depth"), XMin = Num(pad, "xMin"), XMax = Num(pad, "xMax") },
                        RampAngleDeg = Num(jump, "rampAngleDeg"), LandingMargin = Num(jump, "landingMargin"),
                    });
                }
        }

        private static GateLane Lane(Dictionary<string, object> l) { return new GateLane { Op = Str(l, "op"), Value = (int)Num(l, "value") }; }

        // ---- jump ramp + gap (Unity: JumpPad / Gap components) ----------------------------------
        private static double Tan(GapModel g) { return Math.Tan((g.RampAngleDeg * Math.PI) / 180); }
        public double RampRise(GapModel g) { return g.Pad.Depth * Tan(g); }
        public double RampEndZ(GapModel g) { return g.Pad.Z + g.Pad.Depth; }
        public double FlightLength(GapModel g) { return g.ZEnd + g.LandingMargin - RampEndZ(g); }

        public JumpState GetJumpState(GapModel gap, double worldZ)
        {
            var p = gap.Pad; double tan = Tan(gap);
            if (worldZ <= p.Z) return new JumpState { Offset = 0, Phase = null, T = 0 };
            if (worldZ < RampEndZ(gap)) return new JumpState { Offset = (worldZ - p.Z) * tan, Phase = "ramp", T = (worldZ - p.Z) / p.Depth };
            double L = FlightLength(gap), s = worldZ - RampEndZ(gap), t = s / L;
            if (t >= 1) return new JumpState { Offset = 0, Phase = null, T = 1 };
            double hr = RampRise(gap), k = (hr + tan * L) / (L * L);
            return new JumpState { Offset = Math.Max(0, hr + tan * s - k * s * s), Phase = t < 0.18 ? "launch" : t > 0.88 ? "land" : "fly", T = t };
        }
        public double JumpOffset(GapModel gap, double worldZ) { return GetJumpState(gap, worldZ).Offset; }
        public GapModel FindGap(string id) { foreach (var g in Gaps) if (g.Id == id) return g; return null; }

        public double SawX(SawModel s, double t)
        {
            if (!s.HasPatrol) return s.X;
            return s.X + s.Amplitude * Math.Sin(t * s.AngularSpeed + s.Phase);
        }

        public double HeightAt(double z) { return 0; }
    }
}
