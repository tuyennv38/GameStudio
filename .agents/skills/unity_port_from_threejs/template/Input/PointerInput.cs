// Input implementations. PointerInput = mouse/touch drag (legacy Input Manager or the new Input System).
// Port of src/core/Input.js. RELATIVE drag: where the finger lands does not matter, only how far it moves.
// Pressing without moving keeps the group where it is; dragging moves it by (screen fraction x Sensitivity).
using System;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace __NS__
{
    public sealed class PointerInput : IGameInput
    {
        // sensitivity steps (same numbers as the three.js build: GameConfig.input in the JS project)
        public static double SensMin = 0.5, SensStep = 0.1; public static int SensLevels = 26, SensDefaultIndex = 5;
        public static string SensPrefKey = "__GAME__.sensitivity.v2";

        private double _normX = 0.5, _last;
        private bool _touched, _down;
        public bool Enabled = true;
        public double NormX { get { return _normX; } }

        public int SensIndex { get; private set; }
        public double Sensitivity { get { return Math.Round((SensMin + SensIndex * SensStep) * 100) / 100; } }
        public bool CanIncrease { get { return SensIndex < SensLevels - 1; } }
        public bool CanDecrease { get { return SensIndex > 0; } }
        public PointerInput() { SensIndex = Mathf.Clamp(PlayerPrefs.GetInt(SensPrefKey, SensDefaultIndex), 0, SensLevels - 1); }
        // dir = +1 / -1: next / previous step (kept in PlayerPrefs); returns the new multiplier
        public double StepSensitivity(int dir)
        {
            SensIndex = Mathf.Clamp(SensIndex + dir, 0, SensLevels - 1);
            PlayerPrefs.SetInt(SensPrefKey, SensIndex); PlayerPrefs.Save();
            return Sensitivity;
        }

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
            if (justPressed && !UiBlocked(pos)) { _down = true; _touched = true; _last = screenWidth > 0 ? pos.x / screenWidth : 0; }
            if (!pressed) _down = false;
            if (_down && screenWidth > 0) { double x = pos.x / screenWidth; _normX = Mathf.Clamp01((float)(_normX + (x - _last) * Sensitivity)); _last = x; }
        }

        // UI buttons (TRY AGAIN, sensitivity +/-) swallow the press so they do not start/steer a run
        public Func<Vector2, bool> IsOverButton;
        private bool UiBlocked(Vector2 p) { return IsOverButton != null && IsOverButton(p); }

        public bool ConsumeTouchStart() { bool t = _touched; _touched = false; return t; }
        public void Reset() { _normX = 0.5; _down = false; }          // a new run: the finger is "in the middle" again
        public void Sync(double normX) { _normX = normX; }            // the game reports where the group really may be (road limit)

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

    // AutopilotInput: port src/core/Input.js AutopilotInput for the game (reads ONLY public GameController state; Reset/Sync do nothing).
    // See examples_food_run_unity/Scripts/Input/GameInputs.cs for a complete one.
}
