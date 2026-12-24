Shader "Hexpunk/Sky"
{
    Properties { _Top ("Top", Color) = (0.02, 0.01, 0.06, 1) _Horizon ("Horizon", Color) = (0.4, 0.05, 0.4, 1) _Low ("Below", Color) = (0.01, 0.01, 0.03, 1) }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 _Top, _Horizon, _Low;
            float _HexTime, _HexNight, _HexGloom, _HexParty; float4 _HexHaze, _HexGlow;
            struct V { float4 p : SV_POSITION; float3 d : TEXCOORD0; };
            V Vert(float4 p : POSITION) { V o; o.p = TransformObjectToHClip(p.xyz); o.d = p.xyz; return o; }
            float H(float2 p)
            {
    uint2 q = asuint(p + 0.0); uint h = q.x * 374761393u + q.y * 668265263u;
    h = (h ^ (h >> 15)) * 2246822519u; h = (h ^ (h >> 13)) * 3266489917u; h ^= h >> 16;
    return (h & 0xffffffu) / 16777215.0;
            }
            float N(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(H(i), H(i + float2(1, 0)), f.x), lerp(H(i + float2(0, 1)), H(i + 1), f.x), f.y); }

            // The farthest city is only a soft silhouette; the towers in front of it are real (Horizon.cs).
            float Ridge(float a, float y, float scale, float height)
            {
                float x = a * scale, id = floor(x), f = frac(x);
                float h = pow(H(float2(id, scale)), 1.8) * height + height * 0.12;
                h *= H(float2(id, 7)) < 0.4 ? 1 - 0.35 * step(0.55, abs(f - 0.5) * 2) : 1;      // some have stepped shoulders
                return smoothstep(h + 0.0012, h - 0.0012, y);
            }

            half4 Frag(V i) : SV_Target
            {
                float3 d = normalize(i.d);
                float y = d.y, a = atan2(d.x, d.z) / 6.2831853 + 0.5;
                float3 c = lerp(_Horizon.rgb, _Top.rgb, pow(saturate(y * 1.9), 0.55));
                // Stars.
                float2 sp = float2(a * 420, y * 66), sf = frac(sp) - 0.5;
                c += step(0.985, H(floor(sp))) * smoothstep(0.09, 0.03, length(sf)) * saturate(y * 4 - 0.5) * _HexNight * (0.5 + 0.5 * sin(_HexTime * 2 + H(floor(sp) + 5) * 40)) * (1 - _HexGloom);
                // The striped synthwave sun, always low on the horizon.
                float2 q = float2((a - 0.5) * 6.2831853, y - 0.085) / 0.1;
                float r = length(q);
                float stripes = step(0.16 + 0.34 * saturate(0.35 - q.y * 0.9), frac(q.y * 5.5 - _HexTime * 0.06)) + step(0.45, q.y);
                float3 sun = lerp(float3(1, 0.08, 0.5), float3(1, 0.72, 0.2), saturate(q.y * 0.6 + 0.5));
                c = lerp(c, sun * lerp(1.0, 1.35, _HexNight), smoothstep(1.0, 0.985, r) * saturate(stripes) * (1 - 0.75 * _HexGloom));
                c += sun * exp(-r * 1.15) * 0.4 * (1 - 0.7 * _HexGloom);
                // Clouds and aurora.
                float cloud = N(float2(a * 26 + _HexTime * 0.012, y * 22)) * N(float2(a * 61 - _HexTime * 0.02, y * 47));
                c += _Horizon.rgb * smoothstep(0.25, 0.7, cloud) * saturate(1 - y * 2.2) * 0.5;
                float band = N(float2(a * 14 + _HexTime * 0.03, 1)) * 0.3 + 0.32;
                c += lerp(float3(0.1, 1, 0.7), float3(0.7, 0.2, 1), saturate((y - band) * 5 + 0.5)) * exp(-pow((y - band) * 9, 2)) * _HexParty * _HexNight * 0.6 * N(float2(a * 160, _HexTime * 0.3));
                c = lerp(c, lerp(_HexGlow.rgb, c, 0.45), Ridge(a, y, 610, 0.05) * 0.8);
                c = lerp(c, lerp(_HexGlow.rgb, c, 0.2), Ridge(a + 0.31, y, 430, 0.036) * 0.8);
                // Light of a million windows in the mist.
                c = lerp(c, _HexGlow.rgb, exp(-max(y, 0) * 38) * 0.9);
                c = lerp(_HexGlow.rgb, c, smoothstep(-0.002, 0.0, y));
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
