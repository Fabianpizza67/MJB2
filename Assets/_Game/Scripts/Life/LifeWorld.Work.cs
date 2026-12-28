using System;
using System.Collections.Generic;
using CityGame.World;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Life
{
    /// <summary>Somebody who waits at a counter for a person at work.</summary>
    public sealed class ShopCustomer
    {
        public int id;
        public string shop;
        public int seed;
        public readonly List<string> wants = new List<string>();
        public double cameAt;
    }

    /// <summary>
    /// What people do at work: customers at the counter, crates in the harbour and parcels. Nothing here pays by itself; it keeps the time on duty
    /// going. Everything is one step at a time and checked by place.
    /// </summary>
    public sealed partial class LifeWorld
    {
        public const int TakeCrate = 1;
        public const int PutCrate = 2;
        public const int Deliver = 3;
        private const float SpotReach = 4.5f;
        private const int Bays = 3;
        private const float CustomerEvery = 14f;
        private const float CustomerWaits = 150f;
        private const int LongestQueue = 3;

        private readonly List<ShopCustomer> customers = new List<ShopCustomer>();
        private readonly Dictionary<string, double> nextCustomer = new Dictionary<string, double>();
        private int customerNumber;

        public IReadOnlyList<ShopCustomer> Customers => customers;

        /// <summary>A customer came (true) or goes (false).</summary>
        public event Action<ShopCustomer, bool> CustomerChanged;

        /// <summary>Replaceable for the self-tests: the houses parcels can go to.</summary>
        public Func<List<IslandBuilding>> Addresses = DefaultAddresses;

        // ---------------------------------------------------------------- starting and stopping, at every workplace

        /// <summary>For a workplace that is not in a room.</summary>
        public MenuPage WorkPage(LifePlayer player, string job, string title)
        {
            return DeskPage(player, job, title);
        }

        public string DoWork(LifePlayer player, string job, string act)
        {
            return WorkAct(player, job, act);
        }

        private void WorkRows(LifePlayer player, string job, MenuPage page)
        {
            if (!HasJob(player.owner, job))
            {
                if (job != Jobs.Cafe && job != Jobs.Market)
                {
                    page.Line("We are looking for people. Take the job at the board in the town hall.");
                }
                return;
            }
            if (player.duty != job)
            {
                page.Button("Start work", "start");
                return;
            }
            page.Line("At work today: " + MinutesToday(player.owner, job) + " minutes.");
            if (job == Jobs.Cafe || job == Jobs.Market)
            {
                ShopCustomer first = First(job);
                if (first == null)
                {
                    page.Line("There is nobody waiting. A customer comes soon.");
                }
                else
                {
                    page.text = "\"Hello! " + Order(first) + ", please.\"";
                    PriceEntry[] goods = PricesOf(job);
                    for (int i = 0; i < goods.Length; i++)
                    {
                        ItemDef def = Life.Items.Find(goods[i].item);
                        if (def != null && def.use != "wear")
                        {
                            page.Item("Hand over: " + def.name, "hand " + first.id + " " + def.id, def);
                        }
                    }
                }
                page.Button("Is anybody else waiting? (" + Waiting(job) + ")", "look");
            }
            else if (job == Jobs.Courier)
            {
                page.Button(player.parcels.Count == 0 ? "Take " + config.jobs.parcels_per_round + " parcels" : "Give the parcels back (" + player.parcels.Count + ")", player.parcels.Count == 0 ? "parcels" : "back");
            }
            else if (job == Jobs.Port)
            {
                page.Line("The crates are on the quay by the crane. Bring them one by one to the marked bays in the warehouse next to it.");
            }
            else if (job == Jobs.Bus)
            {
                page.Line("Go to any stop of line 1 and get into a bus while it stands there: you take the wheel. Your phone shows the way to the stops.");
            }
            page.Button("Stop work", "stop");
        }

        private string WorkAct(LifePlayer player, string job, string act)
        {
            string[] parts = act.Split(' ');
            switch (parts[0])
            {
                case "start": return ClockIn(player, job);
                case "stop": return player.duty == job ? ClockOut(player) : null;
                case "hand": return parts.Length == 3 && player.duty == job && int.TryParse(parts[1], out int id) ? HandOver(player, job, id, parts[2]) : null;
                case "parcels": return player.duty == Jobs.Courier && job == Jobs.Courier ? TakeParcels(player) : null;
                case "back":
                    player.parcels.Clear();
                    Notify(player.owner, LifeView.Task);
                    return "The parcels are back in the rack.";
                default: return null;
            }
        }

        // ---------------------------------------------------------------- customers

        private ShopCustomer First(string shop)
        {
            return customers.Find(c => c.shop == shop);
        }

        private int Waiting(string shop)
        {
            int n = 0;
            for (int i = 0; i < customers.Count; i++)
            {
                n += customers[i].shop == shop ? 1 : 0;
            }
            return n;
        }

        private static string Order(ShopCustomer customer)
        {
            string text = string.Empty;
            for (int i = 0; i < customer.wants.Count; i++)
            {
                string name = Life.Items.Find(customer.wants[i]).name.ToLowerInvariant();
                text += (i == 0 ? string.Empty : " and ") + ("aeiou".IndexOf(name[0]) >= 0 ? "an " : "a ") + name;
            }
            return char.ToUpperInvariant(text[0]) + text.Substring(1);
        }

        private string HandOver(LifePlayer player, string shop, int id, string item)
        {
            ShopCustomer first = First(shop);
            if (first == null || first.id != id)
            {
                return "That customer is already gone.";
            }
            if (!first.wants.Remove(item))
            {
                return "\"That is not what I asked for.\"";
            }
            ServedAt(shop);
            if (first.wants.Count > 0)
            {
                return "\"Thank you. And the rest?\"";
            }
            customers.Remove(first);
            CustomerChanged?.Invoke(first, false);
            return "\"Thank you, bye!\" The customer pays and leaves.";
        }

        private void WorkSecond()
        {
            SecondAtShop(Jobs.Cafe);
            SecondAtShop(Jobs.Market);
            for (int i = 0; i < list.Count; i++)
            {
                LifePlayer player = list[i];
                if (player.crate && (Vehicles.VehicleService.Exists && Vehicles.VehicleService.Current.SeatOf(player.client, out _) >= 0 || Collapsed(player.client) || player.cuffed))
                {
                    player.crate = false;
                    ShowStatus(player);
                    Notify(player.owner, LifeView.Task);
                }
                if (player.duty == Jobs.Courier)
                {
                    Vector3? here = player.parcels.Count > 0 ? Where(player.client) : null;
                    bool shows = here.HasValue && (DoorOf(player.parcels[0]) - here.Value).sqrMagnitude < 30f * 30f && !(Vehicles.VehicleService.Exists && Vehicles.VehicleService.Current.SeatOf(player.client, out _) >= 0);
                    if (shows != player.parcel)
                    {
                        player.parcel = shows;
                        ShowStatus(player);
                    }
                }
            }
        }

        private void SecondAtShop(string shop)
        {
            bool open = false;
            for (int i = 0; i < list.Count; i++)
            {
                open |= list[i].duty == shop;
            }
            double now = Clock();
            for (int i = customers.Count - 1; i >= 0; i--)
            {
                ShopCustomer c = customers[i];
                if (c.shop == shop && (!open || now - c.cameAt > CustomerWaits))
                {
                    customers.RemoveAt(i);
                    CustomerChanged?.Invoke(c, false);
                }
            }
            if (!open)
            {
                nextCustomer.Remove(shop);
                return;
            }
            if (!nextCustomer.TryGetValue(shop, out double next))
            {
                next = now + 3d;
                nextCustomer[shop] = next;
            }
            if (now < next || Waiting(shop) >= LongestQueue)
            {
                return;
            }
            nextCustomer[shop] = now + CustomerEvery * (0.7d + random.NextDouble() * 0.8d);
            ShopCustomer customer = new ShopCustomer { id = ++customerNumber, shop = shop, seed = random.Next(1, 30000), cameAt = now };
            List<string> goods = new List<string>();
            foreach (PriceEntry price in PricesOf(shop))
            {
                ItemDef def = Life.Items.Find(price.item);
                if (def != null && def.Eatable)
                {
                    goods.Add(def.id);
                }
            }
            int wants = 1 + random.Next(2);
            for (int i = 0; i < wants && goods.Count > 0; i++)
            {
                int pick = random.Next(goods.Count);
                customer.wants.Add(goods[pick]);
                goods.RemoveAt(pick);
            }
            if (customer.wants.Count > 0)
            {
                customers.Add(customer);
                CustomerChanged?.Invoke(customer, true);
            }
        }

        // ---------------------------------------------------------------- crates

        /// <summary>The pile of crates on the cargo quay.</summary>
        public static readonly Vector3 CratePile = new Vector3(1009f, MapLayout.SidewalkTop, 58f);

        private static IslandBuilding warehouse;

        public static Vector3 BayAt(int bay)
        {
            if (warehouse == null)
            {
                warehouse = Array.Find(IslandData.Current.buildings, b => b.kind == "warehouse" && b.name == "Havenloods");
            }
            return warehouse.World(new Vector3(-warehouse.width * 0.5f + 2.1f, 0f, -5.3f - bay * 2.6f));
        }

        private bool Near(LifePlayer player, Vector3 place)
        {
            Vector3? here = Where(player.client);
            return here.HasValue && (here.Value - place).sqrMagnitude < SpotReach * SpotReach;
        }

        private string WorkSpot(LifePlayer player, int spot)
        {
            if (Clock() < player.workReadyAt)
            {
                return null;
            }
            switch (spot)
            {
                case TakeCrate:
                    if (player.duty != Jobs.Port || player.crate || !Near(player, CratePile))
                    {
                        return null;
                    }
                    string sore = Medical.WhyNoCarry(player.owner);
                    if (sore != null)
                    {
                        return sore;
                    }
                    player.crate = true;
                    player.heldSlot = -1;
                    player.handsUp = false;
                    player.bay = random.Next(Bays);
                    break;
                case PutCrate:
                    if (!player.crate || !Near(player, BayAt(player.bay)))
                    {
                        return null;
                    }
                    player.crate = false;
                    player.jobsDone++;
                    break;
                case Deliver:
                    return DeliverParcel(player);
                default:
                    return null;
            }
            player.workReadyAt = Clock() + 1d;
            ShowStatus(player);
            Notify(player.owner, LifeView.Task);
            return player.crate ? "Bring it to bay " + (player.bay + 1) + " in the warehouse." : "Well done. That was crate " + player.jobsDone + " today.";
        }

        // ---------------------------------------------------------------- parcels

        private static List<IslandBuilding> DefaultAddresses()
        {
            List<IslandBuilding> homes = new List<IslandBuilding>();
            foreach (IslandBuilding b in IslandData.Current.buildings)
            {
                if ((b.IsHome || b.kind == "row" || b.kind == "canal" || b.kind == "shop") && !string.IsNullOrEmpty(b.street) && !string.IsNullOrEmpty(b.number))
                {
                    homes.Add(b);
                }
            }
            return homes;
        }

        /// <summary>On the pavement in front of the door.</summary>
        public static Vector3 DoorOf(IslandBuilding b)
        {
            Vector3 place = b.World(new Vector3(b.door, 0f, 0.9f));
            place.y = MapLayout.SidewalkTop;
            return place;
        }

        private string TakeParcels(LifePlayer player)
        {
            if (player.parcels.Count > 0)
            {
                return "Deliver the parcels you have first.";
            }
            List<IslandBuilding> all = Addresses();
            if (all.Count == 0)
            {
                return "There are no parcels now.";
            }
            // All in one part of town, so it is one round.
            IslandBuilding first = all[random.Next(all.Count)];
            all.Remove(first);
            player.parcels.Add(first);
            all.RemoveAll(b => (b.Origin - first.Origin).sqrMagnitude > 250f * 250f);
            while (player.parcels.Count < config.jobs.parcels_per_round && all.Count > 0)
            {
                int pick = random.Next(all.Count);
                player.parcels.Add(all[pick]);
                all.RemoveAt(pick);
            }
            Notify(player.owner, LifeView.Task);
            Notify(player.owner, LifeView.Phone);
            return player.parcels.Count + " parcels. The first one goes to " + first.street + " " + first.number + ".";
        }

        private string DeliverParcel(LifePlayer player)
        {
            if (player.duty != Jobs.Courier || player.parcels.Count == 0 || !Near(player, DoorOf(player.parcels[0])))
            {
                return null;
            }
            IslandBuilding done = player.parcels[0];
            player.parcels.RemoveAt(0);
            player.parcel = false;
            player.workReadyAt = Clock() + 1d;
            player.jobsDone++;
            ShowStatus(player);
            Notify(player.owner, LifeView.Task);
            Notify(player.owner, LifeView.Phone);
            string text = "Delivered at " + done.street + " " + done.number + ".";
            return player.parcels.Count > 0 ? text + " Next: " + player.parcels[0].street + " " + player.parcels[0].number + "." : text + " That was the last one. The post office has more.";
        }

        // ---------------------------------------------------------------- what is on the screen

        private void WorkTask(LifePlayer player, TaskView view)
        {
            JobDef job = Jobs.Find(player.duty);
            if (job == null)
            {
                return;
            }
            view.text = "At work: " + job.name;
            if (job.id == Jobs.Port)
            {
                view.text += player.crate ? "\nBring the crate to bay " + (player.bay + 1) + "." : "\nTake a crate from the quay.";
                if (player.crate)
                {
                    Mark(view, BayAt(player.bay), PutCrate, "E: Put the crate down");
                }
                else
                {
                    Mark(view, CratePile, TakeCrate, "E: Pick up a crate");
                }
            }
            else if (job.id == Jobs.Courier)
            {
                if (player.parcels.Count == 0)
                {
                    view.text += "\nTake parcels at the counter of the post office.";
                    return;
                }
                IslandBuilding to = player.parcels[0];
                view.text += "\nParcel for " + to.street + " " + to.number + " (" + player.parcels.Count + " left)";
                Mark(view, DoorOf(to), Deliver, "E: Deliver the parcel");
            }
            else if (job.id == Jobs.Bus)
            {
                view.text += Transit.BusOf(player.client, out int place) != null && place == 0 ? "\nDrive line 1 by the timetable." : "\nTake over a bus at a stop of line 1.";
            }
            else if (job.id != Jobs.Police)
            {
                view.text += "\nHelp the customers at the counter.";
            }
        }
    }
}
