using System.Collections.Generic;
using CityGame.Vehicles;
using CityGame.Vehicles.Screens;
using CityGame.World.Roads;
using UnityEngine;

namespace CityGame.Phones.UI
{
    /// <summary>
    /// The map of the whole island and the navigation of the phone: drag, zoom, search a place, street or address or tap any point, then walk or drive there,
    /// or send it to the car you sit in. Also shows your own cars that have a tracker; their places are asked from the server every few seconds, only while
    /// this page is on the screen.
    /// </summary>
    public sealed partial class MapsPage : PhonePage
    {
        private const float CarSeconds = 3f;
        private const float FieldHeight = 38f;
        private const float MapHeight = 372f;
        private const float RowHeight = 48f;
        private const float RowGap = 6f;
        private const float TapUnits = 16f;
        private const float SearchScale = 2.2f;
        private const int MostFound = 60;

        private readonly CityMapView map = new CityMapView(2f);
        private readonly List<MapPlace> found = new List<MapPlace>(MostFound);
        private readonly DistanceText turnText = new DistanceText();
        private readonly DistanceText leftText = new DistanceText();
        private string query = string.Empty;
        private string searched;
        private bool list;
        private MapPlace chosen;
        private string walkText = string.Empty;
        private string driveText = string.Empty;
        private float nextCars;
        private PhoneCarsView cars;
        private MapPlace[] carPlaces = new MapPlace[0];
        private string carNote = string.Empty;
        private float scroll;

        public override string Title => "Maps";

        /// <summary>What was tapped or found, or null (for tests).</summary>
        public MapPlace Chosen => chosen;

        public CityMapView Map => map;

        public override void Opened()
        {
            base.Opened();
            nextCars = 0f;
            map.Follow = chosen == null;
        }

        public override bool Back()
        {
            if (query.Length > 0 || list)
            {
                CloseList();
                return true;
            }
            if (chosen != null)
            {
                chosen = null;
                return true;
            }
            return false;
        }

        private static bool InCar => VehicleNet.LocalVehicle != null;

        private static void Me(out Vector2 at, out float yaw)
        {
            VehicleNet car = VehicleNet.LocalVehicle;
            Transform eye = Camera.main != null ? Camera.main.transform : null;
            Vector3 p = car != null ? car.Shown.position : eye != null ? eye.position : Vector3.zero;
            at = new Vector2(p.x, p.z);
            yaw = car != null ? car.Shown.yaw : eye != null ? eye.eulerAngles.y : 0f;
        }

        private void CloseList()
        {
            query = string.Empty;
            list = false;
            scroll = 0f;
            Ui.StopTyping();
        }

        /// <summary>Shows a place on the map with the ways to get there.</summary>
        public void Choose(MapPlace place, bool look)
        {
            chosen = place;
            Me(out Vector2 at, out _);
            bool test = PhoneMap.InTestArea(at.y) != PhoneMap.InTestArea(place.at.y);
            walkText = "Walk  " + Far(PhoneNavigation.Distance(at, place.at, false), test);
            driveText = "Drive  " + Far(PhoneNavigation.Distance(at, place.at, true), test);
            ChooseBus(at);
            if (look)
            {
                map.LookAt(place.at, SearchScale);
            }
        }

        private static string Far(float metres, bool elsewhere)
        {
            return metres < 0f || elsewhere ? string.Empty : DistanceText.Write(DistanceText.Step(metres));
        }

        public override void Draw(Rect view)
        {
            if (Time.unscaledTime >= nextCars)
            {
                nextCars = Time.unscaledTime + CarSeconds;
                PhoneClient.Ask(PhoneOp.Cars);
            }
            if (cars != PhoneClient.Cars)
            {
                BuildCars();
            }
            float width = view.width - 2f * Pad;
            bool searching = query.Length > 0 || list;
            query = Ui.Field("maps.search", new Rect(Pad, view.y, width - 70f, FieldHeight), query, 40, "Place, street or address");
            if (Ui.Button(new Rect(Pad + width - 64f, view.y, 64f, FieldHeight), searching ? "Close" : "List"))
            {
                if (searching)
                {
                    CloseList();
                    return;
                }
                list = true;
            }
            Rect below = new Rect(view.x, view.y + FieldHeight + 8f, view.width, view.height - FieldHeight - 8f);
            if (query.Length > 0 || list)
            {
                DrawFound(below);
                return;
            }
            Rect at = new Rect(Pad, below.y, width, MapHeight);
            DrawMap(at);
            Rect card = new Rect(Pad, at.yMax + 8f, width, below.yMax - at.yMax - 12f);
            if (chosen != null)
            {
                DrawChosen(card);
            }
            else if (PhoneNavigation.Active)
            {
                DrawRoute(card);
            }
            else
            {
                Ui.Label(card, "Tap a place or any point on the map, or search above, to go there on foot or by car.", Theme.centre, Theme.faint);
            }
        }

        private void DrawMap(Rect view)
        {
            Me(out Vector2 me, out float yaw);
            map.Handle(Ui, view, me);
            map.Begin(Ui, view, true, PhoneNavigation.Now, me);
            DrawBusLine();
            for (int i = 0; i < carPlaces.Length; i++)
            {
                map.Mark(carPlaces[i].at, carPlaces[i].name, Theme.good);
            }
            if (chosen != null)
            {
                map.Flag(map.Place(chosen.at));
            }
            map.Reserve(me);
            map.Reserve(new Rect(view.width - 44f, 0f, 44f, 86f));
            map.Reserve(new Rect(view.width - 44f, view.height - 44f, 44f, 44f));
            map.Names();
            map.Arrow(me, yaw, view.position + new Vector2(PhoneWindow.Bezel, PhoneWindow.Bezel), Theme.card, Theme.accent);
            map.End();

            float x = view.xMax - 42f;
            if (Ui.Button(new Rect(x, view.y + 6f, 36f, 36f), "+"))
            {
                map.ZoomIn();
            }
            if (Ui.Button(new Rect(x, view.y + 46f, 36f, 36f), "-"))
            {
                map.ZoomOut();
            }
            if (Ui.IconButton(new Rect(x, view.yMax - 42f, 36f, 36f), "arrow", map.Follow ? Theme.accent : Theme.card, map.Follow ? Theme.onAccent : Theme.text, 10f))
            {
                map.Recentre();
            }
            if (Ui.Tap(view))
            {
                Vector2 point = map.WorldAt(view, Ui.Pointer);
                Choose(OwnCarAt(point) ?? MapPlaces.At(point, TapUnits / map.Scale), false);
            }
        }

        private MapPlace OwnCarAt(Vector2 point)
        {
            for (int i = 0; i < carPlaces.Length; i++)
            {
                if ((carPlaces[i].at - point).magnitude < TapUnits / map.Scale)
                {
                    return carPlaces[i];
                }
            }
            return null;
        }

        private void DrawChosen(Rect card)
        {
            Ui.Card(card, Theme.card);
            Ui.Label(new Rect(card.x + 12f, card.y + 6f, card.width - 60f, 24f), chosen.name, Theme.label);
            Ui.Label(new Rect(card.x + 12f, card.y + 28f, card.width - 60f, 18f), Under(), Theme.small);
            if (Ui.Button(new Rect(card.xMax - 46f, card.y + 8f, 38f, 34f), "X", Theme.page, Theme.text))
            {
                chosen = null;
                return;
            }
            float half = (card.width - 24f - Gap) * 0.5f;
            float y = card.y + 54f;
            if (Ui.Button(new Rect(card.x + 12f, y, half, 42f), walkText, !InCar))
            {
                Go(false);
                return;
            }
            if (Ui.Button(new Rect(card.x + 12f + half + Gap, y, half, 42f), driveText, InCar))
            {
                Go(true);
                return;
            }
            if (CarScreenController.CanSendRoute && Ui.Button(new Rect(card.x + 12f, y + 48f, card.width - 24f, 38f), "Send to this car", Theme.page, Theme.text))
            {
                Send(chosen.at, chosen.name);
                chosen = null;
                return;
            }
            if (!InCar && busText.Length > 0 && Ui.Button(new Rect(card.x + 12f, y + 48f, card.width - 24f, 38f), busText, Theme.page, Theme.text))
            {
                GoByBus();
            }
        }

        private void Go(bool driving)
        {
            Me(out Vector2 at, out _);
            if (!PhoneNavigation.Start(at, chosen.at, chosen.name, driving))
            {
                Phone.Toast("There is no way to that place.");
                return;
            }
            chosen = null;
            map.Recentre();
        }

        private void Send(Vector2 at, string name)
        {
            Phone.Toast(CarScreenController.SendRoute(at, name) ? "The car now guides you to " + name + "." : "The car could not take the destination.");
        }

        private void DrawRoute(Rect card)
        {
            RouteNavigator n = PhoneNavigation.Now;
            Ui.Card(card, Theme.card);
            bool byBus = PhoneNavigation.Bus == PhoneNavigation.BusPart.Ride;
            Ui.Picture(new Rect(card.x + 10f, card.y + 8f, 38f, 38f), PhoneIcons.Get(byBus ? "bus" : n.OffRoad ? "around" : CarStyles.TurnIcon(n.Turn)), Theme.accent);
            string first = byBus ? PhoneNavigation.BusFirst : !n.OffRoad ? turnText.Of(n.TurnMetres) : PhoneNavigation.Driving ? "Drive back to a street" : "Walk to the street";
            Ui.Label(new Rect(card.x + 58f, card.y + 4f, card.width - 66f, 24f), first, Theme.title);
            Ui.Label(new Rect(card.x + 58f, card.y + 28f, card.width - 66f, 20f), byBus ? PhoneNavigation.BusSecond : PhoneNavigation.Line(n), Theme.small, Theme.text);
            Ui.Label(new Rect(card.x + 12f, card.y + 50f, card.width - 84f, 20f), PhoneNavigation.GoalName, Theme.small);
            Ui.Label(new Rect(card.xMax - 92f, card.y + 50f, 80f, 20f), leftText.Of(n.MetresLeft), Theme.smallRight, Theme.text);
            float third = (card.width - 24f - 2f * Gap) / 3f;
            float y = card.y + 74f;
            Me(out Vector2 at, out _);
            if (Ui.Button(new Rect(card.x + 12f, y, third, 36f), "Walk", !PhoneNavigation.Driving && PhoneNavigation.Bus == PhoneNavigation.BusPart.None))
            {
                PhoneNavigation.Switch(at, false);
            }
            if (Ui.Button(new Rect(card.x + 12f + third + Gap, y, third, 36f), "Drive", PhoneNavigation.Driving))
            {
                PhoneNavigation.Switch(at, true);
            }
            if (Ui.Button(new Rect(card.x + 12f + 2f * (third + Gap), y, third, 36f), "Stop", Theme.bad, Theme.contrast ? Color.black : Color.white))
            {
                PhoneNavigation.Stop();
                return;
            }
            if (CarScreenController.CanSendRoute && Ui.Button(new Rect(card.x + 12f, y + 41f, card.width - 24f, 32f), "Send to this car", Theme.page, Theme.text))
            {
                Send(PhoneNavigation.Goal, PhoneNavigation.GoalName);
                return;
            }
            if (!InCar && Ui.Button(new Rect(card.x + 12f, y + 41f, card.width - 24f, 32f), "Go by bus", PhoneNavigation.Bus != PhoneNavigation.BusPart.None))
            {
                SwitchToBus();
            }
        }

        private void BuildCars()
        {
            cars = PhoneClient.Cars;
            carNote = string.Empty;
            if (cars == null)
            {
                carPlaces = new MapPlace[0];
                return;
            }
            carPlaces = new MapPlace[cars.cars.Length];
            for (int i = 0; i < carPlaces.Length; i++)
            {
                carPlaces[i] = new MapPlace { name = cars.cars[i].name + " " + cars.cars[i].plate, under = "Your car", at = new Vector2(cars.cars[i].x, cars.cars[i].z) };
            }
            carNote = cars.untracked == 0 ? string.Empty
                : cars.untracked == 1 ? "1 of your cars has no tracker (the cheapest cars do not have one)."
                : cars.untracked + " of your cars have no tracker (the cheapest cars do not have one).";
        }

        /// <summary>What the search found; without a text your own cars and all places.</summary>
        private void DrawFound(Rect area)
        {
            if (searched != query)
            {
                searched = query;
                scroll = 0f;
                MapPlaces.Search(query, found, MostFound);
            }
            int own = query.Length == 0 ? carPlaces.Length : 0;
            float note = own > 0 || query.Length == 0 && carNote.Length > 0 ? carNote.Length > 0 ? 40f : 0f : 0f;
            if (own + found.Count == 0)
            {
                Ui.Label(new Rect(area.x, area.y, area.width, 80f), "Nothing found. Try a street name with a number.", Theme.centre);
                return;
            }
            float width = area.width - 2f * Pad;
            MapPlace picked = null;
            scroll = Ui.BeginList(area, scroll, (own + found.Count) * (RowHeight + RowGap) + note);
            float y = 0f;
            for (int i = 0; i < own + found.Count; i++, y += RowHeight + RowGap)
            {
                if (i == own && note > 0f)
                {
                    Ui.Label(new Rect(Pad, y, width, note - 4f), carNote, Theme.smallCentre);
                    y += note;
                }
                MapPlace place = i < own ? carPlaces[i] : found[i - own];
                if (Ui.Near(y, RowHeight) && ListRow(new Rect(Pad, y, width, RowHeight), place.name, place.under, string.Empty, Theme.text))
                {
                    picked = place;
                }
            }
            Ui.EndList();
            if (picked != null)
            {
                CloseList();
                Choose(picked, true);
            }
        }
    }
}
