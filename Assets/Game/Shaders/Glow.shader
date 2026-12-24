Shader "Hexpunk/Glow"
{
    // Soft additive dot for sparks, fireworks and smog (smog uses _Soft = 1).
    Properties { _Soft ("Soft", Float) = 0 _Strength ("Strength", Float) = 3 }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+5" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _Soft, _Strength;
            CBUFFER_END
            struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; float4 c : COLOR; float eye : TEXCOORD1; };
            V Vert(float4 p : POSITION, float2 uv : TEXCOORD0, float4 c : COLOR)
            {
                V o; float3 w = TransformObjectToWorld(p.xyz); o.p = TransformWorldToHClip(w); o.uv = uv * 2 - 1; o.c = c; o.eye = -TransformWorldToView(w).z; return o;
            }
            half4 Frag(V i) : SV_Target
            {
                float r = saturate(1 - length(i.uv));
                if (_Soft < 0.5) return half4(i.c.rgb * i.c.a * (r * r + pow(r, 8) * 4) * _Strength, 0);
                float scene = LinearEyeDepth(LoadSceneDepth(uint2(i.p.xy)), _ZBufferParams);
                float a = r * r * i.c.a * saturate((scene - i.eye) * 0.7);
                return half4(i.c.rgb * a, a);
            }
            ENDHLSL
        }
    }
}
