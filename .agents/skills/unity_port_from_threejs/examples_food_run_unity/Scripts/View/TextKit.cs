// Bitmap font (loose glyph PNGs, no metrics file) + cached world labels. Port of src/view/BitmapFont.js and Labels.js.
// Layout rules (INF): baseline = glyph bottom, gap 6% of cap height, space 35%, '+' centred on cap height,
// outline = tinted copies of the glyph at 16 angles.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace FoodRun
{
    public sealed class GlyphMask { public int W, H; public byte[] A; }

    public sealed class BitmapFont
    {
        private const float Cap = 90f;
        private readonly Dictionary<char, GlyphMask> _g = new Dictionary<char, GlyphMask>();

        private static string FileFor(char ch)
        {
            switch (ch)
            {
                case '+': return "plus"; case '#': return "hash"; case '%': return "percent"; case '!': return "excl"; case '.': return "dot";
                case 'e': return "lc_e"; case 'l': return "lc_l"; case 'v': return "lc_v";
            }
            if (ch >= '0' && ch <= '9') return ch.ToString();
            if ("ACDEGILMNOPRTVXY".IndexOf(ch) >= 0) return "up_" + ch;
            return null;
        }

        public BitmapFont(FoodRunAssets assets)
        {
            foreach (char ch in "0123456789+#%!.elvACDEGILMNOPRTVXY")
            {
                var tex = assets.Get("Font/f1_" + FileFor(ch)).texture;
                var px = tex.GetPixels32();
                var a = new byte[px.Length];
                for (int i = 0; i < px.Length; i++) a[i] = px[i].a;
                // GetPixels32 is bottom-up; masks are stored top-down
                var top = new byte[a.Length];
                for (int y = 0; y < tex.height; y++) Array.Copy(a, y * tex.width, top, (tex.height - 1 - y) * tex.width, tex.width);
                _g[ch] = new GlyphMask { W = tex.width, H = tex.height, A = top };
            }
        }

        public Painter Render(string text, float height = 90f, Color? fill = null, Color? outline = null, float outlinePx = 5f, float gap = 0.06f, float space = 0.35f)
        {
            Color f = fill ?? Color.white;
            float s = height / Cap;
            float pad = outline.HasValue ? Mathf.Ceil(outlinePx * s) + 1 : 1;
            var items = new List<KeyValuePair<GlyphMask, Rect>>();
            float x = 0;
            foreach (char ch in text)
            {
                if (ch == ' ') { x += Cap * space * s; continue; }
                GlyphMask g; if (!_g.TryGetValue(ch, out g)) continue;
                float w = g.W * s, h = g.H * s;
                float y = Cap * s - h;
                if (ch == '+') y = (Cap * s - h) / 2;
                items.Add(new KeyValuePair<GlyphMask, Rect>(g, new Rect(x, y, w, h)));
                x += w + Cap * gap * s;
            }
            int W = Math.Max(2, (int)Math.Ceiling(x - Cap * gap * s) + (int)(pad * 2));
            int H = (int)Math.Ceiling(Cap * s * 1.12f) + (int)(pad * 2);
            var p = new Painter(W, H);
            if (outline.HasValue)
            {
                int steps = 16; float r = outlinePx * s;
                foreach (var it in items)
                    for (int i = 0; i < steps; i++)
                    {
                        float a = (float)i / steps * Mathf.PI * 2;
                        p.DrawMask(it.Key.A, it.Key.W, it.Key.H, pad + it.Value.x + Mathf.Cos(a) * r, pad + it.Value.y + Mathf.Sin(a) * r, it.Value.width, it.Value.height, outline.Value);
                    }
            }
            foreach (var it in items) p.DrawMask(it.Key.A, it.Key.W, it.Key.H, pad + it.Value.x, pad + it.Value.y, it.Value.width, it.Value.height, f);
            return p;
        }
    }

    // cached sprites for labels (count badges, gate values, banners). Port of Labels.js.
    public sealed class Labels
    {
        public sealed class Entry { public Sprite Sprite; public float Aspect; public Texture2D Tex; }

        private readonly FoodRunAssets _assets;
        public readonly BitmapFont Font;
        private readonly Dictionary<string, Entry> _cache = new Dictionary<string, Entry>();
        private readonly Queue<string> _order = new Queue<string>();
        private GlyphMask _circle;

        public Labels(FoodRunAssets assets, BitmapFont font) { _assets = assets; Font = font; }

        public GlyphMask CircleMask()
        {
            if (_circle == null)
            {
                var tex = _assets.Get(GameConfig.SprCircle).texture;
                var px = tex.GetPixels32(); var top = new byte[px.Length];
                for (int y = 0; y < tex.height; y++) for (int x = 0; x < tex.width; x++) top[(tex.height - 1 - y) * tex.width + x] = px[y * tex.width + x].a;
                _circle = new GlyphMask { W = tex.width, H = tex.height, A = top };
            }
            return _circle;
        }

        // white ring + coloured disc + white digits (E03, E11, E22)
        public Painter BadgePainter(string text, Color color)
        {
            var digits = Font.Render(text, 70f, Color.white);
            int W = Math.Max(150, digits.W + 70), H = 150;
            var p = new Painter(W, H); var c = CircleMask();
            p.DrawMask(c.A, c.W, c.H, 0, 0, W, H, Color.white);
            p.DrawMask(c.A, c.W, c.H, 9, 9, W - 18, H - 18, color);
            p.DrawPainter(digits, Mathf.RoundToInt((W - digits.W) / 2f), Mathf.RoundToInt((H - digits.H) / 2f + 2));
            return p;
        }

        private Entry Cached(string key, Func<Painter> make)
        {
            Entry e;
            if (_cache.TryGetValue(key, out e)) return e;
            if (_cache.Count > 300)
            {
                string old = _order.Dequeue(); var oe = _cache[old];
                Dispose.Kill(oe.Sprite); Dispose.Kill(oe.Tex); _cache.Remove(old);
            }
            var p = make();
            var tex = p.ToTexture(true);
            e = new Entry { Tex = tex, Aspect = (float)p.W / p.H, Sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f) };
            _cache[key] = e; _order.Enqueue(key);
            return e;
        }

        public Entry Badge(string text, string colorHex) { return Cached("b" + colorHex + text, () => BadgePainter(text, Mats.Hex(colorHex))); }
        public Entry GateValue(string text) { return Cached("g" + text, () => Font.Render(text, 120f, Color.white, Mats.Hex(GameConfig.Navy), 9f)); }
        public Entry Outlined(string text, string fill, string outline, float height = 110f, float px = 8f)
        { return Cached("o" + fill + outline + height + text, () => Font.Render(text, height, Mats.Hex(fill), Mats.Hex(outline), px)); }

        // sprite renderer with world height `worldHeight` (width from the label aspect)
        public SpriteRenderer MakeSprite(Transform parent, string name, Entry e, float worldHeight, Material mat)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false);
            go.AddComponent<Billboard>();
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = e.Sprite; sr.sharedMaterial = mat;
            Fit(sr, e, worldHeight);
            return sr;
        }
        public void SetEntry(SpriteRenderer sr, Entry e, float worldHeight) { sr.sprite = e.Sprite; Fit(sr, e, worldHeight); }
        private static void Fit(SpriteRenderer sr, Entry e, float worldHeight)
        {
            var size = sr.sprite.bounds.size; // 1 unit = 100px
            sr.transform.localScale = new Vector3(worldHeight * e.Aspect / size.x, worldHeight / size.y, 1f);
        }
    }
}
