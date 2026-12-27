using CityGame.Life;
using CityGame.Vehicles;
using UnityEngine;

namespace CityGame.Town
{
    /// <summary>
    /// How much police comes and how it follows somebody: cars arrive one after another, officers jump out when somebody is on foot or stands still, and run
    /// back to their car when they drive off. The driver always stays in, so a car can follow at once.
    /// </summary>
    public sealed partial class TownWorld
    {
        private const float JoinMetres = 90f;
        private const float OutMetres = 20f;
        private const float BoardMetres = 40f;
        /// <summary>A car that is this far behind and that nobody sees is replaced by one that is closer.</summary>
        private const float FarBehind = 260f;

        /// <summary>Police never appears near a player or where one could see it.</summary>
        private bool PoliceMayAppear(Vector3 at)
        {
            for (int i = 0; i < watchers.Count; i++)
            {
                if (watchers[i].fresh)
                {
                    return false;
                }
            }
            return NearestWatcher(at) > Rules.police_appear_metres;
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
            return best ?? Appear(TownKind.PoliceCar, near, Rules.police_appear_metres, 260f);
        }

        private void AddUnit(TownCase c, TownAgent unit)
        {
            if (unit != null && !c.units.Contains(unit))
            {
                c.units.Add(unit);
                StartChase(unit, c);
            }
        }

        /// <summary>Sends as many cars as this is worth, and swaps those that lost touch.</summary>
        private void Dispatch(TownCase c, double now)
        {
            for (int i = c.units.Count - 1; i >= 0; i--)
            {
                TownAgent u = c.units[i];
                bool lost = u.chase != null && u.chase.crew == ChaseBrain.Crew && now - c.since > 15d && Flat(u.now.at, c.lastPlace) > FarBehind * FarBehind;
                if (lost && Hidden(u))
                {
                    Remove(u);
                    c.units.RemoveAt(i);
                    c.backupAt = System.Math.Min(c.backupAt, now);
                }
            }
            int wanted = c.step == CaseStep.Chase ? PoliceForce.Cars(c.level, c.ran, Rules.chase_cars_most) : Mathf.Min(PoliceForce.First(c.level), Rules.chase_cars_most);
            if (c.units.Count >= wanted || now < c.backupAt || Rules.police_percent == 0)
            {
                return;
            }
            int all = 0;
            for (int i = 0; i < open.Count; i++)
            {
                all += open[i].units.Count;
            }
            TownAgent unit = all < Rules.chase_cars_total ? TakeUnit(c.lastPlace) : null;
            c.backupAt = now + (unit == null ? 0.5d : c.units.Count + 1 < PoliceForce.First(c.level) ? 0.3d : 4d);
            AddUnit(c, unit);
        }

        /// <summary>Officers on their round who are close come along.</summary>
        private void Join(TownCase c, double now)
        {
            if (now < c.joinAt)
            {
                return;
            }
            c.joinAt = now + 1.5d;
            for (int i = 0; i < agents.Count && c.officers.Count < PoliceForce.OnFoot(c.level); i++)
            {
                TownAgent a = agents[i];
                if (a.look.kind == TownKind.Officer && !a.busy && !a.gone && a.walk.state != WalkState.Down && Flat(a.now.at, c.lastPlace) < JoinMetres * JoinMetres)
                {
                    Enlist(c, a);
                }
            }
        }

        private static void Enlist(TownCase c, TownAgent officer)
        {
            officer.busy = true;
            officer.boards = false;
            officer.walk.state = WalkState.Orders;
            officer.walk.goal = officer.now.at;
            officer.walk.route = new FootRoute();
            c.officers.Add(officer);
        }

        /// <summary>Cars that are close stop for a moment and let somebody out, one at a time.</summary>
        private void LetOut(TownCase c, Vector3 at, double now)
        {
            for (int i = 0; i < c.units.Count && c.officers.Count < PoliceForce.OnFoot(c.level); i++)
            {
                TownAgent car = c.units[i];
                ChaseBrain b = car.chase;
                if (b == null || b.blocks || b.crew <= 0 || now < b.outAt || Flat(car.now.at, at) > OutMetres * OutMetres)
                {
                    continue;
                }
                b.waitsUntil = now + 0.6d;
                if (car.now.speed > 1.2f)
                {
                    continue;
                }
                TownAgent made = StepOut(car, TownKind.Officer);
                if (made != null)
                {
                    b.crew--;
                    b.outAt = now + 0.5d;
                    made.home = car;
                    Enlist(c, made);
                }
            }
        }

        private void Chase(TownCase c, LifePlayer p, Vector3 at, float speed, bool drives, float dt, double now)
        {
            bool slow = speed < 1.5f;
            SearchStep(c, p, now);
            Effort(c, c.searching ? 0.7f : 1f, drives && !slow ? 3f : drives ? 4.5f : 6f);
            if (now - c.seenAt > EscapeSeconds(c))
            {
                life.Tell(p.client, "The police lost you.");
                if (c.serious)
                {
                    Search(c.owner, c.offences[0], c.level, now, c);
                }
                Of(c.owner).quietUntil = now + 30d;
                Close(c);
                return;
            }
            if (!c.searching && (!drives || slow))
            {
                Join(c, now);
                LetOut(c, at, now);
            }
            Dogs(c, at, drives, dt, now);
            Blocks(c, at, drives, now);
            Helicopter(c, now);
            bool grabs = false;
            int close = 0;
            bool sees = now - c.seenAt < 1d;
            for (int i = c.officers.Count - 1; i >= 0; i--)
            {
                TownAgent o = c.officers[i];
                float far = Flat(o.now.at, at);
                if (!o.boards && (drives && !slow || far > 45f * 45f && CarFor(c, o) != null))
                {
                    o.boards = true;
                    o.boardsSince = now;
                    o.now.pose = TownPose.Free;
                }
                else if (o.boards && (!drives || slow) && sees && far < 22f * 22f)
                {
                    o.boards = false;
                }
                if (o.boards)
                {
                    if (Boards(c, o, at, now))
                    {
                        c.officers.RemoveAt(i);
                    }
                    continue;
                }
                o.walk.goal = drives ? Around(at, o.now.at, i) : sees ? at : c.lastPlace;
                o.walk.hurry = Mathf.Min(RunSpeed, 2.5f + Mathf.Sqrt(far));
                o.walk.faceYaw = Yaw(at - o.now.at);
                o.now.pose = (p.handsUp || c.door > 0) && far < 64f ? TownPose.Aim : TownPose.Free;
                float reach = drives ? 3.6f : GrabMetres;
                bool here = far < reach * reach && Mathf.Abs(o.now.at.y - at.y) < 2.2f && (!drives || slow);
                grabs |= here;
                close += far < 49f ? 1 : 0;
            }
            if (drives && slow && Drives(c.client))
            {
                bool held = PullOut(c, p, grabs, now);
                c.caught = held ? c.caught + dt : Mathf.Max(0f, c.caught - dt);
                if (held && !Priority(c, at, now))
                {
                    Arrest(c, p);
                }
                return;
            }
            c.door = 0;
            grabs |= p.handsUp && slow && close > 0;
            c.caught = grabs ? c.caught + dt : Mathf.Max(0f, c.caught - dt);
            if (c.caught > (drives ? 1.6f : 0.7f) && !Priority(c, at, now))
            {
                Arrest(c, p);
            }
        }

        /// <summary>The first two at the front doors, the others behind them.</summary>
        private Vector3 Around(Vector3 at, Vector3 from, int number)
        {
            for (int i = 0; i < movers.Count; i++)
            {
                TownMover m = movers[i];
                if (Flat(m.at, at) < 0.5f && m.car != null)
                {
                    float side = number % 2 == 0 ? -1f : 1f;
                    return at + Quaternion.Euler(0f, m.yaw, 0f) * new Vector3(side * (m.halfWidth + 0.7f), 0f, 0.3f - number / 2 * 1.3f);
                }
            }
            return Beside(at, from);
        }

        /// <summary>The car an officer can run back to: their own, else the nearest one.</summary>
        private static TownAgent CarFor(TownCase c, TownAgent o)
        {
            if (o.home != null && !o.home.gone && o.home.chase != null && c.units.Contains(o.home) && Flat(o.home.now.at, o.now.at) < BoardMetres * BoardMetres)
            {
                return o.home;
            }
            TownAgent best = null;
            float least = BoardMetres * BoardMetres;
            for (int i = 0; i < c.units.Count; i++)
            {
                float far = c.units[i].chase != null && !c.units[i].chase.blocks ? Flat(c.units[i].now.at, o.now.at) : float.MaxValue;
                if (far < least)
                {
                    least = far;
                    best = c.units[i];
                }
            }
            return best;
        }

        /// <summary>One step back to a car. True when they are in, or when there is no car to go to: then they go back to their round.</summary>
        private bool Boards(TownCase c, TownAgent o, Vector3 at, double now)
        {
            TownAgent car = CarFor(c, o);
            if (car == null || now - o.boardsSince > 9d)
            {
                // The cars are gone: on foot they are of no use any more.
                o.boards = false;
                o.busy = false;
                o.walk.route = null;
                Leave(o, o.walk);
                return true;
            }
            o.home = car;
            o.walk.goal = DoorOf(car);
            o.walk.hurry = RunSpeed;
            float far = Flat(o.now.at, o.walk.goal);
            ChaseBrain b = car.chase;
            if (far < 1.7f * 1.7f)
            {
                Remove(o);
                b.crew++;
                return true;
            }
            // The car waits for whoever is nearly there, but the one that is closest behind somebody does not wait for long.
            if (now > b.waitsUntil + 2d)
            {
                b.outAt = now;
            }
            bool first = true;
            for (int i = 0; i < c.units.Count; i++)
            {
                first &= c.units[i] == car || Flat(c.units[i].now.at, at) >= Flat(car.now.at, at);
            }
            if (far < 25f * 25f && now - b.outAt < (first ? 1.5d : 4.5d))
            {
                b.waitsUntil = now + 0.2d;
            }
            return false;
        }

        // ---------------------------------------------------------------- a car that stands still

        /// <summary>
        /// Out of the car: first they say so. Whoever does not put their hands up is pulled out, through the door or, when it is locked, after they smashed
        /// the window. Driving off in between still works. True when the driver is out.
        /// </summary>
        private bool PullOut(TownCase c, LifePlayer p, bool grabs, double now)
        {
            if (!grabs)
            {
                c.door = 0;
                return false;
            }
            if (c.door == 0)
            {
                c.door = 1;
                c.doorAt = now;
                life.Tell(p.client, "Police: \"Turn off the engine and put your hands up!\"");
                return false;
            }
            double since = now - c.doorAt;
            if (p.handsUp)
            {
                return since > 1d;
            }
            if (c.door == 1 && since > 2.5d)
            {
                c.door = 2;
                c.doorAt = now;
                if (VehicleService.Current.SeatOf(c.client, out VehicleEntry car) == 0 && car.saved.locked && VehicleService.Current.SmashWindow(car, VehicleParts.WindowFrontLeft))
                {
                    life.Tell(p.client, "They smash your window!");
                }
                else
                {
                    life.Tell(p.client, "They open your door!");
                }
                return false;
            }
            return c.door == 2 && since > 1.8d;
        }
    }
}
