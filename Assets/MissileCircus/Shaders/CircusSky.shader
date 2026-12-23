Shader "Hidden/MissileCircus/Sky"
{
    // Feeds HDRP's ambient probe and specular sky. The visible background is drawn by Composite.shader.
    HLSLINCLUDE
    #pragma target 4.5
    #pragma only_renderers d3d11
    #pragma vertex Vert
    #include "Composite.hlsl"
    #include "Packages/com.unity.render-pipelines.high-definition/Runtime/Sky/SkyUtils.hlsl"
    float4 Vert(uint id : SV_VertexID) : SV_POSITION { return GetFullScreenTriangleVertexPosition(id, UNITY_RAW_FAR_CLIP_VALUE); }
    float4 FragCube(float4 pos : SV_POSITION) : SV_Target
    {
        float3 d = -GetSkyViewDirWS(pos.xy); float3 c = MCSkyBackdrop(normalize(float3(d.x, abs(d.y) + .002, d.z)), false);
        if (d.y < .02)
        {
            // lower hemisphere: the lit cloud deck, so that bellies of the aircraft pick up its bounce
            float hgt = max(MCCam().y - (_MCCloudA.x + _MCCloudA.y + _MCCloudA.z * .5), 250); float t = min(hgt / max(-d.y, .008), 60000); float2 xz = MCCam().xz + d.xz * t; float4 w = MCWeather(xz, clamp(log2(t / 2500) + 2, 0, 7));
            float3 st = MCSunT(MCAtmoKm(1800), _MCSunDir.y) * _MCSunRad.rgb; float cs = dot(d, _MCSunDir.xyz); float3 deck = st * (saturate(_MCSunDir.y * 1.4 + .16) * .20 + MCHG(cs, .6) * .35) * lerp(.35, 1.25, w.r) + MCAmbientSky() * .42; float3 sea = MCSky(normalize(float3(d.x, .3, d.z))) * .12;
            deck = lerp(sea, deck, MCRemap(w.b, 1 - _MCCloudA.w, 1.2 - _MCCloudA.w)); float hz = exp(-t / 22000); deck = lerp(c, deck, hz); c = lerp(c, deck, smoothstep(.02, -.06, d.y));
        }
        return float4(min(c, 60), 1);
    }
    float4 FragBlack(float4 pos : SV_POSITION) : SV_Target { return float4(0, 0, 0, 1); }
    ENDHLSL
    SubShader
    {
        Tags { "RenderPipeline" = "HDRenderPipeline" } ZWrite Off Cull Off
        Pass { ZTest Always Blend Off HLSLPROGRAM
            #pragma fragment FragCube
            ENDHLSL }
        Pass { ZTest LEqual Blend Off HLSLPROGRAM
            #pragma fragment FragBlack
            ENDHLSL }
    }
}
