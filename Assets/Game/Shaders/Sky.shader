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
            float _HexTime, _HexNight, _HexGloom, _HexParty; float4 _HexHaze;
            struct V { float4 p : SV_POSITION; float3 d : TEXCOORD0; };
            V Vert(float4 p : POSITION) { V o; o.p = TransformObjectToHClip(p.xyz); o.d = p.xyz; return o; }
            float H(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float N(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(H(i), H(i + float2(1, 0)), f.x), lerp(H(i + float2(0, 1)), H(i + 1), f.x), f.y); }

            // A far skyline: rows of towers with lit windows.
            float3 Towers(float a, float y, float scale, float height, float dim, inout float3 c)
            {
                float x = a * scale, id = floor(x), h = pow(H(float2(id, scale)), 1.6) * height + 0.012;
                if (y < h && y > -0.02)
                {
                    float2 w = float2(frac(x) * 4, y * 520);
                    float lit = step(0.72, H(floor(w) + id * 7)) * step(0.25, frac(w.x)) * step(0.3, frac(w.y));
                    float3 tint = H(float2(id, 3)) < 0.5 ? float3(1, 0.3, 0.75) : float3(0.25, 0.8, 1);
                    c = lerp(_Horizon.rgb * 0.18, _Low.rgb, 0.4) * dim + lit * tint * 0.55 * _HexNight * dim;
                    if (h - y < 0.0012) c += tint * _HexNight * 0.8 * dim;
                }
                return c;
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
                Towers(a + 0.013, y, 330, 0.05, 0.6, c);
                Towers(a, y, 230, 0.03, 1, c);
                c = lerp(_HexHaze.rgb, c, smoothstep(-0.004, 0.0, y));
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
