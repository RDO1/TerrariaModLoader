// The light of a low sun on the edges of plants, the same as in the normal game.
// PlantSunlight.cs explains what it is for.

sampler Picture : register(s0);
sampler Uncovered : register(s1); // one pixel, its alpha says how much of the sun is uncovered

float3 Across, Down; // from a place in the world to a place on screen
float2 Size;         // of the picture
float3 Sun;          // x and y: where it is, z: how strong its light is now
float3 SunColor;

struct Corner
{
    float4 screen : POSITION0;
    float4 color : COLOR0;
    float2 uv : TEXCOORD0;
    float3 middle : TEXCOORD1; // the point the plant turns around. z is 0 for a glow, which gets no sun
    float4 sides : TEXCOORD2;  // left, top, right and bottom in the picture. Very far away if the plant ends there
    float2 place : TEXCOORD3;
};

Corner PlantSunlightCorner(float2 position : POSITION0, float4 color : COLOR0, float2 uv : TEXCOORD0,
    float3 middle : TEXCOORD1, float4 sides : TEXCOORD2)
{
    Corner corner;
    float3 place = float3(position, 1);
    corner.screen = float4(dot(place, Across), dot(place, Down), 0, 1);
    corner.color = color;
    corner.uv = uv;
    corner.middle = middle;
    corner.sides = sides;
    corner.place = position;
    return corner;
}

float4 PlantSunlight(Corner corner) : COLOR0
{
    float4 color = tex2D(Picture, corner.uv);

    // The outline: pixels with a see-through one next to them, two apart
    // because the game's pictures are drawn at double size.
    float2 next = 2 / Size;
    float around = min(tex2D(Picture, corner.uv - float2(0, next.y)).a, tex2D(Picture, corner.uv + float2(0, next.y)).a);
    around = min(around, tex2D(Picture, corner.uv - float2(next.x, 0)).a);
    around = min(around, tex2D(Picture, corner.uv + float2(next.x, 0)).a);
    float outline = 1 - around;

    // The side that faces the sun.
    float2 toSun = Sun.xy - corner.place;
    float distance = length(toSun);
    float facing = saturate((dot(normalize(corner.place - corner.middle.xy), toSun / distance) - 0.3) * 3);

    // Weaker very close to the sun and far away from it.
    float reach = distance < 2400 ? saturate(distance * 0.05) * (1 - distance / 2400) : 0;

    // Fades out towards the sides where the plant goes on in another piece.
    float2 pixel = floor(corner.uv * Size) + 0.5;
    float2 inside = min(pixel - corner.sides.xy, corner.sides.zw - pixel);
    float fade = floor(min(min(inside.x, inside.y), 100)) * 0.25 * corner.middle.z;

    float light = (outline * 2 + facing) * tex2D(Uncovered, 0.5).a * Sun.z * reach * reach * fade;
    return (color + float4(SunColor, 1) * color.a * light) * corner.color;
}
