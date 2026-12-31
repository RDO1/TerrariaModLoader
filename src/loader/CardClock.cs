// Card clock: how long the graphics card works on something.
//
// For each frame, the game writes a list of commands for the graphics card. The card works through
// it on its own, while the game is already busy with the next frame, so a stopwatch in the game can't
// time that. But there is a command that makes the card write down what time it is. A mod puts one
// in the list before the work and one after it, with Mark. The times are read 3 frames later, when
// the card is done for sure, so that nothing has to wait for them.
//
// FpsUnlocker times whole frames with it, and RayTracedLight the light. CardChart.cs shows both.
//
// The game's engine has no function for that command, so this gives it to Vulkan itself, the
// system that the engine draws with. That needs the engine's list, and Find looks for it in
// memory. If it isn't there, for example because the game draws with OpenGL, every time is 0.

using System;
using System.Runtime.InteropServices;
using HarmonyLib;

namespace TerrariaModLoader
{
    public class CardClock
    {
        public const int Late = 3;   // frames
        public const int Kept = 300; // times, as many as there are frames in the F7 chart
        const int Most = 16;       // times that fit in one frame

        // The same for every clock:
        static IntPtr device;      // Vulkan's name for the card
        static long engine, place; // where the engine's data is, and where in its list the one of Vulkan is
        static float step;         // how long one step of the card's clock takes, in nanoseconds
        static bool looked;

        readonly IntPtr times;     // where the card writes them, for the last 3 frames
        readonly int[] used = new int[Late]; // how many times there are for each of those frames
        readonly long[] read = new long[Most];
        readonly float[] results = new float[Kept];
        int frame;

        // graphics: the game's GraphicsDevice
        public CardClock(object graphics)
        {
            if (!looked) Find((IntPtr)AccessTools.Field(graphics.GetType(), "GLDevice").GetValue(graphics));
            looked = true;
            var wanted = new Wanted { type = 11, kind = 2, count = Late * Most };
            if (device != IntPtr.Zero) vkCreateQueryPool(device, ref wanted, IntPtr.Zero, out times);
        }

        // Has the card write down the time, as soon as it's done with everything in the list so far.
        public void Mark()
        {
            int now = frame % Late;
            if (times != IntPtr.Zero && used[now] < Most) vkCmdWriteTimestamp(List, 0x2000, times, now * Most + used[now]++);
        }

        // How long the work took that many frames ago, in milliseconds. 0 if that isn't known (yet).
        public float this[int ago]
        {
            get { return ago < Late || ago >= Kept ? 0f : results[(frame + Kept - ago) % Kept]; }
        }

        // At the start of a frame. Returns how long the work took 3 frames ago.
        public float NextFrame()
        {
            frame = (frame + 1) % Kept;
            return results[(frame + Kept - Late) % Kept] = Read(frame % Late);
        }

        float Read(int frame)
        {
            if (times == IntPtr.Zero) return 0f;
            int count = used[frame];
            float total = 0f;
            if (count > 0 && vkGetQueryPoolResults(device, times, frame * Most, count, (IntPtr)(Most * 8), read, 8, 1) == 0)
                for (int i = 1; i < count; i += 2) total += (read[i] - read[i - 1]) * step / 1000000f;
            used[frame] = 0;
            vkCmdResetQueryPool(List, times, frame * Most, Most);
            return total;
        }

        // The list that the engine is writing now. It takes a new one for every frame.
        static IntPtr List
        {
            get { return Marshal.ReadIntPtr((IntPtr)(Marshal.ReadInt64((IntPtr)(engine + 8)) + place + 8)); }
        }

        // The engine is made of three parts, and each keeps the address of the next one's data: FNA, FNA3D and SDL.
        // Only the order of what is in there is known, so this tries every place until it finds the
        // two descriptions of the card that Vulkan has filled in for SDL. Those start with a fixed number.
        static void Find(IntPtr card)
        {
            int memory = open("/proc/self/mem", 0);
            for (int i = 0; i < 100; i++)
            {
                engine = Read(memory, (long)card + i * 8);
                long list = Read(memory, engine + 8);
                if (Read(memory, list) == 0) continue;
                for (place = 0; place < 512; place += 8)
                {
                    long sdl = Read(memory, list + place);
                    if ((int)Read(memory, sdl + 16) != 1000059001 || (int)Read(memory, sdl + 856) != 1000196000) continue;
                    step = BitConverter.ToSingle(BitConverter.GetBytes((int)Read(memory, sdl + 752)), 0);
                    device = (IntPtr)Read(memory, sdl + 1392);
                    close(memory);
                    return;
                }
            }
            close(memory);
        }

        // Reading memory as a file is slow, but a wrong address gives 0 here instead of a crash.
        static long Read(int memory, long address)
        {
            long number;
            return pread(memory, out number, (IntPtr)8, (IntPtr)address) == (IntPtr)8 ? number : 0;
        }

        [DllImport("libc")] static extern int open(string file, int how);
        [DllImport("libc")] static extern int close(int file);
        [DllImport("libc")] static extern IntPtr pread(int file, out long number, IntPtr size, IntPtr place);

        // Vulkan's functions, with their own names.
        const string Vulkan = "libvulkan.so.1";
        struct Wanted { public int type; public IntPtr next; public int flags, kind, count, unused; }
        [DllImport(Vulkan)] static extern int vkCreateQueryPool(IntPtr device, ref Wanted wanted, IntPtr unused, out IntPtr times);
        [DllImport(Vulkan)] static extern void vkCmdResetQueryPool(IntPtr list, IntPtr times, int first, int count);
        [DllImport(Vulkan)] static extern void vkCmdWriteTimestamp(IntPtr list, int when, IntPtr times, int number);
        [DllImport(Vulkan)] static extern int vkGetQueryPoolResults(IntPtr device, IntPtr times, int first, int count, IntPtr size, long[] read, long step, int kind);
    }
}
