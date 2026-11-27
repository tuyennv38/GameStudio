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
            public Vector3 P, V; public float Rot; public Billboard Bb; public float D0, D1, Op;
        }

        private readonly Transform _root; private readonly FoodRunAssets _assets; private readonly Material _mat, _flashMat, _glowMat;
        private readonly List<Item> _items = new List<Item>();
        private readonly Sprite _glow, _shardA, _shardB;

        public FxSystem(Transform parent, FoodRunAssets assets, GameEvents ev)
        {
            _root = new GameObject("Fx").transform; _root.SetParent(parent, false);
            _assets = assets; _mat = Mats.Make(null, Color.white, true);
            _flashMat = Mats.Make(null, Color.white, true, 3050, false); // white cloud: drawn over the crowd
            _glowMat = Mats.Make(null, Color.white, true, 3051, false); _glowMat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One); // additive
            _glow = assets.Get(GameConfig.SprGlow); _shardA = assets.Get(GameConfig.SprShardA); _shardB = assets.Get(GameConfig.SprShardB);
            ev.Reset += Clear;
        }

        // Items are pooled (GameObject + SpriteRenderer + Billboard are created once and re-used): a gate flash or a
        // 40-piece boss shatter does not Instantiate/Destroy anything while playing.
        private readonly Stack<Item> _pool = new Stack<Item>();

        private void Release(Item it) { it.S.gameObject.SetActive(false); _pool.Push(it); }
        private void Clear() { foreach (var it in _items) Release(it); _items.Clear(); }

        // creates the pooled objects up front so the first gate / shatter has nothing to allocate
        public void Prewarm(int count)
        {
            for (int i = 0; i < count; i++) { var it = Spawn("Fx", _glow, Vector3.zero); _items.Remove(it); Release(it); }
        }

        private Item Spawn(string name, Sprite sprite, Vector3 pos, Material mat = null)
        {
            Item it;
            if (_pool.Count > 0)
            {
                it = _pool.Pop(); it.S.gameObject.SetActive(true); it.S.gameObject.name = name;
            }
            else
            {
                var go = new GameObject(name); go.transform.SetParent(_root, false);
                var bb = go.AddComponent<Billboard>();
                var sr = go.AddComponent<SpriteRenderer>();
                it = new Item { S = sr, Bb = bb };
            }
            it.S.transform.position = pos; it.S.sprite = sprite; it.S.sharedMaterial = mat != null ? mat : _mat; it.S.color = Color.white;
            it.P = pos; it.V = Vector3.zero; it.T = 0; it.Rot = 0; it.Shard = false; it.Bb.Roll = 0;
            _items.Add(it); return it;
        }

        private static void SetSize(SpriteRenderer sr, float w, float h)
        {
            var b = sr.sprite.bounds.size; sr.transform.localScale = new Vector3(w / b.x, h / b.y, 1f);
        }

        // white flash over the whole crowd, ~120 ms. r0 = radius of the pack before the gate, r1 = after:
        // the cloud starts as big as the old pack and grows to the new one.
        public void Dust(float x, float y, float z, float r0 = 0.5f, float r1 = -1f)
        {
            if (r1 < 0) r1 = r0;
            float d0 = Mathf.Max(1.0f, r0 * 2.4f), d1 = Mathf.Max(1.4f, r1 * 2.7f);
            var it = Spawn("Dust", _glow, new Vector3(x, y, z), _flashMat); it.Life = 0.12f; it.D0 = d0; it.D1 = d1; it.Op = 0.95f; SetSize(it.S, d0, d0);
            if (GameConfig.JuiceFlashGlow > 0)
            { var g = Spawn("DustGlow", _glow, new Vector3(x, y, z), _glowMat); g.Life = 0.2f; g.D0 = d0; g.D1 = d1; g.Op = (float)GameConfig.JuiceFlashGlow; SetSize(g.S, d0, d0); }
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
                if (k >= 1f) { Release(it); int last = _items.Count - 1; _items[i] = _items[last]; _items.RemoveAt(last); continue; }
                if (!it.Shard)
                {
                    float e = 1f - (1f - k) * (1f - k); float sc = it.D0 + (it.D1 - it.D0) * e; SetSize(it.S, sc, sc); it.S.color = new Color(1, 1, 1, it.Op * (1f - k * k));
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
