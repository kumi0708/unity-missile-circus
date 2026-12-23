#ifndef MC_CIRCUS
#define MC_CIRCUS
// Shared declarations for every MISSILE CIRCUS shader. World unit = 1 m, atmosphere maths in km.
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
#include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"

#define MC_MAX_LIGHTS 24
// Mirrors MissileCircus.CircusGlobals (Runtime/Rendering/CircusGlobals.cs). All rows are float4.
CBUFFER_START(MCGlobals)
    float4 _MCCamPos;      // absolute world position, near fade
    float4 _MCTime;        // demo time, cel (0/1), frame index, history valid
    float4 _MCSunDir;      // direction to the sun, angular scale of the disk
    float4 _MCSunRad;      // illuminance above the atmosphere, star intensity
    float4 _MCSunLocal;    // illuminance at the focus altitude, sky boost
    float4 _MCAtmo;        // atmosphere altitude (km) of the camera, mie scale, haze density, haze height (m)
    float4 _MCCloudA;      // sea base, sea minimum thickness, sea variation, sea coverage
    float4 _MCCloudB;      // tower height, tower amount, extinction, detail
    float4 _MCCloudC;      // wind offset xz, cirrus, march quality
    float4 _MCAmbTop;      // artistic ambient tint, scale
    float4 _MCCloudRes;    // cloud buffer w,h,1/w,1/h
    float4 _MCSmokeRes;    // smoke buffer w,h,1/w,1/h
    float4 _MCScreen;      // internal w,h,1/w,1/h
    float4 _MCFocus;       // smoke volume centre, light count
    float4 _MCSmokeP;      // smoke ambient, smoke sun, shadow strength, glow
    float4 _MCCelP;        // outline px, hatch, unused
    float4x4 _MCCloudVolM; // world -> cloud light volume uvw
    float4x4 _MCSmokeVolM; // world -> smoke light volume uvw
    float4 _MCVolP;        // cloud volume metres per slice, smoke volume metres per slice, smoke voxel volume, unused
    float4 _MCLightPos[MC_MAX_LIGHTS]; // xyz, radius
    float4 _MCLightCol[MC_MAX_LIGHTS]; // rgb intensity, unused
CBUFFER_END

#define MC_CEL (_MCTime.y > 0.5)
static const float MC_INV2R = 7.8616e-8;       // 1 / (2 * planet radius in m)
static const float RG = 6360.0, RT = 6460.0;   // km

TEXTURE2D(_MCTransmittance); TEXTURE2D(_MCMultiScatter); TEXTURE2D(_MCSkyView);
TEXTURE3D(_MCNoiseBase); TEXTURE3D(_MCNoiseDetail); TEXTURE2D(_MCWeather); TEXTURE2D(_MCWave);
TEXTURE3D(_MCCloudVol); TEXTURE3D(_MCSmokeVol); TEXTURE3D(_MCAir); TEXTURE3D(_MCCloudDist);

float3 MCCam() { return _MCCamPos.xyz; }
float  MCHash1(uint n) { n = (n << 13) ^ n; n = n * (n * n * 15731u + 789221u) + 1376312589u; return float(n & 0x7fffffffu) / 2147483647.0; }
float3 MCHash3(uint n) { return float3(MCHash1(n), MCHash1(n * 7u + 911u), MCHash1(n * 13u + 3571u)); }
uint   MCHashU(uint x) { x ^= x >> 16; x *= 0x7feb352du; x ^= x >> 15; x *= 0x846ca68bu; x ^= x >> 16; return x; }
float  MCIGN(float2 px, float frame) { px += 5.588238 * frame; return frac(52.9829189 * frac(dot(px, float2(0.06711056, 0.00583715)))); }
float  MCRemap(float x, float a, float b) { return saturate((x - a) / max(b - a, 1e-5)); }

// ---------------------------------------------------------------- atmosphere (Hillaire 2020 parameterisation)
// Above 5 km the world is compressed: the atmosphere thins 3.2x faster than geometry climbs. This is a function of
// position, never of time, so a free camera always agrees with the director camera.
float MCAtmoKm(float y) { float k = y * 0.001; return clamp(k < 5 ? k : 5 + (k - 5) * 3.2, 0.01, 95); }
struct MCMedium { float3 sR; float sM; float3 ext; };
MCMedium MCAir(float h)
{
    MCMedium m; float r = exp(-h / 8.0), a = exp(-h / 1.2) * _MCAtmo.y;
    m.sR = float3(5.802, 13.558, 33.1) * 1e-3 * r; m.sM = 3.996e-3 * a;
    m.ext = m.sR + 4.44e-3 * a + float3(0.650, 1.881, 0.085) * 1e-3 * max(0, 1 - abs(h - 25) / 15);
    return m;
}
float MCRaySphere(float r, float mu, float R) // distance to sphere R from radius r along cos mu, <0 when missed
{
    float d = r * r * (mu * mu - 1) + R * R; if (d < 0) return -1;
    float s = sqrt(d); float t0 = -r * mu - s, t1 = -r * mu + s; return t0 > 0 ? t0 : t1;
}
float2 MCTransUV(float h, float mu)
{
    float r = RG + h, H = sqrt(RT * RT - RG * RG), rho = sqrt(max(0, r * r - RG * RG));
    float d = max(0, -r * mu + sqrt(max(0, r * r * (mu * mu - 1) + RT * RT)));
    float dmin = RT - r, dmax = rho + H; return float2((d - dmin) / (dmax - dmin), rho / H);
}
float3 MCSunT(float h, float mu) // sun transmittance including a soft planet terminator
{
    float r = RG + h, muH = -sqrt(max(0, 1 - RG * RG / (r * r)));
    return SAMPLE_TEXTURE2D_LOD(_MCTransmittance, s_linear_clamp_sampler, MCTransUV(h, mu), 0).rgb * smoothstep(-0.0047, 0.0047, mu - muH);
}
float MCPhaseR(float c) { return 0.0596831 * (1 + c * c); }
float MCHG(float c, float g) { float g2 = g * g; return 0.0795775 * (1 - g2) / pow(max(1 + g2 - 2 * g * c, 1e-4), 1.5); }
float MCPhaseM(float c) { float g = 0.78; return 0.1193662 * (1 - g * g) * (1 + c * c) / ((2 + g * g) * pow(max(1 + g * g - 2 * g * c, 1e-4), 1.5)); }

float2 MCSkyUV(float3 d)
{
    float r = RG + _MCAtmo.x, hz = sqrt(max(0, r * r - RG * RG)) / r; float beta = acos(clamp(hz, -1, 1)), zh = PI - beta;
    float vza = acos(clamp(d.y, -1, 1)), v;
    if (vza < zh) { v = 1 - vza / zh; v = 1 - sqrt(max(0, v)); v *= 0.5; } else { v = (vza - zh) / beta; v = sqrt(saturate(v)); v = v * 0.5 + 0.5; }
    float2 s = normalize(_MCSunDir.xz + 1e-6), e = d.xz / max(length(d.xz), 1e-5);
    float u = sqrt(saturate(0.5 - 0.5 * dot(s, e)));
    return float2(lerp(0.5 / 192, 1 - 0.5 / 192, u), lerp(0.5 / 128, 1 - 0.5 / 128, v));
}
float3 MCSky(float3 d) { return SAMPLE_TEXTURE2D_LOD(_MCSkyView, s_linear_clamp_sampler, MCSkyUV(d), 0).rgb * _MCSunRad.rgb * _MCSunLocal.w; }
// Average sky colour arriving at a point, from five taps of the sky view table.
float3 MCAmbientSky()
{
    float2 s = normalize(_MCSunDir.xz + 1e-6);
    float3 a = MCSky(float3(0, 1, 0)) * 2 + MCSky(normalize(float3(s.x, .45, s.y))) + MCSky(normalize(float3(-s.x, .45, -s.y))) + MCSky(normalize(float3(-s.y, .45, s.x))) * 2;
    return a / 6 * _MCAmbTop.rgb * _MCAmbTop.w;
}

// ---------------------------------------------------------------- shared volumes
#define MC_AIR_NEAR 4.0
#define MC_AIR_FAR 120000.0
#define MC_AIR_N 64.0
float MCAirW(float t) { return saturate(log(max(t, MC_AIR_NEAR) / MC_AIR_NEAR) / log(MC_AIR_FAR / MC_AIR_NEAR)); }
float MCAirT(float w) { return MC_AIR_NEAR * pow(MC_AIR_FAR / MC_AIR_NEAR, w); }
float4 MCAirAt(float2 uv, float t) { float4 a = SAMPLE_TEXTURE3D_LOD(_MCAir, s_linear_clamp_sampler, float3(uv, MCAirW(t)), 0); float f = saturate(t / 40); return float4(a.rgb * f, lerp(1, a.a, f)); }
float2 MCCloudDistAt(float2 uv, float t) { return SAMPLE_TEXTURE3D_LOD(_MCCloudDist, s_linear_clamp_sampler, float3(uv, MCAirW(t)), 0).xy; }

float MCCloudODIn(float3 p, out float inside) // optical depth of clouds between p and the sun; inside: how far the light volume can be trusted here
{
    float3 u = mul(_MCCloudVolM, float4(p, 1)).xyz; float3 e = saturate((0.5 - abs(u - 0.5)) * float3(7, 12, 9)); inside = e.x * e.y * e.z;
    return SAMPLE_TEXTURE3D_LOD(_MCCloudVol, s_linear_clamp_sampler, u, 0).x;
}
float MCCloudOD(float3 p) { float w; float od = MCCloudODIn(p, w); return od * w; }
float MCSmokeOD(float3 p)
{
    float3 u = mul(_MCSmokeVolM, float4(p, 1)).xyz; float3 e = saturate((0.5 - abs(u - 0.5)) * 10);
    return SAMPLE_TEXTURE3D_LOD(_MCSmokeVol, s_linear_clamp_sampler, u, 0).x * min(e.x, min(e.y, e.z > 0 ? 1 : 0)) * _MCSmokeP.z;
}
float3 MCToon3(float x, float3 a, float3 b, float3 c, float w) { return lerp(lerp(a, b, smoothstep(0.33 - w, 0.33 + w, x)), c, smoothstep(0.66 - w, 0.66 + w, x)); }
#endif
