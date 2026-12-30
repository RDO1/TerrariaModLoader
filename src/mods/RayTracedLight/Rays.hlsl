// Follows rays from a grid of points, to find out how much light arrives there. TracedLight.cs
// runs these 5 programs one after the other: Bounce, Sun, Rays (once for each level), Average and Edges.
//
// Following hundreds of rays from every point would take far too long. But close by, a
// few directions are enough, and far away it matters less where exactly a ray starts.
// So this works in levels (the method is called "radiance cascades"):
//
//     level 0:  many points,          4 directions, very short rays
//     level 1:  a quarter as many,   16 directions, rays 4 times as long
//     level 2:  a quarter of that,   64 directions, and so on
//
// Each level starts where the one below it ends. This runs for the farthest level
// first. A ray that isn't stopped by a block takes over the light that arrives at its
// end from the level above.
//
// The picture of a level has a block of pixels for each direction, and in each block
// one pixel for every point.
sampler Tiles : register(s0);   // one pixel per tile, different for each program
sampler Colors : register(s1);  // one pixel per tile: the part of the light that bounces off
sampler Above : register(s1);   // the picture of the level above this one
sampler SunNow : register(s1);  // what Sun has found
sampler Roof : register(s1);    // for Sun: the same as Tiles, but blended between the tiles
sampler Light : register(s2);   // the finished picture of the last time
sampler Coarse : register(s2);  // for Edges: what Sun has found
sampler Day : register(s3);     // one pixel per tile: the daylight of the normal game

float2 TilesSize, KnownSize;    // of the picture, and the part of it that is used
float2 PartStart, PartSize;     // the pixels to work on now
float2 GridStart;               // where the points start, in tiles
float Spacing;                  // between points, in tiles


// Bounce gets the tiles ready for the rays. Every tile gives off its own light, and a part of
// the light that reached it in the last picture. Light bounces on a little further
// with every new picture that way, until it has gone all the way around a corner.
//
// Daylight outshines torches: in the sun, nothing is left of their light. In the shade,
// for example under a tree, a part of it is, and in the dark all of it.
//
// Tiles: its own light (or below 0 the room around it, see Room.cs), and in a how much light is lost in it
float2 LightStart, LightEnd;   // the place in the picture of the light of the first tile and the last one
float2 LightUsed;              // the part of that picture that is used
float2 DayStart, DayEnd;       // the same in the picture of the daylight
float HidesTorches;            // how much of a torch's light daylight hides in the shade, 1 when there is no sun

float4 Bounce(float2 uv : TEXCOORD0) : COLOR0
{
    float4 glow = tex2Dlod(Tiles, float4(uv, 0, 0));
    float2 place = lerp(LightStart, LightEnd, uv);
    float2 inside = step(0, place) * step(place, LightUsed);
    float4 arrived = lerp(float4(0, 0, 0, 1), tex2Dlod(Light, float4(place, 0, 0)), inside.x * inside.y); // in a, the sun
    float3 day = tex2Dlod(Day, float4(lerp(DayStart, DayEnd, uv), 0, 0)).rgb;
    float left = saturate(1 - max(max(day.r, day.g), day.b) * lerp(HidesTorches, 1, arrived.a));
    float3 light = glow.rgb * left + tex2Dlod(Colors, float4(uv, 0, 0)).rgb * arrived.rgb;
    return glow.r < 0 ? glow : float4(light, glow.a);
}


// A ray on its way from tile to tile.
struct Ray
{
    float2 tile, step;   // the tile it is in, and which way the next ones are
    float2 across, next; // the length of ray for one tile sideways and down, and where it gets to the next one
    float at, end;       // how far it is, and where it ends
};

Ray StartRay(float2 start, float2 direction, float length)
{
    Ray ray;
    ray.tile = floor(start);
    ray.step = direction >= 0 ? 1 : -1;
    ray.across = 1 / (abs(direction) + 0.000001);
    ray.next = (direction >= 0 ? ray.tile + 1 - start : start - ray.tile) * ray.across;
    float2 edge = (direction >= 0 ? KnownSize - start : start) * ray.across; // of what is known
    ray.at = 0;
    ray.end = min(length, max(0, min(edge.x, edge.y)));
    return ray;
}

// How far along the ray it gets out of the tiles that are the same as this one, sideways and down.
// room: how many there are, see Room.cs.
float2 WayOut(Ray ray, float room)
{
    return ray.next + (room - 1) * ray.across;
}

// How many times a ray gets to a next tile on its way, sideways or down.
float Passed(float next, float across, float to)
{
    return max(0, floor((to - next) / across) + 1);
}

// Goes on to the first tile that can be different.
Ray NextTile(Ray ray, float room)
{
    float2 leave = WayOut(ray, room);
    float2 tiles = leave.x < leave.y ? float2(room, Passed(ray.next.y, ray.across.y, ray.at)) : float2(Passed(ray.next.x, ray.across.x, ray.at), room);
    ray.tile += ray.step * tiles;
    ray.next += ray.across * tiles;
    return ray;
}


// Sun finds out how much of the sun reaches each point of the light.
//
// Tiles: how much of the sun a tile stops, in g the room around it, in b 0 for ground and everything
// below it, and in a the outermost layer of the ground, which throws no shadow
float2 SunPlace; // in tiles

// Follows one ray to the sun, which is this far away. Returns the part of the sun that gets through.
float FollowSun(float2 start, float2 direction, float far)
{
    Ray ray = StartRay(start, direction, far);
    float lost = 0, outside = 0;
    float ground = 0, layer = 0; // how much ground there is above the start, and of its outermost layer
    [loop] for (int i = 0; i < 200; i++)
    {
        float4 found = tex2Dlod(Tiles, float4((ray.tile + 0.5) / TilesSize, 0, 0));
        float here = max(found.r, found.a);
        float2 leave = WayOut(ray, found.g);
        float to = min(min(leave.x, leave.y), ray.end);
        [branch] if (here == 0) outside = 1;
        else
        {
            // Above 0 inside of a block, where the ray gets into this tile and where it leaves it.
            float first = here - 0.5, last = first, stops = 4;

            // 250 to 255 is ground. Even a thin piece of it stops the sun, so the edge of its shadow is sharp.
            float shape = 255 - here * 255;
            if (shape < 5.5) stops = 12;

            // 250 to 254 are slopes and half blocks: solid on one side of a line through the middle.
            if (shape > 0.5 && shape < 5.5)
            {
                float2 solid = shape < 1.5 ? float2(0, 1) : shape < 2.5 ? float2(-1, 1) : shape < 3.5 ? float2(1, 1)
                    : shape < 4.5 ? float2(-1, -1) : float2(1, -1);
                first = dot(start + direction * ray.at - ray.tile - 0.5, solid);
                last = dot(start + direction * to - ray.tile - 0.5, solid);
                here = saturate(max(first, last) / (abs(first - last) + 0.00001)); // the part of the way that is solid
                stops *= 2; // it's only half as thick, but should stop as much
            }

            // 238 to 249 are pieces of a cactus, see CactusShape in Shade.cs.
            if (shape > 5.5 && shape < 17.5)
            {
                float piece = floor(shape - 5.5), side = floor(piece / 4);
                float2 low = float2(side < 0.5 ? 2 : side < 1.5 ? 0 : 8, max(0, (piece - side * 4) * 4 - 2)) / 16;
                float2 high = float2(side < 0.5 ? 14 : side < 1.5 ? 8 : 16, 16) / 16;
                float2 a = start + direction * ray.at - ray.tile, go = direction * (to - ray.at);
                go = abs(go) < 0.00001 ? 0.00001 : go;
                float2 in1 = (low - a) / go, in2 = (high - a) / go;
                float2 from = min(in1, in2), until = max(in1, in2);
                here = saturate(min(min(until.x, until.y), 1) - max(max(from.x, from.y), 0)); // the part of the way that is in it
                stops = 1;
                first = last = -1;
            }

            // The sun shines around things that are close to it, so those throw less of a shadow.
            float way = (to - ray.at) * saturate((far - ray.at) / 8);
            outside = first < -0.001 ? 1 : outside;
            if (outside > 0.5) lost += way * (found.a > 0 ? found.r * 4 : here * stops);
            else if (found.a > 0) layer += way * here;
            else ground += way * here;
            outside = last < -0.001 ? 1 : outside;
        }
        ray.at = to;
        if (ray.at >= ray.end || lost + ground > 5.6) break;
        ray = NextTile(ray, found.g);
    }

    // A point inside the ground still gets some sun. Without that, the edge of a shadow would show
    // around every block. All of the sun gets one tile deep, or through all of the outermost layer.
    if (layer > 0) ground = max(ground - saturate(1 - layer), 0);
    return exp(-lost - 0.8 * ground);
}

// How much of the sun gets to a place. between: 1 follows all 8 rays, 2 only every 2nd one, which is faster.
float SunAt(float2 start, float between)
{
    // Things as high as the sun, or higher, get their light from the side.
    float2 toSun = SunPlace - start;
    toSun.y = min(toSun.y, -4);
    float far = length(toSun);
    toSun /= far;

    // The sun isn't a point, so far away from what throws it, the edge of a shadow is softer. With
    // more space between the rays, you would see that it is made of steps.
    float light = 0;
    for (float i = between / 2 - 0.5; i < 8; i += between)
    {
        float through = FollowSun(start, toSun + float2(-toSun.y, toSun.x) * (i - 3.5) * 0.006, far);

        // When you are in a cave, the place of the sun can be in there too, or in the ground. Each
        // ray looks at another spot of the sun, so the light fades out while you walk in.
        float2 spot = SunPlace + float2(i, i * 3 % 8) * 0.6 - 2.1;
        light += through * tex2Dlod(Roof, float4(spot / TilesSize, 0, 0)).b;
    }
    return light / 8 * between;
}

float4 Sun(float2 uv : TEXCOORD0) : COLOR0
{
    return SunAt(GridStart + (floor(PartStart + uv * PartSize) - 0.5) * Spacing, 2);
}

// Edges makes a finer picture of the sun, with a pixel for each pixel of the world. With only the points
// that Sun has looked at, the edge of a shadow would be a blurry staircase. Where the 4 points around a
// pixel are about the same, it blends those. Only at an edge, it follows the rays again, for that pixel.
float2 CoarseSize; // of the picture that Sun has made, in pixels
float Finer;       // how many pixels go in one of those, across and down

float4 Edges(float2 uv : TEXCOORD0) : COLOR0
{
    float2 pixel = (floor(PartStart + uv * PartSize) + 0.5) / Finer, corner = floor(pixel - 0.5) + 0.5;
    float a = tex2Dlod(Coarse, float4(corner / CoarseSize, 0, 0)).r;
    float b = tex2Dlod(Coarse, float4((corner + float2(1, 0)) / CoarseSize, 0, 0)).r;
    float c = tex2Dlod(Coarse, float4((corner + float2(0, 1)) / CoarseSize, 0, 0)).r;
    float d = tex2Dlod(Coarse, float4((corner + 1) / CoarseSize, 0, 0)).r;
    float2 part = pixel - corner;
    float light = lerp(lerp(a, b, part.x), lerp(c, d, part.x), part.y);
    float difference = max(max(a, b), max(c, d)) - min(min(a, b), min(c, d));
    [branch] if (difference > 0.25) light = SunAt(GridStart + (pixel - 1) * Spacing, 1);
    return light;
}


// Rays works out one level, or a part of it.
//
// Tiles: what Bounce has made
float2 Points, AbovePoints; // how many there are, across and down
float2 AboveSize;           // of the picture, in pixels
float Side;                 // how many blocks of directions are in a row
float RayStart, RayEnd;     // how far from the point, in tiles
float Farthest;             // 1 for the last level
float Lengths;              // how many different lengths the rays of a level have, from level 3 on

// Follows one ray. Returns the light it finds, and in a the part of the light that would get
// through from beyond its end.
float4 Follow(float2 start, float2 direction, float length)
{
    Ray ray = StartRay(start, direction, length);
    float3 light = 0;
    float left = 1;
    [loop] for (int i = 0; i < 160; i++)
    {
        float4 here = tex2Dlod(Tiles, float4((ray.tile + 0.5) / TilesSize, 0, 0));
        float room = max(-here.r, 1);
        float2 leave = WayOut(ray, room);
        float to = min(min(leave.x, leave.y), ray.end);
        float through = exp(-here.a * (to - ray.at));
        light += left * max(here.rgb, 0) * (1 - through);
        left *= through;
        ray.at = to;
        if (ray.at >= ray.end || left < 0.004) break;
        ray = NextTile(ray, room);
    }
    return float4(light, left);
}

// The light at a point of the level above. It has 4 narrower directions for each one here.
float3 Beyond(float direction, float2 place)
{
    float first = direction * 4, side = Side * 2;
    float row = floor(first / side);
    float2 pixel = float2(first - row * side, row) * AbovePoints + place + 0.5;
    float3 light = 0;
    for (int i = 0; i < 4; i++) light += tex2Dlod(Above, float4((pixel + float2(i * AbovePoints.x, 0)) / AboveSize, 0, 0)).rgb;
    return light / 4;
}

// How much later than usual the ray in this direction ends, from -1 to 1, see Rays.
float Later(float direction)
{
    return (direction * 3 % Lengths + 0.5) / Lengths * 2 - 1;
}

float4 Rays(float2 uv : TEXCOORD0) : COLOR0
{
    float2 pixel = floor(PartStart + uv * PartSize);
    float2 block = floor(pixel / Points);
    float2 place = pixel - block * Points;
    float direction = block.y * Side + block.x;
    float angle = (direction + 0.5) * 6.2831853 / (Side * Side);
    float2 way = float2(cos(angle), sin(angle));
    float from = RayStart;

    // From level 4 on, start where the rays of the level below end. That has 1 ray for each 4 of these.
    if (Side > 16) from += Later(floor(direction / 4)) * Spacing;
    float2 start = GridStart + (place - 0.5) * Spacing + way * from;
    if (Farthest > 0.5) return float4(Follow(start, way, RayEnd - from).rgb, 1);

    // The level above has no point at this place, so go to the 4 around it. The closer
    // one is, the more it counts.
    float2 between = (place - 0.5) / 2 + 0.5;

    // From level 3 on, that would take the longest by far, so there, 1 ray does for all of them. It doesn't
    // end exactly at those 4 points, so a torch right there gets missed by some rays and found twice by others.
    // If all rays had the same length, you would see that as a ring around the torch. With different
    // lengths next to each other, it becomes a few rings that are too faint to see.
    if (Side > 8)
    {
        float4 ray = Follow(start, way, RayEnd + Later(direction) * Spacing * 2 - from);
        return float4(ray.rgb + ray.a * Beyond(direction, between), 1);
    }

    float2 corner = floor(between), part = between - corner;
    float3 light = 0;
    for (int i = 0; i < 4; i++)
    {
        float2 offset = float2(i == 1 || i == 3, i >= 2);
        float2 end = GridStart + (corner + offset - 0.5) * Spacing * 2 + way * RayEnd;
        float length = distance(start, end);
        float4 ray = Follow(start, (end - start) / length, length);
        float2 share = lerp(1 - part, part, offset);
        light += share.x * share.y * (ray.rgb + ray.a * Beyond(direction, corner + offset));
    }
    return float4(light, 1);
}


// Average makes the finished picture: the light at each point is the average of the 4 directions of
// level 0. The sun comes along in a.
//
// Tiles: here this is the picture of level 0
float4 Average(float2 uv : TEXCOORD0) : COLOR0
{
    float2 pixel = floor(uv * Points) + 0.5;
    float3 light = 0;
    for (int i = 0; i < 4; i++) light += tex2Dlod(Tiles, float4((pixel + float2(i % 2, i / 2) * Points) / TilesSize, 0, 0)).rgb;
    return float4(light / 4, tex2Dlod(SunNow, float4(pixel / AboveSize, 0, 0)).r);
}
