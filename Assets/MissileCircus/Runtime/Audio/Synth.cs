using System;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;
using static Unity.Mathematics.math;

namespace MissileCircus
{
    public enum Inst { Pad, Strings, Brass, Piano, Bass, Sub, Taiko, Snare, Hat, Choir, Pluck, Riser, Boom, Glass, Crash, Heart, Whoosh, Swell }
    /// One sounding event. t and dur in seconds of film time, a and b are instrument specific.
    public struct Note { public float t, dur, freq, vel, pan, a, b; public Inst inst; public int bus; public uint seed; }

    /// Oscillators, filters and instruments. Every note is a pure function of its own start, so bars can be rendered on any thread in any order.
    [BurstCompile(FloatMode = FloatMode.Fast, FloatPrecision = FloatPrecision.Low)]
    public unsafe struct SynthJob : IJobParallelFor
    {
        public const int Rate = 48000; const float Dt = 1f / Rate, Tau = 6.28318530718f;
        [ReadOnly] public NativeArray<Note> notes; [NativeDisableUnsafePtrRestriction] public float* dry, wet, hits; public int chunk, frames;

        struct Svf { float a, b; public float Low(float x, float f, float q) { float g = tan(PI * min(f, 20000) * Dt), k = 1 / q, a1 = 1 / (1 + g * (g + k)), a2 = g * a1, a3 = g * a2, v3 = x - b, v1 = a1 * a + a2 * v3, v2 = b + a2 * a + a3 * v3; a = 2 * v1 - a; b = 2 * v2 - b; return v2; }
            public float Band(float x, float f, float q) { float g = tan(PI * min(f, 20000) * Dt), k = 1 / q, a1 = 1 / (1 + g * (g + k)), a2 = g * a1, a3 = g * a2, v3 = x - b, v1 = a1 * a + a2 * v3, v2 = b + a2 * a + a3 * v3; a = 2 * v1 - a; b = 2 * v2 - b; return v1 * k; }
            public float High(float x, float f, float q) { float g = tan(PI * min(f, 20000) * Dt), k = 1 / q, a1 = 1 / (1 + g * (g + k)), a2 = g * a1, a3 = g * a2, v3 = x - b, v1 = a1 * a + a2 * v3, v2 = b + a2 * a + a3 * v3; a = 2 * v1 - a; b = 2 * v2 - b; return x - k * v1 - v2; } }
        static float Saw(ref float p, float dt) { p += dt; p -= floor(p); float y = 2 * p - 1; if (p < dt) { float t = p / dt; y -= t + t - t * t - 1; } else if (p > 1 - dt) { float t = (p - 1) / dt; y -= t * t + t + t + 1; } return y; }
        static float Sin(ref float p, float dt) { p += dt; p -= floor(p); return sin(p * Tau); }
        static float Noise(ref uint s) { s ^= s << 13; s ^= s >> 17; s ^= s << 5; return (int)s * 4.6566129e-10f; }
        static float Smooth(float x) { x = saturate(x); return x * x * (3 - 2 * x); }

        public static float Tail(Inst i) => i switch { Inst.Pad => 2.2f, Inst.Choir => 1.8f, Inst.Strings => .25f, Inst.Brass => .35f, Inst.Piano => 6f, Inst.Bass => .15f, Inst.Sub => .3f, Inst.Taiko => 1.6f, Inst.Snare => .6f, Inst.Hat => .5f, Inst.Pluck => 1.8f, Inst.Riser => .12f, Inst.Boom => 5.5f, Inst.Glass => 1.6f, Inst.Crash => 5f, Inst.Heart => .7f, Inst.Whoosh => .1f, Inst.Swell => .1f, _ => 1 };

        public void Execute(int c)
        {
            int a = c * chunk, b = min(frames, a + chunk); float ta = a * Dt, tb = b * Dt;
            for (int i = 0; i < notes.Length; i++) { var n = notes[i]; if (n.t >= tb) break; if (n.t + n.dur + Tail(n.inst) <= ta) continue; Play(n, a, b); }
        }

        void Play(in Note n, int from, int to)
        {
            int s0 = (int)round(n.t * Rate), len = (int)((n.dur + Tail(n.inst)) * Rate); int e = min(to, s0 + len); float* o = n.bus == 0 ? dry : n.bus == 1 ? wet : hits; uint rs = n.seed * 2654435761u + 12345u; if (rs == 0) rs = 1;
            float pl = cos((n.pan + 1) * PI * .25f) * n.vel, pr = sin((n.pan + 1) * PI * .25f) * n.vel, f = n.freq * Dt; Svf q0 = default, q1 = default, q2 = default, q3 = default, q4 = default, q5 = default; float* ph = stackalloc float[8]; for (int i = 0; i < 8; i++) ph[i] = Noise(ref rs) * .5f + .5f;
            switch (n.inst)
            {
                case Inst.Pad: // seven detuned saws, a slow filter that breathes
                    for (int s = s0; s < e; s++) { float t = (s - s0) * Dt, env = Smooth(t / max(.05f, n.a)) * (t > n.dur ? Smooth(1 - (t - n.dur) / 2.2f) : 1); float c = Saw(ref ph[0], f), l = Saw(ref ph[1], f * 1.0046f) + Saw(ref ph[2], f * .9921f) + .6f * Saw(ref ph[5], f * 2.003f), r = Saw(ref ph[3], f * .9957f) + Saw(ref ph[4], f * 1.0083f) + .6f * Saw(ref ph[6], f * 1.997f); float cut = (n.b * (.55f + .45f * env) * (1 + .22f * sin(t * .9f + ph[7] * Tau))); l = q0.Low(l + c, cut, .7f); r = q1.Low(r + c, cut * 1.07f, .7f); if (s >= from) { o[s * 2] += l * env * pl * .16f; o[s * 2 + 1] += r * env * pr * .16f; } }
                    break;
                case Inst.Strings: // bowed or short, depending on dur; a sets brightness
                    for (int s = s0; s < e; s++) { float t = (s - s0) * Dt, rel = t > n.dur ? exp(-(t - n.dur) * 22) : 1, env = saturate(t * 90) * (.32f + .68f * exp(-t * 7)) * rel; float vib = 1 + .0025f * sin(t * 34) * saturate(t * 2 - .3f); float l = Saw(ref ph[0], f * vib) + Saw(ref ph[1], f * 1.0035f * vib), r = Saw(ref ph[2], f * .9965f * vib) + Saw(ref ph[3], f * 1.0015f * vib); float cut = 380 + n.a * (.25f + .75f * exp(-t * 11)) + n.freq * 1.5f; l = q0.Low(l, cut, .9f); r = q1.Low(r, cut, .9f); if (s >= from) { o[s * 2] += l * env * pl * .30f; o[s * 2 + 1] += r * env * pr * .30f; } }
                    break;
                case Inst.Brass: // the filter opens after the lip does
                    for (int s = s0; s < e; s++) { float t = (s - s0) * Dt, rel = t > n.dur ? exp(-(t - n.dur) * 13) : 1, env = Smooth(t / .055f) * (.78f + .22f * exp(-t * 5)) * rel; float vib = 1 + .004f * sin(t * 33) * saturate(t * 1.6f - .5f) - .018f * exp(-t * 42); float l = Saw(ref ph[0], f * vib) + .7f * Saw(ref ph[1], f * 1.0052f * vib) + .45f * Saw(ref ph[4], f * .5f * vib), r = Saw(ref ph[2], f * .9968f * vib) + .7f * Saw(ref ph[3], f * 1.0021f * vib) + .45f * Saw(ref ph[5], f * .5012f * vib); float cut = n.freq * 1.3f + n.a * (Smooth(t / .11f) * (.45f + .55f * exp(-t * 2.2f))) * rel; l = tanh(q0.Low(l, cut, 1.1f) * 1.4f); r = tanh(q1.Low(r, cut, 1.1f) * 1.4f); if (s >= from) { o[s * 2] += l * env * pl * .34f; o[s * 2 + 1] += r * env * pr * .34f; } }
                    break;
                case Inst.Piano: // soft felt hammers: decaying, slightly stretched partials
                    for (int s = s0; s < e; s++) { float t = (s - s0) * Dt, damp = t > n.dur ? exp(-(t - n.dur) * 1.4f) : 1, y = 0, z = 0; for (int k = 1; k <= 7; k++) { float r = k * sqrt(1 + .0004f * k * k), am = exp(-t * (.42f + .30f * k + n.freq * .0009f)) / pow(k, 1.55f + (1 - n.a) * .8f); y += am * sin(Tau * n.freq * r * t); z += am * sin(Tau * n.freq * r * 1.0007f * t + k); } float ham = Noise(ref rs) * exp(-t * 170) * .10f; float at = saturate(t * 400) * damp; if (s >= from) { o[s * 2] += (q0.Low(y + ham, 5200, .7f)) * at * pl * .52f; o[s * 2 + 1] += (q1.Low(z + ham, 5200, .7f)) * at * pr * .52f; } }
                    break;
                case Inst.Bass:
                    for (int s = s0; s < e; s++) { float t = (s - s0) * Dt, rel = t > n.dur ? exp(-(t - n.dur) * 38) : 1; float x = Saw(ref ph[0], f) + .8f * Saw(ref ph[1], f * 1.006f) + 1.1f * sin(Tau * n.freq * t); x = q0.Low(x, n.freq * 1.6f + n.a * exp(-t * 8), 1.6f); x = tanh(x * 1.7f) * saturate(t * 220) * rel * (.6f + .4f * exp(-t * 5)); if (s >= from) { o[s * 2] += x * pl * .42f; o[s * 2 + 1] += x * pr * .42f; } }
                    break;
                case Inst.Sub:
                    for (int s = s0; s < e; s++) { float t = (s - s0) * Dt, env = Smooth(t / max(.02f, n.a)) * (t > n.dur ? Smooth(1 - (t - n.dur) / .3f) : 1); float x = sin(Tau * n.freq * t); x = tanh(x * 1.3f) * env; if (s >= from) { o[s * 2] += x * pl * .5f; o[s * 2 + 1] += x * pr * .5f; } }
                    break;
                case Inst.Taiko: // membrane modes, skin noise and a falling pitch
                    { float p = 0, p1 = 0, p2 = 0; for (int s = s0; s < e; s++) { float t = (s - s0) * Dt; float fr = n.freq * (1 + 1.5f * exp(-t * 34)); float x = Sin(ref p, fr * Dt) * exp(-t * (4.2f + n.a * 5)) + .42f * Sin(ref p1, fr * 1.594f * Dt) * exp(-t * 11) + .25f * Sin(ref p2, fr * 2.136f * Dt) * exp(-t * 16); float nz = Noise(ref rs); x += q0.Low(nz, 2600, .8f) * exp(-t * 52) * .9f + q1.Band(nz, 420, 1.2f) * exp(-t * 14) * .35f; x = tanh(x * 1.5f); if (s >= from) { o[s * 2] += x * pl * .62f; o[s * 2 + 1] += x * pr * .62f; } } }
                    break;
                case Inst.Snare:
                    { float p = 0; for (int s = s0; s < e; s++) { float t = (s - s0) * Dt; float nz = Noise(ref rs), nz2 = Noise(ref rs); float bd = Sin(ref p, (n.freq + 90 * exp(-t * 50)) * Dt) * exp(-t * 20) * .6f; float ev = exp(-t * (n.a > 0 ? n.a : 13)); float l = q0.Band(nz, 2100, .6f) * ev * 1.3f + bd, r = q1.Band(nz2, 2350, .6f) * ev * 1.3f + bd; if (s >= from) { o[s * 2] += tanh(l * 1.4f) * pl * .5f; o[s * 2 + 1] += tanh(r * 1.4f) * pr * .5f; } } }
                    break;
                case Inst.Hat:
                    for (int s = s0; s < e; s++) { float t = (s - s0) * Dt; float nz = Noise(ref rs); float x = q0.High(nz, 7800, .8f) * exp(-t * (n.a > 0 ? n.a : 55)); if (s >= from) { o[s * 2] += x * pl * .30f; o[s * 2 + 1] += x * pr * .30f; } }
                    break;
                case Inst.Choir: // glottal saws through three vowel formants, a = attack, b = vowel (0 oo, 1 ah)
                    for (int s = s0; s < e; s++) { float t = (s - s0) * Dt, env = Smooth(t / max(.08f, n.a)) * (t > n.dur ? Smooth(1 - (t - n.dur) / 1.8f) : 1); float v1 = 1 + .0055f * sin(t * 31 + 1) * saturate(t), v2 = 1 + .005f * sin(t * 35.5f) * saturate(t); float x = Saw(ref ph[0], f * v1) + Saw(ref ph[1], f * 1.006f * v2) + Noise(ref rs) * .05f, y = Saw(ref ph[2], f * .994f * v2) + Saw(ref ph[3], f * 1.003f * v1) + Noise(ref rs) * .05f; float F1 = lerp(330, 740, n.b), F2 = lerp(760, 1180, n.b), F3 = 2650; float l = q0.Band(x, F1, 4) + .62f * q1.Band(x, F2, 6) + .26f * q2.Band(x, F3, 8), r = q3.Band(y, F1 * 1.03f, 4) + .62f * q4.Band(y, F2 * .98f, 6) + .26f * q5.Band(y, F3 * 1.03f, 8); if (s >= from) { o[s * 2] += l * env * pl * .55f; o[s * 2 + 1] += r * env * pr * .55f; } }
                    break;
                case Inst.Pluck: // Karplus-Strong string
                    { int N = clamp((int)(Rate / n.freq), 8, 2000); float* ring = stackalloc float[2048]; float lp = 0; for (int i = 0; i < N; i++) { lp += (Noise(ref rs) - lp) * (.25f + .6f * n.a); ring[i] = lp * 2; } int w = 0; float y = 0, fb = pow(.001f, 1 / (n.freq * (1.1f + n.b))); for (int s = s0; s < e; s++) { float t = (s - s0) * Dt; int nx = w + 1 == N ? 0 : w + 1; y = ring[w]; ring[w] = (ring[w] * .5f + ring[nx] * .5f) * fb; w = nx; float x = y * saturate((n.dur + 1.8f - t) * 20); if (s >= from) { o[s * 2] += x * pl * .75f; o[s * 2 + 1] += x * pr * .75f; } } }
                    break;
                case Inst.Riser: // filtered noise and a climbing cluster, a = end pitch ratio
                    for (int s = s0; s < e; s++) { float t = (s - s0) * Dt, u = saturate(t / n.dur), env = u * u * (t > n.dur ? saturate(1 - (t - n.dur) / .1f) : 1); float nz = Noise(ref rs), nz2 = Noise(ref rs); float cut = 260 * pow(26, u); float g = f * pow(n.a, u * u); float tone = (Saw(ref ph[0], g) + Saw(ref ph[1], g * 1.011f) + Saw(ref ph[2], g * 1.498f)) * .12f * n.b; float l = q0.Band(nz + tone * 3, cut, 1.4f), r = q1.Band(nz2 + tone * 3, cut * 1.08f, 1.4f); float trem = 1 - .45f * u * (sin(t * Tau * lerp(3, 12.8f, u)) * .5f + .5f); if (s >= from) { o[s * 2] += (l + tone) * env * trem * pl * .8f; o[s * 2 + 1] += (r + tone) * env * trem * pr * .8f; } }
                    break;
                case Inst.Boom: // sub drop, body and a long dark tail, a = size
                    { float p = 0, p1 = 0; for (int s = s0; s < e; s++) { float t = (s - s0) * Dt; float fr = n.freq * (1 + 3.2f * exp(-t * 18)); float x = Sin(ref p, fr * Dt) * exp(-t * 1.7f) * 1.1f + Sin(ref p1, fr * 1.48f * Dt) * exp(-t * 4.5f) * .5f; float nz = Noise(ref rs), nz2 = Noise(ref rs); float cut = 90 + 5200 * exp(-t * 7) + 700 * exp(-t * 1.6f), ne = exp(-t * 1.25f) * n.a; float l = q0.Low(nz, cut, .8f) * ne, r = q1.Low(nz2, cut, .8f) * ne; float cr = q2.High(nz, 3000, .7f) * exp(-t * 60) * .5f; float at = saturate(t * 700); if (s >= from) { o[s * 2] += tanh((x + l * 1.6f + cr) * 1.3f) * at * pl * .72f; o[s * 2 + 1] += tanh((x + r * 1.6f + cr) * 1.3f) * at * pr * .72f; } } }
                    break;
                case Inst.Glass:
                    for (int s = s0; s < e; s++) { float t = (s - s0) * Dt, env = saturate(t * 160) * exp(-t * (n.a > 0 ? n.a : 3.2f)); float m = sin(Tau * n.freq * 3.997f * t) * exp(-t * 9) * 1.1f; float l = sin(Tau * n.freq * t + m) + .22f * sin(Tau * n.freq * 2.002f * t), r = sin(Tau * n.freq * 1.0011f * t + m) + .22f * sin(Tau * n.freq * 3.004f * t) * exp(-t * 4); if (s >= from) { o[s * 2] += l * env * pl * .30f; o[s * 2 + 1] += r * env * pr * .30f; } }
                    break;
                case Inst.Crash:
                    for (int s = s0; s < e; s++) { float t = (s - s0) * Dt; float m = 0; m += sign(sin(t * 2 * 1163)) + sign(sin(t * 3 * 1487)) + sign(sin(t * 4 * 1913)) + sign(sin(t * 5 * 2297)); float nz = Noise(ref rs), nz2 = Noise(ref rs); float ev = exp(-t * n.a) * saturate(t * 900); float l = q0.High(nz + m * .10f, 3400 + 2600 * exp(-t * 3), .7f), r = q1.High(nz2 + m * .10f, 3700 + 2600 * exp(-t * 3), .7f); if (s >= from) { o[s * 2] += l * ev * pl * .24f; o[s * 2 + 1] += r * ev * pr * .24f; } }
                    break;
                case Inst.Heart:
                    { float p = 0; for (int s = s0; s < e; s++) { float t = (s - s0) * Dt; float x = Sin(ref p, n.freq * (1 + .8f * exp(-t * 40)) * Dt) * exp(-t * 9) * saturate(t * 200); if (s >= from) { o[s * 2] += x * pl; o[s * 2 + 1] += x * pr; } } }
                    break;
                case Inst.Whoosh: // a = where the pass is (0..1), b = travel from left to right
                    for (int s = s0; s < e; s++) { float t = (s - s0) * Dt, u = saturate(t / n.dur), d = (u - n.a) * 7, env = 1 / (1 + d * d) * Smooth(u * 12) * Smooth((1 - u) * 6); float nz = Noise(ref rs); float cut = n.freq * (1.9f - 1.1f * Smooth((u - n.a) * 5 + .5f)) * (.35f + 1.1f * env); float x = q0.Band(nz, cut, .9f) + .7f * q1.Low(nz, 210 + 600 * env, .8f); float pan = clamp((u - n.a) * 3.5f * n.b, -1, 1); if (s >= from) { o[s * 2] += x * env * n.vel * cos((pan + 1) * PI * .25f) * 1.5f; o[s * 2 + 1] += x * env * n.vel * sin((pan + 1) * PI * .25f) * 1.5f; } }
                    break;
                case Inst.Swell: // reversed cymbal
                    for (int s = s0; s < e; s++) { float t = (s - s0) * Dt, env = exp(-(n.dur - min(t, n.dur)) * n.a) * (t > n.dur ? saturate(1 - (t - n.dur) / .08f) : 1); float nz = Noise(ref rs), nz2 = Noise(ref rs); float l = q0.High(nz, 2600, .7f), r = q1.High(nz2, 2900, .7f); if (s >= from) { o[s * 2] += l * env * pl * .32f; o[s * 2 + 1] += r * env * pr * .32f; } }
                    break;
            }
        }
    }

    /// Ducking, echoes, an eight line feedback delay reverb and a look-ahead limiter, then 16 bit.
    [BurstCompile(FloatMode = FloatMode.Fast)]
    public unsafe struct MixJob : IJob
    {
        [NativeDisableUnsafePtrRestriction] public float* dry, wet; [ReadOnly] public NativeArray<float> kicks; public NativeArray<short> output; public int frames; public float reverb, echo, drive, duck; public NativeArray<float> meters; // peak, rms
        public void Execute()
        {
            const int R = SynthJob.Rate; int* len = stackalloc int[8] { 1553, 1867, 2131, 2399, 2731, 3089, 3467, 3907 }; float* ring = (float*)UnsafeUtility.Malloc(8 * 4096 * 4, 16, Allocator.Persistent); UnsafeUtility.MemClear(ring, 8 * 4096 * 4); float* lp = stackalloc float[8]; int* w = stackalloc int[8]; for (int i = 0; i < 8; i++) { lp[i] = 0; w[i] = 0; }
            int ap = 0; const int A1 = 347, A2 = 509; float* al = stackalloc float[A1], ar = stackalloc float[A2]; for (int i = 0; i < A1; i++) al[i] = 0; for (int i = 0; i < A2; i++) ar[i] = 0; int ap2 = 0;
            int D = (int)(.46875f * R); float* el = (float*)UnsafeUtility.Malloc(D * 8, 16, Allocator.Persistent); UnsafeUtility.MemClear(el, D * 8); int ew = 0; float hl = 0, hr = 0, dcL = 0, dcR = 0; int kick = 0; float since = 10; float* x = stackalloc float[8];
            for (int s = 0; s < frames; s++)
            {
                float t = (float)s / R; while (kick < kicks.Length && kicks[kick] <= t) { since = 0; kick++; } since += 1f / R; float g = 1 - duck * exp(-since * 8.5f);
                float l = wet[s * 2] * g, r = wet[s * 2 + 1] * g; float a = el[ew * 2], b = el[ew * 2 + 1]; el[ew * 2] = (l * .6f + r * .4f) * echo + b * .42f; el[ew * 2 + 1] = a * .86f; if (++ew == D) ew = 0; l += a * .55f; r += b * .55f;
                float il = l + dry[s * 2] * .10f, ir = r + dry[s * 2 + 1] * .10f; float ta = al[ap], tb = ar[ap2]; float va = il - .6f * ta, vb = ir - .6f * tb; al[ap] = va; ar[ap2] = vb; il = ta + .6f * va; ir = tb + .6f * vb; if (++ap == A1) ap = 0; if (++ap2 == A2) ap2 = 0;
                float sum = 0; for (int i = 0; i < 8; i++) { x[i] = ring[i * 4096 + w[i]]; sum += x[i]; } sum *= .25f; float rl = 0, rr = 0;
                for (int i = 0; i < 8; i++) { float y = x[i]; float fb = y - sum; lp[i] += (fb - lp[i]) * .46f; float gg = pow(10, -3f * len[i] / (R * 3.6f)); ring[i * 4096 + w[i]] = lp[i] * gg + ((i & 1) == 0 ? il : ir) * .35f; if (++w[i] >= len[i]) w[i] = 0; if ((i & 1) == 0) rl += (i & 2) == 0 ? y : -y; else rr += (i & 2) == 0 ? y : -y; }
                l = l + dry[s * 2] + rl * reverb; r = r + dry[s * 2 + 1] + rr * reverb; hl += (l - hl) * .0032f; hr += (r - hr) * .0032f; l -= hl; r -= hr; dcL = tanh(l * drive); dcR = tanh(r * drive); dry[s * 2] = l * .35f * drive + dcL * .65f; dry[s * 2 + 1] = r * .35f * drive + dcR * .65f;
            }
            UnsafeUtility.Free(ring, Allocator.Persistent); UnsafeUtility.Free(el, Allocator.Persistent);
            const int B = 96; int nb = (frames + B - 1) / B + 2; float* gain = (float*)UnsafeUtility.Malloc(nb * 4, 16, Allocator.Persistent); double sq = 0; const float ceil = .89f;
            for (int b = 0; b < nb; b++) { float p = 1e-6f; for (int s = b * B; s < min(frames, (b + 1) * B); s++) { p = max(p, max(abs(dry[s * 2]), abs(dry[s * 2 + 1]))); sq += dry[s * 2] * dry[s * 2]; } gain[b] = min(1, ceil / p); }
            for (int b = 1; b < nb; b++) gain[b] = min(gain[b], gain[b - 1] + .004f); for (int b = nb - 2; b >= 0; b--) gain[b] = min(gain[b], gain[b + 1] + .02f); float peak = 0;
            for (int s = 0; s < frames; s++) { int b = s / B; float g = min(gain[b], lerp(gain[b], gain[b + 1], (s % B) / (float)B)); float fade = saturate((frames - s) / (R * .6f)) * saturate(s / 480f) * lerp(.52f, 1, smoothstep(2.5f, 19.5f, (float)s / R)); /* the first chapter opens quietly, the second one strikes at full level */ float l = clamp(dry[s * 2] * g * fade, -.98f, .98f), r = clamp(dry[s * 2 + 1] * g * fade, -.98f, .98f); peak = max(peak, max(abs(l), abs(r))); output[s * 2] = (short)round(l * 32767); output[s * 2 + 1] = (short)round(r * 32767); }
            UnsafeUtility.Free(gain, Allocator.Persistent); meters[0] = peak; meters[1] = (float)sqrt(sq / max(1, frames));
        }
    }
}
