// Bootstrap: wires gameplay, views and HUD together (port of src/main.js). Attach to one GameObject in the scene M01.
using UnityEngine;

namespace FoodRun
{
    // [ExecuteAlways]: the level is also built in Edit Mode (not saved into the scene) so the Scene/Game view shows it without Play.
    [ExecuteAlways]
    public sealed class Bootstrap : MonoBehaviour
    {
        public FoodRunAssets Assets;
        [Tooltip("The autopilot plays the level by itself (QA / dev only)")] public bool Autoplay;
        [Tooltip("-1 = random; any other value replays the same crowd randomness")] public int Seed = -1;

        [Tooltip("Green FPS readout in the top-left corner (F key toggles it in play mode)")] public bool ShowFps = true;
        [Tooltip("Dev: stops the simulation (the camera and views keep updating)")] public bool Frozen;
        public GameController Game { get; private set; }
        private StageCam _cam; private WorldView _world; private CrowdView _crowd; private BossView _boss; private FxSystem _fx; private Hud _hud;

        private bool _built;
        private readonly System.Collections.Generic.List<GameObject> _created = new System.Collections.Generic.List<GameObject>();

        private void OnEnable() { if (!_built) Setup(); }
        public void RebuildPreview() { Teardown(); Setup(); } // Edit Mode: called after leaving Play mode / from the menu
        private void OnDisable() { Teardown(); }

        private void Teardown()
        {
            // deactivate first so canvases stop rendering before they are destroyed (avoids editor assertions)
            foreach (var go in _created) if (go != null) { go.SetActive(false); Dispose.Kill(go); }
            _created.Clear();
            if (!Application.isPlaying)
                foreach (var n in new[] { "FoodRunScene", "HUD", "FPS" }) { var g = GameObject.Find(n); if (g != null) { g.SetActive(false); Dispose.Kill(g); } }
            _built = false; Game = null;
        }

        private void Setup()
        {
            if (Assets == null || Assets.LevelJson == null) return;
            if (Application.isPlaying) Application.targetFrameRate = 60;
            var cam = Camera.main; if (cam == null) { var cgo = new GameObject("Main Camera") { tag = "MainCamera" }; cam = cgo.AddComponent<Camera>(); }
            var urp = cam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            if (urp != null) { urp.renderPostProcessing = false; urp.antialiasing = UnityEngine.Rendering.Universal.AntialiasingMode.None; }

            var ev = new GameEvents();
            var levels = new System.Collections.Generic.List<LevelModel> { new LevelModel(Assets.LevelJson.text) }; // played in order; NEXT LEVEL cycles
            foreach (var extra in Assets.MoreLevels) if (extra != null) levels.Add(new LevelModel(extra.text));
            var level = levels[0];
            var pointer = new PointerInput();
            var rng = new Rng(Seed >= 0 ? Seed : System.Environment.TickCount);
            Game = new GameController(levels, ev, pointer, rng);
            if (Autoplay) Game.Input = new AutopilotInput(Game);

            var font = new BitmapFont(Assets);
            var labels = new Labels(Assets, font);
            _cam = new StageCam(cam);
            var root = new GameObject("FoodRunScene").transform;
            _fx = new FxSystem(root, Assets, ev); _fx.Prewarm(64);
            _world = new WorldView(root, Assets, labels, level, ev);
            _crowd = new CrowdView(root, Assets, labels, Game, ev);
            _boss = new BossView(root, Assets, labels, Game, ev, _fx);
            _hud = new Hud(cam, Assets, font, labels, Game, ev);
            pointer.IsOverButton = _hud.IsOverButton;
            if (ShowFps) FpsCounter.Create(cam);

            ev.GateApplied += e => _fx.Dust((float)Game.X, (float)Game.Crowd.UnitSize() * 0.5f, (float)Game.Z, (float)Game.Crowd.FormationRadius(e.Before), (float)Game.Crowd.FormationRadius(e.After)); // FX-03 flash over the crowd
            ev.WinFinish += () => _cam.StartDolly((float)GameConfig.DollyDuration);         // FX-11
            ev.Reset += () => { _cam.ResetDolly(); _cam.UpdateCam(0, 0, true); };
            _cam.UpdateCam(0, (float)Game.Z, true);
            _built = true;
            if (!Application.isPlaying)
            {
                StepFrame(0.0001f, false); // lay out HUD and sprites once for the Edit Mode preview
                foreach (var n in new[] { "FoodRunScene", "HUD" , "FPS" }) { var g = GameObject.Find(n); if (g != null) { g.hideFlags = HideFlags.DontSave; _created.Add(g); } }
            }
        }

        // one frame of the whole game (same order as the three.js loop)
        private void StepFrame(float dt, bool simulate)
        {
            if (simulate && !Frozen) Game.Tick(dt);
            _cam.UpdateCam(dt, (float)Game.Z);
            _world.Tick(dt, Game);
            _crowd.Tick(dt);
            _boss.Tick(dt);
            _fx.Tick(dt);
            _hud.Tick(dt);
        }

        // dev helpers (QA via MCP): the editor throttles frames when it is not focused, so these step the whole game
        // (simulation + views) at a fixed 60 Hz, independent of real time.
        public void DebugFastForwardTo(double z)
        {
            int guard = 0;
            bool was = Frozen; Frozen = false;
            while (Game.Z < z && Game.State != "Win" && Game.State != "Lose" && guard++ < 60000) StepFrame(1f / 60f, true);
            _cam.UpdateCam(0, (float)Game.Z, true);
            Frozen = was;
        }
        // dev: runs one frame and reports which subsystem threw (null = fine)
        public string DebugStepSafe(float dt)
        {
            string where = "game";
            try { Game.Tick(dt); where = "cam"; _cam.UpdateCam(dt, (float)Game.Z); where = "world"; _world.Tick(dt, Game); where = "crowd"; _crowd.Tick(dt); where = "boss"; _boss.Tick(dt); where = "fx"; _fx.Tick(dt); where = "hud"; _hud.Tick(dt); }
            catch (System.Exception e) { return where + ": " + e.Message + " | " + e.StackTrace; }
            return null;
        }
        // dev: one frame with per-subsystem timings (ms[0..4]) and managed allocation in bytes (ms[5..9]);
        // order: 0=gameplay, 1=camera+world, 2=crowd view, 3=boss+fx, 4=hud. For perf work via MCP.
        public void DebugStepTimed(float dt, double[] ms)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew(); long m = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong(); long m1;
            Game.Tick(dt); ms[0] = sw.Elapsed.TotalMilliseconds; m1 = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong(); ms[5] = m1 - m; m = m1; sw.Restart();
            _cam.UpdateCam(dt, (float)Game.Z); _world.Tick(dt, Game); ms[1] = sw.Elapsed.TotalMilliseconds; m1 = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong(); ms[6] = m1 - m; m = m1; sw.Restart();
            _crowd.Tick(dt); ms[2] = sw.Elapsed.TotalMilliseconds; m1 = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong(); ms[7] = m1 - m; m = m1; sw.Restart();
            _boss.Tick(dt); _fx.Tick(dt); ms[3] = sw.Elapsed.TotalMilliseconds; m1 = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong(); ms[8] = m1 - m; m = m1; sw.Restart();
            _hud.Tick(dt); ms[4] = sw.Elapsed.TotalMilliseconds; m1 = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong(); ms[9] = m1 - m;
        }
        public void DebugSettle(float seconds) { for (float t = 0; t < seconds; t += 1f / 60f) StepFrame(1f / 60f, false); }
        public void DebugRunFor(float seconds) { bool was = Frozen; Frozen = false; for (float t = 0; t < seconds; t += 1f / 60f) StepFrame(1f / 60f, true); Frozen = was; }
        public void DebugRunUntil(string state, int maxFrames = 60000) { bool was = Frozen; Frozen = false; for (int i = 0; i < maxFrames && Game.State != state; i++) StepFrame(1f / 60f, true); Frozen = was; }

        private void Update()
        {
            if (!Application.isPlaying || !_built || DebugStepping) return;
            StepFrame(Mathf.Min(0.05f, Time.unscaledDeltaTime), true);
        }
        [HideInInspector] public bool DebugStepping; // set while a dev helper drives the frames
    }
}
