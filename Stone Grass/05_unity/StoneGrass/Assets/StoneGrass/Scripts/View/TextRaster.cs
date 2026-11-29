// Rasterises a short text once at start into an alpha mask (the JS build draws "SELL" with canvas fillText into the pad texture,
// rotated -90 degrees and clipped by the canvas). A temporary orthographic camera renders a TextMesh into a RenderTexture far from
// the scene; one canvas pixel = one world unit. Start-up only, never per frame.
using UnityEngine;

namespace StoneGrass
{
    public static class TextRaster
    {
        // returns alpha per pixel, row-major, row 0 = TOP of the image. Text is centred, rotated 90 degrees counter-clockwise (canvas rotate(-PI/2)).
        public static float[] Render(string text, int fontPx, int w, int h, bool rotateCcw)
        {
            var root = new GameObject("TextRaster") { hideFlags = HideFlags.HideAndDontSave }; root.transform.position = new Vector3(40000, 40000, 40000);
            var camGo = new GameObject("Cam"); camGo.transform.SetParent(root.transform, false); camGo.transform.localPosition = new Vector3(0, 0, -10);
            var cam = camGo.AddComponent<Camera>(); cam.orthographic = true; cam.orthographicSize = h / 2f; cam.nearClipPlane = 0.1f; cam.farClipPlane = 50f;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0, 0, 0, 0); cam.enabled = false;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 }; cam.targetTexture = rt;
            var tgo = new GameObject("Text"); tgo.transform.SetParent(root.transform, false);
            tgo.transform.localRotation = Quaternion.Euler(0, 0, rotateCcw ? 90f : 0f);
            var tm = tgo.AddComponent<TextMesh>(); tm.text = text; tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center;
            tm.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); tm.fontStyle = FontStyle.Bold; tm.fontSize = fontPx; tm.characterSize = 10f; tm.color = Color.white; // em = fontSize * characterSize * 0.1 = fontPx units
            tgo.GetComponent<MeshRenderer>().sharedMaterial = tm.font.material;
            tm.font.RequestCharactersInTexture(text, fontPx, FontStyle.Bold);
            cam.Render(); cam.Render();                                                  // the first render builds the glyph atlas
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false); tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
            RenderTexture.active = prev;
            var px = tex.GetPixels32(); var a = new float[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) a[y * w + x] = px[(h - 1 - y) * w + x].a / 255f; // flip: ReadPixels origin is bottom-left
            Dispose.Kill(tex); rt.Release(); Dispose.Kill(rt); Dispose.Kill(root);
            return a;
        }
    }
}
