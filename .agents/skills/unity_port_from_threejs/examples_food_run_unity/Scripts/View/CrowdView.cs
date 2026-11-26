// CrowdView: renders the crowd units as billboard sprites + count badge + ground shadow. Port of src/view/CrowdView.js.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace FoodRun
{
    public sealed class CrowdView
    {
        private sealed class Ghost { public SpriteRenderer S; public float T; public bool Fall; public Vector3 Scale; }

        private readonly Transform _root; private readonly FoodRunAssets _assets; private readonly Labels _labels; private readonly GameController _game;
        private readonly Dictionary<int, SpriteRenderer> _sprites = new Dictionary<int, SpriteRenderer>();
        private readonly List<Ghost> _ghosts = new List<Ghost>();
        private readonly Dictionary<int, float> _spawn = new Dictionary<int, float>();
        private readonly Sprite _burger; private readonly float _aspect;
        private readonly Material _spriteMat;
        private readonly SpriteRenderer _badge; private string _badgeText = "";
        private readonly Transform _shadow;
        private float _squash = 1f; private bool _squashing; private bool _hidden; private float _fade = 1f;

        public CrowdView(Transform parent, FoodRunAssets assets, Labels labels, GameController game, GameEvents ev)
        {
            _root = new GameObject("Crowd").transform; _root.SetParent(parent, false);
            _assets = assets; _labels = labels; _game = game;
            _burger = assets.Get(GameConfig.SprBurger); _aspect = (float)_burger.texture.width / _burger.texture.height;
            _spriteMat = Mats.Make(null, Color.white, true);

            var badgeMat = Mats.Make(null, Color.white, true, 3100, false); // drawn on top, no depth test (renderOrder 10)
            _badge = labels.MakeSprite(_root, "CountBadge", labels.Badge("1", GameConfig.Navy), 0.6f, badgeMat);

            var glow = assets.Get(GameConfig.SprGlow).texture;
            _shadow = MeshKit.Add(_root, "Shadow", MeshKit.Quad(1, 1), Mats.Make(glow, new Color(0, 0, 0, 0.4f), true), Vector3.zero, MeshKit.Flat).transform;

            ev.GateApplied += e => { foreach (int id in e.Ids) _spawn[id] = 0f; };
            ev.UnitKilled += (id, cause) => Kill(id, cause);
            ev.CrowdSquash += () => { _squashing = true; _squash = 0f; };
            ev.WinCoin += c => { _hidden = true; };
            ev.Reset += OnReset;
        }

        private void OnReset()
        {
            foreach (var s in _sprites.Values) Dispose.Kill(s.gameObject);
            foreach (var g in _ghosts) Dispose.Kill(g.S.gameObject);
            _sprites.Clear(); _ghosts.Clear(); _spawn.Clear();
            _hidden = false; _squash = 1f; _squashing = false;
        }

        private SpriteRenderer Make(int id)
        {
            var go = new GameObject("Unit" + id); go.transform.SetParent(_root, false);
            go.AddComponent<Billboard>();
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = _burger; sr.sharedMaterial = _spriteMat;
            _sprites[id] = sr; return sr;
        }

        private void Kill(int id, string cause)
        {
            SpriteRenderer s; if (!_sprites.TryGetValue(id, out s)) return;
            _sprites.Remove(id); _ghosts.Add(new Ghost { S = s, T = 0, Fall = cause == "fall", Scale = s.transform.localScale });
        }

        private void SetSize(SpriteRenderer sr, float w, float h)
        {
            var b = sr.sprite.bounds.size; sr.transform.localScale = new Vector3(w / b.x, h / b.y, 1f);
        }

        public void Tick(float dt)
        {
            var g = _game; var crowd = g.Crowd; float size = (float)crowd.UnitSize();
            // FX-10 squash curve: 0.25 -> 1 over 0.6 s (ease-out back)
            float sq = 1f;
            if (_squashing)
            {
                _squash = Mathf.Min(1f, _squash + dt / 0.6f);
                float t = _squash; sq = 0.25f + 0.75f * (1f - Mathf.Pow(1f - t, 3f)) + Mathf.Sin(t * Mathf.PI) * 0.06f;
                if (_squash >= 1f) _squashing = false;
            }
            _fade += ((_hidden ? 0f : 1f) - _fade) * Mathf.Min(1f, dt * 10f);
            if (_hidden && _fade < 0.002f) _fade = 0f; // avoid denormal alphas; fully hidden sprites are switched off below
            var level = g.Level;
            foreach (var u in crowd.Units)
            {
                SpriteRenderer s; if (!_sprites.TryGetValue(u.Id, out s)) s = Make(u.Id);
                float wx = (float)(g.X + u.Ox * sq), wz = (float)(g.Z + u.Oz);
                float y = (float)level.HeightAt(wz);
                float sx = 1f, sy = 1f;
                if (u.Air != null)
                {
                    var gp = level.FindGap(u.Air);
                    if (gp != null)
                    {
                        var js = level.GetJumpState(gp, wz); y += (float)js.Offset;
                        // squash sliding up the ramp, stretch on take-off, squash again on landing
                        if (js.Phase == "ramp") { sx = 1.08f; sy = 0.9f; } else if (js.Phase == "launch") { sx = 0.93f; sy = 1.14f; } else if (js.Phase == "land") { sx = 1.1f; sy = 0.9f; }
                    }
                }
                s.transform.position = new Vector3(wx, y, wz);
                s.enabled = _fade > 0f;
                // spawn fade: transparent cyan -> opaque (FX-03, 200-300 ms)
                float a = 1f, k = 1f;
                float st;
                if (_spawn.TryGetValue(u.Id, out st))
                {
                    float t = st + dt; k = Mathf.Min(1f, t / 0.28f);
                    if (t >= 0.28f) _spawn.Remove(u.Id); else _spawn[u.Id] = t;
                    a = k;
                }
                // three.js setRGB takes linear values: encode to sRGB for the gamma-space pipeline
                s.color = new Color(Enc(0.5f + 0.5f * k), Enc(0.9f + 0.1f * k), 1f, a * _fade);
                float pop = 0.35f + 0.65f * k; // newborn pops up while it spills out
                SetSize(s, size * _aspect * sq * pop * sx, size * pop * sy);
            }
            for (int i = _ghosts.Count - 1; i >= 0; i--)
            {
                var gh = _ghosts[i]; gh.T += dt;
                float life = gh.Fall ? 0.55f : 0.12f, k = 1f - gh.T / life;
                if (k <= 0f) { Dispose.Kill(gh.S.gameObject); _ghosts.RemoveAt(i); continue; }
                if (gh.Fall)
                {
                    var p = gh.S.transform.position; p.y -= 4.5f * dt; gh.S.transform.position = p;
                    gh.S.transform.localScale *= 0.985f; gh.S.color = new Color(1, 1, 1, k * _fade); continue;
                }
                gh.S.transform.localScale *= 0.9f + 0.1f * k; gh.S.color = new Color(1, 1, 1, k * _fade);
            }
            // badge + shadow
            int n = crowd.Count; float fr = (float)crowd.FormationRadius();
            _badge.gameObject.SetActive(n > 0 && !_hidden && g.State != "Win");
            if (n > 0)
            {
                string txt = n.ToString();
                if (txt != _badgeText) { _labels.SetEntry(_badge, _labels.Badge(txt, GameConfig.Navy), 0.62f); _badgeText = txt; }
                _badge.transform.position = new Vector3((float)g.X, (float)level.HeightAt(g.Z) + size * 1.05f + 0.55f, (float)g.Z + fr * 0.55f);
            }
            bool overGap = false;
            foreach (var gp in level.Gaps) if (g.Z > gp.ZStart - 1 && g.Z < gp.ZEnd + 1) overGap = true;
            _shadow.gameObject.SetActive(n > 0 && !_hidden && !overGap);
            float sw = (fr * 2 + size) * sq * 1.15f;
            _shadow.localScale = new Vector3(sw, sw * 0.8f, 1f);
            _shadow.position = new Vector3((float)g.X, (float)level.HeightAt(g.Z) + 0.02f, (float)g.Z);
        }

        private static float Enc(float v) { return v <= 0.0031308f ? v * 12.92f : 1.055f * Mathf.Pow(v, 1f / 2.4f) - 0.055f; }
    }
}
