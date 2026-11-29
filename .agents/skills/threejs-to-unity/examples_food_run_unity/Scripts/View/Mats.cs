// Material factory (FoodRun/UnlitFog) + colour helpers + Billboard component + mesh helpers.
using UnityEngine;

namespace FoodRun
{
    public static class Mats
    {
        private static Shader _fog, _sky;
        public static Shader FogShader { get { if (_fog == null) _fog = Shader.Find("FoodRun/UnlitFog"); return _fog; } }
        public static Shader SkyShader { get { if (_sky == null) _sky = Shader.Find("FoodRun/SkyGradient"); return _sky; } }

        public static Color Hex(string hex, float a = 1f)
        {
            Color c; ColorUtility.TryParseHtmlString(hex, out c); c.a = a; return c;
        }

        // transparent (non-premultiplied alpha blend) or opaque unlit material with fog
        public static Material Make(Texture tex, Color color, bool transparent, int queue = -1, bool depthTest = true, bool depthWrite = false)
        {
            var m = new Material(FogShader);
            if (tex != null) m.mainTexture = tex;
            m.SetColor("_Color", color);
            if (transparent)
            {
                m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", depthWrite ? 1f : 0f);
                m.renderQueue = queue > 0 ? queue : 3000;
            }
            else
            {
                m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One);
                m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.Zero);
                m.SetFloat("_ZWrite", 1f);
                m.renderQueue = queue > 0 ? queue : 2000;
            }
            m.SetFloat("_ZTest", depthTest ? (float)UnityEngine.Rendering.CompareFunction.LessEqual : (float)UnityEngine.Rendering.CompareFunction.Always);
            return m;
        }

        public static Material Flat(string hex, float alpha = 1f)
        {
            var c = Hex(hex, alpha);
            return Make(null, c, alpha < 1f);
        }
    }

    // a sprite that always faces the camera exactly like THREE.Sprite (rotation = camera rotation, optional roll)
    [ExecuteAlways]
    public sealed class Billboard : MonoBehaviour
    {
        public static Transform Cam;
        public float Roll; // radians, in the screen plane
        private void LateUpdate()
        {
            if (Cam == null) return;
            transform.rotation = Cam.rotation * Quaternion.Euler(0, 0, Roll * Mathf.Rad2Deg);
        }
    }

    public static class MeshKit
    {
        // quad centred on the origin facing -Z (towards the gameplay camera), uv sub-rectangle selectable
        public static Mesh Quad(float w, float h, float u0 = 0f, float u1 = 1f)
        {
            var m = new Mesh { name = "FoodRunQuad" };
            float x = w / 2, y = h / 2;
            m.vertices = new[] { new Vector3(-x, -y, 0), new Vector3(x, -y, 0), new Vector3(x, y, 0), new Vector3(-x, y, 0) };
            m.uv = new[] { new Vector2(u0, 0), new Vector2(u1, 0), new Vector2(u1, 1), new Vector2(u0, 1) };
            m.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        public static Mesh Box(float w, float h, float d)
        {
            var src = Resources.GetBuiltinResource<Mesh>("Cube.fbx"); // shared built-in mesh: no temporary GameObject (a deferred Destroy would render for a frame)
            var m = new Mesh { name = "FoodRunBox" };
            var v = src.vertices; for (int i = 0; i < v.Length; i++) v[i] = new Vector3(v[i].x * w, v[i].y * h, v[i].z * d);
            m.vertices = v; m.uv = src.uv; m.triangles = src.triangles; m.normals = src.normals;
            var cols = new Color[v.Length]; for (int i = 0; i < cols.Length; i++) cols[i] = Color.white; m.colors = cols;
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
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            return r;
        }

        // flat quad lying on the road (texture top = forward / +z)
        public static readonly Quaternion Flat = Quaternion.Euler(90, 0, 0);
    }
}
