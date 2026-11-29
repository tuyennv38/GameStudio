// WorldView: everything 3D in the scene. READ-ONLY on gameplay state (game, level) + events. Port of src/view/WorldView.js.
// Coordinates: gameplay axes = Unity axes. three.js showed gameplay (x, y, z) at (x, y, -z), so every rotation about x/y of the JS
// code is mirrored here (R_unity = M R_three M with M = diag(1,1,-1): Rx and Ry change sign, Rz does not) and every local z flips.
// Hot path: the 9216 grass blades, the 360 tower blocks, the flying and the sell blocks are drawn with Graphics.RenderMeshPrimitives
// from persistent GraphicsBuffers (Instanced.shader); the cut grass is a point-filtered mask texture. Nothing allocates per frame.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace StoneGrass
{
    public sealed class WorldView
    {
        private static readonly int PMats = Shader.PropertyToID("_Mats"), PBase = Shader.PropertyToID("_Base"), PParent = Shader.PropertyToID("_Parent"), PColor = Shader.PropertyToID("_Color");
        private const float Bw = 0.26f, Bl = 0.3f, Bh = 0.2f; private const int Cols3 = 3, Rows3 = 3;
        private const int SellPoolN = 48;

        private sealed class SellCube { public bool On; public float T, Sx, Sy, Sz, Spin; }
        private sealed class SawView { public Transform G, MeshT; public MeshFilter Mf; public float Angle; }

        private readonly StageCam _stage; private readonly GameAssets _assets; private readonly LevelModel _level; private readonly Transform _root;
        private readonly List<UnityEngine.Object> _owned = new List<UnityEngine.Object>(); private readonly List<GraphicsBuffer> _buffers = new List<GraphicsBuffer>();
        private float _t; private int _sellSeq;

        // grass
        private readonly Field _f; private int _readIdx;
        private Matrix4x4[] _bladeM; private GraphicsBuffer _bladeBuf; private RenderParams _bladeRp; private Material _bladeMat; private Mesh _bladeMesh;
        private Texture2D _stubbleTex; private Color32[] _stubblePx; private Color32 _stubbleA, _stubbleB;
        // mower / trolley
        private Transform _mower, _trolley; private SawView[] _saws; private Mesh[] _sawGeoms; private Transform[] _wheels; private float _wheelSpin;
        // tower + flying + sell blocks
        private Mesh _boxMesh; private Material _matG, _matR, _matFly, _matSell;
        private Matrix4x4[] _towerM, _flyM, _sellM; private Vector3[] _towerLocal;
        private GraphicsBuffer _towerBuf, _flyBuf, _sellBuf; private RenderParams _towerRp, _flyRp, _sellRp;
        private readonly SellCube[] _sellPool = new SellCube[SellPoolN];
        private Vector3 _funnel;
        // chevrons
        private MeshRenderer[] _pathChev, _tutChev;

        public WorldView(StageCam stage, GameAssets assets, LevelModel level, GameEvents bus, Transform root)
        {
            _stage = stage; _assets = assets; _level = level; _root = root; _f = level.Field;
            var d = level.Data;

            BuildGround(d);
            BuildProps(d);
            BuildGrass(d);
            BuildMower(d);
            BuildTower();
            BuildSellCubes(d);
            BuildChevrons(d);

            bus.Reset += ResetGrass;
            bus.SellBlocks += OnSellBlocks;
            _bus = bus;
        }
        private readonly GameEvents _bus;

        public void Release()
        {
            _bus.Reset -= ResetGrass; _bus.SellBlocks -= OnSellBlocks;
            foreach (var b in _buffers) if (b != null) b.Release();
            _buffers.Clear();
            foreach (var o in _owned) Dispose.Kill(o);
            _owned.Clear();
        }

        // ---------------------------------------------------------------- helpers
        private T Own<T>(T o) where T : UnityEngine.Object { _owned.Add(o); return o; }
        private static float Hash(int i)
        {
            unchecked { uint h = (uint)(i + 1) * 0x9E3779B1u; h ^= h >> 15; h *= 0x85EBCA6Bu; h ^= h >> 13; return (float)(h / 4294967296.0); }
        }
        private static Color Lin(string hex) { return Mats.Hex(hex).linear; }

        // copy of the mesh re-centred on x/z and lifted so that min y = 0
        private Mesh Grounded(Mesh src)
        {
            var m = Own(UnityEngine.Object.Instantiate(src)); m.name = src.name + ":grounded";
            var b = src.bounds; var off = new Vector3(-(b.min.x + b.max.x) / 2, -b.min.y, -(b.min.z + b.max.z) / 2);
            var v = src.vertices; for (int i = 0; i < v.Length; i++) v[i] += off;
            m.vertices = v; m.RecalculateBounds();
            return m;
        }

        private static bool IsGrey(Color c) { return Math.Abs(c.r - c.g) < 0.09 && Math.Abs(c.g - c.b) < 0.13; }
        // remaps near-grey vertex colours to flat colours (the GLBs carry no real colour; colours come from the video). kind: model key
        private Mesh Recolored(Mesh src, string kind)
        {
            var m = Own(UnityEngine.Object.Instantiate(src)); m.name = src.name + ":recolor";
            var cols = src.colors;
            Color body = Lin(GameConfig.MowerBody), nose = Lin(GameConfig.MowerNose), bridge = Lin(GameConfig.Bridge), bridgeDark = Lin("#5a3a1c"), trolley = Lin(GameConfig.Trolley);
            for (int i = 0; i < cols.Length; i++)
            {
                Color c = cols[i], o = c;
                if (kind == "mower") { if (IsGrey(c) && c.r > 0.6 && c.r < 0.85) o = body; else if (c.r > 0.88 && c.g > 0.8 && c.b > 0.7) o = nose; }
                else if (kind == "bridge") o = c.r > 0.55 ? bridge : bridgeDark;
                else if (kind == "trolley") { if (IsGrey(c) || c.b > c.r) o = trolley; }
                o.a = c.a; cols[i] = o;
            }
            m.colors = cols;
            return m;
        }

        private Mesh Geom(string key)
        {
            var m = _assets.GetMesh(key);
            return (key == "mower" || key == "bridge" || key == "trolley") && _assets.HasColor(key) ? Recolored(m, key) : m;
        }
        private Material Lambert(string key)
        { return Own(Mats.Basic(Color.white, null, true, _assets.HasColor(key) ? Mats.VcLinear : Mats.VcNone)); }

        private GameObject Obj(string name, Transform parent) { var g = new GameObject(name); g.transform.SetParent(parent, false); return g; }

        private Transform Place(string name, Mesh mesh, Material mat, Transform parent, Vector3 pos, Quaternion rot, float scale = 1f)
        {
            var r = MeshKit.Add(parent, name, mesh, mat, pos, rot); r.transform.localScale = Vector3.one * scale; return r.transform;
        }

        private Transform Ground(string name, float w, float d, string hex, float x, float y, float z, Texture2D map = null, float uvRepeat = 1f, bool lit = true)
        {
            var mesh = Own(MeshKit.FlatQuad(w, d, uvRepeat));
            var mat = Own(Mats.Basic(map != null ? Color.white : Mats.Hex(hex), map, lit));
            return Place(name, mesh, mat, _root, new Vector3(x, y, z), Quaternion.identity);
        }

        private Texture2D RoadTexture()
        {
            var p = new Painter(256, 256); p.Clear(Mats.Hex(GameConfig.Road)); var dark = Mats.Hex(GameConfig.RoadDark, 0.25f);
            for (int i = 0; i < 18; i++) { int x = (int)(Hash(i) * 240), w = (int)(8 + Hash(i + 50) * 14); p.FillRect(x, 0, x + w, 256, dark); }
            return Own(p.ToTexture(true, TextureWrapMode.Repeat));
        }

        private Texture2D PadTexture(float w, float h)
        {
            int pw = 256, ph = Mathf.RoundToInt(256 * h / w); var p = new Painter(pw, ph);
            p.Clear(Mats.Hex(GameConfig.SellEdge)); p.FillRect(10, 10, pw - 10, ph - 10, Mats.Hex(GameConfig.SellPad)); // fill + 10 px white border (strokeRect 5, lineWidth 10)
            var mask = TextRaster.Render("SELL", 120, pw, ph, true);                                                      // fillText 'SELL' bold 120px, rotated -90 degrees, clipped by the canvas
            for (int i = 0; i < mask.Length; i++) if (mask[i] > 0f) p.Over(i, Color.white, mask[i]);
            return Own(p.ToTexture(true));
        }

        private Texture2D BlockTexture(string fill)
        {
            var p = new Painter(64, 64); p.Clear(Mats.Hex("#0a0a0a")); p.FillRect(5, 5, 59, 59, Mats.Hex(fill));
            return Own(p.ToTexture(true));
        }

        // ---------------------------------------------------------------- ground, props
        private void BuildGround(LevelData d)
        {
            var lot = d.Lot; var f = d.Field;
            Ground("Wheat", 400, 400, GameConfig.Wheat, 0, -0.05f, 20);                                                                  // E13 distant wheat
            Ground("Road", (float)(lot.XMax - lot.XMin), (float)(lot.ZMax - lot.ZMin), GameConfig.Road, (float)((lot.XMin + lot.XMax) / 2), 0, (float)((lot.ZMin + lot.ZMax) / 2), RoadTexture(), 3f); // E16
            Ground("Water", 120, (float)(d.WaterZMax - d.WaterZMin), GameConfig.Water, 0, -0.02f, (float)((d.WaterZMin + d.WaterZMax) / 2), null, 1f, false); // E15
            Ground("Soil", (float)(f.Cols * f.Cell), (float)(f.Rows * f.Cell), GameConfig.FieldGround, (float)(f.X0 + f.Cols * f.Cell / 2), 0.005f, (float)(f.Z0 + f.Rows * f.Cell / 2)); // field soil
            var p = d.SellPad; float pw = (float)(p.XMax - p.XMin), ph = (float)(p.ZMax - p.ZMin);                                       // E17
            Ground("SellPad", pw, ph, GameConfig.SellPad, (float)((p.XMin + p.XMax) / 2), 0.03f, (float)((p.ZMin + p.ZMax) / 2), PadTexture(pw, ph), 1f, false);
            // bridge (E15) and factory (E18)
            Place("Bridge", Grounded(Geom("bridge")), Lambert("bridge"), _root, new Vector3((float)d.Bridge.X, -0.2f, (float)d.Bridge.Z), Quaternion.identity, (float)d.Bridge.Scale);
            var fm = Own(Mats.Basic(Mats.Hex(GameConfig.Factory), null, true, Mats.VcNone));
            Place("Factory", Grounded(_assets.GetMesh("factory")), fm, _root, new Vector3((float)d.Factory.X, 0, (float)d.Factory.Z), Quaternion.Euler(0, -(float)d.Factory.YawDeg, 0), (float)d.Factory.Scale);
        }

        private void BuildProps(LevelData d)
        {
            for (int i = 0; i < d.Barrels.Count; i++)                                                                                   // E25
            { var b = d.Barrels[i]; Place("Barrel", Geom("barrel"), Lambert("barrel"), _root, new Vector3((float)b.X, 0, (float)b.Z), Quaternion.Euler(0, -Hash(i) * 6f * Mathf.Rad2Deg, 0), 1f); }
            for (int i = 0; i < d.Plants.Count; i++)                                                                                    // E24
            { var p = d.Plants[i]; Place(p.Type, Geom(p.Type), Lambert(p.Type), _root, new Vector3((float)p.X, 0, (float)p.Z), Quaternion.Euler(0, -Hash(i + 9) * 6f * Mathf.Rad2Deg, 0), 0.5f); }
        }

        // ---------------------------------------------------------------- grass
        private Material InstMat(Color srgb, Texture tex, bool lit, int vc, bool useCols)
        {
            var m = Own(Mats.Make(Mats.InstancedShader, srgb, tex, lit, vc));
            m.SetFloat("_UseCols", useCols ? 1f : 0f); m.SetMatrix(PParent, Matrix4x4.identity);
            return m;
        }
        private GraphicsBuffer Buf(int count) { var b = new GraphicsBuffer(GraphicsBuffer.Target.Structured, Mathf.Max(1, count), 64); _buffers.Add(b); return b; }
        private static RenderParams Rp(Material m)
        { return new RenderParams(m) { worldBounds = new Bounds(Vector3.zero, new Vector3(2000, 2000, 2000)), shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false }; }

        private void BuildGrass(LevelData d)
        {
            var f = d.Field; int n = f.Cols * f.Rows;
            _bladeMesh = _assets.GetMesh("grassBlade");
            _bladeMat = InstMat(Color.white, null, false, Mats.VcSrgb, true);                                                          // MeshBasicMaterial, colour per instance
            _bladeM = new Matrix4x4[n * 2]; _bladeBuf = Buf(n * 2); _bladeMat.SetBuffer(PMats, _bladeBuf); _bladeRp = Rp(_bladeMat);
            // stubble (cut grass): one point-filtered mask texture over the field, stripes by (row >> 1) & 1
            _stubbleTex = Own(new Texture2D(f.Cols, f.Rows, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp });
            _stubblePx = new Color32[n]; _stubbleA = Mats.Hex(GameConfig.CutLight); _stubbleB = Mats.Hex(GameConfig.CutDark);
            var sm = Own(Mats.Basic(Color.white, _stubbleTex, true, Mats.VcNone, true, false));
            Place("Stubble", Own(MeshKit.FlatQuad((float)(f.Cols * f.Cell), (float)(f.Rows * f.Cell))), sm, _root,
                  new Vector3((float)(f.X0 + f.Cols * f.Cell / 2), 0.02f, (float)(f.Z0 + f.Rows * f.Cell / 2)), Quaternion.identity);
            ResetGrass();
        }

        private void ResetGrass()
        {
            var f = _level.Data.Field; int n = f.Cols * f.Rows; Color ca = Mats.Hex(GameConfig.GrassTall), cb = Mats.Hex(GameConfig.GrassTallB);
            for (int i = 0; i < n; i++)
            {
                int col = i % f.Cols, row = i / f.Cols;
                for (int k = 0; k < 2; k++)
                {
                    int idx = i * 2 + k; float h1 = Hash(idx), h2 = Hash(idx + 7), h3 = Hash(idx + 13);
                    float cx = (float)(f.X0 + (col + 0.5) * f.Cell + (h1 - 0.5) * f.Cell * 0.8), cz = (float)(f.Z0 + (row + 0.5) * f.Cell + (h2 - 0.5) * f.Cell * 0.8);
                    var m = Matrix4x4.TRS(new Vector3(cx, 0, cz), Quaternion.Euler(0, -h3 * 6.28f * Mathf.Rad2Deg, 0), new Vector3(3.2f, 0.7f + h3 * 0.5f, 3.2f));
                    Color c = Hash(idx + 3) < 0.5f ? ca : cb; m.m30 = c.r; m.m31 = c.g; m.m32 = c.b;                                   // colour in the last row (see Instanced.shader)
                    _bladeM[idx] = m;
                }
                _stubblePx[i] = new Color32(0, 0, 0, 0);
            }
            _bladeBuf.SetData(_bladeM); _stubbleTex.SetPixels32(_stubblePx); _stubbleTex.Apply(false);
            _readIdx = 0;
        }

        private void SyncGrass()
        {
            var f = _f; var fd = _level.Data.Field;
            if (_readIdx == f.CutCount) return;
            int lo = int.MaxValue, hi = -1;
            for (; _readIdx < f.CutCount; _readIdx++)
            {
                int i = f.CutLog[_readIdx], row = i / fd.Cols;
                _bladeM[i * 2] = Matrix4x4.zero; _bladeM[i * 2 + 1] = Matrix4x4.zero;
                _stubblePx[i] = ((row >> 1) & 1) == 1 ? _stubbleB : _stubbleA;
                if (i * 2 < lo) lo = i * 2; if (i * 2 + 1 > hi) hi = i * 2 + 1;
            }
            _bladeBuf.SetData(_bladeM, lo, lo, hi - lo + 1);
            _stubbleTex.SetPixels32(_stubblePx); _stubbleTex.Apply(false);
        }

        // ---------------------------------------------------------------- mower, trolley
        private void BuildMower(LevelData d)
        {
            _mower = Obj("Mower", _root).transform;
            Place("MowerBody", Grounded(Geom("mower")), Lambert("mower"), _mower, Vector3.zero, Quaternion.Euler(0, -(float)GameConfig.JuiceMowerModelYaw * Mathf.Rad2Deg, 0), 0.5f);
            _sawGeoms = new[] { Grounded(Geom("saw1")), Grounded(Geom("saw2")), Grounded(Geom("saw3")) };
            var sawMat = Lambert("saw1"); var hub = Own(MeshKit.Hexagon(0.16f, 0.06f)); var hubMat = Own(Mats.Basic(Mats.Hex("#d22020"), null, true, Mats.VcNone, false, true, true));
            _saws = new SawView[3];
            for (int i = 0; i < 3; i++)                                                                                                  // E11 / E11b: one disc per saw
            {
                var g = Obj("Saw" + i, _mower).transform; var s = new SawView { G = g };
                s.MeshT = Place("Disc", _sawGeoms[0], sawMat, g, Vector3.zero, Quaternion.identity, 0.33f); s.Mf = s.MeshT.GetComponent<MeshFilter>();
                Place("Hub", hub, hubMat, g, new Vector3(0, 0.09f, 0), Quaternion.identity);                                            // red hex hub (E11), GAP: code
                _saws[i] = s;
            }
            _trolley = Obj("Trolley", _root).transform;
            Place("TrolleyBody", Geom("trolley"), Lambert("trolley"), _trolley, new Vector3(0, 0.155f, 0), Quaternion.identity, 0.5f);
            var wheelMesh = _assets.GetMesh("trolleyWheel"); var wheelMat = Lambert("trolleyWheel"); _wheels = new Transform[4]; int wi = 0;
            foreach (int sx in new[] { -1, 1 }) foreach (float z in new[] { -0.45f, 0.55f })
            {
                var w = Place("Wheel", wheelMesh, wheelMat, _trolley, new Vector3(sx * 0.4f, 0.155f, -(z * 0.5f + 0.05f)), Quaternion.identity, 0.5f);
                _wheels[wi++] = w;
            }
        }

        // ---------------------------------------------------------------- tower, flying and sell blocks
        private void BuildTower()
        {
            _boxMesh = Own(MeshKit.Box(Bw, Bh, Bl));
            _matG = InstMat(Color.white, BlockTexture(GameConfig.TowerGreen), true, Mats.VcLinear, false);
            _matR = InstMat(Color.white, BlockTexture(GameConfig.TowerRed), true, Mats.VcLinear, false);
            _matFly = InstMat(Color.white, _matG.mainTexture, true, Mats.VcLinear, false);
            int max = GameConfig.GaugeMax, per = Cols3 * Rows3;
            _towerM = new Matrix4x4[max]; _towerLocal = new Vector3[max]; float baseY = 0.62f;
            for (int i = 0; i < max; i++)
            {
                int layer = i / per, r = i % per;
                float lx = ((r % Cols3) - (Cols3 - 1) / 2f) * Bw, lz = ((r / Cols3) - (Rows3 - 1) / 2f) * Bl + 0.05f, ly = baseY + Bh * (layer + 0.5f);
                _towerLocal[i] = new Vector3(lx, ly, -lz);                                                                               // z flipped: JS local z is mirrored
                _towerM[i] = Matrix4x4.Translate(_towerLocal[i]);
            }
            _towerBuf = Buf(max); _towerBuf.SetData(_towerM); _matG.SetBuffer(PMats, _towerBuf); _matR.SetBuffer(PMats, _towerBuf);
            _towerRp = Rp(_matG);
            _flyM = new Matrix4x4[GameConfig.GaugePoolSize]; _flyBuf = Buf(_flyM.Length); _matFly.SetBuffer(PMats, _flyBuf); _flyRp = Rp(_matFly);
        }

        private void BuildSellCubes(LevelData d)
        {
            for (int i = 0; i < SellPoolN; i++) _sellPool[i] = new SellCube();
            _sellM = new Matrix4x4[SellPoolN]; _sellBuf = Buf(SellPoolN);
            _matSell = InstMat(Color.white, _matG.mainTexture, true, Mats.VcLinear, false); _matSell.SetBuffer(PMats, _sellBuf); _sellRp = Rp(_matSell);
            _funnel = new Vector3((float)d.Factory.FunnelX, (float)d.Factory.FunnelY, (float)d.Factory.FunnelZ);
        }

        // FX-04: view-only blocks leaving the tower top for the funnel (the tower itself already shrank with the gauge)
        private void OnSellBlocks(int n, int count)
        {
            int k = Math.Min(n, 4);
            for (int j = 0; j < k; j++)
            {
                SellCube p = null; for (int q = 0; q < SellPoolN; q++) if (!_sellPool[q].On) { p = _sellPool[q]; break; }
                if (p == null) return;
                int idx = Math.Max(0, count + j); var w = _trolley.TransformPoint(_towerLocal[Math.Min(idx, _towerLocal.Length - 1)]);
                p.On = true; p.T = 0; p.Sx = w.x; p.Sy = w.y; p.Sz = w.z; p.Spin = Hash(_sellSeq++) * 6f;
            }
        }

        // ---------------------------------------------------------------- chevrons
        private MeshRenderer[] MakeChevrons(string spriteKey, int n)
        {
            var tex = _assets.GetSprite(spriteKey).texture; var mesh = Own(MeshKit.Quad(1.2f, 0.8f)); var arr = new MeshRenderer[n];
            for (int i = 0; i < n; i++)
            {
                var mat = Own(Mats.Basic(Color.white, tex, false, Mats.VcNone, true, false, true));
                var r = MeshKit.Add(_root, "Chevron", mesh, mat, Vector3.zero, Quaternion.identity); r.enabled = false; arr[i] = r;
            }
            return arr;
        }

        private void BuildChevrons(LevelData d)
        {
            _pathChev = MakeChevrons("arrowWhite", GameConfig.JuiceChevronCount);   // E22
            _tutChev = MakeChevrons("arrowGreen", 3);                                 // E21 on the planks
            for (int i = 0; i < _tutChev.Length; i++)
            {
                var t = _tutChev[i].transform; t.position = new Vector3((float)d.Bridge.X, 0.25f, (float)d.Bridge.Z - 1.6f + i * 1.5f);
                t.rotation = Quaternion.AngleAxis(90, Vector3.right) * Quaternion.AngleAxis(180, Vector3.forward);
            }
        }

        // ---------------------------------------------------------------- per frame
        public void Update(float dt, GameController game)
        {
            _t += dt;
            SyncGrass();
            float heading = (float)game.Heading;
            // mower + saws
            _mower.position = new Vector3((float)game.X, 0, (float)game.Z); _mower.rotation = Quaternion.AngleAxis(heading * Mathf.Rad2Deg, Vector3.up);
            int n = game.SawCount; var lat = GameConfig.SawsLateral[n];
            for (int i = 0; i < _saws.Length; i++)
            {
                var s = _saws[i]; bool on = i < n; if (s.G.gameObject.activeSelf != on) s.G.gameObject.SetActive(on);
                if (!on) continue;
                s.G.localPosition = new Vector3((float)lat[i], 0.2f, (float)GameConfig.SawsForward);
                s.Angle += (float)GameConfig.SawsSpinSpeed * dt * (i % 2 == 1 ? -1f : 1f);
                s.MeshT.localRotation = Quaternion.AngleAxis(-s.Angle * Mathf.Rad2Deg, Vector3.up);
                if (s.Mf.sharedMesh != _sawGeoms[n - 1]) s.Mf.sharedMesh = _sawGeoms[n - 1];
            }
            // trolley, rigid behind the mower
            double back = _level.TrolleyBack, sx = Math.Sin(game.Heading), cz = Math.Cos(game.Heading);
            _trolley.position = new Vector3((float)(game.X - sx * back), 0, (float)(game.Z - cz * back)); _trolley.rotation = _mower.rotation;
            _wheelSpin += (float)game.Speed * dt / 0.15f;
            for (int i = 0; i < _wheels.Length; i++)
            {
                float ry = _wheels[i].localPosition.x < 0 ? Mathf.PI : 0f;
                _wheels[i].localRotation = Quaternion.AngleAxis(-_wheelSpin * Mathf.Rad2Deg, Vector3.right) * Quaternion.AngleAxis(-ry * Mathf.Rad2Deg, Vector3.up);
            }
            // tower (E10 / E10b): count = gauge; red <-> dark green flicker while full (FEEL-03)
            bool flick = game.Full && (int)Math.Floor(_t / GameConfig.JuiceFullFlash) % 2 == 0;
            var mat = flick ? _matR : _matG; mat.SetMatrix(PParent, _trolley.localToWorldMatrix);
            if (game.Gauge > 0) { _towerRp.material = mat; Graphics.RenderMeshPrimitives(_towerRp, _boxMesh, 0, game.Gauge); }
            Flying(game); SellFlight(dt); Chevrons(game);
            DrawGrass(game);
        }

        private void DrawGrass(GameController game)
        {
            var fd = _level.Data.Field;
            int r0 = Mathf.Clamp(Mathf.FloorToInt((float)((game.Z - 10 - fd.Z0) / fd.Cell)), 0, fd.Rows), r1 = Mathf.Clamp(Mathf.CeilToInt((float)((game.Z + 32 - fd.Z0) / fd.Cell)), 0, fd.Rows);
            if (r1 <= r0) return;
            _bladeMat.SetFloat(PBase, r0 * fd.Cols * 2);
            Graphics.RenderMeshPrimitives(_bladeRp, _bladeMesh, 0, (r1 - r0) * fd.Cols * 2);
        }

        // FX-02 / FEEL-02: parabola from the saw to the next free slot of the tower, tumbling
        private void Flying(GameController game)
        {
            int k = 0;
            for (int i = 0; i < game.Flying.Length; i++)
            {
                var c = game.Flying[i]; if (!c.Active) continue;
                float u = Mathf.Min(1f, (float)c.T), ea = 1f - (1f - u) * (1f - u);
                var dst = _trolley.TransformPoint(_towerLocal[Math.Min(c.Slot, _towerLocal.Length - 1)]);
                float sx = (float)c.Sx, sz = (float)c.Sz;
                var p = new Vector3(sx + (dst.x - sx) * ea, 0.5f + (dst.y - 0.5f) * ea + Mathf.Sin(Mathf.PI * ea) * (float)GameConfig.JuiceCubeArc, sz + (dst.z - sz) * ea);
                float a = _t * (float)GameConfig.JuiceCubeTumble + k, b = _t * (float)GameConfig.JuiceCubeTumble * 0.7f;
                var q = Quaternion.AngleAxis(-a * Mathf.Rad2Deg, Vector3.right) * Quaternion.AngleAxis(-b * Mathf.Rad2Deg, Vector3.up);
                _flyM[k++] = Matrix4x4.TRS(p, q, Vector3.one);
            }
            if (k > 0) { _flyBuf.SetData(_flyM, 0, 0, k); Graphics.RenderMeshPrimitives(_flyRp, _boxMesh, 0, k); }
        }

        private void SellFlight(float dt)
        {
            int k = 0;
            for (int i = 0; i < SellPoolN; i++)
            {
                var s = _sellPool[i]; if (!s.On) continue;
                s.T += dt / (float)GameConfig.JuiceSellFlight; if (s.T >= 1f) { s.On = false; continue; }
                float ea = s.T * (2f - s.T);
                var p = new Vector3(s.Sx + (_funnel.x - s.Sx) * ea, s.Sy + (_funnel.y - s.Sy) * ea + Mathf.Sin(Mathf.PI * ea) * 1.2f, s.Sz + (_funnel.z - s.Sz) * ea);
                var q = Quaternion.AngleAxis(-(s.Spin + _t * 8f) * Mathf.Rad2Deg, Vector3.right) * Quaternion.AngleAxis(-s.Spin * Mathf.Rad2Deg, Vector3.up);
                _sellM[k++] = Matrix4x4.TRS(p, q, Vector3.one);
            }
            if (k > 0) { _sellBuf.SetData(_sellM, 0, 0, k); Graphics.RenderMeshPrimitives(_sellRp, _boxMesh, 0, k); }
        }

        // E22 chevrons toward the pad when full (blink), E21 tutorial chevrons while idle
        private void Chevrons(GameController game)
        {
            bool show = game.Full && game.State == "Mowing", blink = ((int)Math.Floor(_t / GameConfig.JuiceChevronBlink) & 1) == 0;
            double dx = _level.PadCenterX - game.X, dz = _level.PadCenterZ - game.Z, len = Math.Sqrt(dx * dx + dz * dz); if (len == 0) len = 1;
            double ux = dx / len, uz = dz / len, psi = Math.Atan2(ux, uz);
            var rot = Quaternion.AngleAxis((float)psi * Mathf.Rad2Deg, Vector3.up) * Quaternion.AngleAxis(90, Vector3.right) * Quaternion.AngleAxis(180, Vector3.forward);
            for (int i = 0; i < _pathChev.Length; i++)
            {
                double dist = 3 + i * 1.5; bool vis = show && dist < len - 1; var r = _pathChev[i];
                if (r.enabled != vis) r.enabled = vis;
                if (!vis) continue;
                r.transform.SetPositionAndRotation(new Vector3((float)(game.X + ux * dist), 0.06f, (float)(game.Z + uz * dist)), rot);
                SetAlpha(r, blink ? 1f : 0.35f);
            }
            bool idle = game.State == "Idle";
            for (int i = 0; i < _tutChev.Length; i++)
            {
                var r = _tutChev[i]; if (r.enabled != idle) r.enabled = idle;
                if (idle) SetAlpha(r, 0.5f + 0.5f * Mathf.Sin(_t * 4f - i));
            }
        }

        private static void SetAlpha(MeshRenderer r, float a) { var m = r.sharedMaterial; var c = m.GetColor(PColor); c.a = a; m.SetColor(PColor, c); }
    }
}
