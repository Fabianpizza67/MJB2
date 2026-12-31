using System;
using System.Collections.Generic;
using CityGame.Vehicles;
using CityGame.World.Coast;
using UnityEngine;

namespace CityGame.Life
{
    /// <summary>Something that lies on the ground.</summary>
    public sealed class DroppedItem
    {
        public long id;
        public string item;
        public int count;

        /// <summary>See <see cref="Marks"/>.</summary>
        public int mark;
        public Vector3 position;
        public DateTime at;
    }

    /// <summary>
    /// Server only: everything players do with items. All of it runs on the game thread, one request after the other, and every request changes memory
    /// and hands one change to the store: a thing can never be in two places, whatever a client sends or when it leaves. Admin tools are in
    /// ItemService.Admin.cs.
    /// </summary>
    public sealed partial class ItemService
    {
        public const float DropReach = 3.5f;

        private readonly LifeWorld life;
        private readonly Func<DateTime> clockOf;
        private readonly Dictionary<long, Pack> packs = new Dictionary<long, Pack>();
        private readonly Dictionary<long, DroppedItem> drops = new Dictionary<long, DroppedItem>();
        private readonly Dictionary<ulong, double> nextUse = new Dictionary<ulong, double>();
        private long nextDrop = 1;

        /// <summary>Something was put on the ground, or is gone from it (null = gone).</summary>
        public event Action<long, DroppedItem> DropChanged;

        /// <summary>Why somebody cannot touch their things now (handcuffs, on the ground), or null.</summary>
        public Func<ulong, string> Blocked = id => null;

        /// <summary>Why something may not be given away or put down, or null.</summary>
        public Func<ulong, ItemDef, string> Keep = (id, def) => null;

        /// <summary>Seconds that only go up. Replaceable for the self-tests.</summary>
        public Func<double> Clock = () => Time.unscaledTimeAsDouble;

        /// <summary>Somebody lost the last one of something: it cannot be in their hand any more.</summary>
        public event Action<long> PackChanged;

        /// <summary>Somebody ate or drank.</summary>
        public event Action<long> Eaten;

        public ItemService(LifeWorld life, LifeData data)
        {
            this.life = life;
            clockOf = () => life.Now();
            foreach (LifeRow row in data.Rows(LifeTables.Slots))
            {
                // Food from before it could go off is as fresh as can be from now on.
                PackOf(row.Long(0)).Load(row.Int(1), row.Text(2), row.Int(3), row.Int(4) == 0 ? Marks.Fresh(Items.Find(row.Text(2)), life.Now()) : row.Int(4));
            }
            foreach (LifeRow row in data.Rows(LifeTables.Drops))
            {
                DroppedItem drop = new DroppedItem
                {
                    id = row.Long(0), item = row.Text(1), count = row.Int(2), position = new Vector3(row.Float(3), row.Float(4), row.Float(5)), at = row.Time(6) ?? DateTime.UtcNow, mark = row.Int(7)
                };
                nextDrop = Math.Max(nextDrop, drop.id + 1);
                if (Items.Find(drop.item) != null && drop.count > 0)
                {
                    if (SafeSpots.InWater(drop.position) && SafeSpots.ForThing(drop.position, out Vector3 dry))
                    {
                        drop.position = dry;
                    }
                    drops[drop.id] = drop;
                }
            }
        }

        public Pack PackOf(long owner)
        {
            if (!packs.TryGetValue(owner, out Pack pack))
            {
                pack = new Pack(owner, clockOf);
                packs.Add(owner, pack);
            }
            return pack;
        }

        public IEnumerable<DroppedItem> Drops => drops.Values;

        public void Forget(ulong clientId)
        {
            nextUse.Remove(clientId);
        }

        /// <summary>Stores the change and shows the new state.</summary>
        public void Done(long owner, LifeChange change)
        {
            life.Store(change);
            PackChanged?.Invoke(owner);
            life.Notify(owner, LifeView.Items);
        }

        /// <summary>
        /// The repair kits from before the inventory become normal items, once. When not all of them fit the rest stays where it was, for the next time.
        /// </summary>
        public void MoveOldKits(long owner)
        {
            Citizen citizen = life.Of(owner);
            VehicleService cars = VehicleService.Exists ? VehicleService.Current : null;
            if (citizen.kitsMoved || cars == null)
            {
                return;
            }
            int old = cars.OldRepairKits(owner);
            ItemDef kit = Items.Find(Items.RepairKit);
            int part = Math.Min(old, PackOf(owner).Room(kit));
            LifeChange change = new LifeChange();
            if (part > 0)
            {
                PackOf(owner).Put(kit, part, change);
            }
            citizen.kitsMoved = part == old;
            life.WriteCitizen(owner, change);
            // Both are handed over in this frame, so the store writes them together.
            if (part > 0)
            {
                cars.SetOldRepairKits(owner, old - part);
            }
            Done(owner, change);
        }

        // ---------------------------------------------------------------- what a player asks

        public string Move(ulong clientId, int from, int to, int number)
        {
            string no = Blocked(clientId);
            if (no != null)
            {
                return no;
            }
            long owner = life.OwnerOf(clientId);
            LifeChange change = new LifeChange();
            if (PackOf(owner).Move(from, to, number, change))
            {
                Done(owner, change);
                return null;
            }
            life.Notify(owner, LifeView.Items);
            return "That does not fit there.";
        }

        public string Drop(ulong clientId, int slot, int number)
        {
            string no = Blocked(clientId);
            Vector3? where = life.Where(clientId);
            if (no != null || !where.HasValue)
            {
                return no ?? "Not now.";
            }
            long owner = life.OwnerOf(clientId);
            Pack pack = PackOf(owner);
            string item = pack.ItemAt(slot);
            no = Keep(clientId, Items.Find(item));
            if (no != null)
            {
                return no;
            }
            LifeChange change = new LifeChange();
            int mark = pack.MarkAt(slot);
            if (!pack.TakeFrom(slot, number, change))
            {
                life.Notify(owner, LifeView.Items);
                return "You do not have that.";
            }
            PutDown(item, number, where.Value, change, null, mark);
            Done(owner, change);
            return "You put down " + Amount(item, number) + ".";
        }

        /// <summary>Puts something on the ground as part of a change. The oldest thing goes when there is too much.</summary>
        public DroppedItem PutDown(string item, int number, Vector3 position, LifeChange change, DateTime? since = null, int mark = 0)
        {
            while (drops.Count >= life.config.items.max_drops)
            {
                DroppedItem oldest = null;
                foreach (DroppedItem d in drops.Values)
                {
                    oldest = oldest == null || d.at < oldest.at ? d : oldest;
                }
                Vanish(oldest, change);
            }
            if (Physics.Raycast(position + Vector3.up * 0.6f, Vector3.down, out RaycastHit hit, 5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && hit.collider.GetComponentInParent<Unity.Netcode.NetworkObject>() == null)
            {
                position = hit.point;
            }
            if (SafeSpots.InWater(position) && SafeSpots.ForThing(position, out Vector3 shore))
            {
                // It floats to the nearest shore instead of lying on the bottom, where nobody would find it.
                position = shore;
            }
            // Not all on one spot.
            double angle = life.random.NextDouble() * Math.PI * 2d;
            position += new Vector3((float)Math.Cos(angle), 0f, (float)Math.Sin(angle)) * 0.25f;
            DroppedItem drop = new DroppedItem { id = nextDrop++, item = item, count = number, position = position, at = since ?? life.Now(), mark = mark == 0 ? Marks.Fresh(Items.Find(item), life.Now()) : mark };
            drops.Add(drop.id, drop);
            change.Write(LifeTables.Drops, drop.id, item, number, Math.Round(position.x, 2), Math.Round(position.y, 2), Math.Round(position.z, 2), drop.at, drop.mark);
            DropChanged?.Invoke(drop.id, drop);
            return drop;
        }

        private void Vanish(DroppedItem drop, LifeChange change)
        {
            drops.Remove(drop.id);
            change.Delete(LifeTables.Drops, drop.id);
            DropChanged?.Invoke(drop.id, null);
        }

        /// <summary>Takes something from the ground. The first one who asks gets it.</summary>
        public string Take(ulong clientId, long dropId)
        {
            string no = Blocked(clientId);
            if (no != null)
            {
                return no;
            }
            Vector3? where = life.Where(clientId);
            if (!drops.TryGetValue(dropId, out DroppedItem drop))
            {
                return "It is gone.";
            }
            if (!where.HasValue || (where.Value - drop.position).sqrMagnitude > DropReach * DropReach)
            {
                return "That is too far away.";
            }
            long owner = life.OwnerOf(clientId);
            ItemDef def = Items.Find(drop.item);
            int part = Math.Min(drop.count, PackOf(owner).Room(def));
            if (part == 0)
            {
                return life.Crime.WhyNotCarry(PackOf(owner), def) ?? "Your pockets are full.";
            }
            LifeChange change = new LifeChange();
            PackOf(owner).Put(def, part, change, drop.mark);
            Vanish(drop, change);
            if (part < drop.count)
            {
                // The rest does not start again: it is gone at the same time as before.
                PutDown(drop.item, drop.count - part, drop.position, change, drop.at, drop.mark);
            }
            Done(owner, change);
            return "You picked up " + Amount(drop.item, part) + ".";
        }

        /// <summary>Somebody's pockets changed as part of a change of somebody else that is already stored.</summary>
        public void Changed(long owner)
        {
            PackChanged?.Invoke(owner);
            life.Notify(owner, LifeView.Items);
        }

        /// <summary>Hands something to the person in front.</summary>
        public string Give(ulong clientId, int slot, int number)
        {
            string no = Blocked(clientId);
            if (no != null)
            {
                return no;
            }
            ulong other = life.InFrontOf(clientId);
            if (other == ulong.MaxValue)
            {
                return "Nobody is standing in front of you.";
            }
            long owner = life.OwnerOf(clientId);
            long to = life.OwnerOf(other);
            Pack pack = PackOf(owner);
            string item = pack.ItemAt(slot);
            ItemDef def = Items.Find(item);
            if (def == null || number <= 0 || number > pack.CountAt(slot))
            {
                life.Notify(owner, LifeView.Items);
                return "You do not have that.";
            }
            no = Keep(clientId, def);
            if (no != null)
            {
                return no;
            }
            if (PackOf(to).Room(def) < number)
            {
                return "They cannot carry that: no free place.";
            }
            LifeChange change = new LifeChange();
            int mark = pack.MarkAt(slot);
            pack.TakeFrom(slot, number, change);
            PackOf(to).Put(def, number, change, mark);
            Done(owner, change);
            PackChanged?.Invoke(to);
            life.Notify(to, LifeView.Items);
            life.Tell(other, "Somebody gave you " + Amount(item, number) + ".");
            return "You gave " + Amount(item, number) + " away.";
        }

        public string Destroy(ulong clientId, int slot, int number)
        {
            string no = Blocked(clientId);
            if (no != null)
            {
                return no;
            }
            long owner = life.OwnerOf(clientId);
            string item = PackOf(owner).ItemAt(slot);
            ItemDef def = Items.Find(item);
            if (def != null && def.police)
            {
                return "Police equipment is not thrown away. Hand it in at the station.";
            }
            if (def != null && def.id == Items.IdCard)
            {
                return Keep(clientId, def);
            }
            LifeChange change = new LifeChange();
            if (!PackOf(owner).TakeFrom(slot, number, change))
            {
                life.Notify(owner, LifeView.Items);
                return "You do not have that.";
            }
            Done(owner, change);
            return Amount(item, number) + (number == 1 ? " is gone." : " are gone.");
        }

        /// <summary>Eats, drinks or puts on what is in this place.</summary>
        public string Use(ulong clientId, int slot)
        {
            string no = Blocked(clientId);
            if (no != null)
            {
                return no;
            }
            long owner = life.OwnerOf(clientId);
            Pack pack = PackOf(owner);
            ItemDef def = slot < pack.Size ? Items.Find(pack.ItemAt(slot)) : null;
            if (def == null)
            {
                return "You do not have that.";
            }
            LifeChange change = new LifeChange();
            if (def.use == "wear")
            {
                if (pack.Backpack)
                {
                    return "You already wear a backpack.";
                }
                pack.TakeFrom(slot, 1, change);
                pack.Backpack = true;
                life.WriteCitizen(owner, change);
                Done(owner, change);
                return "You put the backpack on: " + Pack.InBackpack + " more places.";
            }
            if (def.use == "read")
            {
                return life.Papers.Read(clientId, pack.MarkAt(slot));
            }
            if (!def.Eatable)
            {
                return def.clothes != null ? "Change your clothes at a closet at home, or in the fitting room of a clothing shop." : "You cannot use that here.";
            }
            double now = Clock();
            if (nextUse.TryGetValue(clientId, out double wait) && now < wait)
            {
                return "One bite at a time.";
            }
            nextUse[clientId] = now + UseSeconds * 0.8d;
            pack.TakeFrom(slot, 1, change);
            Citizen citizen = life.Of(owner);
            citizen.hunger = Mathf.Min(100f, citizen.hunger + def.hunger);
            citizen.thirst = Mathf.Min(100f, citizen.thirst + def.thirst);
            life.WriteCitizen(owner, change);
            Done(owner, change);
            life.Notify(owner, LifeView.Needs);
            Eaten?.Invoke(owner);
            if (def.id == Items.Spoiled)
            {
                life.Medical.AteSpoiled(owner);
            }
            return null;
        }

        /// <summary>How long eating or drinking one thing takes.</summary>
        public const float UseSeconds = 1.6f;

        /// <summary>Takes the backpack off and puts it in a pocket. It has to be empty.</summary>
        public string TakeOff(ulong clientId)
        {
            string no = Blocked(clientId);
            if (no != null)
            {
                return no;
            }
            long owner = life.OwnerOf(clientId);
            Pack pack = PackOf(owner);
            ItemDef def = Items.Find(Items.Backpack);
            if (!pack.Backpack)
            {
                return "You wear no backpack.";
            }
            if (!pack.BackpackEmpty)
            {
                return "Empty the backpack first.";
            }
            pack.Backpack = false;
            LifeChange change = new LifeChange();
            if (!pack.Put(def, 1, change))
            {
                pack.Backpack = true;
                return "You need a free pocket for it.";
            }
            life.WriteCitizen(owner, change);
            Done(owner, change);
            return "You took the backpack off.";
        }

        // ---------------------------------------------------------------- for the other services

        /// <summary>Gives somebody things, all or nothing.</summary>
        public bool Give(long owner, string item, int number, LifeChange change)
        {
            ItemDef def = Items.Find(item);
            if (def != null && number == 1 && def.use == "wear" && !PackOf(owner).Backpack)
            {
                // A first backpack goes straight on the back, also with full pockets.
                PackOf(owner).Backpack = true;
                life.WriteCitizen(owner, change);
                return true;
            }
            return def != null && PackOf(owner).Put(def, number, change);
        }

        public bool Has(long owner, string item)
        {
            return PackOf(owner).Count(item) > 0;
        }

        /// <summary>Once in a while: things that lay on the ground too long are gone.</summary>
        public void Tidy()
        {
            DateTime oldest = life.Now().AddMinutes(-life.config.items.drop_minutes);
            List<DroppedItem> old = null;
            foreach (DroppedItem drop in drops.Values)
            {
                if (drop.at < oldest)
                {
                    (old = old ?? new List<DroppedItem>()).Add(drop);
                }
            }
            if (old == null)
            {
                return;
            }
            LifeChange change = new LifeChange();
            for (int i = 0; i < old.Count; i++)
            {
                Vanish(old[i], change);
            }
            life.Store(change);
        }

        /// <summary>Food that went off becomes spoiled food, also in the pockets of people who are not here.</summary>
        public void Spoil(int now)
        {
            LifeChange change = null;
            foreach (Pack pack in packs.Values)
            {
                if (pack.Spoil(now, change = change ?? new LifeChange()))
                {
                    PackChanged?.Invoke(pack.owner);
                    life.Notify(pack.owner, LifeView.Items);
                }
            }
            if (change != null && !change.Empty)
            {
                life.Store(change);
            }
        }

        public static string Amount(string item, int number)
        {
            ItemDef def = Items.Find(item);
            string name = def != null ? def.name.ToLowerInvariant() : item;
            return number == 1 ? "1 " + name : number + " x " + name;
        }
    }
}
