using System.Collections.Generic;
using CityGame.Vehicles;
using UnityEngine;

namespace CityGame.Phones
{
    /// <summary>
    /// The bridge between a phone and the owner's own cars: where they are for the maps app (cars of the cheapest tier have no tracker)
    /// and what the brand apps show and do.
    /// </summary>
    public static class PhoneCars
    {
        public const string TierWithoutTracker = "cheap";

        public static PhoneCarsView Of(PhoneEntry entry)
        {
            List<PhoneCarView> cars = new List<PhoneCarView>();
            int untracked = 0;
            if (VehicleService.Exists)
            {
                foreach (VehicleEntry car in VehicleService.Current.Entries)
                {
                    if (car.saved.ownerAccountId != entry.key)
                    {
                        continue;
                    }
                    VehicleModelConfig model = VehicleConfigStore.Current.Model(car.modelIndex);
                    if (Life.LifeWorld.Exists && Life.LifeWorld.Current.Cars.Theft.IsAway(car.saved.id) || !HasTracker(car))
                    {
                        untracked++;
                        continue;
                    }
                    Vector3 place = PlaceOf(car);
                    cars.Add(new PhoneCarView { name = model.FullName, plate = car.saved.plate, x = place.x, z = place.z });
                }
            }
            return new PhoneCarsView { cars = cars.ToArray(), untracked = untracked };
        }

        /// <summary>From the factory, or built in by the garage.</summary>
        public static bool HasTracker(VehicleEntry car)
        {
            return HasTracker(VehicleConfigStore.Current.Model(car.modelIndex)) || Life.LifeWorld.Exists && Life.LifeWorld.Current.Cars.Theft.HasTracker(car.saved.id);
        }

        public static bool HasTracker(VehicleModelConfig model)
        {
            return model.tier != TierWithoutTracker;
        }

        private static Vector3 PlaceOf(VehicleEntry car)
        {
            return car.net != null ? car.net.transform.position : new Vector3(car.saved.x, car.saved.y, car.saved.z);
        }

        // ---------------------------------------------------------------- brand apps

        /// <summary>The app that came with this car, or null.</summary>
        public static string AppOf(VehicleEntry car)
        {
            VehicleConfig config = VehicleConfigStore.Current;
            return VehicleEquipment.AppOf(config, config.Model(car.modelIndex));
        }

        public static HashSet<string> AppsOf(PhoneEntry entry)
        {
            HashSet<string> apps = new HashSet<string>();
            if (VehicleService.Exists)
            {
                foreach (VehicleEntry car in VehicleService.Current.Entries)
                {
                    string app = car.saved.ownerAccountId == entry.key ? AppOf(car) : null;
                    if (app != null)
                    {
                        apps.Add(app);
                    }
                }
            }
            return apps;
        }

        public static PhoneBrandCarsView OfBrand(PhoneEntry entry, string app)
        {
            List<PhoneBrandCarView> cars = new List<PhoneBrandCarView>();
            if (VehicleService.Exists)
            {
                foreach (VehicleEntry car in VehicleService.Current.Entries)
                {
                    if (car.saved.ownerAccountId != entry.key || AppOf(car) != app)
                    {
                        continue;
                    }
                    Vector3 place = PlaceOf(car);
                    cars.Add(new PhoneBrandCarView
                    {
                        id = car.saved.id, name = VehicleConfigStore.Current.Model(car.modelIndex).FullName, plate = car.saved.plate, x = place.x, z = place.z,
                        locked = car.saved.locked, heating = VehicleService.IsHeating(car), autoUnlock = car.saved.autoUnlock
                    });
                }
            }
            return new PhoneBrandCarsView { app = app, cars = cars.ToArray() };
        }

        public static PhoneResultView Command(PhoneEntry entry, PhoneRequest request)
        {
            VehicleService service = VehicleService.Exists ? VehicleService.Current : null;
            VehicleEntry car = service?.FindId(request.id);
            if (car == null || car.saved.ownerAccountId != entry.key || AppOf(car) != request.text)
            {
                return new PhoneResultView { ok = false, text = "That is not your car." };
            }
            string plate = car.saved.plate;
            switch (request.text2)
            {
                case PhoneService.CommandLock:
                    service.SetLocked(car, request.on);
                    return Done(plate + (request.on ? " is locked." : " is unlocked."));
                case PhoneService.CommandFind:
                    return service.TryFind(car) ? Done(plate + " flashes its lights and honks.") : new PhoneResultView { ok = false, text = "Wait a moment before you try again." };
                case PhoneService.CommandHeat:
                    service.SetHeating(car, request.on);
                    return Done(request.on ? plate + " warms up. The seats will be nice and warm." : "Pre-heating is off.");
                case PhoneService.CommandAuto:
                    service.SetAutoUnlock(car, request.on);
                    return Done(request.on ? plate + " opens when you come close and locks when you leave." : "Auto-unlock is off.");
                default:
                    return new PhoneResultView { ok = false, text = "Unknown request." };
            }
        }

        private static PhoneResultView Done(string text)
        {
            return new PhoneResultView { ok = true, text = text };
        }

        /// <summary>The app was removed: its cars no longer open by themselves.</summary>
        public static void AppRemoved(PhoneEntry entry, string app)
        {
            if (!VehicleService.Exists)
            {
                return;
            }
            foreach (VehicleEntry car in VehicleService.Current.Entries)
            {
                if (car.saved.ownerAccountId == entry.key && AppOf(car) == app)
                {
                    VehicleService.Current.SetAutoUnlock(car, false);
                }
            }
        }
    }
}
