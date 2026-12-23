using System;
using UnityEngine;

namespace MissileCircus
{
    /// Art direction of light, air and colour at one moment of the film.
    [Serializable]
    public struct LookKey
    {
        public float time; public bool cut;
        public float sunElevation, sunAzimuth, sunPower, ev;
        public float haze, hazeHeight, seaCover, towers, towerHeight, cirrus, stars;
        public float ambient; public Vector3 ambientTint;
        public float temperature, tint, saturation, contrast, bloom, vignette;

        public static LookKey Lerp(in LookKey a, in LookKey b, float x)
        {
            float L(float p, float q) => Mathf.LerpUnclamped(p, q, x);
            return new LookKey
            {
                time = L(a.time, b.time), sunElevation = L(a.sunElevation, b.sunElevation), sunAzimuth = L(a.sunAzimuth, b.sunAzimuth), sunPower = L(a.sunPower, b.sunPower), ev = L(a.ev, b.ev),
                haze = L(a.haze, b.haze), hazeHeight = L(a.hazeHeight, b.hazeHeight), seaCover = L(a.seaCover, b.seaCover), towers = L(a.towers, b.towers), towerHeight = L(a.towerHeight, b.towerHeight),
                cirrus = L(a.cirrus, b.cirrus), stars = L(a.stars, b.stars), ambient = L(a.ambient, b.ambient), ambientTint = Vector3.LerpUnclamped(a.ambientTint, b.ambientTint, x),
                temperature = L(a.temperature, b.temperature), tint = L(a.tint, b.tint), saturation = L(a.saturation, b.saturation), contrast = L(a.contrast, b.contrast), bloom = L(a.bloom, b.bloom), vignette = L(a.vignette, b.vignette)
            };
        }
    }

    public static class Look
    {
        static LookKey K(float t, float el, float az, float ev, bool cut = false, float power = 1, float haze = .018f, float hazeH = 1300, float cover = .8f, float towers = .8f, float towerH = 3600, float cirrus = .5f, float stars = 0,
            float amb = 1, float temp = 0, float tint = 0, float sat = 6, float con = 10, float bloom = .16f, float vig = .22f, float ar = 1, float ag = 1, float ab = 1) => new()
        {
            time = t, cut = cut, sunElevation = el, sunAzimuth = az, sunPower = power, ev = ev, haze = haze, hazeHeight = hazeH, seaCover = cover, towers = towers, towerHeight = towerH, cirrus = cirrus, stars = stars,
            ambient = amb, ambientTint = new Vector3(ar, ag, ab), temperature = temp, tint = tint, saturation = sat, contrast = con, bloom = bloom, vignette = vig
        };

        /// ev is the exposure value of the camera: larger is darker. Sun azimuth is measured from +Z towards +X.
        public static readonly LookKey[] Keys =
        {
            K(0,    3.4f, 18, .0f,  haze:.030f, cover:.94f, towers:.9f, cirrus:.75f, temp:6, bloom:.22f, vig:.30f),
            // A key marked "cut" takes over exactly on a cut of the camera; the key just before it is held until then. A short ramp instead would show the average of two suns for one frame.
            // the portrait turns the sun behind the subject: rim light and long shadows instead of a flat front light
            K(6.48f, 4.8f, 19, .1f, haze:.028f, cover:.93f, towers:.9f, cirrus:.72f, temp:5, bloom:.21f, vig:.29f),
            K(6.5f, 8.5f, 296, .0f, cut:true, haze:.026f, cover:.93f, towers:.9f, cirrus:.72f, temp:5, bloom:.24f, vig:.29f),
            K(10.98f, 8.5f, 296, .0f, haze:.026f, cover:.93f, towers:.9f, cirrus:.72f, temp:5, bloom:.24f, vig:.29f),
            K(11, 5.8f, 20, .2f, cut:true, haze:.026f, cover:.92f, towers:.9f, cirrus:.7f, temp:5, bloom:.20f, vig:.28f),
            K(12,   6.0f, 20, .2f, haze:.026f, cover:.92f, towers:.9f, cirrus:.7f, temp:5, bloom:.20f, vig:.28f),
            K(20,   10f,  22, .45f,  haze:.022f, cover:.88f, towers:.9f, cirrus:.6f, temp:2),
            K(28,   27f,  40, .75f, haze:.012f, cover:.80f, towers:1f, cirrus:.55f),
            K(48,   31f,  55, .8f, haze:.012f, cover:.78f, towers:1f, cirrus:.5f),
            K(52,   9f,   78, .15f, haze:.030f, cover:.92f, towers:1f, cirrus:.4f, temp:10, bloom:.24f, vig:.30f),
            K(56,   8.6f, 79, .0f, haze:.030f, cover:.92f, towers:1f, cirrus:.4f, temp:9, bloom:.24f, vig:.30f),
            K(60.38f, 8f, 80, -.25f, haze:.032f, cover:.93f, towers:1f, cirrus:.4f, temp:9, bloom:.24f, vig:.30f),
            K(60.4f, 8f, 80, -1.0f, cut:true, haze:.032f, cover:.93f, towers:1f, cirrus:.4f, temp:9, bloom:.24f, vig:.28f),
            K(64.38f, 7.6f, 81, -.95f, haze:.033f, cover:.93f, towers:1f, cirrus:.4f, temp:9, bloom:.24f, vig:.28f),
            K(64.4f, 7.6f, 81, -.20f, cut:true, haze:.033f, cover:.93f, towers:1f, cirrus:.4f, temp:9, bloom:.24f, vig:.30f),
            K(68.6f, 7f,  82, -.40f, haze:.034f, cover:.94f, towers:1f, cirrus:.45f, temp:11, bloom:.25f, vig:.31f),
            K(74,   6.5f, 84, .25f, haze:.034f, cover:.94f, towers:1f, cirrus:.5f, temp:12, bloom:.26f, vig:.32f),
            K(80,   16f,  96, .55f, haze:.016f, cover:.80f, towers:.9f, cirrus:.6f, temp:3),
            K(108,  22f,  110, .7f, haze:.012f, cover:.76f, towers:.8f, cirrus:.6f),
            K(128,  16f,  122, .95f, haze:.010f, cover:.80f, towers:.7f, cirrus:.5f),
            K(144,  6f,   134, .95f, haze:.010f, cover:.86f, towers:.6f, cirrus:.3f, stars:.10f, bloom:.22f),
            K(152,  1.5f, 140, .1f, haze:.010f, cover:.88f, towers:.6f, cirrus:.2f, stars:.35f, bloom:.26f, vig:.28f),
            K(166, -3.0f, 146, -1.2f, haze:.010f, cover:.9f, towers:.6f, cirrus:.1f, stars:.7f, bloom:.30f, vig:.32f),
            K(175, -6.5f, 150, -2.3f, haze:.010f, cover:.9f, towers:.6f, cirrus:0, stars:.9f, bloom:.30f, vig:.36f),
            K(180, -8.5f, 152, -2.3f, haze:.010f, cover:.9f, towers:.6f, cirrus:0, stars:.9f, bloom:.30f, vig:.40f),
        };

        /// 1 for soot and exhaust, up to 1.5 for the bright display smoke of the drawing chapters.
        public static float SmokeAmbient(float t) => 1 + .5f * Mathf.SmoothStep(0, 1, (t - 77) / 3) * (1 - Mathf.SmoothStep(0, 1, (t - 146) / 6));

        public static LookKey At(float t)
        {
            int i = 0; while (i < Keys.Length - 2 && t >= Keys[i + 1].time) i++;
            if (Keys[i + 1].cut) { var held = Keys[i]; held.time = t; return held; }
            float x = Mathf.Clamp01((t - Keys[i].time) / Mathf.Max(1e-4f, Keys[i + 1].time - Keys[i].time));
            var k = LookKey.Lerp(Keys[i], Keys[i + 1], x * x * (3 - 2 * x)); k.time = t; return k;
        }

        public static Vector3 SunDirection(in LookKey k)
        {
            float e = k.sunElevation * Mathf.Deg2Rad, a = k.sunAzimuth * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(a) * Mathf.Cos(e), Mathf.Sin(e), Mathf.Cos(a) * Mathf.Cos(e));
        }

        public static float AtmosphereKm(float y) { float k = y * .001f; return Mathf.Clamp(k < 5 ? k : 5 + (k - 5) * 3.2f, .01f, 95); }

        /// Same optics as the transmittance table on the GPU, integrated on the CPU for HDRP's directional light.
        public static Vector3 SunTransmittance(float km, float mu)
        {
            const float RG = 6360, RT = 6460; float r = RG + km; float muH = -Mathf.Sqrt(Mathf.Max(0, 1 - RG * RG / (r * r)));
            float d = -r * mu + Mathf.Sqrt(Mathf.Max(0, r * r * (mu * mu - 1) + RT * RT)); Vector3 od = Vector3.zero; const int N = 40;
            for (int i = 0; i < N; i++)
            {
                float a = i / (float)N, b = (i + 1f) / N, t0 = d * a * a, t1 = d * b * b, t = (t0 + t1) * .5f, h = Mathf.Max(0, Mathf.Sqrt(r * r + t * t + 2 * r * mu * t) - RG);
                float ray = Mathf.Exp(-h / 8), mie = Mathf.Exp(-h / 1.2f), oz = Mathf.Max(0, 1 - Mathf.Abs(h - 25) / 15);
                od += (new Vector3(5.802f, 13.558f, 33.1f) * ray + Vector3.one * (4.44f * mie) + new Vector3(.650f, 1.881f, .085f) * oz) * (.001f * (t1 - t0));
            }
            float x = Mathf.Clamp01((mu - muH + .0047f) / .0094f); x = x * x * (3 - 2 * x);
            return new Vector3(Mathf.Exp(-od.x), Mathf.Exp(-od.y), Mathf.Exp(-od.z)) * x;
        }
    }
}
