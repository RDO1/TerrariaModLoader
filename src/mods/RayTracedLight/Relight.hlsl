// Puts the light on the walls and blocks, and those on the sky and the far background.
sampler World : register(s0);  // the walls and blocks, without shadows
sampler Behind : register(s1); // everything the game drew before them
sampler Light : register(s2);  // the light of the rays
sampler Least : register(s3);  // one pixel per tile: the least light it gets, and in a the light it was drawn with
sampler Day : register(s4);    // one pixel per tile: the daylight of the normal game, and in a 1 for solid blocks and 0.5 for walls
sampler InView : register(s5); // one pixel: how much of the sun isn't covered by the background
sampler Sun : register(s6);    // how much of the sun gets there
float2 LightStart, LightEnd, LeastStart, LeastEnd; // the places in those pictures of the corners of the screen
float Brightness;

// From Sunlight.cs.
float3 InSun, InShade; // the color of daylight there
float3 Straight;       // the light of the sun itself, where hardly any daylight gets
float Outside;         // how bright daylight is under the open sky
float4 Beams;          // a: how strong they are
float Shadows;         // how dark the sky and the background get between them
float AroundSun;       // below 0, there are none right around the sun
float3 Bleeding;
float2 SunPlace;       // in the picture that this draws, 0 to 1
float2 Size, Screen;   // of that picture and of the screen, in pixels of the world
float Zoom;            // how many pixels of the screen one of the world gets
float SmoothFading;    // from the settings: 0 = off, 1 = only walls, 2 = blocks too
float InFront;         // 1 for the water in front, which is drawn on top of everything else

float Most(float3 color)
{
    return max(max(color.r, color.g), color.b);
}

float4 Relight(float2 uv : TEXCOORD0) : COLOR0
{
    // Next to a torch, the light is many times brighter than a screen can show. This brings
    // strong light closer to 1 without ever getting there.
    float2 place = lerp(LightStart, LightEnd, uv), tile = lerp(LeastStart, LeastEnd, uv);
    float3 light = tex2Dlod(Light, float4(place, 0, 0)).rgb * Brightness;
    float most = Most(light);
    light /= sqrt(1 + most * most);
    float torches = Most(light);

    // Down in a cave, the sun fades out together with the daylight of the normal game. The rays
    // can't see the top of a deep cave, so without this they would find the sun there as well.
    float4 day = tex2Dlod(Day, float4(tile, 0, 0));
    float open = sqrt(saturate(Most(day.rgb) / Outside));
    float sun = tex2Dlod(Sun, float4(place, 0, 0)).r * open;
    float3 color = lerp(InShade, InSun, sun);
    // Walls at the back only get brighter, as orange light would turn purple ones brown.
    color = lerp(color, dot(color, 1 / 3.0), saturate(day.a * 2));
    float3 daylight = max(day.rgb * color, Straight * sun);
    float4 least = tex2Dlod(Least, float4(tile, 0, 0));
    light = max(light, max(least.rgb, lerp(daylight, day.rgb, saturate(day.a * 2 - 1))));

    float4 world = tex2Dlod(World, float4(uv, 0, 0));
    float3 plain = world.rgb / least.a;
    world.rgb = plain * light;

    float inView = tex2Dlod(InView, float4(0.5, 0.5, 0, 0)).a;
    float2 toSun = (SunPlace - uv) * Size;
    if (Bleeding.r > 0)
    {
        // The edge of something is where there is nothing in the next few pixels toward the sun.
        float2 pixel = normalize(toSun) * 2 / Size;
        float edge = 0;
        for (int i = 1; i <= 7; i++) edge += (1 - tex2Dlod(World, float4(uv + pixel * i, 0, 0)).a) * (8 - i) / 28.0;
        float shining = tex2Dlod(Sun, float4(lerp(LightStart, LightEnd, uv + pixel * 5), 0, 0)).r;
        world.rgb += Bleeding * edge * shining * inView * (0.15 * world.a + plain);
    }

    // Some things are drawn brighter than the light around them, like ore and flames. If that
    // gets too bright, all 3 colors go down together, or it would turn into another color.
    world.rgb /= max(1, Most(world.rgb));
    float4 behind = tex2Dlod(Behind, float4(uv, 0, 0));
    behind.rgb *= 1 - Shadows * inView * (open - sun) * (1 - torches); // a torch takes away the shade around it
    float4 result = world + behind * (1 - world.a);

    // The beams are strongest close to the sun. The sky is in another picture behind this one,
    // so a tells how much of it can still be seen. Behind the water in front, they are drawn already.
    float far = length(toSun) / Screen.y;
    float beam = Beams.a * inView * sun * (0.3 + 1.2 * exp(-far * 1.6)) * saturate(far * 8 + AroundSun);
    result = lerp(result, float4(Beams.rgb, 1) * lerp(1, world.a, InFront), beam);

    // The screen has 256 steps from black to white. In the dark, light fades over only a few of them,
    // and each would show as a ring around the light. So where a color is in between two steps, some
    // pixels get one and some the other. This is a pattern of numbers from 0 to 1 that looks even.
    float pattern = frac(52.9829189 * frac(dot(floor(uv * Size * Zoom), float2(0.06711056, 0.00583715))));
    float needed = day.a > 0.75 ? 2 : 1; // blocks or anything else
    if (SmoothFading >= needed) result.rgb += (pattern - 0.5) / 255;
    return result;
}
