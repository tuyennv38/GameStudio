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

        // ---- live badge: a count that changes all the time (crowd size, boss hp) --------------------------------
        // Building a Painter + Texture2D + Sprite for every new number costs ~15 ms and ~1 MB (float RGBA canvas), which
        // was the lag on every gate / saw / fight tick. LiveBadge pre-renders the ring + disc and the digit tiles ONCE,
        // then redraws a number by copying bytes into a reused texture (no allocation, ~0.1 ms).
        private sealed class DigitTile { public int W, H; public byte[] A; }
        private readonly Dictionary<char, DigitTile> _tiles = new Dictionary<char, DigitTile>();
        private DigitTile Tile(char ch)
        {
            DigitTile t;
            if (_tiles.TryGetValue(ch, out t)) return t;
            var p = Font.Render(ch.ToString(), 70f, Color.white);
            t = new DigitTile { W = p.W, H = p.H, A = new byte[p.W * p.H] };
            for (int i = 0; i < t.A.Length; i++) t.A[i] = (byte)Mathf.Clamp(Mathf.RoundToInt(p.A[i] * 255f), 0, 255);
            _tiles[ch] = t; return t;
        }

        public sealed class LiveBadge
        {
            private sealed class Variant { public int W, H; public Texture2D Tex; public Color32[] Base, Buf; public Entry E; }
            private const float Gap = 4.2f; // gap between digits = 6% of the cap height at 70 px (same layout rule as BitmapFont)
            private readonly Labels _l; private readonly Color _color;
            private readonly Variant[] _v = new Variant[6]; // by number of digits (1..5)
            private string _last; private Entry _cur;

            public LiveBadge(Labels labels, string colorHex)
            {
                _l = labels; _color = Mats.Hex(colorHex);
                for (int d = 1; d <= 5; d++) _v[d] = Build(d); // warm-up now, so nothing is built while playing
                _cur = _v[1].E;
            }

            private Variant Build(int digits)
            {
                float maxW = 0; for (char c = '0'; c <= '9'; c++) maxW = Mathf.Max(maxW, _l.Tile(c).W - 2);
                int W = Math.Max(150, Mathf.CeilToInt(digits * maxW + (digits - 1) * Gap) + 2 + 70), H = 150;
                var p = new Painter(W, H); var m = _l.CircleMask();
                p.DrawMask(m.A, m.W, m.H, 0, 0, W, H, Color.white);
                p.DrawMask(m.A, m.W, m.H, 9, 9, W - 18, H - 18, _color);
                var v = new Variant { W = W, H = H, Base = new Color32[W * H], Buf = new Color32[W * H] };
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                    {
                        int i = y * W + x, o = (H - 1 - y) * W + x; // texture origin is bottom-left
                        v.Base[o] = new Color32(B8(p.R[i]), B8(p.G[i]), B8(p.B[i]), B8(p.A[i]));
                    }
                v.Tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "LiveBadge" + digits };
                v.Tex.SetPixels32(v.Base); v.Tex.Apply(false, false);
                v.E = new Entry { Tex = v.Tex, Aspect = (float)W / H, Sprite = Sprite.Create(v.Tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), 100f) };
                return v;
            }
            private static byte B8(float f) { return (byte)Mathf.Clamp(Mathf.RoundToInt(f * 255f), 0, 255); }

            // draws `text` (digits only) and returns the entry to show; returns the same entry again if nothing changed
            public Entry Set(string text)
            {
                if (text == _last) return _cur;
                _last = text;
                var v = _v[Mathf.Clamp(text.Length, 1, 5)];
                Array.Copy(v.Base, v.Buf, v.Base.Length);
                float total = 0; for (int i = 0; i < text.Length; i++) total += _l.Tile(text[i]).W - 2 + (i > 0 ? Gap : 0);
                float x = (v.W - (total + 2)) / 2f; int y0 = Mathf.RoundToInt((v.H - 81) / 2f + 2);
                for (int k = 0; k < text.Length; k++)
                {
                    var t = _l.Tile(text[k]); int dx = Mathf.RoundToInt(x);
                    for (int ty = 0; ty < t.H; ty++)
                    {
                        int row = v.H - 1 - (y0 + ty); if (row < 0 || row >= v.H) continue;
                        for (int tx = 0; tx < t.W; tx++)
                        {
                            byte a = t.A[ty * t.W + tx]; int col = dx + tx; if (a == 0 || col < 0 || col >= v.W) continue;
                            int o = row * v.W + col; var d = v.Buf[o]; float f = a / 255f;
                            d.r = (byte)(d.r + (255 - d.r) * f); d.g = (byte)(d.g + (255 - d.g) * f); d.b = (byte)(d.b + (255 - d.b) * f);
                            if (a > d.a) d.a = a;
                            v.Buf[o] = d;
                        }
                    }
                    x += t.W - 2 + Gap;
                }
                v.Tex.SetPixels32(v.Buf); v.Tex.Apply(false, false);
                _cur = v.E; return _cur;
            }
        }

        public LiveBadge MakeLiveBadge(string colorHex) { return new LiveBadge(this, colorHex); }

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
