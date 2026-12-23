using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MissileCircus
{
    /// Surface families understood by Shaders/Hull.shader. Stored in uv1.x.
    public enum Part { Hull = 0, Accent = 1, Dark = 2, Metal = 3, Glass = 4, Nozzle = 5, Glow = 6, Intake = 7, Stripe = 8 }

    /// Accumulates parametric patches. Every vertex carries metres-per-uv coordinates, so panel lines keep one real width everywhere.
    public sealed class MeshBuilder
    {
        public readonly List<Vector3> v = new(), n = new(); public readonly List<Vector2> uv = new(), id = new(); public readonly List<int> tri = new(); public Matrix4x4 m = Matrix4x4.identity; public float glow = 1;
        int Add(Vector3 p, Vector3 q, Vector2 t, Part part) { v.Add(m.MultiplyPoint3x4(p)); n.Add(m.MultiplyVector(q).normalized); uv.Add(t); id.Add(new Vector2((float)part, glow)); return v.Count - 1; }

        /// Grid of points with analytic-quality normals from central differences. Orientation is resolved against `outward`.
        public void Patch(Vector3[,] p, Part part, bool closeU = false, float vScale = 1, Func<int, int, Part> pick = null, bool flip = false, float uOffset = 0)
        {
            int A = p.GetLength(0), B = p.GetLength(1); var q = new Vector3[A, B]; var t = new Vector2[A, B];
            // Seams follow frames and stringers: x is the share of the girth at the widest section, y the mean length up to this section. Both in metres.
            float girth = 0; int wide = 0; for (int i = 0; i < A; i++) { float l = 0; for (int j = 1; j < B; j++) l += (p[i, j] - p[i, j - 1]).magnitude; if (l > girth) { girth = l; wide = i; } }
            var share = new float[B]; for (int j = 1; j < B; j++) share[j] = share[j - 1] + (p[wide, j] - p[wide, j - 1]).magnitude; float run = 0;
            for (int i = 0; i < A; i++) { if (i > 0) { float l = 0; for (int j = 0; j < B; j++) l += (p[i, j] - p[i - 1, j]).magnitude; run += l / B; } for (int j = 0; j < B; j++) t[i, j] = new Vector2(share[j], run * vScale + uOffset); }
            for (int i = 0; i < A; i++) for (int j = 0; j < B; j++)
            {
                Vector3 di = p[Mathf.Min(i + 1, A - 1), j] - p[Mathf.Max(i - 1, 0), j]; int a = closeU ? (j - 1 + B - 1) % (B - 1) : Mathf.Max(j - 1, 0), b = closeU ? (j + 1) % (B - 1) : Mathf.Min(j + 1, B - 1); Vector3 dj = p[i, b] - p[i, a];
                var c = Vector3.Cross(di, dj); if (c.sqrMagnitude < 1e-14f) { int i2 = i < A / 2 ? Mathf.Min(i + 1, A - 1) : Mathf.Max(i - 1, 0); c = Vector3.Cross(p[Mathf.Min(i2 + 1, A - 1), j] - p[Mathf.Max(i2 - 1, 0), j], p[i2, b] - p[i2, a]); } q[i, j] = c.sqrMagnitude > 1e-20f ? c / c.magnitude /* Vector3.normalized gives zero below 1e-5 */ * (flip ? -1 : 1) : Vector3.up;
            }
            if (pick == null) { int s = v.Count; for (int i = 0; i < A; i++) for (int j = 0; j < B; j++) Add(p[i, j], q[i, j], t[i, j], part); for (int i = 0; i < A - 1; i++) for (int j = 0; j < B - 1; j++) Quad(s + i * B + j, s + (i + 1) * B + j, s + (i + 1) * B + j + 1, s + i * B + j + 1, flip); }
            else for (int i = 0; i < A - 1; i++) for (int j = 0; j < B - 1; j++) { var k = pick(i, j); if ((int)k < 0) continue; int a = Add(p[i, j], q[i, j], t[i, j], k), b = Add(p[i + 1, j], q[i + 1, j], t[i + 1, j], k), c = Add(p[i + 1, j + 1], q[i + 1, j + 1], t[i + 1, j + 1], k), d = Add(p[i, j + 1], q[i, j + 1], t[i, j + 1], k); Quad(a, b, c, d, flip); }
        }
        void Quad(int a, int b, int c, int d, bool flip) { Tri(a, b, c, flip); Tri(a, c, d, flip); }
        void Tri(int a, int b, int c, bool flip) { if (Vector3.Cross(v[b] - v[a], v[c] - v[a]).sqrMagnitude < 1e-14f) return; if (m.determinant < 0) flip = !flip; tri.Add(a); tri.Add(flip ? c : b); tri.Add(flip ? b : c); }

        /// Superellipse section. e: 2 = ellipse, <2 diamond (chines), >2 boxy. Upper and lower halves may differ.
        public struct Ring { public float z, w, hu, hd, y, eu, ed, x; public Ring(float z, float w, float hu, float hd, float y = 0, float eu = 2, float ed = 2, float x = 0) { this.z = z; this.w = w; this.hu = hu; this.hd = hd; this.y = y; this.eu = eu; this.ed = ed; this.x = x; } }
        static float CR(float a, float b, float c, float d, float x) => b + .5f * x * (c - a + x * (2 * a - 5 * b + 4 * c - d + x * (3 * (b - c) + d - a)));
        static Ring[] Ascending(Ring[] r) { if (r[0].z <= r[^1].z) return r; var q = (Ring[])r.Clone(); Array.Reverse(q); return q; }
        public static Ring Sample(Ring[] r, float z)
        {
            r = Ascending(r);             int i = 0; while (i < r.Length - 2 && z > r[i + 1].z) i++; float x = Mathf.Clamp01((z - r[i].z) / (r[i + 1].z - r[i].z)); Ring a = r[Mathf.Max(i - 1, 0)], b = r[i], c = r[i + 1], d = r[Mathf.Min(i + 2, r.Length - 1)]; float h = c.z - b.z;
            float H(float p, float q, float s, float t) { float m0 = i > 0 ? (s - p) / (c.z - a.z) * h : s - q, m1 = i < r.Length - 2 ? (t - q) / (d.z - b.z) * h : s - q; if ((s - q) * m0 <= 0) m0 = 0; if ((s - q) * m1 <= 0) m1 = 0; float x2 = x * x, x3 = x2 * x; return (2 * x3 - 3 * x2 + 1) * q + (x3 - 2 * x2 + x) * m0 + (3 * x2 - 2 * x3) * s + (x3 - x2) * m1; }
            return new Ring(z, Mathf.Max(0, H(a.w, b.w, c.w, d.w)), Mathf.Max(0, H(a.hu, b.hu, c.hu, d.hu)), Mathf.Max(0, H(a.hd, b.hd, c.hd, d.hd)), H(a.y, b.y, c.y, d.y), H(a.eu, b.eu, c.eu, d.eu), H(a.ed, b.ed, c.ed, d.ed), H(a.x, b.x, c.x, d.x));
        }
        public static Vector3 OnRing(in Ring r, float a) { float c = Mathf.Cos(a), s = Mathf.Sin(a); float e = 2 / (s >= 0 ? r.eu : r.ed); float x = Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), e), y = Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), e); return new Vector3(r.x + r.w * x, r.y + (s >= 0 ? r.hu : r.hd) * y, r.z); }

        public void Loft(Ring[] r, int along, int around, Part part, Func<float, float, Part> pick = null, bool inside = false, float z0 = float.NaN, float z1 = float.NaN)
        {
            r = Ascending(r); float a = float.IsNaN(z0) ? r[0].z : z0, b = float.IsNaN(z1) ? r[^1].z : z1; var p = new Vector3[along + 1, around + 1];
            for (int i = 0; i <= along; i++) { var s = Sample(r, Mathf.Lerp(a, b, i / (float)along)); for (int j = 0; j <= around; j++) p[i, j] = OnRing(s, j / (float)around * Mathf.PI * 2); }
            Patch(p, part, true, 1, pick == null ? null : (i, j) => pick(Mathf.Lerp(a, b, (i + .5f) / along), (j + .5f) / around * Mathf.PI * 2), !inside);
        }
        /// Flat cap facing +z or -z.
        public void Cap(in Ring r, int around, Part part, bool front) { var p = new Vector3[2, around + 1]; for (int j = 0; j <= around; j++) { p[0, j] = new Vector3(r.x, r.y, r.z); p[1, j] = OnRing(r, j / (float)around * Mathf.PI * 2); } Patch(p, part, true, 1, null, !front); }

        public struct Foil { public Vector3 le; public float chord, thick, twist; public Vector3 up; public Foil(Vector3 le, float chord, float thick, Vector3 up, float twist = 0) { this.le = le; this.chord = chord; this.thick = thick; this.up = up; this.twist = twist; } }
        static float Naca(float x, float t) => 5 * t * (.2969f * Mathf.Sqrt(x) - .1260f * x - .3516f * x * x + .2843f * x * x * x - .1036f * x * x * x * x);
        /// Lifting surface through foils (root to tip); -z is aft. Includes a rounded tip and splits colour bands through pick(span, chord).
        public void Wing(Foil[] f, int span, int chord, Part part, Func<float, float, Part> pick = null)
        {
            int B = chord * 2; var p = new Vector3[span + 4, B + 1]; float S = f.Length - 1;
            for (int i = 0; i < span + 4; i++)
            {
                float u = Mathf.Min(i / (float)span, 1) * S; int k = Mathf.Min((int)u, f.Length - 2); float x = u - k; var a = f[k]; var b = f[k + 1]; Vector3 le = Vector3.Lerp(a.le, b.le, x), up = Vector3.Slerp(a.up, b.up, x).normalized; float ch = Mathf.Lerp(a.chord, b.chord, x), th = Mathf.Lerp(a.thick, b.thick, x), tw = Mathf.Lerp(a.twist, b.twist, x); Vector3 axis = (b.le - a.le); axis.z = 0; axis = axis.sqrMagnitude > 1e-6f ? axis.normalized : Vector3.right;
                float round = 1; if (i > span) { float q = (i - span) / 3f; round = Mathf.Sqrt(Mathf.Max(0, 1 - q * q)); le += axis * (q * th * ch * .5f); }
                for (int j = 0; j <= B; j++) { float s = j / (float)B * 2 - 1, c = Mathf.Abs(s); c = 1 - Mathf.Cos(c * Mathf.PI * .5f); c = Mathf.Clamp01(c); float y = Naca(c, th) * ch * (s < 0 ? -1 : 1) * round; var o = Quaternion.AngleAxis(tw, Vector3.right) * new Vector3(0, 0, -c * ch); p[i, j] = le + o + up * y; }
            }
            Patch(p, part, false, 1, pick == null ? null : (i, j) => pick(Mathf.Min((i + .5f) / span, 1), 1 - Mathf.Cos(Mathf.Abs((j + .5f) / B * 2 - 1) * Mathf.PI * .5f)), Vector3.Dot(Vector3.Cross(p[1, B] - p[0, B], p[0, B * 3 / 4] - p[0, B / 2 + 1]), f[0].up) < 0);
        }
        public void Box(Vector3 c, Vector3 h, Part part, float bevel = .1f)
        {
            // rounded slab as a boxy loft along z
            var r = new[] { new Ring(-h.z, h.x * (1 - bevel), h.y * (1 - bevel), h.y * (1 - bevel), 0, 7, 7), new Ring(-h.z * (1 - bevel), h.x, h.y, h.y, 0, 8, 8), new Ring(h.z * (1 - bevel), h.x, h.y, h.y, 0, 8, 8), new Ring(h.z, h.x * (1 - bevel), h.y * (1 - bevel), h.y * (1 - bevel), 0, 7, 7) }; var o = m; m = m * Matrix4x4.Translate(c); Loft(r, 6, 28, part); Cap(r[0], 28, part, false); Cap(r[3], 28, part, true); m = o;
        }
        public void Mirror(Action build) { build(); var o = m; m = m * Matrix4x4.Scale(new Vector3(-1, 1, 1)); build(); m = o; }
        public Mesh Build(string name)
        {
            var mesh = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave, indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 }; mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.SetUVs(1, id); mesh.SetTriangles(tri, 0); mesh.RecalculateTangents(); mesh.RecalculateBounds(); return mesh;
        }
    }
}
