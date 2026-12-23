using UnityEngine;

namespace CityGame.Phones.UI
{
    /// <summary>
    /// The app of one car brand, the same page for every brand: pick one of your cars, lock or unlock it, find it, warm it up and let it
    /// open when you walk up to it. The server checks everything; this page only asks and shows what came back.
    /// </summary>
    public sealed class BrandPage : PhonePage
    {
        private const float AskSeconds = 2f;
        private const float MapHeight = 210f;
        private const float MetresShown = 70f;

        private readonly PhoneAppInfo app;
        private PhoneBrandCarsView cars;
        private long chosen;
        private float nextAsk;
        private readonly CityMapView map = new CityMapView((PhoneWindow.Width - 2f * PhoneWindow.Bezel - 2f * Pad) / (2f * MetresShown));
        private float scroll;

        public BrandPage(PhoneAppInfo app)
        {
            this.app = app;
        }

        public override string Title => app.name;

        public override void Opened()
        {
            base.Opened();
            nextAsk = 0f;
        }

        public override void Draw(Rect area)
        {
            if (Time.unscaledTime >= nextAsk)
            {
                nextAsk = Time.unscaledTime + AskSeconds;
                PhoneClient.AskText(PhoneOp.BrandCars, app.id);
            }
            if (PhoneClient.BrandCars != cars)
            {
                cars = PhoneClient.BrandCars;
            }
            if (cars == null || cars.app != app.id)
            {
                Ui.Label(area, "Looking for your cars...", Theme.centre);
                return;
            }
            if (cars.cars.Length == 0)
            {
                Ui.Label(new Rect(area.x + 24f, area.y, area.width - 48f, area.height), "You have no " + app.name + " that works with this app.", Theme.centre);
                return;
            }
            int index = Index();
            PhoneBrandCarView car = cars.cars[index];
            float width = area.width - 2f * Pad;
            int more = cars.cars.Length > 1 ? cars.cars.Length : 0;
            scroll = Ui.BeginList(area, scroll, 56f + more * 42f + 4f * 56f + MapHeight + 20f);
            float y = 0f;
            for (int i = 0; i < more; i++, y += 42f)
            {
                if (Ui.Button(new Rect(Pad, y, width, 36f), cars.cars[i].plate, i == index))
                {
                    chosen = cars.cars[i].id;
                }
            }
            Ui.Card(new Rect(Pad, y, width, 50f), Theme.card);
            Ui.Label(new Rect(Pad + 12f, y + 4f, width - 24f, 22f), car.name, Theme.label);
            Ui.Label(new Rect(Pad + 12f, y + 26f, width - 24f, 18f), car.plate, Theme.small);
            Ui.Label(new Rect(Pad + 12f, y, width - 24f, 50f), car.locked ? "Locked" : "Unlocked", Theme.smallRight);
            y += 56f;

            float half = (width - Gap) * 0.5f;
            if (Ui.Button(new Rect(Pad, y, half, 48f), car.locked ? "Unlock" : "Lock", true))
            {
                Command(car.id, PhoneService.CommandLock, !car.locked);
            }
            if (Ui.Button(new Rect(Pad + half + Gap, y, half, 48f), "Find my car"))
            {
                Command(car.id, PhoneService.CommandFind, true);
            }
            y += 56f;
            if (Ui.Toggle(new Rect(Pad, y, width, 48f), "Pre-heat", car.heating))
            {
                Command(car.id, PhoneService.CommandHeat, !car.heating);
            }
            y += 56f;
            if (Ui.Toggle(new Rect(Pad, y, width, 48f), "Auto-unlock", car.autoUnlock))
            {
                Command(car.id, PhoneService.CommandAuto, !car.autoUnlock);
            }
            y += 50f;
            Ui.Label(new Rect(Pad + 4f, y, width - 8f, 34f), "Opens within 3 m, locks when you leave.", Theme.small);
            y += 38f;
            DrawMap(new Rect(Pad, y, width, MapHeight), car);
            Ui.EndList();
        }

        private int Index()
        {
            for (int i = 0; i < cars.cars.Length; i++)
            {
                if (cars.cars[i].id == chosen)
                {
                    return i;
                }
            }
            return 0;
        }

        private void Command(long car, string command, bool on)
        {
            PhoneClient.Command(app.id, car, command, on);
        }

        /// <summary>The map around the car, with the player when they are near.</summary>
        private void DrawMap(Rect view, PhoneBrandCarView car)
        {
            Vector2 at = new Vector2(car.x, car.z);
            map.Handle(Ui, view, at, false);
            map.Begin(Ui, view, true, null, at);
            map.Mark(at, car.plate, Theme.good);
            Transform eye = Camera.main != null ? Camera.main.transform : null;
            if (eye != null)
            {
                map.Mark(new Vector2(eye.position.x, eye.position.z), "You", Theme.accent);
            }
            map.Names();
            map.End();
        }
    }
}
