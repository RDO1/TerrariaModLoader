// Moving items: draws items lying in the world between their last two 60 Hz
// positions, when they fall, slide, float or get pulled towards you. Their
// tilt is smoothed too: the game tilts an item by its sideways speed.
//
// They are changed only while they are being drawn, and put back right after,
// so picking them up and mouse hovering work with the real values.

using HarmonyLib;
using Microsoft.Xna.Framework;
using Terraria;

namespace FpsUnlocker
{
    // Once per frame: work out how far to move and tilt each item.
    [HarmonyPatch(typeof(Main), "DoDraw")]
    static class MovingItemPositions
    {
        // An item that moves more pixels than this in one tick jumps.
        const float SnapDistance = 160f;

        // The item last seen in each slot, or null if there is nothing to smooth.
        public static readonly WorldItem[] Items = new WorldItem[Main.item.Length];
        public static readonly Vector2[] Offsets = new Vector2[Main.item.Length];
        public static readonly float[] SpeedOffsets = new float[Main.item.Length];

        static readonly Vector2[] previous = new Vector2[Main.item.Length];
        static readonly Vector2[] current = new Vector2[Main.item.Length];
        static readonly float[] previousSpeed = new float[Main.item.Length];
        static readonly float[] currentSpeed = new float[Main.item.Length];

        static void Prefix()
        {
            bool on = FpsManager.Unlocked && Config.SmoothMovingItems && !Main.gameMenu;

            for (int i = 0; i < Items.Length; i++)
            {
                WorldItem item = Main.item[i];
                if (!on || !item.active)
                {
                    Items[i] = null;
                    continue;
                }

                // The game draws items standing on their bottom edge.
                Vector2 position = item.Bottom;
                float speed = item.velocity.X;
                if (item != Items[i])
                {
                    Items[i] = item;
                    previous[i] = current[i] = position;
                    previousSpeed[i] = currentSpeed[i] = speed;
                }
                else if (!FpsManager.ExtraFrame)
                {
                    previous[i] = current[i];
                    current[i] = position;
                    previousSpeed[i] = currentSpeed[i];
                    currentSpeed[i] = speed;
                }

                bool jumped = Vector2.Distance(previous[i], current[i]) > SnapDistance;
                Offsets[i] = jumped ? Vector2.Zero
                    : Vector2.Lerp(previous[i], current[i], FpsManager.TickProgress) - current[i];
                SpeedOffsets[i] = jumped ? 0f
                    : MathHelper.Lerp(previousSpeed[i], currentSpeed[i], FpsManager.TickProgress) - currentSpeed[i];
            }
        }
    }

    // Around the drawing of all items in the world.
    [HarmonyPatch(typeof(Main), "DrawItems")]
    static class MovingItemsUnlocked
    {
        static readonly Vector2[] real = new Vector2[Main.item.Length];
        static readonly float[] realSpeed = new float[Main.item.Length];

        static void Prefix()
        {
            for (int i = 0; i < real.Length; i++)
            {
                WorldItem item = MovingItemPositions.Items[i];
                if (item == null) continue;
                real[i] = item.position;
                realSpeed[i] = item.velocity.X;
                item.position += MovingItemPositions.Offsets[i];
                item.velocity.X += MovingItemPositions.SpeedOffsets[i];
            }
        }

        // A finalizer runs even if drawing throws.
        static void Finalizer()
        {
            for (int i = 0; i < real.Length; i++)
            {
                WorldItem item = MovingItemPositions.Items[i];
                if (item == null) continue;
                item.position = real[i];
                item.velocity.X = realSpeed[i];
            }
        }
    }
}
