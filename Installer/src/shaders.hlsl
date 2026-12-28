// Every shader of the installer. build.ps1 compiles them into the program, so nothing is compiled while it runs.
#pragma pack_matrix(row_major)

cbuffer Frame : register(b0) { float4 T; float4 Par2; }; // T: time, width to height, how long the picture has been shown. Par2: its size in pixels, level of detail
cbuffer Silk : register(b1) { float4 SilkA, SilkB, SilkC, SilkD, SilkGlow, SilkShine; }; // see silk() in gfx.h

Texture2D T0 : register(t0);
Texture2D T1 : register(t1);
Texture2D T2 : register(t2);
Texture2D T3 : register(t3);
SamplerState Lin : register(s0);

float hash(float2 p) { float3 q = frac(p.xyx * 0.1031); q += dot(q, q.yzx + 33.33); return frac((q.x + q.y) * q.z); }
float noise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3 - 2 * f);
    return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x), lerp(hash(i + float2(0, 1)), hash(i + 1), f.x), f.y);
}
struct FO { float4 sv : SV_Position; float2 uv : UV; };
FO vsFull(uint id : SV_VertexID)
{
    FO o;
    o.uv = float2((id << 1) & 2, id & 2);
    o.sv = float4(o.uv * float2(2, -2) + float2(-1, 1), 1, 1);
    return o;
}
FO vsFlip(uint id : SV_VertexID) { FO o = vsFull(id); o.uv.x = 1 - o.uv.x; return o; } // left and right changed over: in Arabic the words are on the right, so the hero stands on the left
// The near-black under the pane of glass
float3 nightAt(float2 uv) { return pow(lerp(float3(17, 20, 28), float3(8, 10, 13), saturate(length((uv - float2(0.5, 0.42)) / float2(0.75, 0.85)))) / 255.0, 2.2); }

// ---------------------------------------------------------------- the silk and dust of the launcher's welcome screen: its own shader, with the values from here
#define Time SilkA.x
#define Shift SilkA.y
#define Level SilkA.z
#define Power SilkA.w
#define Corner SilkB.x
#define Clear SilkB.y
#define Tilt SilkB.z
#define Dust SilkB.w
#define Floor SilkC.x
#define Arc SilkC.y
#define Light SilkC.zw
#define Deep (float4(8, 9, 11, 255) / 255)
#define Glow SilkGlow
#define Shine SilkShine
#define main satin
#include "../../GVaultLauncher/src/Welcome/Satin.hlsl"
#undef Time
#undef Shift
#undef Level
#undef Power
#undef Corner
#undef Clear
#undef Tilt
#undef Dust
#undef Floor
#undef Arc
#undef Light
#undef Deep
#undef Glow
#undef Shine
#undef main
#undef Rows
float3 silkAt(float2 uv) // mirrored in Arabic, as in the launcher; while the language changes, one melts into the other
{
    float k = SilkD.x; float2 other = float2(1 - uv.x, uv.y);
    float3 c = satin(k >= 1 ? other : uv).rgb;
    [branch] if (k > 0 && k < 1) c = lerp(c, satin(other).rgb, k);
    return pow(max(c, 0), 2.2);
}
float4 psSatin(FO i) : SV_Target { return float4(silkAt(i.uv), 1); }

// ---------------------------------------------------------------- after the world is drawn
cbuffer Post : register(b2)
{
    float4 Size;    // window in pixels, corner radius, overall opacity
    float4 Rect;    // the visible panel in pixels: left, top, right, bottom
    float4 Mix;     // cross-fade 0..1, part of the picture used, how much of it is silk 0..1, exposure
    float4 Dark;    // shade: left, bottom, all; w: seed
    float4 Glass;   // frosted panel, left top right bottom
    float4 GlassK;  // its opacity, corner radius; z: pulse 0..1, w: its strength
    float4 Pulse;   // centre in pixels; w: 1 in Arabic, where the shade is on the right
    float4 Blur;    // direction and texel size
};
float around(float a, float k, float s, float y) { return lerp(noise(float2(a * k + s, y)), noise(float2((a - 6.2831853) * k + s, y)), smoothstep(1.9, 3.1415926, a)); } // noise around a circle, without a seam where the angle starts again
float4 psDown(FO i) : SV_Target
{
    float2 o = Blur.zw;
    float3 c = T0.SampleLevel(Lin, i.uv + o, 0).rgb + T0.SampleLevel(Lin, i.uv - o, 0).rgb + T0.SampleLevel(Lin, i.uv + float2(o.x, -o.y), 0).rgb + T0.SampleLevel(Lin, i.uv + float2(-o.x, o.y), 0).rgb;
    return float4(min(c * 0.25, 12), 1);
}
float4 psBlur(FO i) : SV_Target
{
    static const float w[5] = { 0.2270, 0.1946, 0.1216, 0.0541, 0.0162 };
    float4 c = T0.SampleLevel(Lin, i.uv, 0) * w[0];
    [unroll] for (int k = 1; k < 5; k++) c += (T0.SampleLevel(Lin, i.uv + Blur.xy * k * 1.4, 0) + T0.SampleLevel(Lin, i.uv - Blur.xy * k * 1.4, 0)) * w[k];
    return c;
}
float box(float2 p, float4 r, float rad)
{
    float2 c = (r.xy + r.zw) * 0.5, h = (r.zw - r.xy) * 0.5;
    float2 q = abs(p - c) - h + rad;
    return length(max(q, 0)) + min(max(q.x, q.y), 0) - rad;
}
float3 film(float3 x) { x *= Mix.w; return lerp(x, 0.7 + 0.3 * (1 - exp(-(x - 0.7) / 0.3)), step(0.7, x)); } // leaves pictures as they are, only the brightest parts are softened

// The ring of light, and the picture made fit for the screen
float4 shown(float2 px, float edge, float3 c)
{
    if (GlassK.w > 0) // the ring of light when the install is complete
    {
        float2 d = (px - Pulse.xy) / Size.y;
        d = float2(d.x * 0.866 - d.y * 0.5, (d.x * 0.5 + d.y * 0.866) * 1.9);
        float r = length(d), at = GlassK.z * 1.5;
        c += GlassK.w * (exp(-pow((r - at) * 16, 2)) * 0.55 + exp(-pow((r - at) * 5, 2)) * 0.12) * SilkShine.rgb * float3(0.99, 1.05, 1.09);
        c += GlassK.w * exp(-r * 7) * 0.35 * saturate(1 - GlassK.z * 2);
    }
    c = pow(saturate(c), 1 / 2.2);
    c += (hash(px + Dark.w * 61.7) - 0.5) / 255.0; // hides steps in dark gradients
    float line1 = saturate(1 - abs(box(px, Rect, Size.z) + 0.8)) * 0.10 * step(0.5, Size.z);
    c = saturate(c + line1);
    return float4(c * edge, edge);
}
float4 psFinal(FO i) : SV_Target // T0 world, T1 small blur, T2 wide blur. The silk is left as it is, the pictures get their shade
{
    float2 px = i.uv * Size.xy, uv = (px - Rect.xy) / (Rect.zw - Rect.xy);
    float edge = saturate(0.5 - box(px, Rect, Size.z)), silk = Mix.z;
    if (edge <= 0) return 0;
    float3 s = T0.SampleLevel(Lin, uv, 0).rgb, near = T1.SampleLevel(Lin, uv, 0).rgb, wide = T2.SampleLevel(Lin, uv, 0).rgb;
    s = lerp(s * 0.92 + near * 0.07 + wide * 0.10, s, silk);
    float g = saturate(0.5 - box(px, Glass, GlassK.y)) * GlassK.x;
    s = lerp(s, min(wide * 0.34, 0.30) + nightAt(uv) * 0.8, g);
    s *= 1 - 0.42 * (1 - silk) * pow(saturate(length((uv - 0.5) * float2(1.05, 1.15)) * 1.25), 3);
    float lit = max(dot(wide, float3(0.3, 0.59, 0.11)), 0.001); // bright pictures are held back more, so white text reads on all of them
    s *= lerp(1, min(0.50, 0.055 / lit), Dark.x * smoothstep(0.82, 0.34, lerp(uv.x, 1 - uv.x, Pulse.w)) * smoothstep(0.12, 0.44, uv.y) * (1 - g));
    s *= lerp(1, min(0.80, 0.07 / lit), Dark.x * smoothstep(0.20, 0.03, uv.y));
    s *= 1 - Dark.y * smoothstep(0.45, 1.0, uv.y) * (1 - g);
    s *= 1 - Dark.z;
    s = lerp(film(s), s, silk);
    float rim = saturate(1 - abs(box(px, Glass, GlassK.y) + 0.6)) * GlassK.x;
    return shown(px, edge, s + rim * 0.05 * (1.3 - (px.y - Glass.y) / max(1, Glass.w - Glass.y)));
}
float4 psFinalSilk(FO i) : SV_Target // only the silk: drawn here, as sharp as the window is
{
    float2 px = i.uv * Size.xy, uv = (px - Rect.xy) / (Rect.zw - Rect.xy);
    float edge = saturate(0.5 - box(px, Rect, Size.z));
    if (edge <= 0) return 0;
    return shown(px, edge, silkAt(uv) * (1 - Dark.z));
}
float4 psFade(FO i) : SV_Target { return float4(0, 0, 0, Size.w); }
