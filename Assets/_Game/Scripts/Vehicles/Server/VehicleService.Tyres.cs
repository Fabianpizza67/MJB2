using System.Collections.Generic;
using CityGame.Phones;
using CityGame.Player;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>
    /// Tyres wear while a car drives, much faster while they spin, lock or slide. Counted here on the server from its own simulation, per axle,
    /// and stored with the car. The garages fit new ones; the damage of a wheel is something else (that is what makes a car pull to one side).
    /// </summary>
    public sealed partial class VehicleService
    {
        /// <summary>Repair jobs of a garage: two new tyres at the front, or at the rear.</summary>
        public const string FrontTyres = "w0";
        public const string RearTyres = "w1";

        /// <summary>Server, every frame per car that moved by itself: metres rolled, and metres each axle slid.</summary>
        public void WearTyres(VehicleNet net, float rolled, float slidFront, float slidRear)
        {
            VehicleEntry entry = Find(net);
            if (entry == null || net.Model.IsTrailer || rolled <= 0f && slidFront <= 0f && slidRear <= 0f)
            {
                return;
            }
            TyreConfig config = VehicleConfigStore.Current.tyres;
            SavedVehicle v = entry.saved;
            entry.dirty = true;
            string worn = Wear(config, v, rolled, slidFront, slidRear);
            if (worn != null && net.Seats.Driver != VehicleSeats.Empty)
            {
                PlayerMessages.Send(net.Seats.Driver, "The " + worn + " tyres of " + v.plate + " are getting worn: less grip, above all in the rain. A garage fits new ones.");
            }
        }

        /// <summary>Takes the wear off the tyres. Gives "front" or "rear" the moment that axle gets worn, so the driver hears it once.</summary>
        public static string Wear(TyreConfig config, SavedVehicle v, float rolled, float slidFront, float slidRear)
        {
            float front = v.tyreFront;
            float rear = v.tyreRear;
            v.tyreFront = TyreRules.After(config, front, rolled, slidFront);
            v.tyreRear = TyreRules.After(config, rear, rolled, slidRear);
            return front >= config.warn_below && v.tyreFront < config.warn_below ? "front" : rear >= config.warn_below && v.tyreRear < config.warn_below ? "rear" : null;
        }

        /// <summary>The axles that are worn enough for new tyres, as jobs for a garage.</summary>
        public static void WornOf(VehicleEntry entry, List<Broken> all)
        {
            VehicleConfig config = VehicleConfigStore.Current;
            VehicleModelConfig model = config.Model(entry.modelIndex);
            if (model.IsTrailer)
            {
                return;
            }
            long cents = TyreRules.AxleCents(config.tyres, model);
            if (entry.saved.tyreFront < TyreRules.WorthIt)
            {
                all.Add(new Broken { kind = FrontTyres, name = "new front tyres", cents = cents });
            }
            if (entry.saved.tyreRear < TyreRules.WorthIt)
            {
                all.Add(new Broken { kind = RearTyres, name = "new rear tyres", cents = cents });
            }
        }

        public static bool IsTyres(string kind)
        {
            return kind == FrontTyres || kind == RearTyres;
        }

        /// <summary>"front 62 % (used), rear 28 % (worn)".</summary>
        public static string TyresText(SavedVehicle v)
        {
            TyreConfig config = VehicleConfigStore.Current.tyres;
            return "front " + Mathf.CeilToInt(v.tyreFront) + " % (" + TyreRules.Word(config, v.tyreFront) + "), rear " + Mathf.CeilToInt(v.tyreRear) + " % (" + TyreRules.Word(config, v.tyreRear) + ")";
        }

        private static void NewTyres(VehicleEntry entry)
        {
            entry.saved.tyreFront = TyreRules.New;
            entry.saved.tyreRear = TyreRules.New;
        }

        /// <summary>The tyres of a car at this percentage, for an admin who wants to see or test it.</summary>
        private string AdminTyres(VehicleEntry entry, string typed, out bool changed)
        {
            changed = false;
            if (!int.TryParse(typed, out int percent) || percent < 0 || percent > 100)
            {
                return "settyres <plate> <0 to 100>: 100 is new.";
            }
            entry.saved.tyreFront = percent;
            entry.saved.tyreRear = percent;
            AfterRepair(entry);
            Save(entry);
            changed = true;
            return "The tyres of " + entry.saved.plate + ": " + TyresText(entry.saved) + ".";
        }
    }
}
