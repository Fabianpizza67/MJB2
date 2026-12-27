using System;
using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Life;
using CityGame.Vehicles;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Freight
{
    /// <summary>
    /// The next thing to do for everybody in a delivery: a line in the corner, a marker at the place, and what E does there. The supplier packs, whoever drives
    /// loads, brings and empties, and the buyer hears what is on its way. Using it does exactly what the pages and the back of a vehicle do.
    /// </summary>
    public sealed partial class FreightWorld
    {
        /// <summary>The number of this kind of marker with LifeAsk.Spot.</summary>
        public const int StepSpot = 900;
        private const float SpotReach = 5f;
        private const float CarNear = 60f;
        private const float GuideEvery = 2f;

        public enum StepAct
        {
            None = 0,
            Pack = 1,
            Empty = 2,
            Down = 3,
            PickUp = 4
        }

        public struct FreightStep
        {
            public string text;
            public Vector3? place;

            /// <summary>What E does at the marker. Empty when it only shows the way.</summary>
            public string prompt;
            public StepAct act;
            public FreightOrder order;
            public IGoodsStore store;
            public long crate;
        }

        private readonly Dictionary<long, string> shownSteps = new Dictionary<long, string>();
        private float guideIn;

        /// <summary>Things move without anybody asking: every few seconds everybody whose next step changed gets the new one.</summary>
        private void GuideSecond()
        {
            guideIn -= 1f;
            if (guideIn > 0f)
            {
                return;
            }
            guideIn = GuideEvery;
            for (int i = 0; i < life.Players.Count; i++)
            {
                LifePlayer p = life.Players[i];
                FreightStep? step = StepOf(p);
                string now = step.HasValue ? step.Value.text + (step.Value.place.HasValue ? step.Value.place.Value.ToString("F0") : string.Empty) + step.Value.prompt : string.Empty;
                now += News(p);
                shownSteps.TryGetValue(p.owner, out string before);
                if (now != (before ?? string.Empty))
                {
                    shownSteps[p.owner] = now;
                    life.Notify(p.owner, LifeView.Task);
                }
            }
        }

        public void FillTask(LifePlayer player, TaskView view)
        {
            FreightStep? step = StepOf(player);
            if (!step.HasValue)
            {
                return;
            }
            view.text += (view.text.Length > 0 ? "\n" : string.Empty) + step.Value.text;
            if (step.Value.place.HasValue && !view.marker)
            {
                view.marker = true;
                view.x = step.Value.place.Value.x;
                view.y = step.Value.place.Value.y;
                view.z = step.Value.place.Value.z;
                view.prompt = step.Value.prompt ?? string.Empty;
                view.spot = view.prompt.Length > 0 ? StepSpot : 0;
            }
        }

        /// <summary>What is on its way without this player: after everything they can do themselves.</summary>
        public void FillNews(LifePlayer player, TaskView view)
        {
            string news = News(player);
            view.text += (view.text.Length > 0 && news.Length > 0 ? "\n" : string.Empty) + news;
        }

        /// <summary>E at the marker. The step is worked out again here, so nobody does something that is not there any more.</summary>
        public string UseStep(LifePlayer player)
        {
            FreightStep? next = StepOf(player);
            Vector3? here = life.Where(player.client);
            if (!next.HasValue || !here.HasValue || !next.Value.place.HasValue || next.Value.act == StepAct.None)
            {
                life.Notify(player.owner, LifeView.Task);
                return null;
            }
            FreightStep step = next.Value;
            if (Metres(here.Value, step.place.Value) > SpotReach)
            {
                return "Walk to the marker first.";
            }
            string answer = step.act == StepAct.Pack ? Collect(player, step.order, step.store) : step.act == StepAct.Empty ? Empty(player, step.store) : step.act == StepAct.PickUp ? PickUp(player, step.crate) : PutDown(player);
            life.Notify(player.owner, LifeView.Task);
            return answer;
        }

        // ---------------------------------------------------------------- places

        private static float Metres(Vector3 a, Vector3 b)
        {
            return new Vector2(a.x - b.x, a.z - b.z).magnitude;
        }

        /// <summary>
        /// Where the marker of a storage stands: outside beside the front door, so it also works when a shop is closed and nobody who aims at the door gets the
        /// marker instead; and beside the post of a field.
        /// </summary>
        public static Vector3 SpotOf(IGoodsStore store)
        {
            if (!(store is PremisesStore) || store.Company.premises == null)
            {
                return store.Place + new Vector3(3.6f, 0f, 0.3f);
            }
            IslandBuilding b = ShopFloor.Of(store.Company.premises.building);
            float side = b.door + 2.1f <= b.width * 0.5f + 0.3f ? 2.1f : -2.1f;
            return b.World(new Vector3(b.door + side, 0f, 1.1f));
        }

        /// <summary>The storage where deliveries of a company go, or null.</summary>
        private IGoodsStore HomeOf(Company c)
        {
            List<IGoodsStore> stores = c != null ? Stores(c) : null;
            return stores != null && stores.Count > 0 ? stores[0] : null;
        }

        /// <summary>The place of the supplier with the most of what was ordered, or null when there is none anywhere.</summary>
        private IGoodsStore SourceOf(FreightOrder f)
        {
            Company seller = Companies.Find(f.seller);
            IGoodsStore best = null;
            int most = 0;
            List<IGoodsStore> stores = seller != null ? Stores(seller) : new List<IGoodsStore>();
            for (int i = 0; i < stores.Count; i++)
            {
                int n = 0;
                foreach (KeyValuePair<string, int> pair in stores[i].Goods)
                {
                    n += Suits(f.item, pair.Key) ? pair.Value : 0;
                }
                if (n > most)
                {
                    most = n;
                    best = stores[i];
                }
            }
            return best;
        }

        private static string Where(IGoodsStore store)
        {
            return store.Name + (store is PremisesStore ? ", " + ShopFloor.Address(store.Company.premises.building) : " of " + store.Company.name);
        }

        /// <summary>The nearest vehicle that this person has a key of and where a crate still fits, not far from here.</summary>
        private VehicleEntry CarFor(Func<long, bool> key, Vector3 here)
        {
            VehicleEntry best = null;
            float nearest = CarNear;
            if (VehicleService.Exists)
            {
                foreach (VehicleEntry e in VehicleService.Current.Entries)
                {
                    float far = e.net != null ? Metres(BackOf(e), here) : float.MaxValue;
                    if (far < nearest && key(e.saved.id) && RoomOf(e) > InVehicle(e.saved.id))
                    {
                        nearest = far;
                        best = e;
                    }
                }
            }
            return best;
        }

        // ---------------------------------------------------------------- the step

        public FreightStep? StepOf(LifePlayer player)
        {
            Vector3? here = life.Where(player.client);
            if (!here.HasValue || life.Farms.Quiet(player.owner))
            {
                return null;
            }
            Crate mine = CarriedBy(player.owner);
            if (mine != null)
            {
                return CarryStep(player, mine, here.Value);
            }
            FreightStep? wait = null;
            foreach (FreightOrder f in orders.Values)
            {
                if (f.way == FreightWay.Courier || !Drives(player.owner, f) || f.way == FreightWay.Fetch && !Fetches(player, f))
                {
                    continue;
                }
                FreightStep? step = DriveStep(player, f, here.Value);
                if (step.HasValue && step.Value.place.HasValue)
                {
                    return step;
                }
                wait = wait ?? step;
            }
            return HomeStep(player, here.Value) ?? PackStep(player) ?? wait;
        }

        /// <summary>Goods to fetch are for who orders for the company, and for its people at work.</summary>
        private bool Fetches(LifePlayer player, FreightOrder f)
        {
            Company buyer = Companies.Find(f.buyer);
            return buyer != null && (buyer.May(player.owner, Rights.Order) || player.duty == buyer.Duty);
        }

        private FreightStep CarryStep(LifePlayer player, Crate c, Vector3 here)
        {
            string what = "You carry a crate with " + ItemService.Amount(c.item, c.amount);
            FreightOrder f = Order(c.freight);
            Company owner = Companies.Find(c.company);
            if (OwnerOf(c) != 0 || owner == null || f == null && !owner.May(player.owner, Handles))
            {
                return new FreightStep { text = what + ". Freight on your phone has what you can do with it." };
            }
            if (IsReady(c, f))
            {
                Company to = Companies.Find(f.buyer);
                IGoodsStore door = HomeOf(to);
                if (door != null && Metres(here, SpotOf(door)) < AtPlace && Metres(here, SpotOf(door)) < Metres(here, SpotOf(HomeOf(owner))))
                {
                    return Bring(what + " for " + to.name + ".", door);
                }
                VehicleEntry van = CarFor(id => FetchedBy(f, id), here);
                return van != null ? new FreightStep { text = what + " for " + NameOf(f.buyer) + ". Load it at the back of the vehicle that fetches it.", place = BackOf(van) }
                    : new FreightStep
                    {
                        text = what + " for " + NameOf(f.buyer) + ". Put it down: it stands ready for whoever fetches it.", place = SpotOf(SourceOf(f) ?? HomeOf(owner)), prompt = "E: Put the crate down, ready for " + NameOf(f.buyer), act = StepAct.Down,
                        order = f
                    };
            }
            Company goal = f != null ? Companies.Find(f.buyer) : owner;
            IGoodsStore home = HomeOf(goal);
            bool own = f == null && goal.Can(Ability.Farms) && !fetched.Contains(c.id);
            bool close = home != null && Metres(here, SpotOf(home)) < AtPlace;
            if (close && !own)
            {
                return Bring(what + (f != null ? " for " + goal.name : string.Empty) + ".", home);
            }
            VehicleEntry car = CarFor(id => KeyOf(player.owner, id), here);
            if (car != null)
            {
                return new FreightStep { text = what + ". Load it: press E at the back of your vehicle.", place = BackOf(car) };
            }
            return home == null ? new FreightStep { text = what + "." } : close ? Bring(what + ".", home) : new FreightStep { text = what + " for " + goal.name + ". Bring a vehicle with room for crates closer, or walk there.", place = SpotOf(home) };
        }

        private static FreightStep Bring(string what, IGoodsStore home)
        {
            return new FreightStep
            {
                text = what + " Put it in the storage at the marker.", place = SpotOf(home), prompt = "E: Put the crate in the storage of " + home.Company.name, act = StepAct.Empty, store = home
            };
        }

        private FreightStep? DriveStep(LifePlayer player, FreightOrder f, Vector3 here)
        {
            Company buyer = Companies.Find(f.buyer);
            IGoodsStore home = HomeOf(buyer);
            string until = f.way == FreightWay.Fetch ? string.Empty : " " + Minutes(f) + " minutes left.";
            int loaded = 0;
            int inside = 0;
            long vehicle = 0;
            Crate lying = null;
            Crate ready = null;
            foreach (Crate c in crates.Values)
            {
                if (c.freight != f.id)
                {
                    continue;
                }
                if (c.place == CratePlace.Vehicle)
                {
                    loaded++;
                    inside += IsReady(c, f) ? c.amount : 0;
                    vehicle = c.holder;
                }
                else if (c.place == CratePlace.Ground)
                {
                    lying = !IsReady(c, f) ? c : lying;
                    ready = IsReady(c, f) ? c : ready;
                }
            }
            if (lying != null)
            {
                return Lift("A crate for " + buyer.name + " stands on the ground. Pick it up." + until, lying);
            }
            VehicleEntry van = vehicle != 0 && VehicleService.Exists ? VehicleService.Current.FindId(vehicle) : null;
            bool there = home != null && van != null && van.net != null && Metres(BackOf(van), SpotOf(home)) < CarNear && Metres(here, SpotOf(home)) < CarNear * 1.5f;
            if (loaded > 0 && there)
            {
                return new FreightStep { text = "Unload for " + buyer.name + ": " + Left(loaded) + " in the vehicle. Press E at the back." + until, place = BackOf(van) };
            }
            IGoodsStore source = ToPack(f) > 0 ? SourceOf(f) : null;
            bool full = van != null && RoomOf(van) <= InVehicle(vehicle);
            if ((ready != null || source != null) && !full)
            {
                Vector3 place = ready != null ? ready.at : SpotOf(source);
                int rest = Math.Max(0, f.Open - inside);
                string go = "Fetch " + Goods(f.item, rest) + " at " + NameOf(f.seller) + " for " + buyer.name + "." + (loaded > 0 ? " " + Left(loaded) + " loaded." : string.Empty);
                return ready != null ? Lift(go + " A crate stands ready." + until, ready) : new FreightStep
                {
                    text = go + (loaded == 0 && f.packed == 0 ? " Come with a vehicle that has room." : string.Empty) + until, place = place, act = StepAct.Pack, order = f, store = source,
                    prompt = "E: Pack a crate of " + ItemService.Amount(f.item, Math.Min(ToPack(f), CrateMost(f.item))) + " (" + CratesText(f.item, rest) + " to go)"
                };
            }
            if (loaded > 0 && home != null)
            {
                return new FreightStep { text = "Bring " + Left(loaded) + " to " + Where(home) + "." + until, place = SpotOf(home) };
            }
            return f.Open > 0 ? new FreightStep
            {
                text = NameOf(f.seller) + " has no " + Items.Find(f.item).name.ToLowerInvariant() + " now: " + Goods(f.item, f.Open) + " to go for " + buyer.name + "." + (f.packed > 0 && f.way != FreightWay.Fetch ? " You can end it in Freight, Deliveries." : string.Empty) + until
            } : (FreightStep?)null;
        }

        private static string Left(int n)
        {
            return n == 1 ? "1 crate" : n + " crates";
        }

        private static FreightStep Lift(string text, Crate c)
        {
            return new FreightStep { text = text, place = c.at, prompt = "E: Pick up the crate with " + ItemService.Amount(c.item, c.amount), act = StepAct.PickUp, crate = c.id };
        }

        /// <summary>Own crates that were fetched and still have to go into the storage.</summary>
        private FreightStep? HomeStep(LifePlayer player, Vector3 here)
        {
            Company goal = null;
            long vehicle = 0;
            int n = 0;
            foreach (Crate c in crates.Values)
            {
                Company owner = c.place == CratePlace.Vehicle && c.freight == 0 ? Companies.Find(c.company) : null;
                if (owner == null || goal != null && (owner != goal || c.holder != vehicle) || !owner.May(player.owner, Handles) || owner.Can(Ability.Farms) && !fetched.Contains(c.id) || !KeyOf(player.owner, c.holder))
                {
                    continue;
                }
                goal = owner;
                vehicle = c.holder;
                n++;
            }
            IGoodsStore home = HomeOf(goal);
            VehicleEntry van = home != null && VehicleService.Exists ? VehicleService.Current.FindId(vehicle) : null;
            if (van == null || van.net == null || Metres(BackOf(van), here) > CarNear)
            {
                return null;
            }
            return Metres(BackOf(van), SpotOf(home)) < CarNear ? new FreightStep { text = "Unload for " + goal.name + ": " + Left(n) + " in your vehicle. Press E at the back.", place = BackOf(van) }
                : new FreightStep { text = "Bring " + Left(n) + " to " + Where(home) + ".", place = SpotOf(home) };
        }

        /// <summary>For the supplier: crates that somebody waits for.</summary>
        private FreightStep? PackStep(LifePlayer player)
        {
            foreach (FreightOrder f in orders.Values)
            {
                Company seller = Companies.Find(f.seller);
                if (f.way == FreightWay.Courier || seller == null || seller.frozen || !seller.May(player.owner, Handles) || !seller.May(player.owner, Rights.Order | Rights.Prices | Rights.Farm) && player.duty != seller.Duty)
                {
                    continue;
                }
                int open = ToPack(f);
                IGoodsStore source = open > 0 ? SourceOf(f) : null;
                if (source == null)
                {
                    continue;
                }
                int all = CratesFor(f.item, f.amount);
                int now = Math.Min(all, all - CratesFor(f.item, open) + 1);
                int number = Math.Min(open, CrateMost(f.item));
                return new FreightStep
                {
                    text = NameOf(f.buyer) + " ordered " + Goods(f.item, f.amount) + ". Pack crate " + now + " of " + all + " at " + source.Name + ", or leave it to whoever fetches it.", place = SpotOf(source), act = StepAct.Pack, order = f, store = source,
                    prompt = "E: Pack crate " + now + " of " + all + " for " + NameOf(f.buyer) + ": " + ItemService.Amount(f.item, number)
                };
            }
            return null;
        }

        /// <summary>One line about orders that others work on, for the buyer and the supplier.</summary>
        private string News(LifePlayer player)
        {
            if (life.Farms.Quiet(player.owner))
            {
                return string.Empty;
            }
            foreach (FreightOrder f in orders.Values)
            {
                Company buyer = Companies.Find(f.buyer);
                Company seller = Companies.Find(f.seller);
                if (buyer != null && f.way != FreightWay.Fetch && f.driver != player.owner && buyer.May(player.owner, Rights.Order))
                {
                    return "Ordered: " + Goods(f.item, f.amount) + " from " + NameOf(f.seller) + ". " + Next(f);
                }
                if (seller != null && f.driver != player.owner && seller.May(player.owner, Rights.Order | Rights.Prices) && (f.way == FreightWay.Courier || ToPack(f) == 0 || SourceOf(f) == null))
                {
                    return "For " + NameOf(f.buyer) + ": " + Goods(f.item, f.amount) + ". " + Next(f);
                }
            }
            return string.Empty;
        }

        /// <summary>What an order waits for, in one sentence.</summary>
        public string Next(FreightOrder f)
        {
            Company seller = Companies.Find(f.seller);
            int missing = seller != null ? Math.Max(0, (f.way == FreightWay.Courier ? f.Open : ToPack(f)) - StockOf(seller, f.item)) : 0;
            string grow = missing > 0 ? " " + NameOf(f.seller) + " still needs " + missing + " of it." : string.Empty;
            if (f.way == FreightWay.Courier)
            {
                return f.state == FreightState.Riding ? "The courier is on the way, about " + Minutes(f) + " minutes." : "The courier leaves when all of it is there." + grow;
            }
            int ready = ReadyFor(f);
            string packed = ready > 0 ? " " + CratesText(f.item, ready) + (ready <= CrateMost(f.item) ? " stands ready." : " stand ready.") : string.Empty;
            if (f.way == FreightWay.Fetch)
            {
                return NameOf(f.buyer) + " fetches it: " + CratesText(f.item, f.Open) + " to go." + packed + grow;
            }
            return f.state == FreightState.Riding ? life.NameOf(f.driver) + " brings it: " + f.arrived + " there, " + f.Travelling + " on the way, " + f.Open + " to fetch. " + Minutes(f) + " minutes left." + grow
                : (f.way == FreightWay.Carrier ? "Waits for a driver of " + NameOf(f.carrier) + "." : "Waits for a driver.") + packed + grow;
        }
    }
}
