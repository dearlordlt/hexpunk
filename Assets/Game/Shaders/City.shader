Shader "Hexpunk/City"
{
    Properties
    {
        _State ("Mood, power, birth, highlight", Vector) = (0.75, 1, -100, 0)
        _Ghost ("Ghost tint", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex CityVertex
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _SCREEN_SPACE_REFLECTION
            #pragma multi_compile_instancing
            #include "City.hlsl"

            half4 Frag(CityOut i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                GhostClip(i.positionCS);
                Look k = CityLook(i);

                InputData d = (InputData)0;
                d.positionWS = i.positionWS;
                d.positionCS = i.positionCS;
                d.normalWS = normalize(i.normalWS);
                d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                d.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                d.bakedGI = SampleSH(d.normalWS);
                d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                d.shadowMask = half4(1, 1, 1, 1);
                d.preExposureMultiplier = 1;

                SurfaceData s = (SurfaceData)0;
                s.albedo = k.albedo;
                s.metallic = k.metal;
                s.smoothness = k.smooth;
                s.emission = k.glow;
                s.occlusion = 1;
                s.alpha = 1;
                s.normalTS = half3(0, 0, 1);
                // No specular highlight: the moon on wet ground would be one white glare. Reflections carry the shine.
                float3 c = UniversalFragmentPBR(d, s, false, false, false, false, true, false, true).rgb;

                // Haze: the far side of the city melts into the sky.
                float dist = length(i.positionWS - _WorldSpaceCameraPos);
                c = lerp(c, unity_FogColor.rgb, saturate((dist - unity_FogParams.x) * unity_FogParams.y) * 0.85);
                c = lerp(c, _Ghost.rgb * (0.35 + dot(c, 0.5)), _Ghost.a);
                return half4(c, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "City.hlsl"
            float3 _LightDirection;
            float4 Vert(CityIn v) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(v);
                float3 p = TransformObjectToWorld(Spring(v.positionOS.xyz, round(v.uv.z), v.uv.w));
                float4 cs = TransformWorldToHClip(ApplyShadowBias(p, TransformObjectToWorldNormal(v.normalOS), _LightDirection));
                return ApplyShadowClamping(cs);
            }
            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex CityVertex
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "City.hlsl"
            half4 Frag(CityOut i) : SV_Target { UNITY_SETUP_INSTANCE_ID(i); GhostClip(i.positionCS); return i.positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex CityVertex
            #pragma fragment Frag
            #pragma multi_compile _ _WRITE_SMOOTHNESS
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #pragma multi_compile_instancing
            #include "City.hlsl"
            half4 Frag(CityOut i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                GhostClip(i.positionCS);
                half4 o = half4(PackNormalWSToTexture(normalize(i.normalWS)), 0);
                #ifdef _WRITE_SMOOTHNESS
                o.a = CityLook(i).smooth;
                #endif
                return o;
            }
            ENDHLSL
        }
    }
}
