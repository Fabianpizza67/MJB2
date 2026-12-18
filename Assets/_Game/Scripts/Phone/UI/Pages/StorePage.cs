using UnityEngine;

namespace CityGame.Phones.UI
{
    /// <summary>The app store: everything in the registry that is not hidden. Apps can be removed and installed again, all free.</summary>
    public sealed class StorePage : PhonePage
    {
        private const float CardHeight = 72f;

        private float scroll;

        public override string Title => "App store";

        public override void Draw(Rect area)
        {
            float width = area.width - 2f * Pad;
            int shown = 0;
            for (int i = 0; i < PhoneApps.All.Length; i++)
            {
                shown += PhoneApps.All[i].hidden ? 0 : 1;
            }
            scroll = Ui.BeginList(area, scroll, shown * (CardHeight + Gap));
            float y = 0f;
            for (int i = 0; i < PhoneApps.All.Length; i++)
            {
                PhoneAppInfo app = PhoneApps.All[i];
                if (app.hidden)
                {
                    continue;
                }
                if (Ui.Near(y, CardHeight))
                {
                    DrawApp(app, new Rect(Pad, y, width, CardHeight));
                }
                y += CardHeight + Gap;
            }
            Ui.EndList();
        }

        private void DrawApp(PhoneAppInfo app, Rect card)
        {
            Ui.Card(card, Theme.card);
            Rect icon = new Rect(card.x + 10f, card.y + 13f, 46f, 46f);
            Ui.Card(icon, Theme.contrast ? Color.black : PhoneTheme.Rgb(app.colour), 12f);
            Ui.Picture(new Rect(icon.x + 8f, icon.y + 8f, 30f, 30f), PhoneIcons.Get(app.icon), Color.white);
            Ui.Label(new Rect(icon.xMax + 10f, card.y + 10f, card.width - 160f, 22f), app.name, Theme.label);
            bool fits = !app.needsCar || PhoneClient.Fitting.Contains(app.id);
            Ui.Label(new Rect(icon.xMax + 10f, card.y + 32f, card.width - 76f, 32f), fits ? app.about : PhoneApps.NeedsCarText, Theme.small);
            if (!fits || app.fixedApp)
            {
                return;
            }
            bool installed = PhoneClient.Installed.Contains(app.id);
            if (Ui.Button(new Rect(card.xMax - 88f, card.y + 6f, 80f, 30f), installed ? "Remove" : "Get", !installed))
            {
                PhoneClient.AskText(installed ? PhoneOp.RemoveApp : PhoneOp.InstallApp, app.id);
            }
        }
    }
}
