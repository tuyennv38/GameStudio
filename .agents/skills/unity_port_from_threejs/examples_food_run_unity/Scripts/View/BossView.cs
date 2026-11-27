// BossView: far = cluster of small apples with label "20"; near = one big apple that changes face.
// States come from gameplay: smile -> angry (FX-06) -> panic (FX-07) -> dead (FX-08). Port of src/view/BossView.js.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace FoodRun
{
    public sealed class BossView
    {
        private readonly Transform _root, _clusterRoot; private readonly Labels _labels; private readonly GameController _game; private readonly FxSystem _fx;
        private BossModel _boss { get { return _game.Level.Boss; } } // levels differ (position, hp) and Reset() re-creates the object
        private readonly Sprite _smile, _angry, _panic;
        private readonly SpriteRenderer _big, _badge; private readonly List<KeyValuePair<SpriteRenderer, Vector2>> _minis = new List<KeyValuePair<SpriteRenderer, Vector2>>();
        private Labels.LiveBadge _live; private int _badgeVal = -1; private float _shown = 20f, _target = 20f;
        private float _squash = 1f, _deadT; private bool _dead, _shattered; private string _state = "smile"; private int _hp;

        public BossView(Transform parent, FoodRunAssets assets, Labels labels, GameController game, GameEvents ev, FxSystem fx)
        {
            _labels = labels; _game = game; _fx = fx;
            _root = new GameObject("Boss").transform; _root.SetParent(parent, false);
            _smile = assets.Get(GameConfig.SprBossSmile); _angry = assets.Get(GameConfig.SprBossAngry); _panic = assets.Get(GameConfig.SprBossPanic);
            var mat = Mats.Make(null, Color.white, true);
            _big = NewSprite("Apple", _smile, mat, _root);
            _clusterRoot = new GameObject("Cluster").transform; _clusterRoot.SetParent(_root, false);
            // far cluster (E10): 7 mini apples
            float[,] off = { { 0, 0 }, { -0.55f, 0.25f }, { 0.55f, 0.25f }, { -0.3f, -0.35f }, { 0.3f, -0.35f }, { -0.9f, -0.2f }, { 0.9f, -0.2f } };
            for (int i = 0; i < 7; i++) _minis.Add(new KeyValuePair<SpriteRenderer, Vector2>(NewSprite("Mini" + i, _smile, mat, _clusterRoot), new Vector2(off[i, 0], off[i, 1])));
            var badgeMat = Mats.Make(null, Color.white, true, 3100, false);
            _live = labels.MakeLiveBadge(GameConfig.EnemyRed);
            _badge = labels.MakeSprite(_root, "BossBadge", _live.Set("20"), 0.9f, badgeMat);
            _hp = _boss.Count;
            ev.BossState += SetState; ev.BossCount += (c, m) => { _hp = c; }; ev.Reset += OnReset;
        }

        private static SpriteRenderer NewSprite(string name, Sprite sp, Material mat, Transform parent)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.AddComponent<Billboard>();
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = sp; sr.sharedMaterial = mat; return sr;
        }
        private static void SetSize(SpriteRenderer sr, float w, float h) { var b = sr.sprite.bounds.size; sr.transform.localScale = new Vector3(w / b.x, h / b.y, 1f); }

        private void OnReset()
        {
            _dead = false; _deadT = 0; _squash = 1f; _state = "smile"; _hp = _boss.Count; _shown = 20f; _target = 20f;
            _big.sprite = _smile; _big.gameObject.SetActive(true);
        }

        private void SetState(string s)
        {
            _state = s;
            if (s == "dead") { _dead = true; _deadT = 0; return; }
            _big.sprite = s == "angry" ? _angry : s == "panic" ? _panic : _smile;
        }

        public void Tick(float dt)
        {
            var g = _game; var b = _boss; float bz = (float)b.Z;
            float dist = bz - (float)g.Z;
            // label 20 -> 40 as the cluster "eats" the gate in front (INF): ramps when we get close
            _target = dist < 70f ? b.Count : 20f;
            _shown += (_target - _shown) * Mathf.Min(1f, dt * 4f);
            bool near = dist < 38f || _state != "smile" || _dead;
            _clusterRoot.gameObject.SetActive(!near && !_dead);
            const float bigH = 2.6f;
            if (_dead)
            {
                _deadT += dt;
                float t = Mathf.Min(1f, _deadT / 0.18f);
                _squash = 1f - 0.85f * t; // FX-08: squash flat, then shatter
                if (!_shattered && t >= 1f) { _shattered = true; _fx.Shatter(0, bigH * 0.45f, bz); _big.gameObject.SetActive(false); }
                _badge.gameObject.SetActive(false);
            }
            else
            {
                _shattered = false;
                _big.gameObject.SetActive(near);
                float hpRatio = Mathf.Max(0, _hp) / (float)b.Count;
                float target = _state == "panic" ? 0.4f + 0.6f * hpRatio : 1f;
                _squash += (target - _squash) * Mathf.Min(1f, dt * 14f);
            }
            float aspect = 214f / 240f;
            SetSize(_big, bigH * aspect * (1f + (1f - _squash) * 0.45f), bigH * _squash);
            _big.transform.position = new Vector3(0, 0, bz);
            const float mh = 0.8f;
            foreach (var m in _minis) { SetSize(m.Key, mh * 0.85f, mh); m.Key.transform.position = new Vector3(m.Value.x, 0, bz + m.Value.y); }
            if (!_dead)
            {
                _badge.gameObject.SetActive(true);
                double v = _state == "panic" ? _hp : _shown;
                int shown = Math.Max(0, (int)Math.Floor(v + 0.5));
                if (shown != _badgeVal) { _badgeVal = shown; _labels.SetEntry(_badge, _live.Set(shown.ToString()), near ? 0.9f : 0.7f); } // redrawn in place
                _badge.transform.position = new Vector3(0, near ? bigH * _squash + 0.7f : 1.45f, bz);
            }
        }
    }
}
