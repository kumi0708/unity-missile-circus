Shader "Hidden/MissileCircus/Glow"
{
    // Additive lights: engine cores, plumes, flares, running lights. Depth, cloud and smoke in front all dim them.
    HLSLINCLUDE
    #pragma target 4.5
    #pragma only_renderers d3d11
    #pragma vertex Vert
    #pragma fragment Frag
    #include "Composite.hlsl"
    struct Sprite { float3 pos; float size; float3 axis; float kind; float3 color; float soft; }; StructuredBuffer<Sprite> _Sprites; TEXTURE2D(_MCSmokeCol); TEXTURE2D(_MCSmokeZ);
    struct V2F { float4 pos : SV_POSITION; float2 q : TEXCOORD0; nointerpolation float4 col : COLOR0; nointerpolation float4 par : TEXCOORD1; };
    V2F Vert(uint vid : SV_VertexID, uint iid : SV_InstanceID)
    {
        V2F o; Sprite s = _Sprites[iid]; float2 c = float2(vid == 1 || vid == 2 || vid == 4 ? 1 : -1, vid == 2 || vid == 4 || vid == 5 ? 1 : -1); float3 rel = s.pos - MCCam(); float d = max(length(rel), .01); float3 f = rel / d, up = abs(f.y) > .99 ? float3(0, 0, 1) : float3(0, 1, 0), rt = normalize(cross(up, f)); up = cross(f, rt);
        float minPx = d * 1.1 * 2 / (_MCScreen.y * UNITY_MATRIX_P._m11 * -1); minPx = abs(minPx); float size = max(s.size, minPx), dim = s.size / size; dim *= dim; float3 ax = rt, ay = up; float ex = 1; float3 sp = s.axis - f * dot(s.axis, f); float L = length(sp); if (L > .001) { ax = sp / L; ay = cross(f, ax); ex = 1 + L / size; }
        float3 w = rel + (ax * c.x * ex + ay * c.y) * size; o.pos = mul(UNITY_MATRIX_VP, float4(w, 1)); o.q = c; float4 cs = mul(UNITY_MATRIX_VP, float4(rel, 1)); float2 uv = cs.xy / max(cs.w, 1e-3) * .5 + .5; uv.y = 1 - uv.y; float T = 1; if (cs.w > 0) { T = MCMediumFront(saturate(uv), d).a; float2 z = SAMPLE_TEXTURE2D_LOD(_MCSmokeZ, s_linear_clamp_sampler, uv, 0).xy; float a = SAMPLE_TEXTURE2D_LOD(_MCSmokeCol, s_linear_clamp_sampler, uv, 0).a; if (z.y > .02) T *= 1 - a * smoothstep(-s.size, s.size + 2, d - z.x / z.y); }
        o.col = float4(s.color * dim * T, ex); o.par = float4(s.kind, d, s.soft, size); return o;
    }
    float4 Frag(V2F i) : SV_Target
    {
        float2 q = i.q; float ex = i.col.w; float2 e = float2(max(abs(q.x) * ex - (ex - 1), 0), q.y); float r = length(e), v = 0; if (r >= 1) discard; float k = 1 - r;
        if (i.par.x < .5) v = k * k * (.35 + 2.2 * pow(k, 6)); // soft light
        else if (i.par.x < 1.5) { float x = q.x * .5 + .5; float w = lerp(.25, 1, x); float y = abs(q.y) / w; v = saturate(1 - y); v = v * v * smoothstep(0, .12, 1 - x) * pow(x, 1.6) * 2; } // plume, +axis is the nozzle
        else { float a = atan2(q.y, q.x); float st = pow(abs(cos(a * 2)), 60) * .5 + pow(abs(cos(a * 3 + .6)), 90) * .22; v = pow(k, 5) * 2 + st * k * k * .8; } // star
        float d = LoadCameraDepth(i.pos.xy); if (d > 0) { float zs = LinearEyeDepth(d, _ZBufferParams); v *= saturate((zs - i.pos.w + i.par.z) / max(i.par.z, .01)); } if (MC_CEL) v = lerp(floor(saturate(v) * 3 + .5) / 3, v * .7, smoothstep(12, 30, i.par.w)); // flames in three steps; a flash as wide as a cloud would read as a disc, so it stays soft
        return float4(i.col.rgb * v * GetCurrentExposureMultiplier(), 0);
    }
    ENDHLSL
    SubShader { Tags { "RenderPipeline" = "HDRenderPipeline" } Pass { ZWrite Off ZTest Always Cull Off Blend One One HLSLPROGRAM
        ENDHLSL } }
}
