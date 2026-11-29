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
        private double _normX = 0.5, _last;
        private bool _touched, _down;
        public int SensIndex { get; private set; }
        public double Sensitivity { get { return Math.Round((GameConfig.SensMin + SensIndex * GameConfig.SensStep) * 100) / 100; } }
        public bool CanIncrease { get { return SensIndex < GameConfig.SensLevels - 1; } }
        public bool CanDecrease { get { return SensIndex > 0; } }
        public PointerInput()
        {
            SensIndex = Mathf.Clamp(PlayerPrefs.GetInt(GameConfig.SensPrefKey, GameConfig.SensDefaultIndex), 0, GameConfig.SensLevels - 1);
        }
        // dir = +1 / -1: next / previous step (kept in PlayerPrefs); returns the new multiplier
        public double StepSensitivity(int dir)
        {
            SensIndex = Mathf.Clamp(SensIndex + dir, 0, GameConfig.SensLevels - 1);
            PlayerPrefs.SetInt(GameConfig.SensPrefKey, SensIndex); PlayerPrefs.Save();
            return Sensitivity;
        }
        public bool Enabled = true;
        public double NormX { get { return _normX; } }

        public void Update(double dt)
        {
            if (!Enabled) return;
            bool pressed, justPressed; Vector2 pos;
            Read(out pressed, out justPressed, out pos);
            Feed(pressed, justPressed, pos, Screen.width);
        }

        // the drag logic, separate from the device so it can be tested by feeding it positions
        public void Feed(bool pressed, bool justPressed, Vector2 pos, float screenWidth)
        {
            // RELATIVE drag: where the finger lands does not matter, only how far it moves. Pressing without moving keeps the
            // group where it is; dragging moves it by the same fraction of the screen.
            if (justPressed && !UiBlocked(pos)) { _down = true; _touched = true; _last = screenWidth > 0 ? pos.x / screenWidth : 0; }
            if (!pressed) _down = false;
            if (_down && screenWidth > 0) { double x = pos.x / screenWidth; _normX = Mathf.Clamp01((float)(_normX + (x - _last) * Sensitivity)); _last = x; }
        }

        // UI buttons (TRY AGAIN) swallow the press so they do not start/steer a run
        public Func<Vector2, bool> IsOverButton;
        private bool UiBlocked(Vector2 p) { return IsOverButton != null && IsOverButton(p); }

        public bool ConsumeTouchStart() { bool t = _touched; _touched = false; return t; }
        public void Reset() { _normX = 0.5; _down = false; }
        public void Sync(double normX) { _normX = normX; }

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
        private double _normX = 0.5, _t, _startDelay, _idle;
        private bool _touched, _dodge;
        public double NormX { get { return _normX; } }

        public AutopilotInput(GameController game, double startDelay = 0.6, bool dodge = true)
        { _g = game; _startDelay = startDelay; _dodge = dodge; }

        public void Update(double dt)
        {
            _t += dt;
            var g = _g;
            // (re)start after every reset / level change: touch once the game has been idle for startDelay seconds
            if (g.State == "Idle") { _idle += dt; if (_idle > _startDelay) { _touched = true; _idle = 0; } } else _idle = 0;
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
        public void Reset() { }
        public void Sync(double normX) { } // the autopilot computes its own target every tick
    }
}
