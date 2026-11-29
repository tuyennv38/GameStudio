// Hud: uGUI overlay anchored by % of the stage. Port of src/ui/Hud.js (Canvas 720x1600, CanvasScaler "match width").
// Place(x, y, w, h): x,y = centre as % of the stage from the top-left, w = width as % of the stage width, h = height as % of the
// stage height (or the sprite aspect when omitted). READ-ONLY on the game; there are no buttons in the core loop.
// Sprites from the asset pack: stars, joystick ring/knob, hand. Icons without a sprite (gear, gem, coin, flag, pot, basket) are
// drawn once at start with Painter (MANIFEST rows E01-E03, E05-E07 are "(code)" GAPs). Nothing here allocates per frame:
// the gauge strings are prebuilt, texts are only rewritten when the value changes.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace StoneGrass
{
    public sealed class Hud
    {
        private const float RefW = GameConfig.DesignWidth, RefH = GameConfig.DesignHeight; // cqw = 7.2 canvas units

        private sealed class FloatText { public Text T; public RectTransform Rt; public float Age = 99f, X, Y; }

        private readonly GameAssets _assets; private readonly GameController _game; private readonly StageCam _stage; private readonly PointerInput _input; private readonly GameEvents _bus;
        private readonly GameObject _root; private readonly Font _font; private readonly List<UnityEngine.Object> _owned = new List<UnityEngine.Object>();
        private Text _coinText, _gemText, _gaugeText; private Image _barFill, _gaugeFill; private Image[] _starFull;
        private RectTransform _ring, _knob, _hand; private FloatText[] _texts; private int _ti;
        private readonly string[] _gaugeStrings = new string[GameConfig.GaugeMax + 1];
        private int _cCoins = -1, _cGauge = -1; private float _cP = -1f, _t;

        public GameObject Root { get { return _root; } }

        public Hud(Camera cam, GameAssets assets, GameController game, GameEvents bus, StageCam stage, PointerInput input)
        {
            _assets = assets; _game = game; _bus = bus; _stage = stage; _input = input;
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            for (int i = 0; i < _gaugeStrings.Length; i++) _gaugeStrings[i] = i + " / " + GameConfig.GaugeMax;

            _root = new GameObject("HUD");
            var canvas = _root.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = cam; canvas.planeDistance = 1f; canvas.sortingOrder = 10;
            var scaler = _root.AddComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(RefW, RefH); scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight; scaler.matchWidthOrHeight = 0f;
            var rt = (RectTransform)_root.transform;
            Build(rt);
            bus.SellPaid += OnSellPaid; bus.Reset += OnReset;
        }

        public void Release()
        {
            _bus.SellPaid -= OnSellPaid; _bus.Reset -= OnReset;
            if (_root != null) { _root.SetActive(false); Dispose.Kill(_root); }
            foreach (var o in _owned) Dispose.Kill(o);
            _owned.Clear();
        }

        // ------------------------------------------------------------ building blocks
        private static RectTransform NewRt(string name, Transform parent)
        { var g = new GameObject(name, typeof(RectTransform)); var r = (RectTransform)g.transform; r.SetParent(parent, false); return r; }

        // box with explicit size in % of the stage (anchored by stretch so it follows the screen aspect like CSS %)
        private static RectTransform PlaceBox(string name, Transform parent, float x, float y, float w, float h)
        {
            var r = NewRt(name, parent);
            r.anchorMin = new Vector2((x - w / 2) / 100f, 1f - (y + h / 2) / 100f); r.anchorMax = new Vector2((x + w / 2) / 100f, 1f - (y - h / 2) / 100f);
            r.offsetMin = Vector2.zero; r.offsetMax = Vector2.zero; return r;
        }
        // box with width in % of the stage width and height from an aspect (height / width) like an <img> with auto height
        private static RectTransform PlaceAuto(string name, Transform parent, float x, float y, float w, float aspect)
        {
            var r = NewRt(name, parent);
            r.anchorMin = r.anchorMax = new Vector2(x / 100f, 1f - y / 100f); r.pivot = new Vector2(0.5f, 0.5f);
            r.sizeDelta = new Vector2(w * RefW / 100f, w * RefW / 100f * aspect); return r;
        }

        private Sprite Spr(Texture2D t) { _owned.Add(t); var s = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f); _owned.Add(s); return s; }
        private Image Img(RectTransform rt, Sprite s, Color? c = null) { var i = rt.gameObject.AddComponent<Image>(); i.sprite = s; i.color = c ?? Color.white; i.raycastTarget = false; return i; }

        private Text Label(RectTransform rt, int size, Color color, TextAnchor anchor = TextAnchor.MiddleCenter, bool outline = false, Color? outlineColor = null, float outlineDist = 2f)
        {
            var t = rt.gameObject.AddComponent<Text>(); t.font = _font; t.fontSize = size; t.fontStyle = FontStyle.Bold; t.alignment = anchor; t.color = color; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            if (outline) { var o = rt.gameObject.AddComponent<Outline>(); o.effectColor = outlineColor ?? new Color(0, 0, 0, 0.9f); o.effectDistance = new Vector2(outlineDist, -outlineDist); }
            return t;
        }

        // ---- icons (canvas code of the JS Hud, same shapes) ----
        private static Vector2[] Circle(float cx, float cy, float r) { var p = new Vector2[48]; for (int i = 0; i < p.Length; i++) { float a = i * Mathf.PI * 2f / p.Length; p[i] = new Vector2(cx + Mathf.Cos(a) * r, cy + Mathf.Sin(a) * r); } return p; }
        private static Vector2[] Rot(float cx, float cy, float ang, float x, float y, float w, float h)
        {
            float c = Mathf.Cos(ang), s = Mathf.Sin(ang); var pts = new[] { new Vector2(x, y), new Vector2(x + w, y), new Vector2(x + w, y + h), new Vector2(x, y + h) };
            for (int i = 0; i < 4; i++) pts[i] = new Vector2(cx + pts[i].x * c - pts[i].y * s, cy + pts[i].x * s + pts[i].y * c); return pts;
        }
        private Sprite Icon(int size, Action<Painter, float> draw) { var p = new Painter(size, size); draw(p, size); return Spr(p.ToTexture(false)); }
        private static Color C(string hex, float a = 1f) { return Mats.Hex(hex, a); }

        private Sprite GearIcon() { return Icon(96, (p, s) => { for (int i = 1; i <= 8; i++) p.FillPolygon(Rot(s / 2, s / 2, i * Mathf.PI / 4, -s * 0.09f, -s * 0.46f, s * 0.18f, s * 0.2f), C("#3a3d44")); p.FillPolygon(Circle(s / 2, s / 2, s * 0.33f), C("#3a3d44")); p.FillPolygon(Circle(s / 2, s / 2, s * 0.13f), C("#d7dbe0")); }); }
        private Sprite GemIcon() { return Icon(64, (p, s) => { p.FillPolygon(new[] { new Vector2(s * .5f, s * .92f), new Vector2(s * .06f, s * .38f), new Vector2(s * .25f, s * .1f), new Vector2(s * .75f, s * .1f), new Vector2(s * .94f, s * .38f) }, C("#2fc6ff")); p.FillPolygon(new[] { new Vector2(s * .25f, s * .1f), new Vector2(s * .5f, s * .38f), new Vector2(s * .75f, s * .1f) }, new Color(1, 1, 1, 0.45f)); }); }
        private Sprite CoinIcon() { return Icon(64, (p, s) => { p.FillPolygon(Circle(s / 2, s / 2, s * .46f), C("#e6a812")); p.FillPolygon(Circle(s / 2, s / 2, s * .36f), C("#ffd43b")); }); }
        private Sprite FlagIcon() { return Icon(48, (p, s) => { for (int r = 0; r < 4; r++) for (int c = 0; c < 4; c++) p.FillRect(Mathf.RoundToInt(s * .1f + c * s * .2f), Mathf.RoundToInt(s * .1f + r * s * .2f), Mathf.RoundToInt(s * .1f + (c + 1) * s * .2f), Mathf.RoundToInt(s * .1f + (r + 1) * s * .2f), ((r + c) & 1) == 1 ? Color.white : C("#111111")); }); }
        private Sprite PotIcon() { return Icon(64, (p, s) => { p.FillPolygon(new[] { new Vector2(s * .15f, s * .35f), new Vector2(s * .85f, s * .35f), new Vector2(s * .72f, s * .92f), new Vector2(s * .28f, s * .92f) }, C("#e8721c")); p.FillPolygon(Circle(s * .5f, s * .25f, s * .2f), C("#3aa63a")); }); }
        private Sprite BasketIcon()
        {
            return Icon(64, (p, s) =>
            {
                float w = s * 0.09f; var pts = new[] { new Vector2(s * .1f, s * .2f), new Vector2(s * .25f, s * .2f), new Vector2(s * .35f, s * .62f), new Vector2(s * .8f, s * .62f), new Vector2(s * .88f, s * .32f), new Vector2(s * .28f, s * .32f) };
                for (int i = 0; i + 1 < pts.Length; i++)
                {
                    Vector2 a = pts[i], b = pts[i + 1], d = (b - a).normalized, n = new Vector2(-d.y, d.x) * w / 2f;
                    p.FillPolygon(new[] { a + n - d * (w / 2f), b + n + d * (w / 2f), b - n + d * (w / 2f), a - n - d * (w / 2f) }, Color.white);
                }
                p.FillPolygon(Circle(s * .42f, s * .8f, s * .07f), Color.white); p.FillPolygon(Circle(s * .74f, s * .8f, s * .07f), Color.white);
            });
        }

        // rounded rectangle with an optional inner ring colour (inset like the CSS box-shadow inset)
        private Sprite RoundRect(int w, int h, float r, Color fill, Color? ring = null, float ringW = 0f)
        {
            var p = new Painter(w, h);
            if (ring.HasValue) { p.FillRoundRect(0, 0, w, h, r, ring.Value); p.FillRoundRect(ringW, ringW, w - 2 * ringW, h - 2 * ringW, Mathf.Max(0, r - ringW), fill); }
            else p.FillRoundRect(0, 0, w, h, r, fill);
            return Spr(p.ToTexture(false));
        }

        // vertical gauge fill: gradient (bottom green, 60 % yellow, top red) cut to the rounded bar shape
        private Sprite GaugeSprite(int w, int h, float r)
        {
            var g = new Painter(w, h); g.FillVerticalGradient(new KeyValuePair<float, Color>(0f, C("#e23030")), new KeyValuePair<float, Color>(0.4f, C("#e8d62a")), new KeyValuePair<float, Color>(1f, C("#3ad03a")));
            var m = new Painter(w, h); m.FillRoundRect(0, 0, w, h, r, Color.white);
            for (int i = 0; i < g.A.Length; i++) g.A[i] *= m.A[i];
            return Spr(g.ToTexture(false));
        }

        // ------------------------------------------------------------ the HUD (same order as the JS Hud: E01..E07, E20, E21, E19)
        private void Build(RectTransform root)
        {
            float cqw = RefW / 100f;
            // E01 settings gear (7,8) w7
            Img(PlaceAuto("E01 Gear", root, 7, 8, 7, 1f), GearIcon());
            // E02 gem counter (70,7.3) w24 h3 ; E03 coin counter (88,7.3) w18
            _gemText = Pill(root, "E02 Gems", 70, 7.3f, 24, 3, 26, GemIcon(), false); _gemText.text = "0";
            _coinText = Pill(root, "E03 Coins", 88, 7.3f, 18, 3, 30, CoinIcon(), true);
            // E04 progress bar (67,12) w49 h2.2 + 3 stars at x=70/80/90 ; E05 bonus icons under the stars (15.5)
            var bar = PlaceBox("E04 Bar", root, 67, 12, 49, 2.2f); Img(bar, RoundRect(352, 70, 35, C("#25272c"), C("#101114"), 4f));
            var fill = NewRt("Fill", bar); fill.anchorMin = Vector2.zero; fill.anchorMax = Vector2.one; fill.offsetMin = fill.offsetMax = Vector2.zero;
            _barFill = Img(fill, RoundRect(352, 70, 35, C("#f08a1c"))); _barFill.type = Image.Type.Filled; _barFill.fillMethod = Image.FillMethod.Horizontal; _barFill.fillOrigin = 0; _barFill.fillAmount = 0f;
            var empty = _assets.GetSprite("emptyStar"); var full = _assets.GetSprite("star"); float aspect = empty.rect.height / empty.rect.width;
            _starFull = new Image[3]; float[] sx = { 70, 80, 90 };
            for (int i = 0; i < 3; i++)
            {
                var r = PlaceAuto("E04 Star" + i, root, sx[i], 12, 6, aspect); Img(r, empty);
                var f = NewRt("Full", r); f.anchorMin = Vector2.zero; f.anchorMax = Vector2.one; f.offsetMin = f.offsetMax = Vector2.zero;
                _starFull[i] = Img(f, full); _starFull[i].enabled = false;
            }
            Img(PlaceAuto("E05 Flag", root, 70, 15.5f, 4.2f, 1f), FlagIcon());
            var coinB = PlaceAuto("E05 Coin", root, 80, 15.5f, 4.2f, 1f); Img(coinB, CoinIcon()); Dollar(coinB, 0.5f);
            Img(PlaceAuto("E05 Gem", root, 91, 15.5f, 4.2f, 1f), GemIcon());
            // E06 vertical gauge "n / 360": pot at the top (7,21), bar (7,29) w4 h13, rotated text
            Img(PlaceAuto("E06 Pot", root, 7, 21.2f, 6, 1f), PotIcon());
            var gb = PlaceBox("E06 Bar", root, 7, 29, 4, 13); float ring = 0.4f * cqw;
            var gring = NewRt("Ring", gb); gring.anchorMin = Vector2.zero; gring.anchorMax = Vector2.one; gring.offsetMin = new Vector2(-ring, -ring); gring.offsetMax = new Vector2(ring, ring);
            Img(gring, RoundRect(66, 440, 28, C("#26272b")));
            Img(gb, RoundRect(58, 416, 17, C("#0d0d10")));
            var gf = NewRt("Fill", gb); gf.anchorMin = Vector2.zero; gf.anchorMax = Vector2.one; gf.offsetMin = gf.offsetMax = Vector2.zero;
            _gaugeFill = Img(gf, GaugeSprite(58, 416, 17)); _gaugeFill.type = Image.Type.Filled; _gaugeFill.fillMethod = Image.FillMethod.Vertical; _gaugeFill.fillOrigin = 0; _gaugeFill.fillAmount = 0f;
            var gt = PlaceBox("E06 Text", root, 7, 29, 13, 3); gt.localEulerAngles = new Vector3(0, 0, 90f);
            _gaugeText = Label(gt, Mathf.RoundToInt(3.2f * cqw), Color.white, TextAnchor.MiddleCenter, true, new Color(0, 0, 0, 0.9f), 2f); _gaugeText.text = _gaugeStrings[0];
            // E07 shop button (95,20): blue, cut by the right edge
            var shop = PlaceBox("E07 Shop", root, 95, 20, 12, 5); Img(shop, RoundRect(172, 160, 23, C("#2a74d9"), C("#17407f"), 6f));
            var bk = NewRt("Basket", shop); bk.anchorMin = bk.anchorMax = new Vector2(0.12f + 0.29f, 0.5f); bk.sizeDelta = new Vector2(12f * cqw * 0.58f, 12f * cqw * 0.58f); Img(bk, BasketIcon());
            // E20 floating joystick, E21 tutorial hand
            _ring = PlaceAuto("E20 Ring", root, 50, 50, 12, 1f); Img(_ring, _assets.GetSprite("joystickRing")); _ring.gameObject.SetActive(false);
            _knob = PlaceAuto("E20 Knob", root, 50, 50, 6, 1f); Img(_knob, _assets.GetSprite("joystickKnob")); _knob.gameObject.SetActive(false);
            var hs = _assets.GetSprite("hand"); _hand = PlaceAuto("E21 Hand", root, 55, 59, 15, hs.rect.height / hs.rect.width); Img(_hand, hs);
            // E19 floating "+N$" texts (pool)
            _texts = new FloatText[8];
            for (int i = 0; i < _texts.Length; i++)
            {
                var r = NewRt("E19 Text", root); r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f); r.sizeDelta = new Vector2(200, 60);
                var t = Label(r, Mathf.RoundToInt(5f * cqw), C("#ffe23a"), TextAnchor.MiddleCenter, true, C("#5a3a00"), 3.5f);
                var sh = r.gameObject.AddComponent<Shadow>(); sh.effectColor = C("#5a3a00"); sh.effectDistance = new Vector2(0, -3.6f);
                r.gameObject.SetActive(false); _texts[i] = new FloatText { T = t, Rt = r };
            }
        }

        private void Dollar(RectTransform parent, float size)
        {
            var r = NewRt("Dollar", parent); r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
            var t = Label(r, Mathf.Max(8, Mathf.RoundToInt(parent.sizeDelta.x * size)), C("#b87800")); t.text = "$"; t.horizontalOverflow = HorizontalWrapMode.Overflow;
        }

        // E02 / E03: dark pill with an icon poking out on the left and the value centred (padding-left 8 %)
        private Text Pill(RectTransform root, string name, float x, float y, float w, float h, float icPct, Sprite icon, bool dollar)
        {
            float cqw = RefW / 100f; var box = PlaceBox(name, root, x, y, w, h);
            Img(box, RoundRect(346, 96, 48, C("#2a2d33"), C("#14161a"), 4f));
            float boxW = w * cqw, icW = icPct / 100f * boxW;
            var ic = NewRt("Icon", box); ic.anchorMin = ic.anchorMax = new Vector2(0f, 0.5f); ic.pivot = new Vector2(0f, 0.5f); ic.anchoredPosition = new Vector2(-0.02f * boxW, 0f); ic.sizeDelta = new Vector2(icW, icW);
            Img(ic, icon); if (dollar) Dollar(ic, 0.5f);
            var tr = NewRt("Value", box); tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one; tr.offsetMin = new Vector2(0.08f * boxW, 0); tr.offsetMax = Vector2.zero;
            var t = Label(tr, Mathf.RoundToInt(3.4f * cqw), Color.white); return t;
        }

        // ------------------------------------------------------------ events / frame
        private void OnReset() { _cCoins = -1; _cGauge = -1; _cP = -1f; for (int i = 0; i < _texts.Length; i++) { _texts[i].Age = 99f; _texts[i].Rt.gameObject.SetActive(false); } }

        private void OnSellPaid(int gain, int coins)
        {
            var t = _texts[_ti++ % _texts.Length]; float px, py; _stage.Project((float)_game.X, 1.6f, (float)_game.Z, out px, out py);
            t.X = px + ((_ti % 3) - 1) * 6f; t.Y = py - 4f; t.Age = 0f; t.T.text = "+" + gain + "$"; t.Rt.gameObject.SetActive(true);
        }

        public void Update(float dt)
        {
            _t += dt; var g = _game;
            if (_cCoins != g.Coins) { _cCoins = g.Coins; _coinText.text = g.Coins.ToString(); }
            if (_cGauge != g.Gauge) { _cGauge = g.Gauge; _gaugeText.text = _gaugeStrings[g.Gauge]; _gaugeFill.fillAmount = (float)g.Gauge / GameConfig.GaugeMax; }
            float p = (float)Math.Min(1.0, g.Collected / GameConfig.ProgressTarget);
            if (_cP != p) { _cP = p; _barFill.fillAmount = p; for (int i = 0; i < 3; i++) _starFull[i].enabled = p >= GameConfig.ProgressStars[i]; }
            // joystick: shown only while the finger is down (E20); hand only before the first drag (E21)
            bool idle = g.State == "Idle"; if (_hand.gameObject.activeSelf != idle) _hand.gameObject.SetActive(idle);
            if (idle) { float u = 0.5f - 0.5f * Mathf.Cos(_t * Mathf.PI * 2f / 0.9f); _hand.localScale = Vector3.one * (1f + 0.05f * u); }
            var inp = _input; bool show = inp != null && inp.Touching && inp.StageW > 0;
            if (_ring.gameObject.activeSelf != show) { _ring.gameObject.SetActive(show); _knob.gameObject.SetActive(show); }
            if (show)
            {
                _ring.anchorMin = _ring.anchorMax = new Vector2((float)(inp.OriginX / inp.StageW), 1f - (float)(inp.OriginY / inp.StageH));
                _knob.anchorMin = _knob.anchorMax = new Vector2((float)(inp.KnobX / inp.StageW), 1f - (float)(inp.KnobY / inp.StageH));
                _ring.anchoredPosition = Vector2.zero; _knob.anchoredPosition = Vector2.zero;
            }
            for (int i = 0; i < _texts.Length; i++)
            {
                var t = _texts[i];
                if (t.Age > GameConfig.JuiceFloatTextLife) { if (t.Rt.gameObject.activeSelf) t.Rt.gameObject.SetActive(false); continue; }
                t.Age += dt; float u = t.Age / (float)GameConfig.JuiceFloatTextLife;
                t.Rt.anchorMin = t.Rt.anchorMax = new Vector2(t.X / 100f, 1f - (t.Y - u * 6f) / 100f); t.Rt.anchoredPosition = Vector2.zero;
                var c = t.T.color; c.a = 1f - u * u; t.T.color = c;
            }
        }
    }
}
