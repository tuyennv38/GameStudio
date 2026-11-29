// Tiny CPU raster toolkit (top-left origin, like the HTML canvas the three.js build draws with).
// Used to generate procedural textures (road, gate/pad gradients, barriers, count badges, bitmap text).
using System;
using System.Collections.Generic;
using UnityEngine;

namespace StoneGrass
{
    public sealed class Painter
    {
        public readonly int W, H;
        public readonly float[] R, G, B, A; // straight (non-premultiplied) float RGBA, y = 0 at the top

        public Painter(int w, int h)
        {
            W = w; H = h;
            R = new float[w * h]; G = new float[w * h]; B = new float[w * h]; A = new float[w * h];
        }

        // overwrite this canvas with another one of the same size (cheap way to restore a pre-rendered static layer)
        public void CopyFrom(Painter src)
        {
            int n = W * H; Array.Copy(src.R, R, n); Array.Copy(src.G, G, n); Array.Copy(src.B, B, n); Array.Copy(src.A, A, n);
        }

        public void Clear(Color c) { for (int i = 0; i < W * H; i++) { R[i] = c.r; G[i] = c.g; B[i] = c.b; A[i] = c.a; } }

        // source-over of colour c with coverage a at pixel index i
        public void Over(int i, Color c, float a)
        {
            a *= c.a;
            if (a <= 0f) return;
            float da = A[i], oa = a + da * (1 - a);
            if (oa <= 0f) return;
            R[i] = (c.r * a + R[i] * da * (1 - a)) / oa;
            G[i] = (c.g * a + G[i] * da * (1 - a)) / oa;
            B[i] = (c.b * a + B[i] * da * (1 - a)) / oa;
            A[i] = oa;
        }

        public void FillRect(int x0, int y0, int x1, int y1, Color c)
        {
            for (int y = Math.Max(0, y0); y < Math.Min(H, y1); y++)
                for (int x = Math.Max(0, x0); x < Math.Min(W, x1); x++) Over(y * W + x, c, 1f);
        }

        // vertical gradient over the whole height; stops are (t in 0..1, colour)
        public void FillVerticalGradient(params KeyValuePair<float, Color>[] stops)
        {
            for (int y = 0; y < H; y++)
            {
                float t = (y + 0.5f) / H;
                Color c = stops[stops.Length - 1].Value;
                for (int k = 1; k < stops.Length; k++)
                    if (t <= stops[k].Key) { float u = (t - stops[k - 1].Key) / Math.Max(1e-5f, stops[k].Key - stops[k - 1].Key); c = Color.Lerp(stops[k - 1].Value, stops[k].Value, u); break; }
                if (t < stops[0].Key) c = stops[0].Value;
                for (int x = 0; x < W; x++) Over(y * W + x, c, 1f);
            }
        }

        // antialiased polygon fill (3x3 supersampling, even-odd)
        public void FillPolygon(Vector2[] pts, Color c)
        {
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            foreach (var p in pts) { minX = Math.Min(minX, p.x); minY = Math.Min(minY, p.y); maxX = Math.Max(maxX, p.x); maxY = Math.Max(maxY, p.y); }
            int x0 = Math.Max(0, (int)Math.Floor(minX)), x1 = Math.Min(W - 1, (int)Math.Ceiling(maxX));
            int y0 = Math.Max(0, (int)Math.Floor(minY)), y1 = Math.Min(H - 1, (int)Math.Ceiling(maxY));
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    int hit = 0;
                    for (int sy = 0; sy < 3; sy++) for (int sx = 0; sx < 3; sx++)
                            if (Inside(pts, x + (sx + 0.5f) / 3f, y + (sy + 0.5f) / 3f)) hit++;
                    if (hit > 0) Over(y * W + x, c, hit / 9f);
                }
        }

        private static bool Inside(Vector2[] p, float x, float y)
        {
            bool inside = false;
            for (int i = 0, j = p.Length - 1; i < p.Length; j = i++)
                if ((p[i].y > y) != (p[j].y > y) && x < (p[j].x - p[i].x) * (y - p[i].y) / (p[j].y - p[i].y) + p[i].x) inside = !inside;
            return inside;
        }

        // rounded rectangle with 1px antialiased edge
        public void FillRoundRect(float x, float y, float w, float h, float r, Color c)
        {
            int x0 = Math.Max(0, (int)Math.Floor(x)), x1 = Math.Min(W - 1, (int)Math.Ceiling(x + w));
            int y0 = Math.Max(0, (int)Math.Floor(y)), y1 = Math.Min(H - 1, (int)Math.Ceiling(y + h));
            float cx = x + w / 2, cy = y + h / 2, hx = w / 2 - r, hy = h / 2 - r;
            for (int py = y0; py <= y1; py++)
                for (int px = x0; px <= x1; px++)
                {
                    float qx = Math.Abs(px + 0.5f - cx) - hx, qy = Math.Abs(py + 0.5f - cy) - hy;
                    float outside = new Vector2(Math.Max(qx, 0), Math.Max(qy, 0)).magnitude;
                    float d = outside + Math.Min(Math.Max(qx, qy), 0) - r;
                    float cov = Mathf.Clamp01(0.5f - d);
                    if (cov > 0) Over(py * W + px, c, cov);
                }
        }

        // draw an alpha mask (w*h bytes) scaled into (dx,dy,dw,dh), tinted with a flat colour (canvas "source-in" tint)
        public void DrawMask(byte[] mask, int sw, int sh, float dx, float dy, float dw, float dh, Color tint)
        {
            int x0 = Math.Max(0, (int)Math.Floor(dx)), x1 = Math.Min(W - 1, (int)Math.Ceiling(dx + dw));
            int y0 = Math.Max(0, (int)Math.Floor(dy)), y1 = Math.Min(H - 1, (int)Math.Ceiling(dy + dh));
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float u = (x + 0.5f - dx) / dw * sw - 0.5f, v = (y + 0.5f - dy) / dh * sh - 0.5f;
                    // coverage of the destination pixel by the destination rectangle (antialiased border)
                    float cx = Mathf.Clamp01(Math.Min(x + 1 - dx, dx + dw - x)), cy = Mathf.Clamp01(Math.Min(y + 1 - dy, dy + dh - y));
                    if (cx <= 0 || cy <= 0) continue;
                    float a = Bilinear(mask, sw, sh, u, v) * cx * cy;
                    if (a > 0) Over(y * W + x, tint, a);
                }
        }

        private static float Bilinear(byte[] m, int sw, int sh, float u, float v)
        {
            int x0 = (int)Math.Floor(u), y0 = (int)Math.Floor(v);
            float fx = u - x0, fy = v - y0;
            float a = Tex(m, sw, sh, x0, y0), b = Tex(m, sw, sh, x0 + 1, y0), c = Tex(m, sw, sh, x0, y0 + 1), d = Tex(m, sw, sh, x0 + 1, y0 + 1);
            return (a * (1 - fx) + b * fx) * (1 - fy) + (c * (1 - fx) + d * fx) * fy;
        }
        private static float Tex(byte[] m, int sw, int sh, int x, int y)
        {
            if (x < 0 || y < 0 || x >= sw || y >= sh) return 0f;
            return m[y * sw + x] / 255f;
        }

        // composite another painter (e.g. rendered text) at an integer offset
        public void DrawPainter(Painter src, int dx, int dy)
        {
            for (int y = 0; y < src.H; y++)
                for (int x = 0; x < src.W; x++)
                {
                    int tx = x + dx, ty = y + dy;
                    if (tx < 0 || ty < 0 || tx >= W || ty >= H) continue;
                    int si = y * src.W + x;
                    if (src.A[si] <= 0f) continue;
                    Over(ty * W + tx, new Color(src.R[si], src.G[si], src.B[si], 1f), src.A[si]);
                }
        }

        public Texture2D ToTexture(bool mips = true, TextureWrapMode wrap = TextureWrapMode.Clamp)
        {
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, mips) { filterMode = FilterMode.Bilinear, wrapMode = wrap, anisoLevel = 4 };
            WriteTo(tex, mips);
            return tex;
        }

        // upload the pixels into an existing RGBA32 texture of the same size (used for the per-frame gauge)
        private Color32[] _px; // reused upload buffer (the gauge is rewritten every frame of its animation)
        public void WriteTo(Texture2D tex, bool mips = false)
        {
            var px = _px ?? (_px = new Color32[W * H]);
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int i = y * W + x, o = (H - 1 - y) * W + x; // flip: texture origin is bottom-left
                    px[o] = new Color32(To8(R[i]), To8(G[i]), To8(B[i]), To8(A[i]));
                }
            tex.SetPixels32(px); tex.Apply(mips, false);
        }

        // round-capped arc stroke; angles in canvas space (0 = right, y down), a0 < a1 within [0, 2*pi]
        public void StrokeArc(float cx, float cy, float radius, float lineWidth, float a0, float a1, Color c)
        {
            float half = lineWidth / 2f;
            Vector2 e0 = new Vector2(cx + radius * Mathf.Cos(a0), cy + radius * Mathf.Sin(a0)), e1 = new Vector2(cx + radius * Mathf.Cos(a1), cy + radius * Mathf.Sin(a1));
            int x0 = Math.Max(0, (int)(cx - radius - half) - 1), x1 = Math.Min(W - 1, (int)(cx + radius + half) + 1);
            int y0 = Math.Max(0, (int)(cy - radius - half) - 1), y1 = Math.Min(H - 1, (int)(cy + radius + half) + 1);
            // every pixel that can be touched (band and the round caps, which sit inside the band's radius range) lies in the
            // annulus radius +- (half + 1): walk each row only over that annulus instead of the whole bounding box
            float ro = radius + half + 1f, ri = radius - half - 1f;
            for (int y = y0; y <= y1; y++)
            {
                float rdy = y + 0.5f - cy; if (Mathf.Abs(rdy) > ro) continue;
                float xo = Mathf.Sqrt(ro * ro - rdy * rdy);
                int xs = Math.Max(x0, (int)Math.Floor(cx - xo) - 1), xe = Math.Min(x1, (int)Math.Ceiling(cx + xo) + 1);
                float xi = ri > 0f && Mathf.Abs(rdy) < ri ? Mathf.Sqrt(ri * ri - rdy * rdy) - 1.5f : -1f; // hole in the middle of the ring
                for (int x = xs; x <= xe; x++)
                {
                    if (xi > 0f && Mathf.Abs(x + 0.5f - cx) < xi) { x = (int)Math.Ceiling(cx + xi) - 1; continue; }
                    float px = x + 0.5f, py = y + 0.5f, dx = px - cx, dy = py - cy;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float e0x = px - e0.x, e0y = py - e0.y, e1x = px - e1.x, e1y = py - e1.y;
                    float capD2 = Mathf.Min(e0x * e0x + e0y * e0y, e1x * e1x + e1y * e1y), reach = half + 1f;
                    // early out: most pixels of the bounding box are far from both the band and the round caps (no atan2 for them)
                    if (Mathf.Abs(d - radius) > reach && capD2 > reach * reach) continue;
                    float cov = 0f;
                    if (Mathf.Abs(d - radius) <= reach)
                    {
                        float ang = Mathf.Atan2(dy, dx); if (ang < 0) ang += Mathf.PI * 2f;
                        if (ang >= a0 && ang <= a1) cov = Mathf.Clamp01(half - Mathf.Abs(d - radius) + 0.5f);
                    }
                    cov = Mathf.Max(cov, Mathf.Clamp01(half - Mathf.Sqrt(capD2) + 0.5f));
                    if (cov > 0f) Over(y * W + x, c, cov);
                }
            }
        }

        private static byte To8(float v) { int i = (int)(v * 255f + 0.5f); return (byte)(i < 0 ? 0 : i > 255 ? 255 : i); }
    }
}
