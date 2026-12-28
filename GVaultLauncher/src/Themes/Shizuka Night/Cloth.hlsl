sampler2D under : register(s0);
sampler2D full : register(s1); // the picture in its own size
float A : register(c0);
float B : register(c1);
float V : register(c2); // 0: a scarf, held at its right end. 1: hair, held at its top
float4 main(float2 uv : TEXCOORD) : COLOR
{
    float w = saturate((.86 - uv.x) / .86), h = uv.y * uv.y;
    float2 scarf = float2(.012 * sin(A + uv.x * 5) * w, (.052 * sin(A + uv.x * 6.5) + .02 * sin(B + uv.x * 11)) * w);
    float2 hair = float2((.020 * sin(A + uv.y * 3.4) + .008 * sin(B + uv.y * 6 + uv.x * 5)) * h, 0);
    float2 q = uv + lerp(scarf, hair, V);
    return tex2D(full, q) * step(0, q.x) * step(q.x, 1) * step(0, q.y) * step(q.y, 1);
}