using System;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;
using static Unity.Mathematics.math;

namespace MissileCircus
{
    public enum Sound { Wind, Rocket, Jet, Heavy, Blast0, Blast1, Blast2, Ignite0, Ignite1, Tick, Select, Confirm, Shutter, Count }

    /// Mono one-shots and seamless loops for the live mix. All synthesised at start-up.
    [BurstCompile(FloatMode = FloatMode.Fast)]
    public unsafe struct SoundJob : IJobParallelFor
    {
        [NativeDisableUnsafePtrRestriction] public float* data; public NativeArray<int> offset, length; const float Dt = 1f / SynthJob.Rate, Tau = 6.2831853f;
        public static float Seconds(Sound s) => s switch { Sound.Wind => 9, Sound.Rocket => 3, Sound.Jet => 4, Sound.Heavy => 6, Sound.Blast0 => 4, Sound.Blast1 => 4, Sound.Blast2 => 4.5f, Sound.Ignite0 => 1.3f, Sound.Ignite1 => 1.5f, Sound.Tick => .06f, Sound.Select => .16f, Sound.Confirm => .5f, _ => .22f };
        static float Noise(ref uint s) { s ^= s << 13; s ^= s >> 17; s ^= s << 5; return (int)s * 4.6566129e-10f; }
        struct Svf { float a, b; public float low, band; public void Step(float x, float f, float q) { float g = tan(PI * min(f, 20000) * Dt), k = 1 / q, a1 = 1 / (1 + g * (g + k)), a2 = g * a1, a3 = g * a2, v3 = x - b, v1 = a1 * a + a2 * v3, v2 = b + a2 * a + a3 * v3; a = 2 * v1 - a; b = 2 * v2 - b; low = v2; band = v1 * k; } }

        public void Execute(int id)
        {
            float* o = data + offset[id]; int n = length[id]; var kind = (Sound)id; bool loop = kind <= Sound.Heavy; int fade = loop ? SynthJob.Rate / 2 : 0; int total = n + fade; float* x = (float*)UnsafeUtility.Malloc(total * 4, 16, Allocator.Persistent);
            uint r = (uint)id * 7919u + 4242u; Svf a = default, b = default, c = default, d = default; float p = 0, p1 = 0, p2 = 0, brown = 0, crack = 0;
            for (int i = 0; i < total; i++)
            {
                float t = i * Dt, w = Noise(ref r), y; brown += (w - brown) * .02f;
                switch (kind)
                {
                    case Sound.Wind: { float g = .5f + .28f * sin(t * Tau / 4.5f) + .22f * sin(t * Tau / 3f + 1.3f); a.Step(w, 240 + 380 * g, 1.1f); b.Step(w, 900 + 700 * g, .9f); y = a.band * (.55f + .45f * g) + b.band * .14f * g + brown * 1.1f; break; }
                    case Sound.Rocket: { crack = max(crack * .9965f, abs(w) > .9994f ? 1 : 0); a.Step(w, 1250, .7f); b.Step(w, 420, .8f); c.Step(w, 4200, .9f); y = a.band * .7f + b.band * .9f + c.band * .28f + w * crack * .5f; break; }
                    case Sound.Jet: { p = frac(p + 418 * Dt); p1 = frac(p1 + 836.5f * Dt); p2 = frac(p2 + 1257 * Dt); a.Step(w, 230, .7f); b.Step(w, 1650, .8f); y = a.band * 1.1f + b.band * .30f + (sin(p * Tau) + .5f * sin(p1 * Tau) + .3f * sin(p2 * Tau)) * .055f; break; }
                    case Sound.Heavy: { p = frac(p + 41 * Dt); p1 = frac(p1 + 61.7f * Dt); a.Step(w, 95, .8f); b.Step(w, 320, .7f); y = a.low * 2.6f + b.band * .28f + (sin(p * Tau) + .7f * sin(p1 * Tau)) * .22f * (1 + .2f * sin(t * Tau / 3)); y = tanh(y); break; }
                    case Sound.Blast0: case Sound.Blast1: case Sound.Blast2:
                        { float v = id - (int)Sound.Blast0; float f0 = 46 - v * 7; p = frac(p + f0 * (1 + 2.6f * exp(-t * 15)) * Dt); a.Step(w, 110 + (4200 - v * 700) * exp(-t * (8 - v)) + 520 * exp(-t * 1.5f), .8f); crack = max(crack * .994f, abs(w) > .9996f ? 1 : 0); b.Step(w, 1900, .8f); y = sin(p * Tau) * exp(-t * (2.4f - v * .3f)) * 1.1f + a.low * exp(-t * 1.15f) * 2.1f + b.band * crack * exp(-t * 1.4f) * .8f; y = tanh(y * 1.5f) * saturate(t * 900) * saturate((n * Dt - t) * 2); break; }
                    case Sound.Ignite0: case Sound.Ignite1: { float v = id - (int)Sound.Ignite0; a.Step(w, 700 + 3600 * saturate(t * 5) * exp(-t * 2.4f) - v * 200, .8f); b.Step(w, 180, .8f); y = (a.band * 1.1f + b.low * 2.2f * exp(-t * 5)) * saturate(t * 60) * exp(-t * (2.6f - v * .5f)) + w * exp(-t * 130) * .7f; break; }
                    case Sound.Tick: y = sin(Tau * 2350 * t) * exp(-t * 130) * .35f + w * exp(-t * 700) * .2f; break;
                    case Sound.Select: y = (sin(Tau * 880 * t) + .4f * sin(Tau * 1320 * t)) * exp(-t * 32) * .30f * saturate(t * 600); break;
                    case Sound.Confirm: y = (sin(Tau * 587.3f * t) * exp(-t * 9) + sin(Tau * 880 * max(0, t - .07f)) * step(.07f, t) * exp(-(t - .07f) * 8)) * .26f * saturate(t * 500); break;
                    default: y = w * (exp(-t * 240) + .8f * step(.07f, t) * exp(-(t - .07f) * 200)) * .5f; break;
                }
                x[i] = y;
            }
            float peak = 1e-5f; for (int i = 0; i < n; i++) { float y = x[i]; if (i < fade) { float k = (float)i / fade; y = y * sqrt(k) + x[n + i] * sqrt(1 - k); } o[i] = y; peak = max(peak, abs(y)); } float g2 = kind >= Sound.Tick ? 1 : .9f / peak; for (int i = 0; i < n; i++) o[i] *= g2; UnsafeUtility.Free(x, Allocator.Persistent);
        }
    }
}
