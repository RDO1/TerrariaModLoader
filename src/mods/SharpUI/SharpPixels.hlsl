// Draws the pictures and the letters of the interface without blur.
sampler Picture : register(s0);
float2 Size; // of the picture, in pixels
float Text;  // 1 for letters, 0 for pictures

float4 SharpPixels(float4 color : COLOR0, float2 uv : TEXCOORD0) : COLOR0
{
    float2 place = uv * Size;

    // How many pixels of the picture fit in one pixel of the screen: 0.5 at 200%.
    float2 step = float2(length(float2(ddx(place.x), ddy(place.x))), length(float2(ddx(place.y), ddy(place.y))));

    if (Text > 0.5)
    {
        // Blended letters fade out over 1 pixel of the picture, which is 2 on the screen
        // at 200%. Make that 1 pixel on the screen: smooth, but not blurry.
        float4 letter = tex2Dlod(Picture, float4(uv, 0, 0));
        float cover = saturate((letter.a - 0.5) / min(max(step.x, step.y), 1) + 0.5);
        return letter / max(letter.a, 0.01) * cover * color;
    }

    // The pictures are made of 2x2 squares. When those are a whole number of pixels on
    // the screen, start each square exactly on a pixel, so they all come out the same.
    float2 square = 2 / step;
    float2 start = floor(place / 2) * 2;
    float2 inside = (floor((place - start) / step) + 0.5) * step;
    place = abs(square - floor(square + 0.5)) < 0.02 ? start + inside : place;

    // Every pixel becomes a sharp square. Only a pixel of the screen that lies across the
    // edge of two squares blends them, so that no line looks thicker than another one.
    float2 edge = floor(place + 0.5);
    float2 sharp = edge + clamp((place - edge) / min(step, 1), -0.5, 0.5);
    return tex2Dlod(Picture, float4(sharp / Size, 0, 0)) * color;
}
