using System;
using CityGame.Characters;
using CityGame.Core;
using UnityEngine;

namespace CityGame.Life.UI
{
    /// <summary>
    /// The mirror beside the pages for changing clothes: the player's own character, slowly turning, because nobody sees themselves in this game. It is
    /// a small picture of the hidden studio, and costs nothing while no such page is open.
    /// </summary>
    public static class MirrorPane
    {
        /// <summary>What it needs beside the window.</summary>
        public const float Width = 300f;
        private const float Gap = 14f;
        private const float DegreesPerSecond = 32f;
        private const float LookEvery = 0.2f;

        private static RenderTexture picture;
        private static float lookAt;

        private static bool Wanted(MenuPage page)
        {
            return page != null && PlayerCharacter.Local != null && (page.key.StartsWith("fitroom:", StringComparison.Ordinal) || page.key.StartsWith("clothes", StringComparison.Ordinal));
        }

        /// <summary>How much wider the window is with the mirror; 0 without.</summary>
        public static float Extra(MenuPage page)
        {
            return Wanted(page) ? Width + Gap : 0f;
        }

        /// <summary>Every frame while a page is open.</summary>
        public static void Tick(MenuPage page)
        {
            if (!Wanted(page))
            {
                Hide();
                return;
            }
            CharacterStudio studio = CharacterStudio.Get();
            if (picture == null)
            {
                picture = new RenderTexture(384, 672, 16, RenderTextureFormat.ARGB32) { name = "Mirror", antiAliasing = 1 };
                studio.SetFraming(0f);
                studio.SetMirror(picture);
                lookAt = 0f;
            }
            studio.Turn(DegreesPerSecond * Time.unscaledDeltaTime);
            if (Time.unscaledTime >= lookAt)
            {
                lookAt = Time.unscaledTime + LookEvery;
                studio.SetLooks(PlayerCharacter.Local.Looks);
            }
        }

        public static void Hide()
        {
            if (picture == null)
            {
                return;
            }
            CharacterStudio.Get().SetMirror(null);
            picture.Release();
            UnityEngine.Object.Destroy(picture);
            picture = null;
        }

        /// <summary>Left of the window.</summary>
        public static void Draw(Rect window)
        {
            if (picture == null)
            {
                return;
            }
            float tall = Width * picture.height / picture.width;
            Rect place = new Rect(window.x - Gap - Width, window.y + (window.height - tall) * 0.5f, Width, tall);
            UiTheme.Panel(place, 14f);
            GUI.DrawTexture(new Rect(place.x + 8f, place.y + 8f, place.width - 16f, place.height - 16f), picture, ScaleMode.ScaleAndCrop, false);
        }
    }
}
