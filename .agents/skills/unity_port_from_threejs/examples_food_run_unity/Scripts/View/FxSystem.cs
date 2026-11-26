// Tiny sprite particle helper: gate dust (FX-03/E30) and boss shards (FX-08/E31). Port of src/view/FxSystem.js.
// Unity alternative later: ParticleSystem prefabs; this keeps the look and timing identical to the three.js build.
using System.Collections.Generic;
using UnityEngine;

namespace FoodRun
{
    public sealed class FxSystem
    {
        private sealed class Item
        {
            public SpriteRenderer S; public bool Shard; public float T, Life;
            public Vector3 P, V; public float Rot; public Billboard Bb;
        }

        private readonly Transform _root; private readonly FoodRunAssets _assets; private readonly Material _mat;
        private readonly List<Item> _items = new List<Item>();
        private readonly Sprite _glow, _shardA, _shardB;

        public FxSystem(Transform parent, FoodRunAssets assets, GameEvents ev)
        {
            _root = new GameObject("Fx").transform; _root.SetParent(parent, false);
            _assets = assets; _mat = Mats.Make(null, Color.white, true);
            _glow = assets.Get(GameConfig.SprGlow); _shardA = assets.Get(GameConfig.SprShardA); _shardB = assets.Get(GameConfig.SprShardB);
            ev.Reset += Clear;
        }

        private void Clear() { foreach (var it in _items) Dispose.Kill(it.S.gameObject); _items.Clear(); }

        private Item Spawn(string name, Sprite sprite, Vector3 pos)
        {
            var go = new GameObject(name); go.transform.SetParent(_root, false); go.transform.position = pos;
            var bb = go.AddComponent<Billboard>();
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = sprite; sr.sharedMaterial = _mat;
            var it = new Item { S = sr, Bb = bb, P = pos };
            _items.Add(it); return it;
        }

        private static void SetSize(SpriteRenderer sr, float w, float h)
        {
            var b = sr.sprite.bounds.size; sr.transform.localScale = new Vector3(w / b.x, h / b.y, 1f);
        }

        // white dust flash ~100 ms
        public void Dust(float x, float y, float z)
        {
            var it = Spawn("Dust", _glow, new Vector3(x, y, z)); it.Life = 0.25f; SetSize(it.S, 0.5f, 0.5f);
        }

        // ~40 red pieces, ~2.2 s
        public void Shatter(float x, float y, float z)
        {
            for (int i = 0; i < 40; i++)
            {
                var it = Spawn("Shard", i % 2 == 0 ? _shardA : _shardB, new Vector3(x, y, z));
                it.Shard = true; it.Life = 1.6f + Random.value * 0.6f;
                float sz = 0.2f + Random.value * 0.25f; SetSize(it.S, sz * 1.2f, sz);
                float a = Random.value * Mathf.PI * 2, sp = 2.5f + Random.value * 5f;
                it.V = new Vector3(Mathf.Cos(a) * sp * 0.9f, 3f + Random.value * 5f, Mathf.Sin(a) * sp * 0.9f);
                it.Rot = (Random.value - 0.5f) * 8f;
            }
        }

        public void Tick(float dt)
        {
            for (int i = _items.Count - 1; i >= 0; i--)
            {
                var it = _items[i]; it.T += dt;
                float k = it.T / it.Life;
                if (k >= 1f) { Dispose.Kill(it.S.gameObject); _items.RemoveAt(i); continue; }
                if (!it.Shard)
                {
                    float sc = 0.5f + k * 1.6f; SetSize(it.S, sc, sc); it.S.color = new Color(1, 1, 1, 1f - k);
                }
                else
                {
                    it.V.y -= 14f * dt;
                    it.P.x += it.V.x * dt; it.P.y = Mathf.Max(0.05f, it.P.y + it.V.y * dt); it.P.z += it.V.z * dt;
                    if (it.P.y <= 0.05f) { it.V.y *= -0.3f; it.V.x *= 0.7f; it.V.z *= 0.7f; }
                    it.S.transform.position = it.P;
                    it.Bb.Roll += it.Rot * dt;
                    it.S.color = new Color(1, 1, 1, k > 0.75f ? 1f - (k - 0.75f) / 0.25f : 1f);
                }
            }
        }
    }
}
