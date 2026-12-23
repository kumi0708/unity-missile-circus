using System;
using System.Collections.Generic;
using UnityEngine;

namespace MissileCircus
{
    public sealed class Chapter
    {
        public readonly string id, ja, en, taglineJa, taglineEn; public readonly float start, end, hero;
        public Chapter(string id, float start, float end, float hero, string ja, string en, string tj, string te) { this.id = id; this.start = start; this.end = end; this.hero = hero; this.ja = ja; this.en = en; taglineJa = tj; taglineEn = te; }
    }

    /// The choreography: 180 seconds of authored curves. All of it is fiction for the camera: splines, spirals and phase offsets, no guidance of any kind.
    public sealed partial class Score
    {
        public static readonly Chapter[] Chapters =
        {
            new("Prelude", 0, 20, 8, "雲海の静寂", "Prelude", "夜明けの雲海を、一機が渡る", "One craft crosses the clouds at dawn"),
            new("Swarm", 20, 50, 42, "交錯", "Swarm", "数百の軌跡が空に形をつくる", "Hundreds of trails take shape in the sky"),
            new("Breakthrough", 50, 80, 66, "煙の回廊", "Breakthrough", "火と煙の回廊を抜けて", "Through a corridor of fire and smoke"),
            new("Counterpoint", 80, 110, 101, "舞う軌跡", "Counterpoint", "交差し、編まれ、ほどける曲線", "Curves that cross, weave and part"),
            new("Ascension", 110, 150, 143, "上昇", "Ascension", "青から紺へ、空の果てまで", "From blue to indigo, to the edge of the sky"),
            new("Infinity", 150, 175, 157, "光の造形", "Infinity", "軌跡は光の彫刻になる", "Trails become sculptures of light"),
            new("Epilogue", 175, 180, 178, "静けさ", "Epilogue", "ひとつの光", "A single light"),
        };
        public static int ChapterAt(float t) { for (int i = Chapters.Length - 1; i > 0; i--) if (t >= Chapters[i].start) return i; return 0; }

        public readonly ShowData data; public readonly List<Craft> crafts = new(); public readonly Craft hero, rival; public readonly Craft[] escort = new Craft[2], heavy = new Craft[3], drone = new Craft[8];
        public struct Pack { public Vector3 a, b, c, d; public float t0, T; public Vector3 At(float x) => Bez(a, b, c, d, x); } public readonly List<Pack> packs = new();
        readonly Stage s; const float Tau = 6.2831853f;
        static float W(float t) => TimeWarp.ToWorld(t); static float S01(float x) => Stage.S01(x); static float S5(float x) => Stage.S5(x);
        public static Vector3 Az(float deg, float el = 0) { float a = deg * Mathf.Deg2Rad, e = el * Mathf.Deg2Rad; return new Vector3(Mathf.Sin(a) * Mathf.Cos(e), Mathf.Sin(e), Mathf.Cos(a) * Mathf.Cos(e)); }
        static Vector3 V(float x, float y, float z) => new(x, y, z);
        public static readonly Color White = new(.97f, .98f, 1), Blue = new(.36f, .60f, 1f), Orange = new(1f, .52f, .20f), Red = new(1f, .28f, .20f), Gold = new(1f, .80f, .45f), Grey = new(.72f, .71f, .71f), Soot = new(.30f, .28f, .27f);

        public Score(uint seed = 708)
        {
            data = new ShowData { seed = seed }; s = new Stage(data);
            Craft C(CraftKind k, string n) { var c = new Craft { kind = k, name = n, id = crafts.Count }; crafts.Add(c); return c; }
            hero = C(CraftKind.Hero, "Kestrel Zero"); rival = C(CraftKind.Rival, "Vesper"); for (int i = 0; i < 2; i++) escort[i] = C(CraftKind.Escort, "Swift " + (i + 1)); for (int i = 0; i < 3; i++) heavy[i] = C(CraftKind.Heavy, "Leviathan " + (i + 1)); for (int i = 0; i < 8; i++) drone[i] = C(CraftKind.Drone, "Mote " + (i + 1));
            s.chapter = 0; Prelude(); s.chapter = 1; Swarm(); s.chapter = 2; Breakthrough(); s.chapter = 3; Counterpoint(); s.chapter = 4; Ascension(); s.chapter = 5; Infinity(); s.Finish();
        }

        // ---------------------------------------------------------------- shared phrases
        Vector3 On(Craft c, float w, Vector3 local) { var p = c.Pose(w); return p.position + p.rotation * local; }
        /// Thin condensation from the wing tips of a craft between two film times.
        void Tips(Craft c, float t0, float t1, Vector3 tip, Color col, float width, float life, float density, Func<float, float> amount = null)
        {
            for (int k = -1; k <= 1; k += 2) { var o = new Vector3(tip.x * k, tip.y, tip.z); float a = W(t0), b = W(t1); s.Path(a, b, w => On(c, w, o), new Stage.Style { style = TrackStyle.Vapour, smoke = col, width = width, density = density, life = life, glow = 0, spread = .12f, spacing = width * .9f, smokeOn = true, mesh = -1 }, 800 + c.id, 60, amount == null ? null : x => amount(a + x)); }
        }
        void Trail(Craft c, float t0, float t1, Vector3 at, Color col, float width, float life, float density, float spacing = 3.4f) { s.Path(W(t0), W(t1), w => On(c, w, at), new Stage.Style { style = TrackStyle.Craft, smoke = col, width = width, density = density, life = life, glow = 0, spread = .35f, spacing = spacing, smokeOn = true, mesh = -1 }, 810 + c.id, 60); }
        static CraftSegment Seg(float t0, float t1, Func<float, Vector3> p, float wings, float thrust, float bank = 1) => new() { t0 = W(t0), t1 = W(t1), position = p, wings = _ => wings, thrust = _ => thrust, bank = bank };
        /// Rotation minimising normal along a curve. "Cross with world up" would flip wherever the curve runs vertically.
        static Func<float, Vector3> Transport(Func<float, Vector3> c, int n)
        {
            var e = new Vector3[n + 1]; for (int i = 0; i <= n; i++) { float x = i / (float)n; var d = (c(x + .01f) - c(x)).normalized; var q = i == 0 ? Vector3.Cross(d, Mathf.Abs(d.y) < .9f ? Vector3.up : Vector3.right) : e[i - 1]; e[i] = (q - d * Vector3.Dot(q, d)).normalized; }
            return x => { float f = Mathf.Clamp01(x) * n; int i = Mathf.Min((int)f, n - 1); return Vector3.Lerp(e[i], e[i + 1], f - i); };
        }
        static Vector3 Bez(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float x) { float y = 1 - x; return a * (y * y * y) + b * (3 * y * y * x) + c * (3 * y * x * x) + d * (x * x * x); }

        // ---------------------------------------------------------------- 0-20  one craft, dawn
        void Prelude()
        {
            var o = V(-2000, 2620, -4000); var f = Az(14); var r = Az(104); Vector3 K(float t, float side, float up) => o + f * (190 * t) + r * side + Vector3.up * up;
            (float, float, float, float) N(float t, float side, float up) { var p = K(t, side, up); return (t, p.x, p.y, p.z); }
            var h = CraftSegment.Knots(0, 20, N(-1, -30, 6), N(2, -8, 0), N(5, 4, -2), N(8, 0, 2), N(11, -10, 4), N(13.5f, -4, 0), N(16, 22, 14), N(18.5f, 40, 40), N(21, 52, 74)); h.wings = w => Mathf.Lerp(.02f, .62f, S5((w - 11.4f) / 1.9f)); h.thrust = w => .22f + .78f * S01((w - 12.5f) / .35f) - .3f * S01((w - 14) / 2); h.roll = w => 5 * Mathf.Sin(w * .8f) - 30 * Bell(w, 17.4f, 1.3f); hero.segments.Add(h);
            for (int i = 0; i < 2; i++)
            {
                float k = i == 0 ? 1 : -1; var e = Seg(9, 20, w => h.position(w - .16f) + r * (k * Mathf.Lerp(170, 24, S5((w - 9.5f) / 4.6f))) + Vector3.up * (Mathf.Lerp(-90, -4 + i * 3, S5((w - 9.5f) / 4.4f)) + Mathf.Sin(w * 1.3f + i * 2) * .8f) - f * Mathf.Lerp(120, 9, S5((w - 9.5f) / 4.8f)), .5f, .5f); escort[i].segments.Add(e); Tips(escort[i], 9.4f, 20, V(4.5f, -.3f, -3.6f), White, .34f, 3.4f, .42f);
            }
            for (int i = 0; i < 3; i++) { int j = i; var p = K(20, 0, 0) + Az(22) * (2350 + i * 420) + Az(112) * (i == 0 ? 60 : i == 1 ? -620 : 690) + Vector3.up * (150 - i * 70); heavy[i].segments.Add(Seg(0, 20, w => p + Az(292) * ((w - 17) * 38) + Vector3.up * (Mathf.Sin(w * .3f + j) * 3), .5f, .6f, 0)); Trail(heavy[i], 0.1f, 20, V(16, 1, -122), new Color(.8f, .78f, .76f), 9, 16, .5f, 9); Trail(heavy[i], 0.1f, 20, V(-16, 1, -122), new Color(.8f, .78f, .76f), 9, 16, .5f, 9); }
            Tips(hero, 0.2f, 20, V(6.4f, .5f, -1.0f), White, .42f, 5.5f, .5f, w => .25f + .75f * S01((w - 11.8f) / 1.5f)); Tips(hero, 0.2f, 11.6f, V(2.2f, .1f, -7.2f), White, .30f, 3.6f, .35f);
            var ig = On(hero, 12.62f, V(0, 0, -10)); s.Light(12.6f, .8f, ig, new Vector3(.45f, .68f, 1) * 26000, 14, .04f); data.bursts.Add(new BurstGPU { pos = ig, t0 = 12.62f, vel = f * 150, size = 13, life = 1.5f, style = 1, seed = 991, color = Vector3.one, count = 150 });
            s.Clear(8, K(-2, 0, 0), K(26, 0, 0), 1500); s.Clear(8, K(10, 0, 0), K(10, 0, 0) + Az(18.5f) * 21000, 1250); s.Tower(4, K(27, -2700, 0), 2100, 1.0f); s.Tower(4, K(32, 2900, 0), 2300, .92f); s.Tower(8, K(3, 2500, 0), 1500, .62f); s.Tower(8, K(17, 2500, 0), 1300, .55f);
            s.Mark(4.5f, "通過", "Fly-by"); s.Mark(12.6f, "点火", "Ignition"); s.Mark(17.5f, "巨影", "Silhouettes");
        }
        static float Bell(float x, float c, float w) { float q = (x - c) / w; return Mathf.Exp(-q * q); }

        // ---------------------------------------------------------------- 20-50  hundreds of trails
        static readonly Vector3[] HeavyAt = { new(8400, 3450, -200), new(9100, 3560, 520), new(7700, 3390, 620) };
        static readonly Color Daylit = new(1.62f, 1.56f, 1.50f); // smoke of the noon bursts, close to the white of the clouds behind it
        void Swarm()
        {
            var h = CraftSegment.Knots(20, 50, (20, 7000, 3200, -3000), (24, 7400, 3250, -2150), (28, 8200, 3500, -1400), (32, 9300, 3300, -1000), (35, 9900, 3750, -400), (37, 9700, 4150, 200), (39.5f, 9000, 3800, 650), (42, 8200, 3200, 400), (44.5f, 7700, 2900, -350), (47, 7900, 3300, -1100), (50, 8700, 3800, -1500));
            h.wings = w => .62f + .3f * S01((w - W(26)) / 1) - .25f * Bell(w, W(35.5f), 1.5f); h.thrust = w => .8f + .2f * Mathf.Sin(w * 1.1f); h.roll = w => 360 * S5((w - W(30.2f)) / 1.5f) - 360 * S5((w - W(41.2f)) / 1.3f); hero.segments.Add(h);
            for (int i = 0; i < 3; i++) { var p = HeavyAt[i]; heavy[i].segments.Add(Seg(20, 50, w => p + Az(205) * ((w - 20) * 26), .5f, .7f, 0)); }
            for (int i = 0; i < 2; i++) { float k = i * 2 - 1; escort[i].segments.Add(Seg(20, 37, w => h.position(w - .35f) + V(k * 55 * (1 + S01((w - W(27)) / 3) * 9), 26 + 200 * S01((w - W(27)) / 5), k * 30), .5f, .8f)); Tips(escort[i], 20, 36.8f, V(4.5f, -.3f, -3.6f), White, .5f, 5, .5f); }
            Tips(hero, 20.05f, 50, V(6.4f, .5f, -1.0f), White, .5f, 6, .6f); Vector3 mid = V(8400, 3470, 300);

            // a: three fountains out of the launch cells
            s.label = "噴流|Fountain"; for (int hv = 0; hv < 3; hv++) { int H = hv; s.Many(64, (i, u) => {
                var g = s.Random(1000 + H * 400 + i); float t0 = W(20.7f + H * .45f + (i % 64) / 64f * 2.0f); var c = On(heavy[H], t0, V((i & 1) == 0 ? 17 + (i >> 1 & 1) * 5 : -17 - (i >> 1 & 1) * 5, 16, 46 - (i * 7 % 13) * 8.2f)); float a = u * Tau, R = g.R(260, 760), T = g.R(4.2f, 5.6f), H0 = g.R(420, 760); var outd = V(Mathf.Cos(a), 0, Mathf.Sin(a)); uint n = g.Next();
                s.Path(t0, t0 + T, w => { float x = (w - t0) / T, q = w - t0; return c + Vector3.up * (H0 * 4 * x * (1 - x * .92f) * S01(x * 3 + .12f)) + outd * (R * S01(x * 1.05f) * x) + Vector3.Cross(outd, Vector3.up) * (110 * Mathf.Sin(x * 5 + a * 3) * x) + Stage.Noise3(q * 1.4f, n) * (14 * x); }, Stage.Tint(Stage.White, White, 3.0f, 9.5f, .82f, TrackStyle.Arc, H), 100 + H); }); }
            // b: the flower, three crowns opening on one bar
            s.label = "花冠|Corolla"; for (int ring = 0; ring < 3; ring++) { int k = ring; float R = new[] { 560f, 960f, 330f }[k], H0 = new[] { 640f, 420f, 960f }[k]; s.Many(new[] { 60, 56, 44 }[k], (i, u) => {
                float t0 = W(24.7f + k * .3f) + (i % 5) * .03f, T = 5.0f + k * .5f, a = u * Tau + k; var g = s.Random(3000 + k * 300 + i); var o = V(Mathf.Cos(a), 0, Mathf.Sin(a)); var p0 = mid + o * 34; float jr = g.R(.94f, 1.06f);
                s.Path(t0, t0 + T, w => { float x = (w - t0) / T; float b = a + x * x * 1.1f * (k == 1 ? -1 : 1); var od = V(Mathf.Cos(b), 0, Mathf.Sin(b)); return p0 + od * (R * jr * Mathf.Sin(x * 2.35f) * (.5f + .5f * x)) + Vector3.up * (H0 * jr * (Mathf.Sin(x * 3.3f) * (1 - .12f * x))); }, Stage.Tint(Stage.White, k == 1 ? Color.Lerp(White, Blue, .55f) : k == 2 ? Color.Lerp(White, Orange, .45f) : White, 3.6f, 13, .86f, TrackStyle.Arc, k), 110 + k); }); }
            // c: followers weaving behind the hero
            s.label = "追走|Pursuit"; s.Many(220, (i, u) => {
                var g = s.Random(5000 + i); float t0 = W(26.2f) + g.F() * 5.0f, t1 = Mathf.Min(t0 + g.R(4.6f, 6.6f), W(35.0f)), lag = g.R(.32f, 1.9f), a = u * Tau, rad = g.R(16, 95); uint n = g.Next(), n2 = g.Next(); var src = On(heavy[i % 3], t0, V(g.S() * 20, 16, g.R(-45, 45))); float tw = g.R(1.4f, 3.2f) * (g.F() < .5f ? -1 : 1);
                s.Path(t0, t1, w => Mix(src, V(g0(n, 60), 260, g0(n2, 60)), t0, 2.3f, w, Weave(h, w, lag, a, rad, tw, n, t1)), Stage.Tint(Stage.White, i % 7 == 0 ? Color.Lerp(White, Blue, .7f) : White, 2.6f, 7.5f, .80f, i % 3 == 0 ? TrackStyle.Spiral : TrackStyle.Direct, i % 3), 120); });
            // d: spiral packs, the densest bars of the film
            s.label = "螺旋群|Spiral packs"; for (int pk = 0; pk < 15; pk++) { int P = pk; var g0r = s.Random(8000 + P); float t0 = W(37.3f + P * .42f), T = 5.2f; var from = HeavyAt[P % 3] + V(g0r.S() * 60, 20, g0r.S() * 60); var to = h.position(t0 + 3.6f); var perp = g0r.Dir(); perp.y = Mathf.Abs(perp.y) * .7f; var c1 = from + Vector3.up * 420 + perp * 500; var c2 = to + perp * g0r.R(300, 640) + Vector3.up * g0r.R(-80, 260); var end = to + (to - c2) * 1.1f; float dirS = g0r.F() < .5f ? 1 : -1; packs.Add(new Pack { a = from, b = c1, c = c2, d = end, t0 = t0, T = T }); var frame = Transport(x => Bez(from, c1, c2, end, x), 48); Color col = P % 5 == 1 ? Color.Lerp(White, Blue, .75f) : P % 5 == 3 ? Color.Lerp(White, Orange, .65f) : White;
                s.Many(28, (i, u) => { var g = s.Random(9000 + P * 100 + i); float st = t0 + g.F() * .55f, a = u * Tau; float rr = 12 + 34 * Mathf.Sqrt(g.F()); s.Path(st, st + T, w => { float x = (w - st) / T; var c = Bez(from, c1, c2, end, x); var d = (Bez(from, c1, c2, end, x + .01f) - c).normalized; var e1 = frame(x); e1 = (e1 - d * Vector3.Dot(e1, d)).normalized; var e2 = Vector3.Cross(e1, d); float br = rr * (.35f + 1.9f * S01(x * 2.2f)) * (1 - .82f * Bell(x, .66f, .13f)) + 420 * Mathf.Pow(Mathf.Max(0, x - .70f), 1.6f) * (.6f + u); float an = a + dirS * x * 11; return c + (e1 * Mathf.Cos(an) + e2 * Mathf.Sin(an)) * br; }, Stage.Tint(Stage.White, col, 2.7f, 7.5f, .80f, TrackStyle.Spiral, P % 3), 130 + P); });
                if (P > 2) for (int b = 0; b < 3; b++) { var g = s.Random(9900 + P * 10 + b); float tb = t0 + T * .70f + b * .3125f; s.Burst(tb, Bez(from, c1, c2, end, .70f) + g.Dir() * g.R(20, 130), g.R(34, 72), g.Dir() * 20, 1, 8.5f, b == 0, 5, Daylit); } }
            s.label = "交差流|Crossfire"; s.Many(110, (i, u) => { var g = s.Random(9500 + i); float wx = W(41.0f) + g.F() * 4.2f, A = g.R(1.2f, 1.9f), B = g.R(1.5f, 2.6f); var pz = h.position(wx); var hf = (h.position(wx + .05f) - h.position(wx - .05f)).normalized; var dir = (-hf + g.Dir() * .75f).normalized; var e1 = Vector3.Cross(dir, g.Dir()).normalized; var e2 = Vector3.Cross(dir, e1); float off = g.R(14, 78), sp = g.R(210, 300), cu = g.R(-26, 26), tw = g.R(1.5f, 4); s.Path(wx - A, wx + B, w => { float q = w - wx; return pz + dir * (sp * q) + e1 * (off + cu * q * q) + (e1 * Mathf.Cos(q * tw) + e2 * Mathf.Sin(q * tw)) * 9; }, Stage.Tint(Stage.White, i % 4 == 0 ? Color.Lerp(White, Blue, .6f) : i % 4 == 2 ? Color.Lerp(White, Orange, .5f) : White, 2.0f, 6, .82f, TrackStyle.Direct, i % 3), 145); });
            for (int i = 0; i < 14; i++) { var g = s.Random(9990 + i); float tb = W(44.375f + i * .3125f); s.Burst(tb, V(8300, 3350, -200) + Vector3.Scale(g.Dir(), V(820, 380, 820)), g.R(60, 118), default, 1, 10, i % 4 == 0, 8, Daylit); }
            s.label = ""; s.Clear(35, V(6800, 0, -3300), V(8600, 0, -700), 1500); s.Clear(35, V(8300, 0, 300), V(8900, 0, -500), 2300); s.Tower(35, V(8600, 0, 4300), 2300, .95f); s.Tower(35, V(12600, 0, 900), 2000, .82f); s.Tower(35, V(4900, 0, 1500), 1900, .80f); s.Tower(35, V(11300, 0, -3600), 1500, .6f);
            s.Mark(20.7f, "一斉発射", "Launch"); s.Mark(25, "花冠", "Corolla"); s.Mark(30.5f, "追走", "Pursuit"); s.Mark(35, "静止", "Breath", .4f); s.Mark(38, "螺旋群", "Spiral packs"); s.Mark(44.4f, "連鎖", "Chain");
            static float g0(uint n, float a) => Stage.Noise(.5f, n) * a;
        }
        /// Launch phrase that melts into a following curve.
        static Vector3 Mix(Vector3 src, Vector3 lift, float t0, float T, float w, Vector3 follow) { float x = (w - t0) / T; var a = src + lift * (S01(x * .9f + .1f) * Mathf.Min(x * 1.4f + .05f, 2)); return Vector3.LerpUnclamped(a, follow, S5((x - .12f) / .95f)); }
        static Vector3 Weave(CraftSegment h, float w, float lag, float a, float rad, float tw, uint n, float t1)
        {
            float u = w - lag; var c = h.position(u); var d = (h.position(u + .05f) - h.position(u - .05f)).normalized; var e1 = Vector3.Cross(Vector3.up, d).normalized; var e2 = Vector3.Cross(d, e1); float sp = 1 + 5.5f * Mathf.Pow(Mathf.Clamp01(1 - (t1 - w) / 1.3f), 2); float r = rad * (.55f + .45f * Stage.Noise(w * .9f, n)) * sp, an = a + tw * w + 1.3f * Stage.Noise(w * .8f, n ^ 77u);
            return c + (e1 * Mathf.Cos(an) + e2 * (Mathf.Sin(an) * .75f)) * r + Stage.Noise3(w * 1.7f, n ^ 991u) * (rad * .28f);
        }

        // ---------------------------------------------------------------- 50-80  the corridor
        public static Vector3 Corridor(float w) { float q = w - W(50), bend = 1 - S5((q - 13.5f) / 5.5f); var f = Az(80); return V(-9000, 2350, 2600) + f * (210 * q) + Az(170) * (bend * (90 * Mathf.Sin(q * .33f) + 28 * Mathf.Sin(q * .83f + 1))) + Vector3.up * (46 * bend * Mathf.Sin(q * .41f + .6f) + q * 9); }
        void Breakthrough()
        {
            float w0 = W(50), wx = W(72.6f); Vector3 Dodge(float w) => Az(170) * (18 * Stage.Noise(w * .62f, 5u)) + Vector3.up * (13 * Stage.Noise(w * .55f, 9u));
            var h = Seg(50, 80, w => Corridor(w) + Dodge(w) * (1 - S5((w - wx + 1.4f) / 2.4f)) + Vector3.up * (120 * S5((w - wx) / 4)), .8f, .95f, 1.15f); h.wings = w => .72f + .28f * S01((w - wx + .2f) / .5f); h.thrust = w => 1 - .35f * S01((w - wx - .4f) / 1); h.roll = w => 70 * Stage.Noise(w * .7f, 21u) * (1 - S01((w - wx + 1.2f) / 1.4f)) + 360 * S5((w - W(63)) / 1.2f); hero.segments.Add(h);
            Tips(hero, 50.05f, 80, V(6.4f, .5f, -1.0f), White, .5f, 4, .6f); Vector3 Ring(float w, float a, float r) { var c = Corridor(w); var f = (Corridor(w + .05f) - c).normalized; var e = Vector3.Cross(Vector3.up, f).normalized; return c + (e * Mathf.Cos(a) + Vector3.Cross(f, e) * Mathf.Sin(a)) * r; }
            for (int i = 0; i < 118; i++) // walls: sooty below, translucent above so that the low sun can enter
            {
                float w = w0 - 1.5f + i * (wx - w0 + 1.6f) / 118; for (int k = 0; k < 5; k++) { var g = s.Random(20000 + i * 8 + k); float a = (k + g.F() * .9f) / 5 * Tau + i * .37f; float gate = i > 104 ? .92f : 1; float up = Mathf.Sin(a); var c = Color.Lerp(up < 0 ? Soot : Grey, new Color(.42f, .34f, .29f), g.F() * .6f); s.Bank(w - 11, 17, Ring(w, a, g.R(118, 176) * gate), g.R(52, 92), c, up > .8f && i % 3 != 0 ? 14 : 44, k == 0 && i % 5 == 0 ? .9f : 0, g.Dir() * .8f); }
            }
            s.label = "爆炎|Fire"; float beat = .625f; for (int i = 0; i < 33; i++) { var g = s.Random(23000 + i); float tf = 51.25f + i * beat; if (tf > 71.9f) break; float w = W(tf); float lead = g.R(.35f, .95f); var p = Ring(w + lead, g.F() * Tau, g.R(62, 105)); s.Burst(w, p, g.R(22, 40), Az(80) * 26, 1.15f, 7, i % 8 == 0, 5); if (i % 4 == 2) s.Burst(w + .16f, Ring(w - .35f, g.F() * Tau, g.R(75, 105)), g.R(34, 52), default, 1.2f, 8, false, 6); }
            s.label = "随伴|Companions"; s.Many(72, (i, u) => { var g = s.Random(24000 + i); float t0 = W(50.2f) + g.F() * 15, t1 = Mathf.Min(t0 + g.R(4, 7), wx + .6f), lag = g.R(-.7f, 1.6f), a = u * Tau, tw = g.R(.9f, 2.0f) * (g.F() < .5f ? -1 : 1), rad = g.R(30, 74); uint n = g.Next(); s.Path(t0, t1, w => { float q = w - lag; return Ring(q, a + tw * w + Stage.Noise(w, n), rad * (.75f + .25f * Stage.Noise(w * .9f, n ^ 5u))); }, Stage.Tint(Stage.White, i % 4 == 0 ? Color.Lerp(White, Orange, .6f) : new Color(.86f, .84f, .82f), 2.2f, 4.6f, .74f, TrackStyle.Spiral, 2), 200, 30, x => Mathf.Clamp01(x * 2) * Mathf.Clamp01((t1 - t0 - x) * 3)); });
            // the exit: a ring of vapour and everything that was chasing bursts into the open like a crown
            var ex = Corridor(wx); data.bursts.Add(new BurstGPU { pos = h.position(wx + .5f), t0 = wx + .5f, vel = Az(80) * 60, size = 46, life = 2.4f, style = 1, seed = 77001, color = Vector3.one, count = 300 }); for (int i = 0; i < 9; i++) { var g = s.Random(25000 + i); s.Burst(wx - .28f + i * .05f, ex + Vector3.Scale(g.Dir(), V(40, 90, 90)) - Az(80) * 25, g.R(34, 60), Az(80) * 60, 1.25f, 9, i == 0, 8); }
            s.label = "冠|Crown"; s.Many(72, (i, u) => { var g = s.Random(26000 + i); float t0 = wx - .15f + g.F() * .5f, T = g.R(3.2f, 5), a = u * Tau, sp = g.R(120, 250); var f = Az(80); var e = Az(170); s.Path(t0, t0 + T, w => { float q = w - t0; float r = 40 + sp * (1 - Mathf.Exp(-q * .9f)) * 1.1f; return ex + f * (190 * q - 9 * q * q) + (e * Mathf.Cos(a + q * .35f) + Vector3.up * Mathf.Sin(a + q * .35f)) * r + Vector3.down * (3.5f * q * q); }, Stage.Tint(Stage.White, Color.Lerp(White, Gold, .5f), 2.6f, 8, .78f, TrackStyle.Arc, 1), 210); });
            s.label = ""; s.Clear(64, Corridor(w0 - 3), Corridor(W(80) + 9), 1100); s.Clear(66, Corridor(wx), Corridor(wx) + Az(82) * 17000, 1500); s.Tower(75, Corridor(W(80) + 16) + Az(170) * 2600, 2200, .9f); s.Tower(75, Corridor(W(80) + 14) - Az(170) * 2500, 1900, .78f); s.Mark(51.25f, "突入", "Into the smoke"); s.Mark(63, "旋回", "Roll"); s.Mark(72.6f, "突破", "Breakthrough"); s.Mark(75, "金色", "Slow gold", .6f);
        }

        // ---------------------------------------------------------------- 80-110  figures that answer each other
        public static readonly Vector3 Q = new(-5000, 3600, -6000), QRing = new(-1500, 3900, -4200); static readonly Vector3 HelixA = new(-5900, 3700, -6500);
        static Vector3 Axis(float w) { float q = w - W(85); var f = Az(58, 2); return HelixA + f * (215 * q) + Az(148) * (60 * Mathf.Sin(q * .34f)) + Vector3.up * (30 * Mathf.Sin(q * .45f)); }
        static Vector3 Around(float w, float a, float r) { var c = Axis(w); var f = (Axis(w + .05f) - c).normalized; var e = Vector3.Cross(Vector3.up, f).normalized; return c + (e * Mathf.Cos(a) + Vector3.Cross(f, e) * Mathf.Sin(a)) * r; }
        public static Vector3 RingPoint(int k, float a, float r) { Vector3 e1 = k == 0 ? Vector3.right : k == 1 ? Vector3.up : Vector3.forward, e2 = k == 0 ? Vector3.up : k == 1 ? Vector3.forward : Vector3.right; var t = Quaternion.Euler(24, 38, 0); return QRing + t * ((e1 * (Mathf.Cos(a) * 1.55f) + e2 * Mathf.Sin(a)) * r); }
        void Counterpoint()
        {
            // rosette: eight motes trace a four-fold rose
            s.label = "薔薇窓|Rosette"; Color[] cs = { White, Blue, Orange }; float ra = W(78.2f), rb = W(86.4f); Vector3 Rose(float w, float ph, float R, float k, float turns) { float x = (w - ra) / (rb - ra) * turns * Tau, r = R * Mathf.Cos(k * x), a = x + ph; return Q + V(Mathf.Cos(a) * r, 46 * Mathf.Sin(x * k * 2 + ph), Mathf.Sin(a) * r); }
            for (int i = 0; i < 8; i++) { float ph = i * Tau / 8; drone[i].segments.Add(Seg(78.2f, 86.4f, w => Rose(w, ph, 460, 2, .5f), .5f, .9f)); Trail(drone[i], 78.3f, 86.3f, V(0, 0, -3), i % 2 == 0 ? White : Orange, 5.2f, 13, .9f, 4); }
            s.Many(24, (i, u) => { float ph = i % 24 * Tau / 24; s.Path(ra + .8f, rb - .6f, w => Rose(w, ph, 250, 3, .34f) + Vector3.up * 60, Stage.Tint(Stage.White, Blue, 3.0f, 11, .88f, TrackStyle.Ribbon, 1), 300); }, 1);
            // double helix, then a woven tube that the hero threads
            float r0 = 21; var hs = Seg(85, 97.2f, w => { float k = S01((w - W(90.2f)) / 1.2f); return Around(w, w * 2.9f, Mathf.Lerp(r0, 9, k)); }, .85f, .9f, .8f); hs.corkscrew = true; hero.segments.Add(hs); var rs = Seg(85, 97.2f, w => { float k = S01((w - W(91)) / 2.4f); return Around(w - .1f * k, w * 2.9f + Mathf.PI, Mathf.Lerp(r0, 128, k)); }, .5f, .9f, .8f); rs.corkscrew = true; rival.segments.Add(rs);
            Trail(hero, 85.02f, 91.4f, V(0, 0, -9), Color.Lerp(White, Blue, .35f), 2.1f, 8, .86f, 1.9f); Trail(rival, 85.02f, 97, V(0, 0, -6.4f), Red, 2.1f, 8, .86f, 1.9f);
            s.label = "格子|Lattice"; for (int i = 0; i < 48; i++) { int j = i; float dir = i % 2 == 0 ? 1 : -1, a = (i / 2) * Tau / 24; float t0 = W(88.6f) + (i % 4) * .05f; s.Path(t0, W(96.4f), w => Around(w + 1.15f, a + dir * w * .62f, 64 + 7 * Mathf.Sin(w * 2.1f + a * 3)), Stage.Tint(Stage.White, i % 2 == 0 ? White : i % 6 == 1 ? Orange : Blue, 2.0f, 6.5f, .84f, TrackStyle.Ribbon, i % 3), 310); }
            // three interlocked rings, each braided from three strands
            s.label = "三環|Three rings"; for (int k = 0; k < 3; k++) for (int st = 0; st < 3; st++) for (int i = 0; i < 16; i++) { int K = k, S = st; float a0 = i * Tau / 16, t0 = W(95.6f + k * .625f), T = 3.4f; s.Path(t0, t0 + T, w => { float x = (w - t0) / T, a = a0 + S5(x * .5f + .25f) * 1.55f; float br = 34 * Mathf.Sin(a * 8 + S * Tau / 3); var p = RingPoint(K, a, 760 + 34 * Mathf.Cos(a * 8 + S * Tau / 3)); var n = Vector3.Cross(RingPoint(K, a + .01f, 760) - RingPoint(K, a, 760), RingPoint(K, a, 760) - QRing).normalized; return p + n * br; }, Stage.Tint(Stage.White, cs[k], 8.0f, 15, .92f, TrackStyle.Ribbon, k), 320 + k); }
            var o1 = Seg(97.2f, 103.6f, w => { float a = (w - W(97.2f)) * .42f + .4f; return RingPoint(0, a, 560) + V(0, 60 * Mathf.Sin(a * 2), 0); }, .7f, .8f); o1.corkscrew = true; hero.segments.Add(o1); Tips(hero, 97.3f, 103.5f, V(6.4f, .5f, -1), White, .7f, 7, .7f); var o2 = Seg(97.2f, 103.6f, w => { float a = -(w - W(97.2f)) * .40f + 2.4f; return RingPoint(1, a, 560); }, .5f, .8f); o2.corkscrew = true; rival.segments.Add(o2); Tips(rival, 97.3f, 103.5f, V(4.5f, -.3f, -3.6f), Red, .7f, 7, .7f);
            // the slow crossing
            float wc = W(106); var X = QRing + V(300, 120, -300); var fx = Az(100, 3); var hc = Seg(103.6f, 110, w => X + fx * (205 * (w - wc)) + Vector3.up * (4.6f + 14 * Sq(w - wc)) + Az(10) * (16 * Sq(w - wc)), .95f, 1, 0); hc.roll = w => -78 * Bell(w, wc, .9f) * -1; hero.segments.Add(hc); var rc = Seg(103.6f, 110, w => X - fx * (205 * (w - wc)) - Vector3.up * (4.6f + 9 * Sq(w - wc)) + Az(10) * (12 * Sq(w - wc)), .5f, 1, 0); rc.roll = w => 82 * Bell(w, wc, .9f); rival.segments.Add(rc);
            Tips(hero, 103.7f, 110, V(6.4f, .5f, -1), White, .42f, 4, .7f); Tips(rival, 103.7f, 110, V(4.5f, -.3f, -3.6f), Red, .42f, 4, .7f); s.Light(wc - .02f, .4f, X, new Vector3(1, .9f, .8f) * 700, 2.2f, .02f); data.bursts.Add(new BurstGPU { pos = X, t0 = wc, vel = fx * 40, size = 11, life = 1.1f, heat = .8f, style = 3, seed = 5151, color = Vector3.one, count = 130 });
            s.label = "散開|Scatter"; s.Many(120, (i, u) => { var g = s.Random(33000 + i); float t0 = W(100.5f) + g.F() * 5, T = g.R(3.4f, 5.4f), a = u * Tau; float R = g.R(500, 1300); float y0 = g.R(-420, 620), sw = g.R(.7f, 1.5f) * (i % 2 == 0 ? 1 : -1); s.Path(t0, t0 + T, w => { float x = (w - t0) / T; float an = a + sw * x; return QRing + V(Mathf.Cos(an) * R, y0 + 240 * Mathf.Sin(x * 3.1f + a), Mathf.Sin(an) * R) * (1 + .12f * x); }, Stage.Tint(Stage.White, i % 3 == 0 ? Color.Lerp(White, Blue, .6f) : i % 3 == 1 ? Color.Lerp(White, Orange, .55f) : White, 2.6f, 6, .76f, TrackStyle.Arc, i % 3), 330); });
            s.label = ""; s.Clear(82, Q, Q, 2100); s.Clear(82, Q, Q, 1700, 2); s.Clear(90, Axis(W(84)), Axis(W(99)), 1200); s.Clear(100, QRing, QRing, 2300); s.Tower(100, QRing + V(-3000, 0, 3300), 2100, .82f); s.Tower(100, QRing + V(3700, 0, 1500), 1900, .72f); s.Tower(100, QRing + V(1600, 0, -4100), 1700, .66f);
            s.Mark(80, "薔薇窓", "Rosette"); s.Mark(86, "二重螺旋", "Double helix"); s.Mark(92, "格子回廊", "Lattice"); s.Mark(99, "三つの環", "Three rings"); s.Mark(106, "交差", "The crossing");
        }
        static float Sq(float x) => x * x;

        // ---------------------------------------------------------------- 110-150  to the edge of the sky
        public static readonly Vector3 Root = new(2000, 2600, 9000); public const float Top = 13600;
        public static Vector3 Climb(float w) { float x = Mathf.Clamp((w - W(110)) / (W(150) - W(110)), -.05f, 1.05f); float y = 60 + 11640 * .016f * Mathf.Log(1 + Mathf.Exp((x - .0535f) / .016f)); float r = 60 + 130 * x; float a = w * .55f; float lead = 420 * Mathf.Exp(-x * 26); return Root + V(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r) - Az(40) * lead; }
        void Ascension()
        {
            var h = Seg(110, 150, Climb, .9f, 1, .6f); h.upHint = Az(200) + Vector3.up * .2f; h.wings = w => Mathf.Lerp(.85f, .12f, S01((w - W(112)) / 4)) + .8f * S01((w - W(139)) / 3); h.roll = w => 360 * S5((w - W(121)) / 3) + 360 * S5((w - W(131)) / 3.5f); hero.segments.Add(h); Trail(hero, 110.05f, 148, V(0, 0, -9), White, 4.2f, 17, .86f, 4);
            for (int i = 0; i < 2; i++) { float ph = i * Mathf.PI; escort[i].segments.Add(Seg(110, 141, w => { var c = Climb(w - .5f); float a = w * .9f + ph, r = 34 + 5 * (w - W(110)); return c + V(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r); }, .5f, .9f, .6f)); escort[i].segments[^1].upHint = Az(200); Trail(escort[i], 110.05f, 141, V(0, 0, -6), i == 0 ? Blue : Orange, 3.0f, 15, .84f, 3.6f); }
            // a trunk that opens like a trumpet: every trail keeps its own angle, all share one twist
            s.label = "光樹|Trunk"; s.Many(560, (i, u) => {
                var g = s.Random(40000 + i); float q = (i * .38196601f) % 1; float t0 = W(111.2f) + q * 27, T = g.R(5.2f, 7.4f); float a0 = u * Tau; float y0 = Climb(t0).y - Root.y - g.R(150, 520); if (y0 < -900) y0 = -900; float vy = g.R(285, 330) * Mathf.Lerp(1, .9f, q); float open = g.R(.55f, 1.25f); uint n = g.Next();
                s.Path(t0, t0 + T, w => { float d = w - t0, y = y0 + vy * d; float x = Mathf.Clamp01(y / 11600); float r = 110 + 175 * open + 1900 * Mathf.Pow(x, 1.75f) * open + 30 * Stage.Noise(d * .8f, n); float a = a0 + y * .00175f + .10f * Stage.Noise(d * .6f, n ^ 3u); return Root + V(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r); }, Stage.Tint(Stage.White, i % 9 == 0 ? Blue : i % 9 == 4 ? Orange : i % 9 == 7 ? Gold : White, 3.4f + 3.4f * q, 11 + 5 * q, .84f, TrackStyle.Spiral, i % 3), 400, 20); });
            s.label = "菊|Chrysanthemum"; var ct = Root + V(0, 11000, 0); for (int ring = 0; ring < 4; ring++) { int k = ring; s.Many(68, (i, u) => { var g = s.Random(43000 + k * 200 + i); float t0 = W(140.6f) + k * .625f, T = 8.4f - k * .625f; float a = u * Tau + k * .4f, el = Mathf.Lerp(72, -14, k / 3f) + g.S() * 5; var d = Az(a * Mathf.Rad2Deg, el); float R = Mathf.Lerp(1350, 2250, k / 3f) * g.R(.95f, 1.05f); s.Path(t0, t0 + T, w => { float x = w - t0, e = 1 - Mathf.Exp(-x * .42f); var side = Vector3.Cross(Vector3.up, d).normalized; return ct + d * (90 + R * e) + side * (170 * e * e) + Vector3.down * (15 * x * x); }, Stage.Tint(Stage.White, k == 0 ? White : k == 1 ? Gold : k == 2 ? Orange : Blue, 7.5f, 8.5f, .84f, TrackStyle.Arc, k % 3), 410 + k, 20); }); s.Burst(W(140.6f) + k * .625f, ct + Vector3.up * (k * 20), 70 + k * 10, default, 1.1f, 5, true, 0, null, 2.4f); }
            s.label = ""; s.Clear(115, Root - Az(40) * 900, Root, 1700); s.Tower(115, Root + V(-3600, 0, 2900), 2300, .92f); s.Tower(115, Root + V(4200, 0, 3300), 2100, .8f); s.Tower(115, Root + V(-1500, 0, -4600), 2000, .75f); s.Mark(110, "引き起こし", "Pull up"); s.Mark(121, "光樹", "The trunk"); s.Mark(132, "成層圏へ", "Into thin air", .5f); s.Mark(140.6f, "菊", "Chrysanthemum");
        }

        // ---------------------------------------------------------------- 150-175  see LightForms
        public static readonly Vector3 Heart = new(2000, 14500, 9000);
        void Infinity()
        {
            var h = Seg(150, 173.4f, w => { float q = w - W(150), a = q * .30f + 1.0f, r = Mathf.Lerp(620, 90, S01((q - 14) / 9)); return Heart + V(Mathf.Cos(a) * r, 150 * Mathf.Sin(q * .37f), Mathf.Sin(a) * r); }, 1, .8f); hero.segments.Add(h); Tips(hero, 150.05f, 173, V(6.4f, .5f, -1), Gold, .8f, 6, .5f); s.Mark(150, "渦", "Vortex"); s.Mark(157, "結び目", "Torus knot"); s.Mark(163, "編環", "Braided rings"); s.Mark(168, "花", "Flower"); s.Mark(175, "一点", "One light", .4f);
        }
    }
}
