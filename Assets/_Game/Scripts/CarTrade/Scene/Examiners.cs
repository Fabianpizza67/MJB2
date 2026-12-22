using System.Collections.Generic;
using CityGame.Life.Scene;
using CityGame.Vehicles;
using UnityEngine;

namespace CityGame.CarTrade.Scene
{
    /// <summary>On the computer of a player: the examiner in the passenger seat of a car that is used for a driving test.</summary>
    public static class Examiners
    {
        private const float Every = 0.5f;

        private static readonly Dictionary<VehicleNet, TownPerson> Seated = new Dictionary<VehicleNet, TownPerson>();
        private static readonly List<VehicleNet> Gone = new List<VehicleNet>();
        private static float next;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            Seated.Clear();
            next = 0f;
        }

        public static void Tick()
        {
            if (Time.unscaledTime < next)
            {
                return;
            }
            next = Time.unscaledTime + Every;
            for (int i = 0; i < VehicleNet.All.Count; i++)
            {
                VehicleNet car = VehicleNet.All[i];
                if (car.Examiner && !Seated.ContainsKey(car) && car.MountOf(1) != null)
                {
                    TownPerson person = TownPerson.Create(car.MountOf(1).Vehicle, car.MountOf(1).SeatPosition, car.MountOf(1).SeatYaw, 5200 + car.Plate.GetHashCode() % 97, 0);
                    person.Sit(car.MountOf(1));
                    Seated.Add(car, person);
                }
            }
            // The figure is a child of the car, so it goes with it; only the note about it stays behind.
            foreach (VehicleNet car in Seated.Keys)
            {
                if (car == null)
                {
                    Gone.Add(car);
                }
            }
            for (int i = 0; i < Gone.Count; i++)
            {
                Seated.Remove(Gone[i]);
            }
            Gone.Clear();
        }
    }
}
