// What is behind the settings: every theme has a picture of its own there, drawn live by the graphics card. No game is in it.
// build.ps1 makes one program of every function named after a theme and puts them inside G-Port.exe.
sampler2D Nothing : register(s0);
float Time : register(c0);    // seconds
float2 Size : register(c1);   // of the page, which is 1920 x 1080 in the middle
float4 Tone : register(c2);   // the chosen colour

float hash(float2 p) { p = frac(p * float2(0.1031, 0.1137)); p += dot(p, p.yx + 33.33); return frac((p.x + p.y) * p.x * 17.31); }
float noise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3 - 2 * f);
    return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x), lerp(hash(i + float2(0, 1)), hash(i + float2(1, 1)), f.x), f.y);
}
float cloud(float2 p) { return noise(p) * 0.5 + noise(p * 2.03 + 7.1) * 0.27 + noise(p * 4.1 + 3.7) * 0.15 + noise(p * 8.3) * 0.08; }
float2 stage(float2 uv) { return uv * Size - (Size - float2(1920, 1080)) * 0.5; }
// A little noise, so soft light has no steps in it.
float4 done(float3 c, float2 uv) { return float4(saturate(c + (hash(uv * Size + 0.37) - 0.5) / 160), 1); }
float stars(float2 p, float cell, float few)
{
    float2 i = floor(p / cell), f = p / cell - i;
    float h = hash(i + 11.7);
    float2 at = 0.2 + 0.6 * float2(hash(i + 3.1), hash(i + 5.9));
    float d = length(f - at) * cell;
    return step(few, h) * saturate(1.7 - d) * (0.35 + 0.65 * hash(i + 8.8)) * (0.7 + 0.3 * sin(Time * (0.6 + h) + h * 40));
}

// Horizon: dusk, with the sun gone behind the great dial.
float4 Horizon(float2 uv : TEXCOORD0) : COLOR
{
    float2 p = stage(uv);
    float2 q = p - float2(-300, 580);
    float r = length(q), h = p.y / 1080;
    float3 night = lerp(float3(0.020, 0.023, 0.036), float3(0.040, 0.043, 0.056), h);
    float near = exp(-pow((p.y - 580) / 420, 2)), out1 = max(r - 800, 0);
    float haze = cloud(float2(p.x / 700 - Time * 0.012, p.y / 210));
    float3 c = night + Tone.rgb * near * (0.30 * exp(-out1 / 120) + 0.17 * exp(-out1 / 420)) * smoothstep(796, 803, r) * (0.75 + 0.5 * haze);
    c += Tone.rgb * exp(-out1 / 3) * smoothstep(796, 800, r) * (0.18 + 0.75 * near);
    c *= lerp(0.55, 1, smoothstep(792, 802, r));
    c += stars(p, 74, 0.72) * 0.5 * smoothstep(900, 100, p.y) * smoothstep(860, 1200, r);
    return done(c, uv);
}

// Classic: long waves of light.
float4 Classic(float2 uv : TEXCOORD0) : COLOR
{
    float2 p = stage(uv) / 1080;
    float3 c = float3(0.014, 0.017, 0.027) + Tone.rgb * 0.045 * exp(-pow((p.y - 0.72) * 2.1, 2));
    [unroll] for (int i = 0; i < 6; i++)
    {
        float k = i / 5.0, t = Time * (0.10 + 0.03 * k);
        float y = 0.74 + 0.115 * sin(p.x * (1.9 + 0.5 * k) + t + k * 2.1) + 0.055 * sin(p.x * 4.3 - t * 1.7 + k * 5.2) - 0.05 * k;
        float d = p.y - y, thin = 0.0010 + 0.0008 * k;
        float see = 0.45 + 0.55 * sin(p.x * 1.3 - t * 2 + k * 9);
        c += Tone.rgb * see * see * (0.42 * thin / (abs(d) + thin) + 0.045 * exp(-max(d, 0) * 9) * step(0, d));
    }
    return done(c, uv);
}

// Sky: only clouds; the pale sky itself is under it.
float4 Sky(float2 uv : TEXCOORD0) : COLOR
{
    float2 p = stage(uv) / 1080;
    float2 q = float2(p.x * 0.85 - Time * 0.008, p.y * 1.9);
    float n = cloud(q * 1.6 + 0.35 * cloud(q * 3.1 + 9)), low = smoothstep(0.05, 0.95, p.y);
    float a = smoothstep(0.52 - 0.14 * low, 0.86, n) * (0.25 + 0.75 * low);
    float sun = exp(-pow(length((p - float2(1.5, 0.02)) * float2(0.8, 1.2)), 2) * 5);
    a = saturate(a * 0.9 + sun * 0.38);
    return float4(a, a, a, a);
}

// Tiles: large tiles far out of focus, and light that wanders behind them.
float4 Tiles(float2 uv : TEXCOORD0) : COLOR
{
    float2 p = stage(uv) + float2(120, 40);
    float2 a1 = float2(1080 + 760 * sin(Time * 0.07 + 1), 520 + 420 * cos(Time * 0.09)), a2 = float2(1080 + 820 * cos(Time * 0.05), 560 + 460 * sin(Time * 0.08 + 2));
    float3 c = float3(0.024, 0.031, 0.035);
    [unroll] for (int k = 0; k < 2; k++)
    {
        float size = k == 0 ? 330 : 214, soft = k == 0 ? 60 : 34;
        float2 q = p + k * float2(90 + Time * 1.5, 150), i = floor(q / size), f = (frac(q / size) - 0.5) * size, b = abs(f) - size * 0.27;
        float h = hash(i + 2.3 + k), d = length(max(b, 0)) - size * 0.12;
        float2 mid = (i + 0.5) * size - k * float2(90 + Time * 1.5, 150);
        float glow = exp(-dot(mid - a1, mid - a1) / 260000) + 0.8 * exp(-dot(mid - a2, mid - a2) / 210000);
        c += smoothstep(soft, -soft, d) * Tone.rgb * (0.012 + 0.085 * glow) * (0.5 + 0.5 * h) * (0.8 + 0.2 * sin(Time * (0.2 + 0.2 * h) + h * 50));
    }
    return done(c, uv);
}
// Still water: a lake at night, the moon over it, and rings that go out.
float4 Water(float2 uv : TEXCOORD0) : COLOR
{
    float2 p = stage(uv);
    const float line1 = 264;
    float up = max(line1 - p.y, 0), down = max(p.y - line1, 0);
    float3 c = float3(0.016, 0.020, 0.029);
    float2 m = p - float2(960, 92);
    float r = length(m);
    if (p.y < line1)
    {
        c += Tone.rgb * (0.11 * exp(-r / 330) + 0.09 * exp(-up / 60));
        c += stars(p, 58, 0.78) * 0.55 * smoothstep(0, 120, up);
        float hill = 34 + 62 * noise(float2(p.x / 270, 1.5)) + 13 * noise(float2(p.x / 47, 7));
        c = lerp(c, float3(0.011, 0.014, 0.020), smoothstep(-1, 1, hill * (0.35 + 0.65 * smoothstep(120, 900, abs(p.x - 960))) - up));
    }
    else
    {
        float deep = 1 + down / 74, wave = noise(float2(p.x / (46 * deep), down / (5.5 * deep) - Time * 0.55)) - 0.5;
        float broad = noise(float2(p.x / (190 * deep) + 4, down / (17 * deep) - Time * 0.22)) - 0.5;
        float path = exp(-pow((p.x - 960 + 90 * broad * deep) / (74 + down * 0.36), 2));
        c += Tone.rgb * (0.055 * exp(-down / 170) + path * (0.05 + 0.30 * saturate(wave * 2.6)) * exp(-down / 420));
        c += Tone.rgb * 0.022 * saturate(broad * 2 + wave) * exp(-down / 600);
        [unroll] for (int i = 0; i < 3; i++)
        {
            float t = Time / 9 + i * 0.333, n = floor(t), age = t - n;
            float2 at = float2(260 + 1400 * hash(float2(n, i + 1.7)), 560 + 430 * hash(float2(n, i + 6.3)));
            float2 e = (p - at) * float2(1, 3.1);
            float l = length(e), w = 330 * age;
            float ring = exp(-pow((l - w) / 6, 2)) + 0.6 * exp(-pow((l - w * 0.74) / 6, 2)) + 0.35 * exp(-pow((l - w * 0.5) / 6, 2));
            c += Tone.rgb * ring * 0.17 * (1 - age) * (1 - age) * smoothstep(0, 0.08, age);
        }
    }
    c += lerp(1, Tone.rgb, 0.4) * exp(-abs(p.y - line1) / 1.1) * 0.30 * exp(-pow((p.x - 960) / 760, 2));
    return done(c, uv);
}