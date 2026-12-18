using System.Collections.Generic;
using CityGame.Vehicles;
using UnityEngine;

namespace CityGame.Phones
{
    /// <summary>Where a player's own cars are, for the maps app. Cars of the cheapest tier have no tracker.</summary>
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
                    if (!HasTracker(model))
                    {
                        untracked++;
                        continue;
                    }
                    Vector3 place = car.net != null ? car.net.transform.position : new Vector3(car.saved.x, car.saved.y, car.saved.z);
                    cars.Add(new PhoneCarView { name = model.brand + " " + model.name, plate = car.saved.plate, x = place.x, z = place.z });
                }
            }
            return new PhoneCarsView { cars = cars.ToArray(), untracked = untracked };
        }

        public static bool HasTracker(VehicleModelConfig model)
        {
            return model.tier != TierWithoutTracker;
        }
    }
}
