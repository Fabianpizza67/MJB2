using CityGame.Core;
using System;
using CityGame.Core.EditorTools;
using CityGame.Phones.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.Phones.EditorTools
{
    /// <summary>The phone's screens without a running game: shape on every monitor, times, links, icons, map areas and keys.</summary>
    public static class SelfTestsPhoneScreens
    {
        public static void Run()
        {
            Shape();
            Texts();
            Links();
            Pictures();
            Keys();
            Look();
        }

        private static void Check(bool good, string what)
        {
            SelfTests.Check(good, "phone screen: " + what);
        }

        private static void Shape()
        {
            Vector2[] screens = { new Vector2(1280, 720), new Vector2(1920, 1080), new Vector2(2560, 1080), new Vector2(3440, 1440), new Vector2(5120, 1440), new Vector2(1440, 900) };
            bool shape = true;
            bool inside = true;
            for (int i = 0; i < screens.Length; i++)
            {
                for (float scale = 0.75f; scale <= 1.41f; scale += 0.05f)
                {
                    Rect r = PhoneWindow.Place(screens[i].x, screens[i].y, scale, out float unit);
                    shape &= Mathf.Abs(r.width / r.height - PhoneWindow.Width / PhoneWindow.Height) < 0.001f;
                    inside &= r.xMin >= 0f && r.yMin >= 0f && r.xMax <= screens[i].x && r.yMax <= screens[i].y && screens[i].x - r.xMax < 20f * unit;
                }
            }
            Check(shape, "always the same shape, on 16:10, 16:9, 21:9 and 32:9, at every size");
            Check(inside, "always at the right edge and completely on the screen");
            Rect normal = PhoneWindow.Place(1920f, 1080f, 1f, out _);
            Rect wide = PhoneWindow.Place(5120f, 1080f, 1f, out _);
            Check(normal.size == wide.size && Mathf.Abs((1920f - normal.xMax) - (5120f - wide.xMax)) < 0.01f, "the same size and place from the edge on ultrawide");
            Check(PhoneWindow.Place(1920f, 1080f, 1.2f, out _).height > normal.height * 1.1f, "the size follows the UI size setting");
        }

        private static void Texts()
        {
            DateTime now = new DateTime(2030, 5, 6, 12, 0, 0, DateTimeKind.Local);
            long today = new DateTimeOffset(now.AddHours(-2)).ToUnixTimeSeconds();
            Check(PhoneFormat.When(today, now) == "10:00" && PhoneFormat.When(today - 2 * 86400, now) == "4 May 10:00", "times: today without a date, older with one");
            Check(PhoneFormat.Length(65) == "1:05" && PhoneFormat.Length(3600) == "60:00", "times: the call timer");
            Check(PhoneFormat.Line("one\ntwo", 10) == "one" && PhoneFormat.Line("abcdefgh", 4) == "abcd..." && PhoneFormat.Line("abc\ud83d\ude00de", 4) == "abc...",
                "lists: first line, cut short, never through an emoji");
        }

        private static void Links()
        {
            Check(PhoneRadio.Check("https://example.com/a.mp3", out _) != null && PhoneRadio.Check(" http://example.com/live ", out _) != null, "radio: web links are fine");
            Check(PhoneRadio.Check("file:///c:/secret.mp3", out _) == null && PhoneRadio.Check("nonsense", out _) == null && PhoneRadio.Check("", out string empty) == null
                && !string.IsNullOrEmpty(empty), "radio: files, nonsense and nothing are refused with a reason");
            Check(PhoneRadio.TypeOf(new Uri("https://example.com/A.OGG?x=1")) == AudioType.OGGVORBIS && PhoneRadio.TypeOf(new Uri("https://example.com/live")) == AudioType.MPEG,
                "radio: ogg by its name, anything else as mp3");
        }

        private static void Pictures()
        {
            bool all = true;
            for (int i = 0; i < PhoneApps.All.Length; i++)
            {
                all &= PhoneApps.All[i].hidden || PhoneIcons.Get(PhoneApps.All[i].icon) != null;
            }
            Check(all, "icons: every app has one");
            bool places = true;
            foreach (MapPlace p in MapPlaces.Places)
            {
                places &= PhoneMap.Bounds.Contains(p.at);
            }
            Check(places, "maps: every named place is on the map");
        }

        /// <summary>Every text of the menus and the phone can be read on what is behind it, and every window fits on a small laptop.</summary>
        private static void Look()
        {
            foreach (UiPalette c in new[] { UiPalette.Warm, UiPalette.WarmNight, UiPalette.Contrast })
            {
                Color[,] pairs =
                {
                    { c.text, c.panel }, { c.text, c.card }, { c.text, c.over }, { c.faint, c.panel }, { c.faint, c.card }, { c.warn, c.panel }, { c.warn, c.card }, { c.text, c.mine },
                    { c.onAccent, c.accentOver }, { c.onAccent, c.accentDown }
                };
                float worst = 21f;
                for (int i = 0; i < pairs.GetLength(0); i++)
                {
                    worst = Mathf.Min(worst, UiPalette.Ratio(pairs[i, 0], pairs[i, 1]));
                }
                Check(worst >= 4.5f, "look: texts have enough contrast (worst " + worst.ToString("0.0") + ")");
                // The orange of the admin app is a little lighter than what small letters ask for. Buttons have short words in large letters: 3 is the rule for those.
                float button = UiPalette.Ratio(c.onAccent, c.accent);
                Check(button >= 4f, "look: the words on a button can be read (" + button.ToString("0.0") + ")");
            }
            Check(UiTheme.ScaleFor(3440f, 1440f, 1f, 860f, 640f) == UiTheme.ScaleFor(2560f, 1440f, 1f, 860f, 640f), "look: menus are the same size on ultrawide as on 16:9");
            Check(UiTheme.ScaleFor(1366f, 768f, 1f, 860f, 640f) >= 0.85f && UiTheme.ScaleFor(1366f, 768f, 1.4f, 860f, 640f) * 640f <= 768f, "look: menus stay readable and fit on a small laptop, also at the largest size");
            Check(PhoneTheme.NightAt(-1f, false) && !PhoneTheme.NightAt(1f, true) && PhoneTheme.NightAt(0f, true) && !PhoneTheme.NightAt(0f, false), "look: the phone is dark after sunset and does not flicker around it");
        }

        private static void Keys()
        {
            InputActionAsset controls = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/_Game/Settings/Controls.inputactions");
            InputActionMap map = controls.FindActionMap("Phone");
            string[] names = { "OpenPhone", "UseMouse", "Navigate", "Confirm", "Back", "Scroll" };
            bool all = map != null;
            for (int i = 0; all && i < names.Length; i++)
            {
                all &= map.FindAction(names[i]) != null;
            }
            Check(all, "keys: every phone action exists");
            string key = map.FindAction("OpenPhone").bindings[0].path;
            bool free = true;
            foreach (InputActionMap other in controls.actionMaps)
            {
                foreach (InputBinding binding in other.bindings)
                {
                    free &= other == map || !string.Equals(binding.path, key, StringComparison.OrdinalIgnoreCase);
                }
            }
            Check(free, "keys: the key that opens the phone is used for nothing else (" + key + ")");
        }
    }
}
