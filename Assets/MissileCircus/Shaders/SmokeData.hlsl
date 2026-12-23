#ifndef MC_SMOKEDATA
#define MC_SMOKEDATA
#include "Circus.hlsl"
struct Puff { float3 pos; float radius; float3 stretch; float rot; float alpha; uint frame, sun, amb, loc, emis, locDir; float erode; };  // 64 bytes
struct TrackGPU { float t0, t1, rate, life; int first, count, style; uint seed; float width, density, glow, step; float3 color; float spread; };   // 64 bytes
struct BurstGPU { float3 pos; float t0; float3 vel; float size; float life, heat; int style; uint seed; float3 color; float count; };                // 64 bytes
uint PackRGB(float3 c) { return PackToR11G11B10f(min(max(c, 0), 60000)); }
float3 UnpackRGB(uint p) { return UnpackFromR11G11B10f(p); }
uint PackDir(float3 d) { float2 o = PackNormalOctQuadEncode(d) * .5 + .5; return (uint)(o.x * 65535) | ((uint)(o.y * 65535) << 16); }
float3 UnpackDir(uint p) { return UnpackNormalOctQuadEncode(float2(p & 65535, p >> 16) / 65535.0 * 2 - 1); }
float3 CatmullRom(float3 a, float3 b, float3 c, float3 d, float x) { return b + .5 * x * (c - a + x * (2 * a - 5 * b + 4 * c - d + x * (3 * (b - c) + d - a))); }
float3 CatmullRomD(float3 a, float3 b, float3 c, float3 d, float x) { return .5 * (c - a + 2 * x * (2 * a - 5 * b + 4 * c - d) + 3 * x * x * (3 * (b - c) + d - a)); }
#endif
