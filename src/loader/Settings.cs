// Settings: the .cfg file of a mod, next to its DLL in the Mods folder.
//
// A mod has a class with a field for each setting, and a text with their normal values:
//
//     # How bright the light is, in percent.
//     Brightness = 100
//
// Read fills in the fields, with the values from the file where it has some. Write then makes
// the file again from the text, so new settings show up, and the values you set are kept.
//
// SettingsMenu.cs shows the settings in the game. Each needs to say which values it can have there,
// with [Range] or [Choices], unless it can only be true or false.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;

namespace TerrariaModLoader
{
    // The values that a setting can have.
    [AttributeUsage(AttributeTargets.Field)]
    public class ChoicesAttribute : Attribute
    {
        public readonly object[] All;
        public ChoicesAttribute(params object[] all) { All = all; }
    }

    // From least to most, and 0 if that turns it off.
    public class RangeAttribute : ChoicesAttribute
    {
        public RangeAttribute(int least, int most, int step, bool zero = false)
            : base((zero ? new[] { 0 } : new int[0]).Concat(Enumerable.Range(0, (most - least) / step + 1).Select(i => least + i * step)).Cast<object>().ToArray()) { }
    }

    public static class Settings
    {
        // For the menu: a mod with its settings.
        public class Group
        {
            public string Name;
            public List<Setting> Settings = new List<Setting>();
            public Action Save;
        }

        public class Setting
        {
            public string Name, Description;
            public object[] Choices;
            public Func<object> Get;
            public Action<object> Set;

            public object Value
            {
                get { return Get(); }
                set
                {
                    if (value.Equals(Get())) return;
                    Set(value);
                    changed = true;
                }
            }

            // Which of the choices it is now, or the closest one below it.
            public int Choice
            {
                get
                {
                    int same = Array.IndexOf(Choices, Value);
                    return same >= 0 || Value is string ? same : Math.Max(0, Array.FindLastIndex(Choices, c => Convert.ToSingle(c) <= Convert.ToSingle(Value)));
                }
            }
        }

        public static readonly List<Group> Groups = new List<Group>();
        static bool changed;

        // After changes in the menu.
        public static void Save()
        {
            if (changed) foreach (Group group in Groups) group.Save();
            changed = false;
        }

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
            Groups.Add(NewGroup(config, text));
        }

        static Group NewGroup(Type config, string text)
        {
            var group = new Group { Name = config.Namespace, Save = () => Write(config, text) };
            string description = "";
            foreach (string part in text.Split('\n'))
            {
                Match found = line.Match(part);
                if (found.Success)
                {
                    FieldInfo field = config.GetField(found.Groups[1].Value);
                    var choices = (ChoicesAttribute)Attribute.GetCustomAttribute(field, typeof(ChoicesAttribute));
                    group.Settings.Add(new Setting
                    {
                        Name = field.Name,
                        Description = description.Split(new[] { "\n\n" }, StringSplitOptions.None)[0].Replace('\n', ' '),
                        Choices = choices == null ? null : choices.All,
                        Get = () => field.GetValue(null),
                        Set = value => field.SetValue(null, Convert.ChangeType(value, field.FieldType)),
                    });
                }
                // The lines above it that start with #. A line with only # ends the part for the menu.
                description = part.StartsWith("#") ? (description + "\n" + part.Substring(1).Trim()).TrimStart() : "";
            }
            return group;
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
