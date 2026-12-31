// TerrariaModLoader: loads Harmony and mods into vanilla Terraria on Linux.
//
// It sits in the game folder as TerrariaModLoader.exe. The script TerrariaModLoader
// starts it on .NET 10, see Net10.cs.
//
//   1. Serves the libraries embedded in Terraria.exe (ReLogic, Newtonsoft.Json,
//      Steamworks.NET, ...) when the runtime asks for them.
//   2. Starts Terraria through its own entry point.
//   3. Runs Harmony's PatchAll() on every Mods/*.dll that is on, see
//      ModSwitches.cs, before the game does anything.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;

namespace TerrariaModLoader
{
    public static class Loader
    {
        static readonly string GameDir = Path.GetDirectoryName(typeof(Loader).Assembly.Location);
        static readonly StreamWriter LogFile = new StreamWriter(Path.Combine(GameDir, "TerrariaModLoader.log")) { AutoFlush = true };
        static readonly Dictionary<string, Assembly> Resolved = new Dictionary<string, Assembly>();
        public static readonly List<Assembly> Mods = new List<Assembly>();
        static Assembly terraria;

        public static void Main(string[] args)
        {
            // Registered before Terraria's own resolver, which would load a new
            // copy of a library on every request.
            AppDomain.CurrentDomain.AssemblyResolve += Resolve;
            Start(args);
        }

        // Not part of Main, because .NET looks for Harmony before it runs the
        // first line of a method that uses it.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Start(string[] args)
        {
            terraria = Assembly.LoadFrom(Path.Combine(GameDir, "Terraria.exe"));
            Net10.Prepare(terraria);

            // Program.LaunchGame calls InitializeConsoleOutput just after it has set
            // Program.SavePath, which the game's classes need.
            MethodInfo hook = AccessTools.Method(terraria.GetType("Terraria.Program"), "InitializeConsoleOutput");
            new Harmony("terrariamodloader").Patch(hook, postfix: new HarmonyMethod(typeof(Loader), "LoadMods"));

            terraria.EntryPoint.Invoke(null, new object[] { GameOptions(args) });
        }

        // With %command% in its launch options, Steam passes the whole command it would
        // have run itself: a few helper programs with "--" between them, then the game's
        // own launcher and the player's options. The game crashes on a second "--", so
        // this keeps only what comes after that launcher.
        static string[] GameOptions(string[] args)
        {
            int launcher = Array.FindIndex(args, a => a.EndsWith("/Terraria") && File.Exists(a + ".exe"));
            return args.Skip(launcher + 1).ToArray(); // everything if it isn't there
        }

        public static void Log(string message)
        {
            string line = "[" + DateTime.Now.ToString("HH:mm:ss") + "] [TML] " + message;
            Console.WriteLine(line);
            lock (LogFile) LogFile.WriteLine(line);
        }

        // Runs the Harmony patches inside a class of this loader.
        public static void Patch(Type type)
        {
            var harmony = new Harmony("terrariamodloader." + type.Name);
            foreach (Type patch in type.GetNestedTypes(BindingFlags.NonPublic)) harmony.CreateClassProcessor(patch).Patch();
        }

        // A file that build.sh has put in the DLL of the mod that asks for it, like its .fxb files.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static byte[] Embedded(string name)
        {
            return Embedded(Assembly.GetCallingAssembly(), name);
        }

        static byte[] Embedded(Assembly from, string name)
        {
            using (Stream stream = from.GetManifestResourceStream(name))
            using (var bytes = new MemoryStream())
            {
                stream.CopyTo(bytes);
                return bytes.ToArray();
            }
        }

        // Runs before the game does anything. Once code has been used a lot, .NET builds
        // small functions into the ones that call them, and patching those small functions
        // no longer changes anything.
        static void LoadMods()
        {
            string modsDir = Path.Combine(GameDir, "Mods");
            if (!Directory.Exists(modsDir)) return;
            string[] paths = Directory.GetFiles(modsDir, "*.dll").OrderBy(p => p).ToArray();
            Dictionary<string, bool> switches = ModSwitches.Read(modsDir, paths.Select(Path.GetFileNameWithoutExtension));
            foreach (string path in paths)
            {
                string name = Path.GetFileNameWithoutExtension(path);
                bool on;
                if (switches.TryGetValue(name, out on) && !on)
                {
                    Log("Mod " + name + " is turned off");
                    continue;
                }
                try
                {
                    Assembly mod = Assembly.LoadFrom(path);
                    new Harmony("terrariamodloader." + name).PatchAll(mod);
                    Mods.Add(mod);
                    Type config = mod.GetType(name + ".Config"); // reads its settings now, so the menu knows them all
                    if (config != null) RuntimeHelpers.RunClassConstructor(config.TypeHandle);
                    Log("Loaded mod " + name);
                }
                catch (Exception e)
                {
                    Log("Mod " + name + " failed to load:\n" + e);
                }
            }
            ModSwitches.AddToMenu();
            Patch(typeof(SettingsMenu));
            Patch(typeof(CardChart));
        }

        static Assembly Resolve(object sender, ResolveEventArgs args)
        {
            string name = new AssemblyName(args.Name).Name;
            lock (Resolved)
            {
                Assembly asm;
                if (Resolved.TryGetValue(name, out asm)) return asm;

                // Reuse what's already loaded (Terraria.exe, this loader, mods).
                asm = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == name);

                if (asm == null) asm = Net10.Find(name, GameDir);

                // Embedded as Terraria.Libraries.<folders>.<Name>.dll.
                string resource = asm != null || terraria == null ? null : terraria.GetManifestResourceNames().FirstOrDefault(r =>
                    r.StartsWith("Terraria.Libraries.") && r.EndsWith("." + name + ".dll"));
                if (resource != null) asm = Assembly.Load(Embedded(terraria, resource));

                if (asm != null) Resolved[name] = asm;
                return asm;
            }
        }
    }
}
