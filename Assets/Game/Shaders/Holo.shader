Shader "Hexpunk/Holo"
{
    Properties
    {
        _State ("Mood, power, birth, highlight", Vector) = (0.75, 1, -100, 0)
        _Ghost ("Ghost tint", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One One ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex CityVertex
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "City.hlsl"
            half4 Frag(CityOut i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float t = _HexTime, seed = i.kind.y;
                float3 v = normalize(GetWorldSpaceViewDir(i.positionWS));
                float rim = pow(1 - abs(dot(v, normalize(i.normalWS))), 2);
                float scan = 0.6 + 0.4 * sin(i.positionWS.y * 42 - t * 5);
                float glitch = Hash1(floor(t * 9 + seed * 50)) < 0.05 + (1 - _State.x) * 0.2 ? 0.3 : 1;
                float3 c = i.color.rgb * (0.08 + 0.55 * rim + 0.1 * Noise(i.uv * 6 + t)) * scan * glitch;
                c *= lerp(0.45, 1.5, _HexNight) * _State.y * lerp(0.15, 1, saturate(_State.x * 1.4)) * (1 + _HexParty);
                c *= 1 - 0.7 * saturate((length(i.positionWS - _WorldSpaceCameraPos) - 230) / 420);
                return half4(Vivid(c, _State.x) * (1 - 0.6 * _Ghost.a), 1);
            }
            ENDHLSL
        }
    }
}
