// CrowdView: renders the crowd (up to 2000+ units) as ONE dynamic mesh of camera-facing quads + count badge + ground shadow.
// Port of src/view/CrowdView.js (InstancedMesh there). Quads are rewritten back-to-front every frame (painter's order) so alpha
// blending stays correct without a GameObject per unit. Per-vertex colour carries the alpha, uv2.x the "wash to white" of newborns.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FoodRun
{
    public sealed class CrowdView
    {
        private const int Capacity = 3400; // alive units (<= 2000) + ghosts of units that just died

        private struct Item { public float X, Y, Z, W, H, A, Wash, Key; }
        private sealed class Pose { public float X, Y, Z, W, H; }
        private struct Ghost { public float X, Y, Z, W, H, T; public bool Fall; }

        private readonly Transform _root; private readonly Labels _labels; private readonly GameController _game; private readonly Camera _cam;
        private readonly Dictionary<int, Pose> _lastPose = new Dictionary<int, Pose>();
        private readonly Stack<Pose> _posePool = new Stack<Pose>(); // poses are recycled: no allocation when units come and go
        private readonly Labels.LiveBadge _live; private int _badgeCount = -1;
        private readonly List<Ghost> _ghosts = new List<Ghost>();
        private readonly Dictionary<int, float> _spawn = new Dictionary<int, float>();
        private readonly float _aspect;
        private readonly SpriteRenderer _badge; private string _badgeText = ""; private Vector3 _badgeBase = Vector3.zero; private float _badgePunch = 9f;
        private readonly Transform _shadow;
        private float _squash = 1f; private bool _squashing; private bool _hidden; private float _fade = 1f;

        // dynamic quad mesh
        private readonly Mesh _mesh;
        private readonly Vector3[] _verts = new Vector3[Capacity * 4];
        private readonly Vector2[] _uvs = new Vector2[Capacity * 4];
        private readonly Vector2[] _uv2 = new Vector2[Capacity * 4];
        private readonly Color32[] _cols = new Color32[Capacity * 4];
        private readonly Item[] _items = new Item[Capacity];
        private readonly float[] _keys = new float[Capacity];
        private readonly int[] _order = new int[Capacity];
        private readonly Vector2 _uvMin, _uvMax;

        public CrowdView(Transform parent, FoodRunAssets assets, Labels labels, GameController game, GameEvents ev)
        {
            _root = new GameObject("Crowd").transform; _root.SetParent(parent, false);
            _labels = labels; _game = game; _cam = Billboard.Cam != null ? Billboard.Cam.GetComponent<Camera>() : Camera.main;
            var burger = assets.Get(GameConfig.SprBurger); var tex = burger.texture;
            _aspect = (float)tex.width / tex.height;
            var r = burger.rect;
            _uvMin = new Vector2(r.xMin / tex.width, r.yMin / tex.height); _uvMax = new Vector2(r.xMax / tex.width, r.yMax / tex.height);

            _mesh = new Mesh { name = "CrowdQuads" };
            _mesh.indexFormat = IndexFormat.UInt32;
            _mesh.MarkDynamic();
            var tris = new int[Capacity * 6];
            for (int i = 0; i < Capacity; i++) { int v = i * 4, t = i * 6; tris[t] = v; tris[t + 1] = v + 2; tris[t + 2] = v + 1; tris[t + 3] = v; tris[t + 4] = v + 3; tris[t + 5] = v + 2; }
            _mesh.vertices = _verts; _mesh.uv = _uvs; _mesh.uv2 = _uv2; _mesh.colors32 = _cols; _mesh.triangles = tris;
            _mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);
            var mat = Mats.Make(tex, Color.white, true); mat.SetFloat("_UseWash", 1f); // newborn units wash out to white (uv2.x)
            var mr = MeshKit.Add(_root, "CrowdMesh", _mesh, mat, Vector3.zero, Quaternion.identity);
            mr.GetComponent<MeshFilter>().sharedMesh = _mesh;
            _mesh.SetSubMesh(0, new SubMeshDescriptor(0, 0), MeshUpdateFlags.DontRecalculateBounds);

            var badgeMat = Mats.Make(null, Color.white, true, 3100, false); // drawn on top, no depth test (renderOrder 10)
            _live = labels.MakeLiveBadge(GameConfig.Navy);
            _badge = labels.MakeSprite(_root, "CountBadge", _live.Set("1"), 0.6f, badgeMat);

            var glow = assets.Get(GameConfig.SprGlow).texture;
            _shadow = MeshKit.Add(_root, "Shadow", MeshKit.Quad(1, 1), Mats.Make(glow, new Color(0, 0, 0, 0.4f), true), Vector3.zero, MeshKit.Flat).transform;

            ev.GateApplied += OnGate;
            ev.UnitKilled += (id, cause) => Kill(id, cause);
            ev.CrowdSquash += () => { _squashing = true; _squash = 0f; };
            ev.WinCoin += c => { _hidden = true; };
            ev.Reset += OnReset;
        }

        // newborns start from the centre; those whose slot is further out pop in slightly later => a ripple spreading outwards
        private void OnGate(GateAppliedArgs e)
        {
            // the newborns are the last units of the crowd, in id order (Crowd.Add appends, Remove keeps the order)
            var units = _game.Crowd.Units; int nNew = e.Ids.Length, start = Math.Max(0, units.Count - nNew);
            double maxR = 1e-6;
            for (int k = start; k < units.Count; k++) { var u = units[k]; maxR = Math.Max(maxR, Math.Sqrt(u.Tx * u.Tx + u.Tz * u.Tz)); }
            for (int k = 0; k < nNew; k++)
            {
                int idx = start + k - (nNew - (units.Count - start)); // aligns the id list with the tail when the cap trimmed it
                Unit u = idx >= 0 && idx < units.Count && units[idx].Id == e.Ids[k] ? units[idx] : null;
                _spawn[e.Ids[k]] = u != null ? (float)(-GameConfig.JuiceRipple * (Math.Sqrt(u.Tx * u.Tx + u.Tz * u.Tz) / maxR)) : 0f;
            }
            _badgePunch = 0f;
        }

        private void OnReset()
        {
            _ghosts.Clear(); _spawn.Clear();
            foreach (var p in _lastPose.Values) _posePool.Push(p);
            _lastPose.Clear();
            _hidden = false; _squash = 1f; _squashing = false; _badgePunch = 9f;
        }

        private void Kill(int id, string cause)
        {
            Pose p; if (!_lastPose.TryGetValue(id, out p)) return;
            _lastPose.Remove(id);
            if (_ghosts.Count < 1200) _ghosts.Add(new Ghost { X = p.X, Y = p.Y, Z = p.Z, W = p.W, H = p.H, T = 0, Fall = cause == "fall" });
            _posePool.Push(p);
            _spawn.Remove(id);
        }

        public void Tick(float dt)
        {
            var g = _game; var crowd = g.Crowd; float size = (float)crowd.UnitSize();
            // FX-10 squash curve: 0.25 -> 1 over 0.6 s (ease-out back)
            float sq = 1f;
            if (_squashing)
            {
                _squash = Mathf.Min(1f, _squash + dt / 0.6f);
                float t = _squash; sq = 0.25f + 0.75f * (1f - Mathf.Pow(1f - t, 3f)) + Mathf.Sin(t * Mathf.PI) * 0.06f;
                if (_squash >= 1f) _squashing = false;
            }
            _fade += ((_hidden ? 0f : 1f) - _fade) * Mathf.Min(1f, dt * 10f);
            if (_hidden && _fade < 0.002f) _fade = 0f;
            var level = g.Level;
            var cam = _cam != null ? _cam.transform.position : Vector3.zero;
            int n = 0; float sumX = 0f, sumZ = 0f; // centroid of the pack: shadow and badge follow it when the crowd is squeezed against a wall

            if (_fade > 0f)
            {
                float fadeT = (float)GameConfig.SpawnFade, c1 = (float)GameConfig.JuicePopOvershoot, c3 = c1 + 1f;
                foreach (var u in crowd.Units)
                {
                    if (n >= Capacity) break;
                    float wx = (float)(g.X + u.Ox * sq), wz = (float)(g.Z + u.Oz);
                    float y = (float)level.HeightAt(wz);
                    float sx = 1f, sy = 1f, lift = 0f;
                    if (u.Air != null)
                    {
                        var gp = level.FindGap(u.Air);
                        if (gp != null)
                        {
                            // one rainbow arc for the whole crowd: height depends on the crowd's z, not on each unit's own z
                            var js = level.GetJumpState(gp, g.Z); lift = (float)js.Offset;
                            // squash sliding up the ramp, stretch on take-off, squash again on landing
                            if (js.Phase == "ramp") { sx = 1.08f; sy = 0.9f; } else if (js.Phase == "launch") { sx = 0.93f; sy = 1.14f; } else if (js.Phase == "land") { sx = 1.1f; sy = 0.9f; }
                        }
                    }
                    y += lift; // identical for every unit: the whole pack moves along one arc
                    float a = 1f, k = 1f, ek = 1f, st;
                    if (_spawn.TryGetValue(u.Id, out st))
                    {
                        float t = st + dt; k = Mathf.Clamp01(t / fadeT);
                        if (t >= fadeT) _spawn.Remove(u.Id); else _spawn[u.Id] = t;
                        a = k;
                        float x = k - 1f; ek = 1f + c3 * x * x * x + c1 * x * x; // easeOutBack: pops a little past 1, then settles
                    }
                    float pop = 0.35f + 0.65f * ek; // newborn pops up while it spills out
                    sumX += (float)(u.Ox * sq); sumZ += (float)u.Oz;
                    ref Item it = ref _items[n];
                    it.X = wx; it.Y = y; it.Z = wz; it.W = size * _aspect * sq * pop * sx; it.H = size * pop * sy;
                    it.Wash = 0.9f * (1f - k); // newborns are washed out towards white (video: pale, glowing), not cyan
                    it.A = a * _fade;
                    float dx = wx - cam.x, dy = y - cam.y, dz = wz - cam.z; it.Key = dx * dx + dy * dy + dz * dz;
                    Pose pp; if (!_lastPose.TryGetValue(u.Id, out pp)) { pp = _posePool.Count > 0 ? _posePool.Pop() : new Pose(); _lastPose[u.Id] = pp; }
                    pp.X = wx; pp.Y = y; pp.Z = wz; pp.W = it.W; pp.H = it.H;
                    n++;
                }
            }
            for (int i = _ghosts.Count - 1; i >= 0; i--)
            {
                var gh = _ghosts[i]; gh.T += dt; _ghosts[i] = gh;
                float life = gh.Fall ? 0.55f : 0.12f, k = 1f - gh.T / life;
                if (k <= 0f) { int last = _ghosts.Count - 1; _ghosts[i] = _ghosts[last]; _ghosts.RemoveAt(last); continue; } // order does not matter: items are depth-sorted every frame
                if (n >= Capacity || _fade <= 0f) continue;
                float y = gh.Y, sc;
                if (gh.Fall) { y = gh.Y - 4.5f * gh.T; sc = Mathf.Pow(0.985f, gh.T * 60f); } else sc = 0.35f + 0.65f * k;
                ref Item it = ref _items[n++];
                it.X = gh.X; it.Y = y; it.Z = gh.Z; it.W = gh.W * sc; it.H = gh.H * sc; it.Wash = 0f; it.A = k * _fade;
                float dx = gh.X - cam.x, dy = y - cam.y, dz = gh.Z - cam.z; it.Key = dx * dx + dy * dy + dz * dz;
            }

            // back-to-front (painter's order): farthest first
            for (int i = 0; i < n; i++) { _keys[i] = -_items[i].Key; _order[i] = i; }
            Array.Sort(_keys, _order, 0, n);
            Quaternion rot = _cam != null ? _cam.transform.rotation : Quaternion.identity;
            Vector3 right = rot * Vector3.right, up = rot * Vector3.up;
            for (int i = 0; i < n; i++)
            {
                var it = _items[_order[i]]; int v = i * 4;
                Vector3 p = new Vector3(it.X, it.Y, it.Z), rw = right * (it.W * 0.5f), uh = up * it.H;
                _verts[v] = p - rw; _verts[v + 1] = p + rw; _verts[v + 2] = p + rw + uh; _verts[v + 3] = p - rw + uh;
                _uvs[v] = new Vector2(_uvMin.x, _uvMin.y); _uvs[v + 1] = new Vector2(_uvMax.x, _uvMin.y);
                _uvs[v + 2] = new Vector2(_uvMax.x, _uvMax.y); _uvs[v + 3] = new Vector2(_uvMin.x, _uvMax.y);
                var w = new Vector2(it.Wash, 0f); _uv2[v] = _uv2[v + 1] = _uv2[v + 2] = _uv2[v + 3] = w;
                byte ab = (byte)Mathf.Clamp(Mathf.RoundToInt(it.A * 255f), 0, 255);
                var c = new Color32(255, 255, 255, ab); _cols[v] = _cols[v + 1] = _cols[v + 2] = _cols[v + 3] = c;
            }
            const MeshUpdateFlags F = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontNotifyMeshUsers;
            // full-size upload keeps the vertex count equal to what the (fixed) index buffer references; only n quads are drawn (submesh range below)
            _mesh.SetVertices(_verts, 0, _verts.Length, F); _mesh.SetUVs(0, _uvs, 0, _uvs.Length, F); _mesh.SetUVs(1, _uv2, 0, _uv2.Length, F); _mesh.SetColors(_cols, 0, _cols.Length, F);
            _mesh.SetSubMesh(0, new SubMeshDescriptor(0, n * 6), F);

            // badge + shadow
            int cnt = crowd.Count; float fr = cnt > 0 ? (float)crowd.FormationRadius() : 0f;
            float cx = cnt > 0 ? sumX / cnt : 0f, cz = cnt > 0 ? sumZ / cnt : 0f, maxFront = 0f;
            for (int i = 0; i < crowd.Units.Count; i++) if (crowd.Units[i].Oz > maxFront) maxFront = (float)crowd.Units[i].Oz;
            _badge.gameObject.SetActive(cnt > 0 && !_hidden && g.State != "Win");
            if (cnt > 0)
            {
                if (cnt != _badgeCount) { _badgeCount = cnt; _labels.SetEntry(_badge, _live.Set(cnt.ToString()), 0.62f); _badgeBase = _badge.transform.localScale; } // redrawn in place, no new texture
                if (_badgeBase == Vector3.zero) _badgeBase = _badge.transform.localScale;
                // punch: the number pops bigger for a moment when it changes
                float bp = 1f;
                if (_badgePunch < GameConfig.JuiceBadgePunchTime) { _badgePunch += dt; bp = 1f + (float)GameConfig.JuiceBadgePunch * Mathf.Sin(Mathf.PI * Mathf.Min(1f, _badgePunch / (float)GameConfig.JuiceBadgePunchTime)); }
                _badge.transform.localScale = new Vector3(_badgeBase.x * bp, _badgeBase.y * bp, 1f);
                _badge.transform.position = new Vector3((float)g.X + cx, (float)level.HeightAt(g.Z) + size * 1.05f + 0.55f, (float)g.Z + Mathf.Max(fr * 0.55f, maxFront + size * 0.2f)); // on top of the crowd (behind its centre)
            }
            bool overGap = false;
            foreach (var gp in level.Gaps) if (g.Z > gp.ZStart - 1 && g.Z < gp.ZEnd + 1) overGap = true;
            _shadow.gameObject.SetActive(cnt > 0 && !_hidden && !overGap);
            float sw = (fr * 2 + size) * sq * 1.15f;
            _shadow.localScale = new Vector3(sw, sw * 0.8f, 1f);
            _shadow.position = new Vector3((float)g.X + cx, (float)level.HeightAt(g.Z) + 0.02f, (float)g.Z + cz);
        }
    }
}
