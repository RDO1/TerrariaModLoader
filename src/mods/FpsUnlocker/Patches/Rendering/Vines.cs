// Vines: works out the hanging vines once per tick instead of on every frame.
//
// The game works out how each piece of a vine hangs in the wind and how light it
// is, and sends it to the graphics card, again on every frame. A jungle or the
// underworld has over a thousand pieces on screen. But the wind only changes
// once per tick, 60 times a second.
//
// This remembers the pieces, and leaves them on the graphics card. The frames in
// between only move them along with the screen. A frame that already has a lot to
// do leaves the work to the next one, for two ticks at most.
//
// Vines in the underworld have a second picture on top, their glow. The game
// draws piece, glow, piece, glow, and so on, and the graphics card has to switch
// pictures each time. Here all glows come after the vines.

using System;
using System.Collections.Generic;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent.Drawing;
using Terraria.Graphics.Capture;
using Terraria.Testing;

namespace FpsUnlocker
{
    static class Vines
    {
        struct Piece
        {
            public Texture2D Texture;
            public Vector2 Position, Origin;
            public Rectangle Source;
            public Color Color;
            public float Rotation;
            public SpriteEffects Effects;
            public SideFlags Seams;
        }

        const float FarAway = 64f; // pixels the screen can move before the vines have to be redone

        static readonly List<Piece> pieces = new List<Piece>(), glows = new List<Piece>();
        static int firstGlow;
        static bool active, collecting;
        static uint madeAt;
        static Point screenThen;

        static VertexPositionColorTexture[] corners = new VertexPositionColorTexture[0]; // 4 for each piece
        static DynamicVertexBuffer buffer;

        static Point ScreenNow
        {
            get { return new Point((int)Main.Camera.UnscaledPosition.X, (int)Main.Camera.UnscaledPosition.Y); }
        }

        // How far the vines have moved on screen since they were worked out.
        static Vector2 Moved
        {
            get { return new Vector2(screenThen.X - ScreenNow.X, screenThen.Y - ScreenNow.Y); }
        }

        static bool NeedNew()
        {
            if (!active || Main.gamePaused || Moved.Length() > FarAway) return true;
            uint ticks = Main.GameUpdateCount - madeAt;
            // At a low FPS there are too few frames to choose from.
            bool fewFrames = FpsManager.LastFrame * 3 > Main.TARGET_FRAME_TIME;
            uint most = fewFrames ? 1u : 2u;
            if (ticks == 0 || ticks > most) return ticks > most;
            // The first frame of a tick has a lot to do as well.
            bool firstOfTick = !WorldUpdateStepper.DrawnThisUpdate;
            return !FpsManager.BusyFrame && (!firstOfTick || fewFrames);
        }

        [HarmonyPatch(typeof(TileDrawing), "DrawVines")]
        static class Collect
        {
            // Returning false skips the game's own work.
            static bool Prefix()
            {
                // The Biome Sight potion makes vines sparkle at random.
                if (!FpsManager.Unlocked || !Config.FastVines || Main.LocalPlayer.biomeSight || CaptureManager.Instance.IsCapturing)
                {
                    active = false;
                    pieces.Clear();
                    return true;
                }
                collecting = NeedNew();
                active = true;
                if (!collecting) return false;
                pieces.Clear();
                glows.Clear();
                madeAt = Main.GameUpdateCount;
                screenThen = ScreenNow;
                return true;
            }

            static void Postfix(INatureRenderer ____natureRenderer)
            {
                if (collecting)
                {
                    collecting = false;
                    firstGlow = pieces.Count;
                    pieces.AddRange(glows);
                    SendToCard();
                }
                // The game draws nothing if its own list is empty, so that gets the first piece.
                if (pieces.Count > 0) GiveToGame(____natureRenderer, 0);
            }
        }

        [HarmonyPatch(typeof(NextNatureRenderer), "DrawNature")]
        static class CollectPiece
        {
            static bool Prefix(Texture2D texture, Vector2 position, Rectangle sourceRectangle, Color color, float rotation, Vector2 origin, SpriteEffects effects, SideFlags seams)
            {
                if (!collecting) return true;
                pieces.Add(new Piece { Texture = texture, Position = position, Source = sourceRectangle, Color = color, Rotation = rotation, Origin = origin, Effects = effects, Seams = seams });
                return false;
            }
        }

        [HarmonyPatch(typeof(NextNatureRenderer), "DrawGlowmask")]
        static class CollectGlow
        {
            static bool Prefix(Texture2D texture, Vector2 position, Rectangle? sourceRectangle, Color color, float rotation, Vector2 origin, SpriteEffects effects)
            {
                if (!collecting) return true;
                glows.Add(new Piece { Texture = texture, Position = position, Source = sourceRectangle ?? texture.Bounds, Color = color, Rotation = rotation, Origin = origin, Effects = effects });
                return false;
            }
        }

        static void GiveToGame(INatureRenderer renderer, int i)
        {
            Piece p = pieces[i];
            if (i < firstGlow) renderer.DrawNature(p.Texture, p.Position + Moved, p.Source, p.Color, p.Rotation, p.Origin, 1f, p.Effects, 0f, p.Seams);
            else renderer.DrawGlowmask(p.Texture, p.Position + Moved, p.Source, p.Color, p.Rotation, p.Origin, 1f, p.Effects, 0f);
        }

        // Around sunrise and sunset, the game draws each plant with the light of
        // the sun on one side. Then it gets all the pieces.
        [HarmonyPatch(typeof(NextNatureRenderer), "DrawWithLitNatureShader")]
        static class InSunlight
        {
            static void Prefix(NextNatureRenderer __instance)
            {
                for (int i = 1; i < pieces.Count; i++) GiveToGame(__instance, i);
            }
        }

        [HarmonyPatch(typeof(NextNatureRenderer), "DrawWithoutShader")]
        static class DrawAfterPlants
        {
            static void Postfix(SpriteBatchBeginner beginner)
            {
                if (pieces.Count < 2) return;
                GraphicsDevice card = Main.instance.GraphicsDevice;
                beginner.transformMatrix = Matrix.CreateTranslation(new Vector3(Moved, 0f)) * beginner.transformMatrix;
                beginner.Begin(Main.spriteBatch, SpriteSortMode.Immediate); // only to set up the graphics card
                card.SetVertexBuffer(buffer);
                card.Indices = BlockBatch.Order;
                for (int first = 1, i = 2; i <= pieces.Count; i++)
                {
                    if (i < pieces.Count && pieces[i].Texture == pieces[first].Texture && i - first < BlockBatch.MostAtOnce) continue;
                    card.Textures[0] = pieces[first].Texture;
                    card.DrawIndexedPrimitives(PrimitiveType.TriangleList, first * 4, 0, (i - first) * 4, 0, (i - first) * 2);
                    first = i;
                }
                Main.spriteBatch.End();
            }
        }

        static void SendToCard()
        {
            if (pieces.Count == 0) return;
            if (corners.Length < pieces.Count * 4) corners = new VertexPositionColorTexture[pieces.Count * 4 + 4096];
            for (int i = 0; i < pieces.Count; i++) SetCorners(i * 4, pieces[i]);

            if (buffer == null || buffer.VertexCount < corners.Length)
            {
                if (buffer != null) buffer.Dispose();
                buffer = new DynamicVertexBuffer(Main.instance.GraphicsDevice, typeof(VertexPositionColorTexture), corners.Length, BufferUsage.WriteOnly);
            }
            buffer.SetData(corners, 0, pieces.Count * 4, SetDataOptions.Discard);
        }

        static void SetCorners(int i, Piece p)
        {
            float left = (float)p.Source.Left / p.Texture.Width, right = (float)p.Source.Right / p.Texture.Width;
            float top = (float)p.Source.Top / p.Texture.Height, bottom = (float)p.Source.Bottom / p.Texture.Height;
            if ((p.Effects & SpriteEffects.FlipHorizontally) != 0) { float swap = left; left = right; right = swap; }
            if ((p.Effects & SpriteEffects.FlipVertically) != 0) { float swap = top; top = bottom; bottom = swap; }

            float sin = (float)Math.Sin(p.Rotation), cos = (float)Math.Cos(p.Rotation);
            SetCorner(ref corners[i], p, 0, 0, sin, cos, left, top);
            SetCorner(ref corners[i + 1], p, p.Source.Width, 0, sin, cos, right, top);
            SetCorner(ref corners[i + 2], p, p.Source.Width, p.Source.Height, sin, cos, right, bottom);
            SetCorner(ref corners[i + 3], p, 0, p.Source.Height, sin, cos, left, bottom);
        }

        static void SetCorner(ref VertexPositionColorTexture corner, Piece p, float x, float y, float sin, float cos, float pictureX, float pictureY)
        {
            x -= p.Origin.X;
            y -= p.Origin.Y;
            corner.Position.X = p.Position.X + x * cos - y * sin;
            corner.Position.Y = p.Position.Y + x * sin + y * cos;
            corner.Color = p.Color;
            corner.TextureCoordinate.X = pictureX;
            corner.TextureCoordinate.Y = pictureY;
        }
    }
}
