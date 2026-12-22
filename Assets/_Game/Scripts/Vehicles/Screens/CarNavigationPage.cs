using CityGame.Phones.UI;
using CityGame.World.Roads;
using UnityEngine;

namespace CityGame.Vehicles.Screens
{
    /// <summary>Navigation: pick a place from the list or tap the map, then follow the line, the arrow and the distance to the next turn.</summary>
    public sealed class CarNavigationPage : CarPage
    {
        private const float SideWidth = 92f;
        private static readonly float[] Zooms = { 1.1f, 1.9f, 3.2f, 5.5f };

        private readonly DistanceText turnText = new DistanceText();
        private readonly DistanceText leftText = new DistanceText();
        private int zoom = 1;
        private bool follow = true;
        private Vector2 centre;
        private bool list;
        private float scroll;
        private string toPlace;
        private string toPlaceFor;

        public override string Title => list ? "Where to?" : "Navigation";

        private RouteNavigator Navigator => Screen.Navigator;

        public override void Opened()
        {
            base.Opened();
            list = false;
            follow = true;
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
            float x = area.xMax - SideWidth;
            float y = area.y;
            if (ui.Button(new Rect(x, y, SideWidth - Pad, 34f), "Places", !Navigator.Active))
            {
                list = true;
            }
            y += 39f;
            float half = (SideWidth - Pad - 4f) * 0.5f;
            if (ui.Button(new Rect(x, y, half, 34f), "+") && zoom < Zooms.Length - 1)
            {
                zoom++;
            }
            if (ui.Button(new Rect(x + half + 4f, y, half, 34f), "-") && zoom > 0)
            {
                zoom--;
            }
            y += 39f;
            if (ui.Button(new Rect(x, y, SideWidth - Pad, 34f), "My car", follow))
            {
                follow = true;
            }
            y += 39f;
            if (Navigator.Active)
            {
                if (ui.Button(new Rect(x, y, SideWidth - Pad, 34f), "Stop", ui.Theme.bad, ui.Theme.contrast ? Color.black : Color.white))
                {
                    Navigator.Stop();
                }
                ui.Label(new Rect(x, y + 36f, SideWidth - Pad, 18f), leftText.Of(Navigator.MetresLeft), ui.Theme.smallCentre, ui.Theme.text);
            }

            Rect map = new Rect(Pad, area.y, area.width - SideWidth - 2f * Pad, area.height - Pad);
            VehicleNet car = Screen.Car;
            Vector3 at = car != null ? car.Shown.position : Vector3.zero;
            if (follow)
            {
                centre = new Vector2(at.x, at.z);
            }
            Vector2 drag = ui.DragIn(map);
            if (drag != Vector2.zero)
            {
                follow = false;
                centre += new Vector2(-drag.x, drag.y) / Zooms[zoom];
                Rect covers = Screen.Map.Covers;
                centre = new Vector2(Mathf.Clamp(centre.x, covers.xMin, covers.xMax), Mathf.Clamp(centre.y, covers.yMin, covers.yMax));
            }
            Screen.Map.Draw(ui, map, centre, Zooms[zoom], Navigator, at, car != null ? car.Shown.yaw : 0f);
            DrawGuide(ui, map);
            if (ui.Hit(map, 4f))
            {
                GoTo(CarMap.WorldAt(map, ui.Pointer, centre, Zooms[zoom]), "the chosen point");
            }
        }

        /// <summary>The map with the next turn, without buttons (home screen of a big screen, driver display).</summary>
        public void DrawPreview(PhoneUi ui, Rect map)
        {
            VehicleNet car = Screen.Car;
            if (car == null)
            {
                return;
            }
            Vector3 at = car.Shown.position;
            Screen.Map.Draw(ui, map, new Vector2(at.x, at.z), Zooms[1], Navigator, at, car.Shown.yaw);
            DrawGuide(ui, map);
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
            if (car != null && !OnCityMap(car.Shown.position))
            {
                return "There is no navigation in the test area.";
            }
            if (!Navigator.Active)
            {
                return null;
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
            return PhoneMap.AreaOf(at.x, at.z) != PhoneMap.TestArea;
        }

        private void GoTo(Vector2 to, string name)
        {
            VehicleNet car = Screen.Car;
            if (car == null || !OnCityMap(car.Shown.position))
            {
                return;
            }
            Vector3 at = car.Shown.position;
            Navigator.Start(new Vector2(at.x, at.z), to, name);
            follow = true;
            list = false;
        }

        private void DrawList(PhoneUi ui, Rect area)
        {
            RoadPlace[] places = RoadGraph.City.places;
            float width = area.width - 2f * Pad;
            Rect view = new Rect(area.x, area.y, area.width, area.height - 4f);
            scroll = ui.BeginList(view, scroll, places.Length * (Row + Gap));
            int picked = -1;
            for (int i = 0; i < places.Length; i++)
            {
                float y = i * (Row + Gap);
                if (ui.Near(y, Row) && ListRow(ui, new Rect(Pad, y, width, Row), places[i].name, string.Empty))
                {
                    picked = i;
                }
            }
            ui.EndList();
            if (picked >= 0)
            {
                GoTo(places[picked].At, places[picked].name);
            }
        }
    }
}
