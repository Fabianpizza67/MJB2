using CityGame.Economy;
using CityGame.Life;
using CityGame.Vehicles;
using CityGame.World.Coast;
using UnityEngine;

namespace CityGame.CarTrade
{
    /// <summary>What the garage sells against thieves, and a place for a car that is brought back.</summary>
    public sealed partial class CarWorld
    {
        /// <summary>Stealing cars, and what helps against it.</summary>
        public readonly CarTheft Theft;

        private void SecurityRows(VehicleEntry car, MenuPage page)
        {
            if (!IsBought(car))
            {
                return;
            }
            CarGuard g = Theft.Look(car.saved.id);
            TheftRules rules = life.config.theft;
            string name = car.saved.plate;
            bool factory = TheftRules.FactoryAlarm(ModelOf(car).tier, car.saved.id);
            Offer(page, g != null && g.alarm, name + (factory ? ": a better alarm than the one it has" : ": an alarm"), name + " has a good alarm.", "alarm", car, rules.alarm_cents);
            Offer(page, g != null && g.immobiliser, name + ": an immobiliser, the engine is harder to start without the key", name + " has an immobiliser.", "immobiliser", car, rules.immobiliser_cents);
            Offer(page, g != null && g.tracker, name + ": a tracker for the police and your phone", name + " has a tracker.", "tracker", car, rules.tracker_cents);
        }

        private static void Offer(MenuPage page, bool has, string offer, string done, string what, VehicleEntry car, long cents)
        {
            if (has)
            {
                page.Line(done);
            }
            else
            {
                page.Button(offer + "   " + Money.Format(cents), what + " " + car.saved.id + " " + cents, true);
            }
        }

        /// <summary>One thing against thieves, built in now. Null when the act is something else.</summary>
        public string BuySecurity(LifePlayer player, string what, long id, long seen)
        {
            TheftRules rules = life.config.theft;
            long cents = what == "alarm" ? rules.alarm_cents : what == "immobiliser" ? rules.immobiliser_cents : what == "tracker" ? rules.tracker_cents : -1;
            if (cents < 0)
            {
                return null;
            }
            VehicleEntry car = CarsAtGarage(player).Find(c => c.saved.id == id);
            if (car == null || !IsBought(car) || car.saved.ownerAccountId != player.owner)
            {
                return "That is not a car of yours in front of the garage.";
            }
            if (cents != seen)
            {
                return "It costs " + Money.Format(cents) + " now. Have another look.";
            }
            if (Theft.Has(id, what))
            {
                return "It has one already.";
            }
            LifeChange change = new LifeChange();
            string no = life.Companies.PlayerPays(player, cents, player.payCash, WalletAccounts.External, "Garage: " + what + " for " + car.saved.plate, change, out _);
            if (no != null)
            {
                return no;
            }
            Theft.Fit(id, what, change);
            life.Store(change);
            LifeWorld.Log(life.Person(player.owner).username + " bought " + what + " for " + car.saved.plate + " (" + cents + " cents).");
            return "Built in. It helps, but nothing keeps every thief out: lock your car, and put it in a garage at night.";
        }

        /// <summary>A free place in the car park near the dealer, or the nearest free one after that.</summary>
        internal bool PlaceFor(VehicleEntry car, out Vector4 bay)
        {
            if (ModelOf(car).IsBig)
            {
                return FreeTruckPlace(ModelOf(car).IsTrailer, out bay);
            }
            if (FreeBay(false, out bay))
            {
                return true;
            }
            bool found = SafeSpots.ForCar(Front(World.Island.CityPlaces.Dealer), Occupied, out Vector3 spot, out float yaw);
            bay = new Vector4(spot.x, spot.y + 0.2f, spot.z, yaw);
            return found;
        }

        private bool Occupied(Vector3 at)
        {
            foreach (VehicleEntry car in Cars().Entries)
            {
                if (!Theft.IsAway(car.saved.id) && Flat(CarAt(car), at) < 3f)
                {
                    return true;
                }
            }
            return false;
        }
    }
}
