// Hud: Screen Space Overlay canvas (reference 720 x 1600, match width) anchored by % of the screen like the three.js DOM overlay.
// Elements: gear (E01), drag hint (E04), dim overlay (E24), win card (E25-E27, E29), lose panel (E28-E29), flying coin (E22).
// Port of src/ui/Hud.js; positions are (x %, y % from the top, width % of the screen width) exactly as in `place()` there.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace FoodRun
{
    public sealed class Hud
    {
        private sealed class Placed { public RectTransform Rt; public float X, Y, W, Aspect; public bool UseVhHeight; public float VhHeight; }

        private readonly FoodRunAssets _assets; private readonly BitmapFont _font; private readonly Labels _labels; private readonly GameController _game;
        private readonly RectTransform _canvasRt; private readonly Camera _cam; private readonly List<Placed> _placed = new List<Placed>();
        private RawImage _gear, _hint, _dim, _t1, _t2, _gaugeImg, _counterIcon, _counterNum, _coin, _nextBg, _tryBg;
        private RectTransform _win, _lose, _nextBtn, _tryBtn;
        private Texture2D _gaugeTex; private Painter _gaugePainter;
        private float _hintT, _clock;
        private bool _winShown, _loseShown, _pressInsideTry;
        // coin tween (FX-15 fall, then fly to the counter)
        private float _coinT = -1, _coinDur; private Vector3 _coinFrom, _coinTo; private System.Func<float, float> _coinEase; private float _coinA0, _coinA1; private bool _coinHideAtEnd;
        private float _gaugeT0 = -1, _gaugeTarget; private float _numShowAt = -1; private int _coins;

        public Hud(Camera cam, FoodRunAssets assets, BitmapFont font, Labels labels, GameController game, GameEvents ev)
        {
            _assets = assets; _font = font; _labels = labels; _game = game;
            var go = new GameObject("HUD");
            var canvas = go.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = cam; canvas.planeDistance = 1f; canvas.sortingOrder = 10; _cam = cam; // rendered by the camera so camera screenshots include it
            var scaler = go.AddComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(720, 1600); scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight; scaler.matchWidthOrHeight = 0f;
            _canvasRt = go.GetComponent<RectTransform>();
            Build();
            ev.State += s => { if (s == "Running") HideIdle(); };
            ev.Reset += OnReset;
            ev.ResultLose += ShowLose;
            ev.WinCoin += c => FlyCoin(c);
            ev.ResultWin += (c, gp) => ShowWin(c, gp);
            OnReset();
        }

        // ---- construction -------------------------------------------------------------------------
        private RawImage Raw(string name, Transform parent, Texture tex, Color? color = null)
        {
            var go = new GameObject(name, typeof(RectTransform)); go.transform.SetParent(parent, false);
            var r = go.AddComponent<RawImage>(); r.texture = tex; r.color = color ?? Color.white; r.raycastTarget = false;
            var rt = r.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(0, 1); rt.pivot = new Vector2(0.5f, 0.5f);
            return r;
        }

        private RawImage PlacedRaw(string name, Transform parent, Texture tex, float x, float y, float w, float aspect, Color? color = null)
        {
            var r = Raw(name, parent, tex, color);
            _placed.Add(new Placed { Rt = r.rectTransform, X = x, Y = y, W = w, Aspect = aspect });
            return r;
        }

        private static float Aspect(Texture t) { return (float)t.width / t.height; }
        private RectTransform Group(string name)
        {
            var go = new GameObject(name, typeof(RectTransform)); go.transform.SetParent(_canvasRt, false);
            var rt = go.GetComponent<RectTransform>(); rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        private void Build()
        {
            var navy = Mats.Hex(GameConfig.Navy);
            // E01 gear, flat tint (canvas "source-in" tint of the PNG)
            var gearSprite = _assets.Get(GameConfig.SprGear);
            _gear = PlacedRaw("Gear", _canvasRt, TintedTexture(gearSprite, Mats.Hex(GameConfig.GearTint)), 6.5f, 7.5f, 8f, Aspect(gearSprite.texture));
            // E04 hint
            var hint = _assets.Get(GameConfig.SprDragHint).texture;
            _hint = PlacedRaw("DragHint", _canvasRt, hint, 55f, 89f, 60f, Aspect(hint));
            // E24 dim
            var dimGo = new GameObject("Dim", typeof(RectTransform)); dimGo.transform.SetParent(_canvasRt, false);
            _dim = dimGo.AddComponent<RawImage>(); _dim.color = new Color(70f / 255f, 70f / 255f, 76f / 255f, 0.62f); _dim.raycastTarget = false;
            _dim.rectTransform.anchorMin = Vector2.zero; _dim.rectTransform.anchorMax = Vector2.one; _dim.rectTransform.offsetMin = _dim.rectTransform.offsetMax = Vector2.zero;

            // win card
            _win = Group("Win");
            var t1 = _font.Render("Level 1", 80f, Color.white, navy, 8f).ToTexture(false);
            var t2 = _font.Render("COMPLETED!", 100f, Color.white, navy, 9f).ToTexture(false);
            _t1 = PlacedRaw("Title1", _win, t1, 50f, 12f, 34f, Aspect(t1)); _t2 = PlacedRaw("Title2", _win, t2, 50f, 18f, 70f, Aspect(t2));
            _gaugePainter = new Painter(520, 290); _gaugeTex = new Texture2D(520, 290, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            _gaugeImg = PlacedRaw("Gauge", _win, _gaugeTex, 50f, 52f, 52f, 520f / 290f);
            _counterIcon = Raw("CoinIcon", _win, _labels.BadgePainter("1", Mats.Hex(GameConfig.CoinRed)).ToTexture(false));
            _counterNum = Raw("CoinNum", _win, _font.Render("0", 80f, Color.white, navy, 7f).ToTexture(false));
            _nextBtn = MakeButton("NEXT LEVEL", _win, 50f, 82f, 60f, out _nextBg);

            // lose panel
            _lose = Group("Lose");
            var t = _font.Render("EVERYONE DIED.", 100f, Color.white, Mats.Hex("#111111"), 9f).ToTexture(false);
            PlacedRaw("Died", _lose, t, 50f, 32f, 75f, Aspect(t));
            _tryBtn = MakeButton("TRY AGAIN", _lose, 50f, 82f, 50f, out _tryBg);

            // flying coin (red coin with "1")
            _coin = Raw("FlyingCoin", _canvasRt, _labels.BadgePainter("1", Mats.Hex(GameConfig.CoinRed)).ToTexture(false));
        }

        // button = black rounded outline + stretched green button PNG + outlined label
        private RectTransform MakeButton(string label, Transform parent, float x, float y, float w, out RawImage bg)
        {
            var root = new GameObject("Button_" + label, typeof(RectTransform)); root.transform.SetParent(parent, false);
            var rt = root.GetComponent<RectTransform>(); rt.anchorMin = rt.anchorMax = new Vector2(0, 1); rt.pivot = new Vector2(0.5f, 0.5f);
            _placed.Add(new Placed { Rt = rt, X = x, Y = y, W = w, Aspect = 3.3f });
            // outline: black rounded rect, 0.45vh bigger on every side (box-shadow in the CSS version)
            var op = new Painter(264, 80); op.FillRoundRect(0, 0, 264, 80, 20, Mats.Hex("#111111"));
            var outline = Raw("Outline", root.transform, op.ToTexture(false)); Stretch(outline.rectTransform, -1);
            bg = Raw("Bg", root.transform, _assets.Get(GameConfig.SprButton).texture); Stretch(bg.rectTransform, 0);
            var txt = _font.Render(label, 70f, Color.white, Mats.Hex("#111111"), 6f).ToTexture(false);
            var tr = Raw("Label", root.transform, txt);
            tr.rectTransform.anchorMin = tr.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            _btnLabels[root] = tr.rectTransform;
            return rt;
        }
        private readonly Dictionary<GameObject, RectTransform> _btnLabels = new Dictionary<GameObject, RectTransform>();

        private static void Stretch(RectTransform rt, float grow)
        { rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = new Vector2(-(grow < 0 ? 6 : 0), -(grow < 0 ? 6 : 0)); rt.offsetMax = new Vector2(grow < 0 ? 6 : 0, grow < 0 ? 6 : 0); }

        private Texture2D TintedTexture(Sprite sp, Color tint)
        {
            var tex = sp.texture; var px = tex.GetPixels32(); var top = new byte[px.Length];
            for (int y = 0; y < tex.height; y++) for (int x = 0; x < tex.width; x++) top[(tex.height - 1 - y) * tex.width + x] = px[y * tex.width + x].a;
            var p = new Painter(tex.width, tex.height); p.DrawMask(top, tex.width, tex.height, 0, 0, tex.width, tex.height, tint);
            return p.ToTexture(false);
        }

        // canvas size in reference units (width fixed at 720, like the CanvasScaler 'match width'); read from the camera so it is never stale
        private void Dims(out float cw, out float ch) { cw = 720f; ch = 720f * _cam.pixelHeight / Mathf.Max(1, _cam.pixelWidth); } // the camera's real render size

        // ---- layout (re-run every frame; cheap) -----------------------------------------------------
        private void Relayout()
        {
            float cw, ch; Dims(out cw, out ch); float vh = ch / 100f;
            foreach (var p in _placed)
            {
                float w = p.W / 100f * cw;
                p.Rt.sizeDelta = new Vector2(w, w / p.Aspect);
                p.Rt.anchoredPosition = new Vector2(p.X / 100f * cw, -(p.Y / 100f * ch));
            }
            // button labels: 56% of the button height; outline grows by 0.45vh
            foreach (var kv in _btnLabels)
            {
                var brt = kv.Key.GetComponent<RectTransform>(); float bh = brt.sizeDelta.y;
                float lh = bh * 0.56f; kv.Value.sizeDelta = new Vector2(lh * Aspect(kv.Value.GetComponent<RawImage>().texture), lh);
                var o = kv.Key.transform.Find("Outline").GetComponent<RectTransform>(); float g = 0.45f * vh;
                o.offsetMin = new Vector2(-g, -g); o.offsetMax = new Vector2(g, g);
            }
            // counter row: coin icon (26% of the counter width) + number (8vh tall), centred, gap 2%
            float cwid = 0.34f * cw, iconW = 0.26f * cwid, numH = 8f * vh, numW = numH * Aspect(_counterNum.texture), gap = 0.02f * cwid;
            float total = iconW + gap + numW, cx = 0.5f * cw, cy = -0.69f * ch, start = cx - total / 2f;
            _counterIcon.rectTransform.sizeDelta = new Vector2(iconW, iconW); _counterIcon.rectTransform.anchoredPosition = new Vector2(start + iconW / 2f, cy);
            _counterNum.rectTransform.sizeDelta = new Vector2(numW, numH); _counterNum.rectTransform.anchoredPosition = new Vector2(start + iconW + gap + numW / 2f, cy);
        }

        // ---- state -----------------------------------------------------------------------------------
        private void HideIdle() { _gear.gameObject.SetActive(false); _hint.gameObject.SetActive(false); }

        private void OnReset()
        {
            _gear.gameObject.SetActive(true); _hint.gameObject.SetActive(true);
            _dim.gameObject.SetActive(false); _win.gameObject.SetActive(false); _lose.gameObject.SetActive(false); _coin.gameObject.SetActive(false);
            _winShown = _loseShown = false; _coinT = -1; _gaugeT0 = -1; _numShowAt = -1;
            DrawGauge(0f);
        }

        private void ShowLose() { _dim.gameObject.SetActive(true); _lose.gameObject.SetActive(true); _loseShown = true; }

        // FX-15: ~650 ms, small -> big, falls to the lower middle (CSS cubic-bezier(.2,.9,.3,1.15))
        private void FlyCoin(int coins)
        {
            _coins = coins; _coin.gameObject.SetActive(true);
            StartCoin(new Vector3(50f, 50f, 4f), new Vector3(50f, 86f, 24f), 0.2f, 1f, 0.65f, t => Bezier(0.2f, 0.9f, 0.3f, 1.15f, t), false);
        }

        private void StartCoin(Vector3 from, Vector3 to, float a0, float a1, float dur, System.Func<float, float> ease, bool hide)
        { _coinFrom = from; _coinTo = to; _coinA0 = a0; _coinA1 = a1; _coinDur = dur; _coinEase = ease; _coinT = 0; _coinHideAtEnd = hide; }

        private void ShowWin(int coins, int gauge)
        {
            _dim.gameObject.SetActive(true); _win.gameObject.SetActive(true); _winShown = true; _coins = coins;
            // coin flies up to the counter in 220 ms (ease-in), number appears after 230 ms
            StartCoin(new Vector3(50f, 86f, 24f), new Vector3(50f, 69f, 9f), 1f, 1f, 0.22f, t => Bezier(0.42f, 0f, 1f, 1f, t), true);
            _numShowAt = _clock + 0.23f; SetCounterText("");
            _gaugeT0 = _clock; _gaugeTarget = gauge;
        }

        private void SetCounterText(string text)
        {
            if (_counterNum.texture != null) Dispose.Kill(_counterNum.texture);
            if (text.Length == 0) { var t = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = "blank" }; t.SetPixels32(new Color32[4]); t.Apply(); _counterNum.texture = t; return; }
            _counterNum.texture = _font.Render(text, 80f, Color.white, Mats.Hex(GameConfig.Navy), 7f).ToTexture(false);
        }

        private void DrawGauge(float pct)
        {
            var p = _gaugePainter; p.Clear(new Color(0, 0, 0, 0));
            float cx = 260, cy = 290 - 40, R = 220;
            p.StrokeArc(cx, cy, R, 64, Mathf.PI, Mathf.PI * 2f, new Color(20f / 255f, 30f / 255f, 60f / 255f, 0.55f));
            if (pct > 0) p.StrokeArc(cx, cy, R, 46, Mathf.PI, Mathf.PI + Mathf.PI * Mathf.Min(1f, pct / 100f), Mats.Hex(GameConfig.Gauge));
            var txt = _font.Render(Mathf.RoundToInt(pct) + "%", 90f, Color.white, Mats.Hex(GameConfig.Navy), 8f);
            p.DrawPainter(txt, Mathf.RoundToInt(cx - txt.W / 2f), Mathf.RoundToInt(cy - txt.H - 10));
            p.WriteTo(_gaugeTex);
        }

        // CSS cubic-bezier easing
        private static float Bezier(float x1, float y1, float x2, float y2, float x)
        {
            float t = x;
            for (int i = 0; i < 8; i++)
            {
                float cx = 3 * x1 * t * (1 - t) * (1 - t) + 3 * x2 * t * t * (1 - t) + t * t * t - x;
                float dx = 3 * x1 * (1 - t) * (1 - t) + 6 * (x2 - x1) * t * (1 - t) + 3 * (1 - x2) * t * t;
                if (Mathf.Abs(dx) < 1e-6f) break; t -= cx / dx;
            }
            t = Mathf.Clamp01(t);
            return 3 * y1 * t * (1 - t) * (1 - t) + 3 * y2 * t * t * (1 - t) + t * t * t;
        }

        // ---- per frame ---------------------------------------------------------------------------------
        public void Tick(float dt)
        {
            _clock += dt;
            Relayout();
            float cw, ch; Dims(out cw, out ch);
            if (_hint.gameObject.activeSelf) { _hintT += dt; float s = 1f + 0.05f * (0.5f - 0.5f * Mathf.Cos(_hintT / 0.9f * Mathf.PI * 2f)); _hint.rectTransform.localScale = new Vector3(s, s, 1); }
            if (_coinT >= 0)
            {
                _coinT += dt; float k = Mathf.Clamp01(_coinT / _coinDur), e = _coinEase(k);
                var v = Vector3.LerpUnclamped(_coinFrom, _coinTo, e);
                float w = v.z / 100f * cw;
                _coin.rectTransform.sizeDelta = new Vector2(w, w); _coin.rectTransform.anchoredPosition = new Vector2(v.x / 100f * cw, -(v.y / 100f * ch));
                var c = _coin.color; c.a = Mathf.Lerp(_coinA0, _coinA1, Mathf.Clamp01(e)); _coin.color = c;
                if (k >= 1f) { _coinT = -1; if (_coinHideAtEnd) _coin.gameObject.SetActive(false); }
            }
            if (_numShowAt > 0 && _clock >= _numShowAt) { _numShowAt = -1; SetCounterText(_coins.ToString()); }
            if (_gaugeT0 >= 0 && _winShown)
            {
                float k = Mathf.Min(1f, (_clock - _gaugeT0) / 0.6f);
                float[,] keys = { { 0f, 7f }, { 0.5f, 26f }, { 1f, _gaugeTarget } };
                float v = keys[0, 1];
                for (int i = 1; i < 3; i++) if (k >= keys[i - 1, 0]) { v = keys[i - 1, 1] + (keys[i, 1] - keys[i - 1, 1]) * Mathf.Min(1f, (k - keys[i - 1, 0]) / (keys[i, 0] - keys[i - 1, 0])); }
                DrawGauge(v);
                if (k >= 1f) _gaugeT0 = -1;
            }
            // TRY AGAIN click (press and release inside the button)
            bool pressed, just; Vector2 pos; PointerInput.Read(out pressed, out just, out pos);
            if (_loseShown)
            {
                if (just) _pressInsideTry = Inside(_tryBtn, pos);
                if (!pressed && _pressInsideTry) { _pressInsideTry = false; if (Inside(_tryBtn, pos)) _game.Restart(); }
            }
        }

        private bool Inside(RectTransform rt, Vector2 screen) { return RectTransformUtility.RectangleContainsScreenPoint(rt, screen, _cam); }

        // buttons swallow the press so it does not start / steer a run
        public bool IsOverButton(Vector2 p)
        {
            if (_gear.gameObject.activeInHierarchy && Inside(_gear.rectTransform, p)) return true;
            if (_loseShown && Inside(_tryBtn, p)) return true;
            if (_winShown && Inside(_nextBtn, p)) return true;
            return false;
        }
    }
}
