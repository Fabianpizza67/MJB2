using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Life;
using UnityEngine;

namespace CityGame.Boats
{
    /// <summary>Renting by the minute: the first minutes are paid at the desk, then every minute by itself. Whole minutes that were not used are paid back.</summary>
    public sealed partial class BoatWorld
    {
        private readonly List<BoatRental> ending = new List<BoatRental>();

        public string Rent(LifePlayer player, string model, long seen)
        {
            BoatSpec spec = BoatSpec.Of(model);
            BoatPrice price = Rules.Find(model);
            if (spec == null || price == null)
            {
                return "We do not have that boat.";
            }
            if (rentals.ContainsKey(player.owner))
            {
                return "You already rent a boat. Bring it back first.";
            }
            long cents = (long)price.rent_cents_per_minute * Rules.rent_first_minutes;
            if (cents != seen)
            {
                return "The price has changed. Have another look.";
            }
            if (Storm() > 0.5f && spec.capsizes)
            {
                return "We do not rent out small boats in a storm.";
            }
            if (!FreeBerth(spec, null, out BoatPose berth))
            {
                return "The marina is full. Try again later.";
            }
            LifeChange change = new LifeChange();
            string no = Pay(player, cents, "Boat rental", change);
            if (no != null)
            {
                return no;
            }
            BoatEntry b = new BoatEntry { id = nextRented--, model = model, paint = 0, owner = player.owner, fuel = spec.fuelLitres, pose = berth, locked = false };
            boats.Add(b.id, b);
            BoatRental r = new BoatRental { owner = player.owner, boat = b, model = model, minuteCents = price.rent_cents_per_minute, paidUntil = life.Now().AddMinutes(Rules.rent_first_minutes) };
            rentals.Add(player.owner, r);
            Write(change, r);
            life.Store(change);
            b.net = Spawner(b);
            life.Notify(player.owner, LifeView.Task);
            LifeWorld.Log(life.Person(player.owner).username + " rents a " + model + ".");
            return "Your " + spec.name.ToLowerInvariant() + " lies at " + BerthName(berth) + ". Bring it back to the marina when you are done.";
        }

        private static void Write(LifeChange change, BoatRental r)
        {
            change.Write(LifeTables.BoatRentals, r.owner, r.model, r.minuteCents, r.paidUntil);
        }

        /// <summary>The boat back in the marina, at the desk.</summary>
        public string Return(LifePlayer player)
        {
            BoatRental r = RentalOf(player.owner);
            if (r == null)
            {
                return "You do not rent a boat.";
            }
            if (!AtMarina(r.boat))
            {
                return "The boat is not in the marina.";
            }
            if (r.boat.seats.Count > 0)
            {
                return "Somebody is still on board.";
            }
            long back = EndRental(r, true, false);
            return "Thank you, and see you again." + (back > 0 ? " You get " + Money.Format(back) + " back." : string.Empty);
        }

        /// <summary>Ends it. Returns what was paid back.</summary>
        private long EndRental(BoatRental r, bool payBack, bool sank)
        {
            if (r == null || !rentals.Remove(r.owner))
            {
                return 0;
            }
            LifeChange change = new LifeChange();
            long back = payBack ? Refund(r, change) : 0;
            change.Delete(LifeTables.BoatRentals, r.owner);
            life.Store(change);
            if (!sank)
            {
                EmptyBoat(r.boat, true);
                Gone(r.boat);
            }
            life.Notify(r.owner, LifeView.Task);
            return back;
        }

        private long Refund(BoatRental r, LifeChange change)
        {
            int minutes = Mathf.FloorToInt((float)(r.paidUntil - life.Now()).TotalMinutes);
            long back = Math.Max(0, minutes) * r.minuteCents;
            return back > 0 && Move(WalletAccounts.External, life.OpenAccount(r.owner), back, "Boat rental, unused time", change) ? back : 0;
        }

        private void PayRefunds()
        {
            for (int i = 0; i < refunds.Count; i++)
            {
                LifeChange change = new LifeChange();
                long back = Refund(refunds[i], change);
                change.Delete(LifeTables.BoatRentals, refunds[i].owner);
                life.Store(change);
                if (back > 0)
                {
                    LifeWorld.Log("Paid " + back + " cents of an interrupted boat rental back to " + life.Person(refunds[i].owner).username + ".");
                }
            }
            refunds.Clear();
        }

        private void RentSecond()
        {
            ending.Clear();
            foreach (BoatRental r in rentals.Values)
            {
                LifePlayer player = life.Player(life.ClientOf(r.owner));
                r.awaySeconds = player != null ? 0f : r.awaySeconds + 1f;
                if (r.awaySeconds > RenterAway)
                {
                    ending.Add(r);
                    continue;
                }
                if (life.Now() < r.paidUntil)
                {
                    continue;
                }
                LifeChange change = new LifeChange();
                if (player == null || Pay(player, r.minuteCents, "Boat rental", change) != null)
                {
                    ending.Add(r);
                    continue;
                }
                r.paidUntil = r.paidUntil.AddMinutes(1);
                Write(change, r);
                life.Store(change);
                life.Notify(r.owner, LifeView.Task);
            }
            for (int i = 0; i < ending.Count; i++)
            {
                life.TellOwner(ending[i].owner, "The boat rental has ended, because the next minute could not be paid. The boat goes back to the harbour.");
                EndRental(ending[i], true, false);
            }
        }

        private static string BerthName(BoatPose berth)
        {
            float[] p = World.Coast.CoastData.Current.piers;
            int best = 0;
            for (int i = 0; i + 3 <= p.Length; i += 3)
            {
                best = Mathf.Abs(p[i + 2] - berth.z) < Mathf.Abs(p[best * 3 + 2] - berth.z) ? i / 3 : best;
            }
            return "pier " + (best + 1) + " of the marina";
        }
    }
}
