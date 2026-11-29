// Camera rig. Port of src/view/Stage.js (renderer + camera): follows the mower with a lag and slides sideways while selling (FX-05).
// Gameplay axes need no flip in Unity (the JS Coords.setThree flip is the mirror of the Unity mapping, see GlbImporter).
using UnityEngine;

namespace StoneGrass
{
    public sealed class StageCam
    {
        public readonly Camera Cam;
        private float _fx, _fz, _shift; // followed point and the sideways shift that reveals the factory

        public StageCam(Camera cam)
        {
            Cam = cam;
            cam.orthographic = false; cam.fieldOfView = GameConfig.CamFov; cam.nearClipPlane = 0.1f; cam.farClipPlane = 300f;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Mats.Hex(GameConfig.Sky);
        }

        // follow the mower (gameplay x, z) with a lag; slide sideways while selling (FX-05)
        public void Update(float dt, GameController game, bool snap = false)
        {
            float k = snap ? 1f : 1f - Mathf.Exp(-dt / GameConfig.CamFollowLag);
            _fx += ((float)game.X - _fx) * k; _fz += ((float)game.Z - _fz) * k;
            float ts = game.State == "Selling" ? GameConfig.CamSellShiftX : 0f;
            _shift += (ts - _shift) * (snap ? 1f : 1f - Mathf.Exp(-dt / (GameConfig.CamSellShiftTime / 3f)));
            float cx = _fx + _shift;
            var tr = Cam.transform;
            tr.position = new Vector3(cx + GameConfig.CamOffsetX, GameConfig.CamOffsetY, _fz + GameConfig.CamOffsetZ);
            tr.LookAt(new Vector3(cx, 0, _fz + GameConfig.CamLookAhead), Vector3.up);
        }

        // gameplay point -> position in % of the stage from the top-left (for the HUD floating texts)
        public void Project(float x, float y, float z, out float px, out float py)
        {
            var v = Cam.WorldToViewportPoint(new Vector3(x, y, z));
            px = v.x * 100f; py = (1f - v.y) * 100f;
        }
    }
}
