using System.Collections.Generic;
using CityGame.Phones.UI;
using CityGame.World.Roads;
using UnityEngine;

namespace CityGame.Vehicles.Screens
{
    /// <summary>
    /// Navigation: search a place, a street or an address, or tap the map; then follow the line, the arrow and the distance to the next turn. The driver
    /// decides when the route stops; the front passenger can pick another destination.
    /// </summary>
    public sealed class CarNavigationPage : CarPage
    {
        private const float SideWidth = 92f;
        private const float FieldHeight = 34f;
        private const float TapUnits = 14f;
        private const int MostFound = 60;

        private readonly DistanceText turnText = new DistanceText();
        private readonly DistanceText leftText = new DistanceText();
        private readonly CityMapView map = new CityMapView(1.9f);
        private readonly CityMapView preview = new CityMapView(1.6f);
        private readonly List<MapPlace> found = new List<MapPlace>(MostFound);
        private bool list;
        private float scroll;
        private string query = string.Empty;
        private string searched;
        private string toPlace;
        private string toPlaceFor;

        public override string Title => list ? "Where to?" : "Navigation";

        private RouteNavigator Navigator => Screen.Navigator;

        public override void Opened()
        {
            base.Opened();
            list = false;
        }

        public override bool Back()
        {
            bool was = list;
            list = false;
            return was;
        }

        public override void Draw(PhoneUi ui, Rect area)
        {
            if (list)
            {
                DrawList(ui, area);
                return;
            }
            Rect view = new Rect(Pad, area.y, area.width - SideWidth - 2f * Pad, area.height - Pad);
            CarMap.Draw(ui, view, map, Screen, true, true);
            DrawGuide(ui, view);

            float x = area.xMax - SideWidth;
            float y = area.y;
            if (ui.Button(new Rect(x, y, SideWidth - Pad, 34f), "Search", !Navigator.Active))
            {
                list = true;
                query = string.Empty;
                scroll = 0f;
            }
            y += 39f;
            float half = (SideWidth - Pad - 4f) * 0.5f;
            if (ui.Button(new Rect(x, y, half, 34f), "+"))
            {
                map.ZoomIn();
            }
            if (ui.Button(new Rect(x + half + 4f, y, half, 34f), "-"))
            {
                map.ZoomOut();
            }
            y += 39f;
            if (ui.Button(new Rect(x, y, SideWidth - Pad, 34f), "Recentre", map.Follow))
            {
                map.Recentre();
            }
            y += 39f;
            if (Navigator.Active)
            {
                if (CarScreenSync.InCharge(Screen.Car))
                {
                    if (ui.Button(new Rect(x, y, SideWidth - Pad, 34f), "Stop", ui.Theme.bad, ui.Theme.contrast ? Color.black : Color.white))
                    {
                        Screen.StopRoute();
                    }
                    y += 36f;
                }
                ui.Label(new Rect(x, y, SideWidth - Pad, 18f), leftText.Of(Navigator.MetresLeft), ui.Theme.smallCentre, ui.Theme.text);
            }
            if (ui.Tap(view))
            {
                MapPlace place = MapPlaces.At(map.WorldAt(view, ui.Pointer), TapUnits / map.Scale);
                GoTo(place.at, place.name);
            }
        }

        /// <summary>The map with the next turn, without buttons (home screen of a big screen, driver display).</summary>
        public void DrawPreview(PhoneUi ui, Rect view)
        {
            VehicleNet car = Screen.Car;
            if (car == null)
            {
                return;
            }
            CarMap.Draw(ui, view, preview, Screen, true, false);
            DrawGuide(ui, view);
        }

        /// <summary>The arrow, the distance and the street of the next turn over the top of the map.</summary>
        private void DrawGuide(PhoneUi ui, Rect map)
        {
            string line = GuideLine(out string icon);
            if (line == null)
            {
                return;
            }
            Rect box = new Rect(map.x + 4f, map.y + 4f, map.width - 8f, 44f);
            ui.Fill(box, new Color(0.05f, 0.09f, 0.14f, 0.92f), 8f);
            ui.Picture(new Rect(box.x + 6f, box.y + 5f, 34f, 34f), PhoneIcons.Get(icon), Color.white);
            bool turn = Navigator.Active && !Navigator.Arrived && !Navigator.OffRoad;
            if (turn)
            {
                ui.Label(new Rect(box.x + 48f, box.y + 2f, box.width - 52f, 22f), turnText.Of(Navigator.TurnMetres), ui.Theme.title, Color.white);
                ui.Label(new Rect(box.x + 48f, box.y + 22f, box.width - 52f, 19f), line, ui.Theme.small, new Color(0.8f, 0.88f, 1f));
                return;
            }
            ui.Label(new Rect(box.x + 48f, box.y, box.width - 52f, box.height), line, ui.Theme.wrapMiddle, Color.white);
        }

        private string GuideLine(out string icon)
        {
            icon = "flag";
            VehicleNet car = Screen.Car;
            if (!Navigator.Active)
            {
                return null;
            }
            if (car != null && !OnCityMap(car.Shown.position))
            {
                return "The route goes on in the city.";
            }
            if (Navigator.Arrived)
            {
                return ToPlace("You have arrived: ", Navigator.GoalName);
            }
            if (Navigator.OffRoad)
            {
                icon = "around";
                return "Drive back to a street.";
            }
            icon = CarStyles.TurnIcon(Navigator.Turn);
            return Navigator.Turn == NavTurn.Arrive ? ToPlace("to ", Navigator.TurnStreet) : Navigator.TurnStreet;
        }

        private string ToPlace(string before, string place)
        {
            if (!ReferenceEquals(toPlaceFor, place) || toPlace == null || !toPlace.StartsWith(before, System.StringComparison.Ordinal))
            {
                toPlaceFor = place;
                toPlace = before + place;
            }
            return toPlace;
        }

        public static bool OnCityMap(Vector3 at)
        {
            return !PhoneMap.InTestArea(at.z);
        }

        private void GoTo(Vector2 to, string name)
        {
            Screen.Go(to, name);
            map.Recentre();
            list = false;
        }

        private void DrawList(PhoneUi ui, Rect area)
        {
            float width = area.width - 2f * Pad;
            query = ui.Field("car.search", new Rect(Pad, area.y, width, FieldHeight), query, 40, "Search a place, street or address");
            if (searched != query)
            {
                searched = query;
                scroll = 0f;
                MapPlaces.Search(query, found, MostFound);
            }
            float top = area.y + FieldHeight + Gap;
            Rect view = new Rect(area.x, top, area.width, area.yMax - top - 4f);
            if (found.Count == 0)
            {
                ui.Label(view, "Nothing found. Try a street name with a number.", ui.Theme.smallCentre);
                return;
            }
            scroll = ui.BeginList(view, scroll, found.Count * (Row + Gap));
            int picked = -1;
            for (int i = 0; i < found.Count; i++)
            {
                float y = i * (Row + Gap);
                if (ui.Near(y, Row) && ListRow(ui, new Rect(Pad, y, width, Row), found[i].name, found[i].under, 150f))
                {
                    picked = i;
                }
            }
            ui.EndList();
            if (picked >= 0)
            {
                GoTo(found[picked].at, found[picked].name);
            }
        }
    }
}
