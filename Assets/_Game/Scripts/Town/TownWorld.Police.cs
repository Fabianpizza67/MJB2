using System.Collections.Generic;
using CityGame.Characters.Animation;
using CityGame.Life;
using CityGame.Vehicles;
using CityGame.World;
using CityGame.World.Roads;
using UnityEngine;

namespace CityGame.Town
{
    /// <summary>
    /// The police of the town. They act on what one of them really sees, and on calls of witnesses for something serious. This file: patrols, eyes and
    /// deciding what to do. TownWorld.Cases.cs: stopping, fining, chasing and arresting. TownWorld.Chase.cs: how they drive.
    /// </summary>
    public sealed partial class TownWorld
    {
        private const float CarEyes = 75f;
        private const float FootEyes = 40f;
        private const float EyeSeconds = 0.2f;
        private const float WarnSeconds = 60f;

        /// <summary>What was noticed about one driver so far.</summary>
        private sealed class Eyed
        {
            public float fast;
            public float topKmh;
            public int limit;
            public float wrong;
            public float dark;
            public double warnedAt = -1000d;
            public double quietUntil;
            public double cargoUntil;
            public float hitKmh;
            public double searchedUntil;
            public string searchedFor;
            public int searchedLevel;
            public long searchedCar;
            public int searchedClothes;
        }

        private readonly Dictionary<long, Eyed> eyed = new Dictionary<long, Eyed>();
        private readonly Dictionary<ulong, TownCase> cases = new Dictionary<ulong, TownCase>();
        private readonly List<TownCase> open = new List<TownCase>();
        private float eyesIn;
        private float patrolIn;

        public int OpenCases => open.Count;

        private Eyed Of(long owner)
        {
            if (!eyed.TryGetValue(owner, out Eyed e))
            {
                eyed[owner] = e = new Eyed();
            }
            return e;
        }

        private void NoteHit(long owner, float kmh)
        {
            Of(owner).hitKmh = Mathf.Max(Of(owner).hitKmh, kmh);
        }

        private int WantedPatrols()
        {
            return Rules.police_percent == 0 ? 0 : Mathf.Max(1, Mathf.RoundToInt(Mathf.Clamp(1f + watchers.Count / 6f, 1f, 4f) * Rules.police_percent / 100f));
        }

        private bool PatrolWanted()
        {
            int n = 0;
            for (int i = 0; i < agents.Count; i++)
            {
                n += agents[i].look.kind == TownKind.PoliceCar && !agents[i].busy ? 1 : 0;
            }
            return n < WantedPatrols();
        }

        private void Police(float dt, double now)
        {
            if ((patrolIn -= dt) <= 0f)
            {
                patrolIn = 1f;
                Patrols();
            }
            if ((eyesIn -= dt) <= 0f)
            {
                eyesIn = EyeSeconds;
                WatchTraffic(now);
                WatchPeople(now);
                WatchGuns(now);
                WatchCargo(now);
                WatchParked(now);
            }
            for (int i = open.Count - 1; i >= 0; i--)
            {
                Step(open[i], dt, now);
            }
            Fly(dt, now);
            WatchBlocks(now);
            WatchStrays(now);
            VictimsCall(now);
        }

        /// <summary>Officers on foot, and police cars that came for something and are not needed any more.</summary>
        private void Patrols()
        {
            int officers = 0;
            int cars = 0;
            for (int i = 0; i < agents.Count; i++)
            {
                TownAgent a = agents[i];
                officers += a.look.kind == TownKind.Officer && !a.busy ? 1 : 0;
                cars += a.look.kind == TownKind.PoliceCar && !a.busy ? 1 : 0;
                bool extra = a.look.kind == TownKind.Ambulance || a.look.kind == TownKind.PoliceCar && cars > WantedPatrols() || a.look.kind == TownKind.Officer && officers > WantedPatrols();
                if (extra && !a.busy && Hidden(a))
                {
                    Remove(a);
                }
            }
            if (watchers.Count == 0 || FreeSlot() < 0)
            {
                return;
            }
            TownWatcher w = watchers[random.Next(watchers.Count)];
            if (officers < WantedPatrols())
            {
                int place = HiddenPlace(w, Mathf.Min(Rules.police_appear_metres, PeopleTo - 12f), PeopleTo);
                if (place >= 0 && PoliceMayAppear(walks.places[place]))
                {
                    AddPerson(TownKind.Officer, walks.places[place], place);
                }
            }
            if (cars < WantedPatrols())
            {
                TownAgent car = Appear(TownKind.PoliceCar, w.at, Rules.police_appear_metres, CarsTo);
                if (car != null)
                {
                    car.busy = false;
                }
            }
        }

        // ---------------------------------------------------------------- eyes

        /// <summary>Somebody of the police of the town who sees this place now, or null.</summary>
        private TownAgent Witness(Vector3 at)
        {
            for (int i = 0; i < agents.Count; i++)
            {
                TownAgent a = agents[i];
                if (a.gone || a.look.kind != TownKind.PoliceCar && a.look.kind != TownKind.Officer)
                {
                    continue;
                }
                float metres = a.look.kind == TownKind.PoliceCar ? CarEyes : FootEyes;
                float square = Flat(a.now.at, at);
                if (square > metres * metres)
                {
                    continue;
                }
                // In front and beside them; close by they also hear it, and a car has mirrors.
                bool faces = square < 144f || Vector3.Dot((at - a.now.at).normalized, a.Forward) > (a.look.kind == TownKind.PoliceCar ? -0.2f : 0.1f);
                if (faces && LineOfSight(a.now.at, at))
                {
                    return a;
                }
            }
            return null;
        }

        /// <summary>Somebody the police of the town cannot do anything with now: in a cell, in handcuffs or on the ground.</summary>
        private bool Exempt(LifePlayer p)
        {
            return p == null || p.cuffed || life.IsDetained(p.owner) || life.Collapsed(p.client);
        }

        /// <summary>An officer at work shoots, searches and takes cars because that is the work. Knocking somebody down with a car is not.</summary>
        private static bool Colleague(LifePlayer p, string kind = null)
        {
            return p.duty == Jobs.Police && kind != "hit_person";
        }

        private void WatchTraffic(double now)
        {
            for (int i = 0; i < movers.Count; i++)
            {
                TownMover m = movers[i];
                LifePlayer p = m.car != null ? life.Player(m.driver) : null;
                if (p == null || Exempt(p))
                {
                    continue;
                }
                VehicleEntry car = VehicleService.Exists ? VehicleService.Current.Find(m.car) : null;
                if (car == null || life.Cars.IsTestCar(car))
                {
                    continue;
                }
                Eyed e = Of(p.owner);
                float kmh = m.speed * 3.6f;
                int limit = SpeedZones.City.LimitAt(m.at.x, m.at.z);
                bool run = life.OnSirenRun(p);
                bool fast = !run && limit > 0 && life.SpeedingCents(kmh, limit) > 0;
                e.topKmh = fast ? Mathf.Max(e.fast > 0f ? e.topKmh : 0f, kmh) : e.topKmh;
                e.limit = limit;
                e.fast = fast ? e.fast + EyeSeconds : 0f;
                e.wrong = !run && WrongSide(m) ? e.wrong + EyeSeconds : 0f;
                bool dark = DayNightCycle.Instance != null && DayNightCycle.Instance.LampFactor > 0.6f;
                e.dark = !run && dark && kmh > 10f && (m.car.Lamps & (VehicleLamps.Headlights | VehicleLamps.Auto)) == 0 ? e.dark + EyeSeconds : 0f;
                bool searched = now < e.searchedUntil;
                bool stolen = !Colleague(p) && life.IsStolen(car.saved.id) && car.saved.ownerAccountId != p.owner;
                if (e.fast < 1f && e.wrong < 3.5f && e.dark < 6f && !searched && !stolen || now < e.quietUntil && !searched)
                {
                    continue;
                }
                TownAgent by = Witness(m.at);
                if (by == null)
                {
                    continue;
                }
                if (searched)
                {
                    if (!Remembers(e, p.client, true) && Flat(by.now.at, m.at) > FaceMetres * FaceMetres)
                    {
                        continue;
                    }
                    Notice(p, by, e.searchedFor, 0L, true, now, e.searchedLevel);
                }
                else if (stolen)
                {
                    Notice(p, by, "car_theft", 0L, true, now);
                }
                else if (e.fast >= 1f)
                {
                    Notice(p, by, "speeding", life.SpeedingCents(e.topKmh, limit), false, now);
                }
                else
                {
                    Notice(p, by, e.wrong >= 3.5f ? "wrong_side" : "no_lights", life.OffenceCents(e.wrong >= 3.5f ? "wrong_side" : "no_lights"), false, now);
                }
            }
        }

        /// <summary>On the left of a street while driving along it, not passing something for a moment.</summary>
        private static bool WrongSide(in TownMover m)
        {
            if (m.speed < 5f)
            {
                return false;
            }
            RoadSpot spot = RoadGraph.City.Nearest(new Vector2(m.at.x, m.at.z));
            if (spot.edge < 0 || spot.distance > 4.5f || spot.distance < 1f)
            {
                return false;
            }
            RoadEdge e = RoadGraph.City.edges[spot.edge];
            Vector2 way = (RoadGraph.City.nodes[e.b].At - RoadGraph.City.nodes[e.a].At).normalized;
            Vector2 drives = new Vector2(m.velocity.x, m.velocity.z) / m.speed;
            float along = Vector2.Dot(way, drives);
            Vector2 off = new Vector2(m.at.x, m.at.z) - spot.at;
            float right = off.x * drives.y - off.y * drives.x;
            return Mathf.Abs(along) > 0.9f && right < -1f && spot.t > 0.08f && spot.t < 0.92f;
        }

        /// <summary>Somebody on foot who is looked for: a serious crime, or a fine that was not paid in time.</summary>
        private void WatchPeople(double now)
        {
            for (int i = 0; i < watchers.Count; i++)
            {
                TownWatcher w = watchers[i];
                LifePlayer p = w.rides ? null : life.Player(w.client);
                if (p == null || Exempt(p) || cases.ContainsKey(w.client))
                {
                    continue;
                }
                Eyed e = Of(p.owner);
                bool searched = now < e.searchedUntil;
                if (!searched && (Colleague(p) || !life.IsWanted(p.owner)) || now < e.quietUntil && !searched)
                {
                    continue;
                }
                TownAgent by = Witness(w.at);
                // A face is only known from close by.
                float known = searched && !Remembers(e, p.client, false) ? FaceMetres * 0.6f : 26f;
                if (by != null && Flat(by.now.at, w.at) < known * known)
                {
                    Notice(p, by, searched ? e.searchedFor : "unpaid_fine", 0L, true, now, searched ? e.searchedLevel : 0);
                }
            }
        }

        /// <summary>A car of a player went through red. Called for every one; only what an officer sees counts.</summary>
        public void RedLight(VehicleEntry car, ulong driver)
        {
            LifePlayer p = life.Player(driver);
            if (!ready || p == null || Exempt(p) || life.OnSirenRun(p) || car.net == null || life.Cars.IsTestCar(car))
            {
                return;
            }
            TownAgent by = Witness(car.net.transform.position);
            if (by != null)
            {
                Notice(p, by, "red_light", life.OffenceCents("red_light"), false, Clock());
            }
        }

        // ---------------------------------------------------------------- what they do about it

        /// <summary>The offence of the law system that belongs to a line of the crime log.</summary>
        private static string OffenceOf(string kind)
        {
            switch (kind)
            {
                case "shots":
                case "weapon": return "weapon";
                case "pickpocket": return "pickpocketing";
                case "car_alarm": return "car_theft";
                case "hit_person":
                case "crash": return "reckless";
                default: return kind;
            }
        }

        /// <summary>Something happened: did an officer see it with their own eyes?</summary>
        private void PoliceSee(TownIncident incident)
        {
            LifePlayer p = life.Player(incident.client);
            if (!ready || p == null || Exempt(p) || Colleague(p, incident.kind))
            {
                return;
            }
            TownAgent by = Witness(incident.at);
            if (by == null)
            {
                return;
            }
            incident.reported = true;
            string offence = OffenceOf(incident.kind);
            bool serious = incident.kind != "crash" && incident.kind != "bike_theft" && incident.kind != "hit_person";
            Notice(p, by, offence, life.OffenceCents(offence), serious, Clock(), PoliceForce.Level(incident.kind));
            if (incident.kind == "hit_person" && !cases.ContainsKey(incident.client))
            {
                CallPolice(incident);
            }
        }

        /// <summary>A witness called. A car drives there, and whoever did something serious is looked for.</summary>
        private void CallPolice(TownIncident incident)
        {
            if (Rules.police_percent == 0)
            {
                return;
            }
            LifePlayer p = life.Player(incident.client);
            double now = Clock();
            if (p != null && !Exempt(p) && !Colleague(p, incident.kind) && !life.IsNewHere(p.owner) && incident.kind != "bike_theft" && !cases.ContainsKey(incident.client))
            {
                Vector3? at = life.Where(incident.client);
                string offence = OffenceOf(incident.kind);
                int level = PoliceForce.Level(incident.kind);
                bool stayed = incident.kind == "hit_person" && at.HasValue && Flat(at.Value, incident.at) < 45f * 45f;
                if (OfficerNear(p, incident.at) != null || level < 3 || !at.HasValue)
                {
                    // For a player officer who is close, or not worth a big search: whoever of the police sees them knows it.
                    Search(p.owner, offence, level, now);
                }
                else if (stayed)
                {
                    // Whoever stays only gets a talk, unless they drove like mad.
                    TownCase c = Begin(p, offence, life.OffenceCents(offence), Of(p.owner).hitKmh > 60f, level, now);
                    c.step = CaseStep.Talk;
                    c.stoppedAt = at.Value;
                    return;
                }
                else
                {
                    // They come to where it happened and search from there. They do not know where somebody is now.
                    TownCase c = Begin(p, offence, life.OffenceCents(offence), true, level, now);
                    Hunt(c, now);
                    c.lastPlace = incident.at;
                    c.lastWay = (at.Value - incident.at) * 0.2f;
                    c.seenAt = now - GuessSeconds;
                    life.Tell(p.client, "Somebody called the police about you. They are on their way.");
                    return;
                }
            }
            TownAgent car = TakeUnit(incident.at);
            if (car != null)
            {
                Wander(car);
                SendTo(car, incident.at, true);
                visits.Add(new KeyValuePair<TownAgent, double>(car, now + 90d));
            }
        }

        /// <summary>Cars that go and have a look.</summary>
        private readonly List<KeyValuePair<TownAgent, double>> visits = new List<KeyValuePair<TownAgent, double>>();

        private void Search(long owner, string offence, int level, double now, TownCase c = null)
        {
            Eyed e = Of(owner);
            e.searchedLevel = level;
            e.searchedCar = c != null ? c.carSeen : CarOf(life.ClientOf(owner));
            e.searchedClothes = c != null ? c.clothesSeen : ClothesOf(life.ClientOf(owner));
            e.searchedUntil = now + Rules.search_minutes * 60d;
            e.searchedFor = offence;
        }

        /// <summary>One of them noticed something. Warn, leave it to a player officer, or act.</summary>
        private void Notice(LifePlayer p, TownAgent by, string offence, long cents, bool serious, double now, int level = 0)
        {
            level = level > 0 ? level : PoliceForce.Level(offence);
            Eyed e = Of(p.owner);
            string name = life.OffenceTitle(offence);
            if (cases.TryGetValue(p.client, out TownCase had))
            {
                if (!had.offences.Contains(offence))
                {
                    had.offences.Add(offence);
                    had.cents.Add(cents);
                    had.serious |= serious;
                    had.level = Mathf.Max(had.level, level);
                    if (serious && had.step != CaseStep.Chase)
                    {
                        Hunt(had, now);
                    }
                }
                return;
            }
            if (serious)
            {
                life.EndProtection(p.owner);
            }
            if (life.IsNewHere(p.owner))
            {
                e.searchedUntil = 0d;
                if (now - e.warnedAt > WarnSeconds)
                {
                    e.warnedAt = now;
                    by.Emote(Emotes.ShakeHead);
                    life.Tell(p.client, "Police: \"" + name + "! You are new here, so this is only a warning.\"");
                }
                return;
            }
            LifePlayer officer = OfficerNear(p, life.Where(p.client) ?? by.now.at);
            if (officer != null && e.warnedAt < now - WarnSeconds)
            {
                // A real officer is close: they hear it first.
                e.warnedAt = now;
                e.quietUntil = now + Rules.officer_seconds;
                life.TownRadio(name + ", " + LifeWorld.PlaceName(by.now.at) + Describe(p.client) + ". Can you take it?");
                return;
            }
            if (now < e.quietUntil && !serious)
            {
                return;
            }
            TownAgent unit = by.look.kind == TownKind.PoliceCar && !by.busy ? by : TakeUnit(by.now.at);
            TownCase c = Begin(p, offence, cents, serious, level, now);
            if (by.look.kind == TownKind.Officer && !by.busy)
            {
                by.busy = true;
                by.walk.state = WalkState.Orders;
                by.walk.goal = by.now.at;
                by.walk.hurry = 3f;
                by.walk.route = new FootRoute();
                by.Emote(Emotes.Point);
                c.officers.Add(by);
            }
            AddUnit(c, unit);
            if (serious)
            {
                Hunt(c, now);
                life.Tell(p.client, "Police! Stand still and put your hands up!");
            }
            else
            {
                life.Tell(p.client, Drives(p.client) ? "The police want you to stop: " + name + ". Pull over and stay in your car." : "Police: \"" + name + "! Stand still, please.\"");
            }
        }

        private static bool Drives(ulong client)
        {
            return VehicleService.Exists && VehicleService.Current.SeatOf(client, out _) == 0;
        }

        /// <summary>A player officer at work close to somebody.</summary>
        private LifePlayer OfficerNear(LifePlayer than, Vector3 at)
        {
            for (int i = 0; i < life.Players.Count; i++)
            {
                LifePlayer o = life.Players[i];
                Vector3? where = o.duty == Jobs.Police && o != than ? life.Where(o.client) : null;
                if (where.HasValue && Flat(where.Value, at) < Rules.officer_metres * Rules.officer_metres)
                {
                    return o;
                }
            }
            return null;
        }
    }
}
