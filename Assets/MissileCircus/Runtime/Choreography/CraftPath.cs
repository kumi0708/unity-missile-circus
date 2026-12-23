using System;
using System.Collections.Generic;
using UnityEngine;

namespace MissileCircus
{
    public enum CraftKind { Hero, Rival, Escort, Heavy, Drone }
    public struct CraftPose { public Vector3 position, velocity; public Quaternion rotation; public float wings, thrust, flap; public bool visible; public Vector3 Forward => rotation * Vector3.forward; public Vector3 Up => rotation * Vector3.up; public Vector3 Right => rotation * Vector3.right; }

    /// C2 cubic spline through timed knots. Attitude follows from the curvature, so banking always matches the turn.
    public sealed class CraftSegment
    {
        public float t0, t1; public Func<float, Vector3> position; public Func<float, float> roll = _ => 0, wings = _ => .5f, thrust = _ => .6f; public Vector3 upHint = Vector3.up; public float bank = 1; public bool corkscrew; // corkscrew: the turn alone decides which way is up, all the way round
        public static CraftSegment Knots(float t0, float t1, params (float t, float x, float y, float z)[] k)
        {
            int n = k.Length; var ts = new float[n]; var p = new Vector3[n]; for (int i = 0; i < n; i++) { ts[i] = TimeWarp.ToWorld(k[i].t); p[i] = new Vector3(k[i].x, k[i].y, k[i].z); }
            var m = new Vector3[n]; var c = new float[n]; var d = new Vector3[n]; // natural spline, Thomas algorithm
            for (int i = 1; i < n - 1; i++) { float h0 = ts[i] - ts[i - 1], h1 = ts[i + 1] - ts[i]; var r = 6 * ((p[i + 1] - p[i]) / h1 - (p[i] - p[i - 1]) / h0); float b = 2 * (h0 + h1) - h0 * c[i - 1]; c[i] = h1 / b; d[i] = (r - h0 * d[i - 1]) / b; }
            for (int i = n - 2; i > 0; i--) m[i] = d[i] - c[i] * m[i + 1];
            Vector3 Eval(float t)
            {
                int i = 0; while (i < n - 2 && t > ts[i + 1]) i++; float h = ts[i + 1] - ts[i];
                if (t < ts[0]) { var v = (p[1] - p[0]) / h - h / 6 * (2 * m[0] + m[1]); return p[0] + v * (t - ts[0]); }
                if (t > ts[n - 1]) { var v = (p[n - 1] - p[n - 2]) / h + h / 6 * (m[n - 2] + 2 * m[n - 1]); return p[n - 1] + v * (t - ts[n - 1]); }
                float a = (ts[i + 1] - t) / h, b = (t - ts[i]) / h; return a * p[i] + b * p[i + 1] + ((a * a * a - a) * m[i] + (b * b * b - b) * m[i + 1]) * (h * h / 6);
            }
            return new CraftSegment { t0 = TimeWarp.ToWorld(t0), t1 = TimeWarp.ToWorld(t1), position = Eval };
        }
    }

    public sealed class Craft
    {
        public CraftKind kind; public string name; public int id; public readonly List<CraftSegment> segments = new();
        public CraftSegment At(float w) { foreach (var s in segments) if (w >= s.t0 && w < s.t1) return s; return null; }
        public CraftPose Pose(float w)
        {
            var s = At(w); bool vis = s != null; if (s == null) { if (segments.Count == 0) return default; s = segments[0]; foreach (var q in segments) if (w >= q.t0) s = q; }
            return Pose(s, w, vis);
        }
        /// Pose at w + dt on the flight path that is current at w, so that a camera with lag never looks across a cut.
        public CraftPose Pose(float w, float dt) { var s = At(w); return s == null ? Pose(w + dt) : Pose(s, w + dt); }
        public static CraftPose Pose(CraftSegment s, float w, bool visible = true)
        {
            const float e = .06f; float E = s.corkscrew ? .22f : .45f; Vector3 a = s.position(w - e), b = s.position(w), c = s.position(w + e); var v = (c - a) / (2 * e); var acc = (s.position(w - E) + s.position(w + E) - 2 * b) / (E * E); var f = v.sqrMagnitude > 1e-4f ? v.normalized : Vector3.forward; acc -= f * Vector3.Dot(acc, f);
            Vector3 up;
            if (s.corkscrew) { up = s.upHint * 14 + acc * (1.1f * s.bank); up -= f * Vector3.Dot(up, f); }
            else
            {
                // Lean into the turn like a coordinated bank. The load is never below one g, so a hard push over the top keeps the wings level instead of flipping the craft in one frame.
                var u0 = s.upHint - f * Vector3.Dot(s.upHint, f); u0 = u0.sqrMagnitude > 1e-4f ? u0.normalized : Vector3.Cross(f, Vector3.right).normalized; var r0 = Vector3.Cross(u0, f); float k = 1.1f * s.bank, side = Vector3.Dot(acc, r0) * k, pull = Vector3.Dot(acc, u0) * k, load = Mathf.Sqrt(22 * 22 + pull * pull); up = u0 * load + r0 * side;
            }
            if (up.sqrMagnitude < 1e-3f) up = Vector3.Cross(f, Vector3.right); var r = Quaternion.LookRotation(f, up) * Quaternion.Euler(0, 0, s.roll(w));
            return new CraftPose { position = b, velocity = v, rotation = r, wings = s.wings(w), thrust = s.thrust(w), flap = Mathf.Clamp(Vector3.Dot(acc, up.normalized) * .012f, -1, 1), visible = visible };
        }
    }
}
