using System.Collections.Generic;
using CityGame.Characters.Animation;
using CityGame.Life;
using CityGame.Vehicles;
using UnityEngine;

namespace CityGame.Town
{
    /// <summary>One player and the police of the town: stop, talk and fine, or chase until they are caught or out of sight for long enough.</summary>
    public sealed partial class TownWorld
    {
        private const float RunSpeed = 6.1f;
        private const float GrabMetres = 1.9f;
        private const float MostUnits = 4;
        private const double GuessSeconds = 3d;

        /// <summary>From how far they keep an eye on somebody they are after: a car with its lamps on is seen from further.</summary>
        private const float SeesDriver = 140f;
        private const float SeesWalker = 95f;
        private const string Name = "Town police";

        private TownCase Begin(LifePlayer p, string offence, long cents, bool serious, double now)
        {
            Vector3 at = life.Where(p.client) ?? Vector3.zero;
            TownCase c = new TownCase { client = p.client, owner = p.owner, since = now, stepSince = now, seenAt = now, lastPlace = at, stoppedAt = at, serious = serious, backupAt = now + 9d };
            c.offences.Add(offence);
            c.cents.Add(cents);
            cases[p.client] = c;
            open.Add(c);
            life.Notify(c.owner, LifeView.Task);
            return c;
        }

        private void ForgetCases()
        {
            TownCase[] had = open.ToArray();
            open.Clear();
            cases.Clear();
            foreach (TownCase c in had)
            {
                life.Notify(c.owner, LifeView.Task);
            }
            casualties.Clear();
            visits.Clear();
        }

        /// <summary>For the tests and the admin list.</summary>
        public TownCase CaseOf(ulong client)
        {
            return cases.TryGetValue(client, out TownCase c) ? c : null;
        }

        /// <summary>A police car for a job: one that is on patrol near, else one that comes from where nobody looks.</summary>
        private TownAgent TakeUnit(Vector3 near)
        {
            TownAgent best = null;
            float least = 260f * 260f;
            for (int i = 0; i < agents.Count; i++)
            {
                TownAgent a = agents[i];
                float far = a.look.kind == TownKind.PoliceCar && !a.busy && !a.gone ? Flat(a.now.at, near) : float.MaxValue;
                if (far < least)
                {
                    least = far;
                    best = a;
                }
            }
            return best ?? Appear(TownKind.PoliceCar, near, 70f, 240f);
        }

        private void AddUnit(TownCase c, TownAgent unit)
        {
            if (unit != null && !c.units.Contains(unit))
            {
                c.units.Add(unit);
                StartChase(unit, c);
            }
        }

        private void Hunt(TownCase c, double now)
        {
            c.step = CaseStep.Chase;
            c.stepSince = now;
            c.caught = 0f;
            life.Notify(c.owner, LifeView.Task);
            for (int i = 0; i < c.officers.Count; i++)
            {
                c.officers[i].now.pose = TownPose.Free;
            }
        }

        // ---------------------------------------------------------------- step by step

        private void Step(TownCase c, float dt, double now)
        {
            LifePlayer p = life.Player(c.client);
            Vector3? where = p != null ? life.Where(c.client) : null;
            if (!where.HasValue || Exempt(p))
            {
                // Gone home, in a cell already or taken over by a player officer. Whoever leaves the game in the middle of a chase is still searched for later.
                if (p == null && c.step == CaseStep.Chase)
                {
                    Search(c.owner, c.offences[0], now);
                }
                Close(c);
                return;
            }
            Vector3 at = where.Value;
            Vector3 velocity = Vector3.zero;
            bool drives = false;
            for (int i = 0; i < movers.Count; i++)
            {
                if (movers[i].driver == c.client)
                {
                    velocity = movers[i].velocity;
                    drives = true;
                    at = movers[i].at;
                }
            }
            float speed = velocity.magnitude;
            c.units.RemoveAll(IsGone);
            c.officers.RemoveAll(IsGone);
            if (SeesAnyone(c, at, drives) || SeenByOthers(c, at))
            {
                c.seenAt = now;
                c.lastWay = velocity;
                c.lastPlace = at + velocity * 0.4f;
            }
            else if (now - c.seenAt < GuessSeconds && Flat(at, c.lastPlace) < 80f * 80f)
            {
                // They guess for a moment where somebody went round a corner. Somebody who is suddenly far away (a hospital, a cell) is not followed.
                c.lastPlace = at;
            }
            c.stands = speed < 1f ? c.stands + dt : 0f;
            switch (c.step)
            {
                case CaseStep.Signal: Signal(c, p, at, speed, now); break;
                case CaseStep.Talk: Talk(c, p, at, now); break;
                default: Chase(c, p, at, speed, drives, dt, now); break;
            }
        }

        private static readonly System.Predicate<TownAgent> IsGone = a => a.gone;

        private static bool SeesAnyone(TownCase c, Vector3 at, bool drives)
        {
            float metres = drives ? SeesDriver : SeesWalker;
            for (int i = 0; i < c.units.Count + c.officers.Count; i++)
            {
                TownAgent a = i < c.units.Count ? c.units[i] : c.officers[i - c.units.Count];
                if (Flat(a.now.at, at) < metres * metres && LineOfSight(a.now.at, at))
                {
                    return true;
                }
            }
            return false;
        }

        private void Signal(TownCase c, LifePlayer p, Vector3 at, float speed, double now)
        {
            Effort(c, 0.55f, 9f);
            if (c.stands > 1.5f)
            {
                c.step = CaseStep.Talk;
                c.stepSince = now;
                c.stoppedAt = at;
                return;
            }
            if (now - c.since > Rules.stop_seconds && speed > 2f)
            {
                Runs(c, p, now);
            }
            else if (now - c.seenAt > Rules.escape_seconds)
            {
                Close(c);
            }
        }

        private void Runs(TownCase c, LifePlayer p, double now)
        {
            if (!c.offences.Contains("disobeying"))
            {
                c.offences.Add("disobeying");
                c.cents.Add(life.OffenceCents("disobeying"));
            }
            Hunt(c, now);
            life.Tell(p.client, "You are running from the police! Stop, or get out of their sight.");
            life.TownRadio("Somebody runs from the police, " + LifeWorld.PlaceName(c.lastPlace) + Describe(c.client) + ".");
        }

        private void Talk(TownCase c, LifePlayer p, Vector3 at, double now)
        {
            Effort(c, 0.5f, 8f);
            if (Flat(at, c.stoppedAt) > 14f * 14f)
            {
                Runs(c, p, now);
                return;
            }
            if (c.officers.Count == 0)
            {
                TownAgent car = Arrived(c, at, 16f);
                TownAgent made = car != null ? StepOut(car, TownKind.Officer) : null;
                if (made != null)
                {
                    c.officers.Add(made);
                }
                else if (now - c.stepSince > 60d)
                {
                    // Nobody can come: the letter does.
                    Fines(c, p);
                    Close(c);
                }
                return;
            }
            TownAgent o = c.officers[0];
            Vector3 beside = Beside(at, o.now.at);
            o.walk.goal = beside;
            o.walk.hurry = Flat(o.now.at, at) > 100f ? 3.4f : 1.9f;
            o.walk.faceYaw = Yaw(at - o.now.at);
            bool near = Flat(o.now.at, at) < 3.2f * 3.2f;
            if (near && c.talksSince == 0d)
            {
                c.talksSince = now;
                o.Emote(Emotes.Point);
                life.Tell(p.client, "Officer: \"Good day. Do you know why I stopped you?\"");
            }
            if (c.talksSince > 0d && now - c.talksSince > 4.5d || now - c.stepSince > 70d)
            {
                if (c.serious && !Priority(c, at, now))
                {
                    Arrest(c, p);
                    return;
                }
                o.Emote(Emotes.Nod);
                Fines(c, p);
                Close(c);
            }
        }

        /// <summary>Where an officer stands to talk to somebody in a car or on foot.</summary>
        private Vector3 Beside(Vector3 at, Vector3 from)
        {
            for (int i = 0; i < movers.Count; i++)
            {
                if (Flat(movers[i].at, at) < 0.5f && movers[i].car != null)
                {
                    return at + Quaternion.Euler(0f, movers[i].yaw, 0f) * new Vector3(-movers[i].halfWidth - 0.65f, 0f, 0.3f);
                }
            }
            Vector3 way = from - at;
            way.y = 0f;
            return at + (way.sqrMagnitude > 0.01f ? way.normalized : Vector3.forward) * 1.5f;
        }

        private static TownAgent Arrived(TownCase c, Vector3 at, float metres)
        {
            for (int i = 0; i < c.units.Count; i++)
            {
                if (c.units[i].drive != null && c.units[i].now.speed < 1.2f && Flat(c.units[i].now.at, at) < metres * metres)
                {
                    return c.units[i];
                }
            }
            return null;
        }

        private static void Effort(TownCase c, float effort, float keep)
        {
            for (int i = 0; i < c.units.Count; i++)
            {
                if (c.units[i].chase != null)
                {
                    c.units[i].chase.effort = effort;
                    c.units[i].chase.keep = keep;
                }
            }
        }

        private void Chase(TownCase c, LifePlayer p, Vector3 at, float speed, bool drives, float dt, double now)
        {
            bool slow = speed < 1.5f;
            SearchStep(c, p, now);
            Effort(c, c.searching ? 0.7f : 1f, slow ? 4.5f : 3f);
            // An officer on foot has nothing to follow with: a car is called at once.
            bool onFoot = c.units.Count == 0 && now - c.stepSince > 2d;
            if ((now > c.backupAt || onFoot) && c.units.Count < MostUnits)
            {
                c.backupAt = now + (c.serious ? 8d : 15d);
                AddUnit(c, TakeUnit(c.lastPlace));
            }
            if (now - c.seenAt > EscapeSeconds(c))
            {
                life.Tell(p.client, "The police lost you.");
                if (c.serious)
                {
                    Search(c.owner, c.offences[0], now);
                }
                Of(c.owner).quietUntil = now + 30d;
                Close(c);
                return;
            }
            // On foot, or the car stands still: officers get out and run.
            if (!c.searching && (!drives || slow))
            {
                TownAgent car = c.officers.Count < 2 ? Arrived(c, at, 15f) : null;
                TownAgent made = car != null && c.officers.Count < c.units.Count ? StepOut(car, TownKind.Officer) : null;
                if (made != null)
                {
                    c.officers.Add(made);
                }
            }
            if (drives && !slow)
            {
                BackIn(c, at);
            }
            bool grabs = false;
            for (int i = 0; i < c.officers.Count; i++)
            {
                TownAgent o = c.officers[i];
                bool sees = now - c.seenAt < 1d;
                o.walk.goal = drives ? Beside(at, o.now.at) : sees ? at : c.lastPlace;
                o.walk.hurry = Mathf.Min(RunSpeed, 2.5f + Mathf.Sqrt(Flat(o.now.at, at)));
                o.walk.faceYaw = Yaw(at - o.now.at);
                o.now.pose = p.handsUp && Flat(o.now.at, at) < 64f ? TownPose.Aim : TownPose.Free;
                float reach = drives ? 3.4f : GrabMetres;
                grabs |= Flat(o.now.at, at) < reach * reach && (!drives || slow);
            }
            grabs |= p.handsUp && slow && c.officers.Count > 0 && Flat(c.officers[0].now.at, at) < 49f;
            c.caught = grabs ? c.caught + dt : Mathf.Max(0f, c.caught - dt);
            if (c.caught > (drives ? 1.6f : 0.7f) && !Priority(c, at, now))
            {
                Arrest(c, p);
            }
        }

        /// <summary>A player officer is on it: for a while, or as long as they are really there, the arrest is theirs.</summary>
        private bool Priority(TownCase c, Vector3 at, double now)
        {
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
            }
            life.GetOff(c.client);
            Eyed e = Of(c.owner);
            e.searchedUntil = 0d;
            e.hitKmh = 0f;
            e.quietUntil = Clock() + 60d;
            Close(c);
            life.TownArrest(p, c.offences, reason, Mathf.Min(minutes, Rules.arrest_most_minutes), Name);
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
                TownAgent home = i < c.units.Count ? c.units[i] : null;
                if (home != null && !home.gone)
                {
                    o.walk.state = WalkState.Orders;
                    o.walk.goal = DoorOf(home);
                    o.walk.hurry = 2.2f;
                    returning.Add(new Return { officer = o, car = home, until = Clock() + 25d });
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
                    u.chase.returns = i >= c.officers.Count;
                }
            }
        }

        private struct Return
        {
            public TownAgent officer;
            public TownAgent car;
            public double until;
        }

        private readonly List<Return> returning = new List<Return>();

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
                }
                else if (!r.officer.gone)
                {
                    r.officer.busy = false;
                    Leave(r.officer, r.officer.walk);
                }
                if (r.car.chase != null && r.car.chase.work == null)
                {
                    r.car.chase.returns = true;
                }
                returning.RemoveAt(i);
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
