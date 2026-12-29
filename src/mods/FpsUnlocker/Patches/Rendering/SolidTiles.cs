// Solid tiles: draws the blocks of the world with far fewer pieces.
//
// The game cuts every lit block into 4 or 9 pieces, each with its own flat
// color, to make the light look smooth. In a bright cave that is up to 100,000
// pieces, and most of the heaviest frame is spent on them.
//
// This draws each block as one piece, with the light from BlockLight.cs.

using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent.Drawing;

namespace FpsUnlocker
{
    static class SolidTiles
    {
        static readonly TileDrawInfo info = new TileDrawInfo();

        // The part of the game that cuts a block into pieces.
        [HarmonyPatch(typeof(TileDrawing), "DrawSingleTile_SlicedBlock")]
        static class DrawInOnePiece
        {
            static bool Prefix(Vector2 normalTilePosition, int tileX, int tileY, TileDrawInfo drawData)
            {
                if (!BlockLight.Ready || !Config.FastSolidTiles) return true;

                // Leave blocks with a light of their own to the game: turned off
                // with an actuator, glowing paint, blocks lit up by a potion, and
                // gemspark near shimmer.
                Tile tile = drawData.tileCache;
                if (tile.inActive() || tile.fullbrightBlock() || !BlockLight.CanLight(drawData.typeCache)
                    || drawData.tileLight != Lighting.GetColor(tileX, tileY)) return true;

                var source = new Rectangle(drawData.tileFrameX + drawData.addFrX, drawData.tileFrameY + drawData.addFrY, 16, 16);
                Main.tileBatch.Draw(drawData.drawTexture, normalTilePosition, source, BlockLight.Get(tileX, tileY, drawData.typeCache),
                    Vector2.Zero, 1f, drawData.tileSpriteEffect);
                return false;
            }
        }

        // The game makes a new object with notes for each block it draws, which
        // adds up to megabytes of garbage. They are drawn one after another, so
        // one object is enough.
        [HarmonyPatch(typeof(TileDrawing), "DrawSingleTile")]
        static class ShareInfo
        {
            static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code)
            {
                return code.Manipulator(
                    line => line.Is(OpCodes.Newobj, AccessTools.Constructor(typeof(TileDrawInfo))),
                    line => { line.opcode = OpCodes.Call; line.operand = AccessTools.Method(typeof(ShareInfo), "GetInfo"); });
            }

            static TileDrawInfo GetInfo()
            {
                return BlockLight.Ready && Config.FastSolidTiles ? info : new TileDrawInfo();
            }
        }
    }
}
