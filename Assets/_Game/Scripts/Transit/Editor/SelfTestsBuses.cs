using System.Collections.Generic;
using CityGame.Characters.Animation;
using CityGame.Companies.EditorTools;
using CityGame.Core.EditorTools;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Life.EditorTools;
using CityGame.Rides;
using CityGame.Vehicles;
using CityGame.World.Expansion;
using CityGame.World.Roads;
using UnityEngine;

namespace CityGame.Transit.EditorTools
{
    /// <summary>The bus line: the timetable, the computer driver, fares and players at the wheel; and the whole line in the real city.</summary>
    public static class SelfTestsBuses
    {
        private const ulong Ann = LifeRig.Ann;
        private const ulong Bob = LifeRig.Bob;
        private const ulong Cor = LifeRig.Cor;

        private static void Check(bool ok, string what)
        {
            SelfTests.Check(ok, "buses: " + what);
        }

        /// <summary>A street where the test decides what is in the way.</summary>
        private sealed class Street : IBusStreet
        {
            public Vector3? block;
            public bool lights;
            public readonly Dictionary<int, int> red = new Dictionary<int, int>();

            public bool Free(in RideState at)
            {
                Vector3 p = block.HasValue ? Quaternion.Inverse(at.Rotation) * (block.Value - at.Position) : Vector3.one * 100f;
                return Mathf.Abs(p.x) > 2.1f || p.z > BusBody.Spec.nose + 1f || p.z < BusBody.Spec.back - 1f;
            }

            public bool Bus(in RideState at)
            {
                return false;
            }

            public LightColour Light(int arm, double now)
            {
                return lights ? TrafficLights.Cars(TrafficLights.Arms[arm], now) : LightColour.Green;
            }
        }

        public static void Run()
        {
            Brakes();
            Timetable();
            Pilot();
            InTheWay();
            Fares();
            Losing();
            Drivers();
            Sounds();
            Trips();
            City();
        }

        /// <summary>A flat road that can be wet.</summary>
        private sealed class WetRoad : IRideWorld
        {
            public float Wet { get; set; }

            public bool Ground(Vector3 from, float length, out float height)
            {
                height = 0f;
                return from.y >= 0f && from.y <= length;
            }

            public bool Free(in RideState at, RideSpec spec)
            {
                return true;
            }
        }

        /// <summary>A player at the wheel: metres to a stop from full speed, and the circle it makes, dry and wet.</summary>
        private static void Brakes()
        {
            float[] stops = new float[2];
            float[] turned = new float[2];
            for (int wet = 0; wet < 2; wet++)
            {
                WetRoad road = new WetRoad { Wet = wet };
                RideState s = new RideState { speed = BusBody.Spec.topSpeed };
                for (int i = 0; i < 600 && s.speed > 0f; i++)
                {
                    RideMotion.Move(ref s, BusBody.Spec, new RideCommand { brake = true }, road);
                }
                stops[wet] = s.z;
                s = new RideState { speed = BusBody.Spec.topSpeed };
                float before = 0f;
                for (int i = 0; i < 60; i++)
                {
                    RideMotion.Move(ref s, BusBody.Spec, new RideCommand { turn = 1f, brake = i >= 30 }, road);
                    turned[wet] += Mathf.Abs(Mathf.DeltaAngle(before, s.yaw));
                    before = s.yaw;
                }
            }
            Debug.Log("REALISM bus: " + stops[0].ToString("0.0") + " m from 55 km/h on a dry road, " + stops[1].ToString("0.0") + " m on a wet one; turned " + turned[0].ToString("0") + " and " + turned[1].ToString("0") + " degrees");
            Check(stops[0] > 15f && stops[0] < 30f && stops[1] > stops[0] * 1.3f && stops[1] < stops[0] * 1.7f, "the bus needs more metres on a wet road (" + stops[0].ToString("0.0") + " and " + stops[1].ToString("0.0") + ")");
            Check(turned[1] < turned[0], "and braking in a bend it turns less when it is wet (" + turned[0].ToString("0") + " and " + turned[1].ToString("0") + " degrees)");
        }

        private static void Timetable()
        {
            BusLine line = BusLine.City;
            Check(line.length > 3000f && line.length < 4000f && line.stops.Length == BusLineData.Stops.Length && line.stops[0].name == "Market square", "one lap is " + Mathf.RoundToInt(line.length) + " m with " + line.stops.Length + " stops");
            bool rising = true;
            float shortest = 9999f;
            for (int i = 1; i < line.stops.Length; i++)
            {
                rising &= line.stops[i].due > line.stops[i - 1].due + 15f;
                shortest = Mathf.Min(shortest, line.Ahead(line.stops[i - 1].at, line.stops[i].at));
            }
            Check(rising && line.lap > line.stops[line.stops.Length - 1].due + 15f && line.lap <= 900f, "the times go up, a lap takes " + line.lap + " s");
            Check(shortest > 80f, "no two stops close together: " + shortest);
            float worst = 0f;
            float turn = 0f;
            RideState before = line.PoseAt(0f, 0f, BusBody.Spec);
            for (float s = 0.5f; s < line.length; s += 0.5f)
            {
                RideState pose = line.PoseAt(s, 0f, BusBody.Spec);
                worst = Mathf.Max(worst, (pose.Position - before.Position).magnitude);
                turn = Mathf.Max(turn, Mathf.Abs(Mathf.DeltaAngle(before.yaw, pose.yaw)));
                before = pose;
            }
            Check(worst < 0.8f && turn < 9f, "the line has no jumps: " + worst.ToString("0.00") + " m, " + turn.ToString("0.0") + " degrees per half metre");
            for (int stop = 0; stop < line.stops.Length; stop++)
            {
                float first = BusTimes.Seconds(line, stop, 3, -1, 1000d, 0f, 1000d + line.stops[2].due + 5d);
                float want = line.stops[stop].due - line.stops[2].due - 5f;
                Check(Mathf.Abs(first - (want > 0f ? want : want + line.lap)) < 0.1f, "the next bus at " + line.stops[stop].name + " in " + first + " s");
            }
            Check(BusTimes.Seconds(line, 0, 0, -1, 1000d, 30f, 1000d + line.lap - 60d) == 90f, "a late bus is announced later");
            TransitRules rules = new TransitRules();
            Check(rules.Fare(0f) == rules.base_cents && rules.Fare(2000f) == rules.base_cents + 2 * rules.cents_per_km && rules.Fare(99999f) == rules.most_cents, "fares by distance, up to a most");
        }

        private static void Pilot()
        {
            BusLine line = BusLine.City;
            foreach (bool lights in new[] { false, true })
            {
                Street street = new Street { lights = lights };
                BusPilot pilot = new BusPilot(line, street);
                double now = 5000d;
                pilot.OnTime(now, 0f);
                Check(Mathf.Abs(pilot.Late(now)) < 20f, "it begins on time: " + pilot.Late(now));
                List<int> stops = new List<int>();
                float worst = 0f;
                float red = 0;
                float top = 0f;
                float jump = 0f;
                int was = -1;
                for (int i = 0; i < 30 * 60 * 40; i++)
                {
                    float from = pilot.at;
                    pilot.Tick(1f / 30f, now);
                    now += 1d / 30d;
                    jump = Mathf.Max(jump, Mathf.Min(line.Ahead(from, pilot.at), line.Ahead(pilot.at, from)));
                    top = Mathf.Max(top, pilot.speed);
                    if (pilot.stopped >= 0 && pilot.stopped != was)
                    {
                        stops.Add(pilot.stopped);
                        worst = stops.Count > 3 ? Mathf.Max(worst, pilot.Late(now)) : worst;
                    }
                    was = pilot.stopped;
                    foreach (KeyValuePair<float, int> light in line.lights)
                    {
                        float a = line.Ahead(from + BusBody.Spec.nose, light.Key);
                        if (lights && a < 1f && line.Ahead(from, pilot.at) > a && street.Light(light.Value, now) == LightColour.Red)
                        {
                            red++;
                        }
                    }
                }
                bool order = true;
                for (int i = 1; i < stops.Count; i++)
                {
                    order &= stops[i] == (stops[i - 1] + 1) % line.stops.Length;
                }
                Check(order && stops.Count >= 40, "it stops at every stop in turn, " + stops.Count + " in 40 minutes");
                Check(worst < 75f, (lights ? "with" : "without") + " red lights it is at most " + Mathf.RoundToInt(worst) + " s late");
                Check(red == 0 && top > 10f && top < 12.6f && jump < 0.5f, "never through a red light, top speed " + top.ToString("0.0") + ", red " + red);
            }
        }

        private static void InTheWay()
        {
            BusLine line = BusLine.City;
            Street street = new Street();
            BusPilot pilot = new BusPilot(line, street);
            int horns = 0;
            pilot.Horn += why => horns++;
            pilot.OnTime(1000d, 0f);
            pilot.at = line.stops[6].at + 60f;
            pilot.next = 7;
            float at = line.Wrap(pilot.at + 50f);
            RideState there = line.PoseAt(at, 0f, BusBody.Spec);
            street.block = there.Position + there.Rotation * new Vector3(1f, 0f, 0f);
            double now = 1000d;
            float nearest = 999f;
            float side = 0f;
            bool past = false;
            int seconds = 0;
            for (int i = 0; i < 30 * 60 && !past; i++)
            {
                pilot.Tick(1f / 30f, now += 1d / 30d);
                RideState pose = line.PoseAt(pilot.at, pilot.aside, BusBody.Spec);
                Vector3 p = Quaternion.Inverse(pose.Rotation) * (street.block.Value - pose.Position);
                nearest = pilot.passing ? nearest : Mathf.Min(nearest, p.z - BusBody.Spec.nose);
                side = Mathf.Max(side, pilot.aside);
                past = line.Ahead(at, pilot.at) > 10f && line.Ahead(at, pilot.at) < 100f;
                seconds = i / 30;
            }
            Check(nearest > 1.2f && nearest < 6f && horns >= 1, "it stops " + nearest.ToString("0.0") + " m before something and sounds the horn");
            Check(past && side > 1.5f, "it goes around it on the left and drives on, after " + seconds + " s");
            for (int i = 0; i < 30 * 20; i++)
            {
                pilot.Tick(1f / 30f, now += 1d / 30d);
            }
            Check(!pilot.passing && pilot.aside < 0.05f, "and back to its own lane");
            pilot.OnTime(now, 0f);
            pilot.at = line.stops[6].at + 60f;
            pilot.next = 7;
            for (int i = 0; i < 30 * 12; i++)
            {
                pilot.Tick(1f / 30f, now += 1d / 30d);
            }
            Check(pilot.speed < 0.1f && !pilot.passing, "it waits first");
            street.block = null;
            for (int i = 0; i < 30 * 5; i++)
            {
                pilot.Tick(1f / 30f, now += 1d / 30d);
            }
            Check(pilot.speed > 2f && !pilot.passing, "and drives on when the way is free");
            pilot.at = line.Wrap(line.stops[7].at - 6f);
            pilot.passing = true;
            Check(!pilot.Solid, "what it passes does not bump into it");
            RideState stop = line.PoseAt(line.stops[7].at + 3f, 0f, BusBody.Spec);
            street.block = stop.Position;
            for (int i = 0; i < 30 * 20 && !pilot.doors; i++)
            {
                pilot.Tick(1f / 30f, now += 1d / 30d);
            }
            Check(pilot.doors && pilot.passing && pilot.Solid, "at a stop it is solid again, so people can get on");
        }

        // ---------------------------------------------------------------- people

        private static LifeRig Open(out TestWalletService wallet, out TransitWorld transit, out BusEntry bus, long bank = 1000)
        {
            wallet = LifeRig.Money(0, bank);
            LifeRig rig = new LifeRig();
            transit = rig.life.Transit;
            transit.Spawner = b => null;
            transit.Street = new Street();
            rig.life.Bikes.Spawner = (b, rent) => null;
            LifeRig r = rig;
            transit.Clock = () => r.clock;
            rig.life.PutBeside = (id, at) => r.places[id] = at;
            rig.Join(Ann, Bob, Cor);
            transit.Second();
            bus = transit.Buses[0];
            foreach (ulong who in new[] { Ann, Bob, Cor })
            {
                rig.places[who] = bus.at;
            }
            bus.pilot.doors = true;
            bus.pilot.stopped = 1;
            return rig;
        }

        private static long Bank(TestWalletService wallet, ulong who)
        {
            return wallet.GetBank(Wallets.PlayerAccount(who));
        }

        private static void Ride(TransitWorld transit, BusEntry b, float metres)
        {
            for (float m = 0f; m < metres; m += 10f)
            {
                b.at += new Vector3(10f, 0f, 0f);
                transit.Second();
            }
        }

        private static void Fares()
        {
            LifeRig rig = Open(out TestWalletService wallet, out TransitWorld transit, out BusEntry b);
            TransitRules rules = rig.life.config.transit;
            b.pilot.doors = false;
            Check(transit.Enter(Ann, b).Contains("doors") && transit.BusOf(Ann, out _) == null, "nobody gets in through closed doors");
            b.pilot.doors = true;
            Check(transit.Enter(Ann, b).StartsWith("Checked in") && Bank(wallet, Ann) == 1000, "checking in costs nothing yet");
            Check(transit.Enter(Ann, b) == null && b.Passengers == 1, "checking in twice does nothing");
            b.pilot.doors = false;
            Check(transit.Exit(Ann, false).StartsWith("The doors open at the next stop") && b.Passengers == 1, "nobody gets out while it drives");
            Ride(transit, b, 1000f);
            b.pilot.doors = true;
            string answer = transit.Exit(Ann, false);
            Check(Bank(wallet, Ann) == 1000 - rules.Fare(1000f) && b.Passengers == 0, "the fare for a kilometre: " + answer);
            Check(transit.Exit(Ann, false) == null && Bank(wallet, Ann) == 1000 - rules.Fare(1000f), "getting off twice pays once");
            transit.Enter(Bob, b);
            Check(transit.Exit(Bob, false).Contains("free") && Bank(wallet, Bob) == 1000, "off at the same stop is free");
            transit.Enter(Bob, b);
            Ride(transit, b, 9000f);
            transit.Exit(Bob, false);
            Check(Bank(wallet, Bob) == 1000 - rules.most_cents, "never more than the most");
            LifeRig poor = Open(out wallet, out transit, out b, rules.most_cents - 1);
            Check(transit.Enter(Ann, b).Contains("card needs") && b.Passengers == 0, "an empty card stays outside");
            rig = Open(out wallet, out transit, out b);
            for (int i = BusBody.FirstSeat; i < BusBody.FirstStanding; i++)
            {
                b.riders[i] = 900UL + (ulong)i;
            }
            Check(transit.Enter(Ann, b).Contains("hold on") && transit.BusOf(Ann, out int place) == b && place == BusBody.FirstStanding, "all seats taken: standing");
            Check(transit.Swap(Ann).Contains("taken"), "no seat to change to");
            b.riders[4] = RideNet.Nobody;
            transit.Swap(Ann);
            Check(transit.BusOf(Ann, out place) == b && place == 4 && b.riders[BusBody.FirstStanding] == RideNet.Nobody, "a seat came free");
            for (int i = 1; i < b.riders.Length; i++)
            {
                b.riders[i] = b.riders[i] == RideNet.Nobody ? 900UL + (ulong)i : b.riders[i];
            }
            Check(transit.Enter(Bob, b).Contains("full"), "a full bus");
            string page = rig.Read(Ann, "busstop:0");
            rig.places[Ann] = transit.Line.stops[4].Waiting;
            page = rig.Read(Ann, "busstop:4");
            Check(page.Contains("Harbour") && page.Contains("Next buses") && page.Contains("Town hall") && transit.Departures(4).Count == rig.life.config.transit.buses, "the timetable at a stop: " + page.Replace("\n", " | "));
            Check(rig.Read(Ann, "busstop:5").StartsWith("(closed)") && rig.Read(Ann, "busstop:99").StartsWith("(closed)"), "only of the stop where one stands");
        }

        private static void Losing()
        {
            LifeRig rig = Open(out TestWalletService wallet, out TransitWorld transit, out BusEntry b);
            transit.Enter(Ann, b);
            b.pilot.doors = false;
            b.pilot.speed = 9f;
            b.at = transit.Line.PoseAt(transit.Line.stops[4].at + 60f, 0f, BusBody.Spec).Position;
            transit.Second();
            Vector3 stop = transit.Line.stops[4].Waiting;
            // The jump to there does not count as metres.
            Ride(transit, b, 300f);
            b.at = transit.Line.PoseAt(transit.Line.stops[4].at + 60f, 0f, BusBody.Spec).Position;
            rig.life.Leave(Ann);
            Check(b.Passengers == 0 && Bank(wallet, Ann) == 1000 - rig.life.config.transit.Fare(300f) && Vector3.Distance(rig.places[Ann], stop) < 1f, "a lost connection pays for what was ridden and waits at the nearest stop: " + Bank(wallet, Ann));
            transit.Enter(Bob, b);
            b.pilot.doors = true;
            transit.Enter(Bob, b);
            b.pilot.doors = false;
            b.pilot.speed = 0f;
            for (int i = 0; i < 25; i++)
            {
                transit.Second();
            }
            Check(transit.Exit(Bob, false) != null && b.Passengers == 0, "out of a bus that is stuck");
        }

        private static void Drivers()
        {
            LifeRig rig = Open(out TestWalletService wallet, out TransitWorld transit, out BusEntry b);
            LifeWorld life = rig.life;
            Check(life.TakeJob(1, Jobs.Bus).Contains("driving licence"), "no licence, no job");
            life.Cars.Admin("boss", "givelicence", new List<string> { "Ann" });
            Check(life.TakeJob(1, Jobs.Bus).StartsWith("Welcome"), "with a licence");
            Check(life.TakeJob(1, Jobs.Port).Contains("one government job"), "one government job");
            rig.places[Ann] = BusPlaces.DepotDesk;
            string start = rig.Choose(Ann, "busdepot", "Start work");
            LifePlayer ann = life.Player(Ann);
            Check(ann.duty == Jobs.Bus && ann.uniform == Characters.Body.CharacterMeshBuilder.Bus, "she clocks in at the depot: " + start);
            transit.Enter(Bob, b);
            Check(transit.Enter(Ann, b) == null && b.Driver == Ann && Bank(wallet, Ann) == 1000, "she takes the wheel, the passenger stays");
            Check(b.Passengers == 1 && transit.Doors(Bob) == null && b.pilot.doors, "a passenger does not work the doors");
            transit.Doors(Ann);
            Check(!b.pilot.doors, "the doors close");
            BusLine line = transit.Line;
            void Drive(float to)
            {
                for (float s = b.pilot.at; line.Ahead(s, to) > 3f; s = line.Wrap(s + 3f))
                {
                    RideState pose = line.PoseAt(s, 0f, BusBody.Spec);
                    pose.speed = 9f;
                    transit.Moved(b, pose);
                }
                RideState end = line.PoseAt(to, 0f, BusBody.Spec);
                transit.Moved(b, end);
            }
            Drive(line.stops[4].at);
            Check(transit.Doors(Ann) == null && b.pilot.stopped == 4 && b.pilot.next == 5, "at a stop the doors open and the next stop counts");
            transit.Doors(Ann);
            Drive(line.stops[5].at + 40f);
            Check(b.pilot.next == 6, "driving past a stop skips it");
            Check(transit.Doors(Ann).Contains("not a stop") && b.pilot.doors, "between stops the driver may open them");
            transit.Doors(Ann);
            b.pilot.speed = 5f;
            Check(transit.Doors(Ann).Contains("Stop") && transit.Exit(Ann, false).Contains("Stop") && b.Driver == Ann, "not while it moves");
            b.pilot.speed = 0f;
            double start0 = b.pilot.start;
            Drive(line.stops[0].at + 40f);
            Check(b.pilot.start == start0 + line.lap && b.pilot.next == 1, "past the first stop the next lap starts");
            transit.Sign(Ann);
            Check(b.off && transit.Enter(Cor, b) != null, "not in service: nobody gets on");
            b.pilot.speed = 0f;
            transit.Exit(Ann, false);
            Check(b.Driver == RideNet.Nobody && b.Passengers == 1 && !b.off && Mathf.Abs(b.pilot.Late(rig.clock)) <= line.lap * 0.5f + 1f, "she leaves, the bus goes on with its passenger");
            b.pilot.doors = true;
            transit.Enter(Ann, b);
            RideState away = line.PoseAt(b.pilot.at, 60f, BusBody.Spec);
            transit.Moved(b, away);
            transit.Exit(Ann, false);
            Check(b.Passengers == 0 && !transit.Drive(b, 0.1f, out _), "left far from the line, everybody gets out");
            for (int i = 0; i < 30; i++)
            {
                transit.Second();
            }
            Check(transit.Drive(b, 0.01f, out _) && Mathf.Abs(b.pilot.Late(rig.clock)) < 20f, "and it starts again by its timetable");
            b.pilot.doors = true;
            transit.Enter(Ann, b);
            life.EndDuty(ann);
            transit.Second();
            Check(b.Driver == RideNet.Nobody, "who stops working gives the bus back");
            Check(transit.Admin("boss", "buses", new List<string>()).Contains("bus 3") && transit.Admin("boss", "resetbus", new List<string> { "2" }).Contains("timetable") && transit.Admin("boss", "resetbus", new List<string> { "9" }).StartsWith("Use")
                && transit.Admin("boss", "x", new List<string>()) == null && LifeWorld.IsAdminCommand("resetbus"), "the admin commands");
        }

        /// <summary>Going somewhere by bus with the phone.</summary>
        private static void Trips()
        {
            BusLine line = BusLine.City;
            Vector2 Near(int stop) => new Vector2(line.stops[stop].Waiting.x + 6f, line.stops[stop].Waiting.z + 6f);
            Check(BusTrip.Plan(Near(0), Near(0) + new Vector2(40f, 0f), 195f) == null, "no bus for a few steps");
            int by = 0;
            int straight = 0;
            for (int a = 0; a < line.stops.Length; a++)
            {
                for (int b = 0; b < line.stops.Length; b++)
                {
                    BusTrip trip = BusTrip.Plan(Near(a), Near(b), 195f);
                    if (trip == null)
                    {
                        continue;
                    }
                    by++;
                    straight += trip.board != trip.leave && trip.ride > 0f && trip.ride < line.lap ? 1 : 0;
                }
            }
            Check(by > 30 && by == straight, "between " + by + " pairs of stops the phone offers the bus");
            Vector2[] corners = BusTrip.Corners;
            float round = 0f;
            for (int i = 0; i < corners.Length; i++)
            {
                round += Vector2.Distance(corners[i], corners[(i + 1) % corners.Length]);
            }
            Check(corners.Length < 160 && Mathf.Abs(round - line.length) < line.length * 0.03f, "the line on the map: " + corners.Length + " corners, " + Mathf.RoundToInt(round) + " m");
            Vector2 from = Near(1);
            Vector2 to = Near(8);
            Check(Phones.UI.PhoneNavigation.StartBus(from, to, "the shops"), "a trip from the racetrack to Lindenkade");
            BusTrip chosen = Phones.UI.PhoneNavigation.Trip;
            Check(Phones.UI.PhoneNavigation.Bus == Phones.UI.PhoneNavigation.BusPart.ToStop && Phones.UI.PhoneNavigation.Now != null && Phones.UI.PhoneNavigation.Active, "first on foot to the stop");
            Vector3 wait = line.stops[chosen.board].Waiting;
            Phones.UI.PhoneNavigation.Update(new Vector2(wait.x, wait.z), false, 10d);
            Check(Phones.UI.PhoneNavigation.Bus == Phones.UI.PhoneNavigation.BusPart.Ride && Phones.UI.PhoneNavigation.Now != null && Phones.UI.PhoneNavigation.BusFirst.Length > 0
                && Phones.UI.PhoneNavigation.BusSecond.Contains(line.stops[chosen.leave].name), "then waiting for the bus: " + Phones.UI.PhoneNavigation.BusFirst + ", " + Phones.UI.PhoneNavigation.BusSecond);
            Phones.UI.PhoneNavigation.Update(new Vector2(wait.x + 90f, wait.z), false, 11d);
            Check(Phones.UI.PhoneNavigation.Active && Phones.UI.PhoneNavigation.Now != null && Phones.UI.PhoneNavigation.Goal == to, "who walks away gets a new way to the same place");
            Phones.UI.PhoneNavigation.Stop();
            Check(!Phones.UI.PhoneNavigation.Active && Phones.UI.PhoneNavigation.Bus == Phones.UI.PhoneNavigation.BusPart.None && Phones.UI.PhoneNavigation.Now == null, "and it can be stopped");
        }

        private static void Sounds()
        {
            Check(SoundMath.IsSound(BusSounds.MotorSamples()) && SoundMath.IsSound(BusSounds.DoorSamples()) && SoundMath.IsSound(BusSounds.ChimeSamples()) && SoundMath.IsSound(BusSounds.BeepSamples())
                && SoundMath.IsSound(BusSounds.HornSamples()), "all sounds are sounds");
            int corners = BusMesh.Shell.vertexCount + BusMesh.Inside.vertexCount + BusMesh.Lamps.vertexCount + 4 * BusMesh.Wheel.vertexCount + BusMesh.FrontDoor.vertexCount + BusMesh.MiddleDoor.vertexCount;
            Check(corners > 1000 && corners < 9000, "the bus has " + corners + " corners, " + BusMesh.Inside.vertexCount + " of them inside");
            HashSet<Vector3> spots = new HashSet<Vector3>();
            bool room = true;
            for (int i = 0; i < BusBody.FirstStanding; i++)
            {
                Vector3 p = i == 0 ? BusBody.Driver : BusBody.Seats[i - 1];
                foreach (Vector3 other in spots)
                {
                    room &= Vector2.Distance(new Vector2(p.x, p.z), new Vector2(other.x, other.z)) > 0.4f;
                }
                spots.Add(p);
                room &= Mathf.Abs(p.x) < 1f && p.z < 3.6f && p.z > -4f;
            }
            Check(room && BusBody.FirstStanding == 23, "all " + BusBody.FirstStanding + " seats are inside and apart");
        }

        // ---------------------------------------------------------------- the real city

        private static void City()
        {
            CityExpansion expansion = Object.FindAnyObjectByType<CityExpansion>();
            if (expansion != null && expansion.Generated == null)
            {
                expansion.Build(true);
            }
            Physics.SyncTransforms();
            BusLine line = BusLine.City;
            BusStreet.Asks = null;
            BusStreet street = new BusStreet();
            List<string> wrong = new List<string>();
            for (float s = 0f; s < line.length; s += 1f)
            {
                RideState pose = line.PoseAt(s, 0f, BusBody.Spec);
                if (!street.Free(pose))
                {
                    wrong.Add(Mathf.RoundToInt(s) + " m " + pose.Position);
                }
            }
            Check(wrong.Count == 0, "nothing solid on the whole line" + (wrong.Count > 0 ? ": " + string.Join(", ", wrong.GetRange(0, Mathf.Min(12, wrong.Count))) : string.Empty));
            for (int i = 0; i < line.stops.Length; i++)
            {
                BusStop stop = line.stops[i];
                RideState bus = line.PoseAt(stop.at, 0f, BusBody.Spec);
                Check(StandSpots.Stand(stop.Waiting, out _), "one can wait at " + stop.name);
                bool out1 = false;
                foreach (Vector3 door in BusBody.Out)
                {
                    out1 |= StandSpots.Stand(bus.Position + bus.Rotation * door, out Vector3 spot) && Mathf.Abs(spot.y) < 0.4f;
                }
                Check(out1, "one can get off at " + stop.name);
                string solid = string.Empty;
                foreach (Collider c in Physics.OverlapBox(stop.Beside(0f, 1.4f, 0f), new Vector3(0.8f, 1.1f, 1.8f), Quaternion.Euler(0f, stop.yaw, 0f), VehiclePhysicsWorld.Mask, QueryTriggerInteraction.Ignore))
                {
                    solid += c.transform.parent != null && c.transform.parent.name == "BusShelter" ? string.Empty : " " + c.name + " " + c.bounds;
                }
                Check(solid.Length == 0, "nothing else stands in the shelter of " + stop.name + solid);
                Vector3 board = stop.Beside(0.45f, 1.42f, 1.1f);
                Vector3 eye = stop.Beside(-0.7f, 1.6f, 1.1f);
                Check(!Physics.Linecast(eye, board, VehiclePhysicsWorld.Mask, QueryTriggerInteraction.Ignore), "the timetable of " + stop.name + " can be read");
            }
            Check(StandSpots.Stand(BusPlaces.DepotDesk, out _), "one can stand at the desk of the depot");
            Drive(line);
            Tram(line);
        }

        /// <summary>A player's bus over the whole line, with the real riding code: every bridge, corner and the turning loop.</summary>
        private static void Drive(BusLine line)
        {
            RideWorld world = new RideWorld(null) { peopleStop = true };
            RideState s = line.PoseAt(line.stops[0].at, 0f, BusBody.Spec);
            StandSpots.Floor(new Vector3(s.x, 0.3f, s.z), 1f, 2f, out s.y);
            float at = line.stops[0].at;
            float gone = 0f;
            float off = 0f;
            float low = 0f;
            int steps = 0;
            int still = 0;
            int back = 0;
            List<Vector3> backs = new List<Vector3>();
            for (; steps < 30 * 900 && gone < line.length - 5f; steps++)
            {
                float near = line.Near(new Vector2(s.x, s.z), at, 15f, out float aside);
                float ahead = line.Ahead(at, near);
                gone += ahead < 100f ? ahead : 0f;
                at = near;
                off = Mathf.Max(off, aside);
                // What somebody at the wheel does: turn in for the bend just ahead, and correct what is off.
                float soon = at + 0.3f + Mathf.Abs(s.speed) * 0.3f;
                RideState here = line.PoseAt(at, 0f, BusBody.Spec);
                float bend = Mathf.DeltaAngle(line.PoseAt(soon - 1f, 0f, BusBody.Spec).yaw, line.PoseAt(soon + 1f, 0f, BusBody.Spec).yaw) * 0.5f * Mathf.Deg2Rad;
                float right = Vector3.Dot(s.Position - here.Position, here.Rotation * Vector3.right);
                float want = Mathf.Atan((BusBody.Spec.front - BusBody.Spec.rear) * bend) * Mathf.Rad2Deg + 1.5f * Mathf.DeltaAngle(s.yaw, here.yaw) - 15f * right;
                float reach = Mathf.Min(BusBody.Spec.maxSteer, Mathf.Atan(BusBody.Spec.sideGrip * 4.6f / Mathf.Max(1f, s.speed * s.speed)) * Mathf.Rad2Deg);
                float limit = Mathf.Min(line.LimitAt(at), line.LimitAt(at + 8f)) * 0.8f;
                RideCommand c = new RideCommand { push = s.speed < limit ? 1f : -0.6f, turn = Mathf.Clamp(want / reach, -1f, 1f) };
                still = Mathf.Abs(s.speed) < 0.2f ? still + 1 : 0;
                if (still > 30)
                {
                    // Against something: a bit back, straightening, and once more.
                    still = 0;
                    back = 45;
                    backs.Add(s.Position);
                }
                if (back-- > 0)
                {
                    c = new RideCommand { push = -1f, turn = 0f };
                    still = 0;
                }
                RideMotion.Move(ref s, BusBody.Spec, RideCommand.Unpack(c.Pack()), world);
                low = Mathf.Min(low, s.y);
            }
            Check(gone >= line.length - 5f && off < 2.5f && low > -0.3f && backs.Count <= 2, "a player can drive the whole line: " + Mathf.RoundToInt(gone) + " m in " + steps / 30 + " s, at most " + off.ToString("0.0") + " m beside it, " + backs.Count + " times back" + (backs.Count > 0 ? " first at " + backs[0] : string.Empty) + ", lowest " + low.ToString("0.00")
                + ", at " + s.Position + (gone < line.length - 5f ? InTheWay(s) : string.Empty));
        }

        private static string InTheWay(in RideState s)
        {
            RideState next = s;
            next.x += s.Forward.x * 0.5f;
            next.z += s.Forward.z * 0.5f;
            RideWorld.Box(next, BusBody.Spec, BusBody.Spec.back, BusBody.Spec.nose, 0f, out Vector3 centre, out Vector3 half);
            string all = " yaw " + s.yaw + " steer " + s.steer + ", the computer " + BusLine.City.PoseAt(BusLine.City.Near(new Vector2(s.x, s.z), 0f, 0f, out _), 0f, BusBody.Spec).yaw + " speed " + s.speed + ":";
            foreach (Collider c in Physics.OverlapBox(centre, half, next.Rotation, VehiclePhysicsWorld.Mask, QueryTriggerInteraction.Ignore))
            {
                all += " " + c.name + " " + c.bounds;
            }
            return all;
        }

        private static void Tram(BusLine line)
        {
            float half = BusLineData.TramWidth * 0.5f;
            bool free = true;
            for (int i = 0; i + 3 < BusLineData.TramStrips.Length; i += 4)
            {
                Vector2 a = new Vector2(BusLineData.TramStrips[i], BusLineData.TramStrips[i + 1]);
                Vector2 b = new Vector2(BusLineData.TramStrips[i + 2], BusLineData.TramStrips[i + 3]);
                foreach (BusStop stop in line.stops)
                {
                    Vector2 p = new Vector2(stop.shelter.x, stop.shelter.z);
                    free &= Vector2.Distance(Vector2.Lerp(a, b, RoadGraph.Along(a, b, p)), p) > half + 1f;
                }
                Vector2 depot = new Vector2(BusPlaces.Depot.x, BusPlaces.Depot.z);
                free &= Vector2.Distance(Vector2.Lerp(a, b, RoadGraph.Along(a, b, depot)), depot) > half + 4f;
            }
            Check(free, "the strips for a later tram stay free");
        }
    }
}
