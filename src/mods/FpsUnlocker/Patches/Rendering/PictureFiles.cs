// Picture files: reads the files of all the game's pictures once, so that they are in memory.
//
// The game reads the file of a picture the first time it has to draw it. The file is small, but an
// SSD goes to sleep when it has had nothing to do for a moment, and can need 6 ms to wake up. So
// the first time you saw an enemy, item or block, that frame came late.
//
// Linux keeps the files it has read in memory that is free, and gives that memory to other
// programs when they need it. So reading them once is enough. That happens in the background
// when you enter a world, and takes a second or two. Setting: PreloadPictures.

using System;
using System.IO;
using System.Threading;
using HarmonyLib;
using Terraria;
using TerrariaModLoader;

namespace FpsUnlocker
{
    [HarmonyPatch(typeof(Player.Hooks), "EnterWorld")]
    static class PictureFiles
    {
        static void Postfix(int playerIndex)
        {
            if (Main.dedServ || playerIndex != Main.myPlayer || !Config.PreloadPictures) return;
            new Thread(ReadAll) { IsBackground = true }.Start();
        }

        static void ReadAll()
        {
            try
            {
                var bytes = new byte[1 << 20]; // the same for every file, as only Linux has to keep them
                string images = Path.Combine(Path.GetDirectoryName(typeof(Main).Assembly.Location), "Content", "Images");
                foreach (string path in Directory.EnumerateFiles(images, "*", SearchOption.AllDirectories))
                    using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 1))
                        while (file.Read(bytes, 0, bytes.Length) > 0) { }
            }
            catch (Exception e)
            {
                Loader.Log("FpsUnlocker: stopped reading the picture files: " + e.Message);
            }
        }
    }
}
