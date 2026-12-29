using System;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Vehicles;
using UnityEngine;

namespace CityGame.CarTrade
{
    /// <summary>
    /// Somebody who buys cars without asking whose they are. Nothing on the map tells where. A car that is sold there is off the street until its owner
    /// pays the police to get it out; it never becomes anybody else's.
    /// </summary>
    public sealed partial class CarTheft
    {
        private const float DoorReach = 4f;
        private const float CarReach = 16f;

        private void AddChopMenus()
        {
            life.AddMenu("chop", (p, a) => AtChop(p) ? life.Blocked(p.client) : "There is nobody here.", ChopPage, ChopAct);
        }

        private bool AtChop(LifePlayer player)
        {
            Vector3? at = life.Where(player.client);
            return at.HasValue && (at.Value - ChopYard.Bell).sqrMagnitude < DoorReach * DoorReach;
        }

        /// <summary>The stolen car this person brought, or null.</summary>
        private VehicleEntry Brought(LifePlayer player)
        {
            foreach (CarGuard g in guards.Values)
            {
                VehicleEntry car = !g.held && g.takenBy == player.owner && player.owner != 0 ? Cars?.FindId(g.car) : null;
                if (car != null && (life.Cars.CarAt(car) - ChopYard.Bell).sqrMagnitude < CarReach * CarReach)
                {
                    return car;
                }
            }
            return null;
        }

        private string WhyNoDeal(LifePlayer player, VehicleEntry car)
        {
            if (player.duty.Length > 0)
            {
                return "\"I smell a uniform. Wrong door.\"";
            }
            if (life.Town != null && life.Town.IsChased(player.client))
            {
                return "\"With the police behind you? Get lost!\"";
            }
            if (car == null)
            {
                return "\"No car, no money. Bring me one, and don't tell me where it comes from.\"";
            }
            if (!life.Cars.IsBought(car))
            {
                return "\"One of the test lot? Everybody knows those. No.\"";
            }
            if (car.saved.ownerAccountId == 0)
            {
                return "\"That one is from a showroom. They count those. No.\"";
            }
            if (life.Cars.InUse(car))
            {
                return "\"Everybody out of the car first.\"";
            }
            DateTime now = life.Now();
            int today = 0;
            for (int i = lines.Count - 1; i >= 0; i--)
            {
                if (lines[i].kind != Sold)
                {
                    continue;
                }
                today += lines[i].at > now.AddDays(-1) ? 1 : 0;
                if (lines[i].thief == player.owner && lines[i].at.AddHours(Rules.chop_wait_hours) > now)
                {
                    return "\"I saw you not long ago. Too hot. Come back tomorrow.\"";
                }
            }
            return today >= Rules.chop_cars_per_day ? "\"The shed is full. Tomorrow maybe.\"" : null;
        }

        private MenuPage ChopPage(LifePlayer player, string arg)
        {
            MenuPage page = new MenuPage { title = "A voice behind the door" };
            VehicleEntry car = Brought(player);
            string no = WhyNoDeal(player, car);
            Haulage.HaulJob load = life.Haul.Brought(player);
            if (load != null)
            {
                page.Button("Sell the load of the trailer: " + load.What + ", for " + Money.Format(life.Haul.StolenCents(load)), "load " + life.Haul.StolenCents(load), true);
            }
            if (no != null)
            {
                return load != null ? page : page.Line(no);
            }
            long cents = Rules.ChopCents(life.Cars.ValueOf(car));
            page.text = "\"A " + ModelOf(car).FullName + ". It will be parts before dinner. This is what I give, cash, and we never met.\"";
            return page.Button("Sell it for " + Money.Format(cents), "sell " + car.saved.id + " " + cents, true);
        }

        private string ChopAct(LifePlayer player, string arg, string act, string typed)
        {
            string[] parts = act.Split(' ');
            if (parts.Length == 2 && parts[0] == "load" && long.TryParse(parts[1], out long asked))
            {
                return life.Haul.SellStolen(player, asked);
            }
            VehicleEntry car = Brought(player);
            if (parts.Length != 3 || parts[0] != "sell" || car == null || parts[1] != car.saved.id.ToString() || !long.TryParse(parts[2], out long seen))
            {
                return null;
            }
            string no = WhyNoDeal(player, car);
            if (no != null)
            {
                return no;
            }
            long value = life.Cars.ValueOf(car);
            long cents = Rules.ChopCents(value);
            if (cents != seen)
            {
                return "\"Something fell off. " + Money.Format(cents) + " now.\"";
            }
            LifeChange change = new LifeChange();
            if (cents > 0 && !Companies.CompanyWorld.Move(WalletAccounts.External, MoneyKind.Bank, life.WalletOf(player.client), MoneyKind.Cash, cents, "Chop shop", change))
            {
                return "\"Not now.\"";
            }
            CarGuard g = Of(car.saved.id);
            g.held = true;
            g.fee = Math.Max(Rules.BackCents(value), cents);
            // The first thing that goes is the tracker.
            g.tracker = false;
            g.told = false;
            Write(change, g);
            Line(change, Sold, car, player.owner, cents);
            life.Store(change);
            life.SetStolen(car.saved.id, true, player.owner);
            Cars.TakeAway(car);
            life.CarCrime(null, player.owner, car.saved.ownerAccountId, car.saved.plate + ", sold to a chop shop for " + Money.Format(cents));
            life.GoTo(string.Empty);
            return "The door rolls up, the car is gone, and you hold " + Money.Format(cents) + ".";
        }
    }
}
