using System;
using System.Globalization;
using CityGame.Economy;
using CityGame.Health;
using CityGame.Vehicles;
using CityGame.World;
using CityGame.World.Coast;
using UnityEngine;

namespace CityGame.Life
{
    /// <summary>Help around the water: pulling out somebody who is exhausted, and the page of the tow service on the phone.</summary>
    public sealed partial class LifeWorld
    {
        public const float RescueReach = 6f;
        private const float MayRescueBelow = 0.6f;

        // Replaceable for the self-tests.
        public Func<ulong, Breath> BreathOf = client => PlayerHealth.TryGet(client, out PlayerHealth health) ? health.Breath : null;
        public Func<VehicleService> TowCars = () => VehicleService.Exists ? VehicleService.Current : null;

        private void AddWaterMenus()
        {
            AddMenu("tow", null, TowPage, TowAct);
        }

        /// <summary>Somebody in the water near you who is tired. The rescuer stands on dry land or sits in a boat.</summary>
        private bool CanRescue(LifePlayer player, LifePlayer other)
        {
            Vector3? me = Where(player.client);
            Vector3? there = Where(other.client);
            Breath breath = BreathOf(other.client);
            return other != player && me.HasValue && there.HasValue && breath != null && breath.InWater && breath.Left < MayRescueBelow
                && me.Value.y > MapLayout.WaterLevel - 0.6f && (me.Value - there.Value).sqrMagnitude <= RescueReach * RescueReach;
        }

        private void AddRescues(LifePlayer player, MenuPage page)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (CanRescue(player, list[i]))
                {
                    page.Line("Somebody is drowning!");
                    page.Button("Pull them out of the water", "rescue " + list[i].owner);
                }
            }
        }

        private string Rescue(LifePlayer player, string owner)
        {
            LifePlayer other = long.TryParse(owner, NumberStyles.None, CultureInfo.InvariantCulture, out long id) ? Player(ClientOf(id)) : null;
            if (other == null || !CanRescue(player, other))
            {
                return "They are too far away.";
            }
            string blocked = Blocked(player.client);
            if (blocked != null)
            {
                return blocked;
            }
            if (!SafeSpots.ForThing(Where(player.client).Value, out Vector3 dry))
            {
                return "There is no dry place here.";
            }
            BreathOf(other.client).Catch(0.3f);
            Place(other.client, dry + Vector3.up * 0.05f, 0f);
            Tell(other.client, "Somebody pulled you out of the water.");
            goTo = string.Empty;
            return "You pulled them out of the water.";
        }

        // ---------------------------------------------------------------- the tow service

        private MenuPage TowPage(LifePlayer player, string arg)
        {
            long cents = config.water.tow_cents;
            MenuPage page = new MenuPage { title = "Tow service, boats and bikes", text = "A car that does not drive goes to a garage. From the water we bring your car from the water to the nearest free parking place, dry and ready to drive, for " + Money.Format(cents) + "." };
            VehicleService cars = TowCars();
            if (cars != null)
            {
                foreach (VehicleEntry car in cars.InWaterOf(player.owner))
                {
                    page.Button("Bring back " + car.saved.plate + "   " + Money.Format(cents), "car " + car.saved.id + " " + cents, true);
                }
            }
            page.Button("Tow a car to a garage", "garage");
            Boats.AddToPhone(player, page);
            Bikes.AddToPhone(player, page);
            return page;
        }

        private string TowAct(LifePlayer player, string arg, string act, string typed)
        {
            if (act == "garage")
            {
                GoTo("towcar");
                return null;
            }
            string boat = Boats.PhoneAct(player, act) ?? Bikes.PhoneAct(player, act);
            if (boat != null)
            {
                return boat;
            }
            string[] parts = act.Split(' ');
            if (parts.Length != 3 || !long.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out long id) || !long.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out long seen))
            {
                return null;
            }
            if (seen != config.water.tow_cents)
            {
                return "The price has changed. Have another look.";
            }
            return parts[0] == "car" ? TowCars()?.TryTow(player.client, id, seen) ?? "Not now." : null;
        }
    }
}
