#ifndef MC_CLOUDS
#define MC_CLOUDS
#include "Circus.hlsl"
#define MC_WTILE 49152.0
float MCAltitude(float3 p) { float2 d = p.xz - MCCam().xz; return p.y + dot(d, d) * MC_INV2R; }
float4 MCWeather(float2 xz, float lod) { return SAMPLE_TEXTURE2D_LOD(_MCWeather, s_trilinear_repeat_sampler, (xz + _MCCloudC.xy) / MC_WTILE, lod); }
// weather: r stratocumulus relief, g tower core distance (0 rim, 1 axis), b coverage, a tower height
float MCSeaTop(float4 w) { return _MCCloudA.x + _MCCloudA.y + _MCCloudA.z * w.r; }
float MCTowerTop(float4 w) { return _MCCloudA.x + 200 + _MCCloudB.x * w.a; }
#define MC_CLOUD_CEIL (_MCCloudA.x + max(_MCCloudA.y + _MCCloudA.z, 200 + _MCCloudB.x) + 60)
// A tower is a stack of shrinking, bulging discs: the rim value a point must exceed to be inside, by relative height.
float MCTowerRim(float hf) { return .06 + .50 * hf * hf + .055 * sin(hf * 17) * (1 - hf) + step(1, hf) * 9 + .4 * smoothstep(.8, 1, hf); }

float MCProfile(float y, float4 w, out float depthBelow)
{
    float base = _MCCloudA.x, st = MCSeaTop(w), tt = MCTowerTop(w); float cov = MCRemap(w.b, 1 - _MCCloudA.w - .10, 1 - _MCCloudA.w + 0.30); float bottom = smoothstep(base, base + 160, y);
    float sea = saturate((st - y) / (180 + _MCCloudA.z * 0.45)) * cov; float hf = (y - base) / max(tt - base, 1); float tw = saturate((w.g * _MCCloudB.y - MCTowerRim(hf)) / .34);
    depthBelow = max(max((st - y) * step(.01, cov), tw * 900), 0); return max(sea, tw) * bottom;
}
// Conservative distance to the nearest possible cloud, so that the march can stride through clear air.
float MCClearance(float y, float4 w)
{
    float base = _MCCloudA.x, a = (y - MCSeaTop(w)) * .7, tt = MCTowerTop(w); float hf = (y - base) / max(tt - base, 1); float b = w.a > .01 ? (MCTowerRim(hf) - w.g * _MCCloudB.y) * 1500 : 500; return min(a, clamp(b, 0, 700));
}
// lod 0: full detail for the camera, 1: light taps, 2: base only for volumes
float MCCloudDensity(float3 p, float y, float4 w, float lod, float detailFade)
{
    float db; float prof = MCProfile(y, w, db); if (prof <= 0.001) return 0;
    float3 q = float3(p.x + _MCCloudC.x, y, p.z + _MCCloudC.y);
    float2 n = SAMPLE_TEXTURE3D_LOD(_MCNoiseBase, s_trilinear_repeat_sampler, q / 3900.0, lod).xy;
    float n2 = SAMPLE_TEXTURE3D_LOD(_MCNoiseBase, s_trilinear_repeat_sampler, q.zxy / 1130.0 + 0.37, lod).y;
    float shape = MCRemap(n.x, .48, .94) * 0.64 + MCRemap(n2, .24, .82) * 0.36;
    float d = MCRemap(shape, 1 - prof, 1 - prof * 0.45);
    if (lod < 1.5 && d > 0 && detailFade > 0)
    {
        float2 e = SAMPLE_TEXTURE3D_LOD(_MCNoiseDetail, s_trilinear_repeat_sampler, q / 410.0, lod).xy;
        float er = lerp(lerp(e.x, e.y, .35), 1 - e.x * .85, saturate((y - _MCCloudA.x) / 500) * 0.75); // wispy base, billowy tops
        if (lod < 0.5) er = lerp(er, 1 - SAMPLE_TEXTURE3D_LOD(_MCNoiseDetail, s_trilinear_repeat_sampler, q.yzx / 97.0, 0).x, 0.30 * saturate(detailFade * 4 - 3));
        d = MCRemap(d, er * _MCCloudB.w * detailFade * (1 - d * 0.65) * (MC_CEL ? .55 : 1), 1);
    }
    // On the rim of a shape only the peaks of the noise survive. They thin out instead of floating as hard pellets.
    float rim = smoothstep(0, .45, prof); return (d * d * (3 - 2 * d) * 0.6 + d * 0.4) * rim * rim;
}
float MCCloudDensityLow(float3 p, float lod) { float y = MCAltitude(p); return MCCloudDensity(p, y, MCWeather(p.xz, lod), 2, 0); }

#define MC_SUN_LEAK 6000.0 // metres after which shade is forgotten: at grazing sun light also arrives sideways, between the cloud heads
// Outside the light volume the deck is treated as a height field: five widening steps toward the sun.
float MCCloudODFar(float3 p, float lod)
{
    float od = 0, a = 0, b = 240; [unroll] for (int k = 0; k < 5; k++, a = b, b *= 2.15)
    {
        float t = (a + b) * .5; float3 q = p + _MCSunDir.xyz * t; float y = MCAltitude(q), db; if (y > MC_CLOUD_CEIL) break;
        float f = MCProfile(y, MCWeather(q.xz, lod + k * .5), db); od += f * f * .42 * (b - a) * exp(-t / MC_SUN_LEAK);
    }
    return od * _MCCloudB.z;
}
float MCCloudODAll(float3 p) { float w; float od = MCCloudODIn(p, w); return w > .995 ? od : lerp(MCCloudODFar(p, 1.5), od, w); }

// Multiple scattering octaves (Wrenninge et al. 2013), dual lobe phase.
float MCCloudPhase(float c, float od)
{
    float s = 0, a = 1, b = 1, g = 1;
    [unroll] for (int k = 0; k < 4; k++) { s += a * exp(-od * b) * (lerp(MCHG(c, 0.82 * g), MCHG(c, -0.22 * g), 0.45)); a *= 0.66; b *= 0.27; g *= 0.5; }
    return s;
}
#endif
