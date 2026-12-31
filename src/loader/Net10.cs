// Runs the game on .NET 10 instead of its own Mono.
//
// Terraria is made for .NET Framework and Mono. .NET 10 runs almost all of it
// as it is. This file has the rest:
//
//   1. Where to find the libraries that Mono finds by itself.
//   2. Replacements for things the game does that .NET 10 refuses: compiling
//      code that only works on Windows, stopping a thread by force, and calling
//      a delegate in the background.
//   3. A clock that counts in the same steps as Mono's. Without it, the game froze
//      as soon as Frame Skip was set to Subtle.
//
// StandIns.cs has the few parts that .NET 10 no longer comes with.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;
using HarmonyLib;

namespace TerrariaModLoader
{
    static class Net10
    {
        const BindingFlags All = BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        // The libraries that the types in StandIns.cs replace.
        static readonly string[] StandIns = { "System.Drawing.Common", "System.IO.Packaging", "System.Security.Permissions" };

        public static Assembly Find(string name, string gameDir)
        {
            if (Array.IndexOf(StandIns, name) >= 0) return typeof(Net10).Assembly;

            // Harmony has a separate build for .NET 10. The rest (FNA and the
            // game's copy of System.Windows.Forms) is next to Terraria.exe.
            foreach (string dir in new[] { "net10", "." })
            {
                string path = Path.GetFullPath(Path.Combine(gameDir, dir, name + ".dll"));
                if (File.Exists(path)) return Assembly.LoadFrom(path);
            }
            return null;
        }

        public static void Prepare(Assembly terraria)
        {
            // Text encodings that zip files use (resource packs). Mono always has them.
            Type encodings = Type.GetType("System.Text.CodePagesEncodingProvider, System.Text.Encoding.CodePages");
            Encoding.RegisterProvider((EncodingProvider)encodings.GetProperty("Instance").GetValue(null, null));

            var harmony = new Harmony("terrariamodloader.net10");
            Type program = terraria.GetType("Terraria.Program");
            loaded = AccessTools.Field(program, "ThingsLoaded");
            harmony.Patch(AccessTools.Method(program, "ForceJITOnAssembly"), prefix: Mine("CompileAll"));

            harmony.Patch(AccessTools.Method(terraria.GetType("Terraria.Main"), "EndDraw"), transpiler: Mine("ReplaceClock"));

            Type netplay = terraria.GetType("Terraria.Netplay"), finder = terraria.GetType("ServerAutoFinder");
            harmony.Patch(AccessTools.Method(netplay, "CleanupClientThreads"), transpiler: Mine("ReplaceAbort"));
            harmony.Patch(AccessTools.Method(netplay, "StopBroadCasting"), transpiler: Mine("ReplaceAbort"));
            harmony.Patch(AccessTools.Method(finder, "StopSearching"), transpiler: Mine("ReplaceAbort"));
            foreach (string thread in new[] { "BroadcastThread", "SocialClientLoop", "TcpClientLoop", "UDPClientLoop" })
                harmony.Patch(AccessTools.Method(netplay, thread), finalizer: Mine("EndQuietly"));
            foreach (string thread in new[] { "BroadcastRecieveThread", "LookForFriendPlatformGames" })
                harmony.Patch(AccessTools.Method(finder, thread), finalizer: Mine("EndQuietly"));

            foreach (MethodInfo method in terraria.GetType("Terraria.Net.Sockets.SocialSocket").GetMethods(All))
                if (method.Name.EndsWith(".AsyncSend") || method.Name.EndsWith(".AsyncReceive"))
                    harmony.Patch(method, transpiler: Mine("ReplaceBeginInvoke"));
        }

        static HarmonyMethod Mine(string name) { return new HarmonyMethod(typeof(Net10), name); }

        // On its loading screen the game compiles all of its code. A few
        // functions only work on Windows. The game would crash on those.
        // This does the code of the mods and of this loader as well.
        static FieldInfo loaded;

        static bool CompileAll(Assembly assembly)
        {
            int count = 0;
            foreach (Type type in assembly.GetTypes())
            {
                Compile(type);
                loaded.SetValue(null, ++count); // for the loading bar
            }
            foreach (Assembly mod in Loader.Mods.Concat(new[] { typeof(Loader).Assembly }))
                foreach (Type type in mod.GetTypes()) Compile(type);
            return false;
        }

        public static void Compile(Type type)
        {
            foreach (MethodInfo method in type.GetMethods(All))
            {
                if (method.IsAbstract || method.ContainsGenericParameters) continue;
                try { RuntimeHelpers.PrepareMethod(method.MethodHandle); }
                catch { }
            }
        }

        // Thread.Abort is gone. Interrupt wakes the thread with an exception the
        // next time it waits, and all of the game's network threads do so often.
        // The game can catch that exception, so this repeats it until the thread ends.
        static readonly HashSet<Thread> stopped = new HashSet<Thread>();

        static void Stop(Thread thread)
        {
            lock (stopped) stopped.Add(thread);
            thread.Interrupt();
            ThreadPool.QueueUserWorkItem(delegate
            {
                while (!thread.Join(100)) thread.Interrupt();
                lock (stopped) stopped.Remove(thread);
            });
        }

        // An exception that leaves a thread closes the game, so end it here.
        static Exception EndQuietly(Exception __exception)
        {
            lock (stopped) return stopped.Contains(Thread.CurrentThread) ? null : __exception;
        }

        static IEnumerable<CodeInstruction> ReplaceAbort(IEnumerable<CodeInstruction> code)
        {
            return Transpilers.MethodReplacer(code, AccessTools.Method(typeof(Thread), "Abort", Type.EmptyTypes), AccessTools.Method(typeof(Net10), "Stop"));
        }

        // With Frame Skip on Subtle, the game waits for the next frame by adding up lots of
        // tiny times, each rounded down to steps of 100 nanoseconds. Mono's clock counts in
        // those steps, but .NET 10's counts every nanosecond. Each tiny time then became 0,
        // so the game waited forever.
        static long Clock() { return Stopwatch.GetTimestamp() / 100 * 100; }

        static IEnumerable<CodeInstruction> ReplaceClock(IEnumerable<CodeInstruction> code)
        {
            return Transpilers.MethodReplacer(code, AccessTools.Method(typeof(Stopwatch), "GetTimestamp"), AccessTools.Method(typeof(Net10), "Clock"));
        }

        // Delegate.BeginInvoke is gone too. The game uses it in multiplayer over
        // Steam, to receive data and to report that data was sent.
        static IEnumerable<CodeInstruction> ReplaceBeginInvoke(IEnumerable<CodeInstruction> code)
        {
            foreach (CodeInstruction line in code)
            {
                var method = line.operand as MethodInfo;
                if (method != null && method.Name == "BeginInvoke")
                {
                    line.opcode = OpCodes.Call;
                    line.operand = AccessTools.Method(typeof(Net10), method.GetParameters().Length == 3 ? "SendInBackground" : "ReceiveInBackground");
                }
                yield return line;
            }
        }

        static IAsyncResult SendInBackground(Delegate call, object state, AsyncCallback unused1, object unused2)
        {
            return InBackground(call, state);
        }

        static IAsyncResult ReceiveInBackground(Delegate call, byte[] data, int offset, int size, Delegate callback, object state, AsyncCallback unused1, object unused2)
        {
            return InBackground(call, data, offset, size, callback, state);
        }

        static IAsyncResult InBackground(Delegate call, params object[] values)
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                try { call.DynamicInvoke(values); }
                catch (Exception e) { Loader.Log("Steam multiplayer: " + e.InnerException); } // Mono ignores it
            });
            return null; // the game doesn't use it
        }
    }
}
