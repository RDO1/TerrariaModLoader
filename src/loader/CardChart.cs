// Card chart: adds how long the graphics card works to the game's draw chart (F7).
//
// A bar of the chart is what the processor did for one frame, from bottom to top. The pink part, Present, is
// mostly waiting: until the graphics card is done with an older frame, or the monitor can show a new one.
//
// The graphics card works during all of that, but on the picture before this one. So its time doesn't come on
// top of the green part (CPU Draw). Its bars start at the bottom too, behind the green ones, or they get their own
// chart above the game's, where you always see all of them.

using System;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Testing;

namespace TerrariaModLoader
{
    public static class CardChart
    {
        const int Above = 121; // how much higher the separate chart is, so that the game's "G0" fits below it

        static readonly int[] green = new int[CardClock.Kept + 1]; // where the green part of each bar ends, from right to left
        static int names; // next to the chart

        // The game's own method for a rectangle in one color.
        static readonly Action<Rectangle, Color> drawRect =
            AccessTools.MethodDelegate<Action<Rectangle, Color>>(AccessTools.Method(typeof(DetailedFPS), "DrawRect"));

        // The right side of the chart.
        static int Right
        {
            get { return Main.screenWidth / 2 + CardClock.Kept; }
        }

        // Draws a bar for each time, in front of those drawn before. The game's bars are 2 pixels wide, and 6 pixels
        // high for each millisecond.
        public static void Draw(CardClock clock, string name, Color color, bool separate)
        {
            bool any = false;
            int floor = Main.screenHeight - (separate ? Above : 0);
            for (int i = 1; i < CardClock.Kept; i++)
            {
                float time = clock[i];
                if (time <= 0f) continue;
                any = true;
                int top = floor - (int)(time * 6f) - 1, bottom = separate ? floor : green[i];
                if (bottom > top) Fill(Right - i * 2, top, 2, bottom - top, color);
            }
            if (!any) return;

            if (separate && names == 0) DrawBox(Right - CardClock.Kept * 2, floor);
            int y = floor - (separate ? 24 : 120) - 24 * names++;
            Fill(Right + 8, y + 8, 8, 8, color);
            Utils.DrawBorderString(Main.spriteBatch, name, new Vector2(Right + 20, y), Color.White);
        }

        // Like the one around the game's chart, with a line below it.
        static void DrawBox(int left, int floor)
        {
            Fill(left, floor - 100, 2, 100, Color.White);
            Fill(Right, floor - 100, 2, 100, Color.White);
            Fill(left, floor - 100, Right - left, 1, Color.White);
            Fill(left, floor, Right - left + 2, 1, Color.White);
        }

        static void Fill(int x, int y, int width, int height, Color color)
        {
            drawRect(new Rectangle(x, y, width, height), color);
        }

        [HarmonyPatch(typeof(DetailedFPS), "Draw")]
        static class Start
        {
            static void Prefix()
            {
                Array.Clear(green, 0, green.Length);
                names = 0;
            }
        }

        // Notes the green parts while the game draws them.
        [HarmonyPatch(typeof(DetailedFPS), "DrawRect")]
        static class Green
        {
            static void Postfix(Rectangle r, Color c)
            {
                if (c == Color.Green && r.Width == 2) green[(Right - r.X) / 2] = r.Y;
            }
        }
    }
}
