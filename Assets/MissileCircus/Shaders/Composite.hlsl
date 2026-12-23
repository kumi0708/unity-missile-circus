#ifndef MC_COMPOSITE
#define MC_COMPOSITE
#include "Clouds.hlsl"
TEXTURE2D(_MCCloudCol); TEXTURE2D(_MCCloudDepth);
// Everything between the eye and distance t that is cloud: rgb in-scatter, a transmittance.
// Totals come from the sharp ray march, the split along depth from the froxel volume.
// all: nothing solid ends the ray (sea and sky lie behind every cloud), so no split is needed.
float4 MCCloudFront(float2 uv, float t, bool all, out float dc)
{
    float4 c = SAMPLE_TEXTURE2D_LOD(_MCCloudCol, s_linear_clamp_sampler, uv, 0); dc = SAMPLE_TEXTURE2D_LOD(_MCCloudDepth, s_linear_clamp_sampler, uv, 0).x;
    if (MC_CEL) { float a = 1 - c.a, b = smoothstep(.30, .62, a); c.rgb *= b / max(a, 1e-3); c.a = 1 - b; }
    if (all) return c;
    float f = MCCloudDistAt(uv, t).x, fi = MCCloudDistAt(uv, MC_AIR_FAR).x; float k = lerp(smoothstep(.85, 1.15, t / dc), saturate(f / max(fi, 1e-3)), smoothstep(.02, .15, fi));
    return float4(c.rgb * k, 1 - (1 - c.a) * k);
}
// Full medium in front of t (air and cloud interleaved): apply as  c * a + rgb.
float4 MCMediumFront(float2 uv, float t)
{
    float dc; float4 c = MCCloudFront(uv, t, false, dc), at = MCAirAt(uv, t), ac = MCAirAt(uv, min(dc, t));
    return float4(c.a * at.rgb + (1 - c.a) * ac.rgb + ac.a * c.rgb, at.a * c.a);
}
float3 MCStars(float3 d)
{
    float3 s = 0; [unroll] for (int k = 0; k < 2; k++)
    {
        float g = k ? 210 : 95; float3 a = abs(d); float2 q; uint f; if (a.x > a.y && a.x > a.z) { q = d.yz / a.x; f = d.x > 0; } else if (a.y > a.z) { q = d.xz / a.y; f = 2 + (d.y > 0); } else { q = d.xy / a.z; f = 4 + (d.z > 0); }
        float2 c = floor(q * g); float3 r = MCHash3(MCHashU(uint(c.x + 500) * 1973u + uint(c.y + 500) * 9277u + f * 26699u + k * 777u)); float2 o = (frac(q * g) - .5) - (r.xy - .5) * .7;
        float e = pow(r.z, k ? 24 : 14) ; s += e * exp(-dot(o, o) * (k ? 90 : 160)) * lerp(float3(1, .78, .55), float3(.62, .78, 1), frac(r.x * 91.7)) * (k ? .5 : 1.4);
    }
    return s;
}
float3 MCCirrus(float3 bg, float3 dir)
{
    float hc = 9500 - MCCam().y; if (dir.y < .015 || hc < 150) return bg; float t = hc / dir.y; float2 xz = MCCam().xz + dir.xz * t; float w = SAMPLE_TEXTURE2D_LOD(_MCWave, s_trilinear_repeat_sampler, xz / 61000 + .31, clamp(log2(t / 40000), 0, 4)).a;
    w *= SAMPLE_TEXTURE2D_LOD(_MCWave, s_trilinear_repeat_sampler, xz.yx / 17000, clamp(log2(t / 14000), 0, 5)).a * .7 + .5; float a = saturate(w * _MCCloudC.z) * saturate(dir.y * 7) * saturate(hc / 1500); if (a <= 0) return bg;
    float c = dot(dir, _MCSunDir.xyz); float3 st = MCSunT(25, _MCSunDir.y) * _MCSunRad.rgb; return bg * (1 - a * .55) + a * (st * (MCHG(c, .74) * .5 + .045) + MCAmbientSky() * .18);
}
float3 MCSkyBackdrop(float3 dir, bool disk)
{
    float3 c = MCSky(dir); float cs = dot(dir, _MCSunDir.xyz);
    if (MC_CEL) c = lerp(c, MCSky(normalize(float3(dir.x * .4, max(dir.y, .02) + .05, dir.z * .4))), .45); // a painted gradient, calmer than the real one
    float hz = -sqrt(max(0, 1 - pow(RG / (RG + _MCAtmo.x), 2)));
    if (_MCSunRad.w > 0 && dir.y > hz) c += MCStars(dir) * _MCSunRad.w * saturate(1 - Luminance(c) * 6);
    if (disk && dir.y > hz) { float a = _MCSunDir.w; float x = acos(min(cs, 1)) / a; float3 st = MCSunT(_MCAtmo.x, max(_MCSunDir.y, dir.y)) * _MCSunRad.rgb; c += st * (smoothstep(1.06, .94, x) * 26 * sqrt(saturate(1 - x * x * .6)) + exp(-x * .55) * .22); }
    c = MCCirrus(c, dir);
    // analytic height haze (the froxel volume handles everything nearer than the sky)
    float H = _MCAtmo.w; float od = _MCAtmo.z * .001 * exp(-max(MCCam().y - _MCCloudA.x, 0) / H) * H / max(dir.y + .012, .012); float th = exp(-min(od, 8)); float3 st2 = MCSunT(MCAtmoKm(MCCam().y), _MCSunDir.y) * _MCSunRad.rgb;
    return c * th + (1 - th) * (st2 * lerp(MCHG(cs, .76), MCHG(cs, .1), .45) + MCAmbientSky() * .5);
}
float MCSeaT(float3 dir) { float h = MCCam().y, a = MC_INV2R * dot(dir.xz, dir.xz), b = dir.y, d = b * b - 4 * a * h; if (b >= 0 || d < 0) return -1; return (-b - sqrt(d)) / (2 * a); }
// The cloud march stops at 130 km. From the stratosphere the deck runs on for hundreds more: continue it as a lit surface with the same weather.
float4 MCFarDeck(float3 dir)
{
    float top = _MCCloudA.x + _MCCloudA.y + _MCCloudA.z * .5, h = MCCam().y - top; if (h < 500 || dir.y >= 0) return 0; float a = MC_INV2R * dot(dir.xz, dir.xz), d = dir.y * dir.y - 4 * a * h; if (d < 0) return 0; float t = (-dir.y - sqrt(d)) / (2 * a); float k = smoothstep(96000, 128000, t); if (k <= 0) return 0;
    float3 p = MCCam() + dir * t; float4 w = MCWeather(p.xz, clamp(log2(t / 30000), 1, 6)); float cov = smoothstep(1 - _MCCloudA.w - .22, 1 - _MCCloudA.w + .12, w.b); float mu = _MCSunDir.y + dot(dir.xz, _MCSunDir.xz) * t / 6360000.0; // the ground curves away under the sun
    float3 st = MCSunT(2.2, mu) * _MCSunRad.rgb; float shade = MCCloudODFar(p - float3(0, _MCCloudA.z * .30, 0), clamp(log2(t / 30000), 1, 6)), ct = dot(dir, _MCSunDir.xyz); // heads in the light, gaps in the shade of their neighbours
    float3 c = st * lerp(MCCloudPhase(ct, .9 + shade), MCCloudPhase(ct, .9), .22 + .25 * w.r) * lerp(1.5, 2.2, w.r) + MCAmbientSky() * .5; return float4(c, k * lerp(.72, 1, cov));
}
float3 MCOcean(float3 dir, float t)
{
    float3 p = MCCam() + dir * t; float2 q = p.xz; float tm = _MCTime.x; float2 g = 0; float lod = log2(max(t, 1) / 900);
    g += (SAMPLE_TEXTURE2D_LOD(_MCWave, s_trilinear_repeat_sampler, q / 37 + tm * float2(.05, .021), max(lod + 4.6, 0)).xy - .5) * .55;
    g += (SAMPLE_TEXTURE2D_LOD(_MCWave, s_trilinear_repeat_sampler, q.yx / 211 - tm * float2(.013, .017), max(lod + 2.1, 0)).xy - .5) * .75;
    g += (SAMPLE_TEXTURE2D_LOD(_MCWave, s_trilinear_repeat_sampler, q / 1530 + tm * float2(.004, -.003), max(lod - .8, 0)).xy - .5) * .55;
    float3 n = normalize(float3(-g.x, 1, -g.y)), v = -dir; float nv = saturate(dot(n, v)); float F = .02 + .98 * pow(1 - nv, 5) * .72; float3 r = reflect(dir, n); r.y = abs(r.y) + .02; r = normalize(r);
    float sh = exp(-MCCloudOD(p)); float3 st = MCSunT(.05, _MCSunDir.y) * _MCSunRad.rgb * sh; float3 h = normalize(v + _MCSunDir.xyz); float a2 = lerp(.0035, .02, saturate(t / 40000)); float nh = saturate(dot(n, h)), dd = nh * nh * (a2 - 1) + 1; float D = a2 / (3.14159 * dd * dd);
    float3 body = float3(.004, .021, .036) * (st * saturate(_MCSunDir.y) * .9 + MCAmbientSky() * 1.6) + float3(.002, .020, .022) * st * pow(saturate(dot(dir, _MCSunDir.xyz) * .5 + .5), 3) * .4;
    float3 c = lerp(body, MCSky(r) * lerp(.45, 1, sh), F) + st * min(D * F * .25 / max(nv, .06), 60);
    if (MC_CEL) { float s = step(.6, saturate(D * .03)); c = lerp(body, MCSky(r), .35) + st * s * .12; }
    return c;
}
#endif
