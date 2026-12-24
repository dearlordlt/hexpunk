#ifndef HEXPUNK_CITY
#define HEXPUNK_CITY
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/PackNormalsTexture.hlsl"

CBUFFER_START(UnityPerMaterial)
    float4 _State;   // mood 0..1, power 0..1, time of birth, highlight 0..1
    float4 _Ghost;   // tint and strength of the placement preview
CBUFFER_END

float _HexTime, _HexNight, _HexWet, _HexParty, _HexGloom;
float4 _HexGlow;     // colour of the light over the horizon
float4 _HexFaction;  // rgb tint of the ruling faction, a = how much of it shows

// Surface kinds; keep in step with SurfaceKind in TileKit.cs
#define K_SOLID 0
#define K_WINDOW 1
#define K_NEON 2
#define K_LEAF 3
#define K_AD 4
#define K_LAMP 5
#define K_WARN 6
#define K_WATER 7
#define K_GROW 8
#define K_PAINT 9
#define K_GLASS 10
#define K_RIM 11
#define K_ROAD 12
#define K_TRACK 13
#define K_GROUND 20

float Hash1(float n) { return frac(sin(n * 127.1) * 43758.5453); }
/// Bit-exact, so noise has no seams between cells.
float Hash2(float2 p)
{
    uint2 q = asuint(p + 0.0); uint h = q.x * 374761393u + q.y * 668265263u;
    h = (h ^ (h >> 15)) * 2246822519u; h = (h ^ (h >> 13)) * 3266489917u; h ^= h >> 16;
    return (h & 0xffffffu) / 16777215.0;
}
float Noise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3 - 2 * f);
    return lerp(lerp(Hash2(i), Hash2(i + float2(1, 0)), f.x), lerp(Hash2(i + float2(0, 1)), Hash2(i + 1), f.x), f.y);
}
float3 Hue(float h) { return saturate(abs(frac(h + float3(0, 2.0 / 3, 1.0 / 3)) * 6 - 3) - 1); }

/// 1 near multiples of 1 in x, with a width in x units; stays smooth when lines get thinner than a pixel.
float Line(float x, float width)
{
    float fw = max(fwidth(x), 1e-5), d = abs(frac(x - 0.5) - 0.5);
    float w = max(width, fw);
    return saturate((w - d) / fw + 0.5) * saturate(width / w + 0.15);
}

struct CityIn
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float4 color : COLOR;
    float4 uv : TEXCOORD0;   // uv in metres, kind, seed
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct CityOut
{
    float4 positionCS : SV_POSITION;
    float3 positionWS : TEXCOORD0;
    float3 normalWS : TEXCOORD1;
    float4 color : TEXCOORD2;
    float2 uv : TEXCOORD3;
    nointerpolation float2 kind : TEXCOORD4;   // kind, seed
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

/// Buildings spring out of the ground when their tile lands or levels up.
float3 Spring(float3 p, float kind, float seed)
{
    if (kind >= K_RIM || p.y < 0.03) return p;
    float t = saturate((_HexTime - _State.z - 0.12 - seed * 0.4) * 1.9);
    float back = 1 + 2.4 * pow(t - 1, 3) + 1.4 * pow(t - 1, 2);
    p.y *= max(0.001, back);
    return p;
}

float Seed(float s)
{
#ifdef UNITY_INSTANCING_ENABLED
    s = frac(s + Hash1(unity_InstanceID * 1.37 + 0.5));
#endif
    return s;
}

struct Look { float3 albedo, glow; float smooth, metal; };

float3 Vivid(float3 c, float mood)
{
    float l = dot(c, float3(0.3, 0.59, 0.11));
    c = lerp(l.xxx, c, lerp(0.35, 1.08, smoothstep(0.32, 0.72, mood)));
    return lerp(c, l * 1.6 * _HexFaction.rgb, _HexFaction.a * 0.1);
}

Look CityLook(CityOut i)
{
    Look o;
    float kind = round(i.kind.x), seed = i.kind.y;
    float mood = _State.x, power = _State.y, night = _HexNight, t = _HexTime;
    float2 uv = i.uv;
    float3 c = i.color.rgb;
    o.albedo = c; o.glow = 0; o.smooth = i.color.a; o.metal = 0;

    // A tired city flickers.
    float sick = saturate((0.6 - mood) * 3.5);
    float buzz = Hash1(floor(t * 11 + seed * 90)) < sick * 0.4 ? 0.2 : 1 - sick * 0.35;
    float live = power * buzz;

    if (kind == K_WINDOW)
    {
        float2 cell = uv / float2(0.17, 0.235);
        float2 id = floor(cell), f = frac(cell);
        float h = Hash2(id + seed * 91.7), h2 = Hash2(id * 1.7 + seed * 13.1);
        float share = lerp(0.1, 0.5, night) * lerp(0.45, 1, saturate(mood * 1.3)) * power;
        // People come and go: every window has its own slow rhythm.
        float on = step(frac(h + floor(t * 0.05 + h2 * 9) * 0.37), share);
        float2 fw = fwidth(cell);
        float2 e = smoothstep(0.12 - fw, 0.12 + fw, f) * smoothstep(0.12 - fw, 0.12 + fw, 1 - f);
        float pane = e.x * e.y;
        float far = saturate(max(fw.x, fw.y) * 1.3 - 0.35);
        float3 tint = h2 < 0.55 ? lerp(c, float3(1, 0.72, 0.42), 0.45) : h2 < 0.8 ? float3(0.4, 0.85, 1) : h2 < 0.93 ? float3(1, 0.32, 0.75) : float3(0.75, 0.85, 1);
        o.albedo = lerp(float3(0.075, 0.08, 0.125), float3(0.03, 0.045, 0.08), pane);
        o.smooth = lerp(0.4, 0.9, pane);
        float3 near = tint * on * pane * lerp(0.5, 1, h);
        float3 avg = lerp(c, float3(0.9, 0.6, 0.75), 0.25) * share * 0.27;
        o.glow = lerp(near, avg, far) * lerp(0.7, 2.6, night) * lerp(1, buzz, 0.7);
    }
    else if (kind == K_NEON || kind == K_RIM)
    {
        float pulse = 0.9 + 0.1 * sin(t * 1.7 + seed * 30) + _HexParty * 0.5 * pow(saturate(sin(t * 5 + i.positionWS.x * 0.4 + i.positionWS.z * 0.3)), 4);
        o.albedo = c * 0.35;
        o.glow = c * lerp(1.0, 3.1, night) * pulse * (kind == K_RIM ? 0.55 + _State.w * 2 : live);
    }
    else if (kind == K_LEAF)
    {
        float n = Noise(i.positionWS.xz * 2.5 + t * 0.25);
        o.albedo = c * lerp(0.55, 0.85, n);
        o.glow = c * (0.05 + night * (0.22 + 0.75 * pow(n, 3))) * lerp(0.25, 1, mood);
        o.smooth = 0.25;
    }
    else if (kind == K_AD)
    {
        // Invented glyphs that scroll, with a new colour pair every few seconds.
        float page = floor(t * 0.22 + seed * 7);
        float3 a = Hue(Hash1(page + seed * 31)), b = Hue(Hash1(page + seed * 31) + 0.45);
        float2 g = uv / 0.052 + float2(0, floor(t * 5));
        float2 glyph = floor(g / float2(6, 7)), px = floor(frac(g / float2(6, 7)) * float2(6, 7));
        float ink = px.x < 5 && px.y < 6 ? step(0.45, Hash2(float2(px.x > 2 ? 4 - px.x : px.x, px.y) + glyph * 17.3 + page)) : 0;
        float fw = max(fwidth(g.x), fwidth(g.y));
        ink = lerp(ink, 0.38, saturate(fw * 0.9 - 0.4));
        float bars = 0.5 + 0.5 * sin(uv.y * 5 - t * 2 + seed * 20);
        o.albedo = 0.03;
        o.glow = (lerp(a * 0.22, b * 0.4, bars) + ink * lerp(a, 1, 0.45)) * lerp(1.0, 2.2, night) * live;
        o.smooth = 0.8;
    }
    else if (kind == K_LAMP) { o.glow = c * lerp(0.35, 3.4, night) * live; }
    else if (kind == K_WARN) { o.glow = c * (frac(t * 0.8 + seed) < 0.5 ? 5 : 0.3) * power; }
    else if (kind == K_WATER)
    {
        float n = Noise(i.positionWS.xz * 5 + t * 0.6) * Noise(i.positionWS.xz * 7 - t * 0.5);
        o.glow = c * (0.2 + 2.5 * n) * lerp(0.2, 0.8, night); o.smooth = 0.96;
    }
    else if (kind == K_GROW) { o.albedo = c * 0.3; o.glow = c * lerp(0.7, 2.3, night) * live; }
    else if (kind == K_PAINT)
    {
        float s = frac(seed * 7.31);
        c = s < 0.2 ? float3(0.55, 0.1, 0.2) : s < 0.4 ? float3(0.08, 0.32, 0.42) : s < 0.55 ? float3(0.6, 0.38, 0.06) : s < 0.7 ? float3(0.3, 0.14, 0.5) : s < 0.85 ? float3(0.45, 0.47, 0.55) : float3(0.09, 0.1, 0.14);
        o.albedo = c; o.smooth = 0.72; o.metal = 0.3;
    }
    else if (kind == K_GLASS)
    {
        float3 v = normalize(GetWorldSpaceViewDir(i.positionWS));
        float rim = pow(1 - saturate(dot(v, i.normalWS)), 3);
        float floors = Line(uv.y / 0.3, 0.09);
        o.albedo = c * 0.3; o.smooth = 0.93; o.metal = 0.35;
        o.glow = (c * (rim * 0.8 + floors * 0.55) + c * 0.12 * Noise(uv * 3 + seed * 9)) * lerp(0.35, 1.3, night) * live;
    }
    else if (kind == K_ROAD)
    {
        float edge = smoothstep(0.86, 0.9, abs(uv.x)) * smoothstep(1.0, 0.96, abs(uv.x));
        float dash = step(abs(uv.x), 0.035) * step(frac(uv.y * 1.6), 0.5);
        float flow = pow(saturate(sin(uv.y * 2.2 - t * 3.2 * sign(uv.x))), 14);
        float puddle = smoothstep(0.42, 0.7, Noise(i.positionWS.xz * 1.3));
        o.albedo = float3(0.028, 0.03, 0.045) * lerp(1.4, 0.6, puddle);
        o.smooth = lerp(0.55, 0.95, saturate(puddle + _HexWet));
        o.glow = (c * edge * (0.8 + 2.4 * flow) + float3(0.9, 0.85, 0.7) * dash * 0.35) * lerp(0.5, 2.1, night) * lerp(1, live, 0.6);
    }
    else if (kind == K_TRACK)
    {
        float edge = smoothstep(0.7, 0.8, abs(uv.x));
        float flow = pow(saturate(sin(uv.y * 1.3 - t * 6)), 10);
        o.albedo = float3(0.05, 0.055, 0.08); o.smooth = 0.8;
        o.glow = c * edge * (0.7 + 2.6 * flow) * lerp(0.6, 2.2, night) * live;
    }
    else if (kind >= K_GROUND)
    {
        float type = kind - K_GROUND;
        float n = Noise(uv * 1.4 + 3), lines = 0, extra = 0;
        float3 accent = c;
        float base = 0.11;
        if (type < 0.5) { lines = max(Line(uv.x / 0.55, 0.018), Line(uv.y / 0.55 + 0.5 * step(1, fmod(abs(floor(uv.x / 0.55)), 2)), 0.018)) * 0.35; }
        else if (type < 1.5)
        {
            float s = step(0.5, frac((uv.x + uv.y) * 1.1));
            float band = step(Hash2(floor(uv * 0.55)), 0.22);
            extra = s * band * 0.16; lines = max(Line(uv.x * 0.55, 0.012), Line(uv.y * 0.55, 0.012)) * 0.5;
        }
        else if (type < 2.5)
        {
            float2 g = uv / 0.62;
            lines = max(Line(g.x, 0.02), Line(g.y, 0.02)) * (0.35 + 1.4 * pow(Noise(floor(g) * 3.1 + floor(t * 1.2)), 5));
        }
        else if (type < 3.5) { lines = Line(uv.x / 0.3, 0.07) * 0.32; accent = lerp(c, float3(0.6, 0.15, 1), 0.5 + 0.5 * sin(uv.y * 2)); base = 0.07; }
        else if (type < 4.5)
        {
            float2 id = floor(uv / 0.48);
            float beat = Hash2(id + floor(t * 1.6 + Hash2(id) * 0.6));
            extra = step(0.72, beat) * 0.42; accent = lerp(c, float3(0.1, 0.85, 1), step(0.86, beat));
            lines = max(Line(uv.x / 0.48, 0.02), Line(uv.y / 0.48, 0.02)) * 0.3;
        }
        else if (type < 5.5)
        {
            float g = Noise(uv * 7) * 0.6 + Noise(uv * 17) * 0.4;
            o.albedo = lerp(float3(0.012, 0.055, 0.045), float3(0.035, 0.17, 0.085), g);
            float fly = pow(Noise(uv * 5.5 + float2(t * 0.12, -t * 0.09)), 9);
            o.glow = c * (0.035 + 5 * fly) * night * lerp(0.15, 1, mood); o.smooth = 0.2;
        }
        else
        {
            float2 g = uv / 0.4; float2 id = floor(g);
            float way = step(0.5, Hash2(id));
            lines = way > 0 ? Line(g.x, 0.025) : Line(g.y, 0.025);
            lines *= 0.4 + 2 * pow(saturate(sin(dot(uv, float2(1.7, 2.3)) - t * 2.4)), 12);
        }
        if (type < 4.5 || type > 5.5)
        {
            o.albedo = lerp(float3(0.055, 0.058, 0.085), c, base) * lerp(0.7, 1.15, n);
            o.glow = accent * (lines + extra) * lerp(0.35, 1.25, night) * lerp(0.4, 1, live);
            o.smooth = lerp(0.42, 0.86, saturate(smoothstep(0.45, 0.75, n) * 0.8 + _HexWet));
        }
        o.glow += c * _State.w * (0.35 + 0.25 * sin(t * 5));
    }

    o.glow = Vivid(o.glow, mood);
    o.albedo = lerp(o.albedo, dot(o.albedo, 0.33).xxx * 0.75, _HexGloom * 0.5);
    return o;
}

/// Air between the camera and things far away: thin up high, thick and lit from below near the water.
float3 Haze(float3 c, float3 p)
{
    float dist = length(p - _WorldSpaceCameraPos);
    c = lerp(c, unity_FogColor.rgb, saturate((dist - unity_FogParams.x) * unity_FogParams.y) * 0.62);
    float far = saturate((dist - 230) / 420);
    return lerp(c, _HexGlow.rgb, far * saturate(0.25 + 0.75 * exp(-max(p.y, 0) * 0.045)));
}

CityOut CityVertex(CityIn v)
{
    CityOut o = (CityOut)0;
    UNITY_SETUP_INSTANCE_ID(v);
    UNITY_TRANSFER_INSTANCE_ID(v, o);
    float seed = Seed(v.uv.w);
    float3 p = Spring(v.positionOS.xyz, round(v.uv.z), v.uv.w);
    o.positionWS = TransformObjectToWorld(p);
    o.positionCS = TransformWorldToHClip(o.positionWS);
    o.normalWS = TransformObjectToWorldNormal(v.normalOS);
    o.color = v.color;
    o.uv = v.uv.xy;
    o.kind = float2(v.uv.z, seed);
    return o;
}

void GhostClip(float4 positionCS)
{
    if (_Ghost.a > 0) clip(frac((positionCS.x + positionCS.y) * 0.5) - 0.25);
}
#endif
