using System.Collections.Generic;
using CityGame.Characters.Animation;
using CityGame.Life;
using CityGame.Vehicles;
using UnityEngine;

namespace CityGame.Town
{
    /// <summary>Accidents: people who are hit lie down (never blood), somebody calls, an ambulance comes and a medic helps them up.</summary>
    public sealed partial class TownWorld
    {
        private const float HurtKmh = 10f;
        private const double GivesUpAfter = 150d;
        private const float HelpMetres = 17f;

        private sealed class Casualty
        {
            public TownAgent victim;
            public TownAgent ambulance;
            public TownAgent medic;
            public Vector3 at;
            public double since;
            public double helpedAt;
            public double nextTry;
            public bool walks;
            /// <summary>Since when the ambulance stands in a queue.</summary>
            public double queuesSince;
        }

        private readonly List<Casualty> casualties = new List<Casualty>();

        public int Casualties => casualties.Count;

        private void Accidents(float dt, double now)
        {
            Guns(dt, now);
            for (int i = 0; i < movers.Count; i++)
            {
                TownMover m = movers[i];
                // A bus of the computer brakes for people: it has no driver to blame.
                if (m.speed < 1.2f || m.bus && life.Player(m.driver) == null)
                {
                    continue;
                }
                for (int k = 0; k < agents.Count; k++)
                {
                    TownAgent a = agents[k];
                    float near = a.drive != null && a.drive.tow != null ? 20f : 9f;
                    if (a.gone || Mathf.Abs(a.now.at.x - m.at.x) > near || Mathf.Abs(a.now.at.z - m.at.z) > near || Mathf.Abs(a.now.at.y - m.at.y) > 1.7f)
                    {
                        continue;
                    }
                    if (a.look.IsPerson)
                    {
                        if (a.walk.state != WalkState.Down && a.now.pose != TownPose.Sit && Covers(m.at, m.yaw, m.halfWidth + 0.27f, m.halfLength + 0.2f, a.now.at))
                        {
                            HitPerson(a, m, now);
                        }
                    }
                    else if (a.drive != null && a.chase == null && now > a.drive.standsUntil && a.now.pose != TownPose.Down)
                    {
                        Bump(a, m, now);
                    }
                }
            }
            for (int i = casualties.Count - 1; i >= 0; i--)
            {
                if (Rescue(casualties[i], now))
                {
                    casualties.RemoveAt(i);
                }
            }
        }

        private void HitPerson(TownAgent a, in TownMover m, double now)
        {
            float kmh = m.speed * 3.6f;
            WalkBrain b = a.walk;
            if (kmh < HurtKmh || a.look.kind != TownKind.Person)
            {
                // A nudge: out of the way and an angry look.
                Vector3 side = Quaternion.Euler(0f, m.yaw, 0f) * Vector3.right;
                float which = Vector3.Dot(a.now.at - m.at, side) >= 0f ? 1f : -1f;
                Vector3 to = a.now.at + side * (which * 0.35f);
                if (TownWalks.Stands(new Vector2(to.x, to.z), false, out _))
                {
                    a.now.at = new Vector3(to.x, a.now.at.y, to.z);
                }
                if (now > b.nextEmote)
                {
                    b.nextEmote = now + 4d;
                    a.Emote(Emotes.ShakeHead);
                }
                return;
            }
            Fall(a, m.velocity * 0.45f, now);
            Blame(m, a.now.at, kmh);
        }

        /// <summary>Down on the ground, and help is on its way.</summary>
        private void Fall(TownAgent a, Vector3 slide, double now)
        {
            if (a.walk != null)
            {
                Leave(a, a.walk);
                a.walk.state = WalkState.Down;
                a.walk.slide = Vector3.ClampMagnitude(slide, 5.5f);
                a.walk.incident = null;
                a.walk.until = now;
            }
            a.now.pose = TownPose.Down;
            a.busy = true;
            casualties.Add(new Casualty { victim = a, since = now, at = a.now.at, nextTry = now + 3d });
        }

        private void LieDown(TownAgent a, WalkBrain b, float dt, double now)
        {
            a.now.pose = TownPose.Down;
            if (b.slide.sqrMagnitude > 0.01f)
            {
                Vector3 next = a.now.at + b.slide * dt;
                bool room = TownWalks.Stands(new Vector2(next.x, next.z), false, out _);
                a.now.at = room ? new Vector3(next.x, a.now.at.y, next.z) : a.now.at;
                b.slide = room ? Vector3.MoveTowards(b.slide, Vector3.zero, 7f * dt) : Vector3.zero;
            }
            Floor(a, b, dt);
        }

        /// <summary>The crime log, the witnesses and a word to the driver. A bus of the computer has nobody to blame.</summary>
        private void Blame(in TownMover m, Vector3 at, float kmh)
        {
            LifePlayer driver = life.Player(m.driver);
            if (driver == null)
            {
                return;
            }
            life.Tell(m.driver, "You hit somebody! Stop, stay here and wait for the ambulance and the police.");
            VehicleEntry car = m.car != null && VehicleService.Exists ? VehicleService.Current.Find(m.car) : null;
            NoteHit(driver.owner, kmh);
            life.TownCrime("hit_person", at, driver.owner, (car != null ? car.saved.plate + ", " : string.Empty) + Mathf.RoundToInt(kmh) + " km/h");
        }

        /// <summary>Somebody drives into a car or a bike of the town: it stops, with its hazard lights on.</summary>
        private void Bump(TownAgent a, in TownMover m, double now)
        {
            DriveBrain b = a.drive;
            float hard = (m.velocity - a.Forward * b.speed).magnitude;
            if (hard < 2.2f || !Touch(a.now.at, a.now.yaw, b.length * 0.5f - 0.5f, b.width * 0.5f, m) && (b.tow == null || !Touch(b.tow.at, b.tow.yaw, b.tow.HalfLength - 0.5f, b.tow.HalfWidth, m)))
            {
                return;
            }
            b.speed = 0f;
            b.standsUntil = now + (hard > 5f ? 14d : 5d);
            b.hornAt = now + 0.8d;
            if (b.bike && m.speed * 3.6f >= HurtKmh)
            {
                Fall(a, Vector3.zero, now);
                b.standsUntil = now + GivesUpAfter;
                Blame(m, a.now.at, m.speed * 3.6f);
                return;
            }
            LifePlayer driver = life.Player(m.driver);
            if (driver != null && m.speed > 5f && hard > 5f)
            {
                PoliceSee(new TownIncident { kind = "crash", at = a.now.at, time = now, actor = driver.owner, client = m.driver });
            }
        }

        /// <summary>Two long shapes touch: three points on one against the box of the other.</summary>
        private static bool Touch(Vector3 at, float yaw, float along, float halfWidth, in TownMover m)
        {
            Vector3 way = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            for (int i = -1; i <= 1; i++)
            {
                if (Covers(m.at, m.yaw, m.halfWidth + halfWidth + 0.25f, m.halfLength + 0.65f, at + way * (along * i)))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>A baton, a taser or a bullet of a player: who of the town is in the line? Null when nobody.</summary>
        public TownAgent AimedAt(ulong client, float range)
        {
            for (int i = 0; i < watchers.Count; i++)
            {
                TownWatcher w = watchers[i];
                if (w.client != client)
                {
                    continue;
                }
                Vector3 eye = w.at + Vector3.up * w.eye;
                Vector3 way = Quaternion.Euler(w.pitch, w.yaw, 0f) * Vector3.forward;
                float nearest = Physics.Raycast(eye, way, out RaycastHit hit, range, VehiclePhysicsWorld.Mask, QueryTriggerInteraction.Ignore) ? hit.distance : range;
                TownAgent best = null;
                for (int k = 0; k < agents.Count; k++)
                {
                    TownAgent a = agents[k];
                    float t = a.look.IsPerson && a.walk.state != WalkState.Down && a.walk.state != WalkState.Bed ? LifeAim.Along(eye, way, a.now.at, nearest) : -1f;
                    if (t >= 0f)
                    {
                        nearest = t;
                        best = a;
                    }
                }
                return best;
            }
            return null;
        }

        /// <summary>
        /// Something a player did to somebody of the town. A few punches only make them run; anything harder knocks them down, and a weapon can be the end of
        /// them. An officer of the town stays on their feet, but does remember it.
        /// </summary>
        public void Struck(TownAgent a, LifePlayer by, string cause, float damage, bool fist)
        {
            if (a.look.kind != TownKind.Person)
            {
                // Officers stay on their feet, unless somebody goes on with a weapon.
                a.punches += fist ? 0 : cause == CityGame.Crime.Weapons.ShotCause ? 2 : 1;
                if (a.look.kind == TownKind.Officer && a.punches >= OfficerFalls)
                {
                    a.punches = 0;
                    a.robbed = false;
                    Fall(a, Vector3.zero, Clock());
                    if (random.NextDouble() * 100d < damage * 0.5f)
                    {
                        life.Crime.Killed(by, a.now.at, 0, "an officer, " + cause);
                        return;
                    }
                }
                else
                {
                    a.Emote(Emotes.ShakeHead);
                }
                life.TownCrime("assault", a.now.at, by.owner, cause);
                return;
            }
            if (fist && ++a.punches < PunchesToFall)
            {
                if (a.punches == 1)
                {
                    life.TownCrime("assault", a.now.at, by.owner, cause);
                }
                if (a.walk.state != WalkState.Flee)
                {
                    Leave(a, a.walk);
                    a.walk.state = WalkState.Flee;
                }
                a.walk.danger = life.Where(by.client) ?? a.now.at;
                a.walk.until = Clock() + 8d;
                return;
            }
            a.punches = 0;
            Fall(a, Vector3.zero, Clock());
            if (!fist && random.NextDouble() * 100d < damage)
            {
                life.Crime.Killed(by, a.now.at, 0, cause);
            }
            else
            {
                life.TownCrime("assault", a.now.at, by.owner, cause);
            }
        }

        private const int PunchesToFall = 7;
        private const int OfficerFalls = 4;

        /// <summary>An officer of the town who lies on the ground here and still has a gun, or null.</summary>
        public TownAgent OfficerDown(Vector3 at, float metres)
        {
            for (int i = 0; i < agents.Count; i++)
            {
                TownAgent a = agents[i];
                if (a.look.kind == TownKind.Officer && !a.gone && !a.robbed && a.walk != null && a.walk.state == WalkState.Down && Flat(a.now.at, at) < metres * metres)
                {
                    return a;
                }
            }
            return null;
        }

        /// <summary>Somebody of the town whose body is at this point, or null.</summary>
        public TownAgent PersonAt(Vector3 at, float metres)
        {
            for (int i = 0; i < agents.Count; i++)
            {
                TownAgent a = agents[i];
                if (a.look.IsPerson && a.walk != null && a.walk.state != WalkState.Down && a.walk.state != WalkState.Bed && at.y > a.now.at.y && at.y < a.now.at.y + 1.9f && Flat(a.now.at, at) < metres * metres)
                {
                    return a;
                }
            }
            return null;
        }

        // ---------------------------------------------------------------- help

        /// <summary>One step of a rescue. True when it is over.</summary>
        private bool Rescue(Casualty c, double now)
        {
            TownAgent v = c.victim;
            if (v.gone)
            {
                Dismiss(c);
                return true;
            }
            if (now - c.since > GivesUpAfter)
            {
                GetUp(v);
                Dismiss(c);
                return true;
            }
            if (c.ambulance == null || c.ambulance.gone)
            {
                if (now > c.nextTry)
                {
                    c.nextTry = now + 1.5d;
                    c.ambulance = Appear(TownKind.Ambulance, v.now.at, 90f, 260f);
                    if (c.ambulance != null)
                    {
                        SendTo(c.ambulance, v.now.at, true);
                    }
                }
                return false;
            }
            DriveBrain b = c.ambulance.drive;
            if (c.medic == null || c.medic.gone)
            {
                float far = Flat(c.ambulance.now.at, v.now.at);
                c.queuesSince = b.speed > 1f || c.queuesSince == 0d ? now : c.queuesSince;
                bool queues = now - c.queuesSince > 5d && far < 60f * 60f;
                bool close = far < HelpMetres * HelpMetres && b.speed < 1f || queues;
                if (b.arrived || close)
                {
                    b.arrived = true;
                    c.medic = StepOut(c.ambulance, TownKind.Medic);
                }
                return false;
            }
            WalkBrain m = c.medic.walk;
            if (c.walks)
            {
                Vector3 door = DoorOf(c.ambulance);
                m.goal = door;
                bool medicIn = Flat(c.medic.now.at, door) < 0.6f;
                bool victimIn = v.walk == null || Flat(v.now.at, door) < 0.8f;
                if (victimIn && medicIn || now - c.helpedAt > 30d)
                {
                    if (v.walk != null)
                    {
                        Remove(v);
                    }
                    Dismiss(c);
                    return true;
                }
                return false;
            }
            Vector3 beside = v.now.at + (c.ambulance.now.at - v.now.at).normalized * 0.75f;
            m.goal = beside;
            m.faceYaw = Yaw(v.now.at - c.medic.now.at);
            if (m.there && c.helpedAt == 0d)
            {
                c.helpedAt = now;
            }
            c.medic.now.pose = m.there ? TownPose.Kneel : TownPose.Free;
            if (c.helpedAt > 0d && now - c.helpedAt > Rules.ambulance_seconds)
            {
                c.helpedAt = now;
                c.walks = true;
                c.medic.now.pose = TownPose.Free;
                m.hurry = 1.5f;
                v.now.pose = TownPose.Free;
                if (v.walk != null)
                {
                    v.walk.state = WalkState.Orders;
                    v.walk.goal = DoorOf(c.ambulance);
                    v.walk.hurry = 1.1f;
                }
                else
                {
                    GetUp(v);
                }
            }
            return false;
        }

        private void GetUp(TownAgent v)
        {
            v.busy = false;
            v.now.pose = TownPose.Free;
            if (v.walk != null)
            {
                Leave(v, v.walk);
                v.walk.pace = 0.9f;
            }
            else if (v.drive != null)
            {
                v.drive.standsUntil = 0d;
            }
        }

        private void Dismiss(Casualty c)
        {
            if (c.medic != null)
            {
                Remove(c.medic);
            }
            if (c.ambulance != null && !c.ambulance.gone)
            {
                Wander(c.ambulance);
            }
        }

        /// <summary>The place beside the front seat of a vehicle, on the pavement side.</summary>
        private static Vector3 DoorOf(TownAgent car)
        {
            Quaternion turn = Quaternion.Euler(0f, car.now.yaw, 0f);
            return car.now.at + turn * new Vector3(car.drive.width * 0.5f + 0.45f, 0f, car.drive.wheelbase * 0.3f);
        }

        /// <summary>Somebody gets out: they appear at the door of the vehicle, the only place where people may be seen to appear.</summary>
        private TownAgent StepOut(TownAgent car, TownKind kind)
        {
            Vector3 door = DoorOf(car);
            if (!TownWalks.Stands(new Vector2(door.x, door.z), false, out Vector3 spot))
            {
                spot = door - Quaternion.Euler(0f, car.now.yaw, 0f) * Vector3.right * (car.drive.width + 0.9f);
            }
            TownAgent a = AddPerson(kind, spot, -1);
            if (a != null)
            {
                a.look.variant = kind == TownKind.Officer && IsArmy(car.look) ? Characters.Body.CharacterMeshBuilder.Soldier : a.look.variant;
                a.now.yaw = car.now.yaw + 90f;
                a.walk.state = WalkState.Orders;
                a.walk.goal = spot;
                a.walk.hurry = kind == TownKind.Medic ? 2.6f : 2.2f;
                a.busy = true;
            }
            return a;
        }

        /// <summary>For the self-tests: somebody of this kind at the place on the pavement nearest to a point.</summary>
        public TownAgent PutAt(TownKind kind, Vector3 near)
        {
            Prepare();
            if (kind > TownKind.Medic)
            {
                int lane = roads.Nearest(new Vector2(near.x, near.z), out float s, out _);
                return AddVehicle(kind, roads, lane, s);
            }
            int place = walks.Nearest(near, 60f);
            return place >= 0 ? AddPerson(kind, walks.places[place], place) : null;
        }

        /// <summary>A vehicle on a lane at some distance, where nobody sees it come. Null when there is no such place now.</summary>
        private TownAgent Appear(TownKind kind, Vector3 near, float from, float to, int model = -1)
        {
            for (int tries = 0; tries < 60; tries++)
            {
                int lane = roads.all[random.Next(roads.all.Count)];
                float s = Rand(0.2f, 0.9f) * roads.lanes[lane].length;
                Vector2 p = roads.lanes[lane].At(s);
                Vector3 at = new Vector3(p.x, 0f, p.y);
                float far = Flat(at, near);
                if (far > from * from && far < to * to && (kind != TownKind.PoliceCar || PoliceMayAppear(at)) && Hidden(at, false) && !Crowded(at, 10f))
                {
                    TownAgent a = AddVehicle(kind, roads, lane, s, model);
                    if (a != null)
                    {
                        a.busy = true;
                    }
                    return a;
                }
            }
            return null;
        }
    }
}
