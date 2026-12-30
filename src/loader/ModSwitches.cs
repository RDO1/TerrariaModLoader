// Turns mods on and off, with a line for each one in Mods/TerrariaModLoader.cfg:
//
//     SharpUI = false
//
// A mod that is off isn't loaded at all, so the game runs as if it isn't there. The file
// is rewritten on each launch, so new mods show up; the values you set are kept.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace TerrariaModLoader
{
    static class ModSwitches
    {
        const string Header =
@"# Turns mods on and off. Restart the game after editing, or press F6 in the game.
# false = the game runs as if the mod isn't there.
#
# TreetopFix changes how the normal game looks: it fixes a gap between treetops and trunks.
# Turn it off if another mod changes how plants are drawn.
#
# LoadingScreenFix changes how the normal game looks: it fixes the blotches while the picture
# on the loading screen fades in. Turn it off if another mod changes that screen.

";

        static string path;
        static Dictionary<string, bool> switches;

        // Which mods are on, by the name of their DLL.
        public static Dictionary<string, bool> Read(string modsDir, IEnumerable<string> mods)
        {
            path = Path.Combine(modsDir, "TerrariaModLoader.cfg");
            switches = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            try
            {
                switches = ReadFile(path);
                foreach (string mod in mods)
                    if (!switches.ContainsKey(mod)) switches[mod] = OldSwitch(modsDir, mod);

                Write();
            }
            catch (Exception e)
            {
                Loader.Log("Can't use " + path + ": " + e.Message);
            }
            return switches;
        }

        public static void AddToMenu()
        {
            var group = new Settings.Group { Name = "Mods (restart the game)", Save = Write };
            foreach (string mod in switches.Keys.OrderBy(m => m))
                group.Settings.Add(new Settings.Setting
                {
                    Name = mod,
                    Description = "Turns this mod on or off the next time you start the game.",
                    Get = () => switches[mod],
                    Set = on => switches[mod] = (bool)on,
                });
            Settings.Groups.Add(group);
        }

        static void Write()
        {
            IEnumerable<string> lines = switches.OrderBy(s => s.Key).Select(s => s.Key + " = " + (s.Value ? "true" : "false"));
            try
            {
                File.WriteAllText(path, Header + string.Join("\n", lines) + "\n");
            }
            catch (Exception e)
            {
                Loader.Log("Can't write " + path + ": " + e.Message);
            }
        }

        // FpsUnlocker used to have a switch in its own file, "Enabled" in FpsUnlocker.cfg.
        // Whoever turned it off there keeps it off. Any other new mod starts on.
        static bool OldSwitch(string modsDir, string mod)
        {
            bool on;
            return !ReadFile(Path.Combine(modsDir, mod + ".cfg")).TryGetValue("Enabled", out on) || on;
        }

        // The lines that say "name = true" or "name = false".
        static Dictionary<string, bool> ReadFile(string path)
        {
            var values = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            if (!File.Exists(path)) return values;

            foreach (KeyValuePair<string, string> setting in Settings.Values(File.ReadAllText(path)))
            {
                bool on;
                if (bool.TryParse(setting.Value, out on)) values[setting.Key] = on;
            }
            return values;
        }
    }
}
