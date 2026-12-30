using System.Collections.Generic;
using CityGame.Life;
using CityGame.Vehicles;
using UnityEngine;

namespace CityGame.Town
{
    /// <summary>How it ends: a fine, an arrest, or everybody back to their car.</summary>
    public sealed partial class TownWorld
    {
        /// <summary>How long a player officer has once somebody is held. After that the town does it, or nobody who keeps their hands down would ever be arrested.</summary>
        private const float OfficerMoment = 20f;

        /// <summary>A player officer is on it: for a while, or as long as they are really there, the arrest is theirs.</summary>
        private bool Priority(TownCase c, Vector3 at, double now)
        {
            if (c.caught > OfficerMoment)
            {
                return false;
            }
            LifePlayer officer = OfficerNear(life.Player(c.client), at);
            Vector3? where = officer != null ? life.Where(officer.client) : null;
            return where.HasValue && (now - c.since < Rules.officer_seconds || Flat(where.Value, at) < 30f * 30f);
        }

        // ---------------------------------------------------------------- the end of it

        private void Fines(TownCase c, LifePlayer p)
        {
            string place = LifeWorld.PlaceName(c.lastPlace);
            VehicleEntry car = null;
            if (VehicleService.Exists && VehicleService.Current.SeatOf(c.client, out car) == 0)
            {
                place += ", " + car.saved.plate;
                if (life.NeedsDrivingLicence(c.owner) && !c.offences.Contains("no_licence"))
                {
                    c.offences.Add("no_licence");
                    c.cents.Add(life.OffenceCents("no_licence"));
                }
            }
            for (int i = 0; i < c.offences.Count; i++)
            {
                if (c.cents[i] > 0)
                {
                    life.GiveFine(c.owner, c.offences[i], c.cents[i], place, Name);
                }
            }
            Eyed e = Of(c.owner);
            e.quietUntil = Clock() + 45d;
            e.fast = e.wrong = e.dark = e.hitKmh = 0f;
            life.Tell(p.client, "Officer: \"Here is your fine. Drive carefully.\"");
        }

        private void Arrest(TownCase c, LifePlayer p)
        {
            float minutes = Rules.arrest_minutes + (c.offences.Count - 1) * 1.5f + (c.serious ? 2f : 0f);
            string reason = life.OffenceTitle(c.offences[0]);
            for (int i = 1; i < c.offences.Count; i++)
            {
                reason += ", " + life.OffenceTitle(c.offences[i]).ToLowerInvariant();
            }
            if (VehicleService.Exists && VehicleService.Current.SeatOf(c.client, out VehicleEntry car) >= 0 && car.net != null)
            {
                VehicleService.Current.TryExit(car.net, c.client, true);
                if (car.saved.ownerAccountId != c.owner)
                {
                    // A stolen car goes back to its owner.
                    life.Cars.Theft.Found(car);
                }
            }
            life.GetOff(c.client);
            Eyed e = Of(c.owner);
            e.searchedUntil = 0d;
            e.hitKmh = 0f;
            e.quietUntil = Clock() + 60d;
            Close(c);
            life.TownArrest(p, c.offences, reason, Mathf.Max(Mathf.Min(minutes, Rules.arrest_most_minutes), life.Crime.JailMinutes(c.offences)), Name);
        }

        private void Close(TownCase c)
        {
            open.Remove(c);
            cases.Remove(c.client);
            // After it is gone: the corner of the screen is filled in at once.
            life.Notify(c.owner, LifeView.Task);
            for (int i = 0; i < c.officers.Count; i++)
            {
                TownAgent o = c.officers[i];
                o.now.pose = TownPose.Free;
                o.boards = false;
                TownAgent home = o.home != null && !o.home.gone && o.home.chase != null && Flat(o.home.now.at, o.now.at) < 60f * 60f ? o.home : null;
                if (home != null)
                {
                    o.walk.state = WalkState.Orders;
                    o.walk.goal = DoorOf(home);
                    o.walk.hurry = 2.4f;
                    returning.Add(new Return { officer = o, car = home, until = Clock() + 35d });
                }
                else
                {
                    o.busy = false;
                    Leave(o, o.walk);
                }
            }
            for (int i = 0; i < c.units.Count; i++)
            {
                TownAgent u = c.units[i];
                if (u.chase != null)
                {
                    u.chase.work = null;
                    u.chase.look = null;
                    u.chase.returns = !Awaits(u);
                }
            }
            SendHome(c);
        }

        private struct Return
        {
            public TownAgent officer;
            public TownAgent car;
            public double until;
        }

        private readonly List<Return> returning = new List<Return>();

        /// <summary>Somebody still walks back to this car.</summary>
        private bool Awaits(TownAgent car)
        {
            for (int i = 0; i < returning.Count; i++)
            {
                if (returning[i].car == car)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Officers walk back to their car, and cars that had a look somewhere drive on.</summary>
        private void Wrap(double now)
        {
            for (int i = returning.Count - 1; i >= 0; i--)
            {
                Return r = returning[i];
                bool back = r.officer.gone || r.car.gone || Flat(r.officer.now.at, DoorOf(r.car)) < 0.8f;
                if (!back && now < r.until)
                {
                    continue;
                }
                if (back && !r.officer.gone && !r.car.gone)
                {
                    Remove(r.officer);
                    if (r.car.chase != null)
                    {
                        r.car.chase.crew++;
                    }
                }
                else if (!r.officer.gone)
                {
                    r.officer.busy = false;
                    Leave(r.officer, r.officer.walk);
                }
                returning.RemoveAt(i);
                if (r.car.chase != null && r.car.chase.work == null && !Awaits(r.car))
                {
                    r.car.chase.returns = true;
                }
            }
            for (int i = visits.Count - 1; i >= 0; i--)
            {
                TownAgent car = visits[i].Key;
                bool arrived = car.drive != null && car.drive.arrived;
                if (arrived && visits[i].Value - now > 12d)
                {
                    visits[i] = new KeyValuePair<TownAgent, double>(car, now + 12d);
                }
                if (car.gone || car.chase != null || now > visits[i].Value)
                {
                    if (!car.gone && car.chase == null)
                    {
                        Wander(car);
                    }
                    visits.RemoveAt(i);
                }
            }
        }
    }
}
