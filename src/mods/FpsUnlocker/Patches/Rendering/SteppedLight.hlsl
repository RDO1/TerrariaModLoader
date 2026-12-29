// Cuts the light of each 16x16 square into the same steps as the game does.
// SteppedLight.cs explains what it is for.

sampler Picture : register(s0); // the blocks or the background
sampler Lights : register(s1);  // one pixel for each tile on screen

float2 Start;     // where on screen the tile of the first light starts
float4 Limits;    // light from which a square is cut in 4, in 9, and not anymore
float Brightness;

// Reads the exact middle of one pixel, with tex2Dlod, so that it doesn't matter
// how the game has set the graphics card to blend pixels. Dyes need that
// setting, so SteppedLight.cs leaves it alone.
float4 Light(float2 tile)
{
    return tex2Dlod(Lights, float4((tile + 0.5) / 512, 0, 0));
}

float4 Darker(float4 a, float4 b)
{
    return dot(a.rgb, 1) < dot(b.rgb, 1) ? a : b;
}

float4 SteppedLight(float4 color : COLOR0, float2 uv : TEXCOORD0, float2 pixel : VPOS) : COLOR0
{
    float2 place = (floor(pixel) + 0.5 - Start) / 16;
    float2 tile = floor(place);
    float2 inside = frac(place);

    // Only squares drawn in one of the colors from SteppedLight.Mark get the
    // light. The rest already has its own. Red, green and blue say how strongly
    // the block reflects each, in percent. An even alpha adds a glow, and an
    // alpha above 2 means that a potion lights the block up.
    float alpha = floor(color.a * 255 + 0.5);
    bool marked = alpha > 0 && alpha < 13 && min(color.r, min(color.g, color.b)) > 0.1;
    float glow = frac(alpha / 2) < 0.25 ? 0.39 : 0;
    float potion = marked ? floor((alpha - 1) / 2) : 0;

    // Each piece gets the light halfway between its own tile and a tile next to it.
    float4 own = Light(tile);
    own.rgb = max(own.rgb, Light(float2(potion, 511)).rgb);
    float4 next = own;
    float strength = max(own.r, max(own.g / 1.1, own.b / 1.2)) * 255;
    float brightest = max(own.r, max(own.g, own.b)) * 255;

    // 4 pieces: the darker one of the two tiles closest to that corner.
    float2 corner = inside < 0.5 ? -1 : 1;
    float4 four = Darker(Light(tile + float2(corner.x, 0)), Light(tile + float2(0, corner.y)));

    // 9 pieces of 4 and 8 pixels: the tile on that side. An alpha below a half
    // marks blocks, which are left out. SteppedLight.Alpha explains the numbers.
    float2 side = inside < 0.25 ? -1 : inside < 0.75 ? 0 : 1;
    float4 nine = Light(tile + side);
    if (nine.a < 0.5) nine = own;

    if (strength > Limits.x) next = four;
    if (strength > Limits.y && own.a > 0.5) next = nine;
    if (brightest >= Limits.z) next = own;

    if (marked) color = float4(saturate((own.rgb + next.rgb) / 2 * Brightness * color.rgb * 2.55 + glow), 1);
    if (marked && own.a > 0.1 && own.a < 0.9) color = 0; // a hidden tile
    return tex2D(Picture, uv) * color;
}
