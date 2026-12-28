using System;
using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Life;
using UnityEngine;

namespace CityGame.Freight
{
    /// <summary>Packing, carrying, loading, emptying, stealing and breaking crates.</summary>
    public sealed partial class FreightWorld
    {
        private const int Handles = Rights.Restock | Rights.Order | Rights.Farm | Rights.Drive;
        private const string TooMany = "There are too many crates around already. Empty some first.";

        private void Show(LifePlayer player, bool carries)
        {
            player.crate = carries;
            if (carries)
            {
                player.heldSlot = -1;
                player.handsUp = false;
            }
            life.ShowStatus(player);
            life.Notify(player.owner, LifeView.Task);
        }

        private string Free(LifePlayer player)
        {
            return life.Blocked(player.client) ?? (player.crate || CarriedBy(player.owner) != null ? "Your hands are full: put the crate down first."
                : Companies.PlateOf(player.client) != null ? "Your hands are full: bring the plate to its table first." : life.Medical.WhyNoCarry(player.owner));
        }

        /// <summary>A new crate in the arms of somebody, filled from a store.</summary>
        public string Pack(LifePlayer player, IGoodsStore store, string item, int number)
        {
            string no = Free(player);
            if (no != null || store == null)
            {
                return no ?? "There is no storage near you.";
            }
            if (!store.Company.May(player.owner, Handles))
            {
                return "That is not yours to pack.";
            }
            if (crates.Count >= Rules.most_crates || CratesOf(store.Company.id) >= Rules.most_crates_company)
            {
                return TooMany;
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
            Show(player, true);
            return "You carry a crate with " + ItemService.Amount(item, number) + ".";
        }

        private Crate Fill(LifePlayer player, IGoodsStore store, string item, int number, long company, long freight, LifeChange change)
        {
            if (!store.Take(change, item, number, out int mark))
            {
                return null;
            }
            Crate c = new Crate
            {
                id = nextCrate++, company = company, item = item, amount = number, mark = mark, place = CratePlace.Carried, holder = player.owner, at = life.Where(player.client) ?? store.Place,
                freight = freight, made = life.Now()
            };
            crates.Add(c.id, c);
            Write(change, c);
            return c;
        }

        public string PutDown(LifePlayer player)
        {
            Crate c = CarriedBy(player.owner);
            Vector3? here = life.Where(player.client);
            if (c == null || !here.HasValue)
            {
                return "You carry no crate.";
            }
            Ground(c, here.Value);
            Show(player, false);
            return "You put the crate down. Anybody can take it.";
        }

        private void Ground(Crate c, Vector3 at)
        {
            c.place = CratePlace.Ground;
            c.holder = 0;
            c.at = at;
            c.made = life.Now();
            LifeChange change = new LifeChange();
            Write(change, c);
            life.Store(change);
            CrateChanged?.Invoke(c.id, c);
        }

        /// <summary>Goods of somebody else, and no delivery of this person.</summary>
        private bool Foreign(LifePlayer player, Crate c)
        {
            Company owner = Companies.Find(c.company);
            FreightOrder f = Order(c.freight);
            if (OwnerOf(c) != 0)
            {
                return !Helps(player, OwnerOf(c));
            }
            return owner != null && !owner.May(player.owner, Handles) && !owner.Works(player.owner) && (f == null || !Drives(player.owner, f));
        }

        private void Stolen(LifePlayer player, Crate c)
        {
            string what = ItemService.Amount(c.item, c.amount) + " of " + Whose(c);
            long owner = OwnerOf(c) != 0 ? OwnerOf(c) : Companies.Find(c.company).owner;
            life.CrateStolen(player, owner, what);
            life.TellOwner(owner, "Somebody carries off a crate with " + what + "!");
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
            Carry(player, c, here.Value);
            return "You carry a crate with " + ItemService.Amount(c.item, c.amount) + ".";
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
            else if (Foreign(player, c))
            {
                Stolen(player, c);
            }
            c.place = CratePlace.Carried;
            c.holder = player.owner;
            c.at = at;
            Write(change, c);
            life.Store(change);
            CrateChanged?.Invoke(c.id, c);
            Show(player, true);
            if (hand)
            {
                Changed(f);
                EndIfDone(f);
            }
        }

        public string Load(LifePlayer player)
        {
            return LoadInto(player, SpaceNear(player));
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
            Show(player, false);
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
            return "You carry a crate with " + ItemService.Amount(c.item, c.amount) + ".";
        }

        /// <summary>The carried crate into a store: of its own company, or of the one that waits for the delivery.</summary>
        public string Empty(LifePlayer player, IGoodsStore store)
        {
            Crate c = CarriedBy(player.owner);
            string no = life.Blocked(player.client);
            if (no != null || c == null || store == null)
            {
                return no ?? (c == null ? "You carry no crate." : "There is no storage near you.");
            }
            // A crate that the supplier packed without the order counts for it here as well.
            FreightOrder f = Order(c.freight) ?? (c.company != store.Company.id ? Belongs(c, o => o.buyer == store.Company.id, true) : null);
            bool delivery = f != null && f.buyer == store.Company.id;
            bool ready = f != null && c.company == f.seller;
            bool nobodys = OwnerOf(c) == 0 && Companies.Find(c.company) == null;
            bool own = c.company == store.Company.id || OwnerOf(c) == player.owner || nobodys;
            if (!delivery && (f != null && !(ready && own) || !own || !store.Company.May(player.owner, Handles)))
            {
                return f != null && !ready ? "This crate has to go to " + NameOf(f.buyer) + "." : c.company == store.Company.id ? "Only people who work with the goods of " + store.Name + " can empty a crate here. Put it down for them."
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
            int part = Math.Min(c.amount, store.Room(c.item));
            if (part > 0 && !store.Put(change, c.item, part, c.mark))
            {
                part = 0;
            }
            string text = ItemService.Amount(c.item, part) + (store.Main ? " in the storage of " : " on the stall of ") + store.Company.name + ".";
            if (delivery && part < c.amount)
            {
                // A full storage is not the problem of who brings it: the rest waits for the buyer at the wholesale desk.
                text = (part > 0 ? text + " " : string.Empty) + ItemService.Amount(c.item, c.amount - part) + " did not fit, and wait" + (c.amount - part == 1 ? "s" : string.Empty) + " for them at the harbour.";
                CompanyWorld.AddToBox(change, store.Company, 1, c.item, c.amount - part, c.mark);
                part = c.amount;
            }
            if (part <= 0)
            {
                return "There is no room for it here.";
            }
            Lessen(change, c, part);
            if (delivery)
            {
                f.arrived += f.way == FreightWay.Fetch ? 0 : part;
                Write(change, f);
            }
            life.Store(change);
            store.Changed();
            if (Find(c.id) == null)
            {
                Show(player, false);
            }
            if (delivery)
            {
                Changed(f);
                string over = EndIfDone(f);
                text += over != null ? " " + over : " " + (f.Open + f.Travelling) + " more to come.";
            }
            return text;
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
            if (Find(c.id) == null)
            {
                Show(player, false);
            }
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
            if (OwnerOf(c) != 0 && Keep(c, change))
            {
                return;
            }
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

        /// <summary>Nobody keeps a crate in their arms in a vehicle, in handcuffs or on the ground.</summary>
        private void CarrySecond()
        {
            for (int i = 0; i < life.Players.Count; i++)
            {
                LifePlayer p = life.Players[i];
                Crate c = CarriedBy(p.owner);
                if (c == null)
                {
                    continue;
                }
                c.at = life.Where(p.client) ?? c.at;
                if (!p.crate || life.Blocked(p.client) != null)
                {
                    Ground(c, c.at);
                    Show(p, false);
                }
            }
        }

        public void Leave(LifePlayer player)
        {
            Crate c = CarriedBy(player.owner);
            if (c != null)
            {
                Ground(c, life.Where(player.client) ?? c.at);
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

        private void GroundTidy()
        {
            SpoilCrates();
            DateTime old = life.Now().AddHours(-Rules.ground_hours);
            broken.Clear();
            foreach (Crate c in crates.Values)
            {
                if (c.place == CratePlace.Ground && c.made < old && !IsReady(c, Order(c.freight)))
                {
                    broken.Add(c);
                }
            }
            for (int i = 0; i < broken.Count; i++)
            {
                Break(broken[i]);
            }
        }
    }
}
