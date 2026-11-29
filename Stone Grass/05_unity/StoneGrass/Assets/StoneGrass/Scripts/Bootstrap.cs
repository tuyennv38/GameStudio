// Bootstrap: wires gameplay, views and HUD (port of src/main.js, same order). One instance in the scene.
// Includes the dev helpers that make QA via Unity MCP deterministic: the Editor throttles frames when it is not focused,
// so DebugRunFor/DebugRunUntil/DebugSettle step the WHOLE game (simulation + views) at a fixed 60 Hz.
using UnityEngine;

namespace StoneGrass
{
    // [ExecuteAlways]: the level is also built in Edit Mode (not saved into the scene) so the Scene/Game view shows it without Play.
    [ExecuteAlways]
    public sealed class Bootstrap : MonoBehaviour
    {
        public GameAssets Assets;
        [Tooltip("The autopilot plays the level by itself (QA / dev only)")] public bool Autoplay;
        [Tooltip("1..3: number of saws (dev, like ?saws= in the web build)")] public int Saws = 1;
        [Tooltip("-1 = random; any other value replays the same randomness")] public int Seed = -1;
        [Tooltip("Green FPS readout in the top-left corner (F key toggles it in play mode)")] public bool ShowFps = true;
        [Tooltip("Dev: stops the simulation (views keep updating)")] public bool Frozen;

        public GameController Game { get; private set; }
        public PointerInput Pointer { get; private set; }
        private StageCam _cam; private WorldView _world; private FxSystem _fx; private Hud _hud;

        private bool _built;
        private readonly System.Collections.Generic.List<GameObject> _created = new System.Collections.Generic.List<GameObject>();

        private void OnEnable() { if (!_built) Setup(); }
        public void RebuildPreview() { Teardown(); Setup(); }
        private void OnDisable() { Teardown(); }

        private void Teardown()
        {
            if (_world != null) _world.Release();
            if (_fx != null) _fx.Release();
            if (_hud != null) _hud.Release();
            _world = null; _fx = null; _hud = null;
            foreach (var go in _created) if (go != null) { go.SetActive(false); Dispose.Kill(go); }
            _created.Clear();
            if (!Application.isPlaying)
                foreach (var n in new[] { "Scene", "HUD", "FPS" }) { var g = GameObject.Find(n); if (g != null) { g.SetActive(false); Dispose.Kill(g); } }
            _built = false; Game = null;
        }

        private void Setup()
        {
            if (Assets == null) return;
            if (Application.isPlaying) Application.targetFrameRate = 60;
            var cam = Camera.main; if (cam == null) { var cgo = new GameObject("Main Camera") { tag = "MainCamera" }; cam = cgo.AddComponent<Camera>(); }
            var urp = cam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            if (urp != null) { urp.renderPostProcessing = false; urp.antialiasing = UnityEngine.Rendering.Universal.AntialiasingMode.None; }

            var ev = new GameEvents();
            var level = new LevelModel(Assets.LevelJson.text);
            Pointer = new PointerInput();
            Game = new GameController(ev, level, Pointer, new Rng(Seed >= 0 ? Seed : 1));
            if (Autoplay) Game.Input = new AutopilotInput(Game);
            if (Saws >= 1) Game.SetSawCount(Saws);

            _cam = new StageCam(cam);
            var root = new GameObject("Scene").transform; // parent of all views
            _world = new WorldView(_cam, Assets, level, ev, root);
            _fx = new FxSystem(_cam, Assets, ev, level, root);
            _hud = new Hud(cam, Assets, Game, ev, _cam, Pointer);
            if (ShowFps) FpsCounter.Create(cam);
            ev.Reset += () => _cam.Update(0, Game, true);
            _cam.Update(0, Game, true);
            _built = true;
            if (!Application.isPlaying)
            {
                StepFrame(0.0001f, false); // lay out views once for the Edit Mode preview
                foreach (var n in new[] { "Scene", "HUD", "FPS" }) { var g = GameObject.Find(n); if (g != null) { g.hideFlags = HideFlags.DontSave; _created.Add(g); } }
            }
        }

        // one frame of the whole game (same order as the three.js loop: tick -> camera -> world -> fx -> hud)
        private void StepFrame(float dt, bool simulate)
        {
            if (simulate && !Frozen) Game.Tick(dt);
            _cam.Update(dt, Game);
            _world.Update(dt, Game);
            _fx.Update(dt, Game);
            _hud.Update(dt);
        }

        public void DebugSettle(float seconds) { for (float t = 0; t < seconds; t += 1f / 60f) StepFrame(1f / 60f, false); }
        public void DebugRunFor(float seconds) { bool was = Frozen; Frozen = false; for (float t = 0; t < seconds; t += 1f / 60f) StepFrame(1f / 60f, true); Frozen = was; }
        public void DebugRunUntil(string state, int maxFrames = 60000) { bool was = Frozen; Frozen = false; for (int i = 0; i < maxFrames && Game.State != state; i++) StepFrame(1f / 60f, true); Frozen = was; }
        public void DebugRunUntilGauge(int gauge, int maxFrames = 60000) { bool was = Frozen; Frozen = false; for (int i = 0; i < maxFrames && Game.Gauge < gauge; i++) StepFrame(1f / 60f, true); Frozen = was; }

        // one fixed step with per-system timing: o[0]=gameplay, o[1]=camera+world, o[2]=fx, o[3]=hud, o[4]=total (ms), o[5]=managed bytes allocated
        public void DebugStepTimed(float dt, double[] o)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew(); long mem0 = System.GC.GetTotalMemory(false); double f = 1000.0 / System.Diagnostics.Stopwatch.Frequency; long t0 = sw.ElapsedTicks;
            Game.Tick(dt); long t1 = sw.ElapsedTicks;
            _cam.Update(dt, Game); _world.Update(dt, Game); long t2 = sw.ElapsedTicks;
            _fx.Update(dt, Game); long t3 = sw.ElapsedTicks;
            _hud.Update(dt); long t4 = sw.ElapsedTicks;
            o[0] = (t1 - t0) * f; o[1] = (t2 - t1) * f; o[2] = (t3 - t2) * f; o[3] = (t4 - t3) * f; o[4] = (t4 - t0) * f; o[5] = System.GC.GetTotalMemory(false) - mem0;
        }

        private void Update() { if (!Application.isPlaying || !_built) return; StepFrame(Mathf.Min(0.05f, Time.unscaledDeltaTime), true); }
    }
}
