// Material factory (StoneGrass/Basic, StoneGrass/Instanced), colour helpers and procedural mesh helpers.
using UnityEngine;
using UnityEngine.Rendering;

namespace StoneGrass
{
    public static class Mats
    {
        public const int VcNone = 0, VcLinear = 1, VcSrgb = 2;
        private static Shader _basic, _inst;
        public static Shader BasicShader { get { if (_basic == null) _basic = Shader.Find("StoneGrass/Basic"); return _basic; } }
        public static Shader InstancedShader { get { if (_inst == null) _inst = Shader.Find("StoneGrass/Instanced"); return _inst; } }

        // sRGB hex -> Color holding the sRGB value (the shader decodes it; the project runs in Gamma like the web build)
        public static Color Hex(string hex, float a = 1f)
        {
            Color c; ColorUtility.TryParseHtmlString(hex, out c); c.a = a; return c;
        }

        // lit = MeshLambertMaterial look, unlit = MeshBasicMaterial. vc: vertex colour mode (see StoneGrass.hlsl).
        public static Material Make(Shader sh, Color srgb, Texture tex = null, bool lit = false, int vc = VcNone, bool transparent = false, bool depthWrite = true, bool doubleSided = false)
        {
            var m = new Material(sh) { name = "StoneGrass" };
            if (tex != null) { m.mainTexture = tex; m.SetFloat("_UseTex", 1f); }
            m.SetColor("_Color", srgb);
            m.SetFloat("_Lit", lit ? 1f : 0f); m.SetFloat("_VCMode", vc);
            m.SetFloat("_SrcBlend", transparent ? (float)BlendMode.SrcAlpha : (float)BlendMode.One);
            m.SetFloat("_DstBlend", transparent ? (float)BlendMode.OneMinusSrcAlpha : (float)BlendMode.Zero);
            m.SetFloat("_ZWrite", depthWrite ? 1f : 0f);
            m.SetFloat("_ZTest", (float)CompareFunction.LessEqual);
            m.SetFloat("_Cull", doubleSided ? 0f : 2f);
            m.renderQueue = transparent ? 3000 : 2000;
            return m;
        }
        public static Material Basic(Color srgb, Texture tex = null, bool lit = false, int vc = VcNone, bool transparent = false, bool depthWrite = true, bool doubleSided = false)
        { return Make(BasicShader, srgb, tex, lit, vc, transparent, depthWrite, doubleSided); }
    }

    public static class MeshKit
    {
        // quad lying on the ground (normal up), u -> +x, v -> +z (three.js PlaneGeometry rotated -90 degrees about x)
        public static Mesh FlatQuad(float w, float d, float uvRepeat = 1f)
        {
            var m = new Mesh { name = "StoneGrassFlat" };
            float x = w / 2, z = d / 2;
            m.vertices = new[] { new Vector3(-x, 0, -z), new Vector3(x, 0, -z), new Vector3(x, 0, z), new Vector3(-x, 0, z) };
            m.uv = new[] { new Vector2(0, 0), new Vector2(uvRepeat, 0), new Vector2(uvRepeat, uvRepeat), new Vector2(0, uvRepeat) };
            m.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            m.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.RecalculateBounds();
            return m;
        }

        // upright quad in the XY plane facing -z (the side the gameplay camera sees), u -> +x, v -> +y
        public static Mesh Quad(float w, float h)
        {
            var m = new Mesh { name = "StoneGrassQuad" };
            float x = w / 2, y = h / 2;
            m.vertices = new[] { new Vector3(-x, -y, 0), new Vector3(x, -y, 0), new Vector3(x, y, 0), new Vector3(-x, y, 0) };
            m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            m.normals = new[] { -Vector3.forward, -Vector3.forward, -Vector3.forward, -Vector3.forward };
            m.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.RecalculateBounds();
            return m;
        }

        public static Mesh Box(float w, float h, float d)
        {
            var src = Resources.GetBuiltinResource<Mesh>("Cube.fbx"); // shared built-in mesh: no temporary GameObject
            var m = new Mesh { name = "StoneGrassBox" };
            var v = src.vertices; for (int i = 0; i < v.Length; i++) v[i] = new Vector3(v[i].x * w, v[i].y * h, v[i].z * d);
            m.vertices = v; m.uv = src.uv; m.triangles = src.triangles; m.normals = src.normals;
            var cols = new Color[v.Length]; for (int i = 0; i < cols.Length; i++) cols[i] = Color.white; m.colors = cols;
            m.RecalculateBounds();
            return m;
        }

        // THREE.CylinderGeometry(r, r, h, 6): smooth side normals, flat caps, centred on the origin
        public static Mesh Hexagon(float r, float h)
        {
            const int N = 6;
            var v = new System.Collections.Generic.List<Vector3>(); var n = new System.Collections.Generic.List<Vector3>();
            var uv = new System.Collections.Generic.List<Vector2>(); var t = new System.Collections.Generic.List<int>();
            for (int i = 0; i <= N; i++)
            {
                float a = i * Mathf.PI * 2 / N, sx = Mathf.Sin(a), cz = Mathf.Cos(a);
                v.Add(new Vector3(r * sx, h / 2, r * cz)); v.Add(new Vector3(r * sx, -h / 2, r * cz));
                n.Add(new Vector3(sx, 0, cz)); n.Add(new Vector3(sx, 0, cz)); uv.Add(new Vector2((float)i / N, 1)); uv.Add(new Vector2((float)i / N, 0));
            }
            for (int i = 0; i < N; i++) { int a = i * 2, b = a + 1, c = a + 2, d = a + 3; t.Add(a); t.Add(c); t.Add(b); t.Add(b); t.Add(c); t.Add(d); }
            for (int cap = 0; cap < 2; cap++)
            {
                float y = cap == 0 ? h / 2 : -h / 2; int ci = v.Count; Vector3 nn = cap == 0 ? Vector3.up : Vector3.down;
                v.Add(new Vector3(0, y, 0)); n.Add(nn); uv.Add(new Vector2(0.5f, 0.5f));
                for (int i = 0; i < N; i++) { float a = i * Mathf.PI * 2 / N; v.Add(new Vector3(r * Mathf.Sin(a), y, r * Mathf.Cos(a))); n.Add(nn); uv.Add(new Vector2(0.5f, 0.5f)); }
                for (int i = 0; i < N; i++) { int p = ci + 1 + i, q = ci + 1 + (i + 1) % N; if (cap == 0) { t.Add(ci); t.Add(q); t.Add(p); } else { t.Add(ci); t.Add(p); t.Add(q); } }
            }
            var m = new Mesh { name = "StoneGrassHex" };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            var cols = new Color[v.Count]; for (int i = 0; i < cols.Length; i++) cols[i] = Color.white; m.colors = cols;
            m.RecalculateBounds();
            return m;
        }

        public static MeshRenderer Add(Transform parent, string name, Mesh mesh, Material mat, Vector3 pos, Quaternion rot)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos; go.transform.localRotation = rot;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            return r;
        }
    }
}
