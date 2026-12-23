#ifndef MC_HULL
#define MC_HULL
// Replaces HDRP's LitData.hlsl. All paint, panel lines, heat tint and cockpit detail are functions of metres on the surface.
#include "Packages/com.unity.render-pipelines.high-definition/Runtime/Material/BuiltinUtilities.hlsl"
#include "Clouds.hlsl"
CBUFFER_START(UnityPerMaterial)
    float4 _HullColor, _AccentColor, _StripeColor, _DarkColor, _GlowColor, _HullP, _HullQ, _HullSec; float _HullCull; // P: panel scale, wear, coat, thrust   Q: pilot, seed, glow boost, debug
CBUFFER_END
float H21(float2 p) { return MCHash1(MCHashU(uint(int(p.x) + 4096) * 73856093u ^ uint(int(p.y) + 4096) * 19349663u)); }
float VN(float2 p) { float2 i = floor(p), f = p - i; f = f * f * (3 - 2 * f); return lerp(lerp(H21(i), H21(i + float2(1, 0)), f.x), lerp(H21(i + float2(0, 1)), H21(i + 1), f.x), f.y); }
float Fbm2(float2 p) { return VN(p) * .5 + VN(p * 2.03 + 7) * .27 + VN(p * 4.1 + 19) * .15 + VN(p * 8.3 + 3) * .08; }
float LineAA(float d, float w, float px) { float a = max(px, 1e-5); return saturate((w - abs(d)) / a + .5) * saturate(w * 2.6 / a); }
// staggered plates: returns line mask, plate id and distance to the nearest seam
float Panels(float2 m, float s, float px, out float id, out float edge)
{
    float2 q = m / s; float row = floor(q.x / .62), fr = q.x - row * .62; float len = lerp(1.05, 2.3, H21(float2(row, 3))); float off = H21(float2(row, 11)) * 3; float c = floor((q.y + off) / len), fc = (q.y + off) - c * len; id = H21(float2(row * 7 + 1, c)); float split = id > .62 ? len * .5 : 9; edge = min(min(fr, .62 - fr), min(min(fc, len - fc), abs(fc - split))) * s; return LineAA(edge, .0045 * s, px);
}
float3 Bump(float3 P, float3 N, float h, float k) { float3 dx = ddx(P), dy = ddy(P), r1 = cross(dy, N), r2 = cross(N, dx); float det = dot(dx, r1); float3 g = sign(det) * (ddx(h) * r1 + ddy(h) * r2); return normalize(abs(det) * N - k * g + 1e-12); }
float Ell(float3 o, float3 d, float3 c, float3 r, out float3 n) { o = (o - c) / r; d /= r; float a = dot(d, d), b = dot(o, d), q = b * b - a * (dot(o, o) - 1); n = 0; if (q < 0) return 1e5; float t = (-b - sqrt(q)) / a; n = normalize((o + d * t) / r); return t > 0 ? t : 1e5; }

// What a polished surface sees: sky above, a broken band of lit cloud around the horizon, the deck below.
float3 Mirror(float3 r, float3 wp)
{
    float2 h = normalize(_MCSunDir.xz + 1e-6); float3 st = _MCSunLocal.rgb; float od = MCCloudOD(wp) + MCSmokeOD(wp); float high = exp(-max(wp.y - 6000, 0) / 9000); float3 sky = min(MCSky(normalize(float3(r.x, max(r.y, .015), r.z))), 8), up = MCSky(float3(0, 1, 0)); float to = dot(normalize(r.xz + 1e-5), h);
    float2 q = float2(atan2(r.x, r.z) * 2.2, r.y * 5.5); float n = Fbm2(q * 1.6 + 40), top = .02 + .30 * n * high; float band = smoothstep(top + .035, top - .035, r.y); float lit = saturate(.45 + n * .9 - .35 * to) * (.35 + .65 * saturate(_MCSunDir.y * 3 + .35)); float rim = smoothstep(.06, .0, abs(r.y - top)) * saturate(to) * .8;
    float3 cloud = st * (.13 * lit + .20 * rim) + up * .45; float deckN = Fbm2(r.xz / (max(-r.y, .05)) * 1.3 + 90); float3 deck = lerp(cloud, st * (.05 + .13 * deckN) * saturate(_MCSunDir.y * 2 + .3) + up * .30, saturate(-r.y * 5)); float3 c = lerp(sky, r.y < 0 ? deck : cloud, band * lerp(.35, 1, high)); return c * lerp(.12, 1, exp(-od * .4));
}
// Radiance arriving on a surface from sky, sun-side horizon and the lit cloud deck. Same tables as the picture, same frame, no probe readback.
float3 Hemi(float3 n, float3 wp)
{
    float2 h = normalize(_MCSunDir.xz + 1e-6); float3 up = MCSky(float3(0, 1, 0)), sunny = MCSky(normalize(float3(h.x, .16, h.y))), anti = MCSky(normalize(float3(-h.x, .22, -h.y))); float3 st = _MCSunLocal.rgb; float od = MCCloudOD(wp) + MCSmokeOD(wp);
    float deckLit = saturate(_MCSunDir.y * 1.5 + .13) * .30; float high = exp(-max(wp.y - 6000, 0) / 9000); float3 deck = st * deckLit * high + (up + anti) * .22; float a = dot(n.xz, h);
    float3 side = lerp(anti, min(sunny, 6) * .8, a * .5 + .5); float3 c = side * .55 * (1 - abs(n.y) * .6) + up * (.25 + .75 * saturate(n.y)) * .6 + deck * saturate(.5 - n.y * .75); return c * _MCAmbTop.rgb * _MCAmbTop.w * lerp(.35, 1, exp(-od * .35)) + st * .035 * exp(-od * .3);
}
void GetSurfaceAndBuiltinData(FragInputs input, float3 V, inout PositionInputs posInput, out SurfaceData s, out BuiltinData b)
{
    int part = (int)(input.texCoord1.x + .5); float glow = input.texCoord1.y; float2 m = input.texCoord0.xy; float3 P = input.positionRWS, N = normalize(input.tangentToWorld[2]), n = N; float px = max(length(ddx(P)), length(ddy(P))) * .75 + 1e-6; float dist = length(P);
    if (_HullQ.w > 4.5 && _HullQ.w < 5.5) clip(dot(N, V)); // wires of the far side stay hidden
    if (_HullQ.w > 5.5 && _HullQ.w < 6.5) { if (_HullSec.w < -.5 && dot(_HullSec.xyz, _HullSec.xyz) < .5) { if (TransformWorldToObject(P).x > .005) discard; } else if (dot(_HullSec.xyz, P) > _HullSec.w) discard; }
    float3 alb = _HullColor.rgb; float smooth = .62, metal = 0, coat = _HullP.z, ao = 1; float3 emis = 0; float scale = _HullP.x, wear = _HullP.y; float id, edge; float pu = max(length(ddx(m)), length(ddy(m))) * .75 + 1e-6; float ln = Panels(m + _HullQ.y, scale, pu, id, edge); float grime = Fbm2(float2(m.x * 1.7, m.y * .35) / scale + 31 * id); float micro = Fbm2(m * 9 / scale);
    float near = saturate(1.4 - px * 90 / scale);
    if (part == 0) { alb *= lerp(.93, 1.05, id); smooth = lerp(.58, .72, frac(id * 7.7)); if (id > .90) { alb *= .80; smooth -= .08; } }
    else if (part == 1) { alb = _AccentColor.rgb * lerp(.95, 1.05, id); smooth = .70; }
    else if (part == 2) { alb = _DarkColor.rgb * lerp(.85, 1.2, id); smooth = .44 + .12 * id; coat = 0; float g = frac(m.y / (.05 * scale)); float slat = smoothstep(.12, .3, g) * smoothstep(.9, .72, g); if (id > .55) { ao *= lerp(1, lerp(.35, 1, slat), near); alb *= lerp(1, slat * .8 + .3, near); } }
    else if (part == 3) { alb = lerp(float3(.56, .55, .54), float3(.42, .43, .46), id); metal = 1; smooth = .60 + .14 * micro; coat = 0; }
    else if (part == 8) { alb = _StripeColor.rgb; smooth = .7; }
    if (part <= 3 || part == 8)
    {
        float chip = smoothstep(.74, .80, micro * .6 + Fbm2(m * 3.1 / scale) * .55 + wear * .22 - saturate(edge / (.05 * scale)) * .30) * near * (part == 3 ? 0 : 1); alb = lerp(alb, float3(.50, .49, .47), chip * .85); metal = lerp(metal, 1, chip * .8); coat *= 1 - chip;
        float st = saturate(grime * 1.5 - .62) * wear; alb *= 1 - .34 * st; smooth -= .16 * st; alb *= 1 - .55 * ln; ao *= 1 - .6 * ln; smooth = lerp(smooth, .25, ln * .8);
        float2 rv = float2(frac(m.y / (.085 * scale)) - .5, 0) * .085 * scale; float re = edge - .022 * scale; float rd = length(float2(rv.x, re)); float riv = saturate((.0062 * scale - rd) / px + .5) * saturate(.012 * scale / px - .6); alb *= 1 - .22 * riv; n = Bump(P, N, (-ln * .004 * scale + riv * .0015 * scale + micro * .0006 * scale) * near, 1);
    }
    else if (part == 4)
    {
        alb = float3(.012, .010, .008); smooth = .965; coat = 0; metal = 0; float fr = pow(1 - saturate(dot(N, V)), 4); emis = 0;
        if (_HullQ.x > .5)
        {
            float3 o = TransformWorldToObject(P), d = normalize(TransformWorldToObjectDir(-V, false)); float best = 1e5; float3 hn, col = float3(.010, .011, .013) + .012 * saturate(o.y - .5); float3 sunOS = normalize(TransformWorldToObjectDir(_MCSunDir.xyz, false)); float t = Ell(o, d, float3(0, .70, 2.92), float3(.125, .15, .155), hn); float3 c = 0;
            if (t < best) { best = t; float3 h = o + d * t; float vis = step(h.z, 2.98) ; c = lerp(float3(.02, .02, .025) + .5 * pow(saturate(dot(reflect(d, hn), sunOS)), 30), _HullColor.rgb * .5 * (saturate(dot(hn, sunOS)) * .5 + .12), vis); }
            t = Ell(o, d, float3(0, .42, 2.86), float3(.24, .20, .17), hn); if (t < best) { best = t; c = float3(.10, .105, .115) * (saturate(dot(hn, sunOS)) * .6 + .15); } t = Ell(o, d, float3(0, .52, 2.60), float3(.19, .42, .09), hn); if (t < best) { best = t; c = float3(.030, .030, .034) * (saturate(dot(hn, sunOS)) + .3); }
            t = Ell(o, d, float3(0, .44, 3.72), float3(.30, .15, .15), hn); if (t < best) { best = t; float3 h = o + d * t; c = float3(.02, .02, .022) + (h.z < 3.70 ? float3(1, .55, .16) * .30 * step(.35, frac(h.x * 13)) * step(.4, frac(h.y * 17)) : 0); }
            col = best < 1e4 ? c : col; emis = col * (Luminance(_MCSunLocal.rgb) * .16 + .10) * (1 - fr) * lerp(1, float3(1, .74, .42), .55);
        }
    }
    else if (part == 5) { float a = frac(m.x / (.115 * scale)); float seam = LineAA(min(a, 1 - a) * .115 * scale, .006 * scale, px); float h = saturate(m.y / (1.0 * scale)); alb = lerp(float3(.20, .19, .19), float3(.46, .42, .38), micro); alb = lerp(alb, float3(.30, .33, .52), smoothstep(.2, .6, h) * .5); alb = lerp(alb, float3(.50, .34, .20), smoothstep(.55, .95, h) * .6); alb *= 1 - .8 * seam; metal = 1; smooth = .50; coat = 0; ao = 1 - .6 * seam; emis = _GlowColor.rgb * _HullP.w * smoothstep(.7, 1.2, 1 - h) * .10; }
    else if (part == 6) { alb = .02; smooth = .3; coat = 0; emis = _GlowColor.rgb * glow * _HullQ.z * (glow > .52 && glow < .8 ? _HullP.w * 26 + .15 : 16); }
    else // inside of an intake: painted duct that loses the light, compressor face at its end (marked by the glow channel)
    {
        coat = 0; smooth = .45; if (glow > 1.5) { float2 q = m; float rr = saturate(q.y / .34), an = q.x * 22; float blade = frac(an + rr * 1.1); alb = lerp(.02, .16, smoothstep(.05, .5, blade) * smoothstep(1, .75, blade)) * step(.30, rr) + .05 * (1 - step(.30, rr)); metal = .8; ao = .22; }
        else { float in01 = saturate(m.y / 3.4); alb = lerp(.02, _HullColor.rgb * .55, pow(in01, 4)); float ring = LineAA(frac(m.y / .42) * .42 - .21, .006, pu); alb *= 1 - .6 * ring; ao = lerp(.04, .55, in01 * in01); }
    }
    if (MC_CEL)
    {
        float3 Vn = V, L = _MCSunDir.xyz; float3 wp = P + MCCam(); float nl = dot(N, L); float occ = exp(-(MCCloudOD(wp) + MCSmokeOD(wp)) * .8); float lit = smoothstep(-.02, .02, nl - .08) * step(.35, occ), mid = smoothstep(-.02, .02, nl + .38); float3 base = part == 4 ? _StripeColor.rgb * .45 + .03 : part == 3 || part == 5 ? float3(.42, .43, .47) : alb;
        float3 sun = _MCSunLocal.rgb * .30, amb = MCAmbientSky() * .84 + _MCSunLocal.rgb * .03; float3 c = base * (amb * lerp(.62, 1, mid) + sun * lit); float3 h = normalize(L + Vn); float sp = step(part == 4 ? .985 : .992, dot(N, h)) * (part == 2 ? .3 : 1); c += sun * sp * .55 * occ; float rim = step(.70, 1 - saturate(dot(N, Vn))) * smoothstep(-.1, .3, nl + .25); c += (sun * .22 + amb * .25) * rim * base;
        emis = part == 6 ? emis * .8 : c; alb = 0; metal = 0; coat = 0; smooth = 0; ao = 1; n = N;
    }
    if (_HullQ.w > .5) { alb = 0; metal = 0; smooth = 0; coat = 0; n = N; float3 c = N * .5 + .5; if (_HullQ.w > 1.5) c = float3(frac(m), .2); if (_HullQ.w > 2.5) { float h = part * .137; c = .5 + .5 * cos(6.2832 * (h + float3(0, .33, .67))); } if (_HullQ.w > 3.5) c = lerp(float3(.13, .21, .31), float3(1, .78, .3), saturate(ln * 1.6)) + edge / scale * .4; if (_HullQ.w > 4.5) c = float3(.22, .92, 1) * (N.y * .3 + .7); if (_HullQ.w > 5.5) c = dot(N, V) < 0 ? float3(1, .36, .16) : float3(.24, .28, .34) * (.5 + .5 * abs(dot(N, V))); if (_HullQ.w > 6.5) { float q = frac(_HullQ.w); c = (q < .05 ? float3(.35, 1, .45) : q < .15 ? float3(1, .8, .25) : float3(1, .32, .25)) * (.35 + .65 * abs(dot(N, V))); } emis = c * c * 2.2; }
    float3 R = reflect(-V, n); float nv = saturate(dot(n, V)), schlick = pow(1 - nv, 5); float ownMirror = 0;
    if (!MC_CEL && _HullQ.w < .5) { float3 film = part == 4 ? float3(1, .80, .52) * .16 : .045 * coat; float3 F = film + (1 - film) * schlick * (part == 4 ? .9 : .65 * coat); if (part == 4 || coat > .05) { emis += Mirror(R, P + MCCam()) * F * lerp(1, ao, .7); ownMirror = part == 4 ? 1 : .5; } }
    ZERO_INITIALIZE(SurfaceData, s); s.materialFeatures = MATERIALFEATUREFLAGS_LIT_STANDARD; if (coat > .01) s.materialFeatures |= MATERIALFEATUREFLAGS_LIT_CLEAR_COAT;
    // specular antialiasing from geometric curvature
    float3 dnx = ddx(N), dny = ddy(N); float var = min(.5 * (dot(dnx, dnx) + dot(dny, dny)), .18); float rough = PerceptualSmoothnessToRoughness(saturate(smooth)); smooth = RoughnessToPerceptualSmoothness(sqrt(saturate(rough * rough + var)));
    s.baseColor = saturate(alb); s.normalWS = n; s.geomNormalWS = N; s.tangentWS = Orthonormalize(input.tangentToWorld[0].xyz + float3(1e-5, 0, 0), n); s.perceptualSmoothness = saturate(smooth); s.ambientOcclusion = saturate(ao); s.metallic = saturate(metal); s.coatMask = saturate(coat);
    s.specularOcclusion = GetSpecularOcclusionFromAmbientOcclusion(ClampNdotV(dot(n, V)), s.ambientOcclusion, PerceptualSmoothnessToRoughness(s.perceptualSmoothness)); s.specularOcclusion *= 1 - ownMirror; if (MC_CEL || _HullQ.w > .5) s.specularOcclusion = 0; s.ior = 1; s.atDistance = 1; s.transmittanceColor = 1;
    InitBuiltinData(posInput, 1, s.normalWS, -s.normalWS, 0, 0, b); b.bakeDiffuseLighting = MC_CEL || _HullQ.w > .5 ? 0 : Hemi(n, P + MCCam()); b.backBakeDiffuseLighting = 0; b.emissiveColor = max(emis, 0); PostInitBuiltinData(V, posInput, s, b);
}
#endif
