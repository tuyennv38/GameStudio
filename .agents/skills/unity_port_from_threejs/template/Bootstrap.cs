// Bootstrap: wires gameplay, views and HUD (port of src/main.js). One instance in the scene.
// Includes the dev helpers that make QA via Unity MCP deterministic: the Editor throttles frames when it is not focused,
// so DebugFastForwardTo/DebugRunUntil/DebugSettle step the WHOLE game (simulation + views) at a fixed 60 Hz.
using UnityEngine;

namespace __NS__
{
    // [ExecuteAlways]: the level is also built in Edit Mode (not saved into the scene) so the Scene/Game view shows it without Play.
    [ExecuteAlways]
    public sealed class Bootstrap : MonoBehaviour
    {
        public GameAssets Assets;
        [Tooltip("The autopilot plays the level by itself (QA / dev only)")] public bool Autoplay;
        [Tooltip("-1 = random; any other value replays the same randomness")] public int Seed = -1;
        [Tooltip("Green FPS readout in the top-left corner (F key toggles it in play mode)")] public bool ShowFps = true;
        [Tooltip("Dev: stops the simulation (views keep updating)")] public bool Frozen;

        public GameController Game { get; private set; }
        private StageCam _cam;
        // TODO: private WorldView _world; private CrowdView ...; private Hud _hud; private FxSystem _fx;

        private bool _built;
        private readonly System.Collections.Generic.List<GameObject> _created = new System.Collections.Generic.List<GameObject>();

        private void OnEnable() { if (!_built) Setup(); }
        public void RebuildPreview() { Teardown(); Setup(); }
        private void OnDisable() { Teardown(); }

        private void Teardown()
        {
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
            var rng = new Rng(Seed >= 0 ? Seed : System.Environment.TickCount);
            // TODO: var level = new LevelModel(Assets.LevelJson.text);  var pointer = new PointerInput();
            Game = new GameController(ev, new StubInput(), rng);

            var font = new BitmapFont(Assets);
            var labels = new Labels(Assets, font);
            _cam = new StageCam(cam);
            var root = new GameObject("Scene").transform; // parent of all views
            // TODO: create the views in the same order as src/main.js, subscribe to events
            if (ShowFps) FpsCounter.Create(cam);
            ev.Reset += () => { _cam.ResetDolly(); _cam.UpdateCam(0, 0, true); };
            _cam.UpdateCam(0, (float)Game.Z, true);
            _built = true;
            if (!Application.isPlaying)
            {
                StepFrame(0.0001f, false); // lay out views once for the Edit Mode preview
                foreach (var n in new[] { "Scene", "HUD", "FPS" }) { var g = GameObject.Find(n); if (g != null) { g.hideFlags = HideFlags.DontSave; _created.Add(g); } }
            }
        }

        // one frame of the whole game (same order as the three.js loop)
        private void StepFrame(float dt, bool simulate)
        {
            if (simulate && !Frozen) Game.Tick(dt);
            _cam.UpdateCam(dt, (float)Game.Z);
            // TODO: world/crowd/boss/fx/hud .Tick(dt)
        }

        public void DebugFastForwardTo(double z)
        {
            int guard = 0; bool was = Frozen; Frozen = false;
            while (Game.Z < z && Game.State != "Win" && Game.State != "Lose" && guard++ < 60000) StepFrame(1f / 60f, true);
            _cam.UpdateCam(0, (float)Game.Z, true); Frozen = was;
        }
        public void DebugSettle(float seconds) { for (float t = 0; t < seconds; t += 1f / 60f) StepFrame(1f / 60f, false); }
        public void DebugRunFor(float seconds) { bool was = Frozen; Frozen = false; for (float t = 0; t < seconds; t += 1f / 60f) StepFrame(1f / 60f, true); Frozen = was; }
        public void DebugRunUntil(string state, int maxFrames = 60000) { bool was = Frozen; Frozen = false; for (int i = 0; i < maxFrames && Game.State != state; i++) StepFrame(1f / 60f, true); Frozen = was; }

        private void Update() { if (!Application.isPlaying || !_built) return; StepFrame(Mathf.Min(0.05f, Time.unscaledDeltaTime), true); }

        private sealed class StubInput : IGameInput
        { public double NormX { get { return 0.5; } } public void Update(double dt) { } public bool ConsumeTouchStart() { return false; }
            public void Reset() { }
            public void Sync(double normX) { } }
    }
}
