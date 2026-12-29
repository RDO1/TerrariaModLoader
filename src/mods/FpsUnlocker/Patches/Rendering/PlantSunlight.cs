// Plant sunlight: draws the light of a low sun on plants in one go.
//
// Around sunrise and sunset, the game lights up the side of each plant, vine and
// treetop that faces the sun. For that it draws them one at a time, and tells the
// graphics card about each one first. That takes about ten times as long as
// drawing them normally, on every frame.
//
// Here each corner of a plant carries what the light needs to know about it, so
// that all plants in a row with the same picture can be drawn together. The light
// itself is worked out the same way, by the shader in PlantSunlight.hlsl.
//
// The game also does this underground, where the sun can't be seen and nothing
// lights up. There the plants are drawn normally.

using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent.Drawing;
using Terraria.Graphics.Shaders;
using TerrariaModLoader;

namespace FpsUnlocker
{
    static class PlantSunlight
    {
        // The same as the input of PlantSunlightCorner in the shader.
        struct Corner
        {
            public Vector2 Position;
            public Color Color;
            public Vector2 Picture;
            public Vector3 Middle;
            public Vector4 Sides;

            public static readonly VertexDeclaration Layout = new VertexDeclaration(
                new VertexElement(0, VertexElementFormat.Vector2, VertexElementUsage.Position, 0),
                new VertexElement(8, VertexElementFormat.Color, VertexElementUsage.Color, 0),
                new VertexElement(12, VertexElementFormat.Vector2, VertexElementUsage.TextureCoordinate, 0),
                new VertexElement(20, VertexElementFormat.Vector3, VertexElementUsage.TextureCoordinate, 1),
                new VertexElement(32, VertexElementFormat.Vector4, VertexElementUsage.TextureCoordinate, 2));
        }

        const float FarAway = 100000f;

        static readonly FieldInfo Transform = AccessTools.Field(typeof(MiscShaderData), "_transformMatrix");
        static readonly FieldInfo SunColor = AccessTools.Field(typeof(MiscShaderData), "_uColor");

        static readonly List<Texture2D> pictures = new List<Texture2D>(); // one for each plant
        static Corner[] corners = new Corner[4096];                       // four for each plant
        static DynamicVertexBuffer buffer;
        static Effect shader;
        static Vector4 sun; // x and y: where it is, z: how strong its light is, w: the sides of this plant

        static bool Active
        {
            get { return FpsManager.Unlocked && Config.FastPlantSunlight; }
        }

        [HarmonyPatch(typeof(NextNatureRenderer), "DrawAfterAllObjects")]
        static class SkipUnderground
        {
            static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code)
            {
                return code.MethodReplacer(
                    AccessTools.PropertyGetter(typeof(HorizonHelper), "SunVisibilityEnabled"),
                    AccessTools.Method(typeof(SkipUnderground), "SunVisible"));
            }

            static bool SunVisible(HorizonHelper helper)
            {
                // The game doesn't draw the sun itself below this depth.
                bool underground = Main.screenPosition.Y / 16f >= Main.worldSurface + 2;
                return helper.SunVisibilityEnabled && !(underground && Active);
            }
        }

        // The game goes through the plants twice: once to work out their corners, and
        // once to draw each. This collects them the second time, and draws them at the end.
        [HarmonyPatch(typeof(NextNatureRenderer), "DrawWithLitNatureShader")]
        static class DrawTogether
        {
            static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code)
            {
                Type here = typeof(DrawTogether);
                return code
                    .MethodReplacer(AccessTools.Method(typeof(DrawData), "Draw", new[] { typeof(SpriteDrawBuffer) }), AccessTools.Method(here, "Draw"))
                    .MethodReplacer(AccessTools.Method(typeof(MiscShaderData), "UseShaderSpecificData"), AccessTools.Method(here, "UseShaderSpecificData"))
                    .MethodReplacer(AccessTools.Method(typeof(MiscShaderData), "Apply", new[] { typeof(DrawData?) }), AccessTools.Method(here, "Apply"))
                    .MethodReplacer(AccessTools.Method(typeof(SpriteDrawBuffer), "DrawSingle"), AccessTools.Method(here, "DrawSingle"))
                    .MethodReplacer(AccessTools.Method(typeof(SpriteDrawBuffer), "Unbind"), AccessTools.Method(here, "Unbind"));
            }

            static void Draw(ref DrawData plant, SpriteDrawBuffer game)
            {
                if (!Active) plant.Draw(game);
            }

            static MiscShaderData UseShaderSpecificData(MiscShaderData game, Vector4 data)
            {
                sun = data;
                return game.UseShaderSpecificData(data);
            }

            static void Apply(MiscShaderData game, DrawData? plant)
            {
                if (Active) Add(plant.Value);
                else game.Apply(plant);
            }

            static void DrawSingle(SpriteDrawBuffer game, int index)
            {
                if (!Active) game.DrawSingle(index);
            }

            static void Unbind(SpriteDrawBuffer game)
            {
                if (Active) DrawAll();
                else game.Unbind();
            }
        }

        static void Add(DrawData plant)
        {
            Texture2D picture = plant.texture;
            Rectangle source = plant.sourceRect ?? picture.Bounds;
            int first = pictures.Count * 4;
            pictures.Add(picture);
            if (corners.Length < first + 4) Array.Resize(ref corners, corners.Length * 2);

            // A glow has -1 here, and gets no sunlight.
            var sides = (SideFlags)(int)sun.W;
            bool glow = sun.W < 0f;
            var corner = new Corner { Color = plant.color, Middle = new Vector3(plant.position, glow ? 0f : 1f) };
            corner.Sides.X = (sides & SideFlags.Left) != 0 ? source.Left : -FarAway;
            corner.Sides.Y = (sides & SideFlags.Top) != 0 ? source.Top : -FarAway;
            corner.Sides.Z = (sides & SideFlags.Right) != 0 ? source.Right : FarAway;
            corner.Sides.W = (sides & SideFlags.Bottom) != 0 ? source.Bottom : FarAway;

            float left = (float)source.Left / picture.Width, right = (float)source.Right / picture.Width;
            float top = (float)source.Top / picture.Height, bottom = (float)source.Bottom / picture.Height;
            if ((plant.effect & SpriteEffects.FlipHorizontally) != 0) { float swap = left; left = right; right = swap; }
            if ((plant.effect & SpriteEffects.FlipVertically) != 0) { float swap = top; top = bottom; bottom = swap; }

            // Clockwise from the top left corner, turned around the middle.
            float sin = 0f, cos = 1f;
            if (plant.rotation != 0f)
            {
                sin = (float)Math.Sin(plant.rotation);
                cos = (float)Math.Cos(plant.rotation);
            }
            float x = -plant.origin.X * plant.scale.X, y = -plant.origin.Y * plant.scale.Y;
            float width = source.Width * plant.scale.X, height = source.Height * plant.scale.Y;
            SetCorner(first, ref corner, x, y, sin, cos, left, top);
            SetCorner(first + 1, ref corner, x + width, y, sin, cos, right, top);
            SetCorner(first + 2, ref corner, x + width, y + height, sin, cos, right, bottom);
            SetCorner(first + 3, ref corner, x, y + height, sin, cos, left, bottom);
        }

        static void SetCorner(int i, ref Corner corner, float x, float y, float sin, float cos, float pictureX, float pictureY)
        {
            corner.Position.X = corner.Middle.X + x * cos - y * sin;
            corner.Position.Y = corner.Middle.Y + x * sin + y * cos;
            corner.Picture.X = pictureX;
            corner.Picture.Y = pictureY;
            corners[i] = corner;
        }

        static void DrawAll()
        {
            GraphicsDevice card = Main.instance.GraphicsDevice;
            VertexBufferBinding[] gameBuffer = card.GetVertexBuffers();
            IndexBuffer gameOrder = card.Indices;

            if (shader == null) shader = new Effect(card, Loader.Embedded("PlantSunlight.fxb"));
            if (buffer == null || buffer.VertexCount < corners.Length)
            {
                if (buffer != null) buffer.Dispose();
                buffer = new DynamicVertexBuffer(card, Corner.Layout, corners.Length, BufferUsage.WriteOnly);
            }
            buffer.SetData(corners, 0, pictures.Count * 4, SetDataOptions.Discard);
            card.SetVertexBuffer(buffer);
            card.Indices = BlockBatch.Order;

            MiscShaderData game = GameShaders.Misc["LitNature"];
            var place = (Matrix)Transform.GetValue(game);
            shader.Parameters["Across"].SetValue(new Vector3(place.M11, place.M21, place.M41));
            shader.Parameters["Down"].SetValue(new Vector3(place.M12, place.M22, place.M42));
            shader.Parameters["Sun"].SetValue(new Vector3(sun.X, sun.Y, sun.Z));
            shader.Parameters["SunColor"].SetValue((Vector3)SunColor.GetValue(game));

            for (int first = 0, i = 1; i <= pictures.Count; i++)
            {
                if (i < pictures.Count && pictures[i] == pictures[first] && i - first < BlockBatch.MostAtOnce) continue;
                shader.Parameters["Size"].SetValue(new Vector2(pictures[first].Width, pictures[first].Height));
                shader.CurrentTechnique.Passes[0].Apply();
                card.Textures[0] = pictures[first];
                card.Textures[1] = Main.HorizonHelper.SunVisibilityPixelTexture;
                card.SamplerStates[1] = SamplerState.LinearWrap;
                card.DrawIndexedPrimitives(PrimitiveType.TriangleList, first * 4, 0, (i - first) * 4, 0, (i - first) * 2);
                first = i;
            }
            pictures.Clear();

            card.SetVertexBuffers(gameBuffer);
            card.Indices = gameOrder;
        }
    }
}
