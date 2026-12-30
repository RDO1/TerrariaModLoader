// Puts moving light on a finished picture of the walls or blocks. LightOnWorld.cs explains what it
// is for.
//
// The game has already drawn its light into the picture. So this makes each pixel as much brighter
// or darker as the light has changed since then.

// ---- Change: how much that is, for the 4 corners of each tile. So a tile gets 2x2 pixels ----

sampler Own : register(s0);   // what lights up by itself, one pixel per tile, see LightOnWorld.FindOwn
sampler Old : register(s4);   // the light in the last tick, one pixel per corner of a tile,
sampler New : register(s5);   // the light now,
sampler Drawn : register(s6); // and the light that is in the picture

float2 Tiles;                          // the size of the picture
float2 OldStart, NewStart, DrawnStart; // the tile in each of those where the picture starts
float Progress;                        // how far this frame is into the tick, 0 to 1
float Kind;                            // 2 for blocks, 1 for walls, 0 for the rest

// The game keeps its light column after column, so the pictures of it lie on their side.
float4 Read(sampler lights, float2 tile)
{
    return tex2Dlod(lights, float4((tile.yx + 0.5) / 512, 0, 0));
}

float4 Change(float2 uv : TEXCOORD0) : COLOR0
{
    float2 pixel = floor(uv * Tiles * 2), tile = floor(pixel / 2), corner = pixel - tile;
    float3 now = lerp(Read(Old, corner + OldStart), Read(New, corner + NewStart), Progress).rgb;
    float3 drawn = Read(Drawn, corner + DrawnStart).rgb;

    // Something that glows doesn't get brighter or darker, as long as the light is weaker than its own.
    float4 own = Read(Own, tile + NewStart);
    float shine = floor(own.a * 255 + 0.5), wall = shine >= 128;
    shine = 1 + (shine - wall * 128) / 100;
    if (Kind < 2)
    {
        own.rgb = Kind * wall;
        shine = 1;
    }
    now = min(max(now, own.rgb) * shine, 1);
    drawn = min(max(drawn, own.rgb) * shine, 1);

    // In the dark, a picture only has a few steps from black. Much brighter, those would show.
    return float4(min(now / max(drawn, 0.001), 4), 1);
}

// ---- Show: the picture with that change ----

sampler Picture : register(s0);
sampler Changes : register(s4);

float2 Part; // the picture can start in the middle of a tile
float2 Row;  // where its changes start
float2 Size; // of the picture with the changes

float4 Show(float4 color : COLOR0, float2 uv : TEXCOORD0) : COLOR0
{
    float4 pixel = tex2D(Picture, uv) * color;
    float2 tile = uv * Tiles + Part, inside = frac(tile);
    pixel.rgb *= tex2Dlod(Changes, float4(((tile - inside) * 2 + 0.5 + inside + Row) / Size, 0, 0)).rgb;
    return pixel;
}
