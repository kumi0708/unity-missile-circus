Shader "Hidden/MissileCircus/Paths"
{
    // The category view of the studio page: every live path as a line whose colour and dash pattern both name its kind.
    HLSLINCLUDE
    #pragma target 4.5
    #pragma only_renderers d3d11
    #pragma vertex Vert
    #pragma fragment Frag
    #include "Composite.hlsl"
    #include "SmokeData.hlsl"
    StructuredBuffer<uint> _Ids; StructuredBuffer<TrackGPU> _TracksR; StructuredBuffer<float4> _SamplesR; float4 _Path; // world time, segments, seconds shown
    static const float3 Cols[7] = { float3(1, 1, 1), float3(1, .72, .35), float3(.45, .75, 1), float3(.75, 1, .55), float3(.75, .8, .85), float3(1, .45, .75), float3(1, .38, .28) };
    static const float2 Dash[7] = { float2(99, 0), float2(14, 5), float2(7, 4), float2(3, 4), float2(10, 9), float2(20, 3), float2(2, 7) };
    float3 At(TrackGPU T, float t) { float x = clamp((t - T.t0) * T.rate, 0, T.count - 1.001); int i = (int)x; float f = x - i; int a = T.first, n = T.count - 1; return CatmullRom(_SamplesR[a + max(i - 1, 0)].xyz, _SamplesR[a + i].xyz, _SamplesR[a + min(i + 1, n)].xyz, _SamplesR[a + min(i + 2, n)].xyz, f); }
    struct V2F { float4 pos : SV_POSITION; float2 q : TEXCOORD0; nointerpolation float4 col : COLOR0; nointerpolation float2 dash : TEXCOORD1; };
    V2F Vert(uint vid : SV_VertexID, uint iid : SV_InstanceID)
    {
        V2F o; TrackGPU T = _TracksR[_Ids[iid]]; uint seg = vid / 6, c = vid % 6; float e = c == 1 || c == 2 || c == 4 ? 1 : 0, sd = c == 2 || c == 4 || c == 5 ? 1 : -1; float hi = min(_Path.x, T.t1), lo = max(T.t0, hi - _Path.z), dt = (hi - lo) / _Path.y; float ta = lo + seg * dt, tb = ta + dt; float3 A = At(T, ta), B = At(T, tb), a = A - MCCam(), b = B - MCCam();
        float4 ca = mul(UNITY_MATRIX_VP, float4(a, 1)), cb = mul(UNITY_MATRIX_VP, float4(b, 1)); float2 asp = float2(_MCScreen.x / _MCScreen.y, 1), d = (cb.xy / max(cb.w, .1) - ca.xy / max(ca.w, .1)) * asp; d /= max(length(d), 1e-5); float2 nr = float2(-d.y, d.x); o.pos = e > .5 ? cb : ca; if (min(ca.w, cb.w) < .3 || hi <= lo) o.pos = 0; float w = _MCScreen.y / 1080 * 1.6; o.pos.xy += nr / asp * sd * w * 2 / _MCScreen.y * o.pos.w;
        // dash length is constant along the path in metres and steps by powers of two with distance, so it neither swims nor shimmers
        float dist = max(length(a), 5), mpp = dist * 2 / (abs(UNITY_MATRIX_P._m11) * 1080), q = exp2(ceil(log2(mpp))); float sp = length(At(T, min(ta + .05, T.t1)) - At(T, max(ta - .05, T.t0))) / max(min(ta + .05, T.t1) - max(ta - .05, T.t0), 1e-3); float s = (e > .5 ? tb : ta) - T.t0; o.q = float2(s * sp / q, sd); int k = clamp(T.style, 0, 6); o.dash = Dash[k]; float age = (hi - ta) / _Path.z; o.col = float4(Cols[k], saturate(1.3 - age) * (T.t1 < _Path.x ? .5 : 1)); return o;
    }
    float4 Frag(V2F i) : SV_Target { float per = i.dash.x + i.dash.y; if (i.dash.y > 0 && frac(i.q.x / per) * per > i.dash.x) discard; float a = i.col.a * saturate((1 - abs(i.q.y)) * 2.2); return float4(i.col.rgb * a * 1.1 , a) * float4(1, 1, 1, .9); }
    ENDHLSL
    SubShader { Tags { "RenderPipeline" = "HDRenderPipeline" } Pass { ZWrite Off ZTest LEqual Cull Off Blend One OneMinusSrcAlpha HLSLPROGRAM
        ENDHLSL } }
}
