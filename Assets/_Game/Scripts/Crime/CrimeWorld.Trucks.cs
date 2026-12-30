using System;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Town;
using CityGame.Vehicles;
using UnityEngine;

namespace CityGame.Crime
{
    /// <summary>A gun at the window of a truck: the driver gets out, and the truck with everything behind it drives on with somebody else.</summary>
    public sealed partial class CrimeWorld
    {
        private const float WindowMetres = 7f;
        private const float StandsKmh = 6f;

        /// <summary>Replaceable for the self-tests.</summary>
        public Action<VehicleEntry, ulong> PutOut = (car, client) => VehicleService.Current.TryExit(car.net, client, true);

        private LifePlayer TruckDriver(LifePlayer player, out VehicleEntry truck)
        {
            truck = player.duty.Length == 0 && Weapons.IsGun(life.Held(player)?.id) ? life.CarNear(player.client) : null;
            if (truck == null || !life.Haul.IsTruck(truck) || Mathf.Abs(life.Haul.KmhOf(truck)) > StandsKmh)
            {
                return null;
            }
            LifePlayer driver = life.Player(life.Haul.DriverOf(truck));
            return driver == player ? null : driver;
        }

        private void TruckRows(LifePlayer player, MenuPage page)
        {
            if (TruckDriver(player, out VehicleEntry truck) != null)
            {
                page.Button("Make the driver of " + truck.saved.plate + " get out", "crime truck", true);
            }
            else if (player.duty.Length == 0 && Weapons.IsGun(life.Held(player)?.id) && TownTruck(player) != null)
            {
                page.Button("Make the truck driver get out", "crime towntruck", true);
            }
        }

        private string StopTruck(LifePlayer player)
        {
            LifePlayer driver = TruckDriver(player, out VehicleEntry truck);
            if (driver == null)
            {
                return "There is no driver here.";
            }
            string no = WhyNot(player, driver.owner) ?? life.Haul.WhyNotHijack(truck);
            if (no != null)
            {
                return no;
            }
            Attacks(player);
            life.Tell(driver.client, "Somebody points a gun at you: get out of the truck! You can still drive away.");
            return Start(player, Rules.truck_out_seconds, "Keep the gun on the driver.", "The truck got away.",
                () => TruckDriver(player, out VehicleEntry now) == driver && now == truck, () => TakeTruck(player, driver, truck));
        }

        private string TakeTruck(LifePlayer player, LifePlayer driver, VehicleEntry truck)
        {
            PutOut(truck, driver.client);
            Protect(driver.owner);
            life.Cars.Theft.Hijacked(player, truck);
            string load = life.Haul.TakeOver(truck, player.client);
            life.Tell(driver.client, "You are pulled out of the truck. Call 112! Nobody can do you anything for the next minutes.");
            life.WriteCrime("hijacking", life.Where(driver.client), player.owner, driver.owner, truck.saved.plate + (load != null ? ", " + load : string.Empty));
            return "The truck is yours for now." + (load != null ? " Behind it: " + load + ". The buyer behind the farm pays for that." : " There is nothing behind it.");
        }

        // ---------------------------------------------------------------- trucks of the town

        private TownAgent TownTruck(LifePlayer player)
        {
            Vector3? at = life.Where(player.client);
            return at.HasValue ? life.Town.TruckAt(at.Value, WindowMetres) : null;
        }

        private string StopTownTruck(LifePlayer player)
        {
            TownAgent truck = TownTruck(player);
            string no = WhyNot(player, 0);
            if (truck == null || no != null)
            {
                return no ?? "There is no truck here.";
            }
            if (WaitMinutes("towntruck:" + player.owner) > 0)
            {
                return "The drivers warned each other about you. Try again in " + WaitMinutes("towntruck:" + player.owner) + " minutes.";
            }
            life.Town.HoldTruck(truck, Rules.truck_out_seconds + 3f);
            return Start(player, Rules.truck_out_seconds, "Keep the gun on the driver.", "The truck got away.", () => Weapons.IsGun(life.Held(player)?.id) && TownTruck(player) == truck, () => EmptyTownTruck(player, truck));
        }

        /// <summary>The driver runs, and the robber takes what they can carry out of the trailer.</summary>
        private string EmptyTownTruck(LifePlayer player, TownAgent truck)
        {
            Vector3 at = truck.now.at;
            life.Town.DriverRuns(truck, player);
            LifeChange change = new LifeChange();
            Wait("towntruck:" + player.owner, life.config.law.robbery_player_wait_minutes, change);
            StolenCash(WalletAccounts.External, MoneyKind.Cash, player, Between(Rules.citizen_least_cents, Rules.citizen_most_cents), "Robbery", change);
            string goods = Goods(player, life.config.shops.supermarket, Rules.truck_things, change);
            life.Items.Done(player.owner, change);
            life.WriteCrime("hijacking", at, player.owner, 0, "a truck of the town, " + (goods ?? "no goods"));
            return "The driver throws you their wallet and runs. " + (goods != null ? "Out of the trailer you take " + goods + "." : "You cannot carry anything out of the trailer.");
        }

        /// <summary>A few things by chance out of a list of goods, as many as fit. In words, or null.</summary>
        internal string Goods(LifePlayer player, PriceEntry[] list, int number, LifeChange change)
        {
            Pack pack = life.Items.PackOf(player.owner);
            string text = null;
            for (int i = 0; i < number && list.Length > 0; i++)
            {
                ItemDef def = Items.Find(list[life.random.Next(list.Length)].item);
                if (def != null && def.use != "wear" && pack.Room(def) > 0 && pack.Put(def, 1, change))
                {
                    text = (text == null ? string.Empty : text + ", ") + def.name.ToLowerInvariant();
                }
            }
            return text;
        }
    }
}
