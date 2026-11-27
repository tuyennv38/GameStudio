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
        private RawImage _sensMinus, _sensPlus, _sensLabel; private float _sensFlash; private int _sensHeld; private float _sensHoldT, _sensRepeatT; // -1 / +1 while a sensitivity button is held down
        private readonly Dictionary<string, Texture2D> _sensTex = new Dictionary<string, Texture2D>();
        private RawImage _gear, _hint, _dim, _t1, _t2, _gaugeImg, _counterIcon, _counterNum, _coin, _nextBg, _tryBg;
        private RectTransform _win, _lose, _nextBtn, _tryBtn;
        private Texture2D _gaugeTex; private Painter _gaugePainter;
        private float _hintT, _clock;
        private Texture2D _blank;
        private bool _winShown, _loseShown, _pressInsideTry, _pressInsideNext;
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
            _gear = PlacedRaw("Gear", _canvasRt, TintedTexture(gearSprite, Mats.Hex(GameConfig.GearTint)), 6.5f, 15f, 8f, Aspect(gearSprite.texture));
            BuildSensitivity();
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

        // Sensitivity buttons in the two top corners: "-" (left) lowers, "+" (right) raises how far the group moves per drag.
        // They swallow the press (IsOverButton), so they never start a run or steer.
        private Texture2D RoundButtonTexture(bool plus)
        {
            const int S = 128; var p = new Painter(S, S);
            p.FillRoundRect(0, 0, S, S, S / 2f, Mats.Hex("#111111"));
            p.FillRoundRect(5, 5, S - 10, S - 10, (S - 10) / 2f, Color.white);
            p.FillRoundRect(11, 11, S - 22, S - 22, (S - 22) / 2f, Mats.Hex("#2b449a"));
            p.FillRoundRect(31, 56, 66, 16, 8, Color.white);               // horizontal bar: "-" and "+"
            if (plus) p.FillRoundRect(56, 31, 16, 66, 8, Color.white);     // vertical bar: only "+"
            return p.ToTexture(false);
        }

        private void BuildSensitivity()
        {
            _sensMinus = PlacedRaw("SensMinus", _canvasRt, RoundButtonTexture(false), 8f, 6.2f, 11f, 1f);
            _sensPlus = PlacedRaw("SensPlus", _canvasRt, RoundButtonTexture(true), 92f, 6.2f, 11f, 1f);
            _sensLabel = PlacedRaw("SensLabel", _canvasRt, SensText(1.0), 50f, 6.2f, 11f, 2.4f);
            RefreshSensitivity(false);
        }

        // "X1.1" label (the bitmap font has no multiplication sign); every value is rendered once and kept
        private Texture2D SensText(double v)
        {
            string s = "X" + v.ToString("0.0#", System.Globalization.CultureInfo.InvariantCulture); Texture2D t;
            if (!_sensTex.TryGetValue(s, out t)) { t = _font.Render(s, 60f, Color.white, Mats.Hex(GameConfig.Navy), 6f).ToTexture(false); _sensTex[s] = t; }
            return t;
        }

        private void RefreshSensitivity(bool flash)
        {
            var pi = _game.Input as PointerInput;
            double v = pi != null ? pi.Sensitivity : 1.0;
            var tex = SensText(v); _sensLabel.texture = tex;
            // keep the label's real aspect (a longer number is wider)
            for (int i = 0; i < _placed.Count; i++) if (_placed[i].Rt == _sensLabel.rectTransform) { _placed[i].Aspect = Aspect(tex); _placed[i].W = 5f + 3.2f * (tex.width / (float)tex.height); }
            _sensMinus.color = new Color(1, 1, 1, pi != null && pi.CanDecrease ? 1f : 0.4f);
            _sensPlus.color = new Color(1, 1, 1, pi != null && pi.CanIncrease ? 1f : 0.4f);
            if (flash) _sensFlash = 1f;
        }

        private void StepSensitivity(int dir)
        {
            var pi = _game.Input as PointerInput; if (pi == null) return; // the autopilot has no sensitivity
            pi.StepSensitivity(dir); RefreshSensitivity(true);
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
            QueueWarm();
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

        // text textures are cached and pre-rendered while the level is idle / just started (Warm), so the win card does not
        // stall the frame it appears (rendering outlined text costs ~10-90 ms)
        private readonly Dictionary<string, Texture2D> _textCache = new Dictionary<string, Texture2D>();
        private readonly Queue<System.Action> _warm = new Queue<System.Action>();
        private Texture2D Text(string text, float height, float outlinePx)
        {
            string key = text + "|" + height + "|" + outlinePx; Texture2D t;
            if (!_textCache.TryGetValue(key, out t)) { t = _font.Render(text, height, Color.white, Mats.Hex(GameConfig.Navy), outlinePx).ToTexture(false); _textCache[key] = t; }
            return t;
        }
        private void QueueWarm()
        {
            _warm.Clear();
            string title = "Level " + _game.LevelNumber, coins = _game.Level.CoinsOnWin.ToString();
            _warm.Enqueue(() => Text(title, 80f, 8f));
            _warm.Enqueue(() => Text(coins, 80f, 7f));
        }
        private void TickWarm()
        {
            if (_warm.Count > 0 && !_winShown) _warm.Dequeue()();
        }

        private void ShowWin(int coins, int gauge)
        {
            // 'Level N' follows the level that was just completed
            _t1.texture = Text("Level " + _game.LevelNumber, 80f, 8f);
            _dim.gameObject.SetActive(true); _win.gameObject.SetActive(true); _winShown = true; _coins = coins;
            // coin flies up to the counter in 220 ms (ease-in), number appears after 230 ms
            StartCoin(new Vector3(50f, 86f, 24f), new Vector3(50f, 69f, 9f), 1f, 1f, 0.22f, t => Bezier(0.42f, 0f, 1f, 1f, t), true);
            _numShowAt = _clock + 0.23f; SetCounterText("");
            _gaugeT0 = _clock; _gaugeTarget = gauge;
        }

        private void SetCounterText(string text)
        {
            if (text.Length == 0)
            {
                if (_blank == null) { _blank = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = "blank" }; _blank.SetPixels32(new Color32[4]); _blank.Apply(); }
                _counterNum.texture = _blank; return;
            }
            _counterNum.texture = Text(text, 80f, 7f); // cached: never destroyed while the Hud lives
        }

        private Painter _gaugeTrack;
        private readonly Dictionary<int, Painter> _pctCache = new Dictionary<int, Painter>();
        private void DrawGauge(float pct)
        {
            var p = _gaugePainter;
            float cx = 260, cy = 290 - 40, R = 220;
            if (_gaugeTrack == null) // the dark track never changes: draw it once, then just copy it back every frame
            {
                _gaugeTrack = new Painter(520, 290);
                _gaugeTrack.StrokeArc(cx, cy, R, 64, Mathf.PI, Mathf.PI * 2f, new Color(20f / 255f, 30f / 255f, 60f / 255f, 0.55f));
            }
            p.CopyFrom(_gaugeTrack);
            if (pct > 0) p.StrokeArc(cx, cy, R, 46, Mathf.PI, Mathf.PI + Mathf.PI * Mathf.Min(1f, pct / 100f), Mats.Hex(GameConfig.Gauge));
            int ip = Mathf.RoundToInt(pct); Painter txt;
            if (!_pctCache.TryGetValue(ip, out txt)) { txt = _font.Render(ip + "%", 90f, Color.white, Mats.Hex(GameConfig.Navy), 8f); _pctCache[ip] = txt; }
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
            TickWarm();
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
            // sensitivity buttons (any game state). Easy to hit: they react the moment the finger goes DOWN (no need to lift inside),
            // the touch area is bigger than the drawn circle, and holding the button keeps stepping (after 0.4 s, every 0.12 s).
            if (just)
            {
                _sensHeld = InsidePadded(_sensMinus.rectTransform, pos, SensPad) ? -1 : InsidePadded(_sensPlus.rectTransform, pos, SensPad) ? +1 : 0;
                if (_sensHeld != 0) { StepSensitivity(_sensHeld); _sensHoldT = 0f; _sensRepeatT = 0f; }
            }
            if (!pressed) _sensHeld = 0;
            else if (_sensHeld != 0 && InsidePadded(_sensHeld < 0 ? _sensMinus.rectTransform : _sensPlus.rectTransform, pos, SensPad))
            {
                _sensHoldT += dt;
                if (_sensHoldT > 0.4f) { _sensRepeatT += dt; while (_sensRepeatT >= 0.12f) { _sensRepeatT -= 0.12f; StepSensitivity(_sensHeld); } }
            }
            // pressed look: the held button shrinks a little
            _sensMinus.rectTransform.localScale = Vector3.one * (_sensHeld < 0 ? 0.88f : 1f);
            _sensPlus.rectTransform.localScale = Vector3.one * (_sensHeld > 0 ? 0.88f : 1f);
            if (_sensFlash > 0f)
            {
                _sensFlash = Mathf.Max(0f, _sensFlash - dt / 0.9f);
                _sensLabel.rectTransform.localScale = Vector3.one * (1f + 0.25f * _sensFlash);
                _sensLabel.color = new Color(1, 1, 1, 0.65f + 0.35f * _sensFlash);
            }
            else if (_sensLabel.color.a != 0.65f) { _sensLabel.rectTransform.localScale = Vector3.one; _sensLabel.color = new Color(1, 1, 1, 0.65f); }
            if (_winShown)
            {   // NEXT LEVEL: after the last level it cycles back to the first
                if (just) _pressInsideNext = Inside(_nextBtn, pos);
                if (!pressed && _pressInsideNext) { _pressInsideNext = false; if (Inside(_nextBtn, pos)) _game.NextLevel(); }
            }
            if (_loseShown)
            {
                if (just) _pressInsideTry = Inside(_tryBtn, pos);
                if (!pressed && _pressInsideTry) { _pressInsideTry = false; if (Inside(_tryBtn, pos)) _game.Restart(); }
            }
        }

        private bool Inside(RectTransform rt, Vector2 screen) { return RectTransformUtility.RectangleContainsScreenPoint(rt, screen, _cam); }

        // hit test with the rectangle grown by `pad` x its size on every side (bigger touch target than the drawn button)
        private const float SensPad = 0.55f;
        private bool InsidePadded(RectTransform rt, Vector2 screen, float pad)
        {
            Vector2 local;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, screen, _cam, out local)) return false;
            var r = rt.rect; float px = r.width * pad, py = r.height * pad;
            return local.x >= r.xMin - px && local.x <= r.xMax + px && local.y >= r.yMin - py && local.y <= r.yMax + py;
        }

        // buttons swallow the press so it does not start / steer a run
        public bool IsOverButton(Vector2 p)
        {
            if (_gear.gameObject.activeInHierarchy && Inside(_gear.rectTransform, p)) return true;
            if (InsidePadded(_sensMinus.rectTransform, p, SensPad) || InsidePadded(_sensPlus.rectTransform, p, SensPad)) return true;
            if (_loseShown && Inside(_tryBtn, p)) return true;
            if (_winShown && Inside(_nextBtn, p)) return true;
            return false;
        }
    }
}
