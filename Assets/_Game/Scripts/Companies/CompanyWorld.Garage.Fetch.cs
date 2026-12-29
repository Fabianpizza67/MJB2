using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Vehicles;
using CityGame.World.Coast;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Companies
{
    /// <summary>The mechanic who fetches a car with the van of the garage: the steps, the hook, and the money when it is there.</summary>
    public sealed partial class CompanyWorld
    {
        // ---------------------------------------------------------------- the mechanic who fetches it

        private void TowRows(MenuPage page, LifePlayer player, Company c)
        {
            foreach (CarTow t in tows.Values)
            {
                VehicleEntry car = t.by == c.id ? CarService?.FindId(t.car) : null;
                if (car == null)
                {
                    continue;
                }
                string what = About(car) + " in " + LifeWorld.PlaceName(life.Cars.CarAt(car)) + "   " + Money.Format(t.price);
                if (t.driver == player.owner)
                {
                    page.Line("You fetch " + what + ".");
                    page.Button(t.hooked ? "Take the car off here and stop" : "Give this job back", "untow " + t.id);
                }
                else if (t.driver != 0)
                {
                    page.Line(life.NameOf(t.driver) + " fetches " + what + ".");
                }
                else if (IsMechanic(player, c))
                {
                    page.Button("Fetch " + what, "tow " + t.id);
                }
                else
                {
                    page.Line("To fetch: " + what + ".");
                }
            }
        }

        private string TowAct(LifePlayer player, Company c, string act)
        {
            string[] parts = act.Split(' ');
            if (parts.Length != 2 || !long.TryParse(parts[1], out long id) || !tows.TryGetValue(id, out CarTow t) || t.by != c.id)
            {
                return parts[0] == "tow" ? "That is over already." : null;
            }
            VehicleEntry car = CarService?.FindId(t.car);
            if (parts[0] == "untow" && t.driver == player.owner)
            {
                if (car != null)
                {
                    CarService.TakeOff(car);
                }
                t.driver = 0;
                t.hooked = false;
                life.Notify(player.owner, LifeView.Task);
                return "Somebody else can fetch it now.";
            }
            if (parts[0] != "tow" || t.driver != 0 || !IsMechanic(player, c))
            {
                return t.driver != 0 ? "Somebody is on the way already." : null;
            }
            foreach (CarTow other in tows.Values)
            {
                if (other.driver == player.owner)
                {
                    return "First bring the car that you are fetching now.";
                }
            }
            t.driver = player.owner;
            life.Notify(player.owner, LifeView.Task);
            life.TellOwner(t.customer, life.NameOf(player.owner) + " of " + c.name + " comes for your car.");
            return "Drive there with a van or truck of the company. The marker shows the way.";
        }

        /// <summary>Beside the nose of the car, so that neither the car nor the truck is in the way.</summary>
        private Vector3 HookPlace(VehicleEntry car)
        {
            VehicleModelConfig m = ModelOf(car);
            return life.Cars.CarAt(car) + Quaternion.Euler(0f, YawOf(car), 0f) * new Vector3(-m.width * 0.5f - 0.8f, 0f, m.length * 0.5f - 0.4f);
        }

        private string StepText(CarTow t, VehicleEntry car, Company c, out Vector3 place, out string prompt)
        {
            prompt = string.Empty;
            place = HookPlace(car);
            if (!t.hooked)
            {
                prompt = "E: Hang the car behind your truck";
                return "Fetch " + car.saved.plate + ": stop your van or truck near it, get out and hang it on.";
            }
            if (AtGarage(c, car))
            {
                prompt = "E: Take the car off";
                return "You are there: stop, get out and take " + car.saved.plate + " off.";
            }
            IslandBuilding b = GarageOf(c);
            place = b.World(new Vector3(b.door, 0f, 6f));
            return "Bring " + car.saved.plate + " to " + c.name + ". Take wide corners.";
        }

        private CarTow TowBy(long driver)
        {
            foreach (CarTow t in tows.Values)
            {
                if (t.driver == driver)
                {
                    return t;
                }
            }
            return null;
        }

        internal void TowTask(LifePlayer player, TaskView view)
        {
            CarTow t = tows.Count > 0 ? TowBy(player.owner) : null;
            VehicleEntry car = t != null ? CarService?.FindId(t.car) : null;
            Company c = t != null ? Find(t.by) : null;
            if (car == null || c?.premises == null)
            {
                return;
            }
            string text = StepText(t, car, c, out Vector3 place, out string prompt);
            view.text += (view.text.Length > 0 ? "\n" : string.Empty) + text;
            if (!view.marker)
            {
                view.marker = true;
                view.x = place.x;
                view.y = place.y;
                view.z = place.z;
                view.prompt = prompt;
                view.spot = prompt.Length > 0 ? TowSpot : 0;
            }
        }

        /// <summary>E at the marker: hang the car on, or take it off at the garage and get paid.</summary>
        public string UseTow(LifePlayer player)
        {
            CarTow t = TowBy(player.owner);
            VehicleEntry car = t != null ? CarService?.FindId(t.car) : null;
            Company c = t != null ? Find(t.by) : null;
            Vector3? at = life.Where(player.client);
            if (car == null || c == null || !at.HasValue || !IsMechanic(player, c))
            {
                life.Notify(player.owner, LifeView.Task);
                return null;
            }
            string no = life.Blocked(player.client);
            Vector3 place = HookPlace(car);
            if (no != null || new Vector2(at.Value.x - place.x, at.Value.z - place.z).magnitude > SpotReach)
            {
                return no ?? "Walk up to the front of the car first.";
            }
            return t.hooked ? Delivered(player, t, car, c) : Hook(t, car, c);
        }

        private string Hook(CarTow t, VehicleEntry car, Company c)
        {
            VehicleEntry truck = null;
            float nearest = HookReach;
            Vector3 there = life.Cars.CarAt(car);
            foreach (CompanyVehicle v in VehiclesOf(c))
            {
                VehicleEntry own = CarService.FindId(v.car);
                Vector3 o = own != null ? life.Cars.CarAt(own) : Vector3.zero;
                float far = own != null && CanPull(own) ? new Vector2(o.x - there.x, o.z - there.z).magnitude : float.MaxValue;
                if (far < nearest)
                {
                    nearest = far;
                    truck = own;
                }
            }
            if (truck == null)
            {
                return "Stop a van or truck of " + c.name + " near the car first.";
            }
            string no = CarService.HangOn(car, truck);
            if (no != null)
            {
                return no;
            }
            t.hooked = true;
            life.Notify(t.driver, LifeView.Task);
            return "It hangs behind " + truck.saved.plate + ". Drive carefully to " + c.name + ".";
        }

        internal string Delivered(LifePlayer player, CarTow t, VehicleEntry car, Company c)
        {
            if (!AtGarage(c, car))
            {
                return "Bring it to the garage first.";
            }
            LifeChange change = new LifeChange();
            Ready(Escrow);
            Ready(c.Account);
            if (!Move(Escrow, MoneyKind.Bank, c.Account, MoneyKind.Bank, t.price, "Towing " + car.saved.plate, change))
            {
                return "The money of this job could not be moved. Ask an admin.";
            }
            Earned(change, c, t.price, 0, false, t.customer, "Fetched " + car.saved.plate + " of " + life.NameOf(t.customer));
            Forget(t, change);
            life.Store(change);
            life.Notify(player.owner, LifeView.Task);
            life.TellOwner(t.customer, car.saved.plate + " is at " + c.name + ". Order the work there, or by phone when you are near.");
            return "Delivered. " + Money.Format(t.price) + " came in for " + c.name + ".";
        }
    }
}
