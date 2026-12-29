// New areas: gets the parts of the world you are heading to ready in advance, a bit per frame.
//
// Shapes: a block's picture depends on the blocks around it. The game works that out for
// a whole area of 200x150 blocks at once, on the frame it comes near the screen. That made
// one frame of about 15 ms every time you reached a new area. This starts while an area is
// still up to 150 blocks away, and does a few of its columns per frame. If you get there
// sooner (after a teleport, for example), the game does all of it at once, as usual.
//
// Pictures: the game loads the picture of a kind of block the first time it has to draw it,
// in the middle of that frame. Most take about 1 ms, some take 4. A house has many kinds that
// are new, so walking up to one gave a few slow frames. This looks through the world around
// the screen, a few columns per frame, and loads one new picture at a time.

using System;
using System.Diagnostics;
using HarmonyLib;
using Terraria;
using Terraria.ID;

namespace FpsUnlocker
{
    static class NewAreas
    {
        const int MostBusyFrames = 2; // to skip in a row
        static int busyFrames;

        [HarmonyPatch(typeof(Main), "DoDraw")]
        static class WorkAhead
        {
            static void Prefix()
            {
                if (!FpsManager.Unlocked || !Config.PrepareNewAreas || Main.gameMenu) return;

                // Leave the frames that redraw a part of the world alone, unless
                // there are only those.
                if (FpsManager.BusyFrame && ++busyFrames <= MostBusyFrames) return;
                busyFrames = 0;

                DoShapes();
                LoadPictures();
            }
        }

        // Shapes.

        const int Width = 200, Height = 150;  // of an area, in blocks
        const double ShareOfFrame = 0.08;     // how much of a frame to spend on this

        static WorldSections world;           // the area being done
        static int areaX, areaY, column;
        static bool started;

        static void DoShapes()
        {
            if (WorldGen.generatingWorld || Main.sectionManager == null || !Main.sectionManager.AnyUnfinishedSections) return;
            bool same = started && world == Main.sectionManager && IsWaiting(areaX, areaY);
            if (!same && !FindNearest()) return;

            TimeLogger.StartTimestamp log = TimeLogger.Start();
            Stopwatch clock = Stopwatch.StartNew();
            double most = Math.Min(FpsManager.LastFrame, 1.0 / 60) * ShareOfFrame;
            do DoColumn(); while (started && clock.Elapsed.TotalSeconds < most);
            TimeLogger.SectionFraming.AddTime(log);
        }

        // In multiplayer, the server can send an area again while it is being done.
        [HarmonyPatch(typeof(WorldSections), "SetTilesLoaded")]
        static class StartOver
        {
            static void Postfix() { started = false; }
        }

        static bool IsWaiting(int x, int y)
        {
            return Main.sectionManager.SectionLoaded(x, y) && !Main.sectionManager.SectionFramed(x, y);
        }

        static bool FindNearest()
        {
            int left = (int)(Main.screenPosition.X - Main.offScreenRange) / 16, right = left + (Main.screenWidth + 2 * Main.offScreenRange) / 16;
            int top = (int)(Main.screenPosition.Y - Main.offScreenRange) / 16, bottom = top + (Main.screenHeight + 2 * Main.offScreenRange) / 16;

            for (int distance = 25; distance <= 150; distance += 25)
                for (int x = (left - distance) / Width; x <= (right + distance) / Width; x++)
                    for (int y = (top - distance) / Height; y <= (bottom + distance) / Height; y++)
                        if (IsWaiting(x, y))
                        {
                            world = Main.sectionManager;
                            areaX = x;
                            areaY = y;
                            column = 0;
                            started = true;
                            return true;
                        }
            return false;
        }

        // Same as one column of WorldGen.SectionTileFrame.
        static void DoColumn()
        {
            int left, right, top, bottom;
            WorldGen.GetSectionBounds(areaX, areaY, areaX, areaY, out left, out right, out top, out bottom);
            int x = left - 1 + column++;
            for (int y = top - 1; y < bottom + 1; y++)
            {
                if (Main.tile[x, y] == null) Main.tile[x, y] = new Tile();
                WorldGen.Reframe(x, y, true);
            }
            if (x < right) return;
            Main.sectionManager.SetSectionFramed(areaX, areaY);
            started = false;
        }

        // Pictures.

        const int Beside = 100, Above = 50;  // how far to look outside the screen, in blocks
        const int ColumnsPerFrame = 10;

        static readonly bool[] blocks = new bool[TileID.Count], walls = new bool[WallID.Count]; // the kinds it has loaded
        static int searched; // the last column it looked through

        static void LoadPictures()
        {
            int left = (int)Main.screenPosition.X / 16 - Beside, width = Main.screenWidth / 16 + Beside * 2;
            for (int i = 0; i < ColumnsPerFrame; i++)
            {
                searched = (searched + 1) % width;
                if (!LoadNew(left + searched)) continue;
                searched--; // there can be more in this one
                return;
            }
        }

        // Loads the first new picture in this column, if there is one.
        static bool LoadNew(int x)
        {
            int top = (int)Main.screenPosition.Y / 16 - Above, height = Main.screenHeight / 16 + Above * 2;
            for (int y = top; y < top + height; y++)
            {
                if (!WorldGen.InWorld(x, y) || Main.tile[x, y] == null) continue;
                Tile tile = Main.tile[x, y];
                if (tile.active() && !blocks[tile.type])
                {
                    blocks[tile.type] = true;
                    Main.instance.LoadTiles(tile.type);
                    return true;
                }
                if (tile.wall > 0 && !walls[tile.wall])
                {
                    walls[tile.wall] = true;
                    Main.instance.LoadWall(tile.wall);
                    return true;
                }
            }
            return false;
        }
    }
}
