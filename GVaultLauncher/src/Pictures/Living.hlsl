// Draws a flat picture as if it had depth, seen by a camera that floats in a slow circle.
// build.ps1 turns this into a program for the graphics card and puts it inside G-Port.exe.
sampler2D Picture : register(s0);
sampler2D Near : register(s1);   // white is near, black is far
float Time : register(c0);       // seconds, 0 to 120 and then again
float Movement : register(c1);   // 1 is normal
float Power : register(c2);      // 0 holds still, 1 is everything; it starts softly

static const float Turn = 6.2831853;

float4 main(float2 uv : TEXCOORD0) : COLOR
{
    float round = Time / 120, much = 0.013 * Movement * Power;
    // Always enlarged a little more than it moves, so the edges stay out of sight. Living.Zoom is the same number:
    // the plain picture is shown just as large, so nothing jumps when this takes over.
    float2 at = (uv - 0.5) / (1.02 + 0.03 * Movement) + 0.5;
    [branch] if (Power < 0.0001) return float4(tex2Dlod(Picture, float4(at, 0, 0)).rgb, 1); // holding still costs next to nothing
    // The camera's place: a slow oval, and in and out at another pace.
    float2 move = much * float2(sin(Turn * round * 6), 0.55 * cos(Turn * round * 6));
    move += (at - 0.5) * much * 1.6 * sin(Turn * round * 4);

    // Walk from the nearest layer back until the picture is there.
    float layer = 1, before = 1.0001, was = 1, hit = 0;
    float2 from = at - move * 0.4;
    [loop] for (int i = 0; i < 26; i++)
    {
        float d = tex2Dlod(Near, float4(at + move * (layer - 0.4), 0, 0)).r;
        if (hit < 0.5 && d >= layer)
        {
            float gap = before - was, over = d - layer;
            from = at + move * (lerp(before, layer, saturate(gap / max(gap + over, 0.0001))) - 0.4);
            hit = 1;
        }
        before = layer;
        was = min(d, layer);
        layer -= 0.04;
    }
    return float4(tex2Dlod(Picture, float4(from, 0, 0)).rgb, 1);
}
