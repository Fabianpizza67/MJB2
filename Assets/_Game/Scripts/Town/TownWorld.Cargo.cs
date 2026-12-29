using CityGame.Life;
using CityGame.Vehicles;
using UnityEngine;

namespace CityGame.Town
{
    /// <summary>
    /// People in the back of a van are not allowed there. An officer has to see them: only while the back doors are open, and only from behind.
    /// Everybody in the back gets a fine, and the driver is stopped for it.
    /// </summary>
    public sealed partial class TownWorld
    {
        private const float CargoKmh = 6f;
        private const double CargoAgain = 300d;

        private void WatchCargo(double now)
        {
            for (int i = 0; i < movers.Count; i++)
            {
                VehicleNet van = movers[i].car;
                if (van == null || !van.HasCargoSpace || van.Model.IsAmbulance || !van.RearOpen || van.Cargo.Count == 0 || movers[i].speed * 3.6f < CargoKmh)
                {
                    continue;
                }
                Vector3 behind = van.DeckExit;
                TownAgent by = Witness(behind);
                if (by == null || Vector3.Dot(by.now.at - behind, van.transform.forward) > 0f)
                {
                    continue;
                }
                VehicleSeats cargo = van.Cargo;
                bool seen = false;
                for (int k = 0; k < VanCargo.MostPeople; k++)
                {
                    LifePlayer p = cargo[k] != VehicleSeats.Empty ? life.Player(cargo[k]) : null;
                    if (p == null || Exempt(p) || Colleague(p))
                    {
                        continue;
                    }
                    seen = true;
                    Eyed e = Of(p.owner);
                    if (now < e.cargoUntil)
                    {
                        continue;
                    }
                    e.cargoUntil = now + CargoAgain;
                    if (life.IsNewHere(p.owner))
                    {
                        life.Tell(p.client, "Police: \"Get out of the back of that van! You are new here, so this is only a warning.\"");
                    }
                    else
                    {
                        life.GiveFine(p.owner, LawRules.CargoRide, life.OffenceCents(LawRules.CargoRide), LifeWorld.PlaceName(behind), "Police");
                    }
                }
                LifePlayer driver = seen ? life.Player(movers[i].driver) : null;
                if (driver == null || Exempt(driver) || Colleague(driver) || now < Of(driver.owner).cargoUntil)
                {
                    continue;
                }
                Of(driver.owner).cargoUntil = now + CargoAgain;
                Notice(driver, by, LawRules.CargoRide, life.OffenceCents(LawRules.CargoRide), false, now);
            }
        }
    }
}
