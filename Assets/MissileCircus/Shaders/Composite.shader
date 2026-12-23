Shader "Hidden/MissileCircus/Composite"
{
    HLSLINCLUDE
    #pragma target 4.5
    #pragma only_renderers d3d11
    #pragma vertex Vert
    #include "Composite.hlsl"
    #include "Packages/com.unity.render-pipelines.high-definition/Runtime/Material/Builtin/BuiltinData.hlsl"
    TEXTURE2D(_MCSmokeCol); TEXTURE2D(_MCSmokeZ);
    struct V2F { float4 pos : SV_POSITION; };
    V2F Vert(uint id : SV_VertexID) { V2F o; o.pos = GetFullScreenTriangleVertexPosition(id); return o; }
    float3 RayOf(float2 px, out float2 uv) { uv = px * _MCScreen.zw; return ComputeWorldSpacePosition(uv, 1e-7, UNITY_MATRIX_I_VP); }

    float4 FragMedium(V2F i) : SV_Target // sky, sea, air and clouds under and over HDRP's opaque image
    {
        float2 uv; float3 dir = normalize(RayOf(i.pos.xy, uv)); float d = LoadCameraDepth(i.pos.xy); float t; float3 c = 0; float keep = 1; float4 air;
        if (d > 0) { t = length(ComputeWorldSpacePosition(uv, d, UNITY_MATRIX_I_VP)); air = MCAirAt(uv, t); }
        else { keep = 0; float ts = MCSeaT(dir); if (ts > 0) { t = ts; c = MCOcean(dir, t); air = MCAirAt(uv, t); } else { t = 1e6; c = MCSkyBackdrop(dir, true); air = float4(0, 0, 0, 1); } }
        float dc; float4 cl = MCCloudFront(uv, t, dc), ac = MCAirAt(uv, min(dc, t)); float3 add = cl.a * (c * air.a + air.rgb) + (1 - cl.a) * ac.rgb + ac.a * cl.rgb;
        return float4(add * GetCurrentExposureMultiplier(), keep * cl.a * air.a);
    }
    // depth aware upsample of the smoke buffer
    float4 FragSmoke(V2F i) : SV_Target
    {
        float2 uv = i.pos.xy * _MCScreen.zw; return SAMPLE_TEXTURE2D_LOD(_MCSmokeCol, s_linear_clamp_sampler, uv, 0) * float4(GetCurrentExposureMultiplier().xxx, 1);
    }
    // Clouds, sea and smoke have no geometry, so HDRP would reproject them as if they were at infinity. Give TAA and motion blur their real motion.
    float4 FragMotion(V2F i) : SV_Target
    {
        float2 uv; float3 ray = RayOf(i.pos.xy, uv); float3 dir = normalize(ray); float d = LoadCameraDepth(i.pos.xy); float4 cl = SAMPLE_TEXTURE2D_LOD(_MCCloudCol, s_linear_clamp_sampler, uv, 0); float dc = SAMPLE_TEXTURE2D_LOD(_MCCloudDepth, s_linear_clamp_sampler, uv, 0).x;
        float t = -1, op = d > 0 ? length(ComputeWorldSpacePosition(uv, d, UNITY_MATRIX_I_VP)) : 1e6; if (d == 0) { float ts = MCSeaT(dir); if (ts > 0) t = ts; }
        if (cl.a < .6 && dc < op) t = dc; float2 z = SAMPLE_TEXTURE2D_LOD(_MCSmokeZ, s_linear_clamp_sampler, uv, 0).xy; if (z.y > .35) { float zs = z.x / z.y; if (zs < op) t = zs; }
        if (t < 0) discard; float3 p = dir * t; float4 a = mul(UNITY_MATRIX_UNJITTERED_VP, float4(p, 1)), b = mul(UNITY_MATRIX_PREV_VP, float4(p, 1)); float2 mv = a.xy / a.w - b.xy / b.w; mv.y = -mv.y; float4 o; EncodeMotionVector(mv * .5, o); return o;
    }
    ENDHLSL
    SubShader
    {
        Tags { "RenderPipeline" = "HDRenderPipeline" } ZWrite Off ZTest Always Cull Off
        Pass { Name "Medium" Blend One SrcAlpha HLSLPROGRAM
            #pragma fragment FragMedium
            ENDHLSL }
        Pass { Name "Smoke" Blend One OneMinusSrcAlpha HLSLPROGRAM
            #pragma fragment FragSmoke
            ENDHLSL }
        Pass { Name "Motion" Blend Off HLSLPROGRAM
            #pragma fragment FragMotion
            ENDHLSL }
    }
}
