Shader "Hidden/MissileCircus/LightForms"
{
    // Chapter "Infinity": strands of light. Every vertex evaluates closed curves at the current time; nothing is stored.
    HLSLINCLUDE
    #pragma target 4.5
    #pragma only_renderers d3d11
    #pragma vertex Vert
    #pragma fragment Frag
    #include "Composite.hlsl"
    float4 _Form; // film time, strands, segments, gain
    float4 _Heart; // xyz, world time
    #define TAU 6.2831853
    float S5(float x) { x = saturate(x); return x * x * x * (x * (x * 6 - 15) + 10); }
    float3 Rot(float3 p, float a, float b) { float s, c; sincos(a, s, c); p.xz = float2(p.x * c + p.z * s, -p.x * s + p.z * c); sincos(b, s, c); p.yz = float2(p.y * c - p.z * s, p.y * s + p.z * c); return p; }
    // s: strand 0..1, u: position along strand 0..1, h: strand hash, T: seconds since 150
    float3 Bloom(float s, float u, float3 h, float T) { float a = s * TAU * 89, el = lerp(1.25, -.25, frac(s * 4)); float R = 1500 + 800 * frac(s * 4); float e = u; float3 d = float3(cos(a) * cos(el), sin(el), sin(a) * cos(el)); return d * (60 + R * e) + cross(float3(0, 1, 0), d) * 170 * e * e - float3(0, 520 * e * e, 0) - float3(0, 420, 0); }
    float3 Vortex(float s, float u, float3 h, float T) { float arm = floor(s * 5) / 5; float q = frac(s * 5); float x = u; float r = 60 + 1050 * pow(x, 1.25) * (1 + (q - .5) * .34); float a = arm * TAU + 7.5 * pow(1 - x * .82, 1.5) + T * .55 + (q - .5) * .55; float y = 520 * exp(-r / 260) - 240 + (h.x - .5) * 170 * x + 60 * sin(a * 2 + r * .006); return float3(cos(a) * r, y, sin(a) * r); }
    float3 Knot(float s, float u, float3 h, float T) { float a = u * TAU, p = 3, q = 7; float3 c0; float r = 620 + 235 * cos(q * a); c0 = float3(cos(p * a) * r, sin(p * a) * r, 235 * sin(q * a)); float da = .004; float a1 = a + da, r1 = 620 + 235 * cos(q * a1); float3 c1 = float3(cos(p * a1) * r1, sin(p * a1) * r1, 235 * sin(q * a1)); float3 t = normalize(c1 - c0), n = normalize(cross(t, normalize(c0))), b = cross(t, n); float f = s * TAU * 13 + a * 9 + T * .8; float rad = 26 + 84 * sqrt(h.y) * (.72 + .28 * sin(a * 21 + T)); return Rot(c0 + (n * cos(f) + b * sin(f)) * rad, T * .13, .5); }
    float3 Rings(float s, float u, float3 h, float T) { int k = (int)(s * 3); float q = frac(s * 3); float a = u * TAU, R = 830; float st = floor(q * 5); float ph = st * TAU / 5; float br = 78; float rr = R + br * cos(a * 10 + ph + T * .6) + (h.x - .5) * 34, y = br * sin(a * 10 + ph + T * .6) + (h.y - .5) * 34; float3 p = float3(cos(a) * rr * 1.35, y, sin(a) * rr * .82); p = k == 0 ? p : k == 1 ? p.yzx : p.zxy; return Rot(p, T * .16, .35); }
    float3 Flower(float s, float u, float3 h, float T) { float layer = floor(s * 6) / 6; float q = frac(s * 6); float a = u * TAU; float k = 5 + (layer > .4 ? 3 : 0) ; float open = lerp(.55, 1.12, layer); float r = abs(cos(k * .5 * a + layer * 2)); r = pow(r, .62) * (1120 * open) * (.30 + .70 * q); float y = r * r * .00052 * (1.25 - layer * 1.5) + 260 * (1 - layer) * q - 150 + 40 * sin(a * k + T); return Rot(float3(cos(a) * r, y, sin(a) * r), T * .11, -.18); }
    float3 Curve(float s, float u, float3 h, float f)
    {
        float T = f - 150; float d = h.z * .9; float3 p = Bloom(s, u, h, T); p = lerp(p, Vortex(s, u, h, T), S5((T + 1.6 - d) / 3.4)); p = lerp(p, Knot(s, u, h, T), S5((T - 5.4 - d) / 2.2)); p = lerp(p, Rings(s, u, h, T), S5((T - 11.4 - d) / 2.2)); p = lerp(p, Flower(s, u, h, T), S5((T - 16.4 - d) / 2.2));
        float c = S5((T - 20.6 - d * 1.2) / 4.2); float s1, c1; sincos(c * 5 * (1 - u * .3), s1, c1); p = float3(p.x * c1 + p.z * s1, p.y, -p.x * s1 + p.z * c1); return p * (1 - c * .9985);
    }
    struct V2F { float4 pos : SV_POSITION; float2 q : TEXCOORD0; nointerpolation float3 col : COLOR0; };
    V2F Vert(uint vid : SV_VertexID, uint iid : SV_InstanceID)
    {
        V2F o; uint seg = vid / 6, c = vid % 6; float2 e = float2(c == 1 || c == 2 || c == 4 ? 1 : 0, c == 2 || c == 4 || c == 5 ? 1 : -1); float n = _Form.z; float s = (iid + .5) / _Form.y; float3 h = MCHash3(MCHashU(iid * 7919u + 17u)); float f = _Form.x, T = f - 150; float3 heart = _Heart.xyz - MCCam();
        float u0 = seg / n, u1 = (seg + 1) / n; float3 a = heart + Curve(s, u0, h, f), b = heart + Curve(s, u1, h, f), p = e.x > .5 ? b : a; float d = length(p); float4 ca = mul(UNITY_MATRIX_VP, float4(a, 1)), cb = mul(UNITY_MATRIX_VP, float4(b, 1)); float2 asp = float2(_MCScreen.x / _MCScreen.y, 1); float2 dir = cb.xy / max(cb.w, .1) - ca.xy / max(ca.w, .1); dir *= asp; dir /= max(length(dir), 1e-5); float2 nr = float2(-dir.y, dir.x);
        float w = lerp(1.1, 2.6, h.x * h.x); float px = w * abs(UNITY_MATRIX_P._m11) * .5 * _MCScreen.y / max(d, 1), wide = max(px, 1.15), dim = px / wide; o.pos = e.x > .5 ? cb : ca; if (min(ca.w, cb.w) < .3) o.pos = 0; o.pos.xy += nr / asp * e.y * wide * 2 / _MCScreen.y * o.pos.w; o.q = float2(e.x, e.y);
        float run = frac(u0 * (2 + floor(h.x * 3)) - T * lerp(.10, .26, h.y) + h.z); float comet = pow(run, 7) * 5 + .32; float tw = MCHash1(MCHashU(iid * 911u + seg)); float spark = pow(tw, 40) * 14 * (.5 + .5 * sin(T * 9 + tw * 400));
        float3 gold = float3(1, .46, .10), blue = float3(.07, .30, 1), white = float3(1, .82, .58); float kn = S5((T - 5.4) / 2.2) * (1 - S5((T - 11.4) / 2.2)); float mixv = .5 + .5 * sin(lerp(s * TAU * 3 + u0 * 5, u0 * TAU * 2 + s * .9, kn) + T * .35); float3 col = lerp(gold, blue, smoothstep(.25, .75, mixv)); col = lerp(col, white, saturate(comet * .10 + spark * .08 - .05)); float fade = S5((T + 3.5) / 3.5) * (1 - S5((T - 24.2) / 1.2)); float conv = S5((T - 21) / 4); float soft = saturate((d - 4) / 60); float core = saturate(length(a - heart) / 520 + conv); fade *= lerp(.12, 1, core * core);
        o.col = col * (comet + spark) * fade * dim * (1 + 1.6 * (1 - S5((T - 5) / 3))) * _Form.w * soft * lerp(1, .22, conv) * GetCurrentExposureMultiplier(); return o;
    }
    float4 Frag(V2F i) : SV_Target { float v = saturate(1 - abs(i.q.y)); return float4(i.col * v * v * 1.6, 0); }
    ENDHLSL
    SubShader { Tags { "RenderPipeline" = "HDRenderPipeline" } Pass { ZWrite Off ZTest LEqual Cull Off Blend One One HLSLPROGRAM
        ENDHLSL } }
}
