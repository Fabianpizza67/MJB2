using System;

namespace CityGame.Pictures.UI
{
    /// <summary>
    /// Rows of a page that this computer does itself instead of the server: their choice starts with "client:". When it is done the page that they stood on is opened again.
    /// </summary>
    public static class ClientActs
    {
        private const string Front = "client:";

        /// <summary>True when it was one of them.</summary>
        public static bool Run(string act, string page, bool phone)
        {
            if (act == null || !act.StartsWith(Front, StringComparison.Ordinal))
            {
                return false;
            }
            if (!phone)
            {
                Life.UI.LifeWindow.Close();
            }
            if (act == "client:upload")
            {
                PicturePicker.Show(phone ? null : page);
            }
            else if (act == "client:drafts")
            {
                Clothing.UI.ClothEditor.Drafts();
            }
            else if (act.StartsWith("client:design ", StringComparison.Ordinal))
            {
                Clothing.UI.ClothEditor.New(act.Substring(14));
            }
            else if (act.StartsWith("client:look ", StringComparison.Ordinal))
            {
                Clothing.UI.ClothEditor.Look(act.Substring(12));
            }
            return true;
        }
    }
}
