using CityGame.Phones.UI;
using UnityEngine;

namespace CityGame.Vehicles.Screens
{
    /// <summary>
    /// The map on a car display: the one map of the island (<see cref="CityMapView"/>) with the route as a coloured line, the destination and the car.
    /// Nothing is painted on the road itself.
    /// </summary>
    public static class CarMap
    {
        private static readonly Color Me = new Color(1f, 0.86f, 0.2f);
        private static readonly Color Behind = new Color(0f, 0f, 0f, 0.65f);

        public static void Draw(PhoneUi ui, Rect view, CityMapView map, CarScreen screen, bool names, bool use)
        {
            VehicleNet car = screen.Car;
            Vector3 at = car != null ? car.Shown.position : Vector3.zero;
            Vector2 me = new Vector2(at.x, at.z);
            map.Handle(ui, view, me, use);
            map.Begin(ui, view, CarScreenPrefs.Warm, screen.Navigator, me);
            if (names)
            {
                map.Reserve(me);
                if (screen.Navigator.Active)
                {
                    // The box with the next turn.
                    map.Reserve(new Rect(0f, 0f, view.width, 50f));
                }
                map.Names();
            }
            map.Arrow(me, car != null ? car.Shown.yaw : 0f, view.position, Behind, Me);
            map.End();
        }
    }
}
