// Preload pictures: loads the pictures you are likely to need when you enter a world.
//
// The game loads each picture the first time it has to draw it, in the middle of
// that frame. A small one takes about 0.25 ms, but an inventory or a chest needs dozens
// at once, and the picture of a boss can take 5 to 20 ms.
//
// This loads them at the end of the loading screen: the items you carry, wear or have
// stored, the items in the chests of the world, and the bosses with a large picture
// that can appear in this world so far. The rest is left to the game, to save video memory.
//
// The same goes for what is behind the world on the surface. Each biome has 2 or 3 large
// pictures there, which take about 3 to 6 ms each, and some 20. This loads the ones of this world,
// and the 5 of the underworld, which the game loads all in one frame.
//
// It does the same for the chat and the sky. The first message, such as a boss that has
// awoken, takes about 2 ms longer than the next ones, and picking the first bird or
// balloon that flies by about 6 ms, because .NET still has to compile that code.

using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent.Ambience;
using Terraria.GameContent.UI.Chat;
using Terraria.ID;
using Terraria.Initializers;
using TerrariaModLoader;

namespace FpsUnlocker
{
    [HarmonyPatch(typeof(Player.Hooks), "EnterWorld")]
    static class PreloadPictures
    {
        static void Postfix(int playerIndex)
        {
            if (Main.dedServ || playerIndex != Main.myPlayer) return;
            if (Config.PreloadBackgrounds)
            {
                foreach (int[] biome in Backgrounds())
                    foreach (int picture in biome) Main.instance.LoadBackground(picture); // -1 is no picture
                foreach (int picture in Main.underworldBG) LoadUnderworld(picture);
            }
            if (!Config.PreloadPictures) return;
            try
            {
                LoadPlayer(Main.player[playerIndex]);
                foreach (Chest chest in Main.chest)
                    if (chest != null) Load(chest.item);
                foreach (int boss in Bosses()) Main.instance.LoadNPC(boss);
                new RemadeChatMonitor().NewText("Ready"); // a chat that is never shown

                // The game picks something every 10 to 120 seconds, 0 makes this one do it now.
                // It can only pick the bats of the underworld, so nothing appears on the surface.
                var sky = new AmbienceServer();
                var choices = (Dictionary<SkyEntityType, Func<bool>>)AccessTools.Field(typeof(AmbienceServer), "_spawnConditions").GetValue(sky);
                choices.Clear();
                choices[SkyEntityType.Hellbats] = () => true;
                AccessTools.Field(typeof(AmbienceServer), "_updatesUntilNextAttempt").SetValue(sky, 0);
                sky.Update();
            }
            catch (Exception e)
            {
                Loader.Log("FpsUnlocker: stopped preloading: " + e.Message);
            }
        }

        // The game has no method of its own for these. LoadAsset is the one it uses for all pictures, 1 is "now".
        static readonly MethodInfo load = AccessTools.Method(typeof(AssetInitializer), "LoadAsset", null, new[] { typeof(Texture2D) });

        static void LoadUnderworld(int picture)
        {
            load.Invoke(null, new object[] { "Images/Backgrounds/Underworld " + picture, 1 });
        }

        static void LoadPlayer(Player player)
        {
            foreach (Item[] items in new[] { player.inventory, player.armor, player.dye, player.miscEquips, player.miscDyes,
                player.bank.item, player.bank2.item, player.bank3.item, player.bank4.item }) Load(items);
            foreach (EquipmentLoadout loadout in player.Loadouts)
            {
                Load(loadout.Armor);
                Load(loadout.Dye);
            }
        }

        // The game's Load functions do nothing for a picture that is already there.
        static void Load(Item[] items)
        {
            foreach (Item item in items)
                if (item != null && !item.IsAir) Main.instance.LoadItem(item.type);
        }

        // The bosses with a large picture, by when they can first appear.
        static IEnumerable<int> Bosses()
        {
            yield return NPCID.QueenBee;
            yield return NPCID.BrainofCthulhu;
            yield return NPCID.Deerclops;
            if (Main.hardMode)
            {
                yield return NPCID.QueenSlimeBoss;
                yield return NPCID.PirateShip;
                yield return NPCID.DukeFishron;
            }
            if (NPC.downedMechBossAny) yield return NPCID.Plantera;
            if (NPC.downedPlantBoss)
            {
                yield return NPCID.Golem;
                yield return NPCID.MourningWood;
                yield return NPCID.Pumpking;
                yield return NPCID.Everscream;
                yield return NPCID.SantaNK1;
                yield return NPCID.IceQueen;
            }
            if (NPC.downedGolemBoss)
            {
                yield return NPCID.MoonLordHead;
                yield return NPCID.MoonLordHand;
            }

            // The Old One's Army gets other bosses as the world progresses.
            if (NPC.downedGolemBoss)
            {
                yield return NPCID.DD2DarkMageT3;
                yield return NPCID.DD2OgreT3;
                yield return NPCID.DD2Betsy;
            }
            else if (NPC.downedMechBossAny) yield return NPCID.DD2OgreT2;
            else if (NPC.downedBoss2) yield return NPCID.DD2DarkMageT1;
        }

        // Every world has its own set of pictures for each biome.
        static IEnumerable<int[]> Backgrounds()
        {
            yield return Main.treeMntBGSet1; // the forest looks different in up to 4 parts of the world
            yield return Main.treeMntBGSet2;
            yield return Main.treeMntBGSet3;
            yield return Main.treeMntBGSet4;
            yield return Main.treeBGSet1;
            yield return Main.treeBGSet2;
            yield return Main.treeBGSet3;
            yield return Main.treeBGSet4;
            yield return Main.jungleBG;
            yield return Main.snowMntBG;
            yield return Main.snowBG;
            yield return Main.mushroomBG;
            yield return new[] { Main.oceanBG };
            yield return new[] { 22, 23, 24, 25, 42 }; // mountains far behind the desert, the evil biomes and the Hallow
            yield return Main.cloudBG; // the clouds that cover the sky on some days
            yield return WorldGen.crimson ? Main.crimsonBG : Main.corruptBG;

            BackgroundVariantSet desert = Main.desertBackgroundSet;
            yield return desert.Pure.Backgrounds;
            yield return WorldGen.crimson ? desert.Crimson.Backgrounds : desert.Corrupt.Backgrounds;
            if (!desert.Corrupt.HasAny) yield return new[] { 26, 27 }; // then all infected deserts look the same
            if (!Main.hardMode) yield break;
            yield return new[] { 18, 19 }; // the rainbows
            yield return Main.hallowBG;
            if (WorldGen.hallowBG == 3) yield return new[] { 246, 247 }; // this one has its own mountains
            yield return desert.Hallow.Backgrounds;
        }
    }
}
