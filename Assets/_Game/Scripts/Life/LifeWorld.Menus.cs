using System;
using System.Collections.Generic;
using UnityEngine;

namespace CityGame.Life
{
    /// <summary>Pages of the server: every page is made anew from what is true now, and every choice is checked anew.</summary>
    public sealed partial class LifeWorld
    {
        /// <summary>What a kind of page needs.</summary>
        public sealed class Menu
        {
            /// <summary>Null when this player may see it now (at the counter, on duty, ...), else why not.</summary>
            public Func<LifePlayer, string, string> check;
            public Func<LifePlayer, string, MenuPage> make;

            /// <summary>Does what was chosen (page argument, choice, typed text) and says what came of it.</summary>
            public Func<LifePlayer, string, string, string, string> act;
        }

        private readonly Dictionary<string, Menu> menus = new Dictionary<string, Menu>();

        /// <summary>Set by an act: go on with this page instead of the same one. "" closes the window.</summary>
        private string goTo;

        public void GoTo(string key)
        {
            goTo = key;
        }

        public void AddMenu(string kind, Func<LifePlayer, string, string> check, Func<LifePlayer, string, MenuPage> make, Func<LifePlayer, string, string, string, string> act)
        {
            if (menus.ContainsKey(kind))
            {
                Debug.LogError("Two menus are called \"" + kind + "\": the first one cannot be opened any more.");
            }
            menus[kind] = new Menu { check = check, make = make, act = act };
        }

        private static string KindOf(string key, out string rest)
        {
            int at = key.IndexOf(':');
            rest = at < 0 ? string.Empty : key.Substring(at + 1);
            return at < 0 ? key : key.Substring(0, at);
        }

        /// <summary>A page like "cafe" or "plate:AB-12-C". Null with the reason in <paramref name="no"/> when it cannot be shown.</summary>
        public MenuPage Open(ulong clientId, string key, out string no)
        {
            LifePlayer player = Player(clientId);
            string kind = KindOf(key ?? string.Empty, out string rest);
            if (player == null || !menus.TryGetValue(kind, out Menu menu))
            {
                no = "Not now.";
                return null;
            }
            no = WhyBuilding(player, kind) ?? menu.check?.Invoke(player, rest);
            if (no != null)
            {
                return null;
            }
            MenuPage page = menu.make(player, rest);
            page.key = key;
            page.serial = ++player.pageSerial;
            player.page = key;
            return page;
        }

        public const string InBuildMode = "Leave build mode first: press {Placing/Build}.";

        /// <summary>Closets, kitchens and shelves stay shut for who is moving them around.</summary>
        private static string WhyBuilding(LifePlayer player, string menu)
        {
            return player.building != 0 && CityGame.Housing.HousingWorld.IsUse(menu) ? InBuildMode : null;
        }

        /// <summary>Somebody chose something on the page they saw last. Null with a reason when nothing is to be shown any more.</summary>
        public MenuPage Choose(ulong clientId, string key, int serial, string act, string typed, out string answer)
        {
            LifePlayer player = Player(clientId);
            answer = null;
            if (player == null || player.page != key || player.pageSerial != serial)
            {
                // A second click on a page that was already used.
                return null;
            }
            string kind = KindOf(key, out string rest);
            Menu menu = menus[kind];
            answer = WhyBuilding(player, kind) ?? menu.check?.Invoke(player, rest);
            if (answer != null)
            {
                return null;
            }
            goTo = key;
            player.pageSerial++;
            answer = menu.act(player, rest, act, typed) ?? string.Empty;
            string next = goTo;
            if (next.Length == 0)
            {
                return new MenuPage { key = key, close = true, answer = answer, serial = player.pageSerial };
            }
            MenuPage page = Open(clientId, next, out string no);
            if (page == null)
            {
                return new MenuPage { key = key, close = true, answer = answer.Length > 0 ? answer : no, serial = player.pageSerial };
            }
            page.answer = answer;
            return page;
        }
    }
}
