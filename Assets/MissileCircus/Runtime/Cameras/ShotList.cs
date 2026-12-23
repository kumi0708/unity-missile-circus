using System;
using System.Collections.Generic;
using UnityEngine;

namespace MissileCircus
{
    public struct CamState { public Vector3 pos; public Quaternion rot; public float fov, shake, focus; public CamState(Vector3 p, Quaternion r, float f, float s = 0, float focus = 0) { pos = p; rot = r; fov = f; shake = s; this.focus = focus; } }
    public sealed class Shot { public float t0, t1; public string name; public Func<float, CamState> eval; }

    /// Every cut of the film. A shot is a function of film time, so scrubbing backwards through an edit is exact.
    public sealed class ShotList
    {
        public readonly List<Shot> shots = new(); readonly Score s; const float Tau = 6.2831853f;
        static float W(float t) => TimeWarp.ToWorld(t); static float S01(float x) => Stage.S01(x); static float S5(float x) => Stage.S5(x); static Vector3 V(float x, float y, float z) => new(x, y, z); static Vector3 Az(float a, float e = 0) => Score.Az(a, e);
        void Add(float a, float b, string n, Func<float, float, CamState> f) => shots.Add(new Shot { t0 = a, t1 = b, name = n, eval = t => f(t, Mathf.Clamp01((t - a) / (b - a))) });

        /// Looks from p at q. frame shifts the subject on screen in units of the half height; roll in degrees.
        static CamState Aim(Vector3 p, Vector3 q, float fov, float roll = 0, float fx = 0, float fy = 0, float shake = 0, Vector3? up = null)
        {
            var d = q - p; var u = up ?? Vector3.up; if (Vector3.Cross(d, u).sqrMagnitude < 1e-4f) u = Vector3.forward; var r = Quaternion.LookRotation(d, u); float k = Mathf.Tan(fov * .5f * Mathf.Deg2Rad); r = r * Quaternion.Euler(Mathf.Atan(fy * k) * Mathf.Rad2Deg, -Mathf.Atan(fx * k) * Mathf.Rad2Deg, 0) * Quaternion.Euler(0, 0, roll); return new CamState(p, r, fov, shake, d.magnitude);
        }
        /// Camera bolted to a level frame that travels with the craft: x right, y up, z along the flight direction.
        static Vector3 Ride(Craft c, float t, Vector3 o, float lag = 0) { var p = c.Pose(W(t), -lag); var f = p.velocity.normalized; var r = Vector3.Cross(Vector3.up, f).normalized; if (r.sqrMagnitude < .1f) r = Vector3.right; return p.position + r * o.x + Vector3.Cross(f, r) * o.y + f * o.z; }
        static Vector3 Pos(Craft c, float t, float dt = 0) => c.Pose(W(t), dt).position;
        static float L(float a, float b, float x) => Mathf.Lerp(a, b, x); static float E(float a, float b, float x) => Mathf.Lerp(a, b, S5(x)); static Vector3 E(Vector3 a, Vector3 b, float x) => Vector3.Lerp(a, b, S5(x));

        public ShotList(Score score)
        {
            s = score; var H = s.hero; var R = s.rival;
            // ---- Prelude
            var p0 = Pos(H, 4.6f) - Az(14) * 34 + V(6, -13.5f, 0);
            Add(0, 6.5f, "Dawn", (t, x) => { var to = Vector3.Lerp(p0 + Az(16.5f, 1.5f) * 900, Pos(H, t) + Az(14) * 40, S5((t - 4.35f) / 1.1f)); return Aim(p0 + V(0, L(-26, 0, S01(x * 1.25f)), 0), to, L(64, 50, S5((t - 4) / 2.5f)), 0, 0, L(-.16f, 0, S01((t - 4) / 1)), Bell(t, 4.7f, .5f) * 1.6f); });
            Add(6.5f, 11f, "Portrait", (t, x) => { float a = E(2.72f, 1.78f, x), r = L(12.5f, 10.6f, x); return Aim(Ride(H, t, V(Mathf.Sin(a) * r, L(1.2f, 3.1f, S01(x)), Mathf.Cos(a) * -r * 1.05f + 1)), Ride(H, t, V(.4f, .25f, L(4.4f, -.5f, S01(x)))), L(33, 38, x), L(-5, 3, x), L(.10f, -.05f, x), -.02f, .25f); });
            Add(11, 15f, "Ignition", (t, x) => Aim(Ride(H, t, V(L(-6.5f, -3.4f, S01(x)), L(4.4f, 2.6f, S01(x)), L(-17.5f, -24f, S5((t - 12.4f) / 1.4f))), .02f), Ride(H, t, V(0, .4f, 9)), E(40, 52, (t - 12.2f) / 1.3f), L(3, -2, x), -.02f, -.08f, .3f + 1.8f * Bell(t, 12.8f, .5f)));
            Add(15, 20f, "Leviathans", (t, x) => Aim(Ride(H, t, V(L(-30, -14, x), L(-7, -2, x), L(-66, -58, x)), .03f), Vector3.Lerp(Pos(H, t), Pos(s.heavy[0], t), L(.14f, .32f, S01(x))), L(24, 21, x), L(-3, 1, x), -.06f, -.02f, .35f));
            // ---- Swarm
            Add(20, 23.4f, "Launch deck", (t, x) => { var h = s.heavy[0].Pose(W(t)); return Aim(h.position + h.rotation * V(L(52, 205, S01(x)), L(24, 74, S01(x)), L(150, 128, x)), h.position + h.rotation * V(0, L(10, 74, S5(x * 1.2f)), L(20, -10, x)), L(50, 62, x), L(4, -5, x), 0, 0, .5f + 1.0f * S01((t - 20.7f) / .3f)); });
            Add(23.4f, 27.2f, "Corolla", (t, x) => { float a = L(196, 222, x); return Aim(V(8400, 3700, 300) - Az(a - 180) * L(2350, 2050, x) + V(0, L(-280, 60, x), 0), V(8400, L(3760, 3890, x), 300), L(48, 52, x), L(-3, 2, x), 0, -.05f, .15f); });
            Add(27.2f, 30.8f, "Pursuit", (t, x) => Aim(Ride(H, t, V(L(9, -7.5f, S01(x)), L(-2.6f, 3.4f, x), L(15.5f, 12.5f, x)), -.01f), Ride(H, t, V(L(-1.5f, 1, x), 1.2f, -16)), L(58, 66, x), L(-14, 12, S01(x)), 0, .05f, .7f));
            Add(30.8f, 34f, "Through the weave", (t, x) => Aim(Ride(H, t, V(L(205, 128, S01(x)), L(72, 34, x), L(-150, -205, x)), .0f), Ride(H, t, V(0, 0, L(-60, -26, x))), L(46, 34, x), L(10, -9, S01(x)), 0, 0, .7f));
            Add(34, 37.4f, "Breath", (t, x) => Aim(Ride(H, t, V(L(-46, -27, x), L(-13, -4, x), L(26, 9, x))), Ride(H, t, V(0, 1, 2)), L(40, 34, x), L(2, -2, x), L(-.12f, .10f, x), -.05f, .15f));
            Add(37.4f, 41.2f, "Spirals", (t, x) => { var k = s.packs[1]; float q = (W(t) - k.t0) / k.T; var o = Vector3.Cross(k.At(.5f) - k.At(.44f), Vector3.up).normalized; var c = k.At(.50f) + o * 74 + V(0, L(-34, 6, x), 0); return Aim(c, k.At(Mathf.Clamp(q + .015f, .12f, .92f)), L(38, 66, S01(x * 1.2f)), L(-7, 9, x), 0, 0, .25f + 1.6f * Bell(q, .5f, .07f)); });
            Add(41.2f, 44.3f, "Shoulder", (t, x) => Aim(Ride(H, t, V(L(4.4f, 5.6f, x), L(3.0f, 2.2f, x), L(-12, -14, x)), .015f), Ride(H, t, V(-2, .5f, 34), -.10f), L(62, 70, x), L(-20, 24, S01(x)), 0, 0, 1.0f));
            Add(44.3f, 50, "The tangle", (t, x) => { float a = L(150, 212, S01(x * .5f + .25f) * 1.0f); return Aim(V(8350, 3420, -150) - Az(a) * L(1050, 1950, S01(x)) + V(0, L(-60, 620, S01(x)), 0), V(8400, L(3560, 3460, x), -60), L(60, 54, x), L(5, -3, x), 0, 0, .35f); });
            // ---- Breakthrough
            Add(50, 54.2f, "Into smoke", (t, x) => Aim(Ride(H, t, V(L(-5, 4, S01(x)), L(5.2f, 3.0f, x), L(-30, -21, x)), .03f), Ride(H, t, V(0, 1, 40), -.05f), L(56, 70, x), L(-7, 9, S01(x)), 0, 0, .9f));
            Add(54.2f, 57.6f, "Fire behind", (t, x) => Aim(Ride(H, t, V(L(-8, 6, S01(x)), L(-1.8f, 3.2f, x), L(17, 21, x))), Ride(H, t, V(0, .8f, -9)), L(48, 58, x), L(8, -8, x), L(.1f, -.1f, x), 0, .9f));
            var pass = Ride(H, 59.6f, V(14, -7f, 0)); Add(57.6f, 60.4f, "Pass", (t, x) => Aim(pass + Az(80) * L(-10, 14, x), Pos(H, t), E(30, 62, (t - 58.6f) / 1.1f), 0, 0, 0, .4f + 3 * Bell(t, 59.62f, .28f)));
            Add(60.4f, 64.4f, "Roll", (t, x) => Aim(Ride(H, t, V(L(12.5f, 10, x), L(1.4f, -2.5f, x), L(-7, 6, S01(x)))), Ride(H, t, V(0, .2f, L(1, -1, x))), L(46, 42, x), L(-10, 8, x), L(.1f, -.08f, x), 0, .6f));
            Add(64.4f, 68.6f, "Embers", (t, x) => Aim(Ride(H, t, V(L(-24, -14, x), L(-17, -8, x), L(-52, -34, x)), .05f), Ride(H, t, V(0, 0, 34)), L(44, 52, x), L(12, -4, x), -.04f, 0, .8f));
            Add(68.6f, 72.45f, "Light ahead", (t, x) => Aim(Ride(H, t, V(L(3, -2.2f, x), L(3.4f, 2.4f, x), L(-20, -25, x)), .02f), Ride(H, t, V(0, 2, 60)), L(66, 46, S5(x)), L(-8, 0, S01(x)), 0, 0, L(.9f, 1.5f, x)));
            var ex = Ride(H, 73.75f, V(26, -7, 40)); Add(72.45f, 74.7f, "Breakthrough", (t, x) => Aim(Vector3.Lerp(ex, Ride(H, t, V(17, -4, 26)), S01((t - 73.1f) / 1.2f)), Pos(H, t) - Az(80) * L(20, 0, x), L(52, 44, x), L(-4, 3, x), 0, 0, 2.2f * Bell(t, 72.75f, .45f) + .3f));
            Add(74.7f, 80, "Slow gold", (t, x) => { float a = E(.55f, 3.5f, x * .92f), r = E(17, 60, (t - 76.4f) / 3.6f); return Aim(Ride(H, t, V(Mathf.Sin(a) * r, L(-1.5f, 9, S01(x)) + r * .06f, Mathf.Cos(a) * r)), Ride(H, t, V(0, .4f, L(0, -14, S5((t - 77) / 3)))), E(38, 50, (t - 76.6f) / 3), L(6, -2, x), 0, 0, .12f); });
            // ---- Counterpoint
            Add(80, 85.2f, "Rosette", (t, x) => { var q = Score.Q; float a = L(20, 74, x), h = E(1500, 1120, x), o = E(30, 620, x); var c = q - Az(a) * o + V(0, h, 0); return Aim(c, q + V(0, 20, 0), L(50, 47, x), 0, 0, 0, .06f, Az(a) + V(0, .001f, 0)); });
            Add(85.2f, 88.8f, "Double helix", (t, x) => { var w = W(t); var c = (Pos(H, t) + Pos(R, t)) * .5f; var f = Az(58); var r = Az(148); return Aim(c + f * L(62, 40, x) + r * L(-38, 30, S01(x)) + V(0, L(-10, 16, x), 0), c - f * L(18, 8, x), L(44, 50, x), L(-6, 8, x), 0, 0, .35f); });
            Add(88.8f, 91.6f, "Weaving", (t, x) => { var c = (Pos(H, t) + Pos(R, t)) * .5f; return Aim(c + Az(148) * L(215, 170, x) + Az(58) * L(150, 90, x) + V(0, L(80, 42, x), 0), c + Az(58) * L(150, 110, x), L(46, 52, x), L(5, -3, x), 0, 0, .25f); });
            Add(91.6f, 95.8f, "Lattice", (t, x) => Aim(Ride(H, t, V(L(-8, 6, S01(x)), L(5, -2, S01(x)), L(-19, -23, x)), .02f), Ride(H, t, V(0, 0, 60)), L(70, 80, x), L(-26, 26, S01(x)), 0, 0, .5f));
            Add(95.8f, 104.15f, "Three rings", (t, x) => { float a = L(208, 268, S01(x * .8f + .1f)); return Aim(Score.QRing - Az(a) * E(1950, 2350, x) + V(0, E(-420, 120, x), 0), Score.QRing + V(0, L(30, -40, x), 0), L(50, 47, x), L(-4, 3, x), 0, 0, .08f); });
            var X = Score.QRing + V(300, 120, -300); Add(104.15f, 108.2f, "The crossing", (t, x) => { float k = S5((t - 104.3f) / 3.4f); var c = X + Az(L(196, 164, k)) * L(L(104, 23, S5((t - 104.1f) / 2.0f)), 24, k) + V(0, L(-4.5f, 3.2f, k), 0); var to = Vector3.Lerp(X, Pos(H, t), .30f * S01((t - 106) / 1.2f)); return Aim(c, to, L(46, 42, k), L(-7, 5, k), 0, 0, .1f + 1.1f * Bell(t, 106.05f, .3f)); });
            Add(108.2f, 110, "Parting", (t, x) => Aim(Ride(H, t, V(L(20, 14, x), L(-5, -8, x), L(-24, -34, x))), Ride(H, t, V(0, 6, 24)), L(50, 56, x), L(-8, 0, x), 0, 0, .4f));
            // ---- Ascension
            Add(110, 114.4f, "Pull up", (t, x) => { var p = Pos(H, t); return Aim(p + Az(L(60, 130, S01(x))) * L(26, 19, x) + V(0, L(1, -13, S01(x)), 0), p + V(0, L(1, 5, x), 0), L(46, 58, x), L(-6, 6, x), 0, 0, .8f); });
            Add(114.4f, 119.2f, "The trunk", (t, x) => { var p = Pos(H, t); return Aim(V(Score.Root.x, p.y - L(560, 300, S01(x)), Score.Root.z) + Az(L(196, 268, x)) * L(236, 300, x), Vector3.Lerp(V(Score.Root.x, p.y, Score.Root.z), p, .6f) + V(0, L(-60, 90, x), 0), L(66, 76, x), L(-10, 10, x), 0, 0, .5f); });
            Add(119.2f, 126.2f, "Trunk wide", (t, x) => { var p = Pos(H, t); return Aim(V(Score.Root.x, 0, Score.Root.z) - Az(L(96, 128, S01(x))) * E(1150, 2700, x) + V(0, p.y + E(-700, -900, x), 0), V(Score.Root.x, p.y + L(-260, -620, x), Score.Root.z), L(56, 58, x), L(4, -2, x), 0, 0, .12f); });
            Add(126.2f, 131, "Looking down", (t, x) => { var p = Pos(H, t); return Aim(p + Az(L(300, 380, x)) * L(17, 28, x) + V(0, L(30, 52, x), 0), p + V(0, -30, 0) + Az(L(300, 380, x)) * -4, L(64, 74, x), 0, 0, .06f, .4f, Az(L(120, 200, x))); });
            Add(131, 135, "Thin air", (t, x) => Aim(Ride(H, t, V(0, 0, 0)) + Az(L(262, 318, S01(x))) * L(21, 27, x) + V(0, L(-3, 7, x), 0), Pos(H, t) + V(0, 1, 0), L(36, 40, x), L(-4, 4, x), L(-.15f, .1f, x), 0, .2f));
            Add(135, 140.3f, "Tree of light", (t, x) => Aim(V(Score.Root.x, 0, Score.Root.z) - Az(L(118, 134, x)) * E(4700, 5600, x) + V(0, L(8900, 9900, S01(x)), 0), V(Score.Root.x, L(8700, 9500, x), Score.Root.z), L(58, 56, x), L(-2, 1, x), 0, 0, .05f));
            Add(140.3f, 150, "Chrysanthemum", (t, x) => { var c = Score.Root + V(0, 11000, 0); float a = L(104, 150, S01(x * .7f + .15f)); return Aim(c - Az(a) * E(2700, 3300, x) + V(0, E(-700, 1250, x), 0), c + V(0, L(160, -160, x), 0), L(60, 60, x), L(-3, 4, x), 0, 0, .05f); });
            // ---- Infinity
            var C = Score.Heart; Add(150, 156.6f, "Vortex", (t, x) => { float a = L(118, 176, x); return Aim(C - Az(a) * E(2500, 1250, x) + V(0, E(900, 160, x), 0), C + V(0, L(-60, 60, x), 0), L(52, 64, x), L(-8, 4, x)); });
            Add(156.6f, 162.6f, "Torus knot", (t, x) => { float a = L(200, 262, x); return Aim(C - Az(a) * L(1750, 2050, S01(x)) + V(0, E(760, -420, x), 0), C, L(54, 52, x), L(6, -5, x)); });
            Add(162.6f, 168, "Braided rings", (t, x) => { float a = L(20, 66, x); return Aim(C - Az(a) * E(2250, 1500, x) + V(0, E(-300, 1150, x), 0), C, L(52, 58, x), L(-5, 6, x)); });
            Add(168, 175, "Flower", (t, x) => { float a = L(150, 186, S01(x)); return Aim(C - Az(a) * E(1300, 2400, x) + V(0, E(1650, -240, x), 0), C + V(0, L(40, 0, x), 0), L(56, 46, x), L(4, 0, S01(x))); });
            Add(175, 180.01f, "One light", (t, x) => Aim(C - Az(186) * L(2400, 2560, S01(x * .5f)) + V(0, L(-240, -300, x), 0), C + V(0, L(0, -30, S01(x)), 0), L(46, 44, x)));
        }
        static float Bell(float x, float c, float w) { float q = (x - c) / w; return Mathf.Exp(-q * q); }
        public string NameAt(float t) => shots[IndexAt(t)].name;
        public int IndexAt(float t) { for (int i = shots.Count - 1; i > 0; i--) if (t >= shots[i].t0) return i; return 0; }
        public CamState Evaluate(float t, float shakeScale, out int index)
        {
            index = IndexAt(t); var c = shots[index].eval(t); float a = c.shake * shakeScale; if (a > 0) { float q = t * 7.3f; c.rot *= Quaternion.Euler(Stage.Noise(q, 11) * a * .42f + Stage.Noise(q * 2.9f, 12) * a * .16f, Stage.Noise(q, 13) * a * .42f + Stage.Noise(q * 2.7f, 14) * a * .16f, Stage.Noise(q * .8f, 15) * a * .5f); } return c;
        }
    }
}
