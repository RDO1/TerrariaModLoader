// Fades the picture on the loading screen, without blotches in the dark part.
sampler Picture : register(s0);
float Brightness; // from 0 to 1
float Frame;      // a number that is different on each frame

float4 SmoothFade(float4 color : COLOR0, float2 uv : TEXCOORD0, float2 pixel : VPOS) : COLOR0
{
    float3 exact = tex2D(Picture, uv).rgb * Brightness;

    // A screen has 256 steps from black to full brightness, and rounds to the closest one.
    // Add up to half a step more or less, different for each pixel. A color between two
    // steps then becomes a fine mix of both, instead of a large area in one of them.
    float mix = frac(52.9829189 * frac(dot(pixel + 5.588238 * Frame, float2(0.06711056, 0.00583715))));
    return float4(exact + (mix - 0.5) / 255, 1);
}
