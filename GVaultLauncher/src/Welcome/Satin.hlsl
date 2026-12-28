// Sheets of thin glass silk over a dark ground, with a soft light in one corner. See Satin.cs.
// The setup program draws the same with this file, and brings its own values: Installer\src\shaders.hlsl.
#ifndef Time
float Time : register(c0);
float Shift : register(c1);  // how far along the silk one is
float Level : register(c2);  // its height on the screen
float Power : register(c3);  // how bright it is
float Corner : register(c4); // how bright the light in the corner is
float2 Light : register(c5); // where that light is
float4 Deep : register(c6);
float4 Glow : register(c7);
float4 Shine : register(c8);
float Clear : register(c9);  // 1: no silk on the side where the title is
float Tilt : register(c10);
float Dust : register(c11);  // how bright the dust is
float Floor : register(c12); // its height on the screen
float Arc : register(c13);   // how bright the strands in the corners are
#endif

// Height and slope of an edge: two slow waves
float2 Edge(float x, float3 a, float3 b)
{
    float2 p = float2(a.y * x + a.z, b.y * x + b.z), s, c;
    sincos(p, s, c);
    return float2(a.x * c.x + b.x * s.y, -a.x * a.y * s.x + b.x * b.y * c.y);
}

// The bright thread at an edge, and a little light around it
float Thread(float y, float2 e)
{
    float d = abs(y - e.x) / sqrt(1 + e.y * e.y * 0.316);
    return exp(-d * d * 620000) * 0.80 + exp(-d * 170) * 0.17 + exp(-d * 38) * 0.05;
}

// Glass between two edges: denser where it is seen from the side, lighter towards its second edge
float Sheet(float y, float a, float b)
{
    float low = min(a, b), high = max(a, b), wide = high - low;
    float inside = smoothstep(-0.0008, 0.0008, y - low) * smoothstep(-0.0008, 0.0008, high - y);
    float t = saturate((y - a) / (abs(b - a) < 0.0005 ? 0.0005 : b - a));
    return inside * (0.055 + 0.21 * t * t * t * t + 0.07 * (1 - t) * (1 - t)) * (0.55 + 0.05 / (wide + 0.045));
}

float2 Any(float2 p)
{
    p = frac(p * float2(0.1031, 0.1130));
    p += dot(p, p.yx + 33.33);
    return frac((p.x + p.y) * p.yx * 7.13);
}

// Grains of dust on a slow wave, row behind row. The rows in the middle are sharp; those far away and those close by are out of focus.
#define Rows 34
float Grains(float2 uv)
{
    float X = uv.x * 1.778, sum = 0, span = (1.10 - Floor) / 0.4;
    [loop] for (int j = 0; j < Rows; j++)
    {
        float k = (j + 0.5) / Rows, near = k * k;
        float blur = k < 0.34 ? (0.34 - k) * 2 : k < 0.44 ? 0 : (k - 0.44) * 1.78;
        float size = 0.0016 + 0.0012 * k + (k < 0.4 ? 0.007 : 0.036) * blur * blur;
        float row = Floor + 0.20 * (uv.x - 0.5) - 0.05 + (0.42 * near + 0.09 * k) * span;
        float loose = (0.010 + 0.085 * k) * span;
        [branch] if (abs(uv.y - row) < 0.075 + loose + size)
        {
            float cell = max(0.0125 + 0.012 * k, size * 2.3);
            float u = (X + Shift * (0.25 + 0.75 * k) + Time * (0.0035 + 0.010 * k)) / cell + j * 37.7, c = floor(u);
            float2 r = Any(float2(c + 11, j * 5.3 + 3)), q = Any(float2(c + 71, j * 9.1 + 40));
            float room = 0.5 - size / cell, at = 0.5 + (r.x * 2 - 1) * room;
            float x = X + (at - (u - c)) * cell; // where this grain is
            float y = row + 0.20 * (x - X) / 1.778 + 0.034 * sin(x * 3.1 + k * 4.2 + Time * 0.21) + 0.022 * sin(x * 6.3 - k * 6 - Time * 0.17)
                + (r.y * 2 - 1) * (r.y * 2 - 1) * (r.y > 0.5 ? loose : -loose) + 0.004 * sin(Time * 0.6 + q.y * 40);
            float d = length(float2(X - x, uv.y - y)) / (size * (0.55 + 0.45 * q.y));
            float shape = lerp(exp(-d * d * 2.2), smoothstep(1, 0.55, d) * 0.8, saturate(blur * 1.6));
            float flock = saturate(0.42 + 0.75 * sin(x * 7.3 + k * 9 - Time * 0.05) * sin(x * 2.9 - k * 13 + 1.7) + 0.35 * sin(x * 17 + k * 31)); // they gather, and leave dark gaps
            float bright = flock * flock * 2.1 * (q.x * q.x * q.x * 1.25 + 0.10 + 0.12 * sin(Time * 0.7 + q.y * 60) * q.x);
            sum += shape * bright * (k < 0.34 ? 0.30 + 0.70 * exp(-blur * 6) : 0.085 + 0.915 * exp(-blur * 6));
        }
    }
    float haze = uv.y - Floor - 0.20 * (uv.x - 0.5) + 0.03 - 0.034 * sin(X * 3.1 + Time * 0.21) - 0.022 * sin(X * 6.3 - Time * 0.17);
    return sum + 0.075 * exp(-haze * haze * 900);
}

// Fine strands that sweep through two opposite corners, with light running along them and dust around them
float Arcs(float2 uv)
{
    float2 q = float2((uv.x - 0.5) * 1.778, uv.y - 0.5);
    float other = q.x * 0.6 < q.y ? 1 : 0; // the lower corner is the upper one turned around
    q *= 1 - 2 * other;
    float2 v = q - float2(0.02, 0.61);
    float far = length(v), a = atan2(v.x, -v.y), s = a - 0.62, sum = 0, t = Time;
    [branch] if (far > 0.80 && far < 1.46)
    {
        float fan = 0.30 + 1.15 * sqrt(s * s + 0.015), whole = 1.115 + 0.045 * other + 0.010 * sin(t * 0.13 + other * 2);
        [loop] for (int i = 0; i < 18; i++)
        {
            float2 h = Any(float2(i * 3 + 5, other * 57 + 9)), g = Any(float2(i * 7 + 31, other * 23 + 2));
            float d = abs(far - whole - (h.x - 0.5) * 0.24 * fan - 0.011 * sin(a * (2.5 + 2 * h.y) + t * (0.10 + 0.12 * g.x) + i * 2.1));
            float band = i % 6 == 0 ? 1 : 0, w = lerp(0.0007 + 0.0013 * g.x * g.x, 0.0075, band);
            float at = a - frac(g.y + t * (0.010 + 0.022 * h.y) + Shift * 0.2) * 1.8 + 0.35, wide = 0.09 + 0.13 * h.x;
            float run = exp(-at * at / (wide * wide));
            sum += exp(-d * d / (w * w)) * (0.13 + 0.87 * run) * lerp(0.35 + 0.65 * g.x, 0.16, band) + exp(-d * 70) * run * 0.075;
        }
        [loop] for (int j = 0; j < 22; j++)
        {
            float k = (j + 0.5) / 22, soft = j % 7 == 3 ? 1 : 0;
            float size = lerp(0.0013 + 0.0012 * frac(j * 0.618), 0.016, soft), cell = lerp(0.026, 0.13, soft);
            float mid = whole + (k - 0.5) * 0.40;
            float u = (a * 1.115 - t * (0.002 + 0.005 * frac(j * 0.37)) - Shift * 0.12) / cell + j * 13.7, c = floor(u);
            float2 r = Any(float2(c + 200, j * 5.3 + other * 40 + 3)), p = Any(float2(c + 271, j * 9.1 + other * 31 + 7));
            float x = (0.5 + (r.x * 2 - 1) * (0.5 - size / cell) - (u - c)) * cell, y = mid + (r.y - 0.5) * 0.05 + 0.004 * sin(t * 0.5 + p.y * 40) - far;
            float e = sqrt(x * x + y * y) / size, away = (k - 0.5) * 2;
            float grain = lerp(exp(-e * e * 1.8) * (0.15 + p.x * p.x * p.x), smoothstep(1, 0.2, e) * 0.10 * p.x, soft);
            sum += grain * (0.75 + 0.25 * sin(t * 0.8 + p.y * 60)) * exp(-away * away * 2.2);
        }
    }
    return sum * (0.9 - 0.35 * other) * smoothstep(-0.16, 0.22, a) * (1 - smoothstep(0.98, 1.36, a));
}

float4 main(float2 uv : TEXCOORD) : COLOR
{
    float x = uv.x + Shift, y = uv.y - Level - Tilt * (uv.x - 0.5), t = Time;
    float sway = sin(t * 0.21);

    float2 a = Edge(x, float3(0.112 + 0.012 * sway, 6.0, -3.3 + t * 0.10), float3(0.016, 11.0, t * 0.17));
    float2 b = Edge(x, float3(0.072, 5.0, -1.1 - t * 0.085), float3(0.020 - 0.006 * sway, 8.0, 1.0 + t * 0.13));
    float2 c = Edge(x, float3(0.050, 4.1, -1.7 + t * 0.07), float3(0.022, 7.3, 2.2 - t * 0.11));
    c.x += 0.085;
    float2 e = Edge(x, float3(0.085, 3.4, 0.9 - t * 0.06), float3(0.014, 9.0, t * 0.09));
    e.x += 0.03;

    // Light runs along the threads
    float run = 0.5 + 0.5 * sin(x * 4.2 - 1.9 - t * 0.16), other = 0.5 + 0.5 * sin(x * 3.6 + 2.2 + t * 0.12);
    float thread = Thread(y, a) * (0.10 + 0.90 * run * run) + Thread(y, b) * (0.08 + 0.62 * other * other) + Thread(y, c) * (0.05 + 0.30 * other * run);
    float glass = Sheet(y, b.x, a.x) * (0.95 + 1.05 * run * run) + Sheet(y, a.x, c.x) * (0.55 + 0.45 * other) + Sheet(y, e.x, b.x) * 0.45;
    float along = (y - b.x) / (abs(a.x - b.x) < 0.004 ? 0.004 : a.x - b.x), fibre = along * 7, close = abs(frac(fibre) - 0.5) * abs(a.x - b.x) / 7;
    thread += (along > 0 && along < 1 ? 1 : 0) * exp(-close * close * 1600000) * 0.16 * (0.25 + run * run) * smoothstep(0.02, 0.07, abs(a.x - b.x)); // fine threads across the glass
    float far = exp(-abs(y - e.x) * 30) * 0.075 + exp(-abs(y - c.x - 0.03 * sin(x * 2.3)) * 17) * 0.075; // out of focus

    float mask = lerp(1, smoothstep(0.26, 0.86, uv.x), Clear) * Power;
    float3 ground = Deep.rgb * (0.62 + 0.55 * uv.y) ;
    float grey = min(Shine.r, min(Shine.g, Shine.b)) / max(Shine.r, max(Shine.g, Shine.b));
    float3 glint = lerp(Shine.rgb, 1, 0.45 * smoothstep(0.3, 0.9, grey)); // silver shines white, a colour stays itself
    float3 col = ground + mask * (glint * thread + lerp(Glow.rgb, Shine.rgb, 0.45) * (glass + far));

    [branch] if (Dust > 0.001 && uv.y > Floor - 0.25) col += lerp(Glow.rgb, Shine.rgb, 0.7) * Grains(uv) * Dust;

    [branch] if (Arc > 0.001) col += glint * Arcs(uv) * Arc;

    // The light in the corner breathes a little
    float2 l = (uv - Light) * float2(1.5, 1.12);
    float r = length(l) * (1 - 0.05 * sin(t * 0.33));
    float soft = exp(-r * r * 13) * 0.72 + exp(-r * 3.4) * 0.40;
    col += Glow.rgb * soft * Corner;

    float2 v = uv - 0.5;
    col *= 1 - 0.34 * dot(v, v);
    col += (frac(sin(dot(uv, float2(1271.3, 3117.7))) * 43758.5) - 0.5) / 110; // no bands in the dark
    return float4(saturate(col), 1);
}
