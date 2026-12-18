using System;
using System.Collections.Generic;
using CityGame.Vehicles;

namespace CityGame.Phones
{
    /// <summary>
    /// The car brand apps: which ones fit the owner's cars, and what they can do with one car. Every request is checked again here: the
    /// phone must be unlocked, the app installed, and the car the player's own and of that brand. A key is not enough.
    /// </summary>
    public sealed partial class PhoneService
    {
        public const string CommandLock = "lock";
        public const string CommandFind = "find";
        public const string CommandHeat = "heat";
        public const string CommandAuto = "auto";

        private const double BrandSeconds = 0.8d;

        /// <summary>The brand apps the owner's cars come with.</summary>
        public Func<PhoneEntry, HashSet<string>> BrandAppsOf = PhoneCars.AppsOf;

        public Func<PhoneEntry, string, PhoneBrandCarsView> BrandCarsOf = PhoneCars.OfBrand;

        /// <summary>Does it and says what happened; ok = false when the car is not the owner's or has no such app.</summary>
        public Func<PhoneEntry, PhoneRequest, PhoneResultView> CarCommand = PhoneCars.Command;

        private bool Uses(PhoneEntry entry, string app)
        {
            PhoneAppInfo info = PhoneApps.Find(app);
            return info != null && info.needsCar && PhoneApps.IsInstalled(info, entry.data.apps, BrandAppsOf(entry));
        }

        private PhoneResultView BrandCars(PhoneEntry entry, string app)
        {
            if (!Uses(entry, app))
            {
                return No("You need the app and a compatible car.");
            }
            DateTime now = UtcNow();
            if (now >= entry.nextBrandCars)
            {
                entry.nextBrandCars = now.AddSeconds(BrandSeconds);
                SendBrandCars(entry, app);
            }
            return null;
        }

        private PhoneResultView Command(PhoneEntry entry, PhoneRequest request)
        {
            if (!Uses(entry, request.text))
            {
                return No("You need the app and a compatible car.");
            }
            PhoneResultView result = CarCommand(entry, request);
            SendBrandCars(entry, request.text);
            return result;
        }

        private void SendBrandCars(PhoneEntry entry, string app)
        {
            Send(entry.clientId, PhoneSection.BrandCars, BrandCarsOf(entry, app));
        }

        /// <summary>An owner got or lost a car: their app store and home screen change at once.</summary>
        public void CarsChanged(long ownerId)
        {
            foreach (PhoneEntry entry in entries.Values)
            {
                if (entry.key == ownerId)
                {
                    SendApps(entry);
                }
            }
        }
    }
}
