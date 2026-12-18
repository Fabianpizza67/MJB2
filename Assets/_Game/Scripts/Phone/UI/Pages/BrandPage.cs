using System.Collections;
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
        private static readonly Color CarColour = new Color(1f, 0.75f, 0.15f);
        private static readonly Color MeColour = new Color(0.2f, 0.75f, 1f);

        private readonly PhoneAppInfo app;
        private PhoneBrandCarsView cars;
        private long chosen;
        private float nextAsk;
        private Texture picture;
        private int pictureArea = -1;
        private bool making;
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
            making = false;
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

        /// <summary>Making the picture can render a camera, which is not allowed while drawing the GUI.</summary>
        private IEnumerator MakePicture(int area)
        {
            yield return null;
            picture = PhoneMap.Get(area);
            pictureArea = area;
            making = false;
        }

        private void DrawMap(Rect map, PhoneBrandCarView car)
        {
            int area = PhoneMap.AreaOf(car.x, car.z);
            if ((picture == null || pictureArea != area) && !making && Phone.isActiveAndEnabled)
            {
                making = true;
                Phone.StartCoroutine(MakePicture(area));
            }
            Ui.Fill(map, Theme.card, 8f);
            if (picture == null || pictureArea != area)
            {
                Ui.Label(map, "Drawing the map...", Theme.centre);
                return;
            }
            GUI.BeginGroup(map);
            Rect covers = PhoneMap.Areas[area];
            Vector2 middle = map.size * 0.5f;
            float unitsPerMetre = map.width / (2f * MetresShown);
            Vector2 corner = middle + new Vector2(covers.xMin - car.x, car.z - covers.yMax) * unitsPerMetre;
            Ui.Picture(new Rect(corner.x, corner.y, covers.width * unitsPerMetre, covers.height * unitsPerMetre), picture, Color.white);
            Dot(middle, 8f, CarColour);
            Transform eye = Camera.main != null ? Camera.main.transform : null;
            if (eye != null)
            {
                Dot(middle + new Vector2(eye.position.x - car.x, car.z - eye.position.z) * unitsPerMetre, 5f, MeColour);
            }
            GUI.EndGroup();
        }

        private void Dot(Vector2 at, float radius, Color colour)
        {
            Ui.Fill(new Rect(at.x - radius - 2f, at.y - radius - 2f, 2f * radius + 4f, 2f * radius + 4f), Color.black, radius + 2f);
            Ui.Fill(new Rect(at.x - radius, at.y - radius, 2f * radius, 2f * radius), colour, radius);
        }
    }
}
