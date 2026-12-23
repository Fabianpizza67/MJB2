using System;
using System.Collections.Generic;
using UnityEngine;

namespace CityGame.Vehicles.Screens
{
    /// <summary>The apps on the car's centre screen.</summary>
    public enum CarTile : byte
    {
        Navigation = 0,
        Radio = 1,
        Phone = 2,
        Settings = 3,
        Car = 4,

        /// <summary>Only in police cars; not one of the tiles a player can move or hide.</summary>
        Police = 5
    }

    /// <summary>The player's own choices for car screens, the same in every car and kept on this computer.</summary>
    public static class CarScreenPrefs
    {
        public const float MinBrightness = 0.3f;
        private const string KeyBrightness = "carscreen.brightness";
        private const string KeyTiles = "carscreen.tiles";
        private const string KeyHidden = "carscreen.hidden";
        private const string KeyWarm = "carscreen.warm";

        public static readonly string[] Names = { "Navigation", "Radio", "Phone", "Settings", "Car" };

        private static float brightness = -1f;
        private static List<CarTile> order;
        private static int hidden = -1;
        private static int warm = -1;

        /// <summary>The screens in cars look like the menus and the phone. Off by default: they have their own look.</summary>
        public static bool Warm
        {
            get
            {
                if (warm < 0)
                {
                    warm = PlayerPrefs.GetInt(KeyWarm, 0);
                }
                return warm == 1;
            }
            set
            {
                warm = value ? 1 : 0;
                PlayerPrefs.SetInt(KeyWarm, warm);
            }
        }

        public static float Brightness
        {
            get
            {
                if (brightness < 0f)
                {
                    brightness = Mathf.Clamp(PlayerPrefs.GetFloat(KeyBrightness, 0.85f), MinBrightness, 1f);
                }
                return brightness;
            }
            set
            {
                brightness = Mathf.Clamp(Mathf.Round(value * 20f) / 20f, MinBrightness, 1f);
                PlayerPrefs.SetFloat(KeyBrightness, brightness);
            }
        }

        /// <summary>Every tile in the player's order, hidden ones too.</summary>
        public static IReadOnlyList<CarTile> Order
        {
            get
            {
                if (order == null)
                {
                    order = ReadOrder(PlayerPrefs.GetString(KeyTiles, string.Empty));
                }
                return order;
            }
        }

        /// <summary>"2,0,1,3" to tiles. Unknown and double numbers are skipped, missing ones come at the end.</summary>
        public static List<CarTile> ReadOrder(string text)
        {
            List<CarTile> tiles = new List<CarTile>(Names.Length);
            foreach (string part in text.Split(','))
            {
                if (int.TryParse(part, out int tile) && tile >= 0 && tile < Names.Length && !tiles.Contains((CarTile)tile))
                {
                    tiles.Add((CarTile)tile);
                }
            }
            for (int i = 0; i < Names.Length; i++)
            {
                if (!tiles.Contains((CarTile)i))
                {
                    tiles.Add((CarTile)i);
                }
            }
            return tiles;
        }

        public static void MoveUp(int index)
        {
            if (index <= 0 || index >= Order.Count)
            {
                return;
            }
            CarTile moved = order[index];
            order[index] = order[index - 1];
            order[index - 1] = moved;
            PlayerPrefs.SetString(KeyTiles, string.Join(",", order.ConvertAll(t => ((int)t).ToString())));
        }

        /// <summary>Settings can never be hidden: there would be no way back.</summary>
        public static bool IsHidden(CarTile tile)
        {
            if (hidden < 0)
            {
                hidden = PlayerPrefs.GetInt(KeyHidden, 0);
            }
            return tile != CarTile.Settings && (hidden & (1 << (int)tile)) != 0;
        }

        public static void SetHidden(CarTile tile, bool hide)
        {
            int bit = 1 << (int)tile;
            hidden = IsHidden(tile) == hide ? hidden : hide ? hidden | bit : hidden & ~bit;
            PlayerPrefs.SetInt(KeyHidden, hidden);
        }

        /// <summary>Forgets the cached values (tests change PlayerPrefs underneath).</summary>
        public static void Reload()
        {
            brightness = -1f;
            order = null;
            hidden = -1;
            warm = -1;
        }
    }
}
