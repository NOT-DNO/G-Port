// Still water: what stands at the shore, seen upside down in slow ripples. The further down, the softer and darker it gets.
// build.ps1 turns this into a program for the graphics card and puts it inside G-Port.exe.
sampler2D Above : register(s0);  // the strip above the shore, as large as the water
float Time : register(c0);       // 0 to 1 and then again; every wave comes round a whole number of times, so nothing jumps
float Wide : register(c1);       // the size of the water on the page
float High : register(c2);
float Swing : register(c3);      // how far a ripple pushes what is seen in it, to the side
float Strong : register(c4);

float4 main(float2 uv : TEXCOORD0) : COLOR
{
    float x = uv.x * Wide, down = uv.y * High, t = Time * 6.2831853, much = saturate(down / 170);
    float side = 0.50 * sin(down * 0.082 + 1.9 * sin(x * 0.0040 + t) - 3 * t)
               + 0.32 * sin(down * 0.139 + 1.7 * sin(x * 0.0071 - t + 1.3) - 4 * t)
               + 0.24 * sin(down * 0.037 + x * 0.0053 + 2 * t);
    float lift = 0.5 * sin(down * 0.098 + 1.6 * sin(x * 0.0052 - t + 4.0) - 2 * t);
    float2 at = float2(x + side * Swing * (0.10 + 0.50 * much), High - 1 - down - lift * 18 * much);
    float2 apart = float2(0.7 + down * 0.013, 0.6 + down * 0.026);

    float4 sum = 0;
    [unroll] for (int i = -3; i <= 3; i++)
        [unroll] for (int j = -1; j <= 1; j++)
            sum += tex2D(Above, saturate((at + float2(j, i) * apart) / float2(Wide, High)));

    float light = Strong * pow(saturate(1 - uv.y), 1.25) * (1 + 0.07 * sin(down * 0.11 + 2 * sin(x * 0.0030 + t) - 5 * t));
    return sum / 21 * min(light, 1);
}
