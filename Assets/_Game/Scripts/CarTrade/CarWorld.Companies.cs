using CityGame.Life;
using CityGame.Vehicles;

namespace CityGame.CarTrade
{
    /// <summary>The papers of cars that go through a dealer company. Everything lands in the change of that sale, so it is stored together with the money.</summary>
    public sealed partial class CarWorld
    {
        /// <summary>A new car from the harbour has papers with the price of the town: that is what a trade-in counts with, whatever a company asks for it.</summary>
        internal void NewPapers(VehicleEntry car, LifeChange change)
        {
            CarPapers p = new CarPapers { newCents = Rules.PriceOf(car.saved.model), bought = life.Now() };
            papers[car.saved.id] = p;
            change.Write(LifeTables.CarPapers, car.saved.id, p.newCents, p.bought);
        }

        /// <summary>A company sold a car to somebody. A new car starts to lose value now; a used one goes on where it was.</summary>
        internal void SoldByDealer(VehicleEntry car, bool used, long buyer, long cents, long fee, LifeChange change)
        {
            if (!used)
            {
                NewPapers(car, change);
            }
            Book(change, used ? "used" : "dealer", car, 0, buyer, cents, fee);
        }

        /// <summary>Somebody sold a car to a company.</summary>
        internal void BoughtByDealer(VehicleEntry car, long seller, long cents, long fee, LifeChange change)
        {
            if (adverts.Remove(car.saved.id))
            {
                change.Delete(LifeTables.CarAdverts, car.saved.id);
            }
            Book(change, "todealer", car, seller, 0, cents, fee);
        }
    }
}
