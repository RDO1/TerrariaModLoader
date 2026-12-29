// Gets the game's pictures. Textures.Get(Textures.List("Projectile"), number) is
// the same as TextureAssets.Projectile[number].Value, which would need one more
// of the game's libraries to compile.

using System;
using System.Reflection;
using HarmonyLib;
using Microsoft.Xna.Framework.Graphics;
using Terraria.GameContent;

namespace FpsUnlocker
{
    static class Textures
    {
        static readonly PropertyInfo value = AccessTools.Property(List("Projectile").GetType().GetElementType(), "Value");

        public static Array List(string name)
        {
            return (Array)AccessTools.Field(typeof(TextureAssets), name).GetValue(null);
        }

        public static Texture2D Get(Array list, int number)
        {
            return (Texture2D)value.GetValue(list.GetValue(number), null);
        }
    }
}
