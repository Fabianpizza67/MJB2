using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Rides;
using UnityEngine;

namespace CityGame.Transit
{
    /// <summary>Tapping in and out, and the players who drive a bus.</summary>
    public sealed partial class TransitWorld
    {
        private const float SameStop = 60f;
        private const float StuckSeconds = 20f;

        private sealed class Trip
        {
            public ulong client;
            public BusEntry bus;
            public float metres;
            public float still;
        }

        private readonly List<Trip> trips = new List<Trip>();

        private Trip TripOf(ulong client)
        {
            for (int i = 0; i < trips.Count; i++)
            {
                if (trips[i].client == client)
                {
                    return trips[i];
                }
            }
            return null;
        }

        public BusEntry BusOf(ulong client, out int place)
        {
            for (int i = 0; i < buses.Count; i++)
            {
                for (int p = 0; p < buses[i].riders.Length; p++)
                {
                    if (buses[i].riders[p] == client)
                    {
                        place = p;
                        return buses[i];
                    }
                }
            }
            place = -1;
            return null;
        }

        private static void Seat(BusEntry b, int place, ulong client)
        {
            b.riders[place] = client;
            b.net?.ServerRider(place, client);
        }

        private static int FreePlace(BusEntry b, int from, int to)
        {
            for (int i = from; i < to; i++)
            {
                if (b.riders[i] == RideNet.Nobody)
                {
                    return i;
                }
            }
            return -1;
        }

        // ---------------------------------------------------------------- on and off

        /// <summary>Null when there is nothing to say. The caller has checked that the player is close.</summary>
        public string Enter(ulong client, BusEntry b)
        {
            LifePlayer player = life.Player(client);
            string no = life.Blocked(client);
            if (player == null || no != null || BusOf(client, out _) != null)
            {
                return no;
            }
            if (player.duty == Jobs.Bus && b.Driver == RideNet.Nobody)
            {
                return TakeWheel(player, b);
            }
            if (!b.pilot.doors)
            {
                return b.pilot.speed > 0.2f ? null : "Wait until the doors are open.";
            }
            if (b.off)
            {
                return "This bus is not in service.";
            }
            if (player.crate)
            {
                return "Your hands are full.";
            }
            if (Wallets.Service.GetBank(life.WalletOf(client)) < Rules.most_cents)
            {
                return "Your card needs at least " + Money.Format(Rules.most_cents) + " to check in.";
            }
            // Walking in; straight to a seat only when the aisle is full.
            int place = FreePlace(b, BusBody.FirstStanding, BusBody.Places);
            place = place < 0 ? FreePlace(b, BusBody.FirstSeat, BusBody.FirstStanding) : place;
            if (place < 0)
            {
                return "The bus is full. The next one comes soon.";
            }
            trips.Add(new Trip { client = client, bus = b });
            Seat(b, place, client);
            b.net?.ServerBeep();
            return "Checked in. You pay when you get off." + (FreePlace(b, BusBody.FirstSeat, BusBody.FirstStanding) < 0 ? " All seats are taken: hold on!" : string.Empty);
        }

        public string Exit(ulong client, bool force)
        {
            BusEntry b = BusOf(client, out int place);
            if (b == null)
            {
                return null;
            }
            if (place == 0)
            {
                if (!force && Mathf.Abs(b.pilot.speed) > 0.3f)
                {
                    return "Stop the bus first.";
                }
                Beside(b, client, true);
                GiveBack(b);
                return "Thank you for driving. The bus goes on by itself.";
            }
            Trip trip = TripOf(client);
            if (!force && !b.pilot.doors && (trip == null || trip.still < StuckSeconds))
            {
                return "The doors open at the next stop: " + line.stops[b.pilot.next].name + ".";
            }
            // Moved out first, then the seat is free.
            Beside(b, client, b.pilot.speed < 0.5f);
            Seat(b, place, RideNet.Nobody);
            string paid = TapOut(client, trip);
            if (!force)
            {
                b.net?.ServerBeep();
            }
            return paid;
        }

        /// <summary>The fare for the distance up to here. Somebody who lost their connection pays the same: only what they rode.</summary>
        private string TapOut(ulong client, Trip trip)
        {
            LifePlayer player = life.Player(client);
            if (trip == null || player == null)
            {
                return null;
            }
            trips.Remove(trip);
            if (trip.metres < SameStop)
            {
                return "Checked out. You did not ride, so it is free.";
            }
            long fare = Rules.Fare(trip.metres);
            long have = Wallets.Service.GetBank(life.WalletOf(client));
            fare = System.Math.Min(fare, have);
            LifeChange change = new LifeChange();
            string no = life.Companies.PlayerPays(player, fare, false, WalletAccounts.External, "Bus ride", change, out _);
            if (no != null)
            {
                return no;
            }
            life.Store(change);
            return "Checked out: " + Money.Format(fare) + " for " + (trip.metres / 1000f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " km.";
        }

        private void Beside(BusEntry b, ulong client, bool here)
        {
            Quaternion turn = Quaternion.Euler(0f, b.yaw, 0f);
            float? near = b.net != null ? b.net.WalksAt(client) : null;
            if (here && near.HasValue)
            {
                // Somebody who walks gets off at the door beside them.
                Vector2 door = near.Value > 1.9f ? BusBody.FrontDoor : BusBody.MiddleDoor;
                if (StandSpots.Stand(b.at + turn * new Vector3(1.8f, 0f, Mathf.Clamp(near.Value, door.x + 0.2f, door.y - 0.2f)), out Vector3 beside))
                {
                    life.PutBeside(client, beside);
                    return;
                }
            }
            for (int side = 1; here && side >= -1; side -= 2)
            {
                for (int i = 0; i < BusBody.Out.Length; i++)
                {
                    Vector3 to = BusBody.Out[i];
                    // Not all on the same spot.
                    to.z += (client % 5) * 0.35f - 0.7f;
                    to.x *= side;
                    if (StandSpots.Stand(b.at + turn * to, out Vector3 spot))
                    {
                        life.PutBeside(client, spot);
                        return;
                    }
                }
            }
            life.PutBeside(client, line.stops[line.NearestStop(new Vector2(b.at.x, b.at.z))].Waiting);
        }

        private void PutOut(BusEntry b, string text)
        {
            for (int i = b.riders.Length - 1; i >= 0; i--)
            {
                ulong client = b.riders[i];
                if (client != RideNet.Nobody)
                {
                    string paid = Exit(client, true);
                    life.Tell(client, text + (i > 0 && paid != null ? "\n" + paid : string.Empty));
                }
            }
        }

        /// <summary>From the aisle onto the seat somebody points at. The caller has checked that it is close.</summary>
        public string Sit(ulong client, int seat)
        {
            BusEntry b = BusOf(client, out int place);
            if (b == null || place < BusBody.FirstStanding || seat < BusBody.FirstSeat || seat >= BusBody.FirstStanding)
            {
                return null;
            }
            if (b.riders[seat] != RideNet.Nobody)
            {
                return "This seat is taken.";
            }
            Move(b, place, seat, client);
            return null;
        }

        /// <summary>First out of the old place, so nobody is on two at once.</summary>
        private static void Move(BusEntry b, int from, int to, ulong client)
        {
            Seat(b, to, client);
            Seat(b, from, RideNet.Nobody);
        }

        /// <summary>The free seat nearest to where somebody walks.</summary>
        private static int NearSeat(BusEntry b, ulong client)
        {
            float? at = b.net != null ? b.net.WalksAt(client) : null;
            int best = -1;
            for (int i = BusBody.FirstSeat; i < BusBody.FirstStanding; i++)
            {
                if (b.riders[i] == RideNet.Nobody && (best < 0 || at.HasValue
                    && Mathf.Abs(BusBody.Seats[i - 1].z - at.Value) < Mathf.Abs(BusBody.Seats[best - 1].z - at.Value)))
                {
                    best = i;
                }
            }
            return best;
        }

        /// <summary>Stands up, or sits down on the nearest free seat.</summary>
        public string Swap(ulong client)
        {
            BusEntry b = BusOf(client, out int place);
            if (b == null || place == 0)
            {
                return null;
            }
            bool sits = place < BusBody.FirstStanding;
            int to = sits ? FreePlace(b, BusBody.FirstStanding, BusBody.Places) : NearSeat(b, client);
            if (to < 0)
            {
                return sits ? "There is no room to stand." : "All seats are taken.";
            }
            Move(b, place, to, client);
            return null;
        }

        public void Leave(LifePlayer player)
        {
            Exit(player.client, true);
        }

        /// <summary>Counts the metres of everybody on board.</summary>
        private void Count(BusEntry b)
        {
            Vector3 way = b.at - b.before;
            b.before = b.at;
            float metres = new Vector2(way.x, way.z).magnitude;
            for (int i = 0; i < trips.Count; i++)
            {
                Trip trip = trips[i];
                if (trip.bus == b)
                {
                    trip.metres += metres < 40f ? metres : 0f;
                    trip.still = metres < 0.2f ? trip.still + 1f : 0f;
                }
            }
        }

        // ---------------------------------------------------------------- the driver

        private string TakeWheel(LifePlayer player, BusEntry b)
        {
            if (Mathf.Abs(b.pilot.speed) > 0.3f)
            {
                return "Wait until the bus stands still.";
            }
            string no = life.WhyNoBus(player.owner);
            if (no != null)
            {
                return no;
            }
            b.off = false;
            b.pilot.passing = false;
            Seat(b, 0, player.client);
            life.Notify(player.owner, LifeView.Task);
            LifeWorld.Log(life.Person(player.owner).username + " drives bus " + b.number + ".");
            return null;
        }

        /// <summary>The computer driver takes over again, on the line. Beside it the bus waits a moment and then starts again by its timetable.</summary>
        private void GiveBack(BusEntry b)
        {
            Seat(b, 0, RideNet.Nobody);
            b.off = false;
            RideState at = line.PoseAt(b.pilot.at, 0f, BusBody.Spec);
            if (b.beside > 4f || Mathf.Abs(Mathf.DeltaAngle(at.yaw, b.yaw)) > 60f)
            {
                b.beside = 100f;
                b.pilot.doors = true;
                PutOut(b, "The driver left and this bus goes no further. The next one comes soon.");
                return;
            }
            b.beside = 0f;
            b.pilot.Resume(Clock(), Shift(b));
        }

        private void DriverSecond(BusEntry b)
        {
            LifePlayer driver = life.Player(b.Driver);
            if (driver == null)
            {
                return;
            }
            if (driver.duty != Jobs.Bus)
            {
                // The work stopped: when the bus stands, somebody else drives on.
                if (Mathf.Abs(b.pilot.speed) < 0.3f)
                {
                    life.Tell(b.Driver, Exit(b.Driver, true));
                }
                return;
            }
            if (Mathf.Abs(b.pilot.speed) > 0.5f)
            {
                driver.idle = 0f;
            }
        }

        /// <summary>The door button. Doors never open while the bus moves.</summary>
        public string Doors(ulong client)
        {
            BusEntry b = BusOf(client, out int place);
            if (b == null || place != 0)
            {
                return null;
            }
            if (b.pilot.doors)
            {
                b.pilot.doors = false;
                b.pilot.stopped = -1;
                return null;
            }
            if (Mathf.Abs(b.pilot.speed) > 0.2f)
            {
                return "Stop the bus first.";
            }
            bool there = b.pilot.OpenAt(b.beside);
            b.pilot.doors = true;
            return there ? null : "The doors are open, but this is not a stop.";
        }

        public void Announce(ulong client)
        {
            BusEntry b = BusOf(client, out int place);
            if (b != null && place == 0)
            {
                b.net?.ServerAnnounce(b.pilot.stopped >= 0 ? b.pilot.stopped : b.pilot.next);
            }
        }

        /// <summary>The next text on the sign: the line, or not in service.</summary>
        public void Sign(ulong client)
        {
            BusEntry b = BusOf(client, out int place);
            if (b != null && place == 0)
            {
                b.off = !b.off;
            }
        }
    }
}
