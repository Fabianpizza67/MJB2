using CityGame.Pictures;
using UnityEngine;

namespace CityGame.Life.UI
{
    /// <summary>Pictures of players on the pages of the server: a large one above the rows, and small ones in front of a row.</summary>
    public static class PictureRow
    {
        private const float Side = 300f;

        public static float HeightOf(MenuPage page)
        {
            return page.picture > 0 ? Side + 10f : 0f;
        }

        public static void Draw(MenuPage page, float width)
        {
            if (page.picture > 0)
            {
                Rect place = GUILayoutUtility.GetRect(width, Side + 10f);
                GUI.DrawTexture(new Rect(place.x, place.y, place.width, Side), PictureClient.Get(page.picture), ScaleMode.ScaleToFit, true);
            }
        }

        public static void Icon(Rect place, MenuRow row)
        {
            if (row.picture > 0)
            {
                GUI.DrawTexture(place, PictureClient.Get(row.picture), ScaleMode.ScaleToFit, true);
                return;
            }
            ColorUtility.TryParseHtmlString(row.colour, out Color colour);
            // A colour to choose is shown as it is, also a dark one.
            LifeUi.Icon(place, row.icon, row.icon == "swatch" ? colour : LifeUi.OnCard(colour));
        }
    }
}
