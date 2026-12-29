using CityGame.Network;
using CityGame.Player;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.World.Interiors
{
    /// <summary>
    /// Server: the two lifts of the hospital. Every storey has its own cabin that looks the same, so a ride is: the door slides shut, a few seconds of waiting,
    /// and whoever stands in the cabin stands at the same spot in the cabin of the other storey when the door opens there.
    /// </summary>
    public sealed class HospitalLifts
    {
        private const float PerStorey = 2.2f;
        private const float Settle = 0.9f;
        private const float OpenSeconds = 9f;

        private sealed class Car
        {
            public int floor;
            public int target = -1;

            /// <summary>Under way until then; 0 while the door still has to shut.</summary>
            public float arrives;
            public float openedAt;
        }

        private readonly Car[] cars = new Car[HospitalPlaces.Lifts];
        private readonly CityDoorsNet doors;

        public HospitalLifts(CityDoorsNet doors)
        {
            this.doors = doors;
            for (int i = 0; i < cars.Length; i++)
            {
                cars[i] = new Car();
            }
        }

        public static int LiftOf(DoorSpec door)
        {
            return door.cell - 1;
        }

        public static int FloorOf(DoorSpec door)
        {
            return Mathf.RoundToInt(door.local.y / HospitalPlaces.FloorHigh);
        }

        private static DoorSpec DoorAt(int lift, int floor)
        {
            for (int i = 0; i < DoorPlan.All.Count; i++)
            {
                DoorSpec d = DoorPlan.All[i];
                if (d.kind == DoorKind.Lift && LiftOf(d) == lift && FloorOf(d) == floor)
                {
                    return d;
                }
            }
            return null;
        }

        /// <summary>Somebody pushes the button beside the door. Returns what to tell them, or null.</summary>
        public string Call(DoorSpec door)
        {
            int lift = LiftOf(door);
            int floor = FloorOf(door);
            Car car = cars[lift];
            if (car.target < 0 && car.floor == floor)
            {
                Open(car, door);
                return null;
            }
            // The other one may be here already.
            for (int i = 0; i < cars.Length; i++)
            {
                if (cars[i].target < 0 && cars[i].floor == floor)
                {
                    Open(cars[i], DoorAt(i, floor));
                    return null;
                }
            }
            if (car.target >= 0)
            {
                return car.target == floor ? "The lift is coming." : "The lift is busy. It comes when you call again.";
            }
            Send(lift, floor);
            return "The lift is coming.";
        }

        /// <summary>Sends a lift to a storey, with whoever is in it.</summary>
        public bool Send(int lift, int floor)
        {
            if (lift < 0 || lift >= cars.Length || floor < 0 || floor >= HospitalPlaces.Floors || cars[lift].target >= 0)
            {
                return false;
            }
            if (cars[lift].floor == floor)
            {
                Open(cars[lift], DoorAt(lift, floor));
                return true;
            }
            cars[lift].target = floor;
            cars[lift].arrives = 0f;
            return true;
        }

        private void Open(Car car, DoorSpec door)
        {
            car.openedAt = Time.unscaledTime;
            if (door != null)
            {
                doors.ServerOpen(door);
            }
        }

        /// <summary>A few times a second.</summary>
        public void Tick()
        {
            for (int i = 0; i < cars.Length; i++)
            {
                Car car = cars[i];
                DoorSpec here = DoorAt(i, car.floor);
                if (here == null)
                {
                    continue;
                }
                bool open = CityDoors.Open.Get(here.index);
                if (car.target < 0)
                {
                    if (open && Time.unscaledTime > car.openedAt + OpenSeconds)
                    {
                        doors.Close(here);
                    }
                    continue;
                }
                if (car.arrives <= 0f)
                {
                    // Nobody gets stuck between the doors: as long as somebody stands there it waits.
                    if (!open || doors.Close(here))
                    {
                        car.arrives = Time.unscaledTime + Settle + Mathf.Abs(car.target - car.floor) * PerStorey;
                    }
                    continue;
                }
                if (Time.unscaledTime >= car.arrives)
                {
                    Move(i, car.floor, car.target);
                    car.floor = car.target;
                    car.target = -1;
                    Open(car, DoorAt(i, car.floor));
                }
            }
        }

        private static void Move(int lift, int from, int to)
        {
            Vector3 up = Vector3.up * ((to - from) * HospitalPlaces.FloorHigh);
            NetworkManager net = NetworkManager.Singleton;
            for (int i = 0; net != null && i < net.ConnectedClientsList.Count; i++)
            {
                NetworkObject body = net.ConnectedClientsList[i].PlayerObject;
                if (body == null)
                {
                    continue;
                }
                Vector3 at = body.transform.position;
                Life.LifePlayer player = Life.LifeWorld.Exists ? Life.LifeWorld.Current.Player(net.ConnectedClientsList[i].ClientId) : null;
                // Somebody who is carried or led follows the other by themselves.
                if (HospitalPlaces.LiftOf(at) != lift || HospitalPlaces.StoreyOf(at) != from || player != null && player.Led)
                {
                    continue;
                }
                InteriorStreamer.Instance?.EnsureSolid(at + up);
                body.GetComponent<PlayerController>().ServerTeleport(at + up + Vector3.up * 0.02f, body.transform.eulerAngles.y);
            }
        }
    }
}
