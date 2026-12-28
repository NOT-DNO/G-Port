// The ten game pictures, brought to life: a camera moves through each in depth, and things inside the picture move. Then the ink that leads to the next.
// T0: the picture. T1: how near each part is, 0 far to 1 near; so clouds pass behind a hero and never through one.
// T.x: time. T.z: seconds since this picture began to show. Par2: size of the picture in pixels, level of detail.
#include "shaders.hlsl"

float fbm(float2 p) { float s = 0, a = 0.5; [unroll] for (int i = 0; i < 4; i++) { s += a * noise(p); p = mul(float2x2(0.8, 0.6, -0.6, 0.8), p) * 2.03 + 17.1; a *= 0.5; } return s; }
float2 swirl(float2 p) { const float2 e = float2(0.12, 0); return float2(noise(p + e.yx) - noise(p - e.yx), noise(p - e.xy) - noise(p + e.xy)); }
float win(float2 uv, float2 c, float2 r) { return smoothstep(1.0, 0.15, length((uv - c) / r)); } // a soft oval, 1 in its middle
float lum(float3 c) { return dot(c, float3(0.3, 0.59, 0.11)); }
float far01(float2 uv, float2 d) { return 1 - smoothstep(d.x, d.y, T1.SampleLevel(Lin, uv, 0).r); }
float3 img(float2 uv)
{
    if (Par2.z > 0.4) return T0.SampleLevel(Lin, uv, Par2.z).rgb;
    float2 s = Par2.xy, p = uv * s, m = floor(p - 0.5) + 0.5, f = p - m; // a sharper filter than the graphics card's own
    float2 w0 = f * (-0.5 + f * (1 - 0.5 * f)), w1 = 1 + f * f * (-2.5 + 1.5 * f), w2 = f * (0.5 + f * (2 - 1.5 * f)), w3 = f * f * (-0.5 + 0.5 * f), w12 = w1 + w2;
    float2 a = (m - 1) / s, b = (m + w2 / w12) / s, d = (m + 2) / s;
    float3 c = T0.SampleLevel(Lin, float2(b.x, a.y), 0).rgb * w12.x * w0.y + T0.SampleLevel(Lin, float2(a.x, b.y), 0).rgb * w0.x * w12.y + T0.SampleLevel(Lin, b, 0).rgb * w12.x * w12.y
             + T0.SampleLevel(Lin, float2(d.x, b.y), 0).rgb * w3.x * w12.y + T0.SampleLevel(Lin, float2(b.x, d.y), 0).rgb * w12.x * w3.y;
    return saturate(c / (w12.x * w0.y + w0.x * w12.y + w12.x * w12.y + w3.x * w12.y + w12.x * w3.y));
}
// Lets what is far flow along v for ever: two copies take turns, and each jumps back only while it cannot be seen
float3 stream(float2 uv, float2 v, float rate, float2 d, float3 still)
{
    float p = frac(T.x * rate + noise(uv * 4) * 0.6), q = frac(p + 0.5); float2 a = uv - v * (p - 0.5), b = uv - v * (q - 0.5);
    float3 A = lerp(still, img(a), far01(a, d)), B = lerp(still, img(b), far01(b, d));
    return lerp(still, lerp(A, B, abs(p - 0.5) * 2), far01(uv, d));
}
float4 done(float3 c) { return float4(pow(saturate(c), 2.2), 1); }

// A real move of the camera: near things shift and grow more than far ones, and cover what is behind them.
// It starts fast while the ink opens and then glides on without ever stopping. push > 0 goes in, < 0 goes out.
float2 cam(float2 uv, float2 focus, float2 side, float push)
{
    float k = lerp(1 - exp(-T.z * 0.85), T.z / 6.5, 0.4), z = 1.09 + abs(push) * (push > 0 ? k : max(0, 1 - k)), grow = 0.11 * (push > 0 ? k : 1 - k);
    float2 o = side * (k * 2 - 1) + float2(sin(T.x * 0.83) + 0.5 * sin(T.x * 1.71), sin(T.x * 1.07 + 2)) * 0.0022, v = uv - focus, p = 0, last = 0; float gap = 0;
    [loop] for (int n = 0; n <= 24; n++) // from the nearest layer to the farthest, until one is met
    {
        float d = 1 - n / 24.0; p = clamp(focus + v / (z * (1 + grow * (d - 0.3))) - o * (d - 0.3), 0.001, 0.999); float g = T1.SampleLevel(Lin, p, 0).r - d;
        if (g >= 0) { if (n) p = lerp(last, p, saturate(-gap / max(1e-4, g - gap))); break; }
        gap = g; last = p;
    }
    return p;
}
float flakes(float2 p, float s, float2 shape, float many) { float2 c = floor(p), f = frac(p) - 0.5; f = (f - (float2(hash(c + s), hash(c + s + 37.3)) - 0.5) * 0.5) * shape; return step(1 - many, hash(c + s + 71.7)) * smoothstep(0.10, 0.0, length(f)); }

static const float4 DROPS[6] = { float4(1.12, 0.44, 0.00, 1.25), float4(0.44, 0.30, 0.10, 1.00), float4(0.36, 0.84, 0.18, 0.95), float4(1.62, 0.80, 0.08, 0.95), float4(1.52, 0.08, 0.14, 0.90), float4(0.88, 0.96, 0.20, 0.90) }; // where, when, how large
float4 psMix(FO i) : SV_Target // ink that opens slowly in water: soft at every edge, half transparent, and the next picture fades in through it
{
    float2 uv = i.uv; float k = saturate(Mix.x); float3 a = T0.SampleLevel(Lin, uv * Mix.y, 0).rgb; if (k <= 0) return float4(a, 1);
    float3 b = T1.SampleLevel(Lin, uv * Mix.y, 0).rgb; float2 q = uv * float2(1.7778, 1); float turn = k * 0.55;
    float2 w = float2(fbm(q * 1.5 + float2(3.1 + turn, 0)), fbm(q * 1.5 + float2(31.7, turn))) - 0.47, u = float2(fbm(q * 3.4 + w * 3.2 + 11.3 - turn), fbm(q * 3.4 + w * 3.2 + 47.9 + turn)) - 0.47; float curl = fbm(q * 2.6 + w * 2.6 + u * 2.2 + float2(0, turn)) - 0.47;
    float f = 0; [unroll] for (int n = 0; n < 6; n++) { float x = saturate((k - DROPS[n].z) / (0.92 - DROPS[n].z)), R = DROPS[n].w * x * (0.62 + 0.38 * x); f += exp(9 * (R - length(q + w * 0.75 + u * 0.22 - DROPS[n].xy))) * smoothstep(0, 0.10, x); }
    f = log(f + 1e-6) / 9 + curl * 0.62 - 0.10; // the drops melt into each other
    float whole = smoothstep(0.60, 1.0, k), show = smoothstep(0.02, 0.36, f); show = lerp(show, 1, whole * whole); show *= smoothstep(0.0, 0.16, k); // the next picture
    float ink = smoothstep(-0.20, 0.08, f) * (1 - smoothstep(0.08, 0.50, f)) * (0.72 + 1.1 * curl); ink = saturate(ink) * 0.80 * smoothstep(0.0, 0.18, k) * (1 - smoothstep(0.65, 0.98, k)); // a veil before it, never quite black
    float3 c = lerp(a, a * float3(0.10, 0.11, 0.14) + b * 0.05, ink); return float4(lerp(c, b, show), 1);
}

// ---------------------------------------------------------------- things in the air, a few and each of its own game. p: the picture's place, in heights
float3 rnd(float n, float s) { return float3(hash(float2(n * 7.3 + 1.7, s)), hash(float2(n * 3.9 + 5.1, s + 19.3)), hash(float2(n * 5.7 + 2.9, s + 41.9))); }
float2 turned(float2 p, float a) { float s = sin(a), c = cos(a); return float2(p.x * c + p.y * s, p.y * c - p.x * s); }
float4 leaves(float2 p, int count, float seed, float2 wind, float size, float soft, float wide, float3 A, float3 B) // wide ones are petals. They sway and turn over as they go; alpha: how much covers what is behind
{
    float4 o = 0; float t = T.x;
    [loop] for (int n = 0; n < count; n++)
    {
        float3 h = rnd(n, seed); float z = 0.65 + 0.7 * h.z, tip = sin(t * (1.0 + 1.1 * h.x) + h.y * 6.3); float2 c = frac(h.xy + wind * z * t / float2(2.2, 1.3)) * float2(2.2, 1.3) - float2(0.21, 0.15);
        c += float2(sin(t * (0.7 + 0.6 * h.y) + h.x * 6.3) * 0.035, cos(t * (0.9 + 0.5 * h.x) + h.z * 6.3) * 0.014); float2 q = turned(p - c, h.x * 6.3 + 0.9 * sin(t * 0.9 + h.y * 6.3) + t * (h.z - 0.5)) / (size * z);
        if (dot(q, q) < 2.2) { q.y /= max(0.25, abs(tip)); float w = wide * (1 - q.x * q.x) * (1 - 0.35 * q.x), a = smoothstep(soft, -soft, abs(q.y) - w); o = lerp(o, float4(lerp(A, B, h.y) * (0.90 + 0.22 * tip) * (wide > 0.55 ? lerp(float3(1.0, 0.72, 0.80), 1, smoothstep(-1.0, 0.2, q.x)) : 1 - 0.28 * smoothstep(0.09, 0.0, abs(q.y))), 1), a); }
    }
    return o;
}

float4 psP1(FO i) : SV_Target // Elden Ring: light runs through the ring, golden leaves fall, the cape blows
{
    float2 uv = cam(i.uv, float2(0.64, 0.56), float2(0.036, 0.012), -0.09), s = 0; float t = T.x; s.y = 0.014 * sin(uv.x * 46 + t * 5.6) * win(uv, float2(0.52, 0.69), float2(0.10, 0.075)) * smoothstep(0.61, 0.49, uv.x);
    float2 d = (uv - float2(0.638, 0.31)) * float2(1.78, 1); float r = length(d); float3 c = img(uv + s);
    float2 v = (normalize(d + 0.0001) * float2(0.56, 1) * 0.035 * exp(-r) + swirl(uv * 4 + t * 0.04) * 0.028 + float2(0.045, 0)) * smoothstep(0.19, 0.34, r); c = stream(uv, v, 0.16, float2(0.20, 0.32), c);
    float gold = smoothstep(0.45, 0.85, c.r) * smoothstep(0.10, 0.34, c.r - c.b) * smoothstep(0.27, 0.19, r) * smoothstep(0.185, 0.12, d.y), a = atan2(d.y, d.x);
    float run = pow(0.5 + 0.5 * cos(a - t * 2.1 + r * 9), 10) + 0.8 * pow(0.5 + 0.5 * cos(a * 2 + t * 1.5), 14) + 0.5 * pow(around(a, 9, t * 2.2, r * 30), 3); c *= 1 - 0.18 * gold; c += c * gold * run * 0.95;
    float4 fall = leaves(uv * float2(1.78, 1), 22, 2, float2(0.035, 0.070), 0.0165, 0.12, 0.40, float3(1.0, 0.70, 0.24), float3(1.0, 0.88, 0.50)); // golden leaves
    c = lerp(c, fall.rgb * 1.1, fall.a * smoothstep(0.75, 0.35, abs(d.x)) * smoothstep(0.02, 0.15, uv.y) * smoothstep(0.80, 0.55, uv.y) * (1 - gold) * far01(uv, float2(0.32, 0.40)));
    return done(c);
}

// ---------------------------------------------------------------- the pictures in two layers
// T0: the picture. T1: where clouds may flow. T2: the background with the hero taken out and the hole filled; its alpha is the hero.
// The hero stays one solid piece. What moves is the light, the clouds behind and the camera.
struct View { float2 focus, o; float z, grow; };
View look(float2 focus, float2 side, float push) // the same gentle move as cam()
{
    View v; float k = lerp(1 - exp(-T.z * 0.85), T.z / 6.5, 0.4); v.focus = focus; v.z = 1.09 + abs(push) * (push > 0 ? k : max(0, 1 - k)); v.grow = 0.11 * (push > 0 ? k : 1 - k);
    v.o = side * (k * 2 - 1) + float2(sin(T.x * 0.83) + 0.5 * sin(T.x * 1.71), sin(T.x * 1.07 + 2)) * 0.0022; return v;
}
float2 layer(View v, float2 uv, float d) { return clamp(v.focus + (uv - v.focus) / (v.z * (1 + v.grow * (d - 0.3))) - v.o * (d - 0.3), 0.001, 0.999); } // d: 0 far to 1 near
float lodBack() { return max(0, Par2.z - log2(Par2.y / 900)); }
float3 back(float2 p) { p = clamp(p, 0.002, 0.998); float4 m = T2.SampleLevel(Lin, p, lodBack()); return lerp(T0.SampleLevel(Lin, p, Par2.z).rgb, m.rgb, saturate(m.a + smoothstep(0.0, 0.10, T2.SampleLevel(Lin, p, 4).a))); }
float3 clouds(float2 p, float2 v, float rate) // as stream(), behind the hero
{
    float s = T1.SampleLevel(Lin, p, 0).r; float3 still = back(p); if (s < 0.004) return still;
    float a = frac(T.x * rate + noise(p * 4) * 0.6), b = frac(a + 0.5); float2 pa = p - v * (a - 0.5), pb = p - v * (b - 0.5);
    float3 A = lerp(still, back(pa), T1.SampleLevel(Lin, pa, 0).r), B = lerp(still, back(pb), T1.SampleLevel(Lin, pb, 0).r); return lerp(still, lerp(A, B, abs(a - 0.5) * 2), s);
}
float4 hero(float2 p) { float4 m = T2.SampleLevel(Lin, p, lodBack()); return float4(max(0, img(p) - (1 - m.a) * m.rgb), m.a); } // without any of the old background at its edges
float around_(float2 p) { return T2.SampleLevel(Lin, p, 3.5).a; } // the hero, blurred
float rim(float2 p, float a, float2 light) { return a * saturate(1 - around_(p + light) * 1.12); } // its edge on the side of a light
float smoke(float2 p, float2 wind, float size) { p = p * float2(1.78, 1) * size - wind * T.x; return fbm(p + swirl(p * 0.9 + T.x * 0.05) * 0.55); }
float motes(float2 p, float2 vel, float many) // small soft lights in the air, as in the first picture
{
    float t = T.x; float2 m = p * float2(1.78, 1);
    return flakes(m * 17 + float2(sin(t * 0.8 + p.y * 7) * 0.4, sin(t * 0.6 + p.x * 5) * 0.25) - vel * 17 * t, 3, float2(1.4, 1.2), many) + 0.8 * flakes(m * 27 + float2(sin(t * 1.1 + p.y * 9) * 0.5, sin(t * 0.9 + p.x * 8) * 0.3) - vel * 32 * t, 8, float2(1.4, 1.2), many * 0.93);
}
float4 drop(float2 q) // a supply crate under its balloon; q: 1 is the balloon's radius
{
    float4 o = 0; float2 s = q * float2(1, q.y > 0 ? 0.86 : 1.0); float r = length(s), line_ = min(abs(abs(q.x) - lerp(0.62, 0.40, saturate((q.y - 0.8) / 1.1))), abs(q.x)); 
    o = lerp(o, float4(0.30, 0.22, 0.30, 1), smoothstep(0.05, 0.015, line_) * step(0.75, q.y) * step(q.y, 1.95) * 0.8);
    float2 c = abs(q - float2(0, 2.35)) - 0.48; float crate = smoothstep(0.05, -0.02, max(c.x, c.y)); float3 wood = lerp(float3(0.20, 0.42, 0.78), float3(0.12, 0.24, 0.52), saturate((q.y - 1.9) / 0.9 + 0.25 * (q.x + 0.4))); wood = lerp(wood, float3(0.98, 0.80, 0.36), smoothstep(0.13, 0.09, min(abs(q.x), abs(q.y - 2.35)))); wood *= 1 - 0.35 * smoothstep(-0.10, -0.04, max(c.x, c.y)); o = lerp(o, float4(wood, 1), crate);
    float z = sqrt(saturate(1 - r * r)); float3 n = float3(s, z); float lit = saturate(dot(n, normalize(float3(0.55, -0.45, 0.65)))); float3 skin = lerp(float3(0.16, 0.20, 0.52), float3(0.36, 0.66, 1.0), lit); skin = lerp(skin, float3(0.96, 0.93, 0.98) * (0.45 + 0.6 * lit), smoothstep(0.03, -0.03, abs(q.x / max(0.2, sqrt(saturate(1 - s.y * s.y)))) - 0.30)); skin += float3(1.0, 0.62, 0.50) * pow(1 - z, 2.5) * 0.45 + pow(lit, 24) * 0.5;
    return lerp(o, float4(skin, 1), smoothstep(1.02, 0.97, r));
}
float4 ring(float2 q, float spin) // a gold ring turning on its own axis; q: 1 is its radius
{
    float w = cos(spin); w = (w < 0 ? -1 : 1) * max(0.07, abs(w)); float2 e = float2(q.x / w, q.y); float r = length(e), d = (r - 1) * r / max(0.001, length(float2(e.x / w, e.y))) / 0.21; float z = sqrt(saturate(1 - d * d));
    float3 n = normalize(float3(normalize(float2(q.x / max(0.2, abs(w)), q.y) + 0.0001) * d, z + 0.02)); float lit = saturate(dot(n, normalize(float3(-0.45, -0.65, 0.6)))), shine = pow(saturate(dot(n, normalize(float3(-0.25, -0.45, 0.85)))), 18);
    return float4(lerp(float3(0.62, 0.30, 0.02), float3(1.0, 0.80, 0.16), lit) + float3(1.0, 0.95, 0.7) * shine * 0.8, smoothstep(1.06, 0.90, abs(d)));
}
float hexes(float2 p) { const float2 s = float2(1, 1.7320508); float2 a = p - s * floor(p / s) - s * 0.5, b = p - s * 0.5; b = b - s * floor(b / s) - s * 0.5; a = abs(dot(a, a) < dot(b, b) ? a : b); return 0.5 - max(dot(a, s * 0.5), a.x); } // how far from the edge of its cell
float wave(float x) { return pow(0.5 + 0.5 * cos(x), 8); } // a soft light that comes past

float4 psP2(FO i) : SV_Target // Fortnite: the sun behind the mountains lights the clouds; the hero stands still
{
    View v = look(float2(0.66, 0.52), float2(-0.034, 0.010), -0.09); float2 b = layer(v, i.uv, 0), h = layer(v, i.uv, 0.75); float t = T.x;
    float2 d = (b - float2(0.77, 0.60)) * float2(1.78, 1); float r = length(d), sky = T1.SampleLevel(Lin, b, 0).r;
    float3 c = clouds(b, normalize(d + 0.0001) * float2(0.56, 1) * 0.035 * exp(-r) + swirl(b * 4 + t * 0.04) * 0.028 + float2(-0.045, 0), 0.16);
    c *= lerp(0.55, 1.02, c); c *= lerp(float3(0.30, 0.27, 0.50), 1, smoothstep(0.0, 0.68, i.uv.x)); c *= 1 + sky * (smoke(b, float2(-0.10, 0), 2.2) - 0.47) * 1.2;
    c += float3(1.0, 0.58, 0.32) * exp(-r * 2.3) * (0.30 + 0.05 * sin(t * 1.3)); [unroll] for (int n = 0; n < 3; n++) { float z = n == 0 ? 0.040 : n == 1 ? 0.022 : 0.015; float2 at = float2(n == 0 ? 1.52 : n == 1 ? 0.94 : 1.27, (n == 0 ? 0.20 : n == 1 ? 0.24 : 0.13) + 0.012 * (T.z - 3) * (n == 0 ? 1 : 0.5)); float4 g = drop(turned(b * float2(1.78, 1) - at, 0.07 * sin(t * 0.9 + n * 2.1)) / z); c = lerp(c, lerp(g.rgb, c, n == 0 ? 0.10 : 0.34), g.a); }
    float4 a = hero(h); float gold = smoothstep(0.55, 0.90, a.r) * smoothstep(0.18, 0.45, a.r - a.b); a.rgb += a.rgb * gold * 0.45 * (0.05 + wave((h.x + h.y) * 9 - t * 1.0)); a.rgb += float3(1.0, 0.62, 0.36) * rim(h, a.a, float2(0.012, -0.008)) * 0.25;
    c = a.rgb + (1 - a.a) * c; c += float3(1.0, 0.82, 0.32) * exp(-length((h - float2(0.636, 0.365)) * float2(1.78, 1)) * 34) * (0.20 + 0.10 * sin(t * 1.8)); return done(c);
}
float4 psP3(FO i) : SV_Target // Cyberpunk 2077: yellow light and slow smoke behind, neon that runs over the skin
{
    View v = look(float2(0.62, 0.45), float2(0.030, -0.006), -0.08); float2 b = layer(v, i.uv, 0), h = layer(v, i.uv, 0.75); float t = T.x;
    float2 d = (b - float2(0.68, 0.36)) * float2(1.5, 1); float r = length(d), s = smoke(b, float2(0.12, -0.04), 2.0);
    float3 c = back(b); float house = c.g; c = float3(1.0, 0.86, 0.02) * lerp(0.75, 1.0, smoothstep(0.75, 1.0, house)); float g = exp(-r * r * 1.7); c *= 0.06 + g * (0.62 + 1.5 * (s - 0.30)); c = lerp(c, c * float3(1.0, 0.80, 0.6), 1 - g);
    float2 y = b * float2(1.78, 1) / float2(0.021, 0.030), col = floor(y); float3 q = rnd(col.x, 4); float row = y.y; col.y = floor(row); float2 in_ = float2(frac(y.x), frac(row)) * float2(5.4, 6.6) - 0.7, dot_ = floor(in_); // code that runs down the air
    float bit = step(0, min(dot_.x, dot_.y)) * step(max(dot_.x - 3, dot_.y - 4), 0.5) * step(0.45, hash(dot_ + col * 7.1 + floor(t * (0.8 + 2 * q.z) + 9 * hash(col)) * 3.7)); float2 e = abs(frac(in_) - 0.5); bit *= smoothstep(0.52, 0.36, max(e.x, e.y));
    float gone = frac(t * (0.13 + 0.13 * q.x) + q.y - col.y / 46.0) * 46, head = step(gone, 1.0), trail = exp(-gone * 0.16) * step(0.42, q.z); // cells since the head came by
    c = lerp(c, lerp(float3(0.36, 0.22, 0.0), float3(1.0, 0.92, 0.35), smoothstep(0.55, 0.20, g)), bit * trail * 0.62 * smoothstep(0.18, 0.42, i.uv.x)); c = lerp(c, float3(0.80, 1.0, 1.0), bit * head * step(0.42, q.z) * 0.9 * smoothstep(0.18, 0.42, i.uv.x));
    h.y += 0.0045 * sin(h.x * 34 + t * 2.3) * win(h, float2(0.385, 0.42), float2(0.075, 0.17)); float4 a = hero(h);
    float neon = smoothstep(0.03, 0.30, a.b - a.r) * smoothstep(0.62, 0.40, h.y); a.rgb *= lerp(float3(0.86, 0.80, 0.72), 1, saturate(neon + smoothstep(0.62, 0.3, h.y))); a.rgb += float3(0.10, 0.48, 1.0) * neon * (0.16 + 0.75 * wave((h.x * 1.2 - h.y) * 6 - t * 1.0) + 0.10 * sin(t * 1.7));
    a.rgb += float3(1.0, 0.84, 0.10) * rim(h, a.a, float2(0.010, -0.010)) * (0.25 + 0.55 * wave((h.x + h.y) * 5 - t * 0.9)); return done(a.rgb + (1 - a.a) * c);
}
float4 psP4(FO i) : SV_Target // Assassin's Creed Shadows: red clouds, and light that runs around the golden crest
{
    View v = look(float2(0.62, 0.44), float2(-0.034, 0.010), -0.09); float2 b = layer(v, i.uv, 0), h = layer(v, i.uv, 0.75); float t = T.x;
    float2 d = (b - float2(0.62, 0.36)) * float2(1.78, 1); float r = length(d), sky = T1.SampleLevel(Lin, b, 0).r;
    float3 c = clouds(b, normalize(d + 0.0001) * float2(0.56, 1) * 0.050 * exp(-r) + swirl(b * 4 + t * 0.04) * 0.034 + float2(0.040, -0.006), 0.17);
    c *= 1 + sky * (smoke(b, float2(0.10, -0.03), 2.4) - 0.46) * 1.5; c *= lerp(0.30, 1, smoothstep(0.0, 0.62, i.uv.x)); c += float3(1.0, 0.24, 0.07) * exp(-r * 2.6) * (0.26 + 0.05 * sin(t * 1.3)) * lerp(0.3, 1, sky);
    float4 f = leaves(b * float2(1.78, 1), 26, 5, float2(-0.10, 0.075), 0.0150, 0.10, 0.62, float3(1.0, 0.72, 0.79), float3(1.0, 0.54, 0.65)); c = lerp(c, f.rgb, f.a * 0.95 * lerp(0.45, 1, smoothstep(0.1, 0.45, i.uv.x)));
    float4 a = hero(h); a.rgb *= lerp(0.45, 1, smoothstep(0.05, 0.40, i.uv.x)); float2 e = (h - float2(0.570, 0.123)) * float2(1.78, 1); float q = length(e), n = atan2(e.y, e.x), gold = smoothstep(0.40, 0.75, a.r) * smoothstep(0.12, 0.34, a.r - a.b) * smoothstep(0.10, 0.28, a.g);
    float run = wave(n - t * 2.1) + 0.7 * pow(0.5 + 0.5 * cos(n * 2 + t * 1.5), 14); a.rgb += a.rgb * gold * lerp(0.75 * wave((h.x - h.y) * 8 - t * 1.1), run * 1.3, smoothstep(0.095, 0.075, q)); a.rgb += float3(1.0, 0.62, 0.22) * exp(-abs(q - 0.061) * 60) * smoothstep(0.09, 0.0, e.y) * a.a * run * 0.35;
    float2 A = float2(0.338, 0.420), l = float2(0.655, 0.150) - A, w = h - A; float k = dot(w, l) / dot(l, l), side = length((w - l * k + float2(0, 0.022) * sin(saturate(k) * 3.14159)) * float2(1.78, 1)); a.rgb += float3(1.0, 0.86, 0.74) * exp(-pow((k - frac(t * 0.26) * 2.4 + 0.6) * 6, 2)) * smoothstep(0.034, 0.006, side) * step(0, k) * step(k, 1) * (0.20 + lum(a.rgb)) * a.a * 0.9;
    a.rgb += float3(1.0, 0.30, 0.12) * rim(h, a.a, float2(0.008, -0.012)) * 0.35; c = a.rgb + (1 - a.a) * c; f = leaves(h * float2(1.78, 1), 7, 21, float2(-0.17, 0.12), 0.0260, 0.24, 0.62, float3(1.0, 0.70, 0.78), float3(1.0, 0.52, 0.64)); return done(lerp(c, f.rgb, f.a * 0.80 * smoothstep(0.25, 0.50, i.uv.x)));
}
float4 psP5(FO i) : SV_Target // Battlefield 6: smoke lit by the burning city
{
    View v = look(float2(0.66, 0.44), float2(0.032, -0.008), -0.09); float2 b = layer(v, i.uv, 0), h = layer(v, i.uv, 0.75); float t = T.x;
    float dark = smoothstep(0.70, 0.86, b.x) * smoothstep(0.92, 0.55, b.y); float3 c = clouds(b, lerp(float2(0.030, -0.004), float2(0.030, -0.075), dark) + swirl(b * 4 + t * 0.05) * lerp(0.02, 0.045, dark), 0.18);
    float2 d = (b - float2(0.88, 0.84)) * float2(1.78, 1); float r = length(d), s = smoke(b, float2(0.10, 0.02), 2.0), top = smoothstep(0.72, 0.50, b.y), l = lum(c);
    c *= lerp(float3(0.72, 0.70, 0.88), 1, l); c *= 1 + top * (s - 0.47) * 1.1; c *= lerp(0.55, 1, smoothstep(0.0, 0.55, i.uv.x)); c += c * smoothstep(0.45, 0.85, l) * smoothstep(0.55, 0.70, b.y) * (noise(b * float2(17, 10) + t * 0.55) - 0.45) * 1.2;
    float warm = 0.85 + 0.15 * sin(t * 1.4) + 0.25 * (noise(float2(t * 1.1, 3)) - 0.5); c += float3(1.0, 0.36, 0.26) * exp(-r * 2.3) * warm * lerp(0.30, 0.62 * smoothstep(0.25, 0.75, smoke(b, float2(0.05, 0.16), 3.0)), dark);
    [unroll] for (int n = 0; n < 12; n++) { float beat = t * 0.55 + n * 0.083, id = floor(beat), go = frac(beat) * 2.0; float3 q = rnd(n + id * 9, 6); float2 way = turned(float2(0, -1), (n < 8 ? 0.85 : -0.25) - 0.5 * q.x), from = n < 8 ? float2(1.62, 0.80) : float2(0.55, 0.95), e = b * float2(1.78, 1) - from - way * go; // tracer fire out of the city
        float along = dot(e, way), side = abs(way.x * e.y - way.y * e.x), len = 0.12; c += float3(1.0, 0.56, 0.28) * smoothstep(0.0032, 0, side) * smoothstep(-len, 0, along) * step(along, 0) * 1.3 + float3(1.0, 0.36, 0.20) * exp(-length(float2(side, max(abs(along + len * 0.4) - len * 0.4, 0))) * 90) * 0.40; }
    float4 a = hero(h); float red = smoothstep(0.12, 0.42, a.r - a.g) * smoothstep(0.40, 0.55, h.y); a.rgb += a.rgb * red * (0.12 + 0.95 * wave(h.y * 7 + h.x * 2 + t * 1.2)); a.rgb += float3(1.0, 0.38, 0.32) * rim(h, a.a, float2(0.014, 0.006)) * smoothstep(0.62, 0.75, h.x) * 0.55 * warm; a.rgb += float3(0.62, 0.66, 1.0) * rim(h, a.a, float2(-0.010, -0.012)) * 0.22;
    return done(a.rgb + (1 - a.a) * c);
}
float4 psP6(FO i) : SV_Target // Diablo IV: her eyes burn and the light runs out through the horns
{
    View v = look(float2(0.645, 0.38), float2(0.024, 0.012), -0.09); float2 b = layer(v, i.uv, 0), h = layer(v, i.uv, 0.75); float t = T.x;
    float2 d = (b - float2(0.645, 0.62)) * float2(1.5, 1); float r = length(d), s = smoke(b, float2(0.02, 0.17), 2.6); float3 c = back(b); c = c * (0.40 + 1.7 * s) + float3(0.95, 0.10, 0.03) * exp(-r * 2.0) * smoothstep(0.32, 0.80, s) * 0.62; c.g += c.r * smoothstep(0.55, 0.80, s) * 0.10;
    float2 y = b * float2(1.78, 1); y.x += 0.05 * (fbm(float2(y.x * 3, y.y * 3 + t * 0.9)) - 0.47) * 4 * saturate(1.1 - b.y); float fire = fbm(float2(y.x * 5.2, y.y * 2.3 + t * 1.05) + swirl(y * 3 + float2(0, t * 0.8)) * 0.35); fire = saturate((fire - 0.30 - (0.80 - b.y) * 0.62) * 3.4) * smoothstep(0.26, 0.48, i.uv.x); // flames behind her
    c += float3(1.0, 0.16, 0.03) * smoothstep(0.0, 0.5, fire) * 0.75 + float3(0.30, 0.42, 0.06) * smoothstep(0.35, 1.0, fire);
    float4 a = hero(h); float2 e = (h - float2(0.645, 0.343)) * float2(1.78, 1); float q = length(e), red = smoothstep(0.12, 0.45, a.r - a.g) * smoothstep(0.22, 0.34, h.x); a.rgb += a.rgb * red * (0.06 + 0.95 * wave(q * 4.6 - t * 1.25)); float glow = 0.66 + 0.22 * sin(t * 1.5) + 0.12 * sin(t * 2.7 + 1);
    [unroll] for (int k = 0; k < 2; k++) { float2 z = (h - float2(k ? 0.690 : 0.601, 0.343)) * float2(1.78, 1); float y = length(z); a.rgb += (float3(1.0, 0.72, 0.50) * exp(-y * 190) + float3(1.0, 0.14, 0.05) * (exp(-y * 58) * 0.70 + exp(-length(z * float2(0.35, 1.6)) * 46) * 0.26)) * glow; }
    return done(a.rgb + (1 - a.a) * c);
}
float4 psP7(FO i) : SV_Target // Halo Infinite: blue light in the haze behind them, and over the armour
{
    View v = look(float2(0.58, 0.44), float2(-0.032, 0.004), -0.08); float2 b = layer(v, i.uv, 0), h = layer(v, i.uv, 0.75); float t = T.x;
    float2 d = (b - float2(0.565, 0.16)) * float2(1.5, 1); float r = length(d), s = smoke(b, float2(0.08, 0.05), 2.3); float3 c = back(b); c *= c * float3(0.9, 1.0, 1.25) + float3(0.16, 0.20, 0.30); c *= lerp(0.45, 1, smoothstep(0.0, 0.5, i.uv.x));
    c += float3(0.26, 0.56, 1.0) * exp(-r * 1.9) * smoothstep(0.22, 0.80, s) * (0.95 + 0.10 * sin(t * 1.3)); float2 y = (b - float2(0.565, -0.30)) * float2(1.78, 1); float beam = y.x / y.y; beam = smoothstep(0.42, 0.85, noise(float2(beam * 7 + t * 0.16, 1.5))) * 0.7 + smoothstep(0.5, 0.9, noise(float2(beam * 15 - t * 0.22, 7.5))) * 0.4; c += float3(0.42, 0.68, 1.0) * beam * smoothstep(0.95, 0.10, b.y) * smoothstep(0.1, 0.4, i.uv.x) * (0.16 + 0.30 * s); // light from above, and a wall of hard light that wakes in waves
    float2 g = (b - float2(0.565, 0.30)) * float2(1.78, 1) * 15; float at = length(g) / 15, cell = hexes(g); c += float3(0.30, 0.78, 1.0) * (smoothstep(0.045, 0.0, cell) * 0.55 + 0.07) * pow(0.5 + 0.5 * cos(at * 6 - t * 1.5), 5) * smoothstep(0.95, 0.15, at) * 0.75;
    float4 a = hero(h); float l = lum(a.rgb), hi = max(a.r, max(a.g, a.b)), sat = hi - min(a.r, min(a.g, a.b)); a.rgb *= lerp(float3(0.62, 0.68, 0.82), 1, smoothstep(0.15, 0.75, l)); a.rgb *= lerp(0.55, 1, smoothstep(0.12, 0.45, i.uv.x));
    a.rgb += (a.rgb * 0.75 + 0.03) * a.a * wave((h.x + h.y * 0.30) * 3.6 - t * 1.15) * smoothstep(0.10, 0.55, l); a.rgb += a.rgb * smoothstep(0.30, 0.55, sat) * smoothstep(0.35, 0.29, h.y) * wave(h.x * 9 - t * 1.6) * 0.9;
    a.rgb += float3(0.40, 0.68, 1.0) * rim(h, a.a, float2(0.0, -0.016)) * smoothstep(0.75, 0.45, h.y) * (0.35 + 0.45 * smoothstep(0.35, 0.7, s)); return done(a.rgb + (1 - a.a) * c);
}
float4 psP8(FO i) : SV_Target // God of War Ragnarok: northern lights over the snow
{
    View v = look(float2(0.64, 0.46), float2(0.034, -0.010), -0.09); float2 b = layer(v, i.uv, 0), h = layer(v, i.uv, 0.75); float t = T.x; float3 c = back(b); float l = lum(c), s = smoke(b, float2(0.09, 0.0), 2.2);
    c = c * c * float3(0.62, 0.80, 1.05) * 0.85; c *= lerp(0.45, 1, smoothstep(0.0, 0.55, i.uv.x)); c *= 1 + (s - 0.47) * 0.9;
    float2 q = float2(b.x * 2.6 + 0.35 * (fbm(float2(b.x * 2.2 + t * 0.05, 3)) - 0.5) * 4, b.y); float fold = fbm(float2(q.x * 1.6 - t * 0.09, 1 + t * 0.03)), rays = noise(float2(q.x * 22 + fold * 14 - t * 0.5, b.y * 1.2)), foot = 0.30 + 0.22 * (fold - 0.47) * 2;
    float veil = smoothstep(0.38, 0.72, fold + 0.10 * rays) * smoothstep(foot + 0.05, foot - 0.10, b.y) * smoothstep(-0.25, 0.12, b.y) * (0.65 + 0.5 * rays); float3 tint = lerp(float3(0.20, 1.0, 0.62), float3(0.36, 0.42, 1.0), smoothstep(0.26, 0.0, b.y)); c += tint * veil * 0.62 * smoothstep(0.10, 0.45, i.uv.x);
    c += float3(0.16, 0.62, 0.52) * exp(-length((b - float2(0.66, 0.18)) * float2(1.2, 1)) * 2.4) * 0.30; c += float3(0.86, 0.94, 1.0) * motes(b, float2(0.05, 0.06), 0.28) * 0.60; c += float3(1.0, 0.42, 0.12) * win(b, float2(0.34, 0.81), float2(0.06, 0.10)) * (0.20 + 0.08 * sin(t * 2.1));
    h.x += 0.0045 * sin(h.y * 20 - t * 2.2) * win(h, float2(0.445, 0.72), float2(0.070, 0.28)) * smoothstep(0.50, 0.43, h.x); float4 a = hero(h); a.rgb *= lerp(float3(0.70, 0.80, 0.92), 1, smoothstep(0.25, 0.8, lum(a.rgb)));
    a.rgb += float3(0.28, 0.95, 0.78) * rim(h, a.a, float2(0.004, -0.016)) * smoothstep(0.85, 0.35, h.y) * (0.26 + 0.55 * wave(h.x * 7 - t * 1.1)); return done(a.rgb + (1 - a.a) * c);
}
float4 psP9(FO i) : SV_Target // Zelda: Tears of the Kingdom: the last sun over a sea of clouds
{
    View v = look(float2(0.76, 0.44), float2(-0.034, 0.012), -0.09); float2 b = layer(v, i.uv, 0), h = layer(v, i.uv, 0.75); float t = T.x; float2 d = (b - float2(0.50, 0.30)) * float2(1.78, 1); float r = length(d), sky = T1.SampleLevel(Lin, b, 0).r;
    float3 c = clouds(b, normalize(d + 0.0001) * float2(0.56, 1) * 0.030 * exp(-r) + swirl(b * 4 + t * 0.04) * 0.030 + float2(0.045, -0.004), 0.16); float l = lum(c), sun = exp(-r * 1.35);
    float3 dusk = lerp(float3(0.04, 0.40, 0.50), float3(0.95, 0.80, 0.58), smoothstep(0.55, 1.0, sun)) * (0.10 + 0.95 * l * l); c = lerp(c * c * float3(0.75, 0.92, 1.0), dusk, smoothstep(0.95, 0.45, b.x) * 0.9 + 0.08); c *= 1 + (smoke(b, float2(0.10, 0), 2.2) - 0.47) * 1.0; c *= lerp(0.42, 1, smoothstep(0.0, 0.5, i.uv.x));
    c += float3(1.0, 0.82, 0.55) * exp(-r * 5.0) * (0.22 + 0.04 * sin(t * 1.2)); float2 y = b * float2(1.78, 1); [unroll] for (int n = 0; n < 3; n++) { float3 q = rnd(n, 12); float head = frac(t * 0.17 + n * 0.37) * 3.4 - 0.3, tail = head - y.x, path = 0.20 + 0.19 * n + 0.030 * sin(y.x * 4.2 + n * 2.0) + 0.014 * sin(y.x * 9.0 + n), on = smoothstep(0, 0.10, tail) * smoothstep(0.75, 0.15, tail); c += float3(0.86, 1.0, 0.92) * smoothstep(0.0030, 0.0004, abs(y.y - path)) * on * 0.42; } // the wind, and leaves in it
    float4 f = leaves(y, 30, 9, float2(0.17, 0.045), 0.0150, 0.10, 0.42, float3(0.52, 0.80, 0.26), float3(0.96, 0.78, 0.26)); c = lerp(c, f.rgb, f.a * 0.95);
    h.y += 0.0065 * sin(h.x * 44 - t * 3.0) * win(h, float2(0.850, 0.355), float2(0.075, 0.085)) * smoothstep(0.785, 0.84, h.x); float4 a = hero(h); a.rgb *= lerp(float3(0.62, 0.70, 0.86), float3(1.06, 1.0, 0.86), smoothstep(0.15, 0.7, lum(a.rgb))); a.rgb += a.rgb * float3(1.0, 0.82, 0.45) * wave((h.x * 0.9 - h.y * 0.4) * 5 - t * 1.0) * smoothstep(0.30, 0.75, lum(a.rgb)) * 0.45;
    a.rgb += float3(1.0, 0.72, 0.34) * rim(h, a.a, float2(-0.012, -0.010)) * 0.75; c = a.rgb + (1 - a.a) * c; f = leaves(h * float2(1.78, 1), 6, 27, float2(0.27, 0.075), 0.0290, 0.24, 0.42, float3(0.46, 0.72, 0.24), float3(0.92, 0.74, 0.26)); return done(lerp(c, f.rgb, f.a * 0.80 * smoothstep(0.25, 0.50, i.uv.x)));
}
float4 psP10(FO i) : SV_Target // Sonic Frontiers: sparks run along the rail, blue energy around him
{
    View v = look(float2(0.66, 0.44), float2(0.032, 0.012), -0.09); float2 b = layer(v, i.uv, 0), h = layer(v, i.uv, 0.75); float t = T.x; float2 way = normalize(float2(-0.075, -0.085)); float hot = win(b, float2(0.19, 0.62), float2(0.20, 0.34));
    float pa = frac(t * 0.55), pb = frac(pa + 0.5); float3 c0 = back(b), c1 = lerp(back(b - way * 0.10 * (pa - 0.5)), back(b - way * 0.10 * (pb - 0.5)), abs(pa - 0.5) * 2), c = lerp(c0, c1, hot); float l = lum(c);
    c = c * c * float3(0.80, 0.95, 1.05); c *= 1 + (smoke(b, float2(0.10, 0.04), 2.0) - 0.47) * 0.9; c *= lerp(0.40, 1, smoothstep(0.0, 0.55, i.uv.x)); c += float3(1.0, 0.55, 0.30) * hot * smoothstep(0.55, 0.95, l) * 0.55 * (0.8 + 0.3 * wave(dot(b, way) * 30 - t * 3));
    float2 d = (h - float2(0.64, 0.45)) * float2(1.78, 1); float glow = T2.SampleLevel(Lin, h, 5).a * 0.6 + around_(h) * 0.4, flame = smoke(h, float2(0.0, 0.30), 3.2); c += float3(0.10, 0.42, 1.0) * glow * (0.25 + 1.3 * smoothstep(0.30, 0.75, flame)) * 0.85;
    [unroll] for (int n = 0; n < 9; n++) { float3 q = rnd(n, 3); float z = 0.028 + 0.024 * q.z; float2 at = float2(frac(n * 0.1111 + 0.06 * q.x - t * 0.045 * (0.6 + z * 14)) * 2.1 - 0.16, 0.14 + 0.50 * q.y + 0.012 * sin(t * 1.4 + n)); float2 e = (b * float2(1.78, 1) - at) / z; if (dot(e, e) < 9) { float4 o = ring(e, t * 2.4 + n * 0.9); c += float3(1.0, 0.66, 0.12) * exp(-abs(length(e) - 1) * 3.2) * 0.16; c = lerp(c, o.rgb, o.a); } } float4 a = hero(h); a.rgb += float3(0.30, 0.70, 1.0) * rim(h, a.a, float2(0.004, -0.010)) * (0.22 + 0.75 * wave(atan2(d.y, d.x) * 1.0 - t * 1.6)); return done(a.rgb + (1 - a.a) * c);
}
