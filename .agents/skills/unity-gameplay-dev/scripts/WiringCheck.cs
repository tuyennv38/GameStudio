// WiringCheck.cs - GameStudio generic "wiring" audit for the OPEN scene(s). Editor-only, read-only (never dirties or saves a scene).
//
// Install : copy into <UnityProject>/Assets/Editor/WiringCheck.cs (delete it again if you do not want it in the project).
// Run     : menu  GameStudio/Wiring Check      (Unity MCP: execute_menu_item "GameStudio/Wiring Check")
//           or    WiringCheck.Run()  /  WiringCheck.Run("C:/path/report.txt")   (e.g. from execute_code)
// Output  : <ProjectRoot>/Captures/wiring_report.txt  (outside Assets; override with WiringCheck.Run(path) or EditorPrefs "GameStudio.WiringCheck.Out").
//           One Debug.Log line with the totals goes to the console. Works in Edit mode and Play mode; includes inactive objects and prefab instances.
//
// What it reports (ERR = almost surely a bug, WARN = check it, INFO = FYI):
//   (a) ERR  Missing Script on any GameObject.
//   (b) WARN serialized object-reference field that is null on a project MonoBehaviour (namespaces UnityEngine*, TMPro, Unity*, Spine* are skipped);
//       ERR  reference that points to a destroyed/missing asset (instanceID != 0 but object null).
//       A field is NOT reported if it carries an attribute named Optional / WiringOptional / AllowNull / CanBeNull / MaybeNull,
//       a [Tooltip] containing "optional", a C# nullable annotation (Type?), or its name contains "optional".
//   (c) WARN SpriteRenderer.sprite null; UI Image enabled with sprite null (renders a flat colour/white box); RawImage texture null;
//       ERR  TMP_Text without font asset; UI Text without font.
//   (d) WARN ParticleSystem with playOnAwake=false on the top system of a particle hierarchy ("code must call Play()"), WARN child system whose root autoplays but it does not;
//       ERR  ParticleSystem without ParticleSystemRenderer or renderer material null (pink/invisible).
//   (e) WARN Animator without controller; ERR SkeletonGraphic / SkeletonAnimation / SkeletonRenderer (Spine) without skeletonDataAsset.
//   (f) Canvas layout at 3 aspects (default portrait 720x1600 / 1284x2778 / 1080x1920, landscape 1920x1080 / 2340x1080 / 1600x1200; set WiringCheck.Aspects to override) - pure RectTransform maths from anchors/pivot/size:
//       WARN visible Graphic that sticks out of the canvas, INFO inside the top/bottom unsafe band, WARN pair of visible Graphics whose overlap
//       exists at one aspect but not at another (typical: top-anchored vs bottom-anchored elements colliding on a short screen).
//       LIMITS: parent-scale, rotation, LayoutGroups/ContentSizeFitter/AspectRatioFitter (children skipped), Animator/DOTween-driven positions,
//       world-space canvases and ConstantPhysicalSize scalers are NOT simulated; stretched backgrounds (anchors stretched on both axes) are ignored.
//       The result is a hint list, not proof; confirm with a screenshot at that aspect.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GameStudio
{
    public static class WiringCheck
    {
        const string DefaultRelativePath = "Captures/wiring_report.txt";
        const string PrefKey = "GameStudio.WiringCheck.Out";
        // Aspects checked in (f). Override before Run() to match the video (video's own ratio, a longer one, a shorter one), e.g.
        //   GameStudio.WiringCheck.Aspects = new[] { new Vector2(1920,1080), new Vector2(2340,1080), new Vector2(1600,1200) };
        // Default: portrait set unless the project's default orientation is landscape (then the landscape set).
        public static Vector2[] Aspects = DefaultAspects();
        static Vector2[] DefaultAspects()
        {
            var o = PlayerSettings.defaultInterfaceOrientation;
            bool landscape = o == UIOrientation.LandscapeLeft || o == UIOrientation.LandscapeRight;
            return landscape
                ? new[] { new Vector2(1920, 1080), new Vector2(2340, 1080), new Vector2(1600, 1200) }
                : new[] { new Vector2(720, 1600), new Vector2(1284, 2778), new Vector2(1080, 1920) };
        }
        const float SafeTopPct = 0.05f, SafeBottomPct = 0.02f;   // unsafe bands (notch / home bar) used for the INFO line in (f)
        const int MaxPerSection = 80, MaxPerComponent = 25;
        static readonly string[] OptionalAttrNames = { "OptionalAttribute", "WiringOptionalAttribute", "AllowNullAttribute", "CanBeNullAttribute", "MaybeNullAttribute" };
        static readonly string[] SkipNamespacePrefixes = { "UnityEngine", "UnityEditor", "TMPro", "Unity.", "Spine", "DG.Tweening", "Cinemachine" };

        [MenuItem("GameStudio/Wiring Check")]
        public static void RunMenu() { Run(null); }

        public static string Run(string outPath = null)
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            if (string.IsNullOrEmpty(outPath)) outPath = EditorPrefs.GetString(PrefKey, "");
            if (string.IsNullOrEmpty(outPath)) outPath = Path.Combine(projectRoot, DefaultRelativePath);
            else if (!Path.IsPathRooted(outPath)) outPath = Path.Combine(projectRoot, outPath);

            var rep = new Report();
            int goCount = 0, compCount = 0;
            var scenes = new List<Scene>();
            for (int i = 0; i < SceneManager.sceneCount; i++) { var s = SceneManager.GetSceneAt(i); if (s.isLoaded) scenes.Add(s); }
            var canvases = new List<Canvas>();
            foreach (var scene in scenes)
            {
                foreach (var root in scene.GetRootGameObjects())
                {
                    foreach (var tr in root.GetComponentsInChildren<Transform>(true))
                    {
                        var go = tr.gameObject; goCount++;
                        int missing = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go);
                        if (missing > 0) rep.Add("A", "ERR", Where(go), "Missing Script x" + missing + " (script deleted/not compiled/GUID not found)");
                        foreach (var c in go.GetComponents<Component>())
                        {
                            if (c == null) continue;   // missing script slot (already counted above)
                            compCount++;
                            try { CheckComponent(go, c, rep); } catch (Exception e) { rep.Add("X", "INFO", Where(go), c.GetType().Name + ": checker exception " + e.GetType().Name + ": " + e.Message); }
                            var cv = c as Canvas; if (cv != null && cv.isRootCanvas) canvases.Add(cv);
                        }
                    }
                }
            }
            CheckParticleHierarchies(scenes, rep);
            foreach (var cv in canvases) { try { CheckCanvasAspects(cv, rep); } catch (Exception e) { rep.Add("F", "INFO", Where(cv.gameObject), "aspect check exception: " + e.Message); } }

            var sb = new StringBuilder();
            sb.AppendLine("# WIRING REPORT " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            sb.AppendLine("Project: " + projectRoot);
            sb.AppendLine("Scenes: " + string.Join(", ", scenes.ConvertAll(s => string.IsNullOrEmpty(s.path) ? "(untitled)" : s.path)) + (Application.isPlaying ? "  [PLAY MODE]" : ""));
            sb.AppendLine("Scanned: " + goCount + " GameObjects (incl. inactive), " + compCount + " components, " + canvases.Count + " root canvases");
            sb.AppendLine("Totals: ERR=" + rep.Count("ERR") + " WARN=" + rep.Count("WARN") + " INFO=" + rep.Count("INFO"));
            sb.AppendLine("Sections: A Missing Script | B null serialized refs | C sprite/font null | D particles | E animator/spine | F canvas aspects (see limits in script header)");
            sb.AppendLine();
            foreach (var sec in new[] { "A", "B", "C", "D", "E", "F", "X" })
            {
                var rows = rep.Rows(sec); if (rows.Count == 0) continue;
                sb.AppendLine("## " + SectionTitle(sec) + " (" + rows.Count + ")");
                int n = 0;
                foreach (var r in rows) { if (n++ >= MaxPerSection * (sec == "B" ? 3 : 1)) { sb.AppendLine("  ... +" + (rows.Count - n + 1) + " more"); break; } sb.AppendLine("  " + r); }
                sb.AppendLine();
            }
            if (rep.Total == 0) sb.AppendLine("No findings.");
            Directory.CreateDirectory(Path.GetDirectoryName(outPath));
            File.WriteAllText(outPath, sb.ToString(), new UTF8Encoding(true));
            Debug.Log("[WiringCheck] ERR=" + rep.Count("ERR") + " WARN=" + rep.Count("WARN") + " INFO=" + rep.Count("INFO") + " -> " + outPath);
            return outPath;
        }

        // ---------------------------------------------------------------- per component
        static void CheckComponent(GameObject go, Component c, Report rep)
        {
            var type = c.GetType(); string tn = type.Name; string where = Where(go);

            // (c) renderers / UI
            var sr = c as SpriteRenderer;
            if (sr != null && sr.sprite == null) rep.Add("C", "WARN", where, "SpriteRenderer.sprite = null" + (sr.enabled ? "" : " (component disabled)"));
            if (IsOrDerives(type, "TMP_Text"))
            {
                var so = new SerializedObject(c); var fp = so.FindProperty("m_fontAsset");
                if (fp != null && fp.objectReferenceValue == null) rep.Add("C", "ERR", where, tn + " has no font asset (m_fontAsset null)");
            }
            else if (type.FullName == "UnityEngine.UI.Text")
            {
                var so = new SerializedObject(c); var fp = so.FindProperty("m_FontData.m_Font");
                if (fp != null && fp.objectReferenceValue == null) rep.Add("C", "WARN", where, "UI.Text has no font (m_FontData.m_Font null)");
            }
            else if (type.FullName == "UnityEngine.UI.Image")
            {
                var so = new SerializedObject(c); var sp = so.FindProperty("m_Sprite");
                var b = c as Behaviour;
                if (sp != null && sp.objectReferenceValue == null && b != null && b.enabled && GraphicAlpha(c) > 0.01f)
                    rep.Add("C", "WARN", where, "UI.Image enabled but sprite = null (flat colour / white box)");
            }
            else if (type.FullName == "UnityEngine.UI.RawImage")
            {
                var so = new SerializedObject(c); var tp = so.FindProperty("m_Texture");
                var b = c as Behaviour;
                if (tp != null && tp.objectReferenceValue == null && b != null && b.enabled && GraphicAlpha(c) > 0.01f)
                    rep.Add("C", "WARN", where, "RawImage enabled but texture = null (white box)");
            }

            // (e) animator / spine
            var anim = c as Animator;
            if (anim != null && anim.runtimeAnimatorController == null) rep.Add("E", "WARN", where, "Animator without controller");
            if (tn == "SkeletonGraphic" || tn == "SkeletonAnimation" || tn == "SkeletonRenderer" || IsOrDerives(type, "SkeletonRenderer") || IsOrDerives(type, "SkeletonGraphic"))
            {
                var so = new SerializedObject(c); var p = so.FindProperty("skeletonDataAsset");
                if (p != null && p.objectReferenceValue == null) rep.Add("E", "ERR", where, tn + ".skeletonDataAsset = null (nothing renders)");
            }

            // (d) renderer side of particle systems
            var ps = c as ParticleSystem;
            if (ps != null)
            {
                var psr = go.GetComponent<ParticleSystemRenderer>();
                if (psr == null) rep.Add("D", "ERR", where, "ParticleSystem without ParticleSystemRenderer");
                else
                {
                    if (psr.renderMode != ParticleSystemRenderMode.None && psr.sharedMaterial == null) rep.Add("D", "ERR", where, "ParticleSystemRenderer.material = null (pink/invisible)");
                    if (ps.trails.enabled && psr.trailMaterial == null) rep.Add("D", "WARN", where, "Trails module enabled but trail material = null");
                }
            }

            // (b) null object references on project MonoBehaviours
            var mb = c as MonoBehaviour;
            if (mb != null && !IsSkippedNamespace(type)) CheckSerializedRefs(go, mb, rep);
        }

        static void CheckSerializedRefs(GameObject go, MonoBehaviour mb, Report rep)
        {
            var so = new SerializedObject(mb); var it = so.GetIterator();
            var cache = new Dictionary<string, bool>(); int reported = 0;
            bool enter = true;
            while (it.NextVisible(enter))
            {
                enter = it.propertyType == SerializedPropertyType.Generic;
                if (it.propertyType != SerializedPropertyType.ObjectReference) continue;
                if (it.name == "m_Script" || it.propertyPath.Contains("m_PersistentCalls") || it.propertyPath.Contains("m_Calls")) continue;
                bool isNull = it.objectReferenceValue == null;
                if (!isNull) continue;
                bool missingRef = it.objectReferenceInstanceIDValue != 0;
                string top = it.propertyPath; int cut = top.IndexOfAny(new[] { '.', '[' }); if (cut > 0) top = top.Substring(0, cut);
                bool opt;
                if (!cache.TryGetValue(top, out opt)) { opt = IsOptionalField(mb.GetType(), top); cache[top] = opt; }
                if (opt && !missingRef) continue;
                if (reported++ >= MaxPerComponent) { rep.Add("B", "INFO", Where(go), mb.GetType().Name + ": more null fields not listed (cap " + MaxPerComponent + ")"); break; }
                rep.Add("B", missingRef ? "ERR" : "WARN", Where(go), mb.GetType().Name + "." + it.propertyPath.Replace(".Array.data", "") + (missingRef ? " -> reference to destroyed/missing object" : " = null"));
            }
        }

        static bool IsOptionalField(Type t, string name)
        {
            if (name.ToLowerInvariant().Contains("optional")) return true;
            for (var cur = t; cur != null && cur != typeof(MonoBehaviour) && cur != typeof(object); cur = cur.BaseType)
            {
                var f = cur.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                if (f == null) continue;
                foreach (var a in f.GetCustomAttributesData())
                {
                    string an = a.AttributeType.Name;
                    if (Array.IndexOf(OptionalAttrNames, an) >= 0) return true;
                    if (an == "TooltipAttribute" && a.ConstructorArguments.Count > 0 && (a.ConstructorArguments[0].Value as string ?? "").ToLowerInvariant().Contains("optional")) return true;
                    if (an == "NullableAttribute" && a.ConstructorArguments.Count > 0)
                    {
                        var v = a.ConstructorArguments[0].Value;
                        if (v is byte && (byte)v == 2) return true;
                        var arr = v as System.Collections.IList;
                        if (arr != null && arr.Count > 0 && arr[0] is CustomAttributeTypedArgument && Convert.ToInt32(((CustomAttributeTypedArgument)arr[0]).Value) == 2) return true;
                    }
                }
                return false;
            }
            return false;
        }

        static bool IsSkippedNamespace(Type t)
        {
            string ns = t.Namespace ?? ""; if (ns.Length == 0) return false;
            foreach (var p in SkipNamespacePrefixes) if (ns.StartsWith(p, StringComparison.Ordinal)) return true;
            return false;
        }

        // (d) top-level particle systems: playOnAwake=false needs a Play() call from code
        static void CheckParticleHierarchies(List<Scene> scenes, Report rep)
        {
            foreach (var scene in scenes)
                foreach (var root in scene.GetRootGameObjects())
                    foreach (var ps in root.GetComponentsInChildren<ParticleSystem>(true))
                    {
                        bool awake = ps.main.playOnAwake;
                        var parentPs = ps.transform.parent != null ? ps.transform.parent.GetComponentInParent<ParticleSystem>(true) : null;
                        string inactive = ps.gameObject.activeInHierarchy ? "" : " [inactive]";
                        if (parentPs == null)
                        {
                            if (!awake) rep.Add("D", "WARN", Where(ps.gameObject) + inactive, "ParticleSystem playOnAwake=false (+" + (ps.GetComponentsInChildren<ParticleSystem>(true).Length - 1) + " child systems): code must call Play()/Emit()");
                        }
                        else if (!awake && parentPs.main.playOnAwake)
                            rep.Add("D", "WARN", Where(ps.gameObject) + inactive, "child ParticleSystem playOnAwake=false while its root autoplays: only plays if code calls Play(true) on it");
                    }
        }

        // ---------------------------------------------------------------- (f) canvas aspects
        struct R { public float x0, y0, x1, y1; public float W { get { return x1 - x0; } } public float H { get { return y1 - y0; } } }
        class GItem { public RectTransform rt; public Transform tr; public string path; public string kind; public R[] rect = new R[3]; public bool stretchX, stretchY, textLike; }

        static void CheckCanvasAspects(Canvas canvas, Report rep)
        {
            if (canvas.renderMode == RenderMode.WorldSpace) { rep.Add("F", "INFO", Where(canvas.gameObject), "world-space canvas skipped"); return; }
            var scaler = canvas.GetComponent("CanvasScaler");
            int mode = 0; Vector2 refRes = new Vector2(800, 600); int matchMode = 0; float match = 0, constScale = 1;
            if (scaler != null)
            {
                var so = new SerializedObject(scaler);
                mode = so.FindProperty("m_UiScaleMode").intValue;
                refRes = so.FindProperty("m_ReferenceResolution").vector2Value;
                matchMode = so.FindProperty("m_ScreenMatchMode").intValue;
                match = so.FindProperty("m_MatchWidthOrHeight").floatValue;
                constScale = so.FindProperty("m_ScaleFactor").floatValue;
                if (mode == 2) { rep.Add("F", "INFO", Where(canvas.gameObject), "CanvasScaler ConstantPhysicalSize not simulated"); return; }
            }
            var items = new List<GItem>();
            var canvasRect = canvas.GetComponent<RectTransform>();
            var rects = new Dictionary<Transform, R[]>();
            var size = new R[3];
            for (int a = 0; a < 3; a++)
            {
                float sw = Aspects[a].x, sh = Aspects[a].y, scale = 1;
                if (scaler != null && mode == 1)
                {
                    if (matchMode == 0) scale = Mathf.Pow(2, Mathf.Lerp(Mathf.Log(sw / refRes.x, 2), Mathf.Log(sh / refRes.y, 2), match));
                    else if (matchMode == 1) scale = Mathf.Min(sw / refRes.x, sh / refRes.y);
                    else scale = Mathf.Max(sw / refRes.x, sh / refRes.y);
                }
                else if (scaler != null && mode == 0) scale = constScale <= 0 ? 1 : constScale;
                size[a] = new R { x0 = 0, y0 = 0, x1 = sw / scale, y1 = sh / scale };
            }
            rects[canvasRect] = size;
            int skippedLayout = 0, skippedScale = 0;
            canvasRootRect = canvasRect;
            Walk(canvasRect, size, false, rects, items, ref skippedLayout, ref skippedScale);
            items.RemoveAll(i => i.rect[0].W <= 0.5f || i.rect[0].H <= 0.5f);
            if (items.Count == 0) return;

            string cname = Where(canvas.gameObject);
            for (int a = 0; a < 3; a++)
            {
                string tag = (int)Aspects[a].x + "x" + (int)Aspects[a].y + " (canvas " + Mathf.RoundToInt(size[a].W) + "x" + Mathf.RoundToInt(size[a].H) + ")";
                int n = 0;
                foreach (var it in items)
                {
                    var r = it.rect[a]; var cr = size[a];
                    float left = cr.x0 - r.x0, right = r.x1 - cr.x1, bottom = cr.y0 - r.y0, top = r.y1 - cr.y1;
                    bool outX = (!it.stretchX) && (left > 1f || right > 1f), outY = (!it.stretchY) && (bottom > 1f || top > 1f);
                    if ((outX || outY) && n++ < 12)
                        rep.Add("F", "WARN", it.path, it.kind + " sticks out of canvas at " + tag + ": L" + Mathf.Max(0, left).ToString("0") + " R" + Mathf.Max(0, right).ToString("0") + " B" + Mathf.Max(0, bottom).ToString("0") + " T" + Mathf.Max(0, top).ToString("0") + " px");
                    else if (it.textLike && !it.stretchY && n < 12)
                    {
                        float topBand = cr.H * SafeTopPct, botBand = cr.H * SafeBottomPct;
                        if (cr.y1 - r.y1 < topBand * 0.5f && a == 0) rep.Add("F", "INFO", it.path, it.kind + " inside top unsafe band (notch/status bar) at " + tag + ": " + (cr.y1 - r.y1).ToString("0") + " px from top (<" + (topBand * 0.5f).ToString("0") + ")");
                        if (r.y0 - cr.y0 < botBand * 0.5f && a == 0) rep.Add("F", "INFO", it.path, it.kind + " inside bottom unsafe band (home bar) at " + tag + ": " + (r.y0 - cr.y0).ToString("0") + " px from bottom");
                    }
                }
            }
            // aspect-dependent overlaps
            var found = new List<KeyValuePair<float, string>>();
            for (int i = 0; i < items.Count && i < 700; i++)
                for (int j = i + 1; j < items.Count && j < 700; j++)
                {
                    var A = items[i]; var B = items[j];
                    if ((A.stretchX && A.stretchY) || (B.stretchX && B.stretchY)) continue;
                    if (A.tr.IsChildOf(B.tr) || B.tr.IsChildOf(A.tr)) continue;
                    float mn = 2, mx = -1; int amn = 0, amx = 0;
                    for (int a = 0; a < 3; a++)
                    {
                        float f = OverlapFraction(A.rect[a], B.rect[a]);
                        if (f < mn) { mn = f; amn = a; }
                        if (f > mx) { mx = f; amx = a; }
                    }
                    if (mx - mn > 0.10f && mx > 0.15f && mn < 0.05f)
                        found.Add(new KeyValuePair<float, string>(mx - mn, A.path + "  <->  " + B.path + "  : overlap " + (int)(mx * 100) + "% at " + (int)Aspects[amx].x + "x" + (int)Aspects[amx].y + " but " + (int)(mn * 100) + "% at " + (int)Aspects[amn].x + "x" + (int)Aspects[amn].y));
                }
            found.Sort((p, q) => q.Key.CompareTo(p.Key));
            for (int k = 0; k < found.Count && k < 20; k++) rep.Add("F", "WARN", cname, "aspect-dependent overlap: " + found[k].Value);
            if (found.Count > 20) rep.Add("F", "INFO", cname, "+" + (found.Count - 20) + " more aspect-dependent overlaps");
            rep.Add("F", "INFO", cname, "canvas checked: " + items.Count + " visible graphics; skipped under layout groups=" + skippedLayout + ", under scaled parents=" + skippedScale + " (not simulated)");
        }

        static RectTransform canvasRootRect;
        static void Walk(RectTransform rt, R[] parentRects, bool skipBelow, Dictionary<Transform, R[]> rects, List<GItem> items, ref int skippedLayout, ref int skippedScale)
        {
            for (int ci = 0; ci < rt.childCount; ci++)
            {
                var child = rt.GetChild(ci) as RectTransform; if (child == null) continue;
                bool layoutChild = skipBelow || HasLayoutController(rt);
                bool scaledParent = rt != canvasRootRect && (Mathf.Abs(rt.localScale.x - 1) > 0.001f || Mathf.Abs(rt.localScale.y - 1) > 0.001f);
                var rr = new R[3]; for (int a = 0; a < 3; a++) rr[a] = RectOf(child, parentRects[a], !scaledParent);
                rects[child] = rr;
                bool visible = child.gameObject.activeInHierarchy;
                if (visible && !layoutChild && !scaledParent)
                {
                    foreach (var c in child.GetComponents<Component>())
                    {
                        if (c == null || !IsGraphic(c)) continue;
                        var b = c as Behaviour; if (b == null || !b.enabled || GraphicAlpha(c) <= 0.01f) continue;
                        // an Image without sprite and an alpha=0 colour never draws; Image with sprite null still draws flat colour: keep
                        var it = new GItem { rt = child, tr = child, path = Where(child.gameObject), kind = c.GetType().Name, rect = rr };
                        it.stretchX = child.anchorMin.x != child.anchorMax.x; it.stretchY = child.anchorMin.y != child.anchorMax.y;
                        it.textLike = IsOrDerives(c.GetType(), "TMP_Text") || c.GetType().Name == "Text" || c.GetType().Name == "Button";
                        items.Add(it); break;
                    }
                }
                else if (visible && layoutChild) skippedLayout++;
                else if (visible && scaledParent) skippedScale++;
                Walk(child, rr, layoutChild || scaledParent, rects, items, ref skippedLayout, ref skippedScale);
            }
        }

        static R RectOf(RectTransform rt, R parent, bool useOwnScale)
        {
            float pw = parent.W, ph = parent.H;
            float ax0 = parent.x0 + rt.anchorMin.x * pw, ax1 = parent.x0 + rt.anchorMax.x * pw;
            float ay0 = parent.y0 + rt.anchorMin.y * ph, ay1 = parent.y0 + rt.anchorMax.y * ph;
            float w = (ax1 - ax0) + rt.sizeDelta.x, h = (ay1 - ay0) + rt.sizeDelta.y;
            float px = ax0 + (ax1 - ax0) * rt.pivot.x + rt.anchoredPosition.x, py = ay0 + (ay1 - ay0) * rt.pivot.y + rt.anchoredPosition.y;
            float sx = useOwnScale ? Mathf.Abs(rt.localScale.x) : 1, sy = useOwnScale ? Mathf.Abs(rt.localScale.y) : 1;
            var r = new R();
            r.x0 = px - w * sx * rt.pivot.x; r.x1 = r.x0 + w * sx;
            r.y0 = py - h * sy * rt.pivot.y; r.y1 = r.y0 + h * sy;
            return r;
        }

        static float OverlapFraction(R a, R b)
        {
            float ix = Mathf.Min(a.x1, b.x1) - Mathf.Max(a.x0, b.x0), iy = Mathf.Min(a.y1, b.y1) - Mathf.Max(a.y0, b.y0);
            if (ix <= 0 || iy <= 0) return 0;
            float small = Mathf.Min(a.W * a.H, b.W * b.H); if (small <= 0) return 0;
            return ix * iy / small;
        }

        static bool HasLayoutController(Component c)
        {
            foreach (var m in c.GetComponents<Component>())
            {
                if (m == null) continue;
                var t = m.GetType();
                if (IsOrDerives(t, "LayoutGroup") || IsOrDerives(t, "ContentSizeFitter") || IsOrDerives(t, "AspectRatioFitter") || IsOrDerives(t, "ScrollRect")) return true;
            }
            return false;
        }

        static bool IsGraphic(Component c) { return IsOrDerives(c.GetType(), "Graphic"); }

        static float GraphicAlpha(Component c)
        {
            try { var p = c.GetType().GetProperty("color", BindingFlags.Public | BindingFlags.Instance); if (p != null && p.PropertyType == typeof(Color)) return ((Color)p.GetValue(c, null)).a; } catch { }
            return 1f;
        }

        // ---------------------------------------------------------------- helpers
        static bool IsOrDerives(Type t, string name) { for (; t != null; t = t.BaseType) if (t.Name == name) return true; return false; }

        static string Where(GameObject go)
        {
            var sb = new StringBuilder(go.name);
            for (var t = go.transform.parent; t != null; t = t.parent) sb.Insert(0, t.name + "/");
            string s = sb.ToString();
            if (!go.activeInHierarchy) s += " [inactive]";
            var pr = PrefabUtility.GetNearestPrefabInstanceRoot(go);
            if (pr != null) { var src = PrefabUtility.GetCorrespondingObjectFromSource(pr); if (src != null) s += " {prefab " + src.name + "}"; }
            return s;
        }

        static string SectionTitle(string s)
        {
            switch (s)
            {
                case "A": return "A. Missing Script";
                case "B": return "B. Null serialized object references (MonoBehaviours)";
                case "C": return "C. Sprite / texture / font null";
                case "D": return "D. Particle systems";
                case "E": return "E. Animator / Spine";
                case "F": { var sb = new StringBuilder("F. Canvas at "); for (int i = 0; i < Aspects.Length; i++) sb.Append(i > 0 ? " / " : "").Append((int)Aspects[i].x).Append('x').Append((int)Aspects[i].y); return sb.ToString(); }
                default: return "Checker notes";
            }
        }

        class Report
        {
            readonly Dictionary<string, List<string>> bySec = new Dictionary<string, List<string>>();
            readonly Dictionary<string, int> bySev = new Dictionary<string, int>();
            public int Total;
            public void Add(string sec, string sev, string where, string msg)
            {
                List<string> l; if (!bySec.TryGetValue(sec, out l)) { l = new List<string>(); bySec[sec] = l; }
                l.Add(sev + " | " + where + " | " + msg);
                int c; bySev.TryGetValue(sev, out c); bySev[sev] = c + 1; Total++;
            }
            public List<string> Rows(string sec) { List<string> l; if (!bySec.TryGetValue(sec, out l)) return new List<string>(); var cp = new List<string>(l); cp.Sort(StringComparer.Ordinal); return cp; }
            public int Count(string sev) { int c; bySev.TryGetValue(sev, out c); return c; }
        }
    }
}
