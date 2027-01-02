using System;
using System.Collections.Generic;
using CityGame.Characters.Animation;
using CityGame.Companies.EditorTools;
using CityGame.Core.EditorTools;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Life.EditorTools;
using CityGame.Rides;
using CityGame.Vehicles;
using CityGame.World;
using CityGame.World.Expansion;
using CityGame.World.Roads;
using UnityEngine;

namespace CityGame.Bikes.EditorTools
{
    /// <summary>Bikes: money, racks, rentals, the lock, theft and the police; and the real riding code over every bridge of the city.</summary>
    public static class SelfTestsBikes
    {
        private const ulong Ann = LifeRig.Ann;
        private const ulong Bob = LifeRig.Bob;
        private const ulong Cor = LifeRig.Cor;

        private static void Check(bool ok, string what)
        {
            SelfTests.Check(ok, "bikes: " + what);
        }

        public static void Run()
        {
            Kinds();
            Shop();
            Friends();
            Renting();
            Theft();
            Lost();
            Sheds();
            Reload();
            Admins();
            Motion();
            City();
        }

        private static LifeRig Open(out TestWalletService wallet, out BikeWorld bikes, long money = 100000, LifeData data = null)
        {
            wallet = LifeRig.Money(money, money);
            LifeRig rig = new LifeRig(null, data);
            bikes = rig.life.Bikes;
            bikes.Spawner = (b, rent) => null;
            rig.life.Boats.Spawner = b => null;
            rig.life.PutBeside = (id, at) => rig.places[id] = at;
            TestWalletService w = wallet;
            rig.life.OpenWallet = (account, cash, bank) => w.Open(account, cash, bank);
            rig.life.AccountOf = owner => Wallets.PlayerAccount(owner == 1 ? Ann : owner == 2 ? Bob : Cor);
            rig.Join(Ann, Bob, Cor);
            foreach (ulong who in new[] { Ann, Bob, Cor })
            {
                rig.life.Player(who).payCash = false;
                rig.places[who] = BikePlaces.ShopDesk;
            }
            bikes.Second();
            return rig;
        }

        private static long Bank(TestWalletService wallet, ulong who)
        {
            return wallet.GetBank(Wallets.PlayerAccount(who));
        }

        private static BikeEntry Buy(LifeRig rig, ulong who, string model)
        {
            rig.life.Bikes.Buy(rig.life.Player(who), model, 1, rig.life.config.bikes.PriceOf(model), out BikeEntry b);
            Check(b != null, "bought for the test");
            return b;
        }

        private static void Kinds()
        {
            BikeRules rules = new BikeRules();
            Check(rules.PriceOf("granny") == 3000 && rules.PriceOf("electric") == 20000, "from EUR 30 to EUR 200");
            foreach (BikeSpec spec in BikeSpec.All)
            {
                int cents = rules.PriceOf(spec.id);
                Check(spec.id == BikeSpec.Rental ? cents == 0 : cents >= 3000 && cents <= 20000, "the price of " + spec.id);
                int corners = BikeMesh.Build(spec, BikePaints.Colours[1]).ToMesh("t").vertexCount;
                Check(corners > 200 && corners < 3000, spec.id + " has a model of " + corners + " corners");
                foreach (float height in new[] { 0.86f, 1f, 1.13f })
                {
                    Transform root = new GameObject("t").transform;
                    BikeMount mount = new BikeMount(root, true, spec.sporty);
                    SeatPose pose = new SeatPose();
                    Check(mount.Fit(0, new Vector3(1f, height, 1f), pose), "a pose on " + spec.id);
                    float worst = 0f;
                    for (int a = 0; a < 360; a += 15)
                    {
                        mount.Pedal(a, 0f);
                        worst = Mathf.Max(worst, FootOff(pose, height, a));
                    }
                    Check(worst < 0.09f, spec.id + ": the feet stay on the pedals, body " + height + ": " + worst.ToString("0.000"));
                    UnityEngine.Object.DestroyImmediate(root.gameObject);
                }
            }
            float[] bell = BikeNet.BellSamples();
            Check(SoundMath.IsSound(bell), "the bell sounds");
        }

        /// <summary>How far the right heel is from where the pedal holds it.</summary>
        private static float FootOff(SeatPose pose, float height, float degrees)
        {
            Vector3 hip = new Vector3(0f, 0.9f + pose.pose.hipsOffset.y, 0f);
            Vector3 knee = hip + pose.pose.rotations[(int)Bone.ThighRight] * new Vector3(0f, -0.41f, 0f);
            Vector3 heel = knee + pose.pose.rotations[(int)Bone.ThighRight] * pose.pose.rotations[(int)Bone.ShinRight] * new Vector3(0f, -0.45f, 0f);
            float a = degrees * Mathf.Deg2Rad;
            Vector2 want = new Vector2(BikeMesh.Crank.y - Mathf.Cos(a) * BikeMesh.PedalRadius + 0.09f, BikeMesh.Crank.z - Mathf.Sin(a) * BikeMesh.PedalRadius - BikeMesh.SaddleZ - 0.04f);
            return Vector2.Distance(new Vector2(heel.y, heel.z) * height, want);
        }

        private static void Shop()
        {
            LifeRig rig = Open(out TestWalletService wallet, out BikeWorld bikes, 10000);
            LifePlayer ann = rig.life.Player(Ann);
            Check(bikes.OwnedBy(1).Count == 0, "no free bike");
            Check(bikes.Buy(ann, "electric", 0, 20000, out BikeEntry b) != null && b == null && Bank(wallet, Ann) == 10000, "no money, no bike");
            Check(bikes.Buy(ann, "granny", 0, 1, out b).Contains("price has changed") && b == null, "a price that was not shown is refused");
            Check(bikes.Buy(ann, BikeSpec.Rental, 0, 0, out b) != null && b == null, "a rental bike is not for sale");
            MenuPage page = rig.life.Open(Ann, "bikeshop:granny", out _);
            MenuRow row = page.rows.Find(r => r.act.StartsWith("buy"));
            rig.life.Choose(Ann, page.key, page.serial, row.act, "", out _);
            rig.life.Choose(Ann, page.key, page.serial, row.act, "", out _);
            Check(bikes.OwnedBy(1).Count == 1 && Bank(wallet, Ann) == 7000, "a double click buys one bike");
            b = bikes.OwnedBy(1)[0];
            BikeEntry shown = null;
            bikes.Spawner = (e, rent) => { shown = e; return null; };
            Check(bikes.Buy(rig.life.Player(Bob), "granny", 1, 3000, out BikeEntry fresh).StartsWith("It is yours") && shown == fresh, "a bought bike stands in the world at once, not a second later");
            shown = null;
            bikes.Admin("test", "returnbike", new List<string> { BikeWorld.FrameText(fresh.id) });
            Check(shown == fresh, "a returned bike too");
            Check(b.locked && bikes.FindFrame(BikeWorld.FrameText(b.id)) == b && bikes.FindFrame("CG10099") == null, "it is locked and has a frame number");
            Check(bikes.Sell(rig.life.Player(Bob), b.id, 1500).StartsWith("Sorry") && Bank(wallet, Bob) == 7000, "somebody else cannot sell it");
            Check(bikes.Sell(ann, b.id, 1500).StartsWith("Sold") && Bank(wallet, Ann) == 8500 && bikes.OwnedBy(1).Count == 0, "selling gives half");
            rig.places[Ann] = Vector3.zero;
            Check(rig.Read(Ann, "bikeshop").StartsWith("(closed)") && rig.Read(Ann, "bikeshed:0").StartsWith("(closed)") && rig.Read(Ann, "bikeshed:77").StartsWith("(closed)"), "the shop and sheds need you there");
        }

        private static void Friends()
        {
            LifeRig rig = Open(out _, out BikeWorld bikes);
            BikeEntry b = Buy(rig, Ann, "city");
            Check(bikes.Enter(Bob, b).Contains("locked") && !b.Ridden, "a locked bike stays");
            Check(bikes.Enter(Ann, b) == null && b.rider == Ann && !b.locked, "the owner rides, the lock opens");
            bikes.Enter(Bob, b);
            Check(b.friend == Bob && b.Spec.WithFriend.wobble > b.Spec.ride.wobble && bikes.Enter(Cor, b).Contains("no free place"), "one friend on the back");
            b.at += new Vector3(40f, 0f, 0f);
            bikes.Exit(Bob, false);
            Check(b.friend == RideNet.Nobody && b.rider == Ann && Vector3.Distance(rig.places[Bob], b.at) < 3f, "the friend gets off beside it");
            bikes.Enter(Bob, b);
            bikes.Exit(Ann, false);
            Check(!b.Ridden && b.friend == RideNet.Nobody && Vector3.Distance(rig.places[Bob], b.at) < 3f, "when the rider stops both are off");
            Check(bikes.ToggleLock(Bob, b).Contains("not have the key") && !b.locked && bikes.ToggleLock(Ann, b).StartsWith("Locked") && b.locked, "only the owner locks it");
            bikes.Enter(Ann, b);
            rig.life.Leave(Ann);
            Check(!b.Ridden, "who leaves the game is off the bike");
        }

        private static void Renting()
        {
            LifeRig rig = Open(out TestWalletService wallet, out BikeWorld bikes, 1000);
            List<BikeEntry> rentals = new List<BikeEntry>();
            foreach (BikeEntry one in bikes.All)
            {
                if (one.Rental)
                {
                    rentals.Add(one);
                }
            }
            int planned = 0;
            foreach (BikeRack rack in BikePlaces.Racks)
            {
                planned += rack.rentals;
            }
            Check(rentals.Count == planned && planned >= 20, planned + " rental bikes stand ready");
            BikeEntry b = rentals[0];
            Vector3 home = b.at;
            bikes.Enter(Ann, b);
            Check(b.rider == Ann && Bank(wallet, Ann) == 950, "a ride costs EUR 0.50");
            b.at = new Vector3(300f, 0f, 300f);
            bikes.Exit(Ann, false);
            Check(b.renter == 1 && bikes.Enter(Bob, b).Contains("rents this bike"), "it waits for who rented it");
            Check(bikes.Enter(Ann, b) == null && Bank(wallet, Ann) == 950, "going on costs nothing more");
            b.at = BikePlaces.Racks[5].Slot(5) + new Vector3(0.4f, 0f, 1f);
            bikes.Exit(Ann, false);
            Check(b.renter == 0 && Vector3.Distance(b.at, BikePlaces.Racks[5].Slot(5)) < 0.01f, "the ride ends in a rack, and the bike snaps into it");
            bikes.Enter(Bob, b);
            b.at = new Vector3(300f, 0f, 300f);
            bikes.Exit(Bob, false);
            for (int i = 0; i < 5 * 60 + 2; i++)
            {
                bikes.Second();
            }
            Check(b.renter == 0 && Vector3.Distance(b.at, home) < 5f, "left somewhere it goes back by itself");
            bikes.Enter(Bob, b);
            b.at = new Vector3(300f, 0f, 300f);
            bikes.Exit(Bob, false);
            bikes.Enter(Bob, rentals[1]);
            Check(b.renter == 0 && rentals[1].renter == 2, "one rental at a time: the other goes back");
            Check(bikes.OwnedBy(0).Count == 0 && !rig.stored.Exists(c => c.rows.Exists(r => r.table == LifeTables.Bikes)), "rental bikes are nobody's and are not stored");
        }

        private static void Theft()
        {
            LifeRig rig = Open(out _, out BikeWorld bikes);
            BikeEntry b = Buy(rig, Ann, "sport");
            bikes.ToggleLock(Ann, b);
            Check(bikes.Enter(Bob, b) == null && b.rider == Bob, "an open bike can be ridden off by anyone");
            b.at += new Vector3(10f, 0f, 0f);
            bikes.Second();
            Check(!b.theftNoted, "a few metres are no theft");
            b.at += new Vector3(10f, 0f, 0f);
            bikes.Second();
            bikes.Second();
            int crimes = 0;
            foreach (LifeChange change in rig.stored)
            {
                crimes += change.rows.FindAll(r => r.table == LifeTables.Crimes && (string)r.values[2] == "bike_theft" && (long)r.values[5] == 2L && (long)r.values[6] == 1L).Count;
            }
            Check(b.theftNoted && crimes == 1, "further off is theft, written down once: " + crimes);
            string act = rig.Choose(Ann, "tablet", BikeWorld.FrameText(b.id));
            Check(b.stolen.HasValue, "the owner reports it: " + act);
            rig.life.Player(Cor).duty = Jobs.Police;
            MenuPage page = rig.life.Open(Cor, "tablet", out _);
            Check(page.rows.Exists(r => r.text.Contains("STOLEN bike")), "officers see the report");
            rig.life.Choose(Cor, "tablet", page.serial, "find", BikeWorld.FrameText(b.id).ToLowerInvariant(), out _);
            string found = rig.Read(Cor, "frame:" + b.id);
            Check(found.Contains("STOLEN") && found.Contains("not the owner"), "the frame number shows owner and report: " + found);
            Check(rig.Read(Bob, "frame:" + b.id).StartsWith("(closed)"), "only for the police");
            Check(bikes.FrameAct(rig.life.Player(Cor), b.id.ToString(), "found").Contains("Stop the rider"), "not while it is ridden");
            bikes.Exit(Bob, true);
            rig.places[Cor] = b.at;
            Check(bikes.FrameAct(rig.life.Player(Cor), b.id.ToString(), "found").StartsWith("Locked") && b.locked && !b.stolen.HasValue, "the police give it back");
            b.stolen = rig.now;
            bikes.Enter(Ann, b);
            Check(!b.stolen.HasValue, "riding it again closes the report");
            Check(rig.life.config.Offence("bike_theft") != null, "there is a fine for it");
        }

        private static void Lost()
        {
            LifeRig rig = Open(out TestWalletService wallet, out BikeWorld bikes);
            BikeEntry b = Buy(rig, Ann, "granny");
            bikes.Enter(Ann, b);
            bikes.Enter(Bob, b);
            b.at = new Vector3(5f, -1.5f, 0f);
            bikes.Second();
            Check(b.place == BikePlace.Lost && !b.Ridden && rig.places[Ann].y > -2.5f && rig.places[Ann].y < -1f && rig.places[Bob].y > -2.5f, "a sunk bike is lost, both riders swim");
            long before = Bank(wallet, Ann);
            string answer = bikes.Recover(rig.life.Player(Ann), b.id, 500);
            Check(b.place == BikePlace.Out && b.at.y > -0.1f && b.locked && before - Bank(wallet, Ann) == 500, "it comes back for EUR 5: " + answer);
            Check(bikes.Recover(rig.life.Player(Bob), b.id, 500).Contains("not your bike"), "only its owner gets it back");
        }

        private static void Sheds()
        {
            LifeRig rig = Open(out _, out BikeWorld bikes);
            BikeEntry b = Buy(rig, Ann, "city");
            rig.places[Ann] = BikePlaces.Sheds[2].Front(1f);
            Check(rig.Read(Ann, "bikeshed:2").Contains("Bring your bike"), "a bike far away cannot be put in");
            b.at = BikePlaces.Sheds[2].Front(2f);
            rig.Choose(Ann, "bikeshed:2", "Put away");
            Check(b.place == BikePlace.Shed && bikes.Enter(Bob, b) != null, "in the shed nobody can take it");
            rig.places[Ann] = BikePlaces.Sheds[0].Front(1f);
            BikeEntry shown = null;
            bikes.Spawner = (e, rent) => { shown = e; return null; };
            rig.Choose(Ann, "bikeshed:0", "Take out");
            Check(shown == b, "it stands there at once");
            Check(b.place == BikePlace.Out && Vector3.Distance(b.at, BikePlaces.Sheds[0].at) < 6f, "out again at another shed");
        }

        private static void Reload()
        {
            LifeRig rig = Open(out _, out BikeWorld bikes);
            BikeEntry b = Buy(rig, Ann, "electric");
            bikes.Enter(Ann, b);
            b.at = new Vector3(50f, 0.2f, 70f);
            bikes.Exit(Ann, false);
            LifeData data = new LifeData();
            object[] last = null;
            foreach (LifeChange change in rig.stored)
            {
                foreach (RowChange row in change.rows)
                {
                    last = row.table == LifeTables.Bikes && !row.delete ? row.values : last;
                }
            }
            data.Add(LifeTables.Bikes, last);
            Open(out _, out BikeWorld again, 100000, data);
            BikeEntry c = again.Find(b.id);
            Check(c != null && c.model == "electric" && c.owner == 1 && c.place == BikePlace.Out && Vector3.Distance(c.at, b.at) < 0.01f && !c.stolen.HasValue, "a bike stands where it was after a restart");
        }

        private static void Admins()
        {
            LifeRig rig = Open(out _, out BikeWorld bikes);
            BikeEntry b = Buy(rig, Ann, "granny");
            string frame = BikeWorld.FrameText(b.id);
            b.place = BikePlace.Lost;
            Check(bikes.Admin("boss", "bikes", new List<string>()).Contains(frame), "the list has the frame number");
            Check(bikes.Admin("boss", "returnbike", new List<string> { frame }).Contains("stands near") && b.place == BikePlace.Out, "an admin brings it back");
            Check(bikes.Admin("boss", "removebike", new List<string> { frame }).Contains("is gone") && bikes.OwnedBy(1).Count == 0, "an admin takes it away");
            Check(bikes.Admin("boss", "returnrentals", new List<string>()).Contains("rental bikes") && bikes.Admin("boss", "nothing", new List<string>()) == null, "rentals and unknown commands");
            foreach (string command in BikeWorld.Commands)
            {
                Check(LifeWorld.IsAdminCommand(command) && BikeWorld.Help.Contains("  " + command), "the command " + command + " is known and explained");
            }
        }

        // ---------------------------------------------------------------- riding

        private sealed class Flat : IRideWorld
        {
            public float wall = float.MaxValue;
            public float Wet => 0f;

            public bool Ground(Vector3 from, float length, out float height)
            {
                height = 0f;
                return from.y >= 0f && from.y <= length;
            }

            public bool Free(in RideState at, RideSpec spec)
            {
                return at.z + spec.nose < wall;
            }
        }

        private static void Motion()
        {
            foreach (BikeSpec spec in BikeSpec.All)
            {
                Flat flat = new Flat();
                RideState s = default;
                for (int i = 0; i < 30 * 25; i++)
                {
                    RideMotion.Move(ref s, spec.ride, new RideCommand { push = 1f }, flat);
                }
                Check(s.speed > spec.ride.topSpeed * 0.9f && s.speed <= spec.ride.topSpeed * 1.01f && Mathf.Abs(s.x) < 4f && s.y == 0f, spec.id + " reaches its speed: " + s.speed);
                flat.wall = s.z + 20f;
                for (int i = 0; i < 30 * 10; i++)
                {
                    RideMotion.Move(ref s, spec.ride, new RideCommand { push = 1f }, flat);
                }
                Check(s.z + spec.ride.nose < flat.wall, spec.id + " never goes through a wall");
                float at = s.z;
                for (int i = 0; i < 30 * 4; i++)
                {
                    RideMotion.Move(ref s, spec.ride, new RideCommand { push = -1f }, flat);
                }
                Check(s.z < at - 0.5f, spec.id + " goes backwards from it");
                for (int i = 0; i < 30 * 5; i++)
                {
                    RideMotion.Move(ref s, spec.ride, default, flat);
                }
                Check(s.speed == 0f, spec.id + " comes to rest");
            }
            for (int p = -10; p <= 10; p++)
            {
                RideCommand c = RideCommand.Unpack(new RideCommand { push = p / 10f, turn = -p / 10f, brake = p > 0 }.Pack());
                Check(Mathf.Abs(c.push - p / 10f) < 0.01f && Mathf.Abs(c.turn + p / 10f) < 0.01f && c.brake == p > 0, "a command survives the wire: " + p);
            }
        }

        private static void City()
        {
            CityExpansion expansion = UnityEngine.Object.FindAnyObjectByType<CityExpansion>();
            if (expansion != null && expansion.Generated == null)
            {
                expansion.Build(true);
            }
            Physics.SyncTransforms();
            RideWorld world = new RideWorld(null);
            List<string> wrong = new List<string>();
            int trips = 0;
            RoadGraph graph = RoadGraph.City;
            foreach (RoadEdge edge in graph.edges)
            {
                if (edge.street.EndsWith("brug", StringComparison.Ordinal))
                {
                    // On the right side of the road, a bit further than both ends.
                    trips += Over(edge.street, graph.nodes[edge.a].At, graph.nodes[edge.b].At, 1.6f, 0f, world, wrong);
                }
            }
            foreach (Vector2 bridge in new[] { new Vector2(40f, 0f), new Vector2(210f, 0f), new Vector2(292f, 0f), new Vector2(-35f, 55.6f), new Vector2(60f, 55.6f), new Vector2(-50f, -55.6f), new Vector2(50f, -55.6f) })
            {
                bool hall = bridge.x == -35f;
                trips += Over("bike bridge " + bridge, new Vector2(bridge.x, bridge.y - 11f), new Vector2(bridge.x, bridge.y + (hall ? 5f : 11f)), 0f, 0f, world, wrong);
            }
            Check(wrong.Count == 0 && trips >= 100, trips + " rides over every bridge, both ways" + (wrong.Count > 0 ? ": " + string.Join("\n     ", wrong) : string.Empty));
            foreach (BikeRack rack in BikePlaces.Racks)
            {
                for (int s = 0; s < BikePlaces.Slots; s++)
                {
                    Vector3 slot = rack.Slot(s);
                    bool ground = StandSpots.Floor(slot, 0.6f, 1.2f, out float height);
                    Check(ground && Mathf.Abs(height - rack.at.y) < 0.1f && world.Free(RideState.At(new Vector3(slot.x, height, slot.z), rack.yaw), BikeSpec.All[0].ride), "room in the rack " + rack.name + " " + s + ", ground " + height);
                }
                Check(StandSpots.Stand(rack.Slot(0) - Quaternion.Euler(0f, rack.yaw, 0f) * new Vector3(0f, 0f, 1.6f), out _), "one can stand behind the rack " + rack.name);
            }
            foreach (BikeShed shed in BikePlaces.Sheds)
            {
                foreach (Vector3 spot in new[] { shed.Front(1f), shed.Front(1.3f, 2.4f) })
                {
                    Check(StandSpots.Stand(spot, out _), "room in front of the shed " + shed.name + " at " + spot + Around(spot));
                }
            }
            Check(StandSpots.Stand(BikePlaces.ShopDesk, out _), "one can stand at the counter of the bike shop");
        }

        private static string Around(Vector3 spot)
        {
            string all = string.Empty;
            foreach (Collider c in Physics.OverlapSphere(spot + Vector3.up, 0.9f, VehiclePhysicsWorld.Mask, QueryTriggerInteraction.Ignore))
            {
                all += " " + c.name + " " + c.bounds;
            }
            return all;
        }

        private static int Over(string name, Vector2 a, Vector2 b, float right, float extra, IRideWorld world, List<string> wrong)
        {
            int trips = 0;
            foreach (RideSpec spec in new[] { BikeSpec.Of("granny").WithFriend, BikeSpec.Of("electric").ride, BikeSpec.Of("sport").ride })
            {
                for (int way = 0; way < 2; way++)
                {
                    Vector2 from = way == 0 ? a : b;
                    Vector2 to = way == 0 ? b : a;
                    Vector2 along = (to - from).normalized;
                    Vector2 side = new Vector2(along.y, -along.x) * right;
                    from += side;
                    to += side;
                    trips++;
                    if (!StandSpots.Floor(new Vector3(from.x, 0.3f, from.y), 1f, 2f, out float y))
                    {
                        wrong.Add(name + ": no ground at the start");
                        continue;
                    }
                    RideState s = RideState.At(new Vector3(from.x, y, from.y), Mathf.Atan2(along.x, along.y) * Mathf.Rad2Deg);
                    float length = Vector2.Distance(from, to);
                    float gone = 0f;
                    float deepest = 0f;
                    int steps = 0;
                    for (; steps < 30 * 90 && gone < length - 0.8f; steps++)
                    {
                        Vector2 at = new Vector2(s.x, s.z);
                        gone = Vector2.Dot(at - from, along);
                        Vector2 aim = from + along * (gone + 5f);
                        float off = Mathf.DeltaAngle(s.yaw, Mathf.Atan2(aim.x - s.x, aim.y - s.z) * Mathf.Rad2Deg);
                        RideMotion.Move(ref s, spec, RideCommand.Unpack(new RideCommand { push = 1f, turn = Mathf.Clamp(off / 20f, -1f, 1f) }.Pack()), world);
                        deepest = Mathf.Min(deepest, s.y);
                    }
                    if (gone < length - 0.8f || deepest < -0.1f)
                    {
                        wrong.Add(name + (way == 0 ? " there" : " back") + ", top " + spec.topSpeed + ": stopped after " + gone.ToString("0.0") + " of " + length.ToString("0.0") + " m at " + s.Position + ", lowest " + deepest.ToString("0.00"));
                    }
                }
            }
            return trips;
        }
    }
}
