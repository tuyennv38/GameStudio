// Input implementations. PointerInput = mouse/touch drag; AutopilotInput = plays the level by itself (QA/dev only).
// Port of src/core/Input.js.
using System;
using System.Linq;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace FoodRun
{
    public sealed class PointerInput : IGameInput
    {
        private double _normX = 0.5;
        private bool _touched, _down;
        public bool Enabled = true;
        public double NormX { get { return _normX; } }

        public void Update(double dt)
        {
            if (!Enabled) return;
            bool pressed, justPressed; Vector2 pos;
            Read(out pressed, out justPressed, out pos);
            if (justPressed && !UiBlocked(pos)) { _down = true; _touched = true; }
            if (!pressed) _down = false;
            if (_down && Screen.width > 0) _normX = Mathf.Clamp01(pos.x / Screen.width);
        }

        // UI buttons (TRY AGAIN) swallow the press so they do not start/steer a run
        public Func<Vector2, bool> IsOverButton;
        private bool UiBlocked(Vector2 p) { return IsOverButton != null && IsOverButton(p); }

        public bool ConsumeTouchStart() { bool t = _touched; _touched = false; return t; }

        public static void Read(out bool pressed, out bool justPressed, out Vector2 pos)
        {
#if ENABLE_INPUT_SYSTEM
            var ptr = Pointer.current;
            if (ptr != null)
            {
                pressed = ptr.press.isPressed; justPressed = ptr.press.wasPressedThisFrame; pos = ptr.position.ReadValue(); return;
            }
            pressed = false; justPressed = false; pos = Vector2.zero;
#else
            if (Input.touchCount > 0)
            {
                var t = Input.GetTouch(0);
                pressed = t.phase != TouchPhase.Ended && t.phase != TouchPhase.Canceled; justPressed = t.phase == TouchPhase.Began; pos = t.position; return;
            }
            pressed = Input.GetMouseButton(0); justPressed = Input.GetMouseButtonDown(0); pos = Input.mousePosition;
#endif
        }
    }

    public sealed class AutopilotInput : IGameInput
    {
        private readonly GameController _g;
        private double _normX = 0.5, _t, _startDelay;
        private bool _touched, _started, _dodge;
        public double NormX { get { return _normX; } }

        public AutopilotInput(GameController game, double startDelay = 0.6, bool dodge = true)
        { _g = game; _startDelay = startDelay; _dodge = dodge; }

        public void Update(double dt)
        {
            _t += dt;
            var g = _g;
            if (!_started && _t > _startDelay) { _started = true; _touched = true; }
            if (g.State != "Running") return;
            double hw = g.Level.RoadHalfWidth;
            double target = 0;
            GateModel gate = g.Level.Gates.FirstOrDefault(x => !x.Done && x.Z > g.Z - 0.1 && x.Z - g.Z < 22);
            if (gate != null)
            {
                int n = g.Crowd.Count;
                Func<GateLane, double> val = s => s.Op == "add" ? n + s.Value : n * s.Value;
                target = val(gate.Left) >= val(gate.Right) ? -hw / 2 : hw / 2;
            }
            foreach (var gap in g.Level.Gaps)
                if (gap.Pad.Z - g.Z < 11 && g.Z < gap.Pad.Z + gap.Pad.Depth)
                    target = Math.Min(hw - 0.3, (gap.Pad.XMin + gap.Pad.XMax) / 2 + 0.6);
            if (_dodge)
            {
                foreach (var s in g.Level.Saws)
                {
                    double dz = s.Z - g.Z;
                    bool overGap = g.Level.Gaps.Any(gp => s.Z > gp.ZStart - 1 && s.Z < gp.ZEnd + 1);
                    if (dz > -1 && dz < 14 && !s.Row && !overGap)
                    {
                        double sx = g.Level.SawX(s, g.Time);
                        target = sx > 0 ? Math.Min(target, sx - 2.0) : Math.Max(target, sx + 2.0);
                        target = Math.Max(-hw + 0.3, Math.Min(hw - 0.3, target));
                    }
                }
            }
            _normX = 0.5 + target / (2 * hw);
        }

        public bool ConsumeTouchStart() { bool t = _touched; _touched = false; return t; }
    }
}
