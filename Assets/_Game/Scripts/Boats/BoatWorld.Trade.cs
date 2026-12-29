using System;
using CityGame.Economy;
using CityGame.Life;
using UnityEngine;

namespace CityGame.Boats
{
    /// <summary>Buying and selling at the dealer in the marina, keys, petrol, and getting a boat back that sank or was left somewhere.</summary>
    public sealed partial class BoatWorld
    {
        public string Buy(LifePlayer player, string model, int paint, long seen, out BoatEntry boat)
        {
            boat = null;
            BoatSpec spec = BoatSpec.Of(model);
            long cents = Rules.PriceOf(model);
            if (spec == null || cents <= 0 || paint < 0 || paint >= BoatPaints.Names.Length)
            {
                return "That boat is not for sale.";
            }
            if (cents != seen)
            {
                return "The price has changed. Have another look.";
            }
            if (OwnedBy(player.owner).Count >= Rules.max_boats)
            {
                return "You have " + Rules.max_boats + " boats. Sell one first.";
            }
            if (!FreeBerth(spec, null, out BoatPose berth))
            {
                return "The marina is full. We cannot bring your boat now.";
            }
            LifeChange change = new LifeChange();
            string no = Pay(player, cents, "Boat: " + spec.name, change);
            if (no != null)
            {
                return no;
            }
            boat = new BoatEntry { id = nextBoat++, model = model, paint = paint, owner = player.owner, fuel = spec.fuelLitres * 0.5f, pose = berth, locked = true, cents = cents, bought = life.Now() };
            boats.Add(boat.id, boat);
            Write(change, boat);
            life.Store(change);
            boat.net = Spawner(boat);
            LifeWorld.Log(life.Person(player.owner).username + " bought boat " + boat.id + " (" + model + ") for " + cents + " cents.");
            return "Congratulations! Your " + spec.name.ToLowerInvariant() + " lies at " + BerthName(berth) + ". You have the key.";
        }

        public long TradeIn(BoatEntry b)
        {
            // Never more than a part of what a new one costs now, also when it was dearer once.
            long now = Rules.PriceOf(b.model);
            return (long)Math.Floor((now > 0 ? Math.Min(b.cents, now) : b.cents) * (double)Rules.boat_trade_in_percent / 100d);
        }

        private string WhyNotSell(LifePlayer player, BoatEntry b)
        {
            return b == null || b.Rented || b.owner != player.owner ? "That is not your boat." : b.sunk ? "It lies on the bottom." : b.crew.Count > 0 ? "Somebody is on board." : !AtMarina(b) ? "It is not in the marina." : null;
        }

        public string Sell(LifePlayer player, long id, long seen)
        {
            BoatEntry b = Find(id);
            string no = WhyNotSell(player, b);
            if (no != null)
            {
                return no;
            }
            long cents = TradeIn(b);
            if (cents != seen)
            {
                return "It is worth something else now. Have another look.";
            }
            LifeChange change = new LifeChange();
            if (!Move(WalletAccounts.External, life.WalletOf(player.client), cents, "Sold a boat", change))
            {
                return "Not now.";
            }
            Forget(b, change);
            life.Store(change);
            LifeWorld.Log(life.Person(player.owner).username + " sold boat " + b.id + " for " + cents + " cents.");
            return "Sold. " + Money.Format(cents) + " is on your bank account.";
        }

        private void Forget(BoatEntry b, LifeChange change)
        {
            EmptyBoat(b, true);
            foreach (long key in b.keys)
            {
                change.Delete(LifeTables.BoatKeys, b.id, key);
            }
            change.Delete(LifeTables.Boats, b.id);
            boats.Remove(b.id);
            Gone(b);
        }

        // ---------------------------------------------------------------- keys

        private BoatEntry Mine(LifePlayer player, long id)
        {
            BoatEntry b = Find(id);
            return b != null && !b.Rented && b.owner == player.owner ? b : null;
        }

        public string ToggleLock(LifePlayer player, long id)
        {
            BoatEntry b = Mine(player, id);
            if (b == null)
            {
                return "That is not your boat.";
            }
            b.locked = !b.locked;
            if (b.net != null)
            {
                b.net.ServerLock(b.locked);
            }
            Store(b);
            return b.locked ? "The boat is locked." : "The boat is open: others can come along.";
        }

        public string GiveKey(LifePlayer player, long id, long seen)
        {
            BoatEntry b = Mine(player, id);
            LifePlayer other = life.Player(life.InFrontOf(player.client));
            if (b == null || other == null || other == player)
            {
                return b == null ? "That is not your boat." : "Stand in front of the person who gets the key.";
            }
            if (b.keys.Contains(other.owner))
            {
                return "They already have a key.";
            }
            if (seen != Rules.boat_key_cents)
            {
                return "The price has changed. Have another look.";
            }
            LifeChange change = new LifeChange();
            string no = Pay(player, seen, "Boat key", change);
            if (no != null)
            {
                return no;
            }
            b.keys.Add(other.owner);
            change.Write(LifeTables.BoatKeys, b.id, other.owner);
            life.Store(change);
            life.Tell(other.client, "You got the key of a " + b.Spec.name.ToLowerInvariant() + ".");
            return "They have a key now.";
        }

        public string TakeKeys(LifePlayer player, long id)
        {
            BoatEntry b = Mine(player, id);
            if (b == null || b.keys.Count == 0)
            {
                return "Nobody else has a key.";
            }
            LifeChange change = new LifeChange();
            foreach (long key in b.keys)
            {
                change.Delete(LifeTables.BoatKeys, b.id, key);
            }
            b.keys.Clear();
            life.Store(change);
            return "Only you have a key now.";
        }

        // ---------------------------------------------------------------- petrol

        private BoatEntry AtPump(LifePlayer player)
        {
            BoatEntry best = null;
            float near = BoatPlaces.PumpHose;
            foreach (BoatEntry b in boats.Values)
            {
                float far = Flat(b.At, BoatPlaces.Pump.x, BoatPlaces.Pump.z);
                if (!b.sunk && b.Spec.UsesFuel && HasKey(b, player.owner) && far < near)
                {
                    near = far;
                    best = b;
                }
            }
            return best;
        }

        private long FuelCost(BoatEntry b)
        {
            return (long)Math.Ceiling(Math.Round(Math.Max(0f, b.Spec.fuelLitres - b.fuel) * (double)Rules.boat_fuel_cents_per_litre, 2));
        }

        /// <summary>For at most this much money. The litres that are paid go into the boat in the same stored change.</summary>
        public string Fuel(LifePlayer player, long most)
        {
            BoatEntry b = AtPump(player);
            if (b == null)
            {
                return "Bring your boat to the pump first.";
            }
            if (Mathf.Abs(b.pose.speed) > 0.5f)
            {
                return "The boat has to lie still.";
            }
            long cost = Math.Min(FuelCost(b), Math.Max(1, most));
            float room = b.Spec.fuelLitres - b.fuel;
            if (room < 0.1f || cost <= 0)
            {
                return "The tank is full.";
            }
            LifeChange change = new LifeChange();
            string no = Pay(player, cost, "Petrol for a boat", change);
            if (no != null)
            {
                return no;
            }
            float litres = Rules.boat_fuel_cents_per_litre > 0 ? Mathf.Min(room, cost / (float)Rules.boat_fuel_cents_per_litre) : room;
            b.fuel = Mathf.Min(b.Spec.fuelLitres, b.fuel + litres);
            Write(change, b);
            life.Store(change);
            life.Notify(player.owner, LifeView.Task);
            return litres.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " L for " + Money.Format(cost) + ".";
        }

        // ---------------------------------------------------------------- lost and found

        /// <summary>Why a boat needs no help, or null.</summary>
        private static string WhyNotRecover(BoatEntry b)
        {
            return b.sunk ? null : b.crew.Count > 0 ? "Somebody is on board." : Moored(b) ? "It lies safely at a dock." : null;
        }

        public string Recover(LifePlayer player, long id, long seen)
        {
            BoatEntry b = Mine(player, id);
            string no = b == null ? "That is not your boat." : WhyNotRecover(b);
            if (no != null)
            {
                return no;
            }
            long cents = Rules.RecoveryOf(b.model);
            if (cents != seen)
            {
                return "The price has changed. Have another look.";
            }
            if (!FreeBerth(b.Spec, b, out BoatPose berth))
            {
                return "The marina is full. Try again later.";
            }
            LifeChange change = new LifeChange();
            no = Pay(player, cents, "Boat recovery", change);
            if (no != null)
            {
                return no;
            }
            PutBack(b, berth);
            Write(change, b);
            life.Store(change);
            LifeWorld.Log(life.Person(player.owner).username + " paid " + cents + " cents to get boat " + b.id + " back.");
            return "Your boat lies at " + BerthName(berth) + " again, for " + Money.Format(cents) + ".";
        }

        private void PutBack(BoatEntry b, BoatPose berth)
        {
            if (b.sunk)
            {
                // The wreck goes; the next second brings the boat.
                Gone(b);
            }
            b.sunk = false;
            b.stormSeconds = 0f;
            Put(b, berth);
        }
    }
}
