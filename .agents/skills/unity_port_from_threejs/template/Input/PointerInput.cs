// Input implementations. PointerInput = mouse/touch drag (legacy Input Manager or the new Input System).
// Port of src/core/Input.js.
using System;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace __NS__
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

    // AutopilotInput: port src/core/Input.js AutopilotInput for the game (reads ONLY public GameController state);
    // see examples/food_run_unity/Scripts/Input/GameInputs.cs for a complete one.
}
