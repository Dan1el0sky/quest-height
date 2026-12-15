using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace QuestHeight
{
    // A batch of flat-coloured triangles rebuilt every frame. Everything on screen except text
    // is drawn through one of these, so the whole app uses a single tiny shader.
    public sealed class DynamicLayer
    {
        static Material _sharedMat;
        readonly GameObject _go;
        readonly Mesh _mesh;
        readonly List<Vector3> _v = new List<Vector3>(2048);
        readonly List<Color32> _c = new List<Color32>(2048);
        readonly List<int> _t = new List<int>(4096);
        Matrix4x4 _m = Matrix4x4.identity;
        bool _hasM;
        public float Alpha = 1f;

        public DynamicLayer(Transform parent, string name, int queueOffset)
        {
            if (_sharedMat == null)
            {
                var sh = Shader.Find("QuestHeight/VertexColor");
                _sharedMat = new Material(sh) { name = "QH Vertex Color" };
            }
            _go = new GameObject(name);
            _go.transform.SetParent(parent, false);
            var mf = _go.AddComponent<MeshFilter>();
            var mr = _go.AddComponent<MeshRenderer>();
            var mat = new Material(_sharedMat) { renderQueue = 3000 + queueOffset };
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            _mesh = new Mesh { name = name };
            _mesh.indexFormat = IndexFormat.UInt32;
            _mesh.MarkDynamic();
            mf.sharedMesh = _mesh;
        }

        public void SetActive(bool on) { _go.SetActive(on); }

        public void Begin() { _v.Clear(); _c.Clear(); _t.Clear(); _hasM = false; _m = Matrix4x4.identity; }

        // Everything drawn after this is in the local space of the given matrix.
        public void SetSpace(Matrix4x4 m) { _m = m; _hasM = true; }

        Vector3 P(Vector3 p) { return _hasM ? _m.MultiplyPoint3x4(p) : p; }

        public void End()
        {
            _mesh.Clear();
            if (_v.Count == 0) return;
            _mesh.SetVertices(_v);
            _mesh.SetColors(_c);
            _mesh.SetTriangles(_t, 0, false);
            _mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 200f);
        }

        int AddV(Vector3 p, Color c)
        {
            c.a *= Alpha;
            _v.Add(P(p)); _c.Add(c);
            return _v.Count - 1;
        }

        public void Tri(Vector3 a, Vector3 b, Vector3 c, Color col)
        {
            int i = AddV(a, col); AddV(b, col); AddV(c, col);
            _t.Add(i); _t.Add(i + 1); _t.Add(i + 2);
        }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color col)
        {
            int i = AddV(a, col); AddV(b, col); AddV(c, col); AddV(d, col);
            _t.Add(i); _t.Add(i + 1); _t.Add(i + 2);
            _t.Add(i); _t.Add(i + 2); _t.Add(i + 3);
        }

        // Axis-aligned rectangle in the local XY plane.
        public void Rect(Vector2 center, Vector2 size, Color col)
        {
            float x0 = center.x - size.x * 0.5f, x1 = center.x + size.x * 0.5f;
            float y0 = center.y - size.y * 0.5f, y1 = center.y + size.y * 0.5f;
            Quad(new Vector3(x0, y0), new Vector3(x1, y0), new Vector3(x1, y1), new Vector3(x0, y1), col);
        }

        // Rounded rectangle in the local XY plane, drawn as a fan from its centre.
        public void RoundRect(Vector2 center, Vector2 size, float radius, Color col, int seg = 6)
        {
            radius = Mathf.Min(radius, Mathf.Min(size.x, size.y) * 0.5f);
            var pts = new List<Vector3>(seg * 4 + 4);
            Vector2 h = size * 0.5f - Vector2.one * radius;
            for (int corner = 0; corner < 4; corner++)
            {
                float start = corner * 90f;
                Vector2 cc = new Vector2((corner == 0 || corner == 3) ? h.x : -h.x, (corner < 2) ? h.y : -h.y);
                for (int s = 0; s <= seg; s++)
                {
                    float a = (start + 90f * s / seg) * Mathf.Deg2Rad;
                    pts.Add(new Vector3(center.x + cc.x + Mathf.Cos(a) * radius, center.y + cc.y + Mathf.Sin(a) * radius, 0f));
                }
            }
            int ci = AddV(new Vector3(center.x, center.y, 0f), col);
            int first = _v.Count;
            for (int i = 0; i < pts.Count; i++) AddV(pts[i], col);
            for (int i = 0; i < pts.Count; i++)
            {
                _t.Add(ci); _t.Add(first + i); _t.Add(first + (i + 1) % pts.Count);
            }
        }

        // Thin line facing the viewer.
        public void Ribbon(Vector3 a, Vector3 b, float width, Color col, Vector3 eye)
        {
            Vector3 d = b - a;
            if (d.sqrMagnitude < 1e-10f) return;
            Vector3 mid = (a + b) * 0.5f;
            Vector3 side = Vector3.Cross(d, eye - mid);
            if (side.sqrMagnitude < 1e-12f) side = Vector3.Cross(d, Vector3.up);
            side = side.normalized * (width * 0.5f);
            Quad(a - side, a + side, b + side, b - side, col);
        }

        public void Dashed(Vector3 a, Vector3 b, float width, Color col, Vector3 eye, float dash, float gap)
        {
            Vector3 d = b - a;
            float len = d.magnitude;
            if (len < 1e-4f) return;
            Vector3 dir = d / len;
            for (float s = 0f; s < len; s += dash + gap)
                Ribbon(a + dir * s, a + dir * Mathf.Min(s + dash, len), width, col, eye);
        }

        // Filled disc. When P() is local, normal is local too.
        public void Disc(Vector3 center, Vector3 normal, float radius, Color col, int seg = 20)
        {
            Basis(normal, out Vector3 u, out Vector3 v);
            int ci = AddV(center, col);
            int first = _v.Count;
            for (int i = 0; i < seg; i++)
            {
                float a = Mathf.PI * 2f * i / seg;
                AddV(center + (u * Mathf.Cos(a) + v * Mathf.Sin(a)) * radius, col);
            }
            for (int i = 0; i < seg; i++) { _t.Add(ci); _t.Add(first + i); _t.Add(first + (i + 1) % seg); }
        }

        // Arc or full ring between two angles (degrees, 0 at 'up' direction, clockwise as seen from +normal side).
        public void Arc(Vector3 center, Vector3 normal, Vector3 up, float innerR, float outerR, float fromDeg, float toDeg, Color col, int segPer90 = 10)
        {
            Vector3 n = normal.normalized;
            Vector3 u = Vector3.ProjectOnPlane(up, n).normalized;
            if (u.sqrMagnitude < 0.5f) Basis(n, out u, out _);
            Vector3 v = Vector3.Cross(n, u);
            int seg = Mathf.Max(2, Mathf.CeilToInt(Mathf.Abs(toDeg - fromDeg) / 90f * segPer90));
            int prevIn = -1, prevOut = -1;
            for (int i = 0; i <= seg; i++)
            {
                float a = Mathf.Lerp(fromDeg, toDeg, (float)i / seg) * Mathf.Deg2Rad;
                Vector3 dir = u * Mathf.Cos(a) + v * Mathf.Sin(a);
                int io = AddV(center + dir * outerR, col);
                int ii = AddV(center + dir * innerR, col);
                if (prevIn >= 0)
                {
                    _t.Add(prevIn); _t.Add(prevOut); _t.Add(io);
                    _t.Add(prevIn); _t.Add(io); _t.Add(ii);
                }
                prevIn = ii; prevOut = io;
            }
        }

        static void Basis(Vector3 n, out Vector3 u, out Vector3 v)
        {
            n = n.normalized;
            Vector3 t = Mathf.Abs(n.y) < 0.9f ? Vector3.up : Vector3.right;
            u = Vector3.Cross(t, n).normalized;
            v = Vector3.Cross(n, u);
        }
    }

    // A piece of text in space. Uses the built-in dynamic font renderer, so no extra assets.
    public sealed class Label
    {
        static Font _regular, _medium, _mono;
        readonly GameObject _go;
        readonly TextMesh _tm;
        readonly MeshRenderer _mr;
        Color _color;

        public enum Face { Regular, Medium, Mono }

        public Label(Transform parent, string name, float emMeters, Face face, TextAnchor anchor, int queueOffset = 20)
        {
            if (_regular == null) _regular = Resources.Load<Font>("Fonts/Geist-Regular");
            if (_medium == null) _medium = Resources.Load<Font>("Fonts/Geist-Medium");
            if (_mono == null) _mono = Resources.Load<Font>("Fonts/GeistMono-Regular");
            Font f = face == Face.Medium ? _medium : face == Face.Mono ? _mono : _regular;
            if (f == null) Debug.LogError("QuestHeight: font missing in Resources/Fonts");

            _go = new GameObject(name);
            _go.transform.SetParent(parent, false);
            _tm = _go.AddComponent<TextMesh>();
            _mr = _go.GetComponent<MeshRenderer>();
            _tm.font = f;
            _tm.fontSize = 96;
            _tm.characterSize = emMeters / (96f * 0.1f);
            _tm.anchor = anchor;
            _tm.alignment = (anchor == TextAnchor.UpperRight || anchor == TextAnchor.MiddleRight || anchor == TextAnchor.LowerRight)
                ? TextAlignment.Right
                : (anchor == TextAnchor.UpperCenter || anchor == TextAnchor.MiddleCenter || anchor == TextAnchor.LowerCenter)
                    ? TextAlignment.Center : TextAlignment.Left;
            _tm.richText = false;
            _tm.lineSpacing = 1.12f;
            _mr.sharedMaterial = f.material;
            _mr.sharedMaterial.renderQueue = 3000 + queueOffset;
            _mr.shadowCastingMode = ShadowCastingMode.Off;
            _mr.receiveShadows = false;
        }

        public Transform Transform { get { return _go.transform; } }
        public void SetText(string s) { if (_tm.text != s) _tm.text = s; }
        public void SetColor(Color c) { _color = c; _tm.color = c; }
        public void SetAlpha(float a) { var c = _color; c.a *= a; _tm.color = c; }
        public void SetActive(bool on) { if (_go.activeSelf != on) _go.SetActive(on); }
        public float Width { get { return _mr.bounds.size.x; } }
        public void Place(Vector3 pos, Quaternion rot) { _go.transform.SetPositionAndRotation(pos, rot); }
        public void PlaceLocal(Vector3 pos) { _go.transform.localPosition = pos; _go.transform.localRotation = Quaternion.identity; }
    }
}
