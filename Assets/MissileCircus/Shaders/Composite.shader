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
        else { keep = 0; float ts = MCSeaT(dir); if (ts > 0) { t = ts; c = MCOcean(dir, t); float4 fd = MCFarDeck(dir); c = lerp(c, fd.rgb, fd.a); air = MCAirAt(uv, t); } else { t = 1e6; c = MCSkyBackdrop(dir, true); air = float4(0, 0, 0, 1); } }
        float dc; float4 cl = MCCloudFront(uv, t, d <= 0, dc), ac = MCAirAt(uv, min(dc, t)); float3 add = cl.a * (c * air.a + air.rgb) + (1 - cl.a) * ac.rgb + ac.a * cl.rgb;
        return float4(add * GetCurrentExposureMultiplier(), keep * cl.a * air.a);
    }
    // depth aware upsample of the smoke buffer
    float4 FragSmoke(V2F i) : SV_Target
    {
        // each low resolution texel was clipped against the scene depth at its own centre; only texels that saw the same surface may speak for this pixel
        float2 q = i.pos.xy * _MCScreen.zw * _MCSmokeRes.xy - .5, b = floor(q), f = q - b; float d0 = LoadCameraDepth(i.pos.xy), z0 = d0 > 0 ? LinearEyeDepth(d0, _ZBufferParams) : 6e4; float4 sum = 0, best = 0; float w = 0, bd = 1e9;
        [unroll] for (int k = 0; k < 4; k++)
        {
            float2 o = float2(k & 1, k >> 1), t = clamp(b + o, 0, _MCSmokeRes.xy - 1); float d = LoadCameraDepth(clamp((t + .5) * _MCSmokeRes.zw * _MCScreen.xy, 0, _MCScreen.xy - 1)), z = d > 0 ? LinearEyeDepth(d, _ZBufferParams) : 6e4, e = abs(z - z0) / (z0 * .02 + .5);
            float4 c = _MCSmokeCol[uint2(t)]; float2 g = lerp(1 - f, f, o); float v = g.x * g.y * exp(-e); sum += c * v; w += v; if (e < bd) { bd = e; best = c; }
        }
        return (w > .02 ? sum / w : best) * float4(GetCurrentExposureMultiplier().xxx, 1);
    }
    // Clouds, sea and smoke have no geometry, so HDRP would reproject them as if they were at infinity. Give TAA and motion blur their real motion.
    float4 FragMotion(V2F i) : SV_Target
    {
        float2 uv; float3 ray = RayOf(i.pos.xy, uv); float3 dir = normalize(ray); float d = LoadCameraDepth(i.pos.xy); float4 cl = SAMPLE_TEXTURE2D_LOD(_MCCloudCol, s_linear_clamp_sampler, uv, 0); float dc = SAMPLE_TEXTURE2D_LOD(_MCCloudDepth, s_linear_clamp_sampler, uv, 0).x;
        float t = -1, op = d > 0 ? length(ComputeWorldSpacePosition(uv, d, UNITY_MATRIX_I_VP)) : 1e6; if (d == 0) { float ts = MCSeaT(dir); if (ts > 0) t = ts; }
        if (cl.a < .6 && dc < op) t = dc; float2 z = SAMPLE_TEXTURE2D_LOD(_MCSmokeZ, s_linear_clamp_sampler, uv, 0).xy; if (z.y > .35) { float zs = z.x / z.y; if (zs < op) t = zs; }
        if (t < 0) discard; float3 p = dir * t; float4 a = mul(UNITY_MATRIX_UNJITTERED_VP, float4(p, 1)), b = mul(UNITY_MATRIX_PREV_VP, float4(p, 1)); float2 mv = a.xy / a.w - b.xy / b.w; mv.y = -mv.y; float4 o; EncodeMotionVector(mv * .5, o); return o;
    }
    float _MCSliceSplit; // 0: the three noises as one colour picture for STUDIO, else the height of three separate panels (shape, detail, weather)
    float4 FragSlice(V2F i) : SV_Target { if (_MCSliceSplit > 0) { float2 u = i.pos.xy / _MCSliceSplit; int k = (int)u.x; u = frac(u); if (k == 0) return float4(SAMPLE_TEXTURE3D_LOD(_MCNoiseBase, s_trilinear_repeat_sampler, float3(u, .3), 0).xxx, 1); if (k == 1) return float4(SAMPLE_TEXTURE3D_LOD(_MCNoiseDetail, s_trilinear_repeat_sampler, float3(u, .3), 0).xxx, 1); return float4(SAMPLE_TEXTURE2D_LOD(_MCWeather, s_trilinear_repeat_sampler, u, 0).xyz, 1); }
        float2 p = i.pos.xy / 256; float2 n = SAMPLE_TEXTURE3D_LOD(_MCNoiseBase, s_trilinear_repeat_sampler, float3(p, frac(_MCTime.x * .05)), 0).xy; float e = SAMPLE_TEXTURE3D_LOD(_MCNoiseDetail, s_trilinear_repeat_sampler, float3(p, frac(_MCTime.x * .05)), 0).x; return float4(MCRemap(n.x, .35, 1), n.y, e, 1); }
    // Ink. Creases come from the normals, silhouettes from the curvature of depth, so a flat wing seen at a grazing angle draws no false line.
    TEXTURE2D_X(_MCNormal);
    float3 NormalAt(float2 px) { float4 n = LOAD_TEXTURE2D_X(_MCNormal, uint2(clamp(px, 0, _MCScreen.xy - 1))); return UnpackNormalOctQuadEncode(Unpack888ToFloat2(n.xyz) * 2 - 1); }
    float4 FragInk(V2F i) : SV_Target
    {
        float r = _MCCelP.x; float2 p = i.pos.xy; static const float2 K[4] = { float2(1, 0), float2(-1, 0), float2(0, 1), float2(0, -1) }; float d0 = LoadCameraDepth(p), z0 = d0 > 0 ? LinearEyeDepth(d0, _ZBufferParams) : 1e5; float z[4]; float zn = z0; float2 at = p; int k; for (k = 0; k < 4; k++) { float2 q = clamp(p + K[k] * r, 0, _MCScreen.xy - 1); float d = LoadCameraDepth(q); z[k] = d > 0 ? LinearEyeDepth(d, _ZBufferParams) : 1e5; if (z[k] < zn) { zn = z[k]; at = q; } }
        if (zn > 9e4) discard; float curve = max(abs(z[0] + z[1] - 2 * z0), abs(z[2] + z[3] - 2 * z0)); float ink = smoothstep(.006, .016, curve / zn); if (d0 > 0) { float3 n0 = NormalAt(p); float m = 1; for (k = 0; k < 4; k++) if (z[k] < 9e4) m = min(m, dot(n0, NormalAt(clamp(p + K[k] * r, 0, _MCScreen.xy - 1)))); ink = max(ink, smoothstep(.80, .55, m) * .85); }
        ink *= saturate(1.25 - zn / 2600); if (ink < .02) discard; return float4(float3(.012, .016, .035) * Luminance(MCAmbientSky()) * GetCurrentExposureMultiplier(), ink * .92);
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
        Pass { Name "Slice" Blend Off HLSLPROGRAM
            #pragma fragment FragSlice
            ENDHLSL }
        Pass { Name "Ink" Blend SrcAlpha OneMinusSrcAlpha HLSLPROGRAM
            #pragma fragment FragInk
            ENDHLSL }
    }
}
