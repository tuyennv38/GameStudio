// Input implementations. Port of src/core/Input.js.
//  PointerInput  = FLOATING joystick (OBS spec E20): the press point is the joystick centre, the drag offset from it (clamped to
//                  6 % of the screen width) is the direction. A press without a drag steers nowhere. Mouse/touch via the legacy
//                  Input Manager or the new Input System (#if ENABLE_INPUT_SYSTEM). Feed(...) is the device-free core (tests).
//  AutopilotInput = plays the level by itself (QA/dev only), reads ONLY public GameController state.
using System;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace StoneGrass
{
    public sealed class PointerInput : IGameInput
    {
        public double Radius = 0.06;          // OBS E20: ring 12 % of the stage width -> radius 6 %
        public double OriginX, OriginY;       // press point, px from the top-left of the screen (read by the HUD to draw the ring)
        public double KnobX, KnobY;           // knob centre, same space
        public double StageW, StageH;         // screen size in px
        public bool Enabled = true;

        private double _dirX, _dirZ; private bool _touching, _touched;
        public double DirX { get { return _dirX; } }
        public double DirZ { get { return _dirZ; } }
        public bool Touching { get { return _touching; } }

        public void Update(double dt)
        {
            if (!Enabled) return;
            bool pressed, justPressed; Vector2 pos;
            Read(out pressed, out justPressed, out pos);
            Feed(pressed, justPressed, pos, Screen.width, Screen.height);
        }

        // pos in Unity screen px (origin bottom-left). The JS build uses px from the top, so y is flipped here.
        public void Feed(bool pressed, bool justPressed, Vector2 pos, float screenW, float screenH)
        {
            StageW = screenW; StageH = screenH;
            double px = pos.x, py = screenH - pos.y;
            if (justPressed && !_touching)
            {
                _touching = true; _touched = true;
                OriginX = px; OriginY = py; KnobX = px; KnobY = py; _dirX = 0; _dirZ = 0;
            }
            if (_touching && !pressed) { _touching = false; _dirX = 0; _dirZ = 0; return; }
            if (_touching)
            {
                double R = Radius * screenW;
                double ox = px - OriginX, oy = py - OriginY;
                double len = Math.Sqrt(ox * ox + oy * oy);
                if (len > R) { ox = ox / len * R; oy = oy / len * R; }
                KnobX = OriginX + ox; KnobY = OriginY + oy;
                _dirX = ox / R; _dirZ = -oy / R;
            }
        }

        public bool ConsumeTouchStart() { bool t = _touched; _touched = false; return t; }
        public void Reset() { _touching = false; _dirX = 0; _dirZ = 0; }
        public void Sync() { }

        public static void Read(out bool pressed, out bool justPressed, out Vector2 pos)
        {
#if ENABLE_INPUT_SYSTEM
            var ptr = Pointer.current;
            if (ptr != null) { pressed = ptr.press.isPressed; justPressed = ptr.press.wasPressedThisFrame; pos = ptr.position.ReadValue(); return; }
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

    // Plays the game by itself (QA/dev only): boustrophedon lanes over the field, goes to the SELL pad when the tower is full,
    // waits there until the sale is done. Reads only public game state.
    public sealed class AutopilotInput : IGameInput
    {
        private readonly GameController _game; private readonly AutopilotData _ap;
        private double _dirX, _dirZ; private bool _touching, _touched;
        private double _idle; private readonly double _startDelay; private int _wp;
        public double DirX { get { return _dirX; } }
        public double DirZ { get { return _dirZ; } }
        public bool Touching { get { return _touching; } }

        public AutopilotInput(GameController game, double startDelay = 0.5)
        { _game = game; _startDelay = startDelay; _ap = game.Level.Data.Autopilot; }

        public void Update(double dt)
        {
            var g = _game; var ap = _ap;
            if (g.State == "Idle")
            {
                _idle += dt;
                if (_idle > _startDelay) { _touched = true; _idle = 0; }
                _dirX = 0; _dirZ = 0; return;
            }
            if (g.State == "Selling") { _dirX = 0; _dirZ = 0; return; } // park on the pad until paid
            double tx, tz;
            if (g.Full) { tx = g.Level.PadCenterX; tz = g.Level.PadCenterZ; }
            else
            {
                // waypoint wp: lane = wp>>1; even lanes go zA->zB, odd lanes zB->zA; wp&1 = end of the lane
                int lane = _wp >> 1;
                if (lane >= ap.Lanes) { _wp = 0; return; }
                bool up = (lane & 1) == 0;
                tx = ap.XFirst + lane * ap.LaneStep;
                tz = ((_wp & 1) == 0) == up ? ap.ZA : ap.ZB;
                if (g.Z < 10 && (g.X > 2 || g.X < -2) && tz > 11) { tx = 0; tz = 10.2; } // cross the bridge first
                else if (g.Z < 10.4 && tz > 11) { tx = Math.Max(-2, Math.Min(2, tx)); }
                double dx0 = tx - g.X, dz0 = tz - g.Z;
                if (dx0 * dx0 + dz0 * dz0 < 0.64) _wp++;
            }
            if (g.Full && g.Z > 5 && g.Z < 12) { tx = 0; } // come back over the bridge
            double dx = tx - g.X, dz = tz - g.Z, len = Math.Sqrt(dx * dx + dz * dz);
            if (len < 0.05) { _dirX = 0; _dirZ = 0; } else { _dirX = dx / len; _dirZ = dz / len; }
            _touching = true;
        }
        public void Reset() { _wp = 0; _idle = 0; _dirX = 0; _dirZ = 0; }
        public void Sync() { }
        public bool ConsumeTouchStart() { bool t = _touched; _touched = false; return t; }
    }
}
