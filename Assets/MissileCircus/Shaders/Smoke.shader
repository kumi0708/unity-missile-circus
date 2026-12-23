Shader "Hidden/MissileCircus/Smoke"
{
    HLSLINCLUDE
    #pragma target 4.5
    #pragma only_renderers d3d11
    #pragma vertex Vert
    #pragma fragment Frag
    #include "Composite.hlsl"
    #include "SmokeData.hlsl"
    StructuredBuffer<Puff> _PuffsR; StructuredBuffer<uint> _Order; TEXTURE2D(_MCPuffA); TEXTURE2D(_MCPuffB);
    struct V2F { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float2 q : TEXCOORD1; nointerpolation float4 sun : COLOR0; nointerpolation float4 amb : COLOR1; nointerpolation float4 loc : COLOR2; nointerpolation float4 emis : COLOR3; nointerpolation float3 ls : TEXCOORD2; nointerpolation float3 ll : TEXCOORD3; float4 med : TEXCOORD4; nointerpolation float2 dr : TEXCOORD5; };
    V2F Vert(uint vid : SV_VertexID, uint iid : SV_InstanceID)
    {
        V2F o; Puff p = _PuffsR[_Order[iid]]; float2 c = float2(vid == 1 || vid == 2 || vid == 4 ? 1 : -1, vid == 2 || vid == 4 || vid == 5 ? 1 : -1); float3 rel = p.pos - MCCam(); float dist = max(length(rel), .01); float3 f = rel / dist;
        float3 up = abs(f.y) > .99 ? float3(0, 0, 1) : float3(0, 1, 0), rt = normalize(cross(up, f)); up = cross(f, rt); float L = length(p.stretch); float3 ax, ay; float ex = 1;
        float3 sp = p.stretch - f * dot(p.stretch, f); float sl = length(sp); if (sl > p.radius * .15) { ax = sp / sl; ay = cross(f, ax); ex = 1 + sl / p.radius; } else { float s, k; sincos(p.rot, s, k); ax = rt * k + up * s; ay = up * k - rt * s; }
        float3 w = rel + (ax * c.x * ex + ay * c.y) * p.radius * 1.32; o.pos = mul(UNITY_MATRIX_VP, float4(w, 1)); o.q = c; float2 t = float2(p.frame % 8, p.frame / 8); o.uv = (t + c * .492 + .5) / float2(8, 4);
        o.sun = float4(UnpackRGB(p.sun), p.alpha); o.amb = float4(UnpackRGB(p.amb), p.erode); o.loc = float4(UnpackRGB(p.loc), dot(o.sun.rgb + o.amb.rgb, 1) < 1e-5 ? 1 : 0); o.emis = float4(UnpackRGB(p.emis), 0); float3 s = _MCSunDir.xyz, l = UnpackDir(p.locDir);
        o.ls = float3(dot(s, ax), dot(s, ay), dot(s, f)); o.ll = float3(dot(l, ax), dot(l, ay), dot(l, f)); float2 suv = o.pos.xy / max(o.pos.w, 1e-3) * .5 + .5; suv.y = 1 - suv.y; o.med = MCMediumFront(saturate(suv), dist); o.dr = float2(dist, p.radius); return o;
    }
    float SixWay(float3 a, float3 b, float3 l) { float3 w = l * l; return dot(w, l > 0 ? a : b); }
    void Frag(V2F i, out float4 col : SV_Target0, out float4 dep : SV_Target1)
    {
        float2 suv = i.pos.xy * _MCSmokeRes.zw;
        if (i.loc.a > .5) // spark: a needle of light, bright at the leading end
        {
            float x = i.q.x * .5 + .5, w = lerp(.10, .62, x * x), v = saturate(1 - abs(i.q.y) / w); v *= v * pow(x, 1.4) * smoothstep(1, .86, x); float ds = LoadCameraDepth(suv * _MCScreen.xy); if (v < .004 || (ds > 0 && LinearEyeDepth(ds, _ZBufferParams) < i.pos.w)) discard;
            col = float4(i.emis.rgb * (MC_CEL ? step(.12, v) * .5 : v * 1.7) * i.med.a, 0); dep = 0; return;
        }
        float4 A = SAMPLE_TEXTURE2D(_MCPuffA, s_linear_clamp_sampler, i.uv); float a = A.a; float er = i.amb.w * .62; a = saturate((a - er * (1.15 - a * .5)) / (1 - er)) * i.sun.a; if (a < .003) discard;
        float d = LoadCameraDepth(suv * _MCScreen.xy); if (d > 0) { float zs = LinearEyeDepth(d, _ZBufferParams); a *= saturate((zs - i.pos.w + i.dr.y * .15) / (i.dr.y * .55)); }
        float4 B = SAMPLE_TEXTURE2D(_MCPuffB, s_linear_clamp_sampler, i.uv); float cs = i.ls.z; float fwd = pow(saturate(cs), 5) * 1.9 * (1 - a * .75); float s6 = SixWay(A.rgb, B.rgb, i.ls);
        float3 c;
        if (MC_CEL) { float l = SixWay(A.rgb, B.rgb, i.ls) * .9 + i.q.y * .10; float3 base = i.amb.rgb * .34, sun = i.sun.rgb; c = MCToon3(l * 1.35, base * .95 + sun * .03, base + sun * .085, base + sun * .175, .05) + i.loc.rgb * .10 + i.emis.rgb * step(.25, B.a) * .55; a = smoothstep(.16, .26, a / max(i.sun.a, .05)) * saturate(i.sun.a * 1.7); }
        else { float am = lerp(dot(A.rgb + B.rgb, 1.0 / 6), A.g, .35); c = i.sun.rgb * (s6 * .30 + fwd * .30) + i.amb.rgb * am * .62 + i.loc.rgb * (SixWay(A.rgb, B.rgb, i.ll) * .30 + .02) + i.emis.rgb * (.04 + 1.9 * pow(B.a, 2.6)); }
        if (_MCCelP.z > .5) { float g = saturate(i.amb.w / .9); c = (.5 + .5 * cos(6.2832 * (g * .75 + float3(0, .33, .67)))) * Luminance(MCAmbientSky()) * 1.6; } col = float4(i.med.rgb * a + c * i.med.a * a, a); dep = float4(i.dr.x * a, a, 0, a);
    }
    ENDHLSL
    SubShader { Tags { "RenderPipeline" = "HDRenderPipeline" } Pass { ZWrite Off ZTest Always Cull Off Blend One OneMinusSrcAlpha HLSLPROGRAM
        ENDHLSL } }
}
