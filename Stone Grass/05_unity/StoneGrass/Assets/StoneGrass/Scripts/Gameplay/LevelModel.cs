// Port of src/gameplay/LevelModel.js: runtime wrapper over Data/level.json (the only place level layout numbers live).
// LevelData = the JSON parsed with MiniJson (double-safe). Derived state (the grass grid) is re-created in Reset().
using System.Collections.Generic;

namespace StoneGrass
{
    public sealed class Box { public double XMin, XMax, ZMin, ZMax; }
    public sealed class XZ { public double X, Z; }
    public sealed class FieldData { public double X0, Z0, Cell; public int Cols, Rows; }
    public sealed class AutopilotData { public double LaneStep, ZA, ZB, XFirst; public int Lanes; }
    public sealed class FactoryData { public double X, Z, Scale, YawDeg, FunnelX, FunnelY, FunnelZ; }
    public sealed class BridgeData { public double X, Z, Scale; }
    public sealed class PlantData { public string Type; public double X, Z; }

    public sealed class LevelData
    {
        public string Id;
        public Box Bounds, Lot, SellPad;
        public XZ Start;
        public double WaterZMin, WaterZMax, TrolleyBack;
        public BridgeData Bridge; public FieldData Field; public FactoryData Factory; public AutopilotData Autopilot;
        public readonly List<XZ> Barrels = new List<XZ>();
        public readonly List<PlantData> Plants = new List<PlantData>();

        private static Box ReadBox(Dictionary<string, object> d)
        { return new Box { XMin = MiniJson.Num(d, "xMin"), XMax = MiniJson.Num(d, "xMax"), ZMin = MiniJson.Num(d, "zMin"), ZMax = MiniJson.Num(d, "zMax") }; }

        public static LevelData Parse(string json)
        {
            var o = MiniJson.Obj(MiniJson.Parse(json));
            var L = new LevelData { Id = MiniJson.Str(o, "id") };
            L.Bounds = ReadBox(MiniJson.Obj(o["bounds"])); L.Lot = ReadBox(MiniJson.Obj(o["lot"])); L.SellPad = ReadBox(MiniJson.Obj(o["sellPad"]));
            var s = MiniJson.Obj(o["start"]); L.Start = new XZ { X = MiniJson.Num(s, "x"), Z = MiniJson.Num(s, "z") };
            var w = MiniJson.Obj(o["water"]); L.WaterZMin = MiniJson.Num(w, "zMin"); L.WaterZMax = MiniJson.Num(w, "zMax");
            var b = MiniJson.Obj(o["bridge"]); L.Bridge = new BridgeData { X = MiniJson.Num(b, "x"), Z = MiniJson.Num(b, "z"), Scale = MiniJson.Num(b, "scale") };
            var f = MiniJson.Obj(o["field"]);
            L.Field = new FieldData { X0 = MiniJson.Num(f, "x0"), Z0 = MiniJson.Num(f, "z0"), Cols = (int)MiniJson.Num(f, "cols"), Rows = (int)MiniJson.Num(f, "rows"), Cell = MiniJson.Num(f, "cell") };
            var fa = MiniJson.Obj(o["factory"]); var fu = MiniJson.Obj(fa["funnel"]);
            L.Factory = new FactoryData { X = MiniJson.Num(fa, "x"), Z = MiniJson.Num(fa, "z"), Scale = MiniJson.Num(fa, "scale"), YawDeg = MiniJson.Num(fa, "yawDeg"),
                FunnelX = MiniJson.Num(fu, "x"), FunnelY = MiniJson.Num(fu, "y"), FunnelZ = MiniJson.Num(fu, "z") };
            L.TrolleyBack = MiniJson.Num(MiniJson.Obj(o["trolley"]), "back");
            var a = MiniJson.Obj(o["autopilot"]);
            L.Autopilot = new AutopilotData { LaneStep = MiniJson.Num(a, "laneStep"), ZA = MiniJson.Num(a, "zA"), ZB = MiniJson.Num(a, "zB"), XFirst = MiniJson.Num(a, "xFirst"), Lanes = (int)MiniJson.Num(a, "lanes") };
            foreach (var e in MiniJson.Arr(o["barrels"])) { var d = MiniJson.Obj(e); L.Barrels.Add(new XZ { X = MiniJson.Num(d, "x"), Z = MiniJson.Num(d, "z") }); }
            foreach (var e in MiniJson.Arr(o["plants"])) { var d = MiniJson.Obj(e); L.Plants.Add(new PlantData { Type = MiniJson.Str(d, "type"), X = MiniJson.Num(d, "x"), Z = MiniJson.Num(d, "z") }); }
            return L;
        }
    }

    public sealed class LevelModel
    {
        public readonly LevelData Data; public readonly string Id;
        public readonly Box Bounds, Pad; public readonly XZ Start; public readonly double TrolleyBack;
        public readonly Field Field;

        public LevelModel(string json) : this(LevelData.Parse(json)) { }
        public LevelModel(LevelData data)
        {
            Data = data; Id = data.Id; Bounds = data.Bounds; Start = data.Start; Pad = data.SellPad; TrolleyBack = data.TrolleyBack;
            Field = new Field(data.Field);
            Reset();
        }

        public void Reset() { Field.Reset(); }

        public bool InPad(double x, double z) { var p = Pad; return x >= p.XMin && x <= p.XMax && z >= p.ZMin && z <= p.ZMax; }
        public double PadCenterX { get { return (Pad.XMin + Pad.XMax) / 2; } }
        public double PadCenterZ { get { return (Pad.ZMin + Pad.ZMax) / 2; } }
    }
}
