// FPS readout in the top-left corner, green text with a dark outline (always on top of the HUD).
// Toggle with Bootstrap.ShowFps or the F key. Unity: a tiny uGUI Text on its own canvas.
using UnityEngine;
using UnityEngine.UI;

namespace StoneGrass
{
    public sealed class FpsCounter : MonoBehaviour
    {
        private Text _text;
        private float _acc; private int _frames;
        private GameObject _root;

        public static FpsCounter Create(Camera cam)
        {
            var go = new GameObject("FPS");
            var canvas = go.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = cam; canvas.planeDistance = 0.9f; canvas.sortingOrder = 100;
            var scaler = go.AddComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(720, 1600); scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight; scaler.matchWidthOrHeight = 0f;

            var tgo = new GameObject("Text", typeof(RectTransform)); tgo.transform.SetParent(go.transform, false);
            var t = tgo.AddComponent<Text>();
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.fontSize = 34; t.fontStyle = FontStyle.Bold; t.alignment = TextAnchor.UpperLeft; t.raycastTarget = false;
            t.color = new Color(0.25f, 1f, 0.3f, 1f);                       // bright green, easy to read on the blue sky
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            var o = tgo.AddComponent<Outline>(); o.effectColor = new Color(0, 0, 0, 0.9f); o.effectDistance = new Vector2(2, -2);
            var rt = t.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(0, 1); rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = new Vector2(12, -10); rt.sizeDelta = new Vector2(320, 48);
            t.text = "-- FPS";

            var c = go.AddComponent<FpsCounter>(); c._text = t; c._root = tgo;
            return c;
        }

        public bool Visible { get { return _root != null && _root.activeSelf; } set { if (_root != null) _root.SetActive(value); } }

        // works with either Active Input Handling setting (Input Manager old, Input System new, or Both)
        private static bool ToggleKeyPressed()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = UnityEngine.InputSystem.Keyboard.current;
            return kb != null && kb.fKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(KeyCode.F);
#else
            return false;
#endif
        }

        private void Update()
        {
            if (ToggleKeyPressed()) Visible = !Visible;
            _acc += Time.unscaledDeltaTime; _frames++;
            if (_acc >= 0.25f) { _text.text = Mathf.RoundToInt(_frames / _acc) + " FPS"; _acc = 0f; _frames = 0; }
        }
    }
}
