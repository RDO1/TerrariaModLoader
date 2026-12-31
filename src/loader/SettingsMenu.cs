// Settings menu: a page with the settings of all mods, made of the game's own parts, so it looks
// like its Controls page.
//
// F6 or the button "Mods" opens it, in a world and on the title screen. It has a row for every
// setting that Settings.cs knows, with the text from the .cfg file as its description. A change
// works at once, and goes into the .cfg files when the page closes.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent.UI.Elements;
using Terraria.GameInput;
using Terraria.Localization;
using Terraria.Testing;
using Terraria.UI;
using Terraria.UI.Gamepad;

namespace TerrariaModLoader
{
    class SettingsMenu : UIState, IHaveBackButtonCommand
    {
        const int Open = 10, Close = 11, Click = 12; // sounds
        const int Title = 0, TitleSettings = 11, Page = 888; // what the title screen shows

        static readonly Color blue = new Color(33, 43, 79) * 0.8f;
        static readonly Color[] tints = { Color.Goldenrod, Color.Green, Color.HotPink, Color.Turquoise }; // one for each mod

        static int before;           // what the title screen showed before
        static bool inventoryBefore; // whether the inventory was open before

        readonly UIText description = new UIText("Point at a setting to see what it does.", 0.8f);
        int sliders;

        static SettingsMenu Current
        {
            get { return (Main.gameMenu ? Main.MenuUI : Main.InGameUI).CurrentState as SettingsMenu; }
        }

        static void Toggle()
        {
            if (Current != null) Current.HandleBackButtonUsage();
            else if (!Main.gameMenu)
            {
                SoundEngine.PlaySound(Open);
                inventoryBefore = Main.playerInventory;
                IngameFancyUI.OpenUIState(new SettingsMenu());
            }
            else if (Main.menuMode == Title || Main.menuMode == TitleSettings)
            {
                SoundEngine.PlaySound(Open);
                before = Main.menuMode;
                Main.menuMode = Page;
                Main.MenuUI.SetState(new SettingsMenu());
            }
        }

        // Closes the page. The game also calls this, for the back button of a controller.
        public void HandleBackButtonUsage()
        {
            Main.menuMode = before;
            IngameFancyUI.Close();
            if (!Main.gameMenu) Main.playerInventory = inventoryBefore;
        }

        public override void OnDeactivate()
        {
            Settings.Save();
        }

        public override void OnInitialize()
        {
            // The same sizes as the Controls page.
            var page = new UIElement { HAlign = 0.5f };
            page.Width.Set(0f, 0.8f);
            page.MaxWidth.Set(600f, 0f);
            page.Top.Set(220f, 0f);
            page.Height.Set(-200f, 1f);
            Append(page);

            var panel = new UIPanel { BackgroundColor = blue };
            panel.Width.Set(0f, 1f);
            panel.Height.Set(-110f, 1f);
            page.Append(panel);

            UIList list = NewList(20f);
            list.Width.Set(-25f, 1f);
            list.Height.Set(-105f, 1f);
            list.Top.Set(12f, 0f);
            panel.Append(list);
            var bar = new UIScrollbar { HAlign = 1f };
            bar.Height.Set(-125f, 1f);
            bar.Top.Set(18f, 0f);
            panel.Append(bar);
            list.SetScrollbar(bar);

            description.IsWrapped = true;
            description.TextOriginX = 0f;
            description.VAlign = 1f;
            description.Width.Set(0f, 1f);
            description.Height.Set(84f, 0f);
            panel.Append(description);

            foreach (Settings.Group group in Settings.Groups) list.Add(NewGroup(group, tints[list.Count % tints.Length]));

            var name = new UITextPanel<string>("Mod Settings", 0.7f, true) { HAlign = 0.5f, BackgroundColor = new Color(73, 94, 171) };
            name.Top.Set(-45f, 0f);
            name.SetPadding(15f);
            page.Append(name);

            var back = new UITextPanel<string>("Back", 0.7f, true) { HAlign = 0.5f, VAlign = 1f };
            back.Width.Set(-10f, 0.5f);
            back.Height.Set(50f, 0f);
            back.Top.Set(-45f, 0f);
            back.OnMouseOver += (e, element) => { SoundEngine.PlaySound(Click); back.BackgroundColor = new Color(73, 94, 171); };
            back.OnMouseOut += (e, element) => back.BackgroundColor = new Color(63, 82, 151) * 0.7f;
            back.OnLeftClick += (e, element) => HandleBackButtonUsage();
            page.Append(back);
        }

        static UIList NewList(float padding)
        {
            return new UIList { ListPadding = padding, ManualSortMethod = items => { } }; // keeps the order
        }

        // A mod with its settings.
        UIElement NewGroup(Settings.Group group, Color tint)
        {
            Color color = Color.Lerp(blue, tint, 0.18f);
            var panel = new UIPanel { BackgroundColor = color.MultiplyRGBA(new Color(111, 111, 111)), VAlign = 1f };
            panel.Width.Set(0f, 1f);
            panel.Height.Set(-16f, 1f);
            UIList rows = NewList(5f);
            rows.OverflowHidden = false;
            rows.Width.Set(0f, 1f);
            rows.Height.Set(-8f, 1f);
            rows.VAlign = 1f;
            panel.Append(rows);
            foreach (Settings.Setting setting in group.Settings) rows.Add(NewRow(setting, color));

            var whole = new UIElement();
            whole.Width.Set(0f, 1f);
            whole.Height.Set(rows.Count * 35f + 46f, 0f);
            whole.Append(panel);
            whole.Append(new UITextPanel<string>(group.Name, 0.7f) { HAlign = 0.5f });
            return whole;
        }

        // A switch, or a slider that stops at each possible value.
        UIElement NewRow(Settings.Setting setting, Color color)
        {
            string name = Regex.Replace(setting.Name, "(?<=[a-z])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z]{2})", " ");
            UIElement row;
            if (setting.Value is bool)
            {
                row = new UIKeybindingToggleListItem(() => name, () => (bool)setting.Value, color);
                row.OnLeftClick += (e, element) => { SoundEngine.PlaySound(Click); setting.Value = !(bool)setting.Value; };
            }
            else
            {
                float last = setting.Choices.Length - 1;
                bool fine = last > Slider.BarWidth; // too many choices for the mouse, so you can also type it
                row = new Slider(() => fine ? name : name + ": " + setting.Value, () => setting.Choice / last,
                    place => setting.Value = setting.Choices[(int)Math.Round(place * last)], ++sliders, color);
                if (fine) row.Append(new NumberBox(setting));
            }
            row.Width.Set(0f, 1f);
            row.Height.Set(30f, 0f);
            row.OnMouseOver += (e, element) => description.SetText(setting.Description);
            return row;
        }

        // The game's own slider only moves while you use a controls profile that you can edit, so this moves it.
        class Slider : UIKeybindingSliderItem
        {
            public const float BarWidth = 168f;
            readonly Action<float> move;
            readonly int number;

            public Slider(Func<string> text, Func<float> place, Action<float> move, int number, Color color)
                : base(text, place, null, null, number, color)
            {
                this.move = move;
                this.number = number;
            }

            protected override void DrawSelf(SpriteBatch batch)
            {
                base.DrawSelf(batch);
                if (Main.mouseLeft && IngameOptions.rightLock == number) // the one that is held, with the left side of its bar in valuePosition
                    move(MathHelper.Clamp((Main.mouseX - IngameOptions.valuePosition.X - 5f) / BarWidth, 0f, 1f));
            }
        }

        // Click it, type a number, and press Enter or click somewhere else.
        class NumberBox : UIPanel
        {
            readonly Settings.Setting setting;
            readonly UISearchBar text = new UISearchBar(LocalizedText.Empty, 0.8f) { IgnoresMouseInteraction = true };
            string number;

            public NumberBox(Settings.Setting setting)
            {
                this.setting = setting;
                HAlign = 1f;
                Left.Set(-195f, 0f);
                Width.Set(60f, 0f);
                Height.Set(0f, 1f);
                SetPadding(0f);
                text.Width.Set(0f, 1f);
                text.Height.Set(0f, 1f);
                text.OnContentsChanged += typed =>
                {
                    number = string.Concat(typed.Where(char.IsDigit).Take(4));
                    if (number != typed) text.SetContents(number);
                };
                text.SetContents(setting.Value.ToString());
                text.OnStartTakingInput += () => text.SetContents("");
                text.OnEndTakingInput += Use;
                OnLeftMouseDown += (e, element) => { if (!text.IsWritingText) text.ToggleTakingText(); };
                Append(text);
            }

            // Takes the number, or the next one that is possible. The page may be closing, so this also saves it.
            void Use()
            {
                if (number == "") return;
                int typed = int.Parse(number);
                setting.Value = setting.Choices.Cast<int>().Where(choice => choice >= typed).DefaultIfEmpty(typed).First();
                Settings.Save();
            }

            public override void Update(GameTime time)
            {
                if (text.IsWritingText && Main.mouseLeft && !IsMouseHovering) text.ToggleTakingText();
                if (!text.IsWritingText) text.SetContents(setting.Value.ToString());
                base.Update(time);
            }
        }

        public override void Draw(SpriteBatch batch)
        {
            base.Draw(batch);
            UILinkPointNavigator.Shortcuts.BackButtonCommand = 7; // calls HandleBackButtonUsage
        }

        // Makes the page once on the loading screen, and compiles the code of its parts. .NET would do that
        // when you open it for the first time, which made one frame of up to 20 ms.
        [HarmonyPatch(typeof(Player.Hooks), "EnterWorld")]
        static class MakeEarly
        {
            static bool done;

            static void Postfix(int playerIndex)
            {
                if (done || Main.dedServ || playerIndex != Main.myPlayer) return;
                done = true;
                try
                {
                    var page = new SettingsMenu();
                    page.Activate();
                    page.ExecuteRecursively(part => Net10.Compile(part.GetType()));
                }
                catch (Exception e)
                {
                    Loader.Log("Couldn't make the settings page early: " + e.Message);
                }
            }
        }

        // Where the game looks at its own keys, F7 to F11.
        [HarmonyPatch(typeof(Main), "DoUpdate_F7_ToggleGraphicsDiagnostics")]
        static class Key
        {
            static bool wasDown;

            static void Postfix()
            {
                bool down = Main.keyState.IsKeyDown(Keys.F6);
                if (down && !wasDown && !Main.drawingPlayerChat && !Main.editSign && !Main.editChest) Toggle();
                wasDown = down;
            }
        }

        // The game stops for this page like for its Controls page, so you can take your time.
        [HarmonyPatch(typeof(Main), "CanPauseGame")]
        static class Pause
        {
            static void Postfix(ref bool __result)
            {
                if (Main.netMode == 0 && Current != null) __result = true;
            }
        }

        // The game draws its F7 chart last, on top of this page. While the page is open, this draws it before
        // the whole interface instead.
        [HarmonyPatch(typeof(Main), "DrawInterface")]
        static class ChartBehind
        {
            static void Prefix()
            {
                if (Current == null || Main.drawDiag == 0) return;
                PlayerInput.SetZoom_Unscaled();
                Main.spriteBatch.Begin(SpriteSortMode.Deferred, null);
                DetailedFPS.Draw();
                Main.spriteBatch.End();
            }
        }

        [HarmonyPatch(typeof(Main), "DoDraw")]
        static class ChartOnTop
        {
            static void DrawChart()
            {
                if (Current == null) DetailedFPS.Draw();
            }

            static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code)
            {
                return code.MethodReplacer(AccessTools.Method(typeof(DetailedFPS), "Draw"), AccessTools.Method(typeof(ChartOnTop), "DrawChart"));
            }
        }

        // In a world: next to the game's Settings button.
        [HarmonyPatch(typeof(Main), "DrawInterface_29_SettingsButton")]
        static class ButtonInWorld
        {
            static void Prefix()
            {
                if (!Main.playerInventory && !Main.ingameOptionsWindow && !Main.LocalPlayer.dead) return;
                int x, y;
                Main.RefreshSettingsButtonStatus(out x, out y);
                DrawButton(x - 95, y);
            }
        }

        // On the title screen: in the same corner. The game draws its version number just before the cursor.
        [HarmonyPatch(typeof(Main), "DrawVersionNumber")]
        static class ButtonOnTitle
        {
            static void Prefix()
            {
                if (Main.menuMode == Title || Main.menuMode == TitleSettings) DrawButton(Main.screenWidth - 60, Main.screenHeight - 20);
            }
        }

        static bool pointedAt;
        static float size = 0.8f;

        static void DrawButton(int x, int y)
        {
            // With a controller, the game would press this button together with its own.
            if (!PlayerInput.UsingGamepad) Main.DrawSettingButton(ref pointedAt, ref size, x, y, "Mods", "Mods", Toggle);
        }
    }
}
