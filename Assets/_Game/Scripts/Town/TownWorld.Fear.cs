using CityGame.Characters.Animation;
using CityGame.Life;
using UnityEngine;

namespace CityGame.Town
{
    /// <summary>When something bad happens: hands up, running away, calling the police and telling what they saw.</summary>
    public sealed partial class TownWorld
    {
        private const float GunMetres = 8f;
        private const double CallSeconds = 6d;
        private float gunsIn;

        /// <summary>How far away people are scared by it, and how sure somebody notices it at all.</summary>
        private static float ScareMetres(string kind, out float notice)
        {
            notice = 1f;
            switch (kind)
            {
                case "shots":
                case "murder": return 60f;
                case "bank_robbery": return 30f;
                case "hijacking": return 24f;
                case "captive": notice = 0.6f; return 14f;
                case "vandalism": notice = 0.5f; return 14f;
                case "robbery": return 18f;
                case "assault": return 18f;
                case "hit_person": return 24f;
                case "car_theft": notice = 0.7f; return 16f;
                case "car_alarm": notice = 0.9f; return 38f;
                case "bike_theft": notice = 0.5f; return 12f;
                case "burglary": notice = 0.4f; return 14f;
                case "crate_theft": notice = 0.4f; return 12f;
                case "pickpocket": notice = 0.35f; return 9f;
                default: return 0f;
            }
        }

        /// <summary>A line of the crime log was written: who saw it?</summary>
        public void Crime(string kind, Vector3 at, long actor)
        {
            float metres = ScareMetres(kind, out float notice);
            LifePlayer player = life.Player(life.ClientOf(actor));
            // What an officer does at work is no crime to be scared of, except driving into somebody.
            if (metres <= 0f || !ready || player != null && Colleague(player, kind))
            {
                return;
            }
            TownIncident incident = new TownIncident { kind = kind, at = at, time = Clock(), actor = actor, client = player != null ? player.client : ulong.MaxValue };
            bool calm = kind == "pickpocket" || kind == "bike_theft" || kind == "crate_theft" || kind == "car_alarm";
            for (int i = 0; i < agents.Count; i++)
            {
                TownAgent a = agents[i];
                if (a.look.kind != TownKind.Person || a.walk == null || a.walk.state == WalkState.Down || a.busy || Flat(a.now.at, at) > metres * metres || !Chance(notice)
                    || kind != "shots" && !LineOfSight(a.now.at, at))
                {
                    continue;
                }
                incident.witnesses++;
                WalkBrain b = a.walk;
                Leave(a, b);
                b.incident = incident;
                b.danger = at;
                b.calls = incident.witnesses <= 2;
                b.state = calm ? WalkState.Call : WalkState.Flee;
                b.until = Clock() + (calm ? CallSeconds : Rand(6f, 12f));
            }
            PoliceSee(incident);
            if (!incident.reported && (kind == "hit_person" || kind == "assault"))
            {
                // Whoever got hurt calls as well, once they have their phone in their hand.
                later.Add(incident);
            }
        }

        /// <summary>Somebody of the town was offered something bad and picks up the phone; an officer who sees it does not wait for that.</summary>
        public void Tells(TownAgent a, string kind, LifePlayer about)
        {
            if (!ready || a.walk == null || a.busy)
            {
                return;
            }
            TownIncident incident = new TownIncident { kind = kind, at = a.now.at, time = Clock(), actor = about.owner, client = about.client, witnesses = 1 };
            Leave(a, a.walk);
            a.walk.incident = incident;
            a.walk.danger = a.now.at;
            a.walk.calls = true;
            a.walk.state = WalkState.Call;
            a.walk.until = Clock() + CallSeconds;
            PoliceSee(incident);
        }

        private const double VictimCallsAfter = 9d;
        private readonly System.Collections.Generic.List<TownIncident> later = new System.Collections.Generic.List<TownIncident>();

        private void VictimsCall(double now)
        {
            for (int i = later.Count - 1; i >= 0; i--)
            {
                TownIncident incident = later[i];
                if (!incident.reported && now - incident.time < VictimCallsAfter)
                {
                    continue;
                }
                later.RemoveAt(i);
                if (!incident.reported)
                {
                    incident.reported = true;
                    Reported(incident);
                }
            }
        }

        private void Fear(TownAgent a, WalkBrain b, float dt, double now)
        {
            if (b.state == WalkState.Scared)
            {
                a.now.pose = TownPose.HandsUp;
                Turn(a, Yaw(b.danger - a.now.at), dt);
                if (now > b.until)
                {
                    b.state = WalkState.Flee;
                    b.until = now + Rand(6f, 11f);
                    a.now.pose = TownPose.Free;
                }
                return;
            }
            if (b.state == WalkState.Flee)
            {
                a.now.pose = TownPose.Free;
                AlongTheWay(a, b, 4.6f, dt);
                if (now > b.until)
                {
                    if (b.incident != null && b.calls && !b.incident.reported)
                    {
                        b.state = WalkState.Call;
                        b.until = now + CallSeconds;
                    }
                    else
                    {
                        Leave(a, b);
                    }
                }
                return;
            }
            a.now.pose = TownPose.Phone;
            Turn(a, Yaw(b.danger - a.now.at), dt);
            if (now > b.until)
            {
                if (b.incident != null && !b.incident.reported)
                {
                    b.incident.reported = true;
                    Reported(b.incident);
                }
                b.incident = null;
                Leave(a, b);
            }
        }

        /// <summary>Somebody holds a gun in front of a face: hands up.</summary>
        private void Guns(float dt, double now)
        {
            if ((gunsIn -= dt) > 0f)
            {
                return;
            }
            gunsIn = 0.4f;
            for (int i = 0; i < watchers.Count; i++)
            {
                TownWatcher w = watchers[i];
                LifePlayer player = w.rides ? null : life.Player(w.client);
                if (player == null || player.duty.Length > 0 || !CityGame.Crime.Weapons.Threatens(life.Held(player)?.id))
                {
                    continue;
                }
                Vector3 eye = w.at + Vector3.up * w.eye;
                Vector3 way = Quaternion.Euler(w.pitch, w.yaw, 0f) * Vector3.forward;
                for (int k = 0; k < agents.Count; k++)
                {
                    TownAgent a = agents[k];
                    if (a.look.kind != TownKind.Person || a.busy || a.walk.state == WalkState.Down || Flat(a.now.at, w.at) > GunMetres * GunMetres
                        || LifeAim.Along(eye, way, a.now.at, GunMetres) < 0f)
                    {
                        continue;
                    }
                    if (a.walk.state != WalkState.Scared)
                    {
                        Leave(a, a.walk);
                        a.walk.incident = new TownIncident { kind = "weapon", at = w.at, time = now, actor = player.owner, client = w.client, witnesses = 1 };
                        a.walk.calls = true;
                    }
                    a.walk.state = WalkState.Scared;
                    a.walk.danger = w.at;
                    a.walk.until = now + 2.5d;
                }
            }
        }

        /// <summary>Somebody of the town with their hands up because of this player, or null.</summary>
        public TownAgent HeldUpBy(ulong client, float metres)
        {
            Vector3? at = life.Where(client);
            for (int i = 0; i < agents.Count && at.HasValue; i++)
            {
                TownAgent a = agents[i];
                if (a.walk != null && a.walk.state == WalkState.Scared && a.walk.incident != null && a.walk.incident.client == client && Flat(a.now.at, at.Value) < metres * metres)
                {
                    return a;
                }
            }
            return null;
        }

        /// <summary>Robbed: they run, and call the police as soon as they dare.</summary>
        public void RunsOff(TownAgent a, LifePlayer from)
        {
            Leave(a, a.walk);
            a.walk.incident = new TownIncident { kind = "robbery", at = a.now.at, time = Clock(), actor = from.owner, client = from.client, witnesses = 1 };
            a.walk.calls = true;
            a.walk.danger = life.Where(from.client) ?? a.now.at;
            a.walk.state = WalkState.Flee;
            a.walk.until = Clock() + Rand(6f, 11f);
            a.now.pose = TownPose.Free;
        }

        /// <summary>A truck with a trailer of the town that stands here, or null.</summary>
        public TownAgent TruckAt(Vector3 at, float metres)
        {
            for (int i = 0; i < agents.Count; i++)
            {
                TownAgent a = agents[i];
                if (a.drive != null && a.drive.tow != null && !a.gone && !a.robbed && a.drive.speed < 1.5f && Flat(a.now.at, at) < metres * metres)
                {
                    return a;
                }
            }
            return null;
        }

        /// <summary>The driver does not dare to drive on for a while.</summary>
        public void HoldTruck(TownAgent truck, float seconds)
        {
            truck.drive.speed = 0f;
            truck.drive.standsUntil = Clock() + seconds;
        }

        /// <summary>The driver gets out and runs; the truck stands there with its hazard lights on until somebody of the town comes for it.</summary>
        public void DriverRuns(TownAgent truck, LifePlayer from)
        {
            truck.robbed = true;
            HoldTruck(truck, 90f);
            TownAgent driver = StepOut(truck, TownKind.Person);
            if (driver != null)
            {
                driver.busy = false;
                RunsOff(driver, from);
            }
        }

        /// <summary>The call reached the station: player officers hear it on the radio with what the witness saw, and the police of the town drive there.</summary>
        private void Reported(TownIncident incident)
        {
            life.Crime?.Witnessed(incident.kind, incident.at, incident.client);
            string what = incident.kind == "murder" ? "somebody who was killed" : incident.kind == "bank_robbery" ? "the bank being robbed" : incident.kind == "hijacking" ? "a driver who was forced out" : incident.kind == "captive" ? "somebody being tied up"
                : incident.kind == "vandalism" ? "somebody who breaks things" : incident.kind == "burglary" ? "a burglar" : incident.kind == "shots" ? "shots" : incident.kind == "robbery" ? "a robbery" : incident.kind == "assault" ? "somebody being attacked" : incident.kind == "hit_person" ? "somebody hit by a car"
                : incident.kind == "car_theft" ? "a car being broken open" : incident.kind == "car_alarm" ? "a car alarm" : incident.kind == "bike_theft" ? "a bike being stolen" : incident.kind == "crate_theft" ? "somebody who carries off a crate" : incident.kind == "weapon" ? "somebody with a gun" : incident.kind == "drug_dealing" ? "somebody who sells drugs" : "a pickpocket";
            life.TownRadio("Somebody called about " + what + ", " + LifeWorld.PlaceName(incident.at) + Describe(incident.client) + ".");
            CallPolice(incident);
        }

        /// <summary>What somebody can remember of a stranger: hair, build and what they left in.</summary>
        private string Describe(ulong client)
        {
            Characters.CharacterEntry entry = client != ulong.MaxValue && Characters.CharacterService.Exists ? Characters.CharacterService.Current.Find(client) : null;
            if (entry == null)
            {
                return string.Empty;
            }
            Characters.CharacterLooks looks = entry.record.looks;
            string text = ": " + (looks.height > 14 ? "tall, " : looks.height < 7 ? "short, " : string.Empty) + Characters.CharacterCatalog.HairColorNames[Mathf.Min(looks.hairColor, Characters.CharacterCatalog.HairColorNames.Length - 1)].ToLowerInvariant() + " hair";
            Vehicles.VehicleEntry car = null;
            bool drives = Vehicles.VehicleService.Exists && Vehicles.VehicleService.Current.SeatOf(client, out car) == 0;
            return text + (drives ? ", in a car with plate " + car.saved.plate : string.Empty);
        }
    }
}
