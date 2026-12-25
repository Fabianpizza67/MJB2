using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Vehicles;
using CityGame.World.Interiors;
using CityGame.World.Island;

namespace CityGame.CarTrade
{
    /// <summary>The garage: everything whole again, for the damage and a fixed amount for the work. Also repair kits, and a mechanic for a car that cannot drive.</summary>
    public sealed partial class CarWorld
    {
        public const float GarageReach = 28f;

        private void AddGarageMenus()
        {
            life.AddMenu("garage", (p, a) => life.CanReach(p.client, DeskKind.Garage) ? life.Blocked(p.client) : "Walk up to the desk of the garage first.", GaragePage, GarageAct);
        }

        private List<VehicleEntry> CarsAtGarage(LifePlayer player)
        {
            List<VehicleEntry> found = new List<VehicleEntry>();
            VehicleService cars = Cars();
            if (cars != null)
            {
                foreach (VehicleEntry car in cars.Entries)
                {
                    if (!Theft.IsAway(car.saved.id) && cars.HasKey(player.owner, car.saved.id) && !IsTestCar(car) && Flat(CarAt(car), Front(CityPlaces.Garage)) <= GarageReach)
                    {
                        found.Add(car);
                    }
                }
            }
            return found;
        }

        /// <summary>What the garage asks, or 0 when there is nothing to do.</summary>
        public long GarageCost(VehicleEntry car)
        {
            long damage = Cars().RepairCost(car);
            return damage > 0 ? damage + Rules.garage_callout_cents : 0;
        }

        private MenuPage GaragePage(LifePlayer player, string arg)
        {
            MenuPage page = new MenuPage
            {
                title = "Garage", text = "Park the car in front of the garage. Every repair costs " + Money.Format(Rules.garage_callout_cents) + " for the work, and what the damage costs."
            };
            List<VehicleEntry> here = CarsAtGarage(player);
            for (int i = 0; i < here.Count; i++)
            {
                long cost = GarageCost(here[i]);
                if (cost > 0)
                {
                    page.Button("Repair " + About(here[i]) + "   " + Money.Format(cost), "fix " + here[i].saved.id + " " + cost, true);
                }
                else
                {
                    page.Line(About(here[i]) + ": nothing is broken.");
                }
                SecurityRows(here[i], page);
            }
            if (here.Count == 0)
            {
                page.Line("There is no car of yours in front of the garage.");
            }
            VehicleEconomyConfig prices = VehicleConfigStore.Current.economy;
            page.Button("Buy a repair kit   " + Money.Format(prices.repair_kit_cents), "kit");
            page.Button("Send a mechanic to my car with a broken engine   " + Money.Format(prices.mechanic_cents) + " and the repair", "mechanic", true);
            return page;
        }

        private string GarageAct(LifePlayer player, string arg, string act, string typed)
        {
            VehicleService cars = Cars();
            if (cars == null)
            {
                return "Not now.";
            }
            if (act == "kit")
            {
                return cars.TryBuyRepairKit(player.client);
            }
            if (act == "mechanic")
            {
                return cars.TryMechanic(player.client) ?? "None of your cars has a broken engine.";
            }
            string[] parts = act.Split(' ');
            if (parts.Length != 3 || !NumberOf(parts[1], out long id) || !NumberOf(parts[2], out long seen))
            {
                return null;
            }
            return parts[0] == "fix" ? Fix(player, id, seen) : BuySecurity(player, parts[0], id, seen);
        }

        public string Fix(LifePlayer player, long id, long seen)
        {
            VehicleEntry car = CarsAtGarage(player).Find(c => c.saved.id == id);
            if (car == null)
            {
                return "That car is not in front of the garage.";
            }
            long cost = GarageCost(car);
            if (cost != seen)
            {
                return cost == 0 ? "Nothing is broken." : "The repair costs " + Money.Format(cost) + " now. Have another look.";
            }
            return Cars().TryGarageRepair(player.client, car, Rules.garage_callout_cents);
        }
    }
}
