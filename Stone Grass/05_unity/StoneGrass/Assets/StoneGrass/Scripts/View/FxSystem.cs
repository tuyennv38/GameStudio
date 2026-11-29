// FxSystem: view-only particles, pooled (ParticleSystem with a fixed max, no allocation while emitting). Port of src/view/FxSystem.js.
//  FX-01 / FEEL-01: pale grass dust around the saws, 2-3 frames long.
//  FX-04: green grass sparkles in the factory funnel while selling.
// three.js Points have a size in "world units divided by tan(fov/2)" (size attenuation), so the quad size here is size * tan(fov/2).
using System;
using System.Collections.Generic;
using UnityEngine;

namespace StoneGrass
{
    // pooled burst of soft round sprites (port of the JS Burst class); positions/velocities in gameplay axes
    public sealed class Burst
    {
        private readonly ParticleSystem _ps; private ParticleSystem.EmitParams _ep; private readonly float _size; private readonly Color _color;

        public Burst(Transform parent, string name, float size, Color srgbColor, Texture tex, int max, List<UnityEngine.Object> owned)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false);
            _ps = go.AddComponent<ParticleSystem>();
            _ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _ps.main; main.playOnAwake = false; main.loop = false; main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = max; main.startSpeed = 0f; main.gravityModifier = 0f; main.startRotation = 0f;
            var em = _ps.emission; em.enabled = false;
            var sh = _ps.shape; sh.enabled = false;
            var r = go.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Billboard;
            var mat = Mats.Basic(Color.white, tex, false, Mats.VcSrgb, true, false, true); owned.Add(mat); r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            _size = size * Mathf.Tan(GameConfig.CamFov * 0.5f * Mathf.Deg2Rad); _color = srgbColor;
            _ep = new ParticleSystem.EmitParams { startColor = srgbColor, startSize = _size };
            _ps.Play();
        }

        public void Emit(float x, float y, float z, float vx, float vy, float vz, float life)
        {
            _ep.position = new Vector3(x, y, z); _ep.velocity = new Vector3(vx, vy, vz); _ep.startLifetime = life; _ep.startSize = _size; _ep.startColor = _color;
            _ps.Emit(_ep, 1);
        }

        public void Clear() { _ps.Clear(); }
        public void Destroy() { Dispose.Kill(_ps.gameObject); }
    }

    public sealed class FxSystem
    {
        private readonly LevelModel _level; private readonly GameEvents _bus; private int _readIdx, _n;
        private readonly Burst _dust, _spark; private readonly Vector3 _funnel;
        private readonly List<UnityEngine.Object> _owned = new List<UnityEngine.Object>();

        public FxSystem(StageCam stage, GameAssets assets, GameEvents bus, LevelModel level, Transform root)
        {
            _level = level; _bus = bus;
            var dot = new Texture2D(32, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp }; _owned.Add(dot);   // radial gradient, alpha 1 -> 0
            var px = new Color32[32 * 32];
            for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++)
            { float dx = x + 0.5f - 16f, dy = y + 0.5f - 16f, r = Mathf.Sqrt(dx * dx + dy * dy); px[y * 32 + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(1f - (r - 1f) / 14f) * 255f + 0.5f)); }
            dot.SetPixels32(px); dot.Apply(false);
            _dust = new Burst(root, "Dust", 0.45f, Mats.Hex("#e6efd2", 0.9f), dot, 96, _owned);
            _spark = new Burst(root, "Sparkles", 0.5f, Mats.Hex("#6cd84a", 0.9f), assets.GetSprite("sparkle").texture, 64, _owned);
            var f = level.Data.Factory; _funnel = new Vector3((float)f.FunnelX, (float)f.FunnelY, (float)f.FunnelZ);
            bus.Reset += OnReset; bus.SellBlocks += OnSellBlocks;
        }

        public void Release()
        {
            _bus.Reset -= OnReset; _bus.SellBlocks -= OnSellBlocks;
            _dust.Destroy(); _spark.Destroy();
            foreach (var o in _owned) Dispose.Kill(o);
            _owned.Clear();
        }

        private void OnReset() { _readIdx = 0; _dust.Clear(); _spark.Clear(); }

        private void OnSellBlocks(int n, int count)
        {
            int k = Math.Min(n, 3);
            for (int j = 0; j < k; j++)
            {
                float a = (_n++) * 2.399f, ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                _spark.Emit(_funnel.x + ca * 0.5f, _funnel.y + 0.3f, _funnel.z - sa * 0.5f, ca * 1.2f, 1.4f, -sa * 1.2f, 0.5f);   // z (and vz) mirrored vs JS
            }
        }

        public void Update(float dt, GameController game)
        {
            var f = _level.Field;
            // new cut cells since last frame -> dust (at most dustPerFrame, the most recent ones)
            int start = Math.Max(_readIdx, f.CutCount - GameConfig.JuiceDustPerFrame);
            for (int k = start; k < f.CutCount; k++)
            {
                int i = f.CutLog[k], col = i % f.Cols, row = i / f.Cols; float a = (_n++) * 2.399f;
                _dust.Emit((float)f.CellX(col), 0.25f, (float)f.CellZ(row), Mathf.Cos(a) * 1.4f, 0.9f, -Mathf.Sin(a) * 1.4f, (float)GameConfig.JuiceDustLife);
            }
            _readIdx = f.CutCount;
        }
    }
}
