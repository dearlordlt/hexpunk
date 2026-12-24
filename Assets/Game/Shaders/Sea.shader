Shader "Hexpunk/Sea"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        HLSLINCLUDE
        #include "City.hlsl"
        float4 _SeaColor, _SeaGrid;
        struct V { float4 p : SV_POSITION; float3 w : TEXCOORD0; };
        V SeaVert(float4 p : POSITION) { V o; o.w = TransformObjectToWorld(p.xyz); o.p = TransformWorldToHClip(o.w); return o; }
        ENDHLSL
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex SeaVert
            #pragma fragment Frag
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_REFLECTION
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            half4 Frag(V i) : SV_Target
            {
                InputData d = (InputData)0;
                d.positionWS = i.w; d.positionCS = i.p;
                float t = _HexTime;
                float2 r = float2(Noise(i.w.xz * 0.9 + t * 0.5), Noise(i.w.zx * 1.1 - t * 0.4)) - 0.5;
                d.normalWS = normalize(float3(r.x * 0.045, 1, r.y * 0.045));
                d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.w);
                d.shadowCoord = TransformWorldToShadowCoord(i.w);
                d.bakedGI = SampleSH(d.normalWS);
                d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.p);
                d.shadowMask = 1; d.preExposureMultiplier = 1;
                SurfaceData s = (SurfaceData)0;
                float2 g = i.w.xz / 6;
                float dist = length(i.w.xz - _WorldSpaceCameraPos.xz);
                float grid = max(Line(g.x, 0.008), Line(g.y, 0.008));
                float wave = pow(saturate(sin(length(i.w.xz) * 0.09 - t * 0.9)), 8);
                s.albedo = _SeaColor.rgb; s.smoothness = 0.93; s.occlusion = 1; s.alpha = 1; s.normalTS = half3(0, 0, 1);
                s.emission = _SeaGrid.rgb * grid * (0.16 + wave * 0.75) * exp(-dist * 0.006) * lerp(0.25, 1, _HexNight);
                // No specular highlight: the moon on wet ground would be one white glare. Reflections carry the shine.
                float3 c = UniversalFragmentPBR(d, s, false, false, false, false, true, false, true).rgb;
                // The low sun lays a broken path of light over the water.
                float3 v = -d.viewDirectionWS; float az = atan2(v.x, v.z);
                float ripple = Noise(float2(az * 95 + t * 0.4, log(dist + 1) * 62 - t * 1.8));
                float width = 0.055 + 0.05 * ripple;
                float path = smoothstep(width, width * 0.35, abs(az)) * smoothstep(0.35, 0.75, ripple) * smoothstep(70, 260, dist) * smoothstep(0.4, 0.2, -v.y);     // only when looking across the water
                c += float3(1, 0.24, 0.42) * path * 0.75 * (1 - 0.8 * _HexGloom);
                c = lerp(c, unity_FogColor.rgb, saturate((dist - 60) / 420) * 0.8);
                c = lerp(c, _HexGlow.rgb, saturate((dist - 260) / 420));
                return half4(c, 1);
            }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex SeaVert
            #pragma fragment Frag
            half4 Frag(V i) : SV_Target { return half4(PackNormalWSToTexture(float3(0, 1, 0)), 0.93); }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex SeaVert
            #pragma fragment Frag
            half4 Frag(V i) : SV_Target { return i.p.z; }
            ENDHLSL
        }
    }
}
