// Settings: the .cfg file of a mod, next to its DLL in the Mods folder.
//
// A mod has a class with a field for each setting, and a text with their normal values:
//
//     # How bright the light is, in percent.
//     Brightness = 100
//
// Read fills in the fields, with the values from the file where it has some. Write then makes
// the file again from the text, so new settings show up, and the values you set are kept.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;

namespace TerrariaModLoader
{
    public static class Settings
    {
        static readonly Regex line = new Regex(@"^[ \t]*(\w+)[ \t]*=[ \t]*(.*?)[ \t\r]*$", RegexOptions.Multiline); // name = value

        public static void Read(Type config, string text)
        {
            Fill(config, text);
            string path = PathOf(config);
            try
            {
                if (File.Exists(path)) Fill(config, File.ReadAllText(path));
            }
            catch (Exception e)
            {
                Loader.Log("Can't read " + path + ": " + e.Message);
            }
        }

        public static void Write(Type config, string text)
        {
            string path = PathOf(config);
            try
            {
                File.WriteAllText(path, line.Replace(text, found => found.Groups[1].Value + " = " + ValueOf(config, found.Groups[1].Value)));
            }
            catch (Exception e)
            {
                Loader.Log("Can't write " + path + ": " + e.Message);
            }
            Loader.Log(config.Namespace + ": " + string.Join(" ", Values(text).Keys.Select(name => name + "=" + ValueOf(config, name))));
        }

        // All lines that say "name = value".
        public static Dictionary<string, string> Values(string text)
        {
            var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (Match found in line.Matches(text)) values[found.Groups[1].Value] = found.Groups[2].Value;
            return values;
        }

        static void Fill(Type config, string text)
        {
            foreach (KeyValuePair<string, string> setting in Values(text))
            {
                FieldInfo field = config.GetField(setting.Key, BindingFlags.Public | BindingFlags.Static | BindingFlags.IgnoreCase);
                try
                {
                    if (field != null) field.SetValue(null, Convert.ChangeType(setting.Value, field.FieldType, CultureInfo.InvariantCulture));
                }
                catch (Exception)
                {
                    Loader.Log(config.Namespace + ": can't use " + setting.Key + " = " + setting.Value);
                }
            }
        }

        static string ValueOf(Type config, string name)
        {
            object value = config.GetField(name).GetValue(null);
            return value is bool ? value.ToString().ToLowerInvariant() : Convert.ToString(value, CultureInfo.InvariantCulture);
        }

        static string PathOf(Type config)
        {
            return Path.ChangeExtension(config.Assembly.Location, ".cfg");
        }
    }
}
