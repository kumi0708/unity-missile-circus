using System;
using UnityEngine;

namespace MissileCircus
{
    /// Authoring helpers used by Score: turns small functions of time into compact sampled tracks.
    public sealed class Stage
    {
        public readonly ShowData d; public int chapter; readonly uint seed; int nextId; public float rank; public string label = "";
        public Stage(ShowData d) { this.d = d; seed = d.seed; }
        public static float W(float film) => TimeWarp.ToWorld(film);
        public static float S01(float x) { x = Mathf.Clamp01(x); return x * x * (3 - 2 * x); }
        public static float S5(float x) { x = Mathf.Clamp01(x); return x * x * x * (x * (x * 6 - 15) + 10); }
        public Rng Random(int salt) => new(Rng.Hash(seed ^ (uint)(chapter * 7919 + salt * 104729)));
        /// Smooth one dimensional noise in [-1,1].
        public static float Noise(float x, uint s) { int i = Mathf.FloorToInt(x); float f = x - i; f = f * f * f * (f * (f * 6 - 15) + 10); float H(int k) => (Rng.Hash((uint)(k + 100000) * 2654435761u ^ s) & 0xffffff) / 8388607.5f - 1; return Mathf.Lerp(H(i), H(i + 1), f); }
        public static Vector3 Noise3(float x, uint s) => new(Noise(x, s), Noise(x, s ^ 0xA511E9B3u), Noise(x, s ^ 0x63D83595u));

        /// Repeats f(i, u) with golden-ratio spacing: every prefix is evenly spread, so lower quality levels thin a figure without breaking it.
        public void Many(int high, Action<int, float> f, float ultra = 1.85f) { int n = Mathf.RoundToInt(high * ultra); for (int i = 0; i < n; i++) { rank = i / (float)high; f(i, Mathf.Repeat(i * .6180339887f, 1)); } rank = 0; }
        /// Cloud placement in world space as seen at film time t (the deck drifts with the wind).
        public void Clear(float t, Vector3 a, Vector3 b, float r, int type = 0) { var o = Wind(t); d.stamps.Add(new CloudStamp { a = new Vector2(a.x, a.z) + o, b = new Vector2(b.x, b.z) + o, radius = r, type = type }); }
        public void Tower(float t, Vector3 p, float r, float height) { var o = Wind(t); var q = new Vector2(p.x, p.z) + o; d.stamps.Add(new CloudStamp { a = q, b = q, radius = r, height = height, type = 1 }); }
        public static Vector2 Wind(float t) => new(t * 6 + 5200, t * 2.5f + 1200);

        public struct Style
        {
            public TrackStyle style; public Color smoke; public float width, density, life, glow, spread, spacing; public bool missile, smokeOn; public int mesh; public float scale;
            public Style With(Action<Style[]> f) { var a = new[] { this }; f(a); return a[0]; }
        }
        public static readonly Style White = new() { style = TrackStyle.Direct, smoke = new Color(.97f, .98f, 1), width = 3.4f, density = .82f, life = 9, glow = 1, spread = .55f, spacing = 4.2f, missile = true, smokeOn = true, mesh = 0, scale = 1 };
        public static Style Tint(Style s, Color c, float width = 0, float life = 0, float density = 0, TrackStyle? st = null, int mesh = -1) { s.smoke = c; if (width > 0) s.width = width; if (life > 0) s.life = life; if (density > 0) s.density = density; if (st.HasValue) s.style = st.Value; if (mesh >= 0) s.mesh = mesh; return s; }

        /// Samples f over world time [w0,w1]. emit(s) shapes smoke density along the path (s = seconds since start).
        public Track Path(float w0, float w1, Func<float, Vector3> f, in Style st, int group, float rate = 30, Func<float, float> emit = null)
        {
            int n = Mathf.Max(4, Mathf.CeilToInt((w1 - w0) * rate) + 2); int first = d.samples.Count; var b = new Bounds(f(w0), Vector3.zero); float len = 0; Vector3 prev = b.center;
            for (int i = 0; i < n; i++) { float s = i / rate; var p = f(w0 + s); float e = emit != null ? emit(s) : Mathf.Clamp01(s * 5) * Mathf.Clamp01((w1 - w0 - s) * 3); d.samples.Add(new Vector4(p.x, p.y, p.z, e)); b.Encapsulate(p); len += (p - prev).magnitude; prev = p; }
            float speed = Mathf.Max(20, len / ((n - 1) / rate)); int id = nextId++; float step = Mathf.Clamp(st.spacing / speed, .004f, .2f);
            var t = new Track { id = id, group = group, chapter = chapter, bounds = b, missile = st.missile, smoke = st.smokeOn, mesh = st.mesh, scale = st.scale <= 0 ? 1 : st.scale, rank = rank, label = label,
                gpu = new TrackGPU { t0 = w0, t1 = w1, rate = rate, life = st.life, first = first, count = n, style = (int)st.style, seed = Rng.Hash(seed + (uint)id * 7907u), width = st.width, density = st.density, glow = st.glow, step = step, color = new Vector3(st.smoke.r, st.smoke.g, st.smoke.b), spread = st.spread } };
            d.tracks.Add(t); if (st.smokeOn) d.smokeEvents += (long)((w1 - w0) / step); if (st.missile) d.missileTracks++; return t;
        }

        public void Burst(float w, Vector3 p, float size, Vector3 vel = default, float heat = 1, float life = 7, bool ring = false, int debris = 5, Color? tint = null, float light = 1)
        {
            uint s = Rng.Hash(seed ^ (uint)(d.bursts.Count * 2654435 + 77)); var r = new Rng(s); Color c = tint ?? Color.white; var cv = new Vector3(c.r, c.g, c.b);
            d.bursts.Add(new BurstGPU { pos = p, t0 = w, vel = vel, size = size, life = life, heat = heat, style = 0, seed = s, color = cv, count = Mathf.Clamp(size * 7, 90, 340) });
            d.bursts.Add(new BurstGPU { pos = p, t0 = w, vel = vel * .6f, size = size * 1.6f, life = 1.7f, heat = heat, style = 3, seed = s ^ 0xABCD, color = cv, count = Mathf.Clamp(size * 3.2f, 48, 160) });
            if (ring) d.bursts.Add(new BurstGPU { pos = p, t0 = w, vel = vel, size = size * 1.5f, life = 1.6f, heat = 0, style = 1, seed = s ^ 0x1234, color = Vector3.one, count = 160 });
            d.smokeEvents += (long)(size * 10); d.lights.Add(new LightEvent { time = w, duration = 1.5f, radius = size * .9f, position = p + vel * .1f, color = new Vector3(1, .47f, .16f) * (size * size * 42 * heat * light), attack = .035f });
            for (int i = 0; i < debris; i++) // smoking fragments draw little arcs out of the fireball
            {
                var v = (r.Dir() + Vector3.up * .35f) * size * r.R(1.6f, 3.6f) + vel * .5f; float k = r.R(.7f, 1.2f), T = r.R(1.1f, 2.2f); Vector3 P(float q) { float x = q - w, e = 1 - Mathf.Exp(-k * x); return p + v * (e / k) + Vector3.down * (4.9f * x * x); }
                Path(w, w + T, P, new Style { style = TrackStyle.Debris, smoke = new Color(.75f, .72f, .7f), width = size * .045f + .5f, density = .62f, life = r.R(2, 3.4f), glow = 1, spread = .5f, spacing = 1.6f + size * .03f, smokeOn = true, mesh = -1 }, 900, 20, s2 => Mathf.Clamp01(1 - s2 / T));
            }
        }
        public void Bank(float w, float life, Vector3 p, float size, Color c, int count, float heat = 0, Vector3 vel = default)
        { d.bursts.Add(new BurstGPU { pos = p, t0 = w, vel = vel, size = size, life = life, heat = heat, style = 2, seed = Rng.Hash(seed ^ (uint)(d.bursts.Count * 977 + 13)), color = new Vector3(c.r, c.g, c.b), count = count }); d.smokeEvents += count; }
        public void Light(float w, float dur, Vector3 p, Vector3 c, float radius, float attack = .1f) => d.lights.Add(new LightEvent { time = w, duration = dur, position = p, color = c, radius = radius, attack = attack });
        public void Mark(float film, string ja, string en, float strength = 1) => d.markers.Add(new Marker { time = film, ja = ja, en = en, strength = strength });
        public void Finish() { /* tracks are streamed by start time */ d.tracks.Sort((a, b) => a.gpu.t0 != b.gpu.t0 ? a.gpu.t0.CompareTo(b.gpu.t0) : a.id.CompareTo(b.id)); d.markers.Sort((a, b) => a.time.CompareTo(b.time)); }
    }
}
