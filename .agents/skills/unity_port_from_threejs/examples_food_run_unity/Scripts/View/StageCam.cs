// Camera rig: follows the group's z with a lag (FX-02) and dollies up at the finish (FX-11).
// Port of src/view/Stage.js. Gameplay axes need no flip in Unity.
using UnityEngine;

namespace FoodRun
{
    public sealed class StageCam
    {
        public readonly Camera Cam;
        public float CamZ;
        private float _dy, _dz, _t = 1, _dur = 1, _fromY, _fromZ;

        public StageCam(Camera cam)
        {
            Cam = cam;
            cam.orthographic = false; cam.fieldOfView = GameConfig.CamFov; cam.nearClipPlane = 0.1f; cam.farClipPlane = 400f;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Mats.Hex(GameConfig.Fog);
            Billboard.Cam = cam.transform;
        }

        public void StartDolly(float duration) { _fromY = _dy; _fromZ = _dz; _t = 0; _dur = duration; }
        public void ResetDolly() { _dy = _dz = 0; _t = 1; _fromY = _fromZ = 0; _dur = 1; }

        public void UpdateCam(float dt, float groupZ, bool snap = false)
        {
            if (snap) CamZ = groupZ; else CamZ += (groupZ - CamZ) * (1f - Mathf.Exp(-dt / GameConfig.CamFollowLag));
            if (_t < 1)
            {
                _t = Mathf.Min(1f, _t + dt / _dur);
                float e = _t * _t * (3f - 2f * _t);
                _dy = _fromY + (GameConfig.CamDollyY - _fromY) * e;
                _dz = _fromZ + (GameConfig.CamDollyZ - _fromZ) * e;
            }
            var tr = Cam.transform;
            tr.position = new Vector3(GameConfig.CamOffsetX, GameConfig.CamOffsetY + _dy, CamZ + GameConfig.CamOffsetZ + _dz);
            tr.LookAt(new Vector3(0, 0, CamZ + GameConfig.CamLookAhead), Vector3.up);
        }
    }
}
