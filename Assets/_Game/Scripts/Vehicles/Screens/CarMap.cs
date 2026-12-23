using CityGame.Phones.UI;
using CityGame.World.Roads;
using UnityEngine;

namespace CityGame.Vehicles.Screens
{
    /// <summary>
    /// The map on a car display: the phone's cached picture, the route as a coloured line, the destination and the car. North is up.
    /// Nothing is painted on the road itself.
    /// </summary>
    public sealed class CarMap
    {
        private static readonly Color Line = new Color(0.16f, 0.55f, 1f);
        private static readonly Color LineEdge = new Color(1f, 1f, 1f, 0.9f);
        private static readonly Color Me = new Color(1f, 0.86f, 0.2f);

        private Texture picture;
        private int area = -1;

        /// <summary>Outside of OnGUI (making the picture can render a camera): the picture for where the car is.</summary>
        public void Prepare(Vector3 car)
        {
            area = PhoneMap.AreaOf(car.x, car.z);
            picture = PhoneMap.Get(area, CarScreenPrefs.Warm);
        }

        public void Forget()
        {
            picture = null;
            area = -1;
        }

        public Rect Covers => area >= 0 ? PhoneMap.Areas[area] : PhoneMap.Areas[PhoneMap.City];

        /// <summary>The world point under a point of the drawn map.</summary>
        public static Vector2 WorldAt(Rect view, Vector2 pointer, Vector2 centre, float unitsPerMetre)
        {
            Vector2 from = (pointer - view.center) / unitsPerMetre;
            return new Vector2(centre.x + from.x, centre.y - from.y);
        }

        public void Draw(PhoneUi ui, Rect view, Vector2 centre, float unitsPerMetre, RouteNavigator route, Vector3 car, float yaw)
        {
            ui.Fill(view, CarScreenPrefs.Warm ? ui.Theme.card : new Color(0.2f, 0.25f, 0.28f), 4f);
            if (Event.current.type != EventType.Repaint)
            {
                return;
            }
            if (picture == null)
            {
                ui.Label(view, "Loading the map...", ui.Theme.smallCentre);
                return;
            }
            GUI.BeginGroup(view);
            Vector2 middle = view.size * 0.5f;
            Rect covers = Covers;
            Vector2 corner = middle + new Vector2(covers.xMin - centre.x, centre.y - covers.yMax) * unitsPerMetre;
            ui.Picture(new Rect(corner.x, corner.y, covers.width * unitsPerMetre, covers.height * unitsPerMetre), picture, ui.Theme.picture);
            if (route.Active && area != PhoneMap.TestArea)
            {
                DrawRoute(ui, route, middle, centre, unitsPerMetre, LineEdge, 7f);
                DrawRoute(ui, route, middle, centre, unitsPerMetre, Line, 4.5f);
                Vector2 goal = To(route.Route.points[route.Route.points.Count - 1], middle, centre, unitsPerMetre);
                ui.Fill(new Rect(goal.x - 9f, goal.y - 9f, 18f, 18f), Color.white, 9f);
                ui.Picture(new Rect(goal.x - 7f, goal.y - 7f, 14f, 14f), PhoneIcons.Get("flag"), ui.Theme.bad);
            }
            Vector2 at = To(new Vector2(car.x, car.z), middle, centre, unitsPerMetre);
            Matrix4x4 previous = GUI.matrix;
            // The matrix works on the whole screen, not on this group: turn around the arrow's place there.
            Vector2 pivot = at + view.position;
            GUI.matrix = previous * Matrix4x4.TRS(pivot, Quaternion.Euler(0f, 0f, yaw), Vector3.one) * Matrix4x4.Translate(-pivot);
            ui.Fill(new Rect(at.x - 11f, at.y - 11f, 22f, 22f), new Color(0f, 0f, 0f, 0.65f), 11f);
            ui.Picture(new Rect(at.x - 8.5f, at.y - 8.5f, 17f, 17f), PhoneIcons.Get("arrow"), Me);
            GUI.matrix = previous;
            GUI.EndGroup();
        }

        private static Vector2 To(Vector2 world, Vector2 middle, Vector2 centre, float unitsPerMetre)
        {
            return middle + new Vector2(world.x - centre.x, centre.y - world.y) * unitsPerMetre;
        }

        /// <summary>The rest of the route from the car on. Streets along the axes are one rectangle each, slanted ones a row of dots.</summary>
        private static void DrawRoute(PhoneUi ui, RouteNavigator route, Vector2 middle, Vector2 centre, float unitsPerMetre, Color colour, float width)
        {
            Vector2 from = To(route.OnRoute, middle, centre, unitsPerMetre);
            float half = width * 0.5f;
            for (int i = route.Leg + 1; i < route.Route.points.Count; i++)
            {
                Vector2 to = To(route.Route.points[i], middle, centre, unitsPerMetre);
                Vector2 d = to - from;
                if (Mathf.Abs(d.x) < 1f || Mathf.Abs(d.y) < 1f)
                {
                    ui.Fill(Rect.MinMaxRect(Mathf.Min(from.x, to.x) - half, Mathf.Min(from.y, to.y) - half, Mathf.Max(from.x, to.x) + half, Mathf.Max(from.y, to.y) + half),
                        colour, half);
                }
                else
                {
                    int dots = Mathf.Clamp(Mathf.CeilToInt(d.magnitude / 3f), 1, 60);
                    for (int k = 0; k <= dots; k++)
                    {
                        Vector2 p = from + d * (k / (float)dots);
                        ui.Fill(new Rect(p.x - half, p.y - half, width, width), colour, half);
                    }
                }
                from = to;
            }
        }
    }
}
