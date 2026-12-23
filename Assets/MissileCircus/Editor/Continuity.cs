using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace MissileCircus.Editor
{
    /// Numerical check of the choreography: no craft may jump, snap or spin faster than the eye accepts, and no path may contain a kink or a broken number.
    public static class Continuity
    {
        public struct Fault { public string who, what; public float film, amount; public override string ToString() => $"{film,7:F3}s {who,-14} {what} {amount:F1}"; }
        const float Dt = 1f / 240;

        public static List<Fault> Crafts(Score s, float maxTurn = 420, float maxStep = 1.6f)
        {
            var r = new List<Fault>();
            foreach (var c in s.crafts) foreach (var g in c.segments)
            {
                var prev = Craft.Pose(g, g.t0); float lastRate = 0;
                for (float w = g.t0 + Dt; w < g.t1; w += Dt)
                {
                    var p = Craft.Pose(g, w); float turn = Quaternion.Angle(prev.rotation, p.rotation) / Dt, step = (p.position - prev.position).magnitude / Dt; float film = TimeWarp.ToFilm(w);
                    if (float.IsNaN(p.position.x + p.rotation.x)) r.Add(new Fault { who = c.name, what = "NaN", film = film });
                    if (turn > maxTurn) r.Add(new Fault { who = c.name, what = "deg/s", film = film, amount = turn });
                    if (step > maxStep * 340) r.Add(new Fault { who = c.name, what = "m/s", film = film, amount = step });
                    if (Mathf.Abs(turn - lastRate) > 200 && w > g.t0 + 3 * Dt) r.Add(new Fault { who = c.name, what = "deg/s jump", film = film, amount = turn - lastRate }); lastRate = turn; prev = p;
                }
            }
            return r;
        }
        /// Largest turn between neighbouring samples of every smoke path, relative to its speed.
        public static List<Fault> Paths(Score s, float maxKink = 40)
        {
            var r = new List<Fault>(); var d = s.data.samples;
            foreach (var t in s.data.tracks) for (int i = 1; i < t.gpu.count - 1; i++)
            {
                Vector3 a = d[t.gpu.first + i - 1], b = d[t.gpu.first + i], c = d[t.gpu.first + i + 1]; if (float.IsNaN(b.x + b.y + b.z)) { r.Add(new Fault { who = t.label, what = "NaN", film = t.gpu.t0 }); break; } if (d[t.gpu.first + i].w < .02f) continue;
                Vector3 u = b - a, v = c - b; if (u.magnitude < .02f || v.magnitude < .02f) continue; float k = Vector3.Angle(u, v); if (k > maxKink) r.Add(new Fault { who = $"{t.label}#{t.id} st{t.gpu.style} g{t.group}", what = "kink", film = TimeWarp.ToFilm(t.gpu.t0 + i / t.gpu.rate), amount = k });
            }
            return r;
        }
        /// Camera moves: speed of rotation inside a shot, and how close the lens comes to a craft.
        public static List<Fault> Cameras(Score s, float maxTurn = 150)
        {
            var r = new List<Fault>(); var l = new ShotList(s);
            foreach (var q in l.shots)
            {
                var prev = q.eval(q.t0); float last = -1;
                for (float t = q.t0 + Dt; t < q.t1; t += Dt)
                {
                    var c = q.eval(t); float turn = Quaternion.Angle(prev.rot, c.rot) / Dt; if (turn > maxTurn) r.Add(new Fault { who = "cam " + q.name, what = "deg/s", film = t, amount = turn }); if (last >= 0 && Mathf.Abs(turn - last) > 40) r.Add(new Fault { who = "cam " + q.name, what = "deg/s jump", film = t, amount = turn - last }); last = turn; prev = c;
                    foreach (var k in s.crafts) { var p = k.Pose(TimeWarp.ToWorld(t)); if (!p.visible || k.kind == CraftKind.Heavy) continue; var d = Quaternion.Inverse(p.rotation) * (c.pos - p.position); if (Mathf.Abs(d.x) < 2.4f && Mathf.Abs(d.y) < 1.3f && Mathf.Abs(d.z) < 9) r.Add(new Fault { who = "cam " + q.name, what = "inside " + k.name, film = t, amount = d.magnitude }); }
                }
            }
            return r;
        }
        public static string Report()
        {
            var s = new Score(); var a = Crafts(s); var b = Paths(s); var m = Cameras(s); string Top(List<Fault> f) => string.Join("\n", f.OrderByDescending(x => Mathf.Abs(x.amount)).Take(16).OrderBy(x => x.film)); return $"crafts {a.Count}\n{Top(a)}\npaths {b.Count}\n{Top(b)}\ncameras {m.Count}\n{Top(m)}";
        }
    }
}
