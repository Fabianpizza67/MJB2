using System;
using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Life;
using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.Freight
{
    /// <summary>Packing, carrying, loading, emptying, stealing and breaking crates.</summary>
    public sealed partial class FreightWorld
    {
        private const int Handles = Rights.Restock | Rights.Order | Rights.Farm | Rights.Drive;

        /// <summary>After somebody took a crate or put one away: what others see of them, and what they can do next.</summary>
        private void Show(LifePlayer player)
        {
            int n = AllCarriedBy(player.owner).Count;
            player.crate = n > 0;
            player.load = (byte)Math.Min(n, 255);
            if (n > 0)
            {
                player.heldSlot = MostOnCart(life.Held(player)?.id) > 0 ? player.heldSlot : -1;
                player.handsUp = false;
            }
            life.ShowStatus(player);
            life.Notify(player.owner, LifeView.Task);
            life.Housing.ShowHeld(player);
        }

        /// <summary>How many crates this moves at once, 0 when it is no hand truck or pallet cart.</summary>
        public static int MostOnCart(string item)
        {
            return item == Items.HandTruck ? FreightRules.HandTruck : item == Items.PalletCart ? FreightRules.PalletCart : 0;
        }

        /// <summary>One crate in the arms, or as many as the cart in somebody's hands takes.</summary>
        public int MostInHands(LifePlayer player)
        {
            return Math.Max(1, MostOnCart(life.Held(player)?.id));
        }

        /// <summary>Why this player cannot take another crate now, or null.</summary>
        private string Free(LifePlayer player)
        {
            int n = AllCarriedBy(player.owner).Count;
            int most = MostInHands(player);
            return life.Blocked(player.client) ?? (n >= most || player.crate && n == 0 || player.parcel || player.pallet
                ? most > 1 && n >= most ? "Your cart is full: " + most + " crates." : "Your hands are full: put the crate down first."
                : Companies.PlateOf(player.client) != null ? "Your hands are full: bring the plate to its table first." : life.Medical.WhyNoCarry(player.owner));
        }

        /// <summary>A new crate in the arms of somebody, filled from a store.</summary>
        public string Pack(LifePlayer player, IGoodsStore store, string item, int number)
        {
            string no = Free(player);
            if (no != null || store == null)
            {
                return no ?? "There are no goods of a company near you.";
            }
            if (!store.Company.May(player.owner, Handles))
            {
                return "That is not yours to pack.";
            }
            number = Math.Min(number, Math.Min(CrateMost(item), AmountIn(store, item)));
            if (number <= 0)
            {
                return "There is none of that here.";
            }
            LifeChange change = new LifeChange();
            Crate c = Fill(player, store, item, number, store.Company.id, 0, change);
            if (c == null)
            {
                return "There is none of that here.";
            }
            life.Store(change);
            store.Changed();
            Show(player);
            return "You carry a crate with " + ItemService.Amount(item, number) + ".";
        }

        private Crate Fill(LifePlayer player, IGoodsStore store, string item, int number, long company, long freight, LifeChange change)
        {
            if (!store.Take(change, item, number, out int mark))
            {
                return null;
            }
            return Make(change, item, number, mark, company, freight, CratePlace.Carried, player.owner, life.Where(player.client) ?? store.Place);
        }

        public string PickUp(LifePlayer player, long id)
        {
            string no = Free(player);
            Crate c = Find(id);
            Vector3? here = life.Where(player.client);
            if (no != null || c == null || c.place != CratePlace.Ground)
            {
                return no ?? "It is gone.";
            }
            if (!here.HasValue || (here.Value - c.at).sqrMagnitude > ItemService.DropReach * ItemService.DropReach)
            {
                return "That is too far away.";
            }
            no = WhyNotTake(player, c);
            if (no != null)
            {
                return no;
            }
            Carry(player, c, here.Value);
            return Carries(player, c);
        }

        private string Carries(LifePlayer player, Crate c)
        {
            int n = AllCarriedBy(player.owner).Count;
            return n > 1 ? n + " of " + MostInHands(player) + " crates on your cart. The last one: " + What(c) + "." : "You carry a crate with " + What(c) + ".";
        }

        /// <summary>"40 x flour", or the name of the furniture.</summary>
        internal static string What(Crate c)
        {
            return ItemService.Amount(c.item, c.amount);
        }

        private void Carry(LifePlayer player, Crate c, Vector3 at)
        {
            LifeChange change = new LifeChange();
            FreightOrder f = Order(c.freight);
            if (f == null && Companies.Find(c.company) != null && !Companies.Find(c.company).May(player.owner, Handles))
            {
                f = Belongs(c, o => Drives(player.owner, o), true);
                if (f != null)
                {
                    Split(change, c, ToPack(f), at);
                    c.freight = f.id;
                }
            }
            bool hand = IsReady(c, f) && Drives(player.owner, f);
            if (hand)
            {
                HandOver(change, f, c);
            }
            else
            {
                Taken(player, c, change);
            }
            Vector3? stood = c.place == CratePlace.Ground ? c.at : (Vector3?)null;
            c.place = CratePlace.Carried;
            c.holder = player.owner;
            c.at = at;
            Write(change, c);
            if (stood.HasValue)
            {
                Settle(change, c, stood.Value);
            }
            life.Store(change);
            CrateChanged?.Invoke(c.id, c);
            Show(player);
            if (hand)
            {
                Changed(f);
                EndIfDone(f);
            }
        }

        public string Load(LifePlayer player)
        {
            return LoadAll(player, SpaceNear(player));
        }

        /// <summary>Everything that somebody carries or pushes, as far as it fits.</summary>
        private string LoadAll(LifePlayer player, CargoSpace? space)
        {
            string answer = LoadInto(player, space);
            for (int i = AllCarriedBy(player.owner).Count; i > 0 && space.HasValue && InVehicle(space.Value.vehicle) < space.Value.room && CarriedBy(player.owner) != null; i--)
            {
                answer = LoadInto(player, space);
            }
            return answer;
        }

        private string LoadInto(LifePlayer player, CargoSpace? space)
        {
            Crate c = CarriedBy(player.owner);
            string no = life.Blocked(player.client);
            if (no != null || c == null || !space.HasValue)
            {
                return no ?? (c == null ? "You carry no crate." : "Stand at the back of a vehicle.");
            }
            if (!space.Value.open)
            {
                return "It is locked.";
            }
            if (InVehicle(space.Value.vehicle) >= space.Value.room)
            {
                return space.Value.room == 0 ? "No crate fits in this vehicle." : "It is full: " + space.Value.room + " crates.";
            }
            c.place = CratePlace.Vehicle;
            c.holder = space.Value.vehicle;
            c.since = Foreign(player, c) ? c.since : null;
            LifeChange change = new LifeChange();
            FreightOrder f = Order(c.freight);
            bool hand = IsReady(c, f) && FetchedBy(f, c.holder);
            if (hand)
            {
                HandOver(change, f, c);
            }
            Write(change, c);
            life.Store(change);
            health[c.holder] = VehicleHealth(c.holder);
            CrateChanged?.Invoke(c.id, c);
            Show(player);
            if (hand)
            {
                Changed(f);
                EndIfDone(f);
            }
            return "Loaded: " + InVehicle(c.holder) + " of " + space.Value.room + " crates.";
        }

        /// <summary>The vehicle of somebody who drives this order and is in town: helping them load is handing over.</summary>
        private bool FetchedBy(FreightOrder f, long vehicle)
        {
            for (int i = 0; i < life.Players.Count; i++)
            {
                if (Drives(life.Players[i].owner, f) && KeyOf(life.Players[i].owner, vehicle))
                {
                    return true;
                }
            }
            return false;
        }

        public string Unload(LifePlayer player, long id)
        {
            return UnloadFrom(player, id, SpaceNear(player));
        }

        private string UnloadFrom(LifePlayer player, long id, CargoSpace? space)
        {
            string no = Free(player);
            Crate c = Find(id);
            if (no != null || c == null || !space.HasValue || c.place != CratePlace.Vehicle || c.holder != space.Value.vehicle)
            {
                return no ?? "It is not here.";
            }
            if (!space.Value.open)
            {
                return "It is locked.";
            }
            Carry(player, c, life.Where(player.client) ?? c.at);
            return Carries(player, c);
        }

        /// <summary>The carried crate into a store: of its own company, or of the one that waits for the delivery.</summary>
        public string Empty(LifePlayer player, IGoodsStore store)
        {
            Crate c = CarriedBy(player.owner);
            string no = life.Blocked(player.client);
            if (no != null || c == null || store == null)
            {
                return no ?? (c == null ? "You carry no crate." : "There are no goods of a company near you.");
            }
            // A crate that the supplier packed without the order counts for it here as well.
            FreightOrder f = Order(c.freight) ?? (c.company != store.Company.id ? Belongs(c, o => o.buyer == store.Company.id, true) : null);
            bool delivery = f != null && f.buyer == store.Company.id;
            bool ready = f != null && c.company == f.seller;
            bool nobodys = OwnerOf(c) == 0 && Companies.Find(c.company) == null;
            bool own = c.company == store.Company.id || OwnerOf(c) == player.owner || nobodys;
            if (!delivery && (f != null && !(ready && own) || !own || !store.Company.May(player.owner, Handles)))
            {
                return f != null && !ready ? "This crate has to go to " + NameOf(f.buyer) + "." : c.company == store.Company.id ? "Only people who work with the goods of " + store.Name + " can do that here. Put it down for them."
                    : f != null ? "This crate is packed for " + NameOf(f.buyer) + "." : "This crate does not belong here.";
            }
            if (delivery && !store.Main)
            {
                return "Bring this to the building or the field of " + store.Company.name + ", not to the market.";
            }
            if (delivery && ready && f.way != FreightWay.Fetch && f.state != FreightState.Riding)
            {
                return "Nobody drives this delivery yet. Take it first: Freight on your phone, Deliveries.";
            }
            LifeChange change = new LifeChange();
            if (delivery && ready)
            {
                Split(change, c, c.freight == f.id ? c.amount : ToPack(f), life.Where(player.client) ?? c.at);
                HandOver(change, f, c);
            }
            int part = store.Main ? c.amount : Math.Min(c.amount, store.Room(c.item));
            if (part > 0 && !store.Main && !store.Put(change, c.item, part, c.mark))
            {
                part = 0;
            }
            if (part <= 0)
            {
                return "There is no room for it here.";
            }
            string text = ItemService.Amount(c.item, part) + (store.Main ? " for " : " on the stall of ") + store.Company.name + ".";
            if (store.Main)
            {
                Arrived(change, player, c, store);
            }
            else
            {
                Lessen(change, c, part);
            }
            if (delivery)
            {
                f.arrived += f.way == FreightWay.Fetch ? 0 : part;
                Write(change, f);
            }
            life.Store(change);
            store.Changed();
            Show(player);
            if (delivery)
            {
                Changed(f);
                string over = EndIfDone(f);
                text += over != null ? " " + over : " " + (f.Open + f.Travelling) + " more to come.";
            }
            return text;
        }

        /// <summary>A crate that somebody brought is of the company now. In its building it stands where they are, else in the piles at the door.</summary>
        private void Arrived(LifeChange change, LifePlayer player, Crate c, IGoodsStore store)
        {
            c.company = store.Company.id;
            c.freight = 0;
            CrateDoor door = store.Door;
            (Vector3 at, float yaw)? front = InFront(player.client);
            Vector3? here = life.Where(player.client);
            if (door.number == 0 || !front.HasValue || !here.HasValue || HomeBook.PlaceAt(here.Value) != door.number || HomeBook.PlaceAt(front.Value.at) != door.number)
            {
                ToDoor(change, c, door, false);
                return;
            }
            float top = CrateSpots.TopAt(Near(front.Value.at, 6f), front.Value.at.x, front.Value.at.z, front.Value.at.y);
            Stand(change, c, front.Value.at + Vector3.up * (top + CrateSpots.TallOf(c) <= CrateSpots.Highest ? top : 0f), front.Value.yaw, true);
            CrateChanged?.Invoke(c.id, c);
        }

        private void Lessen(LifeChange change, Crate c, int part)
        {
            c.amount -= part;
            if (c.amount > 0)
            {
                Write(change, c);
            }
            else
            {
                Remove(change, c);
            }
        }

        /// <summary>Breaks a carried crate open: what fits goes in the pockets, the rest stays in it.</summary>
        public string OpenUp(LifePlayer player)
        {
            Crate c = CarriedBy(player.owner);
            string no = life.Blocked(player.client);
            if (no != null || c == null)
            {
                return no ?? "You carry no crate.";
            }
            ItemDef def = Items.Find(c.item);
            Pack pack = life.Items.PackOf(player.owner);
            int part = Math.Min(c.amount, pack.Room(def));
            if (part <= 0)
            {
                return def.big ? "That is too big for your pockets." : "Your pockets are full.";
            }
            LifeChange change = new LifeChange();
            FreightOrder f = Order(c.freight);
            pack.Put(def, part, change, c.mark);
            Lost(change, c, part);
            Lessen(change, c, part);
            life.Items.Done(player.owner, change);
            Show(player);
            EndIfDone(f);
            return ItemService.Amount(def.id, part) + " in your pockets.";
        }

        /// <summary>Goods of a delivery that will not arrive: the guarantee pays the buyer at once.</summary>
        private void Lost(LifeChange change, Crate c, int part)
        {
            FreightOrder f = Order(c.freight);
            if (f == null || IsReady(c, f))
            {
                // Still of the supplier: nobody paid for it, and another crate can be packed.
                return;
            }
            f.lost += part;
            PayLoss(change, f, part);
            Write(change, f);
        }

        private void Break(Crate c)
        {
            LifeChange change = new LifeChange();
            Lost(change, c, c.amount);
            Company owner = Companies.Find(c.company);
            FreightOrder f = Order(c.freight);
            Companies.BookFreight(change, c.company, "broken", 0, 0, ItemService.Amount(c.item, c.amount) + " broke on the way");
            string what = "A crate with " + ItemService.Amount(c.item, c.amount) + " broke.";
            Remove(change, c);
            life.Store(change);
            if (owner != null)
            {
                life.TellOwner(owner.owner, what);
            }
            if (f != null && f.driver != 0 && (owner == null || f.driver != owner.owner))
            {
                life.TellOwner(f.driver, what);
            }
            EndIfDone(f);
        }

        /// <summary>Nobody keeps a crate in their arms in a vehicle, in handcuffs or on the ground, and no more than one without a cart.</summary>
        private void CarrySecond()
        {
            for (int i = 0; i < life.Players.Count; i++)
            {
                LifePlayer p = life.Players[i];
                IReadOnlyList<Crate> mine = AllCarriedBy(p.owner);
                if (mine.Count == 0)
                {
                    continue;
                }
                Vector3 here = life.Where(p.client) ?? mine[0].at;
                for (int k = 0; k < mine.Count; k++)
                {
                    mine[k].at = here;
                }
                bool all = !p.crate || life.Blocked(p.client) != null;
                int most = MostInHands(p);
                if (all || mine.Count > most)
                {
                    List<Crate> off = new List<Crate>(mine);
                    off.RemoveRange(0, all ? 0 : most);
                    SetDown(p, off, here, 0f);
                    Show(p);
                }
            }
        }

        public void Leave(LifePlayer player)
        {
            List<Crate> mine = new List<Crate>(AllCarriedBy(player.owner));
            if (mine.Count > 0)
            {
                SetDown(player, mine, life.Where(player.client) ?? mine[0].at, 0f);
                player.crate = false;
                player.load = 0;
            }
        }

        private float spoilIn;

        /// <summary>Food in crates goes off like everywhere else: it stays there as spoiled food.</summary>
        private void SpoilCrates()
        {
            spoilIn -= 5f;
            if (spoilIn > 0f)
            {
                return;
            }
            spoilIn = 20f;
            int now = Marks.Minute(life.Now());
            LifeChange change = new LifeChange();
            foreach (Crate c in crates.Values)
            {
                if (Marks.Off(c.item, c.mark, now))
                {
                    c.freight = IsReady(c, Order(c.freight)) ? 0 : c.freight;
                    c.item = Items.Spoiled;
                    c.mark = 0;
                    Write(change, c);
                }
            }
            if (!change.Empty)
            {
                life.Store(change);
            }
        }

        /// <summary>
        /// Crates stay where they are for as long as nobody takes them. Only spoiled food that is for everybody is swept up, and the clock of a crate that waited
        /// for its owner starts when somebody it belongs to is in the city.
        /// </summary>
        private void GroundTidy()
        {
            SpoilCrates();
            LifeChange change = null;
            DateTime waste = life.Now().AddHours(-Rules.free_hours - Rules.waste_hours);
            broken.Clear();
            foreach (Crate c in crates.Values)
            {
                if (!c.Outside)
                {
                    continue;
                }
                if (!c.since.HasValue && OwnersHere(c))
                {
                    c.since = life.Now();
                    Write(change = change ?? new LifeChange(), c);
                }
                else if (c.item == Items.Spoiled && c.since < waste)
                {
                    broken.Add(c);
                }
            }
            if (change != null)
            {
                life.Store(change);
            }
            for (int i = 0; i < broken.Count; i++)
            {
                LifeChange swept = new LifeChange();
                Vector3 from = broken[i].at;
                Remove(swept, broken[i]);
                Settle(swept, broken[i], from);
                life.Store(swept);
            }
        }
    }
}
