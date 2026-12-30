// Settings, read once at startup from FastWorldGen.cfg next to the mod DLL (the game's Mods folder).
// src/loader/Settings.cs reads and writes that file.

using TerrariaModLoader;

namespace FastWorldGen
{
    static class Config
    {
#pragma warning disable 649 // the compiler can't see that Settings.Read gives it its value
        public static bool FairZenithGame;
#pragma warning restore 649

        const string Text =
@"# FastWorldGen settings. Restart the game after editing, or press F6 in the game.
# To turn the whole mod off, use TerrariaModLoader.cfg.

# The falling star minigame while a Zenith seed world is created. true = faster world
# creation, but the same total number of stars as before, so more of them fall per
# second. They don't fall faster. false = fewer stars, because there is less time.
FairZenithGame = true
";

        static Config()
        {
            Settings.Read(typeof(Config), Text);
            Settings.Write(typeof(Config), Text);
        }
    }
}
