// Held items: turns a swung item smoothly between its last two 60 Hz angles,
// and keeps it in the player's hand while the player moves.
//
// The item is moved only while its player is being drawn, and put back right
// after, so the hits of a swing are the same as in vanilla.

using HarmonyLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Graphics.Renderers;

namespace FpsUnlocker
{
    // How a player holds their item during one tick.
    struct ItemPose
    {
        public Vector2 Hand; // counted from the player's position
        public float Rotation;
        public int Animation, Direction, Type;

        public ItemPose(Player player)
        {
            Hand = player.itemLocation - player.position;
            Rotation = player.itemRotation;
            Animation = player.itemAnimation;
            Direction = player.direction;
            Type = player.HeldItem.type;
        }

        // The animation counts down, so if it went up a new swing has begun.
        public bool Continues(ItemPose last)
        {
            return Animation <= last.Animation && Direction == last.Direction && Type == last.Type;
        }
    }

    // Once per tick: remember how each player holds their item.
    [HarmonyPatch(typeof(Main), "DoDraw")]
    static class ItemPoses
    {
        // The player last seen in each slot, or null if there is nothing to smooth.
        public static readonly Player[] Players = new Player[Main.maxPlayers];
        public static readonly ItemPose[] Previous = new ItemPose[Main.maxPlayers];
        public static readonly ItemPose[] Current = new ItemPose[Main.maxPlayers];

        static void Prefix()
        {
            bool on = FpsManager.Unlocked && !Main.gameMenu;

            for (int i = 0; i < Players.Length; i++)
            {
                Player player = Main.player[i];
                if (!on || !player.active)
                {
                    Players[i] = null;
                }
                else if (player != Players[i])
                {
                    Players[i] = player;
                    Previous[i] = Current[i] = new ItemPose(player);
                }
                else if (!FpsManager.ExtraFrame)
                {
                    Previous[i] = Current[i];
                    Current[i] = new ItemPose(player);
                }
            }
        }
    }

    // Around the drawing of each player.
    [HarmonyPatch(typeof(LegacyPlayerRenderer), "DrawPlayerFull")]
    static class ItemUnlocked
    {
        // During a swing the hand jumps between a few spots. A hand that moves
        // more pixels than this in one tick jumps here too.
        const float HandJump = 6f;

        static void Prefix(Player drawPlayer, out ItemPose __state)
        {
            __state = new ItemPose { Hand = drawPlayer.itemLocation, Rotation = drawPlayer.itemRotation };
            int i = drawPlayer.whoAmI;
            if (i < 0 || i >= Main.maxPlayers || ItemPoses.Players[i] != drawPlayer) return;

            ItemPose previous = ItemPoses.Previous[i], current = ItemPoses.Current[i];
            if (Config.SmoothItems && current.Continues(previous))
            {
                float left = 1f - FpsManager.TickProgress;
                Vector2 step = previous.Hand - current.Hand;
                if (step.Length() <= HandJump) current.Hand += step * left;
                current.Rotation += MathHelper.WrapAngle(previous.Rotation - current.Rotation) * left;
            }
            drawPlayer.itemLocation = drawPlayer.position + current.Hand;
            drawPlayer.itemRotation = current.Rotation;
        }

        // A finalizer runs even if drawing throws.
        static void Finalizer(Player drawPlayer, ItemPose __state)
        {
            drawPlayer.itemLocation = __state.Hand;
            drawPlayer.itemRotation = __state.Rotation;
        }
    }
}
