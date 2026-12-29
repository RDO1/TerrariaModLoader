// Hold click speed: holding the mouse button to keep crafting, keep buying from
// a shop, or keep taking items from a stack. The game counts the wait between
// two items in drawn frames, so at 240 FPS it went four times too fast.
//
// This counts it in 60 Hz ticks instead: one step per tick for Vanilla, two
// for 2x, and so on. So the speed is the same at any FPS. Unlocked leaves the
// game's counting alone.

using System;
using HarmonyLib;
using Terraria;

namespace FpsUnlocker
{
    // The game's values:
    //   stackSplit      steps left until the next item, 0 = not holding
    //   stackDelay      the wait between two items, from 7 down to 2
    //   stackCounter    steps until stackDelay goes down
    //   superFastStack  extra items each time, once stackDelay is at its lowest
    [HarmonyPatch(typeof(Main), "DoDraw")]
    static class HoldClickSpeed
    {
        // How many times an item is due in this frame. Above 1 only at 2x and up.
        public static int TimesDue = 1;

        static bool undone;     // the game's step was undone in advance
        static int late;        // steps that belong to the next wait
        static int counterLeft; // the same, for stackCounter

        static void Prefix(out int __state)
        {
            __state = Main.stackSplit;
            TimesDue = 1;
            undone = false;
            late = counterLeft = 0;

            int steps = Config.CraftingSteps;
            if (!FpsManager.Unlocked || steps == 0 || Main.stackSplit == 0) return;

            // The game takes one step itself in every frame. On extra frames,
            // undo it in advance. That also keeps them from giving an item.
            if (FpsManager.ExtraFrame)
            {
                undone = true;
                Main.stackSplit++;
                Main.stackCounter--;
                return;
            }

            // First frame of a tick: take the other steps. The game starts
            // stackCounter over at this limit, so remember what goes past it.
            int limit = (Main.stackDelay - 1) * 5;
            Main.stackCounter += steps - 1;
            counterLeft = Math.Max(0, Main.stackCounter + 1 - limit);

            if (Main.stackSplit > steps)
            {
                Main.stackSplit -= steps - 1;
                return;
            }

            // An item is due in this tick, maybe more than once.
            late = steps - Main.stackSplit;
            Main.stackSplit = 1;
            int wait = Main.stackDelay - 1;
            TimesDue += late / wait;
            late %= wait;
        }

        static void Postfix(int __state)
        {
            Main.stackCounter += counterLeft;

            // The game has given the item and started the next wait.
            if (late > 0 && Main.stackSplit > 1) Main.stackSplit = Math.Max(1, Main.stackSplit - late);

            // With the full screen map or a menu open, the game doesn't get to
            // the end of the frame: take back what we added.
            if (undone && Main.stackSplit == __state + 1) Main.stackSplit = __state;
        }
    }

    // The game gives items once per frame at most. If they are due more often,
    // give that many more at once. All of it happens while the interface is drawn.
    [HarmonyPatch(typeof(Main), "DrawInterface")]
    static class HoldClickAmount
    {
        static void Prefix(out int __state)
        {
            __state = Main.superFastStack;
            Main.superFastStack = (__state + 1) * HoldClickSpeed.TimesDue - 1;
        }

        // A finalizer runs even if drawing throws.
        static void Finalizer(int __state) { Main.superFastStack = __state; }
    }
}
