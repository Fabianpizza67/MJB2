using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Vehicles;
using CityGame.World.Interiors;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.CarTrade
{
    /// <summary>The desk of the town garage: cars that stand in front of it, repair kits, alarms, and a mechanic for a car that cannot drive. The work itself is in CompanyWorld.Garage.</summary>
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

        private MenuPage GaragePage(LifePlayer player, string arg)
        {
            string closed = life.Companies.WhyNoTownGarage();
            GarageRules town = life.config.garage;
            MenuPage page = new MenuPage
            {
                title = "Garage", text = closed ?? "Park the car in front of the garage and leave it here: every job takes about " + Mathf.CeilToInt(town.town_job_seconds) + " seconds. A garage of players is cheaper and quicker."
            };
            List<VehicleEntry> here = CarsAtGarage(player);
            for (int i = 0; i < here.Count; i++)
            {
                page.Button(About(here[i]) + ": repair, paint and tuning", "car " + here[i].saved.id);
                SecurityRows(here[i], page);
            }
            if (here.Count == 0)
            {
                page.Line("There is no car of yours in front of the garage.");
            }
            VehicleEconomyConfig prices = VehicleConfigStore.Current.economy;
            page.Button("Buy a repair kit   " + Money.Format(prices.repair_kit_cents), "kit");
            if (closed == null)
            {
                page.Button("Send a mechanic to my car with a broken engine   " + Money.Format(prices.mechanic_cents) + " and the repair", "mechanic", true);
            }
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
                return life.Companies.WhyNoTownGarage() ?? cars.TryMechanic(player.client) ?? "None of your cars has a broken engine.";
            }
            if (act.StartsWith("car ", StringComparison.Ordinal))
            {
                life.GoTo("carjobs:0." + act.Substring(4));
                return null;
            }
            string[] parts = act.Split(' ');
            if (parts.Length != 3 || !NumberOf(parts[1], out long id) || !NumberOf(parts[2], out long seen))
            {
                return null;
            }
            return BuySecurity(player, parts[0], id, seen);
        }
    }
}
