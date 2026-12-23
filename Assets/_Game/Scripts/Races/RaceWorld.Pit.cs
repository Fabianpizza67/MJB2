using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Vehicles;
using CityGame.World.Coast;
using UnityEngine;

namespace CityGame.Races
{
    /// <summary>
    /// The pit crew. A driver chooses beforehand (on the phone) what they do; then stopping in a pit box is enough. Driving off stops it, and only what was
    /// done is paid.
    /// </summary>
    public sealed partial class RaceWorld
    {
        private const float BoxReach = 5f;

        public sealed class PitOrder
        {
            public bool repair;
            public bool fuel;
            public long car;
            public float seconds;
            public bool repaired;
            public bool done;
            public string line;
        }

        private readonly Dictionary<long, PitOrder> pits = new Dictionary<long, PitOrder>();

        public PitOrder PitOf(long owner)
        {
            if (!pits.TryGetValue(owner, out PitOrder p))
            {
                pits.Add(owner, p = new PitOrder());
            }
            return p;
        }

        public static bool InBox(Vector2 at)
        {
            float[] b = CoastData.Current.boxes;
            for (int i = 0; i + 1 < b.Length; i += 2)
            {
                if (Mathf.Abs(at.x - b[i]) < BoxReach && Mathf.Abs(at.y - b[i + 1]) < 3.5f)
                {
                    return true;
                }
            }
            return false;
        }

        private void PitSecond()
        {
            for (int i = 0; i < cars.Count; i++)
            {
                LifePlayer player = life.Player(cars[i].client);
                if (player == null)
                {
                    continue;
                }
                PitOrder p = PitOf(player.owner);
                string before = p.line;
                if (InBox(cars[i].at) && cars[i].kmh < 2f)
                {
                    AtBox(player, p, cars[i]);
                }
                else
                {
                    p.car = 0;
                    p.line = null;
                }
                if (p.line != before)
                {
                    life.Notify(player.owner, LifeView.Task);
                }
            }
        }

        private void AtBox(LifePlayer player, PitOrder p, RaceCar at)
        {
            VehicleService service = Service();
            VehicleEntry car = service?.FindId(at.car);
            if (car == null)
            {
                return;
            }
            if (p.car != at.car)
            {
                p.car = at.car;
                p.seconds = 0f;
                p.repaired = false;
                p.done = false;
            }
            if (!p.repair && !p.fuel)
            {
                p.line = "Pit box. Choose what the crew does: app Races, Pit stop.";
                return;
            }
            if (p.done)
            {
                p.line = "Pit stop: done. Go!";
                return;
            }
            p.seconds += 1f;
            long damage = service.RepairCost(car);
            if (p.repair && !p.repaired && damage > 0)
            {
                p.line = "Pit stop: repairing, " + Money.Format(damage + Rules.pit_cents) + ".";
                if (p.seconds >= Rules.pit_repair_seconds)
                {
                    p.repaired = true;
                    life.Tell(player.client, service.TryGarageRepair(player.client, car, Rules.pit_cents));
                }
                return;
            }
            bool charger = VehicleConfigStore.Current.Model(car.modelIndex).fuel_litres <= 0f;
            float room = VehicleService.Room(car, charger);
            if (p.fuel && room > 0.05f && FillSome(player, service, car, charger, Mathf.Min(room, Rules.pit_litres_per_second)))
            {
                p.line = charger ? "Pit stop: charging." : "Pit stop: refuelling.";
                return;
            }
            p.done = true;
            p.line = "Pit stop: done. Go!";
        }

        /// <summary>Paid second by second, so that somebody who drives off has paid for exactly what is in the tank.</summary>
        private bool FillSome(LifePlayer player, VehicleService service, VehicleEntry car, bool charger, float amount)
        {
            VehicleEconomyConfig prices = VehicleConfigStore.Current.economy;
            float price = charger ? prices.charge_cents_per_kwh : prices.fuel_cents_per_litre;
            long cents = (long)Math.Ceiling(Math.Round(amount * (double)price, 3));
            LifeChange change = new LifeChange();
            string no = life.Companies.PlayerPays(player, cents, player.payCash, WalletAccounts.Government, (charger ? "Pit stop, charging " : "Pit stop, petrol ") + car.saved.plate, change, out _);
            if (no != null)
            {
                life.Tell(player.client, no);
                return false;
            }
            life.Companies.BookTown(change, "energy", cents, 0, "Pit stop " + car.saved.plate);
            service.Fill(car, charger, amount);
            life.Store(change);
            return true;
        }

        private string PitLine(LifePlayer player)
        {
            return pits.TryGetValue(player.owner, out PitOrder p) ? p.line : null;
        }
    }
}
