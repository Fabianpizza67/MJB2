using CityGame.Phones.UI;
using CityGame.World.Roads;
using UnityEngine;

namespace CityGame.Vehicles.Screens
{
    /// <summary>
    /// What is behind the steering wheel. Cheap cars have two round dials, ordinary cars two dials with a small information display between
    /// them, and cars with a driver display show numbers, the next turn and, in some, a small map. All of them show the speed, the fuel or
    /// charge, the gear, the speed limit, the worst damage and the warning lights. It is lit, so it can be read at night.
    /// </summary>
    public sealed class CarCluster
    {
        public const float Width = 320f;
        public const float Height = 140f;
        private const float Sweep = 125f;
        private const float AidsBlink = 6f;

        private static Color Back => CarScreenPrefs.Warm ? new Color(0.09f, 0.065f, 0.05f) : new Color(0.04f, 0.05f, 0.065f);
        private static Color Face => CarScreenPrefs.Warm ? new Color(0.17f, 0.13f, 0.1f) : new Color(0.09f, 0.1f, 0.12f);
        private static readonly Color Needle = new Color(1f, 0.32f, 0.16f);
        private static Color InfoGlass => CarScreenPrefs.Warm ? new Color(0.14f, 0.1f, 0.075f) : new Color(0.05f, 0.1f, 0.17f);
        private static readonly Color Good = new Color(0.35f, 0.9f, 0.5f);
        private static readonly Color Low = new Color(1f, 0.55f, 0.15f);

        private readonly NumberText speed = new NumberText();
        private readonly NumberText limit = new NumberText();
        private readonly NumberText fuel = new NumberText("Fuel ", " %");
        private readonly NumberText charge = new NumberText("Battery ", " %");
        private readonly NumberText held = new NumberText("Cruise ", "");
        private readonly DistanceText turn = new DistanceText();
        private string[] ticks = new string[0];
        private int ticksFor;
        private int damageKey = -1;
        private string damage = string.Empty;

        public void Draw(PhoneUi ui, CarScreen screen, VehicleNet car)
        {
            VehicleModelConfig model = car.Model;
            VehicleStatus status = car.Status;
            VehicleSnapshot shown = car.Shown;
            float kmh = Mathf.Abs(shown.speed) * 3.6f;
            ui.Fill(new Rect(0f, 0f, Width, Height), Back, 0f);
            UpdateDamage(status, car.MissingParts);
            string letter = GearRules.Text(shown.GearLetter);
            Vector3 at = shown.position;
            int allowed = SpeedZones.City.LimitAt(at.x, at.z);
            if (model.driver_display)
            {
                DrawDisplay(ui, screen, car, model, status, kmh, letter, allowed);
            }
            else
            {
                DrawDials(ui, screen, car, model, status, kmh, letter, allowed);
            }
            CarWarning on = CarWarnings.Of(car.Cabin, status, car.MissingParts, car.ShownLamps, car.Locked, model.UsesFuel, model.UsesBattery, 0,
                VehicleLamps.BlinkOn(car.NetworkManager.ServerTime.Time));
            on |= CarWarnings.Aids(car.AbsWorks, car.TractionWorks, car.AidsOff, Time.unscaledTime * AidsBlink % 1f < 0.6f);
            if (model.OpenSeat)
            {
                on &= ~CarWarning.Seatbelt;
            }
            bool display = model.driver_display;
            CarWarnings.Draw(ui, new Rect(display ? 4f : 30f, Height - 19f, display ? 156f : Width - 60f, 16f), on);
        }

        private void DrawDamage(PhoneUi ui, Rect line, VehicleNet car, GUIStyle style)
        {
            bool bad = damageKey >= 0 && damageKey % 1000 < 100 || car.MissingParts != 0;
            if (!bad && style == ui.Theme.small && car.Model.UsesFuel && car.Model.UsesBattery && car.Cabin.cruiseKmh > 0)
            {
                // The driver display of a hybrid has two bars, so its cruise control is down here.
                ui.Label(line, held.Of(car.Cabin.cruiseKmh), style, car.Cabin.CruiseOn ? Good : ui.Theme.faint);
                return;
            }
            ui.Label(line, damage, style, bad ? Low : ui.Theme.faint);
        }

        /// <summary>Ends on 1: counts as bad (below 100 % health).</summary>
        private const int BrokenKey = int.MaxValue / 1000 * 1000 - 999;

        private void UpdateDamage(VehicleStatus status, ushort missing)
        {
            int worst = status.Worst(out byte health);
            int key = status.EngineBroken ? BrokenKey : (missing * 16 + worst) * 1000 + health;
            if (key == damageKey)
            {
                return;
            }
            damageKey = key;
            damage = key == BrokenKey ? "Engine broken" : DamageText(worst, health, missing);
        }

        public static string DamageText(int worst, byte health, ushort missing)
        {
            string text = health >= 100 ? (missing == 0 ? "No damage" : string.Empty) : VehicleParts.Names[worst] + " " + health + " %";
            for (int i = 0; i < VehicleLooseParts.Count; i++)
            {
                if (VehicleLooseParts.Has(missing, i))
                {
                    // One short line: next to other damage or with more than one part gone there is no room for names.
                    return text.Length > 0 ? text + ", parts off" : missing == 1 << i ? VehicleLooseParts.Names[i] + " missing" : "parts missing";
                }
            }
            return text;
        }

        // ---------------------------------------------------------------- round dials

        private void DrawDials(PhoneUi ui, CarScreen screen, VehicleNet car, VehicleModelConfig model, VehicleStatus status, float kmh, string gear, int allowed)
        {
            bool info = model.Tier != VehicleTier.Cheap;
            int top = Mathf.CeilToInt(model.top_speed_kmh / 40f) * 40;
            if (ticksFor != top)
            {
                ticksFor = top;
                ticks = new string[top / 40 + 1];
                for (int i = 0; i < ticks.Length; i++)
                {
                    ticks[i] = (i * 40).ToString();
                }
            }
            Vector2 centre = new Vector2(68f, 61f);
            const float radius = 58f;
            Disc(ui, centre, radius, Face);
            for (int i = 0; i < ticks.Length * 2 - 1; i++)
            {
                Vector2 way = Way(i / (ticks.Length * 2f - 2f));
                float size = i % 2 == 0 ? 2.2f : 1.4f;
                Disc(ui, centre + way * (radius - 5f), size, Color.white);
                if (i % 2 == 0)
                {
                    Vector2 at = centre + way * (radius - 16f);
                    ui.Label(new Rect(at.x - 15f, at.y - 7f, 30f, 14f), ticks[i / 2], CarStyles.Current.tick);
                }
            }
            Hand(ui, centre, radius - 12f, kmh / top);
            ui.Label(new Rect(centre.x - 30f, centre.y + 16f, 60f, 26f), speed.Of(Mathf.RoundToInt(kmh)), ui.Theme.titleCentre, Color.white);
            ui.Label(new Rect(centre.x - 30f, centre.y + 38f, 60f, 14f), "km/h", CarStyles.Current.tick);

            bool fuelDial = model.UsesFuel;
            Vector2 second = new Vector2(info ? 270f : 250f, 55f);
            const float small = 40f;
            int level = fuelDial ? status.fuel : status.charge;
            Disc(ui, second, small, Face);
            for (int i = 0; i <= 4; i++)
            {
                Disc(ui, second + Way(i / 4f) * (small - 5f), 1.8f, i == 0 ? Low : Color.white);
            }
            Hand(ui, second, small - 10f, level / 100f);
            ui.Label(new Rect(second.x - 50f, second.y + 18f, 100f, 16f), fuelDial ? fuel.Of(level) : charge.Of(level), CarStyles.Current.tick, level <= 10 ? Low : Color.white);
            if (info)
            {
                DrawInfo(ui, screen, car, model, status, gear, allowed);
                return;
            }
            // Cheap: no display, only a lit letter for the gear and the sign.
            ui.Label(new Rect(142f, 8f, 60f, 34f), gear, ui.Theme.big, Color.white);
            CarStyles.Limit(ui, new Vector2(172f, 66f), 17f, allowed, limit, kmh > allowed + 3);
            DrawDamage(ui, new Rect(134f, 99f, 182f, 16f), car, ui.Theme.smallCentre);
        }

        /// <summary>The small information display between the two dials.</summary>
        private void DrawInfo(PhoneUi ui, CarScreen screen, VehicleNet car, VehicleModelConfig model, VehicleStatus status, string gear, int allowed)
        {
            Rect box = new Rect(132f, 6f, 92f, 90f);
            ui.Fill(box, InfoGlass, 5f);
            ui.Label(new Rect(box.x + 4f, box.y + 2f, 36f, 34f), gear, ui.Theme.big, Color.white);
            CarStyles.Limit(ui, new Vector2(box.xMax - 24f, box.y + 20f), 15f, allowed, limit, Mathf.Abs(car.Shown.speed) * 3.6f > allowed + 3);
            float y = box.y + 40f;
            if (model.UsesFuel && model.UsesBattery)
            {
                Bar(ui, new Rect(box.x + 5f, y, box.width - 10f, 13f), status.charge, charge);
            }
            else
            {
                ui.Label(new Rect(box.x, y, box.width, 14f), screen.Clock, ui.Theme.smallCentre, Color.white);
            }
            y += 16f;
            RouteNavigator nav = screen.Navigator;
            if (nav.Active && !nav.Arrived && !nav.OffRoad)
            {
                ui.Picture(new Rect(box.x + 8f, y + 2f, 26f, 26f), PhoneIcons.Get(CarStyles.TurnIcon(nav.Turn)), Color.white);
                ui.Label(new Rect(box.x + 38f, y + 2f, 52f, 26f), turn.Of(nav.TurnMetres), ui.Theme.small, Color.white);
            }
            else if (car.Cabin.cruiseKmh > 0)
            {
                ui.Label(new Rect(box.x, y + 4f, box.width, 18f), held.Of(car.Cabin.cruiseKmh), ui.Theme.smallCentre, car.Cabin.CruiseOn ? Good : ui.Theme.faint);
            }
            DrawDamage(ui, new Rect(126f, 100f, 190f, 16f), car, ui.Theme.smallCentre);
        }

        private static Vector2 Way(float part)
        {
            float angle = Mathf.Lerp(-Sweep, Sweep, part) * Mathf.Deg2Rad;
            return new Vector2(Mathf.Sin(angle), -Mathf.Cos(angle));
        }

        private static void Hand(PhoneUi ui, Vector2 centre, float length, float part)
        {
            if (Event.current.type != EventType.Repaint)
            {
                return;
            }
            Matrix4x4 previous = GUI.matrix;
            GUI.matrix = previous * Matrix4x4.TRS(centre, Quaternion.Euler(0f, 0f, Mathf.Lerp(-Sweep, Sweep, Mathf.Clamp01(part))), Vector3.one);
            ui.Fill(new Rect(-1.6f, -length, 3.2f, length + 6f), Needle, 1.5f);
            GUI.matrix = previous;
            Disc(ui, centre, 5f, new Color(0.25f, 0.26f, 0.28f));
        }

        private static void Disc(PhoneUi ui, Vector2 at, float radius, Color colour)
        {
            ui.Fill(new Rect(at.x - radius, at.y - radius, 2f * radius, 2f * radius), colour, radius);
        }

        private static void Bar(PhoneUi ui, Rect rect, int percent, NumberText text)
        {
            ui.Fill(rect, Face, 3f);
            ui.Fill(new Rect(rect.x, rect.y, rect.width * percent / 100f, rect.height), percent <= 10 ? Low : new Color(0.2f, 0.55f, 0.35f), 3f);
            ui.Label(rect, text.Of(percent), CarStyles.Current.tick);
        }

        // ---------------------------------------------------------------- the driver display

        private void DrawDisplay(PhoneUi ui, CarScreen screen, VehicleNet car, VehicleModelConfig model, VehicleStatus status, float kmh, string gear, int allowed)
        {
            int rounded = Mathf.RoundToInt(kmh);
            Vector3 at = car.Shown.position;
            ui.Label(new Rect(6f, 6f, 108f, 58f), speed.Of(rounded), CarStyles.Current.speed, Color.white);
            ui.Label(new Rect(6f, 62f, 108f, 16f), "km/h", ui.Theme.smallCentre);
            ui.Label(new Rect(114f, 44f, 48f, 34f), gear, ui.Theme.big, Color.white);
            CarStyles.Limit(ui, new Vector2(138f, 24f), 18f, allowed, limit, rounded > allowed + 3);
            float y = model.UsesFuel && model.UsesBattery ? 80f : 84f;
            if (model.UsesFuel)
            {
                Bar(ui, new Rect(10f, y, 146f, 13f), status.fuel, fuel);
                y += 15f;
            }
            if (model.UsesBattery)
            {
                Bar(ui, new Rect(10f, y, 146f, 13f), status.charge, charge);
            }
            if (!(model.UsesFuel && model.UsesBattery) && car.Cabin.cruiseKmh > 0)
            {
                ui.Label(new Rect(10f, 100f, 146f, 16f), held.Of(car.Cabin.cruiseKmh), ui.Theme.smallCentre, car.Cabin.CruiseOn ? Good : ui.Theme.faint);
            }
            DrawDamage(ui, new Rect(166f, Height - 20f, Width - 172f, 18f), car, ui.Theme.small);
            RouteNavigator nav = screen.Navigator;
            bool guiding = nav.Active && !nav.Arrived && !nav.OffRoad && CarNavigationPage.OnCityMap(at);
            Rect right = new Rect(168f, 8f, Width - 176f, Height - 32f);
            if (model.driver_map)
            {
                CarMap.Draw(ui, right, screen.DialMap, screen, false, false);
                if (guiding)
                {
                    Rect box = new Rect(right.x + 3f, right.y + 3f, 84f, 26f);
                    ui.Fill(box, new Color(0.05f, 0.09f, 0.14f, 0.92f), 6f);
                    ui.Picture(new Rect(box.x + 3f, box.y + 2f, 22f, 22f), PhoneIcons.Get(CarStyles.TurnIcon(nav.Turn)), Color.white);
                    ui.Label(new Rect(box.x + 28f, box.y, 54f, box.height), turn.Of(nav.TurnMetres), ui.Theme.small, Color.white);
                }
                return;
            }
            if (guiding)
            {
                ui.Picture(new Rect(right.center.x - 26f, right.y + 4f, 52f, 52f), PhoneIcons.Get(CarStyles.TurnIcon(nav.Turn)), Color.white);
                ui.Label(new Rect(right.x, right.y + 58f, right.width, 24f), turn.Of(nav.TurnMetres), ui.Theme.titleCentre, Color.white);
                ui.Label(new Rect(right.x, right.y + 82f, right.width, 18f), nav.TurnStreet, ui.Theme.smallCentre);
                return;
            }
            ui.Label(new Rect(right.x, right.y + 22f, right.width, 24f), model.name, ui.Theme.titleCentre, Color.white);
            ui.Label(new Rect(right.x, right.y + 48f, right.width, 18f), screen.Clock, ui.Theme.smallCentre);
        }
    }
}
