using System.Collections.Generic;
using CityGame.Vehicles;
using UnityEngine;

namespace CityGame.Life
{
    /// <summary>The cars of the police: four at the station, only for officers at work. Also putting somebody in handcuffs in a car.</summary>
    public sealed partial class LifeWorld
    {
        public const string PoliceModel = "politie";
        private const int PoliceCars = 4;

        // The bays on the west side of the car park of the station.
        private static readonly Vector3[] PoliceBays =
        {
            new Vector3(718.8f, 0.25f, -63.1f), new Vector3(718.8f, 0.25f, -60.4f), new Vector3(718.8f, 0.25f, -57.7f), new Vector3(718.8f, 0.25f, -55f)
        };

        private bool carsChecked;

        public static bool IsPoliceCar(VehicleEntry car)
        {
            return car.saved.ownerAccountId == 0 && car.saved.model == PoliceModel;
        }

        private bool IsOfficer(long person)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].owner == person)
                {
                    return list[i].duty == Jobs.Police;
                }
            }
            return false;
        }

        /// <summary>For the car service: does somebody have the key of a car that belongs to no person? Null = the normal rule.</summary>
        public bool? HasCarKey(long person, VehicleEntry car)
        {
            return IsPoliceCar(car) && IsOfficer(person) || Medical.HasKey(person, car) ? true : Companies.VehicleKey(person, car);
        }

        private static List<VehicleEntry> Fleet()
        {
            List<VehicleEntry> cars = new List<VehicleEntry>();
            foreach (VehicleEntry car in VehicleService.Current.Entries)
            {
                if (IsPoliceCar(car))
                {
                    cars.Add(car);
                }
            }
            return cars;
        }

        public static bool Taken(Vector3 bay)
        {
            foreach (VehicleEntry car in VehicleService.Current.Entries)
            {
                Vector3 at = car.net != null ? car.net.transform.position : new Vector3(car.saved.x, 0f, car.saved.z);
                if (new Vector2(at.x - bay.x, at.z - bay.z).sqrMagnitude < 3f)
                {
                    return true;
                }
            }
            return false;
        }

        private static bool PutAtStation()
        {
            for (int i = 0; i < PoliceBays.Length; i++)
            {
                if (!Taken(PoliceBays[i]))
                {
                    VehicleService.Current.Create(0, string.Empty, VehicleConfigStore.Current.ModelIndex(PoliceModel), 0, PoliceBays[i], 90f, true);
                    return true;
                }
            }
            return false;
        }

        /// <summary>Once per start, when the first person is in the world: the cars that are not there yet.</summary>
        private void CheckPoliceCars()
        {
            if (carsChecked || list.Count == 0 || !VehicleService.Exists)
            {
                return;
            }
            carsChecked = true;
            for (int have = Fleet().Count; have < PoliceCars && PutAtStation(); have++)
            {
            }
        }

        private string BringPoliceCar(ulong client)
        {
            if (!VehicleService.Exists)
            {
                return "Not now.";
            }
            List<VehicleEntry> fleet = Fleet();
            for (int i = 0; i < PoliceBays.Length; i++)
            {
                for (int c = 0; c < fleet.Count; c++)
                {
                    if (fleet[c].net != null && (fleet[c].net.transform.position - PoliceBays[i]).sqrMagnitude < 3f)
                    {
                        return "There is a car in the car park: " + fleet[c].saved.plate + ".";
                    }
                }
            }
            // An empty one from somewhere in town comes back as good as new.
            VehicleEntry old = fleet.Find(c => c.net == null || c.net.Seats.Count == 0 && c.net.Authority.State.SpeedKmh < 2f);
            if (old == null && fleet.Count >= PoliceCars)
            {
                return "All police cars are in use.";
            }
            if (old != null)
            {
                VehicleService.Current.Remove(old);
            }
            return PutAtStation() ? "A car is ready in the car park next to the station." : "The car park is full.";
        }

        public string PutIn(LifePlayer officer, LifePlayer target)
        {
            VehicleEntry car = CarNear(officer.client);
            if (car == null || car.net == null)
            {
                return "There is no car close by.";
            }
            if (car.net.Locked && !VehicleService.Current.HasKey(officer.owner, car.saved.id))
            {
                return "That car is locked.";
            }
            if (car.net.Seats.SeatOf(target.client) >= 0)
            {
                return "They are already in it.";
            }
            if (target.Led)
            {
                StopLeading(target, false);
            }
            // Badly hurt people lie in the back of an ambulance, and of a van whose seat is taken.
            bool lies = car.net.HasCargoSpace && Medical.Of(target.owner).body.down;
            string no = lies && car.net.Model.IsAmbulance ? VehicleService.Current.LayInBack(car, target.client) : VehicleService.Current.SeatPrisoner(car, target.client);
            if (no != null && lies && !car.net.Model.IsAmbulance)
            {
                no = VehicleService.Current.LayInBack(car, target.client);
            }
            if (no != null)
            {
                Vector3? here = Where(officer.client);
                Place(target.client, here ?? Vector3.zero, 0f);
                return no;
            }
            return "They are in the car.";
        }

        private string TakeOut(LifePlayer officer, string plate)
        {
            VehicleEntry car = CarNear(officer.client);
            if (car == null || car.net == null || car.saved.plate != plate)
            {
                return "The car is too far away.";
            }
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].cuffed && car.net.Seats.SeatOf(list[i].client) >= 0)
                {
                    VehicleService.Current.TryExit(car.net, list[i].client, true);
                    return NameOf(list[i].owner) + " is out of the car.";
                }
            }
            return "Nobody in handcuffs is in it.";
        }
    }
}
