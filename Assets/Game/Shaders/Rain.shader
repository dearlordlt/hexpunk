Shader "Hexpunk/Rain"
{
    // One mesh of loose quads; the vertex shader wraps every drop around the camera's view.
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+10" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One One ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float _HexTime, _HexRain; float4 _RainColor, _RainCenter;
            struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; float a : TEXCOORD1; };
            V Vert(float4 p : POSITION, float2 uv : TEXCOORD0)
            {
                V o;
                float3 box = float3(70, 34, 70);
                float3 q = p.xyz * box;
                q.y -= _HexTime * (26 + p.w * 0);
                q.x -= _HexTime * 2.5;
                q = _RainCenter.xyz + (frac((q - _RainCenter.xyz) / box) - 0.5) * box;
                q.y = max(q.y, 0);
                float3 side = normalize(cross(float3(0.1, 1, 0), GetWorldSpaceViewDir(q)));
                q += side * (uv.x - 0.5) * 0.022 + float3(0.1, 1, 0) * uv.y * 1.1;
                o.p = TransformWorldToHClip(q);
                o.uv = uv; o.a = step(frac(p.x * 17.3 + p.z * 5.1), _HexRain);
                return o;
            }
            half4 Frag(V i) : SV_Target { return half4(_RainColor.rgb * i.a * (1 - abs(i.uv.x * 2 - 1)) * i.uv.y * 0.35, 1); }
            ENDHLSL
        }
    }
}
